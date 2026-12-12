import CQiyuFFI
import Foundation

enum SceneBridge {
    static func scene(
        _ mode: QiyuMode,
        dock: QiyuDock = .top,
        module: QiyuModule = .music,
        primaryActive: Bool = false,
        locale: QiyuLocale? = nil,
        preferences: QiyuModulePreferences? = nil
    ) -> QiyuScene {
        let raw: UnsafeMutablePointer<CChar>?
        if let preferencesJSON = (preferences ?? .standard).jsonString {
            raw = preferencesJSON.withCString {
                qiyu_scene_for_dock_module_configured_json(
                    mode.rawValue,
                    dock.rawValue,
                    module.rawValue,
                    primaryActive ? 1 : 0,
                    (locale ?? .current).rawValue,
                    $0
                )
            }
        } else {
            raw = qiyu_scene_for_dock_module_localized_json(
                mode.rawValue,
                dock.rawValue,
                module.rawValue,
                primaryActive ? 1 : 0,
                (locale ?? .current).rawValue
            )
        }
        guard let raw else {
            fatalError("configured module scene returned null")
        }
        defer { qiyu_string_free(raw) }
        let json = String(cString: raw)
        do {
            return try JSONDecoder().decode(QiyuScene.self, from: Data(json.utf8))
        } catch {
            fatalError("invalid scene from Rust: \(error)")
        }
    }

    static func glance(dock: QiyuDock, value: QiyuGlance) -> QiyuScene? {
        guard let data = try? JSONEncoder().encode(value) else { return nil }
        return snapshotScene(symbol: qiyu_glance_json, dock: dock,
                             snapshotJSON: String(decoding: data, as: UTF8.self), locale: nil)
    }

    static func mascot(
        dock: QiyuDock,
        expression: QiyuMascotExpression,
        seconds: TimeInterval
    ) -> QiyuScene {
        guard let raw = qiyu_mascot_scene_json(dock.rawValue, expression.rawValue, seconds) else {
            fatalError("qiyu_mascot_scene_json returned null")
        }
        defer { qiyu_string_free(raw) }
        let json = String(cString: raw)
        do {
            return try JSONDecoder().decode(QiyuScene.self, from: Data(json.utf8))
        } catch {
            fatalError("invalid mascot scene from Rust: \(error)")
        }
    }

    static func mediaScene(
        dock: QiyuDock,
        sessionJSON: String,
        locale: QiyuLocale? = nil,
        preferences: QiyuModulePreferences? = nil
    ) -> QiyuScene? {
        let preferencesJSON = (preferences ?? .standard).jsonString
        let scene: UnsafeMutablePointer<CChar>?
        if let preferencesJSON {
            scene = sessionJSON.withCString { session in
                preferencesJSON.withCString { prefs in
                    qiyu_media_scene_for_dock_configured_json(
                        dock.rawValue,
                        (locale ?? .current).rawValue,
                        session,
                        prefs
                    )
                }
            }
        } else {
            scene = sessionJSON.withCString {
                qiyu_media_scene_for_dock_json(
                    dock.rawValue,
                    (locale ?? .current).rawValue,
                    $0
                )
            }
        }
        guard let scene else { return nil }
        defer { qiyu_string_free(scene) }
        return try? JSONDecoder().decode(
            QiyuScene.self,
            from: Data(String(cString: scene).utf8)
        )
    }

    static func lyricsTimeline(_ lrc: String) -> [QiyuLyricsLine] {
        let pointer = lrc.withCString { qiyu_lyrics_timeline_json($0) }
        guard let pointer else { return [] }
        defer { qiyu_string_free(pointer) }
        return (try? JSONDecoder().decode(
            [QiyuLyricsLine].self,
            from: Data(String(cString: pointer).utf8)
        )) ?? []
    }

    static func notificationScene(
        dock: QiyuDock,
        snapshotJSON: String,
        locale: QiyuLocale? = nil
    ) -> QiyuScene? {
        let scene = snapshotJSON.withCString {
            qiyu_notification_scene_for_dock_json(
                dock.rawValue,
                (locale ?? .current).rawValue,
                $0
            )
        }
        guard let scene else { return nil }
        defer { qiyu_string_free(scene) }
        return try? JSONDecoder().decode(
            QiyuScene.self,
            from: Data(String(cString: scene).utf8)
        )
    }

    static func wirelessScene(
        dock: QiyuDock,
        snapshotJSON: String,
        locale: QiyuLocale? = nil
    ) -> QiyuScene? {
        let scene = snapshotJSON.withCString {
            qiyu_wireless_scene_for_dock_json(
                dock.rawValue,
                (locale ?? .current).rawValue,
                $0
            )
        }
        guard let scene else { return nil }
        defer { qiyu_string_free(scene) }
        return try? JSONDecoder().decode(
            QiyuScene.self,
            from: Data(String(cString: scene).utf8)
        )
    }

