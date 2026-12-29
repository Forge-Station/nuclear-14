using System.Numerics;
using Content.Client.Resources;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;

namespace Content.Client.Stylesheets;

public static partial class StyleLobbyTerminal
{
    private static Texture Part(IResourceCache cache, string name) =>
        cache.GetTexture($"/Textures/_Forge/Lobby/Terminal/{name}.png");

    private static StyleBoxTexture Frame(Texture texture, int corner, int x = 0, int y = 0)
    {
        var frame = new StyleBoxTexture { Texture = texture };
        frame.SetPatchMargin(StyleBox.Margin.All, corner);
        frame.SetContentMarginOverride(StyleBox.Margin.Horizontal, x);
        frame.SetContentMarginOverride(StyleBox.Margin.Vertical, y);
        return frame;
    }

    // Keep the artwork at the switch's height while the entire row accepts dragging.
    private sealed class FaderPart : StyleBoxTexture
    {
        public FaderPart(Texture texture, bool rail = false)
        {
            Texture = texture;
            if (rail)
            {
                Mode = StretchMode.Tile;
                SetPatchMargin(Margin.Horizontal, 6);
            }
            else
            {
                SetContentMarginOverride(Margin.Horizontal, texture.Width / 2f);
                SetContentMarginOverride(Margin.Vertical, texture.Height / 2f);
            }
        }

        protected override void DoDraw(DrawingHandleScreen handle, UIBox2 box, float uiScale)
        {
            var height = Texture!.Height * uiScale;
            var top = MathF.Round(box.Center.Y - height / 2);
            // Tile clipping uses TextureScale alone when converting pixels to texture coordinates.
            TextureScale = new Vector2(uiScale);
            try
            {
                base.DoDraw(handle, new UIBox2(box.Left, top, box.Right, top + height), 1f);
            }
            finally
            {
                TextureScale = Vector2.One;
            }
        }
    }

    private sealed class Chassis(Texture metal, Texture rim, StyleBoxTexture edge) : StyleBox
    {
        protected override void DoDraw(DrawingHandleScreen handle, UIBox2 box, float uiScale)
        {
            var px = MathF.Round(4 * uiScale);
            if (box.Width <= px * 2 || box.Height <= px * 2)
                return;

            var body = new UIBox2(box.Left + px, box.Top + px, box.Right - px, box.Bottom - px);
            handle.DrawTextureRect(metal, body, Color.FromHex("#D6CDB6"));
            var h = MathF.Min(6 * uiScale, body.Height / 2);
            handle.DrawTextureRect(rim, new UIBox2(body.Left, body.Top, body.Right, body.Top + h));
            handle.DrawTextureRect(rim, new UIBox2(body.Left, body.Bottom - h, body.Right, body.Bottom));
            edge.Draw(handle, box, uiScale);
        }
    }

    private sealed class MetalKey(Texture metal, StyleBoxTexture edge, bool hover,
        Texture? lamp = null, float lampDiameter = 0) : StyleBox
    {
        protected override void DoDraw(DrawingHandleScreen handle, UIBox2 box, float uiScale)
        {
            var inset = MathF.Round(3 * uiScale);
            if (box.Width <= 2 * inset || box.Height <= 2 * inset)
                return;

            // The translucent bevel keeps the grain at its original scale even on wide buttons.
            var cap = new UIBox2(box.Left + inset, box.Top + inset, box.Right - inset, box.Bottom - inset);
            var size = Vector2.Min(cap.Size / uiScale, metal.Size);
            var source = UIBox2.FromDimensions((metal.Size - size) / 2, size);
            handle.DrawTextureRectRegion(metal, cap, source);
            if (hover)
                handle.DrawRect(cap, Color.FromHex("#BB924560"));
            edge.Draw(handle, box, uiScale);

            if (lamp == null)
                return;

            var diameter = MathF.Min(MathF.Round(lampDiameter * uiScale), MathF.Min(cap.Width, cap.Height));
            var origin = new Vector2(MathF.Round(box.Left + 7 * uiScale), MathF.Round(cap.Center.Y - diameter / 2));
            handle.DrawTextureRect(lamp, UIBox2.FromDimensions(origin, new Vector2(diameter)));
        }
    }

    private sealed class Paper(Texture texture) : StyleBox
    {
        private readonly StyleBoxTexture _fiber = new() { Texture = texture, Mode = StyleBoxTexture.StretchMode.Tile };

        protected override void DoDraw(DrawingHandleScreen handle, UIBox2 box, float uiScale)
        {
            handle.DrawRect(box, Color.FromHex("#372919"));
            var inset = 3 * uiScale;
            var sheet = new UIBox2(box.Left + inset, box.Top + inset, box.Right - inset, box.Bottom - inset);
            _fiber.Draw(handle, sheet, uiScale);
            handle.DrawRect(sheet, Color.FromHex("#D5B77CBF"));
        }
    }

    private sealed class Track(Color color) : StyleBox
    {
        protected override void DoDraw(DrawingHandleScreen handle, UIBox2 box, float uiScale)
        {
            var y = MathF.Round(box.Center.Y);
            handle.DrawRect(new UIBox2(box.Left, y - uiScale, box.Right, y + uiScale), color);
        }
    }
}
