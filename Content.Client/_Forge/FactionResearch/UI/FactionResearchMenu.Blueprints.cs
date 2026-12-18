using System.Globalization;
using System.Linq;
using System.Numerics;
using Content.Shared._Misfits.Crafting;
using Content.Shared._Misfits.FactionResearch;
using Content.Shared.Research.Prototypes;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._Misfits.FactionResearch.UI;

public sealed partial class FactionResearchMenu
{
    private const int NodeSize = 64;
    private const int NodeGap = 16;
    private const int LanePadding = 8;
    private static readonly Color GraphBackground = Color.FromHex("#171719");
    private static readonly Color LaneBackground = Color.FromHex("#232326");
    private static readonly Color HeaderBackground = Color.FromHex("#302D29");

    private readonly Dictionary<string, SelectionCard> _printCards = new();
    private BoxContainer? _printLanes;
    private Control? _printDetail;
    private Button? _printAction;
    private int? _displayedCooldownSeconds;
    private string? _selectedPrint;

    private static bool SamePrints(FactionResearchStateMessage previous, FactionResearchStateMessage current)
    {
        if (previous.Prints.Count != current.Prints.Count)
            return false;

        for (var i = 0; i < current.Prints.Count; i++)
        {
            var before = previous.Prints[i];
            var after = current.Prints[i];

            if (before.Id != after.Id
                || before.Name != after.Name
                || before.Group != after.Group
                || before.Tier != after.Tier
                || before.Cost != after.Cost
                || before.Blueprint != after.Blueprint
                || before.Random != after.Random
                || before.Learned != after.Learned
                || before.Locked != after.Locked)
                return false;
        }

        return true;
    }

    private Control BuildPrints(FactionResearchStateMessage state)
    {
        if (state.Prints.Count == 0)
        {
            var empty = Vertical(8);
            empty.HorizontalAlignment = HAlignment.Center;
            empty.VerticalAlignment = VAlignment.Center;
            empty.AddChild(Heading("faction-research-no-blueprints"));
            var actions = Horizontal(4);
            actions.HorizontalAlignment = HAlignment.Center;
            actions.AddChild(ActionButton("faction-research-tab-convert", () => SelectPage(Page.Convert)));
            actions.AddChild(ActionButton("faction-research-tab-disks", () => SelectPage(Page.Disks)));
            empty.AddChild(actions);
            return Inset(empty);
        }

        var lanes = Vertical(8);
        _printLanes = lanes;
        _printDetail = new Control();

        var graphScroll = Scroll(lanes);
        graphScroll.HScrollEnabled = true;
        var graph = Surface(graphScroll, GraphBackground, LanePadding);
        graph.MinWidth = 350;
        PopulatePrints(state, lanes);
        return Columns(graph, _printDetail);
    }

    private void PopulatePrints(FactionResearchStateMessage state, BoxContainer lanes)
    {
        lanes.Children.Clear();
        _printCards.Clear();

        var ordered = state.Prints.OrderBy(print => GroupOrder(print.Group))
            .ThenBy(print => print.Group, StringComparer.Ordinal)
            .ThenBy(print => print.Tier)
            .ToArray();
        var selected = Array.Find(ordered, print => print.Id == _selectedPrint) ?? ordered[0];
        var tiers = ordered.Select(print => print.Tier).Distinct().Order().ToArray();

        // Every lane shares the same tier columns, including gaps for missing tiers.
        var tierHeader = Horizontal(NodeGap);
        foreach (var tier in tiers)
        {
            tierHeader.AddChild(new Label
            {
                Text = Tier(tier),
                SetWidth = NodeSize,
                Align = Label.AlignMode.Center,
                FontColorOverride = Gold,
            });
        }
        lanes.AddChild(Surface(tierHeader, HeaderBackground, LanePadding));

        foreach (var group in ordered.GroupBy(print => print.Group))
        {
            var lane = Vertical(6);
            lane.AddChild(Title(GroupName(group.Key)));
            var columns = Horizontal(0);
            var byTier = group.GroupBy(print => print.Tier).ToDictionary(tier => tier.Key, tier => tier.ToArray());
            for (var i = 0; i < tiers.Length; i++)
            {
                var tier = tiers[i];
                var prints = byTier.GetValueOrDefault(tier, []);
                var column = Vertical(4);
                column.SetWidth = NodeSize;
                foreach (var print in prints)
                    column.AddChild(PrintCard(print, selected.Id == print.Id));
                columns.AddChild(column);

                if (i == tiers.Length - 1)
                    continue;

                var linked = tiers[i + 1] == tier + 1
                    && prints.Length != 0
                    && byTier.TryGetValue(tier + 1, out var next)
                    && next.Any(print => !print.Random);
                columns.AddChild(new ResearchLink(linked, prints.Any(print => print.Learned)));
            }

            lane.AddChild(columns);
            lanes.AddChild(Surface(lane, LaneBackground, LanePadding));
        }

        _selectedPrint = selected.Id;
        ShowPrintDetail(state, selected);
    }

