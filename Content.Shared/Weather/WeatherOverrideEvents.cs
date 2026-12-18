namespace Content.Shared.Weather;

/// <summary>
/// Forge-Secrets: raised on a map to ask whether another weather system draws and plays its weather.
/// When <see cref="Overridden"/> is set, the stock weather overlay and sounds stay off on that map.
/// </summary>
[ByRefEvent]
public record struct WeatherOverriddenEvent(bool Overridden = false);
