using System.Numerics;
using Robust.Client.UserInterface.CustomControls;

namespace Content.Client._Forge.Lobby.UI;

/// <summary>
/// Keeps a window and its close button on screen when the window size or UI scale changes.
/// </summary>
public abstract class ScreenBoundWindow : DefaultWindow
{
    private Vector2 _defaultMinSize;

    protected ScreenBoundWindow()
    {
        AllowOffScreen = DirectionFlag.None;
    }

    protected override void EnteredTree()
    {
        base.EnteredTree();
        _defaultMinSize = MinSize;
        FitToScreen();
        UserInterfaceManager.WindowRoot.OnResized += FitToScreen;
    }

    protected override void ExitedTree()
    {
        UserInterfaceManager.WindowRoot.OnResized -= FitToScreen;
        MinSize = _defaultMinSize;
        MaxSize = Vector2.PositiveInfinity;
        base.ExitedTree();
    }

    private void FitToScreen()
    {
        MaxSize = UserInterfaceManager.WindowRoot.Size;
        MinSize = Vector2.Min(_defaultMinSize, MaxSize);
    }
}
