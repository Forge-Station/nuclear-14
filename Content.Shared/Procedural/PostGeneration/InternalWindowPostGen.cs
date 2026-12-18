using Content.Shared.Maps;
using Robust.Shared.Prototypes;

namespace Content.Shared.Procedural.PostGeneration;

/// <summary>
/// If internal areas are found will try to generate windows.
/// </summary>
public sealed partial class InternalWindowPostGen : IPostDunGen
{
    [DataField("entities")]
    public List<string?> Entities = new()
    {
        "Grille",
        "Window",
    };

    [DataField("tile")]
    public string Tile = "FloorSteel";
}
