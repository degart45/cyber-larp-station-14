using Content.Shared.Body.Systems;
using Content.Shared.Buckle.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Cyberware;
using Content.Shared.Cyberware.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.DoAfter;
using Content.Shared.Emag.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Power;
using Robust.Server.Audio;
using Robust.Server.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.IoC;
using Robust.Shared.Random;
using Robust.Shared.Serialization;

namespace Content.Server.Cyberware;

/// <summary>
/// Ripperdoc terminal: patient checks, implant source selection, install and extract.
/// Every procedure runs as a server DoAfter. The chip keeps the quality rolled at spawn.
/// </summary>
public sealed partial class CyberwareConsoleSystem : EntitySystem
{
    /// <summary>Damage when the procedure is aborted mid-way.</summary>
    private const float AbortDamage = 15f;

    /// <summary>Every extraction cuts the patient, even a clean one.</summary>
    private const float ExtractBaseDamage = 10f;
    private const float ExtractBaseBleed = 1.5f;

    private const string SparkSound = "/Audio/Effects/sparks4.ogg";

    [Dependency] private SharedCyberwareSystem _cyberware = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private BloodstreamSystem _bloodstream = default!;
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private IRobustRandom _random = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CyberwareConsoleComponent, StrappedEvent>(OnStrapped);
        SubscribeLocalEvent<CyberwareConsoleComponent, UnstrappedEvent>(OnUnstrapped);
        SubscribeLocalEvent<CyberwareConsoleComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<CyberwareConsoleComponent, PowerChangedEvent>(OnPowerChanged);
        SubscribeLocalEvent<CyberwareConsoleComponent, CyberwareProcedureDoAfterEvent>(OnProcedureDoAfter);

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

    private void OnStrapped(Entity<CyberwareConsoleComponent> ent, ref StrappedEvent args)
    {
        var patient = args.Buckle.Owner;

        if (!HasComp<CyberwareContainerComponent>(patient))
            return;

        _ui.TryOpenUi(ent.Owner, CyberwareConsoleUiKey.Key, patient);
    }

    private void OnUnstrapped(Entity<CyberwareConsoleComponent> ent, ref UnstrappedEvent args)
    {
        if (!TerminatingOrDeleted(ent.Owner)
            && ent.Comp.ActiveOperation is { } operation
            && operation.Patient == args.Buckle.Owner)
        {
            AbortOperation(ent, operation);
        }

        UpdateUi(ent);
    }

    private void OnPowerChanged(Entity<CyberwareConsoleComponent> ent, ref PowerChangedEvent args)
    {
        if (args.Powered)
            return;

        if (ent.Comp.ActiveOperation is { } operation)
            AbortOperation(ent, operation);
    }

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

    private bool CheckOperator(Entity<CyberwareConsoleComponent> ent, EntityUid user)
    {
        if (_cyberware.HasConsoleAccess(user, ent.Owner, ent.Comp))
            return true;

        _popup.PopupEntity(Loc.GetString(ent.Comp.AccessDeniedMessage), ent, user, PopupType.SmallCaution);
        return false;
    }

    private void OnEjectSlot(Entity<CyberwareConsoleComponent> ent, ref CyberwareEjectSlotMessage args)
    {
        if (!CheckOperator(ent, args.Actor))
            return;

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
        if (ent.Comp.ActiveOperation is { } operation && operation.Operator == args.Actor)
            AbortOperation(ent, operation);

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
        if (!CheckOperator(ent, args.Actor))
            return;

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

        StartOperation(ent, args.Actor, patient, implant, implantComp.SlotZone, CyberwareOperationKind.Install);
    }

    private void OnExtract(Entity<CyberwareConsoleComponent> ent, ref CyberwareExtractMessage args)
    {
        if (!CheckOperator(ent, args.Actor))
            return;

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

        var implant = GetEntity(net);

        if (!TryComp<CyberImplantComponent>(implant, out var implantComp)
            || !_cyberware.CanHandleImplant(ent.Comp, implantComp))
        {
            _popup.PopupEntity(Loc.GetString("cyberware-console-wrong-implant"), ent, args.Actor);
            return;
        }

        if (TryComp<CyberImplantSandevistanComponent>(implant, out var sandevistan)
            && sandevistan.CannotExtractAlive
            && !_mobState.IsDead(patient))
        {
            _popup.PopupEntity(Loc.GetString("cyberware-sandevistan-extract-alive"), ent, args.Actor, PopupType.MediumCaution);
            return;
        }

        StartOperation(ent, args.Actor, patient, implant, args.Zone, CyberwareOperationKind.Extract);
    }

    private void StartOperation(
        Entity<CyberwareConsoleComponent> ent,
        EntityUid user,
        EntityUid patient,
        EntityUid implant,
        CyberwareZone zone,
        CyberwareOperationKind kind)
    {
        if (ent.Comp.ActiveOperation != null)
        {
            _popup.PopupEntity(Loc.GetString("cyberware-console-busy"), ent, user, PopupType.SmallCaution);
            return;
        }

        var operation = new CyberwareOperation
        {
            Operator = user,
            Patient = patient,
            Implant = implant,
            Zone = zone,
            Kind = kind,
        };

        ent.Comp.ActiveOperation = operation;
        ent.Comp.CurrentUser = user;
        UpdateUi(ent);

        var doAfter = new DoAfterArgs(
            EntityManager,
            operation.Operator,
            ent.Comp.ProcedureTime,
            new CyberwareProcedureDoAfterEvent(),
            ent.Owner,
            target: operation.Patient,
            used: ent.Owner)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = false,
            DistanceThreshold = 1.8f,
            RequireCanInteract = true,
        };

