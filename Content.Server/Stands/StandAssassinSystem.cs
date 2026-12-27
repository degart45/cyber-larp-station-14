using System.Linq;
using System.Numerics;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Lightning;
using Content.Server.Stunnable;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Alert;
using Content.Shared.Armor;
using Content.Shared.Atmos;
using Content.Shared.Body;
using Content.Shared.Clothing;
using Content.Shared.Clothing.Components;
using Content.Shared.CombatMode;
using Content.Shared.Cuffs.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Destructible;
using Content.Shared.Gravity;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.IdentityManagement;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Item;
using Content.Shared.Maps;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.NPC.Components;
using Content.Shared.NPC.Prototypes;
using Content.Shared.Popups;
using Content.Shared.Projectiles;
using Content.Shared.Stands;
using Content.Shared.Station.Systems;
using Content.Shared.Stealth;
using Content.Shared.Stealth.Components;
using Content.Shared.Storage;
using Content.Shared.UserInterface;
using Content.Shared.Verbs;
using Content.Shared.Weapons.Melee;
using Robust.Server.Player;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.Stands;

/// <summary>
/// Marks a projectile that has already been reflected by The assassin.
/// It passes through the stand instead of being reflected again.
/// </summary>
[RegisterComponent]
public sealed partial class StandReflectedProjectileComponent : Component;

/// <summary>
/// Marks clothing copied by the requiem stand as a phantom copy. It is visual only and cannot be removed.
/// </summary>
[RegisterComponent]
public sealed partial class StandPhantomClothingComponent : Component;

/// <summary>
/// A visual-only clone that makes a morphed stand look like another creature.
/// The stand itself keeps its own prototype, stats and abilities.
/// </summary>
[RegisterComponent]
public sealed partial class StandMorphVisualComponent : Component
{
    public EntityUid Stand;
}

public sealed partial class StandSystem
{
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private SharedVisualBodySystem _visualBody = default!;
    [Dependency] private HumanoidProfileSystem _humanoidProfile = default!;
    [Dependency] private SharedStealthSystem _stealth = default!;

    private static readonly ProtoId<AlertPrototype> StandArmorAlert = "StandArmor";

    private const string StandCarrierContainer = "stand_carrier";
    private const string StandDeliveryContainer = "stand_delivery";
    private const string RedLightningProto = "StandRedLightning";

    private static readonly ProtoId<DamageTypePrototype> ShockDamageType = "Shock";

    private void InitializeAssassin()
    {
        SubscribeLocalEvent<StandComponent, ProjectileReflectAttemptEvent>(OnAssassinProjectileReflect);
        SubscribeLocalEvent<StandAppointedOwnerComponent, BeforeDamageChangedEvent>(OnAssassinWardDamaged);
        SubscribeLocalEvent<StandPhantomClothingComponent, BeingUnequippedAttemptEvent>(OnPhantomClothingUnequipAttempt);

        SubscribeAssassinAction<StandAssassinOrderEvent>(HandleAssassinOrder);
        SubscribeAssassinAction<StandAssassinCancelOrderEvent>(HandleAssassinCancelOrder);
        SubscribeAssassinAction<StandAssassinPowerStrikeEvent>(HandleAssassinPowerStrike);
        SubscribeAssassinAction<StandAssassinBreakCuffsEvent>(HandleAssassinBreakCuffs);
        SubscribeAssassinAction<StandAssassinLightningStrikeEvent>(HandleAssassinLightningStrike);
        SubscribeAssassinAction<StandAssassinRageEvent>(HandleAssassinRage);
        SubscribeAssassinAction<StandAssassinHoldEvent>(HandleAssassinHold);

        SubscribeAssassinAction<StandAssassinCancelRequiemEvent>(HandleAssassinCancelRequiem);
        SubscribeAssassinAction<StandAssassinMorphEvent>(HandleAssassinMorph);
        SubscribeAssassinAction<StandAssassinAssignWardEvent>(HandleAssassinAssignWard);
        SubscribeAssassinAction<StandAssassinCancelWardEvent>(HandleAssassinCancelWard);
        SubscribeAssassinAction<StandAssassinGiveItemEvent>(HandleAssassinGiveItem);
        SubscribeAssassinAction<StandAssassinWardAttackEvent>(HandleAssassinWardAttack);
        SubscribeAssassinAction<StandAssassinHealEvent>(HandleAssassinHeal);
        SubscribeAssassinAction<StandAssassinStunPulseEvent>(HandleAssassinStunPulse);
        SubscribeAssassinAction<StandAssassinHideEvent>(HandleAssassinHide);
        SubscribeAssassinAction<StandAssassinBarrageEvent>(HandleAssassinBarrage);

        SubscribeLocalEvent<StandAppointedOwnerComponent, StandSummonEvent>((uid, _, args) => HandleSummon(uid, args));

        Subs.BuiEvents<StandComponent>(StandMorphUiKey.Key, subs =>
        {
            subs.Event<StandMorphSelectMessage>(OnMorphSelectMessage);
            subs.Event<StandMorphReturnMessage>(OnMorphReturnMessage);
        });
    }

    private void SubscribeAssassinAction<TEvent>(Action<EntityUid, TEvent> handler)
        where TEvent : notnull
    {
        SubscribeLocalEvent<StandOwnerComponent, TEvent>((uid, _, args) => handler(uid, args));
        SubscribeLocalEvent<StandComponent, TEvent>((uid, _, args) => handler(uid, args));
        SubscribeLocalEvent<StandAppointedOwnerComponent, TEvent>((uid, _, args) => handler(uid, args));
    }

    private bool IsAssassinKind(StandComponent comp)
        => comp.Kind is StandKind.Assassin or StandKind.AssassinRequiem;

    private bool IsRequiem(StandComponent comp)
        => comp.Kind == StandKind.AssassinRequiem;

    private bool IsAssassinMasterOrWard(EntityUid performer, EntityUid stand, EntityUid master)
    {
        if (performer == master || performer == stand)
            return true;

        return !Deleted(master) &&
               TryComp<StandOwnerComponent>(master, out var owner) &&
               owner.AssassinProtected == performer;
    }

    private bool IsAssassinMasterActor(EntityUid performer, EntityUid stand, EntityUid master, StandComponent comp)
    {
        if (performer == master)
            return HasComp<StandOwnerComponent>(master);

        return performer == stand && comp.Controlled;
    }

    // ---------------------------------------------------------------------
    // Normal Assassin: passive bullet reflection.
    // ---------------------------------------------------------------------

    private void OnAssassinProjectileReflect(EntityUid uid, StandComponent comp, ref ProjectileReflectAttemptEvent args)
    {
        if (comp.Kind != StandKind.Assassin || args.Cancelled)
            return;

        if (Deleted(args.ProjUid) || !TryComp<PhysicsComponent>(args.ProjUid, out var body))
            return;

        if (HasComp<StandReflectedProjectileComponent>(args.ProjUid))
        {
            args.Cancelled = true;
            return;
        }

        if (args.Component.Shooter is not { } shooter || Deleted(shooter) || shooter == uid)
            return;

        var projPos = _transform.GetMapCoordinates(args.ProjUid);
        var shooterPos = _transform.GetMapCoordinates(shooter);
        if (projPos.MapId != shooterPos.MapId)
            return;

        var dir = shooterPos.Position - projPos.Position;
        if (dir.LengthSquared() < 0.01f)
            dir = -body.LinearVelocity;
        if (dir.LengthSquared() < 0.01f)
            dir = _transform.GetWorldRotation(uid).ToWorldVec();
        if (dir.LengthSquared() < 0.01f)
            dir = Vector2.UnitX;

        var speed = MathF.Max(body.LinearVelocity.Length(), 20f);
        var velocity = dir.Normalized() * speed;
        _physics.SetLinearVelocity(args.ProjUid, velocity, body: body);
        _transform.SetWorldRotation(args.ProjUid, velocity.ToWorldAngle());
        EnsureComp<StandReflectedProjectileComponent>(args.ProjUid);
        args.Cancelled = true;

        if (_melee.TryGetWeapon(uid, out var weaponUid, out var weapon))
            _melee.AttemptLightAttackMiss(uid, weaponUid, weapon, _transform.ToCoordinates(shooterPos));

        _audio.PlayPvs(BlockSound, uid);
        _popup.PopupEntity("The stand reflects the bullet with a strike!", uid, uid);
    }

    // ---------------------------------------------------------------------
    // Normal Assassin: order, power strike, cuffs, lightning, rage.
    // ---------------------------------------------------------------------

