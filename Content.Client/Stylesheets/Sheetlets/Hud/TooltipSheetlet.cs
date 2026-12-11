using Content.Client.Examine;
using Content.Client.MainMenu.UI;
using Content.Client.Stylesheets.Fonts;
using Content.Client.Stylesheets.SheetletConfigs;
using Content.Client.Stylesheets.Stylesheets;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using static Content.Client.Stylesheets.StylesheetHelpers;

namespace Content.Client.Stylesheets.Sheetlets.Hud;

[CommonSheetlet]
public sealed class TooltipSheetlet<T> : Sheetlet<T> where T: PalettedStylesheet, ITooltipConfig
{
    public override StyleRule[] GetRules(T sheet, object config)
    {
        // Cyberpunk frame: opaque dark plate with a thin emerald outline. A flat box is used
        // instead of a 9-patch texture: the texture's 14px patch margins broke the UI renderer
        // on small speech bubbles, and its stretched centre showed the world through tooltips.
        var tooltipBox = CyberTheme.Flat(CyberTheme.Backdrop, CyberTheme.Accent, 1f);
        tooltipBox.SetContentMarginOverride(StyleBox.Margin.Horizontal, 7);
        tooltipBox.SetContentMarginOverride(StyleBox.Margin.Vertical, 4);

        var whisperBox = CyberTheme.Flat(CyberTheme.Backdrop, CyberTheme.Accent, 1f);
        whisperBox.SetContentMarginOverride(StyleBox.Margin.Horizontal, 7);
        whisperBox.SetContentMarginOverride(StyleBox.Margin.Vertical, 4);

        return
        [
            E<PanelContainer>()
                .Class(StyleClass.TooltipPanel)
                .Panel(tooltipBox),
            E<RichTextLabel>()
                .Class(StyleClass.TooltipTitle)
                .Font(sheet.BaseFont.GetFont(14, FontKind.Bold)),
            E<RichTextLabel>()
                .Class(StyleClass.TooltipDesc)
                .Font(sheet.BaseFont.GetFont(12)),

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

            E<PanelContainer>()
                .Class("speechBox", "whisperBox")
                .ParentOf(E<RichTextLabel>().Class("bubbleContent"))
                .Prop(Label.StylePropertyFont, sheet.BaseFont.GetFont(12, FontKind.Italic)),
            E<PanelContainer>()
                .Class("speechBox", "emoteBox")
                .ParentOf(E<RichTextLabel>().Class("bubbleContent"))
                .Prop(Label.StylePropertyFont, sheet.BaseFont.GetFont(12, FontKind.Italic)),
        ];
    }
}
