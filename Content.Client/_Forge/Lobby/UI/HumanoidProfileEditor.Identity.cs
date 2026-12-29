using Content.Client.Stylesheets;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Robust.Client.Graphics;

namespace Content.Client.Lobby.UI;

public sealed partial class HumanoidProfileEditor
{
    private readonly StyleBoxFlat _skinToneSample = new();
    private TerminalNamePlate? _namePlate;

    private SpeciesPrototype? CurrentSpecies =>
        Profile != null && _prototypeManager.TryIndex<SpeciesPrototype>(Profile.Species, out var species)
            ? species
            : null;

    private void InitializeIdentityControls()
    {
        _namePlate = new(NamePlate, NameEdit);
        HeightDial.BindDimension(HeightSlider, () => CurrentSpecies?.AverageHeight);
        WidthDial.BindDimension(WidthSlider, () => CurrentSpecies?.AverageWidth);
        SkinChip.PanelOverride = _skinToneSample;
        AgeDial.Bind(AgeEdit, StepAge, UpdateAgeEdit);
        SexSwitch.OnPressed += _ =>
        {
            var sex = SexButton.SelectedId == (int) Sex.Male ? Sex.Female : Sex.Male;
            SexButton.SelectId((int) sex);
            SetSex(sex);
            UpdateSexSwitch();
        };
    }

    private void SetIdentityTheme(bool enabled)
    {
        AgeDial.Visible = AgeEdit.SelectAllOnFocus = enabled;
        AgeEdit.HorizontalAlignment = enabled ? HAlignment.Stretch : HAlignment.Right;
        if (!enabled)
            AgeEdit.ToolTip = null;

        UpdateAgeDrums();
        UpdateDimensionLayout();
        UpdateSexSwitch();
    }

    private int LimitAge(int age) => CurrentSpecies is { } species
        ? Math.Clamp(age, species.MinAge, species.MaxAge)
        : age;

    private void StepAge(int step)
    {
        if (Profile == null)
            return;

        var age = LimitAge(Profile.Age + step);
        if (age != Profile.Age)
            SetAge(age);
        UpdateAgeEdit();
    }

    private void UpdateAgeDrums()
    {
        if (!_terminalTheme || Profile == null || CurrentSpecies is not { } species)
            return;

        var age = Profile.Age;
        var hint = Loc.GetString("forge-terminal-age-hint", ("min", species.MinAge), ("max", species.MaxAge));
        AgeDial.SetValue(age, species.MinAge, species.MaxAge, hint);
    }

    private void UpdateDimensionLayout()
    {
        IdentityDials.Visible = _terminalTheme && _consoleRoster == null;
        HeightControls.Visible = WidthControls.Visible = _terminalTheme;
        HeightCaption.Visible = WidthCaption.Visible = _terminalTheme;
        HeightLabel.Visible = WidthLabel.Visible = !_terminalTheme;
        HeightCaption.MinWidth = WidthCaption.MinWidth = SkinToneCaption.MinWidth = _consoleRoster != null ? 116 : 76;
        UpdateDimensionDials();
    }

    private void UpdateSkinToneRow()
    {
        SkinToneRow.Visible = _terminalTheme && Skin.Visible;
        SkinFields.Visible = !SkinToneRow.Visible;
        if (SkinToneRow.Visible && Profile != null)
            _skinToneSample.BackgroundColor = Profile.Appearance.SkinColor;
    }

    private void UpdateDimensionDials()
    {
        if (!_terminalTheme || CurrentSpecies is not { } species)
            return;

        HeightDial.SetDimension(HeightSlider, species.AverageHeight);
        WidthDial.SetDimension(WidthSlider, species.AverageWidth);
    }

    private void UpdateSexSwitch()
    {
        var binary = _terminalTheme && SexButton.ItemCount == 2 &&
                     ((Sex) SexButton.GetItemId(0), (Sex) SexButton.GetItemId(1)) is
                         (Sex.Male, Sex.Female) or (Sex.Female, Sex.Male);
        SexSwitch.Visible = binary;
        SexButton.Visible = !binary;
        if (!binary)
            return;

        var male = SexButton.SelectedId == (int) Sex.Male;
        LeverLeft.Visible = male;
        LeverRight.Visible = !male;
        var inactive = Color.FromHex("#B19765");
        MaleStop.FontColorOverride = male ? StyleLobbyTerminal.Cream : inactive;
        FemaleStop.FontColorOverride = male ? inactive : StyleLobbyTerminal.Cream;
        SexSwitch.ToolTip = Loc.GetString(male
            ? "humanoid-profile-editor-sex-male-text"
            : "humanoid-profile-editor-sex-female-text");
    }
}
