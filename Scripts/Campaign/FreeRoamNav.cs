namespace OverTheVeil.Campaign;

/// <summary>
/// Pure-C# grid A* navigation over 1914 Europe with terrain movement weights
/// (plains, roads/rail, hills/forest, rivers/bridges, and English Channel sea crossings).
/// </summary>
public sealed class FreeRoamNav
{
    public const int GridW = 192;
    public const int GridH = 128;
    public const float CellW = EuropeMapData.MapWidth / GridW;   // 0.5
    public const float CellH = EuropeMapData.MapDepth / GridH;   // 0.5
    public const float Impassable = 9999f;

    private readonly float[] _cost = new float[GridW * GridH];
    private readonly List<(int CellA, int CellB, float Cost)>[] _seaLinks = new List<(int, int, float)>[GridW * GridH];

    public FreeRoamNav()
    {
        for (int i = 0; i < _seaLinks.Length; i++)
            _seaLinks[i] = new List<(int, int, float)>();

        for (int gz = 0; gz < GridH; gz++)
        {
            float wz = ((gz + 0.5f) / GridH - 0.5f) * EuropeMapData.MapDepth;
            for (int gx = 0; gx < GridW; gx++)
            {
                float wx = ((gx + 0.5f) / GridW - 0.5f) * EuropeMapData.MapWidth;
                _cost[gz * GridW + gx] = ComputeCellCost(wx, wz);
            }
        }

        // Sea-crossing corridors (London <-> Ypres/Antwerp/Lille, Manchester <-> Dublin)
        foreach (var lane in EuropeMapData.SeaLanes)
        {
            var a = EuropeMapData.GetCity(lane.CityA);
            var b = EuropeMapData.GetCity(lane.CityB);
            int ca = SnapToPassable(WorldToCell(a.X, a.Z));
            int cb = SnapToPassable(WorldToCell(b.X, b.Z));
            float dist = MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));
            float seaCost = dist * 0.85f;
            _seaLinks[ca].Add((ca, cb, seaCost));
            _seaLinks[cb].Add((cb, ca, seaCost));
        }
    }

    private static float ComputeCellCost(float wx, float wz)
    {
        var kind = EuropeMapData.SampleTerrainKind(wx, wz);
        if (kind == EuropeTerrainKind.Sea) return Impassable;

        float roadDist = EuropeMapData.SampleRoadDist(wx, wz);
        bool onRoad = roadDist < 0.42f;
        if (onRoad) return 0.65f; // road/rail (including river bridges)

        return kind switch
        {
            EuropeTerrainKind.Plains => 1.0f,
            EuropeTerrainKind.Forest => 1.55f,
            EuropeTerrainKind.Hills => 1.75f,
            EuropeTerrainKind.River => 2.25f,
            EuropeTerrainKind.Mountain => 3.20f,
            _ => 1.0f,
        };
    }

    public int WorldToCell(float wx, float wz)
    {
        int gx = Math.Clamp((int)((wx / EuropeMapData.MapWidth + 0.5f) * GridW), 0, GridW - 1);
        int gz = Math.Clamp((int)((wz / EuropeMapData.MapDepth + 0.5f) * GridH), 0, GridH - 1);
        return gz * GridW + gx;
    }

    public SectorPoint CellToWorld(int cell)
    {
        int gx = cell % GridW;
        int gz = cell / GridW;
        return new SectorPoint(
            ((gx + 0.5f) / GridW - 0.5f) * EuropeMapData.MapWidth,
            ((gz + 0.5f) / GridH - 0.5f) * EuropeMapData.MapDepth);
    }

    public float CostAt(float wx, float wz) => _cost[WorldToCell(wx, wz)];

    public bool TryGetSeaLaneCost(SectorPoint a, SectorPoint b, out float cost)
    {
        int ca = SnapToPassable(WorldToCell(a.X, a.Z));
        int cb = SnapToPassable(WorldToCell(b.X, b.Z));
        foreach (var (_, dst, seaCost) in _seaLinks[ca])
        {
            if (dst == cb)
            {
                cost = seaCost;
                return true;
            }
        }
        cost = 0f;
        return false;
    }

    private int SnapToPassable(int cell)
    {
        if (_cost[cell] < Impassable) return cell;
        int cx = cell % GridW, cz = cell / GridW;
        for (int r = 1; r <= 8; r++)
        {
            for (int dz = -r; dz <= r; dz++)
            for (int dx = -r; dx <= r; dx++)
            {
                int nx = cx + dx, nz = cz + dz;
                if (nx < 0 || nx >= GridW || nz < 0 || nz >= GridH) continue;
                int nc = nz * GridW + nx;
                if (_cost[nc] < Impassable) return nc;
            }
        }
        return cell;
    }

    public (List<SectorPoint> Path, float TotalCost) FindPath(SectorPoint start, SectorPoint goal)
    {
        int sCell = SnapToPassable(WorldToCell(start.X, start.Z));
        int gCell = SnapToPassable(WorldToCell(goal.X, goal.Z));
        if (sCell == gCell)
            return (new List<SectorPoint> { start, goal }, 0f);

        var open = new PriorityQueue<int, float>();
        var gScore = new Dictionary<int, float> { [sCell] = 0f };
        var cameFrom = new Dictionary<int, int>();

        var gWorld = CellToWorld(gCell);
        open.Enqueue(sCell, Heuristic(CellToWorld(sCell), gWorld));

        int expansions = 0;
        const int maxExpansions = 14000;

        while (open.Count > 0 && expansions++ < maxExpansions)
        {
            int cur = open.Dequeue();
            if (cur == gCell)
                return Reconstruct(cameFrom, cur, start, goal, gScore[cur]);

            float curG = gScore[cur];
            int cx = cur % GridW, cz = cur / GridW;

            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dz == 0) continue;
                int nx = cx + dx, nz = cz + dz;
                if (nx < 0 || nx >= GridW || nz < 0 || nz >= GridH) continue;
                int next = nz * GridW + nx;
                float cellCost = _cost[next];
                if (cellCost >= Impassable) continue;

                float stepLen = (dx != 0 && dz != 0) ? 1.414f * CellW : CellW;
                float nextG = curG + stepLen * cellCost;
                if (!gScore.TryGetValue(next, out float oldG) || nextG < oldG)
                {
                    gScore[next] = nextG;
                    cameFrom[next] = cur;
                    open.Enqueue(next, nextG + Heuristic(CellToWorld(next), gWorld));
                }
            }

            foreach (var (_, dst, seaCost) in _seaLinks[cur])
            {
                float nextG = curG + seaCost;
                if (!gScore.TryGetValue(dst, out float oldG) || nextG < oldG)
                {
                    gScore[dst] = nextG;
                    cameFrom[dst] = cur;
                    open.Enqueue(dst, nextG + Heuristic(CellToWorld(dst), gWorld));
                }
            }
        }

        return (new List<SectorPoint>(), float.PositiveInfinity);
    }

    /// <summary>
    /// Movement needed to reach every cell from here, the same as <see cref="FindPath"/> would find. Infinite where it is more than the limit.
    /// </summary>
    public float[] CostField(SectorPoint origin, float limit)
    {
        var cost = new float[GridW * GridH];
        Array.Fill(cost, float.PositiveInfinity);
        int start = SnapToPassable(WorldToCell(origin.X, origin.Z));
        cost[start] = 0f;
        var open = new PriorityQueue<int, float>();
        open.Enqueue(start, 0f);

        void Reach(int cell, float total)
        {
            if (total > limit || total >= cost[cell]) return;
            cost[cell] = total;
            open.Enqueue(cell, total);
        }

        while (open.TryDequeue(out int cur, out float sofar))
        {
            if (sofar > cost[cur]) continue; // a shorter way was found since
            int cx = cur % GridW, cz = cur / GridW;
            for (int nz = Math.Max(0, cz - 1); nz <= Math.Min(GridH - 1, cz + 1); nz++)
                for (int nx = Math.Max(0, cx - 1); nx <= Math.Min(GridW - 1, cx + 1); nx++)
                {
                    int next = nz * GridW + nx;
                    if (next == cur || _cost[next] >= Impassable) continue;
                    Reach(next, sofar + (nx != cx && nz != cz ? 1.414f * CellW : CellW) * _cost[next]);
                }
            foreach (var (_, dst, seaCost) in _seaLinks[cur]) Reach(dst, sofar + seaCost);
        }
        return cost;
    }

    private (List<SectorPoint> Path, float TotalCost) Reconstruct(
        Dictionary<int, int> cameFrom, int cur, SectorPoint start, SectorPoint goal, float totalCost)
    {
        var cells = new List<SectorPoint> { goal };
        while (cameFrom.TryGetValue(cur, out int prev))
        {
            cells.Add(CellToWorld(prev));
            cur = prev;
        }
        cells.Reverse();
        if (cells.Count > 0) cells[0] = start;
        return (cells, totalCost);
    }

    private static float Heuristic(SectorPoint a, SectorPoint b) => a.DistanceTo(b) * 0.65f;
}