    private void HandleAssassinOrder(EntityUid performer, StandAssassinOrderEvent args)
    {
        if (!TryResolve(performer, out var stand, out var master, out _, out var comp) || comp == null)
            return;

        if (!IsAssassinKind(comp))
            return;

        var target = args.Target;
        if (Deleted(target) || target == master || target == stand || target == performer)
            return;

        if (!CanBeAssassinTarget(target))
            return;

        comp.OrderedTarget = target;
        comp.Target = target;
        comp.AiTarget = false;
        if (IsRequiem(comp))
            RevealHiddenStand(stand, comp, false);

        args.Handled = true;
        _popup.PopupEntity($"Target ordered: {MetaData(target).EntityName}", performer, performer);
    }

    private void HandleAssassinCancelOrder(EntityUid performer, StandAssassinCancelOrderEvent args)
    {
        if (!TryResolve(performer, out var stand, out var master, out _, out var comp) || comp == null)
            return;

        if (!IsAssassinKind(comp) || !IsAssassinMasterOrWard(performer, stand, master))
            return;

        var oldOrder = comp.OrderedTarget;
        comp.OrderedTarget = null;
        if (comp.AiTarget || comp.Target == oldOrder)
            comp.Target = null;
        comp.AiTarget = false;
        args.Handled = true;
        _popup.PopupEntity("Order cancelled.", performer, performer);
    }

    private bool CanBeAssassinTarget(EntityUid target)
    {
        if (HasComp<StandComponent>(target))
            return false;

        if (!HasComp<DamageableComponent>(target))
            return false;

        if (HasComp<MobStateComponent>(target) && _mobState.IsDead(target))
            return false;

        return true;
    }

    private void HandleAssassinPowerStrike(EntityUid performer, StandAssassinPowerStrikeEvent args)
    {
        if (!TryResolve(performer, out var stand, out var master, out _, out var comp) || comp == null)
            return;

        if (comp.Kind != StandKind.Assassin)
            return;

        var target = args.Target;
        if (Deleted(target) || target == master || target == stand)
            return;

        if (!IsInStandReach(stand, master, target, 2.5f))
        {
            _popup.PopupEntity("The target is too far.", performer, performer);
            return;
        }

        FaceAndStrike(stand, target);

        var damage = new DamageSpecifier(_prototype.Index(SlashDamageType), 20);
        _damageable.TryChangeDamage(target, damage, true, origin: stand);
        _bloodstream.TryModifyBleedAmount(target, 8f);
        _audio.PlayPvs(BlockSound, stand);
        args.Handled = true;
        _popup.PopupEntity("A powerful strike causes heavy bleeding!", performer, performer);
    }

    private void HandleAssassinBreakCuffs(EntityUid performer, StandAssassinBreakCuffsEvent args)
    {
        if (!TryResolve(performer, out _, out var master, out _, out var comp) || comp == null)
            return;

        if (comp.Kind != StandKind.Assassin)
            return;

        if (!TryComp<CuffableComponent>(master, out var cuffable) || cuffable.Container.ContainedEntities.Count == 0)
        {
            _popup.PopupEntity("There are no handcuffs to break.", performer, performer);
            return;
        }

        foreach (var cuff in cuffable.Container.ContainedEntities.ToList())
        {
            _container.Remove(cuff, cuffable.Container);
            QueueDel(cuff);
        }

        _audio.PlayPvs(BlockSound, master);
        args.Handled = true;
        _popup.PopupEntity("The handcuffs shatter!", master, master);
    }

    private void HandleAssassinLightningStrike(EntityUid performer, StandAssassinLightningStrikeEvent args)
    {
        if (!TryResolve(performer, out var stand, out var master, out _, out var comp) || comp == null)
            return;

        if (comp.Kind != StandKind.Assassin)
            return;

        var target = args.Target;
        if (Deleted(target) || target == master || target == stand)
            return;

        if (!IsInStandReach(stand, master, target, 10f))
        {
            _popup.PopupEntity("The target is too far.", performer, performer);
            return;
        }

        FaceAndStrike(stand, target);
        var shock = new DamageSpecifier(_prototype.Index(ShockDamageType), 15);
        _damageable.TryChangeDamage(target, shock, true, origin: stand);
        _lightning.ShootLightning(stand, target, RedLightningProto);
        _audio.PlayPvs(BlockSound, stand);
        args.Handled = true;
        _popup.PopupEntity("The strike calls down red lightning!", performer, performer);
    }

    private void HandleAssassinRage(EntityUid performer, StandAssassinRageEvent args)
    {
        if (!TryResolve(performer, out var stand, out var master, out _, out var comp) || comp == null)
            return;

        if (comp.Kind != StandKind.Assassin)
            return;

        var now = _timing.CurTime;
        comp.RageEnd = now + TimeSpan.FromSeconds(15);
        comp.OrderedTarget = null;

        var centerPos = _transform.GetMapCoordinates(stand);
        _audio.PlayPvs(SoundStrikeSound, stand);
        Spawn("EffectGravityPulse", centerPos);

        foreach (var ent in _lookup.GetEntitiesInRange(centerPos, 6f))
        {
            if (ent == stand || ent == master || Deleted(ent))
                continue;
            if (!HasComp<MobStateComponent>(ent) || _mobState.IsDead(ent))
                continue;

            var pos = _transform.GetMapCoordinates(ent);
            if (pos.MapId != centerPos.MapId)
                continue;

            _stun.TryKnockdown(ent, TimeSpan.FromSeconds(15), refresh: true, autoStand: true, drop: true, force: true);
        }

        args.Handled = true;
        _popup.PopupEntity("The assassin howls in rage and stuns everyone around!", performer, performer);
    }

    private void HandleAssassinHold(EntityUid performer, StandAssassinHoldEvent args)
    {
        if (!TryResolve(performer, out var stand, out var master, out _, out var comp) || comp == null || Deleted(stand))
            return;

        if (!IsAssassinKind(comp) || !IsAssassinMasterOrWard(performer, stand, master))
            return;

        args.Handled = true;

        if (!comp.HoldPosition)
        {
            comp.HoldPosition = true;
            comp.Target = null;
            comp.AiTarget = false;
            comp.LastThreat = null;
            comp.OrderedTarget = null;

            if (comp.HiddenInWard)
                RevealHiddenStand(stand, comp, true);

            if (comp.BlockTarget != null)
                ClearBlock(stand, comp);

            _popup.PopupEntity("The stand holds its position and stops protecting you.", performer, performer);
            return;
        }

        comp.HoldPosition = false;
        _popup.PopupEntity("The stand resumes protecting you.", performer, performer);
    }

    private void FaceAndStrike(EntityUid stand, EntityUid target)
    {
        var standPos = _transform.GetMapCoordinates(stand);
        var targetPos = _transform.GetMapCoordinates(target);
        if (standPos.MapId == targetPos.MapId && (targetPos.Position - standPos.Position).LengthSquared() > 0.001f)
            _transform.SetWorldRotation(stand, (targetPos.Position - standPos.Position).ToWorldAngle());

        if (TryComp<CombatModeComponent>(stand, out var combatMode) && !combatMode.IsInCombatMode)
            _combat.SetInCombatMode(stand, true, combatMode);

        if (_melee.TryGetWeapon(stand, out var weaponUid, out var weapon))
            _melee.AttemptLightAttack(stand, weaponUid, weapon, target);
    }

    // ---------------------------------------------------------------------
    // Requiem: commands, protection, morph, block.
    // ---------------------------------------------------------------------

    private void HandleAssassinAssignWard(EntityUid performer, StandAssassinAssignWardEvent args)
    {
        if (!TryResolve(performer, out var stand, out var master, out var owner, out var comp) || comp == null || owner == null)
            return;

        if (!IsRequiem(comp))
            return;

        if (!IsAssassinMasterActor(performer, stand, master, comp))
        {
            _popup.PopupEntity("Only the master can choose a protected target.", performer, performer);
            return;
        }

        var target = args.Target;
        if (Deleted(target) || target == stand)
            return;

        if (!HasComp<MobStateComponent>(target) || _mobState.IsDead(target))
            return;

        args.Handled = true;
        SetAssassinWard(master, owner, stand, comp, target);
    }

    private void HandleAssassinCancelWard(EntityUid performer, StandAssassinCancelWardEvent args)
    {
        if (!TryResolve(performer, out var stand, out var master, out var owner, out var comp) || comp == null || owner == null)
            return;

        if (!IsRequiem(comp))
            return;

        if (!IsAssassinMasterActor(performer, stand, master, comp))
        {
            _popup.PopupEntity("Only the master can remove the protected target.", performer, performer);
            return;
        }

        if (owner.AssassinProtected == null)
        {
            _popup.PopupEntity("There is no protected target.", performer, performer);
            return;
        }

        args.Handled = true;
        RevokeAssassinWard(master, owner, stand, comp);
        _popup.PopupEntity("The protected target is removed.", master, master);
    }

