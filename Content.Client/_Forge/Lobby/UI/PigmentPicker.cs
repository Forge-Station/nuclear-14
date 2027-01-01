using System.Numerics;
using Content.Client.Resources;
using Content.Client.Stylesheets;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface.Controls;
using static Content.Client.Humanoid.ProfileColorPicker;

namespace Content.Client.Humanoid;

internal sealed class PigmentPicker : BoxContainer
{
    private const int ColumnGap = 8;
    private const int MinColumnWidth = 300;
    private const int RowGap = 4;

    public event Action<Color>? OnColorChanged;

    private readonly bool _isEyePicker;
    private readonly LineEdit _hex = new() { Name = "PigmentHex", SelectAllOnFocus = true, HorizontalExpand = true };
    private readonly OptionButton _mode = new() { Name = "PigmentMode" };
    private readonly StyleBoxFlat _preview = new();
    private readonly BoxContainer _samples = new() { SeparationOverride = 0 };
    private readonly GridContainer _mix = new() { Columns = 3, HSeparationOverride = 6 };
    private readonly (Label Label, Slider Slider, LineEdit Value)[] _channels = new (Label, Slider, LineEdit)[3];
    private Color _color;
    private bool Hsv => _mode.SelectedId == 1;

    public PigmentPicker(Palette palette)
    {
        Orientation = LayoutOrientation.Vertical;
        SeparationOverride = RowGap;
        Margin = new Thickness(0, 4, 0, 4);
        _isEyePicker = palette == Palette.Eyes;
        BoxContainer colors = this;
        if (_isEyePicker)
        {
            colors = new BoxContainer
            {
                Orientation = LayoutOrientation.Vertical,
                SeparationOverride = RowGap,
                HorizontalExpand = true,
                VerticalAlignment = VAlignment.Center,
            };
            AddChild(colors);
            _mix.HorizontalExpand = true;
        }

        var texture = IoCManager.Resolve<IResourceCache>().GetTexture("/Textures/_Forge/Lobby/Terminal/pigments.png");
        foreach (var (name, hex) in SamplesFor(palette))
        {
            var shade = Color.FromHex(hex);
            var sample = new Sample(texture, shade)
            {
                ToolTip = Loc.GetString($"forge-pigment-{name}") + "  " + hex,
            };
            sample.OnPressed += _ => Pick(shade);
            _samples.AddChild(sample);
        }

        colors.AddChild(_samples);
        var row = new BoxContainer { SeparationOverride = 6 };
        row.AddChild(new PanelContainer
        {
            MinSize = new Vector2(42, 22),
            Margin = new Thickness(0, 3),
            PanelOverride = _preview,
        });
        _preview.BorderThickness = new Thickness(1);
        _preview.BorderColor = StyleLobbyTerminal.Rule;
        _hex.ToolTip = Loc.GetString("forge-pigment-code");
        _hex.OnTextEntered += CommitHex;
        _hex.OnFocusExit += CommitHex;
        row.AddChild(_hex);

        _mode.AddItem("RGB", 0);
        _mode.AddItem("HSV", 1);
        _mode.SelectId(0);
        _mode.OnItemSelected += args =>
        {
            _mode.SelectId(args.Id);
            SetColor(_color);
        };
        row.AddChild(_mode);
        colors.AddChild(row);
        AddChild(_mix);

        for (var i = 0; i < _channels.Length; i++)
            AddChannel(i);
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        if (_isEyePicker)
        {
            var wide = availableSize.X >= 2 * MinColumnWidth + ColumnGap;
            Orientation = wide ? LayoutOrientation.Horizontal : LayoutOrientation.Vertical;
            SeparationOverride = wide ? ColumnGap : RowGap;
        }

        return base.MeasureOverride(availableSize);
    }

    private void AddChannel(int index)
    {
        var label = new Label { MinWidth = 72 };
        var slider = new Slider
        {
            Rounded = true, HorizontalExpand = true, MinHeight = 24,
            StyleClasses = { "TerminalScale" },
        };
        var value = new LineEdit { SetWidth = 64, SelectAllOnFocus = true };
        _channels[index] = (label, slider, value);
        _mix.AddChild(label);
        _mix.AddChild(slider);
        _mix.AddChild(value);
        slider.OnValueChanged += _ =>
        {
            value.Text = ((int) slider.Value).ToString();
            var a = _channels[0].Slider.GetAsRatio();
            var b = _channels[1].Slider.GetAsRatio();
            var c = _channels[2].Slider.GetAsRatio();
            // Keep the hue control where the player left it, even when saturation or brightness is zero.
            _color = Hsv ? Color.FromHsv(new Vector4(a, b, c, _color.A)) : new Color(a, b, c, _color.A);
            UpdateSample();
            OnColorChanged?.Invoke(_color);
        };

        void Commit(LineEdit.LineEditEventArgs args)
        {
            if (int.TryParse(args.Text, out var number))
                slider.Value = number;
            value.Text = ((int) slider.Value).ToString();
        }

        value.OnTextEntered += Commit;
        value.OnFocusExit += Commit;
    }

