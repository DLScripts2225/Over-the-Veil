using Godot;

namespace OverTheVeil.Battle;

/// <summary>
/// Accurate terrain raymarching + bisection against TerrainTextures.SampleHeight so recessed trenches
/// and crater slopes are clicked reliably. Squads are picked by their men: RegimentView.Closeness.
/// </summary>
public static class TerrainRaycaster
{
    public static Vec2? RayGround(Camera3D camera, Vector2 screenPos)
    {
        var origin = camera.ProjectRayOrigin(screenPos);
        var dir = camera.ProjectRayNormal(screenPos).Normalized();

        if (dir.Y >= -0.01f)
        {
            var planeHit = new Plane(Vector3.Up, 0f).IntersectsRay(origin, dir);
            return planeHit is null ? null : new Vec2(planeHit.Value.X, planeHit.Value.Z);
        }

        // Raymarch from tMin to tMax where the ray can cross the heightfield
        float tPrev = 0f;
        float hPrev = origin.Y - TerrainTextures.SampleHeight(origin.X, origin.Z);

        const float step = 1.6f;
        const float maxDist = 220f;
        for (float t = step; t <= maxDist; t += step)
        {
            var p = origin + dir * t;
            float h = p.Y - TerrainTextures.SampleHeight(p.X, p.Z);
            if (h <= 0f && hPrev >= 0f)
            {
                // Bisect for exact intersection
                float lo = tPrev, hi = t;
                for (int i = 0; i < 6; i++)
                {
                    float mid = (lo + hi) * 0.5f;
                    var mp = origin + dir * mid;
                    if (mp.Y - TerrainTextures.SampleHeight(mp.X, mp.Z) > 0f) lo = mid;
                    else hi = mid;
                }
                var hit = origin + dir * ((lo + hi) * 0.5f);
                return new Vec2(hit.X, hit.Z);
            }
            tPrev = t;
            hPrev = h;
        }

        var fallback = new Plane(Vector3.Up, 0f).IntersectsRay(origin, dir);
        return fallback is null ? null : new Vec2(fallback.Value.X, fallback.Value.Z);
    }
}
