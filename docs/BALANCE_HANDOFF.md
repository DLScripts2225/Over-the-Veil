# Over the Veil — Campaign Balance & Historical Asymmetry Handoff Spec

> **Executor Instructions:** This document is a standalone, zero-ambiguity implementation blueprint for a fresh thread. Follow the phases in order. Keep all simulation classes pure C# (zero `Godot.*` references in `Scripts/Core`, `Scripts/Magic`, and non-view files in `Scripts/Campaign` / `Scripts/Battle`). Do not touch files listed in the **Do Not Touch** section.

---

## 1. Approved Scope Summary

1. **Historical 1914–1918 Economic & Maritime Asymmetry:** Re-tier 6 French cities to `Town`, compress all yields (~55–70%) so scarcity bites by Turn 5, remove Coal from `TradePort`, add Royal Navy Blockade (`-50%` CP Ports + late-war Food pressure) vs. Entente Maritime Scaling, and seed Central Powers industrial/grain heartlands with `+15%` CP industrial efficiency.
2. **Symmetric Weighted Victory Points:** Replace `75%` enemy cities with `Capital = 10 VP`, `MajorCity = 5 VP`, `Town = 1 VP` — either alliance wins at **+40 net enemy VP** or **3 enemy Capitals**.
3. **Progression, Upkeep & Unrest Guardrails:** Fix Town `Barracks` unlock + `MajorCity` heavy/supernatural prerequisites, enforce guardrails in `TryRecruit`, add role/tier/Coal/Aether army upkeep with 0-Aether combat penalty fallback, fix Public Order / split-province / edict-reset bugs, add edict trade-offs, add persistent `GarrisonHealthRatio` (v4 save-compatible), fix `MathF.Round` attrition, and tune building upgrade ROI (`1.0x / 1.5x / 2.0x`) + reinforcement Coal costs.
4. **Aether Continuity Loop:** Deduct campaign Aether on battle infusion, harvest casualty Aether back into campaign state via `BattleOutcome`, and slow battle Aether regen so spells are Aether-gated.
5. **Smarter Two-Pass Campaign AI:** Teach `CampaignAIManager` to use Edicts, build in MajorCities, respect upkeep ceilings, spawn a 3rd/4th army, and account for automatic city garrisons + VP value when picking targets.

---

## 2. Verified Economic Projections (Before vs. After)

### A. Turn-1 Net Income Ratios (Normal Tax, No Edicts, 2 Starting Armies = 8 Regs Each)

| Resource | Old T1 (Ent / CP) | New T1 (Ent / CP) | New Ratio | Target Ratio | Notes |
|---|---|---|---|---|---|
| **Treasury** | +2,626 / +1,243 | **+711 / +640** | **1.11x** (Ent:CP) | Ent 1.10x–1.20x CP | 73% / 49% compression; bites by T5 |
| **Food** | +1,321 / +352 | **+276 / +225** | **1.23x** (Ent:CP) | Ent 1.15x–1.25x CP | Recruitment Food sink + T8+ blockade |
| **Coal & Steel** | +945 / +510 | **+138 / +168** | **1.22x** (CP:Ent) | CP 1.20x–1.30x Ent | Losing Northern France trips Coal gate |
| **Munitions** | +275 / +220 | **+225 / +270** | **1.20x** (CP:Ent) | CP 1.10x–1.20x Ent | Strictly gated: `50 Coal -> 45 Mun` |
| **Manpower** | +1,034 / +551 | **+444 / +421** | **1.05x** (Ent:CP) | 0.95x–1.10x parity | Overdraft threshold raised `100 -> 250` |
| **Aether** | +24 / +24 | **+14 / +14** | **1.00x** | Balanced start | After `-6/t` starting mythic upkeep |

### B. Turn-10 & Turn-20 Net Income Projections (Steady Play, No Captures)
*Baseline assumptions: T10 = 22 regs (8 friendly, 14 hostile) + 1 Mine + 1 Sanctum; T20 = 30 regs (8 friendly, 22 hostile) + 2 Mines + 1 Farm + 1 Sanctum; Entente Maritime `+10%` (T10) / `+20%` (T20); CP Blockade Food `-6%` (T10) / `-20%` (T20).*