    private void SetAssassinWard(EntityUid master, StandOwnerComponent owner, EntityUid stand, StandComponent comp, EntityUid target)
    {
        if (owner.AssassinProtected is { } old && old != target)
            RevokeAssassinWard(master, owner, stand, comp);

        owner.AssassinProtected = target;
        comp.ProtectedTarget = target;
        comp.Target = null;
        comp.AiTarget = false;
        comp.LastThreat = null;

        // The stand guards the new ward right away.
        if (!Deleted(stand))
            SetBlockTarget(stand, comp, target);

        if (comp.ArmorMax > 0f)
            SyncAssassinArmorAlert(comp);

        if (target != master)
        {
            var appointed = EnsureComp<StandAppointedOwnerComponent>(target);
            appointed.Master = master;
        }

        // The ward, the requiem owner and the requiem stand all get the ward commands.
        GrantAssassinWardActions(target);
        GrantAssassinWardActions(master);
        if (!Deleted(stand) && stand != master)
            GrantAssassinWardActions(stand);

        _popup.PopupEntity($"{MetaData(target).EntityName} is now protected by the stand.", master, master);
        if (target != master)
            _popup.PopupEntity("You can now command the stand.", target, target);
    }

    private void RevokeAssassinWard(EntityUid master, StandOwnerComponent owner, EntityUid? stand = null, StandComponent? comp = null)
    {
        if (owner.AssassinProtected is not { } old)
            return;

        owner.AssassinProtected = null;
        if (old != master && !Deleted(old) && HasComp<AlertsComponent>(old))
            _alerts.ClearAlert(old, StandArmorAlert);

        if (stand is { } s && comp != null && comp.ProtectedTarget == old)
        {
            if (comp.HiddenInWard)
                RevealHiddenStand(s, comp, true);
            if (comp.BlockTarget == old)
                ClearBlock(s, comp);
            comp.ProtectedTarget = null;
            if (comp.OrderedTarget == old)
                comp.OrderedTarget = null;
        }

        // The requiem owner and the requiem stand lose only the ward commands.
        RemoveAssassinWardCommands(master);
        var masterStand = stand ?? (owner.Stand is { } ownerStand && !Deleted(ownerStand) ? ownerStand : null);
        if (masterStand is { } ms && ms != master)
            RemoveAssassinWardCommands(ms);

        if (Deleted(old))
            return;

        if (old == master)
            return;

        if (TryComp<StandAppointedOwnerComponent>(old, out var appointed) && appointed.Master == master)
        {
            RemoveStandActions(old);
            RemComp<StandAppointedOwnerComponent>(old);
        }
    }

    private static readonly string[] AssassinWardActionIds =
    {
        "ActionStandSummon",
        "ActionStandAssassinHold",
        "ActionStandAssassinOrder",
        "ActionStandAssassinGiveItem",
        "ActionStandAssassinWardAttack",
        "ActionStandAssassinHeal",
        "ActionStandAssassinStunPulse",
        "ActionStandAssassinHide",
        "ActionStandAssassinBarrage",
        "ActionStandAssassinCancelOrder",
    };

    private static readonly string[] AssassinWardCommandIds =
    {
        "ActionStandAssassinHold",
        "ActionStandAssassinOrder",
        "ActionStandAssassinGiveItem",
        "ActionStandAssassinWardAttack",
        "ActionStandAssassinHeal",
        "ActionStandAssassinStunPulse",
        "ActionStandAssassinHide",
        "ActionStandAssassinBarrage",
        "ActionStandAssassinCancelOrder",
    };

    private void RemoveAssassinWardCommands(EntityUid target)
    {
        if (Deleted(target) || !TryComp<ActionsComponent>(target, out var actions))
            return;

        foreach (var actionUid in actions.Actions.ToArray())
        {
            if (Deleted(actionUid))
                continue;

            var proto = MetaData(actionUid).EntityPrototype?.ID;
            if (proto == null || !AssassinWardCommandIds.Contains(proto))
                continue;

            _actions.RemoveAction(target, actionUid);
            QueueDel(actionUid);
        }
    }

    private void GrantAssassinWardActions(EntityUid target)
    {
        var ids = AssassinWardActionIds;

        var existing = new HashSet<string>();
        if (TryComp<ActionsComponent>(target, out var actionsComp))
        {
            foreach (var actionUid in actionsComp.Actions)
            {
                if (Deleted(actionUid))
                    continue;
                if (MetaData(actionUid).EntityPrototype?.ID is { } existingId)
                    existing.Add(existingId);
            }
        }

        foreach (var id in ids)
        {
            if (!existing.Contains(id))
                _actions.AddAction(target, id);
        }
    }

    private void HandleAssassinGiveItem(EntityUid performer, StandAssassinGiveItemEvent args)
    {
        if (!TryResolve(performer, out var stand, out var master, out var owner, out var comp) || comp == null)
            return;

        if (!IsRequiem(comp) || !IsAssassinMasterOrWard(performer, stand, master))
            return;

        var item = args.Target;
        if (Deleted(item) || item == stand || item == performer || item == master)
            return;

        if (!HasComp<TransformComponent>(item))
            return;

        var recipient = comp.ProtectedTarget ?? master;
        if (Deleted(recipient))
            recipient = master;

        if (comp.DeliveryItem is { } oldItem && oldItem != item && !Deleted(oldItem))
            DropDeliveryItem(stand, comp);

        if (_container.TryGetContainingContainer((item, Transform(item), null), out var oldContainer))
            _container.Remove(item, oldContainer);

        var storage = _container.EnsureContainer<Container>(stand, StandDeliveryContainer);
        if (!_container.Insert(item, storage))
        {
            _popup.PopupEntity("The stand cannot carry this item.", performer, performer);
            return;
        }

        comp.DeliveryItem = item;
        comp.DeliveryRecipient = recipient;
        RevealHiddenStand(stand, comp, false);
        args.Handled = true;
        _popup.PopupEntity($"The stand takes {MetaData(item).EntityName} to deliver it.", performer, performer);
    }

    private void DropDeliveryItem(EntityUid stand, StandComponent comp)
    {
        if (comp.DeliveryItem is not { } item)
            return;

        comp.DeliveryItem = null;
        comp.DeliveryRecipient = null;

        if (Deleted(item))
            return;

        if (_container.TryGetContainer(stand, StandDeliveryContainer, out var cont))
            _container.Remove(item, cont);

        _transform.SetMapCoordinates(item, _transform.GetMapCoordinates(stand));
        Spawn("EffectGravityPulse", _transform.GetMapCoordinates(item));
    }

    private void DeliverAssassinItem(EntityUid stand, StandComponent comp)
    {
        if (comp.DeliveryItem is not { } item)
            return;

        var recipient = comp.DeliveryRecipient;
        comp.DeliveryItem = null;
        comp.DeliveryRecipient = null;
        if (Deleted(item))
            return;

        if (_container.TryGetContainer(stand, StandDeliveryContainer, out var cont))
            _container.Remove(item, cont);

        if (recipient is { } target && !Deleted(target))
        {
            if (_hands.TryPickupAnyHand(target, item, checkActionBlocker: false, animateUser: true))
            {
                _popup.PopupEntity($"The stand hands you {MetaData(item).EntityName}.", target, target);
                return;
            }

            _transform.SetMapCoordinates(item, _transform.GetMapCoordinates(target));
        }
        else
        {
            _transform.SetMapCoordinates(item, _transform.GetMapCoordinates(stand));
        }
    }

    private void HandleAssassinWardAttack(EntityUid performer, StandAssassinWardAttackEvent args)
    {
        if (!TryResolve(performer, out var stand, out var master, out _, out var comp) || comp == null)
            return;

        if (!IsRequiem(comp) || !IsAssassinMasterOrWard(performer, stand, master))
            return;

        var target = args.Target;
        if (Deleted(target) || target == master || target == stand || target == performer)
            return;

        if (!CanBeAssassinTarget(target))
            return;

        comp.OrderedTarget = target;
        comp.Target = target;
        comp.AiTarget = false;
        RevealHiddenStand(stand, comp, false);
        args.Handled = true;
        _popup.PopupEntity($"Ordered to attack: {MetaData(target).EntityName}", performer, performer);
    }

    private void HandleAssassinHeal(EntityUid performer, StandAssassinHealEvent args)
    {
        if (!TryResolve(performer, out var stand, out var master, out _, out var comp) || comp == null || Deleted(stand))
            return;

        if (!IsRequiem(comp) || !IsAssassinMasterOrWard(performer, stand, master))
            return;

        if (HasComp<DamageableComponent>(master))
            _damageable.ClearAllDamage(master);
        if (HasComp<DamageableComponent>(stand))
            _damageable.ClearAllDamage(stand);
        comp.Exhausted = false;
        comp.CurrentBlockHealth = comp.BlockHealth;
        if (comp.ArmorMax > 0f)
        {
            comp.Armor = comp.ArmorMax;
            comp.ArmorBrokenUntil = default;
            SyncAssassinArmorAlert(comp);
        }
        _audio.PlayPvs(AwakenSound, stand);
        args.Handled = true;
        _popup.PopupEntity("The master and the stand's armor are restored.", performer, performer);
    }

