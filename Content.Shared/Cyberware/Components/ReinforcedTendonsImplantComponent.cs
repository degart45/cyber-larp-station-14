using Robust.Shared.GameObjects;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Reinforced leg tendons: a civilian leg implant that shortens stuns and grants a short leap.
/// Only the server reads these fields.
/// </summary>
[RegisterComponent]
public sealed partial class ReinforcedTendonsComponent : Component
{
    /// <summary>Neural load ratio that counts as cyberpsychosis and unlocks the overclocked stats.</summary>
    [DataField]
    public float OverclockedLoadRatio = 0.8f;

    /// <summary>Safety timeout of a leap in seconds.</summary>
    [DataField]
    public float LeapTimeout = 1.2f;

    /// <summary>Movement per tick below this value counts as a wall and ends the leap.</summary>
    [DataField]
    public float StuckEpsilon = 0.01f;

    /// <summary>Stun and knockdown duration reduction for a poor install.</summary>
    [DataField]
    public float PoorStunReduction = 0.1f;

    /// <summary>Stun and knockdown duration reduction for a standard install.</summary>
    [DataField]
    public float StandardStunReduction = 0.2f;

    /// <summary>Stun and knockdown duration reduction for a high quality install.</summary>
    [DataField]
    public float HighStunReduction = 0.35f;

    /// <summary>Stun and knockdown duration reduction while overclocked.</summary>
    [DataField]
    public float OverclockedStunReduction = 0.5f;

    /// <summary>Leap distance in tiles for a poor install.</summary>
    [DataField]
    public float PoorLeapDistance = 2.2f;

    /// <summary>Leap distance in tiles for a standard install.</summary>
    [DataField]
    public float StandardLeapDistance = 3f;

    /// <summary>Leap distance in tiles for a high quality install.</summary>
    [DataField]
    public float HighLeapDistance = 4f;

    /// <summary>Leap distance in tiles while overclocked.</summary>
    [DataField]
    public float OverclockedLeapDistance = 5f;

    /// <summary>Extra leap speed in tiles per second for a poor install.</summary>
    [DataField]
    public float PoorSpeedBonus = 4f;

    /// <summary>Extra leap speed in tiles per second for a standard install.</summary>
    [DataField]
    public float StandardSpeedBonus = 6f;

    /// <summary>Extra leap speed in tiles per second for a high quality install.</summary>
    [DataField]
    public float HighSpeedBonus = 8f;

    /// <summary>Extra leap speed in tiles per second while overclocked.</summary>
    [DataField]
    public float OverclockedSpeedBonus = 10f;

    /// <summary>Action cooldown in seconds for a poor install.</summary>
    [DataField]
    public float PoorCooldown = 16f;

    /// <summary>Action cooldown in seconds for a standard install.</summary>
    [DataField]
    public float StandardCooldown = 12f;

    /// <summary>Action cooldown in seconds for a high quality install.</summary>
    [DataField]
    public float HighCooldown = 9f;

    /// <summary>Action cooldown in seconds while overclocked.</summary>
    [DataField]
    public float OverclockedCooldown = 5f;

    /// <summary>Passive walk and run speed multiplier for a poor install.</summary>
    [DataField]
    public float PoorSpeedMultiplier = 1.05f;

    /// <summary>Passive walk and run speed multiplier for a standard install.</summary>
    [DataField]
    public float StandardSpeedMultiplier = 1.10f;

    /// <summary>Passive walk and run speed multiplier for a high quality install.</summary>
    [DataField]
    public float HighSpeedMultiplier = 1.15f;

    /// <summary>Passive walk and run speed multiplier while overclocked.</summary>
    [DataField]
    public float OverclockedSpeedMultiplier = 1.22f;
}
