namespace OverTheVeil.Core;

/// <summary>Immutable unit stats. Range 0 = no ranged attack. Unbreakable units carry UnitTrait.Unbreakable (Morale stored as 100).</summary>
public sealed record UnitDefinition(
    string Id,
    Nation Nation,
    string Name,
    bool IsSupernatural,
    int ModelCount,
    float HpPerModel,
    int Armor,
    float RangedDps,
    float Range,
    float MeleeDps,
    int Morale,
    float Speed,
    int ReqCost,
    int AetherCost,
    UnitTrait Traits,
    string VisualTag)
{
    public Alliance Alliance => NationInfo.AllianceOf(Nation);
    public bool HasRanged => Range > 0f && RangedDps > 0f;
    public bool IsUnbreakable => Has(UnitTrait.Unbreakable);
    public float TotalHp => ModelCount * HpPerModel;
    public bool Has(UnitTrait trait) => (Traits & trait) == trait;
}
