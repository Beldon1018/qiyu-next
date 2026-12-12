import Darwin
import Foundation
import IOKit

struct QiyuTelemetrySnapshot: Codable, Equatable {
    let cpuPercent: Double?
    let gpuPercent: Double?
    let memoryUsedBytes: UInt64
    let memoryTotalBytes: UInt64
    let networkRxBps: Double
    let networkTxBps: Double
    let temperatureC: Double?
    let dateLabel: String
    let lunarLabel: String
    let solarTerm: String

    var jsonString: String? {
        guard let data = try? JSONEncoder().encode(self) else { return nil }
        return String(data: data, encoding: .utf8)
    }
}

final class SystemTelemetryManager {
    private struct CPUTicks {
        let user: UInt32
        let system: UInt32
        let nice: UInt32
        let idle: UInt32
    }

    private struct NetworkTotals {
        let received: UInt64
        let sent: UInt64
        let at: Date
    }

    private var timer: Timer?
    private var refreshing = false
    private var previousCPU: CPUTicks?
    private var previousNetwork: NetworkTotals?
    private var lastPublished: QiyuTelemetrySnapshot?
    private var hasPublished = false
    var onChange: ((QiyuTelemetrySnapshot) -> Void)?

    func start() {
        stop()
        refresh()
        let timer = Timer(timeInterval: 2.0, repeats: true) { [weak self] _ in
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
            guard let self else { return }
            let snapshot = self.makeSnapshot()
            DispatchQueue.main.async {
                self.refreshing = false
                guard let snapshot else { return }
                if !self.hasPublished || self.lastPublished != snapshot {
                    self.hasPublished = true
                    self.lastPublished = snapshot
                    if ProcessInfo.processInfo.environment["QIYU_TELEMETRY_DEBUG"] == "1" {
                        Self.appendDebug(snapshot)
                    }
                    self.onChange?(snapshot)
                }
            }
        }
    }

    private func makeSnapshot() -> QiyuTelemetrySnapshot? {
        let now = Date()
        let cpu = cpuPercent()
        let gpu = gpuStatistics()
        let memory = memoryUsage()
        let network = networkRates(now: now)
        let labels = temporalLabels(now: now)
        return QiyuTelemetrySnapshot(
            cpuPercent: cpu,
            gpuPercent: gpu.usage,
            memoryUsedBytes: memory.used,
            memoryTotalBytes: memory.total,
            networkRxBps: network.rx,
            networkTxBps: network.tx,
            temperatureC: gpu.temperature,
            dateLabel: labels.date,
            lunarLabel: labels.lunar,
            solarTerm: labels.solarTerm
        )
    }

    private func cpuPercent() -> Double? {
        guard let current = cpuTicks() else { return nil }
        defer { previousCPU = current }
        guard let previous = previousCPU else { return nil }
        let user = current.user &- previous.user
        let system = current.system &- previous.system
        let nice = current.nice &- previous.nice
        let idle = current.idle &- previous.idle
        let total = Double(user + system + nice + idle)
        guard total > 0 else { return nil }
        return min(100, max(0, Double(user + system + nice) / total * 100.0))
    }

    private func cpuTicks() -> CPUTicks? {
        var info = host_cpu_load_info()
        var count = mach_msg_type_number_t(
            MemoryLayout<host_cpu_load_info_data_t>.size / MemoryLayout<integer_t>.size
        )
        let result = withUnsafeMutablePointer(to: &info) { pointer in
            pointer.withMemoryRebound(to: integer_t.self, capacity: Int(count)) { values in
                host_statistics(mach_host_self(), HOST_CPU_LOAD_INFO, values, &count)
            }
        }
        guard result == KERN_SUCCESS else { return nil }
        return CPUTicks(
            user: info.cpu_ticks.0,
            system: info.cpu_ticks.1,
            nice: info.cpu_ticks.3,
            idle: info.cpu_ticks.2
        )
    }

