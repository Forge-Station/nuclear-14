using System.Numerics;
using Content.Client.Message;
using Content.Client.UserInterface.Controls;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.Lobby.UI;

public sealed partial class HumanoidProfileEditor
{
    private const float Gap = 6;
    private const float CompactPreviewWidth = 76;
    private const float CompactPreviewHeight = 60;

    private readonly TerminalMounts _detailMounts = new();
    private bool _terminalTheme;
    private Stylesheet? _listSheet;
    private int _unavailableTraits;
    private int _unavailableItems;

    internal void UpdateListSheet(Stylesheet? sheet)
    {
        _listSheet = sheet;
        foreach (var picker in new[] { MoreSections, DepartmentPicker, JobFilter, PreferenceUnavailableButton,
                     SpeciesButton, SexButton, PronounsButton, SpawnPriorityButton, BarkVoiceButton })
            NeoTabContainer.SetPickerStyle(picker, sheet);
        ApplyJobPickerStyle();
        CTabContainer.SetPickerStyle(sheet);
        if (_ttsTab != null)
            NeoTabContainer.SetPickerStyle(_ttsTab.VoiceCategory, sheet);
        _loadoutCategories.ApplyStyle(sheet);
        _traitCategories.ApplyStyle(sheet);
    }

    private void ApplyJobPickerStyle()
    {
        foreach (var (_, selector, _) in _jobRows)
        {
            if (selector.PriorityPicker is { } picker)
                NeoTabContainer.SetPickerStyle(picker, _listSheet);
        }
        foreach (var (_, rank) in _rankSelectors)
            NeoTabContainer.SetPickerStyle(rank, _listSheet);
    }

    internal void ApplyTheme(Stylesheet? sheet)
    {
        UpdateListSheet(sheet);
        var enabled = sheet != null;
        _terminalTheme = enabled;
        SetDetailColumns(enabled);
        if (enabled)
        {
            if (_sections == null)
                InitializeConsole();
            CTabContainer.SelectTab(Jobs);
        }
        BuildHeading.Visible = enabled;
        PersonalData.SeparationOverride = enabled ? 4 : null;
        IdentityData.SeparationOverride = PreviewOptions.SeparationOverride = enabled ? 4 : null;
        UpdateFieldWidths();
        SetIdentityTheme(enabled);
        Skin.MinHeight = enabled ? 32 : 0;
        Skin.Margin = enabled ? new Thickness(5, 0) : default;
        UpdateSkinToneRow();
        UpdatePreviewButtons();
        Preview.SeparationOverride = enabled ? 5 : null;
        ApplyLabels(enabled);
        var warning = Loc.GetString(enabled ? "forge-profile-naming" : "humanoid-profile-editor-naming-rules-warning");
        var color = enabled ? "white" : "red";
        WarningLabel.SetMarkup($"[color={color}]{warning}[/color]");
    }

    private void ApplyLabels(bool enabled)
    {
        Markings.ApplyLobbyTheme(enabled);
        HairStylePicker.ApplyLobbyTheme(enabled);
        FacialHairPicker.ApplyLobbyTheme(enabled);
        foreach (var selector in _traitPreferences)
            selector.ApplyLobbyTheme(enabled);
        foreach (var selector in _loadoutPreferences)
            selector.ApplyLobbyTheme(enabled);

        SetBudgetLayout(TraitPointsLabel, TraitPointsBar, TraitsShowUnusableButton, enabled);
        SetBudgetLayout(LoadoutPointsLabel, LoadoutPointsBar, LoadoutsShowUnusableButton, enabled);
        UpdatePreferenceFilters();

        NameRandomize.Text = ProfileText("name-random-button");
        RandomizeEverything.Text = ProfileText("randomize-everything-button");
        ResetButton.Text = ProfileText("reset-button");
        PronounsCaption.Text = ProfileText("pronouns-label");
        ClothesCaption.Text = ProfileText("clothing");
        LoadoutCaption.Text = ProfileText("loadouts");
        SpawnCaption.Text = ProfileText("spawn-priority-label");
        SpawnPriorityButton.SetItemText(0, ProfileText("preference-spawn-priority-none"));
        ImportButton.Text = ProfileText("import-button");
        ExportButton.Text = ProfileText("export-button");
        ExportImageButton.Text = ProfileText("export-image-button");
        OpenImagesButton.Text = ProfileText("open-image-button");
        TraitsShowUnusableButton.ToolTip = ProfileText("traits-show-unusable-button-tooltip");
        LoadoutsShowUnusableButton.ToolTip = ProfileText("loadouts-show-unusable-button-tooltip");
        TraitsRemoveUnusableButton.ToolTip = ProfileText("traits-remove-unusable-button-tooltip");
        LoadoutsRemoveUnusableButton.ToolTip = ProfileText("loadouts-remove-unusable-button-tooltip");
        SpeciesInfoButton.ToolTip = ProfileText("guidebook-button-tooltip");
        RandomizeEverything.ToolTip = enabled ? Loc.GetString("forge-profile-random-hint") : null;
        CTabContainer.SetTabTitle(MarkingsTab, ProfileText("markings-tab"));
        CTabContainer.SetTabTitle(TraitsTab, ProfileText("traits-tab"));
        CTabContainer.SetTabTitle(LoadoutsTab, ProfileText("loadouts-tab"));
        if (_flavorTextEdit != null)
            _flavorTextEdit.Placeholder = new Robust.Shared.Utility.Rope.Leaf(
                Loc.GetString(enabled ? "forge-profile-description" : "flavor-text-placeholder"));

        UpdateVoiceTheme();
    }

