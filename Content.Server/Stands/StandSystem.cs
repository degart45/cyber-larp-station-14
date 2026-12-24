using System.Linq;
using System.Numerics;
using Content.Server.Chat.Systems;
using Content.Server.Drunk;
using Content.Server.Jittering;
using Content.Server.Lightning;
using Content.Server.Mind;
using Content.Server.Power.Components;
using Content.Server.Projectiles;
using Content.Server.Singularity.Components;
using Content.Server.Stunnable;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Atmos.Components;
using Content.Shared.DoAfter;
using Content.Shared.Eye;
using Content.Shared.Gravity;
using Content.Shared.Ghost.Components;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.CombatMode;
using Content.Shared.Cuffs.Components;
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
using Content.Shared.NPC.Components;
using Content.Shared.NPC.Prototypes;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Content.Shared.Projectiles;
using Content.Shared.Radio;
using Content.Shared.Radio.Components;
using Content.Shared.Slippery;
using Content.Shared.Stands;
using Content.Shared.Teleportation;
using Content.Shared.Teleportation.Components;
using Content.Shared.Teleportation.Systems;
using Content.Shared.Throwing;
using Content.Shared.UserInterface;
using Content.Shared.Weapons.Melee;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Containers;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Events;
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
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private DrunkSystem _drunk = default!;
    [Dependency] private JitteringSystem _jittering = default!;
    [Dependency] private StunSystem _stun = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private ProjectileSystem _projectiles = default!;
    [Dependency] private SharedEyeSystem _eye = default!;
    [Dependency] private BloodstreamSystem _bloodstream = default!;

    private const string PortalProto = "StandPortal";
    private const string GodPortalProto = "StandGodPortal";
    private const string GravityAnomalyProto = "StandGravityAnomaly";
    private const string PatchToHeavenProto = "MobStandPatchToHeaven";
    private const string HoloparasiteProto = "MobStandHoloparasite";
    private const string HoloparasiteAwakenedProto = "MobStandHoloparasiteAwakened";
    private const string RobustPowerRequiemProto = "MobStandRobustPowerRequiem";
    private const string AssassinProto = "MobStandAssassin";
    private const string AssassinRequiemProto = "MobStandAssassinRequiem";
    private const string SoundProjectileProto = "StandSoundProjectile";
    private const float SpacePortalBreachRadius = 1.2f;
    private const float AcousticLeashSeconds = 20f;
    private static readonly SoundPathSpecifier AcousticJumpSound = new("/Audio/Effects/sparks4.ogg");
    private static readonly SoundPathSpecifier SoundCannonSound = new("/Audio/Weapons/Guns/Gunshots/bang.ogg");
    private static readonly SoundPathSpecifier SoundClapSound = new("/Audio/Items/airhorn.ogg");
    private static readonly SoundPathSpecifier UltrasoundSound = new("/Audio/Effects/Screech/changeling_screech_strong.ogg");
    private static readonly SoundPathSpecifier SoundStrikeSound = new("/Audio/Effects/Screech/changeling_screech_strong.ogg");
    private static readonly SoundPathSpecifier AwakenSound = new("/Audio/Effects/chime.ogg");
    private static readonly ProtoId<DamageTypePrototype> BluntDamageType = "Blunt";
    private static readonly ProtoId<NpcFactionPrototype> CrewFaction = "NanoTrasen";
    private static readonly ProtoId<DamageTypePrototype> SlashDamageType = "Slash";
    private static readonly SoundPathSpecifier BlockSound = new("/Audio/Weapons/block_metal1.ogg");

    private static readonly string[] StandActionPrototypes =
    {
        "ActionStandSummon",
        "ActionStandControl",
        "ActionStandTarget",
        "ActionStandBlock",
        "ActionStandGravityImpulse",
        "ActionStandGravityPull",
        "ActionStandGravityPush",
        "ActionStandZeroGravity",
        "ActionStandGravityAnomaly",
        "ActionStandFlight",
        "ActionStandMagboots",
        "ActionStandSpaceMove",
        "ActionStandGravityOrbit",
        "ActionStandPortal",
        "ActionStandSpacePortal",
        "ActionStandBluespace",
        "ActionStandDivineLight",
        "ActionStandJudgment",
        "ActionStandSacredNova",
        "ActionStandAcousticJump",
        "ActionStandSoundCannon",
        "ActionStandSoundClap",
        "ActionStandUltrasound",
        "ActionStandSoundStrike",
        "ActionStandAssassinBleed",
        "ActionStandAssassinBreakCuffs",
        "ActionStandAssassinStun",
        "ActionStandAssassinAppoint",
        "ActionStandAssassinBlock",
        "ActionStandAssassinBarrage",
        "ActionStandAssassinHeal",
        "ActionStandAssassinCancelRequiem",
    };

    private readonly List<RadioSilenceZone> _radioSilence = new();

    private readonly record struct RadioSilenceZone(MapId MapId, Vector2 Position, float Radius, TimeSpan EndTime);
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
        SubscribeLocalEvent<StandComponent, PreventCollideEvent>(OnStandPreventCollide);
        SubscribeLocalEvent<StandGuardedComponent, BeforeDamageChangedEvent>(OnGuardedDamage);
        SubscribeLocalEvent<StandOwnerComponent, BeforeDamageChangedEvent>(OnAssassinOwnerDamaged);

        // Common actions can be used by the master and by the stand itself (when controlled).
        SubscribeLocalEvent<StandOwnerComponent, StandSummonEvent>((uid, _, args) => HandleSummon(uid, args));
        SubscribeLocalEvent<StandComponent, StandSummonEvent>((_, _, args) => args.Handled = true);

        SubscribeLocalEvent<StandOwnerComponent, StandControlEvent>((uid, _, args) => HandleControl(uid, args));
        SubscribeLocalEvent<StandComponent, StandControlEvent>((uid, _, args) => HandleControl(uid, args));

        SubscribeLocalEvent<StandOwnerComponent, StandTargetEvent>((uid, _, args) => HandleTarget(uid, args));
        SubscribeLocalEvent<StandComponent, StandTargetEvent>((uid, _, args) => HandleTarget(uid, args));

        SubscribeLocalEvent<StandOwnerComponent, StandBlockEvent>((uid, _, args) => HandleBlock(uid, args));
        SubscribeLocalEvent<StandComponent, StandBlockEvent>((uid, _, args) => HandleBlock(uid, args));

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

        SubscribeLocalEvent<StandOwnerComponent, StandGravityOrbitEvent>((uid, _, args) => HandleGravityOrbit(uid, args));
        SubscribeLocalEvent<StandComponent, StandGravityOrbitEvent>((uid, _, args) => HandleGravityOrbit(uid, args));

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

        SubscribeLocalEvent<StandOwnerComponent, StandSacredNovaEvent>((uid, _, args) => HandleSacredNova(uid, args));
        SubscribeLocalEvent<StandComponent, StandSacredNovaEvent>((uid, _, args) => HandleSacredNova(uid, args));
        SubscribeLocalEvent<StandOwnerComponent, GetVisMaskEvent>(OnStandOwnerGetVisMask);
        SubscribeLocalEvent<StandOwnerComponent, ComponentShutdown>(OnStandOwnerShutdown);

        SubscribeLocalEvent<StandSpaceBreachComponent, ComponentShutdown>(OnSpaceBreachShutdown);
        SubscribeLocalEvent<StandOrbitComponent, ComponentShutdown>(OnOrbitShutdown);
        SubscribeLocalEvent<StandAwakeningHonkerComponent, UseInHandEvent>(OnAwakeningHonkerUse);
        SubscribeLocalEvent<StandUpgradeArrowComponent, UseInHandEvent>(OnUpgradeArrowUse);
        SubscribeLocalEvent<StandSoundProjectileComponent, ProjectileHitEvent>(OnSoundProjectileHit);
        SubscribeLocalEvent<RadioSendAttemptEvent>(OnRadioSendAttempt);
        SubscribeLocalEvent<RadioReceiveAttemptEvent>(OnRadioReceiveAttempt);

        // Falled from heaven (portals).
        SubscribeLocalEvent<StandOwnerComponent, StandPortalEvent>((uid, _, args) => HandlePortal(uid, args));
        SubscribeLocalEvent<StandComponent, StandPortalEvent>((uid, _, args) => HandlePortal(uid, args));

        SubscribeLocalEvent<StandOwnerComponent, StandSpacePortalEvent>((uid, _, args) => HandleSpacePortal(uid, args));
        SubscribeLocalEvent<StandComponent, StandSpacePortalEvent>((uid, _, args) => HandleSpacePortal(uid, args));

        SubscribeLocalEvent<StandOwnerComponent, StandBluespaceEvent>((uid, _, args) => HandleBluespace(uid, args));
        SubscribeLocalEvent<StandComponent, StandBluespaceEvent>((uid, _, args) => HandleBluespace(uid, args));

        // Holoparasite (sound stand).
        SubscribeLocalEvent<StandOwnerComponent, StandAcousticJumpEvent>((uid, _, args) => HandleAcousticJump(uid, args));
        SubscribeLocalEvent<StandComponent, StandAcousticJumpEvent>((uid, _, args) => HandleAcousticJump(uid, args));

        SubscribeLocalEvent<StandOwnerComponent, StandSoundCannonEvent>((uid, _, args) => HandleSoundCannon(uid, args));
        SubscribeLocalEvent<StandComponent, StandSoundCannonEvent>((uid, _, args) => HandleSoundCannon(uid, args));

        SubscribeLocalEvent<StandOwnerComponent, StandSoundClapEvent>((uid, _, args) => HandleSoundClap(uid, args));
        SubscribeLocalEvent<StandComponent, StandSoundClapEvent>((uid, _, args) => HandleSoundClap(uid, args));

        SubscribeLocalEvent<StandOwnerComponent, StandUltrasoundEvent>((uid, _, args) => HandleUltrasound(uid, args));
        SubscribeLocalEvent<StandComponent, StandUltrasoundEvent>((uid, _, args) => HandleUltrasound(uid, args));

        SubscribeLocalEvent<StandOwnerComponent, StandSoundStrikeEvent>((uid, _, args) => HandleSoundStrike(uid, args));
        SubscribeLocalEvent<StandComponent, StandSoundStrikeEvent>((uid, _, args) => HandleSoundStrike(uid, args));

        // The assassin.
        SubscribeLocalEvent<StandOwnerComponent, StandAssassinBleedEvent>((uid, _, args) => HandleAssassinBleed(uid, args));
        SubscribeLocalEvent<StandComponent, StandAssassinBleedEvent>((uid, _, args) => HandleAssassinBleed(uid, args));

        SubscribeLocalEvent<StandOwnerComponent, StandAssassinBreakCuffsEvent>((uid, _, args) => HandleAssassinBreakCuffs(uid, args));
        SubscribeLocalEvent<StandComponent, StandAssassinBreakCuffsEvent>((uid, _, args) => HandleAssassinBreakCuffs(uid, args));

        SubscribeLocalEvent<StandOwnerComponent, StandAssassinStunEvent>((uid, _, args) => HandleAssassinStun(uid, args));
        SubscribeLocalEvent<StandComponent, StandAssassinStunEvent>((uid, _, args) => HandleAssassinStun(uid, args));

        // The assassin requiem.
        SubscribeLocalEvent<StandOwnerComponent, StandAssassinAppointEvent>((uid, _, args) => HandleAssassinAppoint(uid, args));
        SubscribeLocalEvent<StandComponent, StandAssassinAppointEvent>((uid, _, args) => HandleAssassinAppoint(uid, args));

        SubscribeLocalEvent<StandOwnerComponent, StandAssassinBlockEvent>((uid, _, args) => HandleAssassinBlock(uid, args));
        SubscribeLocalEvent<StandComponent, StandAssassinBlockEvent>((uid, _, args) => HandleAssassinBlock(uid, args));

        SubscribeLocalEvent<StandOwnerComponent, StandAssassinBarrageEvent>((uid, _, args) => HandleAssassinBarrage(uid, args));
        SubscribeLocalEvent<StandComponent, StandAssassinBarrageEvent>((uid, _, args) => HandleAssassinBarrage(uid, args));

        SubscribeLocalEvent<StandOwnerComponent, StandAssassinHealEvent>((uid, _, args) => HandleAssassinHeal(uid, args));
        SubscribeLocalEvent<StandComponent, StandAssassinHealEvent>((uid, _, args) => HandleAssassinHeal(uid, args));

        SubscribeLocalEvent<StandOwnerComponent, StandAssassinCancelRequiemEvent>((uid, _, args) => HandleAssassinCancelRequiem(uid, args));
        SubscribeLocalEvent<StandComponent, StandAssassinCancelRequiemEvent>((uid, _, args) => HandleAssassinCancelRequiem(uid, args));

        // The appointed player can use a part of the requiem abilities.
        SubscribeLocalEvent<StandAppointedOwnerComponent, StandSummonEvent>((uid, _, args) => HandleSummon(uid, args));
        SubscribeLocalEvent<StandAppointedOwnerComponent, StandAssassinBlockEvent>((uid, _, args) => HandleAssassinBlock(uid, args));
        SubscribeLocalEvent<StandAppointedOwnerComponent, StandAssassinBarrageEvent>((uid, _, args) => HandleAssassinBarrage(uid, args));
        SubscribeLocalEvent<StandAppointedOwnerComponent, StandAssassinHealEvent>((uid, _, args) => HandleAssassinHeal(uid, args));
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
            "ActionStandBlock",
        };

        if (kind == StandKind.Assassin)
        {
            ids = new List<string>
            {
                "ActionStandSummon",
                "ActionStandControl",
                "ActionStandTarget",
                "ActionStandAssassinBleed",
                "ActionStandAssassinBreakCuffs",
                "ActionStandAssassinStun",
            };
        }
        else if (kind == StandKind.AssassinRequiem)
        {
            ids = new List<string>
            {
                "ActionStandSummon",
                "ActionStandAssassinAppoint",
                "ActionStandAssassinBlock",
                "ActionStandAssassinBarrage",
                "ActionStandAssassinHeal",
                "ActionStandAssassinCancelRequiem",
            };
        }

        switch (kind)
        {
            case StandKind.RobustPower:
            case StandKind.RobustPowerRequiem:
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
                if (kind == StandKind.RobustPowerRequiem)
                    ids.Add("ActionStandGravityOrbit");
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
                    "ActionStandSacredNova",
                });
                break;
            case StandKind.Holoparasite:
                ids.AddRange(new[]
                {
                    "ActionStandAcousticJump",
                    "ActionStandSoundCannon",
                    "ActionStandSoundClap",
                    "ActionStandUltrasound",
                });
                break;
            case StandKind.HoloparasiteAwakened:
                ids.AddRange(new[]
                {
                    "ActionStandAcousticJump",
                    "ActionStandSoundCannon",
                    "ActionStandSoundClap",
                    "ActionStandUltrasound",
                    "ActionStandSoundStrike",
                });
                break;
        }

        var existing = new HashSet<string>();
        if (TryComp<ActionsComponent>(target, out var actionsComp))
        {
            foreach (var actionUid in actionsComp.Actions)
            {
                if (Deleted(actionUid))
                    continue;
                if (MetaData(actionUid).EntityPrototype?.ID is { } existingId)
                    existing.Add(existingId);
            }
        }

        foreach (var id in ids)
        {
            if (!existing.Contains(id))
                _actions.AddAction(target, id);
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
            if (sc.Exhausted)
            {
                _popup.PopupEntity("The stand is exhausted and cannot act.", performer, performer);
                return false;
            }
            return !Deleted(master);
        }

        if (TryComp<StandOwnerComponent>(performer, out var oc))
        {
            owner = oc;
            master = performer;
            if (oc.Stand is { } s && !Deleted(s) && TryComp<StandComponent>(s, out var sc2))
            {
                if (sc2.Exhausted)
                {
                    _popup.PopupEntity("The stand is exhausted and cannot act.", performer, performer);
                    return false;
                }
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

        if (TryComp<StandAppointedOwnerComponent>(performer, out var appointed))
        {
            if (Deleted(appointed.Master) || !TryComp<StandOwnerComponent>(appointed.Master, out var masterOwner))
                return false;

            owner = masterOwner;
            master = appointed.Master;
            if (masterOwner.Stand is { } appointedStand && !Deleted(appointedStand) && TryComp<StandComponent>(appointedStand, out var appointedComp))
            {
                stand = appointedStand;
                comp = appointedComp;
                return true;
            }

            _popup.PopupEntity("The stand is not summoned.", performer, performer);
            return false;
        }

        return false;
    }

    private void HandleSummon(EntityUid performer, StandSummonEvent args)
    {
        args.Handled = true;
        if (!TryComp<StandOwnerComponent>(performer, out var owner))
        {
            if (TryComp<StandAppointedOwnerComponent>(performer, out var appointed) &&
                !Deleted(appointed.Master) &&
                TryComp<StandOwnerComponent>(appointed.Master, out var appointedOwner))
            {
                HandleSummonFor(appointed.Master, appointedOwner);
            }
            return;
        }

        HandleSummonFor(performer, owner);
    }

    private void HandleSummonFor(EntityUid master, StandOwnerComponent owner)
    {
        if (owner.ForeverLost)
        {
            _popup.PopupEntity("Your stand is gone forever.", master, master);
            return;
        }

        if (owner.Stand is { } existing && !Deleted(existing))
        {
            if (TryComp<StandComponent>(existing, out var oldComp))
                DespawnStand(existing, oldComp, owner, false, keepEffects: true);
            return;
        }

        SpawnStand(master, owner);
    }

    private EntityUid SpawnStand(EntityUid master, StandOwnerComponent owner)
    {
        var proto = owner.Kind switch
        {
            StandKind.FalledFromHeaven => "MobStandFallenFromHeaven",
            StandKind.PatchToHeaven => PatchToHeavenProto,
            StandKind.Holoparasite => HoloparasiteProto,
            StandKind.HoloparasiteAwakened => HoloparasiteAwakenedProto,
            StandKind.RobustPowerRequiem => RobustPowerRequiemProto,
            StandKind.Assassin => AssassinProto,
            StandKind.AssassinRequiem => AssassinRequiemProto,
            _ => "MobStandRobustPower",
        };

        var stand = Spawn(proto, _transform.GetMapCoordinates(master));
        var comp = Comp<StandComponent>(stand);
        comp.Master = master;
        comp.Kind = owner.Kind;
        owner.Stand = stand;

        RestoreSavedEffects(stand, comp, owner);
        ApplyStandEffects(stand, comp);
        if (owner.Kind is StandKind.Holoparasite or StandKind.HoloparasiteAwakened)
        {
            EnsureComp<StandEchoLocationComponent>(stand);
            EnsureComp<StandEchoLocationComponent>(master);
        }
        GrantActions(stand, owner.Kind);
        _popup.PopupEntity("The stand appears.", master, master);
        return stand;
    }

    private void HandleControl(EntityUid performer, StandControlEvent args)
    {
        args.Handled = true;

        // The appointed player has limited rights and cannot take direct control of the requiem stand.
        if (!HasComp<StandOwnerComponent>(performer) && HasComp<StandAppointedOwnerComponent>(performer))
        {
            _popup.PopupEntity("Only the master can control the stand.", performer, performer);
            return;
        }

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
        comp.AiTarget = false;
        _popup.PopupEntity($"Target set: {MetaData(args.Target).EntityName}", performer, performer);
    }

    private void HandleBlock(EntityUid performer, StandBlockEvent args)
    {
        args.Handled = true;
        if (!TryResolve(performer, out var stand, out _, out _, out var comp) || comp == null || Deleted(stand))
            return;

        EntityUid target;
        if (comp.Kind is StandKind.RobustPower or StandKind.RobustPowerRequiem)
        {
            // The robust power cannot select a target: it guards only itself.
            target = stand;
            if (comp.BlockTarget == stand)
            {
                ClearBlock(stand, comp);
                _popup.PopupEntity("The stand lowers its guard.", performer, performer);
                return;
            }
        }
        else
        {
            target = args.Target;
            if (Deleted(target))
                return;

            if (comp.BlockTarget == target)
            {
                ClearBlock(stand, comp);
                _popup.PopupEntity("The stand lowers its guard.", performer, performer);
                return;
            }
        }

        SetBlockTarget(stand, comp, target);
        _popup.PopupEntity(target == stand
            ? "The stand guards itself."
            : $"The stand guards {MetaData(target).EntityName}.", performer, performer);
    }

    private void SetBlockTarget(EntityUid stand, StandComponent comp, EntityUid target)
    {
        var old = comp.BlockTarget;
        if (old is { } oldTarget && !Deleted(oldTarget) && oldTarget != stand)
        {
            if (TryComp<StandGuardedComponent>(oldTarget, out var oldGuard) && oldGuard.Stand == stand)
                RemComp<StandGuardedComponent>(oldTarget);
        }

        comp.BlockTarget = target;
        comp.CurrentBlockHealth = comp.BlockHealth;

        if (target != stand && !Deleted(target))
        {
            var guard = EnsureComp<StandGuardedComponent>(target);
            guard.Stand = stand;
        }
    }

    private void ClearBlock(EntityUid stand, StandComponent comp)
    {
        if (comp.BlockTarget is { } old && !Deleted(old) && old != stand)
        {
            if (TryComp<StandGuardedComponent>(old, out var guard) && guard.Stand == stand)
                RemComp<StandGuardedComponent>(old);
        }

        comp.BlockTarget = null;
        comp.AiAutoGuard = false;
    }

    private void AbsorbGuardDamage(EntityUid stand, StandComponent comp, DamageSpecifier damage)
    {
        if (Deleted(stand) || comp.BlockTarget == null || comp.Exhausted)
            return;

        if (comp.CurrentBlockHealth <= 0f)
            comp.CurrentBlockHealth = comp.BlockHealth;

        float total = 0f;
        foreach (var amount in damage.DamageDict.Values)
            total += amount.Float();

        comp.CurrentBlockHealth -= total;
        _audio.PlayPvs(BlockSound, stand);

        if (comp.CurrentBlockHealth <= 0f)
        {
            comp.CurrentBlockHealth = 0f;
            ExhaustStand(stand, comp);
            _popup.PopupEntity("The stand is exhausted and cannot act.", stand, stand);
        }
    }

    private void ExhaustStand(EntityUid stand, StandComponent comp)
    {
        comp.Exhausted = true;
        ClearBlock(stand, comp);

        if (comp.Controlled)
        {
            var mindId = comp.ControllerMind;
            comp.Controlled = false;
            comp.ControllerMind = null;
            if (mindId is { } mind && !Deleted(comp.Master))
                _mind.TransferTo(mind, comp.Master, ghostCheckOverride: true);
        }

        if (TryComp<CombatModeComponent>(stand, out var combatMode) && combatMode.IsInCombatMode)
            _combat.SetInCombatMode(stand, false, combatMode);

        if (TryComp<PhysicsComponent>(stand, out var physics))
            _physics.SetLinearVelocity(stand, Vector2.Zero, body: physics);
    }

    private void UpdateBlockPosition(EntityUid stand, StandComponent comp, EntityUid protectedTarget)
    {
        if (Deleted(stand))
            return;

        var anchor = protectedTarget != stand && !Deleted(protectedTarget) ? protectedTarget : comp.Master;
        if (Deleted(anchor))
            return;

        var anchorPos = _transform.GetMapCoordinates(anchor);
        var rot = _transform.GetWorldRotation(anchor);
        var front = anchorPos.Position + rot.ToWorldVec();
        _transform.SetMapCoordinates(stand, new MapCoordinates(front, anchorPos.MapId));
        _transform.SetWorldRotation(stand, rot);
    }

    private void OnGuardedDamage(EntityUid uid, StandGuardedComponent guard, ref BeforeDamageChangedEvent args)
    {
        if (args.Cancelled || args.Damage.Empty)
            return;

        var stand = guard.Stand;
        if (Deleted(stand) || !TryComp<StandComponent>(stand, out var comp) || comp.BlockTarget != uid)
        {
            RemComp<StandGuardedComponent>(uid);
            return;
        }

        // Bullets fired by the stand master, the protected entity or the appointed owner
        // pass through the guard instead of being redirected to the stand.
        if (IsFriendlyProjectile(args.Origin, stand, comp, uid))
            return;

        // The guard barrier takes the hit instead of the protected entity.
        args.Cancelled = true;
        if (comp.Kind == StandKind.AssassinRequiem)
        {
            // The requiem stand takes the hit with its own health instead of a barrier.
            _damageable.TryChangeDamage(stand, args.Damage, true, origin: args.Origin);
            _audio.PlayPvs(BlockSound, stand);
            return;
        }

        AbsorbGuardDamage(stand, comp, args.Damage);
    }

    private void OnStandPreventCollide(EntityUid uid, StandComponent comp, ref PreventCollideEvent args)
    {
        if (comp.BlockTarget is not { } protectedTarget)
            return;

        if (!TryComp<ProjectileComponent>(args.OtherEntity, out var projectile) || projectile.Shooter is not { } shooter)
            return;

        // The protected entity, the stand master and the appointed owner can shoot through the stand.
        if (shooter == protectedTarget || shooter == comp.Master || IsAppointedOwner(comp, shooter))
            args.Cancelled = true;
    }

    private bool IsAppointedOwner(StandComponent comp, EntityUid shooter)
    {
        return !Deleted(comp.Master) &&
               TryComp<StandOwnerComponent>(comp.Master, out var owner) &&
               owner.AssassinAuthorized == shooter;
    }

    /// <summary>
    /// Checks that the damage comes from a projectile fired by the stand master,
    /// the protected entity or the appointed owner.
    /// </summary>
    private bool IsFriendlyProjectile(EntityUid? origin, EntityUid stand, StandComponent comp, EntityUid protectedTarget)
    {
        if (origin is not { } originUid || Deleted(originUid))
            return false;

        if (!TryComp<ProjectileComponent>(originUid, out var projectile) ||
            projectile.Shooter is not { } shooter || Deleted(shooter))
            return false;

        return shooter == comp.Master ||
               shooter == protectedTarget ||
               shooter == stand ||
               IsAppointedOwner(comp, shooter);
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

    private void HandleGravityOrbit(EntityUid performer, StandGravityOrbitEvent args)
    {
        args.Handled = true;
        if (!TryResolve(performer, out var stand, out _, out _, out var comp) || comp == null || Deleted(stand))
            return;

        if (HasComp<StandOrbitComponent>(stand))
        {
            _popup.PopupEntity("The gravity vortex is already active.", performer, performer);
            return;
        }

        var orbit = EnsureComp<StandOrbitComponent>(stand);
        orbit.EndTime = _timing.CurTime + TimeSpan.FromSeconds(30);
        orbit.RemovedTiles.Clear();

        LiftOrbitFloor(stand, orbit);
        var standPos = _transform.GetMapCoordinates(stand);
        Spawn("EffectGravityPulse", standPos);
        _audio.PlayPvs(AcousticJumpSound, stand);
        _popup.PopupEntity("The floor rises and everything starts orbiting!", performer, performer);
    }

    private void LiftOrbitFloor(EntityUid stand, StandOrbitComponent orbit)
    {
        var xform = Transform(stand);
        if (xform.GridUid is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var grid))
            return;

        var worldPos = _transform.GetWorldPosition(xform);
        var tiles = _mapSystem.GetTilesIntersecting(gridUid, grid, new Circle(worldPos, orbit.FloorRadius)).ToArray();
        if (tiles.Length == 0)
            return;

        var toRemove = new List<(Vector2i, Tile)>();
        foreach (var tileRef in tiles)
        {
            if (tileRef.Tile.IsEmpty || _turf.IsSpace(tileRef))
                continue;

            toRemove.Add((tileRef.GridIndices, Tile.Empty));
            orbit.RemovedTiles.Add((gridUid, tileRef.GridIndices, tileRef.Tile));
        }

        if (toRemove.Count > 0)
            _mapSystem.SetTiles(gridUid, grid, toRemove);
    }

    private void RestoreOrbitTiles(StandOrbitComponent orbit)
    {
        if (orbit.RemovedTiles.Count == 0)
            return;

        foreach (var group in orbit.RemovedTiles.GroupBy(t => t.GridUid))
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

        orbit.RemovedTiles.Clear();
    }

    private void OnOrbitShutdown(EntityUid uid, StandOrbitComponent orbit, ComponentShutdown args)
    {
        RestoreOrbitTiles(orbit);
    }

    private void OrbitEntities(EntityUid center, StandOrbitComponent orbit, MapCoordinates centerPos, float frameTime)
    {
        foreach (var ent in _lookup.GetEntitiesInRange(centerPos, orbit.Radius))
        {
            if (ent == center || Deleted(ent) || HasComp<GhostComponent>(ent) || HasComp<StandComponent>(ent))
                continue;
            if (!HasComp<PhysicsComponent>(ent) || Transform(ent).Anchored)
                continue;
            if (_container.IsEntityInContainer(ent))
                continue;

            var pos = _transform.GetMapCoordinates(ent);
            if (pos.MapId != centerPos.MapId)
                continue;

            var offset = pos.Position - centerPos.Position;
            var dist = offset.Length();
            if (dist < 0.25f || dist > orbit.Radius)
                continue;

            var angle = MathF.Atan2(offset.Y, offset.X) + orbit.AngularSpeed * frameTime;
            var newPos = centerPos.Position + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * dist;
            _transform.SetMapCoordinates(ent, new MapCoordinates(newPos, centerPos.MapId));
        }
    }

    private void PushEntitiesAway(EntityUid center, MapCoordinates centerPos, float range, float strength)
    {
        foreach (var ent in _lookup.GetEntitiesInRange(centerPos, range))
        {
            if (ent == center || Deleted(ent))
                continue;
            if (!HasComp<PhysicsComponent>(ent) || Transform(ent).Anchored)
                continue;
            if (_container.IsEntityInContainer(ent))
                continue;

            var pos = _transform.GetMapCoordinates(ent);
            if (pos.MapId != centerPos.MapId)
                continue;

            var dir = pos.Position - centerPos.Position;
            if (dir.LengthSquared() < 0.01f)
                dir = Vector2.UnitX;

            _throw.TryThrow(ent, dir.Normalized(), strength, user: center, recoil: false);
        }
    }

    private void FinishOrbit(EntityUid center, StandOrbitComponent orbit, MapCoordinates centerPos)
    {
        PushEntitiesAway(center, centerPos, orbit.Radius, orbit.ImpulseForce);
        Spawn("EffectGravityPulse", centerPos);

        // Extra effect: the collapse also bruises and knocks down living targets.
        var damage = new DamageSpecifier(_prototype.Index(BluntDamageType), 10);
        foreach (var ent in _lookup.GetEntitiesInRange(centerPos, orbit.Radius))
        {
            if (ent == center || Deleted(ent))
                continue;
            if (!HasComp<MobStateComponent>(ent) || !HasComp<DamageableComponent>(ent) || _mobState.IsDead(ent))
                continue;

            _damageable.TryChangeDamage(ent, damage, true, origin: center);
            _stun.TryKnockdown(ent, TimeSpan.FromSeconds(1.5), refresh: true, autoStand: true, drop: true, force: true);
        }

        RestoreOrbitTiles(orbit);
        RemComp<StandOrbitComponent>(center);
        if (!Deleted(center))
            _popup.PopupEntity("The gravity vortex collapses with an impulse!", center, center);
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

    private void HandleSacredNova(EntityUid performer, StandSacredNovaEvent args)
    {
        args.Handled = true;
        if (!TryResolve(performer, out var stand, out var master, out _, out var comp))
            return;

        var center = comp != null && !Deleted(stand) ? stand : master;
        var centerPos = _transform.GetMapCoordinates(center);

        _audio.PlayPvs(SoundStrikeSound, center);
        Spawn("EffectGravityPulse", centerPos);

        var targets = 0;
        foreach (var ent in _lookup.GetEntitiesInRange(centerPos, 4f))
        {
            if (ent == center || ent == master || Deleted(ent))
                continue;
            if (!HasComp<MobStateComponent>(ent) || !HasComp<DamageableComponent>(ent) || _mobState.IsDead(ent))
                continue;

            var pos = _transform.GetMapCoordinates(ent);
            if (pos.MapId != centerPos.MapId)
                continue;

            var dir = pos.Position - centerPos.Position;
            if (dir.LengthSquared() < 0.01f)
                dir = Vector2.UnitX;

            _lightning.ShootLightning(center, ent, "SuperchargedLightning");
            _throw.TryThrow(ent, dir.Normalized(), 10f, user: center, recoil: false);
            _stun.TryKnockdown(ent, TimeSpan.FromSeconds(1.5), refresh: true, autoStand: true, drop: true, force: true);
            targets++;
            if (targets >= 6)
                break;
        }

        _popup.PopupEntity(targets > 0 ? "Heaven answers with wrath." : "The heavens stay silent.", performer, performer);
    }

    private void OnStandOwnerGetVisMask(Entity<StandOwnerComponent> ent, ref GetVisMaskEvent args)
    {
        if (ent.Comp.Kind == StandKind.PatchToHeaven)
            args.VisibilityMask |= (int) (VisibilityFlags.Ghost | VisibilityFlags.Subfloor);
    }

    private void OnStandOwnerShutdown(EntityUid uid, StandOwnerComponent comp, ComponentShutdown args)
    {
        _eye.RefreshVisibilityMask(uid);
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
        if (comp.Kind == StandKind.AssassinRequiem)
        {
            if (!args.Cancelled && !args.Damage.Empty)
                RegisterAssassinThreat(uid, comp, args.Origin);
            return;
        }

        if (comp.Kind == StandKind.PatchToHeaven)
            return;

        if (args.Cancelled || args.Damage.Empty)
            return;

        // While guarding, hits to the stand drain the guard barrier instead of its health.
        if (comp.BlockTarget != null)
        {
            args.Cancelled = true;
            AbsorbGuardDamage(uid, comp, args.Damage);
            return;
        }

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

        if (comp.Kind == StandKind.AssassinRequiem)
        {
            if (!args.DamageIncreased || args.DamageDelta == null || comp.Transferring)
                return;

            if ((_mobState.IsCritical(uid) || _mobState.IsDead(uid)) &&
                !Deleted(comp.Master) &&
                TryComp<StandOwnerComponent>(comp.Master, out var assassinOwner))
            {
                _popup.PopupEntity("The stand is out of health and is recalled.", comp.Master, comp.Master);
                DespawnStand(uid, comp, assassinOwner, false);
            }
            return;
        }

        if (!args.DamageIncreased || args.DamageDelta == null || comp.Transferring)
            return;

        var master = comp.Master;
        if (comp.BlockTarget != null)
            return;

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

        RemoveStandPassives(comp);
        ClearBlock(stand, comp);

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
            Cleanup(comp, stand);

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

    private void Cleanup(StandComponent comp, EntityUid? stand = null)
    {
        if (stand is { } blockStand)
            ClearBlock(blockStand, comp);
        else if (comp.BlockTarget is { } blockTarget && !Deleted(blockTarget) && TryComp<StandGuardedComponent>(blockTarget, out var guard) &&
                 TryComp<StandComponent>(guard.Stand, out var guardComp) && guardComp == comp)
        {
            RemComp<StandGuardedComponent>(blockTarget);
            comp.BlockTarget = null;
        }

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

        RemoveStandPassives(comp);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var curTime = _timing.CurTime;
        if (_radioSilence.Count > 0)
            _radioSilence.RemoveAll(z => curTime >= z.EndTime);

        // The anomaly pulls living targets with its gravity well and periodically pushes everything away.
        var anomalyQuery = EntityQueryEnumerator<StandGravityAnomalyComponent>();
        while (anomalyQuery.MoveNext(out var anomalyUid, out var anomalyComp))
        {
            if (Deleted(anomalyUid))
                continue;

            var anomalyPos = _transform.GetMapCoordinates(anomalyUid);
            var hasLiving = false;
            foreach (var ent in _lookup.GetEntitiesInRange(anomalyPos, anomalyComp.LivingCheckRange))
            {
                if (ent == anomalyUid || Deleted(ent))
                    continue;
                if (!HasComp<MobStateComponent>(ent) || !HasComp<DamageableComponent>(ent) || _mobState.IsDead(ent))
                    continue;

                hasLiving = true;
                break;
            }

            if (!hasLiving || curTime < anomalyComp.NextPushTime)
                continue;

            anomalyComp.NextPushTime = curTime + TimeSpan.FromSeconds(anomalyComp.PushInterval);
            PushEntitiesAway(anomalyUid, anomalyPos, anomalyComp.PushRange, anomalyComp.PushStrength);
            Spawn("EffectGravityPulse", anomalyPos);
        }

        var query = EntityQueryEnumerator<StandComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (Deleted(uid))
                continue;

                        // The master is gone.
            if (Deleted(comp.Master) || !TryComp<StandOwnerComponent>(comp.Master, out var owner))
            {
                RemoveStandActions(uid);
                Cleanup(comp, uid);
                QueueDel(uid);
                continue;
            }

            // An exhausted stand stays inert until recalled.
            if (comp.Exhausted)
                continue;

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

            // Guard target validation and front positioning.
            if (comp.BlockTarget is { } blockTarget)
            {
                if (Deleted(blockTarget) || (blockTarget != uid && _mobState.IsDead(blockTarget)))
                {
                    ClearBlock(uid, comp);
                }
                else
                {
                    if (blockTarget != uid &&
                        (!TryComp<StandGuardedComponent>(blockTarget, out var guardComp) || guardComp.Stand != uid))
                    {
                        var guard = EnsureComp<StandGuardedComponent>(blockTarget);
                        guard.Stand = uid;
                    }

                    UpdateBlockPosition(uid, comp, blockTarget);
                }
            }

            // Sound stand passives.
            if (comp.Kind is StandKind.Holoparasite or StandKind.HoloparasiteAwakened)
            {
                EnsureComp<StandEchoLocationComponent>(uid);
                if (!Deleted(comp.Master))
                    EnsureComp<StandEchoLocationComponent>(comp.Master);
            }

            if (comp.Kind == StandKind.HoloparasiteAwakened)
                UpdatePhaseResonance(comp.Master);
            else if (!Deleted(comp.Master))
                RemovePhaseResonance(comp.Master);

            // Range limit. The acoustic jump suspends the leash for a short time.
            if (comp.MaxRange > 0f && curTime >= comp.LeashEnd)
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
            if (!comp.Controlled && (comp.Kind is StandKind.Assassin or StandKind.AssassinRequiem))
            {
                UpdateAssassinAi(uid, comp, curTime, frameTime);
            }
            else if (!comp.Controlled && comp.BlockTarget == null && comp.Target is { } target)
            {
                if (Deleted(target))
                    comp.Target = null;
                else
                    Chase(uid, comp, target, frameTime);
            }
        }

        // Active gravity vortexes orbit nearby entities and finish with an impulse.
        var orbitQuery = EntityQueryEnumerator<StandOrbitComponent>();
        while (orbitQuery.MoveNext(out var orbitUid, out var orbit))
        {
            if (Deleted(orbitUid))
                continue;

            var centerPos = _transform.GetMapCoordinates(orbitUid);
            if (curTime >= orbit.EndTime)
            {
                FinishOrbit(orbitUid, orbit, centerPos);
                continue;
            }

            OrbitEntities(orbitUid, orbit, centerPos, frameTime);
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

        RemoveStandActions(master);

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

        RevokeAssassinAuthorized(master, owner);

        RemoveStandActions(master);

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

    private void OnAwakeningHonkerUse(EntityUid uid, StandAwakeningHonkerComponent comp, UseInHandEvent args)
    {
        var user = args.User;

        if (!HasComp<DignityComponent>(user))
        {
            _popup.PopupEntity("Нужно достоинство.", user, user);
            return;
        }

        if (!TryComp<StandOwnerComponent>(user, out var owner))
        {
            args.Handled = true;
            var newOwner = EnsureComp<StandOwnerComponent>(user);
            newOwner.Kind = StandKind.Holoparasite;
            newOwner.Awakened = false;
            newOwner.ForeverLost = false;
            GrantActions(user, StandKind.Holoparasite);
            _audio.PlayPvs(AwakenSound, user);
            _popup.PopupEntity("Клаксон пробуждает The sonic echo!", user, user);
            return;
        }

        if (owner.Kind != StandKind.Holoparasite)
            return;

        args.Handled = true;
        _popup.PopupEntity("Стенд можно пробудить только стрелой улучшения.", user, user);
    }

    private void OnUpgradeArrowUse(EntityUid uid, StandUpgradeArrowComponent arrow, UseInHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        var user = args.User;

        // The arrow kills the unworthy. Only a person with dignity can awaken a stand.
        if (!HasComp<DignityComponent>(user))
        {
            KillWithUpgradeArrow(user);
            QueueDel(uid);
            return;
        }

        if (!TryComp<StandOwnerComponent>(user, out var owner))
        {
            if (IsStandOwnedBySomeoneElse(user, StandKind.Assassin, StandKind.AssassinRequiem))
            {
                _popup.PopupEntity("Этот стенд уже существует у кого-то другого.", user, user);
                return;
            }

            var newOwner = EnsureComp<StandOwnerComponent>(user);
            newOwner.Kind = StandKind.Assassin;
            newOwner.Awakened = false;
            newOwner.ForeverLost = false;
            GrantActions(user, StandKind.Assassin);
            _audio.PlayPvs(AwakenSound, user);
            _popup.PopupEntity("Стрела пробуждает The assassin!", user, user);
            QueueDel(uid);
            return;
        }

        StandKind? awakenedKind = owner.Kind switch
        {
            StandKind.RobustPower => StandKind.RobustPowerRequiem,
            StandKind.FalledFromHeaven => StandKind.PatchToHeaven,
            StandKind.Holoparasite => StandKind.HoloparasiteAwakened,
            StandKind.Assassin => StandKind.AssassinRequiem,
            _ => null,
        };

        if (awakenedKind is not { } nextKind)
        {
            _popup.PopupEntity("The stand is already at its final form.", user, user);
            return;
        }

        if (IsStandOwnedBySomeoneElse(user, nextKind))
        {
            _popup.PopupEntity("Этот стенд уже существует у кого-то другого.", user, user);
            return;
        }

        switch (owner.Kind)
        {
            case StandKind.RobustPower:
                AwakenRobustPower(user, owner);
                break;
            case StandKind.FalledFromHeaven:
                AwakenToPatch(user, owner);
                break;
            case StandKind.Holoparasite:
                AwakenHoloparasite(user, owner);
                break;
            case StandKind.Assassin:
                AwakenAssassin(user, owner);
                break;
        }

        QueueDel(uid);
    }

    private bool IsStandOwnedBySomeoneElse(EntityUid user, params StandKind[] kinds)
    {
        var query = EntityQueryEnumerator<StandOwnerComponent>();
        while (query.MoveNext(out var ownerUid, out var owner))
        {
            if (ownerUid == user || Deleted(ownerUid))
                continue;

            foreach (var kind in kinds)
            {
                if (owner.Kind == kind)
                    return true;
            }
        }

        return false;
    }

    private void KillWithUpgradeArrow(EntityUid user)
    {
        if (!Deleted(user) &&
            TryComp<MobStateComponent>(user, out var mobState) &&
            !_mobState.IsDead(user, mobState))
        {
            var damage = new DamageSpecifier(_prototype.Index(SlashDamageType), 500);
            _damageable.TryChangeDamage(user, damage, true, origin: user);

            if (!Deleted(user) &&
                TryComp<MobStateComponent>(user, out var afterState) &&
                !_mobState.IsDead(user, afterState))
            {
                _mobState.ChangeMobState(user, MobState.Dead, afterState);
            }
        }

        if (!Deleted(user))
        {
            _audio.PlayPvs(BlockSound, user);
            Spawn("WizardSmoke", _transform.GetMapCoordinates(user));
            _popup.PopupEntity("Стрела отвергает недостойного и пронзает его сердце.", user, user);
        }
    }

    private void AwakenHoloparasite(EntityUid master, StandOwnerComponent owner)
    {
        if (owner.Kind != StandKind.Holoparasite)
            return;

        var oldStand = owner.Stand is { } s && !Deleted(s) ? s : (EntityUid?) null;
        StandComponent? oldComp = null;
        if (oldStand is { } check && TryComp<StandComponent>(check, out var sc))
            oldComp = sc;

        var pos = oldStand is { } os
            ? _transform.GetMapCoordinates(os)
            : _transform.GetMapCoordinates(master);

        var newStand = Spawn(HoloparasiteAwakenedProto, pos);
        var newComp = Comp<StandComponent>(newStand);
        newComp.Master = master;
        newComp.Kind = StandKind.HoloparasiteAwakened;
        owner.Kind = StandKind.HoloparasiteAwakened;
        owner.Awakened = true;
        owner.Stand = newStand;

        if (oldComp is { Controlled: true })
        {
            newComp.Controlled = true;
            newComp.ControllerMind = oldComp.ControllerMind;
            if (oldComp.ControllerMind is { } mindId)
                _mind.TransferTo(mindId, newStand, ghostCheckOverride: true);
        }

        if (oldStand is { } old && !Deleted(old))
        {
            RemoveAllActions(old);
            QueueDel(old);
        }
        if (oldComp != null)
            Cleanup(oldComp, oldStand);

        ApplyStandEffects(newStand, newComp);
        EnsureComp<StandEchoLocationComponent>(master);
        EnsureComp<StandEchoLocationComponent>(newStand);
        GrantActions(master, StandKind.HoloparasiteAwakened);
        GrantActions(newStand, StandKind.HoloparasiteAwakened);

        _audio.PlayPvs(AwakenSound, master);
        _popup.PopupEntity("The sonic echo awakens!", master, master);
    }

    private void AwakenToPatch(EntityUid master, StandOwnerComponent owner)
    {
        if (owner.Kind != StandKind.FalledFromHeaven)
            return;

        var oldStand = owner.Stand is { } s && !Deleted(s) ? s : (EntityUid?) null;
        StandComponent? oldComp = null;
        if (oldStand is { } check && TryComp<StandComponent>(check, out var sc))
            oldComp = sc;

        var pos = oldStand is { } os
            ? _transform.GetMapCoordinates(os)
            : _transform.GetMapCoordinates(master);

        var newStand = Spawn(PatchToHeavenProto, pos);
        var newComp = Comp<StandComponent>(newStand);
        newComp.Master = master;
        newComp.Kind = StandKind.PatchToHeaven;
        newComp.Flying = true;
        owner.Kind = StandKind.PatchToHeaven;
        owner.Awakened = true;
        owner.Stand = newStand;

        if (oldComp is { Controlled: true })
        {
            newComp.Controlled = true;
            newComp.ControllerMind = oldComp.ControllerMind;
            if (oldComp.ControllerMind is { } mindId)
                _mind.TransferTo(mindId, newStand, ghostCheckOverride: true);
        }

        if (oldStand is { } old && !Deleted(old))
        {
            RemoveAllActions(old);
            QueueDel(old);
        }
        if (oldComp != null)
            Cleanup(oldComp, oldStand);

        ApplyStandEffects(newStand, newComp);
        GrantActions(master, StandKind.PatchToHeaven);
        GrantActions(newStand, StandKind.PatchToHeaven);
        _eye.RefreshVisibilityMask(master);

        _audio.PlayPvs(AwakenSound, master);
        Spawn("WizardSmoke", pos);
        AnnouncePatchAwakened();
        _popup.PopupEntity("The patch to heaven has awakened.", master, master);
    }

    private void AwakenRobustPower(EntityUid master, StandOwnerComponent owner)
    {
        if (owner.Kind != StandKind.RobustPower)
            return;

        var oldStand = owner.Stand is { } s && !Deleted(s) ? s : (EntityUid?) null;
        StandComponent? oldComp = null;
        if (oldStand is { } check && TryComp<StandComponent>(check, out var sc))
            oldComp = sc;

        var pos = oldStand is { } os
            ? _transform.GetMapCoordinates(os)
            : _transform.GetMapCoordinates(master);

        var newStand = Spawn(RobustPowerRequiemProto, pos);
        var newComp = Comp<StandComponent>(newStand);
        newComp.Master = master;
        newComp.Kind = StandKind.RobustPowerRequiem;
        newComp.Flying = oldComp?.Flying ?? false;
        newComp.SpaceMove = oldComp?.SpaceMove ?? false;
        newComp.Magboots = oldComp?.Magboots ?? false;
        owner.Kind = StandKind.RobustPowerRequiem;
        owner.Awakened = true;
        owner.Stand = newStand;

        if (oldComp is { Controlled: true })
        {
            newComp.Controlled = true;
            newComp.ControllerMind = oldComp.ControllerMind;
            if (oldComp.ControllerMind is { } mindId)
                _mind.TransferTo(mindId, newStand, ghostCheckOverride: true);
        }

        if (oldStand is { } old && !Deleted(old))
        {
            RemoveAllActions(old);
            QueueDel(old);
        }
        if (oldComp != null)
            Cleanup(oldComp, oldStand);

        ApplyStandEffects(newStand, newComp);
        GrantActions(master, StandKind.RobustPowerRequiem);
        GrantActions(newStand, StandKind.RobustPowerRequiem);

        _audio.PlayPvs(AwakenSound, master);
        Spawn("WizardSmoke", pos);
        _popup.PopupEntity("The robust power requiem awakens!", master, master);
    }

    private void RemoveAllActions(EntityUid target)
    {
        if (Deleted(target) || !TryComp<ActionsComponent>(target, out var actions))
            return;

        foreach (var actionId in actions.Actions.ToArray())
        {
            _actions.RemoveAction(target, actionId);
            QueueDel(actionId);
        }
    }

    private void RemoveStandActions(EntityUid target)
    {
        if (Deleted(target) || !TryComp<ActionsComponent>(target, out var actions))
            return;

        foreach (var actionId in actions.Actions.ToArray())
        {
            if (Deleted(actionId))
                continue;

            var proto = MetaData(actionId).EntityPrototype?.ID;
            if (proto == null || !StandActionPrototypes.Contains(proto))
                continue;

            _actions.RemoveAction(target, actionId);
            QueueDel(actionId);
        }
    }

    private void RemoveStandPassives(StandComponent comp)
    {
        if (Deleted(comp.Master))
            return;

        RemComp<StandEchoLocationComponent>(comp.Master);
        RemovePhaseResonance(comp.Master);
    }

    private void UpdatePhaseResonance(EntityUid master)
    {
        if (Deleted(master) || !TryComp(master, out TransformComponent? xform))
            return;

        if (!HasComp<MobStateComponent>(master) || !_mobState.IsAlive(master))
        {
            RemovePhaseResonance(master);
            return;
        }

        var phase = EnsureComp<StandPhaseComponent>(master);
        if (phase.OriginalMasks.Count == 0 && TryComp<FixturesComponent>(master, out var fixtures))
        {
            TryComp<PhysicsComponent>(master, out var body);
            foreach (var (id, fixture) in fixtures.Fixtures)
            {
                phase.OriginalMasks[id] = fixture.CollisionMask;
                var newMask = fixture.CollisionMask & ~(int) (CollisionGroup.Impassable | CollisionGroup.HighImpassable);
                _physics.SetCollisionMask(master, id, fixture, newMask, fixtures, body);
            }
            phase.MapId = xform.MapID;
            phase.LastSafePosition = _transform.GetWorldPosition(xform);
        }

        // The owner cannot walk into open space or empty tiles.
        if (xform.GridUid == null ||
            !_turf.TryGetTileRef(xform.Coordinates, out var tileRef) ||
            tileRef.Value.Tile.IsEmpty ||
            _turf.IsSpace(tileRef.Value))
        {
            if (phase.MapId != MapId.Nullspace)
                _transform.SetMapCoordinates(master, new MapCoordinates(phase.LastSafePosition, phase.MapId));
            return;
        }

        phase.LastSafePosition = _transform.GetWorldPosition(xform);
        phase.MapId = xform.MapID;
    }

    private void RemovePhaseResonance(EntityUid master)
    {
        if (Deleted(master) || !TryComp<StandPhaseComponent>(master, out var phase))
            return;

        if (TryComp<FixturesComponent>(master, out var fixtures))
        {
            TryComp<PhysicsComponent>(master, out var body);
            foreach (var (id, originalMask) in phase.OriginalMasks)
            {
                if (fixtures.Fixtures.TryGetValue(id, out var fixture))
                    _physics.SetCollisionMask(master, id, fixture, originalMask, fixtures, body);
            }
        }

        RemComp<StandPhaseComponent>(master);
    }

    private void HandleAcousticJump(EntityUid performer, WorldTargetActionEvent args)
    {
        args.Handled = true;
        if (!TryResolve(performer, out var stand, out var master, out _, out var comp) || comp == null || Deleted(stand))
            return;

        var standPos = _transform.GetMapCoordinates(stand);
        var targetPos = _transform.ToMapCoordinates(args.Target);
        if (targetPos.MapId != standPos.MapId)
            return;

        var nearby = FindCommsDevices(standPos, 4f);
        if (nearby.Count == 0)
        {
            _popup.PopupEntity("No working intercom or headset is near the stand.", performer, performer);
            return;
        }

        var sourceChannels = nearby[0].Channels;
        var destination = PickCommsDestination(targetPos, sourceChannels);
        if (destination == null)
        {
            _popup.PopupEntity("No working communications device is near the target.", performer, performer);
            return;
        }

        _audio.PlayPvs(AcousticJumpSound, stand);
        _transform.SetMapCoordinates(stand, destination.Value);
        _audio.PlayPvs(AcousticJumpSound, stand);

        // Keep the stand linked to its master after the jump.
        comp.LeashEnd = _timing.CurTime + TimeSpan.FromSeconds(AcousticLeashSeconds);
        _popup.PopupEntity("The stand follows the radio signal.", performer, performer);
    }

    private sealed record CommsDevice(EntityUid Uid, MapCoordinates Position, HashSet<string> Channels);

    private List<CommsDevice> FindCommsDevices(MapCoordinates center, float radius)
    {
        var result = new List<CommsDevice>();

        var intercomQuery = EntityQueryEnumerator<IntercomComponent>();
        while (intercomQuery.MoveNext(out var uid, out var intercom))
        {
            if (intercom.RequiresPower && (!TryComp<ApcPowerReceiverComponent>(uid, out var power) || !power.Powered))
                continue;

            var pos = _transform.GetMapCoordinates(uid);
            if (pos.MapId != center.MapId || (pos.Position - center.Position).Length() > radius)
                continue;

            var channels = new HashSet<string>();
            if (intercom.CurrentChannel is { } current)
                channels.Add(current.Id);
            foreach (var channel in intercom.SupportedChannels)
                channels.Add(channel.Id);

            result.Add(new CommsDevice(uid, pos, channels));
        }

        var headsetQuery = EntityQueryEnumerator<WearingHeadsetComponent>();
        while (headsetQuery.MoveNext(out var wearer, out var wearing))
        {
            if (!TryComp<HeadsetComponent>(wearing.Headset, out var headset) || !headset.Enabled)
                continue;

            var pos = _transform.GetMapCoordinates(wearer);
            if (pos.MapId != center.MapId || (pos.Position - center.Position).Length() > radius)
                continue;

            var channels = new HashSet<string>();
            if (TryComp<EncryptionKeyHolderComponent>(wearing.Headset, out var keys))
            {
                foreach (var channel in keys.Channels)
                    channels.Add(channel.Id);
            }

            result.Add(new CommsDevice(wearer, pos, channels));
        }

        return result;
    }

    private MapCoordinates? PickCommsDestination(MapCoordinates targetPos, HashSet<string> sourceChannels)
    {
        var near = FindCommsDevices(targetPos, 3f);
        var chosen = PickBestCommsDevice(near, targetPos, sourceChannels);
        if (chosen != null)
            return ResolveFreePosition(chosen.Position);

        var far = FindCommsDevices(targetPos, 40f);
        chosen = PickBestCommsDevice(far, targetPos, sourceChannels);
        if (chosen != null)
            return ResolveFreePosition(chosen.Position);

        return null;
    }

    private static CommsDevice? PickBestCommsDevice(List<CommsDevice> devices, MapCoordinates target, HashSet<string> channels)
    {
        if (devices.Count == 0)
            return null;

        CommsDevice? best = null;
        var bestDist = float.MaxValue;

        if (channels.Count > 0)
        {
            foreach (var device in devices)
            {
                if (!device.Channels.Overlaps(channels))
                    continue;
                var dist = (device.Position.Position - target.Position).LengthSquared();
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = device;
                }
            }
        }

        if (best != null)
            return best;

        foreach (var device in devices)
        {
            var dist = (device.Position.Position - target.Position).LengthSquared();
            if (dist < bestDist)
            {
                bestDist = dist;
                best = device;
            }
        }

        return best;
    }

    private MapCoordinates ResolveFreePosition(MapCoordinates origin)
    {
        var offsets = new[]
        {
            Vector2.Zero,
            new Vector2(1, 0), new Vector2(-1, 0), new Vector2(0, 1), new Vector2(0, -1),
            new Vector2(1, 1), new Vector2(-1, 1), new Vector2(1, -1), new Vector2(-1, -1),
        };

        foreach (var offset in offsets)
        {
            var mapCoords = new MapCoordinates(origin.Position + offset, origin.MapId);
            var entCoords = _transform.ToCoordinates(mapCoords);
            if (!_turf.TryGetTileRef(entCoords, out var tileRef))
                continue;
            if (tileRef.Value.Tile.IsEmpty || _turf.IsSpace(tileRef.Value))
                continue;
            if (_turf.IsTileBlocked(tileRef.Value, CollisionGroup.MobMask))
                continue;

            return mapCoords;
        }

        return origin;
    }

    private void HandleSoundCannon(EntityUid performer, WorldTargetActionEvent args)
    {
        args.Handled = true;
        if (!TryResolve(performer, out var stand, out var master, out _, out var comp))
            return;

        var origin = comp != null && !Deleted(stand) ? stand : master;
        var originPos = _transform.GetMapCoordinates(origin);
        var targetPos = _transform.ToMapCoordinates(args.Target);
        if (targetPos.MapId != originPos.MapId)
            return;

        var dir = targetPos.Position - originPos.Position;
        if (dir.LengthSquared() < 0.01f)
            return;
        dir = dir.Normalized();

        if ((targetPos.Position - originPos.Position).Length() > 14f)
            return;

        var projectile = Spawn(SoundProjectileProto, new MapCoordinates(originPos.Position + dir * 0.4f, originPos.MapId));
        if (TryComp<ProjectileComponent>(projectile, out var projectileComp))
        {
            projectileComp.Weapon = null;
            _projectiles.SetShooter(projectile, projectileComp, origin);
        }

        var physics = EnsureComp<PhysicsComponent>(projectile);
        _physics.SetBodyStatus(projectile, physics, BodyStatus.InAir);
        _physics.SetLinearVelocity(projectile, dir * 22f, body: physics);
        _transform.SetWorldRotation(projectile, dir.ToWorldAngle());

        _audio.PlayPvs(SoundCannonSound, origin);
        _popup.PopupEntity("The stand fires a sound wave.", performer, performer);
    }

    private void OnSoundProjectileHit(EntityUid uid, StandSoundProjectileComponent comp, ref ProjectileHitEvent args)
    {
        if (Deleted(args.Target) || !HasComp<PhysicsComponent>(args.Target))
            return;

        var dir = _transform.GetWorldRotation(uid).ToWorldVec();
        if (dir.LengthSquared() < 0.01f)
        {
            var projPos = _transform.GetMapCoordinates(uid);
            var targetPos = _transform.GetMapCoordinates(args.Target);
            dir = targetPos.Position - projPos.Position;
        }
        if (dir.LengthSquared() < 0.01f)
            return;

        _throw.TryThrow(args.Target, dir.Normalized(), comp.Knockback, user: uid, recoil: false);
    }

    private void HandleSoundClap(EntityUid performer, StandSoundClapEvent args)
    {
        args.Handled = true;
        if (!TryResolve(performer, out var stand, out var master, out _, out var comp))
            return;

        var center = comp != null && !Deleted(stand) ? stand : master;
        var centerPos = _transform.GetMapCoordinates(center);

        _audio.PlayPvs(SoundClapSound, center);

        var damage = new DamageSpecifier(_prototype.Index(BluntDamageType), 8);
        foreach (var ent in _lookup.GetEntitiesInRange(centerPos, 2.5f))
        {
            if (ent == center || ent == master || Deleted(ent))
                continue;
            if (!HasComp<MobStateComponent>(ent) || !HasComp<DamageableComponent>(ent) || _mobState.IsDead(ent))
                continue;

            _damageable.TryChangeDamage(ent, damage, true, origin: center);
            _stun.TryKnockdown(ent, TimeSpan.FromSeconds(2.5), refresh: true, autoStand: true, drop: true, force: true);
        }
    }

    private void HandleUltrasound(EntityUid performer, StandUltrasoundEvent args)
    {
        args.Handled = true;
        if (!TryResolve(performer, out var stand, out var master, out _, out var comp))
            return;

        var center = comp != null && !Deleted(stand) ? stand : master;
        var centerPos = _transform.GetMapCoordinates(center);

        _audio.PlayPvs(UltrasoundSound, center);

        const float radius = 6f;
        var time = TimeSpan.FromSeconds(6);
        foreach (var ent in _lookup.GetEntitiesInRange(centerPos, radius))
        {
            if (ent == center || ent == master || Deleted(ent))
                continue;
            if (!HasComp<MobStateComponent>(ent) || _mobState.IsDead(ent))
                continue;

            _drunk.TryApplyDrunkenness(ent, time);
            _jittering.DoJitter(ent, time, refresh: true, amplitude: 8f, frequency: 5f);
        }

        _radioSilence.Add(new RadioSilenceZone(centerPos.MapId, centerPos.Position, radius, _timing.CurTime + TimeSpan.FromSeconds(8)));
        _popup.PopupEntity("The air vibrates with ultrasound.", performer, performer);
    }

    private void HandleSoundStrike(EntityUid performer, StandSoundStrikeEvent args)
    {
        args.Handled = true;
        if (!TryResolve(performer, out var stand, out var master, out _, out var comp))
            return;

        var center = comp != null && !Deleted(stand) ? stand : master;
        var centerPos = _transform.GetMapCoordinates(center);

        _audio.PlayPvs(SoundStrikeSound, center);

        var damage = new DamageSpecifier(_prototype.Index(BluntDamageType), 30);
        foreach (var ent in _lookup.GetEntitiesInRange(centerPos, 4.5f))
        {
            if (ent == center || ent == master || Deleted(ent))
                continue;
            if (!HasComp<MobStateComponent>(ent) || !HasComp<DamageableComponent>(ent) || _mobState.IsDead(ent))
                continue;

            var pos = _transform.GetMapCoordinates(ent);
            if (pos.MapId != centerPos.MapId)
                continue;

            var dir = pos.Position - centerPos.Position;
            if (dir.LengthSquared() < 0.01f)
                dir = Vector2.UnitX;

            _damageable.TryChangeDamage(ent, damage, true, origin: center);
            _throw.TryThrow(ent, dir.Normalized(), 14f, user: center, recoil: false);
            _stun.TryKnockdown(ent, TimeSpan.FromSeconds(2), refresh: true, autoStand: true, drop: true, force: true);
        }
    }

    private void OnRadioSendAttempt(ref RadioSendAttemptEvent args)
    {
        if (IsRadioSilenced(args.RadioSource))
            args.Cancelled = true;
    }

    private void OnRadioReceiveAttempt(ref RadioReceiveAttemptEvent args)
    {
        if (IsRadioSilenced(args.RadioReceiver))
            args.Cancelled = true;
    }

    private bool IsRadioSilenced(EntityUid uid)
    {
        if (Deleted(uid) || _radioSilence.Count == 0)
            return false;

        var pos = _transform.GetMapCoordinates(uid);
        var now = _timing.CurTime;
        foreach (var zone in _radioSilence)
        {
            if (now > zone.EndTime || zone.MapId != pos.MapId)
                continue;
            if ((pos.Position - zone.Position).Length() <= zone.Radius)
                return true;
        }

        return false;
    }

    private bool IsInStandReach(EntityUid stand, EntityUid master, EntityUid target, float range)
    {
        var origin = !Deleted(stand) ? stand : master;
        if (Deleted(origin) || Deleted(target))
            return false;

        var originPos = _transform.GetMapCoordinates(origin);
        var targetPos = _transform.GetMapCoordinates(target);
        return originPos.MapId == targetPos.MapId && (originPos.Position - targetPos.Position).Length() <= range;
    }

    private void HandleAssassinBleed(EntityUid performer, StandAssassinBleedEvent args)
    {
        args.Handled = true;
        if (!TryResolve(performer, out var stand, out var master, out _, out var comp) || comp == null)
            return;

        var target = args.Target;
        if (Deleted(target) || target == master || target == stand)
            return;

        if (!IsInStandReach(stand, master, target, 2.5f))
        {
            _popup.PopupEntity("The target is too far.", performer, performer);
            return;
        }

        var damage = new DamageSpecifier(_prototype.Index(SlashDamageType), 8);
        _damageable.TryChangeDamage(target, damage, true, origin: stand);
        _bloodstream.TryModifyBleedAmount(target, 6f);
        _audio.PlayPvs(BlockSound, stand);
        _popup.PopupEntity("The strike tears flesh and causes bleeding.", performer, performer);
    }

    private void HandleAssassinBreakCuffs(EntityUid performer, StandAssassinBreakCuffsEvent args)
    {
        args.Handled = true;
        if (!TryResolve(performer, out _, out var master, out _, out _))
            return;

        if (!TryComp<CuffableComponent>(master, out var cuffable) || cuffable.Container.ContainedEntities.Count == 0)
        {
            _popup.PopupEntity("There are no handcuffs to break.", performer, performer);
            return;
        }

        var cuffs = cuffable.Container.ContainedEntities.ToList();
        foreach (var cuff in cuffs)
        {
            _container.Remove(cuff, cuffable.Container);
            QueueDel(cuff);
        }

        _audio.PlayPvs(BlockSound, master);
        _popup.PopupEntity("The handcuffs shatter!", master, master);
    }

    private void HandleAssassinStun(EntityUid performer, StandAssassinStunEvent args)
    {
        args.Handled = true;
        if (!TryResolve(performer, out var stand, out var master, out _, out var comp) || comp == null)
            return;

        var target = args.Target;
        if (Deleted(target) || target == master || target == stand)
            return;

        if (!IsInStandReach(stand, master, target, 2.5f))
        {
            _popup.PopupEntity("The target is too far.", performer, performer);
            return;
        }

        var damage = new DamageSpecifier(_prototype.Index(BluntDamageType), 25);
        _damageable.TryChangeDamage(target, damage, true, origin: stand);
        _stun.TryKnockdown(target, TimeSpan.FromSeconds(4), refresh: true, autoStand: true, drop: true, force: true);
        _audio.PlayPvs(BlockSound, stand);
        _popup.PopupEntity("The target is stunned!", performer, performer);
    }

    private void HandleAssassinAppoint(EntityUid performer, StandAssassinAppointEvent args)
    {
        args.Handled = true;
        if (!TryResolve(performer, out var stand, out var master, out var owner, out var comp) || comp == null || owner == null)
            return;

        if (comp.Kind != StandKind.AssassinRequiem)
            return;

        if (performer != master)
        {
            _popup.PopupEntity("Only the master can choose an owner.", performer, performer);
            return;
        }

        var target = args.Target;
        if (Deleted(target) || target == master || target == stand)
            return;

        if (!HasComp<MobStateComponent>(target) || _mobState.IsDead(target))
            return;

        if (owner.AssassinAuthorized == target)
        {
            RevokeAssassinAuthorized(master, owner);
            _popup.PopupEntity("Ownership revoked.", master, master);
            _popup.PopupEntity("You can no longer command the stand.", target, target);
            return;
        }

        RevokeAssassinAuthorized(master, owner);
        owner.AssassinAuthorized = target;
        var appointed = EnsureComp<StandAppointedOwnerComponent>(target);
        appointed.Master = master;
        GrantAppointedActions(target);
        _popup.PopupEntity($"{MetaData(target).EntityName} is now allowed to command the stand.", master, master);
        _popup.PopupEntity("You are now allowed to command the stand.", target, target);
    }

    private void GrantAppointedActions(EntityUid target)
    {
        var ids = new[]
        {
            "ActionStandSummon",
            "ActionStandAssassinBlock",
            "ActionStandAssassinBarrage",
            "ActionStandAssassinHeal",
        };

        var existing = new HashSet<string>();
        if (TryComp<ActionsComponent>(target, out var actionsComp))
        {
            foreach (var actionUid in actionsComp.Actions)
            {
                if (Deleted(actionUid))
                    continue;
                if (MetaData(actionUid).EntityPrototype?.ID is { } existingId)
                    existing.Add(existingId);
            }
        }

        foreach (var id in ids)
        {
            if (!existing.Contains(id))
                _actions.AddAction(target, id);
        }
    }

    private void RevokeAssassinAuthorized(EntityUid master, StandOwnerComponent owner)
    {
        if (owner.AssassinAuthorized is not { } old)
            return;

        owner.AssassinAuthorized = null;
        if (Deleted(old))
            return;

        RemoveStandActions(old);
        RemComp<StandAppointedOwnerComponent>(old);
    }

    private void HandleAssassinBlock(EntityUid performer, StandAssassinBlockEvent args)
    {
        args.Handled = true;
        if (!TryResolve(performer, out var stand, out _, out _, out var comp) || comp == null || Deleted(stand))
            return;

        if (comp.Kind != StandKind.AssassinRequiem)
            return;

        if (comp.BlockTarget == performer)
        {
            ClearBlock(stand, comp);
            _popup.PopupEntity("The stand lowers its guard.", performer, performer);
            return;
        }

        SetBlockTarget(stand, comp, performer);
        comp.AiAutoGuard = false;
        _popup.PopupEntity("The stand shields you and takes all incoming damage.", performer, performer);
    }

    private void HandleAssassinBarrage(EntityUid performer, StandAssassinBarrageEvent args)
    {
        args.Handled = true;
        if (!TryResolve(performer, out var stand, out var master, out _, out var comp) || comp == null)
            return;

        var target = args.Target;
        if (Deleted(target) || target == master || target == stand)
            return;

        if (!IsInStandReach(stand, master, target, 2.5f))
        {
            _popup.PopupEntity("The target is too far.", performer, performer);
            return;
        }

        var damage = new DamageSpecifier(_prototype.Index(BluntDamageType), 10);
        for (var i = 0; i < 5; i++)
        {
            if (Deleted(target) || !HasComp<DamageableComponent>(target))
                break;

            _damageable.TryChangeDamage(target, damage, true, origin: stand);
            if (_mobState.IsDead(target))
                break;
        }

        _audio.PlayPvs(BlockSound, stand);
        _popup.PopupEntity("A flurry of blows rains down on the enemy!", performer, performer);
    }

    private void HandleAssassinHeal(EntityUid performer, StandAssassinHealEvent args)
    {
        args.Handled = true;
        if (!TryResolve(performer, out var stand, out var master, out _, out var comp) || comp == null || Deleted(stand))
            return;

        _damageable.ClearAllDamage(master);
        _damageable.ClearAllDamage(stand);
        _audio.PlayPvs(AwakenSound, stand);
        _popup.PopupEntity("The stand and its master are healed.", performer, performer);
    }

    private void HandleAssassinCancelRequiem(EntityUid performer, StandAssassinCancelRequiemEvent args)
    {
        args.Handled = true;
        if (!TryResolve(performer, out var stand, out var master, out var owner, out var comp) || comp == null || owner == null)
            return;

        if (comp.Kind != StandKind.AssassinRequiem)
            return;

        if (performer != master)
        {
            _popup.PopupEntity("Only the master can pull out the arrow.", performer, performer);
            return;
        }

        var oldStand = owner.Stand is { } s && !Deleted(s) ? s : (EntityUid?) null;
        var pos = oldStand is { } os ? _transform.GetMapCoordinates(os) : _transform.GetMapCoordinates(master);

        RevokeAssassinAuthorized(master, owner);

        var newStand = Spawn(AssassinProto, pos);
        var newComp = Comp<StandComponent>(newStand);
        newComp.Master = master;
        newComp.Kind = StandKind.Assassin;
        owner.Kind = StandKind.Assassin;
        owner.Awakened = false;
        owner.Stand = newStand;

        if (comp.Controlled)
        {
            newComp.Controlled = true;
            newComp.ControllerMind = comp.ControllerMind;
            if (comp.ControllerMind is { } mindId)
                _mind.TransferTo(mindId, newStand, ghostCheckOverride: true);
        }

        if (oldStand is { } old && !Deleted(old))
        {
            RemoveAllActions(old);
            QueueDel(old);
        }

        Cleanup(comp, oldStand);
        ApplyStandEffects(newStand, newComp);
        RemoveStandActions(master);
        GrantActions(master, StandKind.Assassin);
        GrantActions(newStand, StandKind.Assassin);

        Spawn("StandUpgradeArrow", pos);
        _audio.PlayPvs(AwakenSound, master);
        _popup.PopupEntity("The arrow is pulled out. Requiem ends.", master, master);
    }

    private void AwakenAssassin(EntityUid master, StandOwnerComponent owner)
    {
        if (owner.Kind != StandKind.Assassin)
            return;

        var oldStand = owner.Stand is { } s && !Deleted(s) ? s : (EntityUid?) null;
        StandComponent? oldComp = null;
        if (oldStand is { } check && TryComp<StandComponent>(check, out var sc))
            oldComp = sc;

        var pos = oldStand is { } os
            ? _transform.GetMapCoordinates(os)
            : _transform.GetMapCoordinates(master);

        var newStand = Spawn(AssassinRequiemProto, pos);
        var newComp = Comp<StandComponent>(newStand);
        newComp.Master = master;
        newComp.Kind = StandKind.AssassinRequiem;
        owner.Kind = StandKind.AssassinRequiem;
        owner.Awakened = true;
        owner.Stand = newStand;

        if (oldComp is { Controlled: true })
        {
            newComp.Controlled = true;
            newComp.ControllerMind = oldComp.ControllerMind;
            if (oldComp.ControllerMind is { } mindId)
                _mind.TransferTo(mindId, newStand, ghostCheckOverride: true);
        }

        if (oldStand is { } old && !Deleted(old))
        {
            RemoveAllActions(old);
            QueueDel(old);
        }

        if (oldComp != null)
            Cleanup(oldComp, oldStand);

        ApplyStandEffects(newStand, newComp);
        RemoveStandActions(master);
        GrantActions(master, StandKind.AssassinRequiem);
        GrantActions(newStand, StandKind.AssassinRequiem);

        _audio.PlayPvs(AwakenSound, master);
        Spawn("WizardSmoke", pos);
        _popup.PopupEntity("The assassin requiem awakens!", master, master);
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

        if (dist <= 1.2f)
            TryStandMelee(uid, comp, target);
    }

    private void TryStandMelee(EntityUid uid, StandComponent comp, EntityUid target)
    {
        if (Deleted(uid) || Deleted(target) || comp.Exhausted)
            return;

        if (!_melee.TryGetWeapon(uid, out var weaponUid, out var weapon))
            return;

        if (_timing.CurTime < weapon.NextAttack)
            return;

        if (TryComp<CombatModeComponent>(uid, out var combatMode) && !combatMode.IsInCombatMode)
            _combat.SetInCombatMode(uid, true, combatMode);

        _melee.AttemptLightAttack(uid, weaponUid, weapon, target);
    }

    private void OnAssassinOwnerDamaged(EntityUid uid, StandOwnerComponent owner, ref BeforeDamageChangedEvent args)
    {
        if (owner.Kind is not (StandKind.Assassin or StandKind.AssassinRequiem))
            return;

        if (owner.Stand is not { } stand || Deleted(stand) || !TryComp<StandComponent>(stand, out var comp))
            return;

        RegisterAssassinThreat(stand, comp, args.Origin);
    }

    private EntityUid? ResolveAssassinAttacker(EntityUid? origin)
    {
        if (origin is not { } originUid || Deleted(originUid))
            return null;

        if (TryComp<ProjectileComponent>(originUid, out var projectile) &&
            projectile.Shooter is { } shooter && !Deleted(shooter))
            return shooter;

        return originUid;
    }

    /// <summary>
    /// Remembers an attacker and makes the requiem stand guard its master when the attacker is close.
    /// </summary>
    private void RegisterAssassinThreat(EntityUid stand, StandComponent comp, EntityUid? origin)
    {
        if (Deleted(stand) || comp.Controlled || comp.Exhausted)
            return;

        if (comp.Kind is not (StandKind.Assassin or StandKind.AssassinRequiem))
            return;

        if (ResolveAssassinAttacker(origin) is not { } attacker || attacker == stand || attacker == comp.Master)
            return;

        if (!HasComp<MobStateComponent>(attacker) || _mobState.IsDead(attacker))
            return;

        if (comp.Target != attacker)
        {
            comp.Target = attacker;
            comp.AiTarget = true;
        }

        if (comp.Kind != StandKind.AssassinRequiem)
            return;

        if (comp.BlockTarget is { } existing && existing != comp.Master)
            return;

        if (comp.BlockTarget == comp.Master && comp.AiAutoGuard)
        {
            comp.AiGuardUntil = _timing.CurTime + TimeSpan.FromSeconds(5);
            return;
        }

        if (comp.BlockTarget == null && IsWithinMapRange(comp.Master, attacker, 4f))
        {
            SetBlockTarget(stand, comp, comp.Master);
            comp.AiAutoGuard = true;
            comp.AiGuardUntil = _timing.CurTime + TimeSpan.FromSeconds(5);
        }
    }

    private bool IsWithinMapRange(EntityUid a, EntityUid b, float range)
    {
        if (Deleted(a) || Deleted(b))
            return false;

        var aPos = _transform.GetMapCoordinates(a);
        var bPos = _transform.GetMapCoordinates(b);
        return aPos.MapId == bPos.MapId && (aPos.Position - bPos.Position).LengthSquared() <= range * range;
    }

    private void UpdateAssassinAi(EntityUid uid, StandComponent comp, TimeSpan curTime, float frameTime)
    {
        if (Deleted(uid) || Deleted(comp.Master) || comp.Exhausted)
            return;

        if (comp.Target is { } oldTarget && (Deleted(oldTarget) || _mobState.IsDead(oldTarget)))
        {
            comp.Target = null;
            comp.AiTarget = false;
        }

        if (comp.AiTarget && comp.Target is { } remembered &&
            !IsWithinMapRange(comp.Master, remembered, comp.ViewRange))
        {
            comp.Target = null;
            comp.AiTarget = false;
        }

        // The requiem stand holds its guard for a few seconds after the last hit
        // and strikes back at an enemy that stands next to it.
        if (comp.BlockTarget == comp.Master && comp.AiAutoGuard)
        {
            if (curTime >= comp.AiGuardUntil)
            {
                ClearBlock(uid, comp);
            }
            else if (comp.Target is { } guardedTarget && !Deleted(guardedTarget) &&
                     IsWithinMapRange(uid, guardedTarget, 1.6f))
            {
                TryStandMelee(uid, comp, guardedTarget);
            }

            return;
        }

        if (comp.BlockTarget != null)
            return;

        if (comp.Target == null && curTime >= comp.AiNextScan)
        {
            comp.AiNextScan = curTime + TimeSpan.FromSeconds(0.5);
            if (TryFindAssassinThreat(uid, comp, out var threat))
            {
                comp.Target = threat;
                comp.AiTarget = true;
            }
        }

        if (comp.Target is { } target)
        {
            Chase(uid, comp, target, frameTime);
            return;
        }

        FollowMaster(uid, comp, frameTime);
    }

    private bool TryFindAssassinThreat(EntityUid uid, StandComponent comp, out EntityUid threat)
    {
        threat = default;
        if (Deleted(comp.Master))
            return false;

        var masterPos = _transform.GetMapCoordinates(comp.Master);
        var bestDistance = float.MaxValue;
        foreach (var ent in _lookup.GetEntitiesInRange(masterPos, 8f))
        {
            if (ent == uid || ent == comp.Master || ent == comp.Target || Deleted(ent))
                continue;

            if (!HasComp<MobStateComponent>(ent) || !HasComp<DamageableComponent>(ent) || _mobState.IsDead(ent))
                continue;

            if (!TryComp<NpcFactionMemberComponent>(ent, out var member))
                continue;

            if (!IsHostileToOwner(comp.Master, member))
                continue;

            var entPos = _transform.GetMapCoordinates(ent);
            if (entPos.MapId != masterPos.MapId)
                continue;

            var distance = (entPos.Position - masterPos.Position).LengthSquared();
            if (distance < bestDistance)
            {
                bestDistance = distance;
                threat = ent;
            }
        }

        return bestDistance < float.MaxValue;
    }

    private bool IsHostileToOwner(EntityUid owner, NpcFactionMemberComponent member)
    {
        var ownerFaction = CrewFaction;
        if (TryComp<NpcFactionMemberComponent>(owner, out var ownerMember))
        {
            foreach (var faction in ownerMember.Factions)
            {
                ownerFaction = faction;
                break;
            }
        }

        foreach (var faction in member.Factions)
        {
            if (faction == ownerFaction)
                return false;

            if (_prototype.Index(faction).Hostile.Contains(ownerFaction))
                return true;
        }

        return false;
    }

    private void FollowMaster(EntityUid uid, StandComponent comp, float frameTime)
    {
        if (Deleted(comp.Master))
            return;

        var masterPos = _transform.GetMapCoordinates(comp.Master);
        var standPos = _transform.GetMapCoordinates(uid);
        if (masterPos.MapId != standPos.MapId)
            return;

        var masterRot = _transform.GetWorldRotation(comp.Master);
        var forward = masterRot.ToWorldVec();
        var side = new Vector2(-forward.Y, forward.X);
        var desired = masterPos.Position - forward * 0.35f - side * 1.0f;
        var delta = desired - standPos.Position;
        var dist = delta.Length();
        if (dist <= 0.15f)
        {
            _transform.SetWorldRotation(uid, masterRot);
            return;
        }

        var step = MathF.Min(comp.MoveSpeed * frameTime, dist);
        var newPos = standPos.Position + delta.Normalized() * step;
        _transform.SetMapCoordinates(uid, new MapCoordinates(newPos, standPos.MapId));
        _transform.SetWorldRotation(uid, delta.ToWorldAngle());
    }
}
