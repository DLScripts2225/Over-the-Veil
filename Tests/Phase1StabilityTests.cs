using OverTheVeil.Battle;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

[Collection("TerrainStaticState")]
public class Phase1StabilityTests
{
    [Fact]
    public void BattleClock_PausedFreezesTicksAndVisualTime()
    {
        var clock = new BattleClock();
        int ticks = clock.Advance(1f / 60f, 1f, out _);
        Assert.Equal(0, ticks);
        float prevTime = clock.VisualTime;
        float prevAlpha = clock.Alpha;

        int pausedTicks = clock.Advance(0.5f, 0f, out float scaled);
        Assert.Equal(0, pausedTicks);
        Assert.Equal(0f, scaled);
        Assert.Equal(prevTime, clock.VisualTime);
        Assert.Equal(prevAlpha, clock.Alpha);
    }

    [Fact]
    public void BattleClock_FixedTicksAndSpeedScaling()
    {
        var clock1x = new BattleClock();
        int total1x = 0;
        for (int i = 0; i < 60; i++)
        {
            total1x += clock1x.Advance(1f / 60f, 1f, out _);
            Assert.InRange(clock1x.Alpha, 0f, 1f);
        }
        Assert.Equal(30, total1x);

        var clock2x = new BattleClock();
        int total2x = 0;
        for (int i = 0; i < 60; i++)
            total2x += clock2x.Advance(1f / 60f, 2f, out _);
        Assert.Equal(60, total2x);

        // Spiral-of-death cap clamps massive frame hitches.
        var hitchClock = new BattleClock();
        int hitchTicks = hitchClock.Advance(5f, 4f, out _);
        Assert.True(hitchTicks <= BattleClock.MaxTicksPerFrame);
    }

    [Fact]
    public void BattleSim_StepFixed_SnapshotsPreviousStateAndIsDeterministic()
    {
        static BattleSim MakeSim()
        {
            var setup = new BattleSetup(
                "p1_test", "Test", Alliance.Entente, Alliance.CentralPowers,
                new[] { new BattleRegimentSpec("fr_poilu", 20) },
                new[] { new BattleRegimentSpec("de_infanterie", 20) },
                null, BattleSeed: 42);
            return new BattleSim(setup);
        }

        var simA = MakeSim();
        var simB = MakeSim();
        var sqA = simA.Squads.First(s => s.Side == Alliance.Entente);
        var sqB = simB.Squads.First(s => s.Side == Alliance.Entente);

        var goal = new Vec2(sqA.Position.X + 4f, sqA.Position.Z - 12f);
        simA.IssueMove(sqA.Id, goal);
        simB.IssueMove(sqB.Id, goal);

        var beforePos = sqA.Position;
        simA.StepFixed(BattleClock.FixedTick);
        simB.StepFixed(BattleClock.FixedTick);

        Assert.Equal(beforePos.X, sqA.PrevPosition.X, 4);
        Assert.Equal(beforePos.Z, sqA.PrevPosition.Z, 4);
        Assert.NotEqual(sqA.PrevPosition, sqA.Position); // the route may start sideways, toward a trench crossing

        for (int i = 0; i < 40; i++)
        {
            simA.StepFixed(BattleClock.FixedTick);
            simB.StepFixed(BattleClock.FixedTick);
        }

        Assert.Equal(sqA.Position.X, sqB.Position.X, 5);
        Assert.Equal(sqA.Position.Z, sqB.Position.Z, 5);
        Assert.Equal(sqA.Facing.X, sqB.Facing.X, 5);
        Assert.Equal(sqA.Facing.Z, sqB.Facing.Z, 5);
    }

