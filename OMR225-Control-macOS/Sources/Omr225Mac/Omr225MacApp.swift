import AppKit
import SwiftUI

@main
struct Omr225MacApp: App {
    var body: some Scene {
        Window("OMR225 Control", id: "main") {
            ControlView()
                .frame(minWidth: 720, minHeight: 530)
        }
        .defaultSize(width: 930, height: 720)
    }
}

private struct ControlView: View {
    private enum Page: String, CaseIterable {
        case buttons = "按鍵配置"
        case lighting = "燈光效果"
        case polling = "回報率"
        case device = "裝置資訊"

        var symbol: String {
            switch self {
            case .buttons: return "computermouse"
            case .lighting: return "sun.max"
            case .polling: return "waveform.path.ecg"
            case .device: return "info.circle"
            }
        }
    }

    private static let buttonNames = ["左鍵", "右鍵", "中鍵", "前進鍵", "後退鍵",
                                      "DPI+", "DPI−", "向左捲動", "向右捲動"]
    private static let modes = ["關閉", "混彩流光", "呼吸", "單色常亮", "霓虹", "跑馬", "混彩常亮", "七彩波浪"]

    @AppStorage("language") private var language = "system"
    @AppStorage("macButtonDraftV1") private var savedButtons = ""
    @State private var page = Page.buttons
    @State private var actions = DeviceProtocol.defaultButtonMap
    @State private var mode = 1
    @State private var brightness = 3.0
    @State private var speed = 3.0
    @State private var hertz = 1000
    @State private var sequence: UInt8 = 0
    @State private var setPalette = false
    @State private var color = Color.green
    @State private var confirmMap = false
    @State private var busy = false
    @State private var statusKey = "接上 USB 資料線後重新偵測。"
    @State private var errorDetail = ""
    @State private var hasError = false

    private var strings: MacStrings { MacStrings(language) }

    var body: some View {
        HStack(spacing: 0) {
            sidebar
            Divider()
            VStack(alignment: .leading, spacing: 0) {
                ScrollView {
                    VStack(alignment: .leading, spacing: 18) {
                        Label(strings[page.rawValue], systemImage: page.symbol).font(.title.bold())
                        switch page {
                        case .buttons: buttons
                        case .lighting: lighting
                        case .polling: polling
                        case .device: device
                        }
                    }
                    .frame(maxWidth: .infinity, alignment: .leading)
                    .padding(24)
                }
                Divider()
                HStack(spacing: 12) {
                    if busy {
                        ProgressView().controlSize(.small)
                    } else {
                        Image(systemName: hasError ? "exclamationmark.triangle" : "info.circle")
                            .foregroundStyle(hasError ? Color.orange : Color.secondary)
                            .accessibilityHidden(true)
                    }
                    Text(strings[statusKey] + errorDetail).font(.callout)
                        .textSelection(.enabled)
                    Spacer()
                }
                .padding(14)
            }
        }
        .onAppear(perform: restoreDraft)
        .onChange(of: actions) { draft in
            savedButtons = draft.map(\.rawValue).joined(separator: ",")
        }
        .alert(strings["套用按鍵配置至滑鼠"], isPresented: $confirmMap) {
            Button(strings["取消"], role: .cancel) { }
            Button(strings["套用按鍵配置至滑鼠"], action: applyButtons)
        } message: {
            Text(strings["套用會取代滑鼠的九項按鍵指派，包括原有的巨集綁定。左鍵須保留原功能。"])
        }
    }

