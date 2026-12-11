using Content.Shared.Cyberware;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client.Cyberware;

[UsedImplicitly]
public sealed class CyberwareConsoleBoundUserInterface : BoundUserInterface
{
    private CyberwareConsoleWindow? _window;

    public CyberwareConsoleBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<CyberwareConsoleWindow>();

        _window.InstallPressed += source => SendMessage(new CyberwareInstallMessage());
        _window.SourceSelected += source => SendMessage(new CyberwareSelectSourceMessage(source));
        _window.ExtractPressed += zone => SendMessage(new CyberwareExtractMessage(zone));
        _window.EjectSlotPressed += () => SendMessage(new CyberwareEjectSlotMessage());

        _window.OnClose += Close;
        _window.OpenCentered();
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (_window == null)
            return;

        if (state is CyberwareConsoleBoundUserInterfaceState cast)
            _window.UpdateState(cast);
    }
}
