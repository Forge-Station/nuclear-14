using Content.Shared._Misfits.FactionResearch;
using Robust.Client.UserInterface;

namespace Content.Client._Misfits.FactionResearch.UI;

public sealed class FactionResearchBoundUserInterface : BoundUserInterface
{
    private FactionResearchMenu? _menu;

    public FactionResearchBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _menu = this.CreateWindow<FactionResearchMenu>();
        _menu.OnPrint += id => SendMessage(new FactionResearchPrintMessage(id));
        _menu.OnConvert += ent => SendMessage(new FactionResearchConvertMessage(ent));
        _menu.OnWithdrawDisk += amount => SendMessage(new FactionResearchWithdrawDiskMessage(amount));
        _menu.OnOpenStorage += () => SendMessage(new FactionResearchOpenStorageMessage()); // #Forge-Change
    }

    // #Forge-Change-Start
    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is FactionResearchViewReadyState)
            EntMan.System<FactionResearchUiSystem>().RequestState(Owner);
    }

    internal void UpdateResearch(FactionResearchStateMessage state)
    {
        _menu?.UpdateState(state);
    }
    // #Forge-Change-End
}
