using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared.Cyberware;

/// <summary>
/// Server DoAfter event for a ripperdoc install or extract procedure.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class CyberwareProcedureDoAfterEvent : SimpleDoAfterEvent;

/// <summary>
/// Server DoAfter event for an implant rework station upgrade.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class CyberwareReworkDoAfterEvent : SimpleDoAfterEvent;
