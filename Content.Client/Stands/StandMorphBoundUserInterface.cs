using Content.Shared.Stands;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client.Stands;

[UsedImplicitly]
public sealed class StandMorphBoundUserInterface : BoundUserInterface
{
    private StandMorphWindow? _window;

    public StandMorphBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<StandMorphWindow>();
        _window.PreviewEntity = Owner;
        _window.OnSelect += (protoId, source) => SendMessage(new StandMorphSelectMessage(protoId, source));
        _window.OnReturn += () => SendMessage(new StandMorphReturnMessage());
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is StandMorphUiState morphState)
            _window?.UpdateState(morphState);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing)
            return;

        _window?.Dispose();
        _window = null;
    }
}
