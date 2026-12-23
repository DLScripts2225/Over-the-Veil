namespace OverTheVeil.Battle.Playtest;

using OverTheVeil.Core;

/// <summary>Named test armies plus a compact text format for custom ones. Pure C#.</summary>
public static class ArmyPresets
{
    public static readonly IReadOnlyDictionary<string, string[]> Named = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
    {
        // The showcase line-ups used by the battle scene.
        ["entente"] = new[] { "fr_poilu", "fr_templars", "gb_markiv", "fr_canon75" },
        ["central"] = new[] { "de_infanterie", "de_ironhex", "ah_golem", "ah_skoda" },
        // Full national rosters (5 regiments each).
        ["france"] = new[] { "fr_poilu", "fr_chasseurs", "fr_canon75", "fr_templars", "fr_cuirassiers" },
        ["britain"] = new[] { "gb_tommy", "gb_vickers", "gb_markiv", "gb_mistwalkers", "gb_sappers" },
        ["germany"] = new[] { "de_infanterie", "de_sturm", "de_minenwerfer", "de_ironhex", "de_alchemists" },
        ["austria"] = new[] { "ah_landwehr", "ah_bosniaks", "ah_skoda", "ah_muddead", "ah_golem" },
        // Mundane-only and Aether-heavy variants, to measure what the supernatural units are worth.
        ["entente_mundane"] = new[] { "fr_poilu", "gb_tommy", "fr_chasseurs", "gb_vickers", "fr_canon75" },
        ["central_mundane"] = new[] { "de_infanterie", "ah_landwehr", "de_sturm", "ah_bosniaks", "de_minenwerfer" },
        ["entente_aether"] = new[] { "fr_templars", "fr_cuirassiers", "gb_mistwalkers", "gb_sappers", "fr_poilu" },
        ["central_aether"] = new[] { "de_ironhex", "de_alchemists", "ah_muddead", "ah_golem", "de_infanterie" },
        // Seven balance-suite pairs.
        ["entente_line"] = new[] { "fr_poilu", "fr_poilu", "gb_tommy", "gb_tommy" },
        ["central_line"] = new[] { "de_infanterie", "de_infanterie", "ah_landwehr", "ah_landwehr" },
        ["entente_combined"] = new[] { "fr_poilu", "fr_poilu", "fr_templars", "gb_markiv", "fr_canon75" },
        ["central_combined"] = new[] { "de_infanterie", "de_infanterie", "de_ironhex", "ah_golem", "ah_skoda" },
        ["entente_arty"] = new[] { "fr_poilu", "fr_poilu", "gb_tommy", "fr_canon75", "fr_canon75" },
        ["central_arty"] = new[] { "de_infanterie", "de_infanterie", "ah_landwehr", "de_minenwerfer", "ah_skoda" },
        ["entente_small"] = new[] { "fr_poilu", "fr_chasseurs" },
        ["central_small"] = new[] { "de_infanterie", "de_sturm" },
        ["entente_large"] = new[] { "fr_poilu", "fr_poilu", "gb_tommy", "gb_tommy", "fr_chasseurs", "gb_vickers", "fr_templars", "fr_canon75" },
        ["central_large"] = new[] { "de_infanterie", "de_infanterie", "ah_landwehr", "ah_landwehr", "de_sturm", "ah_bosniaks", "de_ironhex", "de_minenwerfer" },
    };

    public static readonly (string Name, string Entente, string Central)[] BalancePairs =
    {
        ("line", "entente_line", "central_line"),
        ("mundane", "entente_mundane", "central_mundane"),
        ("combined", "entente_combined", "central_combined"),
        ("arty", "entente_arty", "central_arty"),
        ("super", "entente_aether", "central_aether"),
        ("small", "entente_small", "central_small"),
        ("large", "entente_large", "central_large"),
    };

    /// <summary>Total campaign <see cref="OverTheVeil.Campaign.Army.CombinedStrength"/> of an army.</summary>
    public static float Power(IEnumerable<BattleRegimentSpec> army, int warYear = WarCalendar.StartYear, bool defending = false) =>
        OverTheVeil.Campaign.Army.CombinedStrength(army.Select(r => new OverTheVeil.Campaign.Regiment(r.UnitId, r.ModelCount)), warYear, defending: defending);

