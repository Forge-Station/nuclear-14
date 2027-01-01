using System.Numerics;
using Content.Shared.Roles;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.Lobby.UI;

public sealed partial class HumanoidProfileEditor
{
    private const float ConsoleLeftRatio = 0.46f;
    private readonly TerminalMounts _mounts = new();
    private BoxContainer? _consoleRoster;
    private Control? _scrollTo;
    private readonly StyleBoxFlat _hairSample = new();
    private readonly StyleBoxFlat _eyeSample = new();
    private TerminalSections? _sections;
    private TerminalJobList? _terminalJobs;
    private ProfileNote? _note;

    private void InitializeConsole()
    {
        InitializeIdentityControls();
        HairChip.PanelOverride = _hairSample;
        EyeChip.PanelOverride = _eyeSample;
        _terminalJobs = new(DepartmentPicker, JobFilter, JobColumns, JobsScroll, JobList, _jobRows);
        PriorityColumn.SetWidth = RequirementsSelector.PriorityWidth;
        RankColumn.SetWidth = TerminalJobList.RankWidth;

        // AddTab alone puts a page in More. Pin also gives it a key when there is room.
        _sections = new(CTabContainer, ConsoleNav, MoreSections, TraitsTab, ChangeSection);
        _sections.Pin(() => Appearance, AppearanceButton);
        _sections.Pin(() => Jobs, JobsButton);
        _sections.Pin(() => LoadoutsTab, GearButton);
        _sections.Pin(() => _ttsTab, VoiceButton);
        VoiceShortcut.OnPressed += _ => ChangeSection(_ttsTab);
        VoicePreview.OnPressed += _ => _ttsTab?.PreviewSelected();
        HairShortcut.OnPressed += _ => EditColors(HairStylePicker.Visible ? HairStylePicker : FacialHairPicker);
        EyesShortcut.OnPressed += _ => EditColors(EyeColorPicker);
    }

    private void UpdateVoiceShortcut()
    {
        var voice = _ttsTab?.SelectedName;
        VoiceShortcut.ToolTip = voice;
        var source = voice?.LastIndexOf(" (", StringComparison.Ordinal) ?? -1;
        VoiceShortcutName.Text = source > 0 ? voice![..source] : voice ?? Loc.GetString("forge-terminal-choose-voice");
        VoicePreview.Disabled = voice == null;
    }

    private void EditColors(Control target)
    {
        _scrollTo = target;
        ChangeSection(Appearance);
        InvalidateArrange();
    }

    private void UpdateFieldWidths()
    {
        var wide = _consoleRoster != null;
        var width = _terminalTheme && !wide ? 140 : 0;
        SpeciesButton.MinWidth = PronounsButton.MinWidth = SpawnPriorityButton.MinWidth = width;
        ShowClothes.MinWidth = ShowLoadouts.MinWidth = width;
        SexButton.MinWidth = wide ? 90 : width;
    }

