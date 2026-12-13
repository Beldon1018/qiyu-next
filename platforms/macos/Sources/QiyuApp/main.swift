import AppKit

if ProcessInfo.processInfo.environment["QIYU_DIAGNOSTICS_SMOKE"] == "1" {
    _ = NSApplication.shared
    let success = QiyuDiagnosticsService.smokeTest() && QiyuDebugLog.smokeTest()
    print(success ? "QIYU_DIAGNOSTICS_SMOKE_OK" : "QIYU_DIAGNOSTICS_SMOKE_FAIL")
    exit(success ? 0 : 1)
}

if ProcessInfo.processInfo.environment["QIYU_NETWORK_SMOKE"] == "1" {
    let success = QiyuNetworkPolicy.smokeTest()
    print(success ? "QIYU_NETWORK_SMOKE_OK" : "QIYU_NETWORK_SMOKE_FAIL")
    exit(success ? 0 : 1)
}

if ProcessInfo.processInfo.environment["QIYU_STORAGE_SMOKE"] == "1" {
    let success = (try? StorageSmoke.run()) == true
    print(success ? "QIYU_STORAGE_SMOKE_OK" : "QIYU_STORAGE_SMOKE_FAIL")
    exit(success ? 0 : 1)
}

if ProcessInfo.processInfo.environment["QIYU_MEDIA_TRANSPORT_SMOKE"] == "1" {
    _ = NSApplication.shared
    let success = MediaSessionManager.liveTransportSmokeTest()
    print(success ? "QIYU_MEDIA_TRANSPORT_SMOKE_OK" : "QIYU_MEDIA_TRANSPORT_SMOKE_FAIL")
    exit(success ? 0 : 1)
}

if ProcessInfo.processInfo.environment["QIYU_MEDIA_SEEK_SMOKE"] == "1" {
    _ = NSApplication.shared
    let success = MediaSessionManager.liveSeekSmokeTest()
    print(success ? "QIYU_MEDIA_SEEK_SMOKE_OK" : "QIYU_MEDIA_SEEK_SMOKE_FAIL")
    exit(success ? 0 : 1)
}

if ProcessInfo.processInfo.environment["QIYU_SODA_AX_SMOKE"] == "1" {
    let success = SodaAccessibilityAdapter.smokeTest()
    print(success ? "QIYU_SODA_AX_SMOKE_OK" : "QIYU_SODA_AX_SMOKE_FAIL")
    exit(success ? 0 : 1)
}

if ProcessInfo.processInfo.environment["QIYU_LAUNCH_RECOVERY_SMOKE"] == "1" {
    let success = QiyuLaunchRecovery.smokeTest()
    print(success ? "QIYU_LAUNCH_RECOVERY_SMOKE_OK" : "QIYU_LAUNCH_RECOVERY_SMOKE_FAIL")
    exit(success ? 0 : 1)
}

let application = NSApplication.shared
let delegate = AppDelegate()
application.delegate = delegate
application.setActivationPolicy(.accessory)
application.run()
