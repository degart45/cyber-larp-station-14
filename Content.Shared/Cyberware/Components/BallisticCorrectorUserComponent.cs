using Robust.Shared.GameObjects;
using Robust.Shared.GameStates;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Marker on a body with an installed ballistic corrector. The implant itself sits in a
/// container that clients never see, so this component tells the client to draw the overlay.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class BallisticCorrectorUserComponent : Component
{
    /// <summary>Radius of the trajectory overlay in tiles.</summary>
    [DataField]
    public float Range = 14f;
}
