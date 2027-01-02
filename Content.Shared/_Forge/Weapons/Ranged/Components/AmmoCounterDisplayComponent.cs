using Robust.Shared.GameStates;

namespace Content.Shared._Forge.Weapons.Ranged.Components;

/// <summary>
/// Allows players to hide or show this item's ammo counter in the item HUD.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class AmmoCounterDisplayComponent : Component
{
    [DataField(required: true)]
    public LocId HideVerb;

    [DataField(required: true)]
    public LocId ShowVerb;

    [DataField(required: true)]
    public LocId HidePopup;

    [DataField(required: true)]
    public LocId ShowPopup;

    [DataField, AutoNetworkedField]
    public bool Hidden;
}
