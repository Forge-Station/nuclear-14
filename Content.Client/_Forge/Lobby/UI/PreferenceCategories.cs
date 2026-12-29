using System.Linq;
using Content.Client.UserInterface.Controls;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;

namespace Content.Client.Lobby.UI;

internal sealed class PreferenceCategories(NeoTabContainer tabs, IPrototypeManager prototypes, Action<Control> preview)
{
    private const string Uncategorized = "Uncategorized";
    private Stylesheet? _listSheet;

    public void Ensure<T>(string prefix, Func<T, bool> root,
        Func<T, List<ProtoId<T>>> children) where T : class, IPrototype
    {
        if (!tabs.Contents.Any(page => page.Name == Uncategorized))
            tabs.AddTab(CreateList(Uncategorized), Loc.GetString($"{prefix}-{Uncategorized}"));

        // Only roots are sorted by title. Nested tabs follow the order in the prototype.
        AddPages(tabs, prototypes.EnumeratePrototypes<T>().Where(root).OrderBy(Title));

        string Title(T category) => Loc.GetString($"{prefix}-{category.ID}");

        void AddPages(NeoTabContainer parent, IEnumerable<T> categories)
        {
            foreach (var category in categories)
            {
                if (parent.Contents.Any(page => page.Name == category.ID))
                    continue;

                var subcategories = children(category)
                    .Where(id => !parent.Contents.Any(page => page.Name == id.Id))
                    .ToArray();
                if (subcategories.Length == 0)
                {
                    parent.AddTab(CreateList(category.ID), Title(category));
                    continue;
                }

                var nested = new NeoTabContainer { Name = category.ID };
                parent.AddTab(nested, Title(category));
                AddPages(nested, subcategories.Select(id => prototypes.Index(id)));
            }
        }
    }

    public void Add(string category, Control selector)
    {
        var page = FindCategory(category, tabs) ?? tabs.Contents.First(tab => tab.Name == Uncategorized);
        page.AddChild(selector);
    }

    private static Control? FindCategory(string id, NeoTabContainer parent)
    {
        if (parent.Contents.FirstOrDefault(page => page.Name == id) is { } page)
            return page;

        foreach (var child in parent.Contents)
        {
            if (child is NeoTabContainer nested && FindCategory(id, nested) is { } match)
                return match;
        }

        return null;
    }

    public void HideEmptyTabs() => HideEmptyTabs(tabs);

    private static bool HideEmptyTabs(NeoTabContainer tabs)
    {
        var anyVisible = false;
        foreach (var tab in tabs.Contents)
        {
            var visible = tab is NeoTabContainer nested
                ? HideEmptyTabs(nested)
                : tab.Children.Any(child => child.Visible);
            tabs.SetTabVisible(tab, visible);
            anyVisible |= visible;
        }

        return anyVisible;
    }

    public void ApplyStyle(Stylesheet? sheet)
    {
        _listSheet = sheet;
        ApplyListStyle(tabs);
    }

    private void ApplyListStyle(NeoTabContainer tabs)
    {
        tabs.SetPickerStyle(_listSheet);
        foreach (var page in tabs.Contents)
        {
            if (page is NeoTabContainer categories)
                ApplyListStyle(categories);
            else
                page.Stylesheet = _listSheet;
        }
    }

    private BoxContainer CreateList(string name)
    {
        var list = new BoxContainer
        {
            Name = name,
            StyleClasses = { "TerminalList" },
            Stylesheet = _listSheet,
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            HorizontalExpand = true,
            VerticalExpand = true,
        };
        list.OnVisibilityChanged += preview;
        return list;
    }
}
