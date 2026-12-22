using Godot;

namespace OverTheVeil.Campaign;

/// <summary>Turns the drawn relief into a grid of mesh tiles, so only the part of Europe in view is rendered.</summary>
internal static class MapTerrainMesh
{
    private const int TilesX = 6, TilesZ = 4, Quads = 128; // 768 x 512 quads for the whole map

    public static void Build(Node3D parent, Material material)
    {
        var tiles = new Godot.Collections.Array[TilesX * TilesZ];
        var indices = Indices();
        Parallel.For(0, tiles.Length, t => tiles[t] = Tile(t % TilesX, t / TilesX, indices));
        for (int t = 0; t < tiles.Length; t++)
        {
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, tiles[t]);
            parent.AddChild(new MeshInstance3D { Name = $"Terrain{t}", Mesh = mesh, MaterialOverride = material });
        }
    }

    private static Godot.Collections.Array Tile(int tx, int tz, int[] indices)
    {
        const int side = Quads + 1;
        var points = new Vector3[side * side];
        var normals = new Vector3[side * side];
        var uvs = new Vector2[side * side];
        for (int j = 0; j < side; j++)
            for (int i = 0; i < side; i++)
            {
                float u = (tx * Quads + i) / (float)(TilesX * Quads), v = (tz * Quads + j) / (float)(TilesZ * Quads);
                float x = (u - 0.5f) * EuropeMapData.MapWidth, z = (v - 0.5f) * EuropeMapData.MapDepth;
                var slope = MapRelief.SlopeAt(x, z);
                int k = j * side + i;
                points[k] = new Vector3(x, MapRelief.HeightAt(x, z), z);
                normals[k] = new Vector3(-slope.X, 1f, -slope.Y).Normalized();
                uvs[k] = new Vector2(u, v);
            }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = points;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.TexUV] = uvs;
        arrays[(int)Mesh.ArrayType.Index] = indices;
        return arrays;
    }

    private static int[] Indices()
    {
        var list = new List<int>(Quads * Quads * 6);
        for (int j = 0; j < Quads; j++)
            for (int i = 0; i < Quads; i++)
            {
                int a = j * (Quads + 1) + i, b = a + 1, c = a + Quads + 1, d = c + 1;
                list.AddRange(new[] { a, b, c, b, d, c });
            }
        return list.ToArray();
    }
}
