using Godot;
using OverTheVeil.App;

namespace OverTheVeil.Battle.Playtest;

/// <summary>
/// Godot entry point for army-vs-army playtests (Scenes/Playtest.tscn). Arguments after "--":
///   --a=ARMY --b=ARMY          preset name or list, e.g. "france" or "fr_poilu*2,fr_templars:8"
///   --sa=STRATEGY --sb=STRATEGY Doctrine | HoldTheLine | AllOutAssault | FlankAndFix | BombardThenAdvance
///   --runs=N --seed=N --max-time=SECONDS --no-spells-a --no-spells-b --no-spells
///   --attacker=a|b|both        which side attacks (default a)
///   --maps=varied|fixed        varied generates a seeded map per run (default fixed)
///   --terrain=plains|forest|river|hills|mountain  --fort=0..4  --munitions=N
///                              (a city with fort N fights at N+1: its garrison is dug in)
///   --front-seconds=S --command-seconds=S  try other capture times (default: the game's rules)
///   --year=1914..1918          war year, sets artillery accuracy (default 1914)
///   --match-power=R            trim men so attacker/defender power = R
///   --suite=balance            run all seven balance pairs
///   --matrix                   every strategy vs every strategy (uses --runs per cell)
///   --watch                    open the real battle scene with both sides AI-commanded instead
///   --out=PATH                 report folder (default res://Playtests)
/// </summary>
public partial class PlaytestScreen : Node
{
    public override void _Ready()
    {
        var args = ParseArgs(OS.GetCmdlineUserArgs());
        try
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var cfg = new PlaytestConfig(
                Get(args, "a", "entente"), Get(args, "b", "central"),
                ParseStrategy(Get(args, "sa", "Doctrine")), ParseStrategy(Get(args, "sb", "Doctrine")),
                int.Parse(Get(args, "runs", args.ContainsKey("matrix") ? "6" : "20")),
                !args.ContainsKey("no-spells-a") && !args.ContainsKey("no-spells"),
                !args.ContainsKey("no-spells-b") && !args.ContainsKey("no-spells"),
                float.Parse(Get(args, "max-time", "900"), inv),
                int.Parse(Get(args, "seed", "1")),
                ParseAttacker(Get(args, "attacker", "a")),
                ParseMapMode(Get(args, "maps", "fixed")),
                Get(args, "terrain", "plains").ToLowerInvariant(),
                int.Parse(Get(args, "fort", "0")),
                int.Parse(Get(args, "munitions", "120")),
                args.TryGetValue("match-power", out var mp) ? float.Parse(mp, inv) : null,
                int.Parse(Get(args, "year", "1914")),
                ParseRules(args));
            bool isBalanceSuite = string.Equals(Get(args, "suite", ""), "balance", StringComparison.OrdinalIgnoreCase);
            if (!isBalanceSuite)
            {
                ArmyPresets.Parse(cfg.ArmyA); // validate early with a readable error
                ArmyPresets.Parse(cfg.ArmyB);
            }

            if (args.ContainsKey("watch"))
            {
                GD.Print($"[Playtest] Watching {cfg.ArmyA} ({cfg.StrategyA}) vs {cfg.ArmyB} ({cfg.StrategyB})");
                PlaytestWatch.Pending = cfg;
                GameStateNode.Instance.State.PendingBattle = PlaytestWatch.CreateSetup(cfg);
                CallDeferred(MethodName.GoToBattle);
                return;
            }

            string outDir = ProjectSettings.GlobalizePath(Get(args, "out", "res://Playtests"));
            System.IO.Directory.CreateDirectory(outDir);
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            var sw = System.Diagnostics.Stopwatch.StartNew();

            if (isBalanceSuite)
            {
                GD.Print($"[Playtest] Balance suite: terrain={cfg.Terrain} fort={cfg.FortLevel} match-power={cfg.MatchPower?.ToString("0.##", inv) ?? "none"} attacker={cfg.Attacker} maps={cfg.MapMode} runs={cfg.Runs} seed={cfg.Seed}");
                var suite = PlaytestRunner.BalanceSuite(cfg, s => GD.Print(s));
                string md = suite.Report();
                string path = System.IO.Path.Combine(outDir, $"balance_{cfg.Terrain}_f{cfg.FortLevel}_s{cfg.Seed}_{stamp}.md");
                System.IO.File.WriteAllText(path, md);
                GD.Print(md);
                GD.Print($"[Playtest] Done in {sw.Elapsed.TotalSeconds:0.0}s. Report: {path}");
            }
            else if (args.ContainsKey("matrix"))
            {
                GD.Print($"[Playtest] Strategy matrix {cfg.ArmyA} vs {cfg.ArmyB}, {cfg.Runs} runs per cell");
                string md = PlaytestRunner.Matrix(cfg.ArmyA, cfg.ArmyB, cfg.Runs, cfg.SpellsA && cfg.SpellsB, cfg.MaxSeconds, cfg.Seed, s => GD.Print(s));
                string path = System.IO.Path.Combine(outDir, $"matrix_{Safe(cfg.ArmyA)}_vs_{Safe(cfg.ArmyB)}_{stamp}.md");
                System.IO.File.WriteAllText(path, md);
                GD.Print(md);
                GD.Print($"[Playtest] Done in {sw.Elapsed.TotalSeconds:0.0}s. Report: {path}");
            }
            else
            {
                GD.Print($"[Playtest] {cfg.ArmyA} ({cfg.StrategyA}) vs {cfg.ArmyB} ({cfg.StrategyB}), {cfg.Runs} runs");
                var summary = PlaytestRunner.Run(cfg, s => GD.Print(s));
                string baseName = $"{Safe(cfg.ArmyA)}_{cfg.StrategyA}_vs_{Safe(cfg.ArmyB)}_{cfg.StrategyB}_{stamp}";
                string mdPath = System.IO.Path.Combine(outDir, baseName + ".md");
                System.IO.File.WriteAllText(mdPath, summary.Report());
                System.IO.File.WriteAllText(System.IO.Path.Combine(outDir, baseName + ".csv"), summary.Csv());
                GD.Print(summary.Report());
                GD.Print($"[Playtest] Done in {sw.Elapsed.TotalSeconds:0.0}s. Report: {mdPath}");
            }
        }
        catch (Exception e) when (e is ArgumentException or FormatException)
        {
            GD.PushError($"[Playtest] {e.Message}");
        }
        GetTree().Quit();
    }

