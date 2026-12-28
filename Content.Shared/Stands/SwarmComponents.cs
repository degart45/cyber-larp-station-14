using System.Collections.Generic;
using System.Numerics;
using Content.Shared.NPC.Prototypes;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Shared.Stands;

/// <summary>
/// Placed on the "Heart of the xeno" food item. Awakens the autonomous parasite when eaten.
/// </summary>
[RegisterComponent]
public sealed partial class XenoHeartComponent : Component
{
    /// <summary>
    /// The prototype spawned next to the eater.
    /// </summary>
    [DataField]
    public string StandProto = "MobHeartOfTheSwarm";

    /// <summary>
    /// Moves the eater's mind into the spawned stand.
    /// </summary>
    [DataField]
    public bool TransferMindToStand = true;

    /// <summary>
    /// The original body becomes a xeno ally when the heart is eaten.
    /// </summary>
    [DataField]
    public bool ConvertBodyToXeno = true;
}

/// <summary>
/// Marks the autonomous stand Heart of the Swarm. Holds its swarm and death state.
/// </summary>
[RegisterComponent]
public sealed partial class HeartOfTheSwarmComponent : Component
{
    [DataField]
    public int MaxMinions = 7;

    [DataField]
    public float DeathCollapseDelay = 5f;

    [DataField]
    public float SacrificeHeal = 45f;

    [DataField]
    public float SacrificeRange = 2f;

    [DataField]
    public float OverloadSeconds = 2.5f;

    public readonly List<EntityUid> Minions = new();

    public EntityUid? OriginalBody;

    public TimeSpan DeathCollapseAt;

    public bool Collapsed;
}

/// <summary>
/// Shared biomass resource of the Heart of the Swarm.
/// </summary>
[RegisterComponent]
public sealed partial class SwarmBiomassComponent : Component
{
    [DataField]
    public float Max = 100f;

    [DataField]
    public float Current = 50f;

    [DataField]
    public float RegenAmount = 1f;

    [DataField]
    public float RegenInterval = 5f;

    public TimeSpan NextRegen;
}

/// <summary>
/// Placed on every xeno spawned by the Heart of the Swarm.
/// </summary>
[RegisterComponent]
public sealed partial class SwarmMinionComponent : Component
{
    [DataField]
    public EntityUid Master;

    [DataField]
    public int BiomassCost;

    [DataField]
    public string Caste = "MobXenoParasite";

    [DataField]
    public bool InfectOnHit;

    [DataField]
    public bool SmallCaste;

    [DataField]
    public bool EchoOnDeath = true;

    [DataField]
    public float EchoDamage = 15f;

    [DataField]
    public float EchoRange = 3f;

    public EntityUid? SourceItem;

    public EntityUid? LastAttacker;

    public TimeSpan LastAttackTime;

    /// <summary>
    /// The item was consumed or the swarm collapsed; do not return it.
    /// </summary>
    public bool Consumed;

    public bool Collapsing;
}

public enum SwarmOrderType : byte
{
    Regroup,
    Attack,
    Guard
}

/// <summary>
/// Current swarm order of a minion.
/// </summary>
[RegisterComponent]
public sealed partial class SwarmOrderComponent : Component
{
    [DataField]
    public SwarmOrderType Order = SwarmOrderType.Guard;

    public EntityUid? OrderTarget;

    public Vector2 GuardPoint;

    public MapId GuardMapId;

    public TimeSpan NextThink;

    public TimeSpan NextAttack;
}

/// <summary>
/// Hive node structure. Heals the Heart of the Swarm nearby, spreads weeds and spawns parasites.
/// </summary>
[RegisterComponent]
public sealed partial class SwarmHiveNodeComponent : Component
{
    [DataField]
    public EntityUid? Master;

    [DataField]
    public float SpawnInterval = 30f;

    [DataField]
    public float HealRange = 8f;

    [DataField]
    public float HealPerSecond = 2f;

    [DataField]
    public float WeedInterval = 6f;

    public TimeSpan NextSpawn;

    public TimeSpan NextHeal;

    public TimeSpan NextWeeds;
}

/// <summary>
/// Marks a xeno weed turf. Used for virus infection, regeneration and hive growth.
/// </summary>
[RegisterComponent]
public sealed partial class XenoWeedsComponent : Component;

public enum XenoVirusStage : byte
{
    Incubation = 1,
    Overtaken = 2
}

/// <summary>
/// Xeno virus infection of a crew member.
/// Stage 1: incubation. Stage 2: the mind joins the swarm, faction becomes Xeno.
/// </summary>
[RegisterComponent]
public sealed partial class XenoVirusComponent : Component
{
    [DataField]
    public XenoVirusStage Stage = XenoVirusStage.Incubation;

    [DataField]
    public float IncubationSeconds = 90f;

    [DataField]
    public float CoughInterval = 9f;

    [DataField]
    public float RegenPerSecond = 0.5f;

    public EntityUid? Master;

    public TimeSpan StageStart;

    public TimeSpan NextCough;

    public TimeSpan NextRegen;

    public bool Applied;

    public bool OriginalFactionSaved;

    public List<ProtoId<NpcFactionPrototype>> OriginalFactions = new();
}

/// <summary>
/// Temporary debuff from the "Life overload" hit or the death echo.
/// Slows the victim and makes it take more damage from xenos.
/// </summary>
[RegisterComponent]
public sealed partial class LifeOverloadComponent : Component
{
    [DataField]
    public float SlowMultiplier = 0.6f;

    [DataField]
    public float XenoDamageMultiplier = 1.5f;

    [DataField]
    public float BlurMagnitude = 5f;

    public TimeSpan EndTime;

    public bool AppliedSpeed;

    public float SavedWalkModifier = 1f;

    public float SavedSprintModifier = 1f;

    public bool AddedBlur;
}
