using System.Linq;
using System.Numerics;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Agents;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Interaction.Events;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.Agents;

public sealed partial class AgentSystem : EntitySystem
{
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private IGameTiming _timing = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AgentBeaconComponent, UseInHandEvent>(OnBeaconUse);
        SubscribeLocalEvent<AgentCommanderComponent, AgentOrderActionEvent>(OnOrderAction);
        SubscribeLocalEvent<AgentCommanderComponent, AgentOrderTargetActionEvent>(OnOrderTargetAction);
        SubscribeLocalEvent<AgentCommanderComponent, AgentOrderWorldActionEvent>(OnOrderWorldAction);
        SubscribeLocalEvent<AgentComponent, ComponentShutdown>(OnAgentShutdown);
    }

    private void OnBeaconUse(EntityUid uid, AgentBeaconComponent beacon, UseInHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        if (!_prototype.HasIndex<EntityPrototype>(beacon.Agent))
            return;

        var agent = Spawn(beacon.Agent, _transform.GetMapCoordinates(args.User));
        var comp = EnsureComp<AgentComponent>(agent);
        comp.Commander = args.User;

        var commander = EnsureComp<AgentCommanderComponent>(args.User);
        commander.Agents.Add(agent);

        if (comp.Orders.Count > 0)
            comp.CurrentOrder = comp.Orders[0];

        SyncCommanderActions(args.User, commander);

        _popup.PopupEntity(Loc.GetString("agent-beacon-deployed"), args.User, args.User);
        QueueDel(uid);
    }

    private void OnAgentShutdown(EntityUid uid, AgentComponent comp, ComponentShutdown args)
    {
        if (comp.Commander is not { } commander)
            return;

        if (!TryComp<AgentCommanderComponent>(commander, out var commanderComp))
            return;

        if (!commanderComp.Agents.Remove(uid))
            return;

        SyncCommanderActions(commander, commanderComp);
    }

    /// <summary>
    /// Rebuilds the commander's action bar from the orders of all bound agents.
    /// </summary>
    private void SyncCommanderActions(EntityUid commander, AgentCommanderComponent commanderComp)
    {
        foreach (var actionUid in commanderComp.Actions.Values.ToArray())
        {
            _actions.RemoveAction(commander, actionUid);
            if (!Deleted(actionUid))
                QueueDel(actionUid);
        }
        commanderComp.Actions.Clear();

        foreach (var agentUid in commanderComp.Agents.ToArray())
        {
            if (Deleted(agentUid) || !TryComp<AgentComponent>(agentUid, out var agent))
            {
                commanderComp.Agents.Remove(agentUid);
                continue;
            }

            foreach (var orderId in agent.Orders)
            {
                if (commanderComp.Actions.ContainsKey(orderId))
                    continue;

                if (!_prototype.TryIndex<AgentOrderPrototype>(orderId, out var order))
                    continue;

                var actionUid = _actions.AddAction(commander, order.Action);
                if (actionUid != null)
                    commanderComp.Actions[orderId] = actionUid.Value;
            }
        }
    }

    private void OnOrderAction(EntityUid uid, AgentCommanderComponent comp, AgentOrderActionEvent args)
    {
        args.Handled = true;
        IssueOrder(uid, comp, args.Order);
    }

    private void OnOrderTargetAction(EntityUid uid, AgentCommanderComponent comp, AgentOrderTargetActionEvent args)
    {
        args.Handled = true;
        IssueOrder(uid, comp, args.Order, target: args.Target);
    }

    private void OnOrderWorldAction(EntityUid uid, AgentCommanderComponent comp, AgentOrderWorldActionEvent args)
    {
        args.Handled = true;
        IssueOrder(uid, comp, args.Order, coords: args.Target);
    }

    private void IssueOrder(EntityUid commander, AgentCommanderComponent comp, string orderId,
        EntityUid target = default, EntityCoordinates? coords = null)
    {
        if (!_prototype.TryIndex<AgentOrderPrototype>(orderId, out var order))
            return;

        foreach (var agentUid in comp.Agents.ToArray())
        {
            if (Deleted(agentUid) || !TryComp<AgentComponent>(agentUid, out var agent))
            {
                comp.Agents.Remove(agentUid);
                continue;
            }

            if (!agent.Orders.Contains(order.ID))
                continue;

            switch (order.Kind)
            {
                case AgentOrderKind.Dismiss:
                    QueueDel(agentUid);
                    break;
                case AgentOrderKind.Attack:
                    if (target == default || target == commander || target == agentUid)
                        continue;
                    agent.CurrentOrder = order.ID;
                    agent.Target = target;
                    agent.MoveTarget = null;
                    break;
                case AgentOrderKind.Move:
                    if (coords is not { } moveCoords)
                        continue;
                    agent.CurrentOrder = order.ID;
                    agent.MoveTarget = moveCoords;
                    agent.Target = null;
                    break;
                default:
                    agent.CurrentOrder = order.ID;
                    agent.Target = null;
                    agent.MoveTarget = null;
                    break;
            }
        }

        _popup.PopupEntity(Loc.GetString("agent-order-issued", ("order", Loc.GetString(order.Name))), commander, commander);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var curTime = _timing.CurTime;
        var query = EntityQueryEnumerator<AgentComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (Deleted(uid) || _mobState.IsDead(uid) || _mobState.IsCritical(uid))
                continue;

            if (comp.CurrentOrder is not { } orderId ||
                !_prototype.TryIndex<AgentOrderPrototype>(orderId, out var order))
            {
                if (comp.Orders.Count > 0)
                    comp.CurrentOrder = comp.Orders[0];
                continue;
            }

            switch (order.Kind)
            {
                case AgentOrderKind.Follow:
                    if (comp.Commander is { } commander && !Deleted(commander))
                        MoveTowards(uid, comp, commander, comp.FollowDistance, frameTime);
                    break;

                case AgentOrderKind.Move:
                    if (comp.MoveTarget is { } moveCoords)
                    {
                        var pos = _transform.GetMapCoordinates(uid);
                        var targetPos = _transform.ToMapCoordinates(moveCoords);
                        if (targetPos.MapId != pos.MapId)
                            comp.MoveTarget = null;
                        else if (MoveTowardsPoint(uid, comp, targetPos.Position, 0.5f, frameTime))
                            comp.MoveTarget = null;
                    }
                    break;

                case AgentOrderKind.Attack:
                    if (comp.Target is { } attackTarget &&
                        !Deleted(attackTarget) &&
                        !_mobState.IsDead(attackTarget) &&
                        !_mobState.IsCritical(attackTarget))
                    {
                        MoveTowards(uid, comp, attackTarget, comp.AttackRange * 0.8f, frameTime);

                        var pos = _transform.GetMapCoordinates(uid);
                        var targetPos = _transform.GetMapCoordinates(attackTarget);
                        if (pos.MapId == targetPos.MapId &&
                            (pos.Position - targetPos.Position).Length() <= comp.AttackRange &&
                            curTime >= comp.NextAttackTime)
                        {
                            comp.NextAttackTime = curTime + TimeSpan.FromSeconds(comp.MeleeCooldown);
                            var damage = new DamageSpecifier(
                                _prototype.Index<DamageTypePrototype>(comp.MeleeDamageType),
                                comp.MeleeDamage);
                            _damageable.TryChangeDamage(attackTarget, damage, true, origin: uid);
                        }
                    }
                    else
                    {
                        comp.Target = null;
                        if (comp.Orders.Contains("AgentOrderFollow"))
                            comp.CurrentOrder = "AgentOrderFollow";
                    }
                    break;
            }
        }
    }

    private void MoveTowards(EntityUid uid, AgentComponent comp, EntityUid target, float stopDistance, float frameTime)
    {
        var pos = _transform.GetMapCoordinates(uid);
        var targetPos = _transform.GetMapCoordinates(target);
        if (pos.MapId != targetPos.MapId)
            return;

        MoveTowardsPoint(uid, comp, targetPos.Position, stopDistance, frameTime, pos);
    }

    private bool MoveTowardsPoint(EntityUid uid, AgentComponent comp, Vector2 targetPos, float stopDistance,
        float frameTime, MapCoordinates? current = null)
    {
        var pos = current ?? _transform.GetMapCoordinates(uid);
        var delta = targetPos - pos.Position;
        var dist = delta.Length();
        if (dist <= stopDistance)
            return true;

        var step = MathF.Min(comp.MoveSpeed * frameTime, dist - stopDistance);
        if (step <= 0f)
            return false;

        _transform.SetMapCoordinates(uid, new MapCoordinates(pos.Position + delta.Normalized() * step, pos.MapId));
        return false;
    }
}
