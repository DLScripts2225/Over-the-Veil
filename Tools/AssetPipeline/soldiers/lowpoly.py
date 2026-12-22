"""Turns the detailed parts into one light, textured mesh: decimate, unwrap, then bake colour, normals and surface maps."""
import os
import bpy
import numpy as np


def select_only(*objects):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[-1]


def reduce_part(high):
    low = high.copy()
    low.data = high.data.copy()
    low.name = high.name + "_low"
    bpy.context.collection.objects.link(low)
    low.data.calc_loop_triangles()
    ratio = high["triangles"] / max(1, len(low.data.loop_triangles))
    if ratio < 0.98:
        m = low.modifiers.new("decimate", "DECIMATE")
        m.ratio, m.use_collapse_triangulate = ratio, True
        if high.name in ("coat", "skirt", "boots", "puttees", "trousers", "helmet"):
            m.use_symmetry, m.symmetry_axis = high.name != "skirt", "X"
        select_only(low)
        bpy.ops.object.modifier_apply(modifier=m.name)
    m = low.modifiers.new("triangles", "TRIANGULATE")
    select_only(low)
    bpy.ops.object.modifier_apply(modifier=m.name)
    return low


def unwrap(lows, face_share):
    """One shared atlas; the face gets extra room."""
    select_only(*lows)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=0.0, scale_to_bounds=False)
    bpy.ops.uv.average_islands_scale()
    bpy.ops.object.mode_set(mode="OBJECT")
    for low in lows:
        scale = face_share.get(low.name.replace("_low", "").split(".")[0], 1.0)
        for loop in low.data.uv_layers.active.data:
            loop.uv *= scale
    select_only(*lows)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(margin=0.003, rotate=True)
    bpy.ops.object.mode_set(mode="OBJECT")


def emit(material, source):
    """Points the material's emission at its colour, metalness or glow, so that it can be baked."""
    tree = material.node_tree
    bsdf = tree.nodes["Principled BSDF"]
    strength = bsdf.inputs["Emission Strength"]
    for link in list(bsdf.inputs["Emission Color"].links):
        tree.links.remove(link)
    strength.default_value = 1.0
    if source in ("metal", "glow"):
        bsdf.inputs["Emission Color"].default_value = (material.get(source, 0.0),) * 3 + (1.0,)
        return
    links = bsdf.inputs["Base Color"].links
    if links:
        tree.links.new(links[0].from_socket, bsdf.inputs["Emission Color"])
    else:
        bsdf.inputs["Emission Color"].default_value = bsdf.inputs["Base Color"].default_value


def bake(highs, lows, size, reach):
    scene = bpy.context.scene
    scene.render.engine, scene.cycles.samples, scene.cycles.use_denoising = "CYCLES", 4, False
    settings = scene.render.bake
    settings.margin, settings.use_clear = 6, False
    images = {}
    shines = any(m.get("glow", 0) for h in highs for m in h.data.materials)
    target = bpy.data.materials.new("target")
    target.use_nodes = True
    node = target.node_tree.nodes.new("ShaderNodeTexImage")
    target.node_tree.nodes.active = node
    for low in lows:
        low.data.materials.clear()
        low.data.materials.append(target)
    for o in highs + lows:
        o.hide_render = True
    for name, kind in (("colour", "EMIT"), ("normal", "NORMAL"), ("rough", "ROUGHNESS"), ("metal", "EMIT"), *((("glow", "EMIT"),) if shines else ())):
        image = bpy.data.images.new(name, size, size, float_buffer=False, is_data=name != "colour")
        image.generated_color = (0.5, 0.5, 1.0, 1.0) if name == "normal" else (0.0, 0.0, 0.0, 1.0) if name == "glow" else (0.1, 0.1, 0.1, 1.0)
        node.image, images[name] = image, image
        if kind == "EMIT":
            for m in {m for h in highs for m in h.data.materials}:
                emit(m, name)
        for high, low in zip(highs, lows):  # one part at a time, so a strap never prints onto the coat under it
            high.hide_render = low.hide_render = False
            select_only(high, low)
            bpy.ops.object.bake(type=kind, use_selected_to_active=True, cage_extrusion=reach, max_ray_distance=reach * 2.5, margin=6, use_clear=False)
            high.hide_render = low.hide_render = True
    # Occlusion uses the finished light model as a whole: dark under the pack, helmet brim and coat hem.
    for low in lows:
        low.hide_render = False
    image = bpy.data.images.new("occlusion", size, size, is_data=True)
    image.generated_color = (1, 1, 1, 1)
    node.image, images["occlusion"] = image, image
    scene.cycles.samples = 48
    scene.world = scene.world or bpy.data.worlds.new("world")
    scene.world.light_settings.distance = 0.35
    select_only(*lows)
    bpy.ops.object.bake(type="AO", use_selected_to_active=False, margin=6, use_clear=False)
    return images


def pixels(image):
    data = np.empty(image.size[0] * image.size[1] * 4, dtype=np.float32)
    image.pixels.foreach_get(data)
    return data.reshape(-1, 4)


def save_maps(images, folder, unit):
    """Writes <unit>_colour.png, <unit>_normal.png and <unit>_orm.png (occlusion, roughness, metal; alpha falls to 0.2 where it glows)."""
    size = images["colour"].size[0]
    orm = np.ones((size * size, 4), dtype=np.float32)
    for channel, name in enumerate(("occlusion", "rough", "metal")):
        orm[:, channel] = pixels(images[name])[:, 0]
    if "glow" in images:
        orm[:, 3] = 1.0 - 0.8 * pixels(images["glow"])[:, 0]
    packed = bpy.data.images.new("orm", size, size, is_data=True, alpha="glow" in images)
    packed.pixels.foreach_set(orm.ravel())
    for name, image in (("colour", images["colour"]), ("normal", images["normal"]), ("orm", packed)):
        image.filepath_raw = os.path.join(folder, f"{unit}_{name}.png")
        image.file_format = "PNG"
        if name == "orm":
            image.scale(size // 2, size // 2)  # soft detail; saves a quarter of the space
        image.save()


def join(lows):
    select_only(*lows)
    bpy.ops.object.join()
    mesh = bpy.context.view_layer.objects.active
    mesh.data.calc_loop_triangles()
    return mesh
