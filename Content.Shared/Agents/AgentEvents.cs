using Content.Shared.Actions;

namespace Content.Shared.Agents;

public sealed partial class AgentOrderActionEvent : InstantActionEvent
{
    [DataField] public string Order = string.Empty;
}

public sealed partial class AgentOrderTargetActionEvent : EntityTargetActionEvent
{
    [DataField] public string Order = string.Empty;
}

public sealed partial class AgentOrderWorldActionEvent : WorldTargetActionEvent
{
    [DataField] public string Order = string.Empty;
}
