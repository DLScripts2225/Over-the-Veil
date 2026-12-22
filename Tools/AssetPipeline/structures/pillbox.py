"""A concrete pillbox, 4.2 x 3 m, hollow, with a slit to the front and sides and a door at the back; then shelled in three stages."""
import math
import random
import bmesh
import bpy
from mathutils import Matrix, Vector, noise
from mathutils.bvhtree import BVHTree
from solid import Solid

W, D, H, ROOF = 4.2, 3.0, 1.85, 0.55
# Where shells struck: (x, y, z, radius) in each stage.
CHIPS = [(1.6, 2.3, 1.5, 0.30), (-2.1, 1.2, 0.7, 0.26), (0.3, 2.42, 0.2, 0.36), (-1.5, 0.7, 1.62, 0.25), (2.25, 1.9, -0.6, 0.32)]
BREACH = [(1.75, 2.0, 1.45, 0.95), (1.1, 2.5, 0.7, 0.62), (-2.1, 1.5, -0.5, 0.50), (-0.9, 2.55, 1.7, 0.42)]


def mesh_object(name, bm, slot):
    mesh = bpy.data.meshes.new(name)
    for surface in ("concrete", "core", "dark"):
        mesh.materials.append(bpy.data.materials.get(surface) or bpy.data.materials.new(surface))
    for f in bm.faces:
        f.material_index = slot
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def cuboid(name, size, at, bevel=0.0, slot=0, slope=0.0):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.transform(bm, matrix=Matrix.Translation(at) @ Matrix.Rotation(slope, 4, "X") @ Matrix.Diagonal((*size, 1)), verts=bm.verts)
    if bevel:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=2, affect="EDGES", profile=0.6)
    return mesh_object(name, bm, slot)


def crater(x, y, z, r, seed):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=3, radius=r)
    for v in bm.verts:
        n = v.co.normalized()
        v.co *= 1 + 0.42 * noise.noise(n * 1.7 + Vector((seed, 0, 0))) + 0.16 * noise.noise(n * 5 + Vector((0, seed, 0)))
        v.co += Vector((x, y, z))
    return mesh_object("crater", bm, 1)


