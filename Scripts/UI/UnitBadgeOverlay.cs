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
    private readonly Func<float>? _getInterpAlpha;
    private readonly Font _font;
    private readonly Font _fontBold;
    private readonly BadgeStackSolver _solver = new();

    private struct BadgeEntry
    {
        public SquadState Squad;
        public Rect2 Rect;
        public bool Selected;
        public int Lod; // 0 = close, 1 = mid, 2 = far
    }

    private readonly List<BadgeInput> _inputs = new();
    private readonly List<BadgePlacement> _placements = new();
    private readonly Dictionary<string, SquadState> _squadById = new();
    private readonly List<BadgeEntry> _entries = new();
    private float _lastDt;

    /// <summary>Enemies the selected squads are attacking or would attack: their badges get a crimson frame.</summary>
    public HashSet<string> Targets { get; } = new();

    public UnitBadgeOverlay(BattleSim sim, RtsCamera rtsCam, HashSet<string> selectedIds, Func<float>? getInterpAlpha = null)
    {
        _sim = sim;
        _rtsCam = rtsCam;
        _selectedIds = selectedIds;
        _getInterpAlpha = getInterpAlpha;
        _font = WarRoomTheme.Serif(bold: false);
        _fontBold = WarRoomTheme.Serif(bold: true);
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <summary>The squad whose badge covers a point on the screen, if any.</summary>
    public SquadState? BadgeAt(Vector2 at)
    {
        for (int i = _entries.Count - 1; i >= 0; i--) // the last one drawn lies on top
            if (_entries[i].Squad.IsAlive && _entries[i].Rect.HasPoint(at)) return _entries[i].Squad;
        return null;
    }

    public override void _Process(double delta)
    {
        _lastDt = (float)Math.Min(0.05, delta);
        QueueRedraw();
    }

    public override void _Draw()
    {
        var cam = _rtsCam.Camera;
        if (cam is null) return;

        Vector2 vp = Size;
        Vector3 camPos = cam.GlobalPosition;
        float alpha = Math.Clamp(_getInterpAlpha?.Invoke() ?? 1f, 0f, 1f);
        _inputs.Clear();
        _squadById.Clear();
        _entries.Clear();

        foreach (var sq in _sim.Squads)
        {
            if (!sq.IsAlive) continue;
            float px = Mathf.Lerp(sq.PrevPosition.X, sq.Position.X, alpha);
            float pz = Mathf.Lerp(sq.PrevPosition.Z, sq.Position.Z, alpha);
            float yOff = sq.Def.VisualTag == "ah_golem" ? 4.4f : 2.95f;
            float groundY = TerrainTextures.SampleHeight(px, pz);
            var anchor = new Vector3(px, groundY + yOff, pz);
            if (cam.IsPositionBehind(anchor)) continue;

            Vector2 screen = cam.UnprojectPosition(anchor);
            if (screen.X < -60f || screen.X > vp.X + 60f || screen.Y < 104f || screen.Y > vp.Y - 172f)
                continue;
            if (screen.X > vp.X - 224f && screen.Y < 232f)
                continue;

            float dist = camPos.DistanceTo(anchor);
            int lod = _solver.ResolveLod(sq.Id, dist);
            Vector2 sz = lod switch
            {
                0 => new Vector2(126f, 34f),
                1 => new Vector2(102f, 24f),
                _ => new Vector2(36f, 12f),
            };
            _squadById[sq.Id] = sq;
            _inputs.Add(new BadgeInput(sq.Id, screen.X, screen.Y, sz.X, sz.Y, dist, _selectedIds.Contains(sq.Id)));
        }

        _solver.Solve(_inputs, _lastDt, _placements);

        for (int i = 0; i < _placements.Count; i++)
        {
            var p = _placements[i];
            if (!_squadById.TryGetValue(p.Id, out var sq)) continue;
            Vector2 sz = p.Lod switch
            {
                0 => new Vector2(126f, 34f),
                1 => new Vector2(102f, 24f),
                _ => new Vector2(36f, 12f),
            };
            _entries.Add(new BadgeEntry
            {
                Squad = sq,
                Rect = new Rect2(p.X, p.Y, sz.X, sz.Y),
                Selected = _selectedIds.Contains(sq.Id),
                Lod = p.Lod,
            });
        }

        // Draw non-selected first, selected on top
        foreach (var e in _entries)
            if (!e.Selected) DrawBadge(e);
        foreach (var e in _entries)
            if (e.Selected) DrawBadge(e);
        if (Targets.Count == 0) return;
        foreach (var e in _entries)
            if (Targets.Contains(e.Squad.Id)) DrawRect(e.Rect.Grow(2f), OrderStyle.Ember, false, 2f);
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
        string countStr = sq.AliveModels.ToString(); // the bar shows how many are gone

        if (e.Lod == 0)
        {
            // Mini portrait
            var portrait = IconFactory.GetUnitPortrait(sq.Def);
            var pRect = new Rect2(r.Position + new Vector2(6f, 4f), new Vector2(19f, 19f));
            DrawTextureRect(portrait, pRect, false);

            float textX = r.Position.X + 28f;
            DrawString(_fontBold, new Vector2(textX, r.Position.Y + 13f), shortName, HorizontalAlignment.Left, r.Size.X - 48f, 10, UiKit.Parchment);
            DrawString(_font, new Vector2(r.End.X - 30f, r.Position.Y + 13f), countStr, HorizontalAlignment.Right, 26f, 10, WarRoomTheme.BrassBright);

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
                float width = _fontBold.GetStringSize(tag, HorizontalAlignment.Left, -1f, 10).X + 8f;
                var pill = new Rect2(r.End.X - width, r.Position.Y - 14f, width, 13f);
                DrawRect(pill, new Color(0.05f, 0.06f, 0.08f, 0.88f), true);
                DrawRect(pill, tc, false, 1f);
                DrawString(_fontBold, new Vector2(pill.Position.X, pill.Position.Y + 10f), tag, HorizontalAlignment.Center, pill.Size.X, 10, tc);
            }
        }
        else // Mid LOD (tactical overview ~34-76m)
        {
            float textX = r.Position.X + 7f;
            DrawString(_fontBold, new Vector2(textX, r.Position.Y + 10.5f), shortName, HorizontalAlignment.Left, r.Size.X - 24f, 10, UiKit.Parchment);
            DrawString(_font, new Vector2(r.End.X - 30f, r.Position.Y + 10.5f), countStr, HorizontalAlignment.Right, 26f, 10, WarRoomTheme.BrassBright);

            float bw = r.Size.X - 11f;
            DrawMicroBar(new Rect2(textX, r.Position.Y + 13.5f, bw, 3.8f), hp, HpColor(hp));
            DrawMicroBar(new Rect2(textX, r.Position.Y + 18.8f, bw, 2.5f), morale, sq.IsRouted ? new Color(0.95f, 0.25f, 0.20f) : new Color(0.86f, 0.72f, 0.34f));
            if (sq.IsDiggingHastyTrench)
                DrawMicroBar(new Rect2(textX, r.Position.Y + 21.8f, bw, 2.4f), sq.DigProgress, new Color(0.96f, 0.78f, 0.26f));

            // Compact status pip on top-right corner
            string tag = CompactStatusTag(sq);
            if (!string.IsNullOrEmpty(tag))
                DrawCircle(new Vector2(r.End.X + 5f, r.Position.Y + 5f), 3.5f, StatusTagColor(sq));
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
        if (sq.IsRouted) return "Fleeing";
        if (sq.IsPinned) return "Pinned";
        if (sq.IsFlanked) return "Flanked";
        if (sq.AegisTimer > 0f) return "Shielded";
        if (sq.HexSurgeTimer > 0f) return "Hardened";
        if (sq.CorrodedTimer > 0f) return "Burning";
        if (sq.BlindedTimer > 0f) return "Blinded";
        if (sq.IsDiggingHastyTrench) return "Digging";
        if (sq.IsRepairing) return "Repairing";
        if (sq.CurrentCover == CoverState.Pillbox) return "Pillbox";
        if (sq.CurrentCover == CoverState.BreachedPillbox) return "Broken";
        if (sq.CurrentCover == CoverState.Trench) return "Trench";
        if (sq.CurrentCover == CoverState.HastyTrench) return "Dug trench";
        if (sq.CurrentCover == CoverState.Crater) return "Shell hole";
        return "";
    }

    private static Color StatusTagColor(SquadState sq)
    {
        if (sq.IsRouted || sq.IsPinned || sq.IsFlanked) return new Color(0.95f, 0.34f, 0.28f);
        if (sq.IsDiggingHastyTrench || sq.IsRepairing || sq.CurrentCover == CoverState.HastyTrench) return new Color(0.96f, 0.78f, 0.26f);
        if (sq.AegisTimer > 0f || sq.HexSurgeTimer > 0f) return new Color(0.76f, 0.60f, 1.0f);
        if (sq.CorrodedTimer > 0f) return new Color(0.42f, 0.90f, 0.44f);
        if (sq.BlindedTimer > 0f) return new Color(0.95f, 0.78f, 0.32f);
        return WarRoomTheme.BrassBright;
    }
}
