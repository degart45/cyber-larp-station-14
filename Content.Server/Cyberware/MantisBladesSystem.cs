using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Server.Actions;
using Content.Shared.Cyberware;
using Content.Shared.Cyberware.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.Cyberware;

/// <summary>
/// Mantis blades implant. Grants its action while the implant sits in a slot, extends a blade
/// out of every hand on toggle and deletes the blades again as soon as they are no longer needed.
/// </summary>
public sealed partial class MantisBladesSystem : EntitySystem
{
    private static readonly EntProtoId MantisBladesAction = "ActionToggleMantisBlades";
    private static readonly EntProtoId BladePrototype = "MantisBladeWeapon";
    private static readonly ProtoId<DamageGroupPrototype> BruteDamageGroup = "Brute";

    [Dependency] private ActionsSystem _actions = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private IRobustRandom _random = default!;

    /// <summary>Action entity granted for an installed implant.</summary>
    private readonly Dictionary<EntityUid, (EntityUid Owner, EntityUid Action)> _granted = new();

    public override void Initialize()
    {
        base.Initialize();

        // A plain (non component) subscription: the cyberware system already owns the
        // component-scoped subscription for this event.
        SubscribeLocalEvent<CyberwareChangedEvent>(OnCyberwareChanged);
        SubscribeLocalEvent<CyberwareContainerComponent, CyberwareMantisBladesActionEvent>(OnAction);

        // The container itself already has an EntityTerminatingEvent subscription in another
        // system, so the cleanup hangs off the implant instead: it fires both when the implant
        // is deleted and when the body (and with it the whole container) goes away.
        SubscribeLocalEvent<MantisBladesImplantComponent, EntityTerminatingEvent>(OnImplantTerminating);
        SubscribeLocalEvent<MantisBladesImplantComponent, EntRemovedFromContainerMessage>(OnImplantRemoved);
        SubscribeLocalEvent<MantisBladeItemComponent, MeleeHitEvent>(OnBladeHit);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        // A blade that is no longer in a hand of its owner (lost arm, container change)
        // must never stay in the world as an unremovable item.
        var query = EntityQueryEnumerator<MantisBladeItemComponent>();
        while (query.MoveNext(out var uid, out var blade))
        {
            if (TerminatingOrDeleted(blade.Implant)
                || !HasComp<MantisBladesImplantComponent>(blade.Implant)
                || TerminatingOrDeleted(blade.Body)
                || !HasComp<HandsComponent>(blade.Body)
                || !_hands.IsHolding(blade.Body, uid, out _))
            {
                QueueDel(uid);
            }
        }
    }

    private void OnCyberwareChanged(CyberwareChangedEvent ev)
    {
        if (!TryComp<CyberwareContainerComponent>(ev.Patient, out var container))
            return;

        SyncActions((ev.Patient, container));
        RetractMissing((ev.Patient, container));
    }

    private void OnImplantTerminating(Entity<MantisBladesImplantComponent> ent, ref EntityTerminatingEvent args)
    {
        Cleanup(ent.Owner, ent.Comp);
    }

    /// <summary>
    ///     The implant left its slot (extracted, or the body lost the slot): the blades in the
    ///     hands of the owner must not stay in the world.
    /// </summary>
    private void OnImplantRemoved(Entity<MantisBladesImplantComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        Cleanup(ent.Owner, ent.Comp);
    }

    private void Cleanup(EntityUid implant, MantisBladesImplantComponent blades)
    {
        if (blades.Active)
        {
            DeleteBlades(blades);
            blades.Active = false;
        }

        // The action belongs to the body. Drop it together with the implant that granted it.
        if (!_granted.Remove(implant, out var data))
            return;

        if (TerminatingOrDeleted(data.Owner) || TerminatingOrDeleted(data.Action))
            return;

        _actions.RemoveAction(data.Owner, data.Action);
    }

