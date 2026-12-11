using Content.Client.MainMenu.UI;
using Content.Client.Resources;
using Content.Client.Stylesheets.Fonts;
using Content.Client.Stylesheets.SheetletConfigs;
using Content.Client.Stylesheets.Stylesheets;
using Content.Client.UserInterface.Controls;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using static Content.Client.Stylesheets.StylesheetHelpers;

namespace Content.Client.Stylesheets.Sheetlets;

/// <summary>
///     Skins the in-round windows that carry the <c>cyberWindow</c> class: the crafting/construction
///     menu, the escape menu and the options menu. Only visuals are touched.
/// </summary>
[CyberSheetlet]
public sealed class CyberMenuSheetlet : Sheetlet<NanotrasenStylesheet>
{
    public override StyleRule[] GetRules(NanotrasenStylesheet sheet, object config)
    {
        var display11 = ResCache.GetFont(CyberTheme.FontDisplay, 11);
        var display12 = ResCache.GetFont(CyberTheme.FontDisplay, 12);
        var displayBold13 = ResCache.GetFont(CyberTheme.FontDisplayBold, 13);

        var inputBox = CyberTheme.Patch(ResCache, "panel_frame_flat.png", 14, 14, 14, 14, 10, 6);

        // Opaque frame: the stock patch is slightly see-through, which let chat and
        // floor objects show through every in-round window.
        var windowPanel = CyberTheme.Patch(ResCache, "panel_frame_solid.png", 18, 18, 18, 18);

        var windowHeader = CyberTheme.Flat(CyberTheme.PanelRaised, CyberTheme.Accent, 1f);
        windowHeader.SetContentMarginOverride(StyleBox.Margin.Horizontal, 6);
        windowHeader.SetContentMarginOverride(StyleBox.Margin.Vertical, 2);

        var btnNormal = CyberTheme.Patch(ResCache, "btn_normal.png", 16, 16, 10, 10, 14, 6);
        var btnHover = CyberTheme.Patch(ResCache, "btn_hover.png", 16, 16, 10, 10, 14, 6);
        var btnPressed = CyberTheme.Patch(ResCache, "btn_pressed.png", 16, 16, 10, 10, 14, 6);
        var btnDisabled = CyberTheme.Patch(ResCache, "btn_disabled.png", 16, 16, 10, 10, 14, 6);
        var btnDanger = CyberTheme.Patch(ResCache, "btn_danger_normal.png", 16, 16, 10, 10, 14, 6);
        var btnDangerHover = CyberTheme.Patch(ResCache, "btn_danger_hover.png", 16, 16, 10, 10, 14, 6);

        // Sliders: emerald fill on a graphite track. The shared slider sheetlet keeps the stock
        // palette colours, so these rules only apply while the CyberLarp theme is active.
        ISliderConfig sliderCfg = sheet;
        var sliderTex = sheet.GetTextureOr(sliderCfg.SliderFillPath, NanotrasenStylesheet.TextureRoot);
        var sliderFillBox = new StyleBoxTexture { Texture = sliderTex, Modulate = CyberTheme.Accent };
        var sliderBackBox = new StyleBoxTexture { Texture = sliderTex, Modulate = CyberTheme.Panel };
        var sliderForeBox = new StyleBoxTexture
        {
            Texture = sheet.GetTextureOr(sliderCfg.SliderOutlinePath, NanotrasenStylesheet.TextureRoot),
            Modulate = CyberTheme.BorderDim,
        };
        var sliderGrabBox = new StyleBoxTexture
        {
            Texture = sheet.GetTextureOr(sliderCfg.SliderGrabber, NanotrasenStylesheet.TextureRoot),
            Modulate = CyberTheme.Accent,
        };
        sliderFillBox.SetPatchMargin(StyleBox.Margin.All, 12);
        sliderBackBox.SetPatchMargin(StyleBox.Margin.All, 12);
        sliderForeBox.SetPatchMargin(StyleBox.Margin.All, 12);
        sliderGrabBox.SetPatchMargin(StyleBox.Margin.All, 12);

        var optionNormal = CyberTheme.Flat(CyberTheme.Panel, CyberTheme.BorderDim, 1f);
        optionNormal.SetContentMarginOverride(StyleBox.Margin.Horizontal, 6);
        optionNormal.SetContentMarginOverride(StyleBox.Margin.Vertical, 2);

        var optionHover = CyberTheme.Flat(CyberTheme.PanelRaised, CyberTheme.Accent, 1f);
        optionHover.SetContentMarginOverride(StyleBox.Margin.Horizontal, 6);
        optionHover.SetContentMarginOverride(StyleBox.Margin.Vertical, 2);

        var recipeCard = CyberTheme.Flat(CyberTheme.Panel, Color.FromHex("#1E2A26"), 1f);
        recipeCard.SetContentMarginOverride(StyleBox.Margin.Horizontal, 4);
        recipeCard.SetContentMarginOverride(StyleBox.Margin.Vertical, 2);

        var recipeCardHover = CyberTheme.Flat(CyberTheme.PanelRaised, CyberTheme.Accent, 1f);
        recipeCardHover.SetContentMarginOverride(StyleBox.Margin.Horizontal, 4);
        recipeCardHover.SetContentMarginOverride(StyleBox.Margin.Vertical, 2);

        var recipeCardPressed = CyberTheme.Flat(CyberTheme.AccentDim, CyberTheme.Accent, 1f);
        recipeCardPressed.SetContentMarginOverride(StyleBox.Margin.Horizontal, 4);
        recipeCardPressed.SetContentMarginOverride(StyleBox.Margin.Vertical, 2);

        return
        [
            // ---- window frame ---------------------------------------------------
            E<DefaultWindow>()
                .Class(CyberTheme.ClassWindow)
                .ParentOf(E<PanelContainer>().Class(DefaultWindow.StyleClassWindowPanel))
                .Panel(windowPanel),

            E<DefaultWindow>()
                .Class(CyberTheme.ClassWindow)
                .ParentOf(E<BoxContainer>())
                .ParentOf(E<PanelContainer>().Class(DefaultWindow.StyleClassWindowHeader))
                .Panel(windowHeader),

            E<DefaultWindow>()
                .Class(CyberTheme.ClassWindow)
                .ParentOf(E<BoxContainer>())
                .ParentOf(E<PanelContainer>().Class(DefaultWindow.StyleClassWindowHeader))
                .ParentOf(E<BoxContainer>())
                .ParentOf(E<Label>().Class(DefaultWindow.StyleClassWindowTitle))
                .Font(displayBold13)
                .FontColor(CyberTheme.Accent),

            // ---- normal buttons -------------------------------------------------
            E<Button>().Class(CyberTheme.ClassButton).PseudoNormal().Box(btnNormal),
            E<Button>().Class(CyberTheme.ClassButton).PseudoHovered().Box(btnHover),
            E<Button>().Class(CyberTheme.ClassButton).PseudoPressed().Box(btnPressed),
            E<Button>().Class(CyberTheme.ClassButton).PseudoDisabled().Box(btnDisabled),
            E<Button>().Class(CyberTheme.ClassButton).PseudoNormal().ParentOf(E<Label>())
                .Font(display12).FontColor(CyberTheme.Text),
            E<Button>().Class(CyberTheme.ClassButton).PseudoHovered().ParentOf(E<Label>())
                .FontColor(CyberTheme.Accent),
            E<Button>().Class(CyberTheme.ClassButton).PseudoPressed().ParentOf(E<Label>())
                .FontColor(CyberTheme.Backdrop),

            // ---- primary buttons (create / apply) -------------------------------
            E<Button>().Class(CyberTheme.ClassButtonPrimary).PseudoNormal().Box(btnNormal),
            E<Button>().Class(CyberTheme.ClassButtonPrimary).PseudoHovered().Box(btnHover),
            E<Button>().Class(CyberTheme.ClassButtonPrimary).PseudoPressed().Box(btnPressed),
            E<Button>().Class(CyberTheme.ClassButtonPrimary).PseudoDisabled().Box(btnDisabled),
            E<Button>().Class(CyberTheme.ClassButtonPrimary).PseudoNormal().ParentOf(E<Label>())
                .Font(displayBold13).FontColor(CyberTheme.Accent),
            E<Button>().Class(CyberTheme.ClassButtonPrimary).PseudoPressed().ParentOf(E<Label>())
                .FontColor(CyberTheme.Backdrop),

            // The long "place construction ghost" label needs a smaller font to fit.
            E<Button>().Class(CyberTheme.ClassBuildButton).PseudoNormal().ParentOf(E<Label>())
                .Font(display11),
            E<Button>().Class(CyberTheme.ClassBuildButton).PseudoDisabled().ParentOf(E<Label>())
                .Font(display11),
            E<Button>().Class(CyberTheme.ClassBuildButton).PseudoPressed().ParentOf(E<Label>())
                .Font(display11),

            // ---- danger buttons (quit / reset / erase) --------------------------
            E<Button>().Class(CyberTheme.ClassButtonDanger).PseudoNormal().Box(btnDanger),
            E<Button>().Class(CyberTheme.ClassButtonDanger).PseudoHovered().Box(btnDangerHover),
            E<Button>().Class(CyberTheme.ClassButtonDanger).PseudoPressed().Box(btnDangerHover),
            E<Button>().Class(CyberTheme.ClassButtonDanger).PseudoDisabled().Box(btnDisabled),
            E<Button>().Class(CyberTheme.ClassButtonDanger).PseudoNormal().ParentOf(E<Label>())
                .Font(display12).FontColor(CyberTheme.Danger),
            E<Button>().Class(CyberTheme.ClassButtonDanger).PseudoHovered().ParentOf(E<Label>())
                .FontColor(Color.FromHex("#FFE3E1")),

            // ---- sliders ---------------------------------------------------------
            E<Slider>()
                .Prop(Slider.StylePropertyBackground, sliderBackBox)
                .Prop(Slider.StylePropertyForeground, sliderForeBox)
                .Prop(Slider.StylePropertyGrabber, sliderGrabBox)
                .Prop(Slider.StylePropertyFill, sliderFillBox),

            // ---- drop-down categories -------------------------------------------
            E<OptionButton>().Class(CyberTheme.ClassOption).PseudoNormal().Box(optionNormal),
            E<OptionButton>().Class(CyberTheme.ClassOption).PseudoHovered().Box(optionHover),
            E<OptionButton>().Class(CyberTheme.ClassOption).PseudoPressed().Box(optionHover),
            E<OptionButton>().Class(CyberTheme.ClassOption).PseudoNormal().ParentOf(E<Label>())
                .Font(display12).FontColor(CyberTheme.Text),

            // ---- cyberInput-styled option button (category selector) ---------------
            E<OptionButton>().Class(CyberTheme.ClassInput).PseudoNormal().Box(inputBox),
            E<OptionButton>().Class(CyberTheme.ClassInput).PseudoHovered().Box(inputBox),
            E<OptionButton>().Class(CyberTheme.ClassInput).PseudoPressed().Box(inputBox),
            E<OptionButton>().Class(CyberTheme.ClassInput).PseudoNormal().ParentOf(E<Label>())
                .Font(display12).FontColor(CyberTheme.Text),

            // ---- recipe cards ---------------------------------------------------
            E<ContainerButton>()
                .Class(ListContainer.StyleClassListContainerButton)
                .Class(CyberTheme.ClassRecipeCard)
                .PseudoNormal()
                .Box(recipeCard),
            E<ContainerButton>()
                .Class(ListContainer.StyleClassListContainerButton)
                .Class(CyberTheme.ClassRecipeCard)
                .PseudoHovered()
                .Box(recipeCardHover),
            E<ContainerButton>()
                .Class(ListContainer.StyleClassListContainerButton)
                .Class(CyberTheme.ClassRecipeCard)
                .PseudoPressed()
                .Box(recipeCardPressed),
        ];
    }
}
