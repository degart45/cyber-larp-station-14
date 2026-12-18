using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Numerics;
using Content.Server.Actions;
using Content.Shared.Cyberware;
using Content.Shared.Cyberware.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Physics;
using Content.Shared.Standing;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stunnable;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;

namespace Content.Server.Cyberware;

/// <summary>
/// Reinforced leg tendons: shortens stuns and knockdowns, and drives the cyber leap action.
/// The leap is a short physical flight, so walls and closed doors still stop the body.
/// </summary>
public sealed partial class CyberLeapSystem : EntitySystem
{
    private static readonly EntProtoId LeapAction = "ActionCyberLeap";
    private static readonly EntProtoId StunId = "StatusEffectStunned";

    [Dependency] private ActionsSystem _actions = default!;
    [Dependency] private SubdermalArmorSystem _armor = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private StandingStateSystem _standing = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private StatusEffectsSystem _status = default!;
    [Dependency] private IGameTiming _timing = default!;

    /// <summary>Action entity granted for an installed implant.</summary>
    private readonly Dictionary<EntityUid, (EntityUid Owner, EntityUid Action)> _granted = new();

    public override void Initialize()
    {
        base.Initialize();

        // A plain (non component) subscription: the cyberware system already owns the
        // component-scoped subscription for this event.
        SubscribeLocalEvent<CyberwareChangedEvent>(OnCyberwareChanged);
        SubscribeLocalEvent<CyberwareContainerComponent, CyberwareLeapActionEvent>(OnAction);

        SubscribeLocalEvent<CyberwareContainerComponent, KnockDownAttemptEvent>(OnKnockdownAttempt);

        // The reinforced tendons apply their passive walk/run speed bonus on this event.
        SubscribeLocalEvent<CyberwareContainerComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);

