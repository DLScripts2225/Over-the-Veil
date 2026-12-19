namespace OverTheVeil.Campaign;

using OverTheVeil.Core;

/// <summary>Manages all 1914 European provinces, cities, building slots, queues, and edicts.</summary>
public sealed class ProvinceManager
{
    private readonly Dictionary<string, ProvinceState> _provinces = new();
    private readonly Dictionary<string, CityState> _cities = new();

    public IReadOnlyCollection<ProvinceState> Provinces => _provinces.Values;
    public IReadOnlyCollection<CityState> Cities => _cities.Values;

    public ProvinceManager()
    {
        foreach (var p in EuropeMapData.Provinces)
            _provinces[p.Id] = new ProvinceState(p);

        foreach (var c in EuropeMapData.Cities)
        {
            var cs = new CityState(c);
            SeedStartingBuildings(cs);
            _cities[c.Id] = cs;
        }
    }

    private static void SeedStartingBuildings(CityState cs)
    {
        if (cs.Def.IsCapital)
        {
            cs.Buildings.Add(new BuildingInstance(BuildingType.Barracks, 1));
            cs.Buildings.Add(new BuildingInstance(BuildingType.MunitionsPlant, 1));
            if (cs.Def.Id is "paris" or "berlin" or "vienna" or "london")
                cs.Buildings.Add(new BuildingInstance(BuildingType.RailHub, 1));
            if (cs.Def.Id is "paris" or "vienna" or "berlin" or "london")
                cs.Buildings.Add(new BuildingInstance(BuildingType.AetherSanctum, 1));
        }
        else
        {
            switch (cs.Def.Role)
            {
                case CityRole.Industrial:
                    cs.Buildings.Add(new BuildingInstance(BuildingType.CoalIronMine, 1));
                    cs.Buildings.Add(new BuildingInstance(BuildingType.SteelMill, 1));
                    break;
                case CityRole.Port:
                    cs.Buildings.Add(new BuildingInstance(BuildingType.Port, 1));
                    break;
                case CityRole.Fortress:
                    cs.Buildings.Add(new BuildingInstance(BuildingType.Fortifications, 1));
                    if (cs.Def.Id == "liege")
                        cs.Buildings.Add(new BuildingInstance(BuildingType.CoalIronMine, 1));
                    break;
                default:
                    cs.Buildings.Add(new BuildingInstance(BuildingType.Farmstead, 1));
                    break;
            }
        }
    }

    public ProvinceState GetProvince(string id) => _provinces[id];
    public CityState GetCity(string id) => _cities[id];
    public IEnumerable<CityState> CitiesInProvince(string provinceId) => _cities.Values.Where(c => c.Def.ProvinceId == provinceId);

    public bool ControlsEntireProvince(string provinceId, Alliance alliance) =>
        CitiesInProvince(provinceId).All(c => c.OwnerAlliance == alliance);

    public bool TryQueueBuilding(string cityId, BuildingType type, GameState state, Alliance actor)
    {
        var cs = GetCity(cityId);
        if (cs.OwnerAlliance != actor) return false;
        var spec = BuildingCatalog.Get(type);
        if (spec.CapitalOnly && !cs.Def.IsCapital) return false;
        if (type == BuildingType.Port && !cs.Def.IsPort) return false;

        int costMult = 1;
        var existing = cs.Buildings.FirstOrDefault(b => b.Type == type);
        if (existing is not null)
        {
            if (existing.Level >= spec.MaxLevel) return false;
            costMult = existing.Level + 1;
        }
        else if (cs.Buildings.Count + cs.BuildQueue.Count >= cs.MaxSlots)
        {
            return false;
        }

        if (cs.BuildQueue.Any(q => q.Type == type)) return false;
        var scaledCost = new ResourceBundle(
            spec.Cost.Treasury * costMult,
            spec.Cost.Food * costMult,
            spec.Cost.CoalSteel * costMult,
            spec.Cost.Munitions * costMult,
            spec.Cost.Manpower * costMult,
            spec.Cost.Aether * costMult);
        if (!state.TrySpendBundle(actor, scaledCost)) return false;

        cs.BuildQueue.Add(new BuildQueueItem(type, spec.BuildTurns));
        return true;
    }

    public bool TryQueueRecruit(string cityId, string unitId, GameState state, Alliance actor)
    {
        var cs = GetCity(cityId);
        if (cs.OwnerAlliance != actor) return false;
        var def = UnitRoster.Get(unitId);
        if (def.Alliance != actor) return false;

        var cost = UnitCostBundle(def);
        if (!state.TrySpendBundle(actor, cost)) return false;

        cs.RecruitQueue.Add(new RecruitQueueItem(unitId, 1));
        return true;
    }

    public static ResourceBundle UnitCostBundle(UnitDefinition def) => new(
        Treasury: def.ReqCost,
        Food: 0,
        CoalSteel: def.Has(UnitTrait.Armored) || def.Has(UnitTrait.Artillery) ? 55 : 15,
        Munitions: def.Has(UnitTrait.Artillery) ? 35 : 15,
        Manpower: Math.Max(10, def.ModelCount * 2),
        Aether: def.AetherCost);

    public void SetTaxRate(string provinceId, TaxRate rate, Alliance actor)
    {
        var prov = GetProvince(provinceId);
        if (CitiesInProvince(provinceId).Any(c => c.OwnerAlliance == actor))
            prov.Tax = rate;
    }

    public bool TrySetEdict(string provinceId, ProvincialEdict edict, Alliance actor)
    {
        if (!ControlsEntireProvince(provinceId, actor)) return false;
        GetProvince(provinceId).Edict = edict;
        return true;
    }

    public List<(string CityId, string UnitId)> AdvanceTurnQueues(Func<string, Alliance, bool> hasFoodDeficit)
    {
        var completedRecruits = new List<(string, string)>();

        foreach (var cs in _cities.Values)
        {
            if (cs.BuildQueue.Count > 0)
            {
                var item = cs.BuildQueue[0];
                item.TurnsRemaining--;
                if (item.TurnsRemaining <= 0)
                {
                    cs.BuildQueue.RemoveAt(0);
                    var existing = cs.Buildings.FirstOrDefault(b => b.Type == item.Type);
                    if (existing is not null) existing.Level++;
                    else cs.Buildings.Add(new BuildingInstance(item.Type, 1));
                }
            }

            if (cs.RecruitQueue.Count > 0)
            {
                var r = cs.RecruitQueue[0];
                r.TurnsRemaining--;
                if (r.TurnsRemaining <= 0)
                {
                    cs.RecruitQueue.RemoveAt(0);
                    completedRecruits.Add((cs.Def.Id, r.UnitId));
                }
            }
        }

        foreach (var prov in _provinces.Values)
        {
            int delta = prov.Tax switch
            {
                TaxRate.Low => 5,
                TaxRate.High => -6,
                _ => 1,
            };
            foreach (var cs in CitiesInProvince(prov.Def.Id))
            {
                foreach (var b in cs.Buildings)
                    delta += BuildingCatalog.Get(b.Type).PublicOrderBonus * b.Level;
            }
            if (prov.Edict == ProvincialEdict.RationingAndHarvest) delta += 4;
            var mainOwner = CitiesInProvince(prov.Def.Id).First().OwnerAlliance;
            if (mainOwner.HasValue && hasFoodDeficit(prov.Def.Id, mainOwner.Value)) delta -= 10;

            prov.PublicOrder = Math.Clamp(prov.PublicOrder + delta, 0, 100);
        }

        return completedRecruits;
    }
}
