using Content.Shared._FarHorizons.StarSystem.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._FarHorizons.StarSystem;

/// <summary>Minimal FarHorizons stub for star-system map entities.</summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class StarSystemMapComponent : Component
{
    [DataField, AutoNetworkedField]
    public ProtoId<StarSystemPrototype>? System;
}
