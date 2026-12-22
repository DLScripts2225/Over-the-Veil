using Godot;
using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>
/// Handles right-click tactical unit orders: move, formation width/facing drag,
/// friendly trench garrisoning, "Over the Top" assault onto enemy trenches/No Man's Land,
/// focus fire on enemy squads, and squad stance commands.
/// </summary>
public sealed class UnitController
{
    public void IssueRightClickOrder(
        BattleSim sim,
        Alliance playerSide,
        Camera3D camera,
        Vector2 screenPos,
        IReadOnlyCollection<string> selectedIds)
    {
        if (selectedIds.Count == 0) return;

        // 1. Check enemy squad under cursor (screen-space or ground proximity)
        var enemies = sim.Squads.Where(s => s.Side != playerSide && s.IsAlive).ToList();
        var enemy = TerrainRaycaster.PickSquadScreenOrWorld(camera, screenPos, enemies, 42f);
        var hit = TerrainRaycaster.RayGround(camera, screenPos);

        if (enemy is null && hit.HasValue)
        {
            enemy = enemies
                .Where(s => s.Position.DistanceTo(hit.Value) < 5.5f)
                .OrderBy(s => s.Position.DistanceTo(hit.Value))
                .FirstOrDefault();
        }

                if (enemy is not null)
        {
            foreach (var id in selectedIds)
                sim.IssueAttack(id, enemy.Id);
            return;
        }

        if (!hit.HasValue) return;

        // 2. Check trench segment under cursor
        var trench = sim.Trenches
            .Where(t => !t.IsDestroyed && MathF.Abs(t.Center.X - hit.Value.X) <= t.HalfWidth && MathF.Abs(t.Center.Z - hit.Value.Z) < 2.8f)
            .OrderBy(t => t.IsPillbox ? 0 : 1)
            .FirstOrDefault();

        if (trench is not null)
        {
            if (trench.Side == playerSide)
                sim.IssueGarrisonGroup(selectedIds, trench);
            else
            {
                // Enemy trench: Over the Top assault! Single squad keeps exact spot; group spreads via SlotPlanner.
                if (selectedIds.Count == 1)
                {
                    // An empty enemy pillbox is stormed up to its walls.
                    float shortOf = trench.IsPillbox ? 5f : 0f;
                    sim.IssueAssault(selectedIds.First(), trench.Center + new Vec2(0f, playerSide == Alliance.Entente ? -shortOf : shortOf));
                }
                else
                {
                    var facing = playerSide == Alliance.Entente ? new Vec2(0f, 1f) : new Vec2(0f, -1f);
                    string groupKey = $"assault_{trench.Id}";
                    sim.SlotPlanner.ReleaseGroup(groupKey);
                    foreach (var id in selectedIds)
                    {
                        var sq = sim.GetSquad(id);
                        if (sq is null) continue;
                        var spot = sim.SlotPlanner.ReserveSpot(id, trench.Center, facing, sq.FootprintHalfWidth, sq.FootprintHalfDepth, sim, groupKey);
                        sim.IssueAssault(id, spot, keepSlotReservation: true);
                    }
                }
            }
            return;
        }

        // 3. Open terrain move: single squad keeps exact clicked destination; group spreads via SlotPlanner.
        if (selectedIds.Count == 1)
        {
            sim.IssueMove(selectedIds.First(), hit.Value);
        }
        else
        {
            var facing = playerSide == Alliance.Entente ? new Vec2(0f, 1f) : new Vec2(0f, -1f);
            string groupKey = $"move_{(int)MathF.Round(hit.Value.X)}_{(int)MathF.Round(hit.Value.Z)}";
            sim.SlotPlanner.ReleaseGroup(groupKey);
            foreach (var id in selectedIds)
            {
                var sq = sim.GetSquad(id);
                if (sq is null) continue;
                var spot = sim.SlotPlanner.ReserveSpot(id, hit.Value, facing, sq.FootprintHalfWidth, sq.FootprintHalfDepth, sim, groupKey);
                sim.IssueMove(id, spot, keepSlotReservation: true);
            }
        }
    }

    public static float ComputeFormationSpacing(float dragLength, int count) =>
        Math.Clamp(dragLength / Math.Max(1, count), 5.5f, 11f);

    public void IssueFormationDrag(
        BattleSim sim,
        IReadOnlyCollection<string> selectedIds,
        Vec2 startGround,
        Vec2 endGround)
    {
        if (selectedIds.Count == 0) return;
        var delta = endGround - startGround;
        if (delta.Length <= 1.2f) return;

        var facing = delta.Normalized();
        var right = new Vec2(facing.Z, -facing.X);
        float spacing = ComputeFormationSpacing(delta.Length, selectedIds.Count);
        int i = 0;
        foreach (var id in selectedIds)
        {
            float offset = (i++ - (selectedIds.Count - 1) * 0.5f) * spacing;
            sim.IssueMove(id, startGround + right * offset, facing);
        }
    }

    public void ApplyStance(BattleSim sim, IReadOnlyCollection<string> selectedIds, UnitStance stance)
    {
        foreach (var id in selectedIds)
            sim.IssueStance(id, stance);
    }

    public void IssueOverTheTop(BattleSim sim, Alliance playerSide, IReadOnlyCollection<string> selectedIds)
    {
        float targetZ = playerSide == Alliance.Entente ? 15f : -15f;
        foreach (var id in selectedIds)
        {
            var sq = sim.GetSquad(id);
            if (sq is null) continue;
            sim.IssueAssault(id, new Vec2(sq.Position.X, targetZ));
        }
    }
}
