using OverTheVeil.Battle;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

[Collection("TerrainStaticState")]
public sealed class BattleBalanceTests
{
    private static BattleSim MakeInfantryDuel(string atkId = "de_infanterie", string defId = "fr_poilu")
    {
        var setup = new BattleSetup(
            "verdun",
            "Verdun",
            Alliance.CentralPowers,
            Alliance.Entente,
            new BattleRegimentSpec[] { new(atkId, UnitRoster.Get(atkId).ModelCount) },
            new BattleRegimentSpec[] { new(defId, UnitRoster.Get(defId).ModelCount) },
            null,
            PlayerSide: Alliance.Entente,
            TerrainType: "plains",
            AttackerMunitions: 0,
            DefenderMunitions: 0,
            DefenderFortLevel: 1,
            DefenderEntrenched: true,
            BattleSeed: 1916);
        return new BattleSim(setup);
    }

    [Fact]
    public void SingleRifleDefender_NetsPositiveSuppression_AgainstOpenAttacker()
    {
        var sim = MakeInfantryDuel("de_infanterie", "fr_poilu");
        sim.AiOverride = (_, _) => { };

        var def = sim.Squads.First(s => s.Side == Alliance.Entente);
        var atk = sim.Squads.First(s => s.Side == Alliance.CentralPowers);

        var defTrench = sim.Trenches.First(t => t.Side == Alliance.Entente && MathF.Abs(t.Center.Z) < 20f);
        def.Position = defTrench.Center;
        sim.IssueGarrison(def.Id, defTrench.Id);

        atk.Position = new Vec2(defTrench.Center.X, defTrench.Center.Z + 18f);
        atk.Order = OrderKind.Move;
        atk.TargetPos = defTrench.Center;
        atk.Stance = UnitStance.HoldFire; // isolate defender's suppression output

        for (int i = 0; i < 60; i++)
            sim.Step(0.05f); // 3 seconds

        Assert.True(atk.Suppression > 15f, $"Expected defender to build meaningful suppression, got {atk.Suppression:F1}");
    }

    [Fact]
    public void FortifiedTrenchDefender_BeatsEqualFrontalInfantryAssault()
    {
        var sim = MakeInfantryDuel("de_infanterie", "fr_poilu");
        sim.AiOverride = (_, _) => { };

        var def = sim.Squads.First(s => s.Side == Alliance.Entente);
        var atk = sim.Squads.First(s => s.Side == Alliance.CentralPowers);

        var defTrench = sim.Trenches.First(t => t.Side == Alliance.Entente && MathF.Abs(t.Center.Z) < 20f);
        def.Position = defTrench.Center;
        def.Facing = new Vec2(0f, 1f);
        sim.IssueGarrison(def.Id, defTrench.Id);

        atk.Position = new Vec2(defTrench.Center.X, defTrench.Center.Z + 22f);
        atk.Facing = new Vec2(0f, -1f);
        sim.IssueAttack(atk.Id, def.Id);

        for (int i = 0; i < 600 && !sim.IsFinished; i++)
            sim.Step(0.05f);

        Assert.True(def.AliveModels > atk.AliveModels,
            $"Fortified defender ({def.AliveModels} alive) should outperform frontal attacker ({atk.AliveModels} alive)");
        if (sim.IsFinished)
            Assert.Equal(Alliance.Entente, sim.Winner);
    }

    [Fact]
    public void PinnedAiSquadInOpen_SeeksCoverOrFallsBack()
    {
        var sim = MakeInfantryDuel("de_infanterie", "fr_poilu");
        sim.AiOverride = (_, _) => { };

        var atk = sim.Squads.First(s => s.Side == Alliance.CentralPowers);
        atk.Position = new Vec2(0f, 0f); // open No Man's Land
        atk.CurrentCover = CoverState.Open;
        atk.Suppression = 82f; // heavily pinned
        atk.Order = OrderKind.Attack;
        atk.TargetSquadId = sim.Squads.First(s => s.Side == Alliance.Entente).Id;

        BattleAi.Update(sim, Alliance.CentralPowers, castSpells: false);

        bool reacted = atk.Order == OrderKind.Garrison
            || atk.Stance == UnitStance.FallBack
            || atk.Stance == UnitStance.DugIn;
        Assert.True(reacted, $"Pinned AI squad should seek cover/dig in/fall back; got Order={atk.Order}, Stance={atk.Stance}");
    }

    [Fact]
    public void WireBand_SlowsInfantry_WhileBreachGapAllowsPassage()
    {
        var layout = BattlefieldLayout.Generate(1916, "verdun", "plains");
        var gap = layout.WireGaps[0];
        Assert.False(layout.IsInWire(gap.X, gap.Z), "Point inside a wire breach gap should not be flagged as wire.");

        var line = layout.FireLines[1];
        float probeX = 0f;
        float wireZ = line.CenterZ(probeX) + line.FrontDir * 5.6f;
        // Shift if probeX happens to land inside a gap
        for (int k = -3; k <= 3; k++)
        {
            float cx = k * 6f;
            float cz = line.CenterZ(cx) + line.FrontDir * 5.6f;
            if (!layout.WireGaps.Any(g => MathF.Abs(cx - g.X) <= g.HalfWidth && MathF.Abs(cz - g.Z) <= 3.1f))
            {
                probeX = cx;
                wireZ = cz;
                break;
            }
        }
        Assert.True(layout.IsInWire(probeX, wireZ), "Point on fire-line wire apron outside breach gaps should be flagged as wire.");
    }
}
