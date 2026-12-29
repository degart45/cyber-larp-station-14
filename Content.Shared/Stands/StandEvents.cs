using System;
using System.Collections.Generic;
using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Robust.Shared.GameObjects;
using Robust.Shared.Serialization;

namespace Content.Shared.Stands;

public sealed partial class StandSummonEvent : InstantActionEvent;

public sealed partial class StandControlEvent : InstantActionEvent;

public sealed partial class StandTargetEvent : EntityTargetActionEvent;

public sealed partial class StandCancelTargetEvent : InstantActionEvent;

public sealed partial class StandBlockEvent : EntityTargetActionEvent;

public sealed partial class StandGravityImpulseEvent : InstantActionEvent;

public sealed partial class StandGravityPullEvent : WorldTargetActionEvent;

public sealed partial class StandGravityPushEvent : WorldTargetActionEvent;

public sealed partial class StandZeroGravityEvent : EntityTargetActionEvent;

public sealed partial class StandGravityAnomalyEvent : InstantActionEvent;

public sealed partial class StandGravityOrbitEvent : InstantActionEvent;

public sealed partial class StandFlightEvent : InstantActionEvent;

public sealed partial class StandMagbootsEvent : InstantActionEvent;

public sealed partial class StandSpaceMoveEvent : InstantActionEvent;

public sealed partial class StandPortalEvent : WorldTargetActionEvent;

public sealed partial class StandSpacePortalEvent : WorldTargetActionEvent;

public sealed partial class StandBluespaceEvent : InstantActionEvent;

public sealed partial class StandDivineLightEvent : InstantActionEvent;

public sealed partial class StandJudgmentEvent : WorldTargetActionEvent;

public sealed partial class StandSacredNovaEvent : InstantActionEvent;

public sealed partial class StandSpawnInjectorEvent : InstantActionEvent;

public sealed partial class StandAcousticJumpEvent : WorldTargetActionEvent;

public sealed partial class StandSoundCannonEvent : WorldTargetActionEvent;

public sealed partial class StandSoundClapEvent : InstantActionEvent;

public sealed partial class StandUltrasoundEvent : InstantActionEvent;

public sealed partial class StandSoundStrikeEvent : InstantActionEvent;

// The assassin.
public sealed partial class StandAssassinOrderEvent : EntityTargetActionEvent;

public sealed partial class StandAssassinCancelOrderEvent : InstantActionEvent;

public sealed partial class StandAssassinPowerStrikeEvent : EntityTargetActionEvent;

public sealed partial class StandAssassinBreakCuffsEvent : InstantActionEvent;

public sealed partial class StandAssassinLightningStrikeEvent : EntityTargetActionEvent;

public sealed partial class StandAssassinRageEvent : InstantActionEvent;

public sealed partial class StandAssassinHoldEvent : InstantActionEvent;

// The assassin requiem.
public sealed partial class StandAssassinCancelRequiemEvent : InstantActionEvent;

public sealed partial class StandAssassinMorphEvent : InstantActionEvent;

public sealed partial class StandAssassinAssignWardEvent : EntityTargetActionEvent;

public sealed partial class StandAssassinCancelWardEvent : InstantActionEvent;

public sealed partial class StandAssassinGiveItemEvent : EntityTargetActionEvent;

public sealed partial class StandAssassinWardAttackEvent : EntityTargetActionEvent;

public sealed partial class StandAssassinHealEvent : InstantActionEvent;

public sealed partial class StandAssassinStunPulseEvent : InstantActionEvent;

public sealed partial class StandAssassinHideEvent : InstantActionEvent;

public sealed partial class StandAssassinBarrageEvent : EntityTargetActionEvent;


[Serializable, NetSerializable]
public enum StandMorphUiKey : byte
{
    Key
}

[Serializable, NetSerializable]
public sealed class StandMorphEntry
{
    public readonly string ProtoId;
    public readonly string Name;
    public readonly NetEntity? Source;

    public StandMorphEntry(string protoId, string name, NetEntity? source = null)
    {
        ProtoId = protoId;
        Name = name;
        Source = source;
    }
}

[Serializable, NetSerializable]
public sealed class StandMorphUiState : BoundUserInterfaceState
{
    public readonly string? CurrentProto;
    public readonly string? CurrentName;
    public readonly NetEntity? CurrentSource;
    public readonly bool IsMorphed;
    public readonly List<StandMorphEntry> Entries;

    public StandMorphUiState(string? currentProto, string? currentName, NetEntity? currentSource, bool isMorphed, List<StandMorphEntry> entries)
    {
        CurrentProto = currentProto;
        CurrentName = currentName;
        CurrentSource = currentSource;
        IsMorphed = isMorphed;
        Entries = entries;
    }
}

[Serializable, NetSerializable]
public sealed class StandMorphSelectMessage : BoundUserInterfaceMessage
{
    public readonly string ProtoId;
    public readonly NetEntity? Source;

    public StandMorphSelectMessage(string protoId, NetEntity? source = null)
    {
        ProtoId = protoId;
        Source = source;
    }
}

[Serializable, NetSerializable]
public sealed class StandMorphReturnMessage : BoundUserInterfaceMessage
{
}

[Serializable, NetSerializable]
public sealed partial class StandSteelBallWoundEvent : SimpleDoAfterEvent;
