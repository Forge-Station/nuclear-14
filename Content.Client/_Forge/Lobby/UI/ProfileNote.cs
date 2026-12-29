using System.Linq;
using Content.Shared.Roles;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Utility;

namespace Content.Client.Lobby.UI;

internal sealed class ProfileNote(
    RichTextLabel heading,
    RichTextLabel body,
    RichTextLabel footer,
    ScrollContainer scroll,
    SpriteView spriteView,
    ProgressBar traitPoints,
    ProgressBar loadoutPoints)
{
    public void ShowJob(JobPrototype job, string? reason, TimeSpan time, EntityUid? sprite)
    {
        var text = job.LocalizedDescription;
        if (!string.IsNullOrWhiteSpace(reason))
            text += $"\n{reason}";
        var status = Loc.GetString("forge-terminal-playtime",
            ("hours", (int) time.TotalHours), ("minutes", time.Minutes));
        Describe(job.LocalizedName, text, status, sprite);
    }

    public void PreviewCategory(Control list)
    {
        if (!list.VisibleInTree)
            return;

        switch (list.Children.FirstOrDefault(child => child.Visible))
        {
            case TraitPreferenceSelector trait:
                ShowTrait(trait);
                break;
            case LoadoutPreferenceSelector item:
                ShowLoadout(item);
                break;
        }
    }

    public void ShowTrait(TraitPreferenceSelector selector)
    {
        var id = selector.Trait.ID;
        var cost = selector.Trait.Points * (selector.Preference ? -1 : 1);
        Describe(Loc.GetString($"trait-name-{id}"), selector.Description, Budget(traitPoints, cost));
    }

    public void ShowLoadout(LoadoutPreferenceSelector selector)
    {
        var preference = selector.Preference;
        var cost = selector.Loadout.Cost * (preference.Selected ? 1 : -1);
        Describe(preference.CustomName ?? selector.ItemName,
            preference.CustomDescription ?? selector.ItemDescription,
            Budget(loadoutPoints, cost),
            selector.DummyEntityUid);
    }

    public void RefreshLoadout(IEnumerable<LoadoutPreferenceSelector> rows)
    {
        if (spriteView.Entity is { } preview &&
            rows.FirstOrDefault(row => row.DummyEntityUid == preview.Owner) is { } shown)
            ShowLoadout(shown);
    }

    private static string Budget(ProgressBar bar, int delta) =>
        Loc.GetString("forge-terminal-budget", ("current", (int) bar.Value), ("next", (int) bar.Value + delta));

    private void Describe(string name, string? description, string status, EntityUid? entity = null)
    {
        var title = Loc.GetString("forge-terminal-note-title", ("name", name));
        heading.SetMessage(title, Color.FromHex("#28180B"));
        body.SetMessage(FormattedMessage.RemoveMarkupPermissive(description ?? string.Empty),
            Color.FromHex("#261709"));
        scroll.VScroll = 0;
        footer.SetMessage(status, Color.FromHex("#45260F"));
        spriteView.Visible = entity.HasValue;
        spriteView.SetEntity(entity);
    }
}
