using Godot;

namespace OverTheVeil.Campaign;

/// <summary>
/// Keeps the names on the campaign map apart: the most important are placed first, armies move up or down out of the way,
/// and a town's name is left out while there is no room for it. Also answers which name is under the mouse.
/// </summary>
public sealed class MapLabels
{
    private const float Gap = 3f; // screen pixels between two names
    private const int MaxSteps = 4;
    private const float StepSize = 0.3f; // of the height of the name

    private sealed class Entry
    {
        public required string Id;
        public Label3D? Label; // of a town
        public CityBadges? Badges; // under a town's name
        public ArmyMarker? Army;
        public bool IsArmy => Army is not null;
        public required int Rank; // 0 is placed first
        public Vector2 TextSize; // in font pixels, for FontSize
        public int FontSize;
        public Rect2 OnScreen;
    }

    private readonly List<Entry> _entries = new();
    private readonly List<Rect2> _taken = new();

    public void Clear() => _entries.Clear();

    public void AddCity(string id, Label3D label, CityBadges badges, int rank)
    {
        label.NoDepthTest = true; // readable in front of a mountain
        label.RenderPriority = 11;
        label.OutlineRenderPriority = 10;
        Insert(new Entry { Id = id, Label = label, Badges = badges.IsEmpty ? null : badges, Rank = rank });
    }

    public void AddArmy(ArmyMarker marker, int rank) => Insert(new Entry { Id = marker.ArmyId, Army = marker, Rank = rank });

    private void Insert(Entry entry)
    {
        int at = _entries.FindIndex(e => e.Rank > entry.Rank);
        _entries.Insert(at < 0 ? _entries.Count : at, entry);
    }

    public void Arrange(Camera3D cam)
    {
        _taken.Clear();
        float screenHeight = cam.GetViewport().GetVisibleRect().Size.Y;
        var forward = -cam.GlobalBasis.Z;
        foreach (var e in _entries)
        {
            var at = e.Army?.PlatePoint ?? e.Label!.GlobalPosition;
            float depth = (at - cam.GlobalPosition).Dot(forward);
            e.OnScreen = default;
            if (e.Army is not null) e.Army.Plate.Visible = depth >= 0.5f;
            if (e.Badges is not null) e.Badges.Visible = false;
            if (depth < 0.5f) continue;
            if (e.Army is not null)
            {
                PlaceArmy(e, cam.UnprojectPosition(at));
                continue;
            }
            if (e.FontSize != e.Label!.FontSize)
            {
                e.FontSize = e.Label.FontSize;
                e.TextSize = e.Label.Font.GetMultilineStringSize(e.Label.Text, HorizontalAlignment.Center, -1f, e.FontSize);
            }
            float scale = e.Label.PixelSize * screenHeight / (2f * depth * MathF.Tan(Mathf.DegToRad(cam.Fov) * 0.5f));
            var size = e.TextSize * scale;
            var rect = new Rect2(cam.UnprojectPosition(at) - size * 0.5f, size);
            e.Label.Visible = IsFree(rect);
            if (!e.Label.Visible) continue;
            e.OnScreen = rect;
            if (e.Badges is { IsLeftOut: false } badges)
            {
                var row = new Rect2(new Vector2(rect.GetCenter().X - badges.Size.X * 0.5f, rect.End.Y).Round(), badges.Size);
                badges.Visible = IsFree(row);
                badges.Position = row.Position;
                if (badges.Visible) _taken.Add(row.Grow(Gap));
            }
            _taken.Add(rect.Grow(Gap));
        }
    }

    /// <summary>Stands an army's plate on the top of its flag, or a little higher or lower if another name is there.</summary>
    private void PlaceArmy(Entry e, Vector2 foot)
    {
        var plate = e.Army!.Plate;
        var rect = new Rect2((foot - new Vector2(plate.Size.X * 0.5f, plate.Size.Y)).Round(), plate.Size);
        for (int i = 2; i < 2 + 2 * MaxSteps && !IsFree(rect); i++)
        {
            float shift = MathF.Round(plate.Size.Y * StepSize * (i / 2) * (i % 2 == 0 ? 1f : -1f)); // a little up, a little down, further up...
            var moved = new Rect2(rect.Position - new Vector2(0f, shift), rect.Size);
            if (IsFree(moved)) rect = moved;
        }
        plate.Position = rect.Position;
        e.OnScreen = rect;
        _taken.Add(rect.Grow(Gap));
    }

    private bool IsFree(Rect2 rect)
    {
        foreach (var other in _taken)
            if (other.Intersects(rect)) return false;
        return true;
    }

    /// <summary>The city or army whose name is under a point on the screen.</summary>
    public string? Pick(Vector2 screenPos, bool army)
    {
        foreach (var e in _entries)
            if (e.IsArmy == army && e.OnScreen.HasArea() && e.OnScreen.Grow(Gap).HasPoint(screenPos)) return e.Id;
        return null;
    }
}
