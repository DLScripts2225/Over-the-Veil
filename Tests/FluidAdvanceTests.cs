using OverTheVeil.Battle;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

public sealed partial class FluidMovementTests
{
    private static readonly int[] MapSeeds = { 1916, 1917, 1918, 1919 }; // one of each battlefield type

    private static readonly string[] SevenSquads =
        { "fr_poilu", "fr_chasseurs", "fr_templars", "fr_poilu", "gb_tommy", "fr_templars", "gb_sappers" };

    private static void SendToSector(BattleSim sim, IEnumerable<SquadState> squads, int objective)
    {
        var obj = sim.Objectives[objective];
        foreach (var s in squads)
        {
            var spot = sim.SlotPlanner.ReserveSpot(s.Id, obj.Position, new Vec2(0f, 1f), s.FootprintHalfWidth, s.FootprintHalfDepth, sim, $"plan_{obj.Id}");
            sim.IssueMove(s.Id, spot, keepSlotReservation: true);
        }
    }

    private readonly record struct AdvanceResult(
        float Switches, int HeldInColumn, float WorstLag, float MeanLag, float StalledShare, float LongestStall, int Unarrived, float InWallShare, int InPillbox);

    private static AdvanceResult? _advance;

    /// <summary>Seven squads cross the field to two sectors on each map; every soldier is followed for 75 s.</summary>
    private AdvanceResult Advance()
    {
        if (_advance is { } done) return done;
        int unarrivedSoFar = 0, switches = 0, squadsSeen = 0, holdSamples = 0, holdColumn = 0, placeSamples = 0;
        int inWall = 0, inPillbox = 0;
        float worstLag = 0f, lagSum = 0f, stalled = 0f, ordered = 0f, longestStall = 0f;
        foreach (int seed in MapSeeds)
        {
            var sim = MakeSim(seed, SevenSquads);
            var probe = new FluidProbe(sim, 30);
            var squads = Attackers(sim);
            SendToSector(sim, squads.Take(4), 1);
            SendToSector(sim, squads.Skip(4), 2);
            squadsSeen += squads.Count;
            var column = squads.ToDictionary(s => s.Id, probe.InColumn);
            var still = squads.ToDictionary(s => s.Id, _ => 0f);
            probe.Run(75f, () =>
            {
                foreach (var o in sim.Objectives) o.CaptureProgress = 0f; // keep the battle going until everyone is there
                foreach (var s in squads)
                {
                    bool now = probe.InColumn(s);
                    if (now != column[s.Id]) { switches++; column[s.Id] = now; }
                    if (s.Order == OrderKind.Hold)
                    {
                        holdSamples++;
                        if (now) holdColumn++;
                        still[s.Id] = 0f;
                    }
                    else
                    {
                        ordered += 1f / 30f;
                        bool stopped = s.Position.DistanceTo(s.PrevPosition) * 30f < 0.1f;
                        still[s.Id] = stopped ? still[s.Id] + 1f / 30f : 0f;
                        if (stopped) stalled += 1f / 30f;
                        longestStall = MathF.Max(longestStall, still[s.Id]);
                    }
                    foreach (var m in probe.Men(s))
                    {
                        if (!m.Alive) continue;
                        float lag = MathF.Sqrt(MathF.Pow(m.X - m.PlaceX, 2) + MathF.Pow(m.Z - m.PlaceZ, 2));
                        lagSum += lag;
                        placeSamples++;
                        worstLag = MathF.Max(worstLag, lag);
                        if (IsInWall(m.X, m.Z)) inWall++;
                        if (IsInPillbox(sim.Layout, m.X, m.Z)) inPillbox++;
                    }
                }
            });
            unarrivedSoFar += squads.Count(s => s.Order != OrderKind.Hold);
            foreach (var s in squads)
                _out.WriteLine($"  seed {seed} {s.Id} {s.Def.Id}: {s.Order} at ({s.Position.X:F1},{s.Position.Z:F1}) goal ({s.TargetPos.X:F1},{s.TargetPos.Z:F1})");
        }
        float perSquad = switches / (float)squadsSeen;
        _out.WriteLine($"METRIC advance: switches/squad {perSquad:F2}, held in column {100f * holdColumn / Math.Max(1, holdSamples):F1}%, " +
            $"lag worst {worstLag:F2} m mean {lagSum / placeSamples:F2} m, stalled {stalled:F0}/{ordered:F0} squad-s ({100f * stalled / ordered:F1}%), longest {longestStall:F1} s, not arrived {unarrivedSoFar}, in walls {100f * inWall / placeSamples:F2}%, in pillboxes {inPillbox}");
        _advance = new AdvanceResult(perSquad, holdColumn, worstLag, lagSum / placeSamples, stalled / ordered, longestStall, unarrivedSoFar,
            inWall / (float)placeSamples, inPillbox);
        return _advance.Value;
    }

    // 2. Column only through narrow places. Each squad passes two close together, so one change in and one out.
    [Fact]
    public void Advance_FormsColumnOnlyThroughNarrowPlaces()
    {
        var r = Advance();
        Assert.Equal(0, r.HeldInColumn);
        Assert.True(r.Switches <= 4.01f, $"{r.Switches:F2} line/column switches per squad");
    }

    // 3. Men follow the path instead of swinging around the squad centre.
    [Fact]
    public void Advance_MenKeepToTheirPlaces()
    {
        var r = Advance();
        Assert.True(r.WorstLag < 5f && r.MeanLag < 0.40f, $"men fall {r.WorstLag:F2} m behind (mean {r.MeanLag:F2} m)");
    }

    // 4. Nobody is stuck on the way.
    [Fact]
    public void Advance_SquadsDoNotStall()
    {
        var r = Advance();
        Assert.True(r.LongestStall < 4f, $"a squad stood still for {r.LongestStall:F1} s while ordered to move");
        Assert.True(r.StalledShare < 0.05f, $"squads stood still for {100f * r.StalledShare:F1}% of their march");
        Assert.Equal(0, r.Unarrived);
    }

    // 8. Men go round walls. A ramp's edge may be brushed for a moment, hence not exactly zero.
    [Fact]
    public void Advance_MenKeepOutOfWallsAndPillboxes()
    {
        var r = Advance();
        Assert.True(r.InWallShare < 0.005f, $"men were inside trench walls or sandbags {100f * r.InWallShare:F2}% of the time");
        Assert.Equal(0, r.InPillbox);
    }

    private static bool IsInWall(float x, float z)
    {
        foreach (var line in TrenchLines.All)
        {
            var (dist, side) = line.Query(x, z);
            if (dist > 0.85f && dist < 1.55f && !line.IsOpenAt(x, side)) return true;
        }
        return false;
    }

    private static bool IsInPillbox(BattlefieldLayout layout, float x, float z)
    {
        foreach (var pb in layout.Structures)
        {
            float sin = MathF.Sin(pb.YawRad), cos = MathF.Cos(pb.YawRad), dx = x - pb.X, dz = z - pb.Z;
            if (MathF.Abs(dx * cos - dz * sin) < pb.Width * 0.5f && MathF.Abs(dx * sin + dz * cos) < pb.Depth * 0.5f) return true;
        }
        return false;
    }
}
