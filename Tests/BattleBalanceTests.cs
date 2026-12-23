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

        Assert.True(atk.Suppression > 9f, $"Expected defender to build meaningful suppression, got {atk.Suppression:F1}");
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

    /// <summary>A French field gun with infantry against a German mortar with infantry; nobody acts unless the test says so.</summary>
    private static (BattleSim Sim, SquadState Gun, SquadState EnemyGun) MakeGunDuel(bool frenchAttack = false)
    {
        var french = new BattleRegimentSpec[] { new("fr_poilu", 28), new("fr_canon75", 4) };
        var german = new BattleRegimentSpec[] { new("de_infanterie", 28), new("de_minenwerfer", 5) };
        var (atk, def) = frenchAttack ? (Alliance.Entente, Alliance.CentralPowers) : (Alliance.CentralPowers, Alliance.Entente);
        var sim = new BattleSim(new BattleSetup("verdun", "Verdun", atk, def,
            frenchAttack ? french : german, frenchAttack ? german : french, null, BattleSeed: 1916));
        sim.AiOverride = (_, _) => { };
        return (sim, sim.Squads.First(s => s.Def.Id == "fr_canon75"), sim.Squads.First(s => s.Def.Id == "de_minenwerfer"));
    }

    private static void Wait(BattleSim sim, float seconds)
    {
        for (float t = 0f; t < seconds; t += 0.05f) sim.Step(0.05f);
    }

    /// <summary>Fires as fast as the crew can reload, at empty ground.</summary>
    private static void FireSalvos(BattleSim sim, SquadState gun, int salvos)
    {
        var aim = new Vec2(45f, 0f);
        for (int i = 0; i < salvos; i++)
        {
            for (int k = 0; k < 1000 && sim.Artillery.GetBatteryState(gun.Id) != ArtilleryBatteryState.Ready; k++) sim.Step(0.05f);
            Assert.True(sim.Artillery.TryOrderFire(sim, gun.Id, ArtilleryFireMode.PointBombardment, aim, aim));
        }
    }

    [Fact]
    public void Battery_IsSpottedOnlyAfterSeveralSalvosAndRangingTime()
    {
        var (sim, gun, _) = MakeGunDuel();
        Assert.False(sim.IsBatterySpotted(gun));
        Wait(sim, sim.Rules.BatteryRangingSeconds + 1f);
        Assert.False(sim.IsBatterySpotted(gun)); // time alone gives nothing away

        FireSalvos(sim, gun, sim.Rules.BatterySpottedSalvos);
        Assert.False(sim.IsBatterySpotted(gun)); // the enemy still has to range
        Wait(sim, sim.Rules.BatteryRangingSeconds * 0.5f);
        FireSalvos(sim, gun, 1);
        Wait(sim, sim.Rules.BatteryRangingSeconds * 0.5f);
        Assert.True(sim.IsBatterySpotted(gun));
    }

    [Fact]
    public void SpottedBattery_IsLostAgain_WhenItMovesOrFallsSilent()
    {
        foreach (bool moves in new[] { true, false })
        {
            var (sim, gun, _) = MakeGunDuel();
            FireSalvos(sim, gun, 3);
            Wait(sim, sim.Rules.BatteryRangingSeconds * 0.6f);
            FireSalvos(sim, gun, 1);
            Wait(sim, sim.Rules.BatteryRangingSeconds * 0.4f);
            Assert.True(sim.IsBatterySpotted(gun));

            if (moves) gun.Position += new Vec2(ArtilleryDispersion.BatteryMoveTolerance + 1f, 0f);
            else Wait(sim, sim.Rules.BatteryQuietSeconds + sim.Rules.BatteryForgetSeconds);
            Assert.False(sim.IsBatterySpotted(gun));
        }
    }

    [Fact]
    public void EnemiesCloseBy_SeeTheGuns()
    {
        var (sim, gun, _) = MakeGunDuel();
        sim.Squads.First(s => s.Side != gun.Side && !s.Def.Has(UnitTrait.Artillery)).Position = gun.Position + new Vec2(0f, sim.Rules.BatterySightRange - 2f);
        Assert.True(sim.IsBatterySpotted(gun));
    }

    [Fact]
    public void Ai_AimsNothingAtAHiddenBattery_ButShellsASpottedOne()
    {
        foreach (bool spotted in new[] { false, true })
        {
            var (sim, gun, enemyGun) = MakeGunDuel();
            foreach (var s in sim.Squads.Where(s => s.Side == gun.Side && s != gun)) s.AliveModels = 0; // only the guns are left to aim at
            if (spotted)
            {
                FireSalvos(sim, gun, 3);
                Wait(sim, sim.Rules.BatteryRangingSeconds * 0.6f);
                FireSalvos(sim, gun, 1);
                Wait(sim, sim.Rules.BatteryRangingSeconds * 0.4f);
            }
            int before = sim.Artillery.GetMunitions(enemyGun.Side);
            BattleAi.UpdateArtillery(sim, enemyGun, enemyGun.Side, prioritizeThreatenedObjectives: true);
            Assert.Equal(spotted, sim.Artillery.GetMunitions(enemyGun.Side) < before);
            var spell = OverTheVeil.Magic.SpellBook.Get("de_viridian_barrage");
            Assert.Equal(spotted, SpellJudge.BestSpot(sim, enemyGun.Side, spell) is not null);
        }
    }

    [Fact]
    public void HiddenBattery_IsTheLastThingInfantryGoesFor()
    {
        var (sim, gun, enemyGun) = MakeGunDuel();
        var raider = sim.Squads.First(s => s.Side == enemyGun.Side && s != enemyGun);
        raider.Position = gun.Position + new Vec2(0f, sim.Rules.BatterySightRange + 5f);
        var infantry = sim.Squads.Where(s => s.Side == gun.Side && s != gun).ToList();
        foreach (var s in infantry) s.Position = raider.Position + new Vec2(40f, 0f);
        Assert.NotEqual(gun, BattleAi.SelectBestTarget(sim, raider));
        foreach (var s in infantry) s.AliveModels = 0;
        Assert.Equal(gun, BattleAi.SelectBestTarget(sim, raider));
    }

    [Fact]
    public void GunPit_ProtectsStandingGuns_ButNotMovingOnes()
    {
        float Harm(bool moving, bool spell)
        {
            var (sim, gun, enemyGun) = MakeGunDuel();
            if (moving) gun.Order = OrderKind.Move;
            Assert.Equal(!moving, gun.IsInGunPit);
            float before = gun.TotalHp;
            if (spell)
            {
                sim.Aether.Add(enemyGun.Side, 100f);
                Assert.True(sim.TryCastSpell(enemyGun.Side, "de_viridian_barrage", gun.Position));
                return before - gun.TotalHp;
            }
            return 100f * BattleSim.PostureShellMult(gun, sim.Rules);
        }
        float share = new BattleRulesConfig().GunPitDamageMult;
        Assert.InRange(share, 0.5f, 0.6f);
        foreach (bool spell in new[] { false, true })
            Assert.Equal(share, Harm(moving: false, spell) / Harm(moving: true, spell), 2);
    }

    [Fact]
    public void GunPit_CutsRealShellDamage()
    {
        float Harm(bool moving)
        {
            var (sim, gun, enemyGun) = MakeGunDuel();
            if (moving) gun.Order = OrderKind.Attack; // no target: stays where it is, out of its pit
            float before = gun.TotalHp;
            sim.Artillery.PendingImpacts.Add(new PendingArtilleryImpact(gun.Position + new Vec2(3f, 0f), ArtillerySystem.SpecFor(enemyGun.Def), enemyGun.Side, false, 0f));
            sim.Artillery.Step(sim, 0.05f);
            return before - gun.TotalHp;
        }
        Assert.True(Harm(moving: true) > 0f);
        Assert.Equal(new BattleRulesConfig().GunPitDamageMult, Harm(false) / Harm(true), 2);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Guns_DeployBehindTheirRearTrench_OutOfReachOfMortarsAndRifles(bool frenchAttack)
    {
        var (sim, gun, enemyGun) = MakeGunDuel(frenchAttack);
        foreach (var g in new[] { gun, enemyGun })
        {
            Assert.True(MathF.Abs(g.Position.Z) > sim.Trenches.Where(t => t.Side == g.Side).Max(t => MathF.Abs(t.Center.Z)));
            foreach (var foe in sim.Squads.Where(s => s.Side != g.Side))
            {
                float distance = foe.Position.DistanceTo(g.Position);
                if (!foe.Def.Has(UnitTrait.Artillery)) Assert.True(distance > MathF.Max(foe.Def.Range, BattleSim.FrontlineMortarRange));
                Assert.True(distance > sim.Rules.BatterySightRange);
            }
        }
    }

    [Fact]
    public void VelocitySteering_SeparatesOverlappingInfantrySmoothly()
    {
        var setup = new BattleSetup(
            "verdun",
            "Verdun",
            Alliance.Entente,
            Alliance.CentralPowers,
            new BattleRegimentSpec[] { new("fr_poilu", 28), new("fr_poilu", 28) },
            new BattleRegimentSpec[] { new("de_infanterie", 28) },
            null,
            PlayerSide: Alliance.Entente,
            TerrainType: "plains",
            BattleSeed: 1916);
        var sim = new BattleSim(setup);
        sim.AiOverride = (_, _) => { };

        var a = sim.Squads[0];
        var b = sim.Squads[1];
        var enemy = sim.Squads[2];
        enemy.Position = new Vec2(0f, 40f);
        a.Position = new Vec2(-0.4f, 0f);
        b.Position = new Vec2(0.4f, 0f);
        a.Order = OrderKind.Hold;
        b.Order = OrderKind.Hold;

        for (int i = 0; i < 40; i++)
            sim.Step(0.05f);

        float dist = a.Position.DistanceTo(b.Position);
        Assert.True(dist > 2.2f, $"Expected velocity steering to separate overlapping squads smoothly, got {dist:F2}m");
    }
}