    private func memoryUsage() -> (used: UInt64, total: UInt64) {
        var statistics = vm_statistics64()
        var count = mach_msg_type_number_t(
            MemoryLayout<vm_statistics64_data_t>.size / MemoryLayout<integer_t>.size
        )
        let result = withUnsafeMutablePointer(to: &statistics) { pointer in
            pointer.withMemoryRebound(to: integer_t.self, capacity: Int(count)) { values in
                host_statistics64(mach_host_self(), HOST_VM_INFO64, values, &count)
            }
        }
        let total = ProcessInfo.processInfo.physicalMemory
        guard result == KERN_SUCCESS else { return (0, total) }
        let pages = UInt64(statistics.active_count) +
            UInt64(statistics.wire_count) +
            UInt64(statistics.compressor_page_count)
        return (pages * UInt64(vm_kernel_page_size), total)
    }

    private func networkRates(now: Date) -> (rx: Double, tx: Double) {
        let totals = networkTotals()
        defer { previousNetwork = NetworkTotals(received: totals.0, sent: totals.1, at: now) }
        guard let previous = previousNetwork else { return (0, 0) }
        let elapsed = max(0.001, now.timeIntervalSince(previous.at))
        let received = totals.0 >= previous.received ? totals.0 - previous.received : 0
        let sent = totals.1 >= previous.sent ? totals.1 - previous.sent : 0
        return (Double(received) / elapsed, Double(sent) / elapsed)
    }

    private func networkTotals() -> (UInt64, UInt64) {
        var address: UnsafeMutablePointer<ifaddrs>?
        guard getifaddrs(&address) == 0, let first = address else { return (0, 0) }
        defer { freeifaddrs(address) }
        var received: UInt64 = 0
        var sent: UInt64 = 0
        var pointer: UnsafeMutablePointer<ifaddrs>? = first
        while let entry = pointer {
            let item = entry.pointee
            if let socket = item.ifa_addr,
               socket.pointee.sa_family == UInt8(AF_LINK),
               let data = item.ifa_data {
                let name = String(cString: item.ifa_name)
                if !name.hasPrefix("lo") {
                    let interface = data.assumingMemoryBound(to: if_data.self).pointee
                    received &+= UInt64(interface.ifi_ibytes)
                    sent &+= UInt64(interface.ifi_obytes)
                }
            }
            pointer = item.ifa_next
        }
        return (received, sent)
    }

    private func gpuStatistics() -> (usage: Double?, temperature: Double?) {
        let matching = IOServiceMatching("IOAccelerator")
        var iterator: io_iterator_t = 0
        guard IOServiceGetMatchingServices(kIOMainPortDefault, matching, &iterator) == kIOReturnSuccess else {
            return (nil, nil)
        }
        defer { IOObjectRelease(iterator) }
        var usage: Double?
        var temperature: Double?
        while true {
            let service = IOIteratorNext(iterator)
            if service == 0 { break }
            defer { IOObjectRelease(service) }
            var properties: Unmanaged<CFMutableDictionary>?
            guard IORegistryEntryCreateCFProperties(
                service,
                &properties,
                kCFAllocatorDefault,
                0
            ) == kIOReturnSuccess,
                let dictionary = properties?.takeRetainedValue() as? [String: Any],
                let performance = dictionary["PerformanceStatistics"] as? [String: Any] else {
                continue
            }
            let values = [
                performance["Device Utilization %"],
                performance["GPU Activity(%)"],
                performance["Renderer Utilization %"],
                performance["Tiler Utilization %"],
            ]
            if let value = values.compactMap({ ($0 as? NSNumber)?.doubleValue }).max() {
                usage = max(usage ?? 0, value)
            }
            if let value = performance["Temperature(C)"] as? NSNumber {
                temperature = value.doubleValue
            }
        }
        return (usage, temperature)
    }

    private func temporalLabels(now: Date) -> (date: String, lunar: String, solarTerm: String) {
        let chinese = QiyuLocale.current == .zhCn
        let formatter = DateFormatter()
        formatter.locale = Locale(identifier: chinese ? "zh_CN" : "en_US")
        formatter.dateFormat = chinese ? "M月d日 EEE" : "MMM d EEE"
        let date = formatter.string(from: now)

        var lunarCalendar = Calendar(identifier: .chinese)
        lunarCalendar.locale = Locale(identifier: chinese ? "zh_CN" : "en_US")
        let components = lunarCalendar.dateComponents([.month, .day], from: now)
        let lunar: String
        if let month = components.month, let day = components.day {
            if chinese {
                lunar = "\(lunarMonthName(month))\(lunarDayName(day))"
            } else {
                lunar = "Lunar \(month)/\(day)"
            }
        } else {
            lunar = chinese ? "农历未知" : "Lunar unavailable"
        }
        return (date, lunar, solarTerm(now: now, chinese: chinese))
    }

