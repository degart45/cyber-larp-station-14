using Robust.Shared.GameObjects;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Ballistic corrector: a military eye implant that protects the owner from flashes unless the
/// install is poor, and paints bullet trajectories for the owner on the client.
/// </summary>
[RegisterComponent]
public sealed partial class CyberImplantBallisticCorrectorComponent : Component
{
    /// <summary>Radius of the trajectory overlay in tiles.</summary>
    [DataField]
    public float Range = 14f;
}
