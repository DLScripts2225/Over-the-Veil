using Godot;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Campaign;

/// <summary>
/// Builds the sculpted 1914 European terrain mesh, physical relief &amp; vintage atlas textures,
/// continuous national &amp; dashed provincial borders, inner-border shading, sea lanes, and NavigationRegion3D.
/// </summary>
public partial class EuropeTerrainBuilder : Node3D
{
    private const int GridX = 288;
    private const int GridZ = 192;
    private const int TexW = 1024;
    private const int TexH = 682;

    public ShaderMaterial TerrainMaterial { get; private set; } = null!;
    public ImageTexture PoliticalTexture { get; private set; } = null!;
    public NavigationRegion3D NavRegion { get; private set; } = null!;

    private Image _politicalImg = null!;
    private Image _borderImg = null!;
    private ImageTexture _borderTex = null!;
    private MeshInstance3D _terrainMeshInst = null!;
    private Node3D _seaLanesRoot = null!;

    public void Build(IReadOnlyDictionary<string, CampaignFaction> cityOwners)
    {
        var mesh = BuildTerrainMesh();

        var tacTex = BuildTacticalTexture();
        _politicalImg = Image.CreateEmpty(TexW, TexH, true, Image.Format.Rgb8);
        _borderImg = Image.CreateEmpty(TexW, TexH, true, Image.Format.Rgba8);
        _politicalImg.GenerateMipmaps();
        _borderImg.GenerateMipmaps();
        PoliticalTexture = ImageTexture.CreateFromImage(_politicalImg);
        _borderTex = ImageTexture.CreateFromImage(_borderImg);

        RefreshPoliticalOverlay(cityOwners);

        const string matPath = "res://materials/europe_campaign_map.tres";
        ShaderMaterial? shared = ResourceLoader.Exists(matPath) ? GD.Load<ShaderMaterial>(matPath) : null;
        if (shared is not null)
        {
            TerrainMaterial = (ShaderMaterial)shared.Duplicate();
        }
        else
        {
            var shader = GD.Load<Shader>("res://Assets/Shaders/europe_campaign_map.gdshader");
            TerrainMaterial = new ShaderMaterial { Shader = shader };
        }
        TerrainMaterial.SetShaderParameter("tactical_albedo", tacTex);
        TerrainMaterial.SetShaderParameter("political_albedo", PoliticalTexture);
        TerrainMaterial.SetShaderParameter("border_mask", _borderTex);
        TerrainMaterial.SetShaderParameter("strategic_blend", 0f);

        _terrainMeshInst = new MeshInstance3D
        {
            Name = "EuropeTerrainMesh",
            Mesh = mesh,
            MaterialOverride = TerrainMaterial,
        };

        NavRegion = new NavigationRegion3D { Name = "EuropeNavRegion" };
        var navMesh = new NavigationMesh();
        navMesh.CreateFromMesh(mesh);
        NavRegion.NavigationMesh = navMesh;
        NavRegion.AddChild(_terrainMeshInst);
        AddChild(NavRegion);

        BuildSeaLanes();
    }

    public void SetStrategicBlend(float blend)
    {
        TerrainMaterial.SetShaderParameter("strategic_blend", blend);
        _seaLanesRoot.Visible = true;
    }

