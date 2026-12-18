using Content.Shared.Body.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Cyberware.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Mobs.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.Server.Cyberware;

/// <summary>
/// Neuropozyne keeps an implanted body stable: while the reagent is in the blood it blocks the
/// neural overload damage above 100% load and the shutdown damage of military implants.
/// An overdose (> 15u) stops the protection and poisons the body instead.
/// </summary>
public sealed partial class NeuropozyneSystem : EntitySystem
{
    public static readonly ProtoId<ReagentPrototype> Neuropozyne = "Neuropozyne";

    /// <summary>More than this dose in the blood is an overdose: the protection stops.</summary>
    public const float OverdoseThreshold = 15f;

    /// <summary>Smallest dose that still protects the body.</summary>
    private const float MinProtectiveDose = 0.1f;

    private const float OverloadDamagePerSecond = 1f;
    private const float OverloadInterval = 1f;

    [Dependency] private SharedSolutionContainerSystem _solutions = default!;
    [Dependency] private DamageableSystem _damage = default!;
    [Dependency] private MobStateSystem _mobState = default!;

    private float _accumulator;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _accumulator += frameTime;

        if (_accumulator < OverloadInterval)
            return;

        _accumulator -= OverloadInterval;

        var query = EntityQueryEnumerator<CyberwareContainerComponent>();
        while (query.MoveNext(out var uid, out var container))
        {
            if (container.MaxNeuralLoad <= 0f || container.CurrentLoad <= container.MaxNeuralLoad)
                continue;

            if (_mobState.IsDead(uid) || HasProtection(uid))
                continue;

            // A cyberpsycho must not poison themselves on top of the overheat cap.
            if (HasComp<ActiveCyberpsychoComponent>(uid))
                continue;

            var damage = new DamageSpecifier();
            damage.DamageDict["Poison"] = OverloadDamagePerSecond;
            _damage.TryChangeDamage(uid, damage, ignoreResistances: true);
        }
    }

    /// <summary>True when the body has a protective dose of neuropozyne and no overdose.</summary>
    public bool HasProtection(EntityUid uid)
    {
        if (!TryComp<BloodstreamComponent>(uid, out var bloodstream)
            || !_solutions.TryGetSolution(uid, bloodstream.BloodSolutionName, out _, out var solution))
            return false;

        var dose = solution.GetTotalPrototypeQuantity(Neuropozyne).Float();
        return dose >= MinProtectiveDose && dose <= OverdoseThreshold;
    }
}