| Resource | T10 Entente | T10 Central Powers | T20 Entente | T20 Central Powers | Strategic Tension |
|---|---|---|---|---|---|
| **Treasury** | +410 | +308 | +251 | +139 | Tight when funding 3–4 armies + builds |
| **Food** | +131 | +53 | +63 | **-61** (blockaded) | Historical Turnip Winter unless CP takes 2 Entente ports or uses `RationingAndHarvest` |
| **Coal & Steel** | +144 | +178 | +162 | +200 | CP keeps steel edge; Entente vulnerable if Lille/Amiens fall |
| **Munitions** | +225 | +270 | +225 | +270 | Balanced against 3–4 army resupply (`45/army/t`) + recruitment |
| **Manpower** | +444 | +421 | +452 | +429 | Heavy attrition/recruitment threatens `<250` overdraft |
| **Aether** | +12 | +12 | +6 | +6 | Tight! Real trade-off between mythics, Sanctums, and battle infusion |

---

## 3. Ordered Implementation Phases

### Phase 1 — Map Re-Tiering & Starting Building Seeds

#### 1.1 `Scripts/Campaign/EuropeMapData.cs` (Lines 96–110)
Demote **6 French `MajorCity` settlements to `SettlementTier.Town`** (leaves `amiens` as `MajorCity` so `CampaignMapTests.AllNineNewStrategicSettlements_ExistWithApprovedTiers` remains green):
- `brest` (L96): `SettlementTier.MajorCity` -> `SettlementTier.Town`
- `rouen` (L99): `SettlementTier.MajorCity` -> `SettlementTier.Town`
- `nancy` (L102): `SettlementTier.MajorCity` -> `SettlementTier.Town`
- `nantes` (L104): `SettlementTier.MajorCity` -> `SettlementTier.Town`
- `dijon` (L107): `SettlementTier.MajorCity` -> `SettlementTier.Town`
- `bordeaux` (L110): `SettlementTier.MajorCity` -> `SettlementTier.Town`

Resulting tier distribution:
- **Entente (33 cities / 126 VP):** 5 Capitals, 12 MajorCities, 16 Towns.
- **Central Powers (17 cities / 101 VP):** 4 Capitals, 12 MajorCities, 1 Town.

#### 1.2 `Scripts/Campaign/ProvinceManager.cs` (`SeedStartingBuildings`, Lines 27–59)
Replace `SeedStartingBuildings(CityState cs)` with:
```csharp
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
```

---

### Phase 2 — Building Catalog, Economy Compression, Blockade & Upkeep

#### 2.1 `Scripts/Campaign/ProvinceModels.cs`
1. **`CityState` (Lines 78–90):** Add persistent garrison health tracking and VP helper:
   ```csharp
   public float GarrisonHealthRatio { get; set; } = 1.0f; // 0.25..1.0
   public int VictoryPoints => Def.Tier switch
   {
       SettlementTier.Capital => 10,
       SettlementTier.MajorCity => 5,
       _ => 1,
   };
   ```
2. **`BuildingCatalog.All` (Lines 110–134):** Update `PerTurnYield` and `CoalToMunitionsInput`/`MunitionsOutput` (costs unchanged except upgrade scaling in Phase 3):
   - `Barracks`: `PerTurnYield = new(0, 0, 0, 0, 20, 0)` (was 35 Man)
   - `MunitionsPlant`: `CoalToMunitionsInput: 50, MunitionsOutput: 45` (was 35 / 55)
   - `RailHub`: `PerTurnYield = new(28, 4, 5, 0, 5, 0)` (was 65 / 15 / 10 / 10)
   - `FieldHospital`: `PerTurnYield = new(0, 0, 0, 0, 25, 0), PublicOrderBonus: 4` (was 45)
   - `CivicPropaganda`: `PerTurnYield = new(15, 0, 0, 0, 8, 0), PublicOrderBonus: 8` (was 30 / 15)
   - `Fortifications`: unchanged (`PublicOrderBonus: 3`)
   - `AetherSanctum`: `PerTurnYield = new(0, 0, 0, 0, 0, 10)` (was 12)
   - `Farmstead`: `PerTurnYield = new(8, 14, 0, 0, 8, 0)` (was 25 / 70 / 25)
   - `CoalIronMine`: `PerTurnYield = new(20, 0, 30, 0, 0, 0)` (was 35 / 65)
   - `SteelMill`: `PerTurnYield = new(30, 0, 40, 0, 0, 0)` (was 45 / 85)
   - `Port`: `PerTurnYield = new(14, 4, 0, 0, 2, 0)` (was 85 / 35 / 15 / 10 — **Coal = 0**)