    /// <summary>
    /// Trims men one at a time from the squad closest to full strength until attacker/defender power matches <paramref name="targetRatio"/>.
    /// Never trims one-model units.
    /// </summary>
    public static (IReadOnlyList<BattleRegimentSpec> Attacker, IReadOnlyList<BattleRegimentSpec> Defender) MatchPower(
        IReadOnlyList<BattleRegimentSpec> attacker, IReadOnlyList<BattleRegimentSpec> defender, float targetRatio,
        int warYear = WarCalendar.StartYear)
    {
        var atk = attacker.ToList();
        var def = defender.ToList();
        if (targetRatio <= 0f) return (atk, def);

        float curRatio() => Power(atk, warYear) / MathF.Max(1f, Power(def, warYear, defending: true));
        bool trimAttacker = curRatio() > targetRatio;
        var list = trimAttacker ? atk : def;

        while (trimAttacker ? curRatio() > targetRatio : curRatio() < targetRatio)
        {
            int bestIdx = -1;
            float bestFrac = -1f;
            for (int i = 0; i < list.Count; i++)
            {
                var r = list[i];
                var d = UnitRoster.Get(r.UnitId);
                if (d.ModelCount <= 1 || r.ModelCount <= 1) continue;
                float frac = (float)r.ModelCount / d.ModelCount;
                if (frac > bestFrac) { bestFrac = frac; bestIdx = i; }
            }
            if (bestIdx < 0) break;

            float beforeDiff = MathF.Abs(curRatio() - targetRatio);
            var prev = list[bestIdx];
            list[bestIdx] = prev with { ModelCount = prev.ModelCount - 1 };
            float afterDiff = MathF.Abs(curRatio() - targetRatio);
            if (afterDiff > beforeDiff)
            {
                list[bestIdx] = prev;
                break;
            }
        }
        return (atk, def);
    }

    /// <summary>
    /// Parses a preset name, or a custom list like "fr_poilu*2,fr_templars:8,gb_markiv"
    /// (*N repeats a regiment, :N sets its model count; default is the full regiment).
    /// </summary>
    public static IReadOnlyList<BattleRegimentSpec> Parse(string text)
    {
        if (Named.TryGetValue(text.Trim(), out var preset))
            return preset.Select(id => new BattleRegimentSpec(id, UnitRoster.Get(id).ModelCount)).ToList();

        var list = new List<BattleRegimentSpec>();
        foreach (var raw in text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string token = raw;
            int repeat = 1;
            int star = token.IndexOf('*');
            if (star >= 0) { repeat = int.Parse(token[(star + 1)..]); token = token[..star]; }
            int? models = null;
            int colon = token.IndexOf(':');
            if (colon >= 0) { models = int.Parse(token[(colon + 1)..]); token = token[..colon]; }
            var def = UnitRoster.All.FirstOrDefault(u => u.Id == token)
                ?? throw new ArgumentException($"Unknown unit id '{token}'. Valid: {string.Join(", ", UnitRoster.All.Select(u => u.Id))}");
            for (int i = 0; i < repeat; i++)
                list.Add(new BattleRegimentSpec(def.Id, Math.Clamp(models ?? def.ModelCount, 1, def.ModelCount)));
        }
        if (list.Count == 0) throw new ArgumentException($"Army '{text}' is empty. Presets: {string.Join(", ", Named.Keys)}");
        return list;
    }

    /// <summary>Requisition + Aether cost of an army (pro-rated by models), so lop-sided match-ups show in the report.</summary>
    public static (int Req, int Aether) Cost(IEnumerable<BattleRegimentSpec> army)
    {
        float req = 0f, aether = 0f;
        foreach (var r in army)
        {
            var d = UnitRoster.Get(r.UnitId);
            float k = (float)r.ModelCount / d.ModelCount;
            req += d.ReqCost * k;
            aether += d.AetherCost * k;
        }
        return ((int)MathF.Round(req), (int)MathF.Round(aether));
    }
}
