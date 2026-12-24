import Foundation

enum ButtonAction: String, CaseIterable, Identifiable {
    case leftClick, rightClick, middleClick, forward, back
    case dpiCycle, dpiUp, dpiDown, scrollLeft, scrollRight
    case tripleClick, cycleLighting, disabled
    case volumeUp, volumeDown, mute, playPause, nextTrack, previousTrack, stop
    case home, end, cut, copy, paste, screenshot

    var id: String { rawValue }

    var code: [UInt8] {
        switch self {
        case .leftClick: return [0x10, 0x01, 0x00]
        case .rightClick: return [0x10, 0x02, 0x00]
        case .middleClick: return [0x10, 0x04, 0x00]
        case .forward: return [0x10, 0x10, 0x00]
        case .back: return [0x10, 0x08, 0x00]
        case .dpiCycle: return [0x40, 0x01, 0x00]
        case .dpiUp: return [0x40, 0x02, 0x00]
        case .dpiDown: return [0x40, 0x03, 0x00]
        case .scrollLeft: return [0x60, 0x06, 0x00]
        case .scrollRight: return [0x60, 0x07, 0x00]
        case .tripleClick: return [0x30, 0x32, 0x03]
        case .cycleLighting: return [0x60, 0x04, 0x00]
        case .disabled: return [0x00, 0x00, 0x00]
        case .volumeUp: return [0x80, 0xe9, 0x00]
        case .volumeDown: return [0x80, 0xea, 0x00]
        case .mute: return [0x80, 0xe2, 0x00]
        case .playPause: return [0x80, 0xcd, 0x00]
        case .nextTrack: return [0x80, 0xb5, 0x00]
        case .previousTrack: return [0x80, 0xb6, 0x00]
        case .stop: return [0x80, 0xb7, 0x00]
        // Type 70 stores the USB HID modifier mask followed by the key usage.
        case .home: return [0x70, 0x00, 0x4a]
        case .end: return [0x70, 0x00, 0x4d]
        case .cut: return [0x70, 0x08, 0x1b]
        case .copy: return [0x70, 0x08, 0x06]
        case .paste: return [0x70, 0x08, 0x19]
        case .screenshot: return [0x70, 0x0a, 0x22]
        }
    }

    var labelKey: String {
        switch self {
        case .leftClick: return "左鍵"
        case .rightClick: return "右鍵"
        case .middleClick: return "中鍵"
        case .forward: return "前進"
        case .back: return "後退"
        case .dpiCycle: return "DPI 循環"
        case .dpiUp: return "DPI+"
        case .dpiDown: return "DPI−"
        case .scrollLeft: return "向左捲動"
        case .scrollRight: return "向右捲動"
        case .tripleClick: return "三連點"
        case .cycleLighting: return "切換燈效"
        case .disabled: return "停用"
        case .volumeUp: return "提高音量"
        case .volumeDown: return "降低音量"
        case .mute: return "靜音"
        case .playPause: return "播放／暫停"
        case .nextTrack: return "下一首"
        case .previousTrack: return "上一首"
        case .stop: return "停止播放"
        case .home: return "Home"
        case .end: return "End"
        case .cut: return "剪下（⌘X）"
        case .copy: return "複製（⌘C）"
        case .paste: return "貼上（⌘V）"
        case .screenshot: return "截圖（⌘⇧5）"
        }
    }
}

enum DeviceProtocolError: LocalizedError, Equatable {
    case invalidButtonMap
    case unknownLightingMode
    case invalidLightingLevel
    case unsupportedPollingRate

    var labelKey: String {
        switch self {
        case .invalidButtonMap: return "請為九項按鍵選擇支援的動作，並將實體左鍵設為左鍵。"
        case .unknownLightingMode: return "不支援此燈效。"
        case .invalidLightingLevel: return "亮度與速度必須介於 1 至 15。"
        case .unsupportedPollingRate: return "支援的回報率為 125、250、500 和 1000 Hz。"
        }
    }

    var errorDescription: String? {
        switch self {
        case .invalidButtonMap: return "Set all nine buttons and keep left click on the physical left button."
        case .unknownLightingMode: return "Unsupported lighting effect."
        case .invalidLightingLevel: return "Brightness and speed must be between 1 and 15."
        case .unsupportedPollingRate: return "Supported polling rates are 125, 250, 500, and 1000 Hz."
        }
    }
}

enum DeviceProtocol {
    static let reportLength = 32
    static let defaultButtonMap: [ButtonAction] = [
        .leftClick, .rightClick, .middleClick, .forward, .back,
        .dpiUp, .dpiDown, .scrollLeft, .scrollRight
    ]

    static func buttonMap(_ actions: [ButtonAction], sequence: UInt8) throws -> [UInt8] {
        guard actions.count == defaultButtonMap.count, actions.first == .leftClick else {
            throw DeviceProtocolError.invalidButtonMap
        }
        // The OEM sends Back before Forward, the reverse of the profile order.
        let wireOrder = [0, 1, 2, 4, 3, 5, 6, 7, 8]
        let payload = wireOrder.flatMap { actions[$0].code }
        return frame(command: 0x01, sequence: sequence, payload: payload)
    }

    static func lighting(mode: UInt8, brightness: UInt8, speed: UInt8, sequence: UInt8) throws -> [UInt8] {
        guard mode <= 0x07 else { throw DeviceProtocolError.unknownLightingMode }
        guard (1...15).contains(brightness), (1...15).contains(speed) else {
            throw DeviceProtocolError.invalidLightingLevel
        }
        // IOHIDDevice uses the 32-byte logical report. The OEM's extra
        // Windows buffer byte is outside the checksummed frame.
        let levels = (brightness << 4) | speed
        return frame(command: 0x06, sequence: sequence, payload: [0, mode, levels, 0])
    }

    static func polling(hertz: Int, sequence: UInt8) throws -> [UInt8] {
        let interval: UInt8
        switch hertz {
        case 125: interval = 8
        case 250: interval = 4
        case 500: interval = 2
        case 1000: interval = 1
        default: throw DeviceProtocolError.unsupportedPollingRate
        }
        return frame(command: 0x04, sequence: sequence, payload: [interval])
    }

    /// Replaces the indicator color for all eight DPI slots.
    static func palette(red: UInt8, green: UInt8, blue: UInt8, sequence: UInt8) -> [UInt8] {
        var payload: [UInt8] = []
        for _ in 0..<8 {
            payload.append(contentsOf: [red, green, blue])
        }
        return frame(command: 0x03, sequence: sequence, payload: payload)
    }

    private static func frame(command: UInt8, sequence: UInt8, payload: [UInt8]) -> [UInt8] {
        var bytes: [UInt8] = [0x06, command, sequence, 0x01, 0]
        bytes.append(contentsOf: payload)
        bytes.append(contentsOf: repeatElement(0, count: reportLength - bytes.count))
        // The checksum is the low byte of the sum with the checksum field zeroed.
        bytes[4] = bytes.reduce(UInt8(0)) { $0 &+ $1 }
        return bytes
    }
}
