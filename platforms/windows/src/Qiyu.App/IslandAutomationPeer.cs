using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;

namespace Qiyu.Next;

internal sealed record IslandAccessibilityActionInfo(
    string Name,
    string? Help,
    Rect Bounds,
    Action Invoke);

internal sealed class IslandActionElement : FrameworkElement
{
    public IslandActionElement(string name, string? help)
    {
        ActionName = name;
        Help = help;
    }

    public string ActionName { get; }

    public string? Help { get; }
}

internal sealed class IslandCanvasAutomationPeer : FrameworkElementAutomationPeer
{
    private readonly IslandCanvas _owner;

    public IslandCanvasAutomationPeer(IslandCanvas owner) : base(owner)
    {
        _owner = owner;
    }

    protected override string GetNameCore() => L10n.T("Qiyu Next Island");

    protected override string GetHelpTextCore() => L10n.T("Module navigation");

    protected override AutomationControlType GetAutomationControlTypeCore() =>
        AutomationControlType.Pane;

    protected override string GetClassNameCore() => nameof(IslandCanvas);

    protected override List<AutomationPeer>? GetChildrenCore()
    {
        return _owner.AccessibilityActionInfos()
            .Select(action => (AutomationPeer)new IslandActionAutomationPeer(action))
            .ToList();
    }
}

internal sealed class IslandActionAutomationPeer : FrameworkElementAutomationPeer, IInvokeProvider
{
    private readonly IslandAccessibilityActionInfo _action;

    public IslandActionAutomationPeer(IslandAccessibilityActionInfo action)
        : base(new IslandActionElement(action.Name, action.Help))
    {
        _action = action;
    }

    public void Invoke() => _action.Invoke();

    protected override string GetNameCore() => _action.Name;

    protected override string GetHelpTextCore() => _action.Help ?? string.Empty;

    protected override string GetClassNameCore() => "IslandAction";

    protected override AutomationControlType GetAutomationControlTypeCore() =>
        AutomationControlType.Button;

    protected override bool IsEnabledCore() => true;

    protected override bool IsKeyboardFocusableCore() => true;

    protected override bool HasKeyboardFocusCore() => false;

    protected override bool IsContentElementCore() => true;

    protected override bool IsControlElementCore() => true;

    protected override bool IsOffscreenCore() => false;

    protected override Rect GetBoundingRectangleCore() => _action.Bounds;

    protected override Point GetClickablePointCore() =>
        new(_action.Bounds.Left + _action.Bounds.Width / 2,
            _action.Bounds.Top + _action.Bounds.Height / 2);

    public override object? GetPattern(PatternInterface patternInterface) =>
        patternInterface == PatternInterface.Invoke ? this : base.GetPattern(patternInterface);
}
