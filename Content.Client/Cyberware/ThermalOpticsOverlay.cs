using System.Numerics;
using Content.Shared.Cyberware.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Enums;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;

namespace Content.Client.Cyberware;

/// <summary>
/// Thermal scan of the local player: a hot tinted copy of every living sprite in range, even
/// through walls and darkness. The copy is drawn only in this client overlay.
/// </summary>
public sealed partial class ThermalOpticsOverlay : Overlay
{
    private static readonly Color Hot = Color.FromHex("#FF5500");
    private static readonly Color Halo = Color.FromHex("#FF2A2A");

    [Dependency] private IEntityManager _entManager = default!;
    [Dependency] private IPlayerManager _player = default!;

    private readonly SharedTransformSystem _transform;
    private readonly SpriteSystem _sprite;
    private readonly MobStateSystem _mobState;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    public ThermalOpticsOverlay()
    {
        IoCManager.InjectDependencies(this);
        _transform = _entManager.System<SharedTransformSystem>();
        _sprite = _entManager.System<SpriteSystem>();
        _mobState = _entManager.System<MobStateSystem>();
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var local = _player.LocalEntity;

        if (local == null
            || !_entManager.TryGetComponent<ActiveThermalOpticsComponent>(local.Value, out var active))
        {
            return;
        }

        if (!_entManager.TryGetComponent<TransformComponent>(local.Value, out var localXform)
            || localXform.MapID != args.MapId)
        {
            return;
        }

        var center = _transform.GetWorldPosition(localXform);
        var worldHandle = args.WorldHandle;
        worldHandle.SetTransform(Matrix3x2.Identity);
        var eyeRotation = args.Viewport.Eye?.Rotation ?? Angle.Zero;
        var query = _entManager.EntityQueryEnumerator<MobStateComponent, TransformComponent, SpriteComponent>();

        while (query.MoveNext(out var uid, out _, out var xform, out var sprite))
        {
            if (uid == local.Value || xform.MapID != args.MapId || !_mobState.IsAlive(uid))
                continue;

            var worldPosRot = _transform.GetWorldPositionRotation(xform);
            var position = worldPosRot.WorldPosition;
            var rotation = worldPosRot.WorldRotation;

            if ((position - center).Length() > active.Range)
                continue;

            var oldColor = sprite.Color;

            // Draw the silhouette with exactly the entity world transform. No camera or local
            // transform is added here, so the hot copy stays on top of the real sprite.
            worldHandle.SetTransform(Matrix3Helpers.CreateTransform(position, rotation));
            _sprite.SetColor((uid, sprite), Hot.WithAlpha(0.88f));
            _sprite.RenderSprite((uid, sprite), worldHandle, eyeRotation, rotation, position);
            _sprite.SetColor((uid, sprite), oldColor);
        }
    }
}

/// <summary>Keeps the thermal overlay alive for the whole round.</summary>
public sealed partial class ThermalOpticsClientSystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlay = default!;

    private ThermalOpticsOverlay? _instance;

    public override void Initialize()
    {
        base.Initialize();

        _instance = new ThermalOpticsOverlay();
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
