namespace Content.Server._Mono.Temperature.Components;

/// <summary>N14 stub of Mono radius heater used by WF GroundCover fire/heat melt.</summary>
[RegisterComponent]
public sealed partial class EntityRadiusHeaterComponent : Component
{
    [DataField]
    public float Radius = 2.5f;

    [DataField]
    public float ThermalEnergy = 5600;

    [DataField]
    public float Limit = 340;

    [DataField]
    public bool RequireActivation;
}
