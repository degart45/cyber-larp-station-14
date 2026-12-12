using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Maths;

namespace Content.Client.Cyberware;

/// <summary>
/// Neon tint and edge vignette shown to the local player while their sandevistan runs.
/// </summary>
public sealed class SandevistanScreenOverlay : Overlay
{
    private static readonly Color Emerald = Color.FromHex("#22E0A0");
    private static readonly Color Aggressive = Color.FromHex("#FF5A0A");

    /// <summary>Cyberpsychosis runs use hot red-orange instead of the calm emerald.</summary>
    public bool Overclocked;

    public override OverlaySpace Space => OverlaySpace.ScreenSpace;

    protected override void Draw(in OverlayDrawArgs args)
    {
        var size = args.Viewport.Size;
        if (size.X <= 0 || size.Y <= 0)
            return;

        var handle = args.ScreenHandle;
        var tint = Overclocked ? Aggressive : Emerald;
        var width = size.X;
        var height = size.Y;

        handle.DrawRect(new UIBox2(0f, 0f, width, height), tint.WithAlpha(0.05f));

        // Vignette: nested frames that get stronger toward the screen edge.
        const int steps = 20;
        const float band = 4f;

        for (var i = 0; i < steps; i++)
        {
            var color = tint.WithAlpha(0.006f + 0.0045f * (steps - i));
            var inset = i * band;

            handle.DrawRect(new UIBox2(inset, inset, width - inset, inset + band), color);
            handle.DrawRect(new UIBox2(inset, height - inset - band, width - inset, height - inset), color);
            handle.DrawRect(new UIBox2(inset, inset, inset + band, height - inset), color);
            handle.DrawRect(new UIBox2(width - inset - band, inset, width - inset, height - inset), color);
        }
    }
}
