using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Server.Cyberware;
using Content.Shared.Body.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Cyberware;
using Content.Shared.Cyberware.Components;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Robust.Shared.Audio.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server.Cyberware;

/// <summary>
/// Biopump: isolated drug capsules that inject themselves when the owner takes heavy damage.
/// A capsule can be filled from any drainable container held in the hand.
/// </summary>
public sealed partial class BiopumpSystem : EntitySystem
{
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private CyberwareSystem _cyberware = default!;
    [Dependency] private IGameTiming _timing = default!;
    private static readonly EntProtoId CapsuleProto = "ChemistryEmptyBottle01";

    public override void Initialize()
    {
        base.Initialize();

        // A plain (non component) subscription: the cyberware system already owns the
        // component-scoped subscription for this event.
        SubscribeLocalEvent<CyberwareChangedEvent>(OnCyberwareChanged);

        SubscribeLocalEvent<CyberwareContainerComponent, GetVerbsEvent<InteractionVerb>>(OnGetVerbs);
        SubscribeLocalEvent<CyberwareContainerComponent, ExaminedEvent>(OnExamined);

        Subs.BuiEvents<CyberwareContainerComponent>(CyberwareStatusUiKey.Key, subs =>
        {
            subs.Event<CyberwareBiopumpSlotInsertMessage>(OnSlotInsert);
            subs.Event<CyberwareBiopumpSlotExtractMessage>(OnSlotExtract);
        });
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;

        var query = EntityQueryEnumerator<CyberwareContainerComponent, DamageableComponent, BloodstreamComponent>();
        while (query.MoveNext(out var uid, out var container, out var damageable, out _))
        {
            if (!TryGetImplant(container, out var pump, out _, out _))
                continue;

            if (!_mobState.IsAlive(uid))
                continue;

            if (now < pump.NextInject)
                continue;

            if (_damageable.GetTotalDamage((uid, damageable)).Float() < pump.AutoInjectThreshold)
                continue;

            var index = FirstFilled(pump);

            if (index < 0)
                continue;

            if (!_solution.TryGetInjectableSolution(uid, out var injectable, out _))
                continue;

            // Inject at most one full capsule (10u) and keep the rest in the slot.
            var amount = FixedPoint2.Min(pump.CapsuleVolume, pump.Capsules[index].Volume);
            var dose = pump.Capsules[index].SplitSolution(amount);

            if (dose.Volume <= FixedPoint2.Zero)
                continue;

            _solution.TryAddSolution(injectable.Value, dose);

            pump.NextInject = now + TimeSpan.FromSeconds(pump.Cooldown);

            _audio.PlayPvs(pump.InjectSound, uid);
            _popup.PopupEntity(Loc.GetString("cyberware-biopump-injected"), uid, uid, PopupType.MediumCaution);
        }
    }

    private void OnCyberwareChanged(CyberwareChangedEvent ev)
    {
        if (!TryComp<CyberwareContainerComponent>(ev.Patient, out var container))
            return;

        foreach (var net in container.Slots.Values)
        {
            var implant = GetEntity(net);

            if (!TryComp<CyberImplantBiopumpComponent>(implant, out var pump))
                continue;

            if (pump.Capsules.Count == 0)
                ResetCapsules(implant, pump, container);
        }
    }

    private void OnGetVerbs(Entity<CyberwareContainerComponent> ent, ref GetVerbsEvent<InteractionVerb> args)
    {
        if (!args.CanInteract || !args.CanAccess || args.Using is not { } held)
            return;

        if (!TryGetImplant(ent.Comp, out var pump, out _, out _))
            return;

        if (!_solution.TryGetDrainableSolution(held, out var drainable, out var drainSolution))
            return;

        if (drainSolution.Volume <= FixedPoint2.Zero)
            return;

        var user = args.User;
        var container = ent.Comp;

        args.Verbs.Add(new InteractionVerb
        {
            Act = () => Load(ent.Owner, container, pump, drainable.Value, user),
            Text = Loc.GetString("cyberware-biopump-load-verb"),
        });
    }

    private void Load(
        EntityUid body,
        CyberwareContainerComponent container,
        CyberImplantBiopumpComponent pump,
        Entity<SolutionComponent> drainable,
        EntityUid user)
    {
        var index = FirstEmpty(pump);

        if (index < 0)
        {
            _popup.PopupEntity(Loc.GetString("cyberware-biopump-full"), body, user, PopupType.SmallCaution);
            return;
        }

        if (!TryComp<CyberImplantBiopumpComponent>(FindImplant(container), out var live))
            return;

        var amount = FixedPoint2.Min(live.CapsuleVolume, drainable.Comp.Solution.Volume);
        var dose = _solution.SplitSolution(drainable, amount);

        if (dose.Volume <= FixedPoint2.Zero)
            return;

        live.Capsules[index] = dose;

        _popup.PopupEntity(
            Loc.GetString("cyberware-biopump-loaded",
                ("amount", dose.Volume.Float()),
                ("capsules", Describe(live))),
            body,
            user,
            PopupType.Medium);
    }

    private void OnExamined(Entity<CyberwareContainerComponent> ent, ref ExaminedEvent args)
    {
        if (!TryGetImplant(ent.Comp, out var pump, out _, out _))
            return;

        args.PushMarkup(Loc.GetString("cyberware-biopump-examine", ("capsules", Describe(pump))));
    }

    private EntityUid FindImplant(CyberwareContainerComponent container)
    {
        foreach (var net in container.Slots.Values)
        {
            var implant = GetEntity(net);

            if (HasComp<CyberImplantBiopumpComponent>(implant))
                return implant;
        }

        return EntityUid.Invalid;
    }

