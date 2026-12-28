using System.Linq;
using System.Numerics;
using Content.Server.Atmos.Piping.Unary.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Stands;
using Robust.Shared.Map;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.Stands;

/// <summary>
/// Rat King style swarm command actions: regroup, attack target, guard territory and vent hunt.
/// Minions walk to their targets with physics velocity instead of teleporting.
/// </summary>
public sealed partial class SwarmCommandSystem : EntitySystem
{
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private SwarmMinionSystem _minions = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;

    private static readonly ProtoId<DamageTypePrototype> SlashDamageType = "Slash";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HeartOfTheSwarmComponent, SwarmCommandRegroupEvent>(OnCommandRegroup);
        SubscribeLocalEvent<HeartOfTheSwarmComponent, SwarmCommandAttackEvent>(OnCommandAttack);
        SubscribeLocalEvent<HeartOfTheSwarmComponent, SwarmCommandGuardEvent>(OnCommandGuard);
        SubscribeLocalEvent<HeartOfTheSwarmComponent, SwarmCommandVentEvent>(OnCommandVent);
    }

    private void OnCommandRegroup(EntityUid uid, HeartOfTheSwarmComponent comp, SwarmCommandRegroupEvent args)
    {
        args.Handled = true;
        var heartPos = _transform.GetMapCoordinates(uid);
        var count = 0;

        foreach (var minion in _minions.GetMinions(uid))
        {
            var order = EnsureComp<SwarmOrderComponent>(minion);
            order.Order = SwarmOrderType.Regroup;
            order.OrderTarget = uid;
            order.GuardPoint = heartPos.Position;
            order.GuardMapId = heartPos.MapId;
            count++;
        }

        _popup.PopupEntity(count > 0 ? $"Рой стягивается к Сердцу ({count})." : "Рой пуст.", uid, uid);
    }

    private void OnCommandAttack(EntityUid uid, HeartOfTheSwarmComponent comp, SwarmCommandAttackEvent args)
    {
        args.Handled = true;
        var target = args.Target;
        if (Deleted(target) || target == uid)
            return;

        var heartPos = _transform.GetMapCoordinates(uid);
        var count = 0;

        foreach (var minion in _minions.GetMinions(uid))
        {
            var pos = _transform.GetMapCoordinates(minion);
            if (pos.MapId != heartPos.MapId || (pos.Position - heartPos.Position).Length() > 15f)
                continue;

            var order = EnsureComp<SwarmOrderComponent>(minion);
            order.Order = SwarmOrderType.Attack;
            order.OrderTarget = target;
            count++;
        }

        _popup.PopupEntity(count > 0 ? $"Рой атакует цель ({count})." : "В радиусе 15 тайлов нет миньонов.", uid, uid);
    }

    private void OnCommandGuard(EntityUid uid, HeartOfTheSwarmComponent comp, SwarmCommandGuardEvent args)
    {
        args.Handled = true;
        var heartPos = _transform.GetMapCoordinates(uid);
        var count = 0;

        foreach (var minion in _minions.GetMinions(uid))
        {
            var order = EnsureComp<SwarmOrderComponent>(minion);
            order.Order = SwarmOrderType.Guard;
            order.OrderTarget = null;
            order.GuardPoint = heartPos.Position;
            order.GuardMapId = heartPos.MapId;
            count++;
        }

        _popup.PopupEntity(count > 0 ? $"Рой охраняет территорию ({count})." : "Рой пуст.", uid, uid);
    }

    private void OnCommandVent(EntityUid uid, HeartOfTheSwarmComponent comp, SwarmCommandVentEvent args)
    {
        args.Handled = true;
        var heartPos = _transform.GetMapCoordinates(uid);
        var vents = new List<EntityUid>();

        var ventQuery = EntityQueryEnumerator<GasVentPumpComponent>();
        while (ventQuery.MoveNext(out var vent, out _))
        {
            if (Deleted(vent))
                continue;
            var ventPos = _transform.GetMapCoordinates(vent);
            if (ventPos.MapId != heartPos.MapId)
                continue;
            if ((ventPos.Position - heartPos.Position).Length() > 200f)
                continue;
            vents.Add(vent);
        }

        if (vents.Count == 0)
        {
            _popup.PopupEntity("Поблизости нет вентиляций.", uid, uid);
            return;
        }

        var count = 0;
        foreach (var minion in _minions.GetMinions(uid))
        {
            if (!TryComp<SwarmMinionComponent>(minion, out var minionComp) || !minionComp.SmallCaste)
                continue;

            var vent = vents[Random.Shared.Next(vents.Count)];
            var ventPos = _transform.GetMapCoordinates(vent);
            _transform.SetMapCoordinates(minion, ventPos);

            var order = EnsureComp<SwarmOrderComponent>(minion);
            order.Order = SwarmOrderType.Guard;
            order.OrderTarget = null;
            order.GuardPoint = ventPos.Position;
            order.GuardMapId = ventPos.MapId;
            count++;
        }

        _popup.PopupEntity(count > 0 ? $"Мелкие касты уходят в вентиляцию ({count})." : "Нет мелких каст для вентиляции.", uid, uid);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<SwarmOrderComponent, SwarmMinionComponent>();
        while (query.MoveNext(out var uid, out var order, out var minion))
        {
            if (Deleted(uid) || minion.Collapsing || Deleted(minion.Master) || HasComp<SwarmHiveNodeComponent>(uid))
                continue;

            if (_timing.CurTime < order.NextThink)
                continue;

            order.NextThink = _timing.CurTime + TimeSpan.FromSeconds(0.25);

            var myPos = _transform.GetMapCoordinates(uid);

            switch (order.Order)
            {
                case SwarmOrderType.Regroup:
                {
                    if (Deleted(minion.Master))
                        break;
                    var masterPos = _transform.GetMapCoordinates(minion.Master);
                    if (masterPos.MapId != myPos.MapId)
                        break;
                    var delta = masterPos.Position - myPos.Position;
                    if (delta.Length() > 2f)
                        StepToward(uid, myPos, masterPos.Position, 1.4f);
                    else
                        StopMinion(uid);
                    break;
                }
                case SwarmOrderType.Attack:
                {
                    if (order.OrderTarget is not { } target || Deleted(target))
                    {
                        order.Order = SwarmOrderType.Guard;
                        order.OrderTarget = null;
                        order.GuardPoint = myPos.Position;
                        order.GuardMapId = myPos.MapId;
                        break;
                    }

                    var targetPos = _transform.GetMapCoordinates(target);
                    if (targetPos.MapId != myPos.MapId)
                        break;

                    var delta = targetPos.Position - myPos.Position;
                    var dist = delta.Length();
                    if (dist > 1.25f)
                    {
                        StepToward(uid, myPos, targetPos.Position, 1.6f);
                    }
                    else
                    {
                        StopMinion(uid);
                        if (_timing.CurTime >= order.NextAttack)
                        {
                            order.NextAttack = _timing.CurTime + TimeSpan.FromSeconds(1);
                            var amount = minion.Caste switch
                            {
                                "MobXenoParasite" => 6,
                                "MobXenoRunner" => 6,
                                "MobXenoDrone" => 8,
                                "MobXenoLurker" => 10,
                                "MobXenoSpitter" => 8,
                                "MobXenoDefender" => 8,
                                "MobXenoRavager" => 14,
                                _ => 0
                            };
                            if (amount > 0)
                            {
                                var damage = new DamageSpecifier(_prototype.Index(SlashDamageType), amount);
                                _damageable.TryChangeDamage(target, damage, origin: uid);
                            }
                        }
                    }
                    break;
                }
                case SwarmOrderType.Guard:
                {
                    if (myPos.MapId == order.GuardMapId)
                    {
                        var delta = order.GuardPoint - myPos.Position;
                        if (delta.Length() > 5f)
                            StepToward(uid, myPos, order.GuardPoint, 1.2f);
                        else
                            StopMinion(uid);
                    }
                    break;
                }
            }
        }
    }

    /// <summary>
    /// Walks the minion toward the target point. The maxStep value is tiles per 0.25 s think tick.
    /// </summary>
    private void StepToward(EntityUid uid, MapCoordinates myPos, Vector2 targetPos, float maxStep)
    {
        if (!TryComp<PhysicsComponent>(uid, out var physics))
            return;

        var delta = targetPos - myPos.Position;
        var dist = delta.Length();
        if (dist <= 0.05f)
        {
            StopMinion(uid);
            return;
        }

        var speed = maxStep * 4f;
        var velocity = delta / dist * MathF.Min(speed, dist * 4f);
        _physics.SetLinearVelocity(uid, velocity, body: physics);
    }

    private void StopMinion(EntityUid uid)
    {
        if (TryComp<PhysicsComponent>(uid, out var physics))
            _physics.SetLinearVelocity(uid, Vector2.Zero, body: physics);
    }
}
