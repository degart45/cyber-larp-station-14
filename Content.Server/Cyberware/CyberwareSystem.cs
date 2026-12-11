using Content.Shared.Alert;
using Content.Shared.Cyberware;
using Content.Shared.Cyberware.Components;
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

    private void UpdateStatusUi(EntityUid uid, CyberwareContainerComponent component)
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

        return new CyberwareStatusBoundUserInterfaceState(slots, component.CurrentLoad, component.MaxNeuralLoad);
    }

    private CyberwareSlotInfo BuildSlotInfo(EntityUid patient, CyberwareContainerComponent component, CyberwareZone zone)
    {
        var info = new CyberwareSlotInfo { Zone = zone };

        if (!component.Slots.TryGetValue(zone, out var net))
            return info;

        var implant = GetEntity(net);

        if (!TryComp<CyberImplantComponent>(implant, out var implantComp))
            return info;

        info.ImplantPrototype = TryComp<MetaDataComponent>(implant, out var meta)
            ? meta.EntityPrototype?.ID
            : null;
        info.Quality = implantComp.Quality;
        info.Tier = implantComp.Tier;
        info.Load = GetLoad(implantComp);
        return info;
    }
}
