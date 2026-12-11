using Content.Client.MainMenu.UI;
using Content.Client.Resources;
using Content.Client.Stylesheets;
using Content.Client.Stylesheets.Stylesheets;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using static Content.Client.Stylesheets.StylesheetHelpers;

namespace Content.Client.Cyberware;

/// <summary>
///     Skins the cyberware windows. It is loaded only by the CyberLarp HUD theme, so the stock
///     themes show the same windows with their normal style.
/// </summary>
[CyberSheetlet]
public sealed class CyberwareSheetlet : Sheetlet<NanotrasenStylesheet>
{
    public override StyleRule[] GetRules(NanotrasenStylesheet sheet, object config)
    {
        var display11 = ResCache.GetFont(CyberTheme.FontDisplay, 11);
        var display10 = ResCache.GetFont(CyberTheme.FontDisplay, 10);

        var cardBox = CyberTheme.Patch(ResCache, "panel_frame_flat.png", 12, 12, 12, 12);
        var meterBackground = CyberTheme.Flat(Color.FromHex("#0E1412"), Color.FromHex("#1E2A26"), 1f);

        return
        [
            // ---- slot cards ------------------------------------------------------
            E<PanelContainer>()
                .Class(CyberTheme.ClassWareCard)
                .Panel(cardBox),
            E<PanelContainer>()
                .Class(CyberTheme.ClassWareSlotFrame)
                .Panel(CyberTheme.Flat(Color.FromHex("#0E1412"), CyberTheme.BorderDim, 1f)),

            // ---- scanner grid behind the body preview ----------------------------
            E<TextureRect>()
                .Class(CyberTheme.ClassScannerGrid)
                .Prop(Control.StylePropertyModulateSelf, Color.FromHex("#1E2A26")),

            // ---- text ------------------------------------------------------------
            E<Label>().Class(CyberTheme.ClassWareAccent).FontColor(CyberTheme.Accent),
            E<Label>().Class(CyberTheme.ClassWareZone).FontColor(CyberTheme.AccentDim),
            E<Label>().Class(CyberTheme.ClassWareText).FontColor(CyberTheme.Text),
            E<Label>().Class(CyberTheme.ClassWareFaint).FontColor(CyberTheme.TextFaint),
            E<Label>().Class(CyberTheme.ClassWareName).Font(display11).FontColor(CyberTheme.Text),
            E<Label>().Class(CyberTheme.ClassWareDetail).Font(display10).FontColor(CyberTheme.TextDim),
            E<Label>().Class(CyberTheme.ClassWareWarn).FontColor(CyberTheme.Warning),
            E<Label>().Class(CyberTheme.ClassWareDanger).FontColor(CyberTheme.Danger),

            // ---- neural load meter ------------------------------------------------
            E<ProgressBar>()
                .Class(CyberTheme.ClassWareLoad)
                .Prop(ProgressBar.StylePropertyBackground, meterBackground),
            E<ProgressBar>()
                .Class(CyberTheme.ClassWareLoadOk)
                .Prop(ProgressBar.StylePropertyForeground, CyberTheme.Flat(CyberTheme.Accent)),
            E<ProgressBar>()
                .Class(CyberTheme.ClassWareLoadWarn)
                .Prop(ProgressBar.StylePropertyForeground, CyberTheme.Flat(CyberTheme.Warning)),
            E<ProgressBar>()
                .Class(CyberTheme.ClassWareLoadDanger)
                .Prop(ProgressBar.StylePropertyForeground, CyberTheme.Flat(CyberTheme.Danger)),
        ];
    }
}
