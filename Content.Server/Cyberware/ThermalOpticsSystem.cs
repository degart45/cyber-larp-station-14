using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Server.Actions;
using Content.Shared.Cyberware;
using Content.Shared.Cyberware.Components;
using Content.Shared.Flash.Components;
using Content.Shared.Popups;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.Cyberware;

/// <summary>
/// Thermal optics: a short thermal scan that highlights every living thing around the owner
/// and protects the owner from flashes while it runs.
/// </summary>
public sealed partial class ThermalOpticsSystem : EntitySystem
{
    private static readonly EntProtoId ThermalAction = "ActionCyberThermalOptics";

    [Dependency] private ActionsSystem _actions = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private IGameTiming _timing = default!;

    /// <summary>Action entity granted for an installed implant.</summary>
    private readonly Dictionary<EntityUid, (EntityUid Owner, EntityUid Action)> _granted = new();

    public override void Initialize()
    {
        base.Initialize();

        // A plain (non component) subscription: the cyberware system already owns the
        // component-scoped subscription for this event.
        SubscribeLocalEvent<CyberwareChangedEvent>(OnCyberwareChanged);
        SubscribeLocalEvent<CyberwareContainerComponent, CyberwareThermalOpticsActionEvent>(OnActivate);
    }

    private void OnCyberwareChanged(CyberwareChangedEvent ev)
    {
        if (!TryComp<CyberwareContainerComponent>(ev.Patient, out var container))
            return;

        var installed = new HashSet<EntityUid>();

        foreach (var net in container.Slots.Values)
        {
            var implant = GetEntity(net);

            if (TerminatingOrDeleted(implant) || !HasComp<CyberImplantThermalOpticsComponent>(implant))
                continue;

            installed.Add(implant);
        }

        foreach (var (implant, data) in _granted.ToArray())
        {
            if (data.Owner != ev.Patient)
                continue;

            if (installed.Contains(implant) && !TerminatingOrDeleted(data.Action))
                continue;

            if (!TerminatingOrDeleted(data.Action))
                _actions.RemoveAction(ev.Patient, data.Action);

            _granted.Remove(implant);
        }

        foreach (var implant in installed)
        {
            if (_granted.ContainsKey(implant))
                continue;

            EntityUid? actionId = null;
            if (!_actions.AddAction(ev.Patient, ref actionId, ThermalAction) || actionId == null)
                continue;

            _actions.SetUseDelay(actionId, TimeSpan.FromSeconds(35));

            _granted[implant] = (ev.Patient, actionId.Value);
        }
    }

    private void OnActivate(Entity<CyberwareContainerComponent> ent, ref CyberwareThermalOpticsActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        if (HasComp<CyberwareAbilitiesLockedComponent>(ent.Owner))
            return;

        if (!TryGetImplant(ent.Comp, out var optics, out var quality, out var overclocked))
            return;

        var body = ent.Owner;

        var active = EnsureComp<ActiveThermalOpticsComponent>(body);
        active.Range = optics.Range;

        // While the scan runs the eyes are flooded by the overlay, so a flash cannot blind them.
        var hadImmunity = HasComp<FlashImmunityComponent>(body);
        EnsureComp<FlashImmunityComponent>(body);

        _popup.PopupEntity(Loc.GetString("cyberware-thermal-active"), body, body, PopupType.Medium);

        var duration = GetDuration(optics, quality, overclocked);

        Timer.Spawn(TimeSpan.FromSeconds(duration), () =>
        {
            if (TerminatingOrDeleted(body))
                return;

            RemComp<ActiveThermalOpticsComponent>(body);

            if (!hadImmunity)
                RemComp<FlashImmunityComponent>(body);
        });
    }

    private bool TryGetImplant(
        CyberwareContainerComponent container,
        [NotNullWhen(true)] out CyberImplantThermalOpticsComponent? optics,
        out CyberwareQuality quality,
        out bool overclocked)
    {
        optics = null;
        quality = CyberwareQuality.Standard;
        overclocked = false;

        foreach (var net in container.Slots.Values)
        {
            var implant = GetEntity(net);

            if (!TryComp<CyberImplantThermalOpticsComponent>(implant, out optics))
                continue;

            if (TryComp<CyberImplantComponent>(implant, out var implantComp))
                quality = implantComp.Quality;

            overclocked = IsOverclocked(container, optics);
            return true;
        }

        return false;
    }

    private static bool IsOverclocked(CyberwareContainerComponent container, CyberImplantThermalOpticsComponent optics)
    {
        if (container.MaxNeuralLoad <= 0f)
            return false;

        return container.CurrentLoad >= container.MaxNeuralLoad * optics.OverclockedLoadRatio;
    }

    private static float GetDuration(CyberImplantThermalOpticsComponent optics, CyberwareQuality quality, bool overclocked)
    {
        if (overclocked)
            return optics.OverclockedDuration;

        return quality switch
        {
            CyberwareQuality.Poor => optics.PoorDuration,
            CyberwareQuality.High => optics.HighDuration,
            _ => optics.StandardDuration,
        };
    }
}
