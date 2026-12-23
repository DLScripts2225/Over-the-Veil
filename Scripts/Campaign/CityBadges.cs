using Godot;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Campaign;

/// <summary>
/// Small signs under a city's name, always the same size on screen: the victory points for taking it, its fort and how much
/// of it still stands, and for the player's own cities unrest and what is being built and recruited. Left out from high up.
/// </summary>
public partial class CityBadges : Control
{
    private const float Height = 21f, Gap = 3f, IconWidth = 19f, TextPad = 5f;
    private const int TextSize = 14;
    /// <summary>Order below this costs a province part of its output (see EconomyManager.PublicOrderMultiplier).</summary>
    public const int RestlessOrder = 50;
    private static readonly Color Dark = new(0.06f, 0.07f, 0.09f, 0.90f), Stone = new(0.84f, 0.82f, 0.76f);
    private static readonly Color Alarm = new(1f, 0.46f, 0.34f), Amber = new(0.97f, 0.75f, 0.32f), Leaf = new(0.62f, 0.86f, 0.55f), Gold = new(1f, 0.86f, 0.42f);

    private enum Kind { Points, Fort, Unrest, Build, Recruit }

    private readonly Font _font = WarRoomTheme.Serif(bold: true);
    private readonly List<(Kind Kind, string Text, Color Colour, float Width)> _badges = new();
    private readonly float _fortLeft;
    private readonly bool _repairing;