    private void HandleAssassinStunPulse(EntityUid performer, StandAssassinStunPulseEvent args)
    {
        if (!TryResolve(performer, out var stand, out var master, out _, out var comp) || comp == null || Deleted(stand))
            return;

        if (!IsRequiem(comp) || !IsAssassinMasterOrWard(performer, stand, master))
            return;

        RevealHiddenStand(stand, comp, false);
        var centerPos = _transform.GetMapCoordinates(stand);
        _audio.PlayPvs(SoundStrikeSound, stand);
        Spawn("EffectGravityPulse", centerPos);

        var ward = comp.ProtectedTarget;
        foreach (var ent in _lookup.GetEntitiesInRange(centerPos, 5f))
        {
            if (ent == stand || ent == master || ent == ward || Deleted(ent))
                continue;
            if (!HasComp<MobStateComponent>(ent) || _mobState.IsDead(ent))
                continue;
            if (_transform.GetMapCoordinates(ent).MapId != centerPos.MapId)
                continue;

            _stun.TryKnockdown(ent, TimeSpan.FromSeconds(5), refresh: true, autoStand: true, drop: true, force: true);
        }

        args.Handled = true;
        _popup.PopupEntity("A stunning pulse erupts from the stand!", performer, performer);
    }

    private void HandleAssassinHide(EntityUid performer, StandAssassinHideEvent args)
    {
        if (!TryResolve(performer, out var stand, out var master, out _, out var comp) || comp == null || Deleted(stand))
            return;

        if (!IsRequiem(comp) || !IsAssassinMasterOrWard(performer, stand, master))
            return;

        if (comp.HiddenInWard)
        {
            RevealHiddenStand(stand, comp, true);
            args.Handled = true;
            _popup.PopupEntity("The stand emerges.", performer, performer);
            return;
        }

        var ward = comp.ProtectedTarget ?? master;
        if (Deleted(ward) || ward == stand)
            return;

        var carrier = _container.EnsureContainer<Container>(ward, StandCarrierContainer);
        if (!_container.Insert(stand, carrier))
        {
            _popup.PopupEntity("The stand cannot hide in the carrier.", performer, performer);
            return;
        }

        comp.HoldPosition = false;
        comp.HiddenInWard = true;
        SetBlockTarget(stand, comp, ward);
        comp.AiAutoGuard = true;
        _audio.PlayPvs(AcquirMorphSound, stand);
        args.Handled = true;
        _popup.PopupEntity("The stand hides inside its carrier and keeps protecting them.", performer, performer);
    }

    private void RevealHiddenStand(EntityUid stand, StandComponent comp, bool clearGuard)
    {
        if (!comp.HiddenInWard)
            return;

        comp.HiddenInWard = false;

        if (!Deleted(stand))
        {
            if (_container.TryGetContainingContainer((stand, Transform(stand), null), out var cont))
                _container.Remove(stand, cont);

            var anchor = comp.ProtectedTarget is { } ward && !Deleted(ward) ? ward : comp.Master;
            if (!Deleted(anchor))
            {
                var pos = _transform.GetMapCoordinates(anchor);
                var rot = _transform.GetWorldRotation(anchor);
                _transform.SetMapCoordinates(stand, new MapCoordinates(pos.Position + rot.ToWorldVec() * 0.8f, pos.MapId));
                _transform.SetWorldRotation(stand, rot);
            }
        }

        if (clearGuard && comp.AiAutoGuard)
            ClearBlock(stand, comp);
        comp.AiAutoGuard = false;
    }

    private static readonly SoundPathSpecifier AcquirMorphSound = new("/Audio/Effects/chime.ogg");

    private void HandleAssassinBarrage(EntityUid performer, StandAssassinBarrageEvent args)
    {
        if (!TryResolve(performer, out var stand, out var master, out _, out var comp) || comp == null || Deleted(stand))
            return;

        if (!IsRequiem(comp) || !IsAssassinMasterOrWard(performer, stand, master))
            return;

        var target = args.Target;
        if (Deleted(target) || target == master || target == stand || target == performer)
            return;

        if (!CanBeAssassinTarget(target))
            return;

        if (!IsInStandReach(stand, master, target, 3f))
        {
            _popup.PopupEntity("The target is too far.", performer, performer);
            return;
        }

        RevealHiddenStand(stand, comp, false);
        FaceAndStrike(stand, target);

        var damage = new DamageSpecifier(_prototype.Index(BluntDamageType), 16);
        for (var i = 0; i < 3; i++)
        {
            if (Deleted(target) || !HasComp<DamageableComponent>(target))
                break;

            _damageable.TryChangeDamage(target, damage, true, origin: stand);
            if (_mobState.IsDead(target))
                break;
        }

        _audio.PlayPvs(BlockSound, stand);
        args.Handled = true;
        _popup.PopupEntity("A rapid flurry of blows strikes the enemy!", performer, performer);
    }

    private void HandleAssassinCancelRequiem(EntityUid performer, StandAssassinCancelRequiemEvent args)
    {
        if (!TryResolve(performer, out var stand, out var master, out var owner, out var comp) || comp == null || owner == null)
            return;

        if (!IsRequiem(comp))
            return;

        if (!IsAssassinMasterActor(performer, stand, master, comp))
        {
            _popup.PopupEntity("Only the master can pull out the arrow.", performer, performer);
            return;
        }

        if (comp.HiddenInWard)
            RevealHiddenStand(stand, comp, true);

        ClearAssassinArmorAlert(comp, owner);
        RevokeAssassinWard(master, owner, stand, comp);

        var pos = !Deleted(stand) ? _transform.GetMapCoordinates(stand) : _transform.GetMapCoordinates(master);
        var newStand = Spawn(AssassinProto, pos);
        var newComp = Comp<StandComponent>(newStand);
        newComp.Master = master;
        newComp.Kind = StandKind.Assassin;
        newComp.MoveSpeed = 8f;
        owner.Kind = StandKind.Assassin;
        owner.Awakened = false;
        owner.Stand = newStand;

        // Cancelling Requiem ends control: the mind returns to the body.
        if (comp.Controlled && comp.ControllerMind is { } mindId)
        {
            comp.Controlled = false;
            comp.ControllerMind = null;
            newComp.Controlled = false;
            newComp.ControllerMind = null;
            if (!Deleted(master))
                _mind.TransferTo(mindId, master, ghostCheckOverride: true);
        }

        if (!Deleted(stand))
        {
            RemoveAllActions(stand);
            QueueDel(stand);
        }

        Cleanup(comp, stand);
        RemoveStandActions(master);
        GrantActions(master, StandKind.Assassin);
        GrantActions(newStand, StandKind.Assassin);

        var arrow = Spawn("StandUpgradeArrow", _transform.GetMapCoordinates(master));
        if (!_hands.TryPickupAnyHand(master, arrow, checkActionBlocker: false, animateUser: true))
            _transform.SetMapCoordinates(arrow, _transform.GetMapCoordinates(master));

        _audio.PlayPvs(AwakenSound, master);
        args.Handled = true;
        _popup.PopupEntity("Requiem ends. The stand brings you the upgrade arrow.", master, master);
    }

    private void AwakenAssassin(EntityUid master, StandOwnerComponent owner)
    {
        if (owner.Kind != StandKind.Assassin)
            return;

        var oldStand = owner.Stand is { } s && !Deleted(s) ? s : (EntityUid?) null;
        StandComponent? oldComp = null;
        if (oldStand is { } check && TryComp<StandComponent>(check, out var sc))
            oldComp = sc;

        var pos = oldStand is { } os
            ? _transform.GetMapCoordinates(os)
            : _transform.GetMapCoordinates(master);

        // Requiem is not summoned on awakening. The owner must summon it with the stand action.
        owner.Kind = StandKind.AssassinRequiem;
        owner.Awakened = true;
        owner.Stand = null;
        owner.AssassinCooldownEnd = default;

        if (oldComp is { Controlled: true, ControllerMind: { } mindId })
        {
            oldComp.Controlled = false;
            oldComp.ControllerMind = null;
            if (!Deleted(master))
                _mind.TransferTo(mindId, master, ghostCheckOverride: true);
        }

        if (oldStand is { } old && !Deleted(old))
        {
            RemoveAllActions(old);
            QueueDel(old);
        }

        if (oldComp != null)
        {
            ClearAssassinArmorAlert(oldComp, owner);
            Cleanup(oldComp, oldStand);
        }

        RemoveStandActions(master);
        GrantActions(master, StandKind.AssassinRequiem);

        _audio.PlayPvs(AwakenSound, master);
        Spawn("WizardSmoke", pos);

        // Golden glow on the owner while the fog lasts.
        var glow = Spawn("StandAwakenGlow", _transform.GetMapCoordinates(master));
        _transform.SetParent(glow, master);

        _popup.PopupEntity("The assassin requiem awakens! Summon it to call it.", master, master);
    }

