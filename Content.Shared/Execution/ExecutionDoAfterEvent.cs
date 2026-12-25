using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared.Execution;

[Serializable, NetSerializable]
// #Forge-Change-Start
public sealed partial class ExecutionDoAfterEvent : DoAfterEvent
{
    [DataField]
    public bool Shoot;

    public override DoAfterEvent Clone() => new ExecutionDoAfterEvent { Shoot = Shoot };
}
// #Forge-Change-End
