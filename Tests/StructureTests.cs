using OverTheVeil.Battle;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

[Collection("TerrainStaticState")]
public class StructureTests
{
    /// <summary>A plains battle whose field has pillboxes; Entente attacks.</summary>
    private static BattleSim Redoubt(string[] attackers, string[] defenders)
    {
        for (int seed = 1; seed < 60; seed++)
        {
            var sim = new BattleSim(new BattleSetup("t", "T", Alliance.Entente, Alliance.CentralPowers,
                attackers.Select(u => new BattleRegimentSpec(u, UnitRoster.Get(u).ModelCount)).ToList(),
                defenders.Select(u => new BattleRegimentSpec(u, UnitRoster.Get(u).ModelCount)).ToList(),
                null, AttackerMunitions: 400, BattleSeed: seed, TerrainType: "plains"));
            if (sim.Layout.Archetype != BattlefieldArchetype.FortifiedRedoubt) continue;
            sim.AiOverride = (_, _) => { };
            return sim;
        }
        throw new InvalidOperationException("no redoubt");
    }

    private static TrenchSegment PillboxOf(BattleSim sim, Alliance side) => sim.Trenches.First(t => t.IsPillbox && t.Side == side);

    private static void Shell(BattleSim sim, Vec2 at, bool heavy) => sim.RegisterDynamicCrater(at.X, at.Z, 2f, 0.3f, heavy);

    [Fact]
    public void HeavyShells_CrackBreachAndCollapseAPillbox_FieldGunsBarelyScratchIt()
    {
        var sim = Redoubt(["fr_poilu"], ["de_infanterie"]);
        var box = PillboxOf(sim, Alliance.CentralPowers).Pillbox!;
        for (int i = 0; i < 10; i++) Shell(sim, box.Position, heavy: false);
        Assert.Equal(StructureStage.Intact, box.Stage);

        var stages = new List<StructureStage>();
        sim.StructureBroken += s => { if (s == box) stages.Add(s.Stage); };
        int hits = 0;
        while (!box.IsCollapsed && hits < 20) { Shell(sim, box.Position, heavy: true); hits++; }
        Assert.InRange(hits, 5, 8);
        Assert.Equal([StructureStage.Cracked, StructureStage.Breached, StructureStage.Collapsed], stages);
        Assert.DoesNotContain(box.Def, sim.Layout.Structures);
        Assert.True(PillboxOf(sim, Alliance.CentralPowers).IsDestroyed);
    }

    [Fact]
    public void Garrison_IsSafeInside_ThenDiesWithThePillbox()
    {
        var sim = Redoubt(["fr_poilu"], ["de_infanterie"]);
        var men = sim.Squads.First(s => s.Side == Alliance.CentralPowers);
        var segment = PillboxOf(sim, Alliance.CentralPowers);
        sim.IssueGarrison(men.Id, segment.Id);
        for (int i = 0; i < 1200 && !men.IsInTrench; i++) sim.StepFixed(0.05f);
        Assert.True(men.IsInTrench);
        sim.StepFixed(0.05f);
        Assert.Equal(CoverState.Pillbox, men.CurrentCover);

        int before = men.AliveModels;
        while (segment.Pillbox!.Stage < StructureStage.Breached) Shell(sim, segment.Center, heavy: true);
        Assert.True(men.AliveModels < before);
        Assert.Equal(CoverState.BreachedPillbox, sim.EvaluateCoverFor(men));
        while (!segment.Pillbox.IsCollapsed) Shell(sim, segment.Center, heavy: true);
        Assert.InRange(men.AliveModels, 1, before * 2 / 3);
        Assert.False(men.IsInTrench);
        Assert.Equal(CoverState.Crater, sim.EvaluateCoverFor(men)); // rubble

        // The survivors dig themselves out before they can move again.
        Assert.True(men.BuriedTimer > 0f);
        var spot = men.Position;
        sim.IssueMove(men.Id, new Vec2(spot.X, spot.Z + 12f));
        for (int i = 0; i < 60; i++) sim.StepFixed(0.05f);
        Assert.Equal(spot, men.Position);
        for (int i = 0; i < 60; i++) sim.StepFixed(0.05f);
        Assert.Equal(0f, men.BuriedTimer);
    }

    [Fact]
    public void Collapse_ThatRoutsTheGarrison_StillBuriesTheSurvivors()
    {
        var sim = Redoubt(["fr_poilu"], ["de_infanterie"]);
        var men = sim.Squads.First(s => s.Side == Alliance.CentralPowers);
        var segment = PillboxOf(sim, Alliance.CentralPowers);
        sim.IssueGarrison(men.Id, segment.Id);
        for (int i = 0; i < 1200 && !men.IsInTrench; i++) sim.StepFixed(0.05f);
        Assert.True(men.IsInTrench);

        men.Morale = 30f;
        sim.DamageStructure(segment.Pillbox!, 1f);
        Assert.True(men.IsAlive);
        Assert.False(men.IsInTrench);
        Assert.True(men.BuriedTimer > 0f);
        Assert.True(segment.IsDestroyed);
        Assert.DoesNotContain(segment.Pillbox!.Def, sim.Layout.Structures);
    }

