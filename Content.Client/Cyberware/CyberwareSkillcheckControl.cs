using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Graphics;
using Robust.Shared.Input;
using Robust.Shared.IoC;
using Robust.Shared.Maths;

namespace Content.Client.Cyberware;

/// <summary>
/// CyberLarp skill check ring: a needle sweeps the ring like a clock hand.
/// The operator presses Space while the needle is inside the white target arc.
/// One hit counts as one successful check; a press outside the arc is a miss.
/// The needle passing the arc without a press does nothing.
/// </summary>
public sealed class CyberwareSkillcheckControl : Control
{
    private const float FlashTime = 0.22f;
    private const float ArcThickness = 18f;
    private const float PlatePadding = 20f;
    private const float PressCooldown = 0.3f;
    private const float TwoPi = 2f * MathF.PI;
    private const float HitTolerance = 4f * (MathF.PI / 180f); // ~4 degrees of tolerance on each edge

    private static readonly Color Backdrop = Color.FromHex("#0B0D0F").WithAlpha(0.85f);
    private static readonly Color Plate = Color.FromHex("#121518").WithAlpha(0.96f);
    private static readonly Color Ring = Color.FromHex("#00A86B");
    private static readonly Color Track = Color.FromHex("#2A3033");
    private static readonly Color Accent = Color.FromHex("#00FF9D");
    private static readonly Color Needle = Color.FromHex("#FCEE09");
    private static readonly Color Danger = Color.FromHex("#FF3B30");
    private static readonly Color Hint = Color.FromHex("#7A8A86");
    private static readonly Color Target = Color.White;

    /// <summary>Called on a hit, for the confirm sound.</summary>
    public event Action? OnHit;

    /// <summary>Called on a miss, for the error sound and the server report.</summary>
    public event Action? OnMiss;

    /// <summary>Called with the total miss count when the last check is done.</summary>
    public event Action<int>? OnCompleted;

    /// <summary>Called when the operator aborts the procedure.</summary>
    public event Action? OnCancelled;

    private readonly int _totalChecks;
    private float _baseAngularSpeed;
    private float _targetAngularSpeed;
    private float _angularSpeed;
    private readonly float _arcSize;
    private readonly Font _font;
    private readonly Font _fontBig;
    private readonly Random _random = new();

    private int _passedChecks;
    private int _missCount;
    private float _needle;
    private float _arcStart;
    private float _arcEnd;
    private float _hitFlash;
    private float _missFlash;
    private float _timeSincePress;
    private bool _finished;

    public bool Finished => _finished;

    public CyberwareSkillcheckControl(int totalChecks, float angularSpeed, float arcSize, bool isSelfOperation = false)
    {
        _totalChecks = Math.Max(1, totalChecks);
        // Speed is fixed client-side to the intended Dead by Daylight-like pacing,
        // independent of whatever the server sends, so the needle never spins like a fan.
        // Slowed by a further 3x for readability; self-surgery stays 10% faster.
        var baseSpeed = (_totalChecks >= 7 ? 1.85f : 1.5f) / 3f;
        if (isSelfOperation)
            baseSpeed *= 1.10f;
        _baseAngularSpeed = Math.Clamp(baseSpeed, 0.1f, 2.0f);
        _targetAngularSpeed = _baseAngularSpeed;
        _angularSpeed = _baseAngularSpeed;
        _arcSize = MathHelper.DegreesToRadians(Math.Clamp(arcSize, 10f, 180f));

        IoCManager.InjectDependencies(this);

        var fontResource = IoCManager.Resolve<IResourceCache>()
            .GetResource<FontResource>("/EngineFonts/NotoSans/NotoSansMono-Regular.ttf");
        _font = new VectorFont(fontResource, 16);
        _fontBig = new VectorFont(fontResource, 32);

        MouseFilter = MouseFilterMode.Stop;

        _timeSincePress = PressCooldown;
        ResetCheck();
    }

    /// <summary>
    /// Moves the needle. Called every frame by the skill check system.
    /// The needle never jumps back: it keeps rotating, the arc stays fixed.
    /// </summary>
    public void Advance(float frameTime)
    {
        if (_finished)
            return;

        frameTime = MathF.Min(frameTime, 0.1f);

        _hitFlash = MathF.Max(0f, _hitFlash - frameTime);
        _missFlash = MathF.Max(0f, _missFlash - frameTime);

        // Ease the current speed toward the target speed so direction changes and
        // starts are smooth instead of snapping.
        _angularSpeed = MathHelper.Lerp(_angularSpeed, _targetAngularSpeed, MathF.Min(1f, frameTime * 8f));
        _needle += _angularSpeed * frameTime;
        _timeSincePress += frameTime;
    }

    /// <summary>
    /// Tries to stop the needle inside the target arc.
    /// Only Space may activate a check (the client system gates this);
    /// left-click on the UI is intentionally ignored.
    /// </summary>
    public void TryPress()
    {
        if (_finished || _timeSincePress < PressCooldown)
            return;

        _timeSincePress = 0f;

        if (IsNeedleInArc())
            Succeed();
        else
            Fail();
    }

