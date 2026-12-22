using Godot;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Campaign;

/// <summary>
/// The sign over an army, always the same size on screen: side colour with one mark per size step, strength, and a bar of
/// men left. The player's own armies also show movement and what ails them. From high up the name is left out.
/// </summary>
public partial class ArmyPlate : Control
{
    private const float BlockWidth = 24f, BodyWidth = 46f, BodyHeight = 25f, MoveHeight = 5f, IconWidth = 17f, NameGap = 3f;
    private static readonly Color Dark = new(0.06f, 0.07f, 0.09f, 0.92f);
    private static readonly Color Good = new(0.42f, 0.80f, 0.44f), Fair = new(0.94f, 0.72f, 0.26f), Bad = new(0.93f, 0.32f, 0.25f);

    private readonly Font _font = WarRoomTheme.Serif(bold: true);
    private readonly Alliance _side;
    private readonly ArmySize _size;
    private readonly string _name, _strength;
    private readonly float _health, _movement; // shares; movement is below 0 when it is not the player's to know
    private readonly bool _dugIn, _spent, _lowShells, _selected;
    private bool _compact;

    public ArmyPlate(Army army, bool selected, bool isPlayers, int warYear)
    {
        _side = army.Owner;
        _size = ArmySizes.Of(army);
        _name = army.Name;
        _strength = ArmySizes.StrengthShown(army, warYear).ToString();
        _health = Math.Clamp(ArmySizes.Health(army), 0f, 1f);
        _movement = isPlayers ? Math.Clamp(army.FreeMp / Math.Max(1f, army.MaxFreeMp), 0f, 1f) : -1f;
        _dugIn = army.IsEntrenched;
        _spent = isPlayers && !army.CanMove && !army.IsEntrenched; // digging in always uses up the turn
        _lowShells = isPlayers && army.CarriedMunitions < ArmySizes.LowMunitions;
        _selected = selected;
        MouseFilter = MouseFilterEnum.Ignore;
        ZIndex = selected ? 1 : 0;
        Resize();
    }

    public static Color SideColour(Alliance side) =>
        side == Alliance.Entente ? new Color(0.13f, 0.34f, 0.74f) : new Color(0.74f, 0.13f, 0.11f);

    private int NameSize => _selected ? 19 : 15;
    private float BoardWidth => BlockWidth + BodyWidth + IconWidth * ((_dugIn ? 1 : 0) + (_spent ? 1 : 0) + (_lowShells ? 1 : 0));
    private float NameHeight => _compact ? 0f : _font.GetHeight(NameSize) + NameGap;

    /// <summary>Leaves the name out, for the view from high up. The selected army keeps its name.</summary>
    public void SetCompact(bool compact)
    {
        compact &= !_selected;
        if (compact == _compact) return;
        _compact = compact;
        Resize();
        QueueRedraw();
    }

    private void Resize()
    {
        float name = _compact ? 0f : _font.GetStringSize(_name, HorizontalAlignment.Left, -1f, NameSize).X;
        Size = new Vector2(MathF.Ceiling(Math.Max(name, BoardWidth)), MathF.Ceiling(NameHeight + BodyHeight + (_movement >= 0f ? MoveHeight : 0f)));
    }