#### 2.2 `Scripts/Campaign/EconomyManager.cs`
1. **Constants & Helpers (top of class, Lines 10–17):**
   - `public const int ManpowerOverdraftThreshold = 250;` (was 100)
   - `public const float CentralIndustrialEfficiency = 1.15f;`
   - `public const int PortsRequiredToBreakBlockade = 2;`
   - **Widen `PublicOrderMultiplier(int publicOrder)` (Lines 12–16):**
     ```csharp
     public static float PublicOrderMultiplier(int publicOrder)
     {
         if (publicOrder >= 90) return 1.10f;
         if (publicOrder >= 50) return 1.0f;
         return 0.40f + 0.60f * Math.Clamp(publicOrder / 50f, 0f, 1f);
     }
     ```
   - **Add Blockade & Maritime Scaling helpers:**
     ```csharp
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
     ```
2. **Role/Tier-Based Regiment Upkeep helper:**
   ```csharp
   public static ResourceBundle RegimentUpkeep(UnitDefinition def)
   {
       int treas = Math.Max(10, (int)MathF.Round(def.ReqCost * 0.12f));
       int food = (def.IsSupernatural && def.IsUnbreakable) ? 0
           : (def.ModelCount <= 6 ? 6 : 10);
       int coal = (def.Has(UnitTrait.Artillery) || def.Has(UnitTrait.Armored)) ? 4 : 0;
       int aether = def.IsSupernatural ? Math.Max(2, def.AetherCost / 10) : 0;
       return new ResourceBundle(treas, food, coal, 0, 0, aether);
   }
   ```
3. **`CalculateNetIncome` signature & body (Lines 18–125):**
   - Add optional `int currentTurn = 1` parameter (default `1` preserves all existing call sites!).
   - `bool overDrafted = currentManpower < ManpowerOverdraftThreshold;`
   - Compute `bool cpBlockaded = alliance == Alliance.CentralPowers && IsCentralBlockaded(provinces);`
   - Compute `float portScale = alliance == Alliance.CentralPowers ? (cpBlockaded ? 0.50f : 1.0f) : EntenteMaritimePortMultiplier(currentTurn);`
   - **Base city yields (Lines 47–59):**
     - `baseTax`: `Capital => 28`, `MajorCity => 16`, `_ => 2`
     - `baseFood`: `Role == Farm ? (Tier == Capital ? 18 : Tier == MajorCity ? 14 : 4) : (Tier == Capital ? 11 : Tier == MajorCity ? 9 : 1)`
     - `baseMan`: `Capital => 20`, `MajorCity => 12`, `_ => 1`
   - **Building yields (Lines 64–79):**
     - For `BuildingType.Port`: multiply `Treasury`, `Food`, and `Manpower` yields by `portScale`.
     - For `BuildingType.CoalIronMine` and `BuildingType.SteelMill`: apply `float cpIndMult = alliance == Alliance.CentralPowers ? CentralIndustrialEfficiency : 1.0f;` to both `Treasury` and `CoalSteel` yields.
   - **Edicts (Lines 82–100) — balanced values + trade-offs:**
     - `WarBonds`: `treasury += 45;` (Order `-2` handled in `ProvinceManager`)
     - `TotalMobilization`: `manpower += 35; munitions += 15; treasury -= 30;` (Order `-3` in `ProvinceManager`)
     - `RationingAndHarvest`: `food += 30; treasury -= 25;` (Order `+4` in `ProvinceManager`)
     - `VeilSanction`: `aether += 8;` (Order `-3` in `ProvinceManager`)
   - **Blockade Food Pressure:** Before subtracting army upkeep, if `alliance == Alliance.CentralPowers`, scale positive gross `food` by `CentralBlockadeFoodMultiplier(provinces, currentTurn)`.
   - **Army Upkeep (Lines 114–122):**
     - Iterate `army.Regiments` (excluding `army.IsGarrison`): sum `RegimentUpkeep(reg.Definition)`.
     - Apply `upkeepMult = inHostile ? 1.25f : 1.0f` to `Treasury` and `Food` upkeep; subtract `CoalSteel` and `Aether` upkeep at `1.0x`.