    private void UpdateVoiceTheme()
    {
        var available = _ttsTab != null && CTabContainer.HasTab(_ttsTab);
        VoiceButton.Disabled = !available;
        ConsoleTts.Visible = available;
        VoiceButton.ToolTip = available ? null : Loc.GetString("forge-terminal-tts-off");
        BarkCaption.Text = Loc.GetString(_terminalTheme
            ? "forge-terminal-barks"
            : "humanoid-profile-editor-voice-label");
        if (_ttsTab == null)
            return;

        CTabContainer.SetTabTitle(_ttsTab,
            Loc.GetString(_terminalTheme ? "forge-terminal-tts" : "humanoid-profile-editor-voice-tab"));
        ClipChoice(_ttsTab.VoiceCategory, true);
        NeoTabContainer.SetPickerStyle(_ttsTab.VoiceCategory, _listSheet);
        _ttsTab.ApplyLobbyTheme(_terminalTheme);
        UpdateVoiceShortcut();
    }

    private void SetBudgetLayout(Label label, ProgressBar bar, Button filter, bool enabled)
    {
        bar.Visible = filter.HorizontalExpand = !enabled;
        label.Align = enabled ? Label.AlignMode.Left : Label.AlignMode.Center;
        label.HorizontalExpand = enabled;
        if (enabled)
            _detailMounts.Move(label, filter.Parent!, 0);
    }

    private void UpdatePreferenceFilters()
    {
        TraitsShowUnusableButton.Text = _terminalTheme && TraitsShowUnusableButton.Pressed
            ? Loc.GetString("forge-profile-hide-unavailable")
            : ProfileText("traits-show-unusable-button");
        LoadoutsShowUnusableButton.Text = _terminalTheme && LoadoutsShowUnusableButton.Pressed
            ? Loc.GetString("forge-profile-hide-unavailable")
            : ProfileText("loadouts-show-unusable-button");
        TraitsRemoveUnusableButton.Visible = !_terminalTheme || _unavailableTraits > 0;
        LoadoutsRemoveUnusableButton.Visible = !_terminalTheme || _unavailableItems > 0;
    }

    private string ProfileText(string key, params (string, object)[] args) =>
        Loc.GetString(_terminalTheme ? $"forge-profile-{key}" : $"humanoid-profile-editor-{key}", args);

    // Classic measures one continuous list. Extra nested boxes round each group separately at fractional UI scales.
    private void SetDetailColumns(bool enabled)
    {
        _detailMounts.Restore();
        IdentityScreen.Visible = ColorScreen.Visible = DetailColumns.Visible = enabled;
        if (!enabled)
            return;

        var group = IdentityData;
        var index = DetailColumns.GetPositionInParent() + 1;
        while (PersonalData.GetChild(index) != BuildHeading)
        {
            var row = PersonalData.GetChild(index);
            if (row == ClothingRow)
                group = PreviewOptions;

            _detailMounts.Move(row, row == AgeRow || row == SexRow ? IdentityDials : group);
        }

        _detailMounts.MoveTo(IdentityFields, WarningLabel, DetailColumns);
        _detailMounts.Move(AgeEdit, AgeDial.InputSlot, 0);
        _detailMounts.Move(WeightLabel, BuildHeading);
        _detailMounts.Move(Skin, SkinToneRow, 1);
        _detailMounts.MoveTo(ColorFields, SkinFields, HairFields, EyeFields);
    }

