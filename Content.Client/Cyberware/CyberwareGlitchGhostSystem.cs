using System.Collections.Generic;
using System.Numerics;
using Content.Shared.Cyberware.Components;
using Content.Shared.Humanoid;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Timing;

namespace Content.Client.Cyberware;

/// <summary>
/// Draws the networked overload hallucinations: duplicate body silhouettes and the second eye.
/// One local copy per marker, so every player sees the same thing and nothing doubles up.
/// </summary>
public sealed partial class CyberwareGlitchGhostSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private readonly Dictionary<EntityUid, Visual> _visuals = new();

    private sealed class Visual
    {
        public EntityUid Marker;
        public EntityUid Uid;
        public CyberwareGlitchGhostComponent Comp = default!;
        public TimeSpan Start;
    }

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CyberwareGlitchGhostComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<CyberwareGlitchGhostComponent, ComponentShutdown>(OnShutdown);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;

        foreach (var (marker, visual) in new List<KeyValuePair<EntityUid, Visual>>(_visuals))
        {
            var age = (float)(now - visual.Start).TotalSeconds;

            if (age >= visual.Comp.Life
                || TerminatingOrDeleted(marker)
                || TerminatingOrDeleted(visual.Uid))
            {
                if (!TerminatingOrDeleted(visual.Uid))
                    Del(visual.Uid);

                _visuals.Remove(marker);
                continue;
            }

            if (TryComp(marker, out TransformComponent? markerXform))
            {
                var time = (float)now.TotalSeconds;
                var sway = new Vector2(
                    MathF.Sin(time * 2.2f + visual.Comp.Phase) * visual.Comp.SwayAmplitude.X,
                    MathF.Cos(time * 3.1f + visual.Comp.Phase) * visual.Comp.SwayAmplitude.Y);

                _transform.SetCoordinates(visual.Uid, markerXform.Coordinates.Offset(sway));
                _transform.SetLocalRotation(visual.Uid, markerXform.LocalRotation);
            }

            if (TryComp<SpriteComponent>(visual.Uid, out var sprite))
            {
                var alpha = visual.Comp.Alpha * (1f - age / visual.Comp.Life);
                _sprite.SetColor((visual.Uid, sprite), Color.White.WithAlpha(alpha));
            }
        }
    }

    private void OnStartup(Entity<CyberwareGlitchGhostComponent> ent, ref ComponentStartup args)
    {
        var comp = ent.Comp;

        if (TerminatingOrDeleted(ent))
            return;

        var source = GetEntity(comp.Source);

        if (TerminatingOrDeleted(source) || !TryComp(source, out SpriteComponent? sourceSprite))
            return;

        if (!TryComp(ent, out TransformComponent? xform))
            return;

        var eyeIndex = (int)HumanoidVisualLayers.Eyes;

        if (comp.EyeOnly && (eyeIndex >= sourceSprite.LayerData.Count || !sourceSprite.LayerData[eyeIndex].Visible))
            return;

        var ghostUid = Spawn(null, xform.Coordinates);
        _transform.SetLocalRotation(ghostUid, xform.LocalRotation);

        var ghostSprite = AddComp<SpriteComponent>(ghostUid);
        _sprite.CopySprite((source, sourceSprite), (ghostUid, ghostSprite));

        if (comp.EyeOnly)
        {
            for (var i = 0; i < ghostSprite.LayerData.Count; i++)
            {
                if (i != eyeIndex)
                    _sprite.LayerSetVisible((ghostUid, ghostSprite), i, false);
            }
        }

        _sprite.SetColor((ghostUid, ghostSprite), Color.White.WithAlpha(comp.Alpha));

        _visuals[ent] = new Visual
        {
            Marker = ent,
            Uid = ghostUid,
            Comp = comp,
            Start = _timing.CurTime,
        };
    }

    private void OnShutdown(Entity<CyberwareGlitchGhostComponent> ent, ref ComponentShutdown args)
    {
        if (!_visuals.Remove(ent, out var visual))
            return;

        if (!TerminatingOrDeleted(visual.Uid))
            Del(visual.Uid);
    }
}
