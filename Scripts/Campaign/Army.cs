namespace OverTheVeil.Campaign;

using OverTheVeil.Core;

public sealed class Regiment
{
    public string UnitId { get; }
    public int CurrentModels { get; set; }
    public UnitDefinition Definition => UnitRoster.Get(UnitId);
    public bool IsDestroyed => CurrentModels <= 0;

    public Regiment(string unitId, int? models = null)
    {
        UnitId = unitId;
        CurrentModels = Math.Clamp(models ?? Definition.ModelCount, 0, Definition.ModelCount);
    }

    /// <summary>How much each unit is really worth in a trench battle against its raw stats, fitted to 20,000 random playtest match-ups.</summary>
    private static readonly Dictionary<string, float> BattleWorth = new()
    {
        ["fr_poilu"] = 1.02f, ["fr_chasseurs"] = 1.24f, ["fr_canon75"] = 0.69f, ["fr_templars"] = 0.75f, ["fr_cuirassiers"] = 0.65f,
        ["gb_tommy"] = 1.04f, ["gb_vickers"] = 1.31f, ["gb_markiv"] = 1.08f, ["gb_mistwalkers"] = 0.71f, ["gb_sappers"] = 0.93f,
        ["de_infanterie"] = 1.03f, ["de_sturm"] = 0.82f, ["de_minenwerfer"] = 0.51f, ["de_ironhex"] = 0.70f, ["de_alchemists"] = 1.08f,
        ["ah_landwehr"] = 1.03f, ["ah_bosniaks"] = 1.13f, ["ah_skoda"] = 0.44f, ["ah_muddead"] = 2.08f, ["ah_golem"] = 0.80f,
    };

    /// <summary>
    /// Artillery gains worth as its accuracy improves (see Battle/ArtilleryDispersion). Fitted together with
    /// <see cref="BattleWorth"/>, with extra guns at <see cref="Army.ExtraGunShare"/>.
    /// </summary>
    private static float GunneryWorth(string unitId, int warYear) => (unitId, warYear) switch
    {
        (_, <= 1915) => 1f,
        ("fr_canon75", 1916) => 1.35f,
        ("fr_canon75", _) => 1.65f,
        ("de_minenwerfer", 1916) => 1.45f,
        ("de_minenwerfer", _) => 1.75f,
        ("ah_skoda", 1916) => 1.6f,
        ("ah_skoda", _) => 2.15f,
        _ => 1f,
    };

    /// <summary>
    /// How a regiment's rating falls with its men. A thinned regiment still holds ground, draws fire and keeps its own morale,
    /// so light losses hardly show; a remnant breaks at the first blow. Fitted to playtests: three quarters of the men are worth
    /// 94% of the rating, half are worth 77%, a third 56%.
    /// </summary>
    private static float UnderstrengthMult(float share)
    {
        float ln = MathF.Log(share);
        return MathF.Exp(0.11f * ln - 0.385f * ln * ln);
    }

    /// <summary>Approximate combat rating in the first war year.</summary>
    public float Strength => StrengthIn(WarCalendar.StartYear);

    /// <summary>Approximate combat rating for the odds card, the AI and Auto-Resolve.</summary>
    public float StrengthIn(int warYear)
    {
        if (CurrentModels <= 0) return 0f;
        var d = Definition;
        float ratio = UnderstrengthMult((float)CurrentModels / d.ModelCount);
        float offense = d.RangedDps * (d.HasRanged ? 1.2f : 0f) + d.MeleeDps * 0.9f;
        float durability = d.TotalHp * 0.04f * (1f + d.Armor / 140f);
        float supernatural = d.IsSupernatural ? 1.15f : 1f;
        return (offense + durability) * ratio * supernatural * BattleWorth.GetValueOrDefault(UnitId, 1f) * GunneryWorth(UnitId, warYear);
    }
}

public enum ArmyFatigue { Fresh, Winded, Exhausted }

public sealed class Army
{
    public const int DefaultMovement = 2;
    public const float DefaultFreeMp = 14f;
    public const float MinMoveThreshold = 0.5f;
    public const int MaxCarriedMunitions = 200;
    public const int MaxRegiments = 8;

    public string Id { get; }
    public string Name { get; }
    public Alliance Owner { get; }
    public Nation PrimaryNation { get; }
    public CampaignFaction Faction { get; set; }
    public string SectorId { get; set; }
    public SectorPoint WorldPos { get; set; }
    public string? GarrisonedCityId { get; set; }
    public int MovementPoints { get; set; }
    public float FreeMp { get; set; }
    public float MaxFreeMp { get; set; } = DefaultFreeMp;
    public float MaxMovementPoints => MaxFreeMp;
    public float RemainingMovementPoints => FreeMp;
    public ArmyFatigue Fatigue { get; private set; } = ArmyFatigue.Fresh;
    public bool IsEntrenched { get; set; }
    public bool IsGarrison { get; set; }
    public bool CanMove => !IsGarrison && Fatigue != ArmyFatigue.Exhausted && FreeMp >= MinMoveThreshold;
    public int CarriedMunitions { get; set; } = 120;
    public List<Regiment> Regiments { get; } = new();