    private void UpdatePreviewButtons()
    {
        ShowClothes.Text = _consoleRoster != null
            ? Loc.GetString("forge-terminal-clothes")
            : PreviewButtonText(ShowClothes.Pressed);
        ShowLoadouts.Text = _consoleRoster != null
            ? Loc.GetString("forge-profile-loadouts-tab")
            : PreviewButtonText(ShowLoadouts.Pressed);
    }

    private string PreviewButtonText(bool pressed) => Loc.GetString(_terminalTheme
        ? pressed ? "forge-lobby-enabled" : "forge-lobby-disabled"
        : "humanoid-profile-editor-clothing-show");

    private StyleBox DepartmentHeading() =>
        new StyleBoxFlat(_terminalTheme ? Color.FromHex("#354324") : Color.FromHex("#464966"));

    // At narrow widths the preview sits beside the name and the tab gets the whole row below it.
    private (bool Compact, float Preview, float Form) FormWidths(float width)
    {
        var compact = width < 820;
        var preview = compact
            ? CompactPreviewWidth + (_terminalTheme && width >= 420 ? 32 : 0)
            : _terminalTheme ? Math.Clamp(width - 920, 168, 285) : Math.Clamp(width - 940, 128, 250);
        return (compact, preview, MathF.Max(0, width - preview - Gap));
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        if (SkinToneRow.Visible)
        {
            WidthReset.Measure(availableSize);
            SkinFrame.SetWidth = WidthReset.DesiredSize.X;
        }

        var (compact, previewWidth, formWidth) = FormWidths(availableSize.X);
        var columns = _terminalTheme && _consoleRoster == null && (compact ? availableSize.X : formWidth) >= 800;
        DetailColumns.Orientation = columns ? LayoutOrientation.Horizontal : LayoutOrientation.Vertical;
        DetailColumns.SeparationOverride = columns ? 26 : _terminalTheme ? 4 : null;
        IdentityDataHeading.Visible = PreviewOptionsHeading.Visible = columns;
        if (_consoleRoster != null)
            return MeasureConsole(availableSize, _consoleRoster);

        var sideTurns = compact && previewWidth > CompactPreviewWidth;
        Preview.Orientation = sideTurns ? LayoutOrientation.Horizontal : LayoutOrientation.Vertical;
        PreviewFrame.SetWidth = sideTurns ? CompactPreviewWidth : float.NaN;
        PreviewTurns.Orientation = sideTurns ? LayoutOrientation.Vertical : LayoutOrientation.Horizontal;
        TurnDivider.Visible = !sideTurns;
        SpriteView.Scale = new Vector2(8);
        SpriteView.MaxHeight = compact ? CompactPreviewHeight : 260;
        Preview.Measure(new Vector2(previewWidth, availableSize.Y));
        ProfileHeader.Orientation = formWidth < 780 ? LayoutOrientation.Vertical : LayoutOrientation.Horizontal;
        ProfileHeader.Measure(new Vector2(formWidth, availableSize.Y));
        var top = MathF.Max(ProfileHeader.DesiredSize.Y, compact ? Preview.DesiredSize.Y : 0) + Gap;
        var bounds = new Vector2(compact ? availableSize.X : formWidth, MathF.Max(0, availableSize.Y - top));
        CTabContainer.Measure(bounds);

        var width = ProfileHeader.DesiredSize.X + Gap + previewWidth;
        var tabsWidth = CTabContainer.DesiredSize.X + (compact ? 0 : Gap + previewWidth);
        var height = MathF.Max(Preview.DesiredSize.Y, top + CTabContainer.DesiredSize.Y);
        return new Vector2(MathF.Max(width, tabsWidth), height);
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        if (_consoleRoster != null)
        {
            ArrangeConsole(finalSize, _consoleRoster);
            return finalSize;
        }

        var (compact, previewWidth, formWidth) = FormWidths(finalSize.X);
        var headerHeight = MathF.Max(ProfileHeader.DesiredSize.Y, compact ? Preview.DesiredSize.Y : 0);
        var top = MathF.Min(finalSize.Y, headerHeight + Gap);
        ProfileHeader.Arrange(new UIBox2(0, 0, formWidth, headerHeight));
        var previewLeft = MathF.Max(0, finalSize.X - previewWidth);
        Preview.Arrange(new UIBox2(previewLeft, 0, finalSize.X, compact ? headerHeight : finalSize.Y));
        var bounds = new UIBox2(0, top, compact ? finalSize.X : formWidth, finalSize.Y);
        CTabContainer.Arrange(bounds);
        return finalSize;
    }
}
