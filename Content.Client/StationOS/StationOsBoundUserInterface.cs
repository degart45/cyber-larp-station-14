using Content.Shared.StationOS;
using Robust.Client.GameObjects;
using Robust.Client.UserInterface;

namespace Content.Client.StationOS;

public sealed class StationOsBoundUserInterface : BoundUserInterface
{
    private StationOsWindow? _window;

    public StationOsBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<StationOsWindow>();
        _window.OnSendAction += SendAction;
    }

    private void SendAction(StationOsAction action, string argument, string text, int value)
    {
        SendMessage(new StationOsUiMessage(action, argument, text, value));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is StationOsUiState osState)
            _window?.UpdateState(osState);
    }
}
