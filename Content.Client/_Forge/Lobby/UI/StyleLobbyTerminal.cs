using System.Collections.Generic;
using Content.Client.Humanoid;
using Content.Client.Lobby.UI;
using Content.Client.Resources;
using Content.Client.UserInterface.Controls;
using Content.Client.Voting.UI;
using Content.Shared.Chat;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using static Robust.Client.UserInterface.StylesheetHelpers;

namespace Content.Client.Stylesheets;

public static partial class StyleLobbyTerminal
{
    public static readonly Color Ink = Color.FromHex("#97EE72");
    public static readonly Color Highlight = Color.FromHex("#C2FBA8");
    public static readonly Color Secondary = Color.FromHex("#91C487");
    public static readonly Color Drawback = Color.FromHex("#E9A17F");
    public static readonly Color Rule = Color.FromHex("#766A43");
    public static readonly Color Cream = Color.FromHex("#F5E6AF");
    private static readonly Color Gold = Color.FromHex("#F2CA70");
    private static readonly Color ChatOoc = Color.FromHex("#95CADA");
    private static readonly Color ChatAdmin = Color.FromHex("#FF8675");
    private static readonly Color ChatStaff = Color.FromHex("#ECA5C2");

    internal static Color ChatColor(ChatMessage message)
    {
        // The server sends the default admin OOC red as a player colour override.
        if (message.MessageColorOverride is { } color)
            return message.Channel == ChatChannel.OOC && color == Color.Red ? ChatAdmin : color;

        return message.Channel switch
        {
            ChatChannel.OOC => ChatOoc,
            ChatChannel.Server => Gold,
            ChatChannel.Admin or ChatChannel.AdminAlert => ChatAdmin,
            ChatChannel.AdminChat => ChatStaff,
            _ => message.Channel.TextColor(),
        };
    }

