namespace OverTheVeil.Campaign;

using OverTheVeil.Core;

/// <summary>
/// Computes 5-resource + Aether economy per turn: Treasury, Food, Coal & Steel,
/// Munitions (gated by available Coal & Steel), Manpower, and Aether,
/// with Public Order efficiency scaling, army upkeep, and resupply.
/// </summary>
public sealed class EconomyManager
{
    public static float PublicOrderMultiplier(int publicOrder)
    {
        if (publicOrder >= 50) return 1.0f;
        return 0.60f + 0.40f * Math.Clamp(publicOrder / 50f, 0f, 1f);
    }

    public ResourceBundle CalculateNetIncome(
        Alliance alliance,
        ProvinceManager provinces,
        IReadOnlyList<Army> armies,
        int currentManpower,
        int currentCoalSteel = 400)
    {
        int treasury = 0, food = 0, coal = 0, munitions = 0, manpower = 0, aether = 0;
        int requestedCoalForMun = 0, requestedMunOutput = 0;
        bool overDrafted = currentManpower < 100;
        float industryMult = overDrafted ? 0.75f : 1.0f;

        foreach (var prov in provinces.Provinces)
        {
            var ownedCities = provinces.CitiesInProvince(prov.Def.Id)
                .Where(c => c.OwnerAlliance == alliance)
                .ToList();
            if (ownedCities.Count == 0) continue;

            float taxMult = prov.Tax switch
            {
                TaxRate.Low => 0.75f,
                TaxRate.High => 1.30f,
                _ => 1.0f,
            };
            float orderMult = PublicOrderMultiplier(prov.PublicOrder);

            foreach (var cs in ownedCities)
            {
                int baseTax = cs.Def.Tier switch
                {
                    SettlementTier.Capital => 65,
                    SettlementTier.MajorCity => 36,
                    _ => 18,
                };
                int baseFood = cs.Def.Role == CityRole.Farm ? 34 : (cs.Def.Tier == SettlementTier.Town ? 10 : 14);
                int baseMan = cs.Def.Tier switch
                {
                    SettlementTier.Capital => 30,
                    SettlementTier.MajorCity => 18,
                    _ => 10,
                };
                treasury += (int)(baseTax * taxMult * orderMult);
                food += (int)(baseFood * orderMult);
                manpower += (int)(baseMan * orderMult);

                foreach (var b in cs.Buildings)
                {
                    var spec = BuildingCatalog.Get(b.Type);
                    int lvl = b.Level;
                    treasury += (int)(spec.PerTurnYield.Treasury * lvl * taxMult * orderMult);
                    food += (int)(spec.PerTurnYield.Food * lvl * orderMult);
                    coal += (int)(spec.PerTurnYield.CoalSteel * lvl * industryMult * orderMult);
                    manpower += (int)(spec.PerTurnYield.Manpower * lvl * orderMult);
                    aether += spec.PerTurnYield.Aether * lvl;

                    if (spec.MunitionsOutput > 0)
                    {
                        requestedCoalForMun += spec.CoalToMunitionsInput * lvl;
                        requestedMunOutput += (int)(spec.MunitionsOutput * lvl * industryMult * orderMult);
                    }
                }
            }

            if (provinces.ControlsEntireProvince(prov.Def.Id, alliance))
            {
                switch (prov.Edict)
                {
                    case ProvincialEdict.WarBonds:
                        treasury += 90;
                        break;
                    case ProvincialEdict.TotalMobilization:
                        manpower += 60;
                        munitions += 25;
                        break;
                    case ProvincialEdict.RationingAndHarvest:
                        food += 75;
                        break;
                    case ProvincialEdict.VeilSanction:
                        aether += 15;
                        break;
                }
            }
        }

        // Gate Munitions conversion strictly by available Coal & Steel (stockpile + turn coal yield)
        if (requestedCoalForMun > 0)
        {
            int availableCoal = Math.Max(0, currentCoalSteel + coal);
            float fillRatio = Math.Clamp((float)availableCoal / requestedCoalForMun, 0f, 1f);
            int coalConsumed = (int)MathF.Round(requestedCoalForMun * fillRatio);
            int munProduced = (int)MathF.Round(requestedMunOutput * fillRatio);
            coal -= coalConsumed;
            munitions += munProduced;
        }

        // Army upkeep (+25% logistics cost when operating in hostile territory; ephemeral garrisons excluded)
        foreach (var army in armies.Where(a => a.Owner == alliance && !a.IsGarrison))
        {
            var nearest = EuropeMapData.NearestCity(army.WorldPos.X, army.WorldPos.Z);
            bool inHostile = provinces.GetCity(nearest.Id).OwnerAlliance != alliance;
            float upkeepMult = inHostile ? 1.25f : 1.0f;
            treasury -= (int)MathF.Round(army.Regiments.Count * 14 * upkeepMult);
            food -= (int)MathF.Round(army.Regiments.Count * 12 * upkeepMult);
        }

        return new ResourceBundle(treasury, food, coal, munitions, manpower, aether);
    }

    public bool ProcessTurn(
        Alliance alliance,
        GameState state,
        ProvinceManager provinces,
        List<Army> armies)
    {
        var cur = state.GetResources(alliance);
        var net = CalculateNetIncome(alliance, provinces, armies, cur.Manpower, cur.CoalSteel);
        var next = cur + net;

        bool foodDeficit = next.Food < 0;
        if (foodDeficit)
        {
            foreach (var army in armies.Where(a => a.Owner == alliance))
            {
                foreach (var reg in army.Regiments)
                    reg.CurrentModels = Math.Max(1, (int)(reg.CurrentModels * 0.92f));
            }
        }

        state.SetBundle(alliance, next.ClampNonNegative());

        // Resupply armies' CarriedMunitions in friendly territory from alliance Munitions stockpile
        var after = state.GetResources(alliance);
        int availMun = after.Munitions;
        foreach (var army in armies.Where(a => a.Owner == alliance))
        {
            var nearest = EuropeMapData.NearestCity(army.WorldPos.X, army.WorldPos.Z);
            if (provinces.GetCity(nearest.Id).OwnerAlliance != alliance) continue;
            int need = Army.MaxCarriedMunitions - army.CarriedMunitions;
            if (need <= 0 || availMun <= 0) continue;
            int give = Math.Min(need, Math.Min(45, availMun));
            army.CarriedMunitions += give;
            availMun -= give;
        }

        if (availMun != after.Munitions)
            state.SetBundle(alliance, after with { Munitions = availMun });

        return foodDeficit;
    }
}
