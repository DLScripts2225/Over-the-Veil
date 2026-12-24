using Godot;
using OverTheVeil.Battle;
using OverTheVeil.Campaign;
using OverTheVeil.Core;

namespace OverTheVeil.App;

/// <summary>Autoload "Game": owns the persistent GameState and CampaignSim across scene changes.</summary>
public partial class GameStateNode : Node
{
    public static GameStateNode Instance { get; private set; } = null!;

    public GameState State { get; } = new();
    public CampaignSim? Campaign { get; private set; }
    public Audio.AudioManager Audio { get; private set; } = null!;

    public CampaignSim EnsureCampaign()
    {
        if (!State.CampaignActive)
        {
            State.StartNewCampaign(Alliance.Entente);
            Campaign = new CampaignSim(State);
        }
        return Campaign ??= new CampaignSim(State);
    }

    public void ResetCampaign() => Campaign = null;

    /// <summary>The game is filming itself: no questions, and the player's saves are left alone.</summary>
    public static bool IsCaptureRun { get; } = TrailerShotRunner.RequestedShot() is not null
        || OS.GetCmdlineUserArgs().Concat(OS.GetCmdlineArgs()).Any(a => a.StartsWith("--capture-", StringComparison.Ordinal));

    public SaveSlots Saves { get; } = new(ProjectSettings.GlobalizePath("user://"));

    /// <summary>False if the last autosave could not be written.</summary>
    public bool AutosaveWorked { get; private set; } = true;

    /// <summary>Saves the running campaign, if there is one that can go on. Returns false only if writing failed.</summary>
    public bool Autosave()
    {
        if (IsCaptureRun || !State.CampaignActive || Campaign is null || Campaign.IsCampaignOver) return true;
        return AutosaveWorked = SaveCampaign(SaveSlot.Auto);
    }

    public bool SaveCampaign(SaveSlot slot) => Try("save", () => Saves.Save(slot, State, EnsureCampaign()));

    public bool LoadCampaign(SaveSlot slot) => Try("load", () => Campaign = Saves.Load(slot, State));

    /// <summary>Drops the running campaign for a new one, which starts when the map opens. The last autosave is kept.</summary>
    public void StartNewCampaign(Alliance player)
    {
        Try("set aside", Saves.SetAutosaveAside);
        ResetCampaign();
        State.StartNewCampaign(player);
    }

    private static bool Try(string what, Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (Exception ex)
        {
            GD.PushError($"[SaveLoad] Could not {what} the campaign: {ex.Message}");
            return false;
        }
    }

    public override void _EnterTree()
    {
        Instance = this;
        Audio = new Audio.AudioManager { Name = "AudioManager" };
        AddChild(Audio);
    }

    public override void _Ready()
    {
        var errors = UnitRoster.Validate();
        if (errors.Count == 0)
            GD.Print($"[Over the Veil] Roster OK: {UnitRoster.All.Count} units.");
        else
            foreach (var e in errors) GD.PushError($"[Roster] {e}");

        UI.WarRoomTheme.Apply();
        PlayerSettings.Load(GetTree());

        if (OS.GetCmdlineUserArgs().Contains("--capture-shots") || OS.GetCmdlineArgs().Contains("--capture-shots"))
            _ = VerifyShotsRunner.RunAsync(this);
        else if (OrderShotRunner.Requested())
            _ = OrderShotRunner.RunAsync(this);
        else if (AttackShotRunner.Requested())
            _ = AttackShotRunner.RunAsync(this);
        else if (OS.GetCmdlineUserArgs().Contains("--capture-screenshots"))
            _ = CaptureScreenshotsAsync();
        else if (PerfCaptureRunner.Requested())
            _ = PerfCaptureRunner.RunAsync(this);
        else if (OS.GetCmdlineUserArgs().Contains("--capture-battle-video"))
            _ = CaptureBattleVideoAsync();
        else if (OS.GetCmdlineUserArgs().Contains("--capture-showcase-video"))
            _ = CaptureShowcaseVideoAsync();
        else if (OS.GetCmdlineUserArgs().Contains("--capture-playtest-review"))
            _ = CapturePlaytestReviewAsync();
        else if (OS.GetCmdlineUserArgs().Contains("--capture-extended-showcase"))
            _ = CaptureExtendedShowcaseAsync();
        else if (OS.GetCmdlineUserArgs().Contains("--capture-procedural-review"))
            _ = CaptureProceduralReviewAsync();
        else if (OS.GetCmdlineUserArgs().Contains("--capture-full-game-showcase"))
            _ = CaptureFullGameShowcaseAsync();
        else if (TrailerShotRunner.RequestedShot() is { } trailerShot)
            _ = TrailerShotRunner.RunAsync(this, trailerShot);
        else if (PortraitStudio.Requested())
            _ = PortraitStudio.RunAsync(this);
        else if (MotionProbe.Requested() is { } motionProbe)
            _ = MotionProbe.RunAsync(this, motionProbe);
        else if (SoldierModelImporter.Requested() is { } soldierModel)
            SoldierModelImporter.Run(this, soldierModel);
        else if (MachineModelImporter.Requested() is { } machineModel)
            MachineModelImporter.Run(this, machineModel);
        else if (GroundTileImporter.Requested() is { } groundTiles)
            GroundTileImporter.Run(this, groundTiles);
        else if (StructureModelImporter.Requested() is { } structures)
            StructureModelImporter.Run(this, structures);
        else if (MapReliefImporter.Requested() is { } mapRelief)
            MapReliefImporter.Run(this, mapRelief);
    }

