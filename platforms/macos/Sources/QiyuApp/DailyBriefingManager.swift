import EventKit
import Foundation

struct QiyuWeatherHour: Codable, Equatable {
    let time: String
    let temperatureC: Double
    let weatherCode: UInt32
}

struct QiyuWeatherSnapshot: Codable, Equatable {
    let location: String
    let temperatureC: Double
    let apparentC: Double
    let humidity: Double
    let windKph: Double
    let highC: Double
    let lowC: Double
    let weatherCode: UInt32
    let hourly: [QiyuWeatherHour]
}

struct QiyuCalendarEntry: Codable, Equatable {
    let id: String
    let title: String
    let timeLabel: String
    let allDay: Bool
}

struct QiyuCalendarSnapshot: Codable, Equatable {
    let authorized: Bool
    let entries: [QiyuCalendarEntry]
}

struct QiyuDailySnapshot: Codable, Equatable {
    let weather: QiyuWeatherSnapshot?
    let calendar: QiyuCalendarSnapshot

    var jsonString: String? {
        guard let data = try? JSONEncoder().encode(self) else { return nil }
        return String(data: data, encoding: .utf8)
    }
}

final class DailyBriefingManager {
    private struct GeocodeResponse: Decodable {
        let results: [GeocodeResult]?
    }

    private struct GeocodeResult: Decodable {
        let name: String
        let latitude: Double
        let longitude: Double
        let country: String?
    }

    private struct ForecastResponse: Decodable {
        let current: Current
        let hourly: Hourly
        let daily: Daily
    }

    private struct Current: Decodable {
        let time: String
        let temperature2m: Double
        let apparentTemperature: Double
        let relativeHumidity2m: Double
        let weatherCode: UInt32
        let windSpeed10m: Double

        enum CodingKeys: String, CodingKey {
            case time
            case temperature2m = "temperature_2m"
            case apparentTemperature = "apparent_temperature"
            case relativeHumidity2m = "relative_humidity_2m"
            case weatherCode = "weather_code"
            case windSpeed10m = "wind_speed_10m"
        }
    }

    private struct Hourly: Decodable {
        let time: [String]
        let temperature2m: [Double]
        let weatherCode: [UInt32]

        enum CodingKeys: String, CodingKey {
            case time
            case temperature2m = "temperature_2m"
            case weatherCode = "weather_code"
        }
    }

    private struct Daily: Decodable {
        let temperature2mMax: [Double]
        let temperature2mMin: [Double]

        enum CodingKeys: String, CodingKey {
            case temperature2mMax = "temperature_2m_max"
            case temperature2mMin = "temperature_2m_min"
        }
    }

    private var timer: Timer?
    private var weather: QiyuWeatherSnapshot?
    private var calendar = QiyuCalendarSnapshot(authorized: false, entries: [])
    private var lastPublished: QiyuDailySnapshot?
    private var hasPublished = false
    private var weatherRequest: URLSessionDataTask?
    private var lastCity = ""
    private let eventStore = EKEventStore()
    var onChange: ((QiyuDailySnapshot) -> Void)?

    func start() {
        stop()
        refresh()
        let timer = Timer(timeInterval: 300, repeats: true) { [weak self] _ in
            self?.refresh()
        }
        self.timer = timer
        RunLoop.main.add(timer, forMode: .common)
    }

    func stop() {
        timer?.invalidate()
        timer = nil
        weatherRequest?.cancel()
        weatherRequest = nil
    }

    func settingsDidChange(calendarUserInitiated: Bool = false) {
        if QiyuSettingsStore.weatherCity != lastCity {
            fetchWeather()
        }
        if QiyuSettingsStore.calendarEnabled {
            if calendarUserInitiated {
                requestCalendarAccess()
            } else {
                observeCalendarAccess()
            }
        } else {
            calendar = QiyuCalendarSnapshot(authorized: false, entries: [])
            publish()
        }
    }

