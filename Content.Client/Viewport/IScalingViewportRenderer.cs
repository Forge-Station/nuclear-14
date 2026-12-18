using Robust.Client.Graphics;

namespace Content.Client.Viewport;

/// <summary>
/// Forge-Secrets: replaces the plain <see cref="IClydeViewport.Render"/> call of a <see cref="ScalingViewport"/>.
/// Set <see cref="ScalingViewport.RendererFactory"/> to supply one per viewport.
/// </summary>
public interface IScalingViewportRenderer
{
    void Render(IRenderHandle handle, IClydeViewport viewport);
}