    public void SetColor(Color color)
    {
        _color = color;
        UpdateSample();
        if (Hsv)
        {
            var hsv = Color.ToHsv(color);
            SetChannel(0, "hue", hsv.X * 360, 360);
            SetChannel(1, "saturation", hsv.Y * 100, 100);
            SetChannel(2, "value", hsv.Z * 100, 100);
        }
        else
        {
            // Use the same byte conversion as ToHexNoAlpha for fractional values from HSV.
            SetChannel(0, "red", color.RByte, 255);
            SetChannel(1, "green", color.GByte, 255);
            SetChannel(2, "blue", color.BByte, 255);
        }
    }

    private void SetChannel(int index, string channel, float units, int max)
    {
        var (label, slider, value) = _channels[index];
        label.Text = Loc.GetString($"forge-pigment-{channel}");
        // Setting a smaller maximum clamps the old channel and would fire a spurious change.
        slider.SetValueWithoutEvent(0);
        slider.MaxValue = max;
        slider.SetValueWithoutEvent(units);
        value.Text = ((int) slider.Value).ToString();
    }

    private void CommitHex(LineEdit.LineEditEventArgs args)
    {
        var text = args.Text.Trim();
        if (text == _color.ToHexNoAlpha())
            return;

        if (Color.TryFromHex(text.StartsWith('#') ? text : "#" + text, out var color))
            Pick(color);
        else
            _hex.Text = _color.ToHexNoAlpha();
    }

    private void Pick(Color color)
    {
        SetColor(color.WithAlpha(_color.A));
        OnColorChanged?.Invoke(_color);
    }

    private void UpdateSample()
    {
        _preview.BackgroundColor = _color;
        _hex.Text = _color.ToHexNoAlpha();
        foreach (Sample sample in _samples.Children)
            sample.Selected = sample.Shade.RByte == _color.RByte &&
                              sample.Shade.GByte == _color.GByte &&
                              sample.Shade.BByte == _color.BByte;
    }

    private static (string Name, string Hex)[] SamplesFor(Palette palette) => palette switch
    {
        Palette.Hair =>
        [
            ("coal", "#221D1C"), ("walnut", "#493126"), ("chestnut", "#76452E"), ("copper", "#B65D30"),
            ("honey", "#B38954"), ("flax", "#E4C789"), ("ash", "#96908A"), ("silver", "#E8E3D9"),
        ],
        Palette.Eyes =>
        [
            ("umber", "#39261B"), ("amber", "#946232"), ("hazel", "#83804A"), ("moss", "#526542"),
            ("sea", "#46716E"), ("bluegrey", "#527C99"), ("slate", "#495363"), ("mist", "#A7B5B4"),
        ],
        Palette.Skin =>
        [
            ("ebony", "#452E29"), ("brown", "#694531"), ("bronze", "#986342"), ("ochre", "#B57C51"),
            ("sand", "#CC986D"), ("peach", "#E2AF88"), ("rose", "#EDC3AA"), ("ivory", "#F0D8BE"),
        ],
        _ =>
        [
            ("coal", "#262525"), ("rust", "#943C2B"), ("ochre", "#BB8538"), ("olive", "#757442"),
            ("sea", "#416B61"), ("denim", "#435D76"), ("plum", "#70475D"), ("linen", "#D7C59F"),
        ],
    };

    private sealed class Sample : BaseButton
    {
        private static readonly UIBox2 Pigment = new(0, 0, 40, 28);
        private static readonly UIBox2 Detail = new(40, 0, 80, 28);
        private static readonly UIBox2 Selection = new(80, 0, 120, 28);
        private static readonly UIBox2 Hover = new(120, 0, 160, 28);
        private readonly Texture _texture;
        public readonly Color Shade;
        public bool Selected;

        public Sample(Texture texture, Color shade)
        {
            _texture = texture;
            Shade = shade;
            MinHeight = 36;
            HorizontalExpand = true;
            DefaultCursorShape = CursorShape.Pointer;
        }

        protected override void Draw(DrawingHandleScreen handle)
        {
            var area = UIBox2.FromDimensions(Vector2.Zero, PixelSize);
            handle.DrawTextureRectRegion(_texture, area, Pigment, Shade);
            handle.DrawTextureRectRegion(_texture, area, Detail);
            if (Selected)
                handle.DrawTextureRectRegion(_texture, area, Selection, StyleLobbyTerminal.Highlight);
            if (IsHovered)
                handle.DrawTextureRectRegion(_texture, area, Hover, StyleLobbyTerminal.Ink);
        }
    }
}