    /// <summary>
    ///     Keeps the granted actions in step with the installed implants: one action per implant,
    ///     removed again when the implant leaves the body.
    /// </summary>
    private void SyncActions(Entity<CyberwareContainerComponent> ent)
    {
        var installed = new HashSet<EntityUid>();

        foreach (var net in ent.Comp.Slots.Values)
        {
            var implant = GetEntity(net);
            if (!TerminatingOrDeleted(implant) && HasComp<MantisBladesImplantComponent>(implant))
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

            if (!TryComp<MantisBladesImplantComponent>(implant, out var blades))
                continue;

            // The action must live on the body, not on the implant: entities inside the
            // cyberware container are not sent to clients, so the button would never show up.
            EntityUid? actionId = null;
            if (!_actions.AddAction(ent.Owner, ref actionId, MantisBladesAction) || actionId == null)
                continue;

            _actions.SetUseDelay(actionId, TimeSpan.FromSeconds(blades.BaseUseDelay));

            _granted[implant] = (ent.Owner, actionId.Value);
        }
    }

    /// <summary>
    ///     Blades of an implant that left the body are deleted at once.
    /// </summary>
    private void RetractMissing(Entity<CyberwareContainerComponent> ent)
    {
        var installed = new HashSet<EntityUid>();

        foreach (var net in ent.Comp.Slots.Values)
            installed.Add(GetEntity(net));

        var query = EntityQueryEnumerator<MantisBladesImplantComponent>();
        while (query.MoveNext(out var uid, out var implant))
        {
            if (!implant.Active || implant.Body != ent.Owner || installed.Contains(uid))
                continue;

            DeleteBlades(implant);
            implant.Active = false;
        }
    }

    private void OnAction(Entity<CyberwareContainerComponent> ent, ref CyberwareMantisBladesActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        if (HasComp<CyberwareAbilitiesLockedComponent>(ent.Owner))
            return;

        if (!TryGetImplant(ent.Comp, out var implant, out var blades, out var quality))
            return;

        var overclocked = IsOverclocked(ent.Comp, blades);

        if (blades.Active)
            Retract(ent, blades, args.Action.Owner, quality, overclocked);
        else
            Deploy(ent, implant, blades, args.Action.Owner, quality, overclocked);
    }

    /// <summary>
    ///     Drops everything the owner holds, then puts one blade into every hand.
    /// </summary>
    private void Deploy(
        Entity<CyberwareContainerComponent> ent,
        EntityUid implant,
        MantisBladesImplantComponent blades,
        EntityUid action,
        CyberwareQuality quality,
        bool overclocked)
    {
        if (!TryComp<HandsComponent>(ent.Owner, out var hands) || hands.Hands.Count == 0)
        {
            _popup.PopupEntity(Loc.GetString("cyberware-mantis-blades-no-hands"), ent.Owner, ent.Owner, PopupType.SmallCaution);
            return;
        }

        // The blades must go into bare hands: force everything out of every hand slot first.
        foreach (var hand in hands.Hands.Keys.ToArray())
            _hands.TryDrop((ent.Owner, hands), hand, checkActionBlocker: false);

        var (damage, attackRate) = GetStats(quality, overclocked);
        var coords = Transform(ent.Owner).Coordinates;

        foreach (var hand in hands.Hands.Keys.ToArray())
        {
            var blade = Spawn(BladePrototype, coords);

            var marker = AddComp<MantisBladeItemComponent>(blade);
            marker.Implant = implant;
            marker.Body = ent.Owner;

            if (TryComp<MeleeWeaponComponent>(blade, out var melee))
            {
                melee.Damage = new DamageSpecifier { DamageDict = { ["Slash"] = damage } };
                melee.AttackRate = attackRate;
                Dirty(blade, melee);
            }

            if (!_hands.TryForcePickup((ent.Owner, hands), blade, hand, checkActionBlocker: false))
            {
                QueueDel(blade);
                continue;
            }

            blades.SpawnedBlades.Add(blade);
        }

        if (blades.SpawnedBlades.Count == 0)
        {
            _popup.PopupEntity(Loc.GetString("cyberware-mantis-blades-failed"), ent.Owner, ent.Owner, PopupType.SmallCaution);
            return;
        }

        blades.Active = true;
        blades.Body = ent.Owner;

        _audio.PlayPvs(blades.DeploySound, ent.Owner);
        _actions.SetToggled(action, true);
        _actions.SetUseDelay(action, TimeSpan.FromSeconds(GetUseDelay(blades, quality, overclocked)));

        // A poor install has a badly seated servo and can cut its own owner on extension.
        // An active cyberpsychosis takes only its own capped overheat tick.
        if (!HasComp<ActiveCyberpsychoComponent>(ent.Owner)
            && quality == CyberwareQuality.Poor
            && _random.Prob(blades.PoorMisfireChance))
        {
            var selfDamage = new DamageSpecifier
            {
                DamageDict = { ["Slash"] = blades.PoorMisfireDamage },
            };

            _damageable.TryChangeDamage(ent.Owner, selfDamage, ignoreResistances: true);
            _popup.PopupEntity(Loc.GetString("cyberware-mantis-blades-poor-cut"), ent.Owner, ent.Owner, PopupType.MediumCaution);
        }
    }

