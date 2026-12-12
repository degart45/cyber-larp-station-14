using Robust.Shared.GameObjects;
using Robust.Shared.Serialization;

namespace Content.Shared.Cyberware;

/// <summary>
/// Which procedure the terminal is running.
/// </summary>
[Serializable, NetSerializable]
public enum CyberwareOperationKind : byte
{
    Install,
    Extract,
}

/// <summary>
/// Server side state of the procedure that is in progress on a terminal.
/// </summary>
public sealed class CyberwareOperation
{
    public EntityUid Operator;
    public EntityUid Patient;

    /// <summary>
    /// Chip that goes in on install, or the chip that comes out on extract.
    /// </summary>
    public EntityUid? Implant;

    public CyberwareZone Zone;
    public CyberwareOperationKind Kind;
    public int TotalChecks;

    /// <summary>
    /// Misses reported by the operator so far. Every miss hurts the patient at once.
    /// </summary>
    public int MissCount;
}

/// <summary>
/// Sent to the operator only: start the skill check ring on their screen.
/// </summary>
[Serializable, NetSerializable]
public sealed class CyberwareStartSkillcheckMessage : EntityEventArgs
{
    public NetEntity Console { get; }

    /// <summary>
    /// How many checks the series has: 5 for civilian chips, 7 for military chips.
    /// </summary>
    public int TotalChecks { get; }

    /// <summary>
    /// True when the operator works on their own body.
    /// </summary>
    public bool IsSelfOperation { get; }

    /// <summary>
    /// Needle speed in degrees per second.
    /// </summary>
    public float AngularSpeed { get; }

    /// <summary>
    /// Width of the success arc in degrees.
    /// </summary>
    public float SuccessArc { get; }

    public CyberwareOperationKind Kind { get; }
    public CyberwareZone Zone { get; }

    public CyberwareStartSkillcheckMessage(
        NetEntity console,
        int totalChecks,
        bool isSelfOperation,
        float angularSpeed,
        float successArc,
        CyberwareOperationKind kind,
        CyberwareZone zone)
    {
        Console = console;
        TotalChecks = totalChecks;
        IsSelfOperation = isSelfOperation;
        AngularSpeed = angularSpeed;
        SuccessArc = successArc;
        Kind = kind;
        Zone = zone;
    }
}

/// <summary>
/// Operator client to server: the needle left the arc. Sent at once, not at the end.
/// </summary>
[Serializable, NetSerializable]
public sealed class CyberwareSkillcheckMissMessage : EntityEventArgs
{
    public NetEntity Console { get; }

    public CyberwareSkillcheckMissMessage(NetEntity console)
    {
        Console = console;
    }
}

/// <summary>
/// Operator client to server: the whole series is done.
/// </summary>
[Serializable, NetSerializable]
public sealed class CyberwareSkillcheckCompleteMessage : EntityEventArgs
{
    public NetEntity Console { get; }
    public int MissCount { get; }

    public CyberwareSkillcheckCompleteMessage(NetEntity console, int missCount)
    {
        Console = console;
        MissCount = missCount;
    }
}

/// <summary>
/// Stops the procedure: the operator aborted it, or the server dropped it because the
/// patient stood up or the device lost power.
/// </summary>
[Serializable, NetSerializable]
public sealed class CyberwareCancelSkillcheckMessage : EntityEventArgs
{
    public NetEntity Console { get; }

    public CyberwareCancelSkillcheckMessage(NetEntity console)
    {
        Console = console;
    }
}
