using OverTheVeil.Battle;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

[Collection("TerrainStaticState")]
public sealed class Phase2MovementTests
{
    private static BattleSim MakeEmptyBattle(int atkCount, int seed = 1916, string terrain = "plains")
    {
        var atk = new BattleRegimentSpec[atkCount];
        for (int i = 0; i < atkCount; i++) atk[i] = new("fr_poilu", 28);
        var def = new BattleRegimentSpec[] { new("de_infanterie", 28) };
        var setup = new BattleSetup(
            "verdun", "Verdun", Alliance.Entente, Alliance.CentralPowers,
            atk, def, null,
            PlayerSide: Alliance.Entente,
            TerrainType: terrain,
            AttackerMunitions: 0,
            DefenderMunitions: 0,
            DefenderFortLevel: 0,
            DefenderEntrenched: false,
            BattleSeed: seed);
        var sim = new BattleSim(setup);
        sim.AiOverride = (_, _) => { };
        // Move lone defender out of firing range so movement tests measure pure navigation/separation.
        var enemy = sim.Squads.First(s => s.Side == Alliance.CentralPowers);
        enemy.Position = new Vec2(50f, 40f);
        enemy.TargetPos = enemy.Position;
        enemy.Order = OrderKind.Hold;
        return sim;
    }

    [Fact]
    public void SevenSquadsOrderedToOneSector_SettleWithoutOverlappingFootprints_AndStop()
    {
        var sim = MakeEmptyBattle(7, seed: 2026);
        var goal = new Vec2(0f, 0f);
        var facing = new Vec2(0f, 1f);
        var atkSquads = sim.Squads.Where(s => s.Side == Alliance.Entente).ToList();

        for (int i = 0; i < atkSquads.Count; i++)
        {
            var s = atkSquads[i];
            s.Position = new Vec2((i - 3) * 10f, -24f);
            var spot = sim.SlotPlanner.ReserveSpot(s.Id, goal, facing, s.FootprintHalfWidth, s.FootprintHalfDepth, sim, "sector_0");
            sim.IssueMove(s.Id, spot, keepSlotReservation: true);
        }

        // Advance up to 30 s at 30 Hz fixed ticks.
        for (int t = 0; t < 900; t++)
            sim.StepFixed(BattleClock.FixedTick);

        // Snapshot positions and step 0.5 s more to verify settled squads stopped moving.
        var snap = atkSquads.ToDictionary(s => s.Id, s => s.Position);
        for (int t = 0; t < 15; t++)
            sim.StepFixed(BattleClock.FixedTick);

        for (int i = 0; i < atkSquads.Count; i++)
        {
            var a = atkSquads[i];
            Assert.True(a.CurrentSpeed < 0.10f, $"{a.Id} still moving at {a.CurrentSpeed:F3} m/s");
            Assert.True(a.Position.DistanceTo(snap[a.Id]) < 0.05f, $"{a.Id} drifted {a.Position.DistanceTo(snap[a.Id]):F3} m after settling");

            for (int j = i + 1; j < atkSquads.Count; j++)
            {
                var b = atkSquads[j];
                Vec2 delta = a.Position - b.Position;
                float dist = delta.Length;
                Vec2 dir = dist > 1e-4f ? delta * (1f / dist) : new Vec2(1f, 0f);
                float minRequired = BattleSim.RequiredPairSeparation(a, b, dir, gap: 0.0f);
                Assert.True(dist >= minRequired - 0.15f,
                    $"Footprints overlap: {a.Id} & {b.Id} dist={dist:F2}m < required={minRequired:F2}m");
            }
        }
    }