    // ---------------------------------------------------------------------
    // Requiem morph panel.
    // ---------------------------------------------------------------------

    private void HandleAssassinMorph(EntityUid performer, StandAssassinMorphEvent args)
    {
        if (!TryResolve(performer, out var stand, out var master, out _, out var comp) || comp == null || Deleted(stand))
            return;

        if (!IsRequiem(comp))
            return;

        if (!IsAssassinMasterActor(performer, stand, master, comp))
        {
            _popup.PopupEntity("Only the master can transform the stand.", performer, performer);
            return;
        }

        args.Handled = true;
        OpenMorphUi(stand, comp, performer);
    }

    private void OpenMorphUi(EntityUid stand, StandComponent comp, EntityUid actor)
    {
        _ui.SetUi(stand, StandMorphUiKey.Key, new InterfaceData("StandMorphBoundUserInterface", 100f, false));
        _ui.SetUiState(stand, StandMorphUiKey.Key, BuildMorphState(comp));
        _ui.TryOpenUi(stand, StandMorphUiKey.Key, actor);
    }

    private StandMorphUiState BuildMorphState(StandComponent comp)
    {
        var entries = GetMorphEntries();
        var currentSource = comp.MorphSource is { } source && !Deleted(source) ? GetNetEntity(source) : (NetEntity?) null;
        return new StandMorphUiState(comp.MorphProto, comp.MorphName, currentSource, comp.MorphProto != null, entries);
    }

    private List<StandMorphEntry> GetMorphEntries()
    {
        var entries = new List<StandMorphEntry>();
        var seen = new HashSet<EntityUid>();

        foreach (var session in _players.Sessions)
        {
            if (session.AttachedEntity is not { } body || Deleted(body) || !seen.Add(body))
                continue;

            if (!IsValidMorphSource(body))
                continue;

            var protoId = MetaData(body).EntityPrototype?.ID;
            if (string.IsNullOrEmpty(protoId))
                continue;

            entries.Add(new StandMorphEntry(protoId, MetaData(body).EntityName, GetNetEntity(body)));
        }

        entries.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        return entries;
    }

    private bool IsValidMorphSource(EntityUid source)
    {
        if (Deleted(source) || HasComp<StandComponent>(source))
            return false;

        if (!_players.TryGetSessionByEntity(source, out _))
            return false;

        if (_station.GetOwningStation(source) == null)
            return false;

        if (!HasComp<MobStateComponent>(source) || !HasComp<InventoryComponent>(source) || _mobState.IsDead(source))
            return false;

        return MetaData(source).EntityPrototype?.ID is { } protoId && !string.IsNullOrEmpty(protoId) &&
               _prototype.TryIndex<EntityPrototype>(protoId, out _);
    }

    private void OnMorphSelectMessage(EntityUid uid, StandComponent comp, StandMorphSelectMessage args)
    {
        if (args.Actor is not { Valid: true } actor || Deleted(actor))
            return;

        if (!IsRequiem(comp) || !IsAssassinMasterActor(actor, uid, comp.Master, comp))
            return;

        if (args.Source is not { } sourceNet || !TryGetEntity(sourceNet, out var sourceEntity) ||
            sourceEntity is not { } source || !IsValidMorphSource(source))
            return;

        var protoId = MetaData(source).EntityPrototype?.ID;
        if (string.IsNullOrEmpty(protoId))
            return;

        if (comp.MorphProto == protoId && comp.MorphSource == source)
        {
            ReturnRequiemForm(uid, comp);
            return;
        }

        MorphRequiemStand(uid, comp, protoId, source, MetaData(source).EntityName);
    }

    private void OnMorphReturnMessage(EntityUid uid, StandComponent comp, StandMorphReturnMessage args)
    {
        if (args.Actor is not { Valid: true } actor || Deleted(actor))
            return;

        if (!IsRequiem(comp) || !IsAssassinMasterActor(actor, uid, comp.Master, comp))
            return;

        ReturnRequiemForm(uid, comp);
    }

    private void MorphRequiemStand(EntityUid stand, StandComponent comp, string protoId, EntityUid source, string sourceName)
    {
        if (Deleted(stand))
            return;

        if (comp.HiddenInWard)
            RevealHiddenStand(stand, comp, true);

        var master = comp.Master;
        if (Deleted(master))
            return;

        DropDeliveryItem(stand, comp);

        // The stand stays a stand. A visual-only copy of the chosen creature imitates its race.
        ClearMorphVisual(comp);
        var pos = _transform.GetMapCoordinates(stand);
        var rot = _transform.GetWorldRotation(stand);
        var visual = Spawn(protoId, pos, rotation: rot);
        MakeMorphVisual(visual, stand);
        CopyPhantomClothing(source, visual, comp);
        CopyMorphAppearance(source, visual);

        comp.MorphVisual = visual;
        comp.MorphProto = protoId;
        comp.MorphSource = source;
        comp.MorphName = sourceName;
        SetStandHidden(stand, true);

        Spawn("WizardSmoke", pos);
        _audio.PlayPvs(AwakenSound, stand);
        _popup.PopupEntity($"The stand imitates {sourceName}!", master, master);
        OpenMorphUi(stand, comp, comp.Controlled ? stand : master);
    }

    private void MakeMorphVisual(EntityUid visual, EntityUid stand)
    {
        RemComp<PhysicsComponent>(visual);
        RemComp<MobStateComponent>(visual);
        RemComp<DamageableComponent>(visual);

        var vis = EnsureComp<StandMorphVisualComponent>(visual);
        vis.Stand = stand;
    }

    private void SetStandHidden(EntityUid stand, bool hidden)
    {
        if (Deleted(stand))
            return;

        var stealth = EnsureComp<StealthComponent>(stand);
        _stealth.SetVisibility(stand, hidden ? -1f : 1f, stealth);
        _stealth.SetEnabled(stand, hidden, stealth);
    }

    private void ClearMorphVisual(StandComponent comp)
    {
        ClearPhantomClothing(comp.MorphVisual, comp);

        if (comp.MorphVisual is { } visual)
        {
            if (!Deleted(visual))
                QueueDel(visual);
            comp.MorphVisual = null;
        }
    }

    private void ReturnRequiemForm(EntityUid stand, StandComponent comp)
    {
        if (comp.MorphProto == null)
        {
            _popup.PopupEntity("The stand is already in its stand form.", comp.Master, comp.Master);
            return;
        }

        if (Deleted(stand) || Deleted(comp.Master))
            return;

        if (comp.HiddenInWard)
            RevealHiddenStand(stand, comp, true);

        var master = comp.Master;
        ClearMorphVisual(comp);
        comp.MorphProto = null;
        comp.MorphSource = null;
        comp.MorphName = null;
        SetStandHidden(stand, false);

        var pos = _transform.GetMapCoordinates(stand);
        Spawn("WizardSmoke", pos);
        _audio.PlayPvs(AwakenSound, stand);
        _popup.PopupEntity("The stand returns to its requiem form.", master, master);
        OpenMorphUi(stand, comp, comp.Controlled ? stand : master);
    }

    private void CopyRequiemState(StandComponent from, StandComponent to, EntityUid master)
    {
        to.Master = master;
        to.Kind = StandKind.AssassinRequiem;
        to.MaxRange = 0f;
        to.ViewRange = from.ViewRange;
        to.MoveSpeed = 7f;
        to.MeleeDamage = from.MeleeDamage;
        to.DamageResistance = from.DamageResistance;
        to.ArmorMax = from.ArmorMax;
        to.Armor = from.Armor;
        to.ArmorBrokenUntil = from.ArmorBrokenUntil;
        to.ProtectedTarget = from.ProtectedTarget;
        to.OrderedTarget = from.OrderedTarget;
        to.Target = from.Target;
        to.AiTarget = from.AiTarget;
        to.LastThreat = from.LastThreat;
        to.LastThreatEnd = from.LastThreatEnd;
        to.BlockHealth = from.BlockHealth;
        to.CurrentBlockHealth = from.CurrentBlockHealth;
        to.AiNextScan = from.AiNextScan;
        to.RageEnd = from.RageEnd;
        to.HoldPosition = from.HoldPosition;
        to.MorphProto = from.MorphProto;
        to.MorphSource = from.MorphSource;
        to.MorphName = from.MorphName;
    }

