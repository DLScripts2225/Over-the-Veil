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

    public static string DefaultSavePath => ProjectSettings.GlobalizePath("user://campaign_save.json");
    public bool HasSaveFile() => System.IO.File.Exists(DefaultSavePath);

    public void SaveCurrentCampaign()
    {
        var sim = EnsureCampaign();
        CampaignPersistence.SaveToFile(DefaultSavePath, State, sim);
    }

    public bool LoadSavedCampaign()
    {
        if (!HasSaveFile()) return false;
        try
        {
            Campaign = CampaignPersistence.LoadFromFile(DefaultSavePath, State);
            return true;
        }
        catch (Exception ex)
        {
            GD.PushError($"[SaveLoad] Failed to load campaign: {ex.Message}");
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

        if (OS.GetCmdlineUserArgs().Contains("--capture-screenshots"))
            _ = CaptureScreenshotsAsync();
        else if (OS.GetCmdlineUserArgs().Contains("--capture-battle-video"))
            _ = CaptureBattleVideoAsync();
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

    private async Task WaitFrames(int count)
    {
        for (int i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private void SaveShot(string path)
    {
        GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"[Screenshot] {path}");
    }
}
