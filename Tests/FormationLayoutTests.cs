using OverTheVeil.Battle;
using Xunit;

namespace OverTheVeil.Tests;

public class FormationLayoutTests
{
    [Fact]
    public void LayoutIsDeterministicPerRegimentAndDiffersBetweenRegiments()
    {
        var a1 = FormationLayout.Build(28, FormationLayout.Seed("E0_fr_poilu"));
        var a2 = FormationLayout.Build(28, FormationLayout.Seed("E0_fr_poilu"));
        var b = FormationLayout.Build(28, FormationLayout.Seed("E1_fr_poilu"));
        Assert.Equal(a1, a2);
        Assert.NotEqual(a1, b);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    [InlineData(12)]
    [InlineData(28)]
    [InlineData(32)]
    public void SoldiersNeverOverlapAndVariationStaysSubtle(int count)
    {
        var slots = FormationLayout.Build(count, FormationLayout.Seed("squad" + count));
        Assert.Equal(count, slots.Length);
        float minDist = FormationLayout.Spacing(count) * 0.5f;
        for (int i = 0; i < slots.Length; i++)
        {
            var s = slots[i];
            Assert.InRange(s.Yaw, -FormationLayout.MaxYawJitter, FormationLayout.MaxYawJitter);
            Assert.InRange(s.LeanX, -FormationLayout.MaxLean, FormationLayout.MaxLean);
            Assert.InRange(s.HeightScale, 0.94f, 1.05f);
            Assert.InRange(s.Variant, 0, 1);
            for (int j = i + 1; j < slots.Length; j++)
            {
                float dx = s.X - slots[j].X, dz = s.Z - slots[j].Z;
                Assert.True(MathF.Sqrt(dx * dx + dz * dz) > minDist, $"soldiers {i} and {j} too close");
            }
        }
    }

    [Fact]
    public void GridIsBrokenUpAndIdleIsStaggered()
    {
        var slots = FormationLayout.Build(28, FormationLayout.Seed("E2_de_infanterie"));
        // Not all soldiers in the front rank share one Z, and not all face exactly forward.
        Assert.True(slots.Take(FormationLayout.Columns(28)).Select(s => s.Z).Distinct().Count() > 3);
        Assert.Contains(slots, s => MathF.Abs(s.Yaw) > 0.05f);
        // Both stance variants appear.
        Assert.Contains(slots, s => s.Variant == 1);
        Assert.Contains(slots, s => s.Variant == 0);
        // Idle phases are spread out, so the squad does not breathe in unison.
        var roll = slots.Select(s => FormationLayout.Animate(s, 3.7f, false, 0f).Roll).ToArray();
        Assert.True(roll.Max() - roll.Min() > 0.01f);
        Assert.True(slots.Select(s => s.IdlePhase).Distinct().Count() == slots.Length);
    }

    [Fact]
    public void SuppressionMakesSoldiersCrouch()
    {
        var s = FormationLayout.Build(10, 42u)[0];
        var calm = FormationLayout.Animate(s, 1f, false, 0f);
        var pinned = FormationLayout.Animate(s, 1f, false, 1f);
        Assert.True(pinned.Pitch > calm.Pitch);
        Assert.True(pinned.Breath < calm.Breath);
    }

    [Fact]
    public void WalkCycleScalesWithSpeedAndVariesAcrossSoldiers()
    {
        var slots = FormationLayout.Build(12, FormationLayout.Seed("walk_test"));
        var slow = FormationLayout.Animate(slots[0], 1f, 3.2f, 0.2f, 0f);
        var fast = FormationLayout.Animate(slots[0], 1f, 3.2f, 1.0f, 0f);
        Assert.True(fast.Pitch > slow.Pitch);

        var bobs = slots.Select(s => FormationLayout.Animate(s, 1f, 3.2f, 1.0f, 0f).Bob).ToArray();
        Assert.True(bobs.Max() - bobs.Min() > 0.01f);
    }
}
