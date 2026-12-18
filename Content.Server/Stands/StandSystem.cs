using System.Linq;
using System.Numerics;
using Content.Server.Chat.Systems;
using Content.Server.Mind;
using Content.Server.Singularity.Components;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Interaction.Events;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Humanoid;
using Content.Shared.Movement.Components;
using Content.Shared.Popups;
using Content.Shared.Slippery;
using Content.Shared.Stands;
using Content.Shared.Teleportation;
using Content.Shared.Teleportation.Components;
using Content.Shared.Teleportation.Systems;
using Content.Shared.Throwing;
using Content.Shared.UserInterface;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Containers;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.Stands;

public sealed partial class StandSystem : EntitySystem
{
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private MindSystem _mind = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private ThrowingSystem _throw = default!;
    [Dependency] private LinkedEntitySystem _link = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private SharedTeleportLocationsSystem _teleportLocations = default!;

    private const string PortalProto = "StandPortal";
    private const string GravityAnomalyProto = "StandGravityAnomaly";
    private const string PatchInjectorProto = "StandPatchInjector";
    private static readonly ProtoId<DamageTypePrototype> BluntType = "Blunt";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<StandInjectorComponent, UseInHandEvent>(OnInjectorUse);
        SubscribeLocalEvent<StandComponent, BeforeDamageChangedEvent>(OnBeforeStandDamage);

        // Common actions can be used by the master and by the stand itself (when controlled).
        SubscribeLocalEvent<StandOwnerComponent, StandSummonEvent>((uid, _, args) => HandleSummon(uid, args));
        SubscribeLocalEvent<StandComponent, StandSummonEvent>((_, _, args) => args.Handled = true);

        SubscribeLocalEvent<StandOwnerComponent, StandControlEvent>((uid, _, args) => HandleControl(uid, args));
        SubscribeLocalEvent<StandComponent, StandControlEvent>((uid, _, args) => HandleControl(uid, args));

        SubscribeLocalEvent<StandOwnerComponent, StandTargetEvent>((uid, _, args) => HandleTarget(uid, args));
        SubscribeLocalEvent<StandComponent, StandTargetEvent>((uid, _, args) => HandleTarget(uid, args));

        // The robust power (gravity).
        SubscribeLocalEvent<StandOwnerComponent, StandGravityImpulseEvent>((uid, _, args) => HandleGravityImpulse(uid, args));
        SubscribeLocalEvent<StandComponent, StandGravityImpulseEvent>((uid, _, args) => HandleGravityImpulse(uid, args));

        SubscribeLocalEvent<StandOwnerComponent, StandGravityPullEvent>((uid, _, args) => HandleGravityPull(uid, args, true));
        SubscribeLocalEvent<StandComponent, StandGravityPullEvent>((uid, _, args) => HandleGravityPull(uid, args, true));

        SubscribeLocalEvent<StandOwnerComponent, StandGravityPushEvent>((uid, _, args) => HandleGravityPull(uid, args, false));
        SubscribeLocalEvent<StandComponent, StandGravityPushEvent>((uid, _, args) => HandleGravityPull(uid, args, false));

        SubscribeLocalEvent<StandOwnerComponent, StandZeroGravityEvent>((uid, _, args) => HandleZeroGravity(uid, args));
        SubscribeLocalEvent<StandComponent, StandZeroGravityEvent>((uid, _, args) => HandleZeroGravity(uid, args));

        SubscribeLocalEvent<StandOwnerComponent, StandGravityAnomalyEvent>((uid, _, args) => HandleGravityAnomaly(uid, args));
        SubscribeLocalEvent<StandComponent, StandGravityAnomalyEvent>((uid, _, args) => HandleGravityAnomaly(uid, args));

        SubscribeLocalEvent<StandOwnerComponent, StandFlightEvent>((uid, _, args) => HandleFlight(uid, args));
        SubscribeLocalEvent<StandComponent, StandFlightEvent>((uid, _, args) => HandleFlight(uid, args));

