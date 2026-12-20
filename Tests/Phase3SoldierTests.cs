using OverTheVeil.Battle;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

[Collection("TerrainStaticState")]
public sealed class Phase3SoldierTests
{
    [Fact]
    public void GarrisonedSoldiers_SettleStrictlyInsideZigzagTrenchFloorWidth()
    {
        var layout = BattlefieldLayout.Generate(1916, "verdun", "plains", defenderFortLevel: 1);
        TerrainField.ApplyLayout(layout);
        var g = layout.Garrisons.First(x => x.Side == Alliance.CentralPowers && MathF.Abs(x.Center.Z) < 20f);
        var seg = new TrenchSegment(g.Id, g.Side, g.Center, g.HalfWidth);
        var fireLine = FormationLayout.FindFireLineFor(seg, layout.FireLines);
        Assert.NotNull(fireLine);

        uint seed = FormationLayout.Seed("cp_garrison_test");
        var worldSlots = FormationLayout.BuildTrenchSlotsOnLine(28, seed, seg, fireLine, 2);
        var openSlots = FormationLayout.Build(28, seed, 2);
        var loco = new SoldierLocomotion("cp_garrison_test", 28, g.Center.X, g.Center.Z, MathF.PI, openSlots);
        loco.UpdateWorldTargets(worldSlots, forceReassign: true);

        for (int t = 0; t < 240; t++)
            loco.Step(BattleClock.FixedTick, 4.2f, squadMoving: true, isCrouched: true, isAiming: false, null, (x, z) => TerrainField.SampleHeight(x, z));

        for (int i = 0; i < loco.Capacity; i++)
        {
            var sol = loco.Soldiers[i];
            float centerZ = fireLine!.CenterZ(sol.WorldX);
            float distFromCenter = MathF.Abs(sol.WorldZ - centerZ);
            Assert.True(distFromCenter <= TrenchLines.FloorHalfWidth,
                $"Soldier {i} at ({sol.WorldX:F2}, {sol.WorldZ:F2}) is {distFromCenter:F2}m from trench centreline (floor half-width {TrenchLines.FloorHalfWidth:F2}m)");
        }
    }

    [Fact]
    public void NoSoldierExceedsMaxSpeed_AcrossFormationChangesAndCasualties()
    {
        uint seed = FormationLayout.Seed("speed_clamp_test");
        var openSlots = FormationLayout.Build(28, seed, 2);
        var colSlots = FormationLayout.BuildColumn(28, seed, 2);
        var loco = new SoldierLocomotion("speed_clamp_test", 28, 0f, 0f, 0f, openSlots);
        float baseMaxSpeed = 4.2f;
        float dt = BattleClock.FixedTick;

        // Track maximum displacement in every tick across open move, column switch, 180° turn, and deaths.
        void CheckStep(bool moving, float x, float z, float yaw, FormationMode mode, SoldierSlot[] slots)
        {
            loco.UpdateLocalTargets(mode, x, z, yaw, slots);
            var prev = loco.Soldiers.Select(s => (s.WorldX, s.WorldZ, s.Alive, s.PaceScale)).ToArray();
            loco.Step(dt, baseMaxSpeed, moving, false, false, null, (_, _) => 0f);
            for (int i = 0; i < loco.Capacity; i++)
            {
                if (!loco.Soldiers[i].Alive || !prev[i].Alive) continue;
                float dx = loco.Soldiers[i].WorldX - prev[i].WorldX;
                float dz = loco.Soldiers[i].WorldZ - prev[i].WorldZ;
                float speed = MathF.Sqrt(dx * dx + dz * dz) / dt;
                float allowed = baseMaxSpeed * prev[i].PaceScale + 0.02f;
                Assert.True(speed <= allowed, $"Soldier {i} exceeded max speed: {speed:F3} > {allowed:F3}");
            }
        }

        for (int t = 0; t < 40; t++) CheckStep(true, 0f, t * 0.1f, 0f, FormationMode.OpenLine, openSlots);
        // Switch abruptly to narrow column while turning 120°
        for (int t = 0; t < 40; t++) CheckStep(true, 0f, 4f + t * 0.1f, 2.1f, FormationMode.NarrowColumn, colSlots);
        // Kill 8 men and force gap-closing back into open line
        loco.SyncAliveCount(20, MathF.Sin(2.1f), MathF.Cos(2.1f));
        loco.UpdateLocalTargets(FormationMode.OpenLine, 2f, 8f, 0f, openSlots, forceReassign: true);
        for (int t = 0; t < 60; t++) CheckStep(true, 2f, 8f, 0f, FormationMode.OpenLine, openSlots);
    }

