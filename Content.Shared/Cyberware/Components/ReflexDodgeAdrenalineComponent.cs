using Robust.Shared.GameObjects;
using Robust.Shared.GameStates;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Short adrenaline surge after a successful reflex dodge: a small sprint speed boost for a
/// couple of seconds.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class ReflexDodgeAdrenalineComponent : Component
{
    /// <summary>Multiplier applied to the sprint speed.</summary>
    [DataField]
    public float SpeedMultiplier = 1.25f;

    /// <summary>Time the surge ends. Server side only.</summary>
    public TimeSpan EndTime;
}