    public void RefreshPoliticalOverlay(IReadOnlyDictionary<string, CampaignFaction> cityOwners)
    {
        var cities = EuropeMapData.Cities;
        int count = cities.Count;
        var cx = new float[count];
        var cz = new float[count];
        var prov = new string[count];
        var fac = new CampaignFaction[count];
        for (int i = 0; i < count; i++)
        {
            cx[i] = cities[i].X;
            cz[i] = cities[i].Z;
            prov[i] = cities[i].ProvinceId;
            fac[i] = cityOwners.TryGetValue(cities[i].Id, out var f) ? f : cities[i].DefaultFaction;
        }

        // Muted vintage military-atlas ocean bathymetry
        var seaDeep = new Color(0.08f, 0.16f, 0.23f);
        var seaMid = new Color(0.13f, 0.26f, 0.34f);
        var seaShallow = new Color(0.24f, 0.42f, 0.48f);
        var shoreInk = new Color(0.10f, 0.14f, 0.17f);

        static float SmoothStep(float e0, float e1, float x)
        {
            float t = Math.Clamp((x - e0) / (e1 - e0), 0f, 1f);
            return t * t * (3f - 2f * t);
        }

        for (int py = 0; py < TexH; py++)
        {
            float v = (float)py / (TexH - 1);
            float wz = (v - 0.5f) * EuropeMapData.MapDepth;

            for (int px = 0; px < TexW; px++)
            {
                float u = (float)px / (TexW - 1);
                float wx = (u - 0.5f) * EuropeMapData.MapWidth;
                float sd = EuropeMapData.SampleCoastSignedDist(wx, wz);

                if (sd <= 0f)
                {
                    float bathy = EuropeMapData.SampleBathymetry(wx, wz);
                    Color ocean = bathy < 0.45f
                        ? seaDeep.Lerp(seaMid, bathy / 0.45f)
                        : seaMid.Lerp(seaShallow, (bathy - 0.45f) / 0.55f);

                    // Subtle atlas bathymetry contour lines
                    float c1 = 1f - SmoothStep(0f, 0.03f, MathF.Abs(bathy - 0.32f));
                    float c2 = 1f - SmoothStep(0f, 0.025f, MathF.Abs(bathy - 0.65f));
                    ocean = ocean.Lerp(seaShallow * 1.18f, (c1 * 0.28f + c2 * 0.35f));

                    // Crisp dark shoreline ink edge
                    float ink = 1f - SmoothStep(0.0f, 0.18f, -sd);
                    ocean = ocean.Lerp(shoreInk, ink * 0.65f);

                    _politicalImg.SetPixel(px, py, ocean);
                    _borderImg.SetPixel(px, py, Colors.Black);
                    continue;
                }

                // Neutral borderlands outside the 5 playable powers
                bool isNeutralRim = wx > 31.8f
                    || (wx < -27.2f && wz > 12f)
                    || (wz > 22.8f && wx < 18f)
                    || (wx > -1.8f && wx < 7f && wz < -16.5f)
                    || (wz < -22.5f && wx > -3f);

                int bestIdx = 0;
                float bestD = float.MaxValue;
                float secondD = float.MaxValue;
                int secondIdx = 0;

                for (int i = 0; i < count; i++)
                {
                    float dx = wx - cx[i];
                    float dz = wz - cz[i];
                    float d = dx * dx + dz * dz;
                    if (d < bestD)
                    {
                        secondD = bestD;
                        secondIdx = bestIdx;
                        bestD = d;
                        bestIdx = i;
                    }
                    else if (d < secondD)
                    {
                        secondD = d;
                        secondIdx = i;
                    }
                }

                var fBest = isNeutralRim ? CampaignFaction.Neutral : fac[bestIdx];
                var rgb = FactionInfo.PoliticalColor(fBest);
                float paper = 0.96f + 0.04f * MathF.Sin(px * 0.21f) * MathF.Cos(py * 0.21f);
                var polCol = new Color(rgb.R * paper, rgb.G * paper, rgb.B * paper);
                float coastInk = 1f - SmoothStep(0.0f, 0.16f, sd);
                polCol = polCol.Lerp(shoreInk, coastInk * 0.55f);
                _politicalImg.SetPixel(px, py, polCol);

                // R = continuous national border ink, G = inner-border ribbon shade, B = dashed provincial border
                float diff = MathF.Sqrt(secondD) - MathF.Sqrt(bestD);
                float natLine = 0f;
                float innerShade = 0f;
                float provDash = 0f;

                if (!isNeutralRim)
                {
                    bool natBorder = fac[bestIdx] != fac[secondIdx];
                    bool provBorder = prov[bestIdx] != prov[secondIdx];

                    if (natBorder)
                    {
                        natLine = 1f - SmoothStep(0.06f, 0.22f, diff);
                        innerShade = 1f - SmoothStep(0.0f, 1.95f, diff);
                    }
                    else if (provBorder && diff < 0.22f)
                    {
                        float dash = ((px + py) / 5) % 2 == 0 ? 1f : 0f;
                        provDash = dash * (1f - SmoothStep(0.08f, 0.22f, diff));
                    }
                }
                else
                {
                    // Soft rim edge separating neutral rim from active powers
                    bool nearCore = (wx > 31.8f && wx < 32.3f) || (wz > 22.8f && wz < 23.3f && wx < 18f);
                    if (nearCore) natLine = 0.55f;
                }

                float riverMask = EuropeMapData.SampleRiverChannelMask(wx, wz);
                _borderImg.SetPixel(px, py, new Color(natLine, innerShade, provDash, riverMask));
            }
        }

        _politicalImg.GenerateMipmaps();
        _borderImg.GenerateMipmaps();
        PoliticalTexture.Update(_politicalImg);
        _borderTex.Update(_borderImg);
    }

