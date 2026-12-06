using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Shared._Misfits.FactionResearch.Components;

/// <summary>
/// Research affiliation of a preset character body, independent of the controlling mind's job.
/// An empty faction marks a preset character without a research department.
/// </summary>
[RegisterComponent]
public sealed partial class FactionResearchAffiliationComponent : Component
{
    [DataField]
    public ProtoId<DepartmentPrototype>? Faction;
}
