using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Server.Actions;
using Content.Shared.Cyberware;
using Content.Shared.Cyberware.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Stunnable;
using Robust.Shared.Audio.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.Cyberware;

/// <summary>
/// Acoustic klaxon implant. Grants its action while the implant sits in a slot and runs the
/// honk: sound, a short expanding wave and a knockdown for everyone within range.
/// </summary>
public sealed partial class CyberwareHornSystem : EntitySystem
{
    private static readonly EntProtoId HornAction = "ActionCyberwareHorn";

    [Dependency] private ActionsSystem _actions = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private MobStateSystem _mobState = default!;

    /// <summary>Action entity granted for an installed implant.</summary>
    private readonly Dictionary<EntityUid, (EntityUid Owner, EntityUid Action)> _granted = new();

    public override void Initialize()
    {
        base.Initialize();

        // A plain (non component) subscription: the cyberware system already owns the
        // component-scoped subscription for this event.
        SubscribeLocalEvent<CyberwareChangedEvent>(OnCyberwareChanged);
        SubscribeLocalEvent<CyberwareContainerComponent, CyberwareHornActionEvent>(OnHornAction);
        SubscribeLocalEvent<CyberwareContainerComponent, EntityTerminatingEvent>(OnTerminating);
    }

    private void OnCyberwareChanged(CyberwareChangedEvent ev)
    {
        if (!TryComp<CyberwareContainerComponent>(ev.Patient, out var container))
            return;

        SyncActions((ev.Patient, container));
    }

    private void OnTerminating(Entity<CyberwareContainerComponent> ent, ref EntityTerminatingEvent args)
    {
        // The action entities belong to the body and go away with it. Just drop the bookkeeping.
        foreach (var (implant, data) in _granted.ToArray())
        {
            if (data.Owner == ent.Owner)
                _granted.Remove(implant);
        }
    }

    /// <summary>
    ///     Keeps the granted actions in step with the installed implants: one action per klaxon,
    ///     removed again when the implant leaves the body.
    /// </summary>
    private void SyncActions(Entity<CyberwareContainerComponent> ent)
    {
        var installed = new HashSet<EntityUid>();

        foreach (var net in ent.Comp.Slots.Values)
        {
            var implant = GetEntity(net);
            if (!TerminatingOrDeleted(implant) && HasComp<CyberImplantHornComponent>(implant))
                installed.Add(implant);
        }

        // Drop actions of implants that are gone.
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

        // Grant an action for each new klaxon.
        foreach (var implant in installed)
        {
            if (_granted.TryGetValue(implant, out var existing) && existing.Owner == ent.Owner)
                continue;

            if (!TryComp<CyberImplantHornComponent>(implant, out var horn))
                continue;

            var quality = TryComp<CyberImplantComponent>(implant, out var implantComp)
                ? implantComp.Quality
                : CyberwareQuality.Standard;

            // The action must live on the body, not on the implant: entities inside the
            // cyberware container are not sent to clients, so the button would never show up.
            EntityUid? actionId = null;
            if (!_actions.AddAction(ent.Owner, ref actionId, HornAction) || actionId == null)
                continue;

            _actions.SetUseDelay(actionId, TimeSpan.FromSeconds(horn.BaseCooldown * quality.CooldownMultiplier()));

            _granted[implant] = (ent.Owner, actionId.Value);
        }
    }

    private void OnHornAction(Entity<CyberwareContainerComponent> ent, ref CyberwareHornActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        if (HasComp<CyberwareAbilitiesLockedComponent>(ent.Owner))
            return;

        if (!TryGetHorn(ent.Comp, out var horn, out var quality))
            return;

        var owner = ent.Owner;
        var xform = Transform(owner);

        _audio.PlayPvs(horn.Sound, owner);
        Spawn(horn.Effect.Id, xform.Coordinates);

        var targets = new HashSet<Entity<MobStateComponent>>();
        _lookup.GetEntitiesInRange(xform.Coordinates, horn.Range, targets);

        foreach (var target in targets)
        {
            if (!_mobState.IsAlive(target.Owner))
                continue;

            // An active cyberpsychosis takes only its own capped overheat tick.
            if (HasComp<ActiveCyberpsychoComponent>(target.Owner))
                continue;

            // Knockdown only. Entities that cannot crawl would be paralysed instead, so skip them.
            if (!HasComp<CrawlerComponent>(target.Owner))
                continue;

            if (!TryGetFallTime(horn, quality, target.Owner == owner, out var seconds))
                continue;

            // The owner falls without dropping what they hold; everyone else drops as usual.
            _stun.TryKnockdown(target.Owner, TimeSpan.FromSeconds(seconds), drop: target.Owner != owner);
        }
    }

    /// <summary>Finds the first klaxon implant in the container and its install quality.</summary>
    private bool TryGetHorn(
        CyberwareContainerComponent container,
        [NotNullWhen(true)] out CyberImplantHornComponent? horn,
        out CyberwareQuality quality)
    {
        foreach (var net in container.Slots.Values)
        {
            var implant = GetEntity(net);

            if (!TryComp<CyberImplantHornComponent>(implant, out horn))
                continue;

            if (TryComp<CyberImplantComponent>(implant, out var implantComp))
                quality = implantComp.Quality;
            else
                quality = CyberwareQuality.Standard;

            return true;
        }

        horn = null;
        quality = CyberwareQuality.Standard;
        return false;
    }

    /// <summary>
    ///     Fall time by quality. Returns false when the entity should stay on its feet.
    /// </summary>
    private static bool TryGetFallTime(
        CyberImplantHornComponent horn,
        CyberwareQuality quality,
        bool isOwner,
        out float seconds)
    {
        switch (quality)
        {
            case CyberwareQuality.Poor:
                seconds = isOwner ? horn.PoorSelfKnockdown : horn.PoorOtherKnockdown;
                return true;

            case CyberwareQuality.High:
                // High quality shakes off the recoil, everyone else still falls.
                seconds = horn.HighOtherKnockdown;
                return !isOwner;

            default:
                seconds = horn.StandardKnockdown;
                return true;
        }
    }
}
