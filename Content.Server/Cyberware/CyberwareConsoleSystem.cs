using Content.Shared.Buckle.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Cyberware;
using Content.Shared.Cyberware.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Mobs.Systems;
using Content.Shared.DoAfter;
using Content.Shared.Emag.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Robust.Server.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.IoC;

namespace Content.Server.Cyberware;

/// <summary>
/// Ripperdoc terminal: patient checks, implant source selection, install and extract.
/// </summary>
public sealed partial class CyberwareConsoleSystem : EntitySystem
{
    [Dependency] private SharedCyberwareSystem _cyberware = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private DamageableSystem _damageable = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CyberwareConsoleComponent, CyberwareInstallDoAfterEvent>(OnInstallDoAfter);
        SubscribeLocalEvent<CyberwareConsoleComponent, CyberwareExtractDoAfterEvent>(OnExtractDoAfter);
        SubscribeLocalEvent<CyberwareConsoleComponent, StrappedEvent>(OnStrapped);
        SubscribeLocalEvent<CyberwareConsoleComponent, UnstrappedEvent>(OnUnstrapped);
        SubscribeLocalEvent<CyberwareConsoleComponent, InteractUsingEvent>(OnInteractUsing);

        Subs.BuiEvents<CyberwareConsoleComponent>(CyberwareConsoleUiKey.Key, subs =>
        {
            subs.Event<BoundUIOpenedEvent>(OnOpened);
            subs.Event<BoundUIClosedEvent>(OnClosed);
            subs.Event<CyberwareSelectSourceMessage>(OnSelectSource);
            subs.Event<CyberwareInstallMessage>(OnInstall);
            subs.Event<CyberwareExtractMessage>(OnExtract);
            subs.Event<CyberwareEjectSlotMessage>(OnEjectSlot);
        });
    }

    /// <summary>
    /// A patient strapped to the table gets the terminal opened for them.
    /// </summary>
    private void OnStrapped(Entity<CyberwareConsoleComponent> ent, ref StrappedEvent args)
    {
        var patient = args.Buckle.Owner;

        if (!HasComp<CyberwareContainerComponent>(patient))
            return;

        if (!_cyberware.HasConsoleAccess(patient, ent.Owner, ent.Comp))
            return;

        _ui.TryOpenUi(ent.Owner, CyberwareConsoleUiKey.Key, patient);
    }

    /// <summary>
    /// Standing up closes the terminal for that patient.
    /// </summary>
    private void OnUnstrapped(Entity<CyberwareConsoleComponent> ent, ref UnstrappedEvent args)
    {
        _ui.CloseUi(ent.Owner, CyberwareConsoleUiKey.Key, args.Buckle.Owner);
    }

    /// <summary>
    /// Clicking the table with an implant in hand loads it into the device slot.
    /// </summary>
    private void OnInteractUsing(Entity<CyberwareConsoleComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !HasComp<CyberImplantComponent>(args.Used))
            return;

        if (!_itemSlots.TryGetSlot(ent.Owner, CyberwareConsoleComponent.ImplantSlotId, out var slot)
            || slot.HasItem)
            return;

        if (!_itemSlots.TryInsertFromHand(ent.Owner, slot, args.User))
            return;

        args.Handled = true;
        UpdateUi(ent);
    }

    private void OnEjectSlot(Entity<CyberwareConsoleComponent> ent, ref CyberwareEjectSlotMessage args)
    {
        if (!_itemSlots.TryGetSlot(ent.Owner, CyberwareConsoleComponent.ImplantSlotId, out var slot)
            || !slot.HasItem)
        {
            _popup.PopupEntity(Loc.GetString("cyberware-console-slot-empty"), ent, args.Actor);
            return;
        }

        if (!_itemSlots.TryEjectToHands(ent.Owner, slot, args.Actor))
            return;

        UpdateUi(ent);
    }

    private void OnOpened(Entity<CyberwareConsoleComponent> ent, ref BoundUIOpenedEvent args)
    {
        ent.Comp.CurrentUser = args.Actor;
        UpdateUi(ent);
    }

    private void OnClosed(Entity<CyberwareConsoleComponent> ent, ref BoundUIClosedEvent args)
    {
        if (_ui.IsUiOpen(ent.Owner, CyberwareConsoleUiKey.Key))
            return;

        ent.Comp.CurrentUser = null;
    }

    private void OnSelectSource(Entity<CyberwareConsoleComponent> ent, ref CyberwareSelectSourceMessage args)
    {
        ent.Comp.SelectedSource = args.Source;
        UpdateUi(ent);
    }

    private void OnInstall(Entity<CyberwareConsoleComponent> ent, ref CyberwareInstallMessage args)
    {
        if (!TryGetPatient(ent.Owner, out var patient))
        {
            _popup.PopupEntity(Loc.GetString("cyberware-console-no-patient"), ent, args.Actor);
            return;
        }

        if (!TryGetSourceImplant(ent, args.Actor, out var implant, out var implantComp))
        {
            _popup.PopupEntity(Loc.GetString("cyberware-console-no-implant"), ent, args.Actor);
            return;
        }

        if (!_cyberware.CanHandleImplant(ent.Comp, implantComp))
        {
            _popup.PopupEntity(Loc.GetString("cyberware-console-wrong-implant"), ent, args.Actor);
            return;
        }

        if (!_cyberware.CanInsertImplant(patient, implant, out var reason))
        {
            _popup.PopupEntity(Loc.GetString(reason), ent, args.Actor);
            return;
        }

        var doAfterEvent = new CyberwareInstallDoAfterEvent(
            GetNetEntity(ent.Owner),
            GetNetEntity(patient),
            GetNetEntity(implant),
            implantComp.SlotZone);

        var doAfter = new DoAfterArgs(EntityManager, args.Actor, ent.Comp.InstallTime, doAfterEvent,
            eventTarget: ent.Owner, target: patient)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
        };

        _doAfter.TryStartDoAfter(doAfter);
    }

    private void OnExtract(Entity<CyberwareConsoleComponent> ent, ref CyberwareExtractMessage args)
    {
        if (!TryGetPatient(ent.Owner, out var patient))
        {
            _popup.PopupEntity(Loc.GetString("cyberware-console-no-patient"), ent, args.Actor);
            return;
        }

        if (!TryComp<CyberwareContainerComponent>(patient, out var container)
            || !container.Slots.TryGetValue(args.Zone, out var net))
        {
            _popup.PopupEntity(Loc.GetString("cyberware-console-no-implant-zone"), ent, args.Actor);
            return;
        }

        if (!TryComp<CyberImplantComponent>(GetEntity(net), out var implantComp)
            || !_cyberware.CanHandleImplant(ent.Comp, implantComp))
        {
            _popup.PopupEntity(Loc.GetString("cyberware-console-wrong-implant"), ent, args.Actor);
            return;
        }

        // A spine integrated chip cannot be pulled out of a living patient.
        if (TryComp<CyberImplantSandevistanComponent>(GetEntity(net), out var sandevistan)
            && sandevistan.CannotExtractAlive
            && !_mobState.IsDead(patient))
        {
            _popup.PopupEntity(Loc.GetString("cyberware-sandevistan-extract-alive"), ent, args.Actor, PopupType.MediumCaution);
            return;
        }

        var doAfterEvent = new CyberwareExtractDoAfterEvent(
            GetNetEntity(ent.Owner),
            GetNetEntity(patient),
            args.Zone);

        var doAfter = new DoAfterArgs(EntityManager, args.Actor, ent.Comp.ExtractTime, doAfterEvent,
            eventTarget: ent.Owner, target: patient)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
        };

        _doAfter.TryStartDoAfter(doAfter);
    }

    private void OnInstallDoAfter(Entity<CyberwareConsoleComponent> ent, ref CyberwareInstallDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        args.Handled = true;

        var patient = GetEntity(args.Patient);
        var implant = GetEntity(args.Implant);

        if (!TryComp<CyberImplantComponent>(implant, out var implantComp)
            || implantComp.SlotZone != args.Zone)
        {
            return;
        }

        if (!_cyberware.CanInsertImplant(patient, implant, out var reason))
        {
            _popup.PopupEntity(Loc.GetString(reason), ent, args.User);
            UpdateUi(ent);
            return;
        }

        if (!_cyberware.TryInsertImplant(patient, implant))
            return;

        _popup.PopupEntity(Loc.GetString("cyberware-console-installed"), ent, args.User);
        UpdateUi(ent);
    }

    private void OnExtractDoAfter(Entity<CyberwareConsoleComponent> ent, ref CyberwareExtractDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        args.Handled = true;

        var patient = GetEntity(args.Patient);

        // The patient can die or be revived during the do-after, so check again.
        if (TryComp<CyberwareContainerComponent>(patient, out var patientContainer)
            && patientContainer.Slots.TryGetValue(args.Zone, out var net)
            && TryComp<CyberImplantSandevistanComponent>(GetEntity(net), out var sandevistan)
            && sandevistan.CannotExtractAlive
            && !_mobState.IsDead(patient))
        {
            _popup.PopupEntity(Loc.GetString("cyberware-sandevistan-extract-alive"), ent, args.User, PopupType.MediumCaution);
            UpdateUi(ent);
            return;
        }

        if (!_cyberware.TryRemoveImplant(patient, args.Zone, out var implant)
            || implant is not { } removed)
        {
            return;
        }

        // Pulling a spine integrated chip out of a corpse wrecks the body.
        if (TryComp<CyberImplantSandevistanComponent>(removed, out var chip))
        {
            var damage = new DamageSpecifier();
            damage.DamageDict["Slash"] = chip.ExtractBruteDamage;
            damage.DamageDict["Cellular"] = chip.ExtractCellularDamage;
            _damageable.TryChangeDamage(patient, damage, ignoreResistances: true);
        }

        _itemSlots.TryInsert(ent.Owner, CyberwareConsoleComponent.ImplantSlotId, removed, args.User);

        _popup.PopupEntity(Loc.GetString("cyberware-console-extracted"), ent, args.User);
        UpdateUi(ent);
    }

    private void UpdateUi(Entity<CyberwareConsoleComponent> ent)
    {
        _ui.SetUiState(ent.Owner, CyberwareConsoleUiKey.Key, BuildState(ent));
    }

    private CyberwareConsoleBoundUserInterfaceState BuildState(Entity<CyberwareConsoleComponent> ent)
    {
        var hasPatient = TryGetPatient(ent.Owner, out var patient);
        var slots = new List<CyberwareSlotInfo>();
        var patientName = string.Empty;
        var currentLoad = 0f;
        var maxLoad = 100f;

        if (hasPatient)
        {
            patientName = Name(patient);

            if (TryComp<CyberwareContainerComponent>(patient, out var container))
            {
                currentLoad = container.CurrentLoad;
                maxLoad = container.MaxNeuralLoad;

                foreach (var zone in Enum.GetValues<CyberwareZone>())
                {
                    slots.Add(BuildSlotInfo(patient, container, zone));
                }
            }
        }

        CyberwareImplantInfo? slotImplant = null;
        var slotHasImplant = false;
        if (_itemSlots.TryGetSlot(ent.Owner, CyberwareConsoleComponent.ImplantSlotId, out var itemSlot)
            && itemSlot.ContainerSlot?.ContainedEntity is { } slotItem)
        {
            slotImplant = GetImplantInfo(slotItem);
            slotHasImplant = slotImplant != null;
        }

        CyberwareImplantInfo? heldImplant = null;
        if (ent.Comp.CurrentUser is { } user
            && _hands.TryGetActiveItem(user, out var held)
            && held is { } heldItem)
        {
            heldImplant = GetImplantInfo(heldItem);
        }

        return new CyberwareConsoleBoundUserInterfaceState(
            hasPatient,
            patientName,
            currentLoad,
            maxLoad,
            slots,
            slotImplant,
            heldImplant,
            ent.Comp.SelectedSource,
            ent.Comp.RequiresSkillcheck,
            HasComp<EmaggedComponent>(ent.Owner),
            slotHasImplant);
    }

    private CyberwareSlotInfo BuildSlotInfo(EntityUid patient, CyberwareContainerComponent container, CyberwareZone zone)
    {
        var info = new CyberwareSlotInfo { Zone = zone };

        if (!container.Slots.TryGetValue(zone, out var net))
            return info;

        var implant = GetEntity(net);

        if (!TryComp<CyberImplantComponent>(implant, out var implantComp))
            return info;

        info.ImplantPrototype = MetaData(implant).EntityPrototype?.ID;
        info.Quality = implantComp.Quality;
        info.Tier = implantComp.Tier;
        info.Load = _cyberware.GetLoad(implantComp);
        return info;
    }

    private CyberwareImplantInfo? GetImplantInfo(EntityUid implant)
    {
        if (!TryComp<CyberImplantComponent>(implant, out var implantComp))
            return null;

        var meta = MetaData(implant);

        if (meta.EntityPrototype == null)
            return null;

        return new CyberwareImplantInfo
        {
            Prototype = meta.EntityPrototype.ID,
            Zone = implantComp.SlotZone,
            Tier = implantComp.Tier,
            Quality = implantComp.Quality,
            Load = _cyberware.GetLoad(implantComp),
        };
    }

    private bool TryGetPatient(EntityUid console, out EntityUid patient)
    {
        patient = default;

        if (!TryComp<StrapComponent>(console, out var strap))
            return false;

        foreach (var buckled in strap.BuckledEntities)
        {
            if (!HasComp<CyberwareContainerComponent>(buckled))
                continue;

            patient = buckled;
            return true;
        }

        return false;
    }

    private bool TryGetSourceImplant(
        Entity<CyberwareConsoleComponent> ent,
        EntityUid user,
        out EntityUid implant,
        out CyberImplantComponent implantComp)
    {
        implant = default;
        implantComp = default!;

        EntityUid? item = null;

        if (ent.Comp.SelectedSource == CyberwareInstallSource.MachineSlot)
        {
            if (_itemSlots.TryGetSlot(ent.Owner, CyberwareConsoleComponent.ImplantSlotId, out var slot))
                item = slot.ContainerSlot?.ContainedEntity;
        }
        else if (!_hands.TryGetActiveItem(user, out item))
        {
            return false;
        }

        if (item is not { } itemUid)
            return false;

        if (!TryComp<CyberImplantComponent>(itemUid, out var found))
            return false;

        implant = itemUid;
        implantComp = found;
        return true;
    }
}
