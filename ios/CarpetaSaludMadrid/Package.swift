// swift-tools-version: 5.9
import PackageDescription

let package = Package(
    name: "CarpetaSaludMadrid",
    platforms: [.iOS(.v16), .macOS(.v13)],
    products: [
        .library(name: "CarpetaSaludMadridCore", targets: ["CarpetaSaludMadridCore"])
    ],
    targets: [
        .target(name: "CarpetaSaludMadridCore", path: "Sources/CarpetaSaludMadridCore"),
        .testTarget(name: "CarpetaSaludMadridCoreTests", dependencies: ["CarpetaSaludMadridCore"], path: "Tests")
    ]
)
