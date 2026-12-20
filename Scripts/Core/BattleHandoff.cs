namespace OverTheVeil.Core;

public enum BattleFatigueTier { Fresh, Winded, Exhausted }

/// <summary>Pure-C# handoff payload between Campaign and Battle layers via GameState.</summary>
public sealed record BattleRegimentSpec(string UnitId, int ModelCount, float AverageHpRatio = 1f);

/// <summary>Tunable rules for asymmetric Attacker vs. Defender trench battles.</summary>
public sealed record BattleRulesConfig(
    float FrontSectorCaptureSeconds = 12f,
    float CommandTrenchCaptureSeconds = 15f,
    float CaptureZoneRadius = 8.5f,
    float BreakthroughRefundRatio = 0.15f,
    float StalemateTimerSeconds = 900f,
    float MomentumPerRegiment = 25f,
    float MinStartingMomentum = 50f,
    float CasualtyDrainMultiplier = 1.0f,
    bool AllowSyntheticReserves = false,
    int HastyTrenchMaxUses = 3,
    float HastyTrenchDigSeconds = 12f,
    float HastyTrenchRifleDamageMult = 0.50f,
    float HastyTrenchArtilleryDamageMult = 0.80f,
    float HastyTrenchArtillerySuppressionMult = 0.85f);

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
    int BattleSeed = 0,
    string AttackerName = "",
    string DefenderName = "",
    bool IsCityAssault = false,
    BattleRulesConfig? Rules = null)
{
    public BattleRole PlayerRole => PlayerSide == AttackerAlliance ? BattleRole.Attacker : BattleRole.Defender;
    public Alliance AiSide => NationInfo.Opponent(PlayerSide);
    public BattleRole AiRole => AiSide == AttackerAlliance ? BattleRole.Attacker : BattleRole.Defender;
    public BattleRole RoleOf(Alliance side) => side == AttackerAlliance ? BattleRole.Attacker : BattleRole.Defender;
}

public sealed record BattleOutcome(
    bool AttackerWon,
    IReadOnlyList<int> AttackerSurvivingModels,
    IReadOnlyList<int> DefenderSurvivingModels,
    int AttackerMunitionsRemaining = 0,
    int DefenderMunitionsRemaining = 0,
    string WinReason = "Elimination");
