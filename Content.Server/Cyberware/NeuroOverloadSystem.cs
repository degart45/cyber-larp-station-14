using Content.Server.Chat.Managers;
using Content.Server.Objectives;
using Content.Server.Objectives.Systems;
using Content.Shared.Actions;
using Content.Shared.Cyberware;
using Content.Shared.Cyberware.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.GameTicking;
using Content.Shared.Humanoid;
using Content.Shared.Mind;
using Content.Shared.Popups;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Roles;
using Content.Shared.Roles.Components;
using Content.Shared.StatusEffectNew;
using Robust.Shared.GameObjects;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.Cyberware;

/// <summary>
/// Three stage destabilization of the neural interface and full cyberpsychosis. Hidden
/// susceptibility is rolled for about a third of the crew when they spawn.
/// The psychosis also grants a solo antagonist role with up to three kill targets.
/// </summary>
public sealed partial class NeuroOverloadSystem : EntitySystem
{
    private const float SusceptibleChance = 0.33f;
    private const float TemporaryLoadPeak = 15f;
    private const float TemporaryLoadTime = 12f;
    private const float StageOneSeconds = 30f;
    private const float StageTwoSeconds = 60f;
    private const float StageThreeDamage = 9f;
    private const float OverheatDamage = 0.8f;
    private const float TargetClosurePoisonHeal = 25f;
    private const float PsychoCritThreshold = 160f;
    private const float HealedCritThreshold = 100f;
    private const float RehabLoadLimit = 70f;
    private const float MarkerRemovalChance = 0.75f;
    private const float TargetCheckInterval = 1f;
    private const float RouletteChance = 0.5f;

    private static readonly EntProtoId<MindRoleComponent> CyberpsychoRole = "MindRoleCyberpsycho";
    private static readonly EntProtoId CyberpsychoObjective = "CyberpsychoKillObjective";

    private const int MaxPsychoTargets = 3;

    /// <summary>Status effect that ignores the damage-based movement slowdown.</summary>
    private static readonly EntProtoId Adrenaline = "StatusEffectAdrenaline";

    [Dependency] private IChatManager _chat = default!;
    [Dependency] private CyberwareSystem _cyberware = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private MobThresholdSystem _thresholds = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private NeuropozyneSystem _neuropozyne = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedRoleSystem _roles = default!;
    [Dependency] private ObjectivesSystem _objectives = default!;
    [Dependency] private TargetObjectiveSystem _target = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    /// <summary>Seconds spent above the load limit without neuropozyne, per body.</summary>
    private readonly Dictionary<EntityUid, float> _overload = new();

    /// <summary>Stage reached per body, so warnings and sounds fire once.</summary>
    private readonly Dictionary<EntityUid, int> _stage = new();

    /// <summary>Next heartbeat sound time per body.</summary>
    private readonly Dictionary<EntityUid, TimeSpan> _nextBeat = new();

    /// <summary>Kill objectives handed out to each cyberpsycho.</summary>
    private readonly Dictionary<EntityUid, List<EntityUid>> _psychoObjectives = new();

    /// <summary>Bodies that already got the antagonist mind role.</summary>
    private readonly HashSet<EntityUid> _psychoRoles = new();

    /// <summary>Next check of the assigned kill targets, per body.</summary>
    private readonly Dictionary<EntityUid, TimeSpan> _nextTargetCheck = new();

    /// <summary>Targets already counted as closed for each cyberpsycho.</summary>
    private readonly Dictionary<EntityUid, HashSet<EntityUid>> _countedTargets = new();

    private float _accumulator;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PlayerSpawnCompleteEvent>(OnSpawnComplete);
        SubscribeLocalEvent<NeuroOverloadComponent, ExaminedEvent>(OnExamined);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;

        ExpireTemporaryLoads(now);
        TickPsychosis(now);
        ClearNormalLoadStages();

        _accumulator += frameTime;

        if (_accumulator < 1f)
            return;

        _accumulator -= 1f;

