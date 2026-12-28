using System.Linq;
using Content.Server.Ghost.Roles.Components;
using Content.Shared.Atmos.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Eye.Blinding.Components;
using Content.Shared.Eye.Blinding.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Item;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Slippery;
using Content.Shared.Stands;
using Content.Shared.Temperature.Components;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.Stands;

/// <summary>
/// Manages swarm minions: setup, hidden source items, death echo, cleanup.
/// </summary>
public sealed partial class SwarmMinionSystem : EntitySystem
{
    public const string SourceContainerId = "swarm_source";

    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MovementModStatusSystem _movementMod = default!;
    [Dependency] private BlurryVisionSystem _blurry = default!;
    [Dependency] private XenoVirusSystem _virus = default!;

    private static readonly ProtoId<DamageTypePrototype> BluntDamageType = "Blunt";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SwarmMinionComponent, ComponentShutdown>(OnMinionShutdown);
        SubscribeLocalEvent<SwarmMinionComponent, MobStateChangedEvent>(OnMinionStateChanged);
        SubscribeLocalEvent<SwarmMinionComponent, BeforeDamageChangedEvent>(OnMinionBeforeDamage);
        SubscribeLocalEvent<SwarmMinionComponent, MeleeHitEvent>(OnMinionMeleeHit);
    }

    public void SetupMinion(EntityUid minion, EntityUid master, string caste, int cost, bool infectOnHit, bool smallCaste, EntityUid? sourceItem)
    {
        var comp = EnsureComp<SwarmMinionComponent>(minion);
        comp.Master = master;
        comp.Caste = caste;
        comp.BiomassCost = cost;
        comp.InfectOnHit = infectOnHit;
        comp.SmallCaste = smallCaste;
        comp.SourceItem = sourceItem;
        comp.Collapsing = false;
        comp.Consumed = false;

        EnsureComp<SwarmOrderComponent>(minion);

        var gravity = EnsureComp<MovementIgnoreGravityComponent>(minion);
        gravity.Weightless = true;
        Dirty(minion, gravity);
        EnsureComp<CanMoveInAirComponent>(minion);
        EnsureComp<NoSlipComponent>(minion);

        if (TryComp<TemperatureDamageComponent>(minion, out var temp))
        {
            temp.ColdDamageThreshold = -1000f;
            temp.HeatDamageThreshold = 5000f;
        }

        if (TryComp<MovedByPressureComponent>(minion, out var pressure))
            pressure.Enabled = false;

        RemComp<GhostRoleComponent>(minion);
        RemComp<GhostTakeoverAvailableComponent>(minion);

        if (sourceItem is { } item && !Deleted(item))
        {
            var container = _container.EnsureContainer<Container>(minion, SourceContainerId);
            if (!_container.Insert(item, container))
                QueueDel(item);
        }

        if (TryComp<HeartOfTheSwarmComponent>(master, out var heart))
        {
            heart.Minions.RemoveAll(m => Deleted(m));
            if (!heart.Minions.Contains(minion))
                heart.Minions.Add(minion);
        }
    }

    public List<EntityUid> GetMinions(EntityUid master)
    {
        var result = new List<EntityUid>();
        if (!TryComp<HeartOfTheSwarmComponent>(master, out var heart))
            return result;

        foreach (var minion in heart.Minions)
        {
            if (!Deleted(minion) && HasComp<SwarmMinionComponent>(minion))
                result.Add(minion);
        }

        heart.Minions.Clear();
        heart.Minions.AddRange(result);
        return result;
    }

    public EntityUid? FindNearestMinion(EntityUid master, float range)
    {
        var masterPos = _transform.GetMapCoordinates(master);
        EntityUid? best = null;
        var bestDist = range;

        foreach (var minion in GetMinions(master))
        {
            var pos = _transform.GetMapCoordinates(minion);
            if (pos.MapId != masterPos.MapId)
                continue;
            var dist = (pos.Position - masterPos.Position).Length();
            if (dist <= bestDist)
            {
                bestDist = dist;
                best = minion;
            }
        }

        return best;
    }

    /// <summary>
    /// The minion is consumed by the sacrifice merge: the source item is not returned.
    /// </summary>
    public void ConsumeMinion(EntityUid minion)
    {
        if (!TryComp<SwarmMinionComponent>(minion, out var comp) || comp.Collapsing)
            return;

        comp.Consumed = true;
        comp.Collapsing = true;
        RemoveFromMaster(comp, minion);
        QueueDel(minion);
    }

    /// <summary>
    /// Collapses the minion: the hidden source item returns to the floor or scrap appears.
    /// </summary>
    public void CollapseMinion(EntityUid minion, bool returnItem = true)
    {
        if (Deleted(minion) || !TryComp<SwarmMinionComponent>(minion, out var comp) || comp.Collapsing)
            return;

        comp.Collapsing = true;
        var coords = Transform(minion).Coordinates;
        if (returnItem)
            ReturnContents(minion, comp, coords);
        RemoveFromMaster(comp, minion);
        QueueDel(minion);
    }

    private void OnMinionShutdown(EntityUid uid, SwarmMinionComponent comp, ComponentShutdown args)
    {
        if (comp.Collapsing)
            return;

        comp.Collapsing = true;
        ReturnContents(uid, comp, Transform(uid).Coordinates);
        RemoveFromMaster(comp, uid);
    }

    private void OnMinionStateChanged(EntityUid uid, SwarmMinionComponent comp, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead || comp.Collapsing)
            return;

        comp.Collapsing = true;

        if (comp.EchoOnDeath &&
            comp.LastAttacker is { } attacker &&
            !Deleted(attacker) &&
            _timing.CurTime - comp.LastAttackTime <= TimeSpan.FromSeconds(5) &&
            TryComp<MobStateComponent>(attacker, out var attackerState) &&
            _mobState.IsAlive(attacker, attackerState))
        {
            var attackerPos = _transform.GetMapCoordinates(attacker);
            var selfPos = _transform.GetMapCoordinates(uid);
            if (attackerPos.MapId == selfPos.MapId &&
                (attackerPos.Position - selfPos.Position).Length() <= comp.EchoRange)
            {
                var damage = new DamageSpecifier(_prototype.Index(BluntDamageType), FixedPoint2.New(comp.EchoDamage));
                _damageable.TryChangeDamage(attacker, damage, origin: uid);
                ApplyOverload(attacker, 2.5f, 0f, 0.6f);
                _popup.PopupEntity("Эхо жизни: предсмертный всплеск поражает убийцу!", attacker, attacker);
            }
        }

        var coords = Transform(uid).Coordinates;
        ReturnContents(uid, comp, coords);
        RemoveFromMaster(comp, uid);
        QueueDel(uid);
    }

    private void OnMinionBeforeDamage(EntityUid uid, SwarmMinionComponent comp, ref BeforeDamageChangedEvent args)
    {
        if (args.Origin is { } origin && origin != uid && origin != comp.Master && HasComp<MobStateComponent>(origin))
        {
            comp.LastAttacker = origin;
            comp.LastAttackTime = _timing.CurTime;
        }
    }

    private void OnMinionMeleeHit(EntityUid uid, SwarmMinionComponent comp, MeleeHitEvent args)
    {
        if (!comp.InfectOnHit || !args.IsHit || comp.Collapsing)
            return;

        foreach (var target in args.HitEntities)
        {
            if (target == uid || target == comp.Master || Deleted(target))
                continue;
            if (!TryComp<MobStateComponent>(target, out var state) || !_mobState.IsAlive(target, state))
                continue;
            _virus.Infect(target, comp.Master);
        }
    }

    private void ReturnContents(EntityUid uid, SwarmMinionComponent comp, EntityCoordinates coords)
    {
        if (comp.Consumed)
            return;

        if (comp.SourceItem is { } item && !Deleted(item))
        {
            if (_container.TryGetContainer(uid, SourceContainerId, out var container) && container.ContainedEntities.Count > 0)
                _container.EmptyContainer(container, true, coords);
            else
                _transform.SetCoordinates(item, coords);
            comp.SourceItem = null;
            return;
        }

        if (!HasComp<SwarmHiveNodeComponent>(uid))
            Spawn("SheetSteel1", coords);
    }

    private void RemoveFromMaster(SwarmMinionComponent comp, EntityUid minionUid)
    {
        if (Deleted(comp.Master))
            return;

        if (TryComp<HeartOfTheSwarmComponent>(comp.Master, out var heart))
            heart.Minions.RemoveAll(m => Deleted(m) || m == minionUid);
    }

    private void ApplyOverload(EntityUid target, float seconds, float blur, float slow)
    {
        var comp = EnsureComp<LifeOverloadComponent>(target);
        comp.EndTime = _timing.CurTime + TimeSpan.FromSeconds(seconds);

        _movementMod.TryAddMovementSpeedModDuration(target, "FlashSlowdownStatusEffect", TimeSpan.FromSeconds(seconds), slow);

        if (blur > 0f)
        {
            _blurry.SetBlur(target, blur);
            comp.AddedBlur = true;
            comp.BlurMagnitude = blur;
        }
    }
}
