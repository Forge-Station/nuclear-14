using Robust.Shared.Prototypes; // #Forge-Change
using Robust.Shared.Serialization;

namespace Content.Shared._Misfits.FactionResearch;

[NetSerializable, Serializable]
public enum FactionResearchUiKey : byte
{
    Key,
}

// #Forge-Change-Start
[Serializable, NetSerializable]
public sealed class FactionResearchViewReadyState : BoundUserInterfaceState;

[Serializable, NetSerializable]
public sealed class FactionResearchRequestStateMessage(NetEntity bench) : EntityEventArgs
{
    public readonly NetEntity Bench = bench;
}

[Serializable, NetSerializable]
public sealed class FactionResearchOpenStorageMessage : BoundUserInterfaceMessage;
// #Forge-Change-End

[Serializable, NetSerializable]
public sealed class FactionResearchPrintMessage : BoundUserInterfaceMessage
{
    public string PrintId;

    public FactionResearchPrintMessage(string printId)
    {
        PrintId = printId;
    }
}

[Serializable, NetSerializable]
public sealed class FactionResearchConvertMessage : BoundUserInterfaceMessage
{
    public NetEntity Item;

    public FactionResearchConvertMessage(NetEntity item)
    {
        Item = item;
    }
}

[Serializable, NetSerializable]
public sealed class FactionResearchWithdrawDiskMessage : BoundUserInterfaceMessage
{
    public int Amount;

    public FactionResearchWithdrawDiskMessage(int amount)
    {
        Amount = amount;
    }
}

[Serializable, NetSerializable]
public sealed class FactionResearchPrintState
{
    public string Id = default!;
    public string Name = default!;
    // #Forge-Change-Start
    public string Group = default!;
    public EntProtoId? Blueprint;
    public bool Random;
    public int Tier;
    public int Cost;
    // #Forge-Change-End
    public bool Learned;
    public bool Locked;
}

[Serializable, NetSerializable]
public sealed class FactionResearchConvertState
{
    public NetEntity Item;
    public string Name = default!;
    public int Points;
}

// #Forge-Change-Start
[Serializable, NetSerializable]
public sealed class FactionResearchStateMessage : EntityEventArgs
{
    public NetEntity Bench;
    public string Faction = default!;
    public int Points;
    public TimeSpan NextPrint;
    public List<FactionResearchPrintState> Prints = new();
    public List<FactionResearchConvertState> Convertibles = new();
}
// #Forge-Change-End
