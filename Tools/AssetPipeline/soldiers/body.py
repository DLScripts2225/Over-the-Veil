"""Builds the rigged human under the uniform with MPFB (MakeHuman). Blender space: faces -Y, Z up, metres."""
import os
import addon_utils
import bpy

RIG_PREFIX = "mixamorig:"


def load_mpfb():
    # Registers the add-on for this run only; the user's saved preferences are not touched.
    addon_utils.enable("bl_ext.blender_org.mpfb", default_set=True)


def build_human(face, macro):
    """Returns (basemesh, rig). `face` maps MPFB target names such as "nose/nose-hump-incr" to 0..1."""
    load_mpfb()
    from bl_ext.blender_org.mpfb.services.humanservice import HumanService
    from bl_ext.blender_org.mpfb.services.locationservice import LocationService
    from bl_ext.blender_org.mpfb.services.targetservice import TargetService

    info = TargetService.get_default_macro_info_dict()
    info.update({k: v for k, v in macro.items() if k != "race"})
    info["race"] = macro.get("race", {"caucasian": 1.0, "asian": 0.0, "african": 0.0})
    human = HumanService.create_human(
        mask_helpers=False, detailed_helpers=True, extra_vertex_groups=True, feet_on_ground=True, scale=0.1, macro_detail_dict=info)
    targets = LocationService.get_mpfb_data("targets")
    for name, weight in face.items():
        TargetService.load_target(human, os.path.join(targets, *name.split("/")) + ".target.gz", weight=weight)
    TargetService.bake_targets(human)
    rig = HumanService.add_builtin_rig(human, "mixamo", import_weights=True)
    return human, rig


def group_bounds(obj, name):
    index = obj.vertex_groups[name].index
    points = [v.co for v in obj.data.vertices if any(g.group == index for g in v.groups)]
    return [(round(min(p[a] for p in points), 3), round(max(p[a] for p in points), 3)) for a in range(3)]


def bone_heads(rig):
    return {b.name.replace(RIG_PREFIX, ""): b.head_local.copy() for b in rig.data.bones}