    private void Retract(
        Entity<CyberwareContainerComponent> ent,
        MantisBladesImplantComponent blades,
        EntityUid action,
        CyberwareQuality quality,
        bool overclocked)
    {
        DeleteBlades(blades);
        blades.Active = false;

        _audio.PlayPvs(blades.RetractSound, ent.Owner);
        _actions.SetToggled(action, false);
        _actions.SetUseDelay(action, TimeSpan.FromSeconds(GetUseDelay(blades, quality, overclocked)));
    }

    private void DeleteBlades(MantisBladesImplantComponent blades)
    {
        foreach (var blade in blades.SpawnedBlades)
        {
            if (!TerminatingOrDeleted(blade))
                QueueDel(blade);
        }

        blades.SpawnedBlades.Clear();
    }

    /// <summary>
    ///     Overclocked blades heal physical damage of the owner when they cut a living thing.
    ///     Burn, poison, airloss and genetic damage are never healed.
    /// </summary>
    private void OnBladeHit(Entity<MantisBladeItemComponent> ent, ref MeleeHitEvent args)
    {
        if (!args.IsHit || args.HitEntities.Count == 0)
            return;

        if (!TryComp<MantisBladesImplantComponent>(ent.Comp.Implant, out var implant) || !implant.Active)
            return;

        var hitLiving = false;

        foreach (var target in args.HitEntities)
        {
            if (!HasComp<MobStateComponent>(target))
                continue;

            hitLiving = true;
            break;
        }

        if (!hitLiving)
            return;

        if (!TryComp<CyberwareContainerComponent>(ent.Comp.Body, out var container)
            || !IsOverclocked(container, implant)
            || !TryComp<DamageableComponent>(ent.Comp.Body, out var damageable))
        {
            return;
        }

        _damageable.HealEvenly((ent.Comp.Body, damageable), FixedPoint2.New(-implant.OverclockedHealPerHit), BruteDamageGroup);
    }

    /// <summary>Finds the first mantis blades implant in the container and its install quality.</summary>
    private bool TryGetImplant(
        CyberwareContainerComponent container,
        out EntityUid implant,
        [NotNullWhen(true)] out MantisBladesImplantComponent? blades,
        out CyberwareQuality quality)
    {
        implant = default;
        blades = null;
        quality = CyberwareQuality.Standard;

        foreach (var net in container.Slots.Values)
        {
            var implantUid = GetEntity(net);

            if (!TryComp<MantisBladesImplantComponent>(implantUid, out blades))
                continue;

            implant = implantUid;

            if (TryComp<CyberImplantComponent>(implantUid, out var implantComp))
                quality = implantComp.Quality;

            return true;
        }

        return false;
    }

    /// <summary>High neural load counts as cyberpsychosis and unlocks the overclocked stats.</summary>
    private static bool IsOverclocked(CyberwareContainerComponent container, MantisBladesImplantComponent blades)
    {
        if (container.MaxNeuralLoad <= 0f)
            return false;

        return container.CurrentLoad >= container.MaxNeuralLoad * blades.OverclockedLoadRatio;
    }

    private static (float Damage, float AttackRate) GetStats(CyberwareQuality quality, bool overclocked)
    {
        if (overclocked)
            return (15f, 1.95f);

        return quality switch
        {
            CyberwareQuality.Poor => (9.5f, 1.3f),
            CyberwareQuality.High => (12.5f, 1.6f),
            _ => (11f, 1.45f),
        };
    }

    private static float GetUseDelay(MantisBladesImplantComponent blades, CyberwareQuality quality, bool overclocked)
    {
        if (overclocked)
            return blades.OverclockedUseDelay;

        return quality switch
        {
            CyberwareQuality.High => blades.HighUseDelay,
            _ => blades.BaseUseDelay,
        };
    }
}
