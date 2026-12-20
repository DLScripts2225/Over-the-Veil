using Godot;

namespace OverTheVeil.Campaign;

/// <summary>
/// Builds a single batched, terrain-conforming 3D river mesh along Europe's
/// Catmull-Rom curved river splines with narrow headwaters widening toward estuaries,
/// organic bank edges, deepened valley seating, and natural deep navy-to-teal water shading
/// with zero artificial cyan glow.
/// </summary>
public partial class CampaignRiverBuilder : Node3D
{
    private const string RiverShaderCode = """
        shader_type spatial;
        render_mode blend_mix, depth_draw_never, cull_back, diffuse_burley, specular_schlick_ggx;

        uniform vec3 deep_color : source_color = vec3(0.09, 0.20, 0.30);
        uniform vec3 shallow_color : source_color = vec3(0.17, 0.34, 0.44);
        uniform vec3 bank_mud_color : source_color = vec3(0.13, 0.16, 0.11);
        uniform float flow_speed = 0.28;

        varying vec3 wpos;

        float hash21(vec2 p) {
            p = fract(p * vec2(127.1, 311.7));
            p += dot(p, p + 34.5);
            return fract(p.x * p.y);
        }

        float vnoise(vec2 p) {
            vec2 i = floor(p);
            vec2 f = fract(p);
            f = f * f * (3.0 - 2.0 * f);
            return mix(
                mix(hash21(i), hash21(i + vec2(1.0, 0.0)), f.x),
                mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), f.x),
                f.y
            );
        }

        void vertex() {
            wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
        }

        void fragment() {
            float edge = min(UV.x, 1.0 - UV.x);
            float edge_jitter = (vnoise(wpos.xz * 3.8) - 0.5) * 0.18;
            float e_mod = edge + edge_jitter;
            float bank_alpha = smoothstep(0.04, 0.30, e_mod);
            float center_depth = smoothstep(0.12, 0.48, e_mod);

            float n1 = vnoise(vec2(UV.x * 7.5, UV.y * 3.2 - TIME * flow_speed));
            float n2 = vnoise(vec2(wpos.x * 2.8 - TIME * 0.06, wpos.z * 2.8 + TIME * 0.05));
            float ripple = n1 * 0.55 + n2 * 0.45;

            float eps = 0.06;
            float rx = vnoise(vec2((wpos.x + eps) * 2.8 - TIME * 0.06, wpos.z * 2.8 + TIME * 0.05)) - n2;
            float rz = vnoise(vec2(wpos.x * 2.8 - TIME * 0.06, (wpos.z + eps) * 2.8 + TIME * 0.05)) - n2;
            vec3 n_world = normalize(vec3(rx * 2.2, 1.0, rz * 2.2));
            NORMAL = normalize((VIEW_MATRIX * vec4(n_world, 0.0)).xyz);

            vec3 water_col = mix(shallow_color, deep_color, center_depth * 0.90);
            water_col += vec3(0.015, 0.028, 0.036) * (ripple - 0.5);
            vec3 col = mix(bank_mud_color, water_col, smoothstep(0.06, 0.22, edge));

            ALBEDO = col;
            EMISSION = vec3(0.0);
            ALPHA = bank_alpha * 0.94;
            ROUGHNESS = mix(0.24, 0.08, center_depth);
            SPECULAR = 0.85;
        }
        """;