    public Army(string id, string name, Alliance owner, Nation primaryNation, string sectorId)
    {
        Id = id;
        Name = name;
        Owner = owner;
        PrimaryNation = primaryNation;
        Faction = primaryNation switch
        {
            Nation.Britain => CampaignFaction.UnitedKingdom,
            Nation.France => CampaignFaction.France,
            Nation.Germany => CampaignFaction.Germany,
            Nation.AustriaHungary => CampaignFaction.AustriaHungary,
            _ => CampaignFaction.France,
        };
        SectorId = sectorId;
        var city = EuropeMapData.Cities.FirstOrDefault(c => c.Id == sectorId);
        WorldPos = city is not null ? new SectorPoint(city.X, city.Z) : default;
        GarrisonedCityId = city?.Id;
        MovementPoints = DefaultMovement;
        FreeMp = MaxFreeMp;
    }

    public void SyncMovementFromFreeMp()
    {
        MovementPoints = FreeMp <= MinMoveThreshold ? 0 : (FreeMp <= MaxFreeMp * 0.5f ? 1 : DefaultMovement);
    }

    public void RestoreState(ArmyFatigue fatigue, bool isEntrenched, string? garrisonedCityId)
    {
        Fatigue = fatigue;
        IsEntrenched = isEntrenched;
        GarrisonedCityId = garrisonedCityId;
    }

    public void Entrench()
    {
        IsEntrenched = true;
        FreeMp = 0f;
        Fatigue = ArmyFatigue.Exhausted;
        SyncMovementFromFreeMp();
    }

    public void SpendMovement(float cost, bool hitTurnLimit = false)
    {
        if (cost > 0f)
        {
            FreeMp = MathF.Max(0f, FreeMp - cost);
            IsEntrenched = false;
        }

        if (hitTurnLimit || FreeMp < MinMoveThreshold)
        {
            FreeMp = 0f;
            Fatigue = ArmyFatigue.Exhausted;
        }
        else
        {
            Fatigue = FreeMp <= MaxFreeMp * 0.45f ? ArmyFatigue.Winded : ArmyFatigue.Fresh;
        }

        SyncMovementFromFreeMp();
    }

    public void RestForNewTurn(bool inHostileTerritory = false, bool foodDeficit = false)
    {
        Fatigue = ArmyFatigue.Fresh;
        float mult = (inHostileTerritory ? 0.80f : 1.0f) * (foodDeficit ? 0.85f : 1.0f);
        FreeMp = MathF.Max(MinMoveThreshold, MaxFreeMp * mult);

        if (inHostileTerritory)
        {
            foreach (var reg in Regiments)
            {
                if (reg.Definition.ModelCount >= 8)
                    reg.CurrentModels = Math.Max(1, (int)MathF.Round(reg.CurrentModels * 0.96f));
            }
        }

        SyncMovementFromFreeMp();
    }

    public float StrengthIn(int warYear) => CombinedStrength(Regiments, warYear);

    /// <summary>What each gun regiment after the strongest one counts for: all batteries draw on one ammunition supply.</summary>
    public const float ExtraGunShare = 0.25f;

    /// <summary>What guns count for when their army defends: they cannot hold a trench, and the attacker chooses where to strike.</summary>
    public const float DefendingGunShare = 0.6f;

    /// <summary>Rating of regiments fighting together. Supernatural units are scaled by <paramref name="supernaturalMult"/>.</summary>
    public static float CombinedStrength(IEnumerable<Regiment> regiments, int warYear, float supernaturalMult = 1f, bool defending = false)
    {
        float total = 0f, guns = 0f, bestGun = 0f;
        foreach (var r in regiments)
        {
            float s = r.StrengthIn(warYear);
            if (r.Definition.Has(UnitTrait.Artillery))
            {
                guns += s;
                bestGun = Math.Max(bestGun, s);
            }
            else
            {
                total += r.Definition.IsSupernatural ? s * supernaturalMult : s;
            }
        }
        return total + (bestGun + (guns - bestGun) * ExtraGunShare) * (defending ? DefendingGunShare : 1f);
    }
    public int TotalModels => Regiments.Sum(r => r.CurrentModels);
    public bool IsDefeated => Regiments.All(r => r.IsDestroyed);
}
