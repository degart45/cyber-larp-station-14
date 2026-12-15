using Robust.Shared.GameObjects;
using Robust.Shared.GameStates;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Marker on a body running a kerenzikov boost. Networked, so the client can draw the pale
/// blue afterimages.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class ActiveKerenzikovComponent : Component
{
    [DataField]
    public float SpeedMultiplier = 1.3f;

    [DataField]
    public float MeleeMultiplier = 1.2f;

    [DataField]
    public float GhostInterval = 0.15f;

    /// <summary>Gun fire rate multiplier while the boost runs.</summary>
    [DataField]
    public float GunFireRateMultiplier = 1.25f;

    /// <summary>End of the boost.</summary>
    public TimeSpan EndTime;

    /// <summary>Next afterimage time.</summary>
    public TimeSpan NextGhost;
}
