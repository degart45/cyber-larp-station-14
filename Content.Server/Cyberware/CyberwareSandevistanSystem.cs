using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Numerics;
using Content.Server.Actions;
using Content.Shared.Cyberware;
using Content.Shared.Cyberware.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Audio.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.Cyberware;

/// <summary>
/// Sandevistan combat implant: grants its action while the chip sits in the operating system slot,
/// runs the local time dilation field and gives the owner faster legs and hands.
/// </summary>
public sealed partial class CyberwareSandevistanSystem : EntitySystem
{
    private static readonly EntProtoId SandevistanAction = "ActionCyberwareSandevistan";

    [Dependency] private ActionsSystem _actions = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MovementSpeedModifierSystem _movement = default!;
    [Dependency] private DamageableSystem _damage = default!;
    [Dependency] private NeuropozyneSystem _neuropozyne = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private IGameTiming _timing = default!;

    /// <summary>Action entity granted for an installed implant.</summary>
    private readonly Dictionary<EntityUid, (EntityUid Owner, EntityUid Action)> _granted = new();

    public override void Initialize()
    {
        base.Initialize();

        // A plain (non component) subscription: the cyberware system already owns the
        // component-scoped subscription for this event.
        SubscribeLocalEvent<CyberwareChangedEvent>(OnCyberwareChanged);
        SubscribeLocalEvent<CyberwareContainerComponent, CyberwareSandevistanActionEvent>(OnAction);

        SubscribeLocalEvent<ActiveSandevistanComponent, RefreshMovementSpeedModifiersEvent>(OnActiveSpeed);
        SubscribeLocalEvent<ActiveSandevistanComponent, ComponentShutdown>(OnActiveShutdown);
        SubscribeLocalEvent<SandevistanSlowedComponent, RefreshMovementSpeedModifiersEvent>(OnSlowedSpeed);

        SubscribeLocalEvent<GetMeleeAttackRateEvent>(OnMeleeAttackRate);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var expired = new List<Entity<ActiveSandevistanComponent>>();

        var activeQuery = EntityQueryEnumerator<ActiveSandevistanComponent>();
        while (activeQuery.MoveNext(out var uid, out var active))
        {
            if (active.EndTime != TimeSpan.Zero && active.EndTime <= now)
                expired.Add((uid, active));
        }

        foreach (var owner in expired)
        {
            if (!TerminatingOrDeleted(owner.Owner))
                Deactivate(owner);
        }

        ApplyFields();
    }

    private void OnCyberwareChanged(CyberwareChangedEvent ev)
    {
        if (!TryComp<CyberwareContainerComponent>(ev.Patient, out var container))
            return;

        SyncActions((ev.Patient, container));

        // A removed implant must not leave a running field behind.
        if (TryComp<ActiveSandevistanComponent>(ev.Patient, out var active)
            && !TryGetImplant(container, out _, out _, out _))
        {
            Deactivate((ev.Patient, active), playSound: false);
        }
    }

    /// <summary>
    ///     Keeps the granted actions in step with the installed implants: one action per chip,
    ///     removed again when the implant leaves the body.
    /// </summary>
    private void SyncActions(Entity<CyberwareContainerComponent> ent)
    {
        var installed = new HashSet<EntityUid>();

        foreach (var net in ent.Comp.Slots.Values)
        {
            var implant = GetEntity(net);
            if (!TerminatingOrDeleted(implant) && HasComp<CyberImplantSandevistanComponent>(implant))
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

            if (!TryComp<CyberImplantSandevistanComponent>(implant, out var chip))
                continue;

            // The action must live on the body, not on the implant: entities inside the
            // cyberware container are not sent to clients, so the button would never show up.
            EntityUid? actionId = null;
            if (!_actions.AddAction(ent.Owner, ref actionId, SandevistanAction) || actionId == null)
                continue;

            _actions.SetUseDelay(actionId, TimeSpan.FromSeconds(chip.Cooldown));

            _granted[implant] = (ent.Owner, actionId.Value);
        }
    }

