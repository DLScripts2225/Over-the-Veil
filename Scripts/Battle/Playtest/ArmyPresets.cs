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
    };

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
