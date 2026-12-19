using Godot;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Campaign;

/// <summary>
/// Manages free-roam campaign army movement: pooled MP boundary ring, cached dashed path preview
/// with hostile/attrition tinting, smooth movement along FreeRoamNav paths via FreeRoamStepper,
/// en-route ZoC interception, and clean army visual updates on CampaignView.
/// </summary>
public partial class CampaignArmyController : Node3D
{
    public const float ZoneOfControlRadius = CampaignSim.ZoneOfControlRadius;
    public const float CitySnapRadius = CampaignSim.CitySnapRadius;

    private CampaignView _view = null!;
    private FreeRoamNav _nav = null!;
    private CampaignSim? _sim;

    private MultiMeshInstance3D _ringMulti = null!;
    private MultiMeshInstance3D _previewGreen = null!;
    private MultiMeshInstance3D _previewAmber = null!;
    private MultiMeshInstance3D _previewRed = null!;
    private MeshInstance3D _boundaryTorus = null!;
    private Label3D _costLabel = null!;

    private int _lastHoverCell = -1;
    private string? _lastHoverArmyId;

    private Army? _movingArmy;
    private List<SectorPoint> _activePath = new();
    private List<SectorPoint> _enemyPositions = new();
    private int _pathIdx;
    private float _remainingBudget;
    private float _stepProgress;
    private SectorPoint _stepStart;
    private bool _hitTurnLimit;
    private bool _interceptedByZoC;
    private float _ringRefreshTimer;
    private Action<Army, SectorPoint, string?>? _onMoveFinished;

    public bool IsAnimating => _movingArmy is not null;
    public Army? MovingArmy => _movingArmy;

    public void SetSim(CampaignSim sim) => _sim = sim;

    public bool CancelCurrentMove()
    {
        if (_movingArmy is null) return false;
        var army = _movingArmy;
        _movingArmy = null;
        _onMoveFinished = null;
        _activePath.Clear();
        _view.SetArmyMarching(army.Id, false);
        army.GarrisonedCityId = null;
        army.SectorId = EuropeMapData.NearestCity(army.WorldPos.X, army.WorldPos.Z).Id;
        ShowMovementRing(army);
        return true;
    }

