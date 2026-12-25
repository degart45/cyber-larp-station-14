using System.Collections.Generic;
using Content.Server.Materials;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Cyberware;
using Content.Shared.Cyberware.Components;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Materials;
using Content.Shared.Popups;
using Content.Shared.UserInterface;
using Content.Shared.Verbs;
using Robust.Server.GameObjects;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Serialization;

namespace Content.Server.Cyberware;

/// <summary>
/// Implant rework station: takes a chip and materials, then runs a soldering DoAfter
/// that tries to raise the chip quality by one step. Failed reworks consume materials
/// and keep the chip quality. High quality chips cannot be upgraded.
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

    private static readonly string[] MaterialOrder =
    {
        "Steel", "Glass", "Silver", "Gold", "Plasma",
    };

    private static readonly SoundSpecifier SolderSound = new SoundPathSpecifier("/Audio/Effects/sparks4.ogg");
    private static readonly EntProtoId SparksProto = "EffectCyberwareReworkSparks";

    [Dependency] private MaterialStorageSystem _materialStorage = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private IRobustRandom _random = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CyberwareReworkStationComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<CyberwareReworkStationComponent, GetVerbsEvent<InteractionVerb>>(OnGetVerbs);
        SubscribeLocalEvent<CyberwareReworkStationComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<CyberwareReworkStationComponent, CyberwareReworkDoAfterEvent>(OnDoAfter);
        SubscribeLocalEvent<CyberwareReworkStationComponent, MaterialAmountChangedEvent>(OnMaterialsChanged);

        Subs.BuiEvents<CyberwareReworkStationComponent>(CyberwareReworkStationUiKey.Key, subs =>
        {
            subs.Event<BoundUIOpenedEvent>(OnUiOpened);
            subs.Event<CyberwareReworkEjectMessage>(OnEjectResource);
            subs.Event<CyberwareReworkUpgradeMessage>(OnUpgradeMessage);
            subs.Event<CyberwareReworkEjectChipMessage>(OnEjectChipMessage);
        });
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
        UpdateUi(ent);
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
        UpdateUi(ent);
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
        UpdateUi(ent);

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
        var user = args.User;

        if (args.Cancelled
            || chip is not { } chipUid
            || !Exists(chipUid)
            || !TryComp<CyberImplantComponent>(chipUid, out var implant)
            || !_itemSlots.TryGetSlot(ent.Owner, ent.Comp.ImplantSlotId, out var slot)
            || slot.ContainerSlot?.ContainedEntity != chipUid)
        {
            ResetStation(ent);
            _popup.PopupEntity(Loc.GetString("cyberware-rework-cancelled"), ent.Owner, user, PopupType.SmallCaution);
            return;
        }

        if (implant.Quality == CyberwareQuality.High)
        {
            ResetStation(ent);
            _popup.PopupEntity(Loc.GetString("cyberware-rework-max"), ent.Owner, user);
            return;
        }

        var cost = GetUpgradeCost(implant.Tier, implant.Quality);

        if (cost == null || !HasMaterials(ent.Owner, cost) || !ConsumeMaterials(ent.Owner, cost))
        {
            ResetStation(ent);
            _popup.PopupEntity(Loc.GetString("cyberware-rework-no-materials", ("cost", FormatCost(cost ?? new Dictionary<string, int>()))), ent.Owner, user, PopupType.MediumCaution);
            return;
        }

        SpawnSparks(ent);
        _audio.PlayPvs(SolderSound, ent.Owner);

        var chance = GetSuccessChance(ent.Comp, implant.Quality);

        if (_random.Prob(chance))
        {
            implant.Quality = implant.Quality == CyberwareQuality.Poor
                ? CyberwareQuality.Standard
                : CyberwareQuality.High;
            Dirty(chipUid, implant);

            _popup.PopupEntity(
                Loc.GetString("cyberware-rework-upgraded", ("quality", Loc.GetString(implant.Quality.LocKey()))),
                ent.Owner,
                user,
                PopupType.Medium);
        }
        else
        {
            _popup.PopupEntity(
                Loc.GetString("cyberware-rework-failed", ("chance", $"{chance * 100f:0}")),
                ent.Owner,
                user,
                PopupType.MediumCaution);
        }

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
            var chance = GetSuccessChance(ent.Comp, implant.Quality);

            args.PushMarkup(Loc.GetString("cyberware-rework-examine-cost",
                ("from", Loc.GetString(implant.Quality.LocKey())),
                ("to", Loc.GetString(next.LocKey())),
                ("cost", FormatCost(cost)),
                ("chance", $"{chance * 100f:0}")));
        }
    }

    private void OnMaterialsChanged(Entity<CyberwareReworkStationComponent> ent, ref MaterialAmountChangedEvent args)
    {
        if (!TerminatingOrDeleted(ent.Owner))
            UpdateUi(ent);
    }

    private void OnUiOpened(Entity<CyberwareReworkStationComponent> ent, ref BoundUIOpenedEvent args)
    {
        UpdateUi(ent);
    }

    private void OnEjectResource(Entity<CyberwareReworkStationComponent> ent, ref CyberwareReworkEjectMessage args)
    {
        if (ent.Comp.Working)
        {
            _popup.PopupEntity(Loc.GetString("cyberware-rework-eject-busy"), ent.Owner, args.Actor, PopupType.SmallCaution);
            return;
        }

        if (!TryComp<MaterialStorageComponent>(ent.Owner, out var storage)
            || string.IsNullOrEmpty(args.Material)
            || !ProtoMan.TryIndex<MaterialPrototype>(args.Material, out var proto))
        {
            return;
        }

        var stored = _materialStorage.GetMaterialAmount(ent.Owner, args.Material, storage);
        var sheetVolume = Math.Max(1, _materialStorage.GetSheetVolume(proto));
        var volume = args.Sheets <= 0 ? stored : Math.Min(stored, args.Sheets * sheetVolume);
        var sheets = volume / sheetVolume;

        if (sheets <= 0)
            return;

        volume = sheets * sheetVolume;
        _materialStorage.EjectMaterial(ent.Owner, args.Material, volume, component: storage);
        UpdateUi(ent);
    }

    private void OnUpgradeMessage(Entity<CyberwareReworkStationComponent> ent, ref CyberwareReworkUpgradeMessage args)
    {
        if (!_itemSlots.TryGetSlot(ent.Owner, ent.Comp.ImplantSlotId, out var slot)
            || slot.ContainerSlot?.ContainedEntity is not { } chip)
        {
            return;
        }

        TryStartUpgrade(ent, args.Actor, chip);
    }

    private void OnEjectChipMessage(Entity<CyberwareReworkStationComponent> ent, ref CyberwareReworkEjectChipMessage args)
    {
        EjectChip(ent, args.Actor);
    }

    private void UpdateUi(Entity<CyberwareReworkStationComponent> ent)
    {
        if (TerminatingOrDeleted(ent.Owner))
            return;

        _ui.SetUiState(ent.Owner, CyberwareReworkStationUiKey.Key, BuildState(ent));
    }

    private CyberwareReworkStationBoundUserInterfaceState BuildState(Entity<CyberwareReworkStationComponent> ent)
    {
        var materials = new List<CyberwareReworkMaterialInfo>();

        if (TryComp<MaterialStorageComponent>(ent.Owner, out var storage))
        {
            foreach (var (mat, amount) in _materialStorage.GetStoredMaterials((ent.Owner, storage)))
            {
                var volume = SheetVolume;

                if (ProtoMan.TryIndex(mat, out var proto))
                    volume = Math.Max(1, _materialStorage.GetSheetVolume(proto));

                var sheets = amount / volume;

                if (sheets <= 0)
                    continue;

                materials.Add(new CyberwareReworkMaterialInfo
                {
                    Material = mat.Id,
                    Sheets = sheets,
                });
            }
        }

        materials.Sort(CompareMaterial);

        var hasChip = false;
        var chipName = string.Empty;
        var quality = CyberwareQuality.Poor;
        var isMax = false;
        var costList = new List<CyberwareReworkMaterialInfo>();
        var chance = 0f;
        var canUpgrade = false;

        if (_itemSlots.TryGetSlot(ent.Owner, ent.Comp.ImplantSlotId, out var slot)
            && slot.ContainerSlot?.ContainedEntity is { } chip
            && TryComp<CyberImplantComponent>(chip, out var implant))
        {
            hasChip = true;
            chipName = Name(chip);
            quality = implant.Quality;
            isMax = implant.Quality == CyberwareQuality.High;

            if (!isMax)
            {
                var cost = GetUpgradeCost(implant.Tier, implant.Quality);

                if (cost != null)
                {
                    foreach (var (material, amount) in cost)
                    {
                        costList.Add(new CyberwareReworkMaterialInfo
                        {
                            Material = material,
                            Sheets = amount / SheetVolume,
                        });
                    }

                    var sorted = new List<CyberwareReworkMaterialInfo>(costList);
                    sorted.Sort(CompareMaterial);
                    costList = sorted;

                    chance = GetSuccessChance(ent.Comp, implant.Quality);
                    canUpgrade = !ent.Comp.Working && HasMaterials(ent.Owner, cost);
                }
            }
        }

        return new CyberwareReworkStationBoundUserInterfaceState(
            materials,
            ent.Comp.Working,
            hasChip,
            chipName,
            quality,
            isMax,
            costList,
            chance,
            canUpgrade);
    }

    private static int CompareMaterial(CyberwareReworkMaterialInfo a, CyberwareReworkMaterialInfo b)
    {
        var ai = Array.IndexOf(MaterialOrder, a.Material);
        var bi = Array.IndexOf(MaterialOrder, b.Material);
        ai = ai < 0 ? int.MaxValue : ai;
        bi = bi < 0 ? int.MaxValue : bi;

        var cmp = ai.CompareTo(bi);
        return cmp != 0 ? cmp : string.CompareOrdinal(a.Material, b.Material);
    }

    private static float GetSuccessChance(CyberwareReworkStationComponent comp, CyberwareQuality quality)
    {
        var chance = quality == CyberwareQuality.Poor
            ? comp.PoorToStandardChance
            : comp.StandardToHighChance;

        return Math.Clamp(chance, 0f, 1f);
    }

    private void ResetStation(Entity<CyberwareReworkStationComponent> ent)
    {
        ent.Comp.Working = false;
        ent.Comp.ActiveChip = null;
        SetWorkingVisual(ent, false);
        UpdateUi(ent);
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