    private var sidebar: some View {
        VStack(alignment: .leading, spacing: 10) {
            HStack(spacing: 8) {
                Image(nsImage: NSApplication.shared.applicationIconImage)
                    .resizable().frame(width: 44, height: 44).accessibilityHidden(true)
                VStack(alignment: .leading) {
                    Text("OMR225").font(.title2.bold())
                    Text("CONTROL").font(.caption).foregroundStyle(.secondary)
                }
            }
            .padding(.bottom, 14)
            ForEach(Page.allCases, id: \.self) { destination in
                Button {
                    page = destination
                } label: {
                    HStack {
                        Image(systemName: destination.symbol).frame(width: 21).accessibilityHidden(true)
                        Text(strings[destination.rawValue])
                        Spacer(minLength: 0)
                    }
                    .padding(8)
                    .background(page == destination ? Color.accentColor.opacity(0.22) : .clear,
                                in: RoundedRectangle(cornerRadius: 7))
                }
                .buttonStyle(.plain)
                .accessibilityAddTraits(page == destination ? .isSelected : [])
            }
            Spacer()
            Label(strings["語言"], systemImage: "globe").foregroundStyle(.secondary)
            Picker(strings["語言"], selection: $language) {
                ForEach(MacStrings.languages.indices, id: \.self) { index in
                    let (id, name) = MacStrings.languages[index]
                    Text(id == "system" ? strings[name] : name).tag(id)
                }
            }
            .labelsHidden()
            .frame(maxWidth: .infinity, alignment: .leading)
            .accessibilityLabel(Text(strings["語言"]))
        }
        .padding(16)
        .frame(width: 202)
        .background(.regularMaterial)
    }

    private var buttons: some View {
        VStack(alignment: .leading, spacing: 14) {
            GroupBox {
                VStack(spacing: 8) {
                    ForEach(Self.buttonNames.indices, id: \.self) { index in
                        let name = strings[Self.buttonNames[index]]
                        HStack(spacing: 10) {
                            Text(String(format: "%02d", index + 1))
                                .font(.caption.monospacedDigit().weight(.semibold))
                                .foregroundStyle(.secondary)
                            Text(name).frame(maxWidth: .infinity, alignment: .leading)
                            if index == 0 {
                                Label(strings[ButtonAction.leftClick.labelKey], systemImage: "lock")
                                    .foregroundStyle(.secondary)
                            } else {
                                Picker(name, selection: $actions[index]) {
                                    ForEach(ButtonAction.allCases) { action in
                                        Text(strings[action.labelKey]).tag(action)
                                    }
                                }
                                .labelsHidden()
                                .frame(minWidth: 190, idealWidth: 235, maxWidth: 290)
                                .accessibilityLabel(Text(name))
                            }
                        }
                        .frame(minHeight: 27)
                        if index != Self.buttonNames.count - 1 { Divider() }
                    }
                }
                .padding(8)
            }
            Text(strings["套用會取代滑鼠的九項按鍵指派，包括原有的巨集綁定。左鍵須保留原功能。"])
                .foregroundStyle(.secondary)
            Button { confirmMap = true } label: {
                Label(strings["套用按鍵配置至滑鼠"], systemImage: "computermouse")
            }
                .buttonStyle(.borderedProminent)
                .disabled(busy)
        }
    }

    private var lighting: some View {
        VStack(alignment: .leading, spacing: 14) {
            Picker(strings["效果"], selection: $mode) {
                ForEach(Self.modes.indices, id: \.self) { index in
                    Text(strings[Self.modes[index]]).tag(index)
                }
            }
            level("亮度", value: $brightness)
                .disabled(mode == 0 || mode == 2)
            level("速度", value: $speed)
                .disabled(mode == 0 || mode == 3)
            if mode == 2 || mode == 3 {
                Toggle(strings["將所有 DPI 檔位的指示色改為同一顏色"], isOn: $setPalette)
                ColorPicker(strings["顏色"], selection: $color, supportsOpacity: false)
                    .disabled(!setPalette)
            }
            if mode >= 4 {
                Text(strings["原版選單提供此效果。內嵌韌體沒有對應動畫，部分韌體版本套用後可能不亮。"])
                    .foregroundStyle(.secondary)
            }
            Button(action: applyLighting) {
                Label(strings["套用燈效至滑鼠"], systemImage: "computermouse")
            }
                .buttonStyle(.borderedProminent)
                .disabled(busy)
        }
    }

    private func level(_ title: String, value: Binding<Double>) -> some View {
        HStack {
            Slider(value: value, in: 1...4, step: 1) { Text(strings[title]) }
            Text("\(Int(value.wrappedValue))/4").monospacedDigit()
        }
    }

