using JetBrains.Annotations;

namespace Content.Client.Stylesheets.Stylesheets;

/// <summary>
///     The fork's own HUD theme. It is the stock Nanotrasen stylesheet plus every sheetlet
///     marked with <see cref="CyberSheetletAttribute"/>, so the cyberpunk look only appears
///     while this theme is selected.
/// </summary>
[PublicAPI]
public sealed class CyberLarpStylesheet : NanotrasenStylesheet
{
    /// <summary>
    ///     Name of the theme and of the stylesheet. Must match the <c>hudTheme</c> and
    ///     <c>uiTheme</c> prototype ids.
    /// </summary>
    public const string Name = "CyberLarp";

    public override string StylesheetName => Name;

    public CyberLarpStylesheet(object config, StylesheetManager man) : base(config, man, true)
    {
    }
}