        if (!_doAfter.TryStartDoAfter(doAfter, out var doAfterId))
        {
            ent.Comp.ActiveOperation = null;
            UpdateUi(ent);
            return;
        }

        operation.DoAfterId = doAfterId;
    }

    private void OnProcedureDoAfter(Entity<CyberwareConsoleComponent> ent, ref CyberwareProcedureDoAfterEvent args)
    {
        if (ent.Comp.ActiveOperation is not { } operation)
            return;

        if (args.Cancelled)
        {
            AbortOperation(ent, operation);
            return;
        }

        FinishOperation(ent, operation);
    }

    private void FinishOperation(Entity<CyberwareConsoleComponent> ent, CyberwareOperation operation)
    {
        ent.Comp.ActiveOperation = null;

        if (operation.Kind == CyberwareOperationKind.Install)
            FinishInstall(ent, operation);
        else
            FinishExtract(ent, operation);

        UpdateUi(ent);

        ConsumeDisposable(ent);
    }

    private void ConsumeDisposable(Entity<CyberwareConsoleComponent> ent)
    {
        if (!TryComp<DisposableRipperdocComponent>(ent.Owner, out var disposable) || disposable.Consumed)
            return;

        disposable.Consumed = true;

        var coords = Transform(ent.Owner).Coordinates;

        _audio.PlayPvs(SparkSound, ent.Owner);
        Spawn(disposable.BurnoutEffect, coords);
        _popup.PopupEntity(Loc.GetString(disposable.BurnoutMessage), ent.Owner, PopupType.MediumCaution);

        QueueDel(ent.Owner);

        Spawn(disposable.DebrisPrototype, coords);
    }

    private void FinishInstall(Entity<CyberwareConsoleComponent> ent, CyberwareOperation operation)
    {
        var patient = operation.Patient;

        if (operation.Implant is not { } implant
            || !TryComp<CyberImplantComponent>(implant, out var implantComp))
            return;

        if (!_cyberware.CanInsertImplant(patient, implant, out _))
            return;

        if (ent.Comp.DegradeChance > 0f
            && implantComp.Quality != CyberwareQuality.Poor
            && _random.Prob(ent.Comp.DegradeChance))
        {
            implantComp.Quality = implantComp.Quality == CyberwareQuality.High
                ? CyberwareQuality.Standard
                : CyberwareQuality.Poor;
        }

        Dirty(implant, implantComp);

        if (!_cyberware.TryInsertImplant(patient, implant))
            return;

        if (HasComp<ViralAiInfectedComponent>(ent.Owner))
            EnsureComp<BlackwallInfectedImplantComponent>(implant);

        _popup.PopupEntity(Loc.GetString("cyberware-console-installed"), ent, operation.Operator);
    }

    private void FinishExtract(Entity<CyberwareConsoleComponent> ent, CyberwareOperation operation)
    {
        var patient = operation.Patient;

        if (TryComp<CyberwareContainerComponent>(patient, out var patientContainer)
            && patientContainer.Slots.TryGetValue(operation.Zone, out var net)
            && TryComp<CyberImplantSandevistanComponent>(GetEntity(net), out var sandevistan)
            && sandevistan.CannotExtractAlive
            && !_mobState.IsDead(patient))
        {
            _popup.PopupEntity(Loc.GetString("cyberware-sandevistan-extract-alive"), ent, operation.Operator, PopupType.MediumCaution);
            return;
        }

        if (!_cyberware.TryRemoveImplant(patient, operation.Zone, out var removed)
            || removed is not { } implant)
        {
            return;
        }

        var damage = new DamageSpecifier { DamageDict = { ["Slash"] = ExtractBaseDamage } };

        if (TryComp<CyberImplantSandevistanComponent>(implant, out var chip))
        {
            damage.DamageDict["Slash"] = ExtractBaseDamage + chip.ExtractBruteDamage;

            if (TryComp<CyberImplantComponent>(implant, out var implantComp)
                && implantComp.Quality == CyberwareQuality.Poor)
            {
                damage = CyberwareDamage.PhysicalOnly(damage);
            }
        }

        _damageable.TryChangeDamage(patient, damage, ignoreResistances: true);
        _bloodstream.TryModifyBleedAmount(patient, ExtractBaseBleed);

        _itemSlots.TryInsert(ent.Owner, CyberwareConsoleComponent.ImplantSlotId, implant, operation.Operator);

        _popup.PopupEntity(Loc.GetString("cyberware-console-extracted"), ent, operation.Operator);
    }

    private void AbortOperation(Entity<CyberwareConsoleComponent> ent, CyberwareOperation operation)
    {
        ent.Comp.ActiveOperation = null;

        if (operation.DoAfterId is { } doAfterId)
            _doAfter.Cancel(doAfterId);

        if (Exists(operation.Patient))
        {
            var damage = new DamageSpecifier { DamageDict = { ["Slash"] = AbortDamage } };
            _damageable.TryChangeDamage(operation.Patient, damage, ignoreResistances: true);
        }

        if (Exists(operation.Operator))
        {
            _popup.PopupEntity(Loc.GetString("cyberware-console-operation-cancelled"), ent, operation.Operator, PopupType.MediumCaution);
        }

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

[Serializable, NetSerializable]
public sealed partial class CyberwareProcedureDoAfterEvent : SimpleDoAfterEvent;
