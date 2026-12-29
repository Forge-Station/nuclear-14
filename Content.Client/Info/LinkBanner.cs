using Content.Client.Changelog;
using Content.Client.UserInterface.Systems.EscapeMenu;
using Content.Client.UserInterface.Systems.Guidebook;
using Content.Shared.CCVar;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Collections;
using Robust.Shared.Configuration;

namespace Content.Client.Info
{
    public sealed class LinkBanner : BoxContainer
    {
        private readonly IConfigurationManager _cfg;

        private ValueList<(CVarDef<string> cVar, Button button)> _infoLinks;

        // #Forge-Change-Start
        private readonly WrapContainer _buttons = new() { SeparationOverride = 6, CrossSeparationOverride = 6 };

        internal void SetExpanded(bool expanded)
        {
            _buttons.HorizontalExpand = expanded;
            foreach (var button in _buttons.Children)
                button.HorizontalExpand = expanded;
        }
        // #Forge-Change-End

        public LinkBanner()
        {
            var buttons = _buttons; // #Forge-Change
            AddChild(buttons);

            var uriOpener = IoCManager.Resolve<IUriOpener>();
            _cfg = IoCManager.Resolve<IConfigurationManager>();

            var rulesButton = new Button() {Text = Loc.GetString("server-info-rules-button")};
            rulesButton.OnPressed += args => new RulesAndInfoWindow().Open();
            buttons.AddChild(rulesButton);

            // #Forge-Change-Start
            AddInfoButton("server-info-discord-button", CCVars.InfoLinksDiscord);
            AddInfoButton("ui-lobby-website-button", CCVars.InfoLinksWebsite,
                "https://site.corvaxforge.ru/");
            AddInfoButton("ui-lobby-wiki-button", CCVars.InfoLinksWiki,
                "https://station14.ru/wiki/Портал:Fallout");
            AddInfoButton("server-info-forum-button", CCVars.InfoLinksForum);
            // #Forge-Change-End

            var guidebookController = UserInterfaceManager.GetUIController<GuidebookUIController>();
            var guidebookButton = new Button() { Text = Loc.GetString("server-info-guidebook-button") };
            guidebookButton.OnPressed += _ =>
            {
                guidebookController.ToggleGuidebook();
            };
            buttons.AddChild(guidebookButton);

            var changelogButton = new ChangelogButton();
            changelogButton.OnPressed += args => UserInterfaceManager.GetUIController<ChangelogUIController>().ToggleWindow();
            buttons.AddChild(changelogButton);

            // #Forge-Change-Start
            foreach (var button in buttons.Children)
                button.AddStyleClass("TerminalUtility");

            void AddInfoButton(string loc, CVarDef<string> cVar, string? fallback = null)
            {
                var button = new Button { Text = Loc.GetString(loc) };
                button.OnPressed += _ =>
                {
                    var url = _cfg.GetCVar(cVar);
                    uriOpener.OpenUri(url == "" && fallback != null ? fallback : url);
                };
                buttons.AddChild(button);
                if (fallback == null)
                    _infoLinks.Add((cVar, button));
            }
            // #Forge-Change-End
        }

        protected override void EnteredTree()
        {
            // LinkBanner is constructed before the client even connects to the server due to UI refactor stuff.
            // We need to update these buttons when the UI is shown.

            base.EnteredTree();

            foreach (var (cVar, link) in _infoLinks)
            {
                link.Visible = _cfg.GetCVar(cVar) != "";
            }
        }
    }
}
