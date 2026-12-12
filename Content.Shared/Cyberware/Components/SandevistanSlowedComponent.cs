using Robust.Shared.GameObjects;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Marker for a living thing caught inside a sandevistan field. Removed again as soon as the
/// creature leaves the field or the field ends.
/// </summary>
[RegisterComponent]
public sealed partial class SandevistanSlowedComponent : Component
{
    [DataField]
    public float SpeedMultiplier = 0.28f;

    [DataField]
    public float AttackRateMultiplier = 0.66f;
}
