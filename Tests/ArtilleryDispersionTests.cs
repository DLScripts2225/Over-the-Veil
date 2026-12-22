using OverTheVeil.Battle;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

[Collection("TerrainStaticState")]
public sealed class ArtilleryDispersionTests
{
    private static readonly Vec2 Gun = new(0f, -38f);
    private static readonly Vec2 Aim = new(6f, 14f);

    private static ArtilleryBatterySpec Spec(string id) => ArtillerySystem.SpecFor(UnitRoster.Get(id));

    private static BattleSim MakeSim(int year, string gunId = "fr_canon75", int munitions = 500)
    {
        bool entente = UnitRoster.Get(gunId).Alliance == Alliance.Entente;
        var sim = new BattleSim(new BattleSetup(
            "verdun", "Verdun",
            entente ? Alliance.Entente : Alliance.CentralPowers,
            entente ? Alliance.CentralPowers : Alliance.Entente,
            new BattleRegimentSpec[] { new(entente ? "fr_poilu" : "de_infanterie", 28), new(gunId, UnitRoster.Get(gunId).ModelCount) },
            new BattleRegimentSpec[] { new(entente ? "de_infanterie" : "fr_poilu", 28) },
            null,
            PlayerSide: entente ? Alliance.Entente : Alliance.CentralPowers,
            AttackerMunitions: munitions, DefenderMunitions: munitions,
            WarYear: year));
        sim.AiOverride = (_, _) => { };
        return sim;
    }

    private static SquadState Battery(BattleSim sim) => sim.Squads.First(s => s.Def.Has(UnitTrait.Artillery));

    private static void WaitUntilReady(BattleSim sim, SquadState gun)
    {
        for (int i = 0; i < 1200 && sim.Artillery.GetBatteryState(gun.Id) != ArtilleryBatteryState.Ready; i++)
            sim.Artillery.Step(sim, 0.05f);
        Assert.Equal(ArtilleryBatteryState.Ready, sim.Artillery.GetBatteryState(gun.Id));
    }

    [Theory]
    [InlineData("fr_canon75")]
    [InlineData("de_minenwerfer")]
    [InlineData("ah_skoda")]
    public void Scatter_TightensEveryYear_AndClampsOutsideTheWar(string id)
    {
        float previous = float.MaxValue;
        for (int year = 1914; year <= 1918; year++)
        {
            var s = ArtilleryDispersion.SpreadFor(Spec(id), ArtilleryDispersion.EraFor(year), 0f, Gun, Aim);
            Assert.True(s.AlongRange > s.AcrossRange, "Pattern should be deeper than wide.");
            Assert.True(s.AlongRange * s.AcrossRange < previous, $"{year} should be tighter than the year before.");
            previous = s.AlongRange * s.AcrossRange;
        }
        Assert.Equal(ArtilleryDispersion.EraFor(1914), ArtilleryDispersion.EraFor(1900));
        Assert.Equal(ArtilleryDispersion.EraFor(1918), ArtilleryDispersion.EraFor(1925));
    }

    [Fact]
    public void Shells_StayInsideEllipse_ThatTurnsWithTheLineOfFire()
    {
        var rng = new Random(7);
        foreach (var aim in new[] { new Vec2(0f, 20f), new Vec2(40f, -38f), new Vec2(30f, 5f) })
        {
            var s = ArtilleryDispersion.SpreadFor(Spec("fr_canon75"), ArtilleryDispersion.EraFor(1914), 1f, Gun, aim);
            float maxAlong = 0f, maxAcross = 0f;
            for (int i = 0; i < 4000; i++)
            {
                var o = s.Sample(rng.NextDouble(), rng.NextDouble());
                Assert.True(s.Covers(aim, aim + o, 0.01f));
                maxAlong = Math.Max(maxAlong, MathF.Abs(o.X * s.Axis.X + o.Z * s.Axis.Z));
                maxAcross = Math.Max(maxAcross, MathF.Abs(o.X * s.Axis.Z - o.Z * s.Axis.X));
            }
            Assert.InRange(maxAlong, s.AlongRange * 0.95f, s.AlongRange + 0.01f);
            Assert.InRange(maxAcross, s.AcrossRange * 0.95f, s.AcrossRange + 0.01f);
        }
    }

    [Fact]
    public void CloseTargets_NeverScatterShellsBackOntoTheGun()
    {
        var spec = Spec("ah_skoda");
        var s = ArtilleryDispersion.SpreadFor(spec, ArtilleryDispersion.EraFor(1914), 1f, new Vec2(0f, 0f), new Vec2(0f, spec.MinRange));
        Assert.True(s.AlongRange + spec.ExplosionRadius < spec.MinRange);
    }

