namespace Content.Server._Forge.RoundEnd;

/// <summary>
/// Follows the character's mind through ghosting and body transfers.
/// </summary>
[RegisterComponent, Access(typeof(RoundEndManifestSystem))]
public sealed partial class RoundEndManifestComponent : Component
{
    [DataField]
    public EntityUid LastBody;

    [DataField]
    public string? LastWords;
}
