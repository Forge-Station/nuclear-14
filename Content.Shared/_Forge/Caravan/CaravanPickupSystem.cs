using Content.Shared.Interaction;
using Content.Shared.Item;
using Content.Shared.Popups;
using Robust.Shared.Containers;

namespace Content.Shared._Forge.Caravan;

public sealed partial class CaravanPickupSystem : EntitySystem
{
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<CaravanInPlayComponent, InteractHandEvent>(OnPickup, before: [typeof(SharedItemSystem)]);
        SubscribeLocalEvent<CaravanInPlayComponent, ContainerGettingInsertedAttemptEvent>(OnInsertAttempt);
    }

    private void OnPickup(Entity<CaravanInPlayComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled)
            return;

        // A failed pickup normally falls back to activation, which would close a player's window.
        args.Handled = true;
        _popup.PopupPredicted(Loc.GetString("caravan-in-play"), ent.Owner, args.User);
    }

    private void OnInsertAttempt(Entity<CaravanInPlayComponent> ent, ref ContainerGettingInsertedAttemptEvent args)
    {
        args.Cancel();
    }
}
