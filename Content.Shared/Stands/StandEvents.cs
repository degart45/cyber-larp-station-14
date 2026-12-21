using System;
using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared.Stands;

public sealed partial class StandSummonEvent : InstantActionEvent;

public sealed partial class StandControlEvent : InstantActionEvent;

public sealed partial class StandTargetEvent : EntityTargetActionEvent;

public sealed partial class StandGravityImpulseEvent : InstantActionEvent;

public sealed partial class StandGravityPullEvent : WorldTargetActionEvent;

public sealed partial class StandGravityPushEvent : WorldTargetActionEvent;

public sealed partial class StandZeroGravityEvent : EntityTargetActionEvent;

public sealed partial class StandGravityAnomalyEvent : InstantActionEvent;

public sealed partial class StandFlightEvent : InstantActionEvent;

public sealed partial class StandMagbootsEvent : InstantActionEvent;

public sealed partial class StandSpaceMoveEvent : InstantActionEvent;

public sealed partial class StandPortalEvent : WorldTargetActionEvent;

public sealed partial class StandSpacePortalEvent : WorldTargetActionEvent;

public sealed partial class StandBluespaceEvent : InstantActionEvent;

public sealed partial class StandDivineLightEvent : InstantActionEvent;

public sealed partial class StandJudgmentEvent : WorldTargetActionEvent;

public sealed partial class StandSpawnInjectorEvent : InstantActionEvent;

[Serializable, NetSerializable]
public sealed partial class StandSteelBallWoundEvent : SimpleDoAfterEvent;
