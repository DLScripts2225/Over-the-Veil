using OverTheVeil.Battle;
using OverTheVeil.Core;
using Xunit;
using Xunit.Abstractions;

namespace OverTheVeil.Tests;

/// <summary>Measures the movement problems listed in docs/archive/fluid_movement_handoff.md.</summary>
[Collection("TerrainStaticState")]
public sealed partial class FluidMovementTests
{
    private readonly ITestOutputHelper _out;
    public FluidMovementTests(ITestOutputHelper output) => _out = output;

    internal static BattleSim MakeSim(int seed, params string[] attackers)
    {
        var sim = new BattleSim(new BattleSetup(
            "verdun", "Verdun", Alliance.Entente, Alliance.CentralPowers,
            attackers.Select(id => new BattleRegimentSpec(id, UnitRoster.Get(id).ModelCount)).ToArray(),
            new BattleRegimentSpec[] { new("de_infanterie", 28) }, null,
            PlayerSide: Alliance.Entente, TerrainType: "plains", AttackerMunitions: 0, DefenderMunitions: 0, BattleSeed: seed));
        sim.AiOverride = (_, _) => { };
        var enemy = sim.Squads.First(s => s.Side == Alliance.CentralPowers);
        foreach (var tr in sim.Trenches) if (tr.OccupantSquadId == enemy.Id) tr.OccupantSquadId = null;
        enemy.GarrisonTrenchId = null;
        enemy.IsGarrisoned = false;
        enemy.Position = enemy.PrevPosition = enemy.TargetPos = new Vec2(54f, 44f); // out of everyone's range
        enemy.Order = OrderKind.Hold;
        return sim;
    }

    internal static List<SquadState> Attackers(BattleSim sim) => sim.Squads.Where(s => s.Side == Alliance.Entente).ToList();

    private static float AngleBetween(float a, float b) => MathF.Abs(MathF.Atan2(MathF.Sin(a - b), MathF.Cos(a - b)));

    // 1. Settled men do not move or turn.
    [Theory]
    [InlineData(30, true)]
    [InlineData(60, true)]
    [InlineData(30, false)]
    [InlineData(60, false)]
    public void SettledSoldiers_NeitherDriftNorTurn(int fps, bool inTrench)
    {
        var sim = MakeSim(1916, "fr_poilu", "fr_chasseurs");
        var probe = new FluidProbe(sim, fps);
        var squads = Attackers(sim);
        var trenches = sim.Trenches.Where(t => t.Side == Alliance.Entente && t.Center.Z > -22f).ToList();
        for (int i = 0; i < squads.Count; i++)
        {
            if (inTrench) sim.IssueGarrison(squads[i].Id, trenches[i].Id);
            else sim.IssueMove(squads[i].Id, new Vec2(-12f + i * 24f, -21.5f));
        }
        probe.Run(25f);

        const float seconds = 5f;
        var prev = squads.Select(probe.Men).ToArray();
        float turned = 0f, moved = 0f;
        int fast = 0, samples = 0;
        probe.Run(seconds, () =>
        {
            for (int q = 0; q < squads.Count; q++)
            {
                var now = probe.Men(squads[q]);
                for (int i = 0; i < now.Length; i++)
                {
                    float step = MathF.Sqrt(MathF.Pow(now[i].X - prev[q][i].X, 2) + MathF.Pow(now[i].Z - prev[q][i].Z, 2));
                    moved += step;
                    turned += AngleBetween(now[i].Heading, prev[q][i].Heading);
                    if (step * fps > 0.25f) fast++;
                    samples++;
                }
                prev[q] = now;
            }
        });
        float manSeconds = samples / (float)fps;
        float degrees = turned * 180f / MathF.PI / manSeconds, drift = moved / manSeconds;
        _out.WriteLine($"METRIC settled fps={fps} trench={inTrench}: turn {degrees:F1} deg/man/s, drift {drift:F3} m/s, fast {100f * fast / samples:F1}%");
        Assert.True(degrees < 1f, $"settled men turn {degrees:F1} degrees per second");
        Assert.True(drift < 0.01f, $"settled men drift {drift:F3} m/s");
        Assert.Equal(0, fast);
    }

    // Men lying or kneeling under fire do not get up to take a dead man's place.
    [Fact]
    public void Casualties_MenGoneToGroundKeepTheirPlaces()
    {
        var sim = MakeSim(1916, "fr_poilu");
        var probe = new FluidProbe(sim, 30);
        var squad = Attackers(sim)[0];
        squad.Position = squad.PrevPosition = squad.TargetPos = new Vec2(8f, -22f);
        probe.Run(8f);
        Assert.True(squad.IsGoneToGround);
        squad.AliveModels -= 12;
        probe.Run(1f);
        var before = probe.Men(squad).Where(m => m.Alive).Select(m => m.Slot).ToList();
        probe.Run(8f);
        Assert.Equal(before, probe.Men(squad).Where(m => m.Alive).Select(m => m.Slot).ToList());
    }

    // 6. Front-rank places are refilled after casualties.
    [Fact]
    public void Casualties_FrontRankClosesUp()
    {
        var sim = MakeSim(1916, "fr_poilu");
        var probe = new FluidProbe(sim, 30);
        var squad = Attackers(sim)[0];
        squad.Position = squad.PrevPosition = squad.TargetPos = new Vec2(8f, -22f);
        squad.Stance = UnitStance.Charge; // on their feet: men who have gone to ground keep their places instead
        probe.Run(8f);
        squad.AliveModels -= 12;
        probe.Run(8f);
        int front = FormationLayout.Columns(28);
        var men = probe.Men(squad).Where(m => m.Alive).ToList();
        int filled = Enumerable.Range(0, front).Count(slot => men.Any(m =>
            m.Slot == slot && MathF.Abs(m.X - m.PlaceX) + MathF.Abs(m.Z - m.PlaceZ) < 0.5f));
        _out.WriteLine($"METRIC casualties: {filled}/{front} front-rank places filled");
        Assert.Equal(16, men.Count);
        Assert.Equal(front, filled);
        Assert.Equal(men.Count, men.Select(m => m.Slot).Distinct().Count());
    }
}
