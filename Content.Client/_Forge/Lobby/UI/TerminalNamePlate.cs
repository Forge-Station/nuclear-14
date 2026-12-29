using System.Text;
using Robust.Client.Graphics;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.Lobby.UI;

internal sealed class TerminalNamePlate
{
    private readonly Button _plate;
    private readonly LineEdit _edit;

    public TerminalNamePlate(Button plate, LineEdit edit)
    {
        _plate = plate;
        _edit = edit;
        _plate.OnPressed += _ => _edit.GrabKeyboardFocus();
        _plate.Label.OnResized += Refresh;
        _edit.OnFocusEnter += _ => _plate.Visible = false;
        _edit.OnFocusExit += _ =>
        {
            Refresh();
            _plate.Visible = true;
        };

        _edit.OnTextEntered += _ =>
        {
            if (IsMounted)
                _edit.ReleaseKeyboardFocus();
        };
    }

    // The compact and classic layouts move the edit box back into the form.
    private bool IsMounted => _edit.Parent == _plate.Parent;

    public void Refresh()
    {
        if (!IsMounted)
            return;

        var name = string.IsNullOrWhiteSpace(_edit.Text)
            ? Loc.GetString("humanoid-profile-editor-name-label")
            : _edit.Text;
        _plate.ToolTip = name;
        _plate.Text = FitName(name);
    }

    // A centered label clips both ends. Keep the first name readable on a narrow plate.
    private string FitName(string name)
    {
        var label = _plate.Label;
        var remaining = label.PixelWidth;
        if (remaining == 0 || !label.TryGetStyleProperty<Font>(Label.StylePropertyFont, out var font))
            return name;

        var ellipsis = font.GetCharMetrics(new Rune('…'), label.UIScale)?.Advance ?? 0;
        var end = 0;
        foreach (var rune in name.EnumerateRunes())
        {
            remaining -= font.GetCharMetrics(rune, label.UIScale)?.Advance ?? 0;
            if (remaining < 0)
                return name[..end] + "…";
            if (remaining >= ellipsis)
                end += rune.Utf16SequenceLength;
        }

        return name;
    }
}
