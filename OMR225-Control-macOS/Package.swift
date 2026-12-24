// swift-tools-version: 5.9

import PackageDescription

let package = Package(
    name: "OMR225ControlMac",
    platforms: [.macOS(.v13)],
    products: [
        .executable(name: "Omr225Mac", targets: ["Omr225Mac"])
    ],
    targets: [
        .executableTarget(
            name: "Omr225Mac",
            path: "Sources/Omr225Mac",
            resources: [.process("Resources")]
        ),
        .testTarget(name: "Omr225MacTests", dependencies: ["Omr225Mac"])
    ]
)