        // Raised on the status effect entity, so this one has to be a global subscriber.
        SubscribeLocalEvent<StatusEffectAppliedEvent>(OnStatusEffectApplied);
    }

    private void OnCyberwareChanged(CyberwareChangedEvent ev)
    {
        if (!TryComp<CyberwareContainerComponent>(ev.Patient, out var container))
            return;

        SyncActions((ev.Patient, container));
    }

    /// <summary>
    ///     Keeps the granted action in step with the installed implant: one action per implant,
    ///     removed again when the implant leaves the body.
    /// </summary>
    private void SyncActions(Entity<CyberwareContainerComponent> ent)
    {
        var installed = new HashSet<EntityUid>();

        foreach (var net in ent.Comp.Slots.Values)
        {
            var implant = GetEntity(net);
            if (!TerminatingOrDeleted(implant) && HasComp<ReinforcedTendonsComponent>(implant))
                installed.Add(implant);
        }

        foreach (var (implant, data) in _granted.ToArray())
        {
            if (data.Owner != ent.Owner)
                continue;

            if (installed.Contains(implant) && !TerminatingOrDeleted(data.Action))
                continue;

            if (!TerminatingOrDeleted(data.Action))
                _actions.RemoveAction(ent.Owner, data.Action);

            _granted.Remove(implant);
        }

        foreach (var implant in installed)
        {
            if (_granted.TryGetValue(implant, out var existing) && existing.Owner == ent.Owner)
                continue;

            if (!TryComp<ReinforcedTendonsComponent>(implant, out var tendons))
                continue;

            // The action must live on the body, not on the implant: entities inside the
            // cyberware container are not sent to clients, so the button would never show up.
            EntityUid? actionId = null;
            if (!_actions.AddAction(ent.Owner, ref actionId, LeapAction) || actionId == null)
                continue;

            _actions.SetUseDelay(actionId, TimeSpan.FromSeconds(tendons.StandardCooldown));

            _granted[implant] = (ent.Owner, actionId.Value);
        }
    }

    private void OnAction(Entity<CyberwareContainerComponent> ent, ref CyberwareLeapActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        if (HasComp<CyberwareAbilitiesLockedComponent>(ent.Owner))
            return;

        if (HasComp<ActiveCyberLeapComponent>(ent.Owner) || HasComp<StunnedComponent>(ent.Owner))
            return;

        if (!_mobState.IsAlive(ent.Owner) || _standing.IsDown(ent.Owner))
            return;

        if (!TryGetImplant(ent.Comp, out var tendons, out var quality, out var overclocked))
            return;

        if (!TryComp<MovementSpeedModifierComponent>(ent.Owner, out var movement))
            return;

        var xform = Transform(ent.Owner);

        var direction = _transform.GetWorldRotation(xform).ToWorldVec();
        if (direction == Vector2.Zero)
            return;

        var distance = GetLeapDistance(tendons, quality, overclocked);

        // The leap stacks with every other speed source: the sandevistan run, subdermal armor.
        var speed = MathF.Max(0.1f, movement.CurrentSprintSpeed + GetSpeedBonus(tendons, quality, overclocked));

        var uid = ent.Owner;

        // Save the normal fixture collisions so they can be restored at the end of the leap.
        int originalMask = 0;
        int originalLayer = 0;

        if (TryComp<FixturesComponent>(uid, out var fixtures))
        {
            foreach (var fix in fixtures.Fixtures.Values)
            {
                originalMask = fix.CollisionMask;
                originalLayer = fix.CollisionLayer;
                break;
            }
        }

        if (!TryComp<PhysicsComponent>(uid, out var physics))
            return;

        // Fly the body with physics. Walls and closed doors still stop it.
        _physics.SetLinearVelocity(uid, direction * speed, body: physics);

        // Being in the air keeps pressure plates, mines, bear traps and chasms from triggering.
        var originalStatus = physics.BodyStatus;
        _physics.SetBodyStatus(uid, physics, BodyStatus.InAir);

        var leap = EnsureComp<ActiveCyberLeapComponent>(uid);
        leap.StartPosition = _transform.GetWorldPosition(xform);
        leap.LastPosition = leap.StartPosition;
        leap.TargetDistance = distance;
        leap.StuckEpsilon = tendons.StuckEpsilon;
        leap.StartTime = _timing.CurTime;
        leap.EndTime = _timing.CurTime + TimeSpan.FromSeconds(tendons.LeapTimeout);
        leap.OriginalMask = originalMask;
        leap.OriginalLayer = originalLayer;
        leap.OriginalBodyStatus = originalStatus;
        leap.Initialized = true;
        leap.LastPosition = leap.StartPosition;

        // Fly over low clutter (tables, low obstacles) but keep collision with walls and closed
        // doors. TableMask includes Impassable, which walls also use, so only the table and low
        // bits are removed: Impassable and HighImpassable stay in the mask.
        leap.FlightMask = originalMask
            & ~(int) (CollisionGroup.TableLayer | CollisionGroup.LowImpassable);
        leap.MaskApplied = false;

        if (TryComp<FixturesComponent>(uid, out var fixtures2))
        {
            foreach (var (id, fix) in fixtures2.Fixtures)
                _physics.SetCollisionMask(uid, id, fix, leap.FlightMask, fixtures2, physics);
        }

        Dirty(uid, leap);

        _actions.SetUseDelay(args.Action.Owner, TimeSpan.FromSeconds(GetCooldown(tendons, quality, overclocked)));
    }

    /// <summary>Applies the passive walk/run speed bonus of the reinforced tendons.</summary>
    private void OnRefreshSpeed(Entity<CyberwareContainerComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (TryGetImplant(ent.Comp, out var tendons, out var quality, out var overclocked))
            args.ModifySpeed(GetPassiveSpeedMultiplier(tendons, quality, overclocked));

        // Subdermal armor shares this event and this subscription.
        _armor.ModifySpeed(ent, ref args);
    }

    /// <summary>Shortens every knockdown that lands on the owner.</summary>
    private void OnKnockdownAttempt(Entity<CyberwareContainerComponent> ent, ref KnockDownAttemptEvent args)
    {
        if (args.Time is not { } time)
            return;

        if (!TryGetImplant(ent.Comp, out var tendons, out var quality, out var overclocked))
            return;

        args.Time = time * (1.0 - GetStunReduction(tendons, quality, overclocked));
    }

    /// <summary>
    ///     Shortens a stun as soon as the status effect lands. The engine has no duration
    ///     modify event for stuns, so the remaining time is cut here.
    /// </summary>
    private void OnStatusEffectApplied(ref StatusEffectAppliedEvent args)
    {
        var target = args.Target;

        if (!TryComp<CyberwareContainerComponent>(target, out var container))
            return;

        if (!TryGetImplant(container, out var tendons, out var quality, out var overclocked))
            return;

        if (!_status.TryGetMaxTime<StunnedStatusEffectComponent>(target, out var time))
            return;

        if (time.EndEffectTime is not { } end)
            return;

        var remaining = end - _timing.CurTime;
        if (remaining <= TimeSpan.Zero)
            return;

        var reduction = GetStunReduction(tendons, quality, overclocked);
        _status.TryAddTime(target, StunId, -remaining * reduction);
    }

    /// <summary>Finds the first reinforced tendons implant in the container and its install quality.</summary>
    private bool TryGetImplant(
        CyberwareContainerComponent container,
        [NotNullWhen(true)] out ReinforcedTendonsComponent? tendons,
        out CyberwareQuality quality,
        out bool overclocked)
    {
        tendons = null;
        quality = CyberwareQuality.Standard;
        overclocked = false;

        foreach (var net in container.Slots.Values)
        {
            var implant = GetEntity(net);

            if (!TryComp<ReinforcedTendonsComponent>(implant, out tendons))
                continue;

            if (TryComp<CyberImplantComponent>(implant, out var implantComp))
                quality = implantComp.Quality;

            overclocked = IsOverclocked(container, tendons);
            return true;
        }

        return false;
    }

    /// <summary>High neural load counts as cyberpsychosis and unlocks the overclocked stats.</summary>
    private static bool IsOverclocked(CyberwareContainerComponent container, ReinforcedTendonsComponent tendons)
    {
        if (container.MaxNeuralLoad <= 0f)
            return false;

        return container.CurrentLoad >= container.MaxNeuralLoad * tendons.OverclockedLoadRatio;
    }

    private static float GetStunReduction(ReinforcedTendonsComponent tendons, CyberwareQuality quality, bool overclocked)
    {
        if (overclocked)
            return tendons.OverclockedStunReduction;

        return quality switch
        {
            CyberwareQuality.Poor => tendons.PoorStunReduction,
            CyberwareQuality.High => tendons.HighStunReduction,
            _ => tendons.StandardStunReduction,
        };
    }

    private static float GetLeapDistance(ReinforcedTendonsComponent tendons, CyberwareQuality quality, bool overclocked)
    {
        if (overclocked)
            return tendons.OverclockedLeapDistance;

        return quality switch
        {
            CyberwareQuality.Poor => tendons.PoorLeapDistance,
            CyberwareQuality.High => tendons.HighLeapDistance,
            _ => tendons.StandardLeapDistance,
        };
    }

    private static float GetSpeedBonus(ReinforcedTendonsComponent tendons, CyberwareQuality quality, bool overclocked)
    {
        if (overclocked)
            return tendons.OverclockedSpeedBonus;

        return quality switch
        {
            CyberwareQuality.Poor => tendons.PoorSpeedBonus,
            CyberwareQuality.High => tendons.HighSpeedBonus,
            _ => tendons.StandardSpeedBonus,
        };
    }

    private static float GetCooldown(ReinforcedTendonsComponent tendons, CyberwareQuality quality, bool overclocked)
    {
        if (overclocked)
            return tendons.OverclockedCooldown;

        return quality switch
        {
            CyberwareQuality.Poor => tendons.PoorCooldown,
            CyberwareQuality.High => tendons.HighCooldown,
            _ => tendons.StandardCooldown,
        };
    }

    private static float GetPassiveSpeedMultiplier(ReinforcedTendonsComponent tendons, CyberwareQuality quality, bool overclocked)
    {
        if (overclocked)
            return tendons.OverclockedSpeedMultiplier;

        return quality switch
        {
            CyberwareQuality.Poor => tendons.PoorSpeedMultiplier,
            CyberwareQuality.High => tendons.HighSpeedMultiplier,
            _ => tendons.StandardSpeedMultiplier,
        };
    }
}
