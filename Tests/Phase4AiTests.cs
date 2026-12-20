using OverTheVeil.Battle;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

[Collection("TerrainStaticState")]
public sealed class Phase4AiTests
{
    private static BattleSim MakeBattle(int atkCount = 6, int defCount = 3, int seed = 1916)
    {
        var atk = new BattleRegimentSpec[atkCount];
        for (int i = 0; i < atkCount; i++) atk[i] = new("fr_poilu", 28);
        var def = new BattleRegimentSpec[defCount];
        for (int i = 0; i < defCount; i++) def[i] = new("de_infanterie", 28);

        var setup = new BattleSetup(
            "verdun", "Verdun", Alliance.Entente, Alliance.CentralPowers,
            atk, def, null,
            PlayerSide: Alliance.CentralPowers,
            TerrainType: "plains",
            AttackerMunitions: 0,
            DefenderMunitions: 0,
            DefenderFortLevel: 1,
            DefenderEntrenched: true,
            BattleSeed: seed);
        var sim = new BattleSim(setup);
        // Keep defenders out of firing range when isolating assignment stability.
        return sim;
    }

    [Fact]
    public void StableBattlefield_AiSquadsKeepAssignmentFor10Seconds_AndSuppressionDoesNotShiftOthers()
    {
        var sim = MakeBattle(atkCount: 5, defCount: 2, seed: 2026);
        sim.AiOverride = (s, _) => BattleAi.Update(s, Alliance.Entente, castSpells: false);

        // Move defenders far away so no combat/rout/capture disturbs the battlefield.
        foreach (var d in sim.Squads.Where(s => s.Side == Alliance.CentralPowers))
        {
            d.Position = new Vec2(50f, 40f);
            d.TargetPos = d.Position;
            d.Order = OrderKind.Hold;
            d.GarrisonTrenchId = null;
            d.IsGarrisoned = false;
        }

        // Initial decision pass at t=0.
        sim.StepFixed(BattleClock.FixedTick);
        var plan = sim.AiMemory.GetPlan(Alliance.Entente);
        var atkSquads = sim.Squads.Where(s => s.Side == Alliance.Entente).ToList();
        var initial = atkSquads.ToDictionary(s => s.Id, s => (plan.Assignments[s.Id].Role, plan.Assignments[s.Id].SectorId));

        // Step 5 s, then suppress squad 0 heavily (forcing it into TakeCover).
        for (int t = 0; t < 150; t++) sim.StepFixed(BattleClock.FixedTick);
        atkSquads[0].Suppression = 65f;
        atkSquads[0].CurrentCover = CoverState.Open;

        // Step another 5.5 s (total > 10 s).
        for (int t = 0; t < 165; t++) sim.StepFixed(BattleClock.FixedTick);

        // Every OTHER squad must still hold its original sector and role!
        for (int i = 1; i < atkSquads.Count; i++)
        {
            var id = atkSquads[i].Id;
            Assert.Equal(initial[id].SectorId, plan.Assignments[id].SectorId);
            Assert.Equal(initial[id].Role, plan.Assignments[id].Role);
        }
    }

    [Fact]
    public void SuppressedSquad_EntersCraterOnce_AndDoesNotBounce()
    {
        var sim = MakeBattle(atkCount: 1, defCount: 1, seed: 1916);
        sim.AiOverride = (s, _) => BattleAi.Update(s, Alliance.Entente, castSpells: false);

        var sq = sim.Squads.First(s => s.Side == Alliance.Entente);
        var def = sim.Squads.First(s => s.Side == Alliance.CentralPowers);
        def.Position = new Vec2(50f, 40f);
        def.GarrisonTrenchId = null;
        def.IsGarrisoned = false;
        def.Order = OrderKind.Hold;

        var crater = TerrainField.Craters[0];
        sq.Position = new Vec2(crater.X, crater.Z - 4f);
        sq.CurrentCover = CoverState.Open;
        sq.Suppression = 55f;

        sim.StepFixed(BattleClock.FixedTick);
        var plan = sim.AiMemory.GetPlan(Alliance.Entente);
        var a = plan.Assignments[sq.Id];
        Assert.Equal(AiSquadRole.TakeCover, a.Role);
        Assert.True(a.HasCraterTarget);

        // Move straight into the crater while keeping suppression in the hysteresis band (32: > 18 leave, < 42 enter).
        sq.Position = new Vec2(crater.X, crater.Z);
        sq.Suppression = 32f;
        for (int t = 0; t < 60; t++)
        {
            sq.Suppression = 32f; // pin in hysteresis zone
            sim.StepFixed(BattleClock.FixedTick);
            Assert.Equal(AiSquadRole.TakeCover, a.Role);
            Assert.Equal(UnitStance.DugIn, sq.Stance);
        }

        // Now drop suppression below leave threshold (18) -> exits cleanly.
        sq.Suppression = 12f;
        for (int t = 0; t < 20; t++) sim.StepFixed(BattleClock.FixedTick);
        Assert.NotEqual(AiSquadRole.TakeCover, a.Role);
        Assert.NotEqual(UnitStance.DugIn, sq.Stance);
    }

    [Fact]
    public void AttackerDirector_CapsEachFrontSectorAtThreeSquads()
    {
        var sim = MakeBattle(atkCount: 7, defCount: 2, seed: 1916);
        BattleAi.Update(sim, Alliance.Entente, castSpells: false);
        var plan = sim.AiMemory.GetPlan(Alliance.Entente);

        var activeCounts = plan.Assignments.Values
            .Where(a => a.Role is AiSquadRole.Assault or AiSquadRole.Support && a.SectorId is not null)
            .GroupBy(a => a.SectorId!)
            .ToDictionary(g => g.Key, g => g.Count());

        Assert.NotEmpty(activeCounts);
        foreach (var (secId, count) in activeCounts)
            Assert.True(count <= AiSquadDirector.MaxAssaultPerSector,
                $"Sector {secId} assigned {count} active squads > cap {AiSquadDirector.MaxAssaultPerSector}");

        // With 7 squads and 2 sectors capped at 3 each, at least 1 squad must be held in Reserve.
        Assert.Contains(plan.Assignments.Values, a => a.Role == AiSquadRole.Reserve);
    }

    [Fact]
    public void Determinism_SameSeedProducesIdenticalAiAssignmentsAndPositions()
    {
        static (Dictionary<string, (AiSquadRole, string?)>, Dictionary<string, Vec2>) Run()
        {
            var sim = MakeBattle(atkCount: 5, defCount: 4, seed: 1918);
            sim.AiOverride = (s, _) =>
            {
                BattleAi.Update(s, Alliance.Entente, castSpells: false);
                BattleAi.Update(s, Alliance.CentralPowers, castSpells: false);
            };
            for (int t = 0; t < 300; t++) sim.StepFixed(BattleClock.FixedTick);
            var planE = sim.AiMemory.GetPlan(Alliance.Entente);
            var roles = planE.Assignments.ToDictionary(kv => kv.Key, kv => (kv.Value.Role, kv.Value.SectorId));
            var pos = sim.Squads.ToDictionary(s => s.Id, s => s.Position);
            return (roles, pos);
        }

        var (r1, p1) = Run();
        var (r2, p2) = Run();
        Assert.Equal(r1.Count, r2.Count);
        foreach (var id in r1.Keys) Assert.Equal(r1[id], r2[id]);
        foreach (var id in p1.Keys)
        {
            Assert.Equal(p1[id].X, p2[id].X, 5);
            Assert.Equal(p1[id].Z, p2[id].Z, 5);
        }
    }
}
