using OverTheVeil.Battle;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

[CollectionDefinition("TerrainStaticState", DisableParallelization = true)]
public sealed class TerrainStaticStateCollection { }

[Collection("TerrainStaticState")]
public sealed class ProceduralBattlefieldTests
{
    private static BattleSetup MakeSetup(int seed, string terrainType = "plains") => new(
        "test_sector",
        $"Sector {seed}",
        Alliance.Entente,
        Alliance.CentralPowers,
        new BattleRegimentSpec[]
        {
            new("fr_poilu", 28),
            new("fr_templars", 12),
            new("gb_markiv", 1),
            new("fr_canon75", 4),
        },
        new BattleRegimentSpec[]
        {
            new("de_infanterie", 28),
            new("de_ironhex", 12),
            new("ah_muddead", 1),
        },
        null,
        PlayerSide: Alliance.Entente,
        TerrainType: terrainType,
        BattleSeed: seed);

    [Fact]
    public void DistinctSeeds_ProduceDistinctArchetypesHeightsTrenchesAndObjectives()
    {
        try
        {
            var a = BattlefieldLayout.Generate(100, "sector_a", "plains"); // ContestedRidge (100 % 4 == 0)
            var b = BattlefieldLayout.Generate(101, "sector_b", "plains"); // ShatteredWoodline (101 % 4 == 1)
            var c = BattlefieldLayout.Generate(102, "sector_c", "plains"); // ShellHoleBog (102 % 4 == 2)
            var d = BattlefieldLayout.Generate(103, "sector_d", "plains"); // FortifiedRedoubt (103 % 4 == 3)

            Assert.Equal(BattlefieldArchetype.ContestedRidge, a.Archetype);
            Assert.Equal(BattlefieldArchetype.ShatteredWoodline, b.Archetype);
            Assert.Equal(BattlefieldArchetype.ShellHoleBog, c.Archetype);
            Assert.Equal(BattlefieldArchetype.FortifiedRedoubt, d.Archetype);

            Assert.NotEqual(a.Objectives[1].Name, c.Objectives[1].Name);
            Assert.NotEqual(a.Objectives[0].Position, d.Objectives[0].Position);
            Assert.True(c.Craters.Length > b.Craters.Length);
            Assert.NotEmpty(d.Structures);
            Assert.NotEmpty(a.AuxLines);
            Assert.NotEmpty(b.WoodClusters);
            Assert.NotEmpty(a.WireGaps);

            // Height profiles genuinely differ (sample center of ridge vs bog)
            TerrainField.ApplyLayout(a);
            float hRidge = TerrainField.SampleHeight(0f, 0f);
            TerrainField.ApplyLayout(c);
            float hBog = TerrainField.SampleHeight(0f, 0f);
            Assert.True(hRidge > hBog + 0.5f, $"Expected ridge height ({hRidge}) > bog height ({hBog}) + 0.5");
        }
        finally
        {
            TerrainField.ResetDefault();
        }
    }

    [Fact]
    public void SameSeed_IsDeterministic()
    {
        var first = BattlefieldLayout.Generate(2026, "verdun", "plains");
        var second = BattlefieldLayout.Generate(2026, "verdun", "plains");

        Assert.Equal(first.Archetype, second.Archetype);
        Assert.Equal(first.Craters.Length, second.Craters.Length);
        Assert.Equal(first.Objectives.Length, second.Objectives.Length);
        for (int i = 0; i < first.Objectives.Length; i++)
            Assert.Equal(first.Objectives[i].Position, second.Objectives[i].Position);
        for (int i = 0; i < first.Garrisons.Length; i++)
            Assert.Equal(first.Garrisons[i].Center, second.Garrisons[i].Center);
    }

    [Theory]
    [InlineData(100)]
    [InlineData(102)]
    [InlineData(103)]
    public void GeneratedBattlefields_HaveValidBoundsGroundedGarrisonsAndPlayablePaths(int seed)
    {
        try
        {
            var sim = new BattleSim(MakeSetup(seed));
            Assert.NotNull(sim.Layout);

            // Objectives inside playable field bounds
            foreach (var obj in sim.Objectives)
            {
                Assert.InRange(obj.Position.X, -42f, 42f);
                Assert.InRange(obj.Position.Z, -36f, 36f);
                float hy = TerrainField.SampleHeight(obj.Position.X, obj.Position.Z);
                Assert.True(float.IsFinite(hy));
            }

            // All spawned squads inside field bounds with finite terrain height
            foreach (var sq in sim.Squads)
            {
                Assert.InRange(sq.Position.X, -BattleSim.FieldHalfWidth + 1f, BattleSim.FieldHalfWidth - 1f);
                Assert.InRange(sq.Position.Z, -BattleSim.FieldHalfDepth + 1f, BattleSim.FieldHalfDepth - 1f);
                Assert.True(float.IsFinite(TerrainField.SampleHeight(sq.Position.X, sq.Position.Z)));
            }

            // Every fire-trench garrison sits accurately on a carved trench floor
            foreach (var g in sim.Layout.Garrisons)
            {
                Assert.InRange(g.Center.X, -42f, 42f);
                Assert.InRange(g.Center.Z, -36f, 36f);
                float minDist = sim.Layout.FireLines.Min(l => l.Query(g.Center.X, g.Center.Z).Dist);
                Assert.True(minDist < 0.05f, $"Garrison {g.Id} is {minDist}m from nearest trench line.");
            }

            // Playable slopes from spawn across No Man's Land to the front approach (ignore intentional vertical trench walls)
            var entSpawn = sim.Squads.First(s => s.Side == Alliance.Entente && !s.Def.Has(UnitTrait.Artillery)).Position;
            foreach (var obj in sim.Objectives.Where(o => o.Kind == ObjectiveKind.FrontSector))
            {
                float maxSampledStep = 0f;
                const int steps = 24;
                for (int i = 0; i < steps; i++)
                {
                    float t0 = (float)i / steps;
                    float t1 = (float)(i + 1) / steps;
                    float x0 = entSpawn.X + (obj.Position.X - entSpawn.X) * t0;
                    float z0 = entSpawn.Z + (obj.Position.Z - entSpawn.Z) * t0;
                    float x1 = entSpawn.X + (obj.Position.X - entSpawn.X) * t1;
                    float z1 = entSpawn.Z + (obj.Position.Z - entSpawn.Z) * t1;
                    bool nearTrench = sim.Layout.FireLines.Any(l => l.Query(x0, z0).Dist < 4.5f || l.Query(x1, z1).Dist < 4.5f);
                    if (nearTrench) continue;
                    float h0 = TerrainField.SampleHeight(x0, z0);
                    float h1 = TerrainField.SampleHeight(x1, z1);
                    maxSampledStep = MathF.Max(maxSampledStep, MathF.Abs(h1 - h0));
                }
                Assert.True(maxSampledStep < 2.2f, $"Unplayable cliff step {maxSampledStep} on seed {seed}");
            }
        }
        finally
        {
            TerrainField.ResetDefault();
        }
    }
}
