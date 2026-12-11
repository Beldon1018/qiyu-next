import AppKit
import CoreText

enum QiyuFonts {
    static func register() {
        guard let url = Bundle.module.url(forResource: "InterVariable", withExtension: "ttf") else { return }
        CTFontManagerRegisterFontsForURL(url as CFURL, .process, nil)
    }

    static func font(size: CGFloat, weight: NSFont.Weight = .regular) -> NSFont {
        NSFont(name: "Inter", size: size)
            ?? NSFont.systemFont(ofSize: size, weight: weight)
    }
}