    private void GoToBattle() => SceneRouter.GoToBattle(this);

    private static Dictionary<string, string> ParseArgs(string[] raw)
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var a in raw)
        {
            if (!a.StartsWith("--")) continue;
            int eq = a.IndexOf('=');
            if (eq < 0) d[a[2..]] = "true";
            else d[a[2..eq]] = a[(eq + 1)..].Trim('"');
        }
        return d;
    }

    private static Core.BattleRulesConfig? ParseRules(Dictionary<string, string> args)
    {
        if (!args.ContainsKey("front-seconds") && !args.ContainsKey("command-seconds")) return null;
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var rules = new Core.BattleRulesConfig();
        return rules with
        {
            FrontSectorCaptureSeconds = args.TryGetValue("front-seconds", out var front) ? float.Parse(front, inv) : rules.FrontSectorCaptureSeconds,
            CommandTrenchCaptureSeconds = args.TryGetValue("command-seconds", out var command) ? float.Parse(command, inv) : rules.CommandTrenchCaptureSeconds,
        };
    }

    private static string Get(Dictionary<string, string> d, string key, string fallback) => d.TryGetValue(key, out var v) ? v : fallback;

    private static PlaytestStrategy ParseStrategy(string s) =>
        Enum.TryParse<PlaytestStrategy>(s, true, out var v)
            ? v
            : throw new ArgumentException($"Unknown strategy '{s}'. Valid: {string.Join(", ", Enum.GetNames<PlaytestStrategy>())}");

    private static PlaytestAttacker ParseAttacker(string s) => s.Trim().ToLowerInvariant() switch
    {
        "a" => PlaytestAttacker.A,
        "b" => PlaytestAttacker.B,
        "both" => PlaytestAttacker.Both,
        _ => throw new ArgumentException($"Unknown attacker '{s}'. Valid: a, b, both"),
    };

    private static PlaytestMapMode ParseMapMode(string s) => s.Trim().ToLowerInvariant() switch
    {
        "fixed" => PlaytestMapMode.Fixed,
        "varied" => PlaytestMapMode.Varied,
        _ => throw new ArgumentException($"Unknown maps mode '{s}'. Valid: fixed, varied"),
    };

    private static string Safe(string s) => new(s.Select(ch => char.IsLetterOrDigit(ch) ? ch : '-').Take(40).ToArray());
}
