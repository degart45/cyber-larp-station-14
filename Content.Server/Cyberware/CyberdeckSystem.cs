using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Numerics;
using Content.Server.Actions;
using Content.Server.Doors.Systems;
using Content.Shared.Cyberware;
using Content.Shared.Cyberware.Components;
using Content.Shared.Eye;
using Content.Shared.Doors.Components;
using Content.Shared.Popups;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.Cyberware;

/// <summary>
/// Cyberdeck of a netrunner: grants three quickhack actions, tracks the wearer's viral AI
/// sight and applies hack resistance, overload, remote hack and trace.
/// </summary>
public sealed partial class CyberdeckSystem : EntitySystem
{
    private static readonly EntProtoId OverloadAction = "ActionCyberdeckOverload";
    private static readonly EntProtoId RemoteHackAction = "ActionCyberdeckRemoteHack";

    [Dependency] private ActionsSystem _actions = default!;
    [Dependency] private BlackwallAiSystem _blackwall = default!;
    [Dependency] private CyberwareSystem _cyberware = default!;
    [Dependency] private DoorSystem _door = default!;
    [Dependency] private NeuroOverloadSystem _overload = default!;
    [Dependency] private NeuropozyneSystem _neuropozyne = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedEyeSystem _eye = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private IGameTiming _timing = default!;

    /// <summary>Action entities granted for an installed cyberdeck, keyed by implant and action.</summary>
    private readonly Dictionary<(EntityUid Implant, EntProtoId Proto), (EntityUid Owner, EntityUid Action)> _granted = new();

    public override void Initialize()
    {
        base.Initialize();

        // A plain (non component) subscription: the cyberware system already owns the
        // component-scoped subscription for this event.
        SubscribeLocalEvent<CyberwareChangedEvent>(OnCyberwareChanged);
        SubscribeLocalEvent<CyberwareContainerComponent, CyberdeckOverloadActionEvent>(OnOverload);
        SubscribeLocalEvent<CyberwareContainerComponent, CyberdeckRemoteHackActionEvent>(OnRemoteHack);
        SubscribeLocalEvent<CyberdeckUserComponent, GetVisMaskEvent>(OnCyberdeckUserGetVis);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;

        var lockedQuery = EntityQueryEnumerator<CyberwareAbilitiesLockedComponent>();
        while (lockedQuery.MoveNext(out var uid, out var locked))
        {
            if (now >= locked.EndTime)
                RemComp<CyberwareAbilitiesLockedComponent>(uid);
        }

        var exposureQuery = EntityQueryEnumerator<ViralAiExposureComponent>();
        while (exposureQuery.MoveNext(out var uid, out var exposure))
        {
            if (now >= exposure.EndTime)
                RemComp<ViralAiExposureComponent>(uid);
        }
    }

    /// <summary>
    /// Multiplier for hacking and takeover resistance against the viral AI. A future AI system
    /// calls this for a target body.
    /// </summary>
    public float GetHackResistanceMultiplier(EntityUid wearer)
    {
        return TryComp<CyberdeckUserComponent>(wearer, out var user)
            ? user.HackResistanceMultiplier
            : 1f;
    }

    private void OnCyberdeckUserGetVis(Entity<CyberdeckUserComponent> ent, ref GetVisMaskEvent args)
    {
        args.VisibilityMask |= (int) VisibilityFlags.Ghost;
    }

    private void OnCyberwareChanged(CyberwareChangedEvent ev)
    {
        if (TerminatingOrDeleted(ev.Patient))
            return;

        if (!TryComp<CyberwareContainerComponent>(ev.Patient, out var container))
            return;

        SyncActions((ev.Patient, container));
        SyncUser((ev.Patient, container));
    }

    private void SyncUser(Entity<CyberwareContainerComponent> ent)
    {
        if (!TryGetImplant(ent.Comp, out var deck, out _))
        {
            RemComp<CyberdeckUserComponent>(ent.Owner);
            _eye.RefreshVisibilityMask(ent.Owner);
            return;
        }

        var user = EnsureComp<CyberdeckUserComponent>(ent.Owner);
        user.SightRange = deck.SightRange;
        user.HackResistanceMultiplier = deck.HackResistanceMultiplier;
        Dirty(ent.Owner, user);
        _eye.RefreshVisibilityMask(ent.Owner);
    }

