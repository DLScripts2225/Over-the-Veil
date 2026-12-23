using Godot;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Campaign;

/// <summary>What the last turn brought, below the minimap. A click on a line takes the camera there; the cross puts the report away.</summary>
public partial class TurnReportPanel : PanelContainer
{
    private const float LineWidth = 312f, MostHeight = 330f;
    private const int LettersPerLine = 40;

    private readonly VBoxContainer _lines = UiParts.Column(3);
    private readonly Label _title = UiParts.Heading("");
    private readonly ScrollContainer _scroll = new() { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
    private TurnReport? _shown;
    private int _shownLines;

    public event Action<SectorPoint>? PlacePressed;

    public override void _Ready()
    {
        Visible = false;
        SetAnchorsPreset(LayoutPreset.TopRight);
        GrowHorizontal = GrowDirection.Begin;
        (OffsetLeft, OffsetRight, OffsetTop) = (-14f, -14f, 228f);
        UiKit.StylePanel(this, WarRoomTheme.FrameKind.Brass, 11, 9);
        var close = UiKit.MakeButton("×", Put, 30);
        close.CustomMinimumSize = new Vector2(30f, 26f);
        close.AddThemeFontSizeOverride("font_size", 16);
        close.FocusMode = FocusModeEnum.None;
        _scroll.AddChild(UiParts.Wide(_lines));
        AddChild(UiParts.Column(6, UiParts.Row(6, UiParts.Wide(_title), close), _scroll));
    }

    /// <summary>Puts the report away until the next turn.</summary>
    public void Put()
    {
        _shown?.Close();
        Visible = false;
    }

    public void Refresh(CampaignSim sim)
    {
        var report = sim.Report;
        // A battle the enemy brought is fought first; the report then tells how it ended.
        Visible = report is { IsClosed: false } && sim.PendingClash is null && !sim.IsCampaignOver;
        if (!Visible || report is null) return;
        var news = report.News.ToList();
        if (report == _shown && news.Count == _shownLines) return;
        (_shown, _shownLines) = (report, news.Count);

        _title.Text = $"News of {WarCalendar.FromTurn(report.Turn).Label}";
        foreach (Node line in _lines.GetChildren())
        {
            _lines.RemoveChild(line);
            line.QueueFree();
        }
        float height = 0f;
        if (news.Count == 0) news.Add(new TurnNews(TurnNewsKind.EnemyMarch, "All is quiet at the front.", default));
        foreach (var item in news)
        {
            float tall = item.Text.Length > LettersPerLine * 2 ? 60f : item.Text.Length > LettersPerLine ? 44f : 28f;
            height += tall + 3f;
            _lines.AddChild(Line(item, tall));
        }
        _scroll.CustomMinimumSize = new Vector2(LineWidth + 12f, MathF.Min(height, MostHeight));
        ResetSize();
    }

    private Button Line(TurnNews item, float height)
    {
        var text = UiParts.Wide(UiParts.Text(item.Text, 13, item.IsBad ? UiParts.Bad.Lightened(0.25f) : UiKit.Parchment));
        text.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        text.SizeFlagsVertical = SizeFlags.Fill;
        var line = UiParts.Card(UiParts.Row(7, UiParts.Icon(IconOf(item.Kind), 18f), text), LineWidth, height, true, () =>
        {
            if (item.Where != default) PlacePressed?.Invoke(item.Where);
        });
        foreach (string state in new[] { "normal", "pressed", "disabled" })
            line.AddThemeStyleboxOverride(state, new StyleBoxFlat { BgColor = new Color(0.12f, 0.14f, 0.18f, item.IsBad ? 0.95f : 0.55f) });
        line.AddThemeStyleboxOverride("hover", new StyleBoxFlat { BgColor = new Color(0.24f, 0.24f, 0.24f) });
        return line;
    }

    private static UiIconId IconOf(TurnNewsKind kind) => kind switch
    {
        TurnNewsKind.Battle => UiIconId.Charge,
        TurnNewsKind.Hunger => UiIconId.Food,
        TurnNewsKind.Unrest => UiIconId.Help,
        TurnNewsKind.Losses => UiIconId.Manpower,
        TurnNewsKind.Arrival => UiIconId.Infantry,
        TurnNewsKind.Building => UiIconId.Hammer,
        TurnNewsKind.EnemyRaised => UiIconId.Retreat,
        _ => UiIconId.March,
    };
}