    [Fact]
    public void MenWhoCannotShoot_AreNotSentIntoAPillbox()
    {
        var sim = Redoubt(["fr_cuirassiers"], ["de_infanterie"]);
        var riders = sim.Squads.First(s => s.Side == Alliance.Entente);
        sim.IssueGarrison(riders.Id, PillboxOf(sim, Alliance.Entente).Id);
        Assert.False(riders.HasGarrisonOrder);
    }

    [Fact]
    public void Soldiers_EnterByTheDoorAndNeverThroughTheWalls()
    {
        var sim = Redoubt(["fr_poilu"], ["de_infanterie"]);
        var men = sim.Squads.First(s => s.Side == Alliance.Entente);
        var segment = PillboxOf(sim, Alliance.Entente);
        var box = segment.Pillbox!.Def;
        var squad = new SquadSoldiers(sim, men, (_, _) => 0f);
        var motion = new SoldierMotion();
        motion.Add(squad);
        sim.IssueGarrison(men.Id, segment.Id);
        for (int i = 0; i < 3000; i++)
        {
            var was = squad.Locomotion.Soldiers.Select(m => box.Contains(new Vec2(m.WorldX, m.WorldZ))).ToArray();
            sim.StepFixed(BattleClock.FixedTick);
            motion.Tick(sim);
            for (int m = 0; m < was.Length; m++)
            {
                var now = squad.Locomotion.Soldiers[m];
                if (!now.Alive || was[m] || !box.Contains(new Vec2(now.WorldX, now.WorldZ))) continue;
                var at = box.ToLocal(now.WorldX, now.WorldZ);
                Assert.True(at.Z < 0f && MathF.Abs(at.X) < 0.6f, $"man {m} came in at {at.X:F2}, {at.Z:F2}");
            }
        }
        Assert.True(men.IsInTrench);
        int inside = squad.Locomotion.Soldiers.Count(m => m.Alive && box.Contains(new Vec2(m.WorldX, m.WorldZ)));
        Assert.True(inside >= 8, $"{inside} inside");
    }

    [Theory]
    [InlineData("plains")]
    [InlineData("forest")]
    public void Buildings_StandClearOfTrenchesAndLanes_AndFallToShells(string terrain)
    {
        for (int seed = 1; seed <= 12; seed++)
        {
            var sim = new BattleSim(new BattleSetup("t", "T", Alliance.Entente, Alliance.CentralPowers,
                [new BattleRegimentSpec("fr_poilu", 20)], [new BattleRegimentSpec("de_infanterie", 20)], null, AttackerMunitions: 400, BattleSeed: seed, TerrainType: terrain));
            var buildings = sim.Structures.Where(s => s.Def.Kind != StructureKind.Pillbox).ToList();
            Assert.NotEmpty(buildings);
            foreach (var b in buildings)
            {
                Assert.True(MathF.Abs(b.Position.X) >= 27f);
                foreach (var line in TrenchLines.All) Assert.True(line.Query(b.Position.X, b.Position.Z).Dist > 3f);
            }
            var wall = buildings[^1];
            Assert.True(sim.IsByWalls(wall.Position));
            for (int i = 0; i < 6; i++) Shell(sim, wall.Position, heavy: false);
            Assert.True(wall.IsCollapsed);
            Assert.DoesNotContain(wall.Def, sim.Layout.Structures);
        }
    }

    [Fact]
    public void HeavyGuns_OfTheAi_ShellAMannedPillbox()
    {
        var sim = Redoubt(["fr_poilu", "fr_poilu", "fr_poilu", "ah_skoda"], ["de_infanterie", "de_infanterie", "de_infanterie", "de_infanterie", "de_infanterie"]);
        Assert.Contains(sim.Squads, s => s.CurrentCover == CoverState.Pillbox);
        sim.AiOverride = (s, _) => BattleAi.Update(s, Alliance.Entente);
        int aimed = 0;
        sim.Artillery.ImpactTelegraphed += (at, _, _, _) =>
        {
            if (sim.Trenches.Any(t => t.IsPillbox && t.Side == Alliance.CentralPowers && t.Center.DistanceTo(at) < 9f)) aimed++;
        };
        for (int i = 0; i < 2400 && aimed == 0; i++) sim.StepFixed(0.05f);
        Assert.True(aimed > 0);
    }
}
