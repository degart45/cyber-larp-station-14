using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// A one-use ripperdoc terminal. It must be anchored to the floor, and it burns out into
/// scrap after its first procedure of any kind.
/// </summary>
[RegisterComponent]
public sealed partial class DisposableRipperdocComponent : Component
{
    /// <summary>Set once the terminal has burned out.</summary>
    [ViewVariables]
    public bool Consumed;

    /// <summary>Popup for an attempt to use the terminal while it is not bolted down.</summary>
    [DataField]
    public LocId AnchorRequiredMessage = "cyberware-disposable-ripperdoc-anchor-required";

    /// <summary>Popup shown to everyone nearby when the terminal burns out.</summary>
    [DataField]
    public LocId BurnoutMessage = "cyberware-disposable-ripperdoc-burned-out";

    /// <summary>Effect spawned on the tile when the terminal burns out.</summary>
    [DataField]
    public EntProtoId BurnoutEffect = "EffectSparks";

    /// <summary>Debris left behind by the burned out terminal.</summary>
    [DataField]
    public EntProtoId DebrisPrototype = "SheetSteel1";
}
