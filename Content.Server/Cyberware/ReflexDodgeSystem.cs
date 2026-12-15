using System.Linq;
using Content.Server.Actions;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Cyberware;
using Content.Shared.Cyberware.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.Cyberware;

/// <summary>
/// Grants the reflex dodge action and turns damage away during the short i-frame window.
/// The movement itself is shared so the client and server stop the dash at the same point.
/// </summary>
public sealed partial class ReflexDodgeSystem : EntitySystem
{
    private static readonly EntProtoId DodgeAction = "ActionCyberReflexDodge";

    [Dependency] private ActionsSystem _actions = default!;
    [Dependency] private MovementSpeedModifierSystem _movement = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private IGameTiming _timing = default!;

    private readonly Dictionary<EntityUid, (EntityUid Owner, EntityUid Action)> _granted = new();

    public override void Initialize()
    {
        base.Initialize();

        // A plain (non component) subscription: the cyberware system already owns the
        // component-scoped subscription for this event.
        SubscribeLocalEvent<CyberwareChangedEvent>(OnCyberwareChanged);
        SubscribeLocalEvent<ActiveReflexDodgeComponent, DamageModifyEvent>(OnDamageModify);
        SubscribeLocalEvent<ReflexDodgeAdrenalineComponent, RefreshMovementSpeedModifiersEvent>(OnAdrenalineSpeed);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<ReflexDodgeAdrenalineComponent>();
        while (query.MoveNext(out var uid, out var buff))
        {
            if (now < buff.EndTime)
                continue;

            RemComp<ReflexDodgeAdrenalineComponent>(uid);
            _movement.RefreshMovementSpeedModifiers(uid);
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

            if (!TerminatingOrDeleted(implant) && HasComp<CyberImplantReflexDodgerComponent>(implant))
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
            if (!_actions.AddAction(ev.Patient, ref actionId, DodgeAction) || actionId == null)
                continue;

            _granted[implant] = (ev.Patient, actionId.Value);
        }
    }

    private void OnDamageModify(Entity<ActiveReflexDodgeComponent> ent, ref DamageModifyEvent args)
    {
        var now = _timing.CurTime;

        if (now >= ent.Comp.IframeEnd || args.Damage.Empty)
            return;

        args.Damage = new DamageSpecifier();
        _popup.PopupEntity(
            Loc.GetString("cyberware-reflex-dodge-evaded"),
            ent.Owner,
            ent.Owner,
            PopupType.Small);

        if (ent.Comp.Rewarded)
            return;

        ent.Comp.Rewarded = true;

        // Short adrenaline surge: +25% sprint speed for 2 seconds.
        var buff = EnsureComp<ReflexDodgeAdrenalineComponent>(ent.Owner);
        buff.SpeedMultiplier = 1.25f;
        buff.EndTime = now + TimeSpan.FromSeconds(2.0);
        _movement.RefreshMovementSpeedModifiers(ent.Owner);

        // Shorten the remaining dodge cooldown by 1.5 seconds.
        var actionUid = ent.Comp.Action;

        if (actionUid.IsValid()
            && TryComp<ActionComponent>(actionUid, out var actionComp)
            && actionComp.Cooldown is { } cooldown
            && cooldown.End > now)
        {
            var newEnd = cooldown.End - TimeSpan.FromSeconds(1.5);
            if (newEnd < now)
                newEnd = now;

            _actions.SetCooldown((actionUid, actionComp), cooldown.Start, newEnd);
        }
    }

    private void OnAdrenalineSpeed(Entity<ReflexDodgeAdrenalineComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        args.ModifySpeed(ent.Comp.SpeedMultiplier);
    }
}
