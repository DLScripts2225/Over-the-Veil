"""Mesh helpers: cutting pieces out of the MPFB human, seating kit on the coat and binding it to bones."""
import math
import bmesh
import bpy
from mathutils import Matrix, Vector, noise
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

PREFIX = "mixamorig:"


def new_object(name, bm, material):
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    if material:
        mesh.materials.append(material)
    for p in mesh.polygons:
        p.use_smooth = True
    return obj


def cut(human, name, groups, keep, material):
    """Copies the faces whose corners all lie in one of `groups` and whose centre passes `keep`, with their weights."""
    obj = human.copy()
    obj.data = human.data.copy()
    obj.name = name
    obj.parent = None
    obj.modifiers.clear()
    bpy.context.collection.objects.link(obj)
    wanted = {obj.vertex_groups[g].index for g in groups}
    inside = [any(g.group in wanted for g in v.groups) for v in obj.data.vertices]
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    drop = [f for f in bm.faces if not (all(inside[v.index] for v in f.verts) and keep(f.calc_center_median()))]
    bmesh.ops.delete(bm, geom=drop, context="FACES")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.materials.clear()
    obj.data.materials.append(material)
    for p in obj.data.polygons:
        p.use_smooth, p.material_index = True, 0
    for g in list(obj.vertex_groups):
        if not g.name.startswith(PREFIX):
            obj.vertex_groups.remove(g)
    return obj


def apply_modifier(obj, kind, **settings):
    m = obj.modifiers.new(kind, kind)
    for k, v in settings.items():
        setattr(m, k, v)
    bpy.context.view_layer.objects.active = obj
    with bpy.context.temp_override(object=obj, active_object=obj):
        bpy.ops.object.modifier_apply(modifier=m.name)


def subdivide(obj, levels):
    apply_modifier(obj, "SUBSURF", levels=levels, render_levels=levels)


def displace(obj, amount):
    """Moves every vertex along its normal by amount(position, normal)."""
    normals = [v.normal.copy() for v in obj.data.vertices]
    for v, n in zip(obj.data.vertices, normals):
        v.co += n * amount(v.co, n)
    obj.data.update()


def fbm(p, scale, stretch=(1, 1, 1), octaves=3):
    return noise.fractal(Vector((p.x * stretch[0], p.y * stretch[1], p.z * stretch[2])) * scale, 1.0, 2.0, octaves)


def ridge(p, scale, stretch=(1, 1, 1)):
    """Sharp-crested folds, 0..1."""
    return 1.0 - min(1.0, abs(noise.noise(Vector((p.x * stretch[0], p.y * stretch[1], p.z * stretch[2])) * scale)) * 2.6)


def smooth(edge0, edge1, x):
    t = max(0.0, min(1.0, (x - edge0) / (edge1 - edge0)))
    return t * t * (3 - 2 * t)


class Surface:
    """Finds points on finished clothing so that straps and pouches sit on it."""

    def __init__(self, *objects, reach=9.0):
        """`reach` leaves out faces further than this from the middle, such as sleeves."""
        verts, faces, self.weights = [], [], []
        for obj in objects:
            base = len(verts)
            names = {g.index: g.name for g in obj.vertex_groups}
            verts += [v.co.copy() for v in obj.data.vertices]
            faces += [[base + i for i in p.vertices] for p in obj.data.polygons if abs(p.center.x) < reach]
            self.weights += [{names[g.group]: g.weight for g in v.groups if g.weight > 0.01} for v in obj.data.vertices]
        self.tree = BVHTree.FromPolygons(verts, faces)
        self.points = KDTree(len(verts))
        for i, v in enumerate(verts):
            self.points.insert(v, i)
        self.points.balance()

    def around(self, angle, z, lift=0.0, centre=(0.0, 0.0)):
        """Point on the surface at height z, seen from outside at `angle` (0 = front, 90 degrees = his left)."""
        d = Vector((math.sin(angle), -math.cos(angle), 0.0))
        origin = Vector((centre[0], centre[1], z)) + d * 0.6
        hit, normal, _, _ = self.tree.ray_cast(origin, -d, 0.7)
        if hit is None:
            hit, normal, _, _ = self.tree.find_nearest(Vector((centre[0], centre[1], z)) + d * 0.15)
        if normal.dot(d) < 0:
            normal = -normal
        return hit + normal * lift, normal

    def weights_at(self, point):
        return self.weights[self.points.find(point)[1]]


