"""Bakes machines and other things without a skeleton: blender -b --python props.py -- <name> <work folder>

Writes <work>/<name>_colour/_normal/_orm.png, <work>/<name>.prop for the game's importer, and a picture to <work>/preview.
"""
import json
import os
import struct
import sys
import bpy
import numpy as np

sys.path.insert(0, os.path.dirname(__file__))
import forge
import golem
import guns
import landship
import lowpoly
import make
import tree
import trench

# name: (function returning {piece: [parts]}, texture size, how far the bake looks, camera distance)
PROPS = {"canon75": (guns.canon75, 1024, 0.03, 6.5), "minenwerfer": (guns.minenwerfer, 1024, 0.03, 4.0), "skoda": (guns.skoda, 1024, 0.04, 8.0), "vickers": (guns.vickers, 1024, 0.02, 3.2),
         "markiv": (landship.markiv, 2048, 0.04, 11.0), "golem": (golem.golem, 2048, 0.08, 9.5),
         "tree": (tree.tree, 2048, 0.05, 17.0),
         "trench": (trench.trench, 2048, 0.03, 17.0)}


def write(name, work, meshes):
    pieces, blob = [], b""
    for piece, mesh in meshes.items():
        verts, triangles = make.corners_of(mesh, {"Hips": 0})
        verts = np.asarray(verts, "<f4")[:, :12]  # no bones
        pieces.append({"name": piece, "vertices": len(verts), "indices": len(triangles)})
        blob += verts.tobytes() + np.asarray(triangles, "<i4").tobytes()
    header = json.dumps({"pieces": pieces}).encode()
    with open(os.path.join(work, name + ".prop"), "wb") as f:
        f.write(struct.pack("<I", len(header)) + header + blob)
    print(f"INFO wrote {name}: " + ", ".join(f"{p['name']} {p['indices'] // 3}" for p in pieces))


def game_material(work, name):
    mat = bpy.data.materials.new("game")
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    load = lambda kind: bpy.data.images.load(os.path.join(work, f"{name}_{kind}.png"))
    colour, normal, orm, turn, split = (nodes.new(k) for k in ("ShaderNodeTexImage", "ShaderNodeTexImage", "ShaderNodeTexImage", "ShaderNodeNormalMap", "ShaderNodeSeparateColor"))
    colour.image, normal.image, orm.image = load("colour"), load("normal"), load("orm")
    normal.image.colorspace_settings.name = orm.image.colorspace_settings.name = "Non-Color"
    bsdf = nodes["Principled BSDF"]
    links.new(colour.outputs[0], bsdf.inputs["Base Color"])
    links.new(normal.outputs[0], turn.inputs["Color"])
    links.new(turn.outputs[0], bsdf.inputs["Normal"])
    links.new(orm.outputs[0], split.inputs[0])
    links.new(split.outputs[1], bsdf.inputs["Roughness"])
    links.new(split.outputs[2], bsdf.inputs["Metallic"])
    return mat


if __name__ == "__main__":
    name, work = sys.argv[sys.argv.index("--") + 1:][:2]
    build, size, reach, away = PROPS[name]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    made = build()
    highs, lows, owner = [], [], []
    for piece, parts in made.items():
        for part in parts:
            low = lowpoly.reduce_part(part)
            extras = forge.DETAILS.get(part.name, [])
            if extras:
                lowpoly.select_only(*extras, part)
                bpy.ops.object.join()
            highs.append(part)
            lows.append(low)
            owner.append(piece)
    lowpoly.unwrap(lows, {"skull": 1.6, "forearm": 1.2, "bag": 1.9, "soil": 1.3, "hole": 0.1})
    lowpoly.save_maps(lowpoly.bake(highs, lows, size, reach), work, name)
    for h in highs:
        bpy.data.objects.remove(h)
    meshes = {piece: lowpoly.join([l for l, o in zip(lows, owner) if o == piece]) for piece in made}
    write(name, work, meshes)
    sys.argv = ["preview", "--", name, work]
    import preview
    mat = game_material(work, name)
    for mesh in meshes.values():
        mesh.hide_render = False
        mesh.data.materials.clear()
        mesh.data.materials.append(mat)
    preview.studio((1100, 800), 32)
    os.makedirs(os.path.join(work, "preview"), exist_ok=True)
    middle = (0, 0, 1.7 if name == "golem" else 0.9 if away > 5 else 0.4)
    for view, direction in (("front", (0.62, -0.72, 0.30)), ("back", (-0.62, 0.72, 0.34))):
        preview.shoot(os.path.join(work, "preview", f"{name}_{view}.png"), tuple(m + d * away for m, d in zip(middle, direction)), middle, 50)
