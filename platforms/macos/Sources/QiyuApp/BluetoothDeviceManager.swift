import AppKit
import Foundation

enum QiyuWirelessKind: String, Codable, Equatable {
    case headphones
    case earbuds
    case mouse
    case keyboard
    case speaker
    case other
}

struct QiyuBatteryPart: Codable, Equatable {
    let id: String
    let label: String
    let level: Int?
    let charging: Bool
}

struct QiyuWirelessDevice: Codable, Equatable {
    let id: String
    let name: String
    let kind: QiyuWirelessKind
    let connected: Bool
    let address: String?
    let batteryParts: [QiyuBatteryPart]
}

struct QiyuWirelessSnapshot: Codable, Equatable {
    let devices: [QiyuWirelessDevice]
    let bluetoothAvailable: Bool

    var jsonString: String? {
        guard let data = try? JSONEncoder().encode(self) else { return nil }
        return String(data: data, encoding: .utf8)
    }
}

final class BluetoothDeviceManager {
    private var timer: Timer?
    private var refreshing = false
    private var lastPublished: QiyuWirelessSnapshot?
    private var hasPublished = false
    var onChange: ((QiyuWirelessSnapshot) -> Void)?

    func start() {
        stop()
        refresh()
        let timer = Timer(timeInterval: 5.0, repeats: true) { [weak self] _ in
            self?.refresh()
        }
        self.timer = timer
        RunLoop.main.add(timer, forMode: .common)
    }

    func stop() {
        timer?.invalidate()
        timer = nil
    }

    private func refresh() {
        guard !refreshing else { return }
        refreshing = true
        DispatchQueue.global(qos: .utility).async { [weak self] in
            let snapshot = Self.readBluetoothData()
            DispatchQueue.main.async {
                guard let self else { return }
                self.refreshing = false
                guard let snapshot else { return }
                if !self.hasPublished || self.lastPublished != snapshot {
                    self.hasPublished = true
                    self.lastPublished = snapshot
                    if ProcessInfo.processInfo.environment["QIYU_WIRELESS_DEBUG"] == "1" {
                        Self.appendDebug(
                            "QIYU_WIRELESS devices=\(snapshot.devices.count) " +
                                "connected=\(snapshot.devices.filter(\.connected).count) " +
                                "available=\(snapshot.bluetoothAvailable)\n"
                        )
                    }
                    self.onChange?(snapshot)
                }
            }
        }
    }

    private static func readBluetoothData() -> QiyuWirelessSnapshot? {
        let process = Process()
        process.executableURL = URL(fileURLWithPath: "/usr/sbin/system_profiler")
        process.arguments = ["SPBluetoothDataType", "-json"]
        let pipe = Pipe()
        process.standardOutput = pipe
        process.standardError = Pipe()
        do {
            try process.run()
            process.waitUntilExit()
            guard process.terminationStatus == 0 else { return nil }
            let data = pipe.fileHandleForReading.readDataToEndOfFile()
            guard let root = try JSONSerialization.jsonObject(with: data) as? [String: Any],
                  let controllers = root["SPBluetoothDataType"] as? [[String: Any]] else {
                return nil
            }
            return parseControllers(controllers)
        } catch {
            return nil
        }
    }

    private static func parseControllers(_ controllers: [[String: Any]]) -> QiyuWirelessSnapshot {
        var available = false
        var devices: [QiyuWirelessDevice] = []
        for controller in controllers {
            if let properties = controller["controller_properties"] as? [String: Any],
               (properties["controller_state"] as? String) == "attrib_on" {
                available = true
            }
            devices += parseSection(controller["device_connected"], connected: true)
            devices += parseSection(controller["device_not_connected"], connected: false)
        }
        devices.sort {
            if $0.connected != $1.connected { return $0.connected }
            return $0.batteryParts.count > $1.batteryParts.count
        }
        return QiyuWirelessSnapshot(devices: devices, bluetoothAvailable: available)
    }

