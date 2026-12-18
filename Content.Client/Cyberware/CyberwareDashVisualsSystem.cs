using System.Linq;
using System.Numerics;
using Content.Client.MainMenu.UI;
using Content.Client.Resources;
using Content.Shared.Cyberware.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Shared.Enums;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;
using Robust.Shared.Timing;

namespace Content.Client.Cyberware;

/// <summary>
/// Blue afterimages of the reflex dodge and pale afterimages of the kerenzikov.
/// </summary>
public sealed partial class CyberwareDashVisualsSystem : EntitySystem
{
    private const float GhostLife = 0.3f;
    private const float GhostStartAlpha = 0.45f;

    private static readonly Color[] DodgeTrail =
    {
        Color.FromHex("#2563EB"),
        Color.FromHex("#00E5FF"),
    };

    private static readonly Color KerenzikovTrail = Color.FromHex("#BFE9FF");

    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private static readonly float[] DodgeTrailFractions = { 0f, 0.25f, 0.5f, 0.75f };

    private sealed class Ghost
    {
        public EntityUid Uid;
        public TimeSpan Start;
    }

    private sealed class DodgeTrailState
    {
        public EntityUid Owner;
        public TimeSpan Start;
        public TimeSpan Duration;
        public int NextIndex;
        public Vector2 Direction;
        public float Distance;
    }

    private readonly List<Ghost> _ghosts = new();
    private readonly Dictionary<EntityUid, DodgeTrailState> _dodgeTrails = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ActiveReflexDodgeComponent, ComponentStartup>(OnDodgeStartup);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        FadeGhosts();

        var now = _timing.CurTime;

        var query = EntityQueryEnumerator<ActiveKerenzikovComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var active, out var xform))
        {
            if (now < active.NextGhost)
                continue;

            active.NextGhost = now + TimeSpan.FromSeconds(active.GhostInterval);
            SpawnGhost(uid, KerenzikovTrail, xform, Vector2.Zero);
        }

        UpdateDodgeTrails(now);
    }

    private void OnDodgeStartup(Entity<ActiveReflexDodgeComponent> ent, ref ComponentStartup args)
    {
        if (!TryComp(ent.Owner, out TransformComponent? xform))
            return;

        var duration = ent.Comp.DashEndTime > ent.Comp.StartTime
            ? ent.Comp.DashEndTime - ent.Comp.StartTime
            : TimeSpan.FromSeconds(0.15);

        var trail = new DodgeTrailState
        {
            Owner = ent.Owner,
            Start = _timing.CurTime,
            Duration = duration,
            // The first silhouette is spawned below at the press position.
            NextIndex = 1,
            Direction = ent.Comp.Direction,
            Distance = ent.Comp.Distance,
        };

        _dodgeTrails[ent.Owner] = trail;

        // Immediate first silhouette at the starting point, predicted locally on press.
        SpawnGhost(ent.Owner, DodgeTrail[0], xform, Vector2.Zero);
    }

    private void UpdateDodgeTrails(TimeSpan now)
    {
        if (_dodgeTrails.Count == 0)
            return;

        foreach (var (owner, trail) in _dodgeTrails.ToArray())
        {
            if (TerminatingOrDeleted(owner) || !HasComp<ActiveReflexDodgeComponent>(owner))
            {
                _dodgeTrails.Remove(owner);
                continue;
            }

            if (trail.NextIndex >= DodgeTrailFractions.Length)
            {
                _dodgeTrails.Remove(owner);
                continue;
            }

            if (!TryComp(owner, out TransformComponent? xform))
                continue;

            var elapsed = (float) (now - trail.Start).TotalSeconds;

            while (trail.NextIndex < DodgeTrailFractions.Length
                   && elapsed >= trail.Duration.TotalSeconds * trail.NextIndex / DodgeTrailFractions.Length)
            {
                // Silhouettes trail behind along the dash direction.
                var progress = (float) trail.NextIndex / DodgeTrailFractions.Length;
                var offset = trail.Direction * (trail.Distance * progress);
                SpawnGhost(owner, DodgeTrail[trail.NextIndex % DodgeTrail.Length], xform, offset);
                trail.NextIndex++;
            }

            if (trail.NextIndex >= DodgeTrailFractions.Length)
                _dodgeTrails.Remove(owner);
        }
    }

    private void FadeGhosts()
    {
        var now = _timing.CurTime;

        for (var i = _ghosts.Count - 1; i >= 0; i--)
        {
            var ghost = _ghosts[i];
            var age = (float) (now - ghost.Start).TotalSeconds;

            if (age >= GhostLife || TerminatingOrDeleted(ghost.Uid))
            {
                if (!TerminatingOrDeleted(ghost.Uid))
                    Del(ghost.Uid);

                _ghosts.RemoveAt(i);
                continue;
            }

            if (TryComp<SpriteComponent>(ghost.Uid, out var sprite))
                _sprite.SetColor((ghost.Uid, sprite), Color.White.WithAlpha(GhostStartAlpha * (1f - age / GhostLife)));
        }
    }

    private void SpawnGhost(EntityUid owner, Color color, TransformComponent xform, Vector2 offset)
    {
        if (!TryComp<SpriteComponent>(owner, out var ownerSprite))
            return;

        var ghostUid = Spawn(null, xform.Coordinates.Offset(offset));
        _transform.SetLocalRotation(ghostUid, xform.LocalRotation);

        var sprite = AddComp<SpriteComponent>(ghostUid);
        _sprite.CopySprite((owner, ownerSprite), (ghostUid, sprite));

        foreach (var layer in sprite.LayerData)
            _sprite.LayerSetColor(layer, color);

        _sprite.SetColor((ghostUid, sprite), Color.White.WithAlpha(GhostStartAlpha));
        _ghosts.Add(new Ghost { Uid = ghostUid, Start = _timing.CurTime });
    }
}

