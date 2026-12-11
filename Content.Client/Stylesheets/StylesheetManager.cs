using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Client.Stylesheets.Stylesheets;
using Robust.Client.UserInterface;
using Robust.Shared;
using Robust.Shared.Configuration;
using Robust.Shared.Reflection;

namespace Content.Client.Stylesheets
{
    public sealed partial class StylesheetManager : IStylesheetManager
    {
        [Dependency] private ILogManager _logManager = default!;
        [Dependency] private IUserInterfaceManager _userInterfaceManager = default!;
        [Dependency] private IReflectionManager _reflection = default!;
        [Dependency] private IConfigurationManager _configManager = default!;

        public Stylesheet SheetNanotrasen { get; private set; } = default!;
        public Stylesheet SheetSystem { get; private set; } = default!;
        public Stylesheet SheetCyberLarp { get; private set; } = default!;

        private Dictionary<string, Stylesheet> Stylesheets { get; set; } = default!;

        public bool TryGetStylesheet(string name, [MaybeNullWhen(false)] out Stylesheet stylesheet)
        {
            return Stylesheets.TryGetValue(name, out stylesheet);
        }

        public HashSet<Type> UnusedSheetlets { get; private set; } = [];

        public void Initialize()
        {
            var sawmill = _logManager.GetSawmill("style");
            sawmill.Debug("Initializing Stylesheets...");
            var sw = Stopwatch.StartNew();

            // add all sheetlets to the hashset
            var tys = _reflection.FindTypesWithAttribute<CommonSheetletAttribute>();
            UnusedSheetlets = [..tys];

            Stylesheets = new Dictionary<string, Stylesheet>();
            SheetNanotrasen = Init(new NanotrasenStylesheet(new BaseStylesheet.NoConfig(), this));
            SheetSystem = Init(new SystemStylesheet(new BaseStylesheet.NoConfig(), this));
            SheetCyberLarp = Init(new CyberLarpStylesheet(new BaseStylesheet.NoConfig(), this));

            ApplyTheme(_configManager.GetCVar(CVars.InterfaceTheme));
            _configManager.OnValueChanged(CVars.InterfaceTheme, ApplyTheme);

            // warn about unused sheetlets
            if (UnusedSheetlets.Count > 0)
            {
                var sheetlets = UnusedSheetlets.AsEnumerable()
                    .Take(5)
                    .Select(t => t.FullName ?? "<could not get FullName>")
                    .ToArray();
                sawmill.Error($"There are unloaded sheetlets: {string.Join(", ", sheetlets)}");
            }

            sawmill.Debug($"Initialized {_styleRuleCount} style rules in {sw.Elapsed}");
        }

        private int _styleRuleCount;

        /// <summary>
        ///     Swaps the active stylesheet when the player picks another HUD theme in the options.
        ///     Every stock theme (Default, Minimalist, Plasmafire, Slimecore, Clockwork) uses the
        ///     plain Nanotrasen stylesheet. Only the CyberLarp theme loads the fork's sheetlets,
        ///     so the Tektur font, neon palette and cyber 9-patch textures never leak into them.
        /// </summary>
        private void ApplyTheme(string theme)
        {
            // Assigning the stylesheet restyles every UI root, so the switch is instant and
            // needs no restart. Controls that set their own stylesheet keep it, as intended.
            _userInterfaceManager.Stylesheet =
                string.Equals(theme, CyberLarpStylesheet.Name, StringComparison.OrdinalIgnoreCase)
                    ? SheetCyberLarp
                    : SheetNanotrasen;

            _logManager.GetSawmill("style").Debug($"Applied HUD theme '{theme}'");
        }

        private Stylesheet Init(BaseStylesheet baseSheet)
        {
            Stylesheets.Add(baseSheet.StylesheetName, baseSheet.Stylesheet);
            _styleRuleCount += baseSheet.Stylesheet.Rules.Count;
            return baseSheet.Stylesheet;
        }
    }
}