def bind_to(obj, weights):
    """Rigid: every vertex gets the same weights ({bone: weight}, short bone names allowed)."""
    everyone = range(len(obj.data.vertices))
    obj.vertex_groups.clear()
    for bone, w in weights.items():
        name = bone if bone.startswith(PREFIX) or bone == "Rifle" else PREFIX + bone
        obj.vertex_groups.new(name=name).add(list(everyone), w, "REPLACE")
    return obj


def bind_like(obj, surface):
    """Soft: every vertex follows the nearest clothing."""
    for v in obj.data.vertices:
        for bone, w in surface.weights_at(v.co).items():
            (obj.vertex_groups.get(bone) or obj.vertex_groups.new(name=bone)).add([v.index], w, "REPLACE")
    return obj


def box(name, size, matrix, material, bevel=0.008, segments=2):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
    if bevel > 0:
        bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bevel, segments=segments, affect="EDGES", profile=0.6)
    bm.transform(matrix)
    return new_object(name, bm, material)


def disc(name, radius, depth, matrix, material, sides=10, stretch=1.0):
    """A slightly domed round stud facing -Y."""
    rings = []
    for scale, y in ((1.0, 0.0), (1.0, -depth * 0.5), (0.6, -depth)):
        rings.append([matrix @ Vector((math.sin(k * math.tau / sides) * radius * scale, y, math.cos(k * math.tau / sides) * radius * scale * stretch)) for k in range(sides)])
    return loft(name, rings, material, cap=True)


def tube(name, path, radii, material, sides=10, closed=False, flat=1.0, up=None):
    """Sweeps an ellipse along `path`; `flat` squashes it along the `up` direction (a vector, or one per point)."""
    bm = bmesh.new()
    rings, n = [], len(path)
    for i, p in enumerate(path):
        a = path[(i - 1) % n] if closed or i > 0 else p
        b = path[(i + 1) % n] if closed or i < n - 1 else p
        t = (Vector(b) - Vector(a)).normalized()
        u = Vector(up[i] if isinstance(up, list) else up or (0, 0, 1))
        u = (u - t * u.dot(t)).normalized() if abs(u.normalized().dot(t)) < 0.99 else t.orthogonal().normalized()
        s = t.cross(u)
        r = radii[i] if isinstance(radii, (list, tuple)) else radii
        rings.append([bm.verts.new(Vector(p) + (s * math.cos(k * math.tau / sides) + u * flat * math.sin(k * math.tau / sides)) * r) for k in range(sides)])
    for i in range(n if closed else n - 1):
        a, b = rings[i], rings[(i + 1) % n]
        for k in range(sides):
            bm.faces.new((a[k], a[(k + 1) % sides], b[(k + 1) % sides], b[k]))
    if not closed:
        bm.faces.new(rings[0][::-1])
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return new_object(name, bm, material)


def loft(name, rings, material, cap=False, closed=True):
    """Skins a list of equally long rings of points, or of open rows if not `closed`."""
    bm = bmesh.new()
    rows = [[bm.verts.new(p) for p in ring] for ring in rings]
    for a, b in zip(rows, rows[1:]):
        for k in range(len(a) if closed else len(a) - 1):
            bm.faces.new((a[k], a[(k + 1) % len(a)], b[(k + 1) % len(b)], b[k]))
    if cap:
        bm.faces.new(rows[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return new_object(name, bm, material)