    private static ArrayMesh BuildTerrainMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        for (int gz = 0; gz < GridZ; gz++)
        {
            float v0 = (float)gz / GridZ;
            float v1 = (float)(gz + 1) / GridZ;
            float z0 = (v0 - 0.5f) * EuropeMapData.MapDepth;
            float z1 = (v1 - 0.5f) * EuropeMapData.MapDepth;

            for (int gx = 0; gx < GridX; gx++)
            {
                float u0 = (float)gx / GridX;
                float u1 = (float)(gx + 1) / GridX;
                float x0 = (u0 - 0.5f) * EuropeMapData.MapWidth;
                float x1 = (u1 - 0.5f) * EuropeMapData.MapWidth;

                var p00 = new Vector3(x0, EuropeMapData.SampleHeight(x0, z0), z0);
                var p10 = new Vector3(x1, EuropeMapData.SampleHeight(x1, z0), z0);
                var p01 = new Vector3(x0, EuropeMapData.SampleHeight(x0, z1), z1);
                var p11 = new Vector3(x1, EuropeMapData.SampleHeight(x1, z1), z1);

                st.SetUV(new Vector2(u0, v0)); st.AddVertex(p00);
                st.SetUV(new Vector2(u1, v0)); st.AddVertex(p10);
                st.SetUV(new Vector2(u0, v1)); st.AddVertex(p01);

                st.SetUV(new Vector2(u1, v0)); st.AddVertex(p10);
                st.SetUV(new Vector2(u1, v1)); st.AddVertex(p11);
                st.SetUV(new Vector2(u0, v1)); st.AddVertex(p01);
            }
        }

