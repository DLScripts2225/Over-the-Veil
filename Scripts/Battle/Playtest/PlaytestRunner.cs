namespace OverTheVeil.Battle.Playtest;

using System.Globalization;
using System.Text;
using OverTheVeil.Core;

/// <summary>One match-up to simulate. Army A always fights on the Entente side (south), B on the Central Powers side;
/// spells follow the side, units do not, so any army can be placed on either side.</summary>
public sealed record PlaytestConfig(
    string ArmyA, string ArmyB,
    PlaytestStrategy StrategyA = PlaytestStrategy.Doctrine,
    PlaytestStrategy StrategyB = PlaytestStrategy.Doctrine,
    int Runs = 20, bool SpellsA = true, bool SpellsB = true,
    float MaxSeconds = 900f, int Seed = 1);

public sealed record RegimentResult(string UnitId, int StartModels, int EndModels, bool Routed);

public sealed record PlaytestRun(
    int Index, string Winner, float Seconds, float StrengthA, float StrengthB,
    int ObjectivesA, int ObjectivesB, IReadOnlyList<RegimentResult> A, IReadOnlyList<RegimentResult> B);

/// <summary>Headless, deterministic army-vs-army battles on the real <see cref="BattleSim"/>. Pure C#.</summary>
public static class PlaytestRunner
{
    public const float StepSeconds = 0.05f;

    public static PlaytestSummary Run(PlaytestConfig cfg, Action<string>? log = null)
    {
        var armyA = ArmyPresets.Parse(cfg.ArmyA);
        var armyB = ArmyPresets.Parse(cfg.ArmyB);
        var runs = new List<PlaytestRun>();
        for (int i = 0; i < cfg.Runs; i++)
        {
            var run = RunOne(cfg, armyA, armyB, i);
            runs.Add(run);
            log?.Invoke($"  run {i + 1,3}/{cfg.Runs}: {run.Winner,-4} in {run.Seconds,5:0}s  A {run.StrengthA:P0} / B {run.StrengthB:P0}");
        }
        return new PlaytestSummary(cfg, armyA, armyB, runs);
    }

    /// <summary>Builds a sim with both sides AI-commanded. Run variation comes from the seeded deployment order.</summary>
    public static BattleSim CreateSim(PlaytestConfig cfg, IReadOnlyList<BattleRegimentSpec> armyA, IReadOnlyList<BattleRegimentSpec> armyB, int runIndex)
    {
        var rng = new Random(cfg.Seed * 7919 + runIndex);
        var setup = new BattleSetup("playtest", "Playtest", Alliance.Entente, Alliance.CentralPowers,
            Shuffle(armyA, rng, runIndex), Shuffle(armyB, rng, runIndex), null);
        var sim = new BattleSim(setup);
        var a = new PlaytestCommander(Alliance.Entente, cfg.StrategyA, cfg.SpellsA);
        var b = new PlaytestCommander(Alliance.CentralPowers, cfg.StrategyB, cfg.SpellsB);
        sim.AiOverride = (s, dt) => { a.Update(s, dt); b.Update(s, dt); };
        return sim;
    }

    private static PlaytestRun RunOne(PlaytestConfig cfg, IReadOnlyList<BattleRegimentSpec> armyA, IReadOnlyList<BattleRegimentSpec> armyB, int index)
    {
        var sim = CreateSim(cfg, armyA, armyB, index);
        var startHp = sim.Squads.ToDictionary(s => s.Id, s => s.TotalHp);
        var startModels = sim.Squads.ToDictionary(s => s.Id, s => s.AliveModels);
        while (!sim.IsFinished && sim.ElapsedTime < cfg.MaxSeconds)
            sim.Step(StepSeconds);

        float Strength(Alliance side)
        {
            float start = sim.Squads.Where(s => s.Side == side && s.SpecIndex >= 0).Sum(s => startHp[s.Id]);
            float now = sim.Squads.Where(s => s.Side == side && s.SpecIndex >= 0 && s.IsAlive).Sum(s => s.TotalHp);
            return start <= 0f ? 0f : now / start;
        }
        List<RegimentResult> Regs(Alliance side) => sim.Squads.Where(s => s.Side == side && s.SpecIndex >= 0).OrderBy(s => s.SpecIndex)
            .Select(s => new RegimentResult(s.Def.Id, startModels[s.Id], s.AliveModels, s.IsRouted)).ToList();

        string winner = !sim.IsFinished ? "Draw" : sim.Winner == Alliance.Entente ? "A" : "B";
        return new PlaytestRun(index, winner, sim.ElapsedTime, Strength(Alliance.Entente), Strength(Alliance.CentralPowers),
            sim.Objectives.Count(o => o.Controller == Alliance.Entente), sim.Objectives.Count(o => o.Controller == Alliance.CentralPowers),
            Regs(Alliance.Entente), Regs(Alliance.CentralPowers));
    }

    private static List<BattleRegimentSpec> Shuffle(IReadOnlyList<BattleRegimentSpec> army, Random rng, int runIndex)
    {
        var list = army.ToList();
        if (runIndex == 0) return list; // run 0 keeps the order as written
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
        return list;
    }

