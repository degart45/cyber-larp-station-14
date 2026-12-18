using System.Collections.Generic;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Cyberware;
using Content.Shared.Cyberware.Components;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Materials;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Server.Cyberware;

/// <summary>
/// Implant rework station: takes a chip and materials, then runs a soldering DoAfter
/// that raises the chip quality by one step. High quality chips cannot be upgraded.
/// </summary>
public sealed partial class CyberwareReworkStationSystem : EntitySystem
{
    private const int PoorToStandardCivilianSteel = 500;
    private const int PoorToStandardCivilianGlass = 300;
    private const int StandardToHighCivilianSteel = 500;
    private const int StandardToHighCivilianSilver = 200;
    private const int StandardToHighCivilianGold = 200;

    private const int PoorToStandardMilitarySteel = 800;
    private const int PoorToStandardMilitaryGlass = 400;
    private const int PoorToStandardMilitarySilver = 200;
    private const int StandardToHighMilitarySteel = 800;
    private const int StandardToHighMilitaryGold = 300;
    private const int StandardToHighMilitaryPlasma = 100;

    private const int SheetVolume = 100;

    private static readonly SoundSpecifier SolderSound = new SoundPathSpecifier("/Audio/Effects/sparks4.ogg");
    private static readonly EntProtoId SparksProto = "EffectCyberwareReworkSparks";

