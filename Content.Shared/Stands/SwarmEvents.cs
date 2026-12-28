using Content.Shared.Actions;

namespace Content.Shared.Stands;

// Heart of the Swarm actions.
public sealed partial class SwarmAwakenEvent : WorldTargetActionEvent;

public sealed partial class SwarmAbsorbEvent : EntityTargetActionEvent;

public sealed partial class SwarmSacrificeEvent : InstantActionEvent;

public sealed partial class SwarmInjectSporeEvent : EntityTargetActionEvent;

// Swarm command actions.
public sealed partial class SwarmCommandRegroupEvent : InstantActionEvent;

public sealed partial class SwarmCommandAttackEvent : EntityTargetActionEvent;

public sealed partial class SwarmCommandGuardEvent : InstantActionEvent;

public sealed partial class SwarmCommandVentEvent : InstantActionEvent;
