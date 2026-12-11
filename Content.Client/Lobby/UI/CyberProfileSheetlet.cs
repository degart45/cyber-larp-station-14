using Content.Client.MainMenu.UI;
using Content.Client.Resources;
using Content.Client.Stylesheets;
using Content.Client.Stylesheets.Fonts;
using Content.Client.Stylesheets.Stylesheets;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using static Content.Client.Stylesheets.StylesheetHelpers;

namespace Content.Client.Lobby.UI;

/// <summary>
///     Skins the character setup window: cards, tab strip, action buttons and character slots.
///     Only visuals are touched; every control keeps its name and behaviour.
/// </summary>
[CyberSheetlet]
public sealed class CyberProfileSheetlet : Sheetlet<NanotrasenStylesheet>
{
    public override StyleRule[] GetRules(NanotrasenStylesheet sheet, object config)
    {
        var display12 = ResCache.GetFont(CyberTheme.FontDisplay, 12);
        var display13 = ResCache.GetFont(CyberTheme.FontDisplay, 13);
        var displayBold13 = ResCache.GetFont(CyberTheme.FontDisplayBold, 13);

        var cardBox = CyberTheme.Patch(ResCache, "panel_frame.png", 18, 18, 18, 18);

        var btnNormal = CyberTheme.Patch(ResCache, "btn_normal.png", 16, 16, 10, 10, 14, 6);
        var btnHover = CyberTheme.Patch(ResCache, "btn_hover.png", 16, 16, 10, 10, 14, 6);
        var btnPressed = CyberTheme.Patch(ResCache, "btn_pressed.png", 16, 16, 10, 10, 14, 6);
        var btnDisabled = CyberTheme.Patch(ResCache, "btn_disabled.png", 16, 16, 10, 10, 14, 6);
        var btnDanger = CyberTheme.Patch(ResCache, "btn_danger_normal.png", 16, 16, 10, 10, 14, 6);
        var btnDangerHover = CyberTheme.Patch(ResCache, "btn_danger_hover.png", 16, 16, 10, 10, 14, 6);

        // Tabs are short, so a flat neon frame reads better than a chamfered 9-patch.
        // Content margins keep the label away from the frame and give the gap between tabs.
        var tabActive = CyberTheme.Flat(CyberTheme.PanelRaised, CyberTheme.Accent, 1f);
        tabActive.SetContentMarginOverride(StyleBox.Margin.Horizontal, 10);
        tabActive.SetContentMarginOverride(StyleBox.Margin.Vertical, 4);

        var tabInactive = CyberTheme.Flat(CyberTheme.Panel, Color.FromHex("#2A3439"), 1f);
        tabInactive.SetContentMarginOverride(StyleBox.Margin.Horizontal, 10);
        tabInactive.SetContentMarginOverride(StyleBox.Margin.Vertical, 4);

        var normal = CyberTheme.IdentifierProfile;
        var primary = CyberTheme.IdentifierProfilePrimary;
        var danger = CyberTheme.IdentifierProfileDanger;
        var slot = CyberTheme.IdentifierProfileSlot;

        return
        [
            // ---- cards --------------------------------------------------------------
            E<PanelContainer>()
                .Class(CyberTheme.ClassProfileCard)
                .Panel(cardBox),

            // Frame behind the whole character editor. Stock themes keep it transparent.
            E<PanelContainer>()
                .Class(CyberTheme.ClassProfileBackground)
                .Panel(cardBox),

            // Small frames (icons, short rows) where a 18px 9-patch would not fit.
            E<PanelContainer>()
                .Class(CyberTheme.ClassProfileFrame)
                .Panel(CyberTheme.Flat(Color.FromHex("#0E1412"), Color.FromHex("#1E2A26"), 1f)),

            // ---- tab strip ----------------------------------------------------------
            E<TabContainer>()
                .Class(CyberTheme.ClassProfileTabs)
                .Prop(TabContainer.StylePropertyTabStyleBox, tabActive)
                .Prop(TabContainer.StylePropertyTabStyleBoxInactive, tabInactive)
                .Prop(TabContainer.StylePropertyPanelStyleBox, cardBox)
                .Prop(TabContainer.StylePropertyTabFontColorInactive, CyberTheme.TextDim)
                .Prop("tab-font-color", CyberTheme.Accent)
                .Prop("font", displayBold13),

            // ---- headings -----------------------------------------------------------
            E<Label>()
                .Identifier(CyberTheme.IdentifierHeading)
                .Prop(Label.StylePropertyFont, displayBold13)
                .FontColor(CyberTheme.Accent),

            // ---- normal buttons -----------------------------------------------------
            E<Button>().Identifier(normal).PseudoNormal().Box(btnNormal),
            E<Button>().Identifier(normal).PseudoHovered().Box(btnHover),
            E<Button>().Identifier(normal).PseudoPressed().Box(btnPressed),
            E<Button>().Identifier(normal).PseudoDisabled().Box(btnDisabled),
            E<Button>().Identifier(normal).ParentOf(E<Label>()).Font(display12).FontColor(CyberTheme.Text),
            E<Button>().Identifier(normal).PseudoHovered().ParentOf(E<Label>()).FontColor(CyberTheme.Accent),
            E<Button>().Identifier(normal).PseudoPressed().ParentOf(E<Label>()).FontColor(CyberTheme.Backdrop),
            E<Button>().Identifier(normal).PseudoDisabled().ParentOf(E<Label>()).FontColor(CyberTheme.TextFaint),

            // ---- primary button (save profile) --------------------------------------
            E<Button>().Identifier(primary).PseudoNormal().Box(btnNormal),
            E<Button>().Identifier(primary).PseudoHovered().Box(btnHover),
            E<Button>().Identifier(primary).PseudoPressed().Box(btnPressed),
            E<Button>().Identifier(primary).PseudoDisabled().Box(btnDisabled),
            E<Button>().Identifier(primary).ParentOf(E<Label>()).Font(displayBold13).FontColor(CyberTheme.Accent),
            E<Button>().Identifier(primary).PseudoPressed().ParentOf(E<Label>()).FontColor(CyberTheme.Backdrop),

            // ---- danger button (close / discard) ------------------------------------
            E<Button>().Identifier(danger).PseudoNormal().Box(btnDanger),
            E<Button>().Identifier(danger).PseudoHovered().Box(btnDangerHover),
            E<Button>().Identifier(danger).PseudoPressed().Box(btnDangerHover),
            E<Button>().Identifier(danger).PseudoDisabled().Box(btnDisabled),
            E<Button>().Identifier(danger).ParentOf(E<Label>()).Font(display12).FontColor(CyberTheme.Danger),
            E<Button>().Identifier(danger).PseudoHovered().ParentOf(E<Label>())
                .FontColor(Color.FromHex("#FFE3E1")),

            // ---- character slot entries ---------------------------------------------
            E<ContainerButton>().Identifier(slot).PseudoNormal().Box(btnNormal),
            E<ContainerButton>().Identifier(slot).PseudoHovered().Box(btnHover),
            E<ContainerButton>().Identifier(slot).PseudoPressed().Box(btnPressed),
            E<ContainerButton>().Identifier(slot).PseudoDisabled().Box(btnDisabled),
            E<ContainerButton>().Identifier(slot).ParentOf(E<Label>()).Font(display12)
                .FontColor(CyberTheme.Text),
        ];
    }
}
