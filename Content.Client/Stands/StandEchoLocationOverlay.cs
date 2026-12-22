using System.Collections.Generic;
using System.Numerics;
using Content.Shared.Stands;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Enums;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Timing;

namespace Content.Client.Stands;

/// <summary>
/// Echo location of the sound stand: draws a cyan silhouette of every moving entity in range,
/// even through walls. Works for the stand owner and for the stand itself.
/// </summary>
public sealed partial class StandEchoLocationOverlay : Overlay
{
    private static readonly Color EchoColor = Color.FromHex("#5ce1ff");

    [Dependency] private IEntityManager _entManager = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IGameTiming _timing = default!;

    private readonly SharedTransformSystem _transform;
    private readonly SpriteSystem _sprite;

    private readonly Dictionary<EntityUid, (Vector2 Pos, MapId Map, TimeSpan Time)> _samples = new();

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    public StandEchoLocationOverlay()
    {
        IoCManager.InjectDependencies(this);
        _transform = _entManager.System<SharedTransformSystem>();
        _sprite = _entManager.System<SpriteSystem>();
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var local = _player.LocalEntity;

        if (local == null
            || !_entManager.HasComponent<StandEchoLocationComponent>(local.Value)
            || !_entManager.TryGetComponent<TransformComponent>(local.Value, out var localXform)
            || localXform.MapID != args.MapId)
        {
            _samples.Clear();
            return;
        }

        var now = _timing.CurTime;
        var center = _transform.GetWorldPosition(localXform);
        var worldHandle = args.WorldHandle;
        worldHandle.SetTransform(Matrix3x2.Identity);
        var eyeRotation = args.Viewport.Eye?.Rotation ?? Angle.Zero;
        var query = _entManager.EntityQueryEnumerator<SpriteComponent, TransformComponent>();

        while (query.MoveNext(out var uid, out var sprite, out var xform))
        {
            if (uid == local.Value || xform.MapID != args.MapId)
                continue;

            // Skip stands themselves and entities inside containers or inventories.
            if (_entManager.HasComponent<StandComponent>(uid))
                continue;
            if (xform.ParentUid != xform.GridUid && xform.ParentUid != xform.MapUid)
                continue;

            var worldPosRot = _transform.GetWorldPositionRotation(xform);
            var position = worldPosRot.WorldPosition;

            if ((position - center).Length() > StandEchoLocationComponent.DefaultRange)
            {
                _samples.Remove(uid);
                continue;
            }

            var moving = false;
            if (_samples.TryGetValue(uid, out var prev) && prev.Map == xform.MapID)
            {
                var dt = (now - prev.Time).TotalSeconds;
                if (dt > 0.0001)
                {
                    var dist = (position - prev.Pos).Length();
                    if (dist / dt > 0.35f)
                        moving = true;
                }
            }

            _samples[uid] = (position, xform.MapID, now);

            if (!moving)
                continue;

            var oldColor = sprite.Color;
            worldHandle.SetTransform(Matrix3Helpers.CreateTransform(position, worldPosRot.WorldRotation));
            _sprite.SetColor((uid, sprite), EchoColor.WithAlpha(0.75f));
            _sprite.RenderSprite((uid, sprite), worldHandle, eyeRotation, worldPosRot.WorldRotation, position);
            _sprite.SetColor((uid, sprite), oldColor);
        }
    }
}

/// <summary>
/// Keeps the echo location overlay alive for the whole round.
/// </summary>
public sealed partial class StandEchoLocationClientSystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlay = default!;

    private StandEchoLocationOverlay? _instance;

    public override void Initialize()
    {
        base.Initialize();

        _instance = new StandEchoLocationOverlay();
        _overlay.AddOverlay(_instance);
    }

    public override void Shutdown()
    {
        base.Shutdown();

        if (_instance != null)
            _overlay.RemoveOverlay(_instance);

        _instance = null;
    }
}
