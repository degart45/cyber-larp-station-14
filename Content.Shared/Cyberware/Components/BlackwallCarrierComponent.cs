using Robust.Shared.GameObjects;
using Robust.Shared.GameStates;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Marks the body of the level 3 AI carrier. Keeps the mind of the original owner so it can
/// be returned to the body when the AI is expelled.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class BlackwallCarrierComponent : Component
{
    /// <summary>Mind entity of the original owner of the body.</summary>
    [DataField]
    public EntityUid OriginalMind;

    /// <summary>True when this body is the final incarnation after the Prime rift collapsed.</summary>
    [DataField]
    public bool FinalCarrier;
}
