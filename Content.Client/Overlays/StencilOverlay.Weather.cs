using System.Numerics;
using Content.Shared.Light.Components;
using Content.Shared.Weather;
using Robust.Client.Graphics;
using Robust.Shared.GameObjects;
using Robust.Shared.Map; // #Forge-Change
using Robust.Shared.Map.Components;

namespace Content.Client.Overlays;

public sealed partial class StencilOverlay
{
    private List<Entity<MapGridComponent>> _grids = new();
    // #Forge-Change-Start: dedicated weather mask cache, independent of clouds and range overlays.
    private static readonly TimeSpan WeatherMaskInterval = TimeSpan.FromSeconds(0.25);
    private IRenderTexture? _weatherMask;
    private IClydeViewport? _weatherMaskViewport;
    private MapId _weatherMaskMap;
    private Matrix3x2 _weatherMaskMatrix;
    private TimeSpan _nextWeatherMaskUpdate;
    // #Forge-Change-End

    // #Forge-Change-Start: rebuild at 4 Hz for a static view, immediately when the view changes.
    private void UpdateWeatherMask(in OverlayDrawArgs args, Matrix3x2 invMatrix)
    {
        var resized = _weatherMask?.Texture.Size != args.Viewport.Size;
        if (resized)
        {
            _weatherMask?.Dispose();
            _weatherMask = _clyde.CreateRenderTarget(args.Viewport.Size,
                new RenderTargetFormatParameters(RenderTargetColorFormat.Rgba8Srgb), name: "weather-stencil");
        }

        // The mask is in screen space. Reuse it only for an unchanged view;
        // periodic rebuilds pick up roof, tile, blocker and grid changes.
        var now = _timing.RealTime;
        if (!resized && _weatherMaskViewport == args.Viewport && _weatherMaskMap == args.MapId
            && _weatherMaskMatrix == invMatrix && now < _nextWeatherMaskUpdate)
            return;

        _weatherMaskViewport = args.Viewport;
        _weatherMaskMap = args.MapId;
        _weatherMaskMatrix = invMatrix;
        _nextWeatherMaskUpdate = now + WeatherMaskInterval;

        var worldHandle = args.WorldHandle;
        var mapId = args.MapId;
        var worldAABB = args.WorldAABB;

        // Cut out the irrelevant bits via stencil
        // This is why we don't just use parallax; we might want specific tiles to get drawn over
        // particularly for planet maps or stations.
        worldHandle.RenderInRenderTarget(_weatherMask!, () =>
        {
            var xformQuery = _entManager.GetEntityQuery<TransformComponent>();
            _grids.Clear();

            // idk if this is safe to cache in a field and clear sloth help
            _entManager.System<SharedMapSystem>().FindGridsIntersecting(mapId, worldAABB, ref _grids);

            foreach (var grid in _grids)
            {
                var matrix = _transform.GetWorldMatrix(grid, xformQuery);
                var matty =  Matrix3x2.Multiply(matrix, invMatrix);
                worldHandle.SetTransform(matty);
                _entManager.TryGetComponent(grid.Owner, out RoofComponent? roofComp);

                foreach (var tile in _entManager.System<SharedMapSystem>().GetTilesIntersecting(grid.Owner, grid.Comp, worldAABB))
                {
                    // Ignored tiles for stencil
                    if (_weather.CanWeatherAffect(grid.Owner, grid, tile, roofComp))
                    {
                        continue;
                    }

                    var gridTile = new Box2(tile.GridIndices * grid.Comp.TileSize,
                        (tile.GridIndices + Vector2i.One) * grid.Comp.TileSize);

                    worldHandle.DrawRect(gridTile, Color.White);
                }
            }

        }, Color.Transparent);
    }
    // #Forge-Change-End

    // #Forge-Change: draw weather visibility effects using the dedicated cached mask.
    private void DrawWeather(in OverlayDrawArgs args, WeatherPrototype weatherProto, float alpha, Matrix3x2 invMatrix)
    {
        if (weatherProto.Sprite == null)
            return;

        var worldHandle = args.WorldHandle;
        var mapId = args.MapId;
        var worldAABB = args.WorldAABB;
        var position = args.Viewport.Eye?.Position.Position ?? Vector2.Zero;
        var viewport = args.Viewport;
        var renderScale = viewport.RenderScale.X;
        var viewportSize = viewport.Size;
        var hasEye = viewport.Eye != null;
        var eyePosition = viewport.Eye?.Position.Position ?? Vector2.Zero;
        var eyeZoom = viewport.Eye?.Zoom ?? Vector2.One;

        worldHandle.SetTransform(Matrix3x2.Identity);
        var curTime = _timing.RealTime;
        var sprite = _sprite.GetFrame(weatherProto.Sprite, curTime);
        _weatherDrawShader.SetParameter("MASK_TEXTURE", _weatherMask!.Texture);

        if (weatherProto.VisibilityClearRadius > 0f && hasEye)
        {
            var length = eyeZoom.X;
            var pixelCenter = Vector2.Transform(eyePosition, invMatrix);
            var pixelMaxRange = weatherProto.VisibilityClearRadius * renderScale / length * EyeManager.PixelsPerMeter;
            var pixelBufferRange = MathF.Max(1f, weatherProto.VisibilityClearBuffer * renderScale / length * EyeManager.PixelsPerMeter);
            var pixelMinRange = MathF.Max(0f, pixelMaxRange - pixelBufferRange);

            _weatherDrawShader.SetParameter("position", new Vector2(pixelCenter.X, viewportSize.Y - pixelCenter.Y));
            _weatherDrawShader.SetParameter("maxRange", pixelMaxRange);
            _weatherDrawShader.SetParameter("minRange", pixelMinRange);
            _weatherDrawShader.SetParameter("bufferRange", pixelBufferRange);
        }
        else
        {
            _weatherDrawShader.SetParameter("maxRange", 0f);
            _weatherDrawShader.SetParameter("minRange", 0f);
            _weatherDrawShader.SetParameter("bufferRange", 1f);
        }

        _weatherDrawShader.SetParameter("gradient", 0.80f);
        worldHandle.UseShader(_weatherDrawShader);
        _parallax.DrawParallax(worldHandle, worldAABB, sprite, curTime, position, Vector2.Zero, modulate: (weatherProto.Color ?? Color.White).WithAlpha(alpha));

        worldHandle.SetTransform(Matrix3x2.Identity);
        worldHandle.UseShader(null);
    }
    /// Forge-Change-End
}
