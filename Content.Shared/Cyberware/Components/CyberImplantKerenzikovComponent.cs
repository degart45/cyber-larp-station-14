using Robust.Shared.GameObjects;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Kerenzikov: a military nervous system implant that speeds the owner up for a few seconds.
/// No time dilation dome and no damage on shutdown.
/// </summary>
[RegisterComponent]
public sealed partial class CyberImplantKerenzikovComponent : Component
{
    [DataField]
    public float Duration = 3.5f;

    [DataField]
    public float Cooldown = 16f;

    [DataField]
    public float HighCooldown = 12f;

    [DataField]
    public float OverclockedCooldown = 8f;

    /// <summary>Sprint speed multiplier on a poor or standard install.</summary>
    [DataField]
    public float SpeedMultiplier = 1.3f;

    /// <summary>Sprint speed multiplier on a high quality install.</summary>
    [DataField]
    public float HighSpeedMultiplier = 1.4f;

    /// <summary>Melee swing speed multiplier (shorter delay).</summary>
    [DataField]
    public float MeleeMultiplier = 1.2f;

    /// <summary>Gun fire delay multiplier: 0.75 means 25% shorter delay.</summary>
    [DataField]
    public float GunFireDelayMultiplier = 0.75f;

    /// <summary>Interval between afterimages in seconds.</summary>
    [DataField]
    public float GhostInterval = 0.15f;

    /// <summary>Neural load ratio that counts as cyberpsychosis and unlocks the overclocked stats.</summary>
    [DataField]
    public float OverclockedLoadRatio = 0.8f;
}