    private func requestCalendarAccess() {
        QiyuPermissionCenter.shared.requestIfNeeded(.calendar) { [weak self] status in
            DispatchQueue.main.async {
                guard let self else { return }
                if status == .authorized {
                    self.readCalendar()
                } else {
                    self.calendar = QiyuCalendarSnapshot(authorized: false, entries: [])
                    self.publish()
                }
            }
        }
    }

    private func observeCalendarAccess() {
        QiyuPermissionCenter.shared.status(for: .calendar) { [weak self] status in
            DispatchQueue.main.async {
                guard let self else { return }
                if status == .authorized {
                    self.readCalendar()
                } else {
                    self.calendar = QiyuCalendarSnapshot(authorized: false, entries: [])
                    self.publish()
                }
            }
        }
    }

    private func refresh() {
        fetchWeather()
        if QiyuSettingsStore.calendarEnabled {
            // Periodic refreshes only observe an already-granted capability.
            // They never trigger a prompt or open System Settings.
            observeCalendarAccess()
        } else {
            calendar = QiyuCalendarSnapshot(authorized: false, entries: [])
            publish()
        }
    }

    private func fetchWeather() {
        weatherRequest?.cancel()
        lastCity = QiyuSettingsStore.weatherCity
        let city = lastCity
        guard var geocode = URLComponents(string: "https://geocoding-api.open-meteo.com/v1/search") else {
            return
        }
        geocode.queryItems = [
            URLQueryItem(name: "name", value: city),
            URLQueryItem(name: "count", value: "1"),
            URLQueryItem(name: "language", value: QiyuLocale.current == .zhCn ? "zh" : "en"),
            URLQueryItem(name: "format", value: "json"),
        ]
        guard let geocodeURL = geocode.url,
              let request = QiyuNetworkPolicy.request(
                url: geocodeURL,
                purpose: .weather,
                timeout: 12
              ) else { return }
        weatherRequest = QiyuNetworkPolicy.session.dataTask(with: request) { [weak self] data, response, error in
            guard let self else { return }
            if let error {
                Self.appendDebug("GEOCODE_ERROR \(error.localizedDescription)\n")
                return
            }
            guard let data,
                  let http = response as? HTTPURLResponse,
                  (200..<300).contains(http.statusCode),
                  QiyuNetworkPolicy.allows(http.url ?? geocodeURL, purpose: .weather),
                  let response = try? JSONDecoder().decode(GeocodeResponse.self, from: data),
                  let result = response.results?.first else {
                Self.appendDebug("GEOCODE_DECODE_FAILED\n")
                return
            }
            var forecast = URLComponents(string: "https://api.open-meteo.com/v1/forecast")
            forecast?.queryItems = [
                URLQueryItem(name: "latitude", value: String(result.latitude)),
                URLQueryItem(name: "longitude", value: String(result.longitude)),
                URLQueryItem(name: "current", value: "temperature_2m,apparent_temperature,relative_humidity_2m,weather_code,wind_speed_10m"),
                URLQueryItem(name: "hourly", value: "temperature_2m,weather_code"),
                URLQueryItem(name: "daily", value: "temperature_2m_max,temperature_2m_min"),
                URLQueryItem(name: "timezone", value: "auto"),
                URLQueryItem(name: "forecast_days", value: "2"),
            ]
            guard let forecastURL = forecast?.url,
                  let request = QiyuNetworkPolicy.request(
                    url: forecastURL,
                    purpose: .weather,
                    timeout: 12
                  ) else { return }
            QiyuNetworkPolicy.session.dataTask(with: request) { [weak self] data, response, error in
                guard let self else { return }
                if let error {
                    Self.appendDebug("FORECAST_ERROR \(error.localizedDescription)\n")
                    return
                }
                guard let data,
                      let http = response as? HTTPURLResponse,
                      (200..<300).contains(http.statusCode),
                      QiyuNetworkPolicy.allows(http.url ?? forecastURL, purpose: .weather),
                      let decoded = try? JSONDecoder().decode(ForecastResponse.self, from: data),
                      let high = decoded.daily.temperature2mMax.first,
                      let low = decoded.daily.temperature2mMin.first else {
                    Self.appendDebug("FORECAST_DECODE_FAILED\n")
                    return
                }
                let nowFormatter = DateFormatter()
                nowFormatter.dateFormat = "yyyy-MM-dd'T'HH:00"
                let nowHour = nowFormatter.string(from: Date())
                let hourly = zip(decoded.hourly.time, zip(decoded.hourly.temperature2m, decoded.hourly.weatherCode))
                    .filter { $0.0 >= nowHour }
                    .prefix(5)
                    .map { value in
                        let time = String(value.0.suffix(5))
                        return QiyuWeatherHour(
                            time: time,
                            temperatureC: value.1.0,
                            weatherCode: value.1.1
                        )
                    }
                let location = result.country.map { "\(result.name), \($0)" } ?? result.name
                let snapshot = QiyuWeatherSnapshot(
                    location: location,
                    temperatureC: decoded.current.temperature2m,
                    apparentC: decoded.current.apparentTemperature,
                    humidity: decoded.current.relativeHumidity2m,
                    windKph: decoded.current.windSpeed10m,
                    highC: high,
                    lowC: low,
                    weatherCode: decoded.current.weatherCode,
                    hourly: Array(hourly)
                )
                DispatchQueue.main.async {
                    guard self.lastCity == city else { return }
                    self.weather = snapshot
                    self.publish()
                }
            }.resume()
        }
        weatherRequest?.resume()
    }

