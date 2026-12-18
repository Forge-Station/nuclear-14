using Robust.Shared.Prototypes;

namespace Content.Shared._FarHorizons.StarSystem.Prototypes;

/// <summary>Minimal FarHorizons stub for WF Planets approach bindings.</summary>
[Prototype]
public sealed partial class StarSystemPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;
}
