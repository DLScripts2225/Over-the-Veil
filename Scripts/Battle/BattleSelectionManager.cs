using Godot;
using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>
/// The selected squads: a click takes one, a box takes every squad with a man in it, Shift adds or removes,
/// a double-click takes all of the same type, and Ctrl+1..9 / 1..9 keep and recall groups.
/// </summary>
public sealed class BattleSelectionManager
{
    public HashSet<string> SelectedIds { get; } = new();
    private readonly Dictionary<int, List<string>> _controlGroups = new();

    private double _lastClickTime;
    private string? _lastClickedSquadId;
    private int _lastGroupKey = -1;
    private double _lastGroupTapTime;

    /// <summary>Takes squads that fled or fell out of the selection, so no order counts on them.</summary>
    public void DropLost(BattleSim sim) => SelectedIds.RemoveWhere(id => sim.GetSquad(id) is not { IsCombatEffective: true });

    public void Box(IEnumerable<string> ids, bool shiftHeld)
    {
        if (!shiftHeld) SelectedIds.Clear();
        SelectedIds.UnionWith(ids);
    }

    /// <param name="picked">The squad under the cursor, or null for a click on empty ground.</param>
    public void Click(BattleSim sim, SquadState? picked, bool shiftHeld)
    {
        if (!shiftHeld) SelectedIds.Clear();
        if (picked is null) return;

        double now = Time.GetTicksMsec() / 1000.0;
        bool doubleClick = picked.Id == _lastClickedSquadId && (now - _lastClickTime) < 0.38;
        _lastClickedSquadId = picked.Id;
        _lastClickTime = now;

        if (doubleClick)
        {
            foreach (var sq in sim.Squads.Where(s => s.Side == picked.Side && s.IsCombatEffective && s.Def.Id == picked.Def.Id))
                SelectedIds.Add(sq.Id);
        }
        else if (!SelectedIds.Add(picked.Id) && shiftHeld) SelectedIds.Remove(picked.Id);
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
