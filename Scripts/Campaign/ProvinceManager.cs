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
            int barracksLvl = cs.Def.Id is "berlin" or "vienna" ? 2 : 1;
            int munLvl = cs.Def.Id is "berlin" or "essen" ? 2 : 1;
            cs.Buildings.Add(new BuildingInstance(BuildingType.Barracks, barracksLvl));
            cs.Buildings.Add(new BuildingInstance(BuildingType.MunitionsPlant, munLvl));

            if (cs.Def.Id is "paris" or "berlin" or "vienna" or "london")
            {
                cs.Buildings.Add(new BuildingInstance(BuildingType.RailHub, 1));
                cs.Buildings.Add(new BuildingInstance(BuildingType.AetherSanctum, 1));
            }

            // Signature non-national capital industry / grain heartlands
            if (cs.Def.Id == "essen")
            {
                cs.Buildings.Add(new BuildingInstance(BuildingType.CoalIronMine, 2));
                cs.Buildings.Add(new BuildingInstance(BuildingType.SteelMill, 1));
            }
            else if (cs.Def.Id is "birmingham" or "lyon")
            {
                cs.Buildings.Add(new BuildingInstance(BuildingType.CoalIronMine, 1));
            }
            else if (cs.Def.Id == "budapest")
            {
                cs.Buildings.Add(new BuildingInstance(BuildingType.Farmstead, 3));
            }
        }
        else
        {
            switch (cs.Def.Role)
            {
                case CityRole.Industrial:
                    int mineLvl = cs.Def.Id == "dresden" ? 2 : 1;
                    cs.Buildings.Add(new BuildingInstance(BuildingType.CoalIronMine, mineLvl));
                    // Towns (bourges, rouen, dijon) only seed Mine so 1/2 slots remain open
                    if (cs.Def.Tier != SettlementTier.Town)
                        cs.Buildings.Add(new BuildingInstance(BuildingType.SteelMill, 1));
                    break;
                case CityRole.Port:
                    cs.Buildings.Add(new BuildingInstance(BuildingType.Port, 1));
                    break;
                case CityRole.Fortress:
                    cs.Buildings.Add(new BuildingInstance(BuildingType.Fortifications, 1));
                    if (cs.Def.Id == "liege")
                        cs.Buildings.Add(new BuildingInstance(BuildingType.CoalIronMine, 1));
                    else if (cs.Def.Id == "konigsberg")
                        cs.Buildings.Add(new BuildingInstance(BuildingType.Farmstead, 2));
                    else if (cs.Def.Id == "lemberg")
                        cs.Buildings.Add(new BuildingInstance(BuildingType.Farmstead, 1));
                    break;
                default:
                    int farmLvl = cs.Def.Id == "graz" ? 2 : 1;
                    cs.Buildings.Add(new BuildingInstance(BuildingType.Farmstead, farmLvl));
                    break;
            }
        }
    }

    public ProvinceState GetProvince(string id) => _provinces[id];
    public CityState GetCity(string id) => _cities[id];
    public IEnumerable<CityState> CitiesInProvince(string provinceId) => _cities.Values.Where(c => c.Def.ProvinceId == provinceId);

    public bool ControlsEntireProvince(string provinceId, Alliance alliance) =>
        CitiesInProvince(provinceId).All(c => c.OwnerAlliance == alliance);

    public bool ProvinceHasSanctum(string provinceId, Alliance? owner) =>
        owner.HasValue && CitiesInProvince(provinceId).Any(c =>
            c.OwnerAlliance == owner.Value && c.Buildings.Any(b => b.Type == BuildingType.AetherSanctum));

    public static bool CanConstructAt(CityState cs, BuildingType type)
    {
        var spec = BuildingCatalog.Get(type);
        if (type == BuildingType.Port && !cs.Def.IsPort) return false;
        if (!spec.CapitalOnly) return true;
        if (cs.Def.Tier == SettlementTier.Capital) return true;
        if (cs.Def.Tier == SettlementTier.MajorCity && type is BuildingType.Barracks or BuildingType.Fortifications or BuildingType.FieldHospital)
            return true;
        return false;
    }

    public bool CanRecruitAt(CityState cs, UnitDefinition def) =>
        CanRecruitAt(cs, def, ProvinceHasSanctum(cs.Def.ProvinceId, cs.OwnerAlliance));

    public static bool CanRecruitAt(CityState cs, UnitDefinition def, bool provinceHasSanctum)
    {
        if (def.IsSupernatural && !provinceHasSanctum) return false;
        bool isHeavy = def.Has(UnitTrait.Artillery) || def.Has(UnitTrait.Armored);
        if (isHeavy && !cs.HasBarracks) return false;
        if (cs.Def.Tier == SettlementTier.Town && !cs.HasBarracks && def.IsSupernatural) return false;
        return true;
    }

    public bool TryQueueBuilding(string cityId, BuildingType type, GameState state, Alliance actor)
    {
        var cs = GetCity(cityId);
        if (cs.OwnerAlliance != actor) return false;
        var spec = BuildingCatalog.Get(type);
        if (!CanConstructAt(cs, type)) return false;

        float costMult = 1f;
        var existing = cs.Buildings.FirstOrDefault(b => b.Type == type);
        if (existing is not null)
        {
            if (existing.Level >= spec.MaxLevel) return false;
            costMult = 1f + existing.Level * 0.5f;
        }
        else if (cs.Buildings.Count + cs.BuildQueue.Count >= cs.MaxSlots)
        {
            return false;
        }

        if (cs.BuildQueue.Any(q => q.Type == type)) return false;
        var scaledCost = new ResourceBundle(
            (int)MathF.Round(spec.Cost.Treasury * costMult),
            (int)MathF.Round(spec.Cost.Food * costMult),
            (int)MathF.Round(spec.Cost.CoalSteel * costMult),
            (int)MathF.Round(spec.Cost.Munitions * costMult),
            (int)MathF.Round(spec.Cost.Manpower * costMult),
            (int)MathF.Round(spec.Cost.Aether * costMult));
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
        if (!CanRecruitAt(cs, def)) return false;

        var cost = UnitCostBundle(def);
        if (!state.TrySpendBundle(actor, cost)) return false;

        cs.RecruitQueue.Add(new RecruitQueueItem(unitId, 1));
        return true;
    }

    public static ResourceBundle UnitCostBundle(UnitDefinition def) => new(
        Treasury: def.ReqCost,
        Food: (def.IsSupernatural && def.IsUnbreakable) ? 0 : 20,
        CoalSteel: def.Has(UnitTrait.Armored) || def.Has(UnitTrait.Artillery) ? 55 : 15,
        Munitions: def.Has(UnitTrait.Artillery) ? 35 : 15,
        Manpower: Math.Max(10, def.ModelCount * 2),
        Aether: def.AetherCost);

    public void SetTaxRate(string provinceId, TaxRate rate, Alliance actor)
    {
        var prov = GetProvince(provinceId);
        var provCities = CitiesInProvince(provinceId).ToList();
        bool ownsCapital = provCities.Any(c => c.Def.IsCapital && c.OwnerAlliance == actor);
        int ownedCount = provCities.Count(c => c.OwnerAlliance == actor);
        if (ownsCapital || ownedCount * 2 > provCities.Count)
            prov.Tax = rate;
    }

    public bool TrySetEdict(string provinceId, ProvincialEdict edict, Alliance actor)
    {
        if (!ControlsEntireProvince(provinceId, actor)) return false;
        GetProvince(provinceId).Edict = edict;
        return true;
    }

    public List<(string CityId, string UnitId)> AdvanceTurnQueues(
        Func<string, Alliance, bool> hasFoodDeficit,
        IReadOnlyCollection<Army>? armies = null)
    {
        var completedRecruits = new List<(string, string)>();

        foreach (var cs in _cities.Values)
        {
            cs.GarrisonHealthRatio = Math.Min(1.0f, cs.GarrisonHealthRatio + 0.25f);
            FortWorks.AdvanceTurn(cs);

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
                    if (item.Type == BuildingType.Fortifications) FortWorks.MakeSound(cs);
                }
            }

            int recruitCap = cs.RecruitCapacityPerTurn;
            for (int ri = 0; ri < Math.Min(recruitCap, cs.RecruitQueue.Count);)
            {
                var r = cs.RecruitQueue[ri];
                r.TurnsRemaining--;
                if (r.TurnsRemaining <= 0)
                {
                    cs.RecruitQueue.RemoveAt(ri);
                    completedRecruits.Add((cs.Def.Id, r.UnitId));
                    recruitCap--;
                }
                else
                {
                    ri++;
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
            var provCities = CitiesInProvince(prov.Def.Id).ToList();
            var mainOwner = provCities
                .Where(c => c.OwnerAlliance.HasValue)
                .GroupBy(c => c.OwnerAlliance!.Value)
                .OrderByDescending(g => g.Count())
                .ThenByDescending(g => g.Any(c => c.Def.IsCapital))
                .Select(g => (Alliance?)g.Key)
                .FirstOrDefault();
            foreach (var cs in provCities)
            {
                foreach (var b in cs.Buildings)
                    delta += BuildingCatalog.Get(b.Type).PublicOrderBonus * b.Level;
                if (cs.RecentConquestUnrest > 0)
                {
                    delta -= Math.Max(1, cs.RecentConquestUnrest / 3);
                    cs.RecentConquestUnrest = Math.Max(0, cs.RecentConquestUnrest - 4);
                }
            }
            if (armies is not null && mainOwner.HasValue)
            {
                bool garrisonStabilized = armies.Any(a =>
                    !a.IsGarrison && a.Owner == mainOwner.Value &&
                    a.GarrisonedCityId is not null &&
                    provCities.Any(c => c.Def.Id == a.GarrisonedCityId && c.OwnerAlliance == mainOwner.Value));
                if (garrisonStabilized) delta += 5;
            }
            if (mainOwner.HasValue && ControlsEntireProvince(prov.Def.Id, mainOwner.Value))
            {
                delta += prov.Edict switch
                {
                    ProvincialEdict.RationingAndHarvest => 4,
                    ProvincialEdict.WarBonds => -2,
                    ProvincialEdict.TotalMobilization => -3,
                    ProvincialEdict.VeilSanction => -3,
                    _ => 0,
                };
            }
            if (mainOwner.HasValue && hasFoodDeficit(prov.Def.Id, mainOwner.Value)) delta -= 10;

            prov.PublicOrder = Math.Clamp(prov.PublicOrder + delta, 0, 100);
        }

        return completedRecruits;
    }
}
