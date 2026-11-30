using Robust.Shared.GameStates;
using Robust.Shared.Utility;

namespace Content.Shared._Nuclear14.NPC;

/// <summary>
/// Adds a clientside gun overlay layer to an NPC sprite without occupying hands
/// or replacing the full humanoid <c>Sprite</c> layer list in prototypes.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class NpcGunSpriteComponent : Component
{
    /// <summary>
    /// RSI used for the held-gun overlay (typically the weapon's RSI).
    /// </summary>
    [DataField(required: true)]
    public ResPath Sprite;

    /// <summary>
    /// RSI state to show. Defaults to the right-hand inhand pose.
    /// </summary>
    [DataField]
    public string State = "inhand-right";
}