    [Fact]
    public void SquadOrderedAcrossPillboxAndWireBelt_AvoidsPillboxAndUsesGap()
    {
        // Use a seed that generates FortifiedRedoubt (with pillboxes).
        int fortifiedSeed = 0;
        BattlefieldLayout? check = null;
        for (int s = 1; s < 20; s++)
        {
            var l = BattlefieldLayout.Generate(s, "verdun", "plains", defenderFortLevel: 1);
            if (l.Archetype == BattlefieldArchetype.FortifiedRedoubt && l.Structures.Length > 0)
            {
                fortifiedSeed = s;
                check = l;
                break;
            }
        }
        Assert.NotNull(check);

        var sim = MakeEmptyBattle(1, seed: fortifiedSeed);
        var sq = sim.Squads[0];
        var pb = sim.Layout.Structures[0];
        // Start on one side of the pillbox and order straight across it.
        sq.Position = new Vec2(pb.X, pb.Z - 12f);
        sq.PrevPosition = sq.Position;
        var goal = new Vec2(pb.X, pb.Z + 12f);
        sim.IssueMove(sq.Id, goal);

        float minPillboxDist = float.MaxValue;
        bool passedNearGap = false;
        for (int t = 0; t < 1200; t++)
        {
            sim.StepFixed(BattleClock.FixedTick);
            float dPb = sq.Position.DistanceTo(new Vec2(pb.X, pb.Z));
            minPillboxDist = MathF.Min(minPillboxDist, dPb);
            foreach (var g in sim.Layout.WireGaps)
            {
                if (MathF.Abs(sq.Position.X - g.X) <= g.HalfWidth + 1.0f && MathF.Abs(sq.Position.Z - g.Z) <= 3.0f)
                    passedNearGap = true;
            }
            if (sq.Position.DistanceTo(goal) < 1.0f && sq.Order == OrderKind.Hold) break;
        }

        Assert.True(sq.Position.DistanceTo(goal) < 2.0f, $"Squad did not reach goal; dist={sq.Position.DistanceTo(goal):F2}m");
        float pbSolidRadius = MathF.Max(pb.Width, pb.Depth) * 0.5f;
        Assert.True(minPillboxDist > pbSolidRadius, $"Squad entered pillbox: minDist={minPillboxDist:F2}m <= solidR={pbSolidRadius:F2}m");
        // Straight across at the pillbox would cut the wire unless a gap happens to lie there, so it must have used one.
        bool crossedWire = sim.Layout.FireLines.Any(l =>
        {
            float startWire = l.CenterZ(pb.X) + l.FrontDir * 5.6f;
            return (pb.Z - 12f < startWire) != (goal.Z < startWire);
        });
        Assert.True(!crossedWire || passedNearGap, "Squad cut through the wire instead of using a gap");

        // Also explicitly verify BattlePathfinder inserts a wire-gap waypoint when crossing a fire line wire belt.
        var line = sim.Layout.FireLines[1];
        var sampleGap = sim.Layout.WireGaps.First(g => MathF.Abs(g.Z - (line.CenterZ(g.X) + line.FrontDir * 5.6f)) < 3.5f);
        float blockedX = sampleGap.X + sampleGap.HalfWidth + 4.5f;
        var wps = new List<Vec2>();
        BattlePathfinder.PlanPath(
            new Vec2(blockedX, sampleGap.Z - 7f),
            new Vec2(blockedX, sampleGap.Z + 7f),
            sq, sim.Layout, wps);
        Assert.Contains(wps, p => MathF.Abs(p.X - sampleGap.X) <= sampleGap.HalfWidth + 0.5f);
    }

    [Fact]
    public void GarrisonOrder_NotInTrenchWhileWalking_TrueOnArrival()
    {
        var sim = MakeEmptyBattle(1, seed: 1916);
        var sq = sim.Squads[0];
        var tr = sim.Trenches.First(t => t.Side == Alliance.Entente && t.OccupantSquadId is null);
        sq.Position = new Vec2(tr.Center.X, tr.Center.Z - 14f);
        sq.PrevPosition = sq.Position;

        sim.IssueGarrison(sq.Id, tr.Id);
        Assert.True(sq.HasGarrisonOrder);
        Assert.False(sq.IsInTrench, "Squad must not be marked IsInTrench immediately upon order from 14m away.");

        sim.StepFixed(BattleClock.FixedTick);
        Assert.False(sq.IsInTrench, "Squad must still be walking after 1 tick.");
        Assert.True(sq.CurrentSpeed > 0.1f, "Squad should be moving toward trench.");

        for (int t = 0; t < 450 && !sq.IsInTrench; t++)
            sim.StepFixed(BattleClock.FixedTick);

        Assert.True(sq.IsInTrench, "Squad must become IsInTrench upon reaching trench.");
    }

    [Fact]
    public void Determinism_SameSeedAndOrders_ProduceIdenticalPositions()
    {
        static List<Vec2> Run(int seed)
        {
            var sim = MakeEmptyBattle(4, seed: seed);
            var atk = sim.Squads.Where(s => s.Side == Alliance.Entente).ToList();
            for (int i = 0; i < atk.Count; i++)
            {
                var spot = sim.SlotPlanner.ReserveSpot(atk[i].Id, new Vec2(0f, 4f), new Vec2(0f, 1f),
                    atk[i].FootprintHalfWidth, atk[i].FootprintHalfDepth, sim, "det");
                sim.IssueMove(atk[i].Id, spot, keepSlotReservation: true);
            }
            for (int t = 0; t < 240; t++) sim.StepFixed(BattleClock.FixedTick);
            return atk.Select(s => s.Position).ToList();
        }

        var a = Run(1917);
        var b = Run(1917);
        for (int i = 0; i < a.Count; i++)
        {
            Assert.Equal(a[i].X, b[i].X, 5);
            Assert.Equal(a[i].Z, b[i].Z, 5);
        }
    }
}
