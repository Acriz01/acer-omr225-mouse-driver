import Foundation
import IOKit.hid

/// Synchronous access to the wired OMR225 vendor feature collection.
/// Call from a background task so IOKit and the device's response delay cannot block the UI.
struct HIDTransport: Sendable {
    private static let vendorID = 0x04F3
    private static let productID = 0x026E
    private static let statusID: UInt8 = 0x05
    private static let settingsID: UInt8 = 0x06
    private static let reportLength = 32
    private static let options = IOOptionBits(kIOHIDOptionsTypeNone)
    private static let transaction = NSLock()

    func readOnline() throws -> Bool {
        try withDevice { device in try online(on: device) }
    }

    /// Sends each frame once, with one shared connection for the entire sequence.
    /// A nonzero Feature 06 response is only an acknowledgement. It does not read back settings.
    func apply(_ frames: [[UInt8]]) throws {
        guard !frames.isEmpty else { throw TransportError.invalidFrame }
        try frames.forEach(validate)
        try withDevice { device in
            guard try online(on: device) else { throw TransportError.deviceOffline }
            for (index, frame) in frames.enumerated() {
                do {
                    try send(frame, to: device)
                } catch {
                    // After a write attempt, the device could have consumed the frame even if
                    // the response failed. Stop here to avoid retrying or applying later frames.
                    throw TransportError.uncertainWrite(index + 1, frames.count, error.localizedDescription)
                }
            }
        }
    }

    private func withDevice<Result>(_ operation: (IOHIDDevice) throws -> Result) throws -> Result {
        Self.transaction.lock()
        defer { Self.transaction.unlock() }

        let manager = IOHIDManagerCreate(kCFAllocatorDefault, Self.options)
        let matching: [String: Any] = [
            kIOHIDVendorIDKey as String: Self.vendorID,
            kIOHIDProductIDKey as String: Self.productID,
            kIOHIDTransportKey as String: "USB"
        ]
        IOHIDManagerSetDeviceMatching(manager, matching as CFDictionary)
        try check(IOHIDManagerOpen(manager, Self.options), during: "Opening HID manager")
        defer { IOHIDManagerClose(manager, Self.options) }

        guard let devices = IOHIDManagerCopyDevices(manager), CFSetGetCount(devices) > 0 else {
            throw TransportError.deviceNotFound
        }
        // Enumerate the CFSet directly. IOHIDDevice is a CF object and Swift's
        // Set bridge can fail even when the set contains a connected device.
        var entries = [UnsafeRawPointer?](repeating: nil, count: CFSetGetCount(devices))
        entries.withUnsafeMutableBufferPointer { CFSetGetValues(devices, $0.baseAddress) }
        let wiredDevices = entries.compactMap { pointer in
            pointer.map { Unmanaged<IOHIDDevice>.fromOpaque($0).takeUnretainedValue() }
        }.filter { device in
            let vendor = IOHIDDeviceGetProperty(device, kIOHIDVendorIDKey as CFString) as? NSNumber
            let product = IOHIDDeviceGetProperty(device, kIOHIDProductIDKey as CFString) as? NSNumber
            let transport = IOHIDDeviceGetProperty(device, kIOHIDTransportKey as CFString) as? String
            return vendor?.intValue == Self.vendorID && product?.intValue == Self.productID && transport == "USB"
        }
        guard !wiredDevices.isEmpty else { throw TransportError.deviceNotFound }
        let configurationDevices = wiredDevices.filter(hasConfigurationReports)
        guard !configurationDevices.isEmpty else { throw TransportError.configurationCollectionNotFound }
        guard configurationDevices.count == 1, let device = configurationDevices.first else {
            throw TransportError.ambiguousDevice
        }

        // kIOHIDOptionsTypeNone keeps the device shared with the system's mouse driver.
        try check(IOHIDDeviceOpen(device, Self.options), during: "Opening the OMR225 HID collection")
        defer { IOHIDDeviceClose(device, Self.options) }
        return try operation(device)
    }

    private func hasConfigurationReports(_ device: IOHIDDevice) -> Bool {
        let maximumSize = IOHIDDeviceGetProperty(device, kIOHIDMaxFeatureReportSizeKey as CFString) as? NSNumber
        guard let maximumSize, maximumSize.intValue >= Self.reportLength,
              let elements = IOHIDDeviceCopyMatchingElements(device, nil, Self.options) else { return false }

        var featureIDs = Set<UInt32>()
        for index in 0..<CFArrayGetCount(elements) {
            guard let pointer = CFArrayGetValueAtIndex(elements, index) else { continue }
            let element = Unmanaged<IOHIDElement>.fromOpaque(pointer).takeUnretainedValue()
            guard IOHIDElementGetType(element) == kIOHIDElementTypeFeature else { continue }
            featureIDs.insert(IOHIDElementGetReportID(element))
        }
        return featureIDs.contains(UInt32(Self.statusID)) && featureIDs.contains(UInt32(Self.settingsID))
    }