    [Fact]
    public void SoldierMotionFeedback_SubsetsRecoilAndFlinchAndFreezesOnPause()
    {
        var fb = new SoldierMotionFeedback("Entente_0", 24);
        Span<int> picked = stackalloc int[4];
        int n = fb.PickFiringIndices(24, 4, picked);
        Assert.Equal(4, n);
        for (int i = 0; i < n; i++) fb.TriggerRecoil(picked[i], 0.20f);

        int recoiling = 0;
        for (int i = 0; i < 24; i++)
            if (fb.GetRecoil01(i) > 0f) recoiling++;
        Assert.Equal(4, recoiling);

        fb.TriggerDamageFlinches(24, 0.08f, 0.22f);
        int flinching = 0;
        for (int i = 0; i < 24; i++)
            if (fb.GetFlinch01(i) > 0f) flinching++;
        Assert.InRange(flinching, 1, 3);

        // Pausing (simDt == 0) leaves all timers untouched.
        float r0 = fb.GetRecoil01(picked[0]);
        fb.Step(0f);
        Assert.Equal(r0, fb.GetRecoil01(picked[0]), 5);

        // Next firing volley picks different soldiers while the first 4 are mid-recoil.
        Span<int> picked2 = stackalloc int[4];
        int n2 = fb.PickFiringIndices(24, 4, picked2);
        Assert.Equal(4, n2);
        for (int i = 0; i < n2; i++)
            for (int j = 0; j < n; j++)
                Assert.NotEqual(picked[j], picked2[i]);

        // Deterministic per squad ID.
        var fbCopy = new SoldierMotionFeedback("Entente_0", 24);
        Span<int> copyPicked = stackalloc int[4];
        Assert.Equal(4, fbCopy.PickFiringIndices(24, 4, copyPicked));
        for (int i = 0; i < 4; i++) Assert.Equal(picked[i], copyPicked[i]);
    }

    [Fact]
    public void BadgeStackSolver_PreventsOrderSwapEasesOffsetsAndHysteresisLod()
    {
        var solver = new BadgeStackSolver();
        var outList = new List<BadgePlacement>();

        // Initial clear order: sq_a above sq_b.
        var inputs = new List<BadgeInput>
        {
            new("sq_a", 500f, 300f, 102f, 24f, 45f, false),
            new("sq_b", 500f, 304f, 102f, 24f, 45f, false),
        };
        solver.Solve(inputs, 1f / 60f, outList);
        Assert.Equal("sq_a", outList[0].Id);
        Assert.Equal("sq_b", outList[1].Id);
        Assert.True(outList[0].Y < outList[1].Y);

        // Oscillate ±3px around equal AnchorY across 60 frames: order must never swap.
        for (int f = 0; f < 60; f++)
        {
            float wob = (f % 2 == 0) ? 3f : -3f;
            inputs[0] = new("sq_a", 500f, 302f + wob, 102f, 24f, 45f, false);
            inputs[1] = new("sq_b", 500f, 302f - wob, 102f, 24f, 45f, false);
            solver.Solve(inputs, 1f / 60f, outList);
            Assert.Equal("sq_a", outList[0].Id);
            Assert.Equal("sq_b", outList[1].Id);
            Assert.True(outList[0].Y < outList[1].Y);
        }

        // Offset easing: sudden addition of a third overlapping badge eases smoothly instead of snapping.
        inputs.Add(new("sq_c", 500f, 302f, 102f, 24f, 45f, false));
        float prevAy = outList[0].Y;
        solver.Solve(inputs, 1f / 60f, outList);
        float firstStepAy = outList.First(p => p.Id == "sq_a").Y;
        solver.Solve(inputs, 0.5f, outList);
        float settledAy = outList.First(p => p.Id == "sq_a").Y;
        Assert.True(MathF.Abs(firstStepAy - prevAy) < MathF.Abs(settledAy - prevAy));

        // LOD hysteresis prevents flicker around 34m and 76m.
        Assert.Equal(0, solver.ResolveLod("lod_sq", 33f));
        Assert.Equal(0, solver.ResolveLod("lod_sq", 35f)); // stays 0 inside [32, 36]
        Assert.Equal(1, solver.ResolveLod("lod_sq", 37f)); // flips to 1 past 36
        Assert.Equal(1, solver.ResolveLod("lod_sq", 33f)); // stays 1 inside [32, 36]
        Assert.Equal(0, solver.ResolveLod("lod_sq", 31f)); // flips back to 0 below 32

        Assert.Equal(1, solver.ResolveLod("lod_sq", 77f)); // stays 1 inside [74, 78]
        Assert.Equal(2, solver.ResolveLod("lod_sq", 79f)); // flips to 2 past 78
        Assert.Equal(2, solver.ResolveLod("lod_sq", 75f)); // stays 2 inside [74, 78]
        Assert.Equal(1, solver.ResolveLod("lod_sq", 73f)); // flips back to 1 below 74
    }
}
