namespace OverTheVeil.Battle;

/// <summary>
/// Centralized visual tuning controls for all trench battle smoke, crater wisps,
/// spell plumes, and atmospheric haze. Does NOT affect gameplay concealment, damage, or duration.
/// </summary>
public static class SmokeVisualConfig
{
    // --- Smoke Barrage & Mortar Plumes (ArtilleryController) ---
    public const int BarrageParticleAmount = 22;
    public const float BarragePeakAlpha = 0.26f;
    public const float BarrageAlbedoAlpha = 0.38f;
    public const float BarrageQuadRadiusScale = 0.56f;
    public const float BarrageQuadMinSize = 2.6f;
    public const float BarrageQuadMaxSize = 5.0f;
    public const float BarrageScaleMin = 0.65f;
    public const float BarrageScaleMax = 1.05f;
    public const float BarrageEmissionRadiusScale = 0.55f;
    public const float BarrageVelocityMin = 0.35f;
    public const float BarrageVelocityMax = 0.85f;
    public const float BarrageUpwardGravity = 0.12f;
    public const float BarrageVisualDurationScale = 0.68f;
    public const float BarrageFadeOutSeconds = 3.5f;
    public const float BarrageProximityFadeDistance = 2.2f;
    public const int MaxActiveSmokePlumes = 6;
    public const float OverlapRadius = 5.5f;
    public const float OverlapAlphaAttenuation = 0.62f;

    // --- Squad Smoke Grenades (SquadSmokeVfx): fewer, larger puffs to keep overdraw low ---
    public const int MaxGrenadePlumes = 12;
    public const int GrenadeParticleAmount = 30;
    public const float GrenadePuffSeconds = 4.5f;
    public const float GrenadePeakAlpha = 0.85f;
    public const float GrenadeAlbedoAlpha = 0.80f;
    public const float GrenadeQuadRadiusScale = 0.62f;
    public const float GrenadeSpread = 0.55f;

    // --- Ambient Battle Smoke & Crater Wisps (BattleParticles) ---
    public const int DriftingSmokeAmount = 28;
    public const float DriftingSmokePeakAlpha = 0.09f;
    public const float DriftingSmokeScaleMin = 4.0f;
    public const float DriftingSmokeScaleMax = 7.0f;

    public const int CraterColumnCount = 3;
    public const int CraterColumnAmount = 16;
    public const float CraterColumnPeakAlpha = 0.18f;
    public const float CraterColumnGrowEnd = 3.2f;

    // --- Spell Impact Smoke (SpellVfx) ---
    public const float SpellSmokePeakAlpha = 0.12f;

    // --- Atmospheric Fog & Ground Mist (BattleAtmosphere) ---
    public const float ExponentialFogDensity = 0.0008f;
    public const float VolumetricFogDensity = 0.0014f;
    public const float GroundMistDensity = 0.026f;
}
