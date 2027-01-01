using Content.Client.Stylesheets;
using Robust.Client.Graphics;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Utility;

namespace Content.Client.Lobby.UI;

/// <summary>
///     A trait or a piece of equipment. The signed figure is the change in the remaining budget.
/// </summary>
internal sealed class PreferenceEntry : BoxContainer
{
    private readonly Label _points;
    private readonly Label _name;
    private readonly PanelContainer? _icon;
    private readonly int _value;
    private readonly string? _effect;
    private BoxContainer? _details;
    private RichTextLabel? _title;

    public PreferenceEntry(int value, string name, SpriteView? item = null, string? effect = null)
    {
        _value = value;
        _effect = effect;
        _points = new Label
        {
            Text = value.ToString(),
            StyleClasses = { StyleBase.StyleClassLabelHeading },
            MinWidth = 32,
            MaxWidth = 32,
            ClipText = true,
            Margin = new Thickness(0, 0, 8, 0),
        };
        AddChild(_points);
        if (item != null)
        {
            _icon = new PanelContainer
            {
                PanelOverride = new StyleBoxFlat(Color.FromHex("#2f2f2f")),
                StyleClasses = { "TerminalItem" },
                Children = { item },
            };
            AddChild(_icon);
        }

        _name = new Label { Text = name, Margin = new Thickness(8, 0, 0, 0) };
        AddChild(_name);
    }

    public void ApplyTheme(Button button, bool enabled)
    {
        button.HorizontalExpand = enabled;
        if (!enabled && _details == null)
            return;

        // Drawbacks give points back. Equipment uses the opposite sign for its cost.
        var drawback = _icon == null && _value > 0;
        if (_details == null)
        {
            button.AddStyleClass("TerminalPreference");
            _title = new RichTextLabel { StyleClasses = { _icon == null ? "TerminalTrait" : "TerminalEquipment" } };
            _title.SetMessage(_name.Text ?? string.Empty, Color.White);
            _title.ModulateSelfOverride = drawback ? StyleLobbyTerminal.Drawback : StyleLobbyTerminal.Ink;
            _details = new BoxContainer
            {
                Orientation = LayoutOrientation.Vertical,
                VerticalAlignment = VAlignment.Center,
                HorizontalExpand = true,
                Margin = new Thickness(8, 0, 0, 0),
                SeparationOverride = 2,
                Children = { _title },
            };
            if (!string.IsNullOrWhiteSpace(_effect))
            {
                // Tooltip colours such as yellow are meant for the dark tooltip background.
                var description = new RichTextLabel { StyleClasses = { "TerminalEffect" } };
                description.SetMessage(FormattedMessage.RemoveMarkupPermissive(_effect), StyleLobbyTerminal.Secondary);
                _details.AddChild(description);
            }

            AddChild(_details);
        }

        _details.Visible = enabled;
        _name.Visible = !enabled;
        var delta = _icon == null ? _value : -_value;
        _points.Text = enabled ? delta.ToString("+0;−0;0") : _value.ToString();
        _points.MinWidth = _points.MaxWidth = enabled ? 46 : 32;
        _points.Align = enabled ? Label.AlignMode.Center : Label.AlignMode.Left;
        var style = drawback ? "TerminalDrawback" : delta > 0 ? "TerminalGain" : "TerminalCost";
        if (enabled)
            _points.AddStyleClass(style);
        else
            _points.RemoveStyleClass(style);

        if (_icon != null)
        {
            _icon.SetWidth = _icon.SetHeight = enabled ? 36 : float.NaN;
            _icon.VerticalAlignment = enabled ? VAlignment.Center : VAlignment.Stretch;
            _icon.PanelOverride = enabled ? null : new StyleBoxFlat(Color.FromHex("#2f2f2f"));
        }
    }

    public void SetUnavailable(bool unavailable)
    {
        if (_title == null)
            return;

        _title.ModulateSelfOverride = unavailable ? StyleLobbyTerminal.Drawback : StyleLobbyTerminal.Ink;
        _points.FontColorOverride = unavailable ? StyleLobbyTerminal.Drawback : null;
    }
}
