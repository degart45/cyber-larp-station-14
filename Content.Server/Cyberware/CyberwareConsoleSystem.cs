using System.Diagnostics.CodeAnalysis;
using Content.Shared.Body.Systems;
using Content.Shared.Buckle.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Cyberware;
using Content.Shared.Cyberware.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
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
using Robust.Shared.Player;

namespace Content.Server.Cyberware;

/// <summary>
/// Ripperdoc terminal: patient checks, implant source selection, install and extract.
/// Every procedure runs the ring skill check for the operator; each miss hurts the patient
/// at once, and the total miss count sets the quality of an installed chip.
/// </summary>
public sealed partial class CyberwareConsoleSystem : EntitySystem
{
    /// <summary>Checks in one series for a civilian chip.</summary>
    private const int CivilianChecks = 5;

    /// <summary>Checks in one series for a military chip.</summary>
    private const int MilitaryChecks = 7;

    /// <summary>Needle speed for a civilian chip: 0.5 rad/s (period ~12.57s).</summary>
    private const float CivilianAngularSpeed = 28.6467f;

    /// <summary>Needle speed for a military chip: ~0.617 rad/s (period ~10.19s).</summary>
    private const float MilitaryAngularSpeed = 35.3323f;

    private const float BaseSuccessArc = 47f;

    /// <summary>Self surgery is harder: narrower arc and a faster needle.</summary>
    private const float SelfArcMultiplier = 0.7f;
    private const float SelfSpeedMultiplier = 1.10f;

    /// <summary>Damage of a botched step.</summary>
    private const float InstallMissSlash = 5f;
    private const float InstallMissShock = 5f;
    private const float ExtractMissSlash = 12f;

    /// <summary>Damage when the procedure is aborted mid-way.</summary>
    private const float AbortDamage = 15f;

    /// <summary>Every extraction cuts the patient, even a clean one.</summary>
    private const float ExtractBaseDamage = 10f;
    private const float ExtractBaseBleed = 1.5f;
    private const float ExtractBleedPerMiss = 0.5f;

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

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CyberwareConsoleComponent, StrappedEvent>(OnStrapped);
        SubscribeLocalEvent<CyberwareConsoleComponent, UnstrappedEvent>(OnUnstrapped);
        SubscribeLocalEvent<CyberwareConsoleComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<CyberwareConsoleComponent, PowerChangedEvent>(OnPowerChanged);

        SubscribeNetworkEvent<CyberwareSkillcheckMissMessage>(OnSkillcheckMiss);
        SubscribeNetworkEvent<CyberwareSkillcheckCompleteMessage>(OnSkillcheckComplete);
        SubscribeNetworkEvent<CyberwareCancelSkillcheckMessage>(OnSkillcheckCancel);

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
    /// A patient strapped to the table gets the terminal opened for them. The patient only
    /// looks at the panel: every install or extract action checks the access again.
    /// </summary>
    private void OnStrapped(Entity<CyberwareConsoleComponent> ent, ref StrappedEvent args)
    {
        var patient = args.Buckle.Owner;

        if (!HasComp<CyberwareContainerComponent>(patient))
            return;

        _ui.TryOpenUi(ent.Owner, CyberwareConsoleUiKey.Key, patient);
    }

    /// <summary>
    /// Standing up aborts the procedure and keeps the panel open.
    /// </summary>
    private void OnUnstrapped(Entity<CyberwareConsoleComponent> ent, ref UnstrappedEvent args)
    {
        // A machine that is being deleted, for example at round end, does not hurt the patient.
        if (!TerminatingOrDeleted(ent.Owner)
            && ent.Comp.ActiveOperation is { } operation
            && operation.Patient == args.Buckle.Owner)
        {
            AbortOperation(ent, operation);
        }

        UpdateUi(ent);
    }