def lid(level, seed):
    """Everything above a ragged level, to cut away."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.subdivide_edges(bm, edges=list(bm.edges), cuts=17, use_grid_fill=True)
    for v in bm.verts:
        low = v.co.y < -0.49
        v.co = Vector((v.co.x * 7, level + (v.co.y + 0.5) * 5, v.co.z * 6))
        if low:
            v.co.y += 0.75 * noise.noise(Vector((v.co.x * 0.7, v.co.z * 0.7, seed))) + 0.30 * noise.noise(Vector((v.co.x * 2.3, v.co.z * 2.3, seed)))
    return mesh_object("lid", bm, 1)


def boolean(target, tool, kind):
    m = target.modifiers.new("b", "BOOLEAN")
    m.operation, m.solver, m.object, m.material_mode = kind, "EXACT", tool, "TRANSFER"
    bpy.context.view_layer.objects.active = target
    bpy.ops.object.modifier_apply(modifier="b")
    bpy.data.objects.remove(tool)


def shell_body():
    """The whole pillbox as one solid."""
    body = cuboid("body", (W, H + 1.2, D), (0, (H - 1.2) / 2, 0), 0.10)
    boolean(body, cuboid("plinth", (W + 0.34, 1.45, D + 0.34), (0, -0.45, 0), 0.08), "UNION")
    boolean(body, cuboid("roof", (W + 0.55, ROOF, D + 0.62), (0, H + ROOF / 2 - 0.02, 0.05), 0.13, slope=0.05), "UNION")
    boolean(body, cuboid("brow", (3.4, 0.26, 0.5), (0, 1.66, D / 2 + 0.08), 0.05), "UNION")
    boolean(body, cuboid("room", (W - 0.9, H, D - 0.9), (0, H / 2 + 0.02, 0), 0.0, 2), "DIFFERENCE")
    for size, at in (((2.5, 0.30, 1.4), (0, 1.36, D / 2)), ((1.4, 0.28, 1.0), (W / 2, 1.34, 0.15)), ((1.4, 0.28, 1.0), (-W / 2, 1.34, 0.15)), ((0.86, 1.62, 1.4), (0, 0.80, -D / 2))):
        boolean(body, cuboid("cut", size, at, 0.0, 0), "DIFFERENCE")
    # The slit widens outwards in a step, so that no bullet is led inside.
    boolean(body, cuboid("splay", (2.75, 0.42, 0.34), (0, 1.34, D / 2 + 0.05), 0.0, 0), "DIFFERENCE")
    return body


def add_mesh(s, obj, turn=None, tint=1.0, hollow=True):
    mesh, names = obj.data, ("concrete", "core", "dark")
    for p in mesh.polygons:
        pts = [mesh.vertices[i].co.copy() for i in p.vertices]
        middle = sum(pts, Vector()) / len(pts)
        layer = names[min(p.material_index, 2)]
        inner = hollow and abs(middle.x) < W / 2 - 0.40 and abs(middle.z) < D / 2 - 0.40 and 0 < middle.y < H + 0.1
        k = tint * (0.30 if inner and layer != "core" else 1.0)
        if layer == "dark":
            layer = "concrete"
        tris = tessellate(pts, p.normal)
        for t in tris:
            if turn:
                t = [turn @ v for v in t]
            s.face(t, layer, None, k)
    bpy.data.objects.remove(obj)


def tessellate(points, normal):
    from mathutils.geometry import tessellate_polygon
    out = []
    for a, b, c in tessellate_polygon([points]):
        t = [points[a], points[b], points[c]]
        if (t[1] - t[0]).cross(t[2] - t[0]).dot(normal) < 0:
            t.reverse()
        out.append(t)
    return out


def rebar(s, holes, seed):
    """Bars of the reinforcement that the shells laid bare, bent outwards."""
    rng = random.Random(seed)
    for x, y, z, r in holes:
        for k in range(int(9 * r) + 2):
            axis = rng.choice(((1, 0, 0), (0, 1, 0), (0, 0, 1), (1, 0, 0)))
            side = Vector([0 if a else rng.uniform(-0.75, 0.75) * r for a in axis])
            start = Vector((x, y, z)) + side + Vector(axis) * r * rng.choice((-1.05, 1.05))
            start.x, start.z = max(-W / 2 + 0.1, min(W / 2 - 0.1, start.x)), max(-D / 2 + 0.1, min(D / 2 - 0.1, start.z))
            start.y = min(H + ROOF - 0.12, start.y)
            go = (Vector((x, y, z)) + side - start).normalized()
            bend = Vector((start.x * 0.12, rng.uniform(-0.3, 0.4), start.z * 0.18)) + Vector((rng.uniform(-0.3, 0.3), 0, rng.uniform(-0.3, 0.3)))
            at = start
            for _ in range(4):
                nxt = at + go * r * rng.uniform(0.16, 0.30)
                s.beam(at, nxt, 0.022, 0.022, "rust", 0.9)
                at, go = nxt, (go + bend * 0.45).normalized()


def cracks(s, seed, count):
    """Dark fissures running out from the hits, a hair above the surface."""
    rng = random.Random(seed)
    tree = BVHTree.FromPolygons([p for f in s.faces for p in f[0][:3]], [(i, i + 1, i + 2) for i in range(0, 3 * len(s.faces), 3)])
    for _ in range(count):
        side = rng.randrange(4)
        n = Vector(((1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, 1))[side])
        flat = Vector((n.z, 0, -n.x))
        at = n * 3 + flat * rng.uniform(-1.2, 1.2) + Vector((0, rng.uniform(1.2, 2.2), 0))
        go = (flat * rng.uniform(-1, 1) + Vector((0, rng.uniform(-1.3, -0.2), 0))).normalized()
        last, wide = None, rng.uniform(0.005, 0.011)
        for step in range(rng.randrange(12, 22)):
            hit = tree.ray_cast(at, -n, 4)
            here = hit[0] + n * 0.006 if hit[0] is not None and hit[1].dot(n) > 0.8 else None
            if here and last and (here - last).length < 0.4:
                across = n.cross((here - last).normalized()) * wide
                s.face([last - across, here - across * 0.8, here + across * 0.8, last + across], "dark", None, 0.4)
            last, wide = here, wide * 0.9
            go = (go + flat * rng.uniform(-1.1, 1.1) + Vector((0, rng.uniform(-0.5, 0.3), 0))).normalized()
            at = at + go * rng.uniform(0.05, 0.13)


def pillbox(stage):
    s = Solid(80 + stage)
    if stage < 3:
        body = shell_body()
        hits = CHIPS[:1] if stage == 0 else CHIPS if stage == 1 else CHIPS[1:4:2] + BREACH
        for k, (x, y, z, r) in enumerate(hits):
            boolean(body, crater(x, y, z, r * (0.6 if stage == 0 else 1.0), k * 3.3 + 1), "DIFFERENCE")
        add_mesh(s, body)
        if stage == 0:  # the steel door stands open
            s.box((0.55, 0.80, -D / 2 - 0.40), (0.05, 1.5, 0.80), "rust", (0, 0.35, 0), 0.5, along=(0, 0, 1))
        else:
            cracks(s, 3 + stage, 9 + 8 * stage)
            rebar(s, hits if stage == 2 else CHIPS[2:3], stage)
            fall = [(x * 1.25, z * 1.35) for x, _, z, r in hits]
            spots = lambda r: (lambda q: (q[0] + r.gauss(0, 0.45), r.uniform(0, 0.12 * stage), q[1] + r.gauss(0, 0.45)))(r.choice(fall))
            s.scatter(18 * stage * stage, spots, (0.10, 0.22 + 0.10 * stage), ("concrete", "core", "core"), 51 + stage)
        if stage == 2:
            s.heap((2.0, -0.05, 1.7), (1.3, 1.1), 0.42, "core", 3, rings=5, spokes=14)
    else:
        # Walls broken off low, and the roof lying across them in three pieces.
        body = shell_body()
        boolean(body, lid(0.85, 4.2), "DIFFERENCE")
        add_mesh(s, body)
        slabs = [((-1.15, 1.02, 0.25), (0.28, 0.15, 0.34), (-1.5, 0)), ((0.95, 0.72, 0.55), (0.42, -0.35, -0.30), (0.75, 1)), ((0.65, 0.95, -1.05), (-0.30, 0.6, 0.18), (2.1, 2))]
        for (x, y, z), turn, (cut, k) in slabs:
            piece = cuboid("slab", (1.95, ROOF, 2.2 if k < 2 else 1.4), (0, 0, 0), 0.08)
            for j in range(4):
                a = j * math.pi / 2 + 0.6 + k
                boolean(piece, crater(math.cos(a) * 1.35, 0, math.sin(a) * 1.35, 0.62, j * 5.1 + k * 1.3), "DIFFERENCE")
            from mathutils import Euler
            add_mesh(s, piece, Matrix.Translation((x, y, z)) @ Euler(turn).to_matrix().to_4x4(), hollow=False)
        rebar(s, [(-0.2, 1.1, 0.4, 0.7), (1.6, 0.9, -0.4, 0.6), (-1.8, 1.1, -0.5, 0.6), (0.8, 0.8, 1.5, 0.6)], 9)
        s.heap((0.1, -0.1, 0.1), (2.9, 2.3), 0.62, "core", 5)
        s.scatter(230, lambda r: (r.gauss(0, 1.5), r.uniform(0, 0.5), r.gauss(0.2, 1.2)), (0.14, 0.42), ("concrete", "core", "core"), 57)
    return s, lambda p: max(0.0, min(0.6, 0.16 * stage * (0.6 + noise.noise(p * 0.8) * 1.6)))
