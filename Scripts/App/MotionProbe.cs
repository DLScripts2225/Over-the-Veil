using System.Text;
using Godot;
using OverTheVeil.Battle;
using OverTheVeil.Battle.Playtest;
using OverTheVeil.Core;

namespace OverTheVeil.App;

/// <summary>
/// Records what the battle screen actually draws, frame by frame, to judge how smoothly units move:
/// `--fixed-fps 30 [--write-movie out.avi] -- --motion-probe=central|entente --motion-out=path.csv`.
/// Plays the trailer battle setup, follows the golem (central) or the tank (entente) with the camera,
/// and writes one CSV row per drawn model per frame. Analyse with Tools/Trailer/motion.js.
/// </summary>
public static class MotionProbe
{
    private const string ArgPrefix = "--motion-probe=", OutPrefix = "--motion-out=";
    private const int Frames = 1500, MaxPerMesh = 8;

    public static string? Requested() =>
        OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(ArgPrefix))?[ArgPrefix.Length..];

    public static async Task RunAsync(GameStateNode game, string battleName)
    {
        string outPath = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(OutPrefix))?[OutPrefix.Length..] ?? "motion.csv";
        try
        {
            await game.WaitFrames(5);
            var (setup, star) = battleName == "entente"
                ? (TrailerShotRunner.EntenteAttack, "gb_markiv")
                : (TrailerShotRunner.CentralAttack, "ah_golem");
            var battle = await TrailerShotRunner.LoadBattleAsync(game, setup);
            var sim = battle.GetSim();
            var cam = battle.GetRtsCamera();
            var side = setup.AttackerAlliance;
            var fronts = sim.Objectives.Where(o => o.Kind == ObjectiveKind.FrontSector).ToList();
            int i = 0;
            foreach (var sq in sim.Squads.Where(s => s.Side == side && !s.Def.Has(UnitTrait.Artillery)))
                sim.IssueAssault(sq.Id, fronts[i++ % fronts.Count].Position);
            var atk = new PlaytestCommander(side, PlaytestStrategy.AllOutAssault, useSpells: false);
            var def = new PlaytestCommander(NationInfo.Opponent(side), PlaytestStrategy.Doctrine, false);
            sim.AiOverride = (s, dt) => { atk.Update(s, dt); def.Update(s, dt); };
            sim.SpeedMultiplier = 1f;

            var views = Descendants<RegimentView>(battle).ToList();
            var hero = sim.Squads.First(s => s.Def.Id == star);
            var csv = new StringBuilder("frame,time,squad,unit,mesh,idx,x,y,z,yaw,pitch,roll,phase,step\n");
            for (int f = 0; f < Frames && !sim.IsFinished; f++)
            {
                if (f == Frames / 2) sim.SpeedMultiplier = 1.3f; // the trailer's assault runs a little fast
                if (hero.IsAlive)
                {
                    float y = TerrainTextures.SampleHeight(hero.Position.X, hero.Position.Z);
                    cam.SetView(new Vector3(hero.Position.X, y + 1.5f, hero.Position.Z), 16f, 22f, 90f); // fixed side view
                }
                await game.WaitFrames(1);
                foreach (var view in views) Record(csv, f, sim.ElapsedTime, view);
                csv.Append(f).Append(',').Append(sim.ElapsedTime.ToString("F4")).Append(",SIM,").Append(star).Append(",0,0,")
                    .Append(hero.Position.X.ToString("F4")).Append(',').Append(battle.InterpAlpha.ToString("F4")).Append(',').Append(hero.Position.Z.ToString("F4")).Append(',')
                    .Append(MathF.Atan2(hero.Facing.X, hero.Facing.Z).ToString("F4")).Append(',').Append(hero.PrevPosition.X.ToString("F4")).Append(',')
                    .Append(hero.PrevPosition.Z.ToString("F4")).Append(",0,0\n");
            }
            File.WriteAllText(outPath, csv.ToString());
            GD.Print($"[Motion] wrote {outPath}: finished={sim.IsFinished} time={sim.ElapsedTime:0}s");
        }
        catch (Exception ex)
        {
            GD.PushError($"[Motion] failed: {ex}");
        }
        game.GetTree().Quit();
    }

    private static void Record(StringBuilder csv, int frame, float time, RegimentView view)
    {
        int mesh = 0;
        foreach (var mmi in view.GetChildren().OfType<MultiMeshInstance3D>())
        {
            var mm = mmi.Multimesh;
            for (int k = 0; k < Math.Min(mm.InstanceCount, MaxPerMesh); k++)
            {
                var xf = mm.GetInstanceTransform(k);
                if (xf.Basis.X.LengthSquared() < 1e-6f) continue; // hidden
                var b = xf.Basis.Orthonormalized();
                var e = b.GetEuler();
                var cd = mm.UseCustomData ? mm.GetInstanceCustomData(k) : new Color(0, 0, 0, 0);
                var o = xf.Origin;
                csv.Append(frame).Append(',').Append(time.ToString("F4")).Append(',').Append(view.Squad.Id).Append(',')
                    .Append(view.Squad.Def.Id).Append(',').Append(mesh).Append(',').Append(k).Append(',')
                    .Append(o.X.ToString("F4")).Append(',').Append(o.Y.ToString("F4")).Append(',').Append(o.Z.ToString("F4")).Append(',')
                    .Append(e.Y.ToString("F4")).Append(',').Append(e.X.ToString("F4")).Append(',').Append(e.Z.ToString("F4")).Append(',')
                    .Append(cd.R.ToString("F4")).Append(',').Append(cd.G.ToString("F4")).Append('\n');
            }
            mesh++;
        }
    }

    private static IEnumerable<T> Descendants<T>(Node node) where T : Node
    {
        foreach (Node c in node.GetChildren())
        {
            if (c is T t) yield return t;
            foreach (var d in Descendants<T>(c)) yield return d;
        }
    }
}
