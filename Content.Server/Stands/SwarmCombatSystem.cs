using System.Linq;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Eye.Blinding.Components;
using Content.Shared.Eye.Blinding.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.NPC.Components;
using Content.Shared.NPC.Prototypes;
using Content.Shared.NPC.Systems;
using Content.Shared.Popups;
using Content.Shared.Stands;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.Stands;

/// <summary>
/// Heart of the Swarm combat abilities: Life overload on melee hit,
/// sacrifice merge and the xeno-damage bonus on overloaded victims.
/// </summary>
public sealed partial class SwarmCombatSystem : EntitySystem
{
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SwarmMinionSystem _minions = default!;
    [Dependency] private MovementModStatusSystem _movementMod = default!;
    [Dependency] private BlurryVisionSystem _blurry = default!;
    [Dependency] private BloodstreamSystem _bloodstream = default!;
    [Dependency] private NpcFactionSystem _npcFaction = default!;

    private static readonly ProtoId<NpcFactionPrototype> XenoFaction = "Xeno";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HeartOfTheSwarmComponent, MeleeHitEvent>(OnHeartMeleeHit);
        SubscribeLocalEvent<HeartOfTheSwarmComponent, SwarmSacrificeEvent>(OnSacrifice);
        SubscribeLocalEvent<LifeOverloadComponent, BeforeDamageChangedEvent>(OnOverloadDamage);
    }

    private void OnHeartMeleeHit(EntityUid uid, HeartOfTheSwarmComponent comp, MeleeHitEvent args)
    {
        if (!args.IsHit || args.User != uid)
            return;

        foreach (var target in args.HitEntities)
        {
            if (target == uid || Deleted(target))
                continue;
            if (!TryComp<MobStateComponent>(target, out var state) || !_mobState.IsAlive(target, state))
                continue;
            if (IsXeno(target))
                continue;

            ApplyOverload(target, comp.OverloadSeconds, 5f, 0.6f, true);
        }
    }

    private void OnSacrifice(EntityUid uid, HeartOfTheSwarmComponent comp, SwarmSacrificeEvent args)
    {
        args.Handled = true;

        var minion = _minions.FindNearestMinion(uid, comp.SacrificeRange);
        if (minion is not { } found)
        {
            _popup.PopupEntity("Рядом нет союзного ксеноса для слияния.", uid, uid);
            return;
        }

        _minions.ConsumeMinion(found);
        _damageable.HealEvenly(uid, FixedPoint2.New(-comp.SacrificeHeal));
        if (TryComp<BloodstreamComponent>(uid, out var blood))
            _bloodstream.TryModifyBleedAmount(uid, -blood.BleedAmount);

        _popup.PopupEntity("Жертвенное слияние: здоровье восстановлено, кровотечения остановлены.", uid, uid);
    }

    private void OnOverloadDamage(EntityUid uid, LifeOverloadComponent comp, ref BeforeDamageChangedEvent args)
    {
        if (args.Damage.Empty || args.Origin is not { } origin || !IsXeno(origin))
            return;

        foreach (var type in args.Damage.DamageDict.Keys.ToList())
        {
            var amount = args.Damage.DamageDict[type].Float();
            args.Damage.DamageDict[type] = FixedPoint2.New(amount * comp.XenoDamageMultiplier);
        }
    }

    public void ApplyOverload(EntityUid target, float seconds, float blur, float slow, bool popup)
    {
        var comp = EnsureComp<LifeOverloadComponent>(target);
        comp.EndTime = _timing.CurTime + TimeSpan.FromSeconds(seconds);

        _movementMod.TryAddMovementSpeedModDuration(target, "FlashSlowdownStatusEffect", TimeSpan.FromSeconds(seconds), slow);

        if (blur > 0f)
        {
            _blurry.SetBlur(target, blur);
            comp.AddedBlur = true;
            comp.BlurMagnitude = blur;
        }

        if (popup)
            _popup.PopupEntity("Перегрузка жизни!", target, target, PopupType.MediumCaution);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<LifeOverloadComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (Deleted(uid) || _timing.CurTime < comp.EndTime)
                continue;

            if (comp.AddedBlur)
                RemComp<BlurryVisionComponent>(uid);

            RemComp<LifeOverloadComponent>(uid);
        }
    }

    private bool IsXeno(EntityUid uid)
    {
        return HasComp<SwarmMinionComponent>(uid) ||
               HasComp<HeartOfTheSwarmComponent>(uid) ||
               _npcFaction.IsMember(uid, XenoFaction);
    }
}
