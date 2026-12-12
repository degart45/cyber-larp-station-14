using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Maths;

namespace Content.Client.Cyberware;

/// <summary>
/// Neon tint plus edge vignette shown to the local player while their sandevistan runs.
/// Drawn behind the UI layer so it covers the whole game view instead of only a strip.
/// </summary>
public sealed class SandevistanScreenOverlay : Overlay
{
    private static readonly Color Emerald = Color.FromHex("#22E0A0");
    private static readonly Color Aggressive = Color.FromHex("#FF5A0A");

    /// <summary>Cyberpsychosis runs use hot red-orange instead of the calm emerald.</summary>
    public bool Overclocked;

    public override OverlaySpace Space => OverlaySpace.ScreenSpaceBelowWorld;

    protected override void Draw(in OverlayDrawArgs args)
    {
        var b = args.ViewportBounds;
        var w = b.Right - b.Left;
        var h = b.Bottom - b.Top;
        if (w <= 0 || h <= 0)
            return;

        var handle = args.ScreenHandle;
        var tint = Overclocked ? Aggressive : Emerald;

        // Full-viewport tint, very subtle so the world stays readable.
        handle.DrawRect(
            new UIBox2(b.Left, b.Top, b.Right, b.Bottom),
            tint.WithAlpha(0.03f));

        // Scalable edge vignette: nested frames that get stronger toward the screen edge.
        var minDim = MathF.Min(w, h);
        var band = MathF.Max(2f, minDim * 0.003f);
        var steps = Math.Clamp((int) (minDim / band), 8, 24);

        for (var i = 0; i < steps; i++)
        {
            var inset = i * band;
            var alpha = 0.004f + 0.006f * (steps - i) / steps;
            var color = tint.WithAlpha(alpha);

            handle.DrawRect(new UIBox2(inset, inset, b.Right - inset, inset + band), color);
            handle.DrawRect(new UIBox2(inset, b.Bottom - inset - band, b.Right - inset, b.Bottom - inset), color);
            handle.DrawRect(new UIBox2(inset, inset, inset + band, b.Bottom - inset), color);
            handle.DrawRect(new UIBox2(b.Right - inset - band, inset, b.Right - inset, b.Bottom - inset), color);
        }
    }
}