    public void Build(Func<float, float, float> sampleMeshHeight)
    {
        foreach (Node c in GetChildren()) c.QueueFree();

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        const float yOffset = 0.024f;

        foreach (var (major, rawPts) in EuropeMapData.RiverPolylines)
        {
            if (rawPts.Length < 2) continue;
            int n = rawPts.Length;
            float baseHalfW = major ? 0.105f : 0.068f;

            var left = new Vector3[n];
            var center = new Vector3[n];
            var right = new Vector3[n];
            var arcV = new float[n];
            var offshore = new bool[n];

            float totalArc = 0f;
            for (int i = 0; i < n; i++)
            {
                var p = new Vector2(rawPts[i].X, rawPts[i].Z);
                if (i > 0)
                {
                    var prev = new Vector2(rawPts[i - 1].X, rawPts[i - 1].Z);
                    totalArc += p.DistanceTo(prev);
                }
                arcV[i] = totalArc * 1.4f;
                offshore[i] = EuropeMapData.SampleCoastSignedDist(p.X, p.Y) < -0.10f;

                Vector2 pPrev = i > 0 ? new Vector2(rawPts[i - 1].X, rawPts[i - 1].Z) : p;
                Vector2 pNext = i < n - 1 ? new Vector2(rawPts[i + 1].X, rawPts[i + 1].Z) : p;
                Vector2 dir = pNext - pPrev;
                if (dir.LengthSquared() < 1e-6f) dir = Vector2.Right;
                else dir = dir.Normalized();

                var perp = new Vector2(-dir.Y, dir.X);
                float tAlong = (float)i / (n - 1);
                float halfW = baseHalfW * Mathf.Lerp(0.28f, 1.38f, MathF.Pow(tAlong, 1.25f));

                var lp = p - perp * halfW;
                var rp = p + perp * halfW;
                float yc = sampleMeshHeight(p.X, p.Y);
                float yl = sampleMeshHeight(lp.X, lp.Y);
                float yr = sampleMeshHeight(rp.X, rp.Y);
                float y = MathF.Max(yc, MathF.Max(yl, yr) * 0.65f + yc * 0.35f) + yOffset;

                left[i] = new Vector3(lp.X, y, lp.Y);
                center[i] = new Vector3(p.X, y, p.Y);
                right[i] = new Vector3(rp.X, y, rp.Y);
            }

            for (int i = 0; i < n - 1; i++)
            {
                if (offshore[i] && offshore[i + 1]) continue;

                float v0 = arcV[i];
                float v1 = arcV[i + 1];

                // Left half strip (clockwise front-facing +Y in Godot)
                st.SetNormal(Vector3.Up); st.SetUV(new Vector2(0f, v0)); st.AddVertex(left[i]);
                st.SetNormal(Vector3.Up); st.SetUV(new Vector2(0f, v1)); st.AddVertex(left[i + 1]);
                st.SetNormal(Vector3.Up); st.SetUV(new Vector2(0.5f, v0)); st.AddVertex(center[i]);

                st.SetNormal(Vector3.Up); st.SetUV(new Vector2(0.5f, v0)); st.AddVertex(center[i]);
                st.SetNormal(Vector3.Up); st.SetUV(new Vector2(0f, v1)); st.AddVertex(left[i + 1]);
                st.SetNormal(Vector3.Up); st.SetUV(new Vector2(0.5f, v1)); st.AddVertex(center[i + 1]);

                // Right half strip (clockwise front-facing +Y in Godot)
                st.SetNormal(Vector3.Up); st.SetUV(new Vector2(0.5f, v0)); st.AddVertex(center[i]);
                st.SetNormal(Vector3.Up); st.SetUV(new Vector2(0.5f, v1)); st.AddVertex(center[i + 1]);
                st.SetNormal(Vector3.Up); st.SetUV(new Vector2(1f, v0)); st.AddVertex(right[i]);

                st.SetNormal(Vector3.Up); st.SetUV(new Vector2(1f, v0)); st.AddVertex(right[i]);
                st.SetNormal(Vector3.Up); st.SetUV(new Vector2(0.5f, v1)); st.AddVertex(center[i + 1]);
                st.SetNormal(Vector3.Up); st.SetUV(new Vector2(1f, v1)); st.AddVertex(right[i + 1]);
            }
        }

        st.Index();
        var mesh = st.Commit();
        var mat = new ShaderMaterial
        {
            Shader = new Shader { Code = RiverShaderCode },
            RenderPriority = 1,
        };

        AddChild(new MeshInstance3D
        {
            Name = "ConformedRiversMesh",
            Mesh = mesh,
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }
}