4. **`ProcessTurn` (Lines 127–167):**
   - Pass `state.Turn` into `CalculateNetIncome(..., cur.Manpower, cur.CoalSteel, state.Turn)`.
   - **Fix Food Deficit Attrition truncation (Line 143):**
     Change `(int)(reg.CurrentModels * 0.92f)` to `Math.Max(1, (int)MathF.Round(reg.CurrentModels * 0.92f))`.
   - **Aether Deficit Fallback:** Track `bool aetherDeficit = next.Aether < 0;` (store or check `state.Aether(side) == 0 && net.Aether < 0` in `CampaignSim.CreateBattleSetup` / `AutoResolve`). When in Aether deficit (`Aether == 0 && net.Aether < 0`), mythic regiments suffer `-10%` combat power in `AutoResolve` and cannot be reinforced via `TryReinforceRegiment`.

#### 2.3 `Scripts/Campaign/Army.cs` (Line 144)
- **Fix Hostile Territory Attrition truncation:**
  Change `reg.CurrentModels = Math.Max(1, (int)(reg.CurrentModels * 0.96f));` to:
  ```csharp
  if (reg.Definition.ModelCount >= 8)
      reg.CurrentModels = Math.Max(1, (int)MathF.Round(reg.CurrentModels * 0.96f));
  ```
  (Prevents 4-model artillery crews from losing 25% per turn on a 4% attrition tick while preserving infantry attrition.)

---

### Phase 3 — Tiered Prerequisites, Upgrade ROI, Recruitment & Unrest Fixes

#### 3.1 `Scripts/Campaign/ProvinceManager.cs`
1. **`CanConstructAt` (Lines 68–77):**
   - Allow `BuildingType.Barracks` in **all tiers** (including `Town`), so Towns can sacrifice 1 of their 2 slots to unlock heavy recruitment!
   - Keep `Fortifications` and `FieldHospital` allowed in `Capital` and `MajorCity`.
2. **`CanRecruitAt` (Lines 79–83):**
   - `Town`: without `Barracks`, infantry-only (`!IsSupernatural && !Artillery && !Armored`). With `Barracks`, allows `Artillery`/`Armored` (still requires an `AetherSanctum` in the province for `IsSupernatural`).
   - `MajorCity`: core infantry always allowed; `Artillery`/`Armored` require `cs.HasBarracks` (or a Capital in the same province with `Barracks` — wait: simplest & cleanest rule: `cs.HasBarracks` in MajorCity/Town, Capitals start with `Barracks`); `IsSupernatural` requires at least one `AetherSanctum` in the **province** (`CitiesInProvince(cs.Def.ProvinceId).Any(c => c.OwnerAlliance == cs.OwnerAlliance && c.Buildings.Any(b => b.Type == BuildingType.AetherSanctum))`).
   - *Note:* Overload or pass `ProvinceManager` (make `CanRecruitAt` an instance method or pass `bool provinceHasSanctum = true` default so existing static callers compile cleanly). Check `EconomyTests.SettlementTiers_ScaleSlotsRecruitCapAndTownRestrictions` (L59–62) — `reims` (Town without Barracks) still rejects `fr_canon75` & `fr_templars` and allows `fr_poilu`.
3. **Upgrade Cost Scaling (`TryQueueBuilding`, Lines 92–112):**
   - Change `int costMult = existing.Level + 1;` (`1x / 2x / 3x`) to `float costMult = existing is null ? 1f : 1f + existing.Level * 0.5f;` (`1.0x / 1.5x / 2.0x`), rounding each cost field with `(int)MathF.Round(spec.Cost.X * costMult)`.
4. **Unit Recruitment Food Sink (`UnitCostBundle`, Lines 133–139):**
   - Change `Food: 0` to `Food: (def.IsSupernatural && def.IsUnbreakable) ? 0 : 20`.
5. **Split-Province Tax & Public Order Fixes (Lines 141–226):**
   - `SetTaxRate`: require `actor` to own either the province capital OR a strict majority of cities in `provinceId`.
   - `AdvanceTurnQueues`:
     - Recover `cs.GarrisonHealthRatio = Math.Min(1.0f, cs.GarrisonHealthRatio + 0.25f);` for every city each turn.
     - Determine `mainOwner` per province by majority city count (tie-break: province capital owner), NOT `provCities[0]`.
     - Apply `RecentConquestUnrest` Public Order drain (`delta -= Math.Max(1, cs.RecentConquestUnrest / 3)`) **before** decaying `cs.RecentConquestUnrest = Math.Max(0, cs.RecentConquestUnrest - 4)`.
     - Gate ALL edict Public Order modifiers by `mainOwner.HasValue && ControlsEntireProvince(prov.Def.Id, mainOwner.Value)`:
       - `RationingAndHarvest`: `+4` Order
       - `WarBonds`: `-2` Order
       - `TotalMobilization`: `-3` Order
       - `VeilSanction`: `-3` Order

