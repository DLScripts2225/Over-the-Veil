"""Helpers for machines. Positions are given as the game sees them: x right, y up, z forward."""
import math
import bmesh
import bpy
from mathutils import Matrix, Vector
import parts as P
from common import share


def G(x, y, z):
    return Vector((x, -z, y))


def cyl(name, a, b, radii, material, triangles, sides=16, up=None):
    """Turned shape from a to b; `radii` is one number, or [(position 0..1, radius), ...]."""
    a, b = G(*a), G(*b)
    if not isinstance(radii, (list, tuple)):
        radii = [(0, radii), (1, radii)]
    axis = (b - a).normalized()
    return share(P.tube(name, [a.lerp(b, t) for t, _ in radii], [r for _, r in radii], material, sides, up=up or axis.orthogonal()), triangles)


def block(name, size, at, material, triangles=40, pitch=0.0, yaw=0.0, roll=0.0, bevel=0.012):
    """A box of (width, height, length). `pitch` lifts its front end."""
    turn = Matrix.Rotation(-yaw, 4, "Z") @ Matrix.Rotation(-pitch, 4, "X") @ Matrix.Rotation(roll, 4, "Y")
    return share(P.box(name, (size[0], size[2], size[1]), Matrix.Translation(G(*at)) @ turn, material, bevel, 2), triangles)


def slab(name, outline, x0, x1, material, triangles, bevel=0.012):
    """A plate cut to a side-view `outline` of (z, y) points, from x0 to x1."""
    bm = bmesh.new()
    rows = [[bm.verts.new(G(x, y, z)) for z, y in outline] for x in (x0, x1)]
    bm.faces.new(rows[0])
    bm.faces.new(rows[1][::-1])
    n = len(outline)
    for k in range(n):
        bm.faces.new((rows[0][k], rows[1][k], rows[1][(k + 1) % n], rows[0][(k + 1) % n]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    if bevel:
        bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bevel, segments=2, affect="EDGES", profile=0.6)
    return share(P.new_object(name, bm, material), triangles)


def add_detail(obj, *extras):
    """Things that are only baked into the texture of `obj`: rivets, seams, bolts."""
    kept = DETAILS.setdefault(obj.name, [])
    kept += extras
    return obj


DETAILS = {}


def rivets(line, spacing, radius, material, outward):
    """Domed rivets along a polyline of game positions."""
    bm = bmesh.new()
    out = G(*outward).normalized()
    pts = [G(*p) for p in line]
    for a, b in zip(pts, pts[1:]):
        count = max(1, int((b - a).length / spacing))
        for k in range(count):
            m = Matrix.Translation(a.lerp(b, (k + 0.5) / count)) @ out.to_track_quat("Z", "Y").to_matrix().to_4x4() @ Matrix.Diagonal((1, 1, 0.6, 1))
            bmesh.ops.create_uvsphere(bm, u_segments=8, v_segments=5, radius=radius, matrix=m)
    return P.new_object("rivets", bm, material)


def blob(name, balls, material, triangles, voxel=0.03, smooth=8):
    """Melts ellipsoids ((x, y, z), (rx, ry, rz)) and capsules ((from), (to), r0, r1) into one body, like modelling clay."""
    bm = bmesh.new()
    for ball in balls:
        if len(ball) == 2:
            (x, y, z), (rx, ry, rz) = ball
            bmesh.ops.create_icosphere(bm, subdivisions=3, radius=1.0, matrix=Matrix.Translation(G(x, y, z)) @ Matrix.Diagonal((rx, rz, ry, 1)))
        else:
            a, b, r0, r1 = G(*ball[0]), G(*ball[1]), ball[2], ball[3]
            for k in range(9):
                t = k / 8
                bmesh.ops.create_icosphere(bm, subdivisions=3, radius=r0 + (r1 - r0) * t, matrix=Matrix.Translation(a.lerp(b, t)))
    obj = P.new_object(name, bm, material)
    P.apply_modifier(obj, "REMESH", mode="VOXEL", voxel_size=voxel, use_smooth_shade=True)
    P.apply_modifier(obj, "SMOOTH", factor=0.6, iterations=smooth)
    return share(obj, triangles)
