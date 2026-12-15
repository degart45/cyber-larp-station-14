using Robust.Shared.GameObjects;
using Robust.Shared.GameStates;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Temporary adrenaline surge of the emergency pacemaker: a sprint speed boost for a few seconds.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class PacemakerAdrenalineComponent : Component
{
    /// <summary>Multiplier applied to the sprint speed.</summary>
    [DataField]
    public float SpeedMultiplier = 1.2f;
}
