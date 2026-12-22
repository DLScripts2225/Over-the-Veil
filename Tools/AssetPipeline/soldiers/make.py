"""Makes one soldier for the game.

blender -b --python make.py -- <unit> <mocap folder> <work folder> [model|clips|preview ...]

model    builds, bakes and saves <work>/<unit>.blend with its textures (slow)
clips    fits the animations and writes <work>/<unit>.soldier for the game's importer
preview  renders a few poses to <work>/preview

<unit> is a module such as poilu; poilu_b and poilu_c are the same man with other faces.
"""
import importlib
import json
import math
import os
import pickle
import struct
import sys
import bpy
import numpy as np
from mathutils import Quaternion, Vector

sys.path.insert(0, os.path.dirname(__file__))
import animate
import lowpoly
from common import RIFLE_REST, SHIELD_REST

FACE_ROOM = {"head": 2.2, "eyes": 2.2, "moustache": 1.8, "beard": 1.8, "helmet": 1.2, "hands": 1.2}
TEXTURE = 1024
MAX_WEIGHTS = 4


def module_of(unit):
    """("poilu_b") -> (module poilu, face 1)"""
    name, _, letter = unit.partition("_")
    return importlib.import_module(name), "abc".index(letter or "a")


def make_model(unit, work):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    module, face = module_of(unit)
    rig, parts = module.build(face)
    lows = [lowpoly.reduce_part(p) for p in parts]
    lowpoly.unwrap(lows, FACE_ROOM)
    images = lowpoly.bake(parts, lows, TEXTURE, 0.02)
    lowpoly.save_maps(images, work, unit)
    mesh = lowpoly.join(lows)
    mesh.name, rig.name = "soldier", "skeleton"
    mesh.hide_render = False
    for p in parts:
        bpy.data.objects.remove(p)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(work, unit + ".blend"))


def bone_weights(mesh):
    names = {g.index: animate.short(g.name) for g in mesh.vertex_groups}
    out = []
    for v in mesh.data.vertices:
        best = sorted(((g.weight, names[g.group]) for g in v.groups if g.weight > 0.01), reverse=True)[:MAX_WEIGHTS]
        out.append({n: w for w, n in best} or {"Hips": 1.0})
    return out


def to_game(v):
    return (v[0], v[2], -v[1])  # Blender faces -Y with Z up; the game faces +Z with Y up


def movements(moves, rig, mocap, work):
    if moves == "mounted":
        import mounted
        return mounted.build(rig, work)
    """Every man has the same skeleton, so units share their movements. Fitted once and kept in <work>/moves_<name>.pickle."""
    path = os.path.join(work, f"moves_{moves}.pickle")
    if not os.path.exists(path):
        skel, clips, stride = animate.build(rig, mocap, moves)
        plain = {n: [({b: tuple(q) for b, q in t.items()}, {b: tuple(p) for b, p in pl.items()}) for t, pl in c] for n, c in clips.items()}
        with open(path, "wb") as f:
            pickle.dump((plain, stride), f)
    with open(path, "rb") as f:
        plain, stride = pickle.load(f)
    clips = {n: [({b: Quaternion(q) for b, q in t.items()}, {b: Vector(p) for b, p in pl.items()}) for t, pl in c] for n, c in plain.items()}
    return animate.Skeleton(rig), clips, stride


def props_of(moves):
    return {"Rifle": RIFLE_REST, **({"Shield": SHIELD_REST} if moves == "shield" else {})}


def corners_of(mesh, index):
    """The mesh as the game wants it: (20 numbers per vertex, triangle indices)."""
    weights = bone_weights(mesh)
    data = mesh.data
    data.calc_loop_triangles()
    data.calc_tangents()
    uv = data.uv_layers.active.data
    corners, order, triangles = {}, [], []
    for t in data.loop_triangles:
        for l in (t.loops[0], t.loops[2], t.loops[1]):  # the game's front faces wind the other way
            loop = data.loops[l]
            key = (loop.vertex_index, tuple(round(c, 5) for c in uv[l].uv), tuple(round(c, 3) for c in loop.normal), loop.bitangent_sign)
            if key not in corners:
                corners[key] = len(order)
                order.append(l)
            triangles.append(corners[key])
    verts = []
    for l in order:
        loop = data.loops[l]
        i = loop.vertex_index
        w = sorted(weights[i].items(), key=lambda kv: -kv[1])
        total = sum(k for _, k in w)
        w += [(next(iter(index)), 0.0)] * (MAX_WEIGHTS - len(w))
        verts.append([*to_game(data.vertices[i].co), *to_game(loop.normal), *to_game(loop.tangent), loop.bitangent_sign,
                      uv[l].uv[0], 1 - uv[l].uv[1], *(float(index[n]) for n, _ in w), *(k / total for _, k in w)])
    return verts, triangles


