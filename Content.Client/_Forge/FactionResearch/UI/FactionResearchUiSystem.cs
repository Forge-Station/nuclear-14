using Content.Shared._Misfits.FactionResearch;

namespace Content.Client._Misfits.FactionResearch.UI;

public sealed class FactionResearchUiSystem : EntitySystem
{
    [Dependency] private readonly SharedUserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<FactionResearchStateMessage>(OnState);
    }

    internal void RequestState(EntityUid bench)
    {
        RaiseNetworkEvent(new FactionResearchRequestStateMessage(GetNetEntity(bench)));
    }

    private void OnState(FactionResearchStateMessage message)
    {
        if (TryGetEntity(message.Bench, out var bench)
            && bench is { } uid
            && _ui.TryGetOpenUi<FactionResearchBoundUserInterface>(uid, FactionResearchUiKey.Key, out var window))
            window.UpdateResearch(message);
    }
}
