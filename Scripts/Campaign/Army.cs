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

    /// <summary>How much each unit is really worth when attacking a trench against its raw stats, fitted to 9,000 random playtest match-ups. Guns are rated with their escort.</summary>
    private static readonly Dictionary<string, float> BattleWorth = new()
    {
        ["fr_poilu"] = 0.98f, ["fr_chasseurs"] = 1.21f, ["fr_canon75"] = 2.32f, ["fr_templars"] = 0.73f, ["fr_cuirassiers"] = 0.66f,
        ["gb_tommy"] = 1.00f, ["gb_vickers"] = 1.22f, ["gb_markiv"] = 1.34f, ["gb_mistwalkers"] = 0.64f, ["gb_sappers"] = 1.02f,
        ["de_infanterie"] = 1.05f, ["de_sturm"] = 0.88f, ["de_minenwerfer"] = 2.18f, ["de_ironhex"] = 0.77f, ["de_alchemists"] = 0.97f,
        ["ah_landwehr"] = 1.05f, ["ah_bosniaks"] = 1.19f, ["ah_skoda"] = 1.42f, ["ah_muddead"] = 2.20f, ["ah_golem"] = 0.78f,
    };

    /// <summary>
    /// What a unit is worth in defence against its worth in attack, from the same fit. Shock troops throw themselves away in a
    /// trench, machine guns and gas belong there.
    /// </summary>
    private static readonly Dictionary<string, float> DefenceWorth = new()
    {
        ["fr_chasseurs"] = 1.08f, ["fr_canon75"] = 0.82f, ["fr_templars"] = 0.84f, ["fr_cuirassiers"] = 0.94f,
        ["gb_tommy"] = 1.07f, ["gb_vickers"] = 1.38f, ["gb_markiv"] = 0.83f, ["gb_mistwalkers"] = 0.88f, ["gb_sappers"] = 1.06f,
        ["de_sturm"] = 0.90f, ["de_minenwerfer"] = 0.71f, ["de_ironhex"] = 0.81f, ["de_alchemists"] = 1.23f,
        ["ah_landwehr"] = 0.94f, ["ah_bosniaks"] = 0.87f, ["ah_skoda"] = 0.73f, ["ah_muddead"] = 0.68f, ["ah_golem"] = 1.06f,
    };

    /// <summary>
    /// Artillery gains worth as its accuracy improves (see Battle/ArtilleryDispersion). Fitted together with
    /// <see cref="BattleWorth"/>, with extra guns at <see cref="Army.ExtraGunShare"/>.
    /// </summary>
    private static float GunneryWorth(string unitId, int warYear) => (unitId, warYear) switch
    {
        (_, <= 1915) => 1f,
        ("fr_canon75", 1916) => 1.10f,
        ("fr_canon75", _) => 1.19f,
        ("de_minenwerfer", 1916) => 1.11f,
        ("de_minenwerfer", _) => 1.18f,
        ("ah_skoda", 1916) => 1.19f,
        ("ah_skoda", _) => 1.36f,
        _ => 1f,
    };

    /// <summary>
    /// How a regiment's rating falls with its men. A thinned regiment still holds ground, draws fire and keeps its own morale,
    /// so light losses hardly show; a remnant breaks at the first blow. Fitted to playtests: three quarters of the men are worth
    /// 92% of the rating, half are worth 76%, a third 57%.
    /// </summary>
    private static float UnderstrengthMult(float share)
    {
        float ln = MathF.Log(share);
        return MathF.Exp(0.21f * ln - 0.28f * ln * ln);
    }

    /// <summary>Approximate combat rating in the first war year.</summary>
    public float Strength => StrengthIn(WarCalendar.StartYear);

    /// <summary>Approximate combat rating for the odds card, the AI and Auto-Resolve.</summary>
    public float StrengthIn(int warYear, bool defending = false)
    {
        if (CurrentModels <= 0) return 0f;
        var d = Definition;
        float ratio = UnderstrengthMult((float)CurrentModels / d.ModelCount);
        float offense = d.RangedDps * (d.HasRanged ? 1.2f : 0f) + d.MeleeDps * 0.9f;
        float durability = d.TotalHp * 0.04f * (1f + d.Armor / 140f);
        float supernatural = d.IsSupernatural ? 1.15f : 1f;
        return (offense + durability) * ratio * supernatural * BattleWorth.GetValueOrDefault(UnitId, 1f) * GunneryWorth(UnitId, warYear)
            * (defending ? DefenceWorth.GetValueOrDefault(UnitId, 1f) : 1f);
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
    public const float ExtraGunShare = 0.64f;

    /// <summary>What each tank or Golem after the strongest one counts for: they cannot take ground, so they need infantry to follow.</summary>
    public const float ExtraColossusShare = 0.73f;

    /// <summary>Rating of regiments fighting together. Supernatural units are scaled by <paramref name="supernaturalMult"/>.</summary>
    public static float CombinedStrength(IEnumerable<Regiment> regiments, int warYear, float supernaturalMult = 1f, bool defending = false)
    {
        float men = 0f, guns = 0f, bestGun = 0f, giants = 0f, bestGiant = 0f;
        foreach (var r in regiments)
        {
            float s = r.StrengthIn(warYear, defending) * (r.Definition.IsSupernatural ? supernaturalMult : 1f);
            if (r.Definition.Has(UnitTrait.Artillery))
            {
                guns += s;
                bestGun = Math.Max(bestGun, s);
            }
            else if (!r.Definition.CanHoldGround)
            {
                giants += s;
                bestGiant = Math.Max(bestGiant, s);
            }
            else men += s;
        }
        return men + bestGiant + (giants - bestGiant) * ExtraColossusShare
            + bestGun + (guns - bestGun) * ExtraGunShare;
    }
    public int TotalModels => Regiments.Sum(r => r.CurrentModels);
    public bool IsDefeated => Regiments.All(r => r.IsDestroyed);
}
