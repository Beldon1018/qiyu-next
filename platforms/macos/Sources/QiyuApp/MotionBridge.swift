import CQiyuFFI
import Foundation

enum MotionBridge {
    static func barHeight(index: UInt32, seconds: TimeInterval) -> CGFloat {
        CGFloat(qiyu_music_bar_height(index, seconds))
    }

    static func value(
        start: CGFloat,
        target: CGFloat,
        elapsed: TimeInterval,
        duration: TimeInterval,
        easing: UInt32,
        reduceMotion: Bool
    ) -> CGFloat {
        let sampled = qiyu_motion_value(
            Float(start),
            Float(target),
            elapsed * 1000.0,
            duration * 1000.0,
            easing,
            Float(QiyuTokens.springStiffness),
            reduceMotion ? 1 : 0
        )
        return CGFloat(sampled)
    }

    static func retargetDuration(
        baseMs: Double,
        current: CGFloat,
        target: CGFloat
    ) -> TimeInterval {
        let milliseconds = qiyu_motion_retarget_duration(
            baseMs,
            QiyuTokens.minimumInterruptMs,
            Float(current),
            Float(target)
        )
        return milliseconds / 1000.0
    }
}
