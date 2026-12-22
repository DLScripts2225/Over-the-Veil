using Godot;

namespace OverTheVeil.Battle;

/// <summary>Where the pieces of a damaged trench come to rest.</summary>
public static class WreckPose
{
    /// <summary>A bag lands near its place, or further off when a blast threw it.</summary>
    public static Transform3D Bag(Random rng, Transform3D home, Vector3 thrown, bool wrecked)
    {
        float angle = Next(rng, 0f, MathF.Tau), roll = Next(rng, 0.25f, wrecked ? 1.2f : 0.8f);
        var at = home.Origin + thrown + new Vector3(MathF.Cos(angle) * roll, 0f, MathF.Sin(angle) * roll);
        at = RollDown(at);
        at.Y = TerrainField.SampleHeight(at.X, at.Z) + Next(rng, 0.02f, 0.10f);
        var turn = Basis.FromEuler(new Vector3(Next(rng, -0.35f, 0.35f), Next(rng, 0f, MathF.Tau), Next(rng, -0.30f, 0.30f)));
        return new Transform3D(turn * Basis.FromScale(home.Basis.Scale), at);
    }

    /// <summary>Nothing comes to rest on a trench wall: it slides on until the ground is no longer steep.</summary>
    private static Vector3 RollDown(Vector3 at)
    {
        const float e = 0.15f;
        for (int i = 0; i < 10; i++)
        {
            var slope = new Vector3(TerrainField.SampleHeight(at.X + e, at.Z) - TerrainField.SampleHeight(at.X - e, at.Z), 0f,
                TerrainField.SampleHeight(at.X, at.Z + e) - TerrainField.SampleHeight(at.X, at.Z - e)) / (2f * e);
            if (slope.LengthSquared() < 0.5f) break;
            at -= slope.Normalized() * 0.15f;
        }
        return at;
    }

    /// <summary>Walls lean in on the men, posts tip over and boards come loose.</summary>
    public static Transform3D Timber(Random rng, string model, Transform3D home, bool wrecked)
    {
        if (model == "duckboard")
        {
            float tilt = wrecked ? 0.32f : 0.13f;
            var loose = Basis.FromEuler(new Vector3(Next(rng, -tilt, tilt), Next(rng, -tilt, tilt), Next(rng, -tilt, tilt) * 0.6f));
            return new Transform3D(home.Basis * loose, home.Origin + Vector3.Up * (wrecked ? 0.12f : 0.04f));
        }

        var (inward, sideways) = model switch
        {
            "dugout" => wrecked ? (Next(rng, 0.08f, 0.2f), Next(rng, -0.16f, 0.16f)) : (0f, 0.05f),
            "picket" => (Next(rng, 0.1f, 0.35f) * (wrecked ? 3f : 1f), Next(rng, -0.3f, 0.3f) * (wrecked ? 2f : 1f)),
            _ => (wrecked ? Next(rng, 0.45f, 1.1f) : Next(rng, 0.10f, 0.28f), Next(rng, -0.12f, 0.12f)),
        };
        // Turn about the foot; +z of every piece faces the men.
        float half = TrenchKit.PanelHeight * 0.5f;
        var foot = home.Origin - home.Basis.Y * half;
        var turned = home.Basis * Basis.FromEuler(new Vector3(inward, 0f, sideways));
        return new Transform3D(turned, foot + turned.Y * half + (wrecked ? Vector3.Down * 0.12f : Vector3.Zero));
    }

    private static float Next(Random rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);
}
