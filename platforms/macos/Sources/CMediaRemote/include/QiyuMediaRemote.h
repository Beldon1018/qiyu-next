#ifndef QIYU_MEDIA_REMOTE_H
#define QIYU_MEDIA_REMOTE_H

#ifdef __cplusplus
extern "C" {
#endif

typedef void (*QiyuMediaRemoteCallback)(void *context, const char *json);

void qiyu_media_remote_fetch(void *context, QiyuMediaRemoteCallback callback);
int qiyu_media_remote_command(int command, double position_seconds);

#ifdef __cplusplus
}
#endif

#endif