    private var polling: some View {
        VStack(alignment: .leading, spacing: 14) {
            Picker(strings["回報率"], selection: $hertz) {
                ForEach([125, 250, 500, 1000], id: \.self) { rate in
                    Text("\(rate) Hz").tag(rate)
                }
            }
            Button {
                do {
                    let frame = try DeviceProtocol.polling(hertz: hertz, sequence: sequence)
                    apply([frame], success: "滑鼠已回覆設定指令。請確認實際效果。")
                } catch { show(error) }
            } label: {
                Label(strings["套用回報率至滑鼠"], systemImage: "computermouse")
            }
            .buttonStyle(.borderedProminent)
            .disabled(busy)
        }
    }

    private var device: some View {
        VStack(alignment: .leading, spacing: 14) {
            Text(strings["OMR225 · USB 有線"] + " · 04F3:026E").font(.title3)
            Text(strings["只辨識 OMR225；其他滑鼠不參與設定通訊。"]).foregroundStyle(.secondary)
            Button {
                run {
                    try HIDTransport().readOnline() ? "滑鼠已回覆：目前在線。" : "滑鼠已回覆：目前離線。"
                }
            } label: {
                Label(strings["讀取滑鼠連線狀態"], systemImage: "arrow.clockwise")
            }
            .disabled(busy)
        }
    }

    private func restoreDraft() {
        let records = savedButtons.split(separator: ",")
        let restored = records.compactMap { ButtonAction(rawValue: String($0)) }
        // A corrupted preference must never make the physical left button unsafe.
        if (try? DeviceProtocol.buttonMap(restored, sequence: 0)) != nil {
            actions = restored
        }
    }

    private func applyButtons() {
        do {
            let frame = try DeviceProtocol.buttonMap(actions, sequence: sequence)
            apply([frame], success: "滑鼠已回覆按鍵設定指令。請逐鍵確認實際行為。")
        } catch { show(error) }
    }

    private func applyLighting() {
        do {
            let effect = try DeviceProtocol.lighting(mode: UInt8(mode), brightness: UInt8(brightness),
                                                     speed: UInt8(speed), sequence: sequence)
            var frames = [effect]
            if setPalette && (mode == 2 || mode == 3) {
                guard let rgb = NSColor(color).usingColorSpace(.sRGB) else {
                    hasError = true
                    statusKey = "無法轉換所選顏色。"
                    errorDetail = ""
                    return
                }
                frames.append(DeviceProtocol.palette(red: rgbByte(rgb.redComponent),
                    green: rgbByte(rgb.greenComponent), blue: rgbByte(rgb.blueComponent), sequence: sequence &+ 1))
            }
            apply(frames, success: "燈效指令已傳送，請看滑鼠燈光確認結果。")
        } catch { show(error) }
    }

    private func rgbByte(_ value: CGFloat) -> UInt8 {
        UInt8((min(max(value, 0), 1) * 255).rounded())
    }

    private func apply(_ frames: [[UInt8]], success: String) {
        guard !busy else { return }
        // Reserve sequence numbers even if a write later has an uncertain ACK.
        sequence = sequence &+ UInt8(frames.count)
        run {
            try HIDTransport().apply(frames)
            return success
        }
    }

    private func run(_ operation: @escaping () throws -> String) {
        guard !busy else { return }
        busy = true
        hasError = false
        statusKey = "正在與滑鼠通訊…"
        errorDetail = ""
        DispatchQueue.global(qos: .userInitiated).async {
            let result = Result(catching: operation)
            DispatchQueue.main.async {
                busy = false
                switch result {
                case .success(let key): statusKey = key
                case .failure(let error): show(error)
                }
            }
        }
    }

    private func show(_ error: Error) {
        hasError = true
        if let protocolError = error as? DeviceProtocolError {
            statusKey = protocolError.labelKey
            errorDetail = ""
        } else {
            statusKey = "滑鼠通訊結果未確認。"
            errorDetail = " " + error.localizedDescription
        }
    }
}
