using Content.Client.Resources;
using Content.Client.Stylesheets;
using Content.Client.Stylesheets.Fonts;
using Content.Client.Stylesheets.Stylesheets;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using static Content.Client.Stylesheets.StylesheetHelpers;

namespace Content.Client.MainMenu.UI;

[CyberSheetlet]
public sealed class MainMenuSheetlet : Sheetlet<NanotrasenStylesheet>
{
    public override StyleRule[] GetRules(NanotrasenStylesheet sheet, object config)
    {
        var mono10 = ResCache.GetFont(CyberTheme.FontMonoRegular, 10);
        var mono12 = ResCache.GetFont(CyberTheme.FontMono, 12);
        var mono13 = ResCache.GetFont(CyberTheme.FontMono, 13);
        var display14 = ResCache.GetFont(CyberTheme.FontDisplay, 14);
        var display22 = ResCache.GetFont(CyberTheme.FontDisplayBold, 22);
        var display28 = ResCache.GetFont(CyberTheme.FontDisplayBold, 28);

        // Panels: 64x64 chamfered frames, 9-patch corners at 18px.
        var panelBox = CyberTheme.Patch(ResCache, "panel_frame.png", 18, 18, 18, 18);
        var panelFlatBox = CyberTheme.Patch(ResCache, "panel_frame_flat.png", 18, 18, 18, 18);
        var dividerBox = CyberTheme.Patch(ResCache, "separator.png", 10, 10, 2, 2);
        var inputBox = CyberTheme.Patch(ResCache, "panel_frame_flat.png", 14, 14, 14, 14, 10, 6);

        // Buttons: 96x40 nine-patches, corners at 16/10px.
        var btnNormal = CyberTheme.Patch(ResCache, "btn_normal.png", 16, 16, 10, 10, 14, 6);
        var btnHover = CyberTheme.Patch(ResCache, "btn_hover.png", 16, 16, 10, 10, 14, 6);
        var btnPressed = CyberTheme.Patch(ResCache, "btn_pressed.png", 16, 16, 10, 10, 14, 6);
        var btnDisabled = CyberTheme.Patch(ResCache, "btn_disabled.png", 16, 16, 10, 10, 14, 6);
        var btnDanger = CyberTheme.Patch(ResCache, "btn_danger_normal.png", 16, 16, 10, 10, 14, 6);
        var btnDangerHover = CyberTheme.Patch(ResCache, "btn_danger_hover.png", 16, 16, 10, 10, 14, 6);

        var meterBackground = CyberTheme.Flat(Color.FromHex("#0E1412"), Color.FromHex("#1E2A26"), 1f);

        var id = MainMenuControl.StyleIdentifierMainMenu;

        return
        [
            // ---- backdrops & panels -------------------------------------------------
            E<PanelContainer>()
                .Class(CyberTheme.ClassBackdrop)
                .Panel(CyberTheme.Flat(CyberTheme.Backdrop.WithAlpha(0.87f))),
            E<PanelContainer>()
                .Class(CyberTheme.ClassPanel)
                .Panel(panelBox),
            E<PanelContainer>()
                .Class(CyberTheme.ClassPanelFlat)
                .Panel(panelFlatBox),
            E<PanelContainer>()
                .Class(CyberTheme.ClassDivider)
                .Panel(dividerBox),
            E<PanelContainer>()
                .Class(CyberTheme.ClassAccentBar)
                .Panel(CyberTheme.Flat(CyberTheme.Accent)),

            // ---- typography ---------------------------------------------------------
            E<Label>()
                .Class(CyberTheme.ClassAccentText)
                .FontColor(CyberTheme.Accent),
            E<Label>()
                .Class(CyberTheme.ClassDimText)
                .FontColor(CyberTheme.TextDim),
            E<Label>()
                .Class(CyberTheme.ClassFaintText)
                .FontColor(CyberTheme.TextFaint),
            E<Label>()
                .Class(CyberTheme.ClassValueText)
                .Prop(Label.StylePropertyFont, mono13)
                .FontColor(CyberTheme.Text),
            E<Label>()
                .Class(CyberTheme.ClassBigText)
                .Prop(Label.StylePropertyFont, display28)
                .FontColor(CyberTheme.Accent),
            E<Label>()
                .Class(CyberTheme.ClassWordmark)
                .Prop(Label.StylePropertyFont, display22)
                .FontColor(CyberTheme.Text),

            // ---- text inputs --------------------------------------------------------
            E<LineEdit>()
                .Class(CyberTheme.ClassInput)
                .Prop(LineEdit.StylePropertyStyleBox, inputBox)
                .Prop(Label.StylePropertyFont, mono12)
                .Prop("font-color", CyberTheme.Text)
                .Prop(LineEdit.StylePropertyCursorColor, CyberTheme.Accent)
                .Prop(LineEdit.StylePropertySelectionColor, CyberTheme.AccentDim.WithAlpha(0.4f)),

            // ---- player load meter --------------------------------------------------
            E<ProgressBar>()
                .Class(CyberTheme.ClassMeter)
                .Prop(ProgressBar.StylePropertyBackground, meterBackground)
                .Prop(ProgressBar.StylePropertyForeground, CyberTheme.Flat(CyberTheme.Accent)),

            // ---- main menu buttons --------------------------------------------------
            E<Button>()
                .Identifier(id)
                .PseudoNormal()
                .Box(btnNormal),
            E<Button>()
                .Identifier(id)
                .PseudoHovered()
                .Box(btnHover),
            E<Button>()
                .Identifier(id)
                .PseudoPressed()
                .Box(btnPressed),
            E<Button>()
                .Identifier(id)
                .PseudoDisabled()
                .Box(btnDisabled),
            E<Button>()
                .Identifier(id)
                .ParentOf(E<Label>())
                .Font(display14)
                .FontColor(CyberTheme.Text),
            E<Button>()
                .Identifier(id)
                .PseudoHovered()
                .ParentOf(E<Label>())
                .FontColor(CyberTheme.Accent),
            E<Button>()
                .Identifier(id)
                .PseudoPressed()
                .ParentOf(E<Label>())
                .FontColor(CyberTheme.Backdrop),
            E<Button>()
                .Identifier(id)
                .PseudoDisabled()
                .ParentOf(E<Label>())
                .FontColor(CyberTheme.TextFaint),

            // Primary action (direct connect).
            E<Button>()
                .Class(CyberTheme.ClassButtonPrimary)
                .Identifier(id)
                .ParentOf(E<Label>())
                .FontColor(CyberTheme.Accent),

            // Destructive action (quit).
            E<Button>()
                .Identifier(id)
                .Class(CyberTheme.ClassButtonDanger)
                .PseudoNormal()
                .Box(btnDanger),
            E<Button>()
                .Identifier(id)
                .Class(CyberTheme.ClassButtonDanger)
                .PseudoHovered()
                .Box(btnDangerHover),
            E<Button>()
                .Identifier(id)
                .Class(CyberTheme.ClassButtonDanger)
                .PseudoPressed()
                .Box(btnDangerHover),
            E<Button>()
                .Identifier(id)
                .Class(CyberTheme.ClassButtonDanger)
                .ParentOf(E<Label>())
                .FontColor(CyberTheme.Danger),
            E<Button>()
                .Identifier(id)
                .Class(CyberTheme.ClassButtonDanger)
                .PseudoHovered()
                .ParentOf(E<Label>())
                .FontColor(Color.FromHex("#FFE3E1")),

            // Small console lettering inside the dashboard cards.
            E<Label>()
                .Class(CyberTheme.ClassDimText)
                .Prop(Label.StylePropertyFont, mono10),

            // ---- decorations --------------------------------------------------------
            E<TextureRect>()
                .Class(CyberTheme.ClassScanlines)
                .Prop(Control.StylePropertyModulateSelf, CyberTheme.Accent.WithAlpha(0.66f)),
            E<PanelContainer>()
                .Class(CyberTheme.ClassAccentBarDim)
                .Panel(CyberTheme.Flat(CyberTheme.AccentDim.WithAlpha(0.4f))),
            E<Label>()
                .Class(CyberTheme.ClassDangerText)
                .FontColor(CyberTheme.Danger),
            E<RichTextLabel>()
                .Class(CyberTheme.ClassNewsText)
                .Prop(Control.StylePropertyModulateSelf, CyberTheme.TextDim),
        ];
    }
}
