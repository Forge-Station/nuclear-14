using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.UserInterface.Controls;

public sealed partial class NeoTabContainer
{
    internal const string StylePropertyTabMaxHeight = "tab-max-height";
    internal const string StylePropertyPagePanel = "page-panel";
    private StyleBox? _pagePanel;
    private bool _scrollList;
    private bool _pickerDirty = true;
    private Action? _refreshNavigation;

    internal bool HasTab(Control tab) => _tabs.TryGetValue(tab, out var button) && button.Visible;

    internal string? VisibleTabTitle(Control? page) =>
        page != null && _tabs.TryGetValue(page, out var button) && button.Visible
            ? button.Text ?? string.Empty
            : null;

    // OptionButton opens its menu in the modal root, outside the editor's stylesheet.
    internal void SetPickerStyle(Stylesheet? sheet) => SetPickerStyle(TabPicker, sheet);

    internal static void SetPickerStyle(OptionButton picker, Stylesheet? sheet)
    {
        if (picker.OptionsScroll.Parent is Popup popup)
            popup.Stylesheet = sheet;
    }

    internal static void ClearPicker(OptionButton picker)
    {
        picker.Clear();
        // A detached popup can reuse the previous layout even though all its rows are new.
        foreach (var child in picker.OptionsScroll.Children)
            child.InvalidateMeasure();
        picker.OptionsScroll.InvalidateMeasure();
    }

    internal void RestoreTabGroups()
    {
        foreach (var (page, button) in _tabs)
        {
            button.Group = _tabGroup;
            if (page == CurrentControl)
                button.Pressed = true;
            if (page is NeoTabContainer nested)
                nested.RestoreTabGroups();
        }
    }

    // Keep the original tabs and their button group intact while the console supplies navigation.
    internal void SetExternalNavigation(Action? refresh)
    {
        _refreshNavigation = refresh;
        Separator.Visible = refresh == null;
        InvalidatePickers();
    }

    private void InvalidatePickers()
    {
        _pickerDirty = true;
        InvalidateMeasure();
        _refreshNavigation?.Invoke();
    }

    // Both the compact picker and the wide editor's overflow menu use the registered tab indices.
    internal void UpdatePicker(OptionButton picker, bool rebuild = false,
        HashSet<Control>? excluded = null, string? prompt = null)
    {
        if (_pickerDirty || rebuild)
        {
            ClearPicker(picker);
            if (prompt != null)
                picker.AddItem(Loc.GetString(prompt), -1);

            for (var i = 0; i < ContentContainer.ChildCount; i++)
            {
                var page = Contents[i];
                if (excluded?.Contains(page) == true || VisibleTabTitle(page) is not { } title)
                    continue;

                picker.AddItem(title, i);
            }
            _pickerDirty = false;
        }

        var id = CurrentControl != null && excluded?.Contains(CurrentControl) == true ? -1 : CurrentTab ?? -1;
        if (picker.SelectedId != id)
            picker.TrySelectId(id);
    }

    // Only the innermost page is a display. Category keys and counters stay on the housing.
    private void UpdatePagePanel(float height)
    {
        var panel = CurrentControl is not null and not NeoTabContainer &&
                    !CurrentControl.HasStyleClass("TerminalCategories") &&
                    TryGetStyleProperty<StyleBox>(StylePropertyPagePanel, out var style)
            ? style
            : null;
        // In the compact editor an outer scroll container measures the whole section at infinite height.
        var list = panel != null && float.IsFinite(height) && CurrentControl!.HasStyleClass("TerminalList");
        if (panel == _pagePanel && list == _scrollList)
            return;

        if (_scrollList && !list)
            ContentScrollContainer.VScroll = 0;
        _pagePanel = panel;
        _scrollList = list;
        // Keep the scrolling rows and the scrollbar inside the glass.
        ContentScrollContainer.Margin = panel != null ? new Thickness(10, 8) : TabScrollContainer.Margin;
        ContentScrollContainer.ReturnMeasure = !list;
        ContentScrollContainer.VScrollEnabled = list || VScrollEnabled;
        ContentScrollContainer.MinHeight = list ? 64 : 0;
        ContentScrollContainer.InvalidateMeasure();
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);
        if (_pagePanel == null)
            return;

        var origin = Container.PixelPosition + ContentScrollContainer.PixelPosition;
        var viewport = UIBox2.FromDimensions(origin, ContentScrollContainer.PixelSize);
        _pagePanel.Draw(handle, ContentScrollContainer.Margin.Scale(UIScale).Inflate(viewport), UIScale);
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        UpdatePagePanel(availableSize.Y);
        // Nested categories need room for larger type on wide screens.
        var maxHeight = StylePropertyDefault(StylePropertyTabMaxHeight, 32f);
        foreach (var tab in Tabs)
        {
            if (tab.MaxHeight != maxHeight)
                tab.MaxHeight = maxHeight;
        }

        // Use the actual localized tab widths, including the nested trait and loadout categories.
        TabContainer.Measure(new Vector2(float.PositiveInfinity, availableSize.Y));
        var compact = _refreshNavigation == null && TabLocation == Direction.North &&
                      TabContainer.DesiredSize.X > availableSize.X;
        TabScrollContainer.Visible = !compact && _refreshNavigation == null;
        TabPicker.Visible = compact;

        if (compact)
            UpdatePicker(TabPicker);

        return base.MeasureOverride(availableSize);
    }
}
