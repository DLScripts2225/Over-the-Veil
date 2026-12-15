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

    public override void _EnterTree() => Instance = this;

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