    private void OnAction(Entity<CyberwareContainerComponent> ent, ref CyberwareSandevistanActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        if (HasComp<ActiveSandevistanComponent>(ent.Owner))
            return;

        if (!TryGetImplant(ent.Comp, out _, out var chip, out var quality))
            return;

        var overclocked = IsOverclocked(ent.Comp, chip);
        var duration = GetDuration(chip, quality, overclocked);
        var cooldown = GetCooldown(chip, quality, overclocked);

        // The new run wins over any field that slowed this body before the action fired.
        RemComp<SandevistanSlowedComponent>(ent.Owner);

        // Every run adds a temporary neural load peak on top of the base load.
        ent.Comp.TemporaryLoad += 15f;
        ent.Comp.TemporaryLoadEnd = _timing.CurTime + TimeSpan.FromSeconds(12);
        Dirty(ent.Owner, ent.Comp);

        var active = EnsureComp<ActiveSandevistanComponent>(ent.Owner);
        active.Overclocked = overclocked;
        active.Quality = quality;
        active.Radius = chip.Radius;
        active.SpeedMultiplier = chip.OwnerSpeedMultiplier;
        // Base attack rate comes from the implant variant (R&D is weakest, Syndicate
        // is strongest); install quality then scales it up or down. The boost only
        // applies while the sandevistan is active.
        active.AttackRateMultiplier = chip.OwnerAttackRateMultiplier * GetAttackQualityMultiplier(quality);
        active.TargetSpeedMultiplier = 1f / MathF.Max(1f, chip.DomeSlowMultiplier);
        active.TargetAttackRateMultiplier = 1f / MathF.Max(1f, chip.DomeAttackSlowMultiplier);
        active.ProjectileSpeedMultiplier = 1f / MathF.Max(1f, chip.BulletSlowMultiplier);
        active.EndDamage = BuildEndDamage(chip, quality);
        active.TrailPalette = chip.TrailPalette;
        active.OverclockedTrailPalette = chip.OverclockedTrailPalette;
        active.EndTime = _timing.CurTime + TimeSpan.FromSeconds(duration);
        Dirty(ent.Owner, active);

        _actions.SetUseDelay(args.Action.Owner, TimeSpan.FromSeconds(cooldown));
        _movement.RefreshMovementSpeedModifiers(ent.Owner);
        _audio.PlayPvs(chip.OnSound, ent.Owner);
    }

    /// <summary>Ends a run: drops the state, restores the owner and applies the poor install backlash.</summary>
    private void Deactivate(Entity<ActiveSandevistanComponent> ent, bool playSound = true)
    {
        var endDamage = ent.Comp.EndDamage;
        var protectedByDrug = _neuropozyne.HasProtection(ent.Owner);

        RemComp<ActiveSandevistanComponent>(ent.Owner);

        // Guarantee the boost is gone even if the shutdown refresh was skipped.
        _movement.RefreshMovementSpeedModifiers(ent.Owner);

        if (playSound
            && TryComp<CyberwareContainerComponent>(ent.Owner, out var container)
            && TryGetImplant(container, out _, out var chip, out _))
        {
            _audio.PlayPvs(chip.OffSound, ent.Owner);
        }

        // Neuropozyne suppresses the implant rejection, so it also blocks the shutdown damage.
        // An active cyberpsychosis takes only its own capped overheat tick.
        if (protectedByDrug || endDamage == null || HasComp<ActiveCyberpsychoComponent>(ent.Owner))
            return;

        _damage.TryChangeDamage(ent.Owner, endDamage, ignoreResistances: true);
    }

    /// <summary>Combines the poor install backlash and the faction side effect of the chip.</summary>
    private static DamageSpecifier? BuildEndDamage(CyberImplantSandevistanComponent chip, CyberwareQuality quality)
    {
        var damage = new DamageSpecifier();
        var any = false;

        if (quality == CyberwareQuality.Poor && chip.PoorBacklashDamage > 0f)
        {
            damage.DamageDict["Poison"] = chip.PoorBacklashDamage;
            any = true;
        }

        if (chip.DamageOnEnd != null)
        {
            foreach (var (type, amount) in chip.DamageOnEnd.DamageDict)
            {
                damage.DamageDict[type] = damage.DamageDict.GetValueOrDefault(type) + amount;
                any = true;
            }
        }

        if (!any)
            return null;

        // A poor install only wounds the body: cellular and poison become physical damage.
        return quality == CyberwareQuality.Poor ? CyberwareDamage.PhysicalOnly(damage) : damage;
    }

    /// <summary>
    ///     Slows every living thing inside an active field, and releases everything that left one.
    /// </summary>
    private void ApplyFields()
    {
        var fields = new List<(EntityCoordinates Coords, Vector2 Position, float Radius, ActiveSandevistanComponent Active, EntityUid Owner)>();

        var fieldQuery = EntityQueryEnumerator<ActiveSandevistanComponent, TransformComponent>();
        while (fieldQuery.MoveNext(out var uid, out var active, out var fieldXform))
        {
            fields.Add((fieldXform.Coordinates, _transform.GetWorldPosition(fieldXform), active.Radius, active, uid));
        }

        var targets = new HashSet<Entity<MobStateComponent>>();

        foreach (var zone in fields)
        {
            targets.Clear();
            _lookup.GetEntitiesInRange(zone.Coords, zone.Radius, targets);

            foreach (var target in targets)
            {
                if (target.Owner == zone.Owner)
                    continue;

                // Two sandevistan users fight on even ground: another active field is not slowed.
                if (HasComp<ActiveSandevistanComponent>(target.Owner))
                    continue;

                if (_mobState.IsDead(target.Owner))
                    continue;

                if (!HasComp<MovementSpeedModifierComponent>(target.Owner))
                    continue;

                if (HasComp<SandevistanSlowedComponent>(target.Owner))
                    continue;

                var slowed = AddComp<SandevistanSlowedComponent>(target.Owner);
                slowed.SpeedMultiplier = zone.Active.TargetSpeedMultiplier;
                slowed.AttackRateMultiplier = zone.Active.TargetAttackRateMultiplier;
                _movement.RefreshMovementSpeedModifiers(target.Owner);
            }
        }

        var release = new List<EntityUid>();

        var slowedQuery = EntityQueryEnumerator<SandevistanSlowedComponent, TransformComponent>();
        while (slowedQuery.MoveNext(out var uid, out _, out var xform))
        {
            var position = _transform.GetWorldPosition(xform);
            var inside = false;

            foreach (var zone in fields)
            {
                if ((position - zone.Position).LengthSquared() <= zone.Radius * zone.Radius)
                {
                    inside = true;
                    break;
                }
            }

            // An active run always wins: a body under its own sandevistan is never slowed.
            if (!inside || HasComp<ActiveSandevistanComponent>(uid))
                release.Add(uid);
        }

        foreach (var uid in release)
        {
            if (TerminatingOrDeleted(uid))
                continue;

            RemComp<SandevistanSlowedComponent>(uid);
            _movement.RefreshMovementSpeedModifiers(uid);
        }
    }

