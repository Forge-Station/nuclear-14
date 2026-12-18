using Robust.Client.Graphics;
using Robust.Shared.Maths;

namespace Content.Client.Graphics;

/// <summary>Colored axis-aligned world rect for batched overlay draws (Mono DrawingHandleWorld.WorldRect shim).</summary>
public readonly record struct WorldRect(Box2 Rect, Color Color);

public static class WorldRectDrawingExtensions
{
    public static void DrawRectsUnmodulated(this DrawingHandleWorld handle, ReadOnlySpan<WorldRect> rects)
    {
        foreach (var rect in rects)
            handle.DrawRect(rect.Rect, rect.Color);
    }

    public static void DrawRects(this DrawingHandleWorld handle, ReadOnlySpan<WorldRect> rects)
    {
        foreach (var rect in rects)
            handle.DrawRect(rect.Rect, rect.Color);
    }
}
