namespace Content.Client.Options.UI.Tabs;

/// <summary>
/// Forge-Secrets: weather detail option. The CVar lives with the secret weather system,
/// so the row only shows when that system registered it.
/// </summary>
public sealed partial class GraphicsTab
{
    private const string WeatherQualityCVar = "wf.wolf_weather.quality";

    private bool HasWeatherQuality => _cfg.IsCVarRegistered(WeatherQualityCVar);

    private void WfInitWeatherQuality()
    {
        WeatherQualityRow.Visible = HasWeatherQuality;
        if (!HasWeatherQuality)
            return;

        WeatherQualityLabel.Text = Loc.GetString("ui-options-wolf-weather-quality");
        DropDownWeatherQuality.AddItem(Loc.GetString("ui-options-wolf-weather-quality-off"));
        DropDownWeatherQuality.AddItem(Loc.GetString("ui-options-wolf-weather-quality-reduced"));
        DropDownWeatherQuality.AddItem(Loc.GetString("ui-options-wolf-weather-quality-full"));
        DropDownWeatherQuality.SelectId(_cfg.GetCVar<int>(WeatherQualityCVar));
        DropDownWeatherQuality.OnItemSelected += args =>
        {
            DropDownWeatherQuality.SelectId(args.Id);
            UpdateApplyButton();
        };
    }

    private void WfApplyWeatherQuality()
    {
        if (HasWeatherQuality)
            _cfg.SetCVar(WeatherQualityCVar, DropDownWeatherQuality.SelectedId);
    }

    private bool WfIsWeatherQualitySame()
    {
        return !HasWeatherQuality || DropDownWeatherQuality.SelectedId == _cfg.GetCVar<int>(WeatherQualityCVar);
    }
}
