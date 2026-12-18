using Robust.Shared.GameObjects;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Temporary movement slow applied to the viral AI or the body it controls by a cyberdeck hack.
/// </summary>
[RegisterComponent]
public sealed partial class BlackwallSlowedComponent : Component
{
    /// <summary>Time when the slow ends.</summary>
    [DataField]
    public TimeSpan EndTime;

    /// <summary>Movement speed multiplier while the slow lasts.</summary>
    [DataField]
    public float SpeedMultiplier = 0.4f;
}
