namespace OverTheVeil.Core;

public enum BattleFatigueTier { Fresh, Winded, Exhausted }

/// <summary>Pure-C# handoff payload between Campaign and Battle layers via GameState.</summary>
public sealed record BattleRegimentSpec(string UnitId, int ModelCount, float AverageHpRatio = 1f);

public sealed record BattleSetup(
    string SectorId,
    string SectorName,
    Alliance AttackerAlliance,
    Alliance DefenderAlliance,
    IReadOnlyList<BattleRegimentSpec> AttackerRegiments,
    IReadOnlyList<BattleRegimentSpec> DefenderRegiments,
    Action<BattleOutcome>? OnCompleted,
    Alliance PlayerSide = Alliance.Entente,
    string TerrainType = "plains",
    int AttackerMunitions = 120,
    int DefenderMunitions = 120,
    int DefenderFortLevel = 0,
    bool DefenderEntrenched = false,
    BattleFatigueTier AttackerFatigue = BattleFatigueTier.Fresh,
    BattleFatigueTier DefenderFatigue = BattleFatigueTier.Fresh,
    float AttackerAetherBonus = 0f,
    float DefenderAetherBonus = 0f,
    IReadOnlyList<BattleRegimentSpec>? AttackerReserves = null,
    IReadOnlyList<BattleRegimentSpec>? DefenderReserves = null,
    int BattleSeed = 0);

public sealed record BattleOutcome(
    bool AttackerWon,
    IReadOnlyList<int> AttackerSurvivingModels,
    IReadOnlyList<int> DefenderSurvivingModels,
    int AttackerMunitionsRemaining = 0,
    int DefenderMunitionsRemaining = 0,
    string WinReason = "Elimination");