    private func lunarMonthName(_ month: Int) -> String {
        let names = ["正月", "二月", "三月", "四月", "五月", "六月", "七月", "八月", "九月", "十月", "冬月", "腊月"]
        return names.indices.contains(month - 1) ? names[month - 1] : "\(month)月"
    }

    private func lunarDayName(_ day: Int) -> String {
        let names = [
            "初一", "初二", "初三", "初四", "初五", "初六", "初七", "初八", "初九", "初十",
            "十一", "十二", "十三", "十四", "十五", "十六", "十七", "十八", "十九", "二十",
            "廿一", "廿二", "廿三", "廿四", "廿五", "廿六", "廿七", "廿八", "廿九", "三十",
        ]
        return names.indices.contains(day - 1) ? names[day - 1] : "\(day)日"
    }

    private func solarTerm(now: Date, chinese: Bool) -> String {
        let minutes = [
            0.0, 21208, 42467, 63836, 85337, 107014, 128867, 150921, 173149, 195551,
            218072, 240693, 263343, 285989, 308563, 331033, 353350, 375494, 397447,
            419210, 440795, 462224, 483532, 504758,
        ]
        let names = chinese
            ? ["小寒", "大寒", "立春", "雨水", "惊蛰", "春分", "清明", "谷雨", "立夏", "小满", "芒种", "夏至", "小暑", "大暑", "立秋", "处暑", "白露", "秋分", "寒露", "霜降", "立冬", "小雪", "大雪", "冬至"]
            : ["Minor Cold", "Major Cold", "Start of Spring", "Rain Water", "Awakening", "Spring Equinox", "Clear and Bright", "Grain Rain", "Start of Summer", "Grain Full", "Grain in Ear", "Summer Solstice", "Minor Heat", "Major Heat", "Start of Autumn", "End of Heat", "White Dew", "Autumn Equinox", "Cold Dew", "Frost Descent", "Start of Winter", "Minor Snow", "Major Snow", "Winter Solstice"]
        var calendar = Calendar(identifier: .gregorian)
        calendar.timeZone = TimeZone(secondsFromGMT: 0)!
        let base = calendar.date(from: DateComponents(
            timeZone: TimeZone(secondsFromGMT: 0),
            year: 1900,
            month: 1,
            day: 6,
            hour: 2,
            minute: 5
        ))!
        let year = calendar.component(.year, from: now)
        var candidates: [(date: Date, name: String)] = []
        for candidateYear in [year - 1, year, year + 1] {
            for index in 0..<minutes.count {
                let offset = (
                    31_556_925_974.7 * Double(candidateYear - 1900) +
                    minutes[index] * 60_000
                ) / 1000
                candidates.append((base.addingTimeInterval(offset), names[index]))
            }
        }
        return candidates
            .filter { $0.date <= now }
            .max(by: { $0.date < $1.date })?
            .name ?? (chinese ? "节气未知" : "Solar term unavailable")
    }

    private static func appendDebug(_ snapshot: QiyuTelemetrySnapshot) {
        let text = String(
            format: "QIYU_TELEMETRY cpu=%@ gpu=%@ mem=%llu/%llu rx=%.0f tx=%.0f temp=%@\n",
            snapshot.cpuPercent.map { String(format: "%.1f", $0) } ?? "--",
            snapshot.gpuPercent.map { String(format: "%.1f", $0) } ?? "--",
            snapshot.memoryUsedBytes,
            snapshot.memoryTotalBytes,
            snapshot.networkRxBps,
            snapshot.networkTxBps,
            snapshot.temperatureC.map { String(format: "%.1f", $0) } ?? "--"
        )
        let path = "/tmp/qiyu-telemetry-debug.log"
        if !FileManager.default.fileExists(atPath: path) {
            FileManager.default.createFile(atPath: path, contents: nil)
        }
        guard let handle = FileHandle(forWritingAtPath: path) else { return }
        handle.seekToEndOfFile()
        handle.write(Data(text.utf8))
        try? handle.close()
    }
}
