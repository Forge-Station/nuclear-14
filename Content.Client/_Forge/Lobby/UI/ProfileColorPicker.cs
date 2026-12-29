using System.Numerics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.Humanoid;

public sealed class ProfileColorPicker : Control
{
    internal const string StylePropertyPigments = "profile-pigments";
    public enum Palette { Dye, Hair, Eyes, Skin }

    public Palette Samples { get; init; }
    public event Action<Color>? OnColorChanged;

    private ColorSelectorSliders? _sliders;
    private PigmentPicker? _pigments;
    private Color _color = Color.White;

    public Color Color
    {
        get => _color;
        set
        {
            _color = value;
            if (_sliders != null)
                _sliders.Color = value;

            _pigments?.SetColor(value);
        }
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        // Loadout entries can number in the hundreds. Build only the picker that actually gets laid out.
        var usePigments = StylePropertyDefault(StylePropertyPigments, false);
        if (ChildCount == 0 || usePigments != (_pigments != null))
        {
            RemoveAllChildren();
            _sliders = null;
            _pigments = null;
            if (usePigments)
            {
                _pigments = new PigmentPicker(Samples);
                _pigments.SetColor(_color);
                _pigments.OnColorChanged += Pick;
                AddChild(_pigments);
            }
            else
            {
                _sliders = new ColorSelectorSliders { Color = _color };
                _sliders.OnColorChanged += Pick;
                AddChild(_sliders);
            }
        }

        return base.MeasureOverride(availableSize);
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        if (_pigments == null || Samples == Palette.Eyes)
            return base.ArrangeOverride(finalSize);

        // Keep single-column palettes compact so the swatches don't stretch across the page.
        var size = new Vector2(MathF.Min(560, finalSize.X), finalSize.Y);
        _pigments.Arrange(UIBox2.FromDimensions(Vector2.Zero, size));
        return finalSize;
    }

    private void Pick(Color color)
    {
        if (_color == color)
            return;

        _color = color;
        OnColorChanged?.Invoke(color);
    }
}