    [Dependency] private SharedMaterialStorageSystem _materialStorage = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CyberwareReworkStationComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<CyberwareReworkStationComponent, GetVerbsEvent<InteractionVerb>>(OnGetVerbs);
        SubscribeLocalEvent<CyberwareReworkStationComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<CyberwareReworkStationComponent, CyberwareReworkDoAfterEvent>(OnDoAfter);
    }

    private void OnInteractUsing(Entity<CyberwareReworkStationComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !HasComp<CyberImplantComponent>(args.Used))
            return;

        if (!_itemSlots.TryGetSlot(ent.Owner, ent.Comp.ImplantSlotId, out var slot))
            return;

        if (ent.Comp.Working)
        {
            _popup.PopupEntity(Loc.GetString("cyberware-rework-busy"), ent.Owner, args.User, PopupType.SmallCaution);
            args.Handled = true;
            return;
        }

        if (slot.HasItem)
        {
            _popup.PopupEntity(Loc.GetString("cyberware-rework-slot-occupied"), ent.Owner, args.User, PopupType.SmallCaution);
            args.Handled = true;
            return;
        }

        if (!_itemSlots.TryInsertFromHand(ent.Owner, slot, args.User))
            return;

        args.Handled = true;
    }

    private void OnGetVerbs(Entity<CyberwareReworkStationComponent> ent, ref GetVerbsEvent<InteractionVerb> args)
    {
        if (!args.CanInteract || !args.CanAccess)
            return;

        if (!_itemSlots.TryGetSlot(ent.Owner, ent.Comp.ImplantSlotId, out var slot)
            || slot.ContainerSlot?.ContainedEntity is not { } chip)
            return;

        var user = args.User;

        args.Verbs.Add(new InteractionVerb
        {
            Text = Loc.GetString("cyberware-rework-verb-upgrade"),
            Act = () => TryStartUpgrade(ent, user, chip),
        });

        args.Verbs.Add(new InteractionVerb
        {
            Text = Loc.GetString("cyberware-rework-verb-eject"),
            Act = () => EjectChip(ent, user),
        });
    }

    private void EjectChip(Entity<CyberwareReworkStationComponent> ent, EntityUid user)
    {
        if (ent.Comp.Working)
        {
            _popup.PopupEntity(Loc.GetString("cyberware-rework-busy"), ent.Owner, user, PopupType.SmallCaution);
            return;
        }

        if (!_itemSlots.TryGetSlot(ent.Owner, ent.Comp.ImplantSlotId, out var slot) || !slot.HasItem)
            return;

        _itemSlots.TryEjectToHands(ent.Owner, slot, user);
    }

    private void TryStartUpgrade(Entity<CyberwareReworkStationComponent> ent, EntityUid user, EntityUid chip)
    {
        if (ent.Comp.Working)
        {
            _popup.PopupEntity(Loc.GetString("cyberware-rework-busy"), ent.Owner, user, PopupType.SmallCaution);
            return;
        }

        if (!TryComp<CyberImplantComponent>(chip, out var implant))
            return;

        if (implant.Quality == CyberwareQuality.High)
        {
            _popup.PopupEntity(Loc.GetString("cyberware-rework-max"), ent.Owner, user);
            return;
        }

        if (!_itemSlots.TryGetSlot(ent.Owner, ent.Comp.ImplantSlotId, out var slot)
            || slot.ContainerSlot?.ContainedEntity != chip)
            return;

        var cost = GetUpgradeCost(implant.Tier, implant.Quality);

        if (cost == null)
        {
            _popup.PopupEntity(Loc.GetString("cyberware-rework-max"), ent.Owner, user);
            return;
        }

        if (!HasMaterials(ent.Owner, cost))
        {
            _popup.PopupEntity(
                Loc.GetString("cyberware-rework-no-materials", ("cost", FormatCost(cost))),
                ent.Owner,
                user,
                PopupType.MediumCaution);
            return;
        }

        ent.Comp.Working = true;
        ent.Comp.ActiveChip = chip;
        SetWorkingVisual(ent, true);
        SpawnSparks(ent);
        _audio.PlayPvs(SolderSound, ent.Owner);

        var doAfter = new DoAfterArgs(
            EntityManager,
            user,
            ent.Comp.UpgradeTime,
            new CyberwareReworkDoAfterEvent(),
            ent.Owner,
            target: ent.Owner)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = false,
            DistanceThreshold = 1.8f,
            RequireCanInteract = true,
        };

        if (!_doAfter.TryStartDoAfter(doAfter))
            ResetStation(ent);
    }

    private void OnDoAfter(Entity<CyberwareReworkStationComponent> ent, ref CyberwareReworkDoAfterEvent args)
    {
        if (!ent.Comp.Working)
            return;

        var chip = ent.Comp.ActiveChip;

        if (args.Cancelled
            || chip is not { } chipUid
            || !Exists(chipUid)
            || !TryComp<CyberImplantComponent>(chipUid, out var implant)
            || !_itemSlots.TryGetSlot(ent.Owner, ent.Comp.ImplantSlotId, out var slot)
            || slot.ContainerSlot?.ContainedEntity != chipUid)
        {
            ResetStation(ent);
            _popup.PopupEntity(Loc.GetString("cyberware-rework-cancelled"), ent.Owner, ent.Owner, PopupType.SmallCaution);
            return;
        }

        if (implant.Quality == CyberwareQuality.High)
        {
            ResetStation(ent);
            _popup.PopupEntity(Loc.GetString("cyberware-rework-max"), ent.Owner, ent.Owner);
            return;
        }

        var cost = GetUpgradeCost(implant.Tier, implant.Quality);

        if (cost == null || !HasMaterials(ent.Owner, cost) || !ConsumeMaterials(ent.Owner, cost))
        {
            ResetStation(ent);
            _popup.PopupEntity(Loc.GetString("cyberware-rework-no-materials", ("cost", FormatCost(cost ?? new Dictionary<string, int>()))), ent.Owner, ent.Owner, PopupType.MediumCaution);
            return;
        }

        implant.Quality = implant.Quality == CyberwareQuality.Poor
            ? CyberwareQuality.Standard
            : CyberwareQuality.High;
        Dirty(chipUid, implant);

        SpawnSparks(ent);
        _audio.PlayPvs(SolderSound, ent.Owner);

        _popup.PopupEntity(
            Loc.GetString("cyberware-rework-upgraded", ("quality", Loc.GetString(implant.Quality.LocKey()))),
            ent.Owner,
            ent.Owner,
            PopupType.Medium);

        ResetStation(ent);
    }

    private void OnExamined(Entity<CyberwareReworkStationComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString("cyberware-rework-examine-stock",
            ("steel", Sheets(ent.Owner, "Steel")),
            ("glass", Sheets(ent.Owner, "Glass")),
            ("silver", Sheets(ent.Owner, "Silver")),
            ("gold", Sheets(ent.Owner, "Gold")),
            ("plasma", Sheets(ent.Owner, "Plasma"))));

        if (!_itemSlots.TryGetSlot(ent.Owner, ent.Comp.ImplantSlotId, out var slot)
            || slot.ContainerSlot?.ContainedEntity is not { } chip
            || !TryComp<CyberImplantComponent>(chip, out var implant))
        {
            args.PushMarkup(Loc.GetString("cyberware-rework-examine-no-chip"));
            return;
        }

        args.PushMarkup(Loc.GetString("cyberware-rework-examine-chip",
            ("quality", Loc.GetString(implant.Quality.LocKey()))));

        if (implant.Quality == CyberwareQuality.High)
        {
            args.PushMarkup(Loc.GetString("cyberware-rework-max"));
            return;
        }

        var cost = GetUpgradeCost(implant.Tier, implant.Quality);

        if (cost != null)
        {
            var next = implant.Quality == CyberwareQuality.Poor
                ? CyberwareQuality.Standard
                : CyberwareQuality.High;

            args.PushMarkup(Loc.GetString("cyberware-rework-examine-cost",
                ("from", Loc.GetString(implant.Quality.LocKey())),
                ("to", Loc.GetString(next.LocKey())),
                ("cost", FormatCost(cost))));
        }
    }

    private void ResetStation(Entity<CyberwareReworkStationComponent> ent)
    {
        ent.Comp.Working = false;
        ent.Comp.ActiveChip = null;
        SetWorkingVisual(ent, false);
    }

    private void SetWorkingVisual(Entity<CyberwareReworkStationComponent> ent, bool working)
    {
        if (TryComp<AppearanceComponent>(ent.Owner, out var appearance))
            _appearance.SetData(ent.Owner, CyberwareReworkVisuals.Working, working, appearance);
    }

    private void SpawnSparks(Entity<CyberwareReworkStationComponent> ent)
    {
        Spawn(SparksProto, Transform(ent.Owner).Coordinates);
    }

    private int Sheets(EntityUid station, string material)
    {
        return _materialStorage.GetMaterialAmount(station, material) / SheetVolume;
    }

    private bool ConsumeMaterials(EntityUid station, Dictionary<string, int> cost)
    {
        foreach (var (material, amount) in cost)
        {
            if (!_materialStorage.TryChangeMaterialAmount(station, material, -amount))
                return false;
        }

        return true;
    }

    private bool HasMaterials(EntityUid station, Dictionary<string, int> cost)
    {
        foreach (var (material, amount) in cost)
        {
            if (_materialStorage.GetMaterialAmount(station, material) < amount)
                return false;
        }

        return true;
    }

    private string FormatCost(Dictionary<string, int> cost)
    {
        var parts = new List<string>();

        foreach (var (material, amount) in cost)
        {
            parts.Add(Loc.GetString($"cyberware-rework-material-{material.ToLowerInvariant()}",
                ("amount", amount / SheetVolume)));
        }

        return string.Join(", ", parts);
    }

    private static Dictionary<string, int>? GetUpgradeCost(CyberwareTier tier, CyberwareQuality quality)
    {
        if (quality >= CyberwareQuality.High)
            return null;

        if (tier == CyberwareTier.Civilian)
        {
            if (quality == CyberwareQuality.Poor)
            {
                return new Dictionary<string, int>
                {
                    ["Steel"] = PoorToStandardCivilianSteel,
                    ["Glass"] = PoorToStandardCivilianGlass,
                };
            }

            return new Dictionary<string, int>
            {
                ["Steel"] = StandardToHighCivilianSteel,
                ["Silver"] = StandardToHighCivilianSilver,
                ["Gold"] = StandardToHighCivilianGold,
            };
        }

        if (quality == CyberwareQuality.Poor)
        {
            return new Dictionary<string, int>
            {
                ["Steel"] = PoorToStandardMilitarySteel,
                ["Glass"] = PoorToStandardMilitaryGlass,
                ["Silver"] = PoorToStandardMilitarySilver,
            };
        }

        return new Dictionary<string, int>
        {
            ["Steel"] = StandardToHighMilitarySteel,
            ["Gold"] = StandardToHighMilitaryGold,
            ["Plasma"] = StandardToHighMilitaryPlasma,
        };
    }
}

[Serializable, NetSerializable]
public sealed partial class CyberwareReworkDoAfterEvent : SimpleDoAfterEvent;
