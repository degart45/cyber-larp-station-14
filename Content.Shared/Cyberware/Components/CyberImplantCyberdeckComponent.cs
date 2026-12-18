using Robust.Shared.GameObjects;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Cyberdeck implant of a netrunner: passive viral AI vision, hack resistance and three active
/// quickhacks (implant overload, remote hack, trace).
/// </summary>
[RegisterComponent]
public sealed partial class CyberImplantCyberdeckComponent : Component
{
    /// <summary>Range of the passive viral AI sight, in tiles.</summary>
    [DataField]
    public float SightRange = 10f;

    /// <summary>
    /// Multiplier applied to hacking and takeover resistance against the viral AI. A future AI
    /// system reads this through <c>CyberdeckSystem.GetHackResistanceMultiplier</c>.
    /// </summary>
    [DataField]
    public float HackResistanceMultiplier = 1.35f;

    /// <summary>Overload script: targeting range in tiles.</summary>
    [DataField]
    public float OverloadRange = 6f;

    /// <summary>Overload script: cooldown in seconds.</summary>
    [DataField]
    public float OverloadCooldown = 25f;

    /// <summary>Overload script: temporary neural load added to the target, in load percent.</summary>
    [DataField]
    public float OverloadLoadBonus = 25f;

    /// <summary>Overload script: duration of the temporary load, in seconds.</summary>
    [DataField]
    public float OverloadDuration = 15f;

    /// <summary>Remote hack script: targeting range in tiles.</summary>
    [DataField]
    public float HackRange = 6f;

    /// <summary>Remote hack script: cooldown in seconds.</summary>
    [DataField]
    public float HackCooldown = 30f;

    /// <summary>Remote hack script: implant ability lockout on a human target, in seconds.</summary>
    [DataField]
    public float HackLockDuration = 4f;

    /// <summary>Remote hack script: lockout with a high quality install, in seconds.</summary>
    [DataField]
    public float HackLockDurationHigh = 5f;

    /// <summary>Trace script: targeting range in tiles.</summary>
    [DataField]
    public float TraceRange = 10f;

    /// <summary>Trace script: cooldown in seconds.</summary>
    [DataField]
    public float TraceCooldown = 30f;

    /// <summary>Trace script: direct stability damage to the viral AI.</summary>
    [DataField]
    public float TraceStabilityDamage = 20f;

    /// <summary>Trace script: RAM burned from the viral AI.</summary>
    [DataField]
    public float TraceRamBurn = 25f;

    /// <summary>Trace script: exposure duration in seconds.</summary>
    [DataField]
    public float TraceExposureDuration = 20f;

    /// <summary>Trace script: reveal range for the runner while the AI is exposed, in tiles.</summary>
    [DataField]
    public float TraceRevealRange = 18f;
}
