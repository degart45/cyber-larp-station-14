using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Content.Shared.Actions;
using Content.Shared.Cyberware.Components;
using Content.Shared.Mobs.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Network;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Timing;

namespace Content.Shared.Cyberware;

/// <summary>
/// Shared reflex dodge movement. The action gives a short physical side-step, the body gets a
/// brief projectile and melee immunity, and the client sees the same state as the server.
/// </summary>
public sealed partial class SharedReflexDodgeSystem : EntitySystem
{
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private IGameTiming _timing = default!;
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

        if (HasComp<CyberwareAbilitiesLockedComponent>(user))
            return;

        if (HasComp<ActiveReflexDodgeComponent>(user) || !_mobState.IsAlive(user))
            return;

        if (!TryGetImplant(ent.Comp, out var dodge, out var quality, out var overclocked))
            return;

        if (!TryComp<PhysicsComponent>(user, out var physics))
            return;

        var xform = Transform(user);
        var worldPos = _transform.GetWorldPosition(xform);

        // Dive straight toward the cursor point. The client puts the cursor world position
        // into the cursor instant action request, so prediction and server agree.
        var direction = Vector2.Zero;

        if (args.Target is { } target)
        {
            var targetMap = _transform.ToMapCoordinates(target);

            if (targetMap.MapId == xform.MapID)
                direction = targetMap.Position - worldPos;
        }

        if (direction.LengthSquared() > 0.001f)
        {
            direction = Vector2.Normalize(direction);
        }
        else
        {
            // Cursor sits exactly on the player: fall back to the facing direction.
            direction = _transform.GetWorldRotation(xform).ToWorldVec();

            if (direction.LengthSquared() < 0.001f)
                return;

            direction = Vector2.Normalize(direction);
        }

        var distance = GetDistance(dodge, quality, overclocked);
        var duration = MathF.Max(0.05f, dodge.Duration);
        var speed = distance / duration;

        _physics.SetLinearVelocity(user, direction * speed, body: physics);

        // Being in the air keeps pressure plates, mines and bear traps from triggering.
        _physics.SetBodyStatus(user, physics, BodyStatus.InAir);

        var now = _timing.CurTime;
        var active = EnsureComp<ActiveReflexDodgeComponent>(user);
        active.Direction = direction;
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
            ent.Comp.TemporaryLoad += 12f;
            ent.Comp.TemporaryLoadEnd = now + TimeSpan.FromSeconds(12);
            Dirty(user, ent.Comp);
        }

        _actions.SetUseDelay(args.Action.Owner, TimeSpan.FromSeconds(GetCooldown(dodge, quality, overclocked)));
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
