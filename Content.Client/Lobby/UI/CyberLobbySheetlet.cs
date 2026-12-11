using Content.Client.MainMenu.UI;
using Content.Client.Resources;
using Content.Client.Stylesheets;
using Content.Client.Stylesheets.Fonts;
using Content.Client.Stylesheets.Stylesheets;
using Content.Client.UserInterface.Controls;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using static Content.Client.Stylesheets.StylesheetHelpers;

namespace Content.Client.Lobby.UI;

/// <summary>
///     Skins the stock lobby (ready/observe/options/leave, character preview, server info and chat
///     frame) with the cyberpunk theme. Only visuals are touched: every lobby control keeps its name
///     and behaviour.
/// </summary>
[CyberSheetlet]
public sealed class CyberLobbySheetlet : Sheetlet<NanotrasenStylesheet>
{
    public override StyleRule[] GetRules(NanotrasenStylesheet sheet, object config)
    {
        var display12 = ResCache.GetFont(CyberTheme.FontDisplay, 12);
        var display13 = ResCache.GetFont(CyberTheme.FontDisplay, 13);
        var displayBold13 = ResCache.GetFont(CyberTheme.FontDisplayBold, 13);

        var panelBox = CyberTheme.Patch(ResCache, "panel_frame.png", 18, 18, 18, 18);
        var panelRaisedBox = CyberTheme.Patch(ResCache, "panel_frame_flat.png", 18, 18, 18, 18);
        var stripeBox = CyberTheme.Patch(ResCache, "panel_frame_flat.png", 18, 18, 18, 18, 10, 6);

        var btnNormal = CyberTheme.Patch(ResCache, "btn_normal.png", 16, 16, 10, 10, 14, 6);
        var btnHover = CyberTheme.Patch(ResCache, "btn_hover.png", 16, 16, 10, 10, 14, 6);
        var btnPressed = CyberTheme.Patch(ResCache, "btn_pressed.png", 16, 16, 10, 10, 14, 6);
        var btnDisabled = CyberTheme.Patch(ResCache, "btn_disabled.png", 16, 16, 10, 10, 14, 6);
        var btnDanger = CyberTheme.Patch(ResCache, "btn_danger_normal.png", 16, 16, 10, 10, 14, 6);
        var btnDangerHover = CyberTheme.Patch(ResCache, "btn_danger_hover.png", 16, 16, 10, 10, 14, 6);

        var lobby = CyberTheme.IdentifierLobby;
        var lobbyDanger = CyberTheme.IdentifierLobbyDanger;
        var lobbyPrimary = CyberTheme.IdentifierLobbyPrimary;

        return
        [
            // ---- panels -------------------------------------------------------------
            E<PanelContainer>()
                .Class(CyberTheme.ClassLobbyPanel)
                .Panel(panelBox),
            E<PanelContainer>()
                .Class(CyberTheme.ClassLobbyPanelRaised)
                .Panel(panelRaisedBox),

            // The stock stripe behind the ready/observe bar.
            E<StripeBack>()
                .Class(CyberTheme.ClassLobbyStripe)
                .Prop(StripeBack.StylePropertyBackground, stripeBox),

            // Stock separators used as section rules.
            E<Separator>()
                .Class(CyberTheme.ClassLobbyDivider)
                .Prop(Separator.StylePropertyColor, CyberTheme.AccentDim),

            // ---- headings -----------------------------------------------------------
            E<Label>()
                .Identifier(CyberTheme.IdentifierHeading)
                .Prop(Label.StylePropertyFont, displayBold13)
                .FontColor(CyberTheme.Accent),

            // ---- lobby buttons ------------------------------------------------------
            E<Button>()
                .Identifier(lobby)
                .PseudoNormal()
                .Box(btnNormal),
            E<Button>()
                .Identifier(lobby)
                .PseudoHovered()
                .Box(btnHover),
            E<Button>()
                .Identifier(lobby)
                .PseudoPressed()
                .Box(btnPressed),
            E<Button>()
                .Identifier(lobby)
                .PseudoDisabled()
                .Box(btnDisabled),
            E<Button>()
                .Identifier(lobby)
                .ParentOf(E<Label>())
                .Font(display12)
                .FontColor(CyberTheme.Text),
            E<Button>()
                .Identifier(lobby)
                .PseudoHovered()
                .ParentOf(E<Label>())
                .FontColor(CyberTheme.Accent),
            E<Button>()
                .Identifier(lobby)
                .PseudoPressed()
                .ParentOf(E<Label>())
                .FontColor(CyberTheme.Backdrop),

            // Ready / join round: emerald primary.
            E<Button>()
                .Identifier(lobbyPrimary)
                .PseudoNormal()
                .Box(btnNormal),
            E<Button>()
                .Identifier(lobbyPrimary)
                .PseudoHovered()
                .Box(btnHover),
            E<Button>()
                .Identifier(lobbyPrimary)
                .PseudoPressed()
                .Box(btnPressed),
            E<Button>()
                .Identifier(lobbyPrimary)
                .PseudoDisabled()
                .Box(btnDisabled),
            E<Button>()
                .Identifier(lobbyPrimary)
                .ParentOf(E<Label>())
                .Font(displayBold13)
                .FontColor(CyberTheme.Accent),
            E<Button>()
                .Identifier(lobbyPrimary)
                .PseudoPressed()
                .ParentOf(E<Label>())
                .FontColor(CyberTheme.Backdrop),

            // Leave: red destructive.
            E<Button>()
                .Identifier(lobbyDanger)
                .PseudoNormal()
                .Box(btnDanger),
            E<Button>()
                .Identifier(lobbyDanger)
                .PseudoHovered()
                .Box(btnDangerHover),
            E<Button>()
                .Identifier(lobbyDanger)
                .PseudoPressed()
                .Box(btnDangerHover),
            E<Button>()
                .Identifier(lobbyDanger)
                .PseudoDisabled()
                .Box(btnDisabled),
            E<Button>()
                .Identifier(lobbyDanger)
                .ParentOf(E<Label>())
                .Font(display12)
                .FontColor(CyberTheme.Danger),
            E<Button>()
                .Identifier(lobbyDanger)
                .PseudoHovered()
                .ParentOf(E<Label>())
                .FontColor(Color.FromHex("#FFE3E1")),

            // ---- icon buttons (collapse / expand arrows) -----------------------------
            E<TextureButton>()
                .Class(CyberTheme.ClassAccentIcon)
                .Prop(Control.StylePropertyModulateSelf, CyberTheme.Accent),
        ];
    }
}
