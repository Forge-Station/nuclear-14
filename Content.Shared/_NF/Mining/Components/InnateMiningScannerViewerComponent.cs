using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Shared._NF.Mining.Components;

[RegisterComponent, NetworkedComponent]
public sealed partial class InnateMiningScannerViewerComponent : Component
{
    [DataField]
    public float ViewRange;

    [DataField]
    public TimeSpan PingDelay = TimeSpan.FromSeconds(5);

    [DataField]
    public SoundSpecifier? PingSound;
}