    // ---------------------------------------------------------------------
    // Phantom clothing copied from the selected station player.
    // ---------------------------------------------------------------------

    private void CopyMorphAppearance(EntityUid source, EntityUid target)
    {
        if (Deleted(source) || Deleted(target))
            return;

        _visualBody.CopyAppearanceFrom(source, target);
        _humanoidProfile.CopyProfileTo(source, target);
    }

    private void CopyPhantomClothing(EntityUid source, EntityUid target, StandComponent targetComp)
    {
        ClearPhantomClothing(target, targetComp);

        if (Deleted(source) || Deleted(target))
            return;

        if (!TryComp<InventoryComponent>(source, out var sourceInventory) ||
            !TryComp<InventoryComponent>(target, out var targetInventory))
            return;

        var items = new List<(string ProtoId, string Slot)>();
        var slots = _inventory.GetSlotEnumerator((source, sourceInventory));
        while (slots.NextItem(out var item, out var slot))
        {
            if (Deleted(item) || HasComp<AttachedClothingComponent>(item) || !HasComp<ClothingComponent>(item))
                continue;

            var protoId = MetaData(item).EntityPrototype?.ID;
            if (string.IsNullOrEmpty(protoId) || !_prototype.TryIndex<EntityPrototype>(protoId, out _))
                continue;

            items.Add((protoId, slot.Name));
        }

        foreach (var (protoId, slotName) in items)
        {
            if (!_inventory.TryGetSlotContainer(target, slotName, out var slotContainer, out _, targetInventory))
                continue;

            if (slotContainer.ContainedEntity != null)
                continue;

            var phantom = Spawn(protoId, _transform.GetMapCoordinates(target));
            EnsureComp<StandPhantomClothingComponent>(phantom);

            if (!_inventory.TryEquip(target, phantom, slotName, silent: true, force: true, inventory: targetInventory))
            {
                QueueDel(phantom);
                continue;
            }

            MakeClothingPhantom(phantom);
            targetComp.PhantomClothing.Add(phantom);
        }
    }

    private void MakeClothingPhantom(EntityUid item)
    {
        RemComp<ItemComponent>(item);
        RemComp<StorageComponent>(item);
        RemComp<ArmorComponent>(item);
        RemComp<ClothingSpeedModifierComponent>(item);
    }

    private void ClearPhantomClothing(EntityUid? stand, StandComponent? comp)
    {
        if (comp != null)
        {
            foreach (var item in comp.PhantomClothing)
            {
                if (Deleted(item))
                    continue;

                if (_container.TryGetContainingContainer((item, Transform(item), null), out var containing))
                    _container.Remove(item, containing);

                QueueDel(item);
            }

            comp.PhantomClothing.Clear();
        }

        if (stand is not { } standUid || Deleted(standUid) || !TryComp<InventoryComponent>(standUid, out var inventory))
            return;

        foreach (var slot in inventory.Containers)
        {
            if (slot.ContainedEntity is not { } item || !HasComp<StandPhantomClothingComponent>(item))
                continue;

            _container.Remove(item, slot);
            QueueDel(item);
        }
    }

    private void OnPhantomClothingUnequipAttempt(EntityUid uid, StandPhantomClothingComponent comp, BeingUnequippedAttemptEvent args)
    {
        args.Cancel();
    }

    // ---------------------------------------------------------------------
    // Threat registration and AI.
    // ---------------------------------------------------------------------

    private void OnAssassinOwnerDamaged(EntityUid uid, StandOwnerComponent owner, ref BeforeDamageChangedEvent args)
    {
        if (owner.Kind is not (StandKind.Assassin or StandKind.AssassinRequiem))
            return;

        if (owner.Stand is not { } stand || Deleted(stand) || !TryComp<StandComponent>(stand, out var comp))
            return;

        RegisterAssassinThreat(stand, comp, args.Origin);
    }

    private void OnAssassinWardDamaged(EntityUid uid, StandAppointedOwnerComponent appointed, ref BeforeDamageChangedEvent args)
    {
        if (Deleted(appointed.Master) || !TryComp<StandOwnerComponent>(appointed.Master, out var owner))
            return;

        if (owner.AssassinProtected != uid || owner.Stand is not { } stand || Deleted(stand) ||
            !TryComp<StandComponent>(stand, out var comp) || !IsRequiem(comp))
            return;

        var attacker = ResolveAssassinAttacker(args.Origin);
        if (attacker == comp.Master)
            return;

        RegisterAssassinThreat(stand, comp, args.Origin);
    }

    private EntityUid? ResolveAssassinAttacker(EntityUid? origin)
    {
        if (origin is not { } originUid || Deleted(originUid))
            return null;

        if (TryComp<ProjectileComponent>(originUid, out var projectile) &&
            projectile.Shooter is { } shooter && !Deleted(shooter))
            return shooter;

        return originUid;
    }

    private EntityUid GetAssassinProtected(StandComponent comp)
    {
        if (comp.ProtectedTarget is { } target && !Deleted(target))
            return target;

        if (!Deleted(comp.Master) && TryComp<StandOwnerComponent>(comp.Master, out var owner) &&
            owner.AssassinProtected is { } ownerTarget && !Deleted(ownerTarget))
            return ownerTarget;

        return comp.Master;
    }

    private void RegisterAssassinThreat(EntityUid stand, StandComponent comp, EntityUid? origin)
    {
        if (Deleted(stand) || !IsAssassinKind(comp) || comp.Exhausted || comp.Controlled || comp.HoldPosition)
            return;

        var attacker = ResolveAssassinAttacker(origin);
        if (attacker is not { } attackerUid || attackerUid == stand || attackerUid == comp.Master)
            return;

        if (IsRequiem(comp))
        {
            var ward = GetAssassinProtected(comp);
            if (attackerUid == ward)
                return;
        }

        if (!HasComp<MobStateComponent>(attackerUid) || _mobState.IsDead(attackerUid))
            return;

        comp.LastThreat = attackerUid;
        comp.LastThreatEnd = _timing.CurTime + TimeSpan.FromSeconds(12);

        // A hidden stand is revealed on the next AI tick, after the current damage event is resolved.
        if (comp.OrderedTarget == null && comp.Target != attackerUid)
        {
            comp.Target = attackerUid;
            comp.AiTarget = true;
        }
    }

