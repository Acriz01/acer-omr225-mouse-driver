import XCTest
@testable import Omr225Mac

final class DeviceProtocolTests: XCTestCase {
    func testMacShortcutPresetsUseCommandAndScreenshotToolbar() {
        XCTAssertEqual(ButtonAction.cut.code, [0x70, 0x08, 0x1b])
        XCTAssertEqual(ButtonAction.copy.code, [0x70, 0x08, 0x06])
        XCTAssertEqual(ButtonAction.paste.code, [0x70, 0x08, 0x19])
        XCTAssertEqual(ButtonAction.screenshot.code, [0x70, 0x0a, 0x22])
    }

    func testButtonMapKeepsLeftAndSendsBackBeforeForward() throws {
        let bytes = try DeviceProtocol.buttonMap(DeviceProtocol.defaultButtonMap, sequence: 0)
        XCTAssertEqual(bytes.count, 32)
        XCTAssertEqual(Array(bytes.prefix(8)), [0x06, 0x01, 0, 0x01, 0xc9, 0x10, 0x01, 0])
        XCTAssertEqual(Array(bytes[14..<20]), [0x10, 0x08, 0, 0x10, 0x10, 0])
        var invalid = DeviceProtocol.defaultButtonMap
        invalid[0] = .disabled
        XCTAssertThrowsError(try DeviceProtocol.buttonMap(invalid, sequence: 0))
    }

    func testLightingAndPollingFrameLengths() throws {
        let lighting = try DeviceProtocol.lighting(mode: 3, brightness: 4, speed: 2, sequence: 7)
        XCTAssertEqual(lighting.count, 32)
        XCTAssertEqual(Array(lighting.prefix(9)), [0x06, 0x06, 7, 1, 0x59, 0, 3, 0x42, 0])
        let polling = try DeviceProtocol.polling(hertz: 1000, sequence: 0)
        XCTAssertEqual(Array(polling.prefix(6)), [0x06, 4, 0, 1, 0x0c, 1])
        XCTAssertThrowsError(try DeviceProtocol.polling(hertz: 8000, sequence: 0))
    }

    func testSystemLanguageVariants() {
        XCTAssertEqual(MacStrings.resolve("es-MX"), "es")
        XCTAssertEqual(MacStrings.resolve("ru-RU"), "ru")
        XCTAssertEqual(MacStrings.resolve("zh-Hant-HK"), "zh-TW")
        XCTAssertEqual(MacStrings.resolve("zh_CN"), "zh-CN")
        XCTAssertEqual(MacStrings.resolve("ja-JP"), "ja")
        XCTAssertEqual(MacStrings.resolve("fr-FR"), "fr")
        XCTAssertEqual(MacStrings.resolve("fr-CA"), "fr")
        XCTAssertEqual(MacStrings.resolve("de-DE"), "en")
    }
}
