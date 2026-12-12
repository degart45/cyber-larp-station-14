using System.Linq;
using System.Numerics;
using Content.Shared.Cyberware.Components;
using Content.Shared.Projectiles;
using Robust.Shared.Timing;
using Robust.Shared.GameObjects;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;

namespace Content.Shared.Cyberware;

/// <summary>
/// Slows bullets and other projectiles that fly into a sandevistan field and gives them their
/// original speed back when they leave it or the implant switches off. Runs on both sides so the
/// predicted client copy flies at the same speed as the authoritative one.
/// </summary>
public sealed partial class SandevistanProjectileSlowSystem : EntitySystem
{
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private IGameTiming _timing = default!;

    /// <summary>Original speed of every projectile that is currently slowed.</summary>
    private readonly Dictionary<EntityUid, Vector2> _original = new();

    private readonly List<EntityUid> _stale = new();

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var fields = new List<(Vector2 Position, float Radius, float Factor)>();

        var fieldQuery = EntityQueryEnumerator<ActiveSandevistanComponent, TransformComponent>();
        while (fieldQuery.MoveNext(out _, out var active, out var fieldXform))
        {
            // Ignore fields whose run has already expired (component removal may lag).
            if (active.EndTime != TimeSpan.Zero && active.EndTime <= _timing.CurTime)
                continue;

            fields.Add((_transform.GetWorldPosition(fieldXform), active.Radius, active.ProjectileSpeedMultiplier));
        }

        // No active sandevistan anywhere: make sure every projectile we slowed earlier
        // gets its original speed back instead of staying slowed forever.
        if (fields.Count == 0)
        {
            foreach (var (uid, original) in _original.ToArray())
            {
                if (TryComp<PhysicsComponent>(uid, out var body))
                    _physics.SetLinearVelocity(uid, original, body: body);
            }
            _original.Clear();
            return;
        }

        var query = EntityQueryEnumerator<ProjectileComponent, PhysicsComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var body, out var xform))
        {
            var position = _transform.GetWorldPosition(xform);
            var factor = 1f;

            foreach (var zone in fields)
            {
                if ((position - zone.Position).LengthSquared() <= zone.Radius * zone.Radius)
                {
                    factor = zone.Factor;
                    break;
                }
            }

            if (factor < 1f)
            {
                if (_original.ContainsKey(uid))
                    continue;

                _original[uid] = body.LinearVelocity;
                _physics.SetLinearVelocity(uid, body.LinearVelocity * factor, body: body);
            }
            else if (_original.TryGetValue(uid, out var original))
            {
                _physics.SetLinearVelocity(uid, original, body: body);
                _original.Remove(uid);
            }
        }

        // Drop bookkeeping of projectiles that no longer exist or have stopped.
        _stale.Clear();

        foreach (var (uid, _) in _original)
        {
            if (!TryComp<ProjectileComponent>(uid, out var projectile) || projectile.ProjectileSpent)
                _stale.Add(uid);
        }

        foreach (var uid in _stale)
        {
            _original.Remove(uid);
        }
    }
}
