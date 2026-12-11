import AppKit

final class MaterialBackdropView: NSVisualEffectView {
    private var lastMaskRect = NSRect.zero
    private var lastRadius: CGFloat = 0

    override init(frame frameRect: NSRect) {
        super.init(frame: frameRect)
        material = .hudWindow
        blendingMode = .behindWindow
        state = .active
        wantsLayer = true
    }

    required init?(coder: NSCoder) {
        fatalError("init(coder:) is not supported")
    }

    override func hitTest(_ point: NSPoint) -> NSView? { nil }

    func updateMask(rect: NSRect, radius: CGFloat) {
        guard rect != lastMaskRect || radius != lastRadius else { return }
        lastMaskRect = rect
        lastRadius = radius
        let image = NSImage(size: bounds.size, flipped: true) { [weak self] _ in
            guard let self else { return true }
            NSColor.clear.setFill()
            NSBezierPath(rect: self.bounds).fill()
            NSColor.white.setFill()
            NSBezierPath(
                roundedRect: rect,
                xRadius: radius,
                yRadius: radius
            ).fill()
            return true
        }
        maskImage = image
    }
}