    public override void _Draw()
    {
        if (!_compact)
        {
            var at = new Vector2(0f, _font.GetAscent(NameSize));
            DrawStringOutline(_font, at, _name, HorizontalAlignment.Center, Size.X, NameSize, 6, new Color(0.04f, 0.03f, 0.02f, 0.95f));
            DrawString(_font, at, _name, HorizontalAlignment.Center, Size.X, NameSize, _selected ? WarRoomTheme.BrassBright : SideColour(_side).Lightened(0.72f));
        }

        float height = BodyHeight + (_movement >= 0f ? MoveHeight : 0f);
        var board = new Rect2(MathF.Round((Size.X - BoardWidth) * 0.5f), NameHeight, BoardWidth, height);
        DrawRect(new Rect2(board.Position + new Vector2(1f, 2f), board.Size), new Color(0f, 0f, 0f, 0.5f));
        DrawRect(board, Dark);
        var block = new Rect2(board.Position, new Vector2(BlockWidth, height));
        DrawRect(block, SideColour(_side));
        DrawPips(block.GetCenter());

        float left = board.Position.X + BlockWidth, top = board.Position.Y;
        DrawString(_font, new Vector2(left, top + 16f), _strength, HorizontalAlignment.Center, BodyWidth, 17, UiKit.Parchment);
        DrawBar(new Rect2(left + 4f, top + 19f, BodyWidth - 8f, 4f), _health, _health > 0.65f ? Good : _health > 0.35f ? Fair : Bad);
        if (_movement >= 0f) DrawBar(new Rect2(left + 4f, top + 25f, BodyWidth - 8f, 2.5f), _movement, new Color(0.55f, 0.78f, 1f));

        var icon = new Vector2(left + BodyWidth + IconWidth * 0.5f - 2f, top + height * 0.5f);
        if (_dugIn) { DrawParapet(icon); icon.X += IconWidth; }
        if (_spent) { DrawHourglass(icon); icon.X += IconWidth; }
        if (_lowShells) DrawShell(icon);

        bool gold = _selected || _size == ArmySize.FieldArmy;
        DrawRect(board, gold ? WarRoomTheme.BrassBright : WarRoomTheme.Brass.Darkened(0.35f), false, _selected ? 2.5f : gold ? 1.6f : 1f);
    }

    private void DrawPips(Vector2 centre)
    {
        const float gap = 4.6f;
        var places = _size switch
        {
            ArmySize.Detachment => new[] { Vector2.Zero },
            ArmySize.Division => new[] { new Vector2(-gap, 0f), new Vector2(gap, 0f) },
            ArmySize.Corps => new[] { new Vector2(0f, -gap), new Vector2(-gap, gap), new Vector2(gap, gap) },
            _ => new[] { new Vector2(-gap, -gap), new Vector2(gap, -gap), new Vector2(-gap, gap), new Vector2(gap, gap) },
        };
        foreach (var p in places) DrawCircle(centre + p, 3.1f, new Color(1f, 0.93f, 0.72f));
    }

    private void DrawBar(Rect2 rect, float share, Color fill)
    {
        DrawRect(rect, new Color(0.24f, 0.25f, 0.28f));
        if (share > 0.01f) DrawRect(new Rect2(rect.Position, new Vector2(rect.Size.X * share, rect.Size.Y)), fill);
    }

    /// <summary>Dug in: a trench line in profile.</summary>
    private void DrawParapet(Vector2 c) => DrawPolyline(new[]
    {
        c + new Vector2(-6f, -3f), c + new Vector2(-3f, -3f), c + new Vector2(-3f, 4f), c + new Vector2(3f, 4f), c + new Vector2(3f, -3f), c + new Vector2(6f, -3f),
    }, Good, 2f);

    /// <summary>No movement left this turn.</summary>
    private void DrawHourglass(Vector2 c)
    {
        DrawColoredPolygon(new[] { c + new Vector2(-4.5f, -6f), c + new Vector2(4.5f, -6f), c }, Fair);
        DrawColoredPolygon(new[] { c, c + new Vector2(4.5f, 6f), c + new Vector2(-4.5f, 6f) }, Fair);
    }

    /// <summary>Short of shells.</summary>
    private void DrawShell(Vector2 c) => DrawColoredPolygon(new[]
    {
        c + new Vector2(0f, -7f), c + new Vector2(3.2f, -1.5f), c + new Vector2(3.2f, 6f), c + new Vector2(-3.2f, 6f), c + new Vector2(-3.2f, -1.5f),
    }, Bad);
}