        SubscribeLocalEvent<StandOwnerComponent, StandMagbootsEvent>((uid, _, args) => HandleMagboots(uid, args));
        SubscribeLocalEvent<StandComponent, StandMagbootsEvent>((uid, _, args) => HandleMagboots(uid, args));

        SubscribeLocalEvent<StandOwnerComponent, StandSpaceMoveEvent>((uid, _, args) => HandleSpaceMove(uid, args));
        SubscribeLocalEvent<StandComponent, StandSpaceMoveEvent>((uid, _, args) => HandleSpaceMove(uid, args));

        // Falled from heaven (portals).
        SubscribeLocalEvent<StandOwnerComponent, StandPortalEvent>((uid, _, args) => HandlePortal(uid, args));
        SubscribeLocalEvent<StandComponent, StandPortalEvent>((uid, _, args) => HandlePortal(uid, args));

        SubscribeLocalEvent<StandOwnerComponent, StandSpacePortalEvent>((uid, _, args) => HandleSpacePortal(uid, args));
        SubscribeLocalEvent<StandComponent, StandSpacePortalEvent>((uid, _, args) => HandleSpacePortal(uid, args));

        SubscribeLocalEvent<StandOwnerComponent, StandBluespaceEvent>((uid, _, args) => HandleBluespace(uid, args));
        SubscribeLocalEvent<StandComponent, StandBluespaceEvent>((uid, _, args) => HandleBluespace(uid, args));

