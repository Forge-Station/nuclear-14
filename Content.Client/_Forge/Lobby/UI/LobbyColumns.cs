using System.Numerics;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._Forge.Lobby.UI;

/// <summary>
/// Keep the round controls and chat at opposite edges of the artwork.
/// </summary>
public sealed class LobbyColumns : BoxContainer
{
    private const float ServerWidth = 490;
    private const float MinPlayerWidth = 390;
    private const float MaxPlayerWidth = 510;
    private const int Gap = 10;

    public bool TerminalTheme { get; set; }
    internal static bool StackTerminal(float width) => width < 904;

    public LobbyColumns()
    {
        SeparationOverride = Gap;
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        if (ChildCount != 2)
            return base.MeasureOverride(availableSize);

        var gap = TerminalTheme ? 16 : Gap;
        var rightWidth = TerminalTheme ? Math.Clamp(availableSize.X * 0.39f, 518, 820) : ServerWidth;
        var leftWidth = TerminalTheme ? Math.Clamp(availableSize.X * 0.35f, 530, 680) : MaxPlayerWidth;
        var playerWidth = availableSize.X - rightWidth - gap;
        var stacked = TerminalTheme ? StackTerminal(availableSize.X) : playerWidth < MinPlayerWidth;
        Orientation = stacked ? LayoutOrientation.Vertical : LayoutOrientation.Horizontal;
        SeparationOverride = gap;
        GetChild(0).SetWidth = stacked ? availableSize.X : MathF.Min(leftWidth, playerWidth);
        GetChild(1).SetWidth = stacked ? float.NaN : rightWidth;
        return base.MeasureOverride(availableSize);
    }
}
