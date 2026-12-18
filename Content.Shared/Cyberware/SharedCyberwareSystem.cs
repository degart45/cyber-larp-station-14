using System.Diagnostics.CodeAnalysis;
using Content.Shared.Access.Systems;
using Content.Shared.Buckle.Components;
using Content.Shared.Cyberware.Components;
using Content.Shared.Emag.Systems;
using Content.Shared.Examine;
using Content.Shared.Popups;
using Content.Shared.UserInterface;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;

namespace Content.Shared.Cyberware;

/// <summary>
/// Shared part of the cyberware system: container lifecycle, neural load math and validation.
/// </summary>
public abstract partial class SharedCyberwareSystem : EntitySystem
{
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private AccessReaderSystem _access = default!;
    [Dependency] private EmagSystem _emag = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CyberImplantComponent, ExaminedEvent>(OnImplantExamined);
        SubscribeLocalEvent<CyberwareContainerComponent, ComponentInit>(OnContainerInit);
        SubscribeLocalEvent<CyberwareContainerComponent, ComponentShutdown>(OnContainerShutdown);
        SubscribeLocalEvent<CyberwareConsoleComponent, GotEmaggedEvent>(OnConsoleEmagged);
        SubscribeLocalEvent<CyberwareConsoleComponent, ActivatableUIOpenAttemptEvent>(OnConsoleOpenAttempt);
    }

    private void OnImplantExamined(Entity<CyberImplantComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        args.PushMarkup(Loc.GetString("cyberware-implant-examine-quality",
            ("quality", Loc.GetString(ent.Comp.Quality.LocKey()))));
    }

    private void OnContainerInit(Entity<CyberwareContainerComponent> ent, ref ComponentInit args)
    {
        var container = _container.EnsureContainer<Container>(ent.Owner, CyberwareContainerComponent.ContainerId);
        container.OccludesLight = false;
    }

    private void OnContainerShutdown(Entity<CyberwareContainerComponent> ent, ref ComponentShutdown args)
    {
        if (_container.TryGetContainer(ent.Owner, CyberwareContainerComponent.ContainerId, out var container))
            _container.CleanContainer(container);
    }

    private void OnConsoleEmagged(Entity<CyberwareConsoleComponent> ent, ref GotEmaggedEvent args)
    {
        if (!ent.Comp.RequiresAccess || args.Handled)
            return;

        if (_emag.CheckFlag(ent.Owner, EmagType.Access))
            return;

        args.Handled = true;
    }

    /// <summary>
    /// True when the user may use the terminal: no lock, an emag, or the right access.
    /// </summary>
    public bool HasConsoleAccess(EntityUid user, EntityUid console, CyberwareConsoleComponent consoleComp)
    {
        if (!consoleComp.RequiresAccess)
            return true;

        if (_emag.CheckFlag(console, EmagType.Access))
            return true;

        return _access.IsAllowed(user, console);
    }

    private void OnConsoleOpenAttempt(Entity<CyberwareConsoleComponent> ent, ref ActivatableUIOpenAttemptEvent args)
    {
        // A portable terminal works only while it is bolted to the floor.
        if (TryComp<DisposableRipperdocComponent>(ent.Owner, out var disposable) && !Transform(ent.Owner).Anchored)
        {
            args.Cancel();

            if (!args.Silent)
                _popup.PopupEntity(Loc.GetString(disposable.AnchorRequiredMessage), ent, args.User, PopupType.SmallCaution);

            return;
        }

        // The patient strapped to the table always sees the panel. Install and extract check
        // the access again, so an unauthorised patient can only look.
        if (TryComp<BuckleComponent>(args.User, out var buckle) && buckle.BuckledTo == ent.Owner)
            return;

        if (!ent.Comp.RequiresAccess)
            return;

        if (_emag.CheckFlag(ent.Owner, EmagType.Access))
            return;

        if (_access.IsAllowed(args.User, ent.Owner))
            return;

        args.Cancel();

        if (!args.Silent)
            _popup.PopupEntity(Loc.GetString(ent.Comp.AccessDeniedMessage), ent, args.User, PopupType.SmallCaution);
    }

    /// <summary>
    /// Neural load of an implant after its quality modifier.
    /// </summary>
    public float GetLoad(CyberImplantComponent implant)
    {
        return MathF.Max(0f, implant.BaseNeuralLoad) * implant.Quality.LoadMultiplier();
    }

    /// <summary>
    /// Alert severity for a load: 0 green (below 50%), 1 yellow (50-79%), 2 red (80%+).
    /// </summary>
    public static short GetSeverity(float load, float max)
    {
        if (max <= 0f)
            return 2;

        var ratio = load / max;
        if (ratio < 0.5f)
            return 0;
        if (ratio < 0.8f)
            return 1;
        return 2;
    }

    public bool HasImplant(Entity<CyberwareContainerComponent> ent, CyberwareZone zone)
    {
        return ent.Comp.Slots.ContainsKey(zone);
    }

    /// <summary>
    /// Checks the device tier and quality rules against an implant.
    /// </summary>
    public bool CanHandleImplant(CyberwareConsoleComponent console, CyberImplantComponent implant)
    {
        if (console.AllowedTier == CyberwareTier.Civilian)
        {
            if (implant.Tier != CyberwareTier.Civilian)
                return false;

            if (console.StandardOnly && implant.Quality != CyberwareQuality.Standard)
                return false;
        }

        return true;
    }

    public bool CanInsertImplant(EntityUid patient, EntityUid implant, out string reason)
    {
        reason = string.Empty;

        if (!TryComp<CyberwareContainerComponent>(patient, out var container))
        {
            reason = "cyberware-reason-no-container";
            return false;
        }

        if (!TryComp<CyberImplantComponent>(implant, out var implantComp))
        {
            reason = "cyberware-reason-no-implant";
            return false;
        }

        if (container.Slots.ContainsKey(implantComp.SlotZone))
        {
            reason = "cyberware-reason-zone-occupied";
            return false;
        }

        return true;
    }

    public bool TryInsertImplant(EntityUid patient, EntityUid implant)
    {
        if (!CanInsertImplant(patient, implant, out _))
            return false;

        if (!TryComp<CyberwareContainerComponent>(patient, out var container)
            || !TryComp<CyberImplantComponent>(implant, out var implantComp))
            return false;

        if (!_container.TryGetContainer(patient, CyberwareContainerComponent.ContainerId, out var implantContainer))
            return false;

        if (!_container.Insert(implant, implantContainer))
            return false;

        container.Slots[implantComp.SlotZone] = GetNetEntity(implant);
        RefreshLoad((patient, container));
        return true;
    }

    public bool TryRemoveImplant(EntityUid patient, CyberwareZone zone, [NotNullWhen(true)] out EntityUid? implant)
    {
        implant = null;

        if (!TryComp<CyberwareContainerComponent>(patient, out var container))
            return false;

        if (!container.Slots.TryGetValue(zone, out var net))
            return false;

        var removed = GetEntity(net);

        if (!_container.TryGetContainer(patient, CyberwareContainerComponent.ContainerId, out var implantContainer))
            return false;

        if (!_container.Remove(removed, implantContainer))
            return false;

        container.Slots.Remove(zone);
        RefreshLoad((patient, container));
        implant = removed;
        return true;
    }

    /// <summary>
    /// Recomputes the total neural load and notifies the server.
    /// </summary>
    public void RefreshLoad(Entity<CyberwareContainerComponent> ent)
    {
        var load = 0f;

        foreach (var net in ent.Comp.Slots.Values)
        {
            var implantUid = GetEntity(net);

            if (!TryComp<CyberImplantComponent>(implantUid, out var implant))
                continue;

            var implantLoad = GetLoad(implant);

            // A Blackwall infected implant adds 8% neural load.
            if (TryComp<BlackwallInfectedImplantComponent>(implantUid, out var infected))
                implantLoad *= infected.LoadMultiplier;

            load += implantLoad;
        }

        // A cyberpsycho and a Blackwall carrier keep every implant in the overclocked range.
        ent.Comp.CurrentLoad = HasComp<ActiveCyberpsychoComponent>(ent.Owner)
            || HasComp<BlackwallCarrierComponent>(ent.Owner)
            ? MathF.Max(load, ent.Comp.MaxNeuralLoad)
            : load;
        Dirty(ent.Owner, ent.Comp);
        // Broadcast: the horn system is a broadcast subscriber, because the component-scoped
        // subscription for this event is already taken by the cyberware system.
        RaiseLocalEvent(ent.Owner, new CyberwareChangedEvent(ent.Owner), broadcast: true);
    }
}

public readonly record struct CyberwareChangedEvent(EntityUid Patient);