    static func smokeTest() -> Bool {
        let json = """
        {"SPBluetoothDataType":[{"controller_properties":{"controller_state":"attrib_on"},"device_connected":[{"AirPods Pro":{"device_address":"AA:BB:CC:DD:EE:FF","device_minorType":"Headphones","device_batteryLevelLeft":"82%","device_batteryLevelRight":"77%","device_batteryLevelCase":"61%"}}]}]}
        """
        guard let data = json.data(using: .utf8),
              let root = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
              let controllers = root["SPBluetoothDataType"] as? [[String: Any]] else {
            return false
        }
        let snapshot = parseControllers(controllers)
        guard let device = snapshot.devices.first, device.connected else { return false }
        return device.kind == .earbuds &&
            device.batteryParts.count == 3 &&
            device.batteryParts.contains { $0.id == "case" && $0.level == 61 }
    }

    private static func parseSection(_ raw: Any?, connected: Bool) -> [QiyuWirelessDevice] {
        guard let entries = raw as? [[String: Any]] else { return [] }
        return entries.flatMap { entry in
            entry.compactMap { name, value in
                guard let details = value as? [String: Any] else { return nil }
                let address = details["device_address"] as? String
                let minorType = (details["device_minorType"] as? String)?.lowercased() ?? ""
                let kind = deviceKind(name: name, minorType: minorType, details: details)
                let parts = batteryParts(details)
                return QiyuWirelessDevice(
                    id: address ?? "\(name)-\(connected ? "connected" : "known")",
                    name: name,
                    kind: kind,
                    connected: connected,
                    address: address,
                    batteryParts: parts
                )
            }
        }
    }

    private static func deviceKind(
        name: String,
        minorType: String,
        details: [String: Any]
    ) -> QiyuWirelessKind {
        let value = "\(name) \(minorType)".lowercased()
        let hasSeparateEarbuds = batteryParts(details).contains { $0.id == "left" } &&
            batteryParts(details).contains { $0.id == "right" }
        if value.contains("airpods") || hasSeparateEarbuds {
            return .earbuds
        }
        if value.contains("headphone") || value.contains("耳机") || value.contains("助听器") {
            return .headphones
        }
        if value.contains("mouse") || value.contains("鼠标") {
            return .mouse
        }
        if value.contains("keyboard") || value.contains("键盘") {
            return .keyboard
        }
        if value.contains("speaker") || value.contains("音箱") {
            return .speaker
        }
        return .other
    }

    private static func batteryParts(_ details: [String: Any]) -> [QiyuBatteryPart] {
        var parts: [QiyuBatteryPart] = []
        let keys = details.keys.filter { $0.lowercased().contains("battery") }
        for key in keys {
            guard let level = batteryLevel(details[key]) else { continue }
            let lower = key.lowercased()
            let id: String
            let label: String
            if lower.contains("left") {
                id = "left"
                label = "L"
            } else if lower.contains("right") {
                id = "right"
                label = "R"
            } else if lower.contains("case") {
                id = "case"
                label = "Case"
            } else {
                id = "overall"
                label = "Battery"
            }
            if parts.contains(where: { $0.id == id }) { continue }
            parts.append(QiyuBatteryPart(
                id: id,
                label: label,
                level: level,
                charging: false
            ))
        }
        let order = ["left": 0, "right": 1, "case": 2, "overall": 3]
        parts.sort { order[$0.id, default: 9] < order[$1.id, default: 9] }
        return parts
    }

    private static func batteryLevel(_ value: Any?) -> Int? {
        if let number = value as? NSNumber { return number.intValue.clamped(to: 0...100) }
        guard let string = value as? String else { return nil }
        let digits = string.filter(\.isNumber)
        guard let level = Int(digits) else { return nil }
        return min(100, max(0, level))
    }

    private static func appendDebug(_ text: String) {
        let path = "/tmp/qiyu-wireless-debug.log"
        if !FileManager.default.fileExists(atPath: path) {
            FileManager.default.createFile(atPath: path, contents: nil)
        }
        guard let handle = FileHandle(forWritingAtPath: path) else { return }
        handle.seekToEndOfFile()
        handle.write(Data(text.utf8))
        try? handle.close()
    }
}

private extension Int {
    func clamped(to range: ClosedRange<Int>) -> Int {
        Swift.min(range.upperBound, Swift.max(range.lowerBound, self))
    }
}
