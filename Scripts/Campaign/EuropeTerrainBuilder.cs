using Godot;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Campaign;

/// <summary>
/// Builds the sculpted 1914 European terrain mesh, physical relief &amp; vintage atlas textures,
/// continuous national &amp; dashed provincial borders, inner-border shading, and sea lanes.
/// </summary>
public partial class EuropeTerrainBuilder : Node3D
{
    private const int TexW = 1024;
    private const int TexH = 682;

    public ShaderMaterial TerrainMaterial { get; private set; } = null!;
    public ImageTexture PoliticalTexture { get; private set; } = null!;

    private Image _politicalImg = null!;
    private Image _borderImg = null!;
    private ImageTexture _borderTex = null!;
    private Node3D _seaLanesRoot = null!;
    private CampaignRiverBuilder? _rivers;
    private CampaignForestBuilder? _forests;

    public void Build(IReadOnlyDictionary<string, CampaignFaction> cityOwners)
    {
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

        TerrainMaterial.SetShaderParameter("relief_map", MapRelief.BuildTexture());
        var ground = new Node3D { Name = "EuropeTerrain" };
        AddChild(ground);
        MapTerrainMesh.Build(ground, TerrainMaterial);

        BuildSeaLanes();

        _rivers = new CampaignRiverBuilder { Name = "Rivers" };
        AddChild(_rivers);
        _rivers.Build(SampleMeshHeight);

        _forests = new CampaignForestBuilder { Name = "Forests" };
        AddChild(_forests);
        _forests.Build(SampleMeshHeight);
    }

    /// <summary>Height of the drawn ground.</summary>
    public float SampleMeshHeight(float x, float z) => MapRelief.HeightAt(x, z);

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
                float sd = MapRelief.CoastAt(wx, wz);

                if (sd <= -0.25f) // land colour runs on a little way under the water; the shader draws the exact shore
                {
                    float bathy = EuropeMapData.SampleBathymetry(wx, wz);
                    Color ocean = bathy < 0.45f
                        ? seaDeep.Lerp(seaMid, bathy / 0.45f)
                        : seaMid.Lerp(seaShallow, (bathy - 0.45f) / 0.55f);

                    // Subtle atlas bathymetry contour lines
                    float c1 = 1f - SmoothStep(0f, 0.03f, MathF.Abs(bathy - 0.32f));
                    float c2 = 1f - SmoothStep(0f, 0.025f, MathF.Abs(bathy - 0.65f));
                    ocean = ocean.Lerp(seaShallow * 1.18f, (c1 * 0.24f + c2 * 0.28f));

                    // Soft shallow-water transition near shore (no harsh dark ink edge)
                    float shoreGlow = 1f - SmoothStep(0.0f, 0.42f, -sd);
                    ocean = ocean.Lerp(seaShallow * 1.12f, shoreGlow * 0.34f);

                    _politicalImg.SetPixel(px, py, ocean);
                    _borderImg.SetPixel(px, py, Colors.Black);
                    continue;
                }

