using System.Numerics;
using Content.Shared.Cyberware.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Enums;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;
using Robust.Shared.Timing;

namespace Content.Client.Cyberware;

/// <summary>
/// Client-only monowire visuals: a thin glowing string during the wind-up and a bright orange
/// arc with a flash at the moment of the strike.
/// </summary>
public sealed partial class MonowireWhipOverlay : Overlay
{
    private static readonly Color StringColor = Color.FromHex("#FFD166");
    private static readonly Color StrikeColor = Color.FromHex("#FF6B00");

    [Dependency] private IEntityManager _entManager = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IGameTiming _timing = default!;

    private readonly SharedTransformSystem _transform;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    public MonowireWhipOverlay()
    {
        IoCManager.InjectDependencies(this);
        _transform = _entManager.System<SharedTransformSystem>();
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var local = _player.LocalEntity;

        if (local == null
            || !_entManager.TryGetComponent<ActiveMonowireWhipComponent>(local.Value, out var active)
            || !_entManager.TryGetComponent<TransformComponent>(local.Value, out var xform)
            || xform.MapID != args.MapId)
        {
            return;
        }

        var now = _timing.CurTime;

        if (now > active.EndTime)
            return;

        var handle = args.WorldHandle;
        var from = _transform.GetWorldPosition(xform);

        if (now < active.StrikeTime)
        {
            var length = MathF.Max(0.01f, (float) (active.StrikeTime - active.StartTime).TotalSeconds);
            var progress = Math.Clamp((float) (now - active.StartTime).TotalSeconds / length, 0f, 1f);
            var pulse = 0.5f + 0.5f * MathF.Sin(progress * MathF.PI * 8f);

            handle.DrawLine(from, active.Target, StringColor.WithAlpha(0.55f + 0.35f * pulse));
            handle.DrawCircle(active.Target, 0.18f + 0.08f * pulse, StrikeColor.WithAlpha(0.45f + 0.35f * pulse), false);
            handle.DrawCircle(active.Target, 0.08f, StringColor.WithAlpha(0.8f), true);
            return;
        }

        var strikeLength = MathF.Max(0.01f, (float) (active.EndTime - active.StrikeTime).TotalSeconds);
        var strikeProgress = Math.Clamp((float) (now - active.StrikeTime).TotalSeconds / strikeLength, 0f, 1f);
        var alpha = 1f - strikeProgress;

        var control = (from + active.Target) * 0.5f;
        var delta = active.Target - from;
        var normal = delta.LengthSquared() > 0.001f
            ? Vector2.Normalize(new Vector2(-delta.Y, delta.X))
            : Vector2.Zero;
        control += normal * (0.6f + 0.25f * MathF.Sin(strikeProgress * MathF.PI));

        var previous = from;
        const int segments = 14;

        for (var i = 1; i <= segments; i++)
        {
            var t = (float) i / segments;
            var point = Bezier(from, control, active.Target, t);
            handle.DrawLine(previous, point, StrikeColor.WithAlpha(alpha));
            previous = point;
        }

        handle.DrawCircle(active.Target, active.Radius, StrikeColor.WithAlpha(0.35f * alpha), false);
        handle.DrawCircle(active.Target, active.Radius * 0.45f, StringColor.WithAlpha(0.55f * alpha), false);
    }

    private static Vector2 Bezier(Vector2 start, Vector2 control, Vector2 end, float t)
    {
        var inverse = 1f - t;
        return inverse * inverse * start + 2f * inverse * t * control + t * t * end;
    }
}

/// <summary>Keeps the monowire overlay alive for the whole round.</summary>
public sealed partial class MonowireWhipClientSystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlay = default!;

    private MonowireWhipOverlay? _instance;

    public override void Initialize()
    {
        base.Initialize();

        _instance = new MonowireWhipOverlay();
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
