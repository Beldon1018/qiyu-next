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
        .executableTarget(
            name: "QiyuApp",
            dependencies: ["CQiyuFFI"],
            path: "Sources/QiyuApp",
            resources: [.process("Resources")],
            linkerSettings: [
                .unsafeFlags(["-L", "Vendor/QiyuCore", "-lqiyu_ffi"])
            ]
        )
    ],
    swiftLanguageModes: [.v5]
)
