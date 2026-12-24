using System;
using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared.Stands;

public sealed partial class StandSummonEvent : InstantActionEvent;

public sealed partial class StandControlEvent : InstantActionEvent;

public sealed partial class StandTargetEvent : EntityTargetActionEvent;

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
public sealed partial class StandAssassinBleedEvent : EntityTargetActionEvent;

public sealed partial class StandAssassinBreakCuffsEvent : InstantActionEvent;

public sealed partial class StandAssassinStunEvent : EntityTargetActionEvent;

public sealed partial class StandAssassinAppointEvent : EntityTargetActionEvent;

public sealed partial class StandAssassinBlockEvent : InstantActionEvent;

public sealed partial class StandAssassinBarrageEvent : EntityTargetActionEvent;

public sealed partial class StandAssassinHealEvent : InstantActionEvent;

public sealed partial class StandAssassinCancelRequiemEvent : InstantActionEvent;

[Serializable, NetSerializable]
public sealed partial class StandSteelBallWoundEvent : SimpleDoAfterEvent;