    static func telemetryScene(
        dock: QiyuDock,
        snapshotJSON: String,
        locale: QiyuLocale? = nil
    ) -> QiyuScene? {
        let scene = snapshotJSON.withCString {
            qiyu_telemetry_scene_for_dock_json(
                dock.rawValue,
                (locale ?? .current).rawValue,
                $0
            )
        }
        guard let scene else { return nil }
        defer { qiyu_string_free(scene) }
        return try? JSONDecoder().decode(
            QiyuScene.self,
            from: Data(String(cString: scene).utf8)
        )
    }

    static func temporalScene(
        dock: QiyuDock,
        snapshotJSON: String,
        locale: QiyuLocale? = nil
    ) -> QiyuScene? {
        let scene = snapshotJSON.withCString {
            qiyu_temporal_scene_for_dock_json(
                dock.rawValue,
                (locale ?? .current).rawValue,
                $0
            )
        }
        guard let scene else { return nil }
        defer { qiyu_string_free(scene) }
        return try? JSONDecoder().decode(
            QiyuScene.self,
            from: Data(String(cString: scene).utf8)
        )
    }

    static func todayScene(
        dock: QiyuDock,
        snapshotJSON: String,
        locale: QiyuLocale? = nil
    ) -> QiyuScene? {
        let scene = snapshotJSON.withCString {
            qiyu_today_scene_for_dock_json(
                dock.rawValue,
                (locale ?? .current).rawValue,
                $0
            )
        }
        guard let scene else { return nil }
        defer { qiyu_string_free(scene) }
        return try? JSONDecoder().decode(
            QiyuScene.self,
            from: Data(String(cString: scene).utf8)
        )
    }

    static func tasksScene(
        dock: QiyuDock,
        snapshotJSON: String,
        locale: QiyuLocale? = nil
    ) -> QiyuScene? {
        snapshotScene(
            symbol: qiyu_tasks_scene_for_dock_json,
            dock: dock,
            snapshotJSON: snapshotJSON,
            locale: locale
        )
    }

    static func focusScene(
        dock: QiyuDock,
        snapshotJSON: String,
        locale: QiyuLocale? = nil
    ) -> QiyuScene? {
        snapshotScene(
            symbol: qiyu_focus_scene_for_dock_json,
            dock: dock,
            snapshotJSON: snapshotJSON,
            locale: locale
        )
    }

    private static func snapshotScene(
        symbol: (UInt32, UInt32, UnsafePointer<CChar>) -> UnsafeMutablePointer<CChar>?,
        dock: QiyuDock,
        snapshotJSON: String,
        locale: QiyuLocale?
    ) -> QiyuScene? {
        let scene = snapshotJSON.withCString {
            symbol(dock.rawValue, (locale ?? .current).rawValue, $0)
        }
        guard let scene else { return nil }
        defer { qiyu_string_free(scene) }
        return try? JSONDecoder().decode(
            QiyuScene.self,
            from: Data(String(cString: scene).utf8)
        )
    }

    static func shelfScene(
        dock: QiyuDock,
        snapshotJSON: String,
        locale: QiyuLocale? = nil
    ) -> QiyuScene? {
        let scene = snapshotJSON.withCString {
            qiyu_shelf_scene_for_dock_json(
                dock.rawValue,
                (locale ?? .current).rawValue,
                $0
            )
        }
        guard let scene else { return nil }
        defer { qiyu_string_free(scene) }
        return try? JSONDecoder().decode(
            QiyuScene.self,
            from: Data(String(cString: scene).utf8)
        )
    }

    static func mailFetch(configJSON: String) -> QiyuMailFetchResponse? {
        let pointer = configJSON.withCString { qiyu_mail_fetch_json($0) }
        guard let pointer else { return nil }
        defer { qiyu_string_free(pointer) }
        return try? JSONDecoder().decode(
            QiyuMailFetchResponse.self,
            from: Data(String(cString: pointer).utf8)
        )
    }

    static func mailScene(
        dock: QiyuDock,
        snapshotJSON: String,
        locale: QiyuLocale? = nil
    ) -> QiyuScene? {
        let scene = snapshotJSON.withCString {
            qiyu_mail_scene_for_dock_json(
                dock.rawValue,
                (locale ?? .current).rawValue,
                $0
            )
        }
        guard let scene else { return nil }
        defer { qiyu_string_free(scene) }
        return try? JSONDecoder().decode(
            QiyuScene.self,
            from: Data(String(cString: scene).utf8)
        )
    }

    static var abiVersion: UInt32 {
        qiyu_abi_version()
    }
}
