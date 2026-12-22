namespace OverTheVeil.Battle;

using OverTheVeil.Core;

public enum BattlefieldArchetype { ContestedRidge, ShatteredWoodline, ShellHoleBog, FortifiedRedoubt }

public readonly record struct HillFeature(float X, float Z, float RadiusX, float RadiusZ, float Height, float RotationRad = 0f);
public readonly record struct WoodCluster(float X, float Z, float Radius, int TreeCount, int LogCount);
public readonly record struct WireGap(float X, float Z, float HalfWidth);
public readonly record struct ObjectiveSpec(string Id, string Name, Vec2 Position, ObjectiveKind Kind = ObjectiveKind.FrontSector);
public readonly record struct TrenchGarrisonSpec(string Id, Alliance Side, Vec2 Center, float HalfWidth);

/// <summary>
/// Deterministic, seeded procedural WWI trench battlefield layout generator.
/// Produces distinct height archetypes, asymmetric curved zigzag fire trenches,
/// communication/sap trenches, wire breach lanes, wood clusters, structures, craters,
/// and synced objective/garrison coordinates.
/// </summary>
public sealed class BattlefieldLayout
{
    public int Seed { get; }
    public BattlefieldArchetype Archetype { get; }
    public TrenchLine[] FireLines { get; }
    public TrenchLine[] AuxLines { get; }
    public TerrainField.Crater[] Craters { get; }
    public HillFeature[] Hills { get; }
    public WoodCluster[] WoodClusters { get; }
    /// <summary>Pillboxes, buildings and walls still standing: solid for squads and soldiers.</summary>
    public StructureDef[] Structures { get; private set; }
    public WireGap[] WireGaps { get; private set; }
    public ObjectiveSpec[] Objectives { get; }
    public TrenchGarrisonSpec[] Garrisons { get; }
    public float WetnessBoost { get; }
    public float PuddleBoost { get; }
    public float RuinDensity { get; }

    public const float WireOffset = 5.6f, WireHalfDepth = 1.9f;

    public float WireZ(TrenchLine line, float x) => line.CenterZ(x) + line.FrontDir * WireOffset;

    /// <summary>Adds a breach. Existing gaps keep their index, because routes under way refer to it. False when no more can be told apart.</summary>
    public bool OpenWire(WireGap gap)
    {
        if (WireGaps.Length >= RouteBarriers.TrenchKeys) return false;
        WireGaps = WireGaps.Append(gap).ToArray();
        return true;
    }

    /// <summary>Takes a collapsed structure off the map as an obstacle.</summary>
    public void RemoveStructure(StructureDef structure) => Structures = Structures.Where(s => s != structure).ToArray();

    /// <summary>Returns true if (x, z) lies inside a barbed-wire apron in front of a fire trench and outside any breach gap.</summary>
    public bool IsInWire(float x, float z, float bandHalfDepth = WireHalfDepth)
    {
        foreach (var gap in WireGaps)
        {
            if (MathF.Abs(x - gap.X) <= gap.HalfWidth && MathF.Abs(z - gap.Z) <= bandHalfDepth + 1.2f)
                return false;
        }
        foreach (var line in FireLines)
        {
            if (MathF.Abs(x) > TrenchLines.HalfLength) continue;
            float wireZ = WireZ(line, x);
            if (MathF.Abs(z - wireZ) <= bandHalfDepth)
                return true;
        }
        return false;
    }

