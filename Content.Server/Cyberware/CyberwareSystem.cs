using Content.Shared.Alert;
using Content.Shared.Cyberware;
using Content.Shared.Cyberware.Components;
using Content.Shared.FixedPoint;
using Robust.Server.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.IoC;
using Robust.Shared.Prototypes;

namespace Content.Server.Cyberware;

/// <summary>
/// Shows the neural load alert and feeds the personal cyberware window.
/// </summary>
public sealed partial class CyberwareSystem : SharedCyberwareSystem
{
    private static readonly ProtoId<AlertPrototype> CyberwareLoadAlert = "CyberwareLoad";

    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CyberwareContainerComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<CyberwareContainerComponent, CyberwareChangedEvent>(OnChanged);
        SubscribeLocalEvent<CyberwareContainerComponent, CyberwareAlertEvent>(OnAlertClicked);

        Subs.BuiEvents<CyberwareContainerComponent>(CyberwareStatusUiKey.Key, subs =>
        {
            subs.Event<BoundUIOpenedEvent>(OnStatusOpened);
        });
    }

    private void OnStartup(Entity<CyberwareContainerComponent> ent, ref ComponentStartup args)
    {
        RefreshLoad(ent);
        UpdateAlert(ent);
        UpdateStatusUi(ent.Owner, ent.Comp);
    }

    private void OnChanged(Entity<CyberwareContainerComponent> ent, ref CyberwareChangedEvent args)
    {
        UpdateAlert(ent);
        UpdateStatusUi(ent.Owner, ent.Comp);
    }

    private void OnAlertClicked(Entity<CyberwareContainerComponent> ent, ref CyberwareAlertEvent args)
    {
        args.Handled = true;
        _ui.TryOpenUi(ent.Owner, CyberwareStatusUiKey.Key, ent.Owner);
    }

    private void OnStatusOpened(Entity<CyberwareContainerComponent> ent, ref BoundUIOpenedEvent args)
    {
        UpdateStatusUi(ent.Owner, ent.Comp);
    }

    private void UpdateAlert(Entity<CyberwareContainerComponent> ent)
    {
        var severity = SharedCyberwareSystem.GetSeverity(ent.Comp.CurrentLoad, ent.Comp.MaxNeuralLoad);
        _alerts.ShowAlert(ent.Owner, CyberwareLoadAlert, severity);
    }

    public void UpdateStatusUi(EntityUid uid, CyberwareContainerComponent component)
    {
        _ui.SetUiState(uid, CyberwareStatusUiKey.Key, BuildStatusState(uid, component));
    }

    private CyberwareStatusBoundUserInterfaceState BuildStatusState(EntityUid uid, CyberwareContainerComponent component)
    {
        var slots = new List<CyberwareSlotInfo>();

        foreach (var zone in Enum.GetValues<CyberwareZone>())
        {
            slots.Add(BuildSlotInfo(uid, component, zone));
        }

        return new CyberwareStatusBoundUserInterfaceState(slots, component.CurrentLoad, component.MaxNeuralLoad, BuildBiopumpSlotInfos(component));
    }

    private List<CyberwareBiopumpSlotInfo> BuildBiopumpSlotInfos(CyberwareContainerComponent component)
    {
        var list = new List<CyberwareBiopumpSlotInfo>();

        foreach (var net in component.Slots.Values)
        {
            var implant = GetEntity(net);

            if (!TryComp<CyberImplantBiopumpComponent>(implant, out var pump))
                continue;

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

            for (var i = 0; i < count; i++)
            {
                var volume = i < pump.Capsules.Count ? pump.Capsules[i].Volume : FixedPoint2.Zero;
                list.Add(new CyberwareBiopumpSlotInfo
                {
                    Index = i,
                    Capacity = pump.CapsuleVolume.Float(),
                    Filled = volume > FixedPoint2.Zero,
                    Volume = volume.Float(),
                });
            }

            break;
        }

        return list;
    }

    private CyberwareSlotInfo BuildSlotInfo(EntityUid patient, CyberwareContainerComponent component, CyberwareZone zone)
    {
        var info = new CyberwareSlotInfo { Zone = zone };

        if (!component.Slots.TryGetValue(zone, out var net))
            return info;

        var implant = GetEntity(net);

        if (!TryComp<CyberImplantComponent>(implant, out var implantComp))
            return info;

        info.ImplantPrototype = MetaData(implant).EntityPrototype?.ID;
        info.Quality = implantComp.Quality;
        info.Tier = implantComp.Tier;
        info.Load = GetLoad(implantComp);
        return info;
    }
}
