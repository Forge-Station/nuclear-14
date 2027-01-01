using Robust.Shared.Serialization;

namespace Content.Shared._Forge.Caravan;

[Serializable, NetSerializable]
public enum CaravanUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public enum CaravanAction : byte
{
    Open,
    Save,
    Ready,
    Bot,
    Play,
    Discard,
    Disband,
    Leave,
}

[Serializable, NetSerializable]
public enum CaravanPhase : byte
{
    Lobby,
    Opening,
    Playing,
    Finished,
}

[Serializable, NetSerializable]
public sealed class CaravanRequest(
    CaravanAction action,
    uint revision = 0,
    byte hand = 0,
    byte lane = 0,
    byte target = 0,
    ulong deck = 0) : BoundUserInterfaceMessage
{
    public readonly CaravanAction Action = action;
    public readonly uint Revision = revision;
    public readonly byte Hand = hand;
    public readonly byte Lane = lane;
    public readonly byte Target = target;
    public readonly ulong Deck = deck;
}

// Ghosts can open a BUI, but cannot send its interaction messages.
[Serializable, NetSerializable]
public sealed class CaravanWatchEvent(NetEntity table) : EntityEventArgs
{
    public readonly NetEntity Table = table;
}

// A private reply must still reach the open window if the player is stunned.
[Serializable, NetSerializable]
public sealed class CaravanView(byte[][]? rows = null) : EntityEventArgs
{
    public NetEntity Table;
    public uint Revision;
    public CaravanPhase Phase;
    public int Seat = -1;
    public int Turn;
    public int Winner = -1;
    public int MoveNumber;
    public bool Paused;
    public bool ReserveNumbers;
    public bool BotAllowed;
    public bool SpectatorOnly;
    public string[] Names = [string.Empty, string.Empty];
    public int Bot = -1;
    public int[] HandCounts = new int[2];
    public int[] Remaining = new int[2];
    public byte[] DiscardCounts = new byte[2];
    public byte[] DiscardTops = [CaravanRules.None, CaravanRules.None];
    public ulong Deck;
    public byte[] Hand = [];
    public byte[][] Rows = rows ?? CaravanRules.EmptyBoard();
    public CaravanAction LastAction;
    public int LastSeat = -1;
    public byte LastCard = CaravanRules.None;
    public byte LastLane;
    public byte LastTarget;
    public byte LastIndex;
    public bool Resigned;
}