def write(unit, work, mesh, skel, clips, stride, moves):
    """`moves` names the movement set; the game's importer saves it once, under that name."""
    heads = {**skel.head, **props_of(moves)}
    bones = skel.names + list(props_of(moves))
    verts, triangles = corners_of(mesh, {n: i for i, n in enumerate(bones)})
    rows, layout = [], {}
    for name, clip in clips.items():
        looping = animate.CLIPS.get(name, ("", "once"))[1] in ("loop", "gait")
        layout[name] = {"start": len(rows), "frames": len(clip), "loop": looping, "stride": stride.get(name, 0.0)}
        last = {}
        for turn, place in clip + ([clip[0]] if looping else [clip[-1]]):  # one spare row to blend into
            row = []
            for b in bones:
                q = turn[b].copy()
                if b in last and q.dot(last[b]) < 0:
                    q.negate()
                last[b] = q
                row += [*to_game((q.x, q.y, q.z)), q.w, *to_game(place[b]), 0.0]
            rows.append(row)
    header = json.dumps({"vertices": len(verts), "indices": len(triangles), "bones": bones, "rows": len(rows), "clips": layout, "moves": moves,
                         "rest": [to_game(heads[b]) for b in bones]}).encode()
    path = os.path.join(work, unit + ".soldier")
    with open(path, "wb") as f:
        f.write(struct.pack("<I", len(header)) + header)
        f.write(np.asarray(verts, "<f4").tobytes())
        f.write(np.asarray(triangles, "<i4").tobytes())
        f.write(np.asarray(rows, "<f4").tobytes())
    print(f"INFO wrote {path}: {len(verts)} vertices, {len(triangles) // 3} triangles, {len(rows)} frames, {len(bones)} bones")


def preview(unit, work, mesh, skel, clips, props):
    sys.argv = ["preview", "--", unit, work]
    import preview as studio
    out = os.path.join(work, "preview")
    os.makedirs(out, exist_ok=True)
    mat = bpy.data.materials.new("game")
    mat.use_nodes = True
    tree = mat.node_tree
    image = tree.nodes.new("ShaderNodeTexImage")
    image.image = bpy.data.images.load(os.path.join(work, unit + "_colour.png"))
    tree.links.new(image.outputs[0], tree.nodes["Principled BSDF"].inputs["Base Color"])
    tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.8
    mesh.data.materials.clear()
    mesh.data.materials.append(mat)
    studio.studio((1500, 1000), 24)
    rest = np.array([v.co for v in mesh.data.vertices])
    weights = bone_weights(mesh)
    stand = [("idle", 0), ("walk", 0), ("walk", 8), ("run", 0), ("run", 8), ("aim", 0), ("crouch", 0), ("stab", 40)]
    fall = [(n, f) for n in clips if n.startswith("death") for f in (len(clips[n]) // 3, len(clips[n]) - 1)]
    for sheet, poses in (("stand", stand), ("fall", fall), ("down", [("down", f) for f in (0, 12, 24, 30, 36, 42, 48)] + [("death_prone", 23)])):
        made = []
        for k, (name, frame) in enumerate(poses):
            copy = mesh.copy()
            copy.data = mesh.data.copy()
            posed = animate.skin(rest, weights, skel, props, clips[name][min(frame, len(clips[name]) - 1)])
            apart = 1.0 if len(skel.names) < 60 else 1.6
            posed[:, 0] += (k % 4 - 1.5) * 1.9 * apart
            posed[:, 1] += (k // 4) * 2.6 * apart
            copy.data.vertices.foreach_set("co", posed.astype(np.float32).ravel())
            copy.data.update()
            copy.hide_render = False
            bpy.context.collection.objects.link(copy)
            made.append(copy)
        mesh.hide_render = True
        studio.shoot(os.path.join(out, f"{unit}_{sheet}.png"), (-3.4, -9.0, 4.4), (0, 1.0, 0.7), 42 if len(skel.names) < 60 else 28)
        for m in made:
            bpy.data.objects.remove(m)


if __name__ == "__main__":
    unit, mocap, work, *steps = sys.argv[sys.argv.index("--") + 1:]
    os.makedirs(work, exist_ok=True)
    if "model" in steps:
        make_model(unit, work)
    if "clips" in steps or "preview" in steps:
        bpy.ops.wm.open_mainfile(filepath=os.path.join(work, unit + ".blend"))
        soldier = bpy.data.objects["soldier"]
        moves = getattr(module_of(unit)[0], "MOVES", "rifle")
        skeleton, clips, stride = movements(moves, bpy.data.objects["skeleton"], mocap, work)
        if "clips" in steps:
            write(unit, work, soldier, skeleton, clips, stride, moves)
        if "preview" in steps:
            preview(unit, work, soldier, skeleton, clips, props_of(moves))
