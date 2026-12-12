import AppKit

final class IslandAccessibilityAction: NSAccessibilityElement {
    private let action: () -> Void
    private let controlRole: NSAccessibility.Role

    init(
        role: NSAccessibility.Role,
        label: String,
        help: String?,
        frame: NSRect,
        action: @escaping () -> Void
    ) {
        self.action = action
        controlRole = role
        super.init()
        setAccessibilityRole(role)
        setAccessibilityLabel(label)
        setAccessibilityHelp(help)
        setAccessibilityFrame(frame)
    }

    override func accessibilityPerformPress() -> Bool {
        action()
        return true
    }
}
