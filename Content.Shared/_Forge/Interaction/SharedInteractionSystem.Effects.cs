using Content.Shared._Forge.Interaction;
using Robust.Shared.Input;
using Robust.Shared.Input.Binding;

namespace Content.Shared.Interaction;

public abstract partial class SharedInteractionSystem
{
    [Dependency] private InteractionEffectSystem _effects = default!;

    private bool HandleInteractionInput(in PointerInputCmdHandler.PointerInputCmdArgs args, bool activate)
    {
        var session = args.Session;
        var target = args.EntityUid;
        var command = args.OriginalMessage;
        var id = new InteractionEffectId(activate ? InteractionInput.Activate : InteractionInput.Use,
            command.Tick.Value, command.SubTick, command is FullInputCmdMessage msg ? msg.Uid : GetNetEntity(target));

        if (!ValidateClientInput(session, args.Coordinates, target, out var user))
        {
            if (session != null)
                _effects.Reject(session, id);

            return !activate;
        }

        if (Deleted(target))
        {
            if (!activate)
                UserInteraction(user.Value, args.Coordinates, null, checkAccess: ShouldCheckAccess(user.Value));

            // A former target may have disappeared between prediction and server execution.
            if (id.Target.IsValid())
                _effects.Reject(session!, id);

            return false;
        }

        var checkAccess = ShouldCheckAccess(user.Value);
        var wasHeld = _effects.IsHeld(user.Value, target);
        bool showEffect;
        if (activate)
            showEffect = InteractionActivate(user.Value, target, checkAccess: checkAccess);
        else
            UserInteraction(user.Value, args.Coordinates, target, altInteract: false, checkCanInteract: true,
                checkAccess, checkCanUse: true, out showEffect);

        _effects.Finish(session!, id, user.Value, target, showEffect && !wasHeld);
        return false;
    }
}