    [Fact]
    public void SpatialGrid_SeparatesOverlappingSoldiersAcrossSquads()
    {
        var grid = new SoldierSpatialGrid();
        var sA = FormationLayout.Build(6, FormationLayout.Seed("a"), 2);
        var sB = FormationLayout.Build(6, FormationLayout.Seed("b"), 2);
        var locoA = new SoldierLocomotion("a", 6, 0f, 0f, 0f, sA, personalRadius: 0.36f);
        var locoB = new SoldierLocomotion("b", 6, 0.1f, 0.1f, 0f, sB, personalRadius: 0.36f);

        for (int t = 0; t < 90; t++)
        {
            grid.Clear();
            locoA.RegisterInGrid(grid);
            locoB.RegisterInGrid(grid);
            locoA.Step(BattleClock.FixedTick, 3.0f, false, false, false, grid, (_, _) => 0f);
            locoB.Step(BattleClock.FixedTick, 3.0f, false, false, false, grid, (_, _) => 0f);
        }

        // Verify grid actually pushed soldiers apart from near-zero initial overlap.
        int separated = 0;
        for (int i = 0; i < 6; i++)
        {
            float d = MathF.Sqrt(
                MathF.Pow(locoA.Soldiers[i].WorldX - locoB.Soldiers[i].WorldX, 2) +
                MathF.Pow(locoA.Soldiers[i].WorldZ - locoB.Soldiers[i].WorldZ, 2));
            if (d >= 0.40f) separated++;
        }
        Assert.True(separated >= 4, $"Expected spatial grid to separate overlapping cross-squad soldiers, separated={separated}/6");
    }

    [Fact]
    public void Casualties_SpreadBeyondRearRank_AndStridePhaseMatchesDistance()
    {
        uint seed = FormationLayout.Seed("casualty_test");
        var slots = FormationLayout.Build(28, seed, 2);
        var loco = new SoldierLocomotion("casualty_test", 28, 0f, 0f, 0f, slots);
        var died = new List<int>();
        loco.SyncAliveCount(20, 0f, 1f, died);

        Assert.Equal(8, died.Count);
        // Should NOT simply be indices 20..27 (rear rank).
        Assert.Contains(died, idx => idx < 20);

        // Verify StridePhase scales strictly with distance moved.
        float startX = loco.Soldiers[10].WorldX, startZ = loco.Soldiers[10].WorldZ;
        float startPhase = loco.Soldiers[10].StridePhase;
        loco.UpdateLocalTargets(FormationMode.OpenLine, 0f, 10f, 0f, slots);
        float totalDist = 0f, expectedPhaseDelta = 0f;
        float px = startX, pz = startZ;
        for (int t = 0; t < 45; t++)
        {
            loco.Step(BattleClock.FixedTick, 3.8f, true, false, false, null, (_, _) => 0f);
            float nx = loco.Soldiers[10].WorldX, nz = loco.Soldiers[10].WorldZ;
            float moved = MathF.Sqrt((nx - px) * (nx - px) + (nz - pz) * (nz - pz));
            totalDist += moved;
            expectedPhaseDelta += SoldierGait.PhaseAdvance(moved, loco.Soldiers[10].StepLength); // one step per step length
            px = nx; pz = nz;
        }
        float actualPhaseDelta = loco.Soldiers[10].StridePhase - startPhase;
        Assert.True(totalDist > 1.0f);
        Assert.Equal(expectedPhaseDelta, actualPhaseDelta, precision: 3);
    }

    [Fact]
    public void Determinism_IdenticalSoldierStatesAcrossRuns()
    {
        static IndividualSoldier[] Run()
        {
            uint seed = FormationLayout.Seed("det_sol");
            var slots = FormationLayout.Build(16, seed, 2);
            var loco = new SoldierLocomotion("det_sol", 16, 0f, 0f, 0.2f, slots);
            loco.UpdateLocalTargets(FormationMode.OpenLine, 4f, 6f, 0.8f, slots);
            for (int t = 0; t < 60; t++)
                loco.Step(BattleClock.FixedTick, 3.6f, true, false, false, null, (_, _) => 0f);
            return loco.Soldiers;
        }

        var a = Run();
        var b = Run();
        for (int i = 0; i < a.Length; i++)
        {
            Assert.Equal(a[i].WorldX, b[i].WorldX, 5);
            Assert.Equal(a[i].WorldZ, b[i].WorldZ, 5);
            Assert.Equal(a[i].StridePhase, b[i].StridePhase, 5);
        }
    }
}