---

### Phase 4 — Symmetric VP Victory, Garrison Attrition, Recruitment Guardrails & Persistence v4

#### 4.1 `Scripts/Campaign/CampaignSim.cs`
1. **Weighted Strategic Victory Points (Lines 17–28 & 509–540):**
   - Add constants:
     ```csharp
     public const int VictoryPointsRequired = 40;
     public const int EnemyCapitalsRequired = 3;
     ```
   - Add methods:
     ```csharp
     public int EnemyVictoryPointsCapturedBy(Alliance side) =>
         Provinces.Cities
             .Where(c => FactionInfo.AllianceOf(c.Def.DefaultFaction) != side && c.OwnerAlliance == side)
             .Sum(c => c.VictoryPoints);

     public int EnemyCapitalsCapturedBy(Alliance side) =>
         Provinces.Cities.Count(c =>
             c.Def.IsCapital &&
             FactionInfo.AllianceOf(c.Def.DefaultFaction) != side &&
             c.OwnerAlliance == side);
     ```
   - Keep `EnemyStartingCityCount` / `EnemyStartingCitiesCapturedBy` for stats display, and update `CheckCampaignVictory()` (Lines 509–540):
     - Alliance wins immediately if `EnemyVictoryPointsCapturedBy(side) >= VictoryPointsRequired` OR `EnemyCapitalsCapturedBy(side) >= EnemyCapitalsRequired` OR enemy has `0` cities & `0` armies.
     - On `_state.Turn >= MaxTurns`: winner is the side with higher `EnemyVictoryPointsCapturedBy(side)` (tie-break: total VP held across all owned cities).
2. **Persistent Garrison Health (`BuildGarrisonArmy` Lines 197–236 & `FinalizeClash` Lines 453–507):**
   - In `BuildGarrisonArmy(CityState city)`: scale each spawned garrison regiment's `CurrentModels` by `city.GarrisonHealthRatio`:
     `Math.Max(1, (int)MathF.Round(reg.Definition.ModelCount * Math.Clamp(city.GarrisonHealthRatio, 0.25f, 1.0f)))`.
   - In `FinalizeClash`:
     - If `def.IsGarrison` and `!attackerWon` (defender held): update `city.GarrisonHealthRatio = Math.Clamp((float)def.TotalModels / Math.Max(1, maxGarrisonModels), 0.25f, 1.0f)` before removing ephemeral `def`.
     - If `attackerWon && isCityAssault` and city flipped: set `city.GarrisonHealthRatio = 0.50f` (newly occupied city starts at half garrison readiness) and reset `Provinces.GetProvince(c.ProvinceId).Edict = ProvincialEdict.None;`.
3. **Reinforcement Coal & Food Costs + Aether Deficit Guard (`TryReinforceRegiment`, Lines 266–290):**
   - Add `Food: (def.IsSupernatural && def.IsUnbreakable) ? 0 : Math.Max(4, (int)MathF.Ceiling(missingFrac * 15f))` and `CoalSteel: (def.Has(UnitTrait.Armored) || def.Has(UnitTrait.Artillery)) ? Math.Max(5, (int)MathF.Ceiling(missingFrac * 40f)) : 0`.
   - If `def.IsSupernatural && _state.Aether(army.Owner) == 0 && Economy.CalculateNetIncome(army.Owner, Provinces, Armies, _state.GetResources(army.Owner).Manpower, _state.GetResources(army.Owner).CoalSteel, _state.Turn).Aether < 0`, return `false`.
4. **Field Recruitment Guardrails (`TryRecruit`, Lines 351–372):**
   - Look up `nearestCity = Provinces.GetCity(nearest.Id)`.
   - Enforce `Provinces.CanRecruitAt(nearestCity, def)` (respects Town Barracks + province AetherSanctum rules!).
   - Apply a `+25%` Treasury surcharge when `!army.GarrisonedCityId.Equals(nearestCity.Def.Id)` (field-draft outside a city).
   - Track per-army recruitment limit (`1` regiment per army per turn via a `HashSet<string> _recruitedThisTurn` cleared in `EndTurn()`).

