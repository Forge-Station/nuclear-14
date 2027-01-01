using System.Numerics;
using Content.Shared._Forge.Caravan;

namespace Content.Client._Forge.Caravan;

public sealed partial class CaravanSurface
{
    private void Stroke(float x1, float y1, float x2, float y2, float weight, Color color)
    {
        var length = Vector2.Distance(new Vector2(x1, y1), new Vector2(x2, y2));
        Fill(Box((x1 + x2 - length) / 2, (y1 + y2 - weight) / 2, length, weight),
            color, MathF.Atan2(y2 - y1, x2 - x1));
    }

    // The outline and shadow both have an eight pixel margin around the 80 × 112 card.
    private static UIBox2 CardFrame(UIBox2 box)
    {
        var pad = box.Size / new Vector2(10, 14);
        return UIBox2.FromDimensions(box.TopLeft - pad, box.Size + 2 * pad);
    }

    private void Recess(UIBox2 box) => Picture(CardFrame(box), _outline, Color.FromHex("#120c0745"));

    private void Button(UIBox2 box, string text, Action? click, Color? color = null, Color? hover = null)
    {
        Print(box, text, color ?? Chalk, _handwriting, hover: hover ?? Paper);
        if (click != null)
            _hits.Add(new Hit(box, click));
    }

    private void Command(int y, string key, string title, Action run, bool active = false)
    {
        if (active)
            Fill(Box(816, y + 9, 3, 21), Amber);
        var color = active ? Amber : Chalk;
        if (!DrawCarving(y, title, color))
        {
            Print(Box(822, y, 132, 38), L(title), color, _label, -1, Paper);
            Print(Box(958, y, 22, 38), key, active ? Amber : Muted, _small, hover: Paper);
        }
        _hits.Add(new Hit(Box(816, y, 168, 37), run));
    }

    private void ToggleQuickPlay()
    {
        Fill(Box(960, 440, 16, 16), _fast ? Amber : Brass);
        Fill(Box(962, 442, 12, 12), Ink);
        if (_fast)
        {
            Stroke(962, 446, 967, 452, 2, Amber);
            Stroke(966, 452, 977, 439, 2, Amber);
        }
        var color = _fast ? Amber : Muted;
        if (!DrawCarving(429, "quick", color))
            Print(Box(824, 429, 133, 38), L("quick"), color, _small, -1, Paper);
        _hits.Add(new Hit(Box(816, 432, 168, 36), () =>
        {
            _fast = !_fast;
            if (_fast && _mode == CaravanAction.Play)
            {
                _lane = -1;
                _target = 0;
            }
        }));
    }
}
