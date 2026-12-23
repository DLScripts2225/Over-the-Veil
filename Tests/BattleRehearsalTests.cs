using OverTheVeil.Battle;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

[Collection("TerrainStaticState")]
public class BattleRehearsalTests
{
    [Fact]
    public void Rehearsal_LeavesTheRealBattleUnchanged()
    {
        bool reported = false;
        var setup = new BattleSetup("verdun", "Verdun", Alliance.Entente, Alliance.CentralPowers,
            [new("fr_poilu", 28), new("gb_markiv", 1), new("fr_canon75", 4)], [new("de_infanterie", 28), new("de_ironhex", 12), new("ah_skoda", 4)],
            _ => reported = true, BattleSeed: 16001);

        string without = Play(setup);
        BattleRehearsal.Run(setup);
        string with = Play(setup);

        Assert.Equal(without, with);
        Assert.False(reported);
    }

    private static string Play(BattleSetup setup)
    {
        var sim = new BattleSim(setup) { AiOverride = (s, _) => { BattleAi.Update(s, Alliance.Entente); BattleAi.Update(s, Alliance.CentralPowers); } };
        for (int i = 0; i < 900; i++) sim.StepFixed(BattleClock.FixedTick);
        return string.Join(";", sim.Squads.Select(s => $"{s.Id} {s.Position.X:R} {s.Position.Z:R} {s.TotalHp:R} {s.Morale:R}"));
    }
}
