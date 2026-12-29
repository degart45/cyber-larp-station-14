using Content.Client.PDA;
using Content.Shared.RobustOS;
using Robust.Client.GameObjects;
using Robust.Client.UserInterface;

namespace Content.Client.RobustOS;

public sealed class RobustOsBoundUserInterface : BoundUserInterface
{
    private RobustOsWindow? _window;

    public RobustOsBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<RobustOsWindow>();
        _window.OnSendAction += SendAction;

        var borderColor = EntMan.GetComponentOrNull<PdaBorderColorComponent>(Owner);
        if (borderColor != null)
            _window.SetPdaColors(borderColor.BorderColor, borderColor.AccentHColor, borderColor.AccentVColor);
    }

    private void SendAction(RobustOsAction action, string argument, string text, int value)
    {
        SendMessage(new RobustOsUiMessage(action, argument, text, value));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is RobustOsUiState osState)
            _window?.UpdateState(osState);
    }
}
