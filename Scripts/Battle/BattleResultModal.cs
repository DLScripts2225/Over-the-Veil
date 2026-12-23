using Godot;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Battle;

/// <summary>The end of a battle: who won and why, what each regiment lost, and what became of the city. The field stays in sight behind it.</summary>
public partial class BattleResultModal : ModalCard
{
    private const float SideWidth = 400f, Portrait = 56f;
    private const int PerRow = 5;

    protected override float BackdropDarkness => 0.3f;

    public void Show(BattleReport report, string buttonText, Action onDone)
    {
        Clear();
        Box.AddChild(Banner(report.Won ? "VICTORY" : "DEFEAT", $"{report.Place}. {report.Reason}", report.Won));
        Box.AddChild(UiParts.Row(20, Side(report.Ours, "You"), Side(report.Theirs, "The enemy")));
        if (report.Prize.Length > 0) Box.AddChild(UiKit.MakeLabel(report.Prize, 18, WarRoomTheme.BrassBright));
        var done = UiKit.MakeButton(buttonText, onDone, 300);
        done.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        UiKit.StyleButton(done, accent: true);
        Box.AddChild(done);
        Appear();
    }

    /// <summary>The broad band with the word everybody looks for, and the reason under it.</summary>
    public static PanelContainer Banner(string word, string reason, bool good)
    {
        var colour = good ? new Color(0.45f, 0.35f, 0.12f) : new Color(0.36f, 0.10f, 0.09f);
        var band = new PanelContainer();
        band.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = colour, BorderColor = colour.Lightened(0.35f), BorderWidthTop = 2, BorderWidthBottom = 2,
            ContentMarginLeft = 16f, ContentMarginRight = 16f, ContentMarginTop = 8f, ContentMarginBottom = 10f,
        });
        var title = UiKit.MakeLabel(word, 44, new Color(1f, 0.95f, 0.82f));
        title.AddThemeFontOverride("font", WarRoomTheme.Serif(bold: true));
        var why = UiKit.MakeLabel(reason, 18, new Color(1f, 0.95f, 0.85f));
        why.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        band.AddChild(UiParts.Column(2, title, why));
        return band;
    }

    private static VBoxContainer Side(SideReport side, string who)
    {
        var colour = Campaign.ArmyPlate.SideColour(side.Alliance);
        var band = new PanelContainer();
        band.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = colour.Darkened(0.15f), ContentMarginLeft = 10f, ContentMarginRight = 10f, ContentMarginTop = 4f, ContentMarginBottom = 4f });
        band.AddChild(UiParts.Row(8, UiParts.Wide(UiParts.Text(side.Name, 17, Colors.White, bold: true)), UiParts.Text($"{who}, {(side.Attacked ? "attacking" : "defending")}", 14, new Color(1f, 0.95f, 0.85f))));

        var grid = UiParts.Grid(PerRow, 6);
        foreach (var r in side.Regiments)
        {
            float left = r.Brought == 0 ? 0f : (float)r.Left / r.Brought;
            var picture = UiParts.Portrait(r.Unit, Portrait);
            picture.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
            if (r.Left == 0) picture.Modulate = new Color(0.45f, 0.42f, 0.42f);
            var name = Centred(r.Unit.Name, 12, UiKit.Parchment);
            var lost = Centred(r.Left == 0 ? "wiped out" : r.Lost == 0 ? "no losses" : $"lost {r.Lost} of {r.Brought}", 12, UiParts.ByShare(left));
            grid.AddChild(UiParts.Column(3, picture, new MeterBar(left, UiParts.ByShare(left), Portrait) { SizeFlagsHorizontal = SizeFlags.ShrinkCenter }, lost, name));
        }
        var column = UiParts.Column(8, band, UiParts.Text($"Lost {side.Lost} of {side.Brought} men. {side.Shells} shells left.", 15), grid);
        column.CustomMinimumSize = new Vector2(SideWidth, 0f);
        return column;
    }

    private static Label Centred(string text, int size, Color colour)
    {
        var label = UiKit.MakeLabel(text, size, colour);
        label.CustomMinimumSize = new Vector2((SideWidth - 24f) / PerRow, 0f);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return label;
    }
}
