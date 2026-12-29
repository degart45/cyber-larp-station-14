using Content.Shared.StationOS;
using Robust.Client.UserInterface;

namespace Content.Client.StationOS;

public sealed class StationOsTerminalBoundUserInterface : BoundUserInterface
{
    private StationOsTerminalWindow? _window;

    public StationOsTerminalBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();
        _window = new StationOsTerminalWindow();
        _window.OnSend += (action, argument, text, value) =>
            SendMessage(new StationOsTerminalMessage(action, argument, text, value));
        _window.OnClose += Close;
        _window.OpenCentered();
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is StationOsTerminalState terminalState)
            _window?.UpdateState(terminalState);
    }
}