    internal void SetConsole(bool enabled, BoxContainer roster, Button characters, BoxContainer actions)
    {
        if (enabled == (_consoleRoster != null))
            return;

        _mounts.Restore();
        _consoleRoster = enabled ? roster : null;
        _note = enabled
            ? new(NoteTitle, NoteDescription, NoteStatus, NoteScroll, NoteSprite, TraitPointsBar, LoadoutPointsBar)
            : null;
        LoadoutsTab.VScroll = 0;
        LoadoutsTab.VScrollEnabled = !enabled;
        ProfileHeader.Visible = Preview.Visible = VoiceSpacer.Visible = !enabled;
        AgeRow.Visible = SexRow.Visible = SpeciesRow.Visible = PronounsRow.Visible = !enabled;
        ClothingRow.Visible = GearRow.Visible = SpawnRow.Visible = !enabled;
        ConsoleLeft.Visible = ConsoleActions.Visible = enabled;
        ConsoleNav.Visible = enabled && !roster.Visible;
        Note.Visible = false;
        CTabContainer.SetExternalNavigation(enabled ? InvalidateMeasure : null);
        CTabContainer.Visible = !enabled || !roster.Visible;
        SpriteRotateLeft.MinWidth = SpriteRotateRight.MinWidth = enabled ? 30 : 0;
        var alignment = enabled ? HAlignment.Stretch : HAlignment.Right;
        ShowClothes.HorizontalAlignment = ShowLoadouts.HorizontalAlignment = SexButton.HorizontalAlignment = alignment;
        foreach (var choice in new[] { SpeciesButton, PronounsButton, SpawnPriorityButton, BarkVoiceButton })
        {
            choice.HorizontalExpand = enabled;
            choice.HorizontalAlignment = alignment;
            ClipChoice(choice, enabled);
        }
        UpdateFieldWidths();
        NameEdit.SelectAllOnFocus = enabled;
        UpdateDimensionLayout();
        characters.HorizontalExpand = enabled;
        BarkCaption.MinWidth = enabled ? 131 : 0;
        BarkVoicePlayButton.MinWidth = enabled ? 30 : 0;
        UpdatePreviewButtons();
        if (!enabled)
        {
            BarkVoiceButton.TrySelectId(BarkVoiceButton.SelectedId);
            SpriteView.MaxWidth = float.PositiveInfinity;
            ShowClothes.RemoveStyleClass("TerminalUtility");
            ShowLoadouts.RemoveStyleClass("TerminalUtility");
            TraitsTabs.RestoreTabGroups();
            ResetButton.RemoveStyleClass("TerminalAction");
            characters.RemoveStyleClass("TerminalAction");
            return;
        }

        _mounts.Move(roster, this);
        _mounts.Move(NameEdit, NameSlot, 0);
        _mounts.Move(AgeDial, ConsoleAge);
        _mounts.MoveTo(ConsoleSex, SexSwitch, SexButton);
        _namePlate?.Refresh();
        _mounts.MoveTo(ConsoleSpecies, SpeciesButton, SpeciesInfoButton);
        _mounts.Move(PronounsButton, ConsolePronouns);
        _mounts.Move(BarksContainer, ConsoleVoice);
        _mounts.Move(SpawnPriorityButton, ConsoleSpawn);
        _mounts.Move(SpriteView, PortraitDisplay, 0);
        _mounts.Move(SpriteRotateLeft, PortraitSettings, 0);
        _mounts.Move(SpriteRotateRight, PortraitSettings);
        _mounts.MoveTo(PortraitSwitches, ShowClothes, ShowLoadouts);
        ShowClothes.AddStyleClass("TerminalUtility");
        ShowLoadouts.AddStyleClass("TerminalUtility");
        _mounts.Move(characters, RosterSwitch);
        _mounts.Move(TraitsContent, ConsoleTraits);
        TraitsTabs.RestoreTabGroups();
        _mounts.MoveTo(ConsoleActions, NameRandomize, actions);
        _mounts.BindActions(ProfileActions,
            child => _mounts.Move(child, ConsoleActions, actions.GetPositionInParent(), expand: false));
        ResetButton.AddStyleClass("TerminalAction");
        characters.AddStyleClass("TerminalAction");
        var current = CTabContainer.CurrentControl;
        CTabContainer.SelectTab(current == null || current == TraitsTab ? Jobs : current);
        UpdateConsoleRole();
    }

    // Reserve the arrow and the adjacent action when an option has a long localized name.
    private static void ClipChoice(OptionButton choice, bool clip)
    {
        if (choice.GetChild(0) is not BoxContainer row || row.GetChild(0) is not Label label)
            return;

        label.ClipText = clip;
        if (clip)
            label.AddStyleClass("TerminalChoice");
        else
            label.RemoveStyleClass("TerminalChoice");
    }

    private void ChangeSection(Control? section)
    {
        if (section == null || !CTabContainer.HasTab(section))
            return;

        CTabContainer.SelectTab(section);
        if (section == Jobs && Profile != null)
            DescribeJob(_controller.GetPreferredJob(Profile));
    }

    private void DescribeJob(JobPrototype job, string? reason = null)
    {
        if (_note == null)
            return;

        var sprite = Profile != null && _controller.GetPreferredJob(Profile).ID == job.ID
            ? PreviewDummy
            : (EntityUid?) null;
        var time = _requirements.GetRawPlayTimeTrackers().GetValueOrDefault(job.PlayTimeTracker);
        _note.ShowJob(job, reason, time, sprite);
    }

    private void UpdateConsoleRole()
    {
        if (_consoleRoster == null || Profile == null)
            return;

        var job = _controller.GetPreferredJob(Profile);
        ConsoleRole.Text = ConsoleRole.ToolTip = _controller.JobSummary(job);
        if (CTabContainer.CurrentControl == Jobs)
            DescribeJob(job);
    }

