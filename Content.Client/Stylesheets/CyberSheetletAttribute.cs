using JetBrains.Annotations;

namespace Content.Client.Stylesheets;

/// <summary>
///     Marks a sheetlet that is loaded only by the <c>CyberLarp</c> stylesheet. Unlike
///     <see cref="CommonSheetletAttribute"/> these rules are not applied to the stock HUD themes.
/// </summary>
[PublicAPI]
[MeansImplicitUse]
public sealed class CyberSheetletAttribute : Attribute
{
}