#### 4.2 `Scripts/Campaign/CampaignPersistence.cs` (Lines 24–29, 67–73, 95–100)
- Add optional default parameter to `CityDto`:
  ```csharp
  public sealed record CityDto(
      string Id, CampaignFaction OwnerFaction,
      List<BuildingDto> Buildings,
      List<BuildQueueDto>? BuildQueue = null,
      List<RecruitQueueDto>? RecruitQueue = null,
      int RecentConquestUnrest = 0,
      float GarrisonHealthRatio = 1.0f);
  ```
- **Backward compatibility:** Version stays `4`; older v3/v4 JSON saves without `GarrisonHealthRatio` deserialize cleanly to `1.0f`. In `LoadFromJson`, clamp: `cs.GarrisonHealthRatio = Math.Clamp(c.GarrisonHealthRatio <= 0f ? 1.0f : c.GarrisonHealthRatio, 0.25f, 1.0f);`.

---

### Phase 5 — Aether Continuity Loop & Battle Regen Tuning

#### 5.1 `Scripts/Core/BattleHandoff.cs` (Lines 79–85)
Extend `BattleOutcome` with optional defaulted fields (100% backward-compatible with all existing tests):
```csharp
public sealed record BattleOutcome(
    bool AttackerWon,
    IReadOnlyList<int> AttackerSurvivingModels,
    IReadOnlyList<int> DefenderSurvivingModels,
    int AttackerMunitionsRemaining = 0,
    int DefenderMunitionsRemaining = 0,
    string WinReason = "Elimination",
    int AttackerAetherHarvest = 0,
    int DefenderAetherHarvest = 0);
```

#### 5.2 `Scripts/Magic/AetherPool.cs` (Lines 8–39)
- `public const float PassivePerSecond = 1.1f;` (was `2.2f`)
- In `OnModelsLost` (Lines 34–38):
  - Victim gain: `modelsLost * 0.9f * (hasMassConscription ? 1.25f : 1.0f)` (was `1.4f`)
  - Killer gain: `modelsLost * 0.4f` (was `0.7f`)
- *Note:* Verify `MagicTests.AetherPool_LandwehrBonusAndSpend` (Line 24: `Assert.True(pool.Get(...) > start + 15f)`): `10 * 0.9 * 1.25 = 11.25f`, which would be `< 15f`! Update `MagicTests.cs:24` threshold to `start + 10f` in Phase 7.

#### 5.3 `Scripts/Battle/BattleSim.cs` (Lines 1691–1692, 1769–1780)
- Objective Aether tick (Lines 1691–1692): change `0.25f * dt` -> `0.15f * dt`.
- In `BuildOutcome()` (Lines 1769–1780): compute total battle casualties (`totalModelsLost = startingModels - survivingModels` across both sides) and award `Math.Min(20, totalModelsLost / 15)` campaign Aether harvest to the winner and `Math.Min(10, totalModelsLost / 25)` to the loser via `AttackerAetherHarvest` / `DefenderAetherHarvest`.

#### 5.4 `Scripts/Campaign/CampaignSim.cs` (`CreateBattleSetup` L390–391 & `ApplyBattleOutcome` L429–444)
- **Destructive Campaign Aether Infusion (`CreateBattleSetup`):**
  - Instead of free `Clamp(Aether * 0.25f, 0, 30)`, compute:
    ```csharp
    int atkInfuse = Math.Min(20, _state.Aether(atk.Owner) / 3);
    int defInfuse = Math.Min(20, _state.Aether(def.Owner) / 3);
    if (atkInfuse > 0) _state.TrySpend(atk.Owner, 0, atkInfuse);
    if (defInfuse > 0) _state.TrySpend(def.Owner, 0, defInfuse);
    float atkAetherBonus = atkInfuse * 1.5f; // up to +30 battle Aether for 20 campaign Aether
    float defAetherBonus = defInfuse * 1.5f;
    ```
    *(Only deduct on actual battle launch in `CreateBattleSetup`, not on `RetreatPendingClash`!)*
- **Campaign Aether Harvest (`ApplyBattleOutcome`):**
  - Credit `outcome.AttackerAetherHarvest` to `atk.Owner` and `outcome.DefenderAetherHarvest` to `def.Owner` via `_state.AddResources(side, 0, harvest)`.
- **Aether Deficit Combat Penalty (`AutoResolve.cs` L20–54):**
  - Add optional `bool attackerAetherStarved = false, bool defenderAetherStarved = false` to `ComputePowers` / `EstimateOdds` / `Resolve`: apply `0.90f` strength multiplier to `IsSupernatural` regiments when starved.

