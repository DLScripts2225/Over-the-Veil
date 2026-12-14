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

    /// <summary>Approximate combat rating for AI and Auto-Resolve.</summary>
    public float Strength
    {
        get
        {
            if (CurrentModels <= 0) return 0f;
            var d = Definition;
            float ratio = (float)CurrentModels / d.ModelCount;
            float offense = d.RangedDps * (d.HasRanged ? 1.2f : 0f) + d.MeleeDps * 0.9f;
            float durability = d.TotalHp * 0.04f * (1f + d.Armor / 140f);
            float supernatural = d.IsSupernatural ? 1.15f : 1f;
            return (offense + durability) * ratio * supernatural;
        }
    }
}

public sealed class Army
{
    public const int DefaultMovement = 2;

    public string Id { get; }
    public string Name { get; }
    public Alliance Owner { get; }
    public Nation PrimaryNation { get; }
    public string SectorId { get; set; }
    public int MovementPoints { get; set; }
    public List<Regiment> Regiments { get; } = new();

    public Army(string id, string name, Alliance owner, Nation primaryNation, string sectorId)
    {
        Id = id;
        Name = name;
        Owner = owner;
        PrimaryNation = primaryNation;
        SectorId = sectorId;
        MovementPoints = DefaultMovement;
    }

    public float TotalStrength => Regiments.Sum(r => r.Strength);
    public int TotalModels => Regiments.Sum(r => r.CurrentModels);
    public bool IsDefeated => Regiments.All(r => r.IsDestroyed);
}
