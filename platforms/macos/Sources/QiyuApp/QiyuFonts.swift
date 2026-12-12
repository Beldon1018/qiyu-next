import AppKit
import CoreText

enum QiyuFonts {
    static func register() {
        guard let url = Bundle.main.url(forResource: "InterVariable", withExtension: "ttf")
            ?? Bundle.module.url(forResource: "InterVariable", withExtension: "ttf") else { return }
        CTFontManagerRegisterFontsForURL(url as CFURL, .process, nil)
    }

    private static var cache: [String: NSFont] = [:]

    static func font(size: CGFloat, weight: NSFont.Weight = .regular) -> NSFont {
        let key = "\(size)-\(weight.rawValue)"
        if let font = cache[key] { return font }
        let font = NSFont(name: weight == .semibold ? "Inter-SemiBold" : "Inter", size: size)
            ?? NSFont.systemFont(ofSize: size, weight: weight)
        cache[key] = font
        return font
    }
}
