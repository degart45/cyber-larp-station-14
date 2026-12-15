using System.Linq;
using System.Numerics;
using Content.Shared.Cyberware.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Physics;
using Content.Shared.Projectiles;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.Player;
using Robust.Shared.Enums;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Systems;

namespace Content.Client.Cyberware;

/// <summary>
/// Ballistic corrector trajectories, visible only to the implant owner: holographic lines along
/// every flying projectile and a thin aim line from the owner to the cursor.
/// </summary>
public sealed partial class BallisticCorrectorOverlay : Overlay
{
    private static readonly Color Laser = Color.FromHex("#FF3B30");
    private const float TrajectoryRange = 20f;
    private const int TrajectoryMask = (int) (CollisionGroup.Impassable | CollisionGroup.MobMask);

    [Dependency] private IEntityManager _entManager = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IInputManager _input = default!;
    [Dependency] private IEyeManager _eye = default!;

    private readonly SharedTransformSystem _transform;
    private readonly SharedHandsSystem _hands;
    private readonly SharedPhysicsSystem _physics;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    public BallisticCorrectorOverlay()
    {
        IoCManager.InjectDependencies(this);
        _transform = _entManager.System<SharedTransformSystem>();
        _hands = _entManager.System<SharedHandsSystem>();
        _physics = _entManager.System<SharedPhysicsSystem>();
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var local = _player.LocalEntity;

        if (local == null
            || !_entManager.TryGetComponent<BallisticCorrectorUserComponent>(local.Value, out var user)
            || !_entManager.TryGetComponent<TransformComponent>(local.Value, out var localXform)
            || localXform.MapID != args.MapId)
        {
            return;
        }

        var center = _transform.GetWorldPosition(localXform);
        var handle = args.WorldHandle;

        // Trajectories of every projectile around the owner.
        var query = _entManager.EntityQueryEnumerator<ProjectileComponent, TransformComponent>();
        while (query.MoveNext(out var projUid, out var projectile, out var xform))
        {
            if (xform.MapID != args.MapId)
                continue;

            var start = _transform.GetWorldPosition(xform);

            if ((start - center).Length() > user.Range)
                continue;

            var velocity = _physics.GetMapLinearVelocity(projUid);

            if (velocity.LengthSquared() < 0.0001f)
                continue;

            var direction = Vector2.Normalize(velocity);
            var end = start + direction * TrajectoryRange;
            var shooter = projectile.Shooter;

            foreach (var result in _physics.IntersectRayWithPredicate(
                         xform.MapID,
                         new CollisionRay(start, direction, TrajectoryMask),
                         TrajectoryRange,
                         uid => uid == projUid || (shooter != null && uid == shooter.Value),
                         returnOnFirstHit: false))
            {
                end = result.HitPos;
                break;
            }

            handle.DrawLine(start, end, Laser.WithAlpha(0.65f));

            // Small crosshair at the point of impact (or at the end of the full range).
            var perpendicular = new Vector2(-direction.Y, direction.X);
            handle.DrawLine(end - perpendicular * 0.12f, end + perpendicular * 0.12f, Laser);
            handle.DrawLine(end - direction * 0.12f, end + direction * 0.12f, Laser);
        }

        // Aim line for the ranged weapon in the active hand.
        if (!_hands.TryGetActiveItem(local.Value, out var held) || !_entManager.HasComponent<GunComponent>(held))
            return;

        var mouse = _eye.PixelToMap(_input.MouseScreenPosition);

        if (mouse.MapId != args.MapId)
            return;

        handle.DrawLine(center, mouse.Position, Laser.WithAlpha(0.3f));
    }
}

/// <summary>Keeps the ballistic corrector overlay alive for the whole round.</summary>
public sealed partial class BallisticCorrectorClientSystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlay = default!;

    private BallisticCorrectorOverlay? _instance;

    public override void Initialize()
    {
        base.Initialize();

        _instance = new BallisticCorrectorOverlay();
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
