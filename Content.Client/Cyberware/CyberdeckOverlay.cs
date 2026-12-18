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
/// Cyberdeck vision: the runner always sees the immaterial viral AI within the passive
/// sight range as a black-red glitch silhouette. The trace script temporarily exposes the
/// AI at a longer range and brighter, still through walls.
/// </summary>
public sealed partial class CyberdeckOverlay : Overlay
{
    private static readonly Color Graphite = Color.FromHex("#0B0D0F");
    private static readonly Color DarkRed = Color.FromHex("#6E0A12");
    private static readonly Color BrightRed = Color.FromHex("#FF2030");
    private static readonly Color Emerald = Color.FromHex("#00FF9D");

    [Dependency] private IEntityManager _entManager = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IGameTiming _timing = default!;

    private readonly SharedTransformSystem _transform;
    private readonly SpriteSystem _sprite;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    public CyberdeckOverlay()
    {
        IoCManager.InjectDependencies(this);
        _transform = _entManager.System<SharedTransformSystem>();
        _sprite = _entManager.System<SpriteSystem>();
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var local = _player.LocalEntity;

        if (local == null
            || !_entManager.TryGetComponent<CyberdeckUserComponent>(local.Value, out var deckUser))
        {
            return;
        }

        if (!_entManager.TryGetComponent<TransformComponent>(local.Value, out var localXform)
            || localXform.MapID != args.MapId)
        {
            return;
        }

        var center = _transform.GetWorldPosition(localXform);
        var netLocal = _entManager.GetNetEntity(local.Value);
        var now = _timing.CurTime;
        var time = (float) now.TotalSeconds;
        var worldHandle = args.WorldHandle;
        var eyeRotation = args.Viewport.Eye?.Rotation ?? Angle.Zero;

        var query = _entManager.EntityQueryEnumerator<ViralAiComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var viral, out var xform))
        {
            if (xform.MapID != args.MapId)
                continue;

            // The incarnated AI lives inside its carrier body: no second silhouette.
            if (viral.CarrierHost)
                continue;

            var position = _transform.GetWorldPosition(xform);

            var range = deckUser.SightRange;
            var exposed = false;

            if (_entManager.TryGetComponent<ViralAiExposureComponent>(uid, out var exposure)
                && exposure.Tracker == netLocal
                && now < exposure.EndTime)
            {
                range = MathF.Max(range, exposure.RevealRange);
                exposed = true;
            }

            if ((position - center).Length() > range)
                continue;

            if (_entManager.TryGetComponent<SpriteComponent>(uid, out var sprite))
            {
                var rotation = _transform.GetWorldRotation(xform);
                var oldColor = sprite.Color;

                // Two offset copies make the black-red glitch silhouette.
                worldHandle.SetTransform(Matrix3Helpers.CreateTransform(
                    position + new Vector2(0.04f, -0.03f),
                    rotation));
                _sprite.SetColor((uid, sprite), Graphite.WithAlpha(exposed ? 0.9f : 0.75f));
                _sprite.RenderSprite((uid, sprite), worldHandle, eyeRotation, rotation, position);

                var jitter = new Vector2(
                    MathF.Sin(time * 17f) * 0.015f,
                    MathF.Cos(time * 13f) * 0.015f);

                worldHandle.SetTransform(Matrix3Helpers.CreateTransform(position + jitter, rotation));

                if (exposed)
                {
                    // Bright flashing exposure: the traced AI stands out through walls.
                    var flash = MathF.Sin(time * 9f) > 0f ? BrightRed : Emerald;
                    var alpha = 0.7f + 0.3f * MathF.Abs(MathF.Sin(time * 4.5f));
                    _sprite.SetColor((uid, sprite), flash.WithAlpha(alpha));
                }
                else
                {
                    _sprite.SetColor((uid, sprite), DarkRed.WithAlpha(0.72f));
                }

                _sprite.RenderSprite((uid, sprite), worldHandle, eyeRotation, rotation, position + jitter);
                _sprite.SetColor((uid, sprite), oldColor);
                continue;
            }

            // No sprite yet: draw a small glitch block so the AI is still visible.
            worldHandle.SetTransform(Matrix3x2.Identity);
            var half = new Vector2(0.25f, 0.25f);
            var color = exposed ? BrightRed.WithAlpha(0.85f) : DarkRed.WithAlpha(0.7f);
            worldHandle.DrawRect(new Box2(position - half, position + half), color);
        }
    }
}

/// <summary>Keeps the cyberdeck overlay alive for the whole round.</summary>
public sealed partial class CyberdeckClientSystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlay = default!;

    private CyberdeckOverlay? _instance;

    public override void Initialize()
    {
        base.Initialize();

        _instance = new CyberdeckOverlay();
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
