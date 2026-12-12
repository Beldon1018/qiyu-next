import AppKit
import Foundation

enum QiyuMotionPreferences {
    static var reduceMotion: Bool {
        if let override = environmentOverride {
            return override
        }
        switch QiyuSettingsStore.reduceMotionMode {
        case .on: return true
        case .off: return false
        case .automatic: break
        }
        return NSWorkspace.shared.accessibilityDisplayShouldReduceMotion
    }

    private static var environmentOverride: Bool? {
        guard let raw = ProcessInfo.processInfo.environment["QIYU_REDUCE_MOTION"] else {
            return nil
        }
        switch raw.lowercased() {
        case "1", "true", "yes", "on": return true
        case "0", "false", "no", "off": return false
        default: return nil
        }
    }
}