    private async Task CaptureScreenshotsAsync()
    {
        const string outDir = @"C:\Game Screenshots";
        System.IO.Directory.CreateDirectory(outDir);

        State.StartNewCampaign(Alliance.Entente);
        EnsureCampaign();
        SceneRouter.GoToCampaign(this);
        await WaitFrames(8);
        SaveShot(System.IO.Path.Combine(outDir, "01_campaign_map.png"));
        var campaignView = GetTree().CurrentScene?.GetChildren().OfType<CampaignView>().FirstOrDefault();
        if (campaignView is not null)
        {
            campaignView.SetCameraView(new Vector3(4f, 0f, 1f), 10f);
            await WaitFrames(6);
            SaveShot(System.IO.Path.Combine(outDir, "01b_campaign_closeup.png"));
        }

        State.PendingBattle = null; // triggers showcase battle in BattleScreen
        SceneRouter.GoToBattle(this);
        await WaitFrames(30); // let volumetric fog / SSIL temporal accumulation settle

        if (GetTree().CurrentScene is BattleScreen battle)
        {
            var cam = battle.GetRtsCamera();
            cam.SetView(new Vector3(0f, 1.5f, 0f), 68f, 30f, -18f);
            await WaitFrames(20);
            SaveShot(System.IO.Path.Combine(outDir, "02_battlefield_overview.png"));

            cam.SetView(new Vector3(-7.5f, 1.0f, -31.5f), 9.5f, 19f, 26f);
            await WaitFrames(5);
            SaveShot(System.IO.Path.Combine(outDir, "03_units_zoom_entente.png"));

            cam.SetView(new Vector3(5.5f, 1.2f, 32f), 11f, 20f, 154f);
            await WaitFrames(5);
            SaveShot(System.IO.Path.Combine(outDir, "04_units_zoom_central.png"));

            cam.SetView(new Vector3(3f, 0.0f, -15f), 7.5f, 28f, 20f);
            await WaitFrames(20);
            SaveShot(System.IO.Path.Combine(outDir, "05_trench_closeup.png"));

            cam.SetView(new Vector3(-22f, 1.5f, 0f), 14f, 22f, 200f);
            await WaitFrames(20);
            SaveShot(System.IO.Path.Combine(outDir, "06_objective_flag.png"));

            // Unit close-ups, framed on each regiment's front.
            foreach (var (tag, file, dist, height) in new[]
            {
                ("ah_golem", "07_prague_golem.png", 7.5f, 2.0f),
                ("fr_templar", "08_templars_marne.png", 6f, 1.1f),
                ("fr_poilu", "09_poilu_line.png", 6.5f, 1.0f),
                ("de_infantry", "10_feldgrau_line.png", 6.5f, 1.0f),
                ("de_ironhex", "11_iron_hex.png", 6f, 1.1f),
            })
            {
                var view = battle.Views.FirstOrDefault(v => v.Squad.Def.VisualTag == tag && v.Squad.IsAlive);
                if (view is null) continue;
                var p = view.Squad.Position;
                var f = view.Squad.Facing;
                float groundY = Battle.TerrainTextures.SampleHeight(p.X, p.Z);
                cam.SetView(new Vector3(p.X, groundY + height, p.Z), dist, 18f, Mathf.RadToDeg(Mathf.Atan2(f.X, f.Z)) + 28f);
                await WaitFrames(12);
                SaveShot(System.IO.Path.Combine(outDir, file));
            }
        }

        GD.Print($"[Over the Veil] Saved screenshots to {outDir}");
        GetTree().Quit();
    }

    private async Task CaptureBattleVideoAsync()
    {
        await WaitFrames(2);
        if (GetTree().CurrentScene is not BattleScreen)
        {
            State.PendingBattle = null;
            SceneRouter.GoToBattle(this);
            await WaitFrames(6);
        }

        if (GetTree().CurrentScene is not BattleScreen battle)
        {
            GD.PushError("[VideoCapture] Failed to load BattleScreen.");
            GetTree().Quit();
            return;
        }

        var sim = battle.GetSim();
        var cam = battle.GetRtsCamera();
        sim.SpeedMultiplier = 2.0f;

        // Initial tactical orders for Entente squads
        var firstEnemy = sim.Squads.FirstOrDefault(s => s.Side == Alliance.CentralPowers && s.IsCombatEffective);
        foreach (var sq in sim.Squads.Where(s => s.Side == Alliance.Entente && s.IsCombatEffective))
        {
            if (sq.Def.Has(UnitTrait.Artillery) && firstEnemy is not null)
                sim.IssueAttack(sq.Id, firstEnemy.Id);
            else if (sq.Def.VisualTag == "fr_poilu")
                sim.IssueMove(sq.Id, new Vec2(-12f, -6f));
            else if (sq.Def.VisualTag == "fr_templar")
                sim.IssueMove(sq.Id, new Vec2(-2f, 2f));
            else if (sq.Def.VisualTag == "gb_markiv")
                sim.IssueMove(sq.Id, new Vec2(4f, 6f));
            else if (firstEnemy is not null)
                sim.IssueAttack(sq.Id, firstEnemy.Id);
        }

        Vector3 trackFocus = new(0f, 1.0f, 4f);
        int postFinishFrames = -1;

        for (int frame = 0; frame < 660; frame++)
        {
            if (frame % 60 == 0 && !sim.IsFinished)
            {
                foreach (var sq in sim.Squads.Where(s => s.Side == Alliance.Entente && s.IsCombatEffective && s.Order == OrderKind.Hold))
                {
                    var target = sim.Squads
                        .Where(e => e.Side == Alliance.CentralPowers && e.IsCombatEffective)
                        .OrderBy(e => e.Position.DistanceTo(sq.Position))
                        .FirstOrDefault();
                    if (target is not null) sim.IssueAttack(sq.Id, target.Id);
                }

                var leadAlly = sim.Squads.FirstOrDefault(s => s.Side == Alliance.Entente && s.IsCombatEffective && !s.Def.Has(UnitTrait.Artillery));
                if (leadAlly is not null)
                    sim.TryCastSpell(Alliance.Entente, "fr_aegis_sigil", leadAlly.Position);

                var leadEnemy = sim.Squads.FirstOrDefault(s => s.Side == Alliance.CentralPowers && s.IsCombatEffective);
                if (leadEnemy is not null)
                    sim.TryCastSpell(Alliance.Entente, "fr_solar_flare", leadEnemy.Position);
            }

            if (frame < 150)
            {
                float t = frame / 150f;
                cam.SetView(new Vector3(0f, 1.2f, 0f), Mathf.Lerp(62f, 54f, t), Mathf.Lerp(32f, 28f, t), Mathf.Lerp(-24f, -6f, t));
            }
            else if (frame < 330)
            {
                float t = (frame - 150) / 180f;
                var focus = new Vector3(Mathf.Lerp(-2f, 0f, t), 1.0f, Mathf.Lerp(-4f, 4f, t));
                cam.SetView(focus, Mathf.Lerp(54f, 22f, t), Mathf.Lerp(28f, 20f, t), Mathf.Lerp(-6f, 24f, t));
                trackFocus = focus;
            }
            else if (frame < 510)
            {
                float t = (frame - 330) / 180f;
                var active = sim.Squads.Where(s => s.IsCombatEffective && !s.Def.Has(UnitTrait.Artillery)).ToList();
                if (active.Count > 0)
                {
                    float avgX = active.Average(s => s.Position.X);
                    float avgZ = active.Average(s => s.Position.Z);
                    float gy = TerrainTextures.SampleHeight(avgX, avgZ);
                    trackFocus = trackFocus.Lerp(new Vector3(avgX, gy + 1.0f, avgZ), 0.04f);
                }
                cam.SetView(trackFocus, 18f, 17f, Mathf.Lerp(24f, 62f, t));
            }
            else
            {
                float t = (frame - 510) / 150f;
                var focus = trackFocus.Lerp(new Vector3(0f, 1.5f, 0f), t);
                cam.SetView(focus, Mathf.Lerp(18f, 58f, t), Mathf.Lerp(17f, 30f, t), Mathf.Lerp(62f, 18f, t));
            }

            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            if (sim.IsFinished)
            {
                if (postFinishFrames < 0) postFinishFrames = 45;
                if (--postFinishFrames <= 0) break;
            }
        }

        GD.Print("[VideoCapture] Finished battle video capture.");
        GetTree().Quit();
    }