                // Neutral borderlands outside the 5 playable powers (in geographic lon/lat)
                float lon = wx / EuropeMapData.DegLonToX + EuropeMapData.CenterLon;
                float lat = EuropeMapData.CenterLat - wz / EuropeMapData.DegLatToZ;
                bool isNeutralRim = lon > 25.5f
                    || (lon < -1.8f && lat < 43.2f)
                    || (lat < 42.6f && lon < 6.0f)
                    || (lat < 45.2f && lon < 13.4f)
                    || (lat > 54.7f && lon > 7.5f && lon < 13.0f)
                    || (lat > 55.5f && lon > 4.0f);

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
                float coastInk = 1f - SmoothStep(0.0f, 0.14f, sd);
                polCol = polCol.Lerp(shoreInk, coastInk * 0.14f);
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
                        natLine = 1f - SmoothStep(0.03f, 0.12f, diff);
                        float g = 1f - SmoothStep(0.0f, 0.52f, diff);
                        innerShade = g * g;
                    }
                    else if (provBorder && diff < 0.22f)
                    {
                        float dash = ((px + py) / 5) % 2 == 0 ? 1f : 0f;
                        provDash = dash * (1f - SmoothStep(0.08f, 0.22f, diff));
                    }
                }
                else
                {
                    // Keep neutral rim clean without artificial straight latitude/longitude stripes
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

    private static ImageTexture BuildTacticalTexture()
    {
        var img = Image.CreateEmpty(TexW, TexH, true, Image.Format.Rgb8);
        var seaDeep = new Color(0.05f, 0.12f, 0.21f);
        var seaMid = new Color(0.09f, 0.22f, 0.32f);
        var seaShallow = new Color(0.18f, 0.39f, 0.46f);
        var sand = new Color(0.62f, 0.57f, 0.45f);
        var britishEmerald = new Color(0.22f, 0.42f, 0.20f);
        var flandersOchre = new Color(0.41f, 0.46f, 0.25f);
        var forestDark = new Color(0.15f, 0.25f, 0.13f);
        var industrialValley = new Color(0.29f, 0.30f, 0.26f);
        var danubePlain = new Color(0.34f, 0.44f, 0.24f);
        var medWarm = new Color(0.42f, 0.43f, 0.28f);
        var highlandOlive = new Color(0.31f, 0.33f, 0.24f);
        var riverBank = new Color(0.25f, 0.30f, 0.22f);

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

                float sd = MapRelief.CoastAt(wx, wz);
                float bathy = EuropeMapData.SampleBathymetry(wx, wz);
                Color waterCol = bathy < 0.45f
                    ? seaDeep.Lerp(seaMid, bathy / 0.45f)
                    : seaMid.Lerp(seaShallow, (bathy - 0.45f) / 0.55f);

                // Subtle shelf contour line in water
                float shelfLine = 1f - SmoothStep(0f, 0.025f, MathF.Abs(bathy - 0.48f));
                waterCol = waterCol.Lerp(seaShallow * 1.15f, shelfLine * 0.22f);

                if (sd <= -0.35f)
                {
                    img.SetPixel(px, py, waterCol);
                    continue;
                }

                float h = MapRelief.HeightAt(wx, wz);

                // Regional layered natural biomes (using geographic lon/lat)
                float lon = wx / EuropeMapData.DegLonToX + EuropeMapData.CenterLon;
                float lat = EuropeMapData.CenterLat - wz / EuropeMapData.DegLatToZ;

                Color baseBiome = forestDark.Lerp(flandersOchre, 0.42f);
                float britW = SmoothStep(2.0f, -1.5f, lon) * SmoothStep(49.8f, 52.0f, lat);
                baseBiome = baseBiome.Lerp(britishEmerald, britW);
                float flandersW = SmoothStep(-2.5f, 1.5f, lon) * SmoothStep(7.0f, 3.5f, lon)
                    * SmoothStep(51.8f, 49.5f, lat) * SmoothStep(46.2f, 48.0f, lat);
                float patch = 0.5f + 0.5f * MathF.Sin(wx * 0.65f) * MathF.Cos(wz * 0.65f);
                baseBiome = baseBiome.Lerp(flandersOchre.Lerp(danubePlain, patch * 0.45f), flandersW);
                float danubeW = SmoothStep(15.0f, 19.0f, lon) * SmoothStep(49.5f, 47.0f, lat) * SmoothStep(44.2f, 46.0f, lat);
                baseBiome = baseBiome.Lerp(danubePlain, danubeW);
                float medW = SmoothStep(45.2f, 42.8f, lat);
                baseBiome = baseBiome.Lerp(medWarm, medW * 0.58f);

                // Industrial valley tones near Ruhr & Lille
                var (ruhrX, ruhrZ) = EuropeMapData.Geo(7.10f, 51.55f);
                var (lilleX, lilleZ) = EuropeMapData.Geo(3.06f, 50.63f);
                float ruhrDist = MathF.Sqrt((wx - ruhrX) * (wx - ruhrX) + (wz - ruhrZ) * (wz - ruhrZ));
                float lilleDist = MathF.Sqrt((wx - lilleX) * (wx - lilleX) + (wz - lilleZ) * (wz - lilleZ));
                if (ruhrDist < 2.8f) baseBiome = baseBiome.Lerp(industrialValley, (1f - ruhrDist / 2.8f) * 0.58f);
                if (lilleDist < 2.0f) baseBiome = baseBiome.Lerp(industrialValley, (1f - lilleDist / 2.0f) * 0.45f);

                // Hills fade to thin upland grass; the shader lays forest, rock and snow over it.
                Color c = baseBiome.Lerp(highlandOlive, SmoothStep(0.45f, 1.0f, h) * 0.75f);

                // Soft valley bank tinting (actual water surface rendered as conformed 3D ribbons)
                float rDist = EuropeMapData.SampleRiverDist(wx, wz);
                float hMask = SmoothStep(0.84f, 0.50f, h);
                float rBank = SmoothStep(0.56f, 0.24f, rDist) * hMask;
                if (rBank > 0.01f) c = c.Lerp(riverBank, rBank * 0.36f);

                // Soft sunlit coastal foreshore transition (no harsh dark ink edge)
                float shoreSand = (1f - SmoothStep(0.0f, 0.55f, sd)) * 0.36f;
                c = c.Lerp(sand, shoreSand);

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
            AlbedoColor = new Color(0.82f, 0.90f, 0.95f, 0.58f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            EmissionEnabled = true,
            Emission = new Color(0.55f, 0.80f, 0.95f),
            EmissionEnergyMultiplier = 0.28f,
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
            Mesh = new BoxMesh { Size = new Vector3(0.075f, 0.018f, 0.24f) },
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
