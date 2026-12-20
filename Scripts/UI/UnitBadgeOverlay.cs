using Godot;
using OverTheVeil.Battle;
using OverTheVeil.Core;

namespace OverTheVeil.UI;

/// <summary>
/// Zoom-scaled diegetic unit badges drawn in screen space above living regiments.
/// Replaces raw floating Label3D text walls with crisp war-room iron/brass pills,
/// micro HP/Morale/Suppression bars, faction stripes, and compact status pips.
/// </summary>
public partial class UnitBadgeOverlay : Control
{
    private readonly BattleSim _sim;
    private readonly RtsCamera _rtsCam;
    private readonly HashSet<string> _selectedIds;
    private readonly Font _font;
    private readonly Font _fontBold;

    private struct BadgeEntry
    {
        public SquadState Squad;
        public Rect2 Rect;
        public float Dist;
        public bool Selected;
        public int Lod; // 0 = close, 1 = mid, 2 = far
    }

    private readonly List<BadgeEntry> _entries = new();

    public UnitBadgeOverlay(BattleSim sim, RtsCamera rtsCam, HashSet<string> selectedIds)
    {
        _sim = sim;
        _rtsCam = rtsCam;
        _selectedIds = selectedIds;
        _font = WarRoomTheme.Serif(bold: false);
        _fontBold = WarRoomTheme.Serif(bold: true);
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        var cam = _rtsCam.Camera;
        if (cam is null) return;

        Vector2 vp = Size;
        Vector3 camPos = cam.GlobalPosition;
        _entries.Clear();

        foreach (var sq in _sim.Squads)
        {
            if (!sq.IsAlive) continue;
            float yOff = sq.Def.VisualTag == "ah_golem" ? 4.4f : 2.95f;
            float groundY = TerrainTextures.SampleHeight(sq.Position.X, sq.Position.Z);
            var anchor = new Vector3(sq.Position.X, groundY + yOff, sq.Position.Z);
            if (cam.IsPositionBehind(anchor)) continue;

            Vector2 screen = cam.UnprojectPosition(anchor);
            if (screen.X < -60f || screen.X > vp.X + 60f || screen.Y < 58f || screen.Y > vp.Y - 172f)
                continue;
            if (screen.X > vp.X - 224f && screen.Y < 232f)
                continue;

            float dist = camPos.DistanceTo(anchor);
            int lod = dist < 34f ? 0 : (dist <= 76f ? 1 : 2);
            Vector2 sz = lod switch
            {
                0 => new Vector2(126f, 34f),
                1 => new Vector2(102f, 24f),
                _ => new Vector2(36f, 12f),
            };
            _entries.Add(new BadgeEntry
            {
                Squad = sq,
                Rect = new Rect2(screen.X - sz.X * 0.5f, screen.Y - sz.Y, sz.X, sz.Y),
                Dist = dist,
                Selected = _selectedIds.Contains(sq.Id),
                Lod = lod,
            });
        }

        // Two-pass vertical nudge to prevent adjacent badges from overlapping unreadably
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < _entries.Count; i++)
            {
                for (int j = i + 1; j < _entries.Count; j++)
                {
                    var a = _entries[i];
                    var b = _entries[j];
                    if (!a.Rect.Intersects(b.Rect)) continue;
                    float overlapY = Math.Min(a.Rect.End.Y, b.Rect.End.Y) - Math.Max(a.Rect.Position.Y, b.Rect.Position.Y);
                    if (overlapY <= 0f) continue;
                    float shift = (overlapY + 3f) * 0.5f;
                    if (a.Rect.Position.Y <= b.Rect.Position.Y)
                    {
                        a.Rect.Position = new Vector2(a.Rect.Position.X, a.Rect.Position.Y - shift);
                        b.Rect.Position = new Vector2(b.Rect.Position.X, b.Rect.Position.Y + shift);
                    }
                    else
                    {
                        a.Rect.Position = new Vector2(a.Rect.Position.X, a.Rect.Position.Y + shift);
                        b.Rect.Position = new Vector2(b.Rect.Position.X, b.Rect.Position.Y - shift);
                    }
                    _entries[i] = a;
                    _entries[j] = b;
                }
            }
        }

        // Draw non-selected first, selected on top
        foreach (var e in _entries)
            if (!e.Selected) DrawBadge(e);
        foreach (var e in _entries)
            if (e.Selected) DrawBadge(e);
    }

    private void DrawBadge(BadgeEntry e)
    {
        var sq = e.Squad;
        var r = e.Rect;
        bool entente = sq.Side == Alliance.Entente;
        Color factionCol = entente ? new Color(0.32f, 0.58f, 0.88f) : new Color(0.84f, 0.30f, 0.25f);
        Color veilRim = new Color(0.66f, 0.48f, 1.0f);
        Color borderCol = e.Selected
            ? WarRoomTheme.BrassBright
            : (sq.Def.IsSupernatural ? veilRim : WarRoomTheme.Brass.Darkened(0.18f));
        Color bgCol = sq.Def.IsSupernatural
            ? new Color(0.08f, 0.06f, 0.14f, 0.88f)
            : new Color(0.07f, 0.09f, 0.12f, 0.86f);

        float hp = Math.Clamp(sq.TotalHp / Math.Max(1f, sq.Def.TotalHp), 0f, 1f);
        float morale = sq.Def.IsUnbreakable ? 1f : Math.Clamp(sq.Morale / Math.Max(1f, sq.Def.Morale), 0f, 1f);
        float supp = sq.Def.IsUnbreakable ? 0f : Math.Clamp(sq.Suppression / 100f, 0f, 1f);

        if (e.Lod == 2)
        {
            DrawRect(r, bgCol, true);
            DrawRect(new Rect2(r.Position, new Vector2(4f, r.Size.Y)), factionCol, true);
            var barBg = new Rect2(r.Position + new Vector2(6f, 3f), new Vector2(r.Size.X - 9f, r.Size.Y - 6f));
            DrawRect(barBg, new Color(0.15f, 0.16f, 0.18f), true);
            DrawRect(new Rect2(barBg.Position, new Vector2(barBg.Size.X * hp, barBg.Size.Y)), HpColor(hp), true);
            DrawRect(r, borderCol, false, e.Selected ? 1.5f : 1f);
            return;
        }

        // Shadow + body + left faction stripe
        DrawRect(new Rect2(r.Position + new Vector2(1f, 2f), r.Size), new Color(0f, 0f, 0f, 0.45f), true);
        DrawRect(r, bgCol, true);
        DrawRect(new Rect2(r.Position, new Vector2(4f, r.Size.Y)), factionCol, true);

        string shortName = ShortUnitName(sq.Def.Name);
        string countStr = $"{sq.AliveModels}/{sq.Def.ModelCount}";

        if (e.Lod == 0)
        {
            // Mini portrait
            var portrait = IconFactory.GetUnitPortrait(sq.Def);
            var pRect = new Rect2(r.Position + new Vector2(6f, 4f), new Vector2(19f, 19f));
            DrawTextureRect(portrait, pRect, false);

            float textX = r.Position.X + 28f;
            DrawString(_fontBold, new Vector2(textX, r.Position.Y + 13f), shortName, HorizontalAlignment.Left, r.Size.X - 58f, 10, UiKit.Parchment);
            DrawString(_font, new Vector2(r.End.X - 30f, r.Position.Y + 13f), countStr, HorizontalAlignment.Right, 26f, 9, WarRoomTheme.BrassBright);

            // HP, Morale, Suppression bars
            float bx = textX;
            float bw = r.Size.X - 33f;
            DrawMicroBar(new Rect2(bx, r.Position.Y + 17f, bw, 4.2f), hp, HpColor(hp));
            DrawMicroBar(new Rect2(bx, r.Position.Y + 23f, bw, 3.0f), morale, sq.IsRouted ? new Color(0.95f, 0.25f, 0.20f) : new Color(0.86f, 0.72f, 0.34f));
            if (sq.IsDiggingHastyTrench)
                DrawMicroBar(new Rect2(bx, r.Position.Y + 27.5f, bw, 3.2f), sq.DigProgress, new Color(0.96f, 0.78f, 0.26f));
            else if (supp > 0.04f)
                DrawMicroBar(new Rect2(bx, r.Position.Y + 27.5f, bw, 2.2f), supp, new Color(0.95f, 0.55f, 0.18f));

            string tag = CompactStatusTag(sq);
            if (!string.IsNullOrEmpty(tag))
            {
                Color tc = StatusTagColor(sq);
                var pill = new Rect2(r.End.X - 42f, r.Position.Y - 12f, 42f, 11f);
                DrawRect(pill, new Color(0.05f, 0.06f, 0.08f, 0.88f), true);
                DrawRect(pill, tc, false, 1f);
                DrawString(_fontBold, new Vector2(pill.Position.X + 2f, pill.Position.Y + 9f), tag, HorizontalAlignment.Center, pill.Size.X - 4f, 8, tc);
            }
        }
        else // Mid LOD (tactical overview ~34-76m)
        {
            float textX = r.Position.X + 7f;
            DrawString(_fontBold, new Vector2(textX, r.Position.Y + 10.5f), shortName, HorizontalAlignment.Left, r.Size.X - 36f, 9, UiKit.Parchment);
            DrawString(_font, new Vector2(r.End.X - 30f, r.Position.Y + 10.5f), countStr, HorizontalAlignment.Right, 26f, 8, WarRoomTheme.BrassBright);

            float bw = r.Size.X - 11f;
            DrawMicroBar(new Rect2(textX, r.Position.Y + 13.5f, bw, 3.8f), hp, HpColor(hp));
            DrawMicroBar(new Rect2(textX, r.Position.Y + 18.8f, bw, 2.5f), morale, sq.IsRouted ? new Color(0.95f, 0.25f, 0.20f) : new Color(0.86f, 0.72f, 0.34f));
            if (sq.IsDiggingHastyTrench)
                DrawMicroBar(new Rect2(textX, r.Position.Y + 21.8f, bw, 2.4f), sq.DigProgress, new Color(0.96f, 0.78f, 0.26f));

            // Compact status pip on top-right corner
            string tag = CompactStatusTag(sq);
            if (!string.IsNullOrEmpty(tag))
                DrawCircle(new Vector2(r.End.X - 4f, r.Position.Y + 3f), 3.0f, StatusTagColor(sq));
        }

        DrawRect(r, borderCol, false, e.Selected ? 1.8f : 1.0f);
    }

    private void DrawMicroBar(Rect2 rect, float ratio, Color fill)
    {
        DrawRect(rect, new Color(0.14f, 0.15f, 0.18f, 0.92f), true);
        if (ratio > 0.001f)
            DrawRect(new Rect2(rect.Position, new Vector2(rect.Size.X * ratio, rect.Size.Y)), fill, true);
    }

    private static Color HpColor(float hp) => hp > 0.55f
        ? new Color(0.36f, 0.78f, 0.42f)
        : (hp > 0.25f ? new Color(0.92f, 0.68f, 0.24f) : new Color(0.90f, 0.28f, 0.24f));

    private static string ShortUnitName(string name)
    {
        if (name.Length <= 14) return name;
        return name
            .Replace(" Line Infantry", "")
            .Replace(" Regiment", "")
            .Replace(" Assault Bn.", "")
            .Replace(" of the Marne", "")
            .Replace(" Revenants", "")
            .Replace(" Riflemen", "")
            .Replace(" Landship", "")
            .Replace(" Crew", "")
            .Replace(" Squads", "")
            .Trim();
    }

    private static string CompactStatusTag(SquadState sq)
    {
        if (sq.IsRouted) return "ROUT";
        if (sq.IsPinned) return "PIN";
        if (sq.AegisTimer > 0f) return "AEGIS";
        if (sq.HexSurgeTimer > 0f) return "HEX";
        if (sq.CorrodedTimer > 0f) return "CORR";
        if (sq.BlindedTimer > 0f) return "BLIND";
        if (sq.IsDiggingHastyTrench) return "DIGGING";
        if (sq.CurrentCover == CoverState.Trench) return "TRENCH";
        if (sq.CurrentCover == CoverState.HastyTrench) return "HASTY";
        if (sq.CurrentCover == CoverState.Crater) return "CRATER";
        return "";
    }

    private static Color StatusTagColor(SquadState sq)
    {
        if (sq.IsRouted || sq.IsPinned) return new Color(0.95f, 0.34f, 0.28f);
        if (sq.IsDiggingHastyTrench || sq.CurrentCover == CoverState.HastyTrench) return new Color(0.96f, 0.78f, 0.26f);
        if (sq.AegisTimer > 0f || sq.HexSurgeTimer > 0f) return new Color(0.76f, 0.60f, 1.0f);
        if (sq.CorrodedTimer > 0f) return new Color(0.42f, 0.90f, 0.44f);
        if (sq.BlindedTimer > 0f) return new Color(0.95f, 0.78f, 0.32f);
        return WarRoomTheme.BrassBright;
    }
}
