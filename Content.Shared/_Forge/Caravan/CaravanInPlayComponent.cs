using Robust.Shared.GameStates;

namespace Content.Shared._Forge.Caravan;

/// <summary>
/// Keeps the kit on the table during a match, including pauses. The cards stay server-side.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CaravanInPlayComponent : Component
{
}