    /// <param name="speaksForProvince">Whether the order of the whole province shows here, so that not every town repeats it.</param>
    /// <param name="points">Victory points the player gains by taking the city, 0 for none.</param>
    public CityBadges(CityState city, ProvinceState province, bool isPlayers, bool speaksForProvince, int points)
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
        _fortLeft = 1f - city.FortDamage;
        _repairing = city.IsRepairingFort;
        if (points > 0) Add(Kind.Points, $"{points}", Gold);
        if (city.BuiltFortLevel > 0)
            Add(Kind.Fort, city.FortLevel < city.BuiltFortLevel ? $"{city.FortLevel}/{city.BuiltFortLevel}" : $"{city.FortLevel}", city.FortDamage >= FortWorks.WorthRepairing ? Alarm : Stone);
        if (isPlayers)
        {
            if (city.RecentConquestUnrest > 0 || (speaksForProvince && province.PublicOrder < RestlessOrder)) Add(Kind.Unrest, $"{province.PublicOrder}", province.PublicOrder < RestlessOrder ? Alarm : Amber);
            if (city.BuildQueue.Count > 0) Add(Kind.Build, city.BuildQueue.Count > 1 ? $"×{city.BuildQueue.Count}" : "", Amber);
            if (city.RecruitQueue.Count > 0) Add(Kind.Recruit, $"+{city.RecruitQueue.Count}", Leaf);
        }
        Size = new Vector2(_badges.Sum(b => b.Width) + Gap * Math.Max(0, _badges.Count - 1), Height);
    }

    public bool IsEmpty => _badges.Count == 0;
    public bool IsLeftOut { get; set; }

    private void Add(Kind kind, string text, Color colour)
    {
        float width = IconWidth + (text.Length == 0 ? 2f : _font.GetStringSize(text, HorizontalAlignment.Left, -1f, TextSize).X + TextPad);
        _badges.Add((kind, text, colour, MathF.Ceiling(width)));
    }

    public override void _Draw()
    {
        float x = 0f;
        foreach (var (kind, text, colour, width) in _badges)
        {
            var plate = new Rect2(x, 0f, width, Height);
            DrawRect(new Rect2(plate.Position + new Vector2(1f, 1.5f), plate.Size), new Color(0f, 0f, 0f, 0.45f));
            DrawRect(plate, Dark);
            DrawRect(plate, colour.Darkened(0.35f), false, 1f);
            var c = new Vector2(x + IconWidth * 0.5f + 1f, Height * 0.5f);
            switch (kind)
            {
                case Kind.Points: DrawStar(c, colour); break;
                case Kind.Fort: DrawFort(c); break;
                case Kind.Unrest: DrawFlame(c, colour); break;
                case Kind.Build: DrawHammer(c, colour); break;
                case Kind.Recruit: DrawHelmet(c, colour); break;
            }
            if (text.Length > 0) DrawString(_font, new Vector2(x + IconWidth, Height * 0.5f + 5f), text, HorizontalAlignment.Left, -1f, TextSize, colour);
            x += width + Gap;
        }
    }

    /// <summary>A tower filled as high as the fort still stands, the rest in red.</summary>
    private void DrawFort(Vector2 c)
    {
        const float half = 6f, top = -7f, bottom = 7f;
        float line = Mathf.Lerp(bottom, top, _fortLeft);
        foreach (var part in new[] { new Rect2(-half, -3f, 2f * half, 10f), new Rect2(-half, top, 3f, 4f), new Rect2(-1.5f, top, 3f, 4f), new Rect2(half - 3f, top, 3f, 4f) })
        {
            float cut = Math.Clamp(line, part.Position.Y, part.End.Y);
            if (cut > part.Position.Y) DrawRect(new Rect2(c + part.Position, new Vector2(part.Size.X, cut - part.Position.Y)), new Color(0.62f, 0.20f, 0.15f));
            if (cut < part.End.Y) DrawRect(new Rect2(c + new Vector2(part.Position.X, cut), new Vector2(part.Size.X, part.End.Y - cut)), Stone);
        }
        DrawRect(new Rect2(c + new Vector2(-1.5f, 2f), new Vector2(3f, 5f)), Dark);
        if (_repairing) DrawRect(new Rect2(c + new Vector2(-half - 1.5f, top - 1.5f), new Vector2(2f * half + 3f, bottom - top + 3f)), Amber, false, 1.2f); // scaffolding
    }

    private void DrawStar(Vector2 c, Color colour)
    {
        var star = new Vector2[10];
        for (int i = 0; i < star.Length; i++) star[i] = c + Vector2.FromAngle(-MathF.PI / 2f + i * MathF.PI / 5f) * (i % 2 == 0 ? 8f : 3.3f);
        DrawColoredPolygon(star, colour);
    }

    private void DrawFlame(Vector2 c, Color colour)
    {
        DrawColoredPolygon(new[]
        {
            c + new Vector2(1f, -8f), c + new Vector2(5.5f, -1f), c + new Vector2(5f, 4f), c + new Vector2(2f, 7f),
            c + new Vector2(-2.5f, 7f), c + new Vector2(-5.5f, 3.5f), c + new Vector2(-4.5f, -2.5f), c + new Vector2(-2f, 0f),
        }, colour);
        DrawColoredPolygon(new[] { c + new Vector2(0.3f, 0f), c + new Vector2(2.4f, 4f), c + new Vector2(0f, 6.4f), c + new Vector2(-2.4f, 4f) }, Dark);
    }

    private void DrawHammer(Vector2 c, Color colour)
    {
        DrawLine(c + new Vector2(-5.5f, 6.5f), c + new Vector2(2f, -2.5f), colour.Darkened(0.25f), 2.6f, true);
        DrawLine(c + new Vector2(-2.5f, -6.5f), c + new Vector2(6f, 1f), colour, 5f, true);
    }

    private void DrawHelmet(Vector2 c, Color colour)
    {
        var dome = new Vector2[11];
        for (int i = 0; i < dome.Length; i++) dome[i] = c + new Vector2(0f, 2.5f) - Vector2.FromAngle(MathF.PI * i / (dome.Length - 1)) * new Vector2(5.6f, 7.5f);
        DrawColoredPolygon(dome, colour);
        DrawRect(new Rect2(c + new Vector2(-8f, 2.5f), new Vector2(16f, 2.4f)), colour);
    }
}