/// <summary>
/// Red glitch edges for the overload stages and for cyberpsychosis.
/// </summary>
public sealed partial class NeuroOverloadOverlay : Overlay
{
    private static readonly Color Red = Color.FromHex("#FF3B30");

    [Dependency] private IEntityManager _entManager = default!;
    [Dependency] private IPlayerManager _player = default!;

    public override OverlaySpace Space => OverlaySpace.ScreenSpaceBelowWorld;

    public NeuroOverloadOverlay()
    {
        IoCManager.InjectDependencies(this);
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var local = _player.LocalEntity;

        if (local == null)
            return;

        var stage = _entManager.TryGetComponent<NeuroOverloadComponent>(local.Value, out var overload)
            ? NeuroOverloadComponent.GetVisualStage(local.Value, overload, _entManager)
            : 0;
        var psycho = _entManager.HasComponent<ActiveCyberpsychoComponent>(local.Value);

        if (stage < 2 && !psycho)
            return;

        var bounds = args.ViewportBounds;
        var handle = args.ScreenHandle;

        var width = bounds.Right - bounds.Left;
        var height = bounds.Bottom - bounds.Top;

        if (width <= 0 || height <= 0)
            return;

        var alpha = psycho ? 0.09f : 0.05f;
        var band = MathF.Max(4f, MathF.Min(width, height) * 0.02f);
        var color = Red.WithAlpha(alpha);

        handle.DrawRect(new UIBox2(bounds.Left, bounds.Top, bounds.Right, bounds.Top + band), color);
        handle.DrawRect(new UIBox2(bounds.Left, bounds.Bottom - band, bounds.Right, bounds.Bottom), color);
        handle.DrawRect(new UIBox2(bounds.Left, bounds.Top, bounds.Left + band, bounds.Bottom), color);
        handle.DrawRect(new UIBox2(bounds.Right - band, bounds.Top, bounds.Right, bounds.Bottom), color);
    }
}

/// <summary>
/// Permanent red warning line at the top of the screen while a cyberpsychosis runs.
/// An overlay never takes mouse input, so it cannot block clicks.
/// </summary>
public sealed partial class CyberpsychoHudOverlay : Overlay
{
    private static readonly Color Red = Color.FromHex("#FF3B30");
    private const float TextSize = 22f;
    private const float TopMargin = 52f;

    [Dependency] private IEntityManager _entManager = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IResourceCache _cache = default!;

    private Font _font = default!;
    private string _text = string.Empty;

    // ScreenSpace draws above the world, so the line sits over the glitch edges.
    public override OverlaySpace Space => OverlaySpace.ScreenSpace;

    public CyberpsychoHudOverlay()
    {
        IoCManager.InjectDependencies(this);
        _font = _cache.GetFont(CyberTheme.FontDisplayBold, (int) TextSize);
        _text = Loc.GetString("cyberware-cyberpsycho-hud");
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var local = _player.LocalEntity;

        if (local == null || !_entManager.HasComponent<ActiveCyberpsychoComponent>(local.Value))
            return;

        var bounds = args.ViewportBounds;
        var handle = args.ScreenHandle;
        var dimensions = handle.GetDimensions(_font, _text, 1f);
        var uiScale = (args.ViewportControl as Control)?.UIScale ?? 1f;
        var position = new Vector2(
            (bounds.Left + bounds.Right) / 2f - dimensions.X / 2f,
            bounds.Top + TopMargin * uiScale);

        handle.DrawString(_font, position, _text, 1f, Red, TextOutline.Default);
    }
}

/// <summary>Registers the overload overlay and shakes the camera in stage 1.</summary>
public sealed partial class NeuroOverloadClientSystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlay = default!;
    [Dependency] private IPlayerManager _player = default!;

    private static readonly Vector2 Shake = new(0.04f, 0.04f);

    private NeuroOverloadOverlay? _overlayInstance;
    private CyberpsychoHudOverlay? _hudInstance;
    private TimeSpan _nextShake;

    public override void Initialize()
    {
        base.Initialize();

        _overlayInstance = new NeuroOverloadOverlay();
        _overlay.AddOverlay(_overlayInstance);

        _hudInstance = new CyberpsychoHudOverlay();
        _overlay.AddOverlay(_hudInstance);
    }

    public override void Shutdown()
    {
        base.Shutdown();

        if (_overlayInstance != null)
            _overlay.RemoveOverlay(_overlayInstance);

        if (_hudInstance != null)
            _overlay.RemoveOverlay(_hudInstance);

        _overlayInstance = null;
        _hudInstance = null;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var local = _player.LocalEntity;

        if (local == null || !TryComp<NeuroOverloadComponent>(local.Value, out var overload) || overload.Stage != 1)
            return;

        var now = _timing.CurTime;
        if (now < _nextShake)
            return;

        _nextShake = now + TimeSpan.FromSeconds(0.6);
        _recoil.KickCamera(local.Value, Shake * Random.Shared.NextSingle());
    }

    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private Camera.CameraRecoilSystem _recoil = default!;
}
