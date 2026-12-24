import Foundation

struct MacStrings {
    static let languages = [
        ("system", "跟隨系統"), ("zh-TW", "繁體中文"), ("zh-CN", "简体中文"),
        ("en", "English"), ("ko", "한국어"), ("uk", "Українська"),
        ("es", "Español"), ("ru", "Русский"), ("ja", "日本語"), ("fr", "Français")
    ]

    private static let catalogs = Dictionary(uniqueKeysWithValues:
        languages.dropFirst().filter { $0.0 != "zh-TW" }.map { code, _ in
            (code, load(code))
        }
    )
    private let code: String

    init(_ preference: String) {
        code = preference == "system" || !Self.languages.contains(where: { $0.0 == preference })
            ? Self.resolve(Locale.preferredLanguages.first ?? "en") : preference
    }

    static func resolve(_ identifier: String) -> String {
        let parts = identifier.lowercased().split(whereSeparator: { $0 == "-" || $0 == "_" })
        guard let language = parts.first else { return "en" }
        if language == "zh" {
            return parts.dropFirst().contains(where: { ["hant", "tw", "hk", "mo"].contains(String($0)) })
                ? "zh-TW" : "zh-CN"
        }
        let code = String(language)
        return languages.dropFirst().contains { $0.0 == code } ? code : "en"
    }

    subscript(_ key: String) -> String {
        if code == "zh-TW" { return key }
        return Self.catalogs[code]?[key] ?? Self.catalogs["en"]?[key] ?? key
    }

    private static func load(_ code: String) -> [String: String] {
        // The app bundle ships its catalogs in Resources/Locales. Bundle.module
        // supports running the executable directly from a SwiftPM checkout.
        let path = Bundle.main.url(forResource: code, withExtension: "tsv", subdirectory: "Locales")
            ?? Bundle.module.url(forResource: code, withExtension: "tsv")
        guard let path, let text = try? String(contentsOf: path, encoding: .utf8) else { return [:] }
        var messages: [String: String] = [:]
        for line in text.split(whereSeparator: \.isNewline) {
            let fields = line.split(separator: "\t", maxSplits: 1, omittingEmptySubsequences: false)
            if fields.count == 2 { messages[String(fields[0])] = String(fields[1]) }
        }
        return messages
    }
}
