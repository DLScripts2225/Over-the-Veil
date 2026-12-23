using Godot;

namespace OverTheVeil.Battle;

/// <summary>One sandbag, wall panel, board or post. It gives way once its trench's integrity drops below <paramref name="Toughness"/>.</summary>
public readonly record struct TrenchPiece(string Model, Transform3D At, Color Tint, float Toughness);

/// <summary>
/// Draws trench pieces in batches and wrecks them one by one: shells throw the bags they hit, and a trench that the rules
/// wear down or blow in sags, splinters and fills with earth. A garrison's repairs put the
/// pieces back one by one. It only shows the simulation's state and never changes it.
/// </summary>
public partial class TrenchWreckage : Node3D
{
    private const int EarthPerTrench = 34;
    private const float RepairStep = 0.03f, ClearedAt = 0.7f;
    private const float CellSize = 20f; // batches are cut up by map cell, so far ones draw simpler and hidden ones not at all

    private enum Stage : byte { Whole, Worn, Wrecked }

    private sealed class Batch
    {
        public required string Model;
        public required MultiMesh Whole;
        public MultiMesh? Broken;
        public int BrokenUsed;
        public required TrenchPiece[] Pieces;
        public required int[] Trench; // index into _trenches, -1 where no garrison can stand
        public required Stage[] Stages;
        public required (MultiMesh Mesh, int Slot)[] Drawn;
    }

    private struct Fall
    {
        public MultiMesh Mesh;
        public int Slot;
        public Transform3D From, To;
        public float Age, Life, Arc;
    }

    private readonly List<Batch> _batches = new();
    private readonly List<Fall> _falls = new();
    private readonly Random _rng = new(1917);
    private TrenchSegment[] _trenches = Array.Empty<TrenchSegment>();
    private float[] _shown = Array.Empty<float>();
    private MultiMesh[] _earth = Array.Empty<MultiMesh>();
    private int[] _earthUsed = Array.Empty<int>();

    /// <summary>Called along a trench as it is blown in, to throw up dirt.</summary>
    public Action<Vector3>? Burst { get; set; }

    public void Build(IReadOnlyList<TrenchPiece> pieces, IEnumerable<TrenchSegment> trenches)
    {
        _trenches = trenches.ToArray();
        _shown = Enumerable.Repeat(1f, _trenches.Length).ToArray();
        foreach (var group in pieces.GroupBy(p => (p.Model, X: MathF.Floor(p.At.Origin.X / CellSize), Z: MathF.Floor(p.At.Origin.Z / CellSize))))
        {
            var some = group.ToArray();
            string name = group.Key.Model;
            var bounds = new Aabb(some[0].At.Origin, Vector3.Zero);
            foreach (var p in some) bounds = bounds.Expand(p.At.Origin);
            bounds = bounds.Grow(3.5f); // room for what gets thrown
            var whole = AddBatch(TrenchKit.Piece(name), some.Length, name, bounds);
            for (int i = 0; i < some.Length; i++)
            {
                whole.SetInstanceTransform(i, some[i].At);
                whole.SetInstanceColor(i, some[i].Tint);
            }
            var trench = some.Select(p => TrenchAt(p.At.Origin)).ToArray();
            int breakable = trench.Count(t => t >= 0);
            MultiMesh? broken = null;
            if (breakable > 0 && TrenchKit.BrokenModel(name) is { } model)
            {
                broken = AddBatch(TrenchKit.Piece(model), breakable, model, bounds);
                broken.VisibleInstanceCount = 0;
            }
            _batches.Add(new Batch
            {
                Model = name, Whole = whole, Broken = broken, Pieces = some, Trench = trench, Stages = new Stage[some.Length],
                Drawn = Enumerable.Range(0, some.Length).Select(i => (whole, i)).ToArray(),
            });
        }
        _earthUsed = new int[_trenches.Length];
        _earth = _trenches.Select(t =>
        {
            var middle = OnFloor(t, 0f, 0f);
            var heaps = AddBatch(TrenchKit.EarthHeap(), EarthPerTrench, "Earth", new Aabb(middle, Vector3.Zero).Grow(t.HalfWidth + 3f));
            heaps.VisibleInstanceCount = 0;
            return heaps;
        }).ToArray();
    }

