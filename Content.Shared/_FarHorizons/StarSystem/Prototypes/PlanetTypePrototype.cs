using Robust.Shared.Prototypes;

namespace Content.Shared._FarHorizons.StarSystem.Prototypes;

/// <summary>Minimal FarHorizons stub for WF Planets weather/surface bindings.</summary>
[Prototype]
public sealed partial class PlanetTypePrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField]
    public string Name = string.Empty;
}
