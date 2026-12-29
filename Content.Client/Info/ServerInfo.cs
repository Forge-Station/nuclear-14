using Content.Client.Changelog;
using Content.Client.Credits;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.IoC;
using Robust.Shared.Localization;
using Robust.Shared.Utility;

namespace Content.Client.Info
{
    public sealed class ServerInfo : BoxContainer
    {
        private readonly RichTextLabel _richTextLabel;

        public ServerInfo()
        {
            Orientation = LayoutOrientation.Vertical;

            _richTextLabel = new RichTextLabel
            {
                VerticalExpand = true
            };
            AddChild(_richTextLabel);
        }

        // #Forge-Change-Start
        public void SetInfoBlob(string markup, bool plainText = false)
        {
            if (plainText)
            {
                _richTextLabel.SetMessage(FormattedMessage.RemoveMarkupOrThrow(markup));
                return;
            }
            // #Forge-Change-End

            _richTextLabel.SetMessage(FormattedMessage.FromMarkupOrThrow(markup));
        }
    }
}