    [Theory]
    [InlineData("fr_canon75", 1)]
    [InlineData("de_minenwerfer", 2)]
    [InlineData("ah_skoda", 3)]
    public void Bracketing1914_ZeroesInAtEachGunsOwnPace(string id, int salvosNeeded)
    {
        var era = ArtilleryDispersion.EraFor(1914);
        Assert.Equal(1f, ArtilleryDispersion.RangingError(Spec(id), era, 0));
        Assert.True(ArtilleryDispersion.RangingError(Spec(id), era, salvosNeeded - 1) > 0f);
        Assert.Equal(0f, ArtilleryDispersion.RangingError(Spec(id), era, salvosNeeded));
    }

    [Fact]
    public void Ranging_BuildsOnSameTarget_AndResetsOnNewTargetOrMovedGun()
    {
        var sim = MakeSim(1914);
        var gun = Battery(sim);
        var target = new Vec2(0f, 10f);
        float first = sim.Artillery.SpreadFor(gun, target).AlongRange;

        Assert.True(sim.Artillery.TryOrderFire(sim, gun.Id, ArtilleryFireMode.PointBombardment, target, target));
        Assert.Equal(1, sim.Artillery.SalvosOnTarget(gun, target + new Vec2(5f, 0f)));
        Assert.True(sim.Artillery.SpreadFor(gun, target).AlongRange < first);
        Assert.Equal(0, sim.Artillery.SalvosOnTarget(gun, target + new Vec2(12f, 0f)));

        WaitUntilReady(sim, gun); // ranging must survive the resupply
        Assert.Equal(1, sim.Artillery.SalvosOnTarget(gun, target));

        gun.Position += new Vec2(5f, 0f);
        Assert.Equal(0, sim.Artillery.SalvosOnTarget(gun, target));
    }

    [Fact]
    public void CreepingBarrage_CountsAsOneSalvo_AndKeepsItsRangingError()
    {
        var sim = MakeSim(1914);
        var gun = Battery(sim);
        var start = new Vec2(0f, 5f);
        Assert.True(sim.Artillery.TryOrderFire(sim, gun.Id, ArtilleryFireMode.CreepingBarrage, start, new Vec2(0f, 20f)));
        var barrage = Assert.Single(sim.Artillery.ActiveBarrages);
        Assert.Equal(1f, barrage.RangingError);
        WaitUntilReady(sim, gun);
        Assert.Equal(1, sim.Artillery.SalvosOnTarget(gun, start));
    }

    [Fact]
    public void Smoke_KeepsItsSizeInEveryYear_AndDoesNotRangeTheGun()
    {
        foreach (int year in new[] { 1914, 1918 })
        {
            var sim = MakeSim(year);
            var gun = Battery(sim);
            var start = new Vec2(-5f, 0f);
            Assert.True(sim.Artillery.TryOrderFire(sim, gun.Id, ArtilleryFireMode.SmokeBarrage, start, new Vec2(5f, 0f)));
            Assert.Equal(4.4f * 1.15f, Assert.Single(sim.Artillery.SmokeClouds).Radius, 3);
            Assert.Equal(0, sim.Artillery.SalvosOnTarget(gun, start));
        }
    }

    /// <summary>Average suppression and damage per first salvo on a stationary squad in the open, over many salvos.</summary>
    private static (float Suppression, float Damage) AverageFirstSalvo(string gunId, int year, int salvos = 400)
    {
        var sim = MakeSim(year, gunId, munitions: 1_000_000);
        var gun = Battery(sim);
        var target = sim.Squads.First(s => s.Side != gun.Side);
        float sup = 0f, dmg = 0f;
        for (int i = 0; i < salvos; i++)
        {
            target.GarrisonTrenchId = null;
            // Swapping between two far apart open spots makes every salvo a first salvo.
            target.Position = new Vec2(i % 2 == 0 ? -15f : 15f, 0f);
            Assert.True(sim.Artillery.TryOrderFire(sim, gun.Id, ArtilleryFireMode.PointBombardment, target.Position, target.Position));
            foreach (var p in sim.Artillery.PendingImpacts)
            {
                // Score each shell with the real falloff, without cover from craters dug by earlier salvos.
                float d = target.Position.DistanceTo(p.ImpactPos), r = p.Spec.ExplosionRadius;
                if (d <= r)
                {
                    sup += p.Spec.Suppression * (1f - 0.55f * d / r);
                    dmg += p.Spec.Damage * (1f - 0.55f * d / r);
                }
                else if (d <= r * sim.Rules.NearMissRadiusScale)
                    sup += p.Spec.Suppression * (0.40f - 0.25f * (d - r) / (r * 0.8f));
            }
            sim.Artillery.PendingImpacts.Clear();
            WaitUntilReady(sim, gun);
        }
        return (sup / salvos, dmg / salvos);
    }