    private void ResetCapsules(EntityUid implant, CyberImplantBiopumpComponent pump, CyberwareContainerComponent container)
    {
        var count = 1;

        if (TryComp<CyberImplantComponent>(implant, out var implantComp))
        {
            count = implantComp.Quality switch
            {
                CyberwareQuality.Poor => pump.PoorCapsules,
                CyberwareQuality.High => pump.HighCapsules,
                _ => pump.StandardCapsules,
            };
        }

        pump.Capsules.Clear();

        for (var i = 0; i < Math.Max(1, count); i++)
            pump.Capsules.Add(new Solution());
    }

    private static int FirstFilled(CyberImplantBiopumpComponent pump)
    {
        for (var i = 0; i < pump.Capsules.Count; i++)
        {
            if (pump.Capsules[i].Volume > FixedPoint2.Zero)
                return i;
        }

        return -1;
    }

    private static int FirstEmpty(CyberImplantBiopumpComponent pump)
    {
        for (var i = 0; i < pump.Capsules.Count; i++)
        {
            if (pump.Capsules[i].Volume <= FixedPoint2.Zero)
                return i;
        }

        return -1;
    }

    private string Describe(CyberImplantBiopumpComponent pump)
    {
        return string.Join(" ", pump.Capsules.Select(capsule => capsule.Volume > FixedPoint2.Zero
            ? Loc.GetString("cyberware-biopump-capsule-filled", ("amount", capsule.Volume.Float()))
            : Loc.GetString("cyberware-biopump-capsule-empty")));
    }

    private bool TryGetImplant(
        CyberwareContainerComponent container,
        [NotNullWhen(true)] out CyberImplantBiopumpComponent? pump,
        out CyberwareQuality quality,
        out bool overclocked)
    {
        pump = null;
        quality = CyberwareQuality.Standard;
        overclocked = false;

        foreach (var net in container.Slots.Values)
        {
            var implant = GetEntity(net);

            if (!TryComp<CyberImplantBiopumpComponent>(implant, out pump))
                continue;

            if (TryComp<CyberImplantComponent>(implant, out var implantComp))
                quality = implantComp.Quality;

            return true;
        }

        return false;
    }

    private void OnSlotInsert(Entity<CyberwareContainerComponent> ent, ref CyberwareBiopumpSlotInsertMessage args)
    {
        if (!TryGetImplant(ent.Comp, out var pump, out _, out _))
            return;

        var index = args.Index;
        if (index < 0 || index >= pump.Capsules.Count || pump.Capsules[index].Volume > FixedPoint2.Zero)
        {
            _popup.PopupEntity(Loc.GetString("cyberware-biopump-full"), ent.Owner, ent.Owner, PopupType.SmallCaution);
            return;
        }

        var user = ent.Owner;
        if (!TryGetHeldDrainable(user, out var drainable, out var drainSolution) || drainSolution.Volume <= FixedPoint2.Zero)
        {
            _popup.PopupEntity(Loc.GetString("cyberware-biopump-no-item"), user, user, PopupType.SmallCaution);
            return;
        }

        var free = pump.CapsuleVolume - pump.Capsules[index].Volume;
        if (free <= FixedPoint2.Zero)
        {
            _popup.PopupEntity(Loc.GetString("cyberware-biopump-full"), user, user, PopupType.SmallCaution);
            return;
        }

        var amount = FixedPoint2.Min(free, drainSolution.Volume);
        if (amount <= FixedPoint2.Zero)
            return;

        var dose = _solution.SplitSolution(drainable.Value, amount);
        if (dose.Volume <= FixedPoint2.Zero)
            return;

        pump.Capsules[index] = dose;
        _cyberware.UpdateStatusUi(ent.Owner, ent.Comp);

        _popup.PopupEntity(
            Loc.GetString("cyberware-biopump-loaded", ("amount", dose.Volume.Float()), ("capsules", Describe(pump))),
            user,
            user,
            PopupType.Medium);
    }

    private void OnSlotExtract(Entity<CyberwareContainerComponent> ent, ref CyberwareBiopumpSlotExtractMessage args)
    {
        if (!TryGetImplant(ent.Comp, out var pump, out _, out _))
            return;

        var index = args.Index;
        if (index < 0 || index >= pump.Capsules.Count || pump.Capsules[index].Volume <= FixedPoint2.Zero)
        {
            _popup.PopupEntity(Loc.GetString("cyberware-biopump-slot-empty", ("index", index)), ent.Owner, ent.Owner, PopupType.SmallCaution);
            return;
        }

        var dose = pump.Capsules[index];
        pump.Capsules[index] = new Solution();

        // Return the capsule as a small bottle: to a free hand, or on the floor at the owner's feet.
        var bottle = Spawn(CapsuleProto, Transform(ent.Owner).Coordinates);

        if (_solution.TryGetDrainableSolution(bottle, out var bottleSoln, out _))
            _solution.TryAddSolution(bottleSoln.Value, dose);

        _hands.TryPickupAnyHand(ent.Owner, bottle);
        _cyberware.UpdateStatusUi(ent.Owner, ent.Comp);
    }

    private bool TryGetHeldDrainable(EntityUid user, [NotNullWhen(true)] out Entity<SolutionComponent>? drainable, [NotNullWhen(true)] out Solution? drainSolution)
    {
        drainable = null;
        drainSolution = null;

        if (!TryComp<HandsComponent>(user, out var hands))
            return false;

        foreach (var hand in _hands.EnumerateHands((user, hands)))
        {
            if (!_hands.TryGetHeldItem((user, hands), hand, out var held))
                continue;

            if (_solution.TryGetDrainableSolution(held.Value, out drainable, out drainSolution))
                return true;
        }

        return false;
    }
}