    private func online(on device: IOHIDDevice) throws -> Bool {
        let report = try feature(Self.statusID, from: device, fill: 0xFF)
        guard report.count >= 6, report[1...4].elementsEqual([0x31, 0x30, 0x31, 0x30]) else {
            throw TransportError.invalidStatus
        }
        return report[5] != 0
    }

    private func feature(_ id: UInt8, from device: IOHIDDevice, fill: UInt8 = 0) throws -> [UInt8] {
        var report = [UInt8](repeating: fill, count: Self.reportLength)
        report[0] = id
        var length = CFIndex(Self.reportLength)
        let result = report.withUnsafeMutableBufferPointer { bytes in
            IOHIDDeviceGetReport(device, kIOHIDReportTypeFeature, CFIndex(id), bytes.baseAddress!, &length)
        }
        try check(result, during: String(format: "Reading Feature %02X", id))
        guard (1...Self.reportLength).contains(length), report[0] == id else {
            throw TransportError.invalidResponse(id)
        }
        return Array(report.prefix(length))
    }

    private func send(_ frame: [UInt8], to device: IOHIDDevice) throws {
        // Numbered IOKit reports include the ID in the data buffer. The logical
        // frame here is 32 bytes, without the extra pad in the Windows lighting path.
        let result = frame.withUnsafeBufferPointer { bytes in
            IOHIDDeviceSetReport(device, kIOHIDReportTypeFeature, CFIndex(Self.settingsID),
                                 bytes.baseAddress!, CFIndex(bytes.count))
        }
        try check(result, during: "Writing Feature 06")
        Thread.sleep(forTimeInterval: 0.06)
        let reply = try feature(Self.settingsID, from: device)
        guard reply.count >= 2, reply[1] != 0 else { throw TransportError.missingAcknowledgement }
    }

    private func validate(_ frame: [UInt8]) throws {
        guard frame.count == Self.reportLength, frame[0] == Self.settingsID, frame[3] == 0x01 else {
            throw TransportError.invalidFrame
        }
        // No arbitrary commands, IAP, pairing operations, or macro-area writes.
        switch frame[1] {
        case 0x01:
            guard frame[5...7].elementsEqual([0x10, 0x01, 0x00]) else { throw TransportError.invalidFrame }
        case 0x03, 0x04, 0x06:
            break
        default:
            throw TransportError.invalidFrame
        }
        let checksum = frame.enumerated().reduce(UInt8(0)) { sum, byte in
            byte.offset == 4 ? sum : sum &+ byte.element
        }
        guard checksum == frame[4] else { throw TransportError.invalidFrame }
    }

    private func check(_ result: IOReturn, during operation: String) throws {
        guard result == kIOReturnSuccess else { throw TransportError.io(operation, result) }
    }

    private enum TransportError: LocalizedError {
        case deviceNotFound, configurationCollectionNotFound, ambiguousDevice, deviceOffline
        case invalidFrame, invalidStatus, invalidResponse(UInt8), missingAcknowledgement
        case io(String, IOReturn), uncertainWrite(Int, Int, String)

        var errorDescription: String? {
            switch self {
            case .deviceNotFound: return "Connect the OMR225 with a USB data cable."
            case .configurationCollectionNotFound: return "The USB mouse did not expose the required OMR225 configuration reports."
            case .ambiguousDevice: return "Multiple OMR225 configuration collections matched. Connect one OMR225 and try again."
            case .deviceOffline: return "The OMR225 reports that it is offline."
            case .invalidFrame: return "This OMR225 settings frame is invalid or unsupported."
            case .invalidStatus: return "The OMR225 returned an unrecognized status response."
            case .invalidResponse(let id): return String(format: "Feature %02X returned an invalid response.", id)
            case .missingAcknowledgement: return "The OMR225 did not acknowledge the command."
            case .io(let operation, let code):
                return String(format: "%@ failed (IOKit 0x%08X).", operation, UInt32(bitPattern: code))
            case .uncertainWrite(let index, let total, let detail):
                return "Could not confirm settings frame \(index) of \(total). The mouse may have received it. \(detail)"
            }
        }
    }
}
