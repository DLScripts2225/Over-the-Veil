using OverTheVeil.Battle;
using Xunit;

namespace OverTheVeil.Tests;

public sealed class SoldierGaitTests
{
    // 5. The planted foot must stay where it is while the body passes over it.
    [Theory]
    [InlineData(1.0f)]
    [InlineData(2.6f)]
    [InlineData(4.2f)]
    [InlineData(5.6f)]
    public void PlantedFoot_DoesNotSlide(float speed)
    {
        const float dt = 1f / 240f;
        float step = SoldierGait.StepLengthAt(speed), phase = 0.3f, ground = 0f, slip = 0f;
        for (int i = 0; i < 960; i++)
        {
            float next = phase + SoldierGait.PhaseAdvance(speed * dt, step);
            for (int leg = 0; leg < 2; leg++)
            {
                float a = phase + leg * MathF.PI, b = next + leg * MathF.PI;
                bool planted = MathF.Sin(a) > 0.02f && MathF.Sin(b) > 0.02f;
                if (!planted) continue;
                ground += speed * dt;
                slip += MathF.Abs(speed * dt + SoldierGait.FootOffset(b, step) - SoldierGait.FootOffset(a, step));
            }
            phase = next;
        }
        Assert.True(slip <= 0.10f * ground, $"foot slides {slip:F2} m over {ground:F2} m at {speed} m/s");
        Assert.InRange(speed / step, 1f, 5f); // believable number of steps per second
        Assert.InRange(MathF.Asin(step * 0.5f / SoldierGait.LegLength), 0f, 0.75f); // legs never do the splits
    }

    [Fact]
    public void Shader_UsesTheSameWalkCycle()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        string shader = File.ReadAllText(Path.Combine(dir!.FullName, "Assets", "Shaders", "soldier_anim.gdshaderinc"));
        Assert.Contains("LEG_LENGTH = 0.93", shader);
        Assert.Contains("step_len * (0.5 - 2.0 * p)", shader);
        Assert.Contains("step_len * (t * t * (3.0 - 2.0 * t) - 0.5)", shader);
    }
}