    /// <summary>Finds the nearest wire breach gap within maxHorizontalDist when approaching a wire apron.</summary>
    public WireGap? FindNearestWireGap(float x, float z, float maxHorizontalDist = 6.5f)
    {
        WireGap? best = null;
        float bestDistSq = maxHorizontalDist * maxHorizontalDist;
        foreach (var gap in WireGaps)
        {
            if (MathF.Abs(z - gap.Z) > 5.5f) continue;
            float dx = gap.X - x;
            float dz = gap.Z - z;
            float dSq = dx * dx + dz * dz;
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                best = gap;
            }
        }
        return best;
    }

    private BattlefieldLayout(
        int seed,
        BattlefieldArchetype archetype,
        TrenchLine[] fireLines,
        TrenchLine[] auxLines,
        TerrainField.Crater[] craters,
        HillFeature[] hills,
        WoodCluster[] woodClusters,
        StructureDef[] structures,
        WireGap[] wireGaps,
        ObjectiveSpec[] objectives,
        TrenchGarrisonSpec[] garrisons,
        float wetnessBoost,
        float puddleBoost,
        float ruinDensity)
    {
        Seed = seed;
        Archetype = archetype;
        FireLines = fireLines;
        AuxLines = auxLines;
        Craters = craters;
        Hills = hills;
        WoodClusters = woodClusters;
        Structures = structures;
        WireGaps = wireGaps;
        Objectives = objectives;
        Garrisons = garrisons;
        WetnessBoost = wetnessBoost;
        PuddleBoost = puddleBoost;
        RuinDensity = ruinDensity;
    }

    public static BattlefieldLayout Generate(
        int seed,
        string sectorId,
        string terrainType,
        int defenderFortLevel = 0,
        Alliance defenderAlliance = Alliance.CentralPowers)
    {
        int effectiveSeed = seed != 0 ? seed : HashSectorSeed(sectorId, terrainType);
        var rng = new Random(effectiveSeed);

        BattlefieldArchetype arch = terrainType switch
        {
            "hills" or "mountain" => BattlefieldArchetype.ContestedRidge,
            "forest" => BattlefieldArchetype.ShatteredWoodline,
            _ => (BattlefieldArchetype)(Math.Abs(effectiveSeed) % 4),
        };

        float entSkew = (float)(rng.NextDouble() * 3.0 - 1.5);
        float cpSkew = (float)(rng.NextDouble() * 3.0 - 1.5);
        float waveAmp = arch switch
        {
            BattlefieldArchetype.ContestedRidge => 2.6f,
            BattlefieldArchetype.FortifiedRedoubt => 2.1f,
            BattlefieldArchetype.ShatteredWoodline => 1.8f,
            _ => 1.5f,
        };
        float phaseA = (float)(rng.NextDouble() * MathF.Tau);
        float phaseB = (float)(rng.NextDouble() * MathF.Tau);
        float salientDir = rng.NextDouble() < 0.5 ? 1f : -1f;

        float CurveEnt(float x) => salientDir * waveAmp * MathF.Sin(x * 0.062f + phaseA) + 0.6f * MathF.Cos(x * 0.13f + phaseB);
        float CurveCp(float x) => -salientDir * waveAmp * MathF.Sin(x * 0.058f + phaseB) + 0.6f * MathF.Cos(x * 0.11f + phaseA);

        float? entGap = arch == BattlefieldArchetype.ShatteredWoodline ? (float)(rng.NextDouble() * 14f - 7f) : null;
        float? cpGap = arch == BattlefieldArchetype.ShellHoleBog ? (float)(rng.NextDouble() * 14f - 7f) : null;

        var entRear = TrenchLine.BuildCurvedFireLine(-28.5f + entSkew * 0.4f, 1f, 46f, 3.6f, 2.0f, 0.85f, 0.2f, x => CurveEnt(x) * 0.45f);
        var entFront = TrenchLine.BuildCurvedFireLine(-15.5f + entSkew * 0.6f, 1f, 46f, 3.5f, 2.0f, 0.88f, 0.0f, CurveEnt, entGap, entGap + 4.5f);
        var cpFront = TrenchLine.BuildCurvedFireLine(15.5f + cpSkew * 0.6f, -1f, 46f, 3.5f, 2.0f, 0.88f, 0.4f, CurveCp, cpGap, cpGap + 4.5f);
        var cpRear = TrenchLine.BuildCurvedFireLine(28.5f + cpSkew * 0.4f, -1f, 46f, 3.6f, 2.0f, 0.85f, 0.6f, x => CurveCp(x) * 0.45f);
        var fireLines = new[] { entRear, entFront, cpFront, cpRear };

        // Communication trenches linking rear <-> front + forward sap trenches jutting into No Man's Land
        var aux = new List<TrenchLine>();
        float[] commXs = { -20f + (float)(rng.NextDouble() * 6f - 3f), 0f + (float)(rng.NextDouble() * 6f - 3f), 20f + (float)(rng.NextDouble() * 6f - 3f) };
        foreach (float cx in commXs)
        {
            aux.Add(TrenchLine.BuildConnectorLine(cx, entRear.CenterZ(cx), cx + (float)(rng.NextDouble() * 3f - 1.5f), entFront.CenterZ(cx), TrenchKind.Communication, 0.7f, 3.2f));
            aux.Add(TrenchLine.BuildConnectorLine(cx, cpRear.CenterZ(cx), cx + (float)(rng.NextDouble() * 3f - 1.5f), cpFront.CenterZ(cx), TrenchKind.Communication, 0.7f, 3.2f));
        }

        float sapX1 = (float)(rng.NextDouble() * 18f - 9f);
        float sapX2 = (float)(rng.NextDouble() * 18f - 9f);
        aux.Add(TrenchLine.BuildConnectorLine(sapX1, entFront.CenterZ(sapX1), sapX1 + salientDir * 2.5f, entFront.CenterZ(sapX1) + 7.5f, TrenchKind.Sap, 0.55f, 2.6f));
        aux.Add(TrenchLine.BuildConnectorLine(sapX2, cpFront.CenterZ(sapX2), sapX2 - salientDir * 2.5f, cpFront.CenterZ(sapX2) - 7.5f, TrenchKind.Sap, 0.55f, 2.6f));

        foreach (var line in fireLines) TrenchCrossings.AddMouths(line, aux);

        var hills = new List<HillFeature>();
        var woods = new List<WoodCluster>();
        var structures = new List<StructureDef>();
        var objectives = new List<ObjectiveSpec>();
        float wetness = 0f, puddle = 0f, ruinDensity = 1.0f;
        int nmlCraters = 70;

        var defFront = defenderAlliance == Alliance.Entente ? entFront : cpFront;
        var defRear = defenderAlliance == Alliance.Entente ? entRear : cpRear;
        string westName = "West Parapet", centerName = "Central Redoubt", eastName = "East Traverse";

        switch (arch)
        {
            case BattlefieldArchetype.ContestedRidge:
            {
                float ridgeX = (float)(rng.NextDouble() * 16f - 8f);
                float ridgeRot = (float)(rng.NextDouble() * 0.45f - 0.22f);
                hills.Add(new HillFeature(ridgeX, 0f, 18f, 7.5f, 2.95f, ridgeRot));
                hills.Add(new HillFeature(-24f, -3f, 10f, 6.5f, 1.85f, 0.2f));
                hills.Add(new HillFeature(25f, 3f, 11f, 6.5f, 2.1f, -0.25f));
                woods.Add(new WoodCluster(-44f, 4f, 13f, 28, 6));
                woods.Add(new WoodCluster(44f, -6f, 13f, 28, 6));
                westName = "Chalk Spur";
                centerName = "Ridge Crest";
                eastName = "Sunken Ravine";
                ruinDensity = 0.7f;
                nmlCraters = 64;
                break;
            }
            case BattlefieldArchetype.ShatteredWoodline:
            {
                hills.Add(new HillFeature(-14f, 2f, 14f, 9f, 1.25f, 0.15f));
                hills.Add(new HillFeature(16f, -2f, 13f, 8f, 1.15f, -0.18f));
                woods.Add(new WoodCluster(-24f, 0f, 9.5f, 32, 9));
                woods.Add(new WoodCluster(24f, 1f, 10f, 34, 10));
                woods.Add(new WoodCluster(-42f, -14f, 12f, 28, 6));
                woods.Add(new WoodCluster(42f, 12f, 12f, 28, 6));
                woods.Add(new WoodCluster(-3f, -1f, 5.5f, 12, 5));
                westName = "Delville Copse";
                centerName = "Shattered Glade";
                eastName = "Timber Strongpoint";
                ruinDensity = 0.6f;
                nmlCraters = 58;
                break;
            }
            case BattlefieldArchetype.ShellHoleBog:
            {
                // Low flooded flats with two narrow raised dry causeways
                hills.Add(new HillFeature(-10f, 0f, 3.8f, 14f, 0.85f, 0.14f));
                hills.Add(new HillFeature(12f, 0f, 3.8f, 14f, 0.85f, -0.14f));
                woods.Add(new WoodCluster(-45f, 2f, 11f, 16, 5));
                woods.Add(new WoodCluster(45f, -4f, 11f, 16, 5));
                westName = "Drowned Crater";
                centerName = "Duckboard Causeway";
                eastName = "Bog Redoubt";
                wetness = 1.45f;
                puddle = 0.42f;
                ruinDensity = 0.8f;
                nmlCraters = 115;
                break;
            }
            default: // FortifiedRedoubt
            {
                // Sunken road trough across No Man's Land + reinforced concrete structures
                hills.Add(new HillFeature(0f, 0f, 28f, 3.6f, -0.75f, 0.08f));
                hills.Add(new HillFeature(-19f, 5f, 9f, 6f, 1.35f));
                hills.Add(new HillFeature(19f, -5f, 9f, 6f, 1.35f));
                float defZ = defenderAlliance == Alliance.Entente ? -9f : 9f;
                structures.Add(new StructureDef(-20f, defZ * 0.55f, defenderAlliance == Alliance.Entente ? 0f : MathF.PI, 4.2f, 3.0f));
                structures.Add(new StructureDef(0f, defZ * 0.25f, defenderAlliance == Alliance.Entente ? 0f : MathF.PI, 4.8f, 3.4f));
                structures.Add(new StructureDef(20f, defZ * 0.55f, defenderAlliance == Alliance.Entente ? 0f : MathF.PI, 4.2f, 3.0f));
                structures.Add(new StructureDef(-10f, -defZ * 0.75f, defenderAlliance == Alliance.Entente ? MathF.PI : 0f, 3.8f, 2.8f));
                if (defenderFortLevel > 0)
                    structures.Add(new StructureDef(10f, defZ * 0.8f, defenderAlliance == Alliance.Entente ? 0f : MathF.PI, 4.0f, 2.8f));
                woods.Add(new WoodCluster(-46f, 0f, 11f, 18, 5));
                woods.Add(new WoodCluster(46f, 0f, 11f, 18, 5));
                westName = "West Blockhouse";
                centerName = "Sunken Road";
                eastName = "Concrete Redoubt";
                ruinDensity = 1.9f;
                nmlCraters = 78;
                break;
            }
        }

        // Asymmetric trench warfare objectives: 3 Front Trench Sectors + 1 Rear Command Trench
        objectives.Add(new ObjectiveSpec("obj_west", westName, new Vec2(-22f, defFront.CenterZ(-22f)), ObjectiveKind.FrontSector));
        objectives.Add(new ObjectiveSpec("obj_center", centerName, new Vec2(0f, defFront.CenterZ(0f)), ObjectiveKind.FrontSector));
        objectives.Add(new ObjectiveSpec("obj_east", eastName, new Vec2(22f, defFront.CenterZ(22f)), ObjectiveKind.FrontSector));
        objectives.Add(new ObjectiveSpec("obj_command", "Command Trench", new Vec2(0f, defRear.CenterZ(0f)), ObjectiveKind.CommandTrench));

        // Build seeded craters clear of all fire trenches
        var craters = new List<TerrainField.Crater>();
        if (arch == BattlefieldArchetype.ShellHoleBog)
            craters.Add(new TerrainField.Crater(-21f, 2.5f, 4.8f, 1.35f));
        else
            craters.Add(new TerrainField.Crater(-12f, 0f, 4.1f, 1.15f));

        bool ClearOfFireTrenches(float x, float z, float r)
        {
            foreach (var l in fireLines)
            {
                if (z < l.MinZ - r * 1.5f - 2.6f || z > l.MaxZ + r * 1.5f + 2.6f) continue;
                var (d, _) = l.Query(x, z);
                if (d < r * 1.4f + TrenchLines.TopHalfWidth + 1.5f) return false;
            }
            return true;
        }

        int guard = 0;
        while (craters.Count < nmlCraters && guard++ < 4000)
        {
            float x = (float)(rng.NextDouble() * 100.0 - 50.0);
            float z = (float)(rng.NextDouble() * 24.0 - 12.0);
            float r = (float)(1.05 + rng.NextDouble() * rng.NextDouble() * (arch == BattlefieldArchetype.ShellHoleBog ? 4.0 : 3.2));
            if (!ClearOfFireTrenches(x, z, r)) continue;
            craters.Add(new TerrainField.Crater(x, z, r, r * (0.20f + (float)rng.NextDouble() * 0.16f)));
        }
        guard = 0;
        int totalCraters = nmlCraters + 45;
        while (craters.Count < totalCraters && guard++ < 3000)
        {
            float x = (float)(rng.NextDouble() * 120.0 - 60.0);
            float z = (float)(rng.NextDouble() * 110.0 - 55.0);
            float r = (float)(0.8 + rng.NextDouble() * 2.0);
            if (!ClearOfFireTrenches(x, z, r)) continue;
            craters.Add(new TerrainField.Crater(x, z, r, r * (0.16f + (float)rng.NextDouble() * 0.12f)));
        }

        // Build barbed-wire breach gaps (2-3 per fire line) so lanes open naturally
        var gaps = new List<WireGap>();
        foreach (var line in fireLines)
        {
            int count = Math.Abs(line.BaseZ) < 20f ? 3 : 2;
            for (int g = 0; g < count; g++)
            {
                float gx = -32f + g * (64f / Math.Max(1, count - 1)) + (float)(rng.NextDouble() * 8f - 4f);
                float gz = line.CenterZ(gx) + line.FrontDir * 5.6f;
                gaps.Add(new WireGap(gx, gz, 3.8f));
            }
        }

        // Synced garrison points sitting directly on each curved fire trench floor
        var garrisons = new List<TrenchGarrisonSpec>();
        float[] gxSlots = { -22f, 0f, 22f };
        int gIdx = 0;
        foreach (var line in new[] { entRear, entFront })
            foreach (float gx in gxSlots)
                garrisons.Add(new TrenchGarrisonSpec($"tr_ent_{gIdx++}", Alliance.Entente, new Vec2(gx, line.CenterZ(gx)), 6.0f));
        gIdx = 0;
        foreach (var line in new[] { cpRear, cpFront })
            foreach (float gx in gxSlots)
                garrisons.Add(new TrenchGarrisonSpec($"tr_cp_{gIdx++}", Alliance.CentralPowers, new Vec2(gx, line.CenterZ(gx)), 6.0f));

        // Concrete was poured on level ground; without this the garrison and its sandbags stand on old crater rims.
        craters.RemoveAll(c => structures.Any(s => s.DistanceTo(new Vec2(c.X, c.Z)) < c.Radius * 1.5f));
        StructurePlacer.AddBuildings(structures, effectiveSeed, ruinDensity, fireLines.Concat(aux).ToArray(), craters, gaps, objectives, woods);

        return new BattlefieldLayout(
            effectiveSeed,
            arch,
            fireLines,
            aux.ToArray(),
            craters.ToArray(),
            hills.ToArray(),
            woods.ToArray(),
            structures.ToArray(),
            gaps.ToArray(),
            objectives.ToArray(),
            garrisons.ToArray(),
            wetness,
            puddle,
            ruinDensity);
    }

    private static int HashSectorSeed(string sectorId, string terrainType)
    {
        unchecked
        {
            int h = 1917;
            foreach (char c in sectorId ?? "verdun") h = h * 31 + c;
            foreach (char c in terrainType ?? "plains") h = h * 31 + c;
            return h == 0 ? 1917 : Math.Abs(h);
        }
    }
}