    private void SyncActions(Entity<CyberwareContainerComponent> ent)
    {
        var installed = new HashSet<EntityUid>();

        foreach (var net in ent.Comp.Slots.Values)
        {
            var implant = GetEntity(net);
            if (!TerminatingOrDeleted(implant) && HasComp<CyberImplantCyberdeckComponent>(implant))
                installed.Add(implant);
        }

        foreach (var key in _granted.Keys.ToArray())
        {
            var data = _granted[key];

            if (data.Owner != ent.Owner)
                continue;

            if (installed.Contains(key.Implant) && !TerminatingOrDeleted(data.Action))
                continue;

            if (!TerminatingOrDeleted(data.Action))
                _actions.RemoveAction(ent.Owner, data.Action);

            _granted.Remove(key);
        }

        foreach (var implant in installed)
        {
            if (!TryComp<CyberImplantCyberdeckComponent>(implant, out var deck))
                continue;

            GrantAction(ent.Owner, implant, OverloadAction, TimeSpan.FromSeconds(deck.OverloadCooldown));
            GrantAction(ent.Owner, implant, RemoteHackAction, TimeSpan.FromSeconds(deck.HackCooldown));
        }
    }

    private void GrantAction(EntityUid owner, EntityUid implant, EntProtoId proto, TimeSpan delay)
    {
        var key = (implant, proto);

        if (_granted.TryGetValue(key, out var existing) && existing.Owner == owner && !TerminatingOrDeleted(existing.Action))
            return;

        EntityUid? actionId = null;
        if (!_actions.AddAction(owner, ref actionId, proto) || actionId == null)
            return;

        _actions.SetUseDelay(actionId, delay);
        _granted[key] = (owner, actionId.Value);
    }

    private void OnOverload(Entity<CyberwareContainerComponent> ent, ref CyberdeckOverloadActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        var user = ent.Owner;

        if (IsLocked(user))
            return;

        if (!TryGetImplant(ent.Comp, out var deck, out _))
            return;

        var target = args.Target;

        if (target == user || TerminatingOrDeleted(target) || !HasComp<CyberwareContainerComponent>(target))
        {
            _popup.PopupEntity(Loc.GetString("cyberdeck-overload-no-target"), user, user, PopupType.SmallCaution);
            return;
        }

        if (!TryComp<CyberwareContainerComponent>(target, out var targetContainer) || targetContainer.Slots.Count == 0)
        {
            _popup.PopupEntity(Loc.GetString("cyberdeck-overload-no-implants"), user, user, PopupType.SmallCaution);
            return;
        }

        if (!InRange(user, target, deck.OverloadRange))
        {
            _popup.PopupEntity(Loc.GetString("cyberdeck-out-of-range"), user, user, PopupType.SmallCaution);
            return;
        }

        var now = _timing.CurTime;
        var duration = TimeSpan.FromSeconds(deck.OverloadDuration);

        targetContainer.TemporaryLoad += deck.OverloadLoadBonus;

        if (targetContainer.TemporaryLoadEnd < now + duration)
            targetContainer.TemporaryLoadEnd = now + duration;

        Dirty(target, targetContainer);

        // Recompute the load and its alerts before checking for destabilization.
        _cyberware.RefreshLoad((target, targetContainer));

        var load = targetContainer.CurrentLoad + targetContainer.TemporaryLoad;

        if (load > targetContainer.MaxLoadLimit && !_neuropozyne.HasProtection(target))
        {
            _overload.ForceOverload(target);
            _popup.PopupEntity(Loc.GetString("cyberdeck-overload-destabilized"), target, target, PopupType.MediumCaution);
        }

        _popup.PopupEntity(Loc.GetString("cyberdeck-overload-applied"), user, user, PopupType.Small);
    }