        st.Index();
        st.GenerateNormals();
        return st.Commit();
    }

    private static ImageTexture BuildTacticalTexture()
    {
        var img = Image.CreateEmpty(TexW, TexH, true, Image.Format.Rgb8);
        var seaDeep = new Color(0.05f, 0.12f, 0.21f);
        var seaMid = new Color(0.09f, 0.22f, 0.32f);
        var seaShallow = new Color(0.18f, 0.39f, 0.46f);
        var shoreLine = new Color(0.12f, 0.17f, 0.20f);
        var sand = new Color(0.62f, 0.57f, 0.45f);
        var britishEmerald = new Color(0.24f, 0.41f, 0.21f);
        var flandersOchre = new Color(0.37f, 0.43f, 0.24f);
        var forestDark = new Color(0.19f, 0.28f, 0.17f);
        var industrialValley = new Color(0.29f, 0.30f, 0.26f);
        var danubePlain = new Color(0.34f, 0.44f, 0.24f);
        var medWarm = new Color(0.42f, 0.43f, 0.28f);
        var hills = new Color(0.36f, 0.34f, 0.25f);
        var highlandOlive = new Color(0.31f, 0.33f, 0.24f);
        var mountainRock = new Color(0.40f, 0.38f, 0.35f);
        var ridgeSlate = new Color(0.48f, 0.47f, 0.44f);
        var snowCap = new Color(0.76f, 0.78f, 0.80f);
        var river = new Color(0.13f, 0.29f, 0.40f);
        var riverBank = new Color(0.25f, 0.30f, 0.22f);
        var road = new Color(0.50f, 0.44f, 0.34f);

        static float SmoothStep(float e0, float e1, float x)
        {
            float t = Math.Clamp((x - e0) / (e1 - e0), 0f, 1f);
            return t * t * (3f - 2f * t);
        }

        // NW directional light vector for baked hillshading (reads crisply at all zoom levels)
        var sunDir = new Vector3(-0.62f, 0.60f, -0.50f).Normalized();

        for (int py = 0; py < TexH; py++)
        {
            float v = (float)py / (TexH - 1);
            float wz = (v - 0.5f) * EuropeMapData.MapDepth;

            for (int px = 0; px < TexW; px++)
            {
                float u = (float)px / (TexW - 1);
                float wx = (u - 0.5f) * EuropeMapData.MapWidth;

                float sd = EuropeMapData.SampleCoastSignedDist(wx, wz);
                float bathy = EuropeMapData.SampleBathymetry(wx, wz);
                Color waterCol = bathy < 0.45f
                    ? seaDeep.Lerp(seaMid, bathy / 0.45f)
                    : seaMid.Lerp(seaShallow, (bathy - 0.45f) / 0.55f);

                // Subtle shelf contour line in water
                float shelfLine = 1f - SmoothStep(0f, 0.025f, MathF.Abs(bathy - 0.48f));
                waterCol = waterCol.Lerp(seaShallow * 1.15f, shelfLine * 0.22f);

                if (sd <= -0.18f)
                {
                    img.SetPixel(px, py, waterCol);
                    continue;
                }

                float h = EuropeMapData.SampleHeight(wx, wz);
                var kind = EuropeMapData.SampleTerrainKind(wx, wz);
                float ridge = EuropeMapData.RidgedFbm(wx * 0.46f, wz * 0.46f, 3);

                // Central-difference elevation normal for crisp directional hillshading
                const float eps = 0.22f;
                float hx = EuropeMapData.SampleHeight(wx + eps, wz) - EuropeMapData.SampleHeight(wx - eps, wz);
                float hz = EuropeMapData.SampleHeight(wx, wz + eps) - EuropeMapData.SampleHeight(wx, wz - eps);
                var nrm = new Vector3(-hx / (2f * eps) * 1.45f, 1f, -hz / (2f * eps) * 1.45f).Normalized();
                float shade = Math.Clamp(0.68f + 0.52f * nrm.Dot(sunDir), 0.50f, 1.24f);

                // Regional layered natural biomes
                Color baseBiome = forestDark.Lerp(flandersOchre, 0.42f);
                float britW = SmoothStep(-12f, -20f, wx) * SmoothStep(-3f, -10f, wz);
                baseBiome = baseBiome.Lerp(britishEmerald, britW);
                float flandersW = SmoothStep(-22f, -15f, wx) * SmoothStep(-1f, -8f, wx)
                    * SmoothStep(-12f, -6f, wz) * SmoothStep(8f, 2f, wz);
                float patch = 0.5f + 0.5f * MathF.Sin(wx * 0.65f) * MathF.Cos(wz * 0.65f);
                baseBiome = baseBiome.Lerp(flandersOchre.Lerp(danubePlain, patch * 0.45f), flandersW);
                float danubeW = SmoothStep(12f, 20f, wx) * SmoothStep(1f, 7f, wz) * SmoothStep(20f, 14f, wz);
                baseBiome = baseBiome.Lerp(danubePlain, danubeW);
                float medW = SmoothStep(12f, 19f, wz);
                baseBiome = baseBiome.Lerp(medWarm, medW * 0.58f);

                // Industrial valley tones near Ruhr & Lille
                float ruhrDist = MathF.Sqrt((wx + 2.8f) * (wx + 2.8f) + (wz + 7.2f) * (wz + 7.2f));
                float lilleDist = MathF.Sqrt((wx + 11.5f) * (wx + 11.5f) + (wz + 4.8f) * (wz + 4.8f));
                if (ruhrDist < 2.8f) baseBiome = baseBiome.Lerp(industrialValley, (1f - ruhrDist / 2.8f) * 0.58f);
                if (lilleDist < 2.0f) baseBiome = baseBiome.Lerp(industrialValley, (1f - lilleDist / 2.0f) * 0.45f);

                Color c = kind switch
                {
                    EuropeTerrainKind.Mountain => highlandOlive.Lerp(mountainRock, SmoothStep(0.92f, 1.32f, h))
                        .Lerp(ridgeSlate, SmoothStep(0.42f, 0.78f, ridge) * 0.65f),
                    EuropeTerrainKind.Hills => baseBiome.Lerp(hills, 0.62f),
                    EuropeTerrainKind.Forest => baseBiome.Lerp(forestDark, 0.62f),
                    _ => baseBiome,
                };

                // Snow-dusted alpine ridges
                if (h > 1.38f && ridge > 0.56f)
                {
                    float snow = SmoothStep(1.38f, 1.66f, h) * SmoothStep(0.56f, 0.82f, ridge);
                    c = c.Lerp(snowCap, snow * 0.52f);
                }

                // Apply baked directional hillshade before rivers/roads
                c *= shade;

                // Smooth anti-aliased rivers with subtle valley bank
                float rDist = EuropeMapData.SampleRiverDist(wx, wz);
                float hMask = SmoothStep(0.84f, 0.50f, h);
                float rBank = SmoothStep(0.52f, 0.28f, rDist) * hMask;
                float rBlend = SmoothStep(0.32f, 0.12f, rDist) * hMask;
                if (rBank > 0.01f) c = c.Lerp(riverBank, rBank * 0.45f);
                if (rBlend > 0.01f) c = c.Lerp(river, rBlend * 0.92f);

                // Subtle road/rail lines
                if (rBlend < 0.25f && EuropeMapData.SampleRoadDist(wx, wz) < 0.13f)
                    c = c.Lerp(road, 0.45f);

                // Sandy coastal fringe + anti-aliased shoreline contour ink
                float shoreSand = (1f - SmoothStep(0.0f, 0.48f, sd)) * 0.48f;
                c = c.Lerp(sand, shoreSand);

                float cov = SmoothStep(-0.18f, 0.14f, sd);
                c = waterCol.Lerp(c, cov);

                float inkEdge = 1f - SmoothStep(0.0f, 0.12f, MathF.Abs(sd));
                c = c.Lerp(shoreLine, inkEdge * 0.52f);

                float grain = 0.95f + 0.05f * MathF.Sin(wx * 1.3f + wz * 1.1f);
                img.SetPixel(px, py, c * grain);
            }
        }
        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }

    private void BuildSeaLanes()
    {
        _seaLanesRoot = new Node3D { Name = "SeaLanes" };
        AddChild(_seaLanesRoot);
        var mat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.76f, 0.88f, 0.94f),
            EmissionEnabled = true,
            Emission = new Color(0.45f, 0.78f, 0.95f),
            EmissionEnergyMultiplier = 0.55f,
        };

        var transforms = new List<Transform3D>();
        foreach (var lane in EuropeMapData.SeaLanes)
        {
            var a = EuropeMapData.GetCity(lane.CityA);
            var b = EuropeMapData.GetCity(lane.CityB);
            var pa = new Vector3(a.X, 0.14f, a.Z);
            var pb = new Vector3(b.X, 0.14f, b.Z);
            float dist = pa.DistanceTo(pb);
            int dashes = Math.Max(6, (int)(dist / 0.72f));
            float yaw = Mathf.Atan2(pb.X - pa.X, pb.Z - pa.Z);
            var basis = Basis.FromEuler(new Vector3(0f, yaw, 0f));
            for (int i = 1; i < dashes; i += 2)
            {
                float t = (float)i / dashes;
                var pos = pa.Lerp(pb, t);
                if (EuropeMapData.IsLand(pos.X, pos.Z)) continue;
                transforms.Add(new Transform3D(basis, pos));
            }
        }

        if (transforms.Count == 0) return;
        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = new BoxMesh { Size = new Vector3(0.18f, 0.035f, 0.34f) },
            InstanceCount = transforms.Count,
        };
        for (int i = 0; i < transforms.Count; i++)
            mm.SetInstanceTransform(i, transforms[i]);
        _seaLanesRoot.AddChild(new MultiMeshInstance3D
        {
            Name = "SeaLaneDashes",
            Multimesh = mm,
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }
}
