using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Shared._Misfits.FactionResearch.Prototypes;

[Prototype]
public sealed partial class FactionResearchPrintPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField]
    public LocId? Name;

    [DataField]
    public LocId? Category;

    // #Forge-Change-Start
    /// <summary>
    /// Each faction and group starts at its lowest non-random tier. Higher tiers require
    /// the immediately preceding tier to be learned on the same workbench.
    /// If empty, the group is derived from the item or print ID for backwards compatibility.
    /// </summary>
    [DataField]
    public string Group = string.Empty;
    // #Forge-Change-End

    [DataField(required: true)]
    public ProtoId<DepartmentPrototype> Faction;

    [DataField]
    public int Tier = 1;

    [DataField]
    public int Cost = 500;

    [DataField]
    public EntProtoId? Item;

    [DataField]
    public ProtoId<RandomResearchSheetPrototype>? RandomSheet;
}
