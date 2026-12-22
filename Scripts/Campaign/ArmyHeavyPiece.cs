using Godot;
using OverTheVeil.Battle;
using OverTheVeil.Core;

namespace OverTheVeil.Campaign;

/// <summary>The heaviest machine an army owns, scaled down to stand among the men on its marker.</summary>
public static class ArmyHeavyPiece
{
    private static readonly string[] GolemLimbs = { "thigh_l", "thigh_r", "shin_l", "shin_r", "upperarm_l", "upperarm_r", "forearm_l", "forearm_r" };

    /// <summary>The machine standing on the ground with its longest side as given, or null if it has no sculpted model.</summary>
    public static Node3D? Create(UnitDefinition def, float longestSide)
    {
        var (machine, pieces) = def.VisualTag switch
        {
            "fr_fieldgun" => ("canon75", new[] { "body", "barrel" }),
            "de_mortar" => ("minenwerfer", new[] { "body", "barrel" }),
            "ah_siegemortar" => ("skoda", new[] { "body", "barrel" }),
            "gb_mg" => ("vickers", new[] { "body" }),
            "gb_tank" => ("markiv", new[] { "hull" }),
            "ah_golem" => ("golem", GolemLimbs.Prepend("body").ToArray()),
            _ => ("", Array.Empty<string>()),
        };
        var root = new Node3D { Name = "HeavyPiece" };
        Aabb? bounds = null;
        foreach (var piece in pieces)
        {
            if (MachineModels.Piece(machine, piece) is not { } mesh) continue;
            root.AddChild(new MeshInstance3D { Mesh = mesh });
            bounds = bounds?.Merge(mesh.GetAabb()) ?? mesh.GetAabb();
        }
        if (bounds is not { } box)
        {
            root.Free();
            return null;
        }
        if (machine == "markiv") root.AddChild(Tracks());
        float scale = longestSide / box.GetLongestAxisSize() * (machine == "golem" ? 1.4f : 1f);
        root.Scale = Vector3.One * scale;
        root.Position = -new Vector3(box.GetCenter().X, box.Position.Y, box.GetCenter().Z) * scale;
        var holder = new Node3D();
        holder.AddChild(root);
        return holder;
    }

    private static MultiMeshInstance3D Tracks()
    {
        var plates = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = MarkIvTrack.PlateMesh(),
            InstanceCount = MarkIvTrack.PlateCount * 2,
        };
        for (int side = 0; side < 2; side++)
            for (int i = 0; i < MarkIvTrack.PlateCount; i++)
                plates.SetInstanceTransform(side * MarkIvTrack.PlateCount + i, MarkIvTrack.Plate(i, side * 2f - 1f, 0f));
        return new MultiMeshInstance3D { Multimesh = plates };
    }
}
