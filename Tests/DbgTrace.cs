using OverTheVeil.Battle;
using OverTheVeil.Core;
using Xunit;
namespace OverTheVeil.Tests;
public sealed partial class FluidMovementTests
{
    [Fact]
    public void DbgTrace()
    {
        foreach (int seed in MapSeeds)
            foreach (float wait in new[] { 0f, 8f, 31f, 40f })
            {
                var sim = MakeSim(seed, SevenSquads);
                var probe = new FluidProbe(sim, 30);
                var squads = Attackers(sim);
                if (wait > 0f) sim.IssueGarrison(squads[0].Id, sim.Trenches.First(t => t.Side == Alliance.Entente && t.Center.Z > -22f).Id);
                probe.Run(wait + 0.01f);
                if (wait > 0f) squads[0].AliveModels -= 12;
                probe.Run(wait > 0f ? 5f : 0.01f);
                SendToSector(sim, squads, 1);
                probe.Run(75f, () => { foreach (var o in sim.Objectives) o.CaptureProgress = 0f; });
                foreach (var s in squads.Where(s => SquadMarch.OnAnyFloor(s.TargetPos)))
                {
                    int off = probe.Men(s).Count(m => m.Alive && !sim.Layout.FireLines.Any(l => l.IsOnFloor(m.X, m.Z, 0.75f)));
                    var line = sim.Layout.FireLines.MinBy(l => MathF.Abs(l.CenterZ(s.Position.X) - s.Position.Z))!;
                    if (off > 0) _out.WriteLine($"METRIC off {seed} wait {wait} {s.Id} {off} men, {s.Order} pos ({s.Position.X:F2},{s.Position.Z:F2}) goal ({s.TargetPos.X:F2},{s.TargetPos.Z:F2}) dist to centreline {line.Query(s.Position.X, s.Position.Z).Dist:F2} holds {s.March.HoldsFloor} travelling {s.March.IsTravelling}");
                }
            }
    }
}
