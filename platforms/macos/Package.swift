// swift-tools-version: 6.0
import PackageDescription

let package = Package(
    name: "QiyuNext",
    platforms: [.macOS(.v13)],
    products: [
        .executable(name: "QiyuNext", targets: ["QiyuApp"])
    ],
    targets: [
        .target(
            name: "CQiyuFFI",
            path: "Sources/CQiyuFFI",
            publicHeadersPath: "include"
        ),
        .target(
            name: "CMediaRemote",
            path: "Sources/CMediaRemote",
            publicHeadersPath: "include",
            linkerSettings: [.linkedFramework("Foundation"), .linkedFramework("AppKit")]
        ),
        .executableTarget(
            name: "QiyuApp",
            dependencies: ["CQiyuFFI", "CMediaRemote"],
            path: "Sources/QiyuApp",
            resources: [.process("Resources")],
            linkerSettings: [
                .unsafeFlags(["-L", "Vendor/QiyuCore", "-lqiyu_ffi"]),
                .linkedLibrary("sqlite3"),
                .linkedFramework("EventKit"),
                .linkedFramework("UserNotifications"),
                .linkedFramework("Security")
            ]
        )
    ],
    swiftLanguageModes: [.v5]
)
