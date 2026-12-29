using Content.Shared.RobustOS;
using Robust.Client.UserInterface;

namespace Content.Client.RobustOS;

public sealed class RobustOsTerminalBoundUserInterface : BoundUserInterface
{
    private RobustOsTerminalWindow? _window;

    public RobustOsTerminalBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();
        _window = new RobustOsTerminalWindow();
        _window.OnSend += (action, argument, text, value) =>
            SendMessage(new RobustOsTerminalMessage(action, argument, text, value));
        _window.OnClose += Close;
        _window.OpenCentered();
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is RobustOsTerminalState terminalState)
            _window?.UpdateState(terminalState);
    }
}
