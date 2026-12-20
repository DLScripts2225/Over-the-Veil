using OverTheVeil.Battle;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

/// <summary>Where an assault ends up standing around its objective.</summary>
public sealed partial class FluidMovementTests
{
    // 9. Enough of an assault stands where it counts towards the capture.
    [Fact]
    public void SevenSquadsSentToOneSector_EnoughStandInsideTheCaptureRadius()
    {
        foreach (int seed in MapSeeds)
            foreach (int objective in new[] { 0, 1, 2 })
            {
                var sim = MakeSim(seed, SevenSquads);
                var squads = Attackers(sim);
                SendToSector(sim, squads, objective);
                var centre = sim.Objectives[objective].Position;
                var distances = squads.Select(s => s.TargetPos.DistanceTo(centre)).OrderBy(d => d).ToList();
                int inside = distances.Count(d => d <= sim.Rules.CaptureZoneRadius - 0.4f);
                _out.WriteLine($"METRIC sector seed={seed} obj={objective}: {inside} inside, distances {string.Join(" ", distances.Select(d => d.ToString("F1")))}");
                Assert.True(inside >= 3, $"seed {seed} objective {objective}: only {inside} of 7 squads can capture");
                Assert.True(distances[^1] <= 26f, $"seed {seed} objective {objective}: support spot {distances[^1]:F1} m away");
                var ground = squads.Select(s => SectorSpots.GroundAt(s.TargetPos, s.FootprintHalfWidth, s.FootprintHalfDepth)).ToList();
                for (int i = 0; i < squads.Count; i++)
                    for (int j = i + 1; j < squads.Count; j++)
                        Assert.False(SquadSlotPlanner.FootprintsOverlap(
                            ground[i].Spot, ground[i].HalfWidth, ground[i].HalfDepth,
                            ground[j].Spot, ground[j].HalfWidth, ground[j].HalfDepth,
                            new Vec2(0f, 1f), new Vec2(1f, 0f)), $"seed {seed}: {squads[i].Id} and {squads[j].Id} overlap");
            }
    }

    /// <summary>Men of different squads standing within arm's reach of each other, once everyone has settled.</summary>
    private static int MenInEachOthersWay(FluidProbe probe, List<SquadState> squads)
    {
        int count = 0;
        for (int i = 0; i < squads.Count; i++)
            for (int j = i + 1; j < squads.Count; j++)
                foreach (var a in probe.Men(squads[i]))
                    foreach (var b in probe.Men(squads[j]))
                        if (a.Alive && b.Alive && MathF.Pow(a.X - b.X, 2) + MathF.Pow(a.Z - b.Z, 2) < 0.3f * 0.3f) count++;
        return count;
    }

    // 9. They also get there and stay there, with the support squads out of the wire.
    [Fact]
    public void SevenSquadsSentToOneSector_ArriveAndHoldInsideIt()
    {
        foreach (int seed in MapSeeds)
        {
            var sim = MakeSim(seed, SevenSquads);
            var squads = Attackers(sim);
            var probe = new FluidProbe(sim, 30);
            SendToSector(sim, squads, 1);
            probe.Run(80f, () =>
            {
                foreach (var o in sim.Objectives) o.CaptureProgress = 0f; // keep the battle going until everyone is there
            });
            var centre = sim.Objectives[1].Position;
            int inside = squads.Count(s => s.Position.DistanceTo(centre) <= sim.Rules.CaptureZoneRadius);
            _out.WriteLine($"METRIC sector arrived seed={seed}: {inside} inside | " + string.Join(" ", squads.Select(s =>
                $"{s.Order}({s.Position.X:F1},{s.Position.Z:F1})->({s.TargetPos.X:F1},{s.TargetPos.Z:F1})")));
            Assert.True(inside >= 3, $"seed {seed}: only {inside} squads inside the radius after 80 s");
            Assert.Equal(0, MenInEachOthersWay(probe, squads));
            Assert.DoesNotContain(squads, s => s.Order != OrderKind.Hold);
            Assert.DoesNotContain(squads, s => sim.Layout.IsInWire(s.Position.X, s.Position.Z));
        }
    }
}
