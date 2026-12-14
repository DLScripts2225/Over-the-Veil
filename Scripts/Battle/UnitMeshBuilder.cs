using Godot;
using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>Builds cached procedural 3D silhouette meshes per VisualTag for MultiMeshInstance3D.</summary>
public static class UnitMeshBuilder
{
    private static readonly Dictionary<string, ArrayMesh> Cache = new();

    public static ArrayMesh GetMesh(UnitDefinition def)
    {
        if (Cache.TryGetValue(def.VisualTag, out var mesh)) return mesh;
        mesh = BuildForTag(def);
        Cache[def.VisualTag] = mesh;
        return mesh;
    }

    private static ArrayMesh BuildForTag(UnitDefinition def)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        if (def.VisualTag == "gb_tank")
        {
            AddBox(st, new(2.4f, 1.3f, 3.8f), new(0f, 0.75f, 0f));
            AddBox(st, new(3.1f, 0.7f, 1.2f), new(0f, 0.7f, 0.2f)); // sponsons
            AddBox(st, new(0.5f, 1.1f, 4.2f), new(-1.25f, 0.55f, 0f)); // left track
            AddBox(st, new(0.5f, 1.1f, 4.2f), new(1.25f, 0.55f, 0f));  // right track
        }
        else if (def.VisualTag == "ah_golem")
        {
            AddBox(st, new(0.65f, 1.3f, 0.65f), new(-0.5f, 0.65f, 0f));
            AddBox(st, new(0.65f, 1.3f, 0.65f), new(0.5f, 0.65f, 0f));
            AddBox(st, new(1.8f, 1.7f, 1.1f), new(0f, 2.0f, 0f)); // massive chest
            AddBox(st, new(0.55f, 1.5f, 0.55f), new(-1.25f, 1.8f, 0.2f));
            AddBox(st, new(0.55f, 1.5f, 0.55f), new(1.25f, 1.8f, 0.2f));
            AddBox(st, new(0.75f, 0.75f, 0.75f), new(0f, 3.15f, 0f)); // head
        }
        else if (def.Has(UnitTrait.Artillery))
        {
            AddCylinder(st, 0.55f, 0.16f, new(-0.65f, 0.55f, 0f), new(0f, 0f, Mathf.Pi / 2f));
            AddCylinder(st, 0.55f, 0.16f, new(0.65f, 0.55f, 0f), new(0f, 0f, Mathf.Pi / 2f));
            AddBox(st, new(1.1f, 0.85f, 0.12f), new(0f, 0.75f, 0.25f)); // gun shield
            AddCylinder(st, 0.12f, 1.7f, new(0f, 0.85f, 0.75f), new(Mathf.Pi / 2f - 0.18f, 0f, 0f)); // barrel
        }
        else if (def.Has(UnitTrait.Cavalry))
        {
            AddBox(st, new(0.55f, 0.6f, 1.5f), new(0f, 0.95f, 0f)); // horse body
            AddBox(st, new(0.28f, 0.7f, 0.35f), new(0f, 1.35f, 0.65f)); // horse neck/head
            AddBox(st, new(0.45f, 0.75f, 0.35f), new(0f, 1.55f, -0.05f)); // rider
            AddCylinder(st, 0.2f, 0.3f, new(0f, 2.08f, -0.05f), Vector3.Zero); // helmet
            AddBox(st, new(0.06f, 0.06f, 2.1f), new(0.32f, 1.55f, 0.6f)); // lance
        }
        else if (def.VisualTag is "gb_mistwalker" or "ah_muddead" or "ah_revenant")
        {
            AddCylinder(st, 0.32f, 1.25f, new(0f, 0.65f, 0f), Vector3.Zero, topRadius: 0.16f); // cloak
            AddSphere(st, 0.2f, new(0f, 1.45f, 0f)); // hooded head
            AddBox(st, new(0.08f, 0.08f, 0.95f), new(0.25f, 1.0f, 0.35f)); // weapon
        }
        else
        {
            // WWI Infantry / Shock / Templar / Iron Hex
            float scale = def.Has(UnitTrait.Armored) ? 1.22f : 1.0f;
            AddBox(st, new(0.46f * scale, 0.65f * scale, 0.28f * scale), new(0f, 0.88f * scale, 0f)); // torso
            AddBox(st, new(0.16f * scale, 0.55f * scale, 0.18f * scale), new(-0.12f * scale, 0.28f * scale, 0f));
            AddBox(st, new(0.16f * scale, 0.55f * scale, 0.18f * scale), new(0.12f * scale, 0.28f * scale, 0f));
            AddSphere(st, 0.18f * scale, new(0f, 1.38f * scale, 0f)); // head
            AddCylinder(st, 0.26f * scale, 0.12f * scale, new(0f, 1.50f * scale, 0f), Vector3.Zero); // helmet brim
            AddBox(st, new(0.06f, 0.07f, 0.95f), new(0.24f * scale, 0.95f * scale, 0.42f)); // rifle
        }

        st.GenerateNormals();
        return st.Commit();
    }

    private static void AddBox(SurfaceTool st, Vector3 size, Vector3 offset) =>
        st.AppendFrom(new BoxMesh { Size = size }, 0, new Transform3D(Basis.Identity, offset));

    private static void AddSphere(SurfaceTool st, float radius, Vector3 offset) =>
        st.AppendFrom(new SphereMesh { Radius = radius, Height = radius * 2f, RadialSegments = 8, Rings = 4 }, 0, new Transform3D(Basis.Identity, offset));

    private static void AddCylinder(SurfaceTool st, float radius, float height, Vector3 offset, Vector3 rotEuler, float? topRadius = null)
    {
        var cyl = new CylinderMesh { TopRadius = topRadius ?? radius, BottomRadius = radius, Height = height, RadialSegments = 8 };
        var basis = Basis.FromEuler(rotEuler);
        st.AppendFrom(cyl, 0, new Transform3D(basis, offset));
    }
}