    private func readCalendar() {
        DispatchQueue.global(qos: .utility).async { [weak self] in
            guard let self else { return }
            let start = Date()
            let end = Calendar.current.date(byAdding: .day, value: 7, to: start) ?? start
            let predicate = self.eventStore.predicateForEvents(
                withStart: start,
                end: end,
                calendars: nil
            )
            let events = self.eventStore.events(matching: predicate)
                .sorted { $0.startDate < $1.startDate }
                .prefix(6)
                .map { event -> QiyuCalendarEntry in
                    let time: String
                    if event.isAllDay {
                        time = QiyuLocale.current == .zhCn ? "全天" : "All day"
                    } else {
                        let formatter = DateFormatter()
                        formatter.locale = Locale(identifier: QiyuLocale.current == .zhCn ? "zh_CN" : "en_US")
                        formatter.dateFormat = "HH:mm"
                        time = formatter.string(from: event.startDate)
                    }
                    return QiyuCalendarEntry(
                        id: event.eventIdentifier ?? UUID().uuidString,
                        title: event.title ?? (QiyuLocale.current == .zhCn ? "未命名日程" : "Untitled event"),
                        timeLabel: time,
                        allDay: event.isAllDay
                    )
                }
            DispatchQueue.main.async {
                self.calendar = QiyuCalendarSnapshot(
                    authorized: true,
                    entries: Array(events)
                )
                self.publish()
            }
        }
    }

    private func publish() {
        let snapshot = QiyuDailySnapshot(weather: weather, calendar: calendar)
        guard !hasPublished || lastPublished != snapshot else { return }
        hasPublished = true
        lastPublished = snapshot
        if ProcessInfo.processInfo.environment["QIYU_DAILY_DEBUG"] == "1" {
            Self.appendDebug(
                "QIYU_DAILY weather=\(weather != nil) hours=\(weather?.hourly.count ?? 0) " +
                    "calendar=\(calendar.authorized) events=\(calendar.entries.count)\n"
            )
        }
        onChange?(snapshot)
    }

    private static func appendDebug(_ text: String) {
        let path = "/tmp/qiyu-daily-debug.log"
        if !FileManager.default.fileExists(atPath: path) {
            FileManager.default.createFile(atPath: path, contents: nil)
        }
        guard let handle = FileHandle(forWritingAtPath: path) else { return }
        handle.seekToEndOfFile()
        handle.write(Data(text.utf8))
        try? handle.close()
    }
}
