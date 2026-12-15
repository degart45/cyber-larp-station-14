using Content.Shared.Cyberware;
using Content.Shared.Cyberware.Components;
using Content.Shared.Flash;
using Robust.Shared.GameObjects;

namespace Content.Server.Cyberware;

/// <summary>
/// Ballistic corrector: protects the owner from flashes unless the install is poor and tells
/// the client to paint projectile trajectories.
/// </summary>
public sealed partial class BallisticCorrectorSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        // A plain (non component) subscription: the cyberware system already owns the
        // component-scoped subscription for this event.
        SubscribeLocalEvent<CyberwareChangedEvent>(OnCyberwareChanged);

        SubscribeLocalEvent<CyberwareContainerComponent, FlashAttemptEvent>(OnFlashAttempt);
    }

    private void OnCyberwareChanged(CyberwareChangedEvent ev)
    {
        if (TerminatingOrDeleted(ev.Patient))
            return;

        if (!TryComp<CyberwareContainerComponent>(ev.Patient, out var container))
            return;

        CyberImplantBallisticCorrectorComponent? corrector = null;
        var quality = CyberwareQuality.Standard;

        foreach (var net in container.Slots.Values)
        {
            var implant = GetEntity(net);

            if (!TryComp<CyberImplantBallisticCorrectorComponent>(implant, out corrector))
                continue;

            if (TryComp<CyberImplantComponent>(implant, out var implantComp))
                quality = implantComp.Quality;

            break;
        }

        if (corrector == null || quality == CyberwareQuality.Poor)
        {
            RemComp<BallisticCorrectorUserComponent>(ev.Patient);
            return;
        }

        var user = EnsureComp<BallisticCorrectorUserComponent>(ev.Patient);
        user.Range = corrector.Range;
    }

    private void OnFlashAttempt(Entity<CyberwareContainerComponent> ent, ref FlashAttemptEvent args)
    {
        foreach (var net in ent.Comp.Slots.Values)
        {
            var implant = GetEntity(net);

            if (!TryComp<CyberImplantBallisticCorrectorComponent>(implant, out _))
                continue;

            if (TryComp<CyberImplantComponent>(implant, out var implantComp)
                && implantComp.Quality == CyberwareQuality.Poor)
            {
                return;
            }

            args.Cancelled = true;
            return;
        }
    }
}