    private void SelectPrint(string id)
    {
        if (id == _selectedPrint
            || _state is not { } state
            || state.Prints.Find(print => print.Id == id) is not { } print)
            return;

        if (_selectedPrint != null && _printCards.TryGetValue(_selectedPrint, out var previous))
            previous.SetSelected(false);

        _selectedPrint = id;
        _printCards[id].SetSelected(true);
        ShowPrintDetail(state, print);
    }

    private Control PrintCard(FactionResearchPrintState print, bool selected)
    {
        var recipe = Recipes(print).FirstOrDefault(recipe => recipe.Result != null || recipe.Icon != null);
        var preview = new Control { MouseFilter = MouseFilterMode.Ignore };
        var icon = recipe == null ? Icon(print.Blueprint, 56) : RecipeIcon(recipe, 56);
        preview.AddChild(icon);
        if (print.Locked)
        {
            icon.Modulate = Color.FromHex("#C0C0C0");
            var badge = TextureIcon(_lockIcon, 12);
            badge.HorizontalAlignment = HAlignment.Right;
            badge.VerticalAlignment = VAlignment.Bottom;
            preview.AddChild(badge);
        }

        var (edge, background) = print switch
        {
            { Learned: true } => (Green, Color.FromHex("#29382E")),
            { Locked: true } => (Color.FromHex("#59565A"), GraphBackground),
            _ => (Gold, RowBackground),
        };
        var card = Selectable(preview, selected, () => SelectPrint(print.Id), edge, background);
        card.SetSize = new Vector2(NodeSize);
        card.ToolTip = print.Name;
        _printCards.Add(print.Id, card);

        var cardColumn = Vertical(2);
        cardColumn.AddChild(card);
        var label = print.Learned ? Loc.GetString("faction-research-state-learned") : Points(print.Cost);
        cardColumn.AddChild(new Label
        {
            Text = label,
            Align = Label.AlignMode.Center,
            ClipText = true,
            FontColorOverride = print.Learned ? Green : print.Locked ? Muted : null,
        });
        return cardColumn;
    }

    private void ShowPrintDetail(FactionResearchStateMessage state, FactionResearchPrintState print)
    {
        if (_printDetail is not { } detail)
            return;

        detail.Children.Clear();
        _displayedCooldownSeconds = null;
        // The details pane combines the selected blueprint, its recipes, and the print action.
        var box = Vertical(6);
        var summary = Vertical(3);
        summary.HorizontalExpand = true;
        summary.AddChild(Paragraph(print.Name, Gold));
        var tierName = Loc.GetString(
            "faction-research-blueprint-tier",
            ("group", GroupName(print.Group)),
            ("tier", Tier(print.Tier)));
        summary.AddChild(Paragraph(tierName, Muted));
        box.AddChild(IconRow(Icon(print.Blueprint), summary));

        if (print.Locked && !print.Learned)
        {
            var prerequisite = Loc.GetString(
                "faction-research-prerequisite",
                ("group", GroupName(print.Group)),
                ("tier", Tier(print.Tier - 1)));
            box.AddChild(Paragraph(prerequisite, Muted));
        }

        var recipes = Recipes(print).ToArray();
        if (recipes.Length > 0)
        {
            box.AddChild(Title(Loc.GetString("faction-research-recipe-count", ("count", recipes.Length))));

            var list = Vertical(2);
            foreach (var recipe in recipes)
            {
                var row = IconRow(RecipeIcon(recipe), Paragraph(_lathe.GetRecipeName(recipe)));
                list.AddChild(Surface(row, RowBackground, 4));
            }

            box.AddChild(Scroll(list));
        }
        else
        {
            box.AddChild(new Control { VerticalExpand = true });
        }

        var action = ActionButton("faction-research-buy", () => OnPrint?.Invoke(print.Id));
        _printAction = action;
        SetPrintAction(state, print);
        box.AddChild(action);
        detail.AddChild(Inset(box));
    }

