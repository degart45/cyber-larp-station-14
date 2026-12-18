using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Numerics;
using Content.Server.Actions;
using Content.Shared.Cyberware;
using Content.Shared.Cyberware.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Mobs.Components;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Content.Shared.Stunnable;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.Cyberware;

/// <summary>
/// Monowire whip: targets a point on the ground, shows a short telegraph and then shocks
/// everything in a small radius around the point. The whip never uses the hands.
/// </summary>
public sealed partial class MonowireWhipSystem : EntitySystem
{
    private static readonly EntProtoId WhipAction = "ActionCyberMonowireWhip";

    private const string TelegraphProto = "EffectCyberWhipTelegraph";
    private const string StrikeProto = "EffectCyberWhipStrike";

    private const int WhipWallMask = (int) (CollisionGroup.Impassable | CollisionGroup.Opaque);
    private const float WhipWallPadding = 0.25f;

    private static readonly SoundSpecifier TensionSound = new SoundPathSpecifier("/Audio/Items/bow_pull.ogg");
    private static readonly SoundSpecifier SlashSound = new SoundPathSpecifier("/Audio/Weapons/slash.ogg");

    [Dependency] private ActionsSystem _actions = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStaminaSystem _stamina = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private IGameTiming _timing = default!;

    /// <summary>Action entity granted for an installed implant.</summary>
    private readonly Dictionary<EntityUid, (EntityUid Owner, EntityUid Action)> _granted = new();

    public override void Initialize()
    {
        base.Initialize();

        // A plain (non component) subscription: the cyberware system already owns the
        // component-scoped subscription for this event.
        SubscribeLocalEvent<CyberwareChangedEvent>(OnCyberwareChanged);
        SubscribeLocalEvent<CyberwareContainerComponent, CyberwareMonowireWhipActionEvent>(OnWhip);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;

        var query = EntityQueryEnumerator<CyberwareContainerComponent>();
        while (query.MoveNext(out _, out var container))
        {
            if (!TryGetImplant(container, out var whip, out var quality, out var overclocked))
                continue;

            if (whip.Charges >= whip.MaxCharges)
                continue;

            if (now < whip.NextCharge)
                continue;

            whip.Charges++;
            whip.NextCharge = now + TimeSpan.FromSeconds(GetRecharge(whip, quality, overclocked));
        }

        var visuals = EntityQueryEnumerator<ActiveMonowireWhipComponent>();
        while (visuals.MoveNext(out var uid, out var active))
        {
            if (now >= active.EndTime)
                RemComp<ActiveMonowireWhipComponent>(uid);
        }
    }

    private void OnCyberwareChanged(CyberwareChangedEvent ev)
    {
        if (!TryComp<CyberwareContainerComponent>(ev.Patient, out var container))
            return;

        var installed = new HashSet<EntityUid>();

        foreach (var net in container.Slots.Values)
        {
            var implant = GetEntity(net);

            if (TerminatingOrDeleted(implant) || !HasComp<CyberImplantMonowireWhipComponent>(implant))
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
            if (TryComp<CyberImplantMonowireWhipComponent>(implant, out var whip) && !whip.Initialized)
            {
                whip.Charges = whip.MaxCharges;
                whip.Initialized = true;
            }

            if (_granted.ContainsKey(implant))
                continue;

            EntityUid? actionId = null;
            if (!_actions.AddAction(ev.Patient, ref actionId, WhipAction) || actionId == null)
                continue;

            _granted[implant] = (ev.Patient, actionId.Value);
        }
    }

