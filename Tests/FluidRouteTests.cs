using OverTheVeil.Battle;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

/// <summary>Routes through trenches and wire, for every kind of order.</summary>
public sealed partial class FluidMovementTests
{
    private static float WireZ(TrenchLine line, float x) => line.CenterZ(x) + line.FrontDir * 5.6f;

    /// <summary>Walks one squad and records where it crossed trench walls and wire outside the proper places.</summary>
    private static (int WallCrossings, int WireCrossings) Follow(BattleSim sim, SquadState s, float seconds, Action? eachTick = null)
    {
        int walls = 0, wire = 0;
        var region = sim.Layout.FireLines.Select(l => SoldierGround.Region(l, s.Position.X, s.Position.Z)).ToArray();
        for (int t = 0; t < seconds * 30; t++)
        {
            eachTick?.Invoke();
            sim.StepFixed(BattleClock.FixedTick);
            for (int i = 0; i < region.Length; i++)
            {
                var line = sim.Layout.FireLines[i];
                int now = SoldierGround.Region(line, s.Position.X, s.Position.Z);
                if (now != region[i] && !line.Crossings.Any(c => c.Side == 0 && MathF.Abs(c.X - s.Position.X) < c.HalfWidth + 0.6f)) walls++;
                region[i] = now;
                float before = s.PrevPosition.Z - WireZ(line, s.PrevPosition.X), after = s.Position.Z - WireZ(line, s.Position.X);
                if (before * after < 0f && sim.Layout.IsInWire(s.Position.X, s.Position.Z)) wire++;
            }
        }
        return (walls, wire);
    }

    // 7. An attack uses gaps and crossings like any other move, and follows a target that moves.
    [Fact]
    public void AttackOrder_UsesGapsAndCrossings_AndFollowsTheTarget()
    {
        foreach (int seed in MapSeeds)
        {
            var sim = MakeSim(seed, "fr_templars"); // short range, so they have to walk nearly all the way
            var s = Attackers(sim)[0];
            var enemy = sim.Squads.First(q => q.Side != s.Side);
            // A gap a short way off the straight line: worth the detour.
            float gapX = sim.Layout.WireGaps.Where(g => g.Z > 0f && g.Z < 18f).MinBy(g => MathF.Abs(g.X)).X;
            s.Position = s.PrevPosition = new Vec2(gapX + 7f, -2f);
            enemy.Position = enemy.PrevPosition = new Vec2(gapX + 7f, 30f);
            sim.IssueAttack(s.Id, enemy.Id);
            int tick = 0;
            var (walls, wire) = Follow(sim, s, 28f, () =>
            {
                s.Suppression = 0f;
                s.Morale = s.Def.Morale;
                if (tick++ == 150) enemy.Position = enemy.PrevPosition = new Vec2(gapX - 14f, 30f);
            });
            float dist = s.Position.DistanceTo(enemy.Position);
            _out.WriteLine($"METRIC attack seed={seed}: {walls} wall crossings, {wire} wire crossings, ends {dist:F1} m from its target");
            Assert.Equal(0, walls);
            Assert.Equal(0, wire);
            Assert.True(dist < s.Def.Range, $"seed {seed}: stopped {dist:F1} m short");
        }
    }

    // 7. Routed squads run for the rear through the same places.
    [Fact]
    public void RoutedSquad_FleesThroughCrossings()
    {
        var sim = MakeSim(1916, "fr_poilu", "fr_poilu"); // the second squad keeps the battle going
        var s = Attackers(sim)[0];
        s.Position = s.PrevPosition = new Vec2(-10f, -5f);
        s.IsRouted = true;
        var (walls, _) = Follow(sim, s, 20f, () => { s.IsRouted = true; s.Morale = 0f; });
        Assert.Equal(0, walls);
        Assert.True(s.Position.Z < -33f, $"only got back to z = {s.Position.Z:F1}");
    }

    // 8. Every fire trench has ramps a man can walk, with no wall in the way.
    [Fact]
    public void TrenchCrossings_AreOpenAndWalkable()
    {
        foreach (int seed in MapSeeds)
        {
            var sim = MakeSim(seed, "fr_poilu");
            foreach (var line in sim.Layout.FireLines)
            {
                var ramps = line.Crossings.Where(c => c.IsRamp).ToList();
                Assert.True(ramps.Count >= 6, $"seed {seed}: only {ramps.Count} crossings");
                foreach (var c in ramps)
                    foreach (int side in new[] { -1, 1 })
                    {
                        Assert.True(line.IsOpenAt(c.X, side));
                        float rise = TerrainField.SampleHeight(c.X, c.Z + side * 2.7f) - TerrainField.SampleHeight(c.X, c.Z + side * 0.7f);
                        Assert.True(rise < 1.9f, $"seed {seed}: ramp at {c.X:F1} climbs {rise:F2} m in 2 m");
                    }
            }
        }
    }
}
