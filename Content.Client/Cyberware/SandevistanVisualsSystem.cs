using System.Numerics;
using Content.Shared.Cyberware.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Weapons.Melee.Events;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client.Cyberware;

/// <summary>
/// Edgerunners style afterimages for anyone running a sandevistan, plus the neon screen filter
/// for the local wearer.
/// </summary>
public sealed partial class SandevistanVisualsSystem : EntitySystem
{
    private const float SnapshotInterval = 0.06f;
    private const float FadeTime = 0.45f;
    private const float MoveThreshold = 0.05f;

    /// <summary>Opacity of a fresh silhouette. It fades to zero over the trail lifetime.</summary>
    private const float StartAlpha = 0.5f;

    /// <summary>Fallback palette used when a chip brings no palette of its own.</summary>
    private static readonly Color[] Trail =
    {
        Color.FromHex("#8E0A2A"),
        Color.FromHex("#B30A6B"),
        Color.FromHex("#7A18D4"),
        Color.FromHex("#2F4DE0"),
        Color.FromHex("#18B7E0"),
        Color.FromHex("#12E0A0"),
    };

    /// <summary>Cyberpsychosis palette: aggressive red and orange.</summary>
    private static readonly Color[] OverclockedTrail =
    {
        Color.FromHex("#FF3B30"),
        Color.FromHex("#FF5A0A"),
        Color.FromHex("#FF9A12"),
    };

    /// <summary>Shader that paints a whole layer in one flat colour, keeping only its alpha.</summary>
    private const string SilhouetteShader = "Silhouette";

    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IOverlayManager _overlay = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private MovementSpeedModifierSystem _movement = default!;

    private readonly Dictionary<EntityUid, TrackedBody> _tracked = new();
    private readonly List<Ghost> _ghosts = new();
    private readonly List<EntityUid> _forget = new();

    private SandevistanScreenOverlay? _screenOverlay;
    private ShaderInstance? _silhouette;

    private sealed class TrackedBody
    {
        public Vector2 Last;
        public bool HasLast;
        public TimeSpan Next;
    }

    private sealed class Ghost
    {
        public readonly EntityUid Owner;
        public readonly EntityUid Uid;
        public readonly TimeSpan Start;

        public Ghost(EntityUid owner, EntityUid uid, TimeSpan start)
        {
            Owner = owner;
            Uid = uid;
            Start = start;
        }
    }

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ActiveSandevistanComponent, ComponentStartup>(OnActiveStartup);
        SubscribeLocalEvent<ActiveSandevistanComponent, ComponentShutdown>(OnActiveShutdown);

        // Mirror the server-side attack rate boost on the client so melee swings feel faster too.
        SubscribeLocalEvent<GetMeleeAttackRateEvent>(OnMeleeAttackRate);