    private async Task CaptureShowcaseVideoAsync()
    {
        // Phase A: 1914 European Campaign Map (strategic -> seamless zoom -> 3D tactical pan)
        State.StartNewCampaign(Alliance.Entente);
        EnsureCampaign();
        SceneRouter.GoToCampaign(this);
        await WaitFrames(12);

        var campaignView = GetTree().CurrentScene?.GetChildren().OfType<CampaignView>().FirstOrDefault();
        if (campaignView is not null)
        {
            // Refresh with an army selected so crimson enemy ZoC rings & MP boundary are visible
            if (Campaign is not null)
                campaignView.Refresh(Campaign, "ent_1");
            for (int f = 0; f < 75; f++)
            {
                float t = f / 74f;
                var focus = new Vector3(Mathf.Lerp(-12f, 8f, t), 0f, Mathf.Lerp(-4f, 2f, t));
                campaignView.SetCameraView(focus, 66f);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            // Smooth strategic -> tactical zoom sweep (mipmapped borders, smooth city/label scaling)
            for (int f = 0; f < 80; f++)
            {
                float t = Mathf.SmoothStep(0f, 1f, f / 79f);
                var focus = new Vector3(Mathf.Lerp(8f, -6f, t), 0f, Mathf.Lerp(2f, -2f, t));
                campaignView.SetCameraView(focus, Mathf.Lerp(66f, 16f, t));
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            // Low-altitude tactical pan across France, Belgium, Vosges & Alps with enemy ZoC visible
            for (int f = 0; f < 75; f++)
            {
                float t = f / 74f;
                var focus = new Vector3(Mathf.Lerp(-16f, 10f, t), 0f, Mathf.Lerp(-6f, 5f, t));
                campaignView.SetCameraView(focus, 17f);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }

        // Phase B: Trench Battle Showcase (Over the Top, Artillery Barrages, Aether Spells)
        State.PendingBattle = null;
        SceneRouter.GoToBattle(this);
        await WaitFrames(20);

        if (GetTree().CurrentScene is BattleScreen battle)
        {
            var sim = battle.GetSim();
            var cam = battle.GetRtsCamera();
            sim.IsPaused = false;
            sim.SpeedMultiplier = 2.0f;

            var gun = sim.Squads.FirstOrDefault(s => s.Side == Alliance.Entente && s.Def.Has(UnitTrait.Artillery));
            foreach (var sq in sim.Squads.Where(s => s.Side == Alliance.Entente && s.IsCombatEffective))
            {
                if (sq.Def.Has(UnitTrait.Artillery)) continue;
                if (sq.Def.VisualTag == "fr_poilu")
                    sim.IssueAssault(sq.Id, new Vec2(-6f, 15f));
                else if (sq.Def.VisualTag == "fr_templar")
                    sim.IssueAssault(sq.Id, new Vec2(2f, 12f));
                else
                    sim.IssueMove(sq.Id, new Vec2(8f, 6f));
            }

            if (gun is not null)
            {
                sim.Artillery.TryOrderFire(sim, gun.Id, ArtilleryFireMode.SmokeBarrage, new Vec2(-12f, 2f), new Vec2(12f, 4f));
            }

            for (int f = 0; f < 300; f++)
            {
                if (f == 75 && gun is not null)
                    sim.Artillery.TryOrderFire(sim, gun.Id, ArtilleryFireMode.CreepingBarrage, new Vec2(-4f, 10f), new Vec2(4f, 20f));
                if (f == 165 && gun is not null)
                    sim.Artillery.TryOrderFire(sim, gun.Id, ArtilleryFireMode.PointBombardment, new Vec2(0f, 16f), new Vec2(0f, 16f));
                if (f == 90)
                    sim.TryCastSpell(Alliance.Entente, "fr_aegis_sigil", new Vec2(-2f, 4f));
                if (f == 180)
                    sim.TryCastSpell(Alliance.Entente, "fr_solar_flare", new Vec2(0f, 15f));

                if (f < 100)
                {
                    float t = f / 99f;
                    cam.SetView(new Vector3(0f, 1.2f, 0f), Mathf.Lerp(62f, 24f, t), Mathf.Lerp(32f, 22f, t), Mathf.Lerp(-22f, 12f, t));
                }
                else if (f < 220)
                {
                    float t = (f - 100) / 119f;
                    var focus = new Vector3(Mathf.Lerp(-4f, 4f, t), 1.0f, Mathf.Lerp(0f, 12f, t));
                    cam.SetView(focus, Mathf.Lerp(24f, 18f, t), Mathf.Lerp(22f, 18f, t), Mathf.Lerp(12f, 48f, t));
                }
                else
                {
                    float t = (f - 220) / 79f;
                    cam.SetView(new Vector3(0f, 1.2f, 4f), Mathf.Lerp(18f, 52f, t), Mathf.Lerp(18f, 30f, t), Mathf.Lerp(48f, 18f, t));
                }

                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }

        GD.Print("[ShowcaseCapture] Finished campaign + battle showcase capture.");
        GetTree().Quit();
    }

    private async Task CapturePlaytestReviewAsync()
    {
        var outDir = System.IO.Path.GetFullPath(System.IO.Path.Combine(ProjectSettings.GlobalizePath("res://"), "artifacts", "playtest_review"));
        System.IO.Directory.CreateDirectory(outDir);

        // Phase 1: 1914 European Campaign Map Overview (~3.5s / 105 frames @ 30fps)
        State.StartNewCampaign(Alliance.Entente);
        EnsureCampaign();
        SceneRouter.GoToCampaign(this);
        await WaitFrames(15);

        var campaignView = GetTree().CurrentScene?.GetChildren().OfType<CampaignView>().FirstOrDefault();
        if (campaignView is not null)
        {
            if (Campaign is not null)
                campaignView.Refresh(Campaign, "ent_1");

            campaignView.SetCameraView(new Vector3(-2f, 0f, -1f), 68f);
            await WaitFrames(15);
            SaveShot(System.IO.Path.Combine(outDir, "01_europe_overview.png"));

            // Glide gently toward Western/Central Europe overview
            for (int f = 0; f < 45; f++)
            {
                float t = Mathf.SmoothStep(0f, 1f, f / 44f);
                var focus = new Vector3(Mathf.Lerp(-2f, -9f, t), 0f, Mathf.Lerp(-1f, -5f, t));
                campaignView.SetCameraView(focus, Mathf.Lerp(68f, 34f, t));
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            // Phase 2: Coastal anchors, cities, sea lanes, frontlines & armies (~2.0s / 60 frames)
            campaignView.SetCameraView(new Vector3(-9f, 0f, -5f), 34f);
            await WaitFrames(20);
            SaveShot(System.IO.Path.Combine(outDir, "02_europe_coastal_anchors.png"));
            await WaitFrames(20);

            // Phase 3: Smooth zoom through strategic-to-3D transition (~2.5s / 75 frames)
            bool savedMidZoom = false;
            for (int f = 0; f < 75; f++)
            {
                float t = Mathf.SmoothStep(0f, 1f, f / 74f);
                float zoom = Mathf.Lerp(56f, 16f, t);
                var focus = new Vector3(Mathf.Lerp(-7f, -4f, t), 0f, Mathf.Lerp(-2f, 0f, t));
                campaignView.SetCameraView(focus, zoom);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                if (!savedMidZoom && MathF.Abs(campaignView.CameraController.StrategicBlend - 0.5f) < 0.08f)
                {
                    savedMidZoom = true;
                    SaveShot(System.IO.Path.Combine(outDir, "03_map_zoom_transition.png"));
                }
            }
            if (!savedMidZoom)
                SaveShot(System.IO.Path.Combine(outDir, "03_map_zoom_transition.png"));
        }

        // Phase 4: Trench Battle — active smoke barrage, shell impacts & smoke fade (~7.5s / 225 frames)
        State.PendingBattle = null;
        SceneRouter.GoToBattle(this);
        await WaitFrames(20);

        if (GetTree().CurrentScene is BattleScreen battle)
        {
            var sim = battle.GetSim();
            var cam = battle.GetRtsCamera();
            sim.IsPaused = false;
            sim.SpeedMultiplier = 1.6f;

            var gun = sim.Squads.FirstOrDefault(s => s.Side == Alliance.Entente && s.Def.Has(UnitTrait.Artillery));
            var selectedIds = new List<string>();
            foreach (var sq in sim.Squads.Where(s => s.Side == Alliance.Entente && s.IsCombatEffective))
            {
                if (sq.Def.Has(UnitTrait.Artillery)) continue;
                selectedIds.Add(sq.Id);
                if (sq.Def.VisualTag == "fr_poilu")
                    sim.IssueAssault(sq.Id, new Vec2(-5f, 10f));
                else if (sq.Def.VisualTag == "fr_templar")
                    sim.IssueAssault(sq.Id, new Vec2(3f, 8f));
                else
                    sim.IssueMove(sq.Id, new Vec2(8f, 4f));
            }
            battle.SelectSquads(selectedIds);

            if (gun is not null)
                sim.Artillery.TryOrderFire(sim, gun.Id, ArtilleryFireMode.SmokeBarrage, new Vec2(-10f, 0f), new Vec2(10f, 4f));

            // Additional squad smoke mortar to demonstrate overlap attenuation
            var mortarSq = sim.Squads.FirstOrDefault(s => s.Side == Alliance.Entente && s.IsCombatEffective && !s.Def.Has(UnitTrait.Artillery) && s.SmokeMortarAmmo > 0);
            if (mortarSq is not null)
                sim.TryOrderSquadMortar(mortarSq.Id, SquadMortarKind.Smoke, new Vec2(-2f, 4f));

            // Schedule a direct HE shell burst so impacts & craters appear alongside smoke
            var cpArt = sim.Squads.FirstOrDefault(s => s.Side == Alliance.CentralPowers && s.Def.Has(UnitTrait.Artillery));
            if (cpArt is not null)
                sim.Artillery.TryOrderFire(sim, cpArt.Id, ArtilleryFireMode.PointBombardment, new Vec2(0f, -2f), new Vec2(0f, -2f));

            cam.SetView(new Vector3(0f, 1.0f, 2f), 28f, 28f, -14f);

            for (int f = 0; f < 225; f++)
            {
                if (f == 45 && gun is not null)
                    sim.Artillery.TryOrderFire(sim, gun.Id, ArtilleryFireMode.PointBombardment, new Vec2(2f, 10f), new Vec2(2f, 10f));

                float t = f / 224f;
                cam.SetView(new Vector3(0f, 1.0f, 2f), Mathf.Lerp(28f, 26f, t), 28f, Mathf.Lerp(-14f, 18f, t));
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                if (f == 75)
                    SaveShot(System.IO.Path.Combine(outDir, "04_trench_smoke_barrage.png"));
                else if (f == 210)
                    SaveShot(System.IO.Path.Combine(outDir, "05_trench_smoke_fade.png"));
            }
        }

        GD.Print($"[PlaytestReview] Saved video & 5 review screenshots to {outDir}");
        GetTree().Quit();
    }

    private async Task CaptureExtendedShowcaseAsync()
    {
        var outDir = System.IO.Path.GetFullPath(System.IO.Path.Combine(ProjectSettings.GlobalizePath("res://"), "artifacts", "playtest_review"));
        System.IO.Directory.CreateDirectory(outDir);

        // Part A: Extended 1914 European Campaign Map Tour (390 frames / 13.0s @ 30 FPS)
        State.StartNewCampaign(Alliance.Entente);
        EnsureCampaign();
        SceneRouter.GoToCampaign(this);
        await WaitFrames(12);

        var campaignView = GetTree().CurrentScene?.GetChildren().OfType<CampaignView>().FirstOrDefault();
        if (campaignView is not null)
        {
            if (Campaign is not null)
                campaignView.Refresh(Campaign, "ent_1");

            // 1. Full 1914 Europe Strategic Overview (90 frames / 3.0s)
            for (int f = 0; f < 90; f++)
            {
                float t = Mathf.SmoothStep(0f, 1f, f / 89f);
                var focus = new Vector3(Mathf.Lerp(-6f, 6f, t), 0f, Mathf.Lerp(-2f, 2f, t));
                campaignView.SetCameraView(focus, 72f);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            // 2. Seamless Strategic-to-3D Zoom-In (75 frames / 2.5s)
            for (int f = 0; f < 75; f++)
            {
                float t = Mathf.SmoothStep(0f, 1f, f / 74f);
                var focus = new Vector3(Mathf.Lerp(6f, -10f, t), 0f, Mathf.Lerp(2f, -5f, t));
                campaignView.SetCameraView(focus, Mathf.Lerp(72f, 20f, t));
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            // 3. Western Front, Channel & Alps 3D Flyover (135 frames / 4.5s)
            var waypoints = new[]
            {
                (Pos: new Vector3(-10f, 0f, -5f), Zoom: 20f), // English Channel / Ypres / Brussels
                (Pos: new Vector3(-4f, 0f, 0f),   Zoom: 19f), // Verdun / Metz frontline
                (Pos: new Vector3(2f, 0f, 10f),   Zoom: 21f), // Vosges & snow-dusted Alps
                (Pos: new Vector3(14f, 0f, 9f),   Zoom: 22f), // Vienna / Trieste / Adriatic
            };
            const int segFrames = 45;
            for (int f = 0; f < 135; f++)
            {
                int seg = Math.Min(f / segFrames, waypoints.Length - 2);
                float t = Mathf.SmoothStep(0f, 1f, (f % segFrames) / (float)(segFrames - 1));
                var a = waypoints[seg];
                var b = waypoints[seg + 1];
                campaignView.SetCameraView(a.Pos.Lerp(b.Pos, t), Mathf.Lerp(a.Zoom, b.Zoom, t));
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            // 4. Central/Eastern Europe Pull-Back (90 frames / 3.0s)
            for (int f = 0; f < 90; f++)
            {
                float t = Mathf.SmoothStep(0f, 1f, f / 89f);
                var focus = new Vector3(Mathf.Lerp(14f, 10f, t), 0f, Mathf.Lerp(9f, 0f, t));
                campaignView.SetCameraView(focus, Mathf.Lerp(21f, 54f, t));
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }

        // Part B: Extended Trench Battle Showcase (480 frames / 16.0s @ 30 FPS)
        State.PendingBattle = null;
        SceneRouter.GoToBattle(this);
        await WaitFrames(18);

        if (GetTree().CurrentScene is BattleScreen battle)
        {
            var sim = battle.GetSim();
            var cam = battle.GetRtsCamera();
            sim.IsPaused = false;
            sim.SpeedMultiplier = 1.8f;

            var gun = sim.Squads.FirstOrDefault(s => s.Side == Alliance.Entente && s.Def.Has(UnitTrait.Artillery));
            var cpArt = sim.Squads.FirstOrDefault(s => s.Side == Alliance.CentralPowers && s.Def.Has(UnitTrait.Artillery));
            var selectedIds = new List<string>();
            foreach (var sq in sim.Squads.Where(s => s.Side == Alliance.Entente && s.IsCombatEffective))
            {
                if (sq.Def.Has(UnitTrait.Artillery)) continue;
                selectedIds.Add(sq.Id);
                if (sq.Def.VisualTag == "fr_poilu")
                    sim.IssueAssault(sq.Id, new Vec2(-5f, 10f));
                else if (sq.Def.VisualTag == "fr_templar")
                    sim.IssueAssault(sq.Id, new Vec2(3f, 8f));
                else
                    sim.IssueMove(sq.Id, new Vec2(8f, 4f));
            }
            battle.SelectSquads(selectedIds);

            if (gun is not null)
                sim.Artillery.TryOrderFire(sim, gun.Id, ArtilleryFireMode.SmokeBarrage, new Vec2(-10f, 0f), new Vec2(10f, 4f));
            var mortarSq = sim.Squads.FirstOrDefault(s => s.Side == Alliance.Entente && s.IsCombatEffective && !s.Def.Has(UnitTrait.Artillery) && s.SmokeMortarAmmo > 0);
            if (mortarSq is not null)
                sim.TryOrderSquadMortar(mortarSq.Id, SquadMortarKind.Smoke, new Vec2(-2f, 4f));
            if (cpArt is not null)
                sim.Artillery.TryOrderFire(sim, cpArt.Id, ArtilleryFireMode.PointBombardment, new Vec2(0f, -2f), new Vec2(0f, -2f));

            for (int f = 0; f < 480; f++)
            {
                if (f == 110)
                {
                    if (gun is not null)
                        sim.Artillery.TryOrderFire(sim, gun.Id, ArtilleryFireMode.CreepingBarrage, new Vec2(-6f, 12f), new Vec2(6f, 18f));
                    sim.TryCastSpell(Alliance.Entente, "fr_aegis_sigil", new Vec2(-2f, 4f));
                }
                else if (f == 220)
                {
                    sim.TryCastSpell(Alliance.Entente, "fr_solar_flare", new Vec2(2f, 14f));
                    if (gun is not null)
                        sim.Artillery.TryOrderFire(sim, gun.Id, ArtilleryFireMode.PointBombardment, new Vec2(0f, 15f), new Vec2(0f, 15f));
                }

                if (f < 120)
                {
                    float t = f / 119f;
                    cam.SetView(new Vector3(0f, 1.2f, 0f), Mathf.Lerp(58f, 32f, t), Mathf.Lerp(32f, 25f, t), Mathf.Lerp(-24f, 8f, t));
                }
                else if (f < 240)
                {
                    float t = (f - 120) / 119f;
                    var focus = new Vector3(Mathf.Lerp(-2f, 2f, t), 1.0f, Mathf.Lerp(2f, 8f, t));
                    cam.SetView(focus, Mathf.Lerp(32f, 19f, t), Mathf.Lerp(25f, 19f, t), Mathf.Lerp(8f, 46f, t));
                }
                else if (f < 360)
                {
                    float t = (f - 240) / 119f;
                    cam.SetView(new Vector3(2f, 1.0f, 11f), Mathf.Lerp(19f, 21f, t), Mathf.Lerp(19f, 23f, t), Mathf.Lerp(46f, 86f, t));
                }
                else
                {
                    float t = (f - 360) / 119f;
                    cam.SetView(new Vector3(0f, 1.2f, 4f), Mathf.Lerp(21f, 54f, t), Mathf.Lerp(23f, 31f, t), Mathf.Lerp(86f, 18f, t));
                }

                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }

        GD.Print($"[ExtendedShowcase] Finished extended campaign + battle capture in {outDir}");
        GetTree().Quit();
    }

    internal static BattleSetup MakeReviewBattleSetup(int seed, string sectorName, string terrainType) => new(
        $"review_{seed}",
        sectorName,
        Alliance.Entente,
        Alliance.CentralPowers,
        new BattleRegimentSpec[]
        {
            new("fr_poilu", 28),
            new("fr_templars", 12),
            new("gb_markiv", 1),
            new("fr_canon75", 4),
        },
        new BattleRegimentSpec[]
        {
            new("de_infanterie", 28),
            new("de_ironhex", 12),
            new("ah_muddead", 1),
        },
        null,
        PlayerSide: Alliance.Entente,
        TerrainType: terrainType,
        AttackerMunitions: 140,
        DefenderMunitions: 120,
        DefenderFortLevel: seed == 103 ? 1 : 0,
        BattleSeed: seed);

    private async Task CaptureProceduralReviewAsync()
    {
        var outDir = System.IO.Path.GetFullPath(System.IO.Path.Combine(ProjectSettings.GlobalizePath("res://"), "artifacts", "playtest_review"));
        System.IO.Directory.CreateDirectory(outDir);

        // Seed A (100 = ContestedRidge): close-up proving white halo + cyan square are fixed, then wide overview
        State.PendingBattle = MakeReviewBattleSetup(100, "Vimy Ridge", "plains");
        SceneRouter.GoToBattle(this);
        await WaitFrames(25);
        if (GetTree().CurrentScene is BattleScreen battleA)
        {
            var sim = battleA.GetSim();
            var cam = battleA.GetRtsCamera();
            sim.IsPaused = false;
            sim.SpeedMultiplier = 1.0f;

            var poilu = sim.Squads.FirstOrDefault(s => s.Side == Alliance.Entente && s.Def.VisualTag == "fr_poilu");
            var templar = sim.Squads.FirstOrDefault(s => s.Side == Alliance.Entente && s.Def.VisualTag == "fr_templar");
            var tank = sim.Squads.FirstOrDefault(s => s.Side == Alliance.Entente && s.Def.VisualTag == "gb_tank");
            var sel = new List<string>();
            if (poilu is not null) { sel.Add(poilu.Id); sim.IssueMove(poilu.Id, new Vec2(-8f, -14f)); }
            if (templar is not null) { sel.Add(templar.Id); sim.IssueMove(templar.Id, new Vec2(0f, -14f)); }
            if (tank is not null) { sel.Add(tank.Id); sim.IssueMove(tank.Id, new Vec2(7f, -12f)); }
            battleA.SelectSquads(sel);

            await WaitFrames(60);

            if (poilu is not null)
            {
                float fx = poilu.Position.X + 4.5f;
                float fz = poilu.Position.Z + 1.0f;
                float fy = TerrainTextures.SampleHeight(fx, fz);
                cam.SetView(new Vector3(fx, fy + 1.2f, fz), 17f, 20f, 18f);
            }
            await WaitFrames(15);
            SaveShot(System.IO.Path.Combine(outDir, "01_units_fixed_closeup.png"));

            cam.SetView(new Vector3(0f, 1.5f, 0f), 64f, 38f, -18f);
            await WaitFrames(18);
            SaveShot(System.IO.Path.Combine(outDir, "02_proc_map_seed_a.png"));
        }

        // Seed B (102 = ShellHoleBog): wide overview
        State.PendingBattle = MakeReviewBattleSetup(102, "Passchendaele Bog", "plains");
        SceneRouter.GoToBattle(this);
        await WaitFrames(25);
        if (GetTree().CurrentScene is BattleScreen battleB)
        {
            battleB.GetRtsCamera().SetView(new Vector3(0f, 1.0f, 0f), 64f, 40f, 16f);
            await WaitFrames(18);
            SaveShot(System.IO.Path.Combine(outDir, "03_proc_map_seed_b.png"));
        }

        // Seed C (103 = FortifiedRedoubt): wide overview
        State.PendingBattle = MakeReviewBattleSetup(103, "Verdun Redoubt", "plains");
        SceneRouter.GoToBattle(this);
        await WaitFrames(25);
        if (GetTree().CurrentScene is BattleScreen battleC)
        {
            battleC.GetRtsCamera().SetView(new Vector3(0f, 1.2f, 0f), 64f, 38f, -24f);
            await WaitFrames(18);
            SaveShot(System.IO.Path.Combine(outDir, "04_proc_map_seed_c.png"));
        }

        GD.Print($"[ProceduralReview] Saved 4 verification screenshots to {outDir}");
        GetTree().Quit();
    }

    private async Task CaptureFullGameShowcaseAsync()
    {
        var outDir = System.IO.Path.GetFullPath(System.IO.Path.Combine(ProjectSettings.GlobalizePath("res://"), "artifacts", "playtest_review"));
        System.IO.Directory.CreateDirectory(outDir);

        // 1. Main Menu Screen (60 frames / 2.0s @ 30 FPS)
        await WaitFrames(60);

        // 2. Overall 1914 European Strategic Map (90 frames / 3.0s)
        State.StartNewCampaign(Alliance.Entente);
        EnsureCampaign();
        SceneRouter.GoToCampaign(this);
        await WaitFrames(12);

        if (GetTree().CurrentScene is CampaignScreen campaignScreen)
        {
            var campaignView = campaignScreen.GetChildren().OfType<CampaignView>().FirstOrDefault();
            if (campaignView is not null)
            {
                if (Campaign is not null)
                    campaignView.Refresh(Campaign, "ent_1");

                for (int f = 0; f < 90; f++)
                {
                    float t = Mathf.SmoothStep(0f, 1f, f / 89f);
                    var focus = new Vector3(Mathf.Lerp(-6f, 6f, t), 0f, Mathf.Lerp(-2f, 2f, t));
                    campaignView.SetCameraView(focus, 72f);
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                }

                // 3. Seamless Strategic-to-3D Zoom & Campaign Flyover (165 frames / 5.5s)
                for (int f = 0; f < 60; f++)
                {
                    float t = Mathf.SmoothStep(0f, 1f, f / 59f);
                    var focus = new Vector3(Mathf.Lerp(6f, -10f, t), 0f, Mathf.Lerp(2f, -5f, t));
                    campaignView.SetCameraView(focus, Mathf.Lerp(72f, 20f, t));
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                }

                var waypoints = new[]
                {
                    (Pos: new Vector3(-10f, 0f, -5f), Zoom: 20f), // English Channel / Ypres / Brussels
                    (Pos: new Vector3(-4f, 0f, 0f),   Zoom: 19f), // Verdun / Metz frontline & ZoC
                    (Pos: new Vector3(2f, 0f, 10f),   Zoom: 21f), // Vosges & snow-dusted Alps
                    (Pos: new Vector3(14f, 0f, 9f),   Zoom: 22f), // Vienna / Trieste / Adriatic
                };
                const int segFrames = 35;
                for (int f = 0; f < 105; f++)
                {
                    int seg = Math.Min(f / segFrames, waypoints.Length - 2);
                    float t = Mathf.SmoothStep(0f, 1f, (f % segFrames) / (float)(segFrames - 1));
                    var a = waypoints[seg];
                    var b = waypoints[seg + 1];
                    campaignView.SetCameraView(a.Pos.Lerp(b.Pos, t), Mathf.Lerp(a.Zoom, b.Zoom, t));
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                }

                // 4. Campaign UI Screens: Province Management Panel & Field Manual Modal (120 frames / 4.0s)
                campaignView.SetCameraView(new Vector3(-14f, 0f, 1f), 34f);
                campaignScreen.ShowProvincePanel("paris");
                await WaitFrames(65);
                campaignScreen.HideProvincePanel();

                campaignScreen.SetFieldManualVisible(true);
                await WaitFrames(55);
                campaignScreen.SetFieldManualVisible(false);
            }
        }

        // 5. Trench Battle 1 — Vimy Ridge (ContestedRidge, Seed 100, 360 frames / 12.0s)
        State.PendingBattle = MakeReviewBattleSetup(100, "Vimy Ridge", "plains");
        SceneRouter.GoToBattle(this);
        await WaitFrames(15);

        if (GetTree().CurrentScene is BattleScreen battle1)
        {
            var sim = battle1.GetSim();
            var cam = battle1.GetRtsCamera();

            // Tactical Pause planning overview (45 frames / 1.5s)
            cam.SetView(new Vector3(0f, 1.4f, 0f), 62f, 36f, -18f);
            await WaitFrames(45);

            sim.IsPaused = false;
            sim.SpeedMultiplier = 1.6f;

            var gun = sim.Squads.FirstOrDefault(s => s.Side == Alliance.Entente && s.Def.Has(UnitTrait.Artillery));
            var cpArt = sim.Squads.FirstOrDefault(s => s.Side == Alliance.CentralPowers && s.Def.Has(UnitTrait.Artillery));
            var poilu = sim.Squads.FirstOrDefault(s => s.Side == Alliance.Entente && s.Def.VisualTag == "fr_poilu");
            var sel = new List<string>();
            foreach (var sq in sim.Squads.Where(s => s.Side == Alliance.Entente && s.IsCombatEffective))
            {
                if (sq.Def.Has(UnitTrait.Artillery)) continue;
                sel.Add(sq.Id);
                if (sq.Def.VisualTag == "fr_poilu")
                    sim.IssueAssault(sq.Id, new Vec2(-6f, 8f));
                else if (sq.Def.VisualTag == "fr_templar")
                    sim.IssueAssault(sq.Id, new Vec2(2f, 6f));
                else
                    sim.IssueMove(sq.Id, new Vec2(8f, 2f));
            }
            battle1.SelectSquads(sel);

            if (gun is not null)
                sim.Artillery.TryOrderFire(sim, gun.Id, ArtilleryFireMode.SmokeBarrage, new Vec2(-10f, 0f), new Vec2(10f, 4f));
            var mortarSq = sim.Squads.FirstOrDefault(s => s.Side == Alliance.Entente && s.IsCombatEffective && !s.Def.Has(UnitTrait.Artillery) && s.SmokeMortarAmmo > 0);
            if (mortarSq is not null)
                sim.TryOrderSquadMortar(mortarSq.Id, SquadMortarKind.Smoke, new Vec2(-2f, 4f));
            if (cpArt is not null)
                sim.Artillery.TryOrderFire(sim, cpArt.Id, ArtilleryFireMode.PointBombardment, new Vec2(0f, -6f), new Vec2(0f, -6f));

            for (int f = 0; f < 315; f++)
            {
                if (f == 95)
                {
                    if (gun is not null)
                        sim.Artillery.TryOrderFire(sim, gun.Id, ArtilleryFireMode.CreepingBarrage, new Vec2(-6f, 10f), new Vec2(6f, 16f));
                    sim.TryCastSpell(Alliance.Entente, "fr_aegis_sigil", new Vec2(-2f, 2f));
                }
                else if (f == 180)
                {
                    sim.TryCastSpell(Alliance.Entente, "fr_solar_flare", new Vec2(2f, 12f));
                }

                if (f < 90)
                {
                    float t = f / 89f;
                    var focus = poilu is not null
                        ? new Vector3(poilu.Position.X + 4f, TerrainTextures.SampleHeight(poilu.Position.X, poilu.Position.Z) + 1.1f, poilu.Position.Z + 1f)
                        : new Vector3(0f, 1.2f, -14f);
                    cam.SetView(focus, Mathf.Lerp(17f, 24f, t), Mathf.Lerp(21f, 24f, t), Mathf.Lerp(14f, -12f, t));
                }
                else if (f < 210)
                {
                    float t = (f - 90) / 119f;
                    var focus = new Vector3(Mathf.Lerp(-4f, 4f, t), 1.0f, Mathf.Lerp(-2f, 6f, t));
                    cam.SetView(focus, Mathf.Lerp(24f, 28f, t), Mathf.Lerp(24f, 28f, t), Mathf.Lerp(-12f, 38f, t));
                }
                else
                {
                    float t = (f - 210) / 104f;
                    cam.SetView(new Vector3(0f, 1.3f, 2f), Mathf.Lerp(28f, 58f, t), Mathf.Lerp(28f, 36f, t), Mathf.Lerp(38f, 14f, t));
                }

                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }

        // 6. Trench Battle 2 — Passchendaele Bog (ShellHoleBog, Seed 102, 120 frames / 4.0s)
        State.PendingBattle = MakeReviewBattleSetup(102, "Passchendaele Bog", "plains");
        SceneRouter.GoToBattle(this);
        await WaitFrames(15);
        if (GetTree().CurrentScene is BattleScreen battle2)
        {
            var sim = battle2.GetSim();
            var cam = battle2.GetRtsCamera();
            sim.IsPaused = false;
            sim.SpeedMultiplier = 1.6f;
            var gun = sim.Squads.FirstOrDefault(s => s.Side == Alliance.Entente && s.Def.Has(UnitTrait.Artillery));
            if (gun is not null)
                sim.Artillery.TryOrderFire(sim, gun.Id, ArtilleryFireMode.PointBombardment, new Vec2(0f, 2f), new Vec2(0f, 2f));
            for (int f = 0; f < 105; f++)
            {
                float t = f / 104f;
                cam.SetView(new Vector3(Mathf.Lerp(-6f, 6f, t), 1.1f, 0f), Mathf.Lerp(62f, 52f, t), 39f, Mathf.Lerp(12f, 28f, t));
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }

        // 7. Trench Battle 3 — Verdun Redoubt (FortifiedRedoubt, Seed 103, 120 frames / 4.0s)
        State.PendingBattle = MakeReviewBattleSetup(103, "Verdun Redoubt", "plains");
        SceneRouter.GoToBattle(this);
        await WaitFrames(15);
        if (GetTree().CurrentScene is BattleScreen battle3)
        {
            var sim = battle3.GetSim();
            var cam = battle3.GetRtsCamera();
            sim.IsPaused = false;
            sim.SpeedMultiplier = 1.6f;
            var gun = sim.Squads.FirstOrDefault(s => s.Side == Alliance.Entente && s.Def.Has(UnitTrait.Artillery));
            if (gun is not null)
                sim.Artillery.TryOrderFire(sim, gun.Id, ArtilleryFireMode.SmokeBarrage, new Vec2(-8f, 0f), new Vec2(8f, 2f));
            for (int f = 0; f < 105; f++)
            {
                float t = f / 104f;
                cam.SetView(new Vector3(Mathf.Lerp(6f, -6f, t), 1.2f, 0f), Mathf.Lerp(60f, 50f, t), 38f, Mathf.Lerp(-26f, -10f, t));
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }

        GD.Print($"[FullGameShowcase] Saved full-game playtest video to {outDir}");
        GetTree().Quit();
    }

    internal async Task WaitFrames(int count)
    {
        for (int i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    internal void SaveShot(string path)
    {
        GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"[Screenshot] {path}");
    }
}