---

### Phase 6 — Two-Pass Campaign AI & Minimal Campaign HUD Updates

#### 6.1 `Scripts/Campaign/CampaignAIManager.cs`
1. **Two-Pass Turn Structure (`RunAiTurn`, Lines 21–91):**
   - **Pass 0 (Economy & Edicts):**
     - Manage provincial edicts on all fully-controlled AI provinces: set `RationingAndHarvest` if net Food `< 60`; else `VeilSanction` on up to 2 provinces with PublicOrder `>= 65` if Aether `< 60`; else `WarBonds` if PublicOrder `>= 65`; clear edict if PublicOrder `< 50`.
     - Expand `RunAiEconomy` to build in both **Capitals and MajorCities** (up to 2 builds/turn if Treasury `>= 280` & Coal `>= 120`): prioritize `Farmstead` if net Food `< 60`, `CoalIronMine`/`SteelMill` if net Coal `< 60`, `MunitionsPlant` if Munitions `< 120`, `AetherSanctum` if net Aether `< 12`, `Fortifications`/`Barracks` otherwise.
   - **Pass 1 (Reinforce, Recruit & Spawn 3rd/4th Army):**
     - Run reinforce + recruit for **all** AI armies *before* any army moves (so a `BattlePending` break never starves Army 2 of recruitment!).
     - Guard all recruitment with an upkeep safety check: compute `net = economy.CalculateNetIncome(...)`; skip recruiting if `net.Food < 30` or `net.Treasury < 50`, and skip supernatural picks if `net.Aether < 2`.
     - Raise army regiment cap from `7` to **`8`** (Line 48).
     - **3rd/4th Army Creation:** If AI has `< 3` non-garrison armies (or `< 4` after Turn 12) and `net.Treasury >= 180 && net.Food >= 80 && res.Treasury >= 350`, queue 1–2 units via `provinces.TryQueueRecruit` at a rear Capital with an empty recruit queue so `SpawnRecruitedUnit` forms a new field corps.
   - **Pass 2 (Movement & Garrison/VP-Aware Targeting):**
     - Update `PickBestOffensiveTarget` (Lines 159–200) to accept `ProvinceManager? provinces`:
       - Replace `roleBonus` with VP-weighted bonus: `c.Tier == SettlementTier.Capital ? 45f : (c.Tier == SettlementTier.MajorCity ? 25f : 10f)` (plus `+20f` for Entente ports when CP is blockaded!).
       - When no enemy field army is present at a target city, estimate garrison defense:
         `float estGarrison = cs.EstimatedGarrisonRegiments * 130f * cs.GarrisonHealthRatio * (1f + cs.FortLevel * 0.15f);`
         Skip target if `army.TotalStrength < estGarrison * 0.90f` (prevents suicidal sieges against fortified Capitals).

#### 6.2 `Scripts/Campaign/CampaignScreen.cs` (Minimal HUD Updates Only)
- **Top Bar (Lines 125–140 & 600–607):**
  - Update `_turnBadge.Text` to include VP progress:
    `$"{NationInfo.DisplayName(a)} • Turn {state.Turn} • VP {_sim.EnemyVictoryPointsCapturedBy(a)}/{CampaignSim.VictoryPointsRequired}"`
  - Update resource pill tooltips (Lines 129–139) to reflect tiered upkeep, `250` Manpower overdraft threshold, and blockade/maritime status when applicable.
- **End Campaign Modal (Lines 744–755):**
  - Display `Victory Points Captured: {_sim.EnemyVictoryPointsCapturedBy(player)} / {CampaignSim.VictoryPointsRequired}` alongside `Enemy Capitals Captured: {_sim.EnemyCapitalsCapturedBy(player)} / {CampaignSim.EnemyCapitalsRequired}`.

---

## 4. Explicit "Do Not Touch" List

The executor **must NOT modify** any of the following:
- Any `.tscn` scene files (`Scenes/*.tscn`) or `.tres` material/theme files.
- Any `.gdshader` files (`shaders/`, `Assets/Shaders/`).
- 3D map builders/views (`EuropeTerrainBuilder.cs`, `CampaignView.cs`, `CampaignCityClusters.cs`, `CampaignRiverBuilder.cs`, `CampaignForestBuilder.cs`, `CampaignRailAndFrontBuilder.cs`, `CampaignCameraController.cs`, `CampaignMinimap.cs`).
- Unrelated tactical battle systems (`BattleAi.cs`, `BattlePathfinder.cs`, `SoldierLocomotion.cs`, `ArtillerySystem.cs`, `RegimentView.cs`, `BattleScreen.cs`, `UnitRoster.cs` combat stats).
- `Scripts/Core/UnitRoster.cs` (do not alter unit combat stats; upkeep and costs are derived dynamically in `EconomyManager`/`ProvinceManager`).

