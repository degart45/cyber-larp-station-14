using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Numerics;
using Content.Server.Actions;
using Content.Server.Cargo.Components;
using Content.Server.Communications;
using Content.Server.Doors.Systems;
using Content.Server.Ghost;
using Content.Server.Light.EntitySystems;
using Content.Server.Power.Components;
using Content.Server.Power.EntitySystems;
using Content.Server.Research.Components;
using Content.Server.Research.Systems;
using Content.Shared.Access.Components;
using Content.Shared.Research.Components;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Alert;
using Content.Shared.Cargo.Components;
using Content.Shared.Communications;
using Content.Shared.Cyberware;
using Content.Shared.Cyberware.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Doors.Components;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Follower;
using Content.Shared.Humanoid;
using Content.Shared.Light.Components;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.NPC.Components;
using Content.Shared.NPC.Prototypes;
using Content.Shared.NPC.Systems;
using Content.Shared.Popups;
using Content.Shared.Radio.Components;
using Content.Shared.Roles;
using Content.Shared.Roles.Components;
using Content.Shared.VendingMachines.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.Cyberware;

/// <summary>
/// The Blackwall viral AI "Zaslon": RAM and evolution, contextual hacking, temporary body
/// takeover, level 3 incarnation into a critical host, the breach portal ultimate and the
/// counterplay around the core chip.
/// </summary>
public sealed partial class BlackwallAiSystem : EntitySystem
{
    private static readonly EntProtoId AiPrototype = "MobBlackwallAI";
    private static readonly EntProtoId MeleeBotPrototype = "MobBlackwallBotMelee";
    private static readonly EntProtoId RangedBotPrototype = "MobBlackwallBot";
    private static readonly EntProtoId EliteBotPrototype = "MobBlackwallBotElite";
    private static readonly EntProtoId CoreChipPrototype = "BlackwallCoreChip";
    private static readonly EntProtoId ClotPrototype = "EffectBlackwallClot";
    private static readonly EntProtoId ManifestPrototype = "EffectBlackwallManifest";
    private static readonly EntProtoId PortalPrototype = "EffectBlackwallPortal";
    private static readonly EntProtoId RevealMarkerPrototype = "EffectBlackwallReveal";
    private static readonly EntProtoId TakeoverMarkerPrototype = "EffectBlackwallTakeover";
    private static readonly EntProtoId ChipMarkerPrototype = "EffectBlackwallChipMarker";
    private static readonly ProtoId<AlertPrototype> RamAlert = "BlackwallRam";
    private static readonly EntProtoId<MindRoleComponent> MindRole = "MindRoleBlackwallAI";
    private static readonly ProtoId<NpcFactionPrototype> BlackwallFaction = "Blackwall";

    private static readonly EntProtoId HackAction = "ActionBlackwallHack";
    private static readonly EntProtoId TakeoverAction = "ActionBlackwallTakeover";
    private static readonly EntProtoId ManifestAction = "ActionBlackwallManifest";
    private static readonly EntProtoId EvolveAction = "ActionBlackwallEvolve";
    private static readonly EntProtoId IncarnateAction = "ActionBlackwallIncarnate";
    private static readonly EntProtoId BreachAction = "ActionBlackwallBreach";

    private static readonly EntProtoId[] AllActions =
    {
        HackAction, TakeoverAction, ManifestAction, EvolveAction, IncarnateAction, BreachAction,
    };

    private const float HackRange = 7f;
    private const float IncarnateRange = 4f;

    private const float HackCost = 6f;
    private const float ManifestCost = 10f;
    private const float TakeoverCost = 60f;
    private const float IncarnateCost = 80f;
    private const float BreachCost = 100f;

    private const float LightReward = 5f;
    private const float ConsoleReward = 30f;
    private const float MachineReward = 25f;

    private const float LightCooldown = 60f;
    private const float DoorCooldown = 30f;
    private const float ConsoleCooldown = 90f;
    private const float MachineCooldown = 60f;

    private const float HackLockSeconds = 4.5f;
    private const float HackPlayerHeatDamage = 5f;
    private const float HackPlayerCooldown = 12f;
    private const float ConsoleDisableSeconds = 55f;
    private const float MachineInfectSeconds = 60f;
    private const float ClotSeconds = 2.5f;
    private const float ManifestSeconds = 6f;
    private const float ManifestBoostSeconds = 10f;
    private const float TakeoverRange = 4f;
    private const int TakeoverLevelOneSeconds = 5;
    private const int TakeoverLevelTwoSeconds = 10;
    private const int TakeoverLevelThreeSeconds = 15;
    private const float HackingRange = 3f;
    private const float HackingTickSeconds = 1f;
    private const float HackingRamPerTick = 5f;
    private const int HackingResearchPerTick = 10;
    private const float AiMaxHealth = 100f;
    private const float DeckHackDamage = 10f;
    private const float AiSlowSeconds = 4f;
    private const float AiSlowMultiplier = 0.4f;
    private const float AiRevealSeconds = 10f;
    private const int MaxStructuralHits = 5;
    private const float CarrierCritThreshold = 160f;
    private const float NormalCritThreshold = 100f;

    private const float LevelTwoRam = 100f;
    private const float LevelThreeRam = 200f;

    private const int MaxLiveMeleeBots = 6;
    private const int MaxLiveRangedBots = 3;
    private const int MaxLiveEliteBots = 1;
    private const float CloseMeleeRange = 1.2f;
    private const float CloseMeleeStaminaDamage = 25f;
    private const float CloseMeleeCooldownSeconds = 1.5f;
    private const float PortalLevelOneHp = 50f;
    private const float PortalLevelTwoHp = 85f;
    private const float PortalLevelThreeHp = 140f;

    [Dependency] private ActionsSystem _actions = default!;
    [Dependency] private CyberwareSystem _cyberware = default!;
    [Dependency] private CyberdeckSystem _cyberdeck = default!;
    [Dependency] private NeuroOverloadSystem _overload = default!;
    [Dependency] private DoorSystem _door = default!;
    [Dependency] private PoweredLightSystem _poweredLight = default!;
    [Dependency] private PowerReceiverSystem _power = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MobThresholdSystem _thresholds = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedRoleSystem _roles = default!;
    [Dependency] private GhostSystem _ghost = default!;
    [Dependency] private NpcFactionSystem _factions = default!;
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private MovementSpeedModifierSystem _movement = default!;
    [Dependency] private ApcSystem _apc = default!;
    [Dependency] private ResearchSystem _research = default!;
    [Dependency] private SharedStaminaSystem _stamina = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;

    /// <summary>Granted action entities, keyed by holder and action prototype.</summary>
    private readonly Dictionary<(EntityUid Holder, string Proto), EntityUid> _granted = new();

    /// <summary>Per-target cooldowns for hacked devices.</summary>
    private readonly Dictionary<(EntityUid Target, string Kind), TimeSpan> _cooldowns = new();

    /// <summary>Devices whose power was disabled by the AI, with the restore time.</summary>
    private readonly Dictionary<EntityUid, TimeSpan> _powerDisabled = new();

    /// <summary>Time when the manifestation RAM regeneration boost ends, per AI.</summary>
    private readonly Dictionary<EntityUid, TimeSpan> _manifestBoost = new();

    /// <summary>Glitch markers following bodies under temporary takeover, per body.</summary>
    private readonly Dictionary<EntityUid, EntityUid> _takeoverMarkers = new();