    // Keep the source on a second line without changing the entries in the voice menu.
    private void WrapVoiceCaption()
    {
        if (!BarksContainer.Visible ||
            BarkVoiceButton.GetChild(0).GetChild(0) is not Label { Text: { } text } caption ||
            text.Contains('\n'))
            return;

        var source = text.LastIndexOf(" (", StringComparison.Ordinal);
        if (source > 0)
            caption.Text = text.Insert(source, "\n");
    }

    private Vector2 MeasureConsole(Vector2 size, BoxContainer roster)
    {
        var current = CTabContainer.CurrentControl;
        if (!roster.Visible && !ConsoleNav.Visible && current == Jobs)
            UpdateConsoleRole();

        VoiceShortcut.Disabled = HairShortcut.Disabled = EyesShortcut.Disabled = roster.Visible;
        ConsoleNav.Visible = CTabContainer.Visible = !roster.Visible;
        ConsoleTraits.Visible = CTabContainer.HasTab(TraitsTab);
        Note.Visible = !roster.Visible && (current == Jobs || current == LoadoutsTab);
        WrapVoiceCaption();
        ConsoleHair.Visible = HairStylePicker.Visible || FacialHairPicker.Visible;
        HairChip.Visible = HairStylePicker.Visible;
        if (Profile != null)
        {
            _hairSample.BackgroundColor = Profile.Appearance.HairColor;
            _eyeSample.BackgroundColor = Profile.Appearance.EyeColor;
        }

        NameSlot.SetWidth = Math.Clamp(size.X * 0.19f, 166, 350);
        ConsoleActions.Measure(size);
        size.Y -= ConsoleActions.DesiredSize.Y + Gap;
        var left = size.X * ConsoleLeftRatio;
        var right = new Vector2(size.X - left - Gap, size.Y);
        SpeechHeading.Visible = BarksContainer.Visible || ConsoleTts.Visible;
        var upper = ConsoleTraits.Visible ? MathF.Min(size.Y * 0.45f, 352) : size.Y * 0.85f;
        ConsoleUpper.SetHeight = upper;
        PortraitSettings.Measure(new Vector2(left * 0.43f, upper));
        ConsoleRole.Measure(size);
        var controlsHeight = PortraitSettings.DesiredSize.Y + ConsoleRole.DesiredSize.Y + 28;
        SpriteView.MaxHeight = MathF.Max(64, upper - controlsHeight);
        SpriteView.MaxWidth = MathF.Max(120, left * 0.42f - 20);
        SpriteView.Scale = new Vector2(Math.Clamp(upper / 43, 4, 12));
        ConsoleLeft.Measure(new Vector2(left, size.Y));
        _sections?.Update(right.X);
        ConsoleNav.Measure(right);

        // Keep the list under the pointer stationary as the description changes.
        Note.SetHeight = Math.Clamp(size.Y * 0.20f, 144, 224);
        Note.Measure(right);
        var height = size.Y - (Note.Visible ? Note.DesiredSize.Y + Gap : 0);
        roster.Measure(new Vector2(right.X, height));
        CTabContainer.Measure(new Vector2(right.X, MathF.Max(0, height - ConsoleNav.DesiredSize.Y - Gap)));
        return size + new Vector2(0, ConsoleActions.DesiredSize.Y + Gap);
    }

    private void ArrangeConsole(Vector2 size, BoxContainer roster)
    {
        var left = size.X * ConsoleLeftRatio;
        var right = left + Gap;
        var header = ConsoleActions.DesiredSize.Y;
        ConsoleActions.Arrange(new UIBox2(0, 0, size.X, header));
        var top = header + Gap;
        var footer = size.Y - Note.DesiredSize.Y;
        ConsoleLeft.Arrange(new UIBox2(0, top, left, size.Y));
        Note.Arrange(new UIBox2(right, footer, size.X, size.Y));
        if (roster.Visible)
        {
            roster.Arrange(new UIBox2(right, top, size.X, size.Y));
            return;
        }

        var navBottom = top + ConsoleNav.DesiredSize.Y;
        ConsoleNav.Arrange(new UIBox2(right, top, size.X, navBottom));
        CTabContainer.Arrange(new UIBox2(right, navBottom + Gap, size.X, Note.Visible ? footer - Gap : size.Y));
        if (_scrollTo != null)
        {
            var offset = _scrollTo.GlobalRect.Top - AppearanceScroll.GlobalRect.Top - 30;
            AppearanceScroll.VScroll = MathF.Max(0, AppearanceScroll.VScroll + offset);
            _scrollTo = null;
        }
    }
}
