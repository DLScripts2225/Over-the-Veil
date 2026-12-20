using Godot;
using OverTheVeil.Battle;
using OverTheVeil.Battle.Playtest;
using OverTheVeil.Campaign;
using OverTheVeil.Core;

namespace OverTheVeil.App;

/// <summary>
/// Films trailer footage with `--write-movie out.avi --fixed-fps 30 -- --trailer-shot=NAME`.
/// `Tools/Trailer/reshoot.ps1` films every shot and cuts the trailer. Shots: menu, campaign, entente, central, defeat, conquest.
/// Prints "[Trailer] MARK name frame" so the edit can cut on exact movie frames.
/// </summary>
public static class TrailerShotRunner
{
    public const string ArgPrefix = "--trailer-shot=";

    public static string? RequestedShot() =>
        OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(ArgPrefix))?[ArgPrefix.Length..];

    public static async Task RunAsync(GameStateNode game, string shot)
    {
        try
        {
            await game.WaitFrames(5);
            switch (shot)
            {
                case "menu": await Film(game, "menu", 150, _ => { }); break;
                case "campaign": await CampaignAsync(game); break;
                case "entente": await AssaultAsync(game, EntenteAttack, new[] { "gb_markiv", "fr_templars", "fr_poilu" }, "gb_arc_tempest", "fr_solar_flare"); break;
                case "central": await AssaultAsync(game, CentralAttack, new[] { "ah_golem", "de_ironhex", "ah_muddead" }, "de_viridian_barrage", "ah_dread_toll"); break;
                case "defeat": await DefeatAsync(game); break;
                case "conquest": await TrailerConquestShot.RunAsync(game); break;
                default: GD.PushError($"[Trailer] Unknown shot '{shot}'"); break;
            }
            Mark("end");
        }
        catch (Exception ex)
        {
            GD.PushError($"[Trailer] {shot} failed: {ex}");
        }
        game.GetTree().Quit();
    }

    internal static readonly BattleSetup EntenteAttack = new(
        "trailer_entente", "Vimy Ridge", Alliance.Entente, Alliance.CentralPowers,
        Specs("fr_poilu", "gb_tommy", "fr_templars", "gb_markiv", "fr_canon75", "fr_chasseurs"),
        Specs("de_infanterie", "de_sturm", "de_minenwerfer", "ah_landwehr", "ah_bosniaks"),
        null, PlayerSide: Alliance.Entente, AttackerMunitions: 140, BattleSeed: 100);

    internal static readonly BattleSetup CentralAttack = new(
        "trailer_central", "Verdun Redoubt", Alliance.CentralPowers, Alliance.Entente,
        Specs("ah_golem", "de_ironhex", "ah_muddead", "de_infanterie", "de_minenwerfer", "de_sturm"),
        Specs("fr_poilu", "gb_tommy", "fr_canon75", "fr_chasseurs", "gb_vickers"),
        null, PlayerSide: Alliance.CentralPowers, AttackerMunitions: 140, BattleSeed: 103);

    private static BattleRegimentSpec[] Specs(params string[] ids) =>
        ids.Select(id => new BattleRegimentSpec(id, UnitRoster.Get(id).ModelCount)).ToArray();

    internal static void Mark(string name) => GD.Print($"[Trailer] MARK {name} {Engine.GetProcessFrames()}");

    internal static async Task Film(GameStateNode game, string name, int frames, Action<float> perFrame)
    {
        Mark(name);
        for (int f = 0; f < frames; f++)
        {
            perFrame(f / (float)Math.Max(1, frames - 1));
            await game.WaitFrames(1);
        }
    }

    private static async Task CampaignAsync(GameStateNode game)
    {
        game.State.StartNewCampaign(Alliance.Entente);
        game.ResetCampaign();
        var sim = game.EnsureCampaign();
        SceneRouter.GoToCampaign(game);
        await game.WaitFrames(20);
        var screen = (CampaignScreen)game.GetTree().CurrentScene;
        var view = screen.GetChildren().OfType<CampaignView>().First();

        await Film(game, "map_wide", 210, t =>
            view.SetCameraView(new Vector3(Mathf.Lerp(-6f, 4f, t), 0f, 0f), Mathf.Lerp(72f, 62f, t)));
        await Film(game, "map_zoom", 150, t =>
        {
            float s = Mathf.SmoothStep(0f, 1f, t);
            view.SetCameraView(new Vector3(Mathf.Lerp(4f, -6f, s), 0f, Mathf.Lerp(0f, 0.5f, s)), Mathf.Lerp(62f, 18f, s));
        });

        view.SetCameraView(new Vector3(-14f, 0f, 1f), 26f);
        screen.ShowProvincePanel("paris");
        await Film(game, "province", 105, t => view.SetCameraView(new Vector3(Mathf.Lerp(-15f, -13f, t), 0f, 1f), 26f));
        screen.HideProvincePanel();

        screen.OnArmyClicked("ent_1");
        var metz = EuropeMapData.GetCity("metz");
        var target = new Vector3(metz.X, 0f, metz.Z);
        await Film(game, "orders", 60, _ =>
        {
            view.SetCameraView(new Vector3(-4.2f, 0f, 0.8f), 15f);
            screen.OnTerrainHovered(target);
        });
        screen.OnCityRightClicked("metz");
        await Film(game, "march", 120, _ => view.SetCameraView(new Vector3(-4.2f, 0f, 0.8f), 15f));
        GD.Print($"[Trailer] pending clash: {sim.PendingClash is not null}");
    }

    internal static async Task<BattleScreen> LoadBattleAsync(GameStateNode game, BattleSetup setup)
    {
        game.State.PendingBattle = setup;
        SceneRouter.GoToBattle(game);
        await game.WaitFrames(25);
        return (BattleScreen)game.GetTree().CurrentScene;
    }

    private static void SetHud(BattleScreen battle, bool visible)
    {
        foreach (var layer in battle.GetChildren().OfType<CanvasLayer>()) layer.Visible = visible;
        foreach (var lines in battle.GetChildren().OfType<BattleOrderOverlay>()) lines.Visible = visible;
        if (!visible) battle.SelectSquads(Array.Empty<string>());
    }

    private static async Task AssaultAsync(GameStateNode game, BattleSetup setup, string[] heroes, string spellA, string spellB)
    {
        var battle = await LoadBattleAsync(game, setup);
        var sim = battle.GetSim();
        var cam = battle.GetRtsCamera();
        var side = setup.AttackerAlliance;
        float back = side == Alliance.Entente ? 180f : 0f; // camera behind the attackers
        float sign = side == Alliance.Entente ? -1f : 1f;
        var fronts = sim.Objectives.Where(o => o.Kind == ObjectiveKind.FrontSector).ToList();
        var mine = sim.Squads.Where(s => s.Side == side).ToList();

        // 1. Paused planning view with every order drawn on the field.
        int i = 0;
        foreach (var sq in mine.Where(s => !s.Def.Has(UnitTrait.Artillery)))
            sim.IssueAssault(sq.Id, fronts[i++ % fronts.Count].Position);
        battle.SelectSquads(mine.Select(s => s.Id));
        await Film(game, "plan", 90, t => cam.SetView(new Vector3(0f, 0f, sign * 12f), Mathf.Lerp(60f, 50f, t), 42f, back + Mathf.Lerp(-10f, 6f, t)));

        // 2. Hero close-ups with the interface hidden.
        sim.SpeedMultiplier = 1f;
        var commanders = Commanders(side, defenderSpells: false);
        sim.AiOverride = commanders;
        var advanceGoals = mine.ToDictionary(s => s.Id, s => s.TargetPos);
        SetHud(battle, false);
        await game.WaitFrames(20);
        foreach (var id in heroes)
        {
            var sq = mine.FirstOrDefault(s => s.Def.Id == id && s.IsAlive);
            if (sq is null) { GD.Print($"[Trailer] {id} already lost"); continue; }
            float yaw = Mathf.RadToDeg(Mathf.Atan2(sq.Facing.X, sq.Facing.Z));
            // Infantry stand among shelters and wire: film them steeply, from the side away from the golem.
            bool crowded = id is "de_ironhex" or "ah_muddead";
            float pitch = crowded ? 36f : 18f, turn = crowded ? -1f : 1f;
            // The Mark IV would halt to shoot at whatever is in range; for its close-up it keeps rolling over the trenches.
            bool keepRolling = id == "gb_markiv";
            if (keepRolling)
            {
                var goal = advanceGoals[sq.Id];
                if (sq.Order != OrderKind.Assault) sim.IssueAssault(sq.Id, goal);
                sim.AiOverride = (s, dt) =>
                {
                    commanders(s, dt);
                    if (sq.IsAlive && sq.Order != OrderKind.Assault) s.IssueAssault(sq.Id, goal);
                };
            }
            await Film(game, $"hero_{id}", 90, t => cam.SetView(Ground(sq, 1.3f), Mathf.Lerp(12f, 8.5f, t), pitch, yaw + turn * Mathf.Lerp(48f, 18f, t)));
            if (keepRolling) sim.AiOverride = commanders;
        }
        SetHud(battle, true);
        battle.SelectSquads(mine.Select(s => s.Id));

        // 3. Barrage, then over the top.
        sim.SpeedMultiplier = 1.3f;
        var gun = mine.FirstOrDefault(s => s.Def.Has(UnitTrait.Artillery));
        if (gun is not null)
            sim.Artillery.TryOrderFire(sim, gun.Id, ArtilleryFireMode.CreepingBarrage, fronts[0].Position, fronts[1].Position);
        var lead = mine.First(s => !s.Def.Has(UnitTrait.Artillery));
        await Film(game, "assault", 180, t => cam.SetView(Ground(lead, 1f), Mathf.Lerp(34f, 22f, t), 24f, back + Mathf.Lerp(24f, -14f, t)));

        sim.AiOverride = Commanders(side, defenderSpells: true);
        SetHud(battle, false);
        // 4. Spells cast on the nearest enemy.
        foreach (var spell in new[] { spellA, spellB })
        {
            var victim = sim.Squads.Where(s => s.Side != side && s.IsCombatEffective)
                .OrderBy(s => mine.Where(m => m.IsAlive).Min(m => m.Position.DistanceTo(s.Position))).FirstOrDefault();
            if (victim is null || sim.IsFinished) { GD.Print($"[Trailer] no target for {spell}"); break; }
            sim.Aether.Add(side, 100f);
            var focus = Ground(victim, 1f);
            bool cast = false;
            await Film(game, spell, 105, t =>
            {
                if (!cast && t > 0.12f) { cast = true; GD.Print($"[Trailer] cast {spell}: {sim.TryCastSpell(side, spell, victim.Position)}"); }
                cam.SetView(focus, Mathf.Lerp(30f, 24f, t), 46f, back + Mathf.Lerp(-30f, 10f, t));
            });
        }

        // 5. Skip ahead to the decisive capture and film the real ending.
        SetHud(battle, true);
        bool Decisive() => sim.Squads.Count(q => q.Side != side && q.IsCombatEffective) <= 1 || sim.Objectives.Any(o => o.Controller != side && o.CaptureProgress > 0.7f
            && (o.Kind == ObjectiveKind.CommandTrench || fronts.Count(f => f.Controller == side) >= 1));
        await FilmEndingAsync(game, battle, Decisive, "victory", back);
    }

    private static async Task DefeatAsync(GameStateNode game)
    {
        var setup = new BattleSetup("trailer_defeat", "Passchendaele Bog", Alliance.Entente, Alliance.CentralPowers,
            Specs("fr_poilu", "gb_tommy"),
            Specs("de_infanterie", "de_sturm", "de_minenwerfer", "de_ironhex", "ah_muddead", "ah_landwehr"),
            null, PlayerSide: Alliance.Entente, BattleSeed: 102);
        var battle = await LoadBattleAsync(game, setup);
        var sim = battle.GetSim();
        sim.SpeedMultiplier = 1f;
        sim.AiOverride = Commanders(Alliance.Entente);
        await FilmEndingAsync(game, battle, () => sim.ElapsedTime > 9f, "defeat", 180f);
    }

    private static Action<BattleSim, float> Commanders(Alliance attacker, bool defenderSpells = true)
    {
        var atk = new PlaytestCommander(attacker, PlaytestStrategy.AllOutAssault, useSpells: false);
        var def = new PlaytestCommander(NationInfo.Opponent(attacker), PlaytestStrategy.Doctrine, defenderSpells);
        return (s, dt) => { atk.Update(s, dt); def.Update(s, dt); };
    }

    private static async Task FilmEndingAsync(GameStateNode game, BattleScreen battle, Func<bool> nearlyOver, string name, float back)
    {
        var sim = battle.GetSim();
        var cam = battle.GetRtsCamera();
        for (int f = 0; f < 700 && !sim.IsFinished && !nearlyOver(); f++)
        {
            for (int s = 0; s < 40 && !sim.IsFinished && !nearlyOver(); s++) sim.Step(0.05f);
            await game.WaitFrames(1);
        }
        var hot = sim.Objectives.OrderByDescending(o => o.AttackersInZone).First().Position;
        var focus = new Vector3(hot.X * 0.6f, 1f, hot.Z * 0.6f);
        Mark(name);
        for (int f = 0; f < 600 && !sim.IsFinished; f++)
        {
            cam.SetView(focus, 38f, 32f, back + f * 0.05f);
            await game.WaitFrames(1);
        }
        Mark($"{name}_result");
        GD.Print($"[Trailer] {name}: finished={sim.IsFinished} winner={sim.Winner} reason={sim.WinReason} time={sim.ElapsedTime:0}s");
        await game.WaitFrames(90);
    }

    private static Vector3 Ground(SquadState sq, float height) =>
        new(sq.Position.X, TerrainTextures.SampleHeight(sq.Position.X, sq.Position.Z) + height, sq.Position.Z);
}
