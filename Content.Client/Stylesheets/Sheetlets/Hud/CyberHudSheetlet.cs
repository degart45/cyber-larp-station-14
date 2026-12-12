using Content.Client.ContextMenu.UI;
using Content.Client.Examine;
using Content.Client.MainMenu.UI;
using Content.Client.Resources;
using Content.Client.Stylesheets.Fonts;
using Content.Client.Stylesheets.Stylesheets;
using Content.Client.UserInterface.Controls;
using Content.Client.UserInterface.Systems.Actions.Controls;
using Content.Client.UserInterface.Systems.Chat.Controls;
using Content.Client.Verbs.UI;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using static Content.Client.Stylesheets.StylesheetHelpers;

namespace Content.Client.Stylesheets.Sheetlets.Hud;

/// <summary>
///     Skins the in-round HUD: chat frame and channel buttons, the top-left menu bar and the
///     right-click context menu. Only visuals are touched.
/// </summary>
[CyberSheetlet]
public sealed class CyberHudSheetlet : Sheetlet<NanotrasenStylesheet>
{
    public override StyleRule[] GetRules(NanotrasenStylesheet sheet, object config)
    {
        var display12 = ResCache.GetFont(CyberTheme.FontDisplay, 12);

        // ---- chat ---------------------------------------------------------------
        var chatInput = CyberTheme.Flat(CyberTheme.Panel, CyberTheme.Accent, 1f);
        chatInput.SetContentMarginOverride(StyleBox.Margin.Horizontal, 6);
        chatInput.SetContentMarginOverride(StyleBox.Margin.Vertical, 3);

        var channelNormal = CyberTheme.Flat(CyberTheme.Panel, CyberTheme.BorderDim, 1f);
        channelNormal.SetContentMarginOverride(StyleBox.Margin.Horizontal, 6);
        channelNormal.SetContentMarginOverride(StyleBox.Margin.Vertical, 2);

        var channelActive = CyberTheme.Flat(CyberTheme.PanelRaised, CyberTheme.Accent, 1f);
        channelActive.SetContentMarginOverride(StyleBox.Margin.Horizontal, 6);
        channelActive.SetContentMarginOverride(StyleBox.Margin.Vertical, 2);

        // ---- top-left menu bar --------------------------------------------------
        var topNormal = CyberTheme.Flat(CyberTheme.Panel, CyberTheme.Accent, 1f);
        topNormal.SetContentMarginOverride(StyleBox.Margin.All, 2);

        var topHover = CyberTheme.Flat(CyberTheme.PanelRaised, CyberTheme.Accent, 1f);
        topHover.SetContentMarginOverride(StyleBox.Margin.All, 2);

        var topPressed = CyberTheme.Flat(CyberTheme.Accent, CyberTheme.Accent, 1f);
        topPressed.SetContentMarginOverride(StyleBox.Margin.All, 2);

        var topDanger = CyberTheme.Flat(CyberTheme.PanelDanger, CyberTheme.Danger, 1f);
        topDanger.SetContentMarginOverride(StyleBox.Margin.All, 2);

        var topDangerHover = CyberTheme.Flat(CyberTheme.PanelDangerRaised, CyberTheme.Danger, 1f);
        topDangerHover.SetContentMarginOverride(StyleBox.Margin.All, 2);

        var topDangerPressed = CyberTheme.Flat(CyberTheme.Danger, CyberTheme.Danger, 1f);
        topDangerPressed.SetContentMarginOverride(StyleBox.Margin.All, 2);

        // ---- tooltips and speech bubbles -----------------------------------------
        // A flat plate is used instead of a 9-patch: its 14px patch margins broke the UI renderer
        // on small speech bubbles, and its stretched centre showed the world through tooltips.
        var tooltipBox = CyberTheme.Flat(CyberTheme.Backdrop, CyberTheme.Accent, 1f);
        tooltipBox.SetContentMarginOverride(StyleBox.Margin.Horizontal, 7);
        tooltipBox.SetContentMarginOverride(StyleBox.Margin.Vertical, 4);

        var whisperBox = CyberTheme.Flat(CyberTheme.Backdrop, CyberTheme.Accent, 1f);
        whisperBox.SetContentMarginOverride(StyleBox.Margin.Horizontal, 7);
        whisperBox.SetContentMarginOverride(StyleBox.Margin.Vertical, 4);

        // ---- action button hover frame -------------------------------------------
        // The common sheetlet uses the stock gold highlight; the fork keeps its neon one.
        var actionHighlight = new StyleBoxTexture
        {
            Texture = ResCache.GetTexture("/Textures/Interface/CyberLarp/hand_slot_highlight.png"),
        };
        actionHighlight.SetPatchMargin(StyleBox.Margin.All, 2);

        // ---- context menu -------------------------------------------------------
        var contextPanel = CyberTheme.Flat(CyberTheme.Panel, CyberTheme.Accent, 1f);
        contextPanel.SetContentMarginOverride(StyleBox.Margin.All, 4);

        var contextRow = CyberTheme.Flat(Color.Transparent);
        var contextRowHover = CyberTheme.Flat(CyberTheme.PanelRaised, CyberTheme.Accent, 1f);
        var contextRowPressed = CyberTheme.Flat(CyberTheme.AccentDim, CyberTheme.Accent, 1f);
        var contextDanger = CyberTheme.Flat(CyberTheme.PanelDanger, CyberTheme.Danger, 1f);
        var contextDangerHover = CyberTheme.Flat(CyberTheme.PanelDangerRaised, CyberTheme.Danger, 1f);

        return
        [
            // ---- action button hover frame --------------------------------------
            E<PanelContainer>()
                .Class(ActionButton.StyleClassActionHighlightRect)
                .Panel(actionHighlight),

            // ---- chat input frame ----------------------------------------------
            E<PanelContainer>()
                .Class(ChatInputBox.StyleClassChatPanel)
                .Class(CyberTheme.ClassChatInput)
                .Panel(chatInput),

            E<LineEdit>()
                .Class(ChatInputBox.StyleClassChatLineEdit)
                .Class(CyberTheme.ClassChatLine)
                .Prop(LineEdit.StylePropertyStyleBox, new StyleBoxEmpty())
                .Prop("font-color", CyberTheme.Text)
                .Prop(LineEdit.StylePropertyCursorColor, CyberTheme.Accent),

            // ---- chat channel buttons (selector + filter) -----------------------
            E<Button>()
                .Class(ChannelSelectorItemButton.StyleClassChatSelectorOptionButton)
                .Class(CyberTheme.ClassChatChannel)
                .PseudoNormal()
                .Box(channelNormal),
            E<Button>()
                .Class(ChannelSelectorItemButton.StyleClassChatSelectorOptionButton)
                .Class(CyberTheme.ClassChatChannel)
                .PseudoHovered()
                .Box(channelActive),
            E<Button>()
                .Class(ChannelSelectorItemButton.StyleClassChatSelectorOptionButton)
                .Class(CyberTheme.ClassChatChannel)
                .PseudoPressed()
                .Box(channelActive),
            E<Button>()
                .Class(ChannelSelectorItemButton.StyleClassChatSelectorOptionButton)
                .Class(CyberTheme.ClassChatChannel)
                .PseudoNormal()
                .ParentOf(E<Label>())
                .Font(display12)
                .FontColor(CyberTheme.Text),

            E<ContainerButton>()
                .Class(ChatInputBox.StyleClassChatFilterOptionButton)
                .Class(CyberTheme.ClassChatChannel)
                .PseudoNormal()
                .Box(channelNormal),
            E<ContainerButton>()
                .Class(ChatInputBox.StyleClassChatFilterOptionButton)
                .Class(CyberTheme.ClassChatChannel)
                .PseudoHovered()
                .Box(channelActive),
            E<ContainerButton>()
                .Class(ChatInputBox.StyleClassChatFilterOptionButton)
                .Class(CyberTheme.ClassChatChannel)
                .PseudoPressed()
                .Box(channelActive),

            // ---- top-left menu bar ----------------------------------------------
            E<MenuButton>()
                .Class(CyberTheme.ClassTopButton)
                .PseudoNormal()
                .Box(topNormal),
            E<MenuButton>()
                .Class(CyberTheme.ClassTopButton)
                .PseudoHovered()
                .Box(topHover),
            E<MenuButton>()
                .Class(CyberTheme.ClassTopButton)
                .PseudoPressed()
                .Box(topPressed),

            E<MenuButton>()
                .Class(CyberTheme.ClassTopButtonDanger)
                .PseudoNormal()
                .Box(topDanger),
            E<MenuButton>()
                .Class(CyberTheme.ClassTopButtonDanger)
                .PseudoHovered()
                .Box(topDangerHover),
            E<MenuButton>()
                .Class(CyberTheme.ClassTopButtonDanger)
                .PseudoPressed()
                .Box(topDangerPressed),

            // Icon and key-hint tint. The control reads these properties, so the colours live
            // here and not inside the control.
            E<MenuButton>()
                .Class(CyberTheme.ClassTopButton)
                .Prop(MenuButton.StylePropertyIconNormal, CyberTheme.Accent)
                .Prop(MenuButton.StylePropertyIconHovered, Color.FromHex("#5CFFC4"))
                .Prop(MenuButton.StylePropertyIconPressed, CyberTheme.Backdrop),
            E<MenuButton>()
                .Class(CyberTheme.ClassTopButtonDanger)
                .Prop(MenuButton.StylePropertyIconNormal, CyberTheme.Danger)
                .Prop(MenuButton.StylePropertyIconHovered, Color.FromHex("#FFE3E1"))
                .Prop(MenuButton.StylePropertyIconPressed, CyberTheme.Backdrop),

            // ---- context menu ---------------------------------------------------
            E<PanelContainer>()
                .Class(ContextMenuPopup.StyleClassContextMenuPopup)
                .Class(CyberTheme.ClassContextPanel)
                .Panel(contextPanel),

            E<ContextMenuElement>()
                .Class(ContextMenuElement.StyleClassContextMenuButton)
                .Class(CyberTheme.ClassContextRow)
                .PseudoNormal()
                .Box(contextRow),
            E<ContextMenuElement>()
                .Class(ContextMenuElement.StyleClassContextMenuButton)
                .Class(CyberTheme.ClassContextRow)
                .PseudoHovered()
                .Box(contextRowHover),
            E<ContextMenuElement>()
                .Class(ContextMenuElement.StyleClassContextMenuButton)
                .Class(CyberTheme.ClassContextRow)
                .PseudoPressed()
                .Box(contextRowPressed),

            // Destructive confirmations inside the context menu.
            E<ContextMenuElement>()
                .Class(ConfirmationMenuElement.StyleClassConfirmationContextMenuButton)
                .Class(CyberTheme.ClassContextDanger)
                .PseudoNormal()
                .Box(contextDanger),
            E<ContextMenuElement>()
                .Class(ConfirmationMenuElement.StyleClassConfirmationContextMenuButton)
                .Class(CyberTheme.ClassContextDanger)
                .PseudoHovered()
                .Box(contextDangerHover),
            E<ContextMenuElement>()
                .Class(ConfirmationMenuElement.StyleClassConfirmationContextMenuButton)
                .Class(CyberTheme.ClassContextDanger)
                .PseudoPressed()
                .Box(contextDangerHover),

            // ---- tooltips and speech bubbles -------------------------------------
            E<PanelContainer>()
                .Class(StyleClass.TooltipPanel)
                .Panel(tooltipBox),
            E<Tooltip>()
                // ReSharper disable once AccessToStaticMemberViaDerivedType
                .Prop(Tooltip.StylePropertyPanel, tooltipBox),
            E<PanelContainer>()
                .Class(ExamineSystem.StyleClassEntityTooltip)
                .Panel(tooltipBox),
            E<PanelContainer>()
                .Class("speechBox", "sayBox")
                .Panel(tooltipBox),
            E<PanelContainer>()
                .Class("speechBox", "whisperBox")
                .Panel(whisperBox),
        ];
    }
}
