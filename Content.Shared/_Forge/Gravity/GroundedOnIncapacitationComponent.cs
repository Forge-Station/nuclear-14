using Robust.Shared.GameStates;
using Robust.Shared.Physics.Components;

namespace Content.Shared._Forge.Gravity;

/// <summary>
/// Suspends innate hovering while incapacitated. Environmental gravity still applies normally.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class GroundedOnIncapacitationComponent : Component
{
    // Server-side snapshot, restored when the mob recovers or this component is removed.
    [DataField]
    public BodyStatus? OriginalBodyStatus;
}
