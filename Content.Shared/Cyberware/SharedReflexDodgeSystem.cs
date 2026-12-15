using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Numerics;
using Content.Shared.Actions;
using Content.Shared.Cyberware.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.Physics;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Shared.Cyberware;

/// <summary>
/// Shared reflex dodge movement. The action gives a short physical side-step, the body gets a
/// brief projectile and melee immunity, and the client sees the same state as the server.
/// </summary>
public sealed partial class SharedReflexDodgeSystem : EntitySystem
{
    private const int WallMask = (int) (CollisionGroup.Impassable | CollisionGroup.InteractImpassable);
    private const float WallProbeDistance = 2f;

    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private INetManager _net = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CyberwareContainerComponent, CyberwareReflexDodgeActionEvent>(OnDodge);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<ActiveReflexDodgeComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var dodge, out _))
        {
            if (TerminatingOrDeleted(uid))
                continue;

            if (!dodge.DashEnded && now >= dodge.DashEndTime)
            {
                if (TryComp<PhysicsComponent>(uid, out var physics))
                {
                    _physics.SetLinearVelocity(uid, Vector2.Zero, body: physics);
                    _physics.SetBodyStatus(uid, physics, BodyStatus.OnGround);
                }

                dodge.DashEnded = true;
            }

            if (now >= dodge.IframeEnd || !_mobState.IsAlive(uid))
                RemComp<ActiveReflexDodgeComponent>(uid);
        }
    }

    private void OnDodge(Entity<CyberwareContainerComponent> ent, ref CyberwareReflexDodgeActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        var user = ent.Owner;

        if (HasComp<ActiveReflexDodgeComponent>(user) || !_mobState.IsAlive(user))
            return;

        if (!TryGetImplant(ent.Comp, out var dodge, out var quality, out var overclocked))
            return;

        if (!TryComp<PhysicsComponent>(user, out var physics))
            return;

        var xform = Transform(user);

        // An instant action has no world target. The body faces the cursor in normal play, so
        // its world rotation is the direction the client used to press the button.
        var forward = _transform.GetWorldRotation(xform).ToWorldVec();

        if (forward.LengthSquared() < 0.001f)
            return;

        forward = Vector2.Normalize(forward);

        var left = new Vector2(-forward.Y, forward.X);
        var right = new Vector2(forward.Y, -forward.X);

        Vector2 side;

        if (TryComp<InputMoverComponent>(user, out var mover))
        {
            var wish = _transform.GetWorldRotation(xform).RotateVec(mover.WishDir);

            if (Vector2.Dot(wish, left) > 0.3f)
                side = left;
            else if (Vector2.Dot(wish, right) > 0.3f)
                side = right;
            else
                side = PickFreeSide(user, xform.MapID, _transform.GetWorldPosition(xform), left, right)
                       ?? (_random.Prob(0.5f) ? left : right);
        }
        else
        {
            side = PickFreeSide(user, xform.MapID, _transform.GetWorldPosition(xform), left, right)
                   ?? (_random.Prob(0.5f) ? left : right);
        }

        var distance = GetDistance(dodge, quality, overclocked);
        var duration = MathF.Max(0.05f, dodge.Duration);
        var speed = distance / duration;

        _physics.SetLinearVelocity(user, side * speed, body: physics);

        // Being in the air keeps pressure plates, mines and bear traps from triggering.
        _physics.SetBodyStatus(user, physics, BodyStatus.InAir);

        var now = _timing.CurTime;
        var active = EnsureComp<ActiveReflexDodgeComponent>(user);
        active.Direction = side;
        active.Speed = speed;
        active.Distance = distance;
        active.StartTime = now;
        active.DashEndTime = now + TimeSpan.FromSeconds(duration);
        active.IframeEnd = now + TimeSpan.FromSeconds(dodge.IframeDuration);
        active.DashEnded = false;
        active.GhostCount = dodge.GhostCount;
        active.Action = args.Action.Owner;
        active.Rewarded = false;
        Dirty(user, active);

        if (_net.IsServer)
        {
            ent.Comp.TemporaryLoad += 15f;
            ent.Comp.TemporaryLoadEnd = now + TimeSpan.FromSeconds(12);
            Dirty(user, ent.Comp);
        }

        _actions.SetUseDelay(args.Action.Owner, TimeSpan.FromSeconds(GetCooldown(dodge, quality, overclocked)));
    }

    private Vector2? PickFreeSide(EntityUid user, MapId mapId, Vector2 origin, Vector2 left, Vector2 right)
    {
        var leftBlocked = IsBlocked(user, mapId, origin, left);
        var rightBlocked = IsBlocked(user, mapId, origin, right);

        if (leftBlocked == rightBlocked)
            return null;

        return leftBlocked ? right : left;
    }

    private bool IsBlocked(EntityUid user, MapId mapId, Vector2 origin, Vector2 direction)
    {
        var ray = new CollisionRay(origin, direction, WallMask);
        return _physics.IntersectRay(mapId, ray, WallProbeDistance, user, true).Any();
    }

    private bool TryGetImplant(
        CyberwareContainerComponent container,
        [NotNullWhen(true)] out CyberImplantReflexDodgerComponent? dodge,
        out CyberwareQuality quality,
        out bool overclocked)
    {
        dodge = null;
        quality = CyberwareQuality.Standard;
        overclocked = false;

        foreach (var net in container.Slots.Values)
        {
            var implant = GetEntity(net);

            if (!TryComp<CyberImplantReflexDodgerComponent>(implant, out dodge))
                continue;

            if (TryComp<CyberImplantComponent>(implant, out var implantComp))
                quality = implantComp.Quality;

            overclocked = IsOverclocked(container, dodge);
            return true;
        }

        return false;
    }

    private static bool IsOverclocked(CyberwareContainerComponent container, CyberImplantReflexDodgerComponent dodge)
    {
        if (container.MaxNeuralLoad <= 0f)
            return false;

        return container.CurrentLoad >= container.MaxNeuralLoad * dodge.OverclockedLoadRatio;
    }

    private static float GetDistance(CyberImplantReflexDodgerComponent dodge, CyberwareQuality quality, bool overclocked)
    {
        if (overclocked)
            return dodge.OverclockedDistance;

        return quality switch
        {
            CyberwareQuality.High => dodge.HighDistance,
            _ => dodge.Distance,
        };
    }

    private static float GetCooldown(CyberImplantReflexDodgerComponent dodge, CyberwareQuality quality, bool overclocked)
    {
        if (overclocked)
            return dodge.OverclockedCooldown;

        return quality switch
        {
            CyberwareQuality.Poor => dodge.PoorCooldown,
            CyberwareQuality.High => dodge.HighCooldown,
            _ => dodge.StandardCooldown,
        };
    }
}
