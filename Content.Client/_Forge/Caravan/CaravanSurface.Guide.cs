using static Content.Shared._Forge.Caravan.CaravanRules;

namespace Content.Client._Forge.Caravan;

public sealed partial class CaravanSurface
{
    private static readonly string[] Chapters = ["goal", "deal", "turn", "order", "faces", "joker"];
    private int _helpPage;

    private void Help()
    {
        Picture(Box(0, 0, 248, 620), _panels["rail"].Frame0);
        Picture(Box(248, 0, 752, 620), _backgrounds["manual"].Frame0);
        Print(Box(25, 45, 198, 40), L("rules"), Graphite, _total);
        for (var i = 0; i < Chapters.Length; i++)
        {
            var page = i;
            var y = 154 + i * 54;
            var active = i == _helpPage;
            if (active)
                Picture(Box(34, y - 3, 36, 51), _cap, tilt: -0.12f);
            else
                Print(Box(32, y, 40, 45), (i + 1).ToString(), Graphite, _handwriting, hover: Oxide);

            Print(Box(83, y, 134, 45), L("guide-" + Chapters[i]), active ? Oxide : Graphite,
                _handwriting, -1, active ? Ink : Oxide);
            _hits.Add(new Hit(Box(28, y, 192, 45), () => _helpPage = page));
        }

        var chapter = Chapters[_helpPage];
        Print(Box(319, 30, 566, 50), L($"guide-{chapter}-title"), Graphite, _guideTitle, -1);
        switch (chapter)
        {
            case "turn":
                HelpRow(105, "play", 20);
                HelpRow(241, "discard", 3);
                HelpRow(377, "disband", 8);
                break;
            case "faces":
                HelpRow(105, "jack", 10);
                HelpRow(241, "queen", 24);
                HelpRow(377, "king", 38);
                break;
            default:
                Example(chapter);
                HelpText(322, 243, chapter + "-first");
                HelpText(322, 375, chapter + "-second");
                break;
        }

        GuideButton(124, "return", Cancel);
        if (_helpPage > 0)
            GuideButton(369, "guide-prev", () => _helpPage--);
        Print(Box(572, 558, 104, 42), $"{_helpPage + 1} / {Chapters.Length}", Chalk, _total);
        if (_helpPage + 1 < Chapters.Length)
            GuideButton(881, "guide-next", () => _helpPage++);
    }

    private void GuideButton(int center, string key, Action click)
        => CarvedButton(Box(center - 88, 556, 176, 46), key, click, style: _handwriting);

    private void HelpRow(int y, string key, byte card)
    {
        if (key == "disband")
        {
            Card(Box(320, y - 1, 76, 106), 31, tilt: -0.12f);
            Card(Box(338, y + 3, 76, 106), 9, tilt: 0.1f);
        }
        Card(Box(327, y + 4, 80, 112), card, tilt: -0.055f);
        HelpText(433, y, key);
    }

    private void HelpText(int x, int y, string key)
    {
        Print(Box(x, y, 944 - x, 34), L("guide-" + key), Oxide, _total, -1);
        y += 38;
        foreach (var line in L($"guide-{key}-text").Split('\n'))
        {
            Print(Box(x, y, 944 - x, 26), line, Ink, _guideText, -1);
            y += 26;
        }
    }

    private void Example(string chapter)
    {
        if (chapter == "deal")
        {
            for (var i = 0; i < OpeningHand; i++)
            {
                var offset = i - (OpeningHand - 1) / 2f;
                Card(Box(350 + 29 * i, 101 + offset * offset * 1.25f, 75, 105),
                    Back, tilt: offset * 0.066f);
            }
            Print(Box(639, 118, 295, 44), L("guide-eight"), Graphite, _total);
            Print(Box(639, 162, 295, 42), L("guide-five"), Oxide, _total);
            return;
        }
        if (chapter == "joker")
        {
            Card(Box(345, 105, 80, 112), 20, tilt: -0.07f);
            Card(Box(403, 105, 80, 112), Joker, tilt: 0.06f);
            Print(Box(490, 133, 94, 53), "→", Graphite, _symbol);
            for (var i = 0; i < 3; i++)
            {
                var x = 592 + i * 108;
                Card(Box(x, 105, 80, 112), (byte) (i == 0 ? 7 : i == 1 ? 33 : 46));
                Stroke(x + 2, 215, x + 78, 107, 3, Oxide);
            }
            return;
        }

        var goal = chapter == "goal";
        Card(Box(342, 105, 80, 112), goal ? (byte) 9 : (byte) 8, tilt: -0.06f);
        Card(Box(491, 105, 80, 112), goal ? (byte) 20 : (byte) 19, tilt: 0.03f);
        Card(Box(640, 105, 80, 112), goal ? (byte) 31 : (byte) 22, tilt: -0.03f);
        if (goal)
        {
            Print(Box(423, 133, 66, 53), "+", Graphite, _guideTitle);
            Print(Box(572, 133, 66, 53), "+", Graphite, _guideTitle);
        }
        else
        {
            Direction(456, 161, -1, Oxide);
            Direction(605, 161, 1, Oxide);
        }
        Print(Box(721, 133, 66, 53), "=", Graphite, _guideTitle);
        Print(Box(788, 133, 69, 53), goal ? "24" : "26", Oxide, _guideTitle);
        if (goal)
            Picture(Box(864, 127, 46, 65), _cap, tilt: 0.13f);
    }
}