    /// <summary>A shell burst here: bags fly, and walls close by lean.</summary>
    public void OnShell(Vector3 at, float radius)
    {
        foreach (var batch in _batches)
        {
            float reach = radius * (TrenchKit.IsBag(batch.Model) ? 1.0f : 0.7f);
            for (int i = 0; i < batch.Pieces.Length; i++)
            {
                if (batch.Stages[i] != Stage.Whole) continue;
                var away = batch.Pieces[i].At.Origin - at;
                away.Y = 0f;
                if (away.LengthSquared() < reach * reach) Break(batch, i, Stage.Worn, away.Normalized() * (0.5f + (float)_rng.NextDouble()));
            }
        }
    }

    public void Sync(float dt)
    {
        for (int t = 0; t < _trenches.Length; t++)
        {
            float integrity = _trenches[t].IsDestroyed ? 0f : _trenches[t].Integrity;
            if (integrity > _shown[t])
            {
                if (integrity - _shown[t] < RepairStep && integrity < 1f) continue;
                Mend(t, _shown[t], integrity);
                _shown[t] = integrity;
                continue;
            }
            if (integrity == _shown[t]) continue;
            Wear(t, _shown[t], integrity);
            _shown[t] = integrity;
        }
        if (dt > 0f && _falls.Count > 0) StepFalls(dt);
    }

    private void Wear(int trench, float before, float integrity)
    {
        bool blownIn = integrity <= 0f;
        foreach (var batch in _batches)
            for (int i = 0; i < batch.Pieces.Length; i++)
            {
                if (batch.Trench[i] != trench) continue;
                if (blownIn && batch.Stages[i] != Stage.Wrecked && _rng.NextDouble() < 0.88) Break(batch, i, Stage.Wrecked, Vector3.Zero);
                else if (batch.Stages[i] == Stage.Whole && integrity < batch.Pieces[i].Toughness) Break(batch, i, Stage.Worn, Vector3.Zero);
            }

        if (before > 0.5f && integrity <= 0.5f) HeapEarth(trench, 8);
        if (!blownIn) return;
        HeapEarth(trench, 26);
        for (float x = -_trenches[trench].HalfWidth; x <= _trenches[trench].HalfWidth; x += 1.6f)
            Burst?.Invoke(OnFloor(_trenches[trench], x, 0f));
    }

    /// <summary>Puts back a share of what lies about, so that a trench is whole again when its integrity is.</summary>
    private void Mend(int trench, float before, float integrity)
    {
        float share = integrity >= 1f ? 1f : (integrity - before) / (1f - before);
        foreach (var batch in _batches)
            for (int i = 0; i < batch.Pieces.Length; i++)
            {
                if (batch.Trench[i] != trench || batch.Stages[i] != Stage.Worn || integrity < batch.Pieces[i].Toughness || _rng.NextDouble() >= share) continue;
                batch.Stages[i] = Stage.Whole;
                var (mesh, slot) = batch.Drawn[i];
                Move(new Fall { Mesh = mesh, Slot = slot, From = mesh.GetInstanceTransform(slot), To = batch.Pieces[i].At, Life = 0.9f, Arc = 0.35f });
            }
        if (before >= ClearedAt || integrity < ClearedAt) return;
        for (int slot = 0; slot < _earthUsed[trench]; slot++) // the earth is thrown back over the parapet
        {
            var heap = _earth[trench].GetInstanceTransform(slot);
            Move(new Fall { Mesh = _earth[trench], Slot = slot, From = heap, To = new Transform3D(heap.Basis.Scaled(Vector3.One * 0.02f), heap.Origin + Vector3.Down * 0.1f), Life = 1.5f });
        }
        _earthUsed[trench] = 0;
    }

    /// <summary>Starts a piece moving, in place of any movement it was still making.</summary>
    private void Move(Fall fall)
    {
        _falls.RemoveAll(f => f.Mesh == fall.Mesh && f.Slot == fall.Slot);
        _falls.Add(fall);
    }

