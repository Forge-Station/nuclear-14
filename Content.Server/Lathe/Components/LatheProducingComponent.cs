namespace Content.Server.Lathe.Components;

// #Forge-Change-Start
/// <summary>
/// Tracks the timing of the lathe's current recipe, including power outages.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class LatheProducingComponent : Component
{
    /// <summary>
    /// Start time adjusted to exclude interruptions.
    /// </summary>
    [AutoPausedField, ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan StartTime;

    /// <summary>
    /// How long it takes to produce the recipe.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan ProductionLength;

    /// <summary>
    /// When power was cut during this recipe. A null value means production is running.
    /// </summary>
    [AutoPausedField, ViewVariables]
    public TimeSpan? PoweredOffAt;
}
// #Forge-Change-End

