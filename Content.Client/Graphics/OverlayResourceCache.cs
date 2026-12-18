using Robust.Client.Graphics;

namespace Content.Client.Graphics;

/// <summary>
/// A cache for <see cref="Overlay"/>s to store per-viewport render resources, such as render targets.
/// Ported from Mono for WolfWeather / ground overlays (N14 lacked this helper).
/// </summary>
public sealed class OverlayResourceCache<T> : IDisposable where T : class, IDisposable
{
    private readonly Dictionary<long, CacheEntry> _cache = new();

    public T GetForViewport(IClydeViewport viewport, Func<IClydeViewport, T> factory)
    {
        return GetForViewport(viewport, out _, factory);
    }

    public T GetForViewport(IClydeViewport viewport, out bool wasCached, Func<IClydeViewport, T> factory)
    {
        if (_cache.TryGetValue(viewport.Id, out var entry))
        {
            wasCached = true;
            return entry.Data;
        }

        wasCached = false;

        entry = new CacheEntry
        {
            Data = factory(viewport),
            Viewport = new WeakReference<IClydeViewport>(viewport),
        };
        _cache.Add(viewport.Id, entry);

        viewport.ClearCachedResources += ViewportOnClearCachedResources;

        return entry.Data;
    }

    private void ViewportOnClearCachedResources(ClearCachedViewportResourcesEvent ev)
    {
        if (!_cache.Remove(ev.ViewportId, out var entry))
            return;

        entry.Data.Dispose();

        if (ev.Viewport != null)
            ev.Viewport.ClearCachedResources -= ViewportOnClearCachedResources;
    }

    public void Dispose()
    {
        foreach (var entry in _cache)
        {
            if (entry.Value.Viewport.TryGetTarget(out var viewport))
                viewport.ClearCachedResources -= ViewportOnClearCachedResources;

            entry.Value.Data.Dispose();
        }

        _cache.Clear();
    }

    private struct CacheEntry
    {
        public T Data;
        public WeakReference<IClydeViewport> Viewport;
    }
}