        if (_prototype.TryIndex<ShaderPrototype>(SilhouetteShader, out var silhouette))
            _silhouette = silhouette.Instance();
        else
            Log.Error($"Shader prototype '{SilhouetteShader}' is missing; sandevistan trails fall back to tinted sprites.");
    }

    public override void Shutdown()
    {
        base.Shutdown();

        if (_screenOverlay != null)
            _overlay.RemoveOverlay(_screenOverlay);

        _screenOverlay = null;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;

        UpdateGhosts(now);
        UpdateScreenFilter();
        SpawnSnapshots(now);
    }

    private void OnActiveStartup(Entity<ActiveSandevistanComponent> ent, ref ComponentStartup args)
    {
        if (!_tracked.ContainsKey(ent.Owner))
            _tracked[ent.Owner] = new TrackedBody();
    }

    private void OnActiveShutdown(Entity<ActiveSandevistanComponent> ent, ref ComponentShutdown args)
    {
        _tracked.Remove(ent.Owner);

        // The component still exists while shutdown runs, so refresh after it is really gone:
        // the client must drop the speed boost together with the server.
        var uid = ent.Owner;
        Timer.Spawn(TimeSpan.Zero, () =>
        {
            if (!TerminatingOrDeleted(uid))
                _movement.RefreshMovementSpeedModifiers(uid);
        });
    }

    private void OnMeleeAttackRate(ref GetMeleeAttackRateEvent args)
    {
        if (TryComp<ActiveSandevistanComponent>(args.User, out var active))
        {
            args.Multipliers *= active.AttackRateMultiplier;
            return;
        }

        if (TryComp<SandevistanSlowedComponent>(args.User, out var slowed))
            args.Multipliers *= slowed.AttackRateMultiplier;
    }

    private void UpdateGhosts(TimeSpan now)
    {
        for (var i = _ghosts.Count - 1; i >= 0; i--)
        {
            var ghost = _ghosts[i];
            var age = (float)(now - ghost.Start).TotalSeconds;

            if (age >= FadeTime || TerminatingOrDeleted(ghost.Uid))
            {
                if (!TerminatingOrDeleted(ghost.Uid))
                    Del(ghost.Uid);

                _ghosts.RemoveAt(i);
                continue;
            }

            if (TryComp<SpriteComponent>(ghost.Uid, out var sprite))
                _sprite.SetColor((ghost.Uid, sprite), Color.White.WithAlpha(StartAlpha * (1f - age / FadeTime)));
        }
    }

    /// <summary>The neon filter belongs to the local player only.</summary>
    private void UpdateScreenFilter()
    {
        var local = _player.LocalEntity;

        if (local != null && TryComp<ActiveSandevistanComponent>(local.Value, out var active))
        {
            if (_screenOverlay == null)
            {
                _screenOverlay = new SandevistanScreenOverlay();
                _overlay.AddOverlay(_screenOverlay);
            }

            _screenOverlay.Overclocked = active.Overclocked;
            return;
        }

        if (_screenOverlay == null)
            return;

        _overlay.RemoveOverlay(_screenOverlay);
        _screenOverlay = null;
    }

    private void SpawnSnapshots(TimeSpan now)
    {
        _forget.Clear();

        foreach (var (uid, tracked) in _tracked)
        {
            if (TerminatingOrDeleted(uid))
            {
                _forget.Add(uid);
                continue;
            }

            if (now < tracked.Next)
                continue;

            if (!TryComp<SpriteComponent>(uid, out var sprite) || !TryComp(uid, out TransformComponent? xform))
                continue;

            tracked.Next = now + TimeSpan.FromSeconds(SnapshotInterval);

            var position = _transform.GetWorldPosition(xform);

            // Silhouettes stay behind the body, so only a moving wearer leaves a trail.
            if (tracked.HasLast && (position - tracked.Last).LengthSquared() < MoveThreshold * MoveThreshold)
                continue;

            tracked.Last = position;
            tracked.HasLast = true;

            SpawnGhost(uid, (uid, sprite), xform);
        }

        foreach (var uid in _forget)
        {
            _tracked.Remove(uid);
        }
    }

    /// <summary>Leaves a copy of the current sprite at the wearer's position and tints it.</summary>
    private void SpawnGhost(EntityUid owner, Entity<SpriteComponent?> source, TransformComponent xform)
    {
        IReadOnlyList<Color> palette = Trail;

        if (TryComp<ActiveSandevistanComponent>(owner, out var active))
        {
            var custom = active.Overclocked ? active.OverclockedTrailPalette : active.TrailPalette;

            if (custom.Count > 0)
                palette = custom;
            else if (active.Overclocked)
                palette = OverclockedTrail;
        }

        var index = 0;

        foreach (var ghost in _ghosts)
        {
            if (ghost.Owner == owner)
                index++;
        }

        var color = palette[Math.Min(index, palette.Count - 1)];

        var ghostUid = Spawn(null, xform.Coordinates);

        // Keep the direction the wearer looked at when the trail was born. Directional RSI
        // layers (4 or 8 directions) pick their state from the transform rotation.
        _transform.SetLocalRotation(ghostUid, xform.LocalRotation);

        var ghostSprite = AddComp<SpriteComponent>(ghostUid);
        _sprite.CopySprite(source, (ghostUid, ghostSprite));

        // Draw every copied layer as one flat palette colour. The silhouette shader keeps only
        // the layer alpha, so the clothes and skin of the original sprite do not show at all.
        // The sprite color carries the 0.5 alpha and its fade to zero.
        foreach (var layer in ghostSprite.LayerData)
        {
            _sprite.LayerSetColor(layer, color);

            if (_silhouette == null)
                continue;

            layer.Shader = _silhouette;
        }

        _sprite.SetColor((ghostUid, ghostSprite), Color.White.WithAlpha(StartAlpha));

        _ghosts.Add(new Ghost(owner, ghostUid, _timing.CurTime));
    }
}