        SubscribeLocalEvent<StandOwnerComponent, StandSpawnInjectorEvent>((uid, _, args) => HandleSpawnInjector(uid, args));
        SubscribeLocalEvent<StandComponent, StandSpawnInjectorEvent>((uid, _, args) => HandleSpawnInjector(uid, args));
    }

    private void OnInjectorUse(EntityUid uid, StandInjectorComponent injector, UseInHandEvent args)
    {
        if (args.Handled)
            return;

        var user = args.User;

        if (injector.IsPatchInjector)
        {
            args.Handled = true;
            if (!TryComp<StandOwnerComponent>(user, out var owner) || owner.Kind != StandKind.FalledFromHeaven || !HasComp<HumanoidProfileComponent>(user))
            {
                _popup.PopupEntity(owner is { Kind: StandKind.PatchToHeaven }
                    ? "The patch to heaven is already awake."
                    : "The injector rejects you.", user, user);
                return;
            }

            EntityUid? oldStand = null;
            StandComponent? oldComp = null;
            if (owner.Stand is { } s && !Deleted(s) && TryComp<StandComponent>(s, out var sc))
            {
                oldStand = s;
                oldComp = sc;
            }

            // The injector awakens the god form right away.
            Awaken(oldStand, oldComp, owner, user);
            QueueDel(uid);
            return;
        }

        if (HasComp<StandOwnerComponent>(user))
        {
            _popup.PopupEntity("You already have a stand.", user, user);
            return;
        }

        var comp = EnsureComp<StandOwnerComponent>(user);
        comp.Kind = injector.Kind;
        GrantActions(user, injector.Kind);
        _popup.PopupEntity("You feel a strange presence.", user, user);
        QueueDel(uid);
        args.Handled = true;
    }

    private static readonly string[] RobustPowerActions =
    {
        "ActionStandGravityImpulse",
        "ActionStandGravityPull",
        "ActionStandGravityPush",
        "ActionStandZeroGravity",
        "ActionStandGravityAnomaly",
        "ActionStandFlight",
        "ActionStandMagboots",
        "ActionStandSpaceMove",
    };

    private static readonly string[] FalledActions =
    {
        "ActionStandPortal",
        "ActionStandSpacePortal",
        "ActionStandBluespace",
        "ActionStandSpawnInjector",
    };

    private List<string> GetActionIds(StandKind kind)
    {
        var ids = new List<string>
        {
            "ActionStandSummon",
            "ActionStandControl",
            "ActionStandTarget",
        };

        switch (kind)
        {
            case StandKind.RobustPower:
                ids.AddRange(RobustPowerActions);
                break;
            case StandKind.FalledFromHeaven:
                ids.AddRange(FalledActions);
                break;
            case StandKind.PatchToHeaven:
                ids.AddRange(RobustPowerActions);
                ids.AddRange(new[]
                {
                    "ActionStandPortal",
                    "ActionStandSpacePortal",
                    "ActionStandBluespace",
                });
                break;
        }

        return ids;
    }

    private bool HasAction(EntityUid target, string prototypeId)
    {
        if (!TryComp<ActionsComponent>(target, out var actionsComponent))
            return false;

        foreach (var action in actionsComponent.Actions)
        {
            if (MetaData(action).EntityPrototype?.ID == prototypeId)
                return true;
        }

        return false;
    }

    private void GrantActions(EntityUid target, StandKind kind)
    {
        foreach (var id in GetActionIds(kind))
        {
            if (!HasAction(target, id))
                _actions.AddAction(target, id);
        }
    }

    private void ClearStandActions(EntityUid target)
    {
        if (!TryComp<ActionsComponent>(target, out var actionsComponent))
            return;

        foreach (var actionId in actionsComponent.Actions.ToArray())
        {
            if (MetaData(actionId).EntityPrototype?.ID?.StartsWith("ActionStand") != true)
                continue;

            _actions.RemoveAction(target, actionId);
            QueueDel(actionId);
        }
    }

    private bool TryResolve(EntityUid performer, out EntityUid stand, out EntityUid master,
        out StandOwnerComponent? owner, out StandComponent? comp)
    {
        stand = EntityUid.Invalid;
        master = EntityUid.Invalid;
        owner = null;
        comp = null;

        if (TryComp<StandComponent>(performer, out var sc))
        {
            comp = sc;
            stand = performer;
            master = sc.Master;
            TryComp(master, out owner);
            return !Deleted(master);
        }

        if (TryComp<StandOwnerComponent>(performer, out var oc))
        {
            owner = oc;
            master = performer;
            if (oc.Stand is { } s && !Deleted(s) && TryComp<StandComponent>(s, out var sc2))
            {
                stand = s;
                comp = sc2;
            }
                        else if (!oc.ForeverLost && oc.Kind != StandKind.PatchToHeaven)
            {
                // Using an ability without a summoned stand summons the stand first.
                stand = SpawnStand(master, oc);
                comp = Comp<StandComponent>(stand);
            }
            else
            {
                stand = master;
            }
            return true;
        }

        return false;
    }

    private void HandleSummon(EntityUid performer, StandSummonEvent args)
    {
        args.Handled = true;
        if (!TryComp<StandOwnerComponent>(performer, out var owner))
            return;

        if (owner.ForeverLost)
        {
            _popup.PopupEntity("Your stand is gone forever.", performer, performer);
            return;
        }

        if (owner.Stand is { } existing && !Deleted(existing))
        {
            if (TryComp<StandComponent>(existing, out var oldComp))
                DespawnStand(existing, oldComp, owner, false);
            return;
        }

        SpawnStand(performer, owner);
    }

    private EntityUid SpawnStand(EntityUid master, StandOwnerComponent owner)
    {
        var dwarf = MetaData(master).EntityPrototype?.ID == "MobDwarf";
        var proto = owner.Kind switch
        {
            StandKind.FalledFromHeaven => dwarf ? "MobStandFallenFromHeavenDwarf" : "MobStandFallenFromHeaven",
            StandKind.PatchToHeaven => "MobStandPatchToHeaven",
            _ => dwarf ? "MobStandRobustPowerDwarf" : "MobStandRobustPower",
        };

        // A dwarf master gets a squished stand too.
        var stand = Spawn(proto, _transform.GetMapCoordinates(master));
        var comp = Comp<StandComponent>(stand);
        comp.Master = master;
        comp.Kind = owner.Kind;
        owner.Stand = stand;

        GrantActions(master, owner.Kind);
        GrantActions(stand, owner.Kind);
        _popup.PopupEntity("The stand appears.", master, master);
        return stand;
    }

    private void HandleControl(EntityUid performer, StandControlEvent args)
    {
        args.Handled = true;
        if (!TryResolve(performer, out var stand, out var master, out _, out var comp) || comp == null)
            return;

        if (!comp.Controlled)
        {
            if (Deleted(master) || !TryComp<MindContainerComponent>(master, out var mc) || mc.Mind is not { } mindId)
            {
                _popup.PopupEntity("You have no mind to transfer.", performer, performer);
                return;
            }

            if (_mobState.IsIncapacitated(master))
            {
                _popup.PopupEntity("You are too weak to take control.", master, master);
                return;
            }

            comp.Controlled = true;
            comp.ControllerMind = mindId;
            _mind.TransferTo(mindId, stand, ghostCheckOverride: true);
        }
        else
        {
            var mindId = comp.ControllerMind;
            comp.Controlled = false;
            comp.ControllerMind = null;

            if (mindId is { } mind && !Deleted(master))
                _mind.TransferTo(mind, master, ghostCheckOverride: true);
        }
    }

    private void HandleTarget(EntityUid performer, StandTargetEvent args)
    {
        args.Handled = true;
        if (!TryResolve(performer, out _, out var master, out _, out var comp) || comp == null)
            return;

        if (args.Target == master || args.Target == comp.Master)
            return;

        comp.Target = args.Target;
        _popup.PopupEntity($"Target set: {MetaData(args.Target).EntityName}", performer, performer);
    }

    private void HandleGravityImpulse(EntityUid performer, StandGravityImpulseEvent args)
    {
        args.Handled = true;
        if (!TryResolve(performer, out var stand, out var master, out _, out var comp))
            return;

        var center = comp != null && !Deleted(stand) ? stand : master;
        var centerPos = _transform.GetMapCoordinates(center);
        var entities = _lookup.GetEntitiesInRange(centerPos, 6f);

        foreach (var ent in entities)
        {
            if (ent == center || ent == master || !HasComp<PhysicsComponent>(ent))
                continue;

            var pos = _transform.GetMapCoordinates(ent);
            if (pos.MapId != centerPos.MapId)
                continue;

            var dir = pos.Position - centerPos.Position;
            if (dir.LengthSquared() < 0.01f)
                continue;

            _throw.TryThrow(ent, dir, 8f, user: center, recoil: false);
        }
    }

    private void HandleGravityPull(EntityUid performer, WorldTargetActionEvent args, bool pull)
    {
        args.Handled = true;
        if (!TryResolve(performer, out var stand, out var master, out _, out var comp))
            return;

        var center = comp != null && !Deleted(stand) ? stand : master;
        var centerPos = _transform.GetMapCoordinates(center);
        var targetPos = _transform.ToMapCoordinates(args.Target);
        if (targetPos.MapId != centerPos.MapId)
            return;

        var found = _lookup.GetEntitiesIntersecting(targetPos)
            .Where(e => e != center && e != master && HasComp<PhysicsComponent>(e))
            .ToList();

        if (found.Count == 0)
            return;

        foreach (var ent in found)
        {
            var pos = _transform.GetMapCoordinates(ent);
            var dir = pull ? centerPos.Position - pos.Position : pos.Position - centerPos.Position;
            if (dir.LengthSquared() < 0.01f)
                continue;

            _throw.TryThrow(ent, dir, pull ? 15f : 12f, user: center, recoil: false);
        }
    }

    private void HandleZeroGravity(EntityUid performer, StandZeroGravityEvent args)
    {
        args.Handled = true;
        if (!TryResolve(performer, out _, out _, out _, out _))
            return;

        var target = args.Target;
        if (Deleted(target))
            return;

        EnsureComp<MovementIgnoreGravityComponent>(target);
        _popup.PopupEntity("Gravity lost for a minute.", target, target);

        var query = EntityQueryEnumerator<StandComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.Master == performer || uid == performer)
            {
                comp.ZeroGTarget = target;
                comp.ZeroGEnd = _timing.CurTime + TimeSpan.FromMinutes(1);
                return;
            }
        }
    }

    private void HandleGravityAnomaly(EntityUid performer, StandGravityAnomalyEvent args)
    {
        args.Handled = true;
        if (!TryResolve(performer, out var stand, out var master, out _, out var comp) || comp == null)
            return;

        if (comp.GravityAnomaly is { } existing && !Deleted(existing))
        {
            QueueDel(existing);
            comp.GravityAnomaly = null;
            _popup.PopupEntity("The anomaly collapses.", performer, performer);
            return;
        }

        var origin = !Deleted(stand) ? stand : master;
        var anomaly = Spawn(GravityAnomalyProto, _transform.GetMapCoordinates(origin));
        comp.GravityAnomaly = anomaly;
        _popup.PopupEntity("A gravity anomaly forms.", performer, performer);
    }

    private void HandleFlight(EntityUid performer, StandFlightEvent args)
    {
        args.Handled = true;
        if (!TryResolve(performer, out var stand, out _, out _, out var comp) || comp == null || Deleted(stand))
            return;

        comp.Flying = !comp.Flying;
        if (comp.Flying)
        {
            EnsureComp<CanMoveInAirComponent>(stand);
            EnsureComp<MovementIgnoreGravityComponent>(stand);
            if (TryComp<PhysicsComponent>(stand, out var physics))
                _physics.SetBodyStatus(stand, physics, BodyStatus.InAir);
        }
        else
        {
            RemComp<CanMoveInAirComponent>(stand);
            RemComp<MovementIgnoreGravityComponent>(stand);
            if (TryComp<PhysicsComponent>(stand, out var physics))
                _physics.SetBodyStatus(stand, physics, BodyStatus.OnGround);
        }

        _popup.PopupEntity(comp.Flying ? "Flight on." : "Flight off.", performer, performer);
    }

    private void HandleMagboots(EntityUid performer, StandMagbootsEvent args)
    {
        args.Handled = true;
        if (!TryResolve(performer, out var stand, out _, out _, out var comp) || comp == null || Deleted(stand))
            return;

        comp.Magboots = !comp.Magboots;
        if (comp.Magboots)
            EnsureComp<NoSlipComponent>(stand);
        else
            RemComp<NoSlipComponent>(stand);

        _popup.PopupEntity(comp.Magboots ? "Magnetic grip on." : "Magnetic grip off.", performer, performer);
    }

    private void HandleSpaceMove(EntityUid performer, StandSpaceMoveEvent args)
    {
        args.Handled = true;
        if (!TryResolve(performer, out var stand, out _, out _, out var comp) || comp == null || Deleted(stand))
            return;

        comp.SpaceMove = !comp.SpaceMove;
        if (comp.SpaceMove)
            EnsureComp<MovementIgnoreGravityComponent>(stand);
        else
            RemComp<MovementIgnoreGravityComponent>(stand);

        _popup.PopupEntity(comp.SpaceMove ? "Space movement on." : "Space movement off.", performer, performer);
    }

    private void HandlePortal(EntityUid performer, StandPortalEvent args)
    {
        args.Handled = true;
        if (!TryResolve(performer, out _, out _, out _, out var comp) || comp == null)
            return;

        if (comp.FirstPortal is { } p1 && !Deleted(p1) && comp.SecondPortal is { } p2 && !Deleted(p2))
        {
            QueueDel(p1);
            QueueDel(p2);
            comp.FirstPortal = null;
            comp.SecondPortal = null;
            _popup.PopupEntity("Portals closed.", performer, performer);
            return;
        }

        var portal = Spawn(PortalProto, args.Target);
        if (comp.FirstPortal is not { } first || Deleted(first))
        {
            comp.FirstPortal = portal;
            _popup.PopupEntity("First portal opened.", performer, performer);
        }
        else
        {
            comp.SecondPortal = portal;
            _link.TryLink(first, portal, true);
            _popup.PopupEntity("Second portal opened.", performer, performer);
        }
    }

    private void HandleSpacePortal(EntityUid performer, StandSpacePortalEvent args)
    {
        args.Handled = true;
        if (!TryResolve(performer, out _, out _, out _, out var comp) || comp == null)
            return;

        if (comp.SpacePortal is { } sp && !Deleted(sp))
        {
            QueueDel(sp);
            if (comp.SpaceExitPortal is { } ep && !Deleted(ep))
                QueueDel(ep);
            comp.SpacePortal = null;
            comp.SpaceExitPortal = null;
            _popup.PopupEntity("Space portal closed.", performer, performer);
            return;
        }

        var entry = Spawn(PortalProto, args.Target);
        var entryPos = _transform.GetMapCoordinates(entry);
        var exit = Spawn(PortalProto, new MapCoordinates(entryPos.Position + new Vector2(800f, 800f), entryPos.MapId));
        _link.TryLink(entry, exit, true);

        // Pull everyone nearby into the portal.
        var well = EnsureComp<GravityWellComponent>(entry);
        well.MaxRange = 6f;
        well.BaseRadialAcceleration = 9f;

        comp.SpacePortal = entry;
        comp.SpaceExitPortal = exit;
        _popup.PopupEntity("A portal to space tears open.", performer, performer);
    }

    private void HandleBluespace(EntityUid performer, StandBluespaceEvent args)
    {
        args.Handled = true;
        if (!TryResolve(performer, out var stand, out _, out _, out var comp) || comp == null)
            return;

        if (Deleted(stand))
            return;

        if (!TryComp<TeleportLocationsComponent>(stand, out _))
            return;

        // Bluespace jump: the panel shows the station warp points and teleports the stand.
        _teleportLocations.SetTeleportTarget(stand, stand);
        RaiseLocalEvent(stand, new BeforeActivatableUIOpenEvent(performer));
        _ui.TryOpenUi(stand, TeleportLocationUiKey.Key, performer);
    }

    private void HandleSpawnInjector(EntityUid performer, StandSpawnInjectorEvent args)
    {
        args.Handled = true;
        if (!TryResolve(performer, out var stand, out _, out _, out var comp) || comp == null)
            return;

        var origin = !Deleted(stand) ? stand : comp.Master;
        Spawn(PatchInjectorProto, _transform.GetMapCoordinates(origin));
        _popup.PopupEntity("An injector falls out of the portal.", performer, performer);
    }

        private void OnBeforeStandDamage(EntityUid uid, StandComponent comp, ref BeforeDamageChangedEvent args)
    {
        // The patch to heaven is invulnerable. Other stands take damage themselves.
        if (comp.Kind == StandKind.PatchToHeaven)
            args.Cancelled = true;
    }

    private void DespawnStand(EntityUid stand, StandComponent comp, StandOwnerComponent owner, bool fromCrit)
    {
        if (Deleted(stand))
            return;

        if (fromCrit && owner.Awakened && comp.Kind == StandKind.FalledFromHeaven && !Deleted(comp.Master) && HasComp<HumanoidProfileComponent>(comp.Master))
        {
            Awaken(stand, comp, owner, comp.Master);
            return;
        }

                // Drop any items the stand is carrying so they are not lost on recall.
        if (!Deleted(stand))
        {
            var dropPos = _transform.GetMapCoordinates(stand);
            var dropCoords = _transform.ToCoordinates(dropPos);
            foreach (var container in _container.GetAllContainers(stand))
                _container.EmptyContainer(container, destination: dropCoords);
        }

        // Remove any actions granted to the stand so they don't linger at its spot.
        if (!Deleted(stand))
        {
            if (TryComp<ActionsComponent>(stand, out var standActions))
            {
                foreach (var actionId in standActions.Actions.ToArray())
                {
                    _actions.RemoveAction(stand, actionId);
                    QueueDel(actionId);
                }
            }
        }

        Cleanup(comp);

        if (owner.Stand == stand)
            owner.Stand = null;

        if (comp.Controlled && comp.ControllerMind is { } mindId)
        {
            comp.Controlled = false;
            comp.ControllerMind = null;
            if (!Deleted(comp.Master))
                _mind.TransferTo(mindId, comp.Master, ghostCheckOverride: true);
        }

        QueueDel(stand);
    }

    private void Awaken(EntityUid? oldStand, StandComponent? oldComp, StandOwnerComponent owner, EntityUid master)
    {
        var pos = oldStand is { } os && !Deleted(os)
            ? _transform.GetMapCoordinates(os)
            : _transform.GetMapCoordinates(master);
        var patch = Spawn("MobStandPatchToHeaven", pos);
        var comp = Comp<StandComponent>(patch);
        comp.Master = master;
        comp.Kind = StandKind.PatchToHeaven;

        owner.Kind = StandKind.PatchToHeaven;
        owner.Awakened = true;
        owner.Stand = patch;

        if (oldComp is { Controlled: true, ControllerMind: { } mindId })
        {
            comp.Controlled = true;
            comp.ControllerMind = mindId;
            _mind.TransferTo(mindId, patch, ghostCheckOverride: true);
        }

        // The owner changes stand kind: replace old actions with the new set.
        if (!Deleted(master))
        {
            ClearStandActions(master);
            GrantActions(master, StandKind.PatchToHeaven);
        }

        GrantActions(patch, StandKind.PatchToHeaven);
        if (oldStand is { } old && !Deleted(old) && TryComp<ActionsComponent>(old, out var oldActions))
        {
            foreach (var actionId in oldActions.Actions.ToArray())
            {
                _actions.RemoveAction(old, actionId);
                QueueDel(actionId);
            }
        }
        if (oldComp != null)
            Cleanup(oldComp);
        if (oldStand is { } old2 && !Deleted(old2))
            QueueDel(old2);

        AnnouncePatchAwakened();
        if (!Deleted(master))
            _popup.PopupEntity("The patch to heaven has awakened.", master, master);
    }

    private void AnnouncePatchAwakened()
    {
        _chat.DispatchGlobalAnnouncement(
            Loc.GetString("stand-patch-awakened-announcement"),
            Loc.GetString("stand-patch-awakened-sender"),
            playSound: true,
            colorOverride: Color.White);
    }

    private void Cleanup(StandComponent comp)
    {
        foreach (var portal in new[] { comp.FirstPortal, comp.SecondPortal, comp.SpacePortal, comp.SpaceExitPortal })
        {
            if (portal is { } p && !Deleted(p))
                QueueDel(p);
        }

        comp.FirstPortal = null;
        comp.SecondPortal = null;
        comp.SpacePortal = null;
        comp.SpaceExitPortal = null;

        if (comp.GravityAnomaly is { } anomaly && !Deleted(anomaly))
            QueueDel(anomaly);
        comp.GravityAnomaly = null;

        if (comp.ZeroGTarget is { } zg && !Deleted(zg))
            RemComp<MovementIgnoreGravityComponent>(zg);
        comp.ZeroGTarget = null;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var curTime = _timing.CurTime;
        var query = EntityQueryEnumerator<StandComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (Deleted(uid))
                continue;

                        // The master is gone.
            if (Deleted(comp.Master) || !TryComp<StandOwnerComponent>(comp.Master, out var owner))
            {
                if (TryComp<ActionsComponent>(uid, out var goneActions))
                {
                    foreach (var actionId in goneActions.Actions.ToArray())
                    {
                        _actions.RemoveAction(uid, actionId);
                        QueueDel(actionId);
                    }
                }
                Cleanup(comp);
                QueueDel(uid);
                continue;
            }

            // Zero gravity expires.
            if (comp.ZeroGTarget is { } zg)
            {
                if (Deleted(zg) || curTime >= comp.ZeroGEnd)
                {
                    if (!Deleted(zg))
                        RemComp<MovementIgnoreGravityComponent>(zg);
                    comp.ZeroGTarget = null;
                }
            }

            // Damageable stands are removed when they are beaten down.
            if (comp.Kind != StandKind.PatchToHeaven &&
                (_mobState.IsCritical(uid) || _mobState.IsDead(uid)))
            {
                DespawnStand(uid, comp, owner, true);
                continue;
            }

            // Range limit.
            if (comp.MaxRange > 0f)
            {
                var masterPos = _transform.GetMapCoordinates(comp.Master);
                var standPos = _transform.GetMapCoordinates(uid);
                if (masterPos.MapId == standPos.MapId &&
                    (masterPos.Position - standPos.Position).Length() > comp.MaxRange)
                {
                    DespawnStand(uid, comp, owner, false);
                    continue;
                }
            }

            // The master died while controlling the stand: the stand is lost forever.
            if (comp.Controlled && _mobState.IsDead(comp.Master))
            {
                var mindId = comp.ControllerMind;
                comp.Controlled = false;
                comp.ControllerMind = null;
                owner.ForeverLost = true;
                owner.Stand = null;
                if (TryComp<ActionsComponent>(uid, out var ctrlActions))
                {
                    foreach (var actionId in ctrlActions.Actions.ToArray())
                    {
                        _actions.RemoveAction(uid, actionId);
                        QueueDel(actionId);
                    }
                }
                Cleanup(comp);
                if (mindId is { } mind)
                    _mind.TransferTo(mind, comp.Master, ghostCheckOverride: true);
                QueueDel(uid);
                continue;
            }

            // Target chase.
            if (comp.Target is { } target)
            {
                if (Deleted(target) || _mobState.IsDead(target))
                {
                    comp.Target = null;
                }
                else
                {
                    Chase(uid, comp, target, frameTime);
                }
            }
        }
    }

    private void Chase(EntityUid uid, StandComponent comp, EntityUid target, float frameTime)
    {
        var standPos = _transform.GetMapCoordinates(uid);
        var targetPos = _transform.GetMapCoordinates(target);

        if (standPos.MapId != targetPos.MapId)
        {
            comp.Target = null;
            return;
        }

        if (Deleted(comp.Master))
            return;

        var delta = targetPos.Position - standPos.Position;
        var dist = delta.Length();

        if (dist > comp.ViewRange)
        {
            comp.Target = null;
            return;
        }

        var attackRange = comp.AttackRange > 0f ? comp.AttackRange : 1.2f;
        var stopDist = attackRange * 0.7f;
        if (dist > stopDist)
        {
            var step = MathF.Min(comp.MoveSpeed * frameTime, dist - stopDist);
            var newPos = standPos.Position + delta.Normalized() * step;

            // The robust power tries to stay in range of its master.
            if (comp.MaxRange > 0f)
            {
                var masterPos = _transform.GetMapCoordinates(comp.Master);
                if (masterPos.MapId == standPos.MapId)
                {
                    var toMaster = masterPos.Position - newPos;
                    if (toMaster.Length() > comp.MaxRange)
                        newPos = masterPos.Position - toMaster.Normalized() * comp.MaxRange;
                }
            }

            _transform.SetMapCoordinates(uid, new MapCoordinates(newPos, standPos.MapId));
            standPos = _transform.GetMapCoordinates(uid);
            delta = targetPos.Position - standPos.Position;
            dist = delta.Length();
        }

        if (dist <= attackRange && _timing.CurTime >= comp.NextAttackTime)
        {
            comp.NextAttackTime = _timing.CurTime + TimeSpan.FromSeconds(comp.MeleeCooldown);
            var damage = new DamageSpecifier(_prototype.Index<DamageTypePrototype>(comp.MeleeDamageType), comp.MeleeDamage);
            _damageable.TryChangeDamage(target, damage, true, origin: uid);
        }
    }
}
