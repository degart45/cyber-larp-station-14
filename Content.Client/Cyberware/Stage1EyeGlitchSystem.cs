using System;
using System.Collections.Generic;
using System.Numerics;
using Content.Shared.Cyberware.Components;
using Content.Shared.Humanoid;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.GameObjects;
using Robust.Shared.Timing;

namespace Content.Client.Cyberware;

/// <summary>
/// Overload stage glitches on every client: red pixel sparks (stage 1), more frequent
/// sparks (stage 2), green sparks every fourth (stage 3), short head and arm jumps
/// (stage 1+), horizontal glitch slices (stage 1+, with 2-4 layers at stage 3).
/// Active psychosis always counts as stage 3. All effects reset when the stage drops
/// below 1 or the overload marker is removed at the end of the psychosis.
/// </summary>
public sealed partial class Stage1EyeGlitchSystem : EntitySystem
{
    private static readonly Color Red = Color.FromHex("#FF3B30");
    private static readonly Color Green = Color.FromHex("#00FF9D");
    private static readonly float SparkAlpha = 0.9f;
    private static readonly float GlitchLifeSeconds = 0.3f;

    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private sealed class Spark
    {
        public EntityUid Uid;
        public TimeSpan Start;
    }

    private readonly List<Spark> _sparks = new();
    private readonly Dictionary<EntityUid, TimeSpan> _nextGlitch = new();
    private readonly Dictionary<EntityUid, TimeSpan> _headJumpNext = new();
    private readonly Dictionary<EntityUid, TimeSpan> _headJumpUntil = new();
    private readonly Dictionary<EntityUid, TimeSpan> _armJumpNext = new();
    private readonly Dictionary<EntityUid, TimeSpan> _armJumpUntil = new();
    private readonly Dictionary<EntityUid, TimeSpan> _sliceNext = new();
    private readonly Dictionary<EntityUid, TimeSpan> _sliceUntil = new();
    private readonly Dictionary<EntityUid, Dictionary<int, Vector2>> _sliceOffsets = new();
    private int _sparkCount;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<NeuroOverloadComponent, ComponentShutdown>(OnShutdown);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;

        var query = EntityQueryEnumerator<NeuroOverloadComponent>();

        while (query.MoveNext(out var uid, out var overload))
        {
            var stage = NeuroOverloadComponent.GetVisualStage(uid, overload, EntityManager);

            // Below stage 1 everything resets.
            if (stage < 1)
            {
                ResetEntity(uid);
                continue;
            }

            UpdateSlices(uid, now, stage);
            UpdateHeadJump(uid, now);
            UpdateArmJump(uid, now);

            var interval = stage >= 3 ? IntervalStage3()
                : (stage >= 2 ? IntervalFast() : Interval());

            if (!_nextGlitch.TryGetValue(uid, out var next))
            {
                _nextGlitch[uid] = now + interval;
                continue;
            }

            if (now < next)
                continue;

            // Jerky rhythm: stage 1 2.2-3.8 s, stage 2 0.45-0.9 s, stage 3 0.25-0.5 s.
            _nextGlitch[uid] = now + interval;

            SpawnSpark(uid);
        }

