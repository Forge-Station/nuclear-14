using Content.Shared.Buckle.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Inventory.VirtualItem;
using Content.Shared.Placeable;
using Content.Shared.Stealth.Components;
using Content.Shared.Strip.Components;
using Content.Shared.Tag;
using Robust.Shared.Configuration;
using Robust.Shared.Containers;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Shared._Forge.Interaction;

// Goob #7348 / #7350. Only player commands produce effects. Contact events also fire
// for forensics and automated transfers and can occur twice for a single command.
public sealed partial class InteractionEffectSystem : EntitySystem
{
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private TagSystem _tags = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IConfigurationManager _cfg = default!;

    public bool Enabled => _cfg.GetCVar(InteractionCVars.Enabled) &&
                           (_net.IsServer || _cfg.GetCVar(InteractionCVars.ShowEffects));

    internal bool IsHeld(EntityUid user, EntityUid target) => _hands.IsHolding(user, target, out _);

    // Corvax Goob #1198. Card transfers also start pickup animations directly.
    public bool CanCopySprite(EntityUid target) => !_tags.HasTag(target, "IgnoreInteractionParticle");

    public bool CanDisplay(EntityUid user, EntityUid target)
    {
        if (user == target || !TryComp(user, out MetaDataComponent? actor) || actor.EntityPaused ||
            !TryComp(target, out MetaDataComponent? item) || item.EntityPaused ||
            actor.VisibilityMask != item.VisibilityMask || HasComp<VirtualItemComponent>(target))
            return false;

        return CanCopySprite(target) &&
               !(TryComp<StealthComponent>(user, out var stealth) && stealth.Enabled) &&
               !_containers.IsEntityOrParentInContainer(user);
    }

    internal void Finish(ICommonSession session, InteractionEffectId id, EntityUid user,
        EntityUid target, bool handled)
    {
        // Robust replays the input and its gameplay effects, but the client keeps the original animation.
        if (!_timing.IsFirstTimePredicted || !Enabled)
            return;

        if (!handled || !CanDisplay(user, target))
        {
            Reject(session, id);
            return;
        }

        var pickup = IsHeld(user, target);
        if (!pickup && !CanShowHand(id.Input, target))
        {
            Reject(session, id);
            return;
        }

        var effect = new InteractionEffectEvent(id, GetNetEntity(user), pickup);
        if (_net.IsServer)
            RaiseNetworkEvent(effect, Filter.Pvs(user).AddPlayer(session));
        else
            RaiseLocalEvent(new PredictedInteractionEffect(effect, user, target));
    }

    private bool CanShowHand(InteractionInput input, EntityUid target)
    {
        // Verbs and storage only report pickups. A hand would reveal interactions with stored items.
        return (input is InteractionInput.Use or InteractionInput.Activate) &&
               !_containers.IsEntityOrParentInContainer(target) &&
               !HasComp<StrippableComponent>(target) && !HasComp<StrapComponent>(target) &&
               !HasComp<PlaceableSurfaceComponent>(target);
    }

    internal void Reject(ICommonSession session, InteractionEffectId id)
    {
        if (_net.IsServer && Enabled)
            RaiseNetworkEvent(new InteractionEffectRejectedEvent(id), session);
    }
}
