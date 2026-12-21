using System.Linq;
using System.Numerics;
using Content.Server.Chat.Systems;
using Content.Server.Lightning;
using Content.Server.Mind;
using Content.Server.Singularity.Components;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Atmos.Components;
using Content.Shared.DoAfter;
using Content.Shared.Gravity;
using Content.Shared.Ghost.Components;
using Content.Shared.Body.Components;
using Content.Shared.CombatMode;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Interaction.Events;
using Content.Shared.Item;
using Content.Shared.Maps;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs;
using Content.Shared.MouseRotator;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Humanoid;
using Content.Shared.Movement.Components;
using Content.Shared.Nutrition;
using Content.Shared.Popups;
using Content.Shared.Slippery;
using Content.Shared.Stands;
using Content.Shared.Teleportation;
using Content.Shared.Teleportation.Components;
using Content.Shared.Teleportation.Systems;
using Content.Shared.Throwing;
using Content.Shared.UserInterface;
using Content.Shared.Weapons.Melee;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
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
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private SharedTeleportLocationsSystem _teleportLocations = default!;
    [Dependency] private SharedMeleeWeaponSystem _melee = default!;
    [Dependency] private SharedCombatModeSystem _combat = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedGravitySystem _gravity = default!;
    [Dependency] private SharedMapSystem _mapSystem = default!;
    [Dependency] private TurfSystem _turf = default!;
    [Dependency] private LightningSystem _lightning = default!;

    private const string PortalProto = "StandPortal";
    private const string GodPortalProto = "StandGodPortal";
    private const string GravityAnomalyProto = "StandGravityAnomaly";
    private const float SpacePortalBreachRadius = 1.2f;
    private const string WehJuiceReagent = "JuiceThatMakesYouWeh";
    private const float WehJuiceThreshold = 50f;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<StandInjectorComponent, UseInHandEvent>(OnInjectorUse);
        SubscribeLocalEvent<StandSteelBallComponent, UseInHandEvent>(OnSteelBallUse);
        SubscribeLocalEvent<StandSteelBallComponent, StandSteelBallWoundEvent>(OnSteelBallWound);
        SubscribeLocalEvent<StandSteelBallComponent, ThrownEvent>(OnSteelBallThrown);
        SubscribeLocalEvent<StandSteelBallComponent, GettingPickedUpAttemptEvent>(OnSteelBallPickupAttempt);
        SubscribeLocalEvent<MobStateComponent, IngestingEvent>(OnIngesting);
        SubscribeLocalEvent<StandComponent, DamageChangedEvent>(OnStandDamage);
        SubscribeLocalEvent<StandComponent, BeforeDamageChangedEvent>(OnBeforeStandDamage);
        SubscribeLocalEvent<MouseRotatorComponent, ComponentStartup>(OnStandMouseRotatorStartup);
        SubscribeLocalEvent<StandComponent, IsWeightlessEvent>(OnStandIsWeightless);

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

        // The patch to heaven (god).
        SubscribeLocalEvent<StandOwnerComponent, StandDivineLightEvent>((uid, _, args) => HandleDivineLight(uid, args));
        SubscribeLocalEvent<StandComponent, StandDivineLightEvent>((uid, _, args) => HandleDivineLight(uid, args));

        SubscribeLocalEvent<StandOwnerComponent, StandJudgmentEvent>((uid, _, args) => HandleJudgment(uid, args));
        SubscribeLocalEvent<StandComponent, StandJudgmentEvent>((uid, _, args) => HandleJudgment(uid, args));

        SubscribeLocalEvent<StandSpaceBreachComponent, ComponentShutdown>(OnSpaceBreachShutdown);

        // Falled from heaven (portals).
        SubscribeLocalEvent<StandOwnerComponent, StandPortalEvent>((uid, _, args) => HandlePortal(uid, args));
        SubscribeLocalEvent<StandComponent, StandPortalEvent>((uid, _, args) => HandlePortal(uid, args));

        SubscribeLocalEvent<StandOwnerComponent, StandSpacePortalEvent>((uid, _, args) => HandleSpacePortal(uid, args));
        SubscribeLocalEvent<StandComponent, StandSpacePortalEvent>((uid, _, args) => HandleSpacePortal(uid, args));

        SubscribeLocalEvent<StandOwnerComponent, StandBluespaceEvent>((uid, _, args) => HandleBluespace(uid, args));
        SubscribeLocalEvent<StandComponent, StandBluespaceEvent>((uid, _, args) => HandleBluespace(uid, args));
    }

    private void OnInjectorUse(EntityUid uid, StandInjectorComponent injector, UseInHandEvent args)
    {
        if (args.Handled)
            return;

        var user = args.User;

        if (injector.IsPatchInjector)
        {
            args.Handled = true;
            _popup.PopupEntity("The injector rejects you. Only death can awaken the stand.", user, user);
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

    private void OnSteelBallUse(EntityUid uid, StandSteelBallComponent comp, UseInHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        var user = args.User;

        if (!HasComp<DignityComponent>(user))
        {
            _popup.PopupEntity("Нужно достоинство.", user, user);
            return;
        }

        if (HasComp<StandOwnerComponent>(user))
        {
            _popup.PopupEntity("У вас уже есть стенд.", user, user);
            return;
        }

        // The ball must be wound up before it grants the stand.
        var doAfter = new DoAfterArgs(EntityManager, user, TimeSpan.FromSeconds(2), new StandSteelBallWoundEvent(), uid, target: uid, used: uid)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
            RequireCanInteract = true,
        };

        if (!_doAfter.TryStartDoAfter(doAfter))
            _popup.PopupEntity("Не удалось завести стальной шар.", user, user);
    }

    private void OnSteelBallWound(EntityUid uid, StandSteelBallComponent comp, StandSteelBallWoundEvent args)
    {
        if (args.Handled || args.Cancelled)
            return;

        args.Handled = true;
        var user = args.User;

        if (!HasComp<DignityComponent>(user))
        {
            _popup.PopupEntity("Нужно достоинство.", user, user);
            return;
        }

        if (HasComp<StandOwnerComponent>(user))
        {
            _popup.PopupEntity("У вас уже есть стенд.", user, user);
            return;
        }

        var owner = EnsureComp<StandOwnerComponent>(user);
        owner.Kind = StandKind.RobustPower;
        owner.Awakened = false;
        owner.ForeverLost = false;
        GrantActions(user, StandKind.RobustPower);
        // The steel ball is consumed and becomes part of The robust power.
        QueueDel(uid);
        _popup.PopupEntity("Стальной шар раскрывает The robust power!", user, user);
    }

    private void OnSteelBallThrown(EntityUid uid, StandSteelBallComponent comp, ref ThrownEvent args)
    {
        comp.Thrown = true;
    }

    private void OnSteelBallPickupAttempt(EntityUid uid, StandSteelBallComponent comp, ref GettingPickedUpAttemptEvent args)
    {
        if (!comp.Thrown)
            return;

        args.Cancel();
        if (args.ShowPopup)
            _popup.PopupCursor("Стальной шар не поддаётся подъёму.", args.User);
    }

    private void OnIngesting(EntityUid uid, MobStateComponent stateComp, ref IngestingEvent args)
    {
        var amount = args.Split.GetTotalPrototypeQuantity(WehJuiceReagent).Float();
        if (amount <= 0f)
            return;

        // Keep the total on the mind so it lasts for the whole round even across respawns.
        var progressUid = uid;
        if (TryComp<MindContainerComponent>(uid, out var mindContainer) &&
            mindContainer.Mind is { } mind && !Deleted(mind))
        {
            progressUid = mind;
        }

        var progress = EnsureComp<StandDrinkProgressComponent>(progressUid);
        progress.WehJuiceConsumed += amount;

        if (progress.RewardGranted || progress.WehJuiceConsumed < WehJuiceThreshold)
            return;

        progress.RewardGranted = true;

        // Full heal and revive if needed.
        _damageable.ClearAllDamage(uid);
        if (TryComp<MobStateComponent>(uid, out var mobState) && !_mobState.IsAlive(uid, mobState))
            _mobState.ChangeMobState(uid, MobState.Alive, mobState);

        if (!HasComp<StandOwnerComponent>(uid))
        {
            var owner = EnsureComp<StandOwnerComponent>(uid);
            owner.Kind = StandKind.FalledFromHeaven;
            owner.Awakened = false;
            owner.ForeverLost = false;
            GrantActions(uid, StandKind.FalledFromHeaven);
        }

        _popup.PopupEntity("You feel a strange presence.", uid, uid);
    }

    private void GrantActions(EntityUid target, StandKind kind)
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
                ids.AddRange(new[]
                {
                    "ActionStandGravityImpulse",
                    "ActionStandGravityPull",
                    "ActionStandGravityPush",
                    "ActionStandZeroGravity",
                    "ActionStandGravityAnomaly",
                    "ActionStandFlight",
                    "ActionStandMagboots",
                    "ActionStandSpaceMove",
                });
                break;
            case StandKind.FalledFromHeaven:
                ids.AddRange(new[]
                {
                    "ActionStandPortal",
                    "ActionStandSpacePortal",
                    "ActionStandBluespace",
                });
                break;
            case StandKind.PatchToHeaven:
                ids.AddRange(new[]
                {
                    "ActionStandPortal",
                    "ActionStandSpacePortal",
                    "ActionStandBluespace",
                    "ActionStandDivineLight",
                    "ActionStandJudgment",
                });
                break;
        }

        foreach (var id in ids)
            _actions.AddAction(target, id);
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
            else if (!oc.ForeverLost)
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
                DespawnStand(existing, oldComp, owner, false, keepEffects: true);
            return;
        }

        SpawnStand(performer, owner);
    }

    private EntityUid SpawnStand(EntityUid master, StandOwnerComponent owner)
    {
        var proto = owner.Kind switch
        {
            StandKind.FalledFromHeaven => "MobStandFallenFromHeaven",
            StandKind.PatchToHeaven => "MobStandPatchToHeaven",
            _ => "MobStandRobustPower",
        };

        var stand = Spawn(proto, _transform.GetMapCoordinates(master));
        var comp = Comp<StandComponent>(stand);
        comp.Master = master;
        comp.Kind = owner.Kind;
        owner.Stand = stand;

        RestoreSavedEffects(stand, comp, owner);
        ApplyStandEffects(stand, comp);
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
        if (TryComp<MovementIgnoreGravityComponent>(target, out var mig))
        {
            mig.Weightless = true;
            Dirty(target, mig);
        }
        _gravity.RefreshWeightless(target);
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
        ApplyStandEffects(stand, comp);

        _popup.PopupEntity(comp.Flying ? "Flight on." : "Flight off.", performer, performer);
    }

    private void HandleMagboots(EntityUid performer, StandMagbootsEvent args)
    {
        args.Handled = true;
        if (!TryResolve(performer, out var stand, out _, out _, out var comp) || comp == null || Deleted(stand))
            return;

        comp.Magboots = !comp.Magboots;
        ApplyStandEffects(stand, comp);

        _popup.PopupEntity(comp.Magboots ? "Magnetic grip on." : "Magnetic grip off.", performer, performer);
    }

    private void HandleSpaceMove(EntityUid performer, StandSpaceMoveEvent args)
    {
        args.Handled = true;
        if (!TryResolve(performer, out var stand, out _, out _, out var comp) || comp == null || Deleted(stand))
            return;

        comp.SpaceMove = !comp.SpaceMove;
        ApplyStandEffects(stand, comp);

        _popup.PopupEntity(comp.SpaceMove ? "Space movement on." : "Space movement off.", performer, performer);
    }

    private void OnStandIsWeightless(EntityUid uid, StandComponent comp, ref IsWeightlessEvent args)
    {
        if (args.Handled || !comp.Magboots || !_gravity.EntityOnGravitySupportingGridOrMap(uid))
            return;

        args.IsWeightless = false;
        args.Handled = true;
    }

    private void ApplyStandEffects(EntityUid stand, StandComponent comp)
    {
        if (Deleted(stand))
            return;

        if (comp.Flying)
        {
            EnsureComp<CanMoveInAirComponent>(stand);
            var migFly = EnsureComp<MovementIgnoreGravityComponent>(stand);
            migFly.Weightless = true;
            Dirty(stand, migFly);
            if (TryComp<PhysicsComponent>(stand, out var physics))
                _physics.SetBodyStatus(stand, physics, BodyStatus.InAir);
        }
        else
        {
            RemComp<CanMoveInAirComponent>(stand);
            if (TryComp<PhysicsComponent>(stand, out var physics))
                _physics.SetBodyStatus(stand, physics, BodyStatus.OnGround);
        }

        if (comp.SpaceMove || comp.Flying)
        {
            var migSpace = EnsureComp<MovementIgnoreGravityComponent>(stand);
            migSpace.Weightless = true;
            Dirty(stand, migSpace);
        }
        else
            RemComp<MovementIgnoreGravityComponent>(stand);

        if (comp.Magboots)
        {
            EnsureComp<NoSlipComponent>(stand);
            if (TryComp<MovedByPressureComponent>(stand, out var moved))
                moved.Enabled = false;
        }
        else
        {
            RemComp<NoSlipComponent>(stand);
            if (TryComp<MovedByPressureComponent>(stand, out var moved))
                moved.Enabled = true;
        }

        _gravity.RefreshWeightless(stand);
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

        var portal = Spawn(comp.Kind == StandKind.PatchToHeaven ? GodPortalProto : PortalProto, args.Target);
        MarkPortalOpening(portal);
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

    private void MarkPortalOpening(EntityUid portal)
    {
        var opening = EnsureComp<StandPortalOpeningComponent>(portal);
        opening.EndTime = _timing.CurTime + TimeSpan.FromSeconds(0.3);
        Dirty(portal, opening);
    }

    private void OnStandMouseRotatorStartup(EntityUid uid, MouseRotatorComponent comp, ComponentStartup args)
    {
        if (!HasComp<StandComponent>(uid))
            return;

        // Stands have 8-direction sprites, so they can aim at diagonal angles in combat mode.
        comp.Simple4DirMode = false;
        Dirty(uid, comp);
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

        var portalProto = comp.Kind == StandKind.PatchToHeaven ? GodPortalProto : PortalProto;
        var entry = Spawn(portalProto, args.Target);
        MarkPortalOpening(entry);
        TearHull(entry);
        var entryPos = _transform.GetMapCoordinates(entry);
        var exit = Spawn(portalProto, new MapCoordinates(entryPos.Position + new Vector2(800f, 800f), entryPos.MapId));
        MarkPortalOpening(exit);
        _link.TryLink(entry, exit, true);

        // Pull everyone nearby into the portal.
        var well = EnsureComp<GravityWellComponent>(entry);
        well.MaxRange = 7f;
        well.BaseRadialAcceleration = 12f;

        comp.SpacePortal = entry;
        comp.SpaceExitPortal = exit;
        _popup.PopupEntity("A portal to space tears the hull open.", performer, performer);
    }

    private void TearHull(EntityUid portal)
    {
        var xform = Transform(portal);
        if (xform.GridUid is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var grid))
            return;

        var worldPos = _transform.GetWorldPosition(xform);
        var tiles = _mapSystem.GetTilesIntersecting(gridUid, grid, new Circle(worldPos, SpacePortalBreachRadius)).ToArray();
        if (tiles.Length == 0)
            return;

        var breach = EnsureComp<StandSpaceBreachComponent>(portal);
        var toRemove = new List<(Vector2i, Tile)>();

        foreach (var tileRef in tiles)
        {
            if (tileRef.Tile.IsEmpty || _turf.IsSpace(tileRef))
                continue;

            toRemove.Add((tileRef.GridIndices, Tile.Empty));
            breach.RemovedTiles.Add((gridUid, tileRef.GridIndices, tileRef.Tile));
        }

        if (toRemove.Count == 0)
            return;

        // Removing the hull tiles opens the room to space: the atmospherics simulation starts a real decompression.
        _mapSystem.SetTiles(gridUid, grid, toRemove);
    }

    private void OnSpaceBreachShutdown(EntityUid uid, StandSpaceBreachComponent breach, ComponentShutdown args)
    {
        RestoreHull(breach);
    }

    private void RestoreHull(StandSpaceBreachComponent breach)
    {
        if (breach.RemovedTiles.Count == 0)
            return;

        foreach (var group in breach.RemovedTiles.GroupBy(t => t.GridUid))
        {
            if (Deleted(group.Key) || !TryComp<MapGridComponent>(group.Key, out var grid))
                continue;

            var toRestore = new List<(Vector2i, Tile)>();
            foreach (var (_, indices, originalTile) in group)
            {
                if (_mapSystem.TryGetTile(grid, indices, out var current) && current.IsEmpty)
                    toRestore.Add((indices, originalTile));
            }

            if (toRestore.Count > 0)
                _mapSystem.SetTiles(group.Key, grid, toRestore);
        }

        breach.RemovedTiles.Clear();
    }

    private void HandleDivineLight(EntityUid performer, StandDivineLightEvent args)
    {
        args.Handled = true;
        if (!TryResolve(performer, out _, out var master, out _, out _))
            return;

        // The divine light heals only the stand owner.
        var healed = false;
        if (!Deleted(master) && HasComp<DamageableComponent>(master) && HasComp<MobStateComponent>(master) && !_mobState.IsDead(master))
        {
            _damageable.ClearAllDamage(master);
            healed = true;
        }

        _popup.PopupEntity(healed ? "Divine light restores you." : "No one answers the light.", performer, performer);
    }

    private void HandleJudgment(EntityUid performer, WorldTargetActionEvent args)
    {
        args.Handled = true;
        if (!TryResolve(performer, out var stand, out var master, out _, out var comp))
            return;

        var center = comp != null && !Deleted(stand) ? stand : master;
        var centerPos = _transform.GetMapCoordinates(center);
        var targetPos = _transform.ToMapCoordinates(args.Target);
        if (targetPos.MapId != centerPos.MapId)
            return;

        var targets = 0;
        foreach (var ent in _lookup.GetEntitiesInRange(targetPos, 1.5f))
        {
            if (ent == center || ent == master || Deleted(ent) || !HasComp<DamageableComponent>(ent))
                continue;

            _lightning.ShootLightning(center, ent, "SuperchargedLightning");
            targets++;
            if (targets >= 3)
                break;
        }

        if (targets == 0)
            _popup.PopupEntity("The judgment finds no one.", performer, performer);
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

    private void OnBeforeStandDamage(EntityUid uid, StandComponent comp, ref BeforeDamageChangedEvent args)
    {
        if (comp.Kind == StandKind.PatchToHeaven)
            return;

        if (args.Cancelled || args.Damage.Empty)
            return;

        var master = comp.Master;
        if (Deleted(master) || !HasComp<DamageableComponent>(master))
            return;

        // The stand itself takes no damage; the master takes it instead.
        _damageable.TryChangeDamage(master, args.Damage, true, origin: args.Origin);
        args.Cancelled = true;
    }

    private void OnStandDamage(EntityUid uid, StandComponent comp, DamageChangedEvent args)
    {
        if (comp.Kind == StandKind.PatchToHeaven)
            return;

        if (!args.DamageIncreased || args.DamageDelta == null || comp.Transferring)
            return;

        var master = comp.Master;
        if (!Deleted(master) && HasComp<DamageableComponent>(master))
        {
            comp.Transferring = true;
            _damageable.TryChangeDamage(master, args.DamageDelta, true, origin: args.Origin);
            comp.Transferring = false;
        }

        if (Deleted(uid))
            return;

        if ((_mobState.IsCritical(uid) || _mobState.IsDead(uid)) && TryComp<StandOwnerComponent>(master, out var owner))
            DespawnStand(uid, comp, owner, true);
    }

    private void DespawnStand(EntityUid stand, StandComponent comp, StandOwnerComponent owner, bool fromCrit, bool keepEffects = false)
    {
        if (Deleted(stand))
            return;

        if (keepEffects)
            SaveStandEffects(owner, comp);
        else
            CleanupSavedEffects(owner);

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

        if (!keepEffects)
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

    private void SaveStandEffects(StandOwnerComponent owner, StandComponent comp)
    {
        owner.HasSavedEffects = true;
        owner.SavedFlying = comp.Flying;
        owner.SavedSpaceMove = comp.SpaceMove;
        owner.SavedMagboots = comp.Magboots;
        owner.SavedTarget = comp.Target;
        owner.SavedFirstPortal = comp.FirstPortal;
        owner.SavedSecondPortal = comp.SecondPortal;
        owner.SavedSpacePortal = comp.SpacePortal;
        owner.SavedSpaceExitPortal = comp.SpaceExitPortal;
        owner.SavedGravityAnomaly = comp.GravityAnomaly;
        owner.SavedZeroGTarget = comp.ZeroGTarget;
        owner.SavedZeroGEnd = comp.ZeroGEnd;
    }

    private void RestoreSavedEffects(EntityUid stand, StandComponent comp, StandOwnerComponent owner)
    {
        if (!owner.HasSavedEffects)
            return;

        comp.Flying = owner.SavedFlying;
        comp.SpaceMove = owner.SavedSpaceMove;
        comp.Magboots = owner.SavedMagboots;

        if (owner.SavedTarget is { } target && !Deleted(target))
            comp.Target = target;
        if (owner.SavedFirstPortal is { } first && !Deleted(first))
            comp.FirstPortal = first;
        if (owner.SavedSecondPortal is { } second && !Deleted(second))
            comp.SecondPortal = second;
        if (owner.SavedSpacePortal is { } space && !Deleted(space))
            comp.SpacePortal = space;
        if (owner.SavedSpaceExitPortal is { } exit && !Deleted(exit))
            comp.SpaceExitPortal = exit;
        if (owner.SavedGravityAnomaly is { } anomaly && !Deleted(anomaly))
            comp.GravityAnomaly = anomaly;
        if (owner.SavedZeroGTarget is { } zeroG && !Deleted(zeroG))
        {
            comp.ZeroGTarget = zeroG;
            comp.ZeroGEnd = owner.SavedZeroGEnd;
        }

        ClearSavedEffects(owner);
    }

    private void ClearSavedEffects(StandOwnerComponent owner)
    {
        owner.HasSavedEffects = false;
        owner.SavedFlying = false;
        owner.SavedSpaceMove = false;
        owner.SavedMagboots = false;
        owner.SavedTarget = null;
        owner.SavedFirstPortal = null;
        owner.SavedSecondPortal = null;
        owner.SavedSpacePortal = null;
        owner.SavedSpaceExitPortal = null;
        owner.SavedGravityAnomaly = null;
        owner.SavedZeroGTarget = null;
        owner.SavedZeroGEnd = default;
    }

    private void CleanupSavedEffects(StandOwnerComponent owner)
    {
        if (!owner.HasSavedEffects)
            return;

        foreach (var ent in new[] { owner.SavedFirstPortal, owner.SavedSecondPortal, owner.SavedSpacePortal, owner.SavedSpaceExitPortal, owner.SavedGravityAnomaly })
        {
            if (ent is { } e && !Deleted(e))
                QueueDel(e);
        }

        if (owner.SavedZeroGTarget is { } zeroG && !Deleted(zeroG))
            RemComp<MovementIgnoreGravityComponent>(zeroG);

        ClearSavedEffects(owner);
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

            // Target chase. The target stays until it is deleted, the stand is recalled
            // or the master assigns another target.
            // While the master controls the stand directly, the auto-chase and auto-attack
            // must not fight for control of the same entity.
            if (!comp.Controlled && comp.Target is { } target)
            {
                if (Deleted(target))
                    comp.Target = null;
                else
                    Chase(uid, comp, target, frameTime);
            }
        }

        // Any stand owner died: remove the stand and its granted actions. Nothing persists after respawn.
        var ownerQuery = EntityQueryEnumerator<StandOwnerComponent>();
        while (ownerQuery.MoveNext(out var ownerUid, out var standOwner))
        {
            if (Deleted(ownerUid))
                continue;

            if (standOwner.HasSavedEffects && standOwner.SavedZeroGTarget is { } savedZg &&
                (Deleted(savedZg) || curTime >= standOwner.SavedZeroGEnd))
            {
                if (!Deleted(savedZg))
                    RemComp<MovementIgnoreGravityComponent>(savedZg);
                standOwner.SavedZeroGTarget = null;
            }

            if (!_mobState.IsDead(ownerUid))
                continue;

            CleanupOnDeath(ownerUid, standOwner);
        }

        // The awakened stand waits in the owner's mind and returns once the owner is alive again.
        var mindQuery = EntityQueryEnumerator<StandOwnerComponent, MindComponent>();
        while (mindQuery.MoveNext(out var mindUid, out var mindOwner, out var mind))
        {
            if (Deleted(mindUid) || mind.OwnedEntity is not { } owned || Deleted(owned))
                continue;

            if (!HasComp<MobStateComponent>(owned) || !_mobState.IsAlive(owned))
                continue;

            if (HasComp<StandComponent>(owned) || HasComp<StandOwnerComponent>(owned) || HasComp<GhostComponent>(owned))
                continue;

            RestoreStandFromMind(mindUid, mindOwner, owned);
        }
    }

    private void AscendOnDeath(EntityUid master, StandOwnerComponent owner)
    {
        if (Deleted(master) || owner.Kind != StandKind.FalledFromHeaven)
            return;

        // The stand awakens and moves into the owner's mind.
        if (owner.Stand is { } stand && !Deleted(stand) && TryComp<StandComponent>(stand, out var standComp))
            DespawnStand(stand, standComp, owner, false);

        CleanupSavedEffects(owner);

        if (TryComp<ActionsComponent>(master, out var actions))
        {
            foreach (var actionId in actions.Actions.ToArray())
            {
                _actions.RemoveAction(master, actionId);
                QueueDel(actionId);
            }
        }

        EntityUid? mindId = null;
        if (TryComp<MindContainerComponent>(master, out var mindContainer) &&
            mindContainer.Mind is { } mind && !Deleted(mind))
        {
            mindId = mind;
        }

        var progress = EnsureComp<StandDrinkProgressComponent>(mindId ?? master);
        progress.RewardGranted = true;

        owner.Kind = StandKind.PatchToHeaven;
        owner.Awakened = true;
        owner.ForeverLost = false;
        owner.Stand = null;

        if (mindId is { } mindUid)
        {
            var mindOwner = EnsureComp<StandOwnerComponent>(mindUid);
            mindOwner.Kind = StandKind.PatchToHeaven;
            mindOwner.Awakened = true;
            mindOwner.ForeverLost = false;
            mindOwner.Stand = null;
            mindOwner.HasSavedEffects = false;
            mindOwner.SavedFlying = false;
            mindOwner.SavedSpaceMove = false;
            mindOwner.SavedMagboots = false;
            mindOwner.SavedTarget = null;
            mindOwner.SavedFirstPortal = null;
            mindOwner.SavedSecondPortal = null;
            mindOwner.SavedSpacePortal = null;
            mindOwner.SavedSpaceExitPortal = null;
            mindOwner.SavedGravityAnomaly = null;
            mindOwner.SavedZeroGTarget = null;
            mindOwner.SavedZeroGEnd = default;

            RemComp<StandOwnerComponent>(master);
        }

        AnnouncePatchAwakened();
        if (!Deleted(master))
            _popup.PopupEntity("The patch to heaven has awakened.", master, master);
    }

    private void RestoreStandFromMind(EntityUid mindUid, StandOwnerComponent mindOwner, EntityUid body)
    {
        var owner = EnsureComp<StandOwnerComponent>(body);
        owner.Kind = mindOwner.Kind;
        owner.Awakened = mindOwner.Awakened;
        owner.ForeverLost = mindOwner.ForeverLost;
        owner.Stand = null;
        owner.HasSavedEffects = false;

        RemComp<StandOwnerComponent>(mindUid);
        GrantActions(body, owner.Kind);
        _popup.PopupEntity("The patch to heaven answers your call.", body, body);
    }

    private void CleanupOnDeath(EntityUid master, StandOwnerComponent owner)
    {
        if (Deleted(master))
            return;

        if (owner.Kind == StandKind.FalledFromHeaven)
        {
            AscendOnDeath(master, owner);
            return;
        }

        if (owner.Stand is { } stand && !Deleted(stand) && TryComp<StandComponent>(stand, out var standComp))
            DespawnStand(stand, standComp, owner, false);

        CleanupSavedEffects(owner);

        if (TryComp<ActionsComponent>(master, out var actions))
        {
            foreach (var actionId in actions.Actions.ToArray())
            {
                _actions.RemoveAction(master, actionId);
                QueueDel(actionId);
            }
        }

        var progressUid = master;
        if (TryComp<MindContainerComponent>(master, out var mindContainer) &&
            mindContainer.Mind is { } mind && !Deleted(mind))
        {
            progressUid = mind;
        }

        var progress = EnsureComp<StandDrinkProgressComponent>(progressUid);
        progress.RewardGranted = true;

        RemComp<StandOwnerComponent>(master);
    }

    private void Chase(EntityUid uid, StandComponent comp, EntityUid target, float frameTime)
    {
        var standPos = _transform.GetMapCoordinates(uid);
        var targetPos = _transform.GetMapCoordinates(target);

        if (standPos.MapId != targetPos.MapId)
            return;

        if (Deleted(comp.Master))
            return;

        var delta = targetPos.Position - standPos.Position;
        var dist = delta.Length();

        // Always face the target instead of looking down.
        if (dist > 0.01f)
            _transform.SetWorldRotation(uid, delta.ToWorldAngle());

        if (dist > 1f)
        {
            var step = MathF.Min(comp.MoveSpeed * frameTime, dist - 0.8f);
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

        if (dist <= 1.2f && _melee.TryGetWeapon(uid, out var weaponUid, out var weapon))
        {
            if (_timing.CurTime < weapon.NextAttack)
                return;

            if (TryComp<CombatModeComponent>(uid, out var combatMode) && !combatMode.IsInCombatMode)
                _combat.SetInCombatMode(uid, true, combatMode);

            _melee.AttemptLightAttack(uid, weaponUid, weapon, target);
        }
    }
}