    /// <summary>
    /// Losing power in the middle of a procedure wrecks it.
    /// </summary>
    private void OnPowerChanged(Entity<CyberwareConsoleComponent> ent, ref PowerChangedEvent args)
    {
        if (args.Powered)
            return;

        if (ent.Comp.ActiveOperation is { } operation)
            AbortOperation(ent, operation);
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
        // The operator walked away from the terminal: the procedure is abandoned.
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

        StartOperation(ent, args.Actor, patient, implant, implantComp.SlotZone, CyberwareOperationKind.Install, implantComp.Tier);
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

        // A spine integrated chip cannot be pulled out of a living patient.
        if (TryComp<CyberImplantSandevistanComponent>(implant, out var sandevistan)
            && sandevistan.CannotExtractAlive
            && !_mobState.IsDead(patient))
        {
            _popup.PopupEntity(Loc.GetString("cyberware-sandevistan-extract-alive"), ent, args.Actor, PopupType.MediumCaution);
            return;
        }

        StartOperation(ent, args.Actor, patient, implant, args.Zone, CyberwareOperationKind.Extract, implantComp.Tier);
    }

    /// <summary>
    /// Locks the device and starts the skill check series for the operator only.
    /// Devices without the skill check finish at once.
    /// </summary>
    private void StartOperation(
        Entity<CyberwareConsoleComponent> ent,
        EntityUid user,
        EntityUid patient,
        EntityUid implant,
        CyberwareZone zone,
        CyberwareOperationKind kind,
        CyberwareTier tier)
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
            TotalChecks = tier == CyberwareTier.Military ? MilitaryChecks : CivilianChecks,
        };

        if (!ent.Comp.RequiresSkillcheck)
        {
            FinishOperation(ent, operation, 0);
            return;
        }

        ent.Comp.ActiveOperation = operation;
        ent.Comp.CurrentUser = user;
        UpdateUi(ent);

        var selfOperation = operation.Operator == operation.Patient;
        var baseSpeed = tier == CyberwareTier.Military ? MilitaryAngularSpeed : CivilianAngularSpeed;
        var speed = baseSpeed * (selfOperation ? SelfSpeedMultiplier : 1f);
        var arc = BaseSuccessArc * (selfOperation ? SelfArcMultiplier : 1f);

        RaiseNetworkEvent(
            new CyberwareStartSkillcheckMessage(
                GetNetEntity(ent.Owner),
                operation.TotalChecks,
                selfOperation,
                speed,
                arc,
                operation.Kind,
                operation.Zone),
            user);
    }

    private void OnSkillcheckMiss(CyberwareSkillcheckMissMessage msg, EntitySessionEventArgs args)
    {
        if (!TryGetOperatorOperation(msg.Console, args.SenderSession, out var ent, out var operation))
            return;

        operation.MissCount++;

        var damage = new DamageSpecifier();

        if (operation.Kind == CyberwareOperationKind.Install)
        {
            damage.DamageDict["Slash"] = InstallMissSlash;
            damage.DamageDict["Shock"] = InstallMissShock;
        }
        else
        {
            damage.DamageDict["Slash"] = ExtractMissSlash;
        }

        _damageable.TryChangeDamage(operation.Patient, damage, ignoreResistances: true);
        _audio.PlayPvs(SparkSound, ent.Owner);
    }

    private void OnSkillcheckComplete(CyberwareSkillcheckCompleteMessage msg, EntitySessionEventArgs args)
    {
        if (!TryGetOperatorOperation(msg.Console, args.SenderSession, out var ent, out var operation))
            return;

        FinishOperation(ent, operation, Math.Max(0, msg.MissCount));
    }

    private void OnSkillcheckCancel(CyberwareCancelSkillcheckMessage msg, EntitySessionEventArgs args)
    {
        if (!TryGetOperatorOperation(msg.Console, args.SenderSession, out var ent, out var operation))
            return;

        AbortOperation(ent, operation);
    }

    private bool TryGetOperatorOperation(
        NetEntity console,
        ICommonSession session,
        out Entity<CyberwareConsoleComponent> ent,
        [NotNullWhen(true)] out CyberwareOperation? operation)
    {
        operation = null;

        if (!TryGetEntity(console, out var uid)
            || !TryComp<CyberwareConsoleComponent>(uid, out var comp))
        {
            ent = default;
            return false;
        }

        ent = (uid.Value, comp);

        if (session.AttachedEntity is not { } user)
            return false;

        if (comp.ActiveOperation is not { } active || active.Operator != user)
            return false;

        operation = active;
        return true;
    }

    /// <summary>
    /// Runs the procedure end and sends the terminal back to a ready state.
    /// </summary>
    private void FinishOperation(Entity<CyberwareConsoleComponent> ent, CyberwareOperation operation, int missCount)
    {
        ent.Comp.ActiveOperation = null;

        if (operation.Kind == CyberwareOperationKind.Install)
            FinishInstall(ent, operation, missCount);
        else
            FinishExtract(ent, operation, missCount);

        UpdateUi(ent);

        // A one-use terminal burns out after its first procedure, successful or not.
        ConsumeDisposable(ent);
    }

    /// <summary>
    ///     Burns a one-use terminal to scrap: sparks, a warning to everyone nearby, one sheet
    ///     of steel left on the tile.
    /// </summary>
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

    private void FinishInstall(Entity<CyberwareConsoleComponent> ent, CyberwareOperation operation, int missCount)
    {
        var patient = operation.Patient;

        if (operation.Implant is not { } implant
            || !TryComp<CyberImplantComponent>(implant, out var implantComp))
            return;

        if (!_cyberware.CanInsertImplant(patient, implant, out _))
            return;

        // Clean hands mean a high quality install, three or more misses ruin the chip.
        implantComp.Quality = missCount switch
        {
            0 => CyberwareQuality.High,
            <= 2 => CyberwareQuality.Standard,
            _ => CyberwareQuality.Poor,
        };

        Dirty(implant, implantComp);

        if (!_cyberware.TryInsertImplant(patient, implant))
            return;

        _popup.PopupEntity(Loc.GetString("cyberware-console-installed"), ent, operation.Operator);
    }

    private void FinishExtract(Entity<CyberwareConsoleComponent> ent, CyberwareOperation operation, int missCount)
    {
        var patient = operation.Patient;

        // The patient can die or be revived during the procedure, so check again.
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

        // Every extraction cuts the patient open, so the wound always bleeds afterwards.
        var damage = new DamageSpecifier { DamageDict = { ["Slash"] = ExtractBaseDamage } };

        // Pulling a spine integrated chip out of a corpse wrecks the body.
        if (TryComp<CyberImplantSandevistanComponent>(implant, out var chip))
        {
            damage.DamageDict["Slash"] = ExtractBaseDamage + chip.ExtractBruteDamage;

            // A poorly installed chip only leaves physical wounds instead of burning cells.
            if (TryComp<CyberImplantComponent>(implant, out var implantComp)
                && implantComp.Quality == CyberwareQuality.Poor)
            {
                damage = CyberwareDamage.PhysicalOnly(damage);
            }
        }

        _damageable.TryChangeDamage(patient, damage, ignoreResistances: true);
        _bloodstream.TryModifyBleedAmount(patient, ExtractBaseBleed + ExtractBleedPerMiss * missCount);

        _itemSlots.TryInsert(ent.Owner, CyberwareConsoleComponent.ImplantSlotId, implant, operation.Operator);

        _popup.PopupEntity(Loc.GetString("cyberware-console-extracted"), ent, operation.Operator);
    }

    /// <summary>
    /// Drops the procedure, hurts the patient for the interrupted surgery and tells the
    /// operator to close the ring.
    /// </summary>
    private void AbortOperation(Entity<CyberwareConsoleComponent> ent, CyberwareOperation operation)
    {
        ent.Comp.ActiveOperation = null;

        if (Exists(operation.Patient))
        {
            var damage = new DamageSpecifier { DamageDict = { ["Slash"] = AbortDamage } };
            _damageable.TryChangeDamage(operation.Patient, damage, ignoreResistances: true);
        }

        if (Exists(operation.Operator))
        {
            _popup.PopupEntity(Loc.GetString("cyberware-console-operation-cancelled"), ent, operation.Operator, PopupType.MediumCaution);
            RaiseNetworkEvent(new CyberwareCancelSkillcheckMessage(GetNetEntity(ent.Owner)), operation.Operator);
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
