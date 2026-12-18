using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Server.Actions;
using Content.Shared.Cyberware;
using Content.Shared.Cyberware.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Weapons.Melee.Events;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.Cyberware;

/// <summary>
/// Kerenzikov: a short burst of speed, faster melee swings and pale blue afterimages.
/// </summary>
public sealed partial class KerenzikovSystem : EntitySystem
{
    private static readonly EntProtoId KerenzikovAction = "ActionCyberKerenzikov";

    [Dependency] private ActionsSystem _actions = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MovementSpeedModifierSystem _movement = default!;
    [Dependency] private SharedGunSystem _gun = default!;
    [Dependency] private IGameTiming _timing = default!;

    private readonly Dictionary<EntityUid, (EntityUid Owner, EntityUid Action)> _granted = new();

    public override void Initialize()
    {
        base.Initialize();

        // A plain (non component) subscription: the cyberware system already owns the
        // component-scoped subscription for this event.
        SubscribeLocalEvent<CyberwareChangedEvent>(OnCyberwareChanged);
        SubscribeLocalEvent<CyberwareContainerComponent, CyberwareKerenzikovActionEvent>(OnActivate);

        SubscribeLocalEvent<ActiveKerenzikovComponent, RefreshMovementSpeedModifiersEvent>(OnSpeed);
        SubscribeLocalEvent<ActiveKerenzikovComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<ActiveKerenzikovComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<GetMeleeAttackRateEvent>(OnMeleeAttackRate);

        // The gun refresh event only knows the gun, so the holder is read from its transform.
        SubscribeLocalEvent<GunComponent, GunRefreshModifiersEvent>(OnGunRefreshModifiers);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;

        var query = EntityQueryEnumerator<ActiveKerenzikovComponent>();
        while (query.MoveNext(out var uid, out var active))
        {
            if (TerminatingOrDeleted(uid))
                continue;

            if (now >= active.EndTime || !_mobState.IsAlive(uid))
            {
                RemComp<ActiveKerenzikovComponent>(uid);
                _movement.RefreshMovementSpeedModifiers(uid);
            }
        }
    }

    private void OnCyberwareChanged(CyberwareChangedEvent ev)
    {
        if (!TryComp<CyberwareContainerComponent>(ev.Patient, out var container))
            return;

        var installed = new HashSet<EntityUid>();

        foreach (var net in container.Slots.Values)
        {
            var implant = GetEntity(net);

            if (!TerminatingOrDeleted(implant) && HasComp<CyberImplantKerenzikovComponent>(implant))
                installed.Add(implant);
        }

        foreach (var (implant, data) in _granted.ToArray())
        {
            if (data.Owner != ev.Patient)
                continue;

            if (installed.Contains(implant) && !TerminatingOrDeleted(data.Action))
                continue;

            if (!TerminatingOrDeleted(data.Action))
                _actions.RemoveAction(ev.Patient, data.Action);

            _granted.Remove(implant);
        }

        foreach (var implant in installed)
        {
            if (_granted.ContainsKey(implant))
                continue;

            EntityUid? actionId = null;
            if (!_actions.AddAction(ev.Patient, ref actionId, KerenzikovAction) || actionId == null)
                continue;

            if (TryComp<CyberImplantKerenzikovComponent>(implant, out var chip))
                _actions.SetUseDelay(actionId, TimeSpan.FromSeconds(chip.Cooldown));

            _granted[implant] = (ev.Patient, actionId.Value);
        }
    }

    private void OnActivate(Entity<CyberwareContainerComponent> ent, ref CyberwareKerenzikovActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        if (HasComp<CyberwareAbilitiesLockedComponent>(ent.Owner))
            return;

        if (HasComp<ActiveKerenzikovComponent>(ent.Owner) || !_mobState.IsAlive(ent.Owner))
            return;

        if (!TryGetImplant(ent.Comp, out var chip, out var quality, out var overclocked))
            return;

        var active = EnsureComp<ActiveKerenzikovComponent>(ent.Owner);
        active.SpeedMultiplier = quality == CyberwareQuality.High && !overclocked
            ? chip.HighSpeedMultiplier
            : chip.SpeedMultiplier;
        active.MeleeMultiplier = chip.MeleeMultiplier;
        active.GhostInterval = chip.GhostInterval;
        active.EndTime = _timing.CurTime + TimeSpan.FromSeconds(chip.Duration);
        active.NextGhost = TimeSpan.Zero;

        containerAddLoad(ent);

        _movement.RefreshMovementSpeedModifiers(ent.Owner);
        RefreshHeldGun(ent.Owner);
        _actions.SetUseDelay(args.Action.Owner, TimeSpan.FromSeconds(GetCooldown(chip, quality, overclocked)));
    }