    private void OnWhip(Entity<CyberwareContainerComponent> ent, ref CyberwareMonowireWhipActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        var user = ent.Owner;

        if (TerminatingOrDeleted(user))
            return;

        if (HasComp<CyberwareAbilitiesLockedComponent>(user))
            return;

        if (!TryGetImplant(ent.Comp, out var whip, out var quality, out var overclocked))
            return;

        if (!whip.Initialized)
        {
            whip.Charges = whip.MaxCharges;
            whip.Initialized = true;
        }

        var xform = Transform(user);
        var userPos = _transform.GetWorldPosition(xform);
        var direction = _transform.GetWorldRotation(xform).ToWorldVec();
        var hasDirection = false;
        var maxDistance = whip.Range;

        if (args.Target is { } cursorCoords)
        {
            var cursorMap = _transform.ToMapCoordinates(cursorCoords);

            if (cursorMap.MapId == xform.MapID)
            {
                var offset = cursorMap.Position - userPos;
                var length = offset.Length();

                if (length > 0.001f)
                {
                    direction = offset / length;
                    maxDistance = MathF.Min(length, whip.Range);
                    hasDirection = true;
                }
                else
                {
                    // Cursor sits exactly on the owner: no travel, hit the feet.
                    direction = Vector2.Zero;
                    maxDistance = 0f;
                    hasDirection = true;
                }
            }
        }

        if (!hasDirection)
        {
            if (direction.LengthSquared() < 0.0001f)
                return;

            direction = Vector2.Normalize(direction);
            maxDistance = whip.Range;
        }

        // Stop the whip at the first wall or closed door before the chosen point,
        // so neither the visual nor the damage radius goes through walls.
        var targetPos = userPos;

        if (direction == Vector2.Zero || maxDistance <= 0f)
        {
            targetPos = userPos;
        }
        else
        {
            var ray = new CollisionRay(userPos, direction, WhipWallMask);
            var hits = _physics.IntersectRay(xform.MapID, ray, maxDistance, user, true).ToList();

            if (hits.Count > 0)
            {
                targetPos = hits[0].HitPos - direction * WhipWallPadding;

                if (Vector2.Dot(targetPos - userPos, direction) < 0f)
                    targetPos = userPos;
            }
            else
            {
                targetPos = userPos + direction * maxDistance;
            }
        }

        var target = new MapCoordinates(targetPos, xform.MapID);

        if (whip.Charges <= 0)
        {
            _popup.PopupEntity(Loc.GetString("cyberware-monowire-no-charges"), user, user, PopupType.SmallCaution);
            return;
        }

        whip.Charges--;

        _actions.SetUseDelay(args.Action.Owner, TimeSpan.FromSeconds(GetCooldown(whip, quality, overclocked)));

        _popup.PopupEntity(
            Loc.GetString("cyberware-monowire-charges", ("charges", whip.Charges), ("max", whip.MaxCharges)),
            user,
            user,
            PopupType.Small);

        var now = _timing.CurTime;
        var active = EnsureComp<ActiveMonowireWhipComponent>(user);
        active.Target = target.Position;
        active.StartTime = now;
        active.StrikeTime = now + TimeSpan.FromSeconds(whip.TelegraphDelay);
        active.EndTime = active.StrikeTime + TimeSpan.FromSeconds(0.3f);
        active.Radius = whip.Radius;
        Dirty(user, active);

        // Telegraph: a bright, animated marker at the point before the strike lands.
        var telegraph = Spawn(TelegraphProto, _transform.ToCoordinates(target));
        _audio.PlayPvs(TensionSound, telegraph);

        var heat = GetHeatDamage(whip, quality, overclocked);
        var radius = whip.Radius;
        var staminaDamage = whip.StaminaDamage;

        Timer.Spawn(TimeSpan.FromSeconds(whip.TelegraphDelay), () =>
        {
            if (TerminatingOrDeleted(user))
                return;

            Strike(target, radius, staminaDamage, heat, user);
        });
    }

    private void Strike(MapCoordinates target, float radius, float staminaDamage, float heat, EntityUid user)
    {
        var strike = Spawn(StrikeProto, _transform.ToCoordinates(target));
        _audio.PlayPvs(SlashSound, strike);

        foreach (var (victim, _) in _lookup.GetEntitiesInRange<MobStateComponent>(target, radius))
        {
            if (victim == user)
                continue;

            // An active cyberpsychosis takes only its own capped overheat tick.
            if (HasComp<ActiveCyberpsychoComponent>(victim))
                continue;

            _stamina.TakeStaminaDamage(victim, staminaDamage, source: user);

            var damage = new DamageSpecifier { DamageDict = { ["Heat"] = heat } };
            _damageable.TryChangeDamage(victim, damage, origin: user);
        }
    }

    private bool TryGetImplant(
        CyberwareContainerComponent container,
        [NotNullWhen(true)] out CyberImplantMonowireWhipComponent? whip,
        out CyberwareQuality quality,
        out bool overclocked)
    {
        whip = null;
        quality = CyberwareQuality.Standard;
        overclocked = false;

        foreach (var net in container.Slots.Values)
        {
            var implant = GetEntity(net);

            if (!TryComp<CyberImplantMonowireWhipComponent>(implant, out whip))
                continue;

            if (TryComp<CyberImplantComponent>(implant, out var implantComp))
                quality = implantComp.Quality;

            overclocked = IsOverclocked(container, whip);
            return true;
        }

        return false;
    }

    private static bool IsOverclocked(CyberwareContainerComponent container, CyberImplantMonowireWhipComponent whip)
    {
        if (container.MaxNeuralLoad <= 0f)
            return false;

        return container.CurrentLoad >= container.MaxNeuralLoad * whip.OverclockedLoadRatio;
    }

    private static float GetHeatDamage(CyberImplantMonowireWhipComponent whip, CyberwareQuality quality, bool overclocked)
    {
        if (overclocked)
            return whip.OverclockedHeatDamage;

        return quality switch
        {
            CyberwareQuality.Poor => whip.PoorHeatDamage,
            CyberwareQuality.High => whip.HighHeatDamage,
            _ => whip.StandardHeatDamage,
        };
    }

    private static float GetCooldown(CyberImplantMonowireWhipComponent whip, CyberwareQuality quality, bool overclocked)
    {
        if (overclocked)
            return whip.OverclockedCooldown;

        return quality switch
        {
            CyberwareQuality.High => whip.HighCooldown,
            _ => whip.StandardCooldown,
        };
    }

    private static float GetRecharge(CyberImplantMonowireWhipComponent whip, CyberwareQuality quality, bool overclocked)
    {
        if (overclocked)
            return whip.OverclockedRecharge;

        return quality switch
        {
            CyberwareQuality.Poor => whip.PoorRecharge,
            CyberwareQuality.High => whip.HighRecharge,
            _ => whip.StandardRecharge,
        };
    }
}