    private void UpdateAssassinAi(EntityUid uid, StandComponent comp, TimeSpan curTime, float frameTime)
    {
        if (Deleted(uid) || Deleted(comp.Master) || comp.Exhausted)
            return;

        if (!IsAssassinKind(comp))
            return;

        // The stand holds its position and ignores everything except a direct attack order.
        if (comp.HoldPosition)
        {
            comp.Target = null;
            comp.AiTarget = false;
            comp.LastThreat = null;

            if (comp.OrderedTarget is { } holdOrder)
            {
                if (Deleted(holdOrder) || holdOrder == comp.Master || !CanBeAssassinTarget(holdOrder))
                {
                    comp.OrderedTarget = null;
                    StopStandMovement(uid);
                }
                else
                {
                    Chase(uid, comp, holdOrder, frameTime);
                }
            }
            else
            {
                StopStandMovement(uid);
            }

            return;
        }

        if (comp.OrderedTarget is { } ordered)
        {
            if (Deleted(ordered) || ordered == comp.Master || !CanBeAssassinTarget(ordered))
            {
                comp.OrderedTarget = null;
                if (comp.Target == ordered)
                    comp.Target = null;
                comp.AiTarget = false;
            }
        }

        if (comp.Target is { } oldTarget)
        {
            if (Deleted(oldTarget) || oldTarget == comp.Master || !CanBeAssassinTarget(oldTarget) ||
                (IsRequiem(comp) && oldTarget == GetAssassinProtected(comp)))
            {
                comp.Target = null;
                comp.AiTarget = false;
            }
        }

        if (comp.LastThreat is { } oldThreat &&
            (Deleted(oldThreat) || curTime >= comp.LastThreatEnd || oldThreat == comp.Master ||
             (IsRequiem(comp) && oldThreat == GetAssassinProtected(comp))))
        {
            comp.LastThreat = null;
        }

        // The requiem stand hides inside its carrier and only emerges for combat.
        if (IsRequiem(comp) && comp.HiddenInWard)
        {
            var carrier = comp.ProtectedTarget is { } hiddenWard && !Deleted(hiddenWard) ? hiddenWard : comp.Master;
            if (Deleted(carrier))
            {
                RevealHiddenStand(uid, comp, true);
            }
            else if (comp.OrderedTarget is { } hiddenOrder && !Deleted(hiddenOrder))
            {
                RevealHiddenStand(uid, comp, true);
            }
            else if (curTime >= comp.AiNextScan)
            {
                comp.AiNextScan = curTime + TimeSpan.FromSeconds(0.4);
                if (comp.LastThreat != null || TryFindAssassinThreat(carrier, uid, comp, 3.5f, out _))
                    RevealHiddenStand(uid, comp, true);
            }

            if (comp.HiddenInWard)
            {
                StopStandMovement(uid);
                return;
            }
        }

        // The normal assassin goes berserk and attacks everyone except its master.
        if (comp.Kind == StandKind.Assassin && curTime < comp.RageEnd)
        {
            if (!TryFindRageTarget(uid, comp, out var rageTarget))
            {
                FollowAssassinAnchor(uid, comp, comp.Master, frameTime, true);
                return;
            }

            comp.Target = rageTarget;
            comp.AiTarget = true;
            Chase(uid, comp, rageTarget, frameTime);
            return;
        }

        // Guard mode: the stand stays near the guarded entity and hits targets in reach.
        if (comp.BlockTarget is { } blockTarget && !Deleted(blockTarget) && !_mobState.IsDead(blockTarget))
        {
            if (comp.Target is { } guardedTarget && !Deleted(guardedTarget) &&
                IsWithinMapRange(uid, guardedTarget, 1.8f))
            {
                TryStandMelee(uid, comp, guardedTarget);
            }
            return;
        }

        // Deliver a carried item to the protected target.
        if (IsRequiem(comp) && comp.DeliveryItem is { } delivery)
        {
            if (Deleted(delivery))
            {
                comp.DeliveryItem = null;
                comp.DeliveryRecipient = null;
            }
            else
            {
                var recipient = comp.DeliveryRecipient;
                if (recipient is not { } recipientUid || Deleted(recipientUid))
                {
                    DropDeliveryItem(uid, comp);
                }
                else
                {
                    DeliverAssassinItem(uid, comp);
                }
            }
        }

        EntityUid? target = null;

        if (comp.OrderedTarget is { } commanded && !Deleted(commanded) && CanBeAssassinTarget(commanded))
            target = commanded;
        else if (comp.LastThreat is { } threat && !Deleted(threat))
            target = threat;
        else if (IsRequiem(comp))
        {
            var anchor = GetAssassinProtected(comp);
            if (comp.Target is { } existing && !Deleted(existing))
                target = existing;
            else if (curTime >= comp.AiNextScan)
            {
                comp.AiNextScan = curTime + TimeSpan.FromSeconds(0.4);
                if (TryFindAssassinThreat(anchor, uid, comp, 8f, out var found))
                {
                    comp.Target = found;
                    comp.AiTarget = true;
                    target = found;
                }
            }
        }
        else
        {
            if (comp.Target is { } existing && !Deleted(existing))
                target = existing;
            else if (curTime >= comp.AiNextScan)
            {
                comp.AiNextScan = curTime + TimeSpan.FromSeconds(0.4);
                if (TryFindAssassinThreat(comp.Master, uid, comp, 9f, out var found))
                {
                    comp.Target = found;
                    comp.AiTarget = true;
                    target = found;
                }
            }
        }

        if (target is { } chaseTarget)
        {
            Chase(uid, comp, chaseTarget, frameTime);
            return;
        }

        if (comp.AiTarget)
            comp.Target = null;

        var follow = IsRequiem(comp) ? GetAssassinProtected(comp) : comp.Master;
        FollowAssassinAnchor(uid, comp, follow, frameTime, false);
    }

    private bool TryFindRageTarget(EntityUid uid, StandComponent comp, out EntityUid threat)
    {
        threat = default;
        var standPos = _transform.GetMapCoordinates(uid);
        var bestDistance = float.MaxValue;

        foreach (var ent in _lookup.GetEntitiesInRange(standPos, 12f))
        {
            if (ent == uid || ent == comp.Master || Deleted(ent))
                continue;
            if (!HasComp<MobStateComponent>(ent) || !HasComp<DamageableComponent>(ent) || _mobState.IsDead(ent))
                continue;

            var pos = _transform.GetMapCoordinates(ent);
            if (pos.MapId != standPos.MapId)
                continue;

            var dist = (pos.Position - standPos.Position).LengthSquared();
            if (dist < bestDistance)
            {
                bestDistance = dist;
                threat = ent;
            }
        }

        return bestDistance < float.MaxValue;
    }

    private bool TryFindAssassinThreat(EntityUid anchor, EntityUid uid, StandComponent comp, float range, out EntityUid threat)
    {
        threat = default;
        if (Deleted(anchor))
            return false;

        var anchorPos = _transform.GetMapCoordinates(anchor);
        var bestDistance = float.MaxValue;
        var ward = IsRequiem(comp) ? GetAssassinProtected(comp) : EntityUid.Invalid;

        foreach (var ent in _lookup.GetEntitiesInRange(anchorPos, range))
        {
            if (ent == uid || ent == anchor || ent == comp.Master || ent == ward || Deleted(ent))
                continue;

            if (!HasComp<MobStateComponent>(ent) || !HasComp<DamageableComponent>(ent) || _mobState.IsDead(ent))
                continue;

            if (!TryComp<NpcFactionMemberComponent>(ent, out var member))
                continue;

            if (!IsHostileToOwner(anchor, member))
                continue;

            var entPos = _transform.GetMapCoordinates(ent);
            if (entPos.MapId != anchorPos.MapId)
                continue;

            var distance = (entPos.Position - anchorPos.Position).LengthSquared();
            if (distance < bestDistance)
            {
                bestDistance = distance;
                threat = ent;
            }
        }

        return bestDistance < float.MaxValue;
    }

    private bool IsHostileToOwner(EntityUid owner, NpcFactionMemberComponent member)
    {
        var ownerFaction = CrewFaction;
        if (TryComp<NpcFactionMemberComponent>(owner, out var ownerMember))
        {
            foreach (var faction in ownerMember.Factions)
            {
                ownerFaction = faction;
                break;
            }
        }

        foreach (var faction in member.Factions)
        {
            if (faction == ownerFaction)
                return false;

            if (_prototype.Index(faction).Hostile.Contains(ownerFaction))
                return true;
        }

        return false;
    }

    private bool IsWithinMapRange(EntityUid a, EntityUid b, float range)
    {
        if (Deleted(a) || Deleted(b))
            return false;

        var aPos = _transform.GetMapCoordinates(a);
        var bPos = _transform.GetMapCoordinates(b);
        return aPos.MapId == bPos.MapId && (aPos.Position - bPos.Position).LengthSquared() <= range * range;
    }

    private void SetStandVelocity(EntityUid uid, Vector2 velocity)
    {
        if (Deleted(uid) || !TryComp<PhysicsComponent>(uid, out var physics))
            return;

        _physics.SetLinearVelocity(uid, velocity, body: physics);
    }

    private void StopStandMovement(EntityUid uid)
    {
        SetStandVelocity(uid, Vector2.Zero);
    }

    private void MoveStandToward(EntityUid uid, StandComponent comp, MapCoordinates targetPos, float frameTime)
    {
        var standPos = _transform.GetMapCoordinates(uid);
        if (standPos.MapId != targetPos.MapId)
            return;

        var delta = targetPos.Position - standPos.Position;
        var dist = delta.Length();
        if (dist <= 0.05f)
        {
            StopStandMovement(uid);
            return;
        }

        _transform.SetWorldRotation(uid, delta.ToWorldAngle());
        var dir = delta / dist;
        var speed = MathF.Min(comp.MoveSpeed, dist * 6f);

        if (comp.Kind == StandKind.Assassin && comp.MaxRange > 0f && !Deleted(comp.Master))
        {
            var masterPos = _transform.GetMapCoordinates(comp.Master);
            if (masterPos.MapId == standPos.MapId)
            {
                var ahead = standPos.Position + dir * (speed * 0.25f);
                var toMaster = ahead - masterPos.Position;
                if (toMaster.Length() > comp.MaxRange)
                {
                    StopStandMovement(uid);
                    return;
                }
            }
        }

        SetStandVelocity(uid, dir * speed);
    }

    private void FollowAssassinAnchor(EntityUid uid, StandComponent comp, EntityUid anchor, float frameTime, bool behind)
    {
        if (Deleted(anchor))
            return;

        var anchorPos = _transform.GetMapCoordinates(anchor);
        var standPos = _transform.GetMapCoordinates(uid);
        if (anchorPos.MapId != standPos.MapId)
            return;

        var anchorRot = _transform.GetWorldRotation(anchor);
        var forward = anchorRot.ToWorldVec();
        var side = new Vector2(-forward.Y, forward.X);
        var desired = behind
            ? anchorPos.Position - forward * 0.35f - side * 1.0f
            : anchorPos.Position - forward * 0.25f + side * 0.9f;

        var delta = desired - standPos.Position;
        var dist = delta.Length();
        if (dist <= 0.12f)
        {
            StopStandMovement(uid);
            _transform.SetWorldRotation(uid, anchorRot);
            return;
        }

        var speed = MathF.Min(comp.MoveSpeed, dist * 6f);
        SetStandVelocity(uid, delta / dist * speed);
        _transform.SetWorldRotation(uid, dist > 0.3f ? delta.ToWorldAngle() : anchorRot);
    }

