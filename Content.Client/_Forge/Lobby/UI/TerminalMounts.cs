using System.Linq;
using Robust.Client.UserInterface;

namespace Content.Client.Lobby.UI;

// The console and the classic layout share the same live controls and event subscriptions.
internal sealed class TerminalMounts
{
    private readonly Stack<(Control Child, Control Parent, int Index, bool? Expand)> _positions = new();
    private readonly Stack<(Control Source, Action<Control> Mount)> _groups = new();

    public void Move(Control child, Control destination, int? index = null, bool? expand = null)
    {
        var originalExpand = expand.HasValue ? child.HorizontalExpand : (bool?) null;
        _positions.Push((child, child.Parent!, child.GetPositionInParent(), originalExpand));
        child.Orphan();
        destination.AddChild(child);
        if (expand.HasValue)
            child.HorizontalExpand = expand.Value;
        if (index is { } position)
            child.SetPositionInParent(position);
    }

    public void MoveTo(Control destination, params Control[] children)
    {
        foreach (var child in children)
            Move(child, destination);
    }

    public void BindActions(Control source, Action<Control> mount)
    {
        foreach (var child in source.Children.ToArray())
            mount(child);

        source.OnChildAdded += mount;
        _groups.Push((source, mount));
    }

    public void Restore()
    {
        while (_groups.TryPop(out var group))
            group.Source.OnChildAdded -= group.Mount;

        while (_positions.TryPop(out var entry))
        {
            if (entry.Child.Parent == null || entry.Parent.Disposed)
                continue;

            entry.Child.Orphan();
            entry.Parent.AddChild(entry.Child);
            entry.Child.SetPositionInParent(Math.Min(entry.Index, entry.Parent.ChildCount - 1));
            if (entry.Expand.HasValue)
                entry.Child.HorizontalExpand = entry.Expand.Value;
        }
    }
}
