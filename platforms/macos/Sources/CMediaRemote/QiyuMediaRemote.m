#import <AppKit/AppKit.h>
#import <Foundation/Foundation.h>
#import <dispatch/dispatch.h>
#import <dlfcn.h>

#include "QiyuMediaRemote.h"

typedef void (*MRGetInfoFn)(dispatch_queue_t, void (^)(CFDictionaryRef));
typedef void (*MRGetBoolFn)(dispatch_queue_t, void (^)(Boolean));
typedef void (*MRGetPidFn)(dispatch_queue_t, void (^)(int));
typedef Boolean (*MRSendCommandFn)(int, CFDictionaryRef);

static void *QiyuMediaRemoteHandle(void) {
    static void *handle = NULL;
    static dispatch_once_t once;
    dispatch_once(&once, ^{
        handle = dlopen("/System/Library/PrivateFrameworks/MediaRemote.framework/MediaRemote", RTLD_LAZY);
    });
    return handle;
}

static NSString *QiyuStringValue(NSDictionary *info, NSString *key) {
    id value = info[key];
    return [value isKindOfClass:[NSString class]] ? value : @"";
}

static double QiyuDoubleValue(NSDictionary *info, NSString *key) {
    id value = info[key];
    return [value respondsToSelector:@selector(doubleValue)] ? [value doubleValue] : 0.0;
}

void qiyu_media_remote_fetch(void *context, QiyuMediaRemoteCallback callback) {
    if (!callback) return;
    void *handle = QiyuMediaRemoteHandle();
    MRGetInfoFn getInfo = handle ? (MRGetInfoFn)dlsym(handle, "MRMediaRemoteGetNowPlayingInfo") : NULL;
    MRGetBoolFn getPlaying = handle ? (MRGetBoolFn)dlsym(handle, "MRMediaRemoteGetNowPlayingApplicationIsPlaying") : NULL;
    MRGetPidFn getPid = handle ? (MRGetPidFn)dlsym(handle, "MRMediaRemoteGetNowPlayingApplicationPID") : NULL;
    if (!getInfo) {
        callback(context, "null");
        return;
    }

    dispatch_group_t group = dispatch_group_create();
    dispatch_queue_t queue = dispatch_get_global_queue(QOS_CLASS_USER_INITIATED, 0);
    __block NSDictionary *nowPlaying = nil;
    __block Boolean isPlaying = false;
    __block int pid = 0;

    dispatch_group_enter(group);
    getInfo(queue, ^(CFDictionaryRef dictionary) {
        if (dictionary) nowPlaying = CFBridgingRelease(dictionary);
        dispatch_group_leave(group);
    });
    if (getPlaying) {
        dispatch_group_enter(group);
        getPlaying(queue, ^(Boolean playing) {
            isPlaying = playing;
            dispatch_group_leave(group);
        });
    }
    if (getPid) {
        dispatch_group_enter(group);
        getPid(queue, ^(int processIdentifier) {
            pid = processIdentifier;
            dispatch_group_leave(group);
        });
    }

    dispatch_queue_t completionQueue = dispatch_queue_create("io.qiyu.mediaremote.completion", DISPATCH_QUEUE_SERIAL);
    __block BOOL completed = NO;
    dispatch_group_notify(group, completionQueue, ^{
        if (completed) return;
        completed = YES;
        if (!nowPlaying || nowPlaying.count == 0) {
            callback(context, "null");
            return;
        }
        NSRunningApplication *application = pid > 0
            ? [NSRunningApplication runningApplicationWithProcessIdentifier:pid]
            : nil;
        NSString *source = application.localizedName ?: @"System Media";
        NSString *bundle = application.bundleIdentifier ?: @"system-media";
        NSNumber *playbackRate = nowPlaying[@"kMRMediaRemoteNowPlayingInfoPlaybackRate"];
        bool playing = isPlaying || playbackRate.doubleValue > 0.01;
        NSString *artworkPath = @"";
        NSData *artwork = nowPlaying[@"kMRMediaRemoteNowPlayingInfoArtworkData"];
        if ([artwork isKindOfClass:[NSData class]] && artwork.length > 0) {
            NSString *name = [NSString stringWithFormat:@"qiyu-media-artwork-%lu.img", (unsigned long)artwork.hash];
            NSString *path = [NSTemporaryDirectory() stringByAppendingPathComponent:name];
            if ([artwork writeToFile:path atomically:YES]) artworkPath = path;
        }
        NSDictionary *output = @{
            @"id": [NSString stringWithFormat:@"%@:%d", bundle, pid],
            @"source": source,
            @"title": QiyuStringValue(nowPlaying, @"kMRMediaRemoteNowPlayingInfoTitle"),
            @"artist": QiyuStringValue(nowPlaying, @"kMRMediaRemoteNowPlayingInfoArtist"),
            @"album": QiyuStringValue(nowPlaying, @"kMRMediaRemoteNowPlayingInfoAlbum"),
            @"durationMs": @(QiyuDoubleValue(nowPlaying, @"kMRMediaRemoteNowPlayingInfoDuration") * 1000.0),
            @"positionMs": @(QiyuDoubleValue(nowPlaying, @"kMRMediaRemoteNowPlayingInfoElapsedTime") * 1000.0),
            @"state": playing ? @"playing" : @"paused",
            @"canPrevious": @YES,
            @"canNext": @YES,
            @"artworkPath": artworkPath,
        };
        NSData *json = [NSJSONSerialization dataWithJSONObject:output options:0 error:nil];
        callback(context, json ? [[NSString alloc] initWithData:json encoding:NSUTF8StringEncoding].UTF8String : "null");
    });
    dispatch_after(dispatch_time(DISPATCH_TIME_NOW, (int64_t)(1.0 * NSEC_PER_SEC)), completionQueue, ^{
        if (!completed) {
            completed = YES;
            callback(context, "null");
        }
    });
}

int qiyu_media_remote_command(int command, double position_seconds) {
    void *handle = QiyuMediaRemoteHandle();
    MRSendCommandFn send = handle ? (MRSendCommandFn)dlsym(handle, "MRMediaRemoteSendCommand") : NULL;
    if (!send) return 0;
    NSDictionary *options = command == 15
        ? @{@"kMRMediaRemoteOptionPlaybackPosition": @(position_seconds)}
        : nil;
    return send(command, (__bridge CFDictionaryRef)options) ? 1 : 0;
}
