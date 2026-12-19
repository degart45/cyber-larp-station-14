using Robust.Shared.GameStates;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.Agents;

public enum AgentOrderKind : byte
{
    Follow,
    Hold,
    Move,
    Attack,
    Dismiss
}

/// <summary>
/// Describes one order that a commander can give to an agent.
/// Define new orders in YAML without code changes.
/// </summary>
[Prototype]
public sealed partial class AgentOrderPrototype : IPrototype
{
    [IdDataField] public string ID { get; private set; } = default!;

    /// <summary>
    /// Localization key for the order name.
    /// </summary>
    [DataField] public string Name = string.Empty;

    /// <summary>
    /// Localization key for the order description.
    /// </summary>
    [DataField] public string Description = string.Empty;

    /// <summary>
    /// Action prototype that issues this order.
    /// </summary>
    [DataField(required: true)] public string Action = default!;

    [DataField] public AgentOrderKind Kind = AgentOrderKind.Follow;
}

/// <summary>
/// Placed on a deployable NPC agent. Lists the orders the agent accepts.
/// </summary>
[RegisterComponent]
public sealed partial class AgentComponent : Component
{
    [DataField] public EntityUid? Commander;

    /// <summary>
    /// Order prototype IDs this agent accepts.
    /// </summary>
    [DataField] public List<string> Orders = new();

    [DataField] public string? CurrentOrder;

    [DataField] public EntityUid? Target;

    [DataField] public EntityCoordinates? MoveTarget;

    [DataField] public float MoveSpeed = 5f;

    [DataField] public float FollowDistance = 2f;

    [DataField] public float AttackRange = 1.2f;

    [DataField] public float MeleeDamage = 10f;

    [DataField] public string MeleeDamageType = "Blunt";

    [DataField] public float MeleeCooldown = 1f;

    [DataField] public TimeSpan NextAttackTime;
}

/// <summary>
/// Placed on the player who commands agents. Tracks bound agents and granted order actions.
/// </summary>
[RegisterComponent]
public sealed partial class AgentCommanderComponent : Component
{
    [DataField] public HashSet<EntityUid> Agents = new();

    [DataField] public Dictionary<string, EntityUid> Actions = new();
}

/// <summary>
/// Item that deploys an agent prototype from YAML and binds it to the user.
/// </summary>
[RegisterComponent]
public sealed partial class AgentBeaconComponent : Component
{
    [DataField(required: true)] public string Agent = default!;
}
