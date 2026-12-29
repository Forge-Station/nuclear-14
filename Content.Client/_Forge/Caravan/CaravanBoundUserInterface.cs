using Content.Client.Popups;
using Content.Shared._Forge.Caravan;
using Content.Shared.Ghost;
using Robust.Client.UserInterface;

namespace Content.Client._Forge.Caravan;

public sealed class CaravanBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private CaravanWindow? _window;

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<CaravanWindow>();
        _window.Surface.Requested += Send;
        Send(new CaravanRequest(CaravanAction.Open));
    }

    private void Send(CaravanRequest request)
    {
        // Keep the first request ordered after predicted activation in the same tick.
        if (request.Action != CaravanAction.Open)
            SendMessage(request);
        else if (EntMan.HasComponent<GhostComponent>(PlayerManager.LocalEntity))
            EntMan.RaisePredictiveEvent(new CaravanWatchEvent(EntMan.GetNetEntity(Owner)));
        else
            SendPredictedMessage(request);
    }

    internal void SetView(CaravanView view) => _window?.Surface.SetView(view);

    protected override void Dispose(bool disposing)
    {
        if (disposing && _window != null)
        {
            // Picking up the kit can close the UI before the last card lands.
            if (_window.IsOpen && _window.Surface.ResultNotice is { } result)
                EntMan.System<PopupSystem>().PopupCursor(result);
            _window.Surface.Requested -= Send;
            _window = null;
        }
        base.Dispose(disposing);
    }
}