    public static Stylesheet Create(Stylesheet baseSheet, IResourceCache cache, int textSize)
    {
        var rules = new List<StyleRule>(baseSheet.Rules);
        void Add(StyleRule rule) => rules.Add(new StyleRule(new LocalThemeSelector(rule.Selector), rule.Properties));
        var fallback = cache.NotoStack(size: textSize);
        Font Face(string path, int size) => new StackedFont(cache.GetFont(path, size), fallback);
        Font Stencil(int size) => Face("/Fonts/_Forge/ForgePlate/ForgePlate-Bold.ttf", size);
        var displaySize = Math.Min(16, textSize + 1);
        var text = Face("/Fonts/_Forge/ForgeTerminal/ForgeTerminal-Regular.ttf", displaySize);
        var emphasis = Face("/Fonts/_Forge/ForgeTerminal/ForgeTerminal-Bold.ttf", displaySize);
        var digits = Face("/Fonts/_Forge/ForgeTerminal/ForgeSevenSegment-Regular.ttf", textSize * 2);
        var stamping = Stencil(textSize + 1);
        var section = Stencil(textSize + 3);
        var utility = Stencil(textSize);
        var shadow = Color.FromHex("#101508");
        var selection = Ink.WithAlpha(0.28f);
        var screen = Frame(Part(cache, "glass"), 14, 10, 8);
        var metal = Part(cache, "panel");
        var slot = Part(cache, "slot");
        var chassis = new Chassis(metal, Part(cache, "rim"), Frame(Part(cache, "housing"), 12));
        chassis.SetContentMarginOverride(StyleBox.Margin.All, 12);

        void Panel(string style, StyleBox box) =>
            Add(Element<PanelContainer>().Class(style).Prop(PanelContainer.StylePropertyPanel, box));

        void Caption(string style, Font font, Color color) => Add(Element<Label>().Class(style)
            .Prop(Label.StylePropertyFont, font)
            .Prop(Label.StylePropertyFontColor, color));

        void ButtonText(string style, Font font, Color color, Label.AlignMode align = Label.AlignMode.Center) =>
            Add(Child().Parent(Element<Button>().Class(style)).Child(Element<Label>())
                .Prop(Label.StylePropertyFont, font)
                .Prop(Label.StylePropertyAlignMode, align)
                .Prop(Label.StylePropertyFontColor, color));

        Panel("TerminalDrum", Frame(Part(cache, "drum"), 3));
        Caption("TerminalNumber", Face("/Fonts/_Forge/Oswald/Oswald-Bold.ttf", textSize + 4), Color.FromHex("#ECE5D6"));
        Caption("TerminalStop", stamping, Gold);
        Add(Element<PanelContainer>().Class("TerminalPlate")
            .Prop(PanelContainer.StylePropertyPanel, chassis)
            .Prop(Control.StylePropertyModulateSelf, Color.White));
        Panel("TerminalScreen", screen);
        Add(Element<PanelContainer>().Class("TerminalDivider")
            .Prop(Control.StylePropertyModulateSelf, Color.Transparent));
        Panel("TerminalItem", Flat("#0F190D", Rule, new Thickness(1)));
        Panel("TerminalHeadingLine", new Track(Rule));
        Panel("TerminalPaper", new Paper(Part(cache, "ink")));
        Panel("TerminalNoteRule", new StyleBoxFlat(Color.FromHex("#684728")));
        Panel("TerminalListRule", new StyleBoxFlat(Color.FromHex("#465630")));
        Panel("LoadoutDetails", screen);
        Panel("LoadoutDescription", new StyleBoxFlat(shadow));
        Panel(OptionButton.StyleClassOptionsBackground, new StyleBoxFlat(shadow));
        Panel(StyleNano.StyleClassChatSubPanel, Flat("#111A0E", Rule, new Thickness(1), 2, 2));
        Add(Child().Parent(Element<VotePopup>()).Child(Element<PanelContainer>())
            .Prop(Control.StylePropertyModulateSelf, Color.White)
            .Prop(PanelContainer.StylePropertyPanel, screen));

        Add(Element<OutputPanel>().Prop(Label.StylePropertyFont, text));
        Add(Element<RichTextLabel>().Prop(Label.StylePropertyFont, text)
            .Prop(Control.StylePropertyModulateSelf, Ink));
        Add(Element<RichTextLabel>().Class("TerminalVoiceSource")
            .Prop(Control.StylePropertyModulateSelf, Secondary));
        foreach (var style in new[] { "TerminalCredit", "TerminalRosterName", "TerminalRosterRole", "TerminalTrait",
                     "TerminalEquipment", "TerminalEffect" })
        {
            Add(Element<RichTextLabel>().Class(style)
                .Prop(Label.StylePropertyFont, style is "TerminalRosterName" or "TerminalTrait" ? emphasis : text)
                .Prop(Control.StylePropertyModulateSelf, Color.White));
        }

        void PaperText(string style, Font font) => Add(Element<RichTextLabel>().Class(style)
            .Prop(Label.StylePropertyFont, font)
            .Prop(Control.StylePropertyModulateSelf, Color.White));

        PaperText("TerminalNoteTitle", Face("/Fonts/_Forge/Oswald/Oswald-Bold.ttf", textSize + 6));
        PaperText("TerminalNote", Face("/Fonts/NotoSansDisplay/NotoSansDisplay-Bold.ttf", textSize + 1));
        PaperText("TerminalNoteStatus", Face("/Fonts/NotoSansDisplay/NotoSansDisplay-Bold.ttf", textSize));

        Add(Element<Label>().Prop(Label.StylePropertyFont, text).Prop(Label.StylePropertyFontColor, Ink));
        Add(Element<StripeBack>().Prop(StripeBack.StylePropertyBackground, new StyleBoxFlat(Color.Transparent)));
        Add(Child().Parent(Element<StripeBack>()).Child(Element<Label>())
            .Prop(Label.StylePropertyFont, text)
            .Prop(Label.StylePropertyFontColor, Secondary));
        Add(Element<TextureRect>().Class(OptionButton.StyleClassOptionTriangle)
            .Prop(Control.StylePropertyModulateSelf, Highlight));
        Caption("TerminalGain", emphasis, Ink);
        Caption("TerminalCost", emphasis, Secondary);
        Caption("TerminalDrawback", emphasis, Drawback);
        Caption("TerminalBudget", stamping, Gold);
        Caption("TerminalHeading", section, Gold);
        Caption("TerminalFieldHeading", emphasis, Highlight);
        Caption("TerminalDepartment", emphasis, Highlight);
        Caption("TerminalSegments", digits, Color.FromHex("#1C351B"));
        Caption("TerminalDigits", digits, Ink);
        Caption("TerminalPageTitle", section, Gold);
        Caption("TerminalTime", emphasis, Highlight);
        Caption("TerminalDetails", text, Ink);
        Caption("TerminalServer", section, Cream);
        Add(Element<Label>().Class("TerminalServer").Prop(Label.StylePropertyAlignMode, Label.AlignMode.Center));
        Add(Element<Label>().Class(ContainerButton.StyleClassButton)
            .Prop(Label.StylePropertyFont, text)
            .Prop(Label.StylePropertyAlignMode, Label.AlignMode.Center)
            .Prop(Label.StylePropertyFontColor, Highlight));
        ButtonText("TerminalTab", stamping, Gold);
        ButtonText("TerminalFormAction", stamping, Gold);
        ButtonText("TerminalIndex", section, Gold);
        ButtonText("TerminalTextAction", text, Ink);
        var switches = new[] { "TerminalAction", "TerminalUtility" };
        foreach (var style in switches)
            ButtonText(style, style == "TerminalUtility" ? utility : stamping, Gold, Label.AlignMode.Left);
        Add(Element<Label>().Class("TerminalChoice")
            .Prop(Label.StylePropertyFont, text)
            .Prop(Label.StylePropertyAlignMode, Label.AlignMode.Left));
        Add(Child().Parent(Element<OptionButton>()).Child(Element<BoxContainer>())
            .Prop(BoxContainer.StylePropertySeparation, 4));

        foreach (var state in new[] { ContainerButton.StylePseudoClassNormal, ContainerButton.StylePseudoClassHover,
                     ContainerButton.StylePseudoClassPressed, ContainerButton.StylePseudoClassDisabled })
        {
            void ButtonBox(string style, StyleBox box) => Add(Element<Button>().Class(style).Pseudo(state)
                .Prop(ContainerButton.StylePropertyStyleBox, box));

            void ButtonColor(string style, Color color) =>
                Add(Child().Parent(Element<Button>().Class(style).Pseudo(state)).Child(Element<Label>())
                    .Prop(Label.StylePropertyFontColor, color));

            var hover = state == ContainerButton.StylePseudoClassHover;
            var selected = state == ContainerButton.StylePseudoClassPressed;
            var disabled = state == ContainerButton.StylePseudoClassDisabled;
            var lit = hover || selected;
            var fill = Color.FromHex(selected ? "#293F1A" : hover ? "#253621" : "#101A0F");
            var edge = lit ? Ink : Color.FromHex("#465630");
            var field = Frame(slot, 6, 6, 3);
            field.Modulate = Color.FromHex(lit ? "#C3FFAF" : "#AFB8AC");
            Add(Element<ContainerButton>().Pseudo(state)
                .Prop(Control.StylePropertyModulateSelf, Color.White)
                .Prop(ContainerButton.StylePropertyStyleBox, field));
            var mark = new Thickness(selected ? 3 : 0, 0, 0, 1);
            Add(Element<CharacterPickerButton>().Pseudo(state).Prop(ContainerButton.StylePropertyStyleBox,
                Flat(lit ? fill : Color.Transparent, edge, mark, 4, 3)));
            ButtonBox("TerminalPreference", Flat(lit ? fill : Color.Transparent, edge, mark, 5, 3));
            Add(Element<ContainerButton>().Class("TerminalVoiceRow").Pseudo(state)
                .Prop(ContainerButton.StylePropertyStyleBox, Flat(lit ? fill : Color.Transparent, edge, mark, 6, 5)));
            Add(Element<ContainerButton>().Class("TerminalVoiceSelected").Pseudo(state)
                .Prop(ContainerButton.StylePropertyStyleBox, Flat("#293F1A", Ink, new Thickness(3, 0, 0, 1), 6, 5)));
            var bevel = Frame(Part(cache, selected ? "key-in" : "key"), 9);
            var key = new MetalKey(metal, bevel, hover);
            key.SetContentMarginOverride(StyleBox.Margin.Horizontal, 6);
            key.SetContentMarginOverride(StyleBox.Margin.Top, selected ? 7 : 6);
            key.SetContentMarginOverride(StyleBox.Margin.Bottom, selected ? 5 : 6);
            var keyColor = disabled ? Rule : lit ? Cream : Gold;
            foreach (var style in new[] { "TerminalTab", "TerminalIndex", "TerminalFormAction" })
            {
                Add(Element<ContainerButton>().Class(style).Pseudo(state)
                    .Prop(ContainerButton.StylePropertyStyleBox, key));
                ButtonColor(style, keyColor);
                var row = Child().Parent(Element<OptionButton>().Class(style).Pseudo(state))
                    .Child(Element<BoxContainer>());
                Add(Child().Parent(row).Child(Element<Label>())
                    .Prop(Label.StylePropertyFont, style == "TerminalIndex" ? section : stamping)
                    .Prop(Label.StylePropertyFontColor, keyColor));
                Add(Child().Parent(row).Child(Element<TextureRect>())
                    .Prop(Control.StylePropertyModulateSelf, keyColor));
            }

            var lamp = Part(cache, disabled ? "dead" : selected ? "down" : "switch");
            foreach (var style in switches)
            {
                var diameter = MathF.Round(textSize * (style == "TerminalUtility" ? 1.15f : 1.45f));
                var button = new MetalKey(metal, bevel, hover, lamp, diameter);
                button.SetContentMarginOverride(StyleBox.Margin.Left, diameter + 13);
                button.SetContentMarginOverride(StyleBox.Margin.Right, style == "TerminalUtility" ? 6 : 9);
                button.SetContentMarginOverride(StyleBox.Margin.Top, selected ? 5 : 4);
                button.SetContentMarginOverride(StyleBox.Margin.Bottom, selected ? 3 : 4);
                ButtonBox(style, button);
                ButtonColor(style, disabled ? Color.FromHex("#ACA18A") : lit ? Cream : Gold);
            }
        }

        Add(Element<NeoTabContainer>()
            .Prop(NeoTabContainer.StylePropertyTabMaxHeight, float.PositiveInfinity)
            .Prop(NeoTabContainer.StylePropertyPagePanel, screen));
        Add(Element<LineEdit>()
            .Prop(Label.StylePropertyFont, text)
            .Prop(LineEdit.StylePropertyStyleBox, Frame(slot, 6, 7, 5))
            .Prop(Label.StylePropertyFontColor, Ink)
            .Prop(LineEdit.StylePropertyCursorColor, Highlight)
            .Prop(LineEdit.StylePropertySelectionColor, selection));
        Add(Element<TextEdit>()
            .Prop(Label.StylePropertyFont, text)
            .Prop(Label.StylePropertyFontColor, Ink)
            .Prop(TextEdit.StylePropertyCursorColor, Ink)
            .Prop(TextEdit.StylePropertySelectionColor, selection));
        Add(Element<VScrollBar>()
            .Prop(ScrollBar.StylePropertyTrack, new StyleBoxFlat(shadow))
            .Prop(ScrollBar.StylePropertyGrabber, Frame(Part(cache, "slider"), 4, 5, 7)));
        Add(Element<ProgressBar>()
            .Prop(ProgressBar.StylePropertyBackground, new StyleBoxFlat(shadow))
            .Prop(ProgressBar.StylePropertyForeground, new StyleBoxFlat(Ink)));
        Add(Element<ItemList>()
            .Prop(Label.StylePropertyFont, text)
            .Prop(ItemList.StylePropertyBackground, new StyleBoxFlat(shadow))
            .Prop(ItemList.StylePropertyItemBackground, new StyleBoxFlat(Color.Transparent))
            .Prop(ItemList.StylePropertySelectedItemBackground, new StyleBoxFlat(Rule))
            .Prop(Label.StylePropertyFontColor, Ink));
        Add(Element<ProfileColorPicker>().Prop(ProfileColorPicker.StylePropertyPigments, true));
        Add(Element<Slider>().Class("TerminalFader")
            .Prop(Slider.StylePropertyBackground, new FaderPart(Part(cache, "fader-rail"), rail: true))
            .Prop(Slider.StylePropertyFill, new StyleBoxFlat(Color.Transparent))
            .Prop(Slider.StylePropertyForeground, new StyleBoxFlat(Color.Transparent))
            .Prop(Slider.StylePropertyGrabber, new FaderPart(Part(cache, "fader-grip"))));
        Add(Element<Slider>().Class("TerminalScale")
            .Prop(Slider.StylePropertyBackground, new Track(Rule))
            .Prop(Slider.StylePropertyFill, new Track(Ink))
            .Prop(Slider.StylePropertyForeground, new StyleBoxFlat(Color.Transparent))
            .Prop(Slider.StylePropertyGrabber, Flat(Gold, Rule, new Thickness(1, 4, 1, 4), 5, 10)));

        return new Stylesheet(rules);
    }

    private sealed class LocalThemeSelector(Selector selector) : Selector
    {
        public override bool Matches(Control control) => selector.Matches(control);
        public override StyleSpecificity CalculateSpecificity() =>
            selector.CalculateSpecificity() + new StyleSpecificity(1, 0, 0);
    }

    private static StyleBoxFlat Flat(string fill, Color border, Thickness edges, int x = 0, int y = 0)
        => Flat(Color.FromHex(fill), border, edges, x, y);

    private static StyleBoxFlat Flat(Color fill, Color border, Thickness edges, int x = 0, int y = 0)
    {
        var box = new StyleBoxFlat(fill) { BorderColor = border, BorderThickness = edges };
        box.SetContentMarginOverride(StyleBox.Margin.Horizontal, x);
        box.SetContentMarginOverride(StyleBox.Margin.Vertical, y);
        return box;
    }
}