    private void Break(Batch batch, int i, Stage stage, Vector3 thrown)
    {
        batch.Stages[i] = stage;
        var piece = batch.Pieces[i];
        var (mesh, slot) = batch.Drawn[i];
        var from = mesh.GetInstanceTransform(slot);
        bool swap = stage == Stage.Wrecked && mesh == batch.Whole && batch.Broken is not null && batch.BrokenUsed < batch.Broken.InstanceCount
            && (!TrenchKit.IsBag(batch.Model) || _rng.NextDouble() < 0.15);
        if (swap)
        {
            mesh.SetInstanceTransform(slot, new Transform3D(Basis.FromScale(Vector3.One * 0.0001f), from.Origin));
            (mesh, slot) = batch.Drawn[i] = (batch.Broken!, batch.BrokenUsed++);
            mesh.VisibleInstanceCount = batch.BrokenUsed;
            mesh.SetInstanceColor(slot, piece.Tint);
            mesh.SetInstanceTransform(slot, from);
        }
        bool bag = TrenchKit.IsBag(batch.Model);
        float life = bag ? 0.55f + (float)_rng.NextDouble() * 0.35f : 0.35f + (float)_rng.NextDouble() * 0.5f;
        var to = bag ? WreckPose.Bag(_rng, piece.At, thrown, stage == Stage.Wrecked) : WreckPose.Timber(_rng, batch.Model, piece.At, stage == Stage.Wrecked);
        Move(new Fall { Mesh = mesh, Slot = slot, From = from, To = to, Life = life, Arc = !bag ? 0f : 0.25f + thrown.Length() * 0.7f });
    }

    private void HeapEarth(int index, int count)
    {
        var trench = _trenches[index];
        var earth = _earth[index];
        for (int i = 0; i < count && _earthUsed[index] < EarthPerTrench; i++)
        {
            float x = ((i + (float)_rng.NextDouble()) / count * 2f - 1f) * trench.HalfWidth;
            float side = i % 2 == 0 ? 1f : -1f;
            var at = OnFloor(trench, x, side * (0.35f + (float)_rng.NextDouble() * 0.45f)) + Vector3.Down * 0.10f;
            var size = new Vector3(0.7f + (float)_rng.NextDouble() * 0.6f, 0.28f + (float)_rng.NextDouble() * 0.34f, 0.5f + (float)_rng.NextDouble() * 0.4f);
            var turn = Basis.FromEuler(new Vector3(0f, (float)_rng.NextDouble() * MathF.Tau, 0f));
            int slot = _earthUsed[index]++;
            earth.VisibleInstanceCount = Math.Max(earth.VisibleInstanceCount, _earthUsed[index]);
            earth.SetInstanceColor(slot, Colors.White);
            var from = new Transform3D(turn * Basis.FromScale(size * 0.05f), at);
            earth.SetInstanceTransform(slot, from);
            Move(new Fall { Mesh = earth, Slot = slot, From = from, To = new Transform3D(turn * Basis.FromScale(size), at), Life = 0.5f + (float)_rng.NextDouble() * 0.6f });
        }
    }

    private void StepFalls(float dt)
    {
        for (int k = _falls.Count - 1; k >= 0; k--)
        {
            var fall = _falls[k];
            fall.Age += dt;
            float t = Math.Min(1f, fall.Age / fall.Life);
            var now = fall.From.InterpolateWith(fall.To, fall.Arc > 0f ? t : t * t);
            now.Origin += Vector3.Up * (4f * t * (1f - t) * fall.Arc);
            fall.Mesh.SetInstanceTransform(fall.Slot, t >= 1f ? fall.To : now);
            if (t < 1f)
            {
                _falls[k] = fall;
                continue;
            }
            _falls[k] = _falls[^1];
            _falls.RemoveAt(_falls.Count - 1);
        }
    }

    private int TrenchAt(Vector3 p)
    {
        int best = -1;
        float nearest = 3.5f;
        for (int t = 0; t < _trenches.Length; t++)
        {
            float dz = MathF.Abs(p.Z - _trenches[t].Center.Z);
            if (MathF.Abs(p.X - _trenches[t].Center.X) > _trenches[t].HalfWidth + 0.4f || dz >= nearest) continue;
            nearest = dz;
            best = t;
        }
        return best;
    }

    private static Vector3 OnFloor(TrenchSegment trench, float x, float z)
    {
        float wx = trench.Center.X + x;
        float wz = trench.Center.Z;
        foreach (var line in TrenchLines.All)
            if (!trench.IsHasty && line.IsOnFloor(trench.Center.X, trench.Center.Z, 1.5f)) wz = line.CenterZ(wx);
        return new Vector3(wx, TerrainField.SampleHeight(wx, wz + z), wz + z);
    }

    private MultiMesh AddBatch(Mesh mesh, int count, string name, Aabb bounds)
    {
        var batch = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = mesh, InstanceCount = count, CustomAabb = bounds };
        AddChild(new MultiMeshInstance3D
        {
            Multimesh = batch, Name = name,
            CastShadow = name.StartsWith("duckboard", StringComparison.Ordinal) ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On,
        });
        return batch;
    }
}
