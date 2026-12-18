using Robust.Shared.Serialization;

namespace Content.Shared._Forge.Interaction;

[Serializable, NetSerializable]
public enum InteractionInput : byte
{
    Use,
    Activate,
    Verb,
    Storage,
}

// InputSequence is assigned after the first client prediction. Pointer commands share
// their tick and sub-tick with the server, but two targets can be clicked in one frame.
// Include the original target so a rejection only cancels the matching prediction.
[Serializable, NetSerializable]
public readonly record struct InteractionEffectId(InteractionInput Input, uint Sequence, ushort SubTick, NetEntity Target);

[Serializable, NetSerializable]
public sealed class InteractionEffectEvent(
    InteractionEffectId id,
    NetEntity user,
    bool pickup) : EntityEventArgs
{
    public readonly InteractionEffectId Id = id;
    public readonly NetEntity User = user;
    public NetEntity Target => Id.Target;
    public readonly bool Pickup = pickup;
}

[Serializable, NetSerializable]
public sealed class InteractionEffectRejectedEvent(InteractionEffectId id) : EntityEventArgs
{
    public readonly InteractionEffectId Id = id;
}

// The first prediction already resolved both entities and checked their visibility.
public readonly record struct PredictedInteractionEffect(
    InteractionEffectEvent Effect,
    EntityUid User,
    EntityUid Target);
