using Content.Shared._Forge.Weapons.Ranged.Components;
using Content.Shared.IdentityManagement;
using Content.Shared.Verbs;

namespace Content.Server.Weapons.Ranged.Systems;

public sealed partial class GunSystem
{
    private void OnAmmoCounterDisplayVerbs(EntityUid uid, AmmoCounterDisplayComponent display,
        GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Hands == null)
            return;

        var hide = !display.Hidden;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString(hide ? display.HideVerb : display.ShowVerb),
            Priority = -1,
            Act = () =>
            {
                if (display.Hidden == hide)
                    return;

                display.Hidden = hide;
                Dirty(uid, display);

                var message = hide ? display.HidePopup : display.ShowPopup;
                PopupSystem.PopupEntity(Loc.GetString(message,
                    ("user", Identity.Entity(args.User, EntityManager))), args.User);
            },
        });
    }
}
