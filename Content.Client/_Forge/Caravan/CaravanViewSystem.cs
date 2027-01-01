using Content.Shared._Forge.Caravan;

namespace Content.Client._Forge.Caravan;

public sealed partial class CaravanViewSystem : EntitySystem
{
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<CaravanView>(OnView);
    }

    private void OnView(CaravanView view)
    {
        if (TryGetEntity(view.Table, out var uid) &&
            _ui.TryGetOpenUi<CaravanBoundUserInterface>(uid.Value, CaravanUiKey.Key, out var ui))
            ui.SetView(view);
    }
}
