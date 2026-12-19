using Godot;
using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>
/// Manages battle unit selection: left-click single squad, 2D marquee box select,
/// Shift+Click add/remove, double-click same-type select, and Ctrl+1..9 / 1..9 control groups.
/// </summary>
public sealed class BattleSelectionManager
{
    public HashSet<string> SelectedIds { get; } = new();
    private readonly Dictionary<int, List<string>> _controlGroups = new();

    private double _lastClickTime;
    private string? _lastClickedSquadId;
    private int _lastGroupKey = -1;
    private double _lastGroupTapTime;

    public void HandleClickOrBox(
        BattleSim sim,
        Alliance playerSide,
        Camera3D camera,
        Vector2 dragStart,
        Vector2 dragEnd,
        bool shiftHeld)
    {
        bool isBox = dragStart.DistanceTo(dragEnd) > 12f;
        var rect = new Rect2(dragStart, dragEnd - dragStart).Abs();

        if (!shiftHeld) SelectedIds.Clear();

        if (isBox)
        {
            foreach (var sq in sim.Squads.Where(s => s.Side == playerSide && s.IsCombatEffective))
            {
                float gy = TerrainTextures.SampleHeight(sq.Position.X, sq.Position.Z);
                var wp = new Vector3(sq.Position.X, gy + 0.8f, sq.Position.Z);
                if (!camera.IsPositionBehind(wp) && rect.HasPoint(camera.UnprojectPosition(wp)))
                    SelectedIds.Add(sq.Id);
            }
            return;
        }

        // Single click: screen-space pick first, then world-ray fallback
        var candidates = sim.Squads.Where(s => s.Side == playerSide && s.IsCombatEffective).ToList();
        var picked = TerrainRaycaster.PickSquadScreenOrWorld(camera, dragEnd, candidates, 52f);
        if (picked is null)
        {
            var hit = TerrainRaycaster.RayGround(camera, dragEnd);
            if (hit.HasValue)
            {
                picked = candidates
                    .Where(s => s.Position.DistanceTo(hit.Value) < 6.5f)
                    .OrderBy(s => s.Position.DistanceTo(hit.Value))
                    .FirstOrDefault();
            }
        }

        if (picked is null) return;

        double now = Time.GetTicksMsec() / 1000.0;
        bool doubleClick = picked.Id == _lastClickedSquadId && (now - _lastClickTime) < 0.38;
        _lastClickedSquadId = picked.Id;
        _lastClickTime = now;

        if (doubleClick)
        {
            foreach (var sq in candidates.Where(s => s.Def.Id == picked.Def.Id))
                SelectedIds.Add(sq.Id);
            return;
        }

        if (shiftHeld)
        {
            if (!SelectedIds.Add(picked.Id))
                SelectedIds.Remove(picked.Id);
        }
        else
        {
            SelectedIds.Add(picked.Id);
        }
    }

    public void HandleNumberKey(int num, bool ctrlHeld, BattleSim sim, RtsCamera cam)
    {
        if (num is < 1 or > 9) return;
        if (ctrlHeld)
        {
            _controlGroups[num] = SelectedIds.ToList();
            return;
        }

        if (!_controlGroups.TryGetValue(num, out var ids) || ids.Count == 0) return;
        SelectedIds.Clear();
        var alive = new List<SquadState>();
        foreach (var id in ids)
        {
            var sq = sim.GetSquad(id);
            if (sq is not null && sq.IsCombatEffective)
            {
                SelectedIds.Add(id);
                alive.Add(sq);
            }
        }

        double now = Time.GetTicksMsec() / 1000.0;
        if (alive.Count > 0 && _lastGroupKey == num && (now - _lastGroupTapTime) < 0.38)
        {
            float ax = alive.Average(s => s.Position.X);
            float az = alive.Average(s => s.Position.Z);
            cam.PanTo(ax, az);
        }
        _lastGroupKey = num;
        _lastGroupTapTime = now;
    }
}