    private void SetPrintAction(FactionResearchStateMessage state, FactionResearchPrintState print)
    {
        if (_printAction is not { } action)
            return;

        if (print.Learned)
        {
            var seconds = (int) Math.Max(0, Math.Ceiling((state.NextPrint - _timing.CurTime).TotalSeconds));
            if (_displayedCooldownSeconds == seconds)
                return;

            _displayedCooldownSeconds = seconds;
            action.Disabled = seconds > 0;
            action.Text = action.Disabled
                ? Loc.GetString("faction-research-print-wait", ("time", $"{seconds / 60}:{seconds % 60:00}"))
                : Loc.GetString("faction-research-print-copy");
            return;
        }

        if (print.Locked)
        {
            action.Disabled = true;
            action.Text = Loc.GetString("faction-research-locked");
            return;
        }

        action.Disabled = state.Points < print.Cost;
        action.Text = action.Disabled
            ? Loc.GetString("faction-research-insufficient", ("points", Points(print.Cost - state.Points)))
            : Loc.GetString("faction-research-buy-price", ("cost", Points(print.Cost)));
    }

    private IEnumerable<LatheRecipePrototype> Recipes(FactionResearchPrintState print)
    {
        if (print.Blueprint is not { } id
            || !_prototypes.TryIndex(id, out var item)
            || !item.TryGetComponent<BlueprintComponent>(out var blueprint, _entities.ComponentFactory))
            yield break;

        foreach (var recipe in blueprint.Recipes)
        {
            if (_prototypes.TryIndex(recipe, out var prototype))
                yield return prototype;
        }
    }

    private TextureRect RecipeIcon(LatheRecipePrototype recipe, int size = 32)
    {
        return recipe.Icon is { } icon ? Icon(icon, size) : Icon(recipe.Result, size);
    }

    private static int GroupOrder(string group) => group switch
    {
        "Weapons" => 0,
        "Armor" => 1,
        _ => 2,
    };

    private static string GroupName(string group) =>
        Loc.TryGetString($"faction-research-group-{group.ToLowerInvariant()}", out var name) ? name : group;

    private static string Tier(int tier) => tier switch
    {
        1 => "I",
        2 => "II",
        3 => "III",
        4 => "IV",
        _ => tier.ToString(CultureInfo.CurrentCulture),
    };

    private sealed class ResearchLink : Control
    {
        private readonly bool _visible;
        private readonly bool _unlocked;

        public ResearchLink(bool visible, bool unlocked)
        {
            _visible = visible;
            _unlocked = unlocked;
            SetWidth = NodeGap;
            MouseFilter = MouseFilterMode.Ignore;
        }

        protected override void Draw(DrawingHandleScreen handle)
        {
            if (!_visible)
                return;

            var y = NodeSize * UIScale / 2;
            if (_unlocked)
            {
                handle.DrawLine(new Vector2(0, y), new Vector2(PixelWidth, y), Green);
                return;
            }

            for (var x = 0f; x < PixelWidth; x += 5 * UIScale)
                handle.DrawLine(new Vector2(x, y), new Vector2(Math.Min(x + 2 * UIScale, PixelWidth), y), Muted);
        }
    }
}
