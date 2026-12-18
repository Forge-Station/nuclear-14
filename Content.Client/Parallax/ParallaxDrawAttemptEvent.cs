using Robust.Shared.Graphics;

namespace Content.Client.Parallax;

/// <summary>
/// Forge-Secrets: raised on a map before its parallax is drawn for a viewport eye; cancel it to draw none.
/// </summary>
[ByRefEvent]
public record struct ParallaxDrawAttemptEvent(IEye? Eye, bool Cancelled = false);
