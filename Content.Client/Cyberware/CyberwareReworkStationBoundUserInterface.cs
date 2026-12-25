using Content.Shared.Cyberware;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client.Cyberware;

[UsedImplicitly]
public sealed class CyberwareReworkStationBoundUserInterface : BoundUserInterface
{
    private CyberwareReworkStationWindow? _window;

    public CyberwareReworkStationBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<CyberwareReworkStationWindow>();

        _window.EjectPressed += (material, sheets) =>
            SendMessage(new CyberwareReworkEjectMessage(material, sheets));
        _window.UpgradePressed += () => SendMessage(new CyberwareReworkUpgradeMessage());
        _window.EjectChipPressed += () => SendMessage(new CyberwareReworkEjectChipMessage());

        _window.OnClose += Close;
        _window.OpenCentered();
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (_window == null)
            return;

        if (state is CyberwareReworkStationBoundUserInterfaceState cast)
            _window.UpdateState(cast);
    }
}
