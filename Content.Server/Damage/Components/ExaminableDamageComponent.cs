using Content.Shared.Damage.Prototypes;

namespace Content.Server.Damage.Components;

/// <summary>
///     This component shows entity damage severity when it is examined by player.
/// </summary>
[RegisterComponent]
public sealed partial class ExaminableDamageComponent : Component
{
    [DataField("messages", required: true)]
    public string? MessagesProtoId;

    public ExaminableDamagePrototype? MessagesProto;
}
