using System.Linq;
using Content.Shared.Preferences;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.Lobby.UI;

internal readonly record struct ProfileJobRow(string Id, RequirementsSelector Selector, BoxContainer Department);

internal sealed class TerminalJobList
{
    internal const int RankWidth = 138;
    private readonly BoxContainer _list;
    private readonly BoxContainer _columns;
    private readonly OptionButton _departments;
    private readonly OptionButton _filter;
    private readonly ScrollContainer _scroll;
    private readonly IReadOnlyList<ProfileJobRow> _rows;
    private string? _department;

    public TerminalJobList(OptionButton departments, OptionButton filter, BoxContainer columns,
        ScrollContainer scroll, BoxContainer list, IReadOnlyList<ProfileJobRow> rows)
    {
        _departments = departments;
        _filter = filter;
        _columns = columns;
        _list = list;
        _scroll = scroll;
        _rows = rows;

        foreach (var key in new[] { "all", "available", "selected" })
            filter.AddItem(Loc.GetString($"forge-terminal-{key}"));
        departments.OnItemSelected += FilterSelected;
        filter.OnItemSelected += FilterSelected;
        scroll.OnResized += AlignColumns;
        list.OnResized += AlignColumns;

        // The header sits outside the scroll area. Account for its scrollbar after filtering.
        void AlignColumns()
        {
            if (columns.Visible)
                columns.Margin = new Thickness(0, 0, MathF.Max(0, scroll.Width - list.Width), 0);
        }
    }

    private void FilterSelected(OptionButton.ItemSelectedEventArgs args)
    {
        args.Button.SelectId(args.Id);
        FilterJobs();
    }

    public void Add(BoxContainer category, RequirementsSelector selector, OptionButton rank, Action<string?> inspect)
    {
        selector.HorizontalExpand = true;
        selector.Margin = default;
        rank.Margin = default;
        rank.PrefixMargin = false;
        rank.MaxWidth = RankWidth;
        rank.HorizontalExpand = true;
        var line = new BoxContainer
        {
            SeparationOverride = _columns.SeparationOverride,
            Margin = new Thickness(0, 2),
        };
        line.AddChild(selector);
        var holder = new Control { SetWidth = RankWidth };
        holder.AddChild(rank);
        if (!rank.Visible)
            holder.AddChild(new Label { Text = "—", Align = Label.AlignMode.Center });
        line.AddChild(holder);
        selector.OnSelected += _ =>
        {
            if (_filter.SelectedId == 2)
                FilterJobs();
        };
        selector.OnInspect(inspect);
        rank.OnMouseEntered += _ => inspect(selector.LockReason);
        category.AddChild(line);
    }

    public void Refresh(string? jobId)
    {
        _departments.Clear();
        _departments.AddItem(Loc.GetString("forge-terminal-departments"), 0);
        var selected = 0;
        foreach (var jobs in _rows.GroupBy(row => row.Department))
        {
            var id = jobs.Key.Name!;
            var index = _departments.ItemCount;
            var title = Loc.GetString($"department-{id}");
            _departments.AddItem($"{title} ({jobs.Count()})", index);
            _departments.SetItemMetadata(index, id);
            if (id == _department || _department == null && selected == 0 && jobs.Any(row => row.Id == jobId))
                selected = index;
        }

        _departments.SelectId(selected);
        FilterJobs();
    }

    private void FilterJobs()
    {
        _department = _departments.SelectedId == 0 ? string.Empty : (string?) _departments.SelectedMetadata;
        var all = string.IsNullOrEmpty(_department);
        foreach (var category in _list.Children)
        {
            category.Visible = false;
            for (var i = 0; i < category.ChildCount && category.GetChild(i) is not BoxContainer; i++)
                category.GetChild(i).Visible = all;
        }

        foreach (var (_, selector, department) in _rows)
        {
            var visible = _filter.SelectedId switch
            {
                1 => !selector.Locked,
                2 => selector.Selected != (int) JobPriority.Never,
                _ => true,
            };
            selector.Parent!.Visible = visible;
            if (visible && (all || department.Name == _department))
                department.Visible = true;
        }
        _scroll.VScroll = 0;
    }
}
