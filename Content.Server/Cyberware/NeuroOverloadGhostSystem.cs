using System.Numerics;
using Content.Shared.Cyberware.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Timing;

namespace Content.Server.Cyberware;

/// <summary>
/// Spawns networked overload hallucinations: duplicate silhouettes at stage 3 and a second
/// eye at stage 2+. Markers follow the body, expire by time and are visible to all clients.
/// </summary>
public sealed partial class NeuroOverloadGhostSystem : EntitySystem
{
    private const float DoubleAlpha = 0.25f;
    private const float DoubleMinLife = 0.5f;
    private const float DoubleMaxLife = 1.0f;
    private const float DoubleMinInterval = 1.0f;
    private const float DoubleMaxInterval = 2.0f;

    /// <summary>Pixels per tile; offsets below are given in pixels.</summary>
    private const float PixelsPerTile = 32f;

    private const float EyeAlpha = 0.4f;
    private const float EyeMinLife = 0.033f;
    private const float EyeMaxLife = 0.066f;
    private const float EyeMinInterval = 0.7f;
    private const float EyeMaxInterval = 1.4f;

    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private readonly Dictionary<EntityUid, TimeSpan> _nextDouble = new();
    private readonly Dictionary<EntityUid, TimeSpan> _nextEye = new();
    private readonly List<GhostRecord> _ghosts = new();
    private readonly List<EntityUid> _forget = new();

    private sealed class GhostRecord
    {
        public EntityUid Owner;
        public EntityUid Uid;
        public TimeSpan Expire;
        public Vector2 LocalOffset;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;

        UpdateGhosts(now);

        var query = EntityQueryEnumerator<NeuroOverloadComponent>();
        while (query.MoveNext(out var uid, out var overload))
        {
            if (TerminatingOrDeleted(uid))
                continue;

            var stage = NeuroOverloadComponent.GetVisualStage(uid, overload, EntityManager);

            if (stage < 3)
                _nextDouble.Remove(uid);
            else
                TickDoubles(uid, now);

            if (stage < 2)
                _nextEye.Remove(uid);
            else
                TickEye(uid, now);
        }

        CleanupRemovedBodies();
    }

    private void CleanupRemovedBodies()
    {
        _forget.Clear();

        foreach (var uid in _nextDouble.Keys)
        {
            if (TerminatingOrDeleted(uid) || !HasComp<NeuroOverloadComponent>(uid))
                _forget.Add(uid);
        }

        foreach (var uid in _forget)
            _nextDouble.Remove(uid);

        _forget.Clear();

        foreach (var uid in _nextEye.Keys)
        {
            if (TerminatingOrDeleted(uid) || !HasComp<NeuroOverloadComponent>(uid))
                _forget.Add(uid);
        }

        foreach (var uid in _forget)
            _nextEye.Remove(uid);
    }

    private static TimeSpan NextDoubleInterval()
    {
        return TimeSpan.FromSeconds(DoubleMinInterval + Random.Shared.NextSingle() * (DoubleMaxInterval - DoubleMinInterval));
    }

    private static TimeSpan NextEyeInterval()
    {
        return TimeSpan.FromSeconds(EyeMinInterval + Random.Shared.NextSingle() * (EyeMaxInterval - EyeMinInterval));
    }

    private void TickDoubles(EntityUid owner, TimeSpan now)
    {
        if (!_nextDouble.TryGetValue(owner, out var next))
        {
            _nextDouble[owner] = now + NextDoubleInterval();
            return;
        }

        if (now < next)
            return;

        _nextDouble[owner] = now + NextDoubleInterval();

        var count = Random.Shared.Next(1, 3);

        for (var i = 0; i < count; i++)
        {
            var side = i == 0 ? 1f : -1f;
            var offsetPixels = new Vector2(
                side * (6f + Random.Shared.NextSingle() * 8f),
                (Random.Shared.NextSingle() - 0.5f) * 5f);

            SpawnGhost(
                owner,
                offsetPixels / PixelsPerTile,
                DoubleAlpha,
                DoubleMinLife + Random.Shared.NextSingle() * (DoubleMaxLife - DoubleMinLife),
                false,
                new Vector2(0.03f, 0.015f),
                Random.Shared.NextSingle() * MathF.Tau,
                now);
        }
    }

    private void TickEye(EntityUid owner, TimeSpan now)
    {
        if (!_nextEye.TryGetValue(owner, out var next))
        {
            _nextEye[owner] = now + NextEyeInterval();
            return;
        }

        if (now < next)
            return;

        _nextEye[owner] = now + NextEyeInterval();

        var offsetPixels = new Vector2(
            1f + Random.Shared.NextSingle(),
            0.5f + Random.Shared.NextSingle() * 0.5f);

        SpawnGhost(
            owner,
            offsetPixels / PixelsPerTile,
            EyeAlpha,
            EyeMinLife + Random.Shared.NextSingle() * (EyeMaxLife - EyeMinLife),
            true,
            Vector2.Zero,
            0f,
            now);
    }

    private void SpawnGhost(
        EntityUid owner,
        Vector2 localOffset,
        float alpha,
        float life,
        bool eyeOnly,
        Vector2 swayAmplitude,
        float phase,
        TimeSpan now)
    {
        if (!TryComp(owner, out TransformComponent? xform))
            return;

        var coords = xform.Coordinates.Offset(Rotate(localOffset, xform.LocalRotation));
        var marker = Spawn(null, coords);
        _transform.SetLocalRotation(marker, xform.LocalRotation);

        var ghost = AddComp<CyberwareGlitchGhostComponent>(marker);
        ghost.Source = GetNetEntity(owner);
        ghost.EyeOnly = eyeOnly;
        ghost.Alpha = alpha;
        ghost.Life = life;
        ghost.Phase = phase;
        ghost.SwayAmplitude = swayAmplitude;
        Dirty(marker, ghost);

        _ghosts.Add(new GhostRecord
        {
            Owner = owner,
            Uid = marker,
            Expire = now + TimeSpan.FromSeconds(life),
            LocalOffset = localOffset,
        });
    }

    private void UpdateGhosts(TimeSpan now)
    {
        for (var i = _ghosts.Count - 1; i >= 0; i--)
        {
            var ghost = _ghosts[i];

            if (now >= ghost.Expire
                || TerminatingOrDeleted(ghost.Uid)
                || TerminatingOrDeleted(ghost.Owner)
                || !TryComp(ghost.Owner, out TransformComponent? xform))
            {
                if (!TerminatingOrDeleted(ghost.Uid))
                    Del(ghost.Uid);

                _ghosts.RemoveAt(i);
                continue;
            }

            // Keep the hallucination beside the body while it lives.
            _transform.SetCoordinates(ghost.Uid, xform.Coordinates.Offset(Rotate(ghost.LocalOffset, xform.LocalRotation)));
            _transform.SetLocalRotation(ghost.Uid, xform.LocalRotation);
        }
    }

    private static Vector2 Rotate(Vector2 vector, Angle angle)
    {
        var cos = MathF.Cos((float)angle.Theta);
        var sin = MathF.Sin((float)angle.Theta);
        return new Vector2(vector.X * cos - vector.Y * sin, vector.X * sin + vector.Y * cos);
    }
}
