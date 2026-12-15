using Robust.Shared.GameObjects;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Marker for a blade spawned into the hand by a mantis blades implant. The blade is bound to
/// the implant and is deleted as soon as it leaves the hand or the implant is removed.
/// </summary>
[RegisterComponent]
public sealed partial class MantisBladeItemComponent : Component
{
    /// <summary>Implant that spawned this blade.</summary>
    [ViewVariables]
    public EntityUid Implant;

    /// <summary>Body that owns the implant and holds the blade.</summary>
    [ViewVariables]
    public EntityUid Body;
}
