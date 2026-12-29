using System.Linq;
using Content.Shared.CartridgeLoader;
using Content.Shared.PDA;
using Content.Shared.RobustOS;
using Robust.Shared.GameObjects;

namespace Content.Server.RobustOS;

/// <summary>
/// Handles the "Desktop mode" PDA cartridge: checks the inserted ID card
/// and opens the unified SpaceOS window on the PDA.
/// </summary>
public sealed partial class RobustOsCartridgeSystem : EntitySystem
{
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<RobustOsCartridgeComponent, CartridgeActivatedEvent>(OnActivated);
        SubscribeLocalEvent<RobustOsCartridgeComponent, CartridgeRemovedEvent>(OnRemoved);
        SubscribeLocalEvent<RobustOsCartridgeComponent, CartridgeDeactivatedEvent>(OnDeactivated);
    }

    private void OnActivated(Entity<RobustOsCartridgeComponent> ent, ref CartridgeActivatedEvent args)
    {
        var pda = args.Loader.Owner;
        if (!HasComp<PdaComponent>(pda))
            return;

        EnsureComp<RobustOsPdaComponent>(pda);

        var actor = _ui.GetActors(pda, PdaUiKey.Key).FirstOrDefault();
        if (actor == EntityUid.Invalid)
            return;

        // The OS state builder checks ID card presence and PDA binding,
        // so the window shows either the desktop, the ID card prompt or the binding screen.
        _ui.TryOpenUi(pda, RobustOsUiKey.Key, actor);
    }

    private void OnRemoved(Entity<RobustOsCartridgeComponent> ent, ref CartridgeRemovedEvent args)
    {
        _ui.CloseUi(args.Loader.Owner, RobustOsUiKey.Key);
    }

    private void OnDeactivated(Entity<RobustOsCartridgeComponent> ent, ref CartridgeDeactivatedEvent args)
    {
        _ui.CloseUi(args.Loader.Owner, RobustOsUiKey.Key);
    }
}