    private void Chase(EntityUid uid, StandComponent comp, EntityUid target, float frameTime)
    {
        var standPos = _transform.GetMapCoordinates(uid);
        var targetPos = _transform.GetMapCoordinates(target);

        if (standPos.MapId != targetPos.MapId)
        {
            StopStandMovement(uid);
            return;
        }

        if (Deleted(comp.Master))
        {
            StopStandMovement(uid);
            return;
        }

        var delta = targetPos.Position - standPos.Position;
        var dist = delta.Length();

        if (dist > 0.01f)
            _transform.SetWorldRotation(uid, delta.ToWorldAngle());

        if (dist <= 0.85f)
        {
            StopStandMovement(uid);
        }
        else
        {
            var dir = delta / dist;
            var speed = MathF.Min(comp.MoveSpeed, (dist - 0.8f) * 6f);

            if (comp.MaxRange > 0f)
            {
                var masterPos = _transform.GetMapCoordinates(comp.Master);
                if (masterPos.MapId == standPos.MapId)
                {
                    var ahead = standPos.Position + dir * (speed * 0.25f);
                    var toMaster = ahead - masterPos.Position;
                    if (toMaster.Length() > comp.MaxRange)
                        speed = 0f;
                }
            }

            SetStandVelocity(uid, dir * speed);
        }

        if (dist <= 1.2f)
            TryStandMelee(uid, comp, target);
    }

    private void TryStandMelee(EntityUid uid, StandComponent comp, EntityUid target)
    {
        if (Deleted(uid) || Deleted(target) || comp.Exhausted || comp.HiddenInWard)
            return;

        if (!_melee.TryGetWeapon(uid, out var weaponUid, out var weapon))
            return;

        if (_timing.CurTime < weapon.NextAttack)
            return;

        if (_mobState.IsDead(target) || !IsWithinMapRange(uid, target, weapon.Range + 0.15f))
            return;

        if (TryComp<CombatModeComponent>(uid, out var combatMode) && !combatMode.IsInCombatMode)
            _combat.SetInCombatMode(uid, true, combatMode);

        _melee.AttemptLightAttack(uid, weaponUid, weapon, target);
    }

    // ---------------------------------------------------------------------
    // Cleanup hooks.
    // ---------------------------------------------------------------------

    private void ReleaseAssassinState(StandComponent comp, EntityUid? stand = null)
    {
        ClearPhantomClothing(stand, comp);

        if (comp.HiddenInWard && stand is { } hiddenStand && !Deleted(hiddenStand))
            RevealHiddenStand(hiddenStand, comp, true);

        if (comp.DeliveryItem is { } item && !Deleted(item) && stand is { } dropStand && !Deleted(dropStand))
            DropDeliveryItem(dropStand, comp);

        comp.HiddenInWard = false;
        comp.DeliveryItem = null;
        comp.DeliveryRecipient = null;
        comp.OrderedTarget = null;
        comp.ProtectedTarget = null;
        comp.LastThreat = null;
        comp.RageEnd = default;

        if (!Deleted(comp.Master) && TryComp<StandOwnerComponent>(comp.Master, out var alertOwner) &&
            _timing.CurTime >= comp.ArmorBrokenUntil)
        {
            ClearAssassinArmorAlert(comp, alertOwner);
        }
    }

    // ---------------------------------------------------------------------
    // Iron chestplate armor (The assassin requiem).
    // ---------------------------------------------------------------------

    private void HandleAssassinArmorDamage(EntityUid uid, StandComponent comp, ref BeforeDamageChangedEvent args)
    {
        if (args.Cancelled || args.Damage.Empty)
            return;

        RegisterAssassinThreat(uid, comp, args.Origin);

        if (comp.ArmorMax <= 0f)
        {
            if (comp.DamageResistance > 0f)
                args.Damage = args.Damage * (1f - comp.DamageResistance);
            return;
        }

        if (comp.Armor <= 0f)
        {
            args.Cancelled = true;
            return;
        }

        var total = args.Damage.GetTotal().Float();
        if (total <= 0f)
            return;

        comp.Armor = MathF.Max(0f, comp.Armor - total);
        args.Cancelled = true;
        _audio.PlayPvs(BlockSound, uid);
        SyncAssassinArmorAlert(comp);

        if (comp.Armor <= 0f)
            BreakAssassinArmor(uid, comp);
    }

    private void BreakAssassinArmor(EntityUid stand, StandComponent comp)
    {
        var now = _timing.CurTime;
        comp.Armor = 0f;
        comp.ArmorBrokenUntil = now + TimeSpan.FromSeconds(30);

        var master = comp.Master;
        if (Deleted(master))
        {
            if (!Deleted(stand))
                QueueDel(stand);
            return;
        }

        ShowArmorAlert(master, 4);
        if (!TryComp<StandOwnerComponent>(master, out var owner))
        {
            if (!Deleted(stand))
                QueueDel(stand);
            return;
        }

        owner.AssassinCooldownEnd = comp.ArmorBrokenUntil;

        if (owner.AssassinProtected is { } ward && ward != master && !Deleted(ward))
        {
            ShowArmorAlert(ward, 4);
            _popup.PopupEntity("The stand's iron chestplate breaks! The stand is disabled for 30 seconds.", ward, ward);
        }

        _audio.PlayPvs(BlockSound, stand);
        _popup.PopupEntity("The iron chestplate breaks! The stand is disabled for 30 seconds.", master, master);

        if (owner.Stand == stand)
            DespawnStand(stand, comp, owner, false);
        else if (!Deleted(stand))
            QueueDel(stand);
    }

    private void UpdateAssassinTimers(TimeSpan curTime)
    {
        var query = EntityQueryEnumerator<StandOwnerComponent>();
        while (query.MoveNext(out var uid, out var owner))
        {
            if (Deleted(uid) || owner.AssassinCooldownEnd == default || curTime < owner.AssassinCooldownEnd)
                continue;

            owner.AssassinCooldownEnd = default;
            if (owner.Stand is { } stand && !Deleted(stand))
                continue;

            if (HasComp<AlertsComponent>(uid))
                _alerts.ClearAlert(uid, StandArmorAlert);
            if (owner.AssassinProtected is { } ward && ward != uid && !Deleted(ward) && HasComp<AlertsComponent>(ward))
                _alerts.ClearAlert(ward, StandArmorAlert);
        }
    }

    private static short GetAssassinArmorSeverity(float armor, float max)
    {
        if (armor <= 0f)
            return 4;
        var ratio = armor / max;
        if (ratio > 0.8f)
            return 0;
        if (ratio > 0.6f)
            return 1;
        if (ratio > 0.4f)
            return 2;
        return 3;
    }

    private void SyncAssassinArmorAlert(StandComponent comp)
    {
        if (comp.ArmorMax <= 0f || Deleted(comp.Master))
            return;

        var severity = GetAssassinArmorSeverity(comp.Armor, comp.ArmorMax);
        ShowArmorAlert(comp.Master, severity);
        if (TryComp<StandOwnerComponent>(comp.Master, out var owner) &&
            owner.AssassinProtected is { } ward && ward != comp.Master && !Deleted(ward))
        {
            ShowArmorAlert(ward, severity);
        }
    }

    private void ShowArmorAlert(EntityUid target, short severity)
    {
        if (Deleted(target))
            return;
        EnsureComp<AlertsComponent>(target);
        _alerts.ShowAlert(target, StandArmorAlert, severity);
    }

    private void ClearAssassinArmorAlert(StandComponent comp, StandOwnerComponent? owner = null)
    {
        if (!Deleted(comp.Master) && HasComp<AlertsComponent>(comp.Master))
            _alerts.ClearAlert(comp.Master, StandArmorAlert);
        if (owner?.AssassinProtected is { } ward && ward != comp.Master && !Deleted(ward) &&
            HasComp<AlertsComponent>(ward))
        {
            _alerts.ClearAlert(ward, StandArmorAlert);
        }
    }

    private void CleanupAssassin(StandComponent comp, EntityUid? stand = null)
    {
        ClearMorphVisual(comp);
        ClearPhantomClothing(stand, comp);

        if (comp.HiddenInWard && stand is { } hiddenStand && !Deleted(hiddenStand))
            RevealHiddenStand(hiddenStand, comp, true);
    }
}
