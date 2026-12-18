using System.Numerics;

namespace Content.Shared.Gravity;

public sealed partial class FloatingVisualsComponent
{
    /// <summary>
    /// Opt-in: stop the floating animation while the mob is dead, and resume on revival.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool DisableOnDead;

    /// <summary>
    /// Client-only resting offset, restored when the animation stops.
    /// </summary>
    public Vector2? RestingOffset;
}
