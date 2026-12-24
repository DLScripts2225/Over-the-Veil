namespace OverTheVeil.Core;

public enum BattleFatigueTier { Fresh, Winded, Exhausted }

/// <summary>Pure-C# handoff payload between Campaign and Battle layers via GameState.</summary>
public sealed record BattleRegimentSpec(string UnitId, int ModelCount, float AverageHpRatio = 1f);

/// <summary>
/// Tunable rules for asymmetric Attacker vs. Defender trench battles. These defaults are the game's rules: the battle screen,
/// the playtest tool and the odds (fitted to that tool's results) all rest on them, so change a value only here.
/// </summary>
public sealed record BattleRulesConfig(
    float FrontSectorCaptureSeconds = 27f,
    float CommandTrenchCaptureSeconds = 32f,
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
    float HastyTrenchArtillerySuppressionMult = 0.85f,
    float GunEscortShare = 0.35f,             // every battery brings this share of a line regiment to hold ground for it
    // Counter-battery: the AI cannot aim at a battery until it has given itself away; standing guns are sandbagged
    int BatterySpottedSalvos = 3,            // 0 = batteries are always known
    float BatteryRangingSeconds = 20f,       // and it takes at least this long from the first of them
    float BatteryQuietSeconds = 15f,        // silent this long, the enemy begins to lose track...
    float BatteryForgetSeconds = 8f,         // ...of one salvo every so many seconds
    float BatterySightRange = 20f,           // enemies this close see the guns themselves
    float GunPitDamageMult = 0.55f,          // shells, harmful spells and frontal rifle fire on guns that are not moving
    // Tired men shoot and fight worse, on top of marching slower and losing heart sooner
    float WindedDamageMult = 0.96f,
    float ExhaustedDamageMult = 0.91f,
    // Morale and suppression
    float CasualtyMoraleShock = 60f,          // morale lost if the whole squad died, shared out per man
    float SuppressionMoraleDrain = 0.03f,
    float SuppressionScale = 0.6f,
    float MachineGunNestSuppression = 2.2f,   // machine guns firing from a trench or pillbox pin harder still
    float WardSuppressionMult = 0.5f,
    float OpenMoraleRecovery = 2f,
    float RallyGraceSeconds = 15f,
    float ColossusFear = 4f,
    float UndyingFear = 3f,
    float DreadFear = 2f,
    // Ground
    float FortBonusScale = 1.25f,
    float TerrainBonusScale = 2.5f,
    float HeavyShellTrenchDamage = 0.25f,
    float LightShellTrenchDamage = 0.10f,
    // A garrison that neither fires nor is fired at mends its trench
    float TrenchRepairPerSecond = 0.01f,     // one heavy hit in 25 seconds, for a squad at full strength
    float EngineerRepairMult = 2f,
    float RepairQuietSeconds = 6f,
    float RepairMaxSuppression = 15f,
    float HeavyShellPillboxDamage = 0.15f, // seven direct hits
    float LightShellPillboxDamage = 0.015f,
    // Shells landing just outside their splash radius suppress without damage; shares of the shell's suppression
    float NearMissRadiusScale = 1.8f,
    float NearMissInnerSuppression = 0.40f,
    float NearMissOuterSuppression = 0.15f,
    float GarrisonTurnRate = 0.8f,
    // Infantry halted in the open lies down or kneels
    float GoToGroundSeconds = 1.5f,
    float GroundRifleDamageMult = 0.80f,
    float WoodsRifleDamageMult = 0.85f,
    float CraterRifleDamageMult = 0.68f,     // crossing a shell hole, or standing in one
    float ShellHoleRifleDamageMult = 0.55f,  // halted in it, lying and kneeling against the rim
    float GroundArtilleryDamageMult = 0.85f,
    // Smoke grenades of the attacking infantry: smaller and shorter than a mortar's 9.5 m and 18 s. Used at every chance they
    // are worth about as much as an ordinary spell (7 points of win rate); two of 8 m and 15 s were worth 13.
    int SquadSmokeCharges = 1,
    float SquadSmokeCooldown = 25f,
    float SquadSmokeRange = 20f,
    float SquadSmokeWalk = 15f,              // how far out of range a squad still walks up to throw
    float SquadSmokeRadius = 7f,
    float SquadSmokeDuration = 12f,
    float SquadSmokeFlightSeconds = 1.2f,
    // Flanking (BattleSim.Flanking)
    float FlankDamageMult = 1.20f,
    float RearDamageMult = 1.35f,
    float FlankFireShock = 8f,               // morale a second
    float RearFireShock = 15f,
    bool FrontFireHoldsGarrison = true,      // men in a trench under fire from the front cannot turn to a second enemy
    float EnfiladeCoverShare = 0.5f,         // share of its cover a trench keeps against fire along it that the men do face
    int AiFlankersPerSector = 1,             // of the up to three squads the attacking AI sends to a sector
    // Spells
    float ArcTempestDamage = 145f,
    float ArcTempestSuppression = 10f,
    float SolarFlareSuppression = 55f,
    float MistRifleDamageMult = 0.20f,       // against men hidden by the spell, from more than ten metres
    float MistSuppressionMult = 0.3f,
    float HexSurgeDamageMult = 0.80f,
    float DreadTollBurst = 11f,
    float DreadTollDrain = 2.4f,
    float ViridianBurst = 72f,
    float ViridianDps = 11f,
    float RaiseDeadFraction = 0.165f,
    float RaiseUndyingMult = 1.5f);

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
    BattleRulesConfig? Rules = null,
    int WarYear = WarCalendar.StartYear,
    string DateLabel = "") // empty = show no date (battles outside a campaign)
{
    /// <summary>All men a side brings, reserves included.</summary>
    public int AttackerMen => Men(AttackerRegiments, AttackerReserves);
    public int DefenderMen => Men(DefenderRegiments, DefenderReserves);
    private static int Men(IReadOnlyList<BattleRegimentSpec> line, IReadOnlyList<BattleRegimentSpec>? reserves) =>
        line.Sum(r => r.ModelCount) + (reserves?.Sum(r => r.ModelCount) ?? 0);

    public BattleRole PlayerRole => PlayerSide == AttackerAlliance ? BattleRole.Attacker : BattleRole.Defender;
    public Alliance AiSide => NationInfo.Opponent(PlayerSide);
    public BattleRole AiRole => AiSide == AttackerAlliance ? BattleRole.Attacker : BattleRole.Defender;
    public BattleRole RoleOf(Alliance side) => side == AttackerAlliance ? BattleRole.Attacker : BattleRole.Defender;
}

/// <summary>How a battle ended. Surviving men are listed per regiment in the order of the setup, its reserves last.</summary>
public sealed record BattleOutcome(
    bool AttackerWon,
    IReadOnlyList<int> AttackerSurvivingModels,
    IReadOnlyList<int> DefenderSurvivingModels,
    int AttackerMunitionsRemaining = 0,
    int DefenderMunitionsRemaining = 0,
    string WinReason = "Elimination",
    int AttackerAetherHarvest = 0,
    int DefenderAetherHarvest = 0,
    float DefenderWorksDamage = 0f); // share of the defender's trenches and pillboxes that was knocked down
