using System.Linq;
using Content.Shared.Damage;

namespace Content.Shared.Cyberware;

/// <summary>
/// Helpers for the damage an implant deals back to its owner.
/// </summary>
public static class CyberwareDamage
{
    private static readonly string[] PhysicalTypes = { "Blunt", "Slash", "Piercing" };

    /// <summary>
    /// Rebuilds the specifier with physical damage only: non-physical entries (such as
    /// cellular) are dropped. A poor install must never burn cells.
    /// </summary>
    public static DamageSpecifier PhysicalOnly(DamageSpecifier damage)
    {
        var physical = new DamageSpecifier();

        foreach (var (type, amount) in damage.DamageDict)
        {
            if (PhysicalTypes.Contains(type))
                physical.DamageDict[type] = physical.DamageDict.GetValueOrDefault(type) + amount;
        }

        return physical;
    }
}
