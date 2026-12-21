namespace OverTheVeil.Campaign;

using OverTheVeil.Core;

/// <summary>
/// Computes 5-resource + Aether economy per turn: Treasury, Food, Coal & Steel,
/// Munitions (gated by available Coal & Steel), Manpower, and Aether,
/// with Public Order efficiency scaling, army upkeep, and resupply.
/// </summary>
public sealed class EconomyManager
{
    public const int ManpowerOverdraftThreshold = 250;
    public const float CentralIndustrialEfficiency = 1.15f;
    public const int PortsRequiredToBreakBlockade = 2;

    public static float PublicOrderMultiplier(int publicOrder)
    {
        if (publicOrder >= 90) return 1.10f;
        if (publicOrder >= 50) return 1.0f;
        return 0.40f + 0.60f * Math.Clamp(publicOrder / 50f, 0f, 1f);
    }

    public static bool IsCentralBlockaded(ProvinceManager provinces)
    {
        int capturedEntentePorts = provinces.Cities.Count(c =>
            c.Def.IsPort &&
            FactionInfo.AllianceOf(c.Def.DefaultFaction) == Alliance.Entente &&
            c.OwnerAlliance == Alliance.CentralPowers);
        return capturedEntentePorts < PortsRequiredToBreakBlockade;
    }

    public static float CentralBlockadeFoodMultiplier(ProvinceManager provinces, int turn)
    {
        if (turn < 8 || !IsCentralBlockaded(provinces)) return 1.0f;
        float penalty = Math.Min(0.20f, (turn - 7) * 0.02f);
        return 1.0f - penalty;
    }

    public static float EntenteMaritimePortMultiplier(int turn)
    {
        if (turn < 6) return 1.0f;
        return 1.0f + Math.Min(0.20f, (turn - 5) * 0.02f);
    }

    public static ResourceBundle RegimentUpkeep(UnitDefinition def)
    {
        int treas = Math.Max(10, (int)MathF.Round(def.ReqCost * 0.12f));
        int food = (def.IsSupernatural && def.IsUnbreakable) ? 0
            : (def.ModelCount <= 6 ? 6 : 10);
        int coal = (def.Has(UnitTrait.Artillery) || def.Has(UnitTrait.Armored)) ? 4 : 0;
        int aether = def.IsSupernatural ? Math.Max(2, def.AetherCost / 10) : 0;
        return new ResourceBundle(treas, food, coal, 0, 0, aether);
    }

    public ResourceBundle CalculateNetIncome(
        Alliance alliance,
        ProvinceManager provinces,
        IReadOnlyList<Army> armies,
        int currentManpower,
        int currentCoalSteel = 400,
        int currentTurn = 1)
    {
        int treasury = 0, food = 0, coal = 0, munitions = 0, manpower = 0, aether = 0;
        int requestedCoalForMun = 0, requestedMunOutput = 0;
        bool overDrafted = currentManpower < ManpowerOverdraftThreshold;
        float industryMult = overDrafted ? 0.75f : 1.0f;
        bool cpBlockaded = alliance == Alliance.CentralPowers && IsCentralBlockaded(provinces);
        float portScale = alliance == Alliance.CentralPowers
            ? (cpBlockaded ? 0.50f : 1.0f)
            : EntenteMaritimePortMultiplier(currentTurn);
        float cpIndMult = alliance == Alliance.CentralPowers ? CentralIndustrialEfficiency : 1.0f;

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
                    SettlementTier.Capital => 28,
                    SettlementTier.MajorCity => 16,
                    _ => 2,
                };
                int baseFood = cs.Def.Role == CityRole.Farm
                    ? (cs.Def.Tier == SettlementTier.Capital ? 18 : cs.Def.Tier == SettlementTier.MajorCity ? 14 : 4)
                    : (cs.Def.Tier == SettlementTier.Capital ? 11 : cs.Def.Tier == SettlementTier.MajorCity ? 9 : 1);
                int baseMan = cs.Def.Tier switch
                {
                    SettlementTier.Capital => 20,
                    SettlementTier.MajorCity => 12,
                    _ => 1,
                };
                treasury += (int)(baseTax * taxMult * orderMult);
                food += (int)(baseFood * orderMult);
                manpower += (int)(baseMan * orderMult);

                foreach (var b in cs.Buildings)
                {
                    var spec = BuildingCatalog.Get(b.Type);
                    int lvl = b.Level;
                    float bPortMult = b.Type == BuildingType.Port ? portScale : 1.0f;
                    float bIndMult = b.Type is BuildingType.CoalIronMine or BuildingType.SteelMill ? cpIndMult : 1.0f;
                    treasury += (int)(spec.PerTurnYield.Treasury * lvl * taxMult * orderMult * bPortMult * bIndMult);
                    food += (int)(spec.PerTurnYield.Food * lvl * orderMult * bPortMult);
                    coal += (int)(spec.PerTurnYield.CoalSteel * lvl * industryMult * orderMult * bIndMult);
                    manpower += (int)(spec.PerTurnYield.Manpower * lvl * orderMult * bPortMult);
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
                        treasury += 45;
                        break;
                    case ProvincialEdict.TotalMobilization:
                        manpower += 35;
                        munitions += 15;
                        treasury -= 30;
                        break;
                    case ProvincialEdict.RationingAndHarvest:
                        food += 30;
                        treasury -= 25;
                        break;
                    case ProvincialEdict.VeilSanction:
                        aether += 8;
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

        // Blockade food pressure on Central Powers gross positive food
        if (alliance == Alliance.CentralPowers && food > 0)
            food = (int)MathF.Round(food * CentralBlockadeFoodMultiplier(provinces, currentTurn));

        // Army upkeep (+25% logistics cost when operating in hostile territory; ephemeral garrisons excluded)
        foreach (var army in armies.Where(a => a.Owner == alliance && !a.IsGarrison))
        {
            var nearest = EuropeMapData.NearestCity(army.WorldPos.X, army.WorldPos.Z);
            bool inHostile = provinces.GetCity(nearest.Id).OwnerAlliance != alliance;
            float upkeepMult = inHostile ? 1.25f : 1.0f;
            int aTreas = 0, aFood = 0, aCoal = 0, aAether = 0;
            foreach (var reg in army.Regiments)
            {
                var u = RegimentUpkeep(reg.Definition);
                aTreas += u.Treasury;
                aFood += u.Food;
                aCoal += u.CoalSteel;
                aAether += u.Aether;
            }
            treasury -= (int)MathF.Round(aTreas * upkeepMult);
            food -= (int)MathF.Round(aFood * upkeepMult);
            coal -= aCoal;
            aether -= aAether;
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
        var net = CalculateNetIncome(alliance, provinces, armies, cur.Manpower, cur.CoalSteel, state.Turn);
        var next = cur + net;

        bool foodDeficit = next.Food < 0;
        if (foodDeficit)
        {
            foreach (var army in armies.Where(a => a.Owner == alliance))
            {
                foreach (var reg in army.Regiments)
                    reg.CurrentModels = Math.Max(1, (int)MathF.Round(reg.CurrentModels * 0.92f));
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
