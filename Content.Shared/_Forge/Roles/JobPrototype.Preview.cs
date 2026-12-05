using Robust.Shared.Prototypes;

namespace Content.Shared.Roles;

public sealed partial class JobPrototype
{
    /// <summary>
    /// Visual-only replacement for JobEntity in lobby and character editor previews.
    /// Port of Space Wizards PR #33763 by PJB3005:
    /// https://github.com/space-wizards/space-station-14/pull/33763
    /// </summary>
    [DataField]
    public EntProtoId? JobPreviewEntity;
}