---

## 5. Exact Test & Verification Plan

### A. Update Existing Tests (Minimal Adjustments Only)
1. **`Tests/MagicTests.cs` (Line 24):** Update `AetherPool_LandwehrBonusAndSpend` assertion from `start + 15f` to `start + 10f` (matching `10 * 0.9 * 1.25 = 11.25f`).
2. **`Tests/EconomyTests.cs`:** Verify `SettlementTiers_ScaleSlotsRecruitCapAndTownRestrictions` still passes; add assertion that a Town CAN build `Barracks` (`TryQueueBuilding("reims", BuildingType.Barracks)` returns `true`).

### B. Add New Test Suite: `Tests/CampaignBalanceTests.cs`
Create `Tests/CampaignBalanceTests.cs` with deterministic xUnit assertions covering:
1. **`Turn1_HistoricalAsymmetryRatios_MatchTargets`:**
   - Assert Entente vs. CP Turn-1 net income ratios:
     - `CP.CoalSteel / Ent.CoalSteel` in `[1.18, 1.32]`
     - `CP.Munitions / Ent.Munitions` in `[1.10, 1.25]`
     - `Ent.Treasury / CP.Treasury` in `[1.08, 1.22]`
     - `Ent.Food / CP.Food` in `[1.15, 1.28]`
     - `Ent.Manpower / CP.Manpower` in `[0.95, 1.12]`
2. **`NavalBlockade_And_EntenteMaritimeScaling_ApplyAndBreakCorrectly`:**
   - Verify CP `TradePort` yields are 50% on Turn 1, and CP Food suffers `-2%/t` from Turn 8 (capped at `-20%` at Turn 17+).
   - Flip 2 Entente coastal ports (`antwerp`, `dover`) to `CampaignFaction.Germany` -> verify `IsCentralBlockaded` becomes `false` and CP Port/Food penalties lift immediately.
   - Verify Entente Port scaling increases `+2%/t` from Turn 6, capped at `+20%`.
3. **`WeightedVictoryPoints_SymmetricForBothAlliances`:**
   - Verify capturing 40 VP of enemy cities (e.g., Belgium + Lille + Amiens + Verdun + Paris for CP; Metz + Cologne + Essen + Munich + Hamburg + Berlin for Entente) triggers `IsCampaignOver == true` and sets `Winner` symmetrically.
   - Verify capturing 3 enemy Capitals also triggers immediate victory.
4. **`AetherContinuity_InfusionDeductsCampaignPool_AndHarvestCreditsOutcome`:**
   - Verify `CreateBattleSetup()` deducts up to 20 campaign Aether and grants `1.5x` `AttackerAetherBonus`.
   - Verify `ApplyBattleOutcome` credits `AttackerAetherHarvest` / `DefenderAetherHarvest` back to `GameState`.
5. **`GarrisonHealthRatio_PersistsAcrossSiegeFailure_RecoversAndSavesV4`:**
   - Verify failed siege reduces `GarrisonHealthRatio`, next turn recovers `+0.25f`, and `CampaignPersistence.ToJson` / `LoadFromJson` round-trips `GarrisonHealthRatio` while loading legacy JSON without the field defaults to `1.0f`.
6. **`CampaignAI_RespectsGarrisons_UsesEdicts_AndFormsThirdArmy`:**
   - Run 8 turns of `sim.EndTurn()` -> assert AI enables at least one provincial edict, does not go into Food bankruptcy, and queues/spawns a 3rd army when income permits.

### C. Verification Commands (Done Gate)
Run in order from repo root (`c:\Over the Veil`):
```powershell
dotnet build --nologo -v q
dotnet test Tests/OverTheVeil.Tests.csproj --nologo -v q
C:\Godot_dotnet\Godot_v4.8-stable_mono_win64_console.exe --headless --path . --quit-after 120
```
*(Fallback Godot path on laptop: `C:\Users\My computer\Desktop\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe`.)*

Finally, append a 1–2 line summary entry to `docs/PROGRESS.md` and commit the changes.