    [Theory]
    [InlineData("fr_canon75", 25f)]
    [InlineData("de_minenwerfer", 18f)]
    [InlineData("ah_skoda", 40f)]
    public void EarlyWar_StillSuppresses_ButKillsFarLessThanLateWar(string id, float minSuppression)
    {
        var early = AverageFirstSalvo(id, 1914);
        var late = AverageFirstSalvo(id, 1918);
        Assert.True(early.Suppression >= minSuppression, $"1914 {id} suppression {early.Suppression:F1}, wanted {minSuppression}");
        Assert.True(early.Damage < late.Damage * 0.5f, $"{id}: 1914 damage {early.Damage:F0}, 1918 damage {late.Damage:F0}");
    }

    [Fact]
    public void NearMiss_SuppressesWithoutDamage()
    {
        var sim = MakeSim(1914);
        var target = sim.Squads.First(s => s.Side == Alliance.CentralPowers);
        var spec = Spec("fr_canon75");
        float hp = target.TotalHp;

        void Land(float distance)
        {
            target.Suppression = 0f;
            var pos = target.Position + new Vec2(distance, 0f);
            sim.Artillery.PendingImpacts.Add(new PendingArtilleryImpact(pos, spec, Alliance.Entente, false, 0f));
            sim.Artillery.Step(sim, 0.01f);
        }

        Land(spec.ExplosionRadius * 1.3f);
        Assert.True(target.Suppression > 0f);
        Assert.Equal(hp, target.TotalHp);
        Land(spec.ExplosionRadius * 2f);
        Assert.Equal(0f, target.Suppression);
        Land(0f);
        Assert.True(target.TotalHp < hp);
    }

    [Fact]
    public void AttackingAi_ShellsTheSectorItsInfantryIsAttacking()
    {
        var sim = new BattleSim(new BattleSetup(
            "verdun", "Verdun", Alliance.CentralPowers, Alliance.Entente,
            new BattleRegimentSpec[] { new("de_infanterie", 28), new("ah_skoda", 4) },
            new BattleRegimentSpec[] { new("fr_poilu", 28), new("fr_poilu", 28) },
            null, WarYear: 1914));
        sim.AiOverride = (_, _) => { };
        var gun = Battery(sim);
        var infantry = sim.Squads.First(s => s.Side == Alliance.CentralPowers && s.Id != gun.Id);
        var fronts = sim.Objectives.Where(o => o.Kind == ObjectiveKind.FrontSector).OrderBy(o => o.Position.X).ToList();
        var defenders = sim.Squads.Where(s => s.Side == Alliance.Entente).ToList();

        // The guns must follow the infantry to either flank, even when the other target is much stronger.
        foreach (var (attacked, quiet) in new[] { (fronts[0], fronts[^1]), (fronts[^1], fronts[0]) })
        {
            defenders[0].Position = quiet.Position;
            defenders[1].Position = attacked.Position;
            sim.AiMemory.GetPlan(Alliance.CentralPowers).Assignments[infantry.Id] =
                new AiSquadAssignment(infantry.Id) { Role = AiSquadRole.Assault, SectorId = attacked.Id };

            BattleAi.UpdateArtillery(sim, gun, Alliance.CentralPowers, prioritizeThreatenedObjectives: false);
            Assert.True(sim.Artillery.SalvosOnTarget(gun, attacked.Position) > 0, $"Expected shells on {attacked.Id}");
            WaitUntilReady(sim, gun);
            defenders[1].ApplyDamage(defenders[1].Def.HpPerModel * 6f);
        }
    }

    [Fact]
    public void Ai1914_StillFires_AndStaysOnItsRangedTarget()
    {
        var sim = new BattleSim(new BattleSetup(
            "verdun", "Verdun", Alliance.CentralPowers, Alliance.Entente,
            new BattleRegimentSpec[] { new("de_infanterie", 28), new("ah_skoda", 4) },
            new BattleRegimentSpec[] { new("fr_poilu", 28), new("fr_poilu", 28) },
            null, WarYear: 1914));
        sim.AiOverride = (_, _) => { };
        var gun = Battery(sim);

        BattleAi.UpdateArtillery(sim, gun, Alliance.CentralPowers, prioritizeThreatenedObjectives: false);
        var aim = Assert.Single(sim.Artillery.ActiveBarrages).StartPos;
        WaitUntilReady(sim, gun);

        // Shelling has weakened the first target, which alone would make the AI switch.
        var ranged = sim.Squads.Where(s => s.Side == Alliance.Entente).OrderBy(s => s.Position.DistanceTo(aim)).First();
        ranged.ApplyDamage(ranged.Def.HpPerModel * 4f);
        BattleAi.UpdateArtillery(sim, gun, Alliance.CentralPowers, prioritizeThreatenedObjectives: false);
        Assert.Equal(2, sim.Artillery.SalvosOnTarget(gun, ranged.Position));
    }
}