        var query = EntityQueryEnumerator<CyberwareContainerComponent>();
        while (query.MoveNext(out var uid, out var container))
        {
            if (TerminatingOrDeleted(uid) || !_mobState.IsAlive(uid))
                continue;

            if (HasComp<ActiveCyberpsychoComponent>(uid))
                continue;

            var load = container.CurrentLoad + container.TemporaryLoad;
            var unstable = load > container.MaxLoadLimit && !_neuropozyne.HasProtection(uid);

            if (!unstable)
            {
                ResetBody(uid);
                continue;
            }

            var timer = _overload.GetValueOrDefault(uid) + 1f;
            _overload[uid] = timer;

            var stage = timer >= StageTwoSeconds ? 3 : timer >= StageOneSeconds ? 2 : 1;
            ApplyStage(uid, stage, now);
        }
    }

    #region Hidden susceptibility

    private void OnSpawnComplete(PlayerSpawnCompleteEvent args)
    {
        if (args.Mob == EntityUid.Invalid || args.Silent)
            return;

        if (!HasComp<CyberwareContainerComponent>(args.Mob))
            return;

        if (HasComp<CyberpsychosisSusceptibleComponent>(args.Mob))
            return;

        if (!_random.Prob(SusceptibleChance))
            return;

        AddComp<CyberpsychosisSusceptibleComponent>(args.Mob);
    }

    #endregion

    #region Stages

    private void ApplyStage(EntityUid uid, int stage, TimeSpan now)
    {
        var previous = _stage.GetValueOrDefault(uid);

        var marker = EnsureComp<NeuroOverloadComponent>(uid);

        if (marker.Stage < stage)
        {
            marker.Stage = stage;
            Dirty(uid, marker);
            _stage[uid] = stage;
        }

        // The warning is sent once, when the interface first destabilizes.
        if (previous <= 0)
            SendChat(uid, Loc.GetString("cyberware-overload-warning"));

        if (stage >= 2)
        {
            var next = _nextBeat.GetValueOrDefault(uid);

            if (now >= next)
            {
                _nextBeat[uid] = now + TimeSpan.FromSeconds(2);
            }
        }

        if (stage < 3)
            return;

        if (HasComp<CyberpsychosisSusceptibleComponent>(uid))
        {
            ActivatePsychosis(uid);
            return;
        }

        var damage = new DamageSpecifier
        {
            DamageDict = { ["Blunt"] = 4, ["Slash"] = 2, ["Poison"] = 3 },
        };

        _damageable.TryChangeDamage(uid, damage, ignoreResistances: true);
    }

    private void ResetBody(EntityUid uid)
    {
        _overload.Remove(uid);
        _stage.Remove(uid);
        _nextBeat.Remove(uid);

        if (TryComp<NeuroOverloadComponent>(uid, out var marker))
        {
            marker.Stage = 0;
            Dirty(uid, marker);
            RemComp<NeuroOverloadComponent>(uid);
        }
    }

    /// <summary>
    /// Drops any leftover overload stage as soon as the body is back at a normal load,
    /// so the examine line and the camera shake cannot stick at 12 / 100%.
    /// </summary>
    private void ClearNormalLoadStages()
    {
        var query = EntityQueryEnumerator<NeuroOverloadComponent>();
        while (query.MoveNext(out var uid, out _))
        {
            if (TerminatingOrDeleted(uid) || HasComp<ActiveCyberpsychoComponent>(uid))
                continue;

            if (TryComp<CyberwareContainerComponent>(uid, out var container))
            {
                var load = container.CurrentLoad + container.TemporaryLoad;

                if (load > container.MaxLoadLimit && !_neuropozyne.HasProtection(uid))
                    continue;
            }

            ResetBody(uid);
        }
    }

    #endregion

    #region Cyberpsychosis

    private void ActivatePsychosis(EntityUid uid)
    {
        if (HasComp<ActiveCyberpsychoComponent>(uid))
            return;

        AddComp<ActiveCyberpsychoComponent>(uid);

        // A cyberpsycho moves at full speed: the adrenaline status effect has
        // IgnoreSlowOnDamage, which nullifies the damage-based movement penalty.
        _statusEffects.TryAddStatusEffectDuration(uid, Adrenaline, null);

        _thresholds.SetMobStateThreshold(uid, FixedPoint2.New(PsychoCritThreshold), MobState.Critical);

        // Every installed implant switches to its overclocked stats.
        if (TryComp<CyberwareContainerComponent>(uid, out var container))
        {
            container.CurrentLoad = MathF.Max(container.CurrentLoad, container.MaxNeuralLoad);
            Dirty(uid, container);
        }

        SendChat(uid, Loc.GetString("cyberware-cyberpsycho-start"));
        _stage[uid] = 3;

        StartAntag(uid);
    }

    private void TickPsychosis(TimeSpan now)
    {
        var query = EntityQueryEnumerator<ActiveCyberpsychoComponent>();
        while (query.MoveNext(out var uid, out var psycho))
        {
            if (TerminatingOrDeleted(uid))
                continue;

            if (!HasComp<DamageableComponent>(uid))
                continue;

            var total = _damageable.GetTotalDamage(uid).Float();

            // Falling into deep critical condition ends the psychosis for good.
            if (total >= psycho.CriticalThreshold || !_mobState.IsAlive(uid))
            {
                EndPsychosis(uid, rehabilitated: true);
                continue;
            }

            TickPsychoTargets(uid, now);

            if (!HasComp<ActiveCyberpsychoComponent>(uid))
                continue;

            // Slow overheat damage (0.8 Poison/s), but it stops before the psycho kills itself.
            if (total < psycho.OverheatFloor)
            {
                var damage = new DamageSpecifier { DamageDict = { ["Poison"] = psycho.OverheatDamage } };
                _damageable.TryChangeDamage(uid, damage, ignoreResistances: true);
            }
        }
    }

    /// <summary>
    /// When every assigned target is dead, a coin flip either ends the psychosis or hands out
    /// up to three new targets.
    /// </summary>
    private void TickPsychoTargets(EntityUid uid, TimeSpan now)
    {
        if (!_psychoObjectives.ContainsKey(uid))
            return;

        if (now < _nextTargetCheck.GetValueOrDefault(uid))
            return;

        _nextTargetCheck[uid] = now + TimeSpan.FromSeconds(TargetCheckInterval);

        ProcessClosedTargets(uid);

        if (!AllTargetsClosed(uid))
            return;

        if (_random.Prob(RouletteChance))
        {
            EndPsychosis(uid, rehabilitated: false);
            return;
        }

        if (!_mind.TryGetMind(uid, out var mindId, out var mind))
            return;

        AssignTargets(uid, mindId, mind);
    }

    /// <summary>Counts each closed target once and cools the psycho down by up to 25 Poison.</summary>
    private void ProcessClosedTargets(EntityUid uid)
    {
        if (!_psychoObjectives.TryGetValue(uid, out var objectives) || objectives.Count == 0)
            return;

        if (!_countedTargets.TryGetValue(uid, out var counted))
        {
            counted = new HashSet<EntityUid>();
            _countedTargets[uid] = counted;
        }

        foreach (var objective in objectives)
        {
            if (TerminatingOrDeleted(objective))
                continue;

            if (!_target.GetTarget(objective, out var target) || !IsTargetClosed(target.Value))
                continue;

            if (!counted.Add(target.Value))
                continue;

            HealPoison(uid, TargetClosurePoisonHeal);

            _popup.PopupEntity(
                Loc.GetString("cyberware-cyberpsycho-target-closed"),
                uid,
                uid,
                PopupType.Medium);
        }
    }

    private bool IsTargetClosed(EntityUid target)
    {
        return !Exists(target) || TerminatingOrDeleted(target) || _mobState.IsDead(target);
    }

    private void HealPoison(EntityUid uid, float amount)
    {
        if (!TryComp<DamageableComponent>(uid, out var damageable))
            return;

        var allDamage = _damageable.GetAllDamage((uid, damageable));

        if (!allDamage.DamageDict.TryGetValue("Poison", out var poison) || poison <= FixedPoint2.Zero)
            return;

        var heal = FixedPoint2.Min(FixedPoint2.New(amount), poison);
        var damage = new DamageSpecifier { DamageDict = { ["Poison"] = -heal } };
        _damageable.TryChangeDamage(uid, damage, ignoreResistances: true, ignoreGlobalModifiers: true);
    }

    private bool AllTargetsClosed(EntityUid uid)
    {
        if (!_psychoObjectives.TryGetValue(uid, out var objectives) || objectives.Count == 0)
            return false;

        foreach (var objective in objectives)
        {
            if (TerminatingOrDeleted(objective))
                continue;

            // A target without an objective target cannot be checked, so it counts as done.
            if (!_target.GetTarget(objective, out var target))
                continue;

            if (!IsTargetClosed(target.Value))
                return false;
        }

        return true;
    }

    private void StartAntag(EntityUid uid)
    {
        if (!_mind.TryGetMind(uid, out var mindId, out var mind))
            return;

        if (_psychoRoles.Add(uid))
            _roles.MindAddRole(mindId, CyberpsychoRole, mind: mind, silent: true);

        AssignTargets(uid, mindId, mind);
    }

    /// <summary>
    /// Picks up to three nearest living humanoids, except the psycho, and creates one kill
    /// objective for each of them.
    /// </summary>
    private void AssignTargets(EntityUid uid, EntityUid mindId, MindComponent mind)
    {
        ClearTargets(uid, mindId, mind);

        if (!TryComp(uid, out TransformComponent? xform))
            return;

        var origin = _transform.GetWorldPosition(xform);
        var candidates = new List<(float Distance, EntityUid Uid)>();

        var query = EntityQueryEnumerator<MobStateComponent, TransformComponent>();
        while (query.MoveNext(out var other, out _, out var otherXform))
        {
            if (other == uid || _mobState.IsDead(other) || otherXform.MapID != xform.MapID)
                continue;

            if (!HasComp<HumanoidProfileComponent>(other))
                continue;

            var distance = (_transform.GetWorldPosition(otherXform) - origin).LengthSquared();
            candidates.Add((distance, other));
        }

        candidates.Sort((a, b) => a.Distance.CompareTo(b.Distance));

        var objectives = new List<EntityUid>();

        foreach (var (_, targetUid) in candidates)
        {
            if (objectives.Count >= MaxPsychoTargets)
                break;

            if (_objectives.TryCreateObjective(mindId, mind, CyberpsychoObjective) is not { } objective)
                continue;

            _target.SetTarget(objective, targetUid);
            _mind.AddObjective(mindId, mind, objective);
            objectives.Add(objective);
        }

        _psychoObjectives[uid] = objectives;
        _nextTargetCheck[uid] = _timing.CurTime + TimeSpan.FromSeconds(TargetCheckInterval);
    }

    /// <summary>Removes the assigned objectives from the mind and the world.</summary>
    private void ClearTargets(EntityUid uid, EntityUid mindId, MindComponent mind)
    {
        if (!_psychoObjectives.Remove(uid, out var objectives))
            return;

        foreach (var objective in objectives)
        {
            if (TerminatingOrDeleted(objective))
                continue;

            var index = mind.Objectives.IndexOf(objective);
            if (index >= 0)
                _mind.TryRemoveObjective(mindId, mind, index);
        }
    }

    /// <summary>
    /// Drops the psychosis. The role and its objectives always go. A full rehabilitation also
    /// lowers the load limit and can burn the hidden marker away.
    /// </summary>
    private void EndPsychosis(EntityUid uid, bool rehabilitated)
    {
        RemComp<ActiveCyberpsychoComponent>(uid);

        _statusEffects.TryRemoveStatusEffect(uid, Adrenaline);

        _thresholds.SetMobStateThreshold(uid, FixedPoint2.New(HealedCritThreshold), MobState.Critical);

        if (rehabilitated)
            _thresholds.VerifyThresholds(uid);

        if (TryComp<CyberwareContainerComponent>(uid, out var container))
        {
            container.TemporaryLoad = 0f;
            container.TemporaryLoadEnd = TimeSpan.Zero;

            if (rehabilitated)
                container.MaxLoadLimit = RehabLoadLimit;

            _cyberware.RefreshLoad((uid, container));
        }

        if (rehabilitated
            && HasComp<CyberpsychosisSusceptibleComponent>(uid)
            && _random.Prob(MarkerRemovalChance))
        {
            RemComp<CyberpsychosisSusceptibleComponent>(uid);
        }

        RemoveAntag(uid);
        ResetBody(uid);
    }

    private void RemoveAntag(EntityUid uid)
    {
        _countedTargets.Remove(uid);

        if (!_mind.TryGetMind(uid, out var mindId, out var mind))
            return;

        ClearTargets(uid, mindId, mind);

        if (_psychoRoles.Remove(uid))
            _roles.MindRemoveRole(new Entity<MindComponent?>(mindId, mind), CyberpsychoRole);

        _nextTargetCheck.Remove(uid);
    }

    #endregion

    #region Helpers

    private void ExpireTemporaryLoads(TimeSpan now)
    {
        var query = EntityQueryEnumerator<CyberwareContainerComponent>();
        while (query.MoveNext(out var uid, out var container))
        {
            if (container.TemporaryLoad <= 0f)
                continue;

            // A missing end time must not leave the temporary load stuck above the limit.
            if (now < container.TemporaryLoadEnd)
                continue;

            container.TemporaryLoad = 0f;
            container.TemporaryLoadEnd = TimeSpan.Zero;
            Dirty(uid, container);
        }
    }

    private void OnExamined(Entity<NeuroOverloadComponent> ent, ref ExaminedEvent args)
    {
        if (ent.Comp.Stage <= 0)
            return;

        if (!HasComp<ActiveCyberpsychoComponent>(ent.Owner)
            && TryComp<CyberwareContainerComponent>(ent.Owner, out var container)
            && (container.CurrentLoad + container.TemporaryLoad <= container.MaxLoadLimit
                || _neuropozyne.HasProtection(ent.Owner)))
            return;

        args.PushMarkup(Loc.GetString("cyberware-overload-examine"));

        if (HasComp<ActiveCyberpsychoComponent>(ent.Owner))
            args.PushMarkup(Loc.GetString("cyberware-cyberpsycho-examine"));
    }

    private void SendChat(EntityUid uid, string message)
    {
        if (!TryComp<ActorComponent>(uid, out var actor))
            return;

        _chat.DispatchServerMessage(actor.PlayerSession, message);
    }

    #endregion
}