    public void Cancel()
    {
        if (_finished)
            return;

        _finished = true;
        OnCancelled?.Invoke();
    }

    private bool IsNeedleInArc()
    {
        var needle = _needle % TwoPi;
        if (needle < 0f)
            needle += TwoPi;

        var start = _arcStart - HitTolerance;
        var end = _arcEnd + HitTolerance;

        if (start < 0f)
        {
            start += TwoPi;
            end += TwoPi;
            if (needle < start)
                needle += TwoPi;
        }
        else if (end >= TwoPi && needle < start)
        {
            needle += TwoPi;
        }

        return needle >= start && needle <= end;
    }

    private void Succeed()
    {
        _hitFlash = FlashTime;
        _passedChecks++;
        OnHit?.Invoke();

        // Reverse direction on a successful hit. The target flips; the speed eases
        // through zero so the turnaround stays smooth.
        _targetAngularSpeed = -_baseAngularSpeed;

        if (_passedChecks >= _totalChecks)
        {
            _finished = true;
            OnCompleted?.Invoke(_missCount);
        }
    }

    private void Fail()
    {
        if (_finished)
            return;

        _missFlash = FlashTime;
        _missCount++;
        OnMiss?.Invoke();
    }

    private void ResetCheck()
    {
        // Place the target arc at a random position once. It stays fixed for all checks,
        // so the needle never teleports and the operator learns the timing.
        var maxStart = TwoPi - _arcSize;
        _arcStart = maxStart <= 0f ? 0f : (float) _random.NextDouble() * maxStart;
        _arcEnd = _arcStart + _arcSize;
    }

    private float RingRadius => MathF.Min(105f, MathF.Min(PixelSize.X, PixelSize.Y) * 0.25f);

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        var size = new Vector2(PixelSize.X, PixelSize.Y);
        if (size.X <= 1f || size.Y <= 1f)
            return;

        handle.DrawRect(new UIBox2(Vector2.Zero, size), Backdrop);

        var center = size / 2f;
        var radius = RingRadius;

        // Graphite plate with the terminal green rim.
        handle.DrawCircle(center, radius + PlatePadding, Plate);
        handle.DrawCircle(center, radius + PlatePadding, Ring.WithAlpha(0.65f), false);
        handle.DrawCircle(center, radius + 18f, Backdrop);

        // Track ring.
        handle.DrawCircle(center, radius, Track, false);

        // White target arc turns red for a moment after a miss.
        var arcColor = _missFlash > 0f ? Danger : Target;
        DrawArc(handle, center, radius, _arcStart, _arcEnd, ArcThickness, arcColor);

        // Flash inside the plate.
        if (_hitFlash > 0f)
            handle.DrawCircle(center, radius - ArcThickness, Accent.WithAlpha(0.12f * (_hitFlash / FlashTime)));
        else if (_missFlash > 0f)
            handle.DrawCircle(center, radius - ArcThickness, Danger.WithAlpha(0.12f * (_missFlash / FlashTime)));

        // Needle: a slim triangle from the middle to the rim, like a clock hand.
        var direction = Direction(_needle % TwoPi);
        var perpendicular = new Vector2(-direction.Y, direction.X);
        var needleColor = _missFlash > 0f ? Danger : Needle;
        var tip = center + direction * (radius + 16f);
        var baseCenter = center + direction * (radius * 0.15f);
        handle.DrawPrimitives(
            DrawPrimitiveTopology.TriangleList,
            new[] { tip, baseCenter + perpendicular * 7f, baseCenter - perpendicular * 7f },
            needleColor);

        var checkNumber = Math.Min(_passedChecks + 1, _totalChecks);
        var counter = $"{checkNumber} / {_totalChecks}";
        var counterSize = handle.GetDimensions(_fontBig, counter, 1f);
        handle.DrawString(_fontBig, center - counterSize / 2f - new Vector2(0f, 12f), counter, _missFlash > 0f ? Danger : Accent);

        const string hintText = "[SPACE]";
        var hintSize = handle.GetDimensions(_font, hintText, 1f);
        handle.DrawString(_font, center - hintSize / 2f + new Vector2(0f, 34f), hintText, Hint);
    }

    private static Vector2 Direction(float radians)
    {
        return new Vector2(MathF.Cos(radians), MathF.Sin(radians));
    }

    private static void DrawArc(
        DrawingHandleScreen handle,
        Vector2 center,
        float radius,
        float from,
        float to,
        float thickness,
        Color color)
    {
        var steps = Math.Clamp((int) (MathF.Abs(to - from) / (MathF.PI / 180f)), 4, 180);
        var vertices = new Vector2[(steps + 1) * 2];

        for (var i = 0; i <= steps; i++)
        {
            var angle = MathHelper.Lerp(from, to, i / (float) steps);
            var direction = Direction(angle);

            vertices[i * 2] = center + direction * (radius - thickness / 2f);
            vertices[i * 2 + 1] = center + direction * (radius + thickness / 2f);
        }

        handle.DrawPrimitives(DrawPrimitiveTopology.TriangleStrip, vertices, color);
    }
}