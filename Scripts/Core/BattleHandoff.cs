namespace OverTheVeil.Core;

/// <summary>Pure-C# handoff payload between Campaign and Battle layers via GameState.</summary>
public sealed record BattleRegimentSpec(string UnitId, int ModelCount, float AverageHpRatio = 1f);

public sealed record BattleSetup(
    string SectorId,
    string SectorName,
    Alliance AttackerAlliance,
    Alliance DefenderAlliance,
    IReadOnlyList<BattleRegimentSpec> AttackerRegiments,
    IReadOnlyList<BattleRegimentSpec> DefenderRegiments,
    Action<BattleOutcome>? OnCompleted);

public sealed record BattleOutcome(
    bool AttackerWon,
    IReadOnlyList<int> AttackerSurvivingModels,
    IReadOnlyList<int> DefenderSurvivingModels);
