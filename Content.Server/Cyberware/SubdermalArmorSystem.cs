using System.Diagnostics.CodeAnalysis;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Cyberware;
using Content.Shared.Cyberware.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Movement.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Timing;

namespace Content.Server.Cyberware;

/// <summary>
/// Subdermal armor implant: slows the owner a little, softens physical and burn damage and
/// closes bleeding without restoring any health.
/// </summary>
public sealed partial class SubdermalArmorSystem : EntitySystem
{
    /// <summary>Damage types the weave covers.</summary>
    private static readonly string[] MitigatedTypes = { "Blunt", "Slash", "Piercing", "Heat" };

    [Dependency] private BloodstreamSystem _bloodstream = default!;
    [Dependency] private MovementSpeedModifierSystem _movement = default!;
    [Dependency] private IGameTiming _timing = default!;

    /// <summary>Next coagulation tick per body.</summary>
    private readonly Dictionary<EntityUid, TimeSpan> _nextTick = new();

    public override void Initialize()
    {
        base.Initialize();

        // A plain (non component) subscription: the cyberware system already owns the
        // component-scoped subscription for this event.
        SubscribeLocalEvent<CyberwareChangedEvent>(OnCyberwareChanged);

        SubscribeLocalEvent<CyberwareContainerComponent, DamageModifyEvent>(OnDamageModify);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;

        var query = EntityQueryEnumerator<CyberwareContainerComponent, BloodstreamComponent>();
        while (query.MoveNext(out var uid, out var container, out var blood))
        {
            if (!TryGetImplant(container, out var armor, out var quality, out var overclocked))
            {
                _nextTick.Remove(uid);
                continue;
            }

            if (_nextTick.TryGetValue(uid, out var next) && now < next)
                continue;

            _nextTick[uid] = now + TimeSpan.FromSeconds(MathF.Max(0.1f, armor.TickInterval));

            if (blood.BleedAmount <= 0f)
                continue;

            // Only the bleeding is closed: no health is restored.
            _bloodstream.TryModifyBleedAmount((uid, blood), -GetClotPerTick(armor, quality, overclocked));
        }
    }

    private void OnCyberwareChanged(CyberwareChangedEvent ev)
    {
        if (TerminatingOrDeleted(ev.Patient))
            return;

        // The speed penalty depends on the installed quality, so it follows every change.
        _movement.RefreshMovementSpeedModifiers(ev.Patient);
    }

    /// <summary>
    /// Applies the armor speed penalty. Called from <see cref="CyberLeapSystem"/> so only one
    /// system subscribes to the container speed event.
    /// </summary>
    public void ModifySpeed(Entity<CyberwareContainerComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (!TryGetImplant(ent.Comp, out var armor, out var quality, out var overclocked))
            return;

        args.ModifySpeed(GetSlowMultiplier(armor, quality, overclocked));
    }

    private void OnDamageModify(Entity<CyberwareContainerComponent> ent, ref DamageModifyEvent args)
    {
        if (!TryGetImplant(ent.Comp, out var armor, out var quality, out var overclocked))
            return;

        var multiplier = GetDamageMultiplier(armor, quality, overclocked);

        foreach (var type in MitigatedTypes)
        {
            if (!args.Damage.DamageDict.TryGetValue(type, out var amount))
                continue;

            args.Damage.DamageDict[type] = amount * multiplier;
        }
    }

    /// <summary>Finds the first subdermal armor implant in the container and its install quality.</summary>
    private bool TryGetImplant(
        CyberwareContainerComponent container,
        [NotNullWhen(true)] out SubdermalArmorComponent? armor,
        out CyberwareQuality quality,
        out bool overclocked)
    {
        armor = null;
        quality = CyberwareQuality.Standard;
        overclocked = false;

        foreach (var net in container.Slots.Values)
        {
            var implant = GetEntity(net);

            if (!TryComp<SubdermalArmorComponent>(implant, out armor))
                continue;

            if (TryComp<CyberImplantComponent>(implant, out var implantComp))
                quality = implantComp.Quality;

            overclocked = IsOverclocked(container, armor);
            return true;
        }

        return false;
    }

    /// <summary>High neural load counts as cyberpsychosis and removes the speed penalty.</summary>
    private static bool IsOverclocked(CyberwareContainerComponent container, SubdermalArmorComponent armor)
    {
        if (container.MaxNeuralLoad <= 0f)
            return false;

        return container.CurrentLoad >= container.MaxNeuralLoad * armor.OverclockedLoadRatio;
    }

    private static float GetSlowMultiplier(SubdermalArmorComponent armor, CyberwareQuality quality, bool overclocked)
    {
        if (overclocked)
            return armor.OverclockedSlowMultiplier;

        return quality switch
        {
            CyberwareQuality.Poor => armor.PoorSlowMultiplier,
            CyberwareQuality.High => armor.HighSlowMultiplier,
            _ => armor.StandardSlowMultiplier,
        };
    }

    private static float GetDamageMultiplier(SubdermalArmorComponent armor, CyberwareQuality quality, bool overclocked)
    {
        if (overclocked)
            return armor.OverclockedDamageMultiplier;

        return quality switch
        {
            CyberwareQuality.Poor => armor.PoorDamageMultiplier,
            CyberwareQuality.High => armor.HighDamageMultiplier,
            _ => armor.StandardDamageMultiplier,
        };
    }

    private static float GetClotPerTick(SubdermalArmorComponent armor, CyberwareQuality quality, bool overclocked)
    {
        if (overclocked)
            return armor.OverclockedClotPerTick;

        return quality switch
        {
            CyberwareQuality.Poor => armor.PoorClotPerTick,
            CyberwareQuality.High => armor.HighClotPerTick,
            _ => armor.StandardClotPerTick,
        };
    }
}