    private void OnRemoteHack(Entity<CyberwareContainerComponent> ent, ref CyberdeckRemoteHackActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        var user = ent.Owner;

        if (IsLocked(user))
            return;

        if (!TryGetImplant(ent.Comp, out var deck, out _))
            return;

        var target = args.Target;

        if (target == user || TerminatingOrDeleted(target))
        {
            _popup.PopupEntity(Loc.GetString("cyberdeck-hack-invalid"), user, user, PopupType.SmallCaution);
            return;
        }

        var isAiTarget = TryGetViralAi(target, out var ai, out var viral);
        var range = isAiTarget ? MathF.Max(deck.HackRange, deck.TraceRange) : deck.HackRange;

        if (!InRange(user, target, range))
        {
            _popup.PopupEntity(Loc.GetString("cyberdeck-out-of-range"), user, user, PopupType.SmallCaution);
            return;
        }

        // Remote hack on a sparking lathe cancels the Blackwall infection.
        if (_blackwall.TryCancelLatheInfection(target, user))
            return;

        // Viral AI or a body under its control: burn RAM, slow, reveal and hit its structure.
        if (isAiTarget && viral != null)
        {
            _blackwall.ApplyDeckHack(ai, target, user, viral, _timing.CurTime, deck);
            _popup.PopupEntity(Loc.GetString("cyberdeck-hack-ai"), user, user, PopupType.Small);
            return;
        }

        // Doors and airlocks: unbolt and open when closed, close when open.
        if (TryComp<DoorComponent>(target, out var door))
        {
            bool hacked;

            if (door.State == DoorState.Open)
            {
                hacked = _door.TryClose(target, door, user: null);
            }
            else
            {
                if (TryComp<DoorBoltComponent>(target, out var bolt) && bolt.BoltsDown)
                    _door.TrySetBoltDown((target, bolt), false, user: null);

                hacked = _door.TryOpen(target, door, user: null);
            }

            if (hacked)
                _popup.PopupEntity(Loc.GetString("cyberdeck-hack-door"), user, user, PopupType.Small);
            else
                _popup.PopupEntity(Loc.GetString("cyberdeck-hack-invalid"), user, user, PopupType.SmallCaution);

            return;
        }

        // Humans with at least one implant: shut down every active implant ability for 4.5 seconds.
        if (TryComp<CyberwareContainerComponent>(target, out var targetContainer) && targetContainer.Slots.Count > 0)
        {
            var locked = EnsureComp<CyberwareAbilitiesLockedComponent>(target);
            locked.EndTime = _timing.CurTime + TimeSpan.FromSeconds(4.5);
            Dirty(target, locked);

            CancelActiveAbilities(target);

            _popup.PopupEntity(Loc.GetString("cyberdeck-hack-locked"), user, user, PopupType.Small);
            return;
        }

        _popup.PopupEntity(Loc.GetString("cyberdeck-hack-invalid"), user, user, PopupType.SmallCaution);
    }

    private bool TryGetViralAi(EntityUid target, out EntityUid ai, [NotNullWhen(true)] out ViralAiComponent? viral)
    {
        ai = target;

        if (TryComp<ViralAiComponent>(target, out viral))
            return true;

        if (TryComp<BlackwallTakeoverComponent>(target, out var takeover)
            && TryGetEntity(takeover.AiEntity, out var parked)
            && parked != null
            && TryComp<ViralAiComponent>(parked.Value, out viral))
        {
            ai = parked.Value;
            return true;
        }

        viral = null;
        ai = default;
        return false;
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

    private bool IsLocked(EntityUid uid)
    {
        if (!TryComp<CyberwareAbilitiesLockedComponent>(uid, out var locked))
            return false;

        if (_timing.CurTime < locked.EndTime)
            return true;

        RemComp<CyberwareAbilitiesLockedComponent>(uid);
        return false;
    }

    private bool InRange(EntityUid user, EntityUid target, float range)
    {
        var userXform = Transform(user);
        var targetXform = Transform(target);

        if (userXform.MapID != targetXform.MapID)
            return false;

        var offset = _transform.GetWorldPosition(targetXform) - _transform.GetWorldPosition(userXform);
        return offset.LengthSquared() <= range * range;
    }

    private bool TryGetImplant(
        CyberwareContainerComponent container,
        [NotNullWhen(true)] out CyberImplantCyberdeckComponent? deck,
        out CyberwareQuality quality)
    {
        deck = null;
        quality = CyberwareQuality.Standard;

        foreach (var net in container.Slots.Values)
        {
            var implant = GetEntity(net);

            if (!TryComp<CyberImplantCyberdeckComponent>(implant, out deck))
                continue;

            if (TryComp<CyberImplantComponent>(implant, out var implantComp))
                quality = implantComp.Quality;

            return true;
        }

        return false;
    }
}
