using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared._Forge.Silicons.Chassis;

/// <summary>
/// A selectable, existing player preset. Its prototype owns the complete chassis configuration.
/// The preset owns default modules, capacity, physics, inventories and visual states.
/// </summary>
[Prototype("borgChassisProfile")]
public sealed partial class BorgChassisProfilePrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public LocId Description;

    [DataField(required: true)]
    public EntProtoId Preview;

    [DataField(required: true)]
    public EntProtoId Entity;

    /// <summary>
    /// Modules offered at roundstart. Installation still uses the chassis's actual whitelist.
    /// </summary>
    [DataField(required: true)]
    public List<EntProtoId> AvailableModules = new();
}
