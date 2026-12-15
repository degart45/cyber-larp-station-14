using System.Diagnostics.CodeAnalysis;
using Content.Shared.Cyberware;
using Content.Shared.Cyberware.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Damage.Prototypes;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Robust.Shared.Audio.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.Cyberware;

/// <summary>
/// Emergency pacemaker: when its owner falls into critical condition it waits a moment, then
/// shocks the body back up and gives a short adrenaline surge.
/// </summary>
public sealed partial class PacemakerSystem : EntitySystem
{
    private static readonly ProtoId<DamageGroupPrototype> AirlossGroup = "Airloss";
    private static readonly ProtoId<DamageGroupPrototype> BruteGroup = "Brute";

    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MovementSpeedModifierSystem _movement = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private IGameTiming _timing = default!;

    public override void Initialize()
    {
        base.Initialize();

        // Raised typed on the body, so this is a plain subscription.
        SubscribeLocalEvent<MobStateChangedEvent>(OnMobStateChanged);

        SubscribeLocalEvent<PacemakerAdrenalineComponent, RefreshMovementSpeedModifiersEvent>(OnAdrenalineSpeed);
        SubscribeLocalEvent<PacemakerAdrenalineComponent, ComponentStartup>(OnAdrenalineStartup);
        SubscribeLocalEvent<PacemakerAdrenalineComponent, ComponentShutdown>(OnAdrenalineShutdown);
    }

    private void OnMobStateChanged(MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Critical)
            return;

        var body = args.Target;

        if (!TryComp<CyberwareContainerComponent>(body, out var container))
            return;

        if (!TryGetImplant(container, out var pacemaker, out var quality))
            return;

        if (_timing.CurTime < pacemaker.NextReady)
            return;

        // Leave time for the body to be saved by normal means first.
        Timer.Spawn(TimeSpan.FromSeconds(pacemaker.CriticalDelay), () => Rescue(body));
    }

    private void Rescue(EntityUid body)
    {
        if (TerminatingOrDeleted(body))
            return;

        if (!_mobState.IsCritical(body))
            return;

        if (!TryComp<CyberwareContainerComponent>(body, out var container))
            return;

        if (!TryGetImplant(container, out var pacemaker, out var quality))
            return;

        if (_timing.CurTime < pacemaker.NextReady)
            return;

        if (!HasComp<DamageableComponent>(body))
            return;

        _damageable.HealEvenly(body, FixedPoint2.New(-pacemaker.AirlossHeal), AirlossGroup);
        _damageable.HealEvenly(body, FixedPoint2.New(-pacemaker.BruteHeal), BruteGroup);

        var adrenaline = EnsureComp<PacemakerAdrenalineComponent>(body);
        adrenaline.SpeedMultiplier = pacemaker.AdrenalineSpeedMultiplier;
        _movement.RefreshMovementSpeedModifiers(body);

        var duration = GetAdrenalineDuration(pacemaker, quality);
        var cooldown = GetCooldown(pacemaker, quality);
        pacemaker.NextReady = _timing.CurTime + TimeSpan.FromSeconds(cooldown);

        _audio.PlayPvs(pacemaker.ZapSound, body);
        _popup.PopupEntity(Loc.GetString("cyberware-pacemaker-rescue"), body, body, PopupType.MediumCaution);

        Timer.Spawn(TimeSpan.FromSeconds(duration), () =>
        {
            if (TerminatingOrDeleted(body))
                return;

            RemComp<PacemakerAdrenalineComponent>(body);
            _movement.RefreshMovementSpeedModifiers(body);
        });
    }

    private void OnAdrenalineStartup(Entity<PacemakerAdrenalineComponent> ent, ref ComponentStartup args)
    {
        _movement.RefreshMovementSpeedModifiers(ent.Owner);
    }

    private void OnAdrenalineShutdown(Entity<PacemakerAdrenalineComponent> ent, ref ComponentShutdown args)
    {
        _movement.RefreshMovementSpeedModifiers(ent.Owner);
    }

    private void OnAdrenalineSpeed(Entity<PacemakerAdrenalineComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        args.ModifySpeed(ent.Comp.SpeedMultiplier);
    }

    private bool TryGetImplant(
        CyberwareContainerComponent container,
        [NotNullWhen(true)] out CyberImplantPacemakerComponent? pacemaker,
        out CyberwareQuality quality)
    {
        pacemaker = null;
        quality = CyberwareQuality.Standard;

        foreach (var net in container.Slots.Values)
        {
            var implant = GetEntity(net);

            if (!TryComp<CyberImplantPacemakerComponent>(implant, out pacemaker))
                continue;

            if (TryComp<CyberImplantComponent>(implant, out var implantComp))
                quality = implantComp.Quality;

            return true;
        }

        return false;
    }

    private static float GetCooldown(CyberImplantPacemakerComponent pacemaker, CyberwareQuality quality)
    {
        return quality switch
        {
            CyberwareQuality.Poor => pacemaker.PoorCooldown,
            CyberwareQuality.High => pacemaker.HighCooldown,
            _ => pacemaker.StandardCooldown,
        };
    }

    private static float GetAdrenalineDuration(CyberImplantPacemakerComponent pacemaker, CyberwareQuality quality)
    {
        return quality switch
        {
            CyberwareQuality.Poor => pacemaker.PoorAdrenaline,
            CyberwareQuality.High => pacemaker.HighAdrenaline,
            _ => pacemaker.StandardAdrenaline,
        };
    }
}