    /// <summary>
    /// The gun fires faster while its holder runs a kerenzikov boost. The event has no user field,
    /// so the holder comes from the gun's parent entity.
    /// </summary>
    private void OnGunRefreshModifiers(Entity<GunComponent> ent, ref GunRefreshModifiersEvent args)
    {
        var holder = Transform(ent.Owner).ParentUid;

        if (!holder.IsValid() || !TryComp<ActiveKerenzikovComponent>(holder, out var active))
            return;

        args.FireRate *= active.GunFireRateMultiplier;
    }

    /// <summary>Re-runs the gun modifiers so a held gun picks up or drops the boost at once.</summary>
    private void RefreshHeldGun(EntityUid uid)
    {
        if (_gun.TryGetGun(uid, out var gun))
            _gun.RefreshModifiers(gun.Owner);
    }

    private void containerAddLoad(Entity<CyberwareContainerComponent> ent)
    {
        ent.Comp.TemporaryLoad += 15f;
        ent.Comp.TemporaryLoadEnd = _timing.CurTime + TimeSpan.FromSeconds(12);
        Dirty(ent.Owner, ent.Comp);
    }

    private void OnStartup(Entity<ActiveKerenzikovComponent> ent, ref ComponentStartup args)
    {
        _movement.RefreshMovementSpeedModifiers(ent.Owner);
        RefreshHeldGun(ent.Owner);
    }

    private void OnShutdown(Entity<ActiveKerenzikovComponent> ent, ref ComponentShutdown args)
    {
        if (TerminatingOrDeleted(ent.Owner))
            return;

        _movement.RefreshMovementSpeedModifiers(ent.Owner);
        RefreshHeldGun(ent.Owner);
    }

    private void OnSpeed(Entity<ActiveKerenzikovComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (ent.Comp.LifeStage != ComponentLifeStage.Running)
            return;

        args.ModifySpeed(ent.Comp.SpeedMultiplier);
    }

    private void OnMeleeAttackRate(ref GetMeleeAttackRateEvent args)
    {
        if (TryComp<ActiveKerenzikovComponent>(args.User, out var active))
            args.Multipliers *= active.MeleeMultiplier;
    }

    private bool TryGetImplant(
        CyberwareContainerComponent container,
        [NotNullWhen(true)] out CyberImplantKerenzikovComponent? chip,
        out CyberwareQuality quality,
        out bool overclocked)
    {
        chip = null;
        quality = CyberwareQuality.Standard;
        overclocked = false;

        foreach (var net in container.Slots.Values)
        {
            var implant = GetEntity(net);

            if (!TryComp<CyberImplantKerenzikovComponent>(implant, out chip))
                continue;

            if (TryComp<CyberImplantComponent>(implant, out var implantComp))
                quality = implantComp.Quality;

            overclocked = IsOverclocked(container, chip);
            return true;
        }

        return false;
    }

    private static bool IsOverclocked(CyberwareContainerComponent container, CyberImplantKerenzikovComponent chip)
    {
        if (container.MaxNeuralLoad <= 0f)
            return false;

        return container.CurrentLoad >= container.MaxNeuralLoad * chip.OverclockedLoadRatio;
    }

    private static float GetCooldown(CyberImplantKerenzikovComponent chip, CyberwareQuality quality, bool overclocked)
    {
        if (overclocked)
            return chip.OverclockedCooldown;

        return quality == CyberwareQuality.High ? chip.HighCooldown : chip.Cooldown;
    }
}
