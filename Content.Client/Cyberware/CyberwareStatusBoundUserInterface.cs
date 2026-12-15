using Content.Shared.Cyberware;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client.Cyberware;

[UsedImplicitly]
public sealed class CyberwareStatusBoundUserInterface : BoundUserInterface
{
    private CyberwareStatusWindow? _window;

    public CyberwareStatusBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<CyberwareStatusWindow>();
        _window.BiopumpSlotInsertPressed += index => SendMessage(new CyberwareBiopumpSlotInsertMessage(index));
        _window.BiopumpSlotExtractPressed += index => SendMessage(new CyberwareBiopumpSlotExtractMessage(index));
        _window.OnClose += Close;
        _window.OpenCentered();
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (_window == null)
            return;

        if (state is CyberwareStatusBoundUserInterfaceState cast)
            _window.UpdateState(cast);
    }
}