    private void OnActiveSpeed(Entity<ActiveSandevistanComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        // A component that is shutting down must not re-apply its bonus: the refresh raised from
        // ComponentShutdown would otherwise bake the boost into the movement speed forever.
        if (ent.Comp.LifeStage != ComponentLifeStage.Running)
            return;

        args.ModifySpeed(ent.Comp.SpeedMultiplier);
    }

    private void OnSlowedSpeed(Entity<SandevistanSlowedComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        args.ModifySpeed(ent.Comp.SpeedMultiplier);
    }

    private void OnActiveShutdown(Entity<ActiveSandevistanComponent> ent, ref ComponentShutdown args)
    {
        if (!TerminatingOrDeleted(ent.Owner))
            _movement.RefreshMovementSpeedModifiers(ent.Owner);
    }

    private void OnMeleeAttackRate(ref GetMeleeAttackRateEvent args)
    {
        if (TryComp<ActiveSandevistanComponent>(args.User, out var active))
        {
            args.Multipliers *= active.AttackRateMultiplier;
            return;
        }

        if (TryComp<SandevistanSlowedComponent>(args.User, out var slowed))
            args.Multipliers *= slowed.AttackRateMultiplier;
    }

    /// <summary>Finds the first sandevistan chip in the container and its install quality.</summary>
    private bool TryGetImplant(
        CyberwareContainerComponent container,
        out EntityUid implant,
        [NotNullWhen(true)] out CyberImplantSandevistanComponent? chip,
        out CyberwareQuality quality)
    {
        implant = default;
        chip = null;
        quality = CyberwareQuality.Standard;

        foreach (var net in container.Slots.Values)
        {
            var implantUid = GetEntity(net);

            if (!TryComp<CyberImplantSandevistanComponent>(implantUid, out chip))
                continue;

            implant = implantUid;

            if (TryComp<CyberImplantComponent>(implantUid, out var implantComp))
                quality = implantComp.Quality;

            return true;
        }

        return false;
    }

    /// <summary>High neural load counts as cyberpsychosis and unlocks the overclocked timings.</summary>
    private static bool IsOverclocked(CyberwareContainerComponent container, CyberImplantSandevistanComponent chip)
    {
        if (container.MaxNeuralLoad <= 0f)
            return false;

        return container.CurrentLoad >= container.MaxNeuralLoad * chip.OverclockedLoadRatio;
    }

    private static float GetDuration(CyberImplantSandevistanComponent chip, CyberwareQuality quality, bool overclocked)
    {
        if (overclocked)
            return chip.Duration * chip.OverclockedDurationMultiplier;

        return chip.Duration * quality switch
        {
            CyberwareQuality.Poor => chip.PoorDurationMultiplier,
            CyberwareQuality.High => chip.HighDurationMultiplier,
            _ => 1f,
        };
    }

    /// <summary>
    ///     High quality sharpens the swing, a poor install dulls it.
    /// </summary>
    private static float GetAttackQualityMultiplier(CyberwareQuality quality)
    {
        return quality switch
        {
            CyberwareQuality.High => 1.3f,
            CyberwareQuality.Poor => 0.75f,
            _ => 1f,
        };
    }

    private static float GetCooldown(CyberImplantSandevistanComponent chip, CyberwareQuality quality, bool overclocked)
    {
        if (overclocked)
            return chip.Cooldown * chip.OverclockedCooldownMultiplier;

        return chip.Cooldown * quality switch
        {
            CyberwareQuality.Poor => chip.PoorCooldownMultiplier,
            CyberwareQuality.High => chip.HighCooldownMultiplier,
            _ => 1f,
        };
    }
}
