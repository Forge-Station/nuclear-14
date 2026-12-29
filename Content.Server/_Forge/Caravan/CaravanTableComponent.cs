using System.Threading;
using Content.Shared._Forge.Caravan;

namespace Content.Server._Forge.Caravan;

[RegisterComponent]
public sealed partial class CaravanTableComponent : Component
{
    [DataField] public int MaxSpectators = 2;
    [DataField] public TimeSpan ReturnTime = TimeSpan.FromSeconds(45);
    [DataField] public bool AllowBot = true;

    public uint Revision;
    public CaravanMatch? Match;
    public CancellationTokenSource? Pending;
}

// Attached to the mind, not the body or a particular kit.
[RegisterComponent]
public sealed partial class CaravanProfileComponent : Component
{
    public ulong Deck;
    public EntityUid? Table;
    public TimeSpan WindowStart;
    public int Requests;
}
