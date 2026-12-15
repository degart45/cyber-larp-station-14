using System.Numerics;
using Content.Shared.Cyberware.Components;
using Content.Shared.Mobs.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Timing;

namespace Content.Shared.Cyberware;

/// <summary>
/// Shared cyber leap movement. The client and the server both know the target distance, the
/// flight collision mask and the stop point, so the client does not run ahead and get pulled back.
/// </summary>
public sealed partial class SharedCyberLeapSystem : EntitySystem
{
    /// <summary>Physics needs a moment to build up speed before the stuck check is meaningful.</summary>
    private static readonly TimeSpan StuckGraceTime = TimeSpan.FromSeconds(0.05);

    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private IGameTiming _timing = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<ActiveCyberLeapComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var leap, out var xform))
        {
            if (TerminatingOrDeleted(uid))
                continue;

            var position = _transform.GetWorldPosition(xform);

            if (!leap.Initialized)
            {
                leap.LastPosition = position;
                leap.Initialized = true;
            }

            var travelled = (position - leap.StartPosition).Length();
            var moved = (position - leap.LastPosition).Length();
            leap.LastPosition = position;

            if (!leap.MaskApplied && leap.FlightMask != 0)
            {
                ApplyFlightMask(uid, leap);
                leap.MaskApplied = true;
            }

            // A body that hits a wall stops moving: end the leap before it slides along.
            var stuck = now - leap.StartTime > StuckGraceTime && moved < leap.StuckEpsilon;

            if (travelled >= leap.TargetDistance || stuck || now >= leap.EndTime)
                EndLeap(uid);
        }

        // A body in a leap that is no longer alive must not keep flying.
        var dying = EntityQueryEnumerator<ActiveCyberLeapComponent>();
        while (dying.MoveNext(out var uid, out _))
        {
            if (TerminatingOrDeleted(uid))
                continue;

            if (!_mobState.IsAlive(uid))
                EndLeap(uid);
        }
    }

    private void ApplyFlightMask(EntityUid uid, ActiveCyberLeapComponent leap)
    {
        if (!TryComp<FixturesComponent>(uid, out var fixtures))
            return;

        if (!TryComp<PhysicsComponent>(uid, out var body))
            return;

        foreach (var (id, fixture) in fixtures.Fixtures)
            _physics.SetCollisionMask(uid, id, fixture, leap.FlightMask, fixtures, body);
    }

    /// <summary>Drops the leap state, kills the flight velocity and restores the normal collisions.</summary>
    private void EndLeap(EntityUid uid)
    {
        if (!TryComp<ActiveCyberLeapComponent>(uid, out var leap))
            return;

        PhysicsComponent? body = null;
        if (TryComp<PhysicsComponent>(uid, out var physics))
        {
            body = physics;
            _physics.SetLinearVelocity(uid, Vector2.Zero, body: physics);
            _physics.SetBodyStatus(uid, physics, leap.OriginalBodyStatus);
        }

        if (TryComp<FixturesComponent>(uid, out var fixtures))
        {
            foreach (var (id, fixture) in fixtures.Fixtures)
            {
                _physics.SetCollisionMask(uid, id, fixture, leap.OriginalMask, fixtures, body);
                _physics.SetCollisionLayer(uid, id, fixture, leap.OriginalLayer, fixtures, body);
            }
        }

        RemComp<ActiveCyberLeapComponent>(uid);
    }
}
