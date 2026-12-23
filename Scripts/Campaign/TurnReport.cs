namespace OverTheVeil.Campaign;

using OverTheVeil.Core;

/// <summary>What a line of the turn report is about, in the order the report shows them.</summary>
public enum TurnNewsKind { Battle, Hunger, Unrest, Losses, Arrival, Building, EnemyRaised, EnemyMarch }

public sealed record TurnNews(TurnNewsKind Kind, string Text, SectorPoint Where, bool IsBad = false);

/// <summary>What happened between the player's last order and the first of the new turn.</summary>
public sealed class TurnReport(int turn)
{
    private readonly List<TurnNews> _news = new();

    public int Turn { get; } = turn;
    public IEnumerable<TurnNews> News => _news.OrderBy(n => n.Kind);
    public bool IsClosed { get; private set; }

    public void Close() => IsClosed = true;
    internal void Add(TurnNews news) => _news.Add(news);
    internal void RemoveBattle() => _news.RemoveAll(n => n.Kind == TurnNewsKind.Battle);
}

/// <summary>Notes how things stood before the turn ended, and reports what became of them. It only reads the campaign.</summary>
internal sealed class TurnWatch
{
    private const float SmallMove = 1f;
    private const int RestlessOrder = 50; // below this a province yields less

    private readonly CampaignSim _sim;
    private readonly Alliance _player;
    private readonly TurnReport _report;
    private readonly Dictionary<string, int> _men;
    private readonly Dictionary<string, SectorPoint> _places;
    private readonly Dictionary<string, int> _forts, _order;
    private readonly Dictionary<(string City, BuildingType Type), int> _buildings;

    public TurnWatch(CampaignSim sim, Alliance player, TurnReport report)
    {
        (_sim, _player, _report) = (sim, player, report);
        _men = Field(player).ToDictionary(a => a.Id, a => a.TotalModels);
        _places = sim.Armies.ToDictionary(a => a.Id, a => a.WorldPos);
        _forts = Ours().ToDictionary(c => c.Def.Id, c => c.FortLevel);
        _buildings = Ours().SelectMany(c => c.Buildings.Select(b => (c.Def.Id, b.Type, b.Level))).ToDictionary(b => (b.Id, b.Type), b => b.Level);
        _order = sim.Provinces.Provinces.ToDictionary(p => p.Def.Id, p => p.PublicOrder);
    }

    private IEnumerable<Army> Field(Alliance side) => _sim.Armies.Where(a => a.Owner == side && !a.IsGarrison);
    private IEnumerable<CityState> Ours() => _sim.Provinces.Cities.Where(c => c.OwnerAlliance == _player);
    private static SectorPoint At(CityState city) => new(city.Def.X, city.Def.Z);

    public void NoteHunger(bool foodShort)
    {
        if (!foodShort) return;
        int lost = Field(_player).Sum(a => _men[a.Id] - a.TotalModels);
        if (Field(_player).MaxBy(a => _men[a.Id] - a.TotalModels) is not { } worst) return;
        _report.Add(new(TurnNewsKind.Hunger, $"The food ran out, and hunger took {Men(lost)}.", worst.WorldPos, true));
        foreach (var army in Field(_player)) _men[army.Id] = army.TotalModels;
    }

    /// <summary>Call once the queues have moved on and the new regiments stand in their armies, before the armies rest.</summary>
    public void NoteHome(IEnumerable<(string CityId, string UnitId, Army Army)> arrivals)
    {
        foreach (var group in arrivals.Where(a => a.Army.Owner == _player).GroupBy(a => (a.CityId, a.Army)))
        {
            var city = _sim.Provinces.GetCity(group.Key.CityId);
            var units = Listed(group.GroupBy(a => a.UnitId).Select(u => u.Count() == 1 ? UnitRoster.Get(u.Key).Name : $"{u.Count()} × {UnitRoster.Get(u.Key).Name}").ToList());
            _report.Add(new(TurnNewsKind.Arrival, _men.ContainsKey(group.Key.Army.Id)
                ? $"{units} joined {group.Key.Army.Name} at {city.Def.Name}." : $"{units} formed the {group.Key.Army.Name}.", At(city)));
        }
        foreach (var army in Field(_player)) _men[army.Id] = army.TotalModels;

        foreach (var city in Ours())
        {
            bool fortBuilt = false;
            foreach (var building in city.Buildings)
            {
                int before = _buildings.GetValueOrDefault((city.Def.Id, building.Type));
                if (building.Level <= before) continue;
                fortBuilt |= building.Type == BuildingType.Fortifications;
                string name = BuildingCatalog.Get(building.Type).Name;
                _report.Add(new(TurnNewsKind.Building, building.Level == 1 ? $"{city.Def.Name}: {name} finished." : $"{city.Def.Name}: {name} raised to level {building.Level}.", At(city)));
            }
            if (!fortBuilt && city.FortLevel > _forts.GetValueOrDefault(city.Def.Id, city.FortLevel))
                _report.Add(new(TurnNewsKind.Building, $"{city.Def.Name}: the fort is mended to level {city.FortLevel}.", At(city)));
        }
        foreach (var province in _sim.Provinces.Provinces)
        {
            if (province.PublicOrder >= RestlessOrder || _order[province.Def.Id] < RestlessOrder) continue;
            if (Ours().Where(c => c.Def.ProvinceId == province.Def.Id).MaxBy(c => c.Def.Tier == SettlementTier.Capital ? 2 : c.Def.Tier == SettlementTier.MajorCity ? 1 : 0) is not { } city) continue;
            _report.Add(new(TurnNewsKind.Unrest, $"{province.Def.Name} grows restless and yields less. Order is down to {province.PublicOrder}.", At(city), true));
        }
    }

    /// <summary>Call once the armies have rested: those in enemy land lose men.</summary>
    public void NoteRest()
    {
        foreach (var army in Field(_player))
            if (_men[army.Id] - army.TotalModels is > 0 and var lost)
                _report.Add(new(TurnNewsKind.Losses, $"{army.Name} lost {Men(lost)} to hardship in enemy land.", army.WorldPos, true));
    }

    public void NoteEnemy()
    {
        foreach (var army in Field(NationInfo.Opponent(_player)))
        {
            string place = EuropeMapData.NearestCity(army.WorldPos.X, army.WorldPos.Z).Name;
            if (_sim.PendingClash?.AttackerArmyId == army.Id)
                _report.Add(new(TurnNewsKind.Battle, $"{army.Name} attacks near {place}!", army.WorldPos, true));
            else if (!_places.TryGetValue(army.Id, out var before))
                _report.Add(new(TurnNewsKind.EnemyRaised, $"The enemy raised the {army.Name} at {place}.", army.WorldPos));
            else if (before.DistanceTo(army.WorldPos) > SmallMove)
                _report.Add(new(TurnNewsKind.EnemyMarch, $"{army.Name} marched {(army.GarrisonedCityId is null ? "towards" : "to")} {place}.", army.WorldPos));
        }
    }

    private static string Listed(List<string> names) =>
        names.Count == 1 ? names[0] : $"{string.Join(", ", names.Take(names.Count - 1))} and {names[^1]}";

    private static string Men(int count) => count == 1 ? "1 man" : $"{count} men";
}
