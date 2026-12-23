using System.Linq;
using Content.Shared.CartridgeLoader;
using Content.Shared.PDA;
using Content.Shared.StationOS;
using Robust.Shared.GameObjects;

namespace Content.Server.StationOS;

/// <summary>
/// Handles the "Desktop mode" PDA cartridge: checks the inserted ID card
/// and opens the unified SpaceOS window on the PDA.
/// </summary>
public sealed partial class StationOsCartridgeSystem : EntitySystem
{
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<StationOsCartridgeComponent, CartridgeActivatedEvent>(OnActivated);
        SubscribeLocalEvent<StationOsCartridgeComponent, CartridgeRemovedEvent>(OnRemoved);
        SubscribeLocalEvent<StationOsCartridgeComponent, CartridgeDeactivatedEvent>(OnDeactivated);
    }

    private void OnActivated(Entity<StationOsCartridgeComponent> ent, ref CartridgeActivatedEvent args)
    {
        var pda = args.Loader.Owner;
        if (!HasComp<PdaComponent>(pda))
            return;

        EnsureComp<StationOsPdaComponent>(pda);

        var actor = _ui.GetActors(pda, PdaUiKey.Key).FirstOrDefault();
        if (actor == EntityUid.Invalid)
            return;

        // The OS state builder checks ID card presence and PDA binding,
        // so the window shows either the desktop, the ID card prompt or the binding screen.
        _ui.TryOpenUi(pda, StationOsUiKey.Key, actor);
    }

    private void OnRemoved(Entity<StationOsCartridgeComponent> ent, ref CartridgeRemovedEvent args)
    {
        _ui.CloseUi(args.Loader.Owner, StationOsUiKey.Key);
    }

    private void OnDeactivated(Entity<StationOsCartridgeComponent> ent, ref CartridgeDeactivatedEvent args)
    {
        _ui.CloseUi(args.Loader.Owner, StationOsUiKey.Key);
    }
}
