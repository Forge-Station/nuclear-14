using System.Numerics;
using Content.Client.UserInterface.Controls;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.Lobby.UI;

internal sealed class TerminalSections
{
    private const string MoreTitle = "forge-terminal-more";
    private readonly NeoTabContainer _tabs;
    private readonly BoxContainer _nav;
    private readonly OptionButton _more;
    private readonly Control _traits;
    private readonly Action<Control?> _select;
    private readonly List<(Func<Control?> Page, Button Button)> _pinned = new();
    private readonly HashSet<Control> _shown = new();
    private float _moreWidth;
    private float _moreCaptionWidth;

    public TerminalSections(NeoTabContainer tabs, BoxContainer nav, OptionButton more, Control traits,
        Action<Control?> select)
    {
        _tabs = tabs;
        _nav = nav;
        _more = more;
        _traits = traits;
        _select = select;
        _more.AddItem(Loc.GetString(MoreTitle), -1);
        _more.OnItemSelected += args =>
        {
            if (_tabs.PageAt(args.Id) is not { } page)
                return;

            _more.SelectId(args.Id);
            _select(page);
        };
    }

    public void Pin(Func<Control?> page, Button? button = null)
    {
        if (button == null)
        {
            button = new Button();
            _nav.AddChild(button);
        }

        button.SetPositionInParent(_pinned.Count);
        button.AddStyleClass("TerminalIndex");
        button.HorizontalExpand = button.ToggleMode = true;
        // Measure keys even after they have moved into More, so they can return on resize.
        button.ReservesSpace = true;
        button.OnPressed += _ => _select(page());
        _pinned.Add((page, button));
    }

    public void Update(float width)
    {
        var current = _tabs.CurrentControl;

        // Only reserve the More caption. A selected long title must not keep its own key in the menu.
        var caption = (Label) _more.GetChild(0).GetChild(0);
        if (_more.SelectedId == -1)
        {
            _more.Measure(Vector2.PositiveInfinity);
            _moreWidth = _more.DesiredSize.X;
            _moreCaptionWidth = caption.DesiredSize.X;
        }

        var remaining = width - _moreWidth;
        var changed = false;
        _shown.Clear();
        _shown.Add(_traits);
        foreach (var (getPage, button) in _pinned)
        {
            var page = getPage();
            var title = _tabs.VisibleTabTitle(page);
            if (title != null && title != button.Text)
            {
                button.Text = title;
                button.InvalidateMeasure();
            }

            // The disabled voice key explains why the server has no TTS page.
            button.Measure(Vector2.PositiveInfinity);
            var required = button.DesiredSize.X + _nav.SeparationOverride.GetValueOrDefault();
            var visible = (title != null || button.Disabled) && required <= remaining;
            changed |= button.Visible != visible;
            button.Visible = visible;
            button.Pressed = button.Visible && page != null && page == current;
            if (!button.Visible)
                continue;

            remaining -= required;
            if (page != null)
                _shown.Add(page);
        }

        _tabs.UpdatePicker(_more, changed, _shown, MoreTitle);
        _more.Pressed = _more.SelectedId >= 0;
        var limit = _more.Pressed ? remaining + _moreCaptionWidth : float.PositiveInfinity;
        if (caption.MaxWidth != limit)
            caption.MaxWidth = limit;
        caption.RectClipContent = _more.Pressed;
        _more.ToolTip = _more.Pressed ? _tabs.VisibleTabTitle(current) : null;
    }
}