    public void Initialize(CampaignView view, FreeRoamNav nav)
    {
        _view = view;
        _nav = nav;

        var ringMat = MakeGlowMat(new Color(0.95f, 0.80f, 0.35f, 0.85f), new Color(1.0f, 0.78f, 0.28f), 0.8f);
        var greenMat = MakeGlowMat(new Color(0.45f, 0.92f, 0.55f), new Color(0.35f, 0.85f, 0.45f), 0.85f);
        var amberMat = MakeGlowMat(new Color(0.95f, 0.58f, 0.24f), new Color(0.95f, 0.48f, 0.18f), 0.85f);
        var redMat = MakeGlowMat(new Color(0.95f, 0.28f, 0.24f), new Color(0.95f, 0.22f, 0.18f), 0.9f);

        _ringMulti = CreateSegPool("MpBoundaryRing", 64, new Vector3(0.11f, 0.04f, 1.0f), ringMat);
        _previewGreen = CreateSegPool("PathGreen", 96, new Vector3(0.15f, 0.05f, 1.0f), greenMat);
        _previewAmber = CreateSegPool("PathAmber", 96, new Vector3(0.15f, 0.05f, 1.0f), amberMat);
        _previewRed = CreateSegPool("PathRed", 96, new Vector3(0.15f, 0.05f, 1.0f), redMat);

        _boundaryTorus = new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 0.26f, OuterRadius = 0.38f, Rings = 20 },
            MaterialOverride = amberMat,
            Visible = false,
        };
        AddChild(_boundaryTorus);

        _costLabel = new Label3D
        {
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            Font = WarRoomTheme.Serif(bold: true),
            FontSize = 24,
            PixelSize = 0.012f,
            Modulate = new Color(1.0f, 0.90f, 0.52f),
            OutlineModulate = new Color(0.06f, 0.05f, 0.04f, 0.95f),
            OutlineSize = 8,
            Visible = false,
        };
        AddChild(_costLabel);
    }

    private MultiMeshInstance3D CreateSegPool(string name, int maxCount, Vector3 boxSize, StandardMaterial3D mat)
    {
        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            InstanceCount = maxCount,
            VisibleInstanceCount = 0,
            Mesh = new BoxMesh { Size = boxSize },
        };
        var mmi = new MultiMeshInstance3D { Name = name, Multimesh = mm, MaterialOverride = mat };
        AddChild(mmi);
        return mmi;
    }

    private static StandardMaterial3D MakeGlowMat(Color albedo, Color emission, float energy) => new()
    {
        AlbedoColor = albedo,
        EmissionEnabled = true,
        Emission = emission,
        EmissionEnergyMultiplier = energy,
        Transparency = albedo.A < 0.99f ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.Disabled,
    };

    public void ShowMovementRing(Army? army)
    {
        ClearPreview();
        var mm = _ringMulti.Multimesh;
        mm.VisibleInstanceCount = 0;
        if (army is null || !army.CanMove) return;

        var ring = _nav.ComputeReachableRing(army.WorldPos, army.FreeMp, 44);
        if (ring.Count < 3) return;

        int n = 0;
        for (int i = 0; i < ring.Count && n < mm.InstanceCount; i++)
        {
            var a = ring[i];
            var b = ring[(i + 1) % ring.Count];
            float len = a.DistanceTo(b);
            if (len < 0.05f) continue;

            float mx = (a.X + b.X) * 0.5f;
            float mz = (a.Z + b.Z) * 0.5f;
            float yaw = MathF.Atan2(b.X - a.X, b.Z - a.Z);
            var basis = new Basis(Vector3.Up, yaw).Scaled(new Vector3(1f, 1f, len * 0.95f));
            var pos = new Vector3(mx, EuropeMapData.SampleHeight(mx, mz) + 0.12f, mz);
            mm.SetInstanceTransform(n++, new Transform3D(basis, pos));
        }
        mm.VisibleInstanceCount = n;
    }

    public void UpdateHoverPreview(Army? selectedArmy, Vector3 worldPos)
    {
        if (IsAnimating || selectedArmy is null)
        {
            ClearPreview();
            return;
        }

        int cell = _nav.WorldToCell(worldPos.X, worldPos.Z);
        if (cell == _lastHoverCell && selectedArmy.Id == _lastHoverArmyId)
            return;
        _lastHoverCell = cell;
        _lastHoverArmyId = selectedArmy.Id;

        float gy = EuropeMapData.SampleHeight(worldPos.X, worldPos.Z);
        if (!selectedArmy.CanMove)
        {
            ResetPreviewPools();
            _costLabel.Position = new Vector3(worldPos.X, gy + 1.1f, worldPos.Z);
            _costLabel.Modulate = new Color(1.0f, 0.38f, 0.28f);
            _costLabel.Text = selectedArmy.IsEntrenched
                ? "Entrenched (+1 Fort) — End Turn to Move"
                : "Out of Movement — End Turn to Rest";
            _costLabel.Visible = true;
            return;
        }

        var goal = new SectorPoint(worldPos.X, worldPos.Z);
        if (goal.DistanceTo(selectedArmy.WorldPos) < 0.8f)
        {
            ClearPreview();
            return;
        }

        var (path, cost) = _nav.FindPath(selectedArmy.WorldPos, goal);
        if (path.Count < 2 || float.IsInfinity(cost))
        {
            ClearPreview();
            return;
        }

        ResetPreviewPools();

        int turns = Math.Max(1, (int)MathF.Ceiling(cost / Math.Max(1f, selectedArmy.MaxFreeMp)));
        bool withinTurn = cost <= selectedArmy.FreeMp;
        float accum = 0f;
        bool placedBoundary = false;
        bool entersHostile = false;

        int gIdx = 0, aIdx = 0, rIdx = 0;
        for (int i = 0; i < path.Count - 1; i++)
        {
            var a = path[i];
            var b = path[i + 1];
            float d = a.DistanceTo(b);
            float segCost = FreeRoamStepper.SegmentCost(_nav, a, b);
            bool reachableNow = accum + segCost <= selectedArmy.FreeMp;
            accum += segCost;

            if (!reachableNow && !placedBoundary)
            {
                placedBoundary = true;
                _boundaryTorus.Position = new Vector3(a.X, EuropeMapData.SampleHeight(a.X, a.Z) + 0.18f, a.Z);
                _boundaryTorus.Visible = true;
            }

            if (i % 2 != 0) continue;
            float mx = (a.X + b.X) * 0.5f;
            float mz = (a.Z + b.Z) * 0.5f;
            bool hostileSeg = false;
            if (_sim is not null)
            {
                var nearest = EuropeMapData.NearestCity(mx, mz);
                hostileSeg = _sim.Provinces.GetCity(nearest.Id).OwnerAlliance != selectedArmy.Owner;
                if (hostileSeg) entersHostile = true;
            }

            float len = Math.Max(0.18f, d * 0.85f);
            float yaw = MathF.Atan2(b.X - a.X, b.Z - a.Z);
            var xf = new Transform3D(
                new Basis(Vector3.Up, yaw).Scaled(new Vector3(1f, 1f, len)),
                new Vector3(mx, EuropeMapData.SampleHeight(mx, mz) + 0.16f, mz));

            if (hostileSeg && reachableNow && rIdx < _previewRed.Multimesh.InstanceCount)
                _previewRed.Multimesh.SetInstanceTransform(rIdx++, xf);
            else if (reachableNow && gIdx < _previewGreen.Multimesh.InstanceCount)
                _previewGreen.Multimesh.SetInstanceTransform(gIdx++, xf);
            else if (!reachableNow && aIdx < _previewAmber.Multimesh.InstanceCount)
                _previewAmber.Multimesh.SetInstanceTransform(aIdx++, xf);
        }

        _previewGreen.Multimesh.VisibleInstanceCount = gIdx;
        _previewAmber.Multimesh.VisibleInstanceCount = aIdx;
        _previewRed.Multimesh.VisibleInstanceCount = rIdx;

        _costLabel.Position = new Vector3(goal.X, gy + 1.1f, goal.Z);
        _costLabel.Modulate = entersHostile
            ? new Color(1.0f, 0.48f, 0.42f)
            : (withinTurn ? new Color(0.55f, 0.96f, 0.62f) : new Color(1.0f, 0.78f, 0.38f));
        string attrTag = entersHostile ? " • Hostile Attrition" : "";
        _costLabel.Text = withinTurn
            ? $"1 Turn ({cost:0.0} / {selectedArmy.FreeMp:0.0} MP){attrTag}"
            : $"Stops at limit • {turns} Turns ({cost:0.0} MP){attrTag}";
        _costLabel.Visible = true;
    }

    private void ResetPreviewPools()
    {
        _previewGreen.Multimesh.VisibleInstanceCount = 0;
        _previewAmber.Multimesh.VisibleInstanceCount = 0;
        _previewRed.Multimesh.VisibleInstanceCount = 0;
        _boundaryTorus.Visible = false;
    }

    public void ClearPreview()
    {
        _lastHoverCell = -1;
        _lastHoverArmyId = null;
        ResetPreviewPools();
        _costLabel.Visible = false;
    }

    public bool TryBeginMove(Army army, Vector3 targetWorldPos, Action<Army, SectorPoint, string?> onComplete)
    {
        if (IsAnimating || !army.CanMove) return false;
        var goal = new SectorPoint(targetWorldPos.X, targetWorldPos.Z);
        var (path, _) = _nav.FindPath(army.WorldPos, goal);
        if (path.Count < 2) return false;

        _movingArmy = army;
        _activePath = path;
        _enemyPositions = _sim is not null
            ? _sim.Armies.Where(e => e.Owner != army.Owner).Select(e => e.WorldPos).ToList()
            : new List<SectorPoint>();
        _pathIdx = 1;
        _remainingBudget = army.FreeMp;
        _stepProgress = 0f;
        _stepStart = army.WorldPos;
        _hitTurnLimit = false;
        _interceptedByZoC = false;
        _ringRefreshTimer = 0f;
        _onMoveFinished = onComplete;
        _view.SetArmyMarching(army.Id, true);
        ClearPreview();
        return true;
    }

    public override void _Process(double delta)
    {
        if (_movingArmy is null) return;
        float dt = (float)delta;
        const float visualSpeed = 14f;

        if (_pathIdx >= _activePath.Count)
        {
            FinishMove();
            return;
        }

        var nextPt = _activePath[_pathIdx];
        float segDist = _stepStart.DistanceTo(nextPt);
        if (segDist < 0.01f)
        {
            _pathIdx++;
            _stepStart = nextPt;
            return;
        }

        float segMpCost = FreeRoamStepper.SegmentCost(_nav, _stepStart, nextPt);
        if (segMpCost > _remainingBudget)
        {
            _hitTurnLimit = true;
            FinishMove();
            return;
        }

        _stepProgress += (visualSpeed * dt) / segDist;
        if (_stepProgress >= 1f)
        {
            _movingArmy.WorldPos = nextPt;
            _remainingBudget = Math.Max(0f, _remainingBudget - segMpCost);
            _movingArmy.SpendMovement(segMpCost);
            _stepStart = nextPt;
            _stepProgress = 0f;
            _pathIdx++;

            if (FreeRoamStepper.IsInEnemyZoC(_movingArmy.WorldPos, _enemyPositions, ZoneOfControlRadius))
            {
                _interceptedByZoC = true;
                FinishMove();
                return;
            }

            _ringRefreshTimer += dt;
            if (_ringRefreshTimer >= 0.16f)
            {
                _ringRefreshTimer = 0f;
                ShowMovementRing(_movingArmy);
            }
        }
        else
        {
            _movingArmy.WorldPos = new SectorPoint(
                Mathf.Lerp(_stepStart.X, nextPt.X, _stepProgress),
                Mathf.Lerp(_stepStart.Z, nextPt.Z, _stepProgress));
        }

        float y = EuropeMapData.SampleHeight(_movingArmy.WorldPos.X, _movingArmy.WorldPos.Z);
        _view.UpdateArmyVisualPos(_movingArmy.Id, new Vector3(_movingArmy.WorldPos.X, y + 0.1f, _movingArmy.WorldPos.Z));
    }

    private void FinishMove()
    {
        var army = _movingArmy!;
        var cb = _onMoveFinished;
        bool exhaustedAtLimit = _hitTurnLimit;
        bool intercepted = _interceptedByZoC;
        _movingArmy = null;
        _onMoveFinished = null;
        _activePath.Clear();
        _view.SetArmyMarching(army.Id, false);

        if (exhaustedAtLimit)
            army.SpendMovement(0f, hitTurnLimit: true);

        string? snappedCity = null;
        var nearest = EuropeMapData.NearestCity(army.WorldPos.X, army.WorldPos.Z);
        if (!intercepted && army.WorldPos.DistanceTo(new SectorPoint(nearest.X, nearest.Z)) <= CitySnapRadius)
        {
            snappedCity = nearest.Id;
            army.WorldPos = new SectorPoint(nearest.X, nearest.Z);
            army.GarrisonedCityId = snappedCity;
            army.SectorId = snappedCity;
        }
        else
        {
            army.GarrisonedCityId = null;
            army.SectorId = nearest.Id;
        }

        cb?.Invoke(army, army.WorldPos, snappedCity);
    }
}