    /// <summary>Every strategy for A against every strategy for B: a win-rate grid for finding dominant plans.</summary>
    public static string Matrix(string armyA, string armyB, int runsPerCell, bool spells, float maxSeconds, int seed, Action<string>? log = null)
    {
        var strategies = Enum.GetValues<PlaytestStrategy>();
        var sb = new StringBuilder();
        sb.AppendLine($"# Strategy matrix: {armyA} (A, rows) vs {armyB} (B, columns)");
        sb.AppendLine();
        sb.AppendLine($"Cell = A win % / B win % / draw % over {runsPerCell} runs. Spells {(spells ? "on" : "off")}.");
        sb.AppendLine();
        sb.Append("| A \\ B |");
        foreach (var s in strategies) sb.Append($" {s} |");
        sb.AppendLine();
        sb.Append("|---|");
        foreach (var _ in strategies) sb.Append("---|");
        sb.AppendLine();
        foreach (var sa in strategies)
        {
            sb.Append($"| **{sa}** |");
            foreach (var sbStrat in strategies)
            {
                var sum = Run(new PlaytestConfig(armyA, armyB, sa, sbStrat, runsPerCell, spells, spells, maxSeconds, seed));
                log?.Invoke($"  {sa} vs {sbStrat}: A {sum.WinRateA:P0}  B {sum.WinRateB:P0}  draw {sum.DrawRate:P0}");
                sb.Append($" {sum.WinRateA * 100:0}/{sum.WinRateB * 100:0}/{sum.DrawRate * 100:0} |");
            }
            sb.AppendLine();
        }
        return sb.ToString();
    }
}

public sealed class PlaytestSummary
{
    public PlaytestConfig Config { get; }
    public IReadOnlyList<BattleRegimentSpec> ArmyA { get; }
    public IReadOnlyList<BattleRegimentSpec> ArmyB { get; }
    public IReadOnlyList<PlaytestRun> Runs { get; }

    public PlaytestSummary(PlaytestConfig cfg, IReadOnlyList<BattleRegimentSpec> a, IReadOnlyList<BattleRegimentSpec> b, IReadOnlyList<PlaytestRun> runs)
    {
        Config = cfg; ArmyA = a; ArmyB = b; Runs = runs;
    }

    private float Rate(string w) => Runs.Count == 0 ? 0f : Runs.Count(r => r.Winner == w) / (float)Runs.Count;
    public float WinRateA => Rate("A");
    public float WinRateB => Rate("B");
    public float DrawRate => Rate("Draw");

    public string Report()
    {
        var c = Config;
        var (reqA, aeA) = ArmyPresets.Cost(ArmyA);
        var (reqB, aeB) = ArmyPresets.Cost(ArmyB);
        var sb = new StringBuilder();
        sb.AppendLine($"# Playtest: {c.ArmyA} vs {c.ArmyB}");
        sb.AppendLine();
        sb.AppendLine("| | Army A (Entente side) | Army B (Central side) |");
        sb.AppendLine("|---|---|---|");
        sb.AppendLine($"| Army | {c.ArmyA} | {c.ArmyB} |");
        sb.AppendLine($"| Strategy | {c.StrategyA}{(c.SpellsA ? "" : " (no spells)")} | {c.StrategyB}{(c.SpellsB ? "" : " (no spells)")} |");
        sb.AppendLine($"| Cost (req / aether) | {reqA} / {aeA} | {reqB} / {aeB} |");
        sb.AppendLine($"| **Win rate** | **{WinRateA:P0}** | **{WinRateB:P0}** |");
        sb.AppendLine($"| Avg strength left | {Avg(r => r.StrengthA):P0} | {Avg(r => r.StrengthB):P0} |");
        sb.AppendLine($"| Avg objectives held | {Avg(r => r.ObjectivesA):0.0} | {Avg(r => r.ObjectivesB):0.0} |");
        sb.AppendLine();
        sb.AppendLine($"{Runs.Count} runs, draws (time limit {c.MaxSeconds:0}s) {DrawRate:P0}, average battle {Avg(r => r.Seconds):0}s, seed {c.Seed}.");
        sb.AppendLine();
        UnitTable(sb, "Army A regiments", Runs.SelectMany(r => r.A));
        UnitTable(sb, "Army B regiments", Runs.SelectMany(r => r.B));
        return sb.ToString();
    }

    private float Avg(Func<PlaytestRun, float> f) => Runs.Count == 0 ? 0f : Runs.Average(f);

    private static void UnitTable(StringBuilder sb, string title, IEnumerable<RegimentResult> results)
    {
        sb.AppendLine($"## {title}");
        sb.AppendLine();
        sb.AppendLine("| Unit | Avg survivors | Wiped out | Routed |");
        sb.AppendLine("|---|---|---|---|");
        foreach (var g in results.GroupBy(r => r.UnitId))
        {
            var list = g.ToList();
            float surv = list.Average(r => r.StartModels == 0 ? 0f : (float)r.EndModels / r.StartModels);
            float wiped = list.Count(r => r.EndModels == 0) / (float)list.Count;
            float routed = list.Count(r => r.Routed && r.EndModels > 0) / (float)list.Count;
            sb.AppendLine($"| {UnitRoster.Get(g.Key).Name} | {surv:P0} | {wiped:P0} | {routed:P0} |");
        }
        sb.AppendLine();
    }

    public string Csv()
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder("run,winner,seconds,strength_a,strength_b,objectives_a,objectives_b\n");
        foreach (var r in Runs)
            sb.AppendLine(string.Create(inv, $"{r.Index},{r.Winner},{r.Seconds:0.0},{r.StrengthA:0.000},{r.StrengthB:0.000},{r.ObjectivesA},{r.ObjectivesB}"));
        return sb.ToString();
    }
}