    /// <summary>Reveal markers following a revealed AI or body, keyed by AI.</summary>
    private readonly Dictionary<EntityUid, (EntityUid Marker, EntityUid Follow, TimeSpan End)> _revealMarkers = new();

    /// <summary>Markers shown to the AI in its own form over living core chip hosts.</summary>
    private readonly Dictionary<EntityUid, EntityUid> _chipMarkers = new();

    /// <summary>APCs whose main breaker was switched off by an active hack and must be restored.</summary>
    private readonly Dictionary<EntityUid, bool> _apcHackRestore = new();

    /// <summary>Devices whose power receiver was disabled by an active hack channel.</summary>
    private readonly HashSet<EntityUid> _hackPowerDisabled = new();

    private float _chipMarkerAccumulator;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ViralAiComponent, MapInitEvent>(OnAiMapInit);
        SubscribeLocalEvent<BlackwallHackActionEvent>(OnHack);
        SubscribeLocalEvent<BlackwallTakeoverActionEvent>(OnTakeover);
        SubscribeLocalEvent<BlackwallManifestActionEvent>(OnManifest);
        SubscribeLocalEvent<BlackwallEvolveActionEvent>(OnEvolve);
        SubscribeLocalEvent<BlackwallIncarnateActionEvent>(OnIncarnate);
        SubscribeLocalEvent<BlackwallBreachActionEvent>(OnBreach);
        SubscribeLocalEvent<BlackwallInfectedImplantComponent, ExaminedEvent>(OnInfectedImplantExamined);
        SubscribeLocalEvent<BlackwallCoreChipComponent, ExaminedEvent>(OnCoreChipExamined);
        SubscribeLocalEvent<BlackwallSlowedComponent, RefreshMovementSpeedModifiersEvent>(OnSlowedRefresh);
        SubscribeLocalEvent<BlackwallRobotComponent, DamageModifyEvent>(OnRobotDamageModify);
        SubscribeLocalEvent<ViralAiComponent, BeforeDamageChangedEvent>(OnAiBeforeDamage);
    }

    private void OnAiMapInit(Entity<ViralAiComponent> ent, ref MapInitEvent args)
    {
        EnsureActions(ent.Owner);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;

        // Passive RAM generation, stability recovery and AI collapse on zero stability.
        var aiQuery = EntityQueryEnumerator<ViralAiComponent>();
        while (aiQuery.MoveNext(out var uid, out var viral))
        {
            if (TerminatingOrDeleted(uid))
                continue;

            if (viral.Stability <= 0.01f && viral.MaxStability > 0f)
            {
                CollapseAi(uid, viral, now);
                continue;
            }

            if (HasComp<BlackwallCarrierComponent>(uid))
            {
                if (_mobState.IsDead(uid) || !HasCoreChip(uid))
                {
                    ExpelCarrier(uid);
                    continue;
                }
            }
            else if (HasComp<DamageableComponent>(uid)
                     && _damageable.GetTotalDamage(uid).Float() >= AiMaxHealth)
            {
                DestroyAi(uid, viral);
                continue;
            }

            var boosted = _manifestBoost.TryGetValue(uid, out var boostEnd) && now < boostEnd;
            var regen = viral.PassiveRegen * (boosted ? 3f : 1f);

            if (viral.Ram < viral.MaxRam)
                viral.Ram = MathF.Min(viral.MaxRam, viral.Ram + regen * frameTime);

            if (viral.Stability < viral.MaxStability)
                viral.Stability = MathF.Min(viral.MaxStability, viral.Stability + 0.5f * frameTime);

            Dirty(uid, viral);
            UpdateRamAlert(uid, viral);
        }

        // Expire temporary infections and restore disabled device power.
        var infectedQuery = EntityQueryEnumerator<ViralAiInfectedComponent>();
        while (infectedQuery.MoveNext(out var uid, out var infected))
        {
            if (infected.EndTime == TimeSpan.Zero || now < infected.EndTime)
                continue;

            RemComp<ViralAiInfectedComponent>(uid);
        }

        foreach (var (uid, end) in _powerDisabled.ToArray())
        {
            if (now < end)
                continue;

            _powerDisabled.Remove(uid);

            if (Exists(uid) && !TerminatingOrDeleted(uid))
                _power.SetPowerDisabled(uid, false);
        }

        // Temporary body control: marker follow, heat burn and end of control.
        var takeoverQuery = EntityQueryEnumerator<BlackwallTakeoverComponent>();
        while (takeoverQuery.MoveNext(out var uid, out var takeover))
        {
            if (TerminatingOrDeleted(uid))
                continue;

            if (now >= takeover.EndTime || _mobState.IsDead(uid))
            {
                EndTakeover(uid, takeover);
                continue;
            }

            if (_takeoverMarkers.TryGetValue(uid, out var marker) && Exists(marker))
                _transform.SetCoordinates(marker, Transform(uid).Coordinates);

            if (TryComp<ViralAiComponent>(takeover.AiEntity, out var takeoverViral))
                ShowRamAlert(uid, takeoverViral);

            if (now < takeover.NextHeat)
                continue;

            takeover.NextHeat = now + TimeSpan.FromSeconds(1);

            // Active psychosis takes only its own capped overheat tick.
            if (HasComp<ActiveCyberpsychoComponent>(uid))
                continue;

            var damage = new DamageSpecifier { DamageDict = { ["Heat"] = takeover.HeatDamage } };
            _damageable.TryChangeDamage(uid, damage, ignoreResistances: true);
        }

        // Breach portal: destroy on damage, spawn the second wave and maintain robot limits.
        var liveBots = new Dictionary<EntityUid, (int Melee, int Ranged, int Elite)>();
        var liveMelee = 0;
        var liveRanged = 0;
        var liveElite = 0;
        var botQuery = EntityQueryEnumerator<BlackwallRobotComponent>();
        while (botQuery.MoveNext(out var botUid, out var robot))
        {
            if (TerminatingOrDeleted(botUid) || _mobState.IsDead(botUid))
                continue;

            switch (robot.Kind)
            {
                case BlackwallRobotKind.Melee:
                    liveMelee++;
                    break;
                case BlackwallRobotKind.Ranged:
                    liveRanged++;
                    break;
                case BlackwallRobotKind.Elite:
                    liveElite++;
                    break;
            }

            if (robot.Portal is not { } sourcePortal)
                continue;

            liveBots.TryGetValue(sourcePortal, out var counts);

            liveBots[sourcePortal] = robot.Kind switch
            {
                BlackwallRobotKind.Melee => (counts.Melee + 1, counts.Ranged, counts.Elite),
                BlackwallRobotKind.Ranged => (counts.Melee, counts.Ranged + 1, counts.Elite),
                _ => (counts.Melee, counts.Ranged, counts.Elite + 1),
            };
        }

        var portalQuery = EntityQueryEnumerator<BlackwallBreachPortalComponent>();
        while (portalQuery.MoveNext(out var uid, out var portal))
        {
            if (TerminatingOrDeleted(uid))
                continue;

            if (_damageable.GetTotalDamage(uid).Float() >= portal.MaxHp)
            {
                QueueDel(uid);
                continue;
            }

            if (portal.NextWave != TimeSpan.Zero && now >= portal.NextWave)
            {
                portal.NextWave = TimeSpan.Zero;
                portal.QuotaMelee += portal.Wave2Melee;
                portal.QuotaRanged += portal.Wave2Ranged;
                portal.QuotaElite += portal.Wave2Elite;
                portal.Wave2Melee = 0;
                portal.Wave2Ranged = 0;
                portal.Wave2Elite = 0;
            }

            liveBots.TryGetValue(uid, out var current);
            var portalCoords = Transform(uid).Coordinates;
            var index = current.Melee + current.Ranged + current.Elite;

            while (current.Melee < portal.QuotaMelee && liveMelee < MaxLiveMeleeBots)
            {
                SpawnPortalBot(uid, MeleeBotPrototype, portalCoords, index++);
                current.Melee++;
                liveMelee++;
            }

            while (current.Ranged < portal.QuotaRanged && liveRanged < MaxLiveRangedBots)
            {
                SpawnPortalBot(uid, RangedBotPrototype, portalCoords, index++);
                current.Ranged++;
                liveRanged++;
            }

            while (current.Elite < portal.QuotaElite && liveElite < MaxLiveEliteBots)
            {
                SpawnPortalBot(uid, EliteBotPrototype, portalCoords, index++);
                current.Elite++;
                liveElite++;
            }
        }

        // Ranged Blackwall robots strike enemies at point-blank range with stamina damage.
        var meleeQuery = EntityQueryEnumerator<BlackwallRobotComponent>();
        while (meleeQuery.MoveNext(out var robotUid, out var robotComp))
        {
            if (robotComp.Kind == BlackwallRobotKind.Melee
                || TerminatingOrDeleted(robotUid)
                || _mobState.IsDead(robotUid)
                || now < robotComp.NextMelee)
                continue;

            if (!TryFindCloseTarget(robotUid, out var victim))
                continue;

            _stamina.TakeStaminaDamage(victim, CloseMeleeStaminaDamage, source: robotUid);
            robotComp.NextMelee = now + TimeSpan.FromSeconds(CloseMeleeCooldownSeconds);
        }

        // Temporary deck slow on the AI or on its host body.
        var slowQuery = EntityQueryEnumerator<BlackwallSlowedComponent>();
        while (slowQuery.MoveNext(out var uid, out var slowed))
        {
            if (TerminatingOrDeleted(uid) || now < slowed.EndTime)
                continue;

            RemComp<BlackwallSlowedComponent>(uid);
            _movement.RefreshMovementSpeedModifiers(uid);
        }

        // Active server/console/APC hack channel: RAM flow, effects and leaving range.
        var hackStops = new List<EntityUid>();
        var hackQuery = EntityQueryEnumerator<BlackwallHackingComponent>();
        while (hackQuery.MoveNext(out var hacker, out var hacking))
        {
            if (TerminatingOrDeleted(hacker)
                || TerminatingOrDeleted(hacking.Target)
                || !InRange(hacker, hacking.Target, HackingRange)
                || !TryGetAi(hacker, out var hackAi, out var hackViral))
            {
                hackStops.Add(hacker);
                continue;
            }

            if (now < hacking.NextTick)
                continue;

            hacking.NextTick = now + TimeSpan.FromSeconds(HackingTickSeconds);
            AddRam(hackAi, hackViral, HackingRamPerTick);
            ApplyHackingTick(hacking.Target);
        }

        foreach (var hacker in hackStops)
        {
            if (Exists(hacker))
                StopHacking(hacker);
        }

        // Victims of a temporary takeover stay pinned to the controlled body and can only speak.
        var victimQuery = EntityQueryEnumerator<BlackwallTakeoverVictimComponent>();
        while (victimQuery.MoveNext(out var ghost, out var victim))
        {
            if (TerminatingOrDeleted(ghost))
                continue;

            if (TerminatingOrDeleted(victim.Body) || !HasComp<BlackwallTakeoverComponent>(victim.Body))
            {
                RemComp<BlackwallTakeoverVictimComponent>(ghost);
                continue;
            }

            _transform.SetCoordinates(ghost, Transform(victim.Body).Coordinates);
        }

        // Reveal markers follow the AI or body and expire by time.
        foreach (var (ai, reveal) in _revealMarkers.ToArray())
        {
            if (TerminatingOrDeleted(reveal.Marker) || TerminatingOrDeleted(reveal.Follow) || now >= reveal.End)
            {
                if (Exists(reveal.Marker))
                    QueueDel(reveal.Marker);

                _revealMarkers.Remove(ai);
                continue;
            }

            _transform.SetCoordinates(reveal.Marker, Transform(reveal.Follow).Coordinates);
        }

        foreach (var (body, marker) in _takeoverMarkers.ToArray())
        {
            if (Exists(marker) && !TerminatingOrDeleted(body))
                continue;

            if (Exists(marker))
                QueueDel(marker);

            _takeoverMarkers.Remove(body);
        }

        // Chip markers are visible only to the AI in its own network form (Ghost layer).
        SyncChipMarkers(frameTime);
    }

    #region Admin and roles

    /// <summary>
    /// Turns a player into the Blackwall AI: spawns an immaterial AI entity at the body and
    /// moves the mind into it with the Blackwall antagonist role.
    /// </summary>
    public void MakeBlackwallAi(EntityUid target)
    {
        if (TerminatingOrDeleted(target) || HasComp<ViralAiComponent>(target))
            return;

        if (!_mind.TryGetMind(target, out var mindId, out var mindComp))
            return;

        var ai = Spawn(AiPrototype, Transform(target).Coordinates);
        _mind.TransferTo(mindId, ai, mind: mindComp);
        _roles.MindAddRole(mindId, MindRole, mind: mindComp, silent: true);
        EnsureActions(ai);
    }

    #endregion

    #region Actions

    private void OnHack(BlackwallHackActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        var performer = args.Performer;

        if (!TryGetAi(performer, out var ai, out var viral))
            return;

        var now = _timing.CurTime;
        var target = args.Target;

        if (TerminatingOrDeleted(target) || target == performer)
        {
            _popup.PopupEntity(Loc.GetString("blackwall-hack-invalid"), performer, performer, PopupType.SmallCaution);
            return;
        }

        if (!InRange(performer, target, HackRange))
        {
            _popup.PopupEntity(Loc.GetString("blackwall-out-of-range"), performer, performer, PopupType.SmallCaution);
            return;
        }

        // Servers, comms/ID consoles, telecom servers and APCs use a channeled hack.
        if (IsHackableServer(target))
        {
            HandleServerHack(performer, ai, viral, target, now);
            return;
        }

        StopHacking(performer);

        if (!TrySpendRam(ai, viral, HackCost, performer))
            return;

        ShowClot(performer, manifest: false);

        // Living players (and implanted humans): burn them and lock implant abilities.
        TryComp<CyberwareContainerComponent>(target, out var container);
        if ((container != null && container.Slots.Count > 0)
            || (HasComp<HumanoidProfileComponent>(target)
                && TryComp<MindContainerComponent>(target, out var mindContainer)
                && mindContainer.HasMind))
        {
            HackHuman(performer, target, container, now, viral.Level, args.Action);
            return;
        }

        // Powered light: break the bulb and take a little RAM.
        if (HasComp<PoweredLightComponent>(target))
        {
            if (!CheckCooldown(target, "hack", now, LightCooldown, performer))
                return;

            if (!_poweredLight.TryDestroyBulb(target))
            {
                _popup.PopupEntity(Loc.GetString("blackwall-hack-invalid"), performer, performer, PopupType.SmallCaution);
                return;
            }

            AddRam(ai, viral, LightReward);
            _cooldowns[(target, "hack")] = now + TimeSpan.FromSeconds(LightCooldown);
            _popup.PopupEntity(Loc.GetString("blackwall-hack-light"), performer, performer, PopupType.Small);
            return;
        }

        // Door or airlock: toggle bolts or open and close.
        if (TryComp<DoorComponent>(target, out var door))
        {
            if (!CheckCooldown(target, "hack", now, DoorCooldown, performer))
                return;

            var hacked = false;

            if (TryComp<DoorBoltComponent>(target, out var bolt))
                hacked = _door.TrySetBoltDown((target, bolt), !bolt.BoltsDown, user: null);

            if (!hacked)
                hacked = _door.TryToggleDoor(target, door, user: null);

            if (!hacked)
            {
                _popup.PopupEntity(Loc.GetString("blackwall-hack-invalid"), performer, performer, PopupType.SmallCaution);
                return;
            }

            _cooldowns[(target, "hack")] = now + TimeSpan.FromSeconds(DoorCooldown);
            _popup.PopupEntity(Loc.GetString("blackwall-hack-door"), performer, performer, PopupType.Small);
            return;
        }

        // Autodoc, ripperdoc or implant dispenser: infect it for a minute.
        if (HasComp<CyberwareConsoleComponent>(target) || IsImplantVendor(target))
        {
            if (!CheckCooldown(target, "hack", now, MachineCooldown, performer))
                return;

            InfectDevice(target, ai, now + TimeSpan.FromSeconds(MachineInfectSeconds));
            AddRam(ai, viral, MachineReward);
            _cooldowns[(target, "hack")] = now + TimeSpan.FromSeconds(MachineCooldown);
            _popup.PopupEntity(Loc.GetString("blackwall-hack-machine"), performer, performer, PopupType.Small);
            return;
        }

        // Station consoles: cut power for about a minute.
        if (IsConsole(target))
        {
            if (!CheckCooldown(target, "hack", now, ConsoleCooldown, performer))
                return;

            InfectDevice(target, ai, now + TimeSpan.FromSeconds(ConsoleDisableSeconds));
            _power.SetPowerDisabled(target, true);
            _powerDisabled[target] = now + TimeSpan.FromSeconds(ConsoleDisableSeconds);
            AddRam(ai, viral, ConsoleReward);
            _cooldowns[(target, "hack")] = now + TimeSpan.FromSeconds(ConsoleCooldown);
            _popup.PopupEntity(Loc.GetString("blackwall-hack-console"), performer, performer, PopupType.Small);
            return;
        }

        _popup.PopupEntity(Loc.GetString("blackwall-hack-invalid"), performer, performer, PopupType.SmallCaution);
    }

    private void HackHuman(
        EntityUid performer,
        EntityUid target,
        CyberwareContainerComponent? container,
        TimeSpan now,
        int level,
        Entity<ActionComponent> action)
    {
        // Hacking a player burns them a little and raises the hack button cooldown.
        var heat = new DamageSpecifier { DamageDict = { ["Heat"] = HackPlayerHeatDamage } };
        _damageable.TryChangeDamage(target, heat, ignoreResistances: true, origin: performer);
        _actions.SetUseDelay((action.Owner, (ActionComponent?) action.Comp), TimeSpan.FromSeconds(HackPlayerCooldown));

        if (container == null)
        {
            _popup.PopupEntity(Loc.GetString("blackwall-hack-human-burned"), target, target, PopupType.SmallCaution);
            _popup.PopupEntity(Loc.GetString("blackwall-hack-human-self"), performer, performer, PopupType.Small);
            return;
        }

        var load = container.CurrentLoad + container.TemporaryLoad;
        var loadRatio = load / MathF.Max(1f, container.MaxNeuralLoad);
        var chance = 0.30f + Math.Clamp(loadRatio, 0f, 1.5f) * 0.45f + Math.Max(0, level - 1) * 0.05f;

        // A cyberdeck makes the hacks harder: 1.35 resistance = -35% chance.
        if (HasComp<CyberdeckUserComponent>(target))
        {
            var resistance = _cyberdeck.GetHackResistanceMultiplier(target);
            chance *= MathF.Max(0.1f, 1f - (resistance - 1f));
        }

        chance = Math.Clamp(chance, 0.05f, 0.95f);

        if (!_random.Prob(chance))
        {
            _popup.PopupEntity(Loc.GetString("blackwall-hack-resist"), target, target, PopupType.SmallCaution);
            _popup.PopupEntity(Loc.GetString("blackwall-hack-resist-self"), performer, performer, PopupType.SmallCaution);
            return;
        }

        var locked = EnsureComp<CyberwareAbilitiesLockedComponent>(target);
        locked.EndTime = now + TimeSpan.FromSeconds(HackLockSeconds);
        Dirty(target, locked);
        CancelActiveAbilities(target);

        _popup.PopupEntity(Loc.GetString("blackwall-hack-locked"), target, target, PopupType.MediumCaution);
        _popup.PopupEntity(Loc.GetString("blackwall-hack-human"), performer, performer, PopupType.Small);
    }

    private bool IsHackableServer(EntityUid target)
    {
        return HasComp<ResearchServerComponent>(target)
               || HasComp<CommunicationsConsoleComponent>(target)
               || HasComp<IdCardConsoleComponent>(target)
               || HasComp<TelecomServerComponent>(target)
               || HasComp<ApcComponent>(target);
    }

    private void HandleServerHack(EntityUid performer, EntityUid ai, ViralAiComponent viral, EntityUid target, TimeSpan now)
    {
        if (TryComp<BlackwallHackingComponent>(performer, out var active))
        {
            if (active.Target == target)
            {
                StopHacking(performer);
                _popup.PopupEntity(Loc.GetString("blackwall-hack-stopped"), performer, performer, PopupType.Small);
                return;
            }

            StopHacking(performer);
        }

        if (!TrySpendRam(ai, viral, HackCost, performer))
            return;

        ShowClot(performer, manifest: false);

        var hacking = EnsureComp<BlackwallHackingComponent>(performer);
        hacking.Target = target;
        hacking.NextTick = now + TimeSpan.FromSeconds(HackingTickSeconds);

        StartHackingEffect(target);
        _popup.PopupEntity(Loc.GetString("blackwall-hack-start"), performer, performer, PopupType.Medium);
    }

    private void StartHackingEffect(EntityUid target)
    {
        if (TryComp<ApcComponent>(target, out var apc))
        {
            if (apc.MainBreakerEnabled)
            {
                _apc.ApcToggleBreaker(target, apc);
                _apcHackRestore[target] = true;
            }

            return;
        }

        if (HasComp<CommunicationsConsoleComponent>(target)
            || HasComp<IdCardConsoleComponent>(target)
            || HasComp<TelecomServerComponent>(target))
        {
            _power.SetPowerDisabled(target, true);
            _hackPowerDisabled.Add(target);
        }
    }

    private void ApplyHackingTick(EntityUid target)
    {
        if (!TryComp<ResearchServerComponent>(target, out var server) || server.Points <= 0)
            return;

        var stolen = Math.Min(server.Points, HackingResearchPerTick);
        _research.ModifyServerPoints(target, -stolen, server);
    }

    private void StopHacking(EntityUid hacker)
    {
        if (!TryComp<BlackwallHackingComponent>(hacker, out var hacking))
            return;

        var target = hacking.Target;
        RemComp<BlackwallHackingComponent>(hacker);

        var restoreApc = _apcHackRestore.Remove(target, out var wasEnabled) && wasEnabled;
        var restorePower = _hackPowerDisabled.Remove(target);

        if (TerminatingOrDeleted(target))
            return;

        if (restoreApc && TryComp<ApcComponent>(target, out var apc) && !apc.MainBreakerEnabled)
            _apc.ApcToggleBreaker(target, apc);

        if (restorePower)
            _power.SetPowerDisabled(target, false);
    }

    private void OnTakeover(BlackwallTakeoverActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        var performer = args.Performer;

        if (!TryGetAi(performer, out var ai, out var viral))
            return;

        if (HasComp<BlackwallCarrierComponent>(performer) || HasComp<BlackwallTakeoverComponent>(performer))
        {
            _popup.PopupEntity(Loc.GetString("blackwall-takeover-unavailable"), performer, performer, PopupType.SmallCaution);
            return;
        }

        var target = args.Target;

        if (TerminatingOrDeleted(target)
            || target == performer
            || _mobState.IsDead(target)
            || !HasComp<ActorComponent>(target)
            || HasComp<ViralAiComponent>(target)
            || HasComp<BlackwallCarrierComponent>(target))
        {
            _popup.PopupEntity(Loc.GetString("blackwall-takeover-invalid"), performer, performer, PopupType.SmallCaution);
            return;
        }

        if (!InRange(performer, target, TakeoverRange))
        {
            _popup.PopupEntity(Loc.GetString("blackwall-out-of-range"), performer, performer, PopupType.SmallCaution);
            return;
        }

        if (!_mind.TryGetMind(performer, out var aiMindId, out var aiMindComp)
            || !_mind.TryGetMind(target, out var victimMindId, out var victimMindComp))
        {
            _popup.PopupEntity(Loc.GetString("blackwall-takeover-invalid"), performer, performer, PopupType.SmallCaution);
            return;
        }

        if (!TrySpendRam(ai, viral, TakeoverCost, performer))
            return;

        ShowClot(performer, manifest: false);

        var now = _timing.CurTime;
        var seconds = viral.Level switch
        {
            1 => TakeoverLevelOneSeconds,
            2 => TakeoverLevelTwoSeconds,
            _ => TakeoverLevelThreeSeconds,
        };

        // The victim stays inside the body as a pinned observer and can only speak.
        var ghost = _ghost.SpawnGhost((victimMindId, victimMindComp), target, canReturn: false);

        if (ghost != null)
        {
            var victim = EnsureComp<BlackwallTakeoverVictimComponent>(ghost.Value);
            victim.Body = target;
            _popup.PopupEntity(Loc.GetString("blackwall-takeover-victim", ("seconds", seconds)), ghost.Value, ghost.Value, PopupType.LargeCaution);
        }

        var takeover = EnsureComp<BlackwallTakeoverComponent>(target);
        takeover.AiEntity = ai;
        takeover.AiMind = aiMindId;
        takeover.VictimMind = victimMindId;
        takeover.VictimGhost = ghost ?? EntityUid.Invalid;
        takeover.EndTime = now + TimeSpan.FromSeconds(seconds);
        takeover.NextHeat = now + TimeSpan.FromSeconds(1);
        takeover.HeatDamage = 1.5f;

        // No chip is installed during temporary takeover: the body is covered in AI glitches.
        var marker = Spawn(TakeoverMarkerPrototype, Transform(target).Coordinates);
        _takeoverMarkers[target] = marker;

        _mind.TransferTo(aiMindId, target, mind: aiMindComp);
        EnsureActions(target);
        ShowRamAlert(target, viral);

        _popup.PopupEntity(Loc.GetString("blackwall-takeover-success", ("seconds", seconds)), target, PopupType.MediumCaution);
    }

    private void OnManifest(BlackwallManifestActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        var performer = args.Performer;

        if (!TryGetAi(performer, out var ai, out var viral))
            return;

        if (!TrySpendRam(ai, viral, ManifestCost, performer))
            return;

        ShowClot(performer, manifest: true);
        _manifestBoost[ai] = _timing.CurTime + TimeSpan.FromSeconds(ManifestBoostSeconds);
        _popup.PopupEntity(Loc.GetString("blackwall-manifest"), performer, performer, PopupType.Medium);
    }

    private void OnEvolve(BlackwallEvolveActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        var performer = args.Performer;

        if (!TryGetAi(performer, out var ai, out var viral))
            return;

        if (viral.CarrierHost || viral.Level >= 3)
        {
            _popup.PopupEntity(Loc.GetString("blackwall-evolve-max"), performer, performer, PopupType.SmallCaution);
            return;
        }

        var needed = viral.Level == 1 ? LevelTwoRam : LevelThreeRam;

        if (viral.Ram + 0.01f < needed)
        {
            _popup.PopupEntity(Loc.GetString("blackwall-evolve-ram", ("ram", MathF.Floor(needed))), performer, performer, PopupType.SmallCaution);
            return;
        }

        viral.Ram = MathF.Max(0f, viral.Ram - needed);
        viral.Level++;
        viral.MaxRam = viral.Level * 100f;
        viral.Stability = viral.MaxStability;
        Dirty(ai, viral);

        ShowClot(performer, manifest: false);
        _popup.PopupEntity(Loc.GetString("blackwall-evolve-done", ("level", viral.Level)), performer, performer, PopupType.Medium);
    }

    private void OnIncarnate(BlackwallIncarnateActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        var performer = args.Performer;

        if (!TryGetAi(performer, out var ai, out var viral))
            return;

        if (viral.Level < 3 || viral.CarrierHost || HasComp<BlackwallCarrierComponent>(performer))
        {
            _popup.PopupEntity(Loc.GetString("blackwall-incarnate-level"), performer, performer, PopupType.SmallCaution);
            return;
        }

        var target = args.Target;

        if (TerminatingOrDeleted(target)
            || target == performer
            || !TryComp<CyberwareContainerComponent>(target, out var targetContainer)
            || targetContainer.Slots.Count == 0
            || !HasComp<HumanoidProfileComponent>(target)
            || HasComp<BlackwallCarrierComponent>(target))
        {
            _popup.PopupEntity(Loc.GetString("blackwall-incarnate-invalid"), performer, performer, PopupType.SmallCaution);
            return;
        }

        if (!InRange(performer, target, IncarnateRange))
        {
            _popup.PopupEntity(Loc.GetString("blackwall-out-of-range"), performer, performer, PopupType.SmallCaution);
            return;
        }

        var wasDead = _mobState.IsDead(target);
        var hasChip = HasCoreChip(target);
        var hasActor = TryComp<ActorComponent>(target, out _);
        var hasOldMind = _mind.TryGetMind(target, out var oldMindId, out var oldMindComp);

        // Level 3 may take dead bodies, bodies without a live player (SSD/left) and living
        // hosts that already carry the core chip in their operating system slot.
        if (!wasDead && hasActor && !hasChip)
        {
            _popup.PopupEntity(Loc.GetString("blackwall-incarnate-not-valid"), performer, performer, PopupType.SmallCaution);
            return;
        }

        if (!_mind.TryGetMind(performer, out var aiMindId, out var aiMindComp))
            return;

        if (!TrySpendRam(ai, viral, IncarnateCost, performer))
            return;

        var targetXform = Transform(target);

        // Install the core chip into the operating system slot, dropping an old implant if any.
        if (!hasChip)
        {
            var chip = Spawn(CoreChipPrototype, targetXform.Coordinates);

            if (_cyberware.TryRemoveImplant(target, CyberwareZone.OperatingSystem, out var oldImplant) && oldImplant != null)
                _transform.SetCoordinates(oldImplant.Value, targetXform.Coordinates);

            if (!_cyberware.TryInsertImplant(target, chip))
            {
                QueueDel(chip);
                AddRam(ai, viral, IncarnateCost);
                _popup.PopupEntity(Loc.GetString("blackwall-incarnate-invalid"), performer, performer, PopupType.SmallCaution);
                return;
            }
        }

        // Put the old owner into an observer ghost when the body still has a mind.
        if (hasOldMind && oldMindId != aiMindId && Exists(oldMindId))
        {
            var ghost = _ghost.SpawnGhost((oldMindId, oldMindComp), target, canReturn: false);

            if (ghost != null)
                _popup.PopupEntity(Loc.GetString("blackwall-incarnate-victim"), ghost.Value, ghost.Value, PopupType.LargeCaution);
        }

        var carrier = EnsureComp<BlackwallCarrierComponent>(target);
        carrier.OriginalMind = hasOldMind ? oldMindId : EntityUid.Invalid;
        Dirty(target, carrier);

        // Move the viral AI state into the body. The overlay hides it while CarrierHost is set.
        var carrierViral = EnsureComp<ViralAiComponent>(target);
        carrierViral.Level = 3;
        carrierViral.MaxRam = 300f;
        carrierViral.Ram = viral.Ram;
        carrierViral.MaxStability = viral.MaxStability;
        carrierViral.Stability = viral.MaxStability;
        carrierViral.PassiveRegen = viral.PassiveRegen;
        carrierViral.CarrierHost = true;
        carrierViral.StructuralHits = 0;
        Dirty(target, carrierViral);

        _mind.TransferTo(aiMindId, target, mind: aiMindComp);
        _thresholds.SetMobStateThreshold(target, FixedPoint2.New(CarrierCritThreshold), MobState.Critical);

        if (wasDead)
        {
            // Raise a dead body from death at the carrier's 160 HP critical threshold.
            _damageable.ClearAllDamage(target);
            _mobState.ChangeMobState(target, MobState.Alive);
        }

        _thresholds.VerifyThresholds(target);
        _cyberware.RefreshLoad((target, targetContainer));

        _factions.AddFaction(target, BlackwallFaction);
        EnsureActions(target);

        ShowClot(target, manifest: false, broadcast: true);

        // The old AI entity is no longer needed; the AI now lives in the carrier body.
        RemoveActions(performer);
        _manifestBoost.Remove(performer);
        QueueDel(performer);

        _popup.PopupEntity(Loc.GetString("blackwall-incarnated"), target, PopupType.Large);
    }

    private void OnBreach(BlackwallBreachActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        var performer = args.Performer;

        if (!TryGetAi(performer, out var ai, out var viral))
            return;

        if (!TrySpendRam(ai, viral, BreachCost, performer))
            return;

        var now = _timing.CurTime;
        var level = Math.Clamp(viral.Level, 1, 3);
        var portal = Spawn(PortalPrototype, Transform(performer).Coordinates);
        var portalComp = EnsureComp<BlackwallBreachPortalComponent>(portal);
        portalComp.Summoner = GetNetEntity(performer);
        portalComp.Level = level;
        portalComp.MaxHp = level switch
        {
            1 => PortalLevelOneHp,
            2 => PortalLevelTwoHp,
            _ => PortalLevelThreeHp,
        };

        switch (level)
        {
            case 1:
                portalComp.QuotaMelee = 1;
                break;
            case 2:
                portalComp.QuotaMelee = 1;
                portalComp.QuotaRanged = 1;
                break;
            default:
                portalComp.QuotaMelee = 1;
                portalComp.QuotaRanged = 1;
                portalComp.QuotaElite = 1;
                portalComp.Wave2Melee = 1;
                portalComp.NextWave = now + TimeSpan.FromSeconds(15);
                break;
        }

        Dirty(portal, portalComp);

        ShowClot(performer, manifest: false);
        _popup.PopupEntity(Loc.GetString("blackwall-breach-open"), performer, PopupType.LargeCaution);
    }

    private void SpawnPortalBot(EntityUid portal, EntProtoId proto, EntityCoordinates coords, int index)
    {
        var x = (index % 2 == 0 ? -0.5f : 0.5f) + (index >= 2 ? (index % 2 == 0 ? -0.2f : 0.2f) : 0f);
        var y = (index / 2) * 0.35f;
        var bot = Spawn(proto, coords.Offset(new Vector2(x, y)));
        var robot = EnsureComp<BlackwallRobotComponent>(bot);
        robot.Portal = portal;
    }

    private bool TryFindCloseTarget(EntityUid bot, out EntityUid target)
    {
        target = default;

        if (!TryComp<NpcFactionMemberComponent>(bot, out var ownFaction))
            return false;

        foreach (var (candidate, _) in _lookup.GetEntitiesInRange<MobStateComponent>(Transform(bot).Coordinates, CloseMeleeRange))
        {
            if (candidate == bot
                || TerminatingOrDeleted(candidate)
                || !_mobState.IsAlive(candidate)
                || HasComp<BlackwallRobotComponent>(candidate)
                || !HasComp<StaminaComponent>(candidate))
                continue;

            if (TryComp<NpcFactionMemberComponent>(candidate, out var otherFaction)
                && _factions.IsEntityFriendly((bot, ownFaction), (candidate, otherFaction)))
                continue;

            target = candidate;
            return true;
        }

        return false;
    }

    #endregion

    #region AI helpers

    private bool TryGetAi(EntityUid performer, out EntityUid aiHolder, [NotNullWhen(true)] out ViralAiComponent? viral)
    {
        if (TryComp<ViralAiComponent>(performer, out viral))
        {
            aiHolder = performer;
            return true;
        }

        if (TryComp<BlackwallTakeoverComponent>(performer, out var takeover)
            && Exists(takeover.AiEntity)
            && TryComp<ViralAiComponent>(takeover.AiEntity, out viral))
        {
            aiHolder = takeover.AiEntity;
            return true;
        }

        aiHolder = default;
        viral = null;
        return false;
    }

    private bool TrySpendRam(EntityUid ai, ViralAiComponent viral, float cost, EntityUid performer)
    {
        if (viral.Ram + 0.01f < cost)
        {
            _popup.PopupEntity(Loc.GetString("blackwall-not-enough-ram"), performer, performer, PopupType.SmallCaution);
            return false;
        }

        viral.Ram = MathF.Max(0f, viral.Ram - cost);
        Dirty(ai, viral);
        return true;
    }

    private void AddRam(EntityUid ai, ViralAiComponent viral, float amount)
    {
        viral.Ram = MathF.Min(viral.MaxRam, viral.Ram + amount);
        Dirty(ai, viral);
    }

    private bool CheckCooldown(EntityUid target, string kind, TimeSpan now, float seconds, EntityUid performer)
    {
        if (_cooldowns.TryGetValue((target, kind), out var end) && now < end)
        {
            var left = MathF.Ceiling((float) (end - now).TotalSeconds);
            _popup.PopupEntity(Loc.GetString("blackwall-cooldown", ("seconds", left)), performer, performer, PopupType.SmallCaution);
            return false;
        }

        return true;
    }

    private bool InRange(EntityUid from, EntityUid to, float range)
    {
        var fromXform = Transform(from);
        var toXform = Transform(to);

        if (fromXform.MapID != toXform.MapID)
            return false;

        var offset = _transform.GetWorldPosition(toXform) - _transform.GetWorldPosition(fromXform);
        return offset.LengthSquared() <= range * range;
    }

    private void CancelActiveAbilities(EntityUid target)
    {
        if (HasComp<ActiveSandevistanComponent>(target))
            RemComp<ActiveSandevistanComponent>(target);

        if (HasComp<ActiveKerenzikovComponent>(target))
            RemComp<ActiveKerenzikovComponent>(target);

        if (HasComp<ActiveThermalOpticsComponent>(target))
            RemComp<ActiveThermalOpticsComponent>(target);

        if (HasComp<ActiveMonowireWhipComponent>(target))
            RemComp<ActiveMonowireWhipComponent>(target);
    }

    private bool IsImplantVendor(EntityUid target)
    {
        if (!HasComp<VendingMachineComponent>(target))
            return false;

        var protoId = MetaData(target).EntityPrototype?.ID;
        return protoId != null && protoId.StartsWith("CyberwareVending", StringComparison.Ordinal);
    }

    private bool IsConsole(EntityUid target)
    {
        return HasComp<CommunicationsConsoleComponent>(target)
            || HasComp<ResearchConsoleComponent>(target)
            || HasComp<CargoPalletConsoleComponent>(target)
            || HasComp<CargoBountyConsoleComponent>(target)
            || HasComp<CargoOrderConsoleComponent>(target);
    }

    private void InfectDevice(EntityUid target, EntityUid ai, TimeSpan endTime)
    {
        var infected = EnsureComp<ViralAiInfectedComponent>(target);
        infected.Ai = GetNetEntity(ai);
        infected.EndTime = endTime;
        Dirty(target, infected);
    }

    private void ShowClot(EntityUid around, bool manifest, bool broadcast = false)
    {
        if (TerminatingOrDeleted(around))
            return;

        Spawn(manifest ? ManifestPrototype : ClotPrototype, Transform(around).Coordinates);
    }

    private void EnsureActions(EntityUid holder)
    {
        if (TerminatingOrDeleted(holder))
            return;

        foreach (var proto in AllActions)
        {
            var key = (holder, proto.Id);

            if (_granted.TryGetValue(key, out var existing) && !TerminatingOrDeleted(existing))
                continue;

            EntityUid? actionId = null;

            if (!_actions.AddAction(holder, ref actionId, proto) || actionId == null)
                continue;

            _granted[key] = actionId.Value;
        }
    }

    private void RemoveActions(EntityUid holder)
    {
        foreach (var key in _granted.Keys.ToArray())
        {
            if (key.Holder != holder)
                continue;

            if (_granted.Remove(key, out var actionId) && !TerminatingOrDeleted(actionId))
                _actions.RemoveAction(holder, actionId);
        }
    }

    private void CollapseAi(EntityUid uid, ViralAiComponent viral, TimeSpan now)
    {
        if (HasComp<BlackwallCarrierComponent>(uid))
        {
            ExpelCarrier(uid);
            return;
        }

        // A burned out AI loses control of any body it took over.
        EndTakeoversForAi(uid);

        // Trace collapse: the AI drops to a weakened level 1 form and loses its RAM.
        viral.Level = 1;
        viral.MaxRam = 100f;
        viral.Ram = 0f;
        viral.Stability = MathF.Max(25f, viral.MaxStability * 0.5f);
        Dirty(uid, viral);
        _manifestBoost.Remove(uid);
    }

    #endregion

    #region Carrier

    private bool HasCoreChip(EntityUid carrier)
    {
        return TryComp<CyberwareContainerComponent>(carrier, out var container) && HasCoreChipInContainer(container);
    }

    private bool HasCoreChipInContainer(CyberwareContainerComponent container)
    {
        if (!container.Slots.TryGetValue(CyberwareZone.OperatingSystem, out var net))
            return false;

        var implant = GetEntity(net);

        return !TerminatingOrDeleted(implant) && HasComp<BlackwallCoreChipComponent>(implant);
    }

    /// <summary>
    /// Expels the AI from its carrier: the AI returns as a weakened level 1 network form and
    /// the original owner's mind returns to the body. Used on death, chip removal and trace collapse.
    /// </summary>
    private void ExpelCarrier(EntityUid carrier)
    {
        if (!TryComp<BlackwallCarrierComponent>(carrier, out var carrierComp))
            return;

        StopHacking(carrier);
        RemoveActions(carrier);
        _manifestBoost.Remove(carrier);
        _alerts.ClearAlert(carrier, RamAlert);

        var coords = Transform(carrier).Coordinates;
        var newAi = Spawn(AiPrototype, coords);

        if (TryComp<ViralAiComponent>(newAi, out var newViral))
        {
            newViral.Level = 1;
            newViral.MaxRam = 100f;
            newViral.Ram = 0f;
            newViral.MaxStability = 100f;
            newViral.Stability = 50f;
            newViral.CarrierHost = false;
            Dirty(newAi, newViral);
        }

        if (_mind.TryGetMind(carrier, out var aiMindId, out var aiMindComp))
            _mind.TransferTo(aiMindId, newAi, mind: aiMindComp);

        if (Exists(carrierComp.OriginalMind) && TryComp<MindComponent>(carrierComp.OriginalMind, out var oldMind))
            _mind.TransferTo(carrierComp.OriginalMind, carrier, mind: oldMind);

        RemComp<ViralAiComponent>(carrier);
        RemComp<BlackwallCarrierComponent>(carrier);
        _factions.RemoveFaction(carrier, BlackwallFaction);

        _thresholds.SetMobStateThreshold(carrier, FixedPoint2.New(NormalCritThreshold), MobState.Critical);
        _thresholds.VerifyThresholds(carrier);

        if (TryComp<CyberwareContainerComponent>(carrier, out var container))
            _cyberware.RefreshLoad((carrier, container));

        EnsureActions(newAi);

        if (!TerminatingOrDeleted(carrier))
            _popup.PopupEntity(Loc.GetString("blackwall-expelled"), carrier, PopupType.LargeCaution);
    }

    #endregion

    #region Takeover

    private void EndTakeover(EntityUid body, BlackwallTakeoverComponent takeover)
    {
        if (_takeoverMarkers.Remove(body, out var marker) && Exists(marker))
            QueueDel(marker);

        if (Exists(body))
        {
            StopHacking(body);
            RemoveActions(body);
            _alerts.ClearAlert(body, RamAlert);
        }

        if (Exists(takeover.AiEntity)
            && TryComp<MindComponent>(takeover.AiMind, out var aiMind)
            && _mind.TryGetMind(body, out var currentMindId, out _)
            && currentMindId == takeover.AiMind)
        {
            _mind.TransferTo(takeover.AiMind, takeover.AiEntity, mind: aiMind);
        }

        var restored = false;
        if (!TerminatingOrDeleted(body)
            && !_mobState.IsDead(body)
            && Exists(takeover.VictimMind)
            && TryComp<MindComponent>(takeover.VictimMind, out var victimMind))
        {
            _mind.TransferTo(takeover.VictimMind, body, mind: victimMind);
            restored = true;
        }

        var ghost = takeover.VictimGhost;
        if (Exists(ghost))
        {
            RemComp<BlackwallTakeoverVictimComponent>(ghost);

            if (restored)
                QueueDel(ghost);
        }

        RemComp<BlackwallTakeoverComponent>(body);
    }

    #endregion

    #region Cyberdeck hack, slow, reveal and destruction

    /// <summary>
    /// Applies the merged remote hack effect of the cyberdeck to the viral AI or its host body:
    /// burns RAM, slows the target for 4 seconds, reveals it to everyone for 10 seconds and
    /// deals one structural hit to the network form.
    /// </summary>
    public void ApplyDeckHack(EntityUid ai, EntityUid target, EntityUid user, ViralAiComponent viral, TimeSpan now, CyberImplantCyberdeckComponent deck)
    {
        viral.Ram = MathF.Max(0f, viral.Ram - deck.TraceRamBurn);
        Dirty(ai, viral);

        var damage = new DamageSpecifier { DamageDict = { ["Heat"] = DeckHackDamage } };
        _damageable.TryChangeDamage(target, damage, ignoreResistances: true, origin: user);

        SlowTarget(target, AiSlowSeconds, AiSlowMultiplier);
        RevealAiToAll(ai, target, user, AiRevealSeconds, deck.TraceRevealRange, now);

        if (viral.CarrierHost || HasComp<BlackwallCarrierComponent>(ai))
        {
            // The structural counter is hidden and reset inside a carrier body.
            viral.StructuralHits = 0;
            Dirty(ai, viral);
            return;
        }

        viral.StructuralHits++;
        Dirty(ai, viral);

        if (viral.StructuralHits >= MaxStructuralHits)
            DestroyAi(ai, viral);
    }

    public void SlowTarget(EntityUid target, float seconds, float multiplier)
    {
        if (TerminatingOrDeleted(target) || !HasComp<MovementSpeedModifierComponent>(target))
            return;

        var slowed = EnsureComp<BlackwallSlowedComponent>(target);
        slowed.EndTime = _timing.CurTime + TimeSpan.FromSeconds(seconds);
        slowed.SpeedMultiplier = multiplier;
        Dirty(target, slowed);
        _movement.RefreshMovementSpeedModifiers(target);
    }

    private void RevealAiToAll(EntityUid ai, EntityUid follow, EntityUid viewer, float seconds, float revealRange, TimeSpan now)
    {
        if (_revealMarkers.TryGetValue(ai, out var old) && Exists(old.Marker))
            QueueDel(old.Marker);

        var marker = Spawn(RevealMarkerPrototype, Transform(follow).Coordinates);
        _revealMarkers[ai] = (marker, follow, now + TimeSpan.FromSeconds(seconds));

        var exposure = EnsureComp<ViralAiExposureComponent>(ai);
        exposure.Tracker = GetNetEntity(viewer);
        exposure.RevealRange = revealRange;
        exposure.EndTime = now + TimeSpan.FromSeconds(seconds);
        Dirty(ai, exposure);
    }

    private void OnSlowedRefresh(Entity<BlackwallSlowedComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        args.ModifySpeed(ent.Comp.SpeedMultiplier);
    }

    private void OnRobotDamageModify(Entity<BlackwallRobotComponent> ent, ref DamageModifyEvent args)
    {
        if (args.Origin is not { } origin || TerminatingOrDeleted(origin))
            return;

        if (!TryComp<NpcFactionMemberComponent>(ent.Owner, out var own)
            || !TryComp<NpcFactionMemberComponent>(origin, out var other))
            return;

        if (_factions.IsEntityFriendly((ent.Owner, own), (origin, other)))
            args.Damage = new DamageSpecifier();
    }

    private void OnAiBeforeDamage(Entity<ViralAiComponent> ent, ref BeforeDamageChangedEvent args)
    {
        // Carrier bodies use ordinary human damage rules.
        if (ent.Comp.CarrierHost || HasComp<BlackwallCarrierComponent>(ent.Owner))
            return;

        // The network form never takes radiation damage and never bleeds (no bloodstream).
        args.Damage.DamageDict.Remove("Radiation");

        var hacking = HasComp<BlackwallHackingComponent>(ent.Owner);
        var deckAttack = args.Origin is { } origin && HasComp<CyberdeckUserComponent>(origin);

        if (!hacking && !deckAttack)
        {
            args.Cancelled = true;
            return;
        }

        if (args.Damage.DamageDict.Count == 0)
            args.Cancelled = true;
    }

    private void UpdateRamAlert(EntityUid uid, ViralAiComponent viral)
    {
        ShowRamAlert(uid, viral);
    }

    private void ShowRamAlert(EntityUid uid, ViralAiComponent viral)
    {
        if (TerminatingOrDeleted(uid))
            return;

        EnsureComp<AlertsComponent>(uid);
        _alerts.ShowAlert(uid, RamAlert);
    }

    private void EndTakeoversForAi(EntityUid ai)
    {
        var bodies = new List<EntityUid>();
        var query = EntityQueryEnumerator<BlackwallTakeoverComponent>();
        while (query.MoveNext(out var body, out var takeover))
        {
            if (takeover.AiEntity == ai)
                bodies.Add(body);
        }

        foreach (var body in bodies)
        {
            if (TryComp<BlackwallTakeoverComponent>(body, out var takeover))
                EndTakeover(body, takeover);
        }
    }

    private void DestroyAi(EntityUid ai, ViralAiComponent viral)
    {
        EndTakeoversForAi(ai);

        if (_revealMarkers.Remove(ai, out var reveal) && Exists(reveal.Marker))
            QueueDel(reveal.Marker);

        StopHacking(ai);
        RemoveActions(ai);
        _manifestBoost.Remove(ai);
        _alerts.ClearAlert(ai, RamAlert);

        if (_mind.TryGetMind(ai, out var mindId, out var mindComp))
        {
            var ghost = _ghost.SpawnGhost((mindId, mindComp), ai, canReturn: false);

            if (ghost != null)
                _popup.PopupEntity(Loc.GetString("blackwall-ai-destroyed"), ghost.Value, ghost.Value, PopupType.LargeCaution);
        }

        if (!TerminatingOrDeleted(ai))
            QueueDel(ai);
    }

    private void SyncChipMarkers(float frameTime)
    {
        foreach (var (target, marker) in _chipMarkers.ToArray())
        {
            if (TerminatingOrDeleted(target) || TerminatingOrDeleted(marker))
            {
                if (Exists(marker))
                    QueueDel(marker);

                _chipMarkers.Remove(target);
                continue;
            }

            _transform.SetCoordinates(marker, Transform(target).Coordinates.Offset(new Vector2(0f, 0.7f)));
        }

        _chipMarkerAccumulator += frameTime;

        if (_chipMarkerAccumulator < 0.5f)
            return;

        _chipMarkerAccumulator = 0f;

        var wanted = new HashSet<EntityUid>();
        var query = EntityQueryEnumerator<CyberwareContainerComponent>();
        while (query.MoveNext(out var uid, out var container))
        {
            if (TerminatingOrDeleted(uid) || !_mobState.IsAlive(uid) || HasComp<BlackwallCarrierComponent>(uid))
                continue;

            if (!HasCoreChipInContainer(container))
                continue;

            wanted.Add(uid);

            if (_chipMarkers.ContainsKey(uid))
                continue;

            var marker = Spawn(ChipMarkerPrototype, Transform(uid).Coordinates.Offset(new Vector2(0f, 0.7f)));
            _chipMarkers[uid] = marker;
        }

        foreach (var (target, marker) in _chipMarkers.ToArray())
        {
            if (wanted.Contains(target))
                continue;

            if (Exists(marker))
                QueueDel(marker);

            _chipMarkers.Remove(target);
        }
    }

    #endregion

    #region Examine

    private void OnInfectedImplantExamined(Entity<BlackwallInfectedImplantComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString("blackwall-infected-implant-examine"));
    }

    private void OnCoreChipExamined(Entity<BlackwallCoreChipComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString("blackwall-core-chip-examine"));
    }

    #endregion
}