        ResetLayerOffsets(now);
        ResetExpiredSlices(now);
        FadeSparks();
    }

    private void OnShutdown(Entity<NeuroOverloadComponent> ent, ref ComponentShutdown args)
    {
        ResetEntity(ent.Owner);
    }

    private void ResetEntity(EntityUid uid)
    {
        if (!TerminatingOrDeleted(uid) && TryComp(uid, out SpriteComponent? sprite))
        {
            if (_headJumpUntil.ContainsKey(uid))
                _sprite.LayerSetOffset((uid, sprite), (int)HumanoidVisualLayers.Head, Vector2.Zero);

            if (_armJumpUntil.ContainsKey(uid))
            {
                _sprite.LayerSetOffset((uid, sprite), (int)HumanoidVisualLayers.RHand, Vector2.Zero);
                _sprite.LayerSetOffset((uid, sprite), (int)HumanoidVisualLayers.LHand, Vector2.Zero);
            }
        }

        _nextGlitch.Remove(uid);
        _headJumpNext.Remove(uid);
        _headJumpUntil.Remove(uid);
        _armJumpNext.Remove(uid);
        _armJumpUntil.Remove(uid);
        _sliceNext.Remove(uid);
        ResetSlices(uid);
    }

    private static TimeSpan NextSliceInterval(int stage)
    {
        return stage >= 3
            ? TimeSpan.FromSeconds(1.0f + Random.Shared.NextSingle() * 1.2f)
            : stage >= 2
                ? TimeSpan.FromSeconds(1.5f + Random.Shared.NextSingle() * 1.5f)
                : TimeSpan.FromSeconds(2.5f + Random.Shared.NextSingle() * 2.0f);
    }

    /// <summary>
    /// Shifts 1-2 body layers at stage 1, 1-3 at stage 2 and 2-4 at stage 3 horizontally
    /// for a couple of frames.
    /// </summary>
    private void UpdateSlices(EntityUid uid, TimeSpan now, int stage)
    {
        if (!_sliceNext.TryGetValue(uid, out var next))
        {
            _sliceNext[uid] = now + NextSliceInterval(stage);
            return;
        }

        if (now < next)
            return;

        _sliceNext[uid] = now + NextSliceInterval(stage);

        if (!TryComp(uid, out SpriteComponent? sprite))
            return;

        // Skip the head and hand layers, they have their own jumps.
        var candidates = new List<int>();
        foreach (var layer in new[]
        {
            HumanoidVisualLayers.Hair,
            HumanoidVisualLayers.Chest,
            HumanoidVisualLayers.RArm,
            HumanoidVisualLayers.LArm,
            HumanoidVisualLayers.RLeg,
            HumanoidVisualLayers.LLeg,
            HumanoidVisualLayers.RFoot,
            HumanoidVisualLayers.LFoot,
        })
        {
            var index = (int)layer;
            if (index < sprite.LayerData.Count)
                candidates.Add(index);
        }

        if (candidates.Count == 0)
            return;

        var minLayers = stage >= 3 ? 2 : 1;
        var maxLayersExclusive = stage >= 3 ? 5 : stage >= 2 ? 4 : 3;
        var count = Math.Min(Random.Shared.Next(minLayers, maxLayersExclusive), candidates.Count);
        var offsets = new Dictionary<int, Vector2>();

        for (var i = 0; i < count; i++)
        {
            var pick = candidates[Random.Shared.Next(candidates.Count)];
            candidates.Remove(pick);

            var shift = Random.Shared.Next(2, 7) * (Random.Shared.Next(2) == 0 ? -1 : 1);
            var offset = new Vector2(shift, 0f);
            offsets[pick] = offset;
            _sprite.LayerSetOffset((uid, sprite), pick, offset);
        }

        _sliceOffsets[uid] = offsets;
        _sliceUntil[uid] = now + TimeSpan.FromSeconds(0.06f);
    }

    private void ResetExpiredSlices(TimeSpan now)
    {
        if (_sliceUntil.Count == 0)
            return;

        var owners = new List<EntityUid>();
        foreach (var (uid, until) in _sliceUntil)
        {
            if (now >= until)
                owners.Add(uid);
        }

        foreach (var uid in owners)
            ResetSlices(uid);
    }

    private void ResetSlices(EntityUid uid)
    {
        if (!_sliceUntil.Remove(uid))
            return;

        if (!_sliceOffsets.TryGetValue(uid, out var offsets))
            return;

        if (!TerminatingOrDeleted(uid) && TryComp(uid, out SpriteComponent? sprite))
        {
            foreach (var index in offsets.Keys)
                _sprite.LayerSetOffset((uid, sprite), index, Vector2.Zero);
        }

        _sliceOffsets.Remove(uid);
    }

    private static TimeSpan Interval()
    {
        var random = new Random();
        return TimeSpan.FromSeconds(2.2f + (float)(random.NextDouble() * 1.6));
    }

    private static TimeSpan IntervalFast()
    {
        var random = new Random();
        return TimeSpan.FromSeconds(0.45f + (float)(random.NextDouble() * 0.45));
    }

    private static TimeSpan IntervalStage3()
    {
        var random = new Random();
        return TimeSpan.FromSeconds(0.25f + (float)(random.NextDouble() * 0.25));
    }

    private static TimeSpan NextHeadInterval()
    {
        var random = new Random();
        return TimeSpan.FromSeconds(1f + (float)(random.NextDouble() * 1.0));
    }

    private static TimeSpan NextArmInterval()
    {
        var random = new Random();
        return TimeSpan.FromSeconds(0.8f + (float)(random.NextDouble() * 0.7));
    }

    private void SpawnSpark(EntityUid owner)
    {
        if (!TryComp(owner, out TransformComponent? xform))
            return;

        if (!TryComp(owner, out SpriteComponent? ownerSprite))
            return;

        // Jerky 1-2 px offset of the spark from the body.
        var offset = new Vector2(RandomJerkValue(), RandomJerkValue());

        var ghostUid = Spawn(null, xform.Coordinates.Offset(offset));
        _transform.SetLocalRotation(ghostUid, xform.LocalRotation);

        var sprite = AddComp<SpriteComponent>(ghostUid);
        _sprite.CopySprite((owner, ownerSprite), (ghostUid, sprite));

        // Every fourth spark on stage 3+ is green.
        var color = (_sparkCount++ % 4) == 0 ? Green : Red;

        foreach (var layer in sprite.LayerData)
            _sprite.LayerSetColor(layer, color);

        _sprite.SetColor((ghostUid, sprite), Color.White.WithAlpha(SparkAlpha));
        _sparks.Add(new Spark { Uid = ghostUid, Start = _timing.CurTime });
    }

    private static int RandomJerkValue()
    {
        var values = new[] { -2, -1, 1, 2 };
        return values[new Random().Next(values.Length)];
    }

    private static int RandomJumpValue()
    {
        var values = new[] { -3, -2, 2, 3 };
        return values[new Random().Next(values.Length)];
    }

    private static int RandomArmJumpValue()
    {
        var values = new[] { -5, -4, -3, 3, 4, 5 };
        return values[new Random().Next(values.Length)];
    }
    private void UpdateHeadJump(EntityUid uid, TimeSpan now)
    {
        if (!_headJumpNext.ContainsKey(uid))
        {
            _headJumpNext[uid] = now + NextHeadInterval();
            return;
        }

        if (now < _headJumpNext[uid])
            return;

        // Start a short head jump: shift the head layer by 2-3 px.
        _headJumpNext[uid] = now + NextHeadInterval();

        if (!TryComp(uid, out SpriteComponent? sprite))
            return;

        var offset = new Vector2(RandomJumpValue(), RandomJumpValue());
        _sprite.LayerSetOffset((uid, sprite), (int)HumanoidVisualLayers.Head, offset);

        // The jump lasts 1-2 frames, then the offset is reset.
        _headJumpUntil[uid] = now + TimeSpan.FromSeconds(0.05f);
    }

    private void UpdateArmJump(EntityUid uid, TimeSpan now)
    {
        if (!_armJumpNext.ContainsKey(uid))
        {
            _armJumpNext[uid] = now + NextArmInterval();
            return;
        }

        if (now < _armJumpNext[uid])
            return;

        // Start a short arm jump: shift the hand layers by 3-5 px.
        _armJumpNext[uid] = now + NextArmInterval();

        if (!TryComp(uid, out SpriteComponent? sprite))
            return;

        var offset = new Vector2(RandomArmJumpValue(), RandomArmJumpValue());
        _sprite.LayerSetOffset((uid, sprite), (int)HumanoidVisualLayers.RHand, offset);
        _sprite.LayerSetOffset((uid, sprite), (int)HumanoidVisualLayers.LHand, offset);

        // The jump lasts 1-2 frames, then the offset is reset.
        _armJumpUntil[uid] = now + TimeSpan.FromSeconds(0.05f);
    }

    private void ResetLayerOffsets(TimeSpan now)
    {
        var headUids = new List<EntityUid>();
        foreach (var uid in _headJumpUntil.Keys)
            headUids.Add(uid);

        for (var i = headUids.Count - 1; i >= 0; i--)
        {
            var uid = headUids[i];

            if (now < _headJumpUntil[uid])
                continue;

            if (TryComp(uid, out SpriteComponent? sprite))
                _sprite.LayerSetOffset((uid, sprite), (int)HumanoidVisualLayers.Head, Vector2.Zero);

            _headJumpUntil.Remove(uid);
        }

        var armUids = new List<EntityUid>();
        foreach (var uid in _armJumpUntil.Keys)
            armUids.Add(uid);

        for (var i = armUids.Count - 1; i >= 0; i--)
        {
            var uid = armUids[i];

            if (now < _armJumpUntil[uid])
                continue;

            if (TryComp(uid, out SpriteComponent? sprite))
            {
                _sprite.LayerSetOffset((uid, sprite), (int)HumanoidVisualLayers.RHand, Vector2.Zero);
                _sprite.LayerSetOffset((uid, sprite), (int)HumanoidVisualLayers.LHand, Vector2.Zero);
            }

            _armJumpUntil.Remove(uid);
        }
    }

    private void FadeSparks()
    {
        var now = _timing.CurTime;

        for (var i = _sparks.Count - 1; i >= 0; i--)
        {
            var spark = _sparks[i];
            var age = (float)(now - spark.Start).TotalSeconds;

            if (age >= GlitchLifeSeconds || TerminatingOrDeleted(spark.Uid))
            {
                if (!TerminatingOrDeleted(spark.Uid))
                    Del(spark.Uid);

                _sparks.RemoveAt(i);
                continue;
            }

            if (TryComp<SpriteComponent>(spark.Uid, out var sprite))
            {
                var alpha = SparkAlpha * (1f - age / GlitchLifeSeconds);
                _sprite.SetColor((spark.Uid, sprite), Color.White.WithAlpha(alpha));
            }
        }
    }
}
