"""Building pieces: textured faces with baked shade, for the battlefield's pillboxes and ruins.

Godot axes: x right, y up, z to the front, metres. Every face has a surface from make_masonry.py and texture coordinates in metres / 2.
"""
import math
import random
import struct
import numpy as np
from mathutils import Euler, Vector, noise
from mathutils.bvhtree import BVHTree

LAYERS = ("brick", "stone", "tiles", "concrete", "timber", "core", "rust", "dark", "debris")  # debris: broken core stained by brick
TILE = 2.0


class Solid:
    def __init__(self, seed=1):
        self.faces, self.rng = [], random.Random(seed)  # (points, layer, uvs, tint)

    # -- faces

    def face(self, points, layer, along=None, tint=1.0, origin=(0, 0, 0)):
        """A flat face, corners anticlockwise from outside; `along` is the direction the texture's u runs in."""
        points = [Vector(p) for p in points]
        normal = (points[1] - points[0]).cross(points[2] - points[0])
        if normal.length < 1e-9:
            return
        normal.normalize()
        if along is None:
            along = Vector((0, 1, 0)).cross(normal)
            along = along if along.length > 0.05 else Vector((1, 0, 0))
        u = Vector(along) - normal * normal.dot(Vector(along))
        u.normalize()
        v = normal.cross(u)
        o = Vector(origin)
        self.faces.append((points, LAYERS.index(layer), [((p - o).dot(u) / TILE, -(p - o).dot(v) / TILE) for p in points], tint))

    def box(self, at, size, layer, turn=(0, 0, 0), tint=None, ends=None, along=None):
        """A box around `at`, turned by pitch, yaw and roll. Its texture runs along x unless told otherwise."""
        tint = self.rng.uniform(0.8, 1.15) if tint is None else tint
        r = Euler(turn, "ZXY").to_matrix()
        x, y, z = (r @ (Vector(a) * s / 2) for a, s in zip(((1, 0, 0), (0, 1, 0), (0, 0, 1)), size))
        c, run = Vector(at), r @ Vector(along or (1, 0, 0))
        shift = Vector((self.rng.uniform(0, 2), self.rng.uniform(0, 2), self.rng.uniform(0, 2)))
        for n, a, b in ((x, y, z), (-x, z, y), (y, z, x), (-y, x, z), (z, x, y), (-z, y, x)):
            is_end = abs(n.normalized().dot(run)) > 0.9
            self.face([c + n - a - b, c + n + a - b, c + n + a + b, c + n - a + b], ends if is_end and ends else layer,
                      None if is_end else run, tint, c + shift)

    def beam(self, a, b, wide, high, layer="timber", tint=None):
        a, b = Vector(a), Vector(b)
        d = b - a
        yaw, pitch = math.atan2(-d.z, d.x), math.asin(max(-1, min(1, d.y / d.length)))
        self.box((a + b) / 2, (d.length, high, wide), layer, (0, yaw, pitch), tint)

    def lump(self, at, size, layer, seed, faces=10, turn=None, tint=None):
        """An angular broken piece: the hull of a few random points."""
        import bmesh
        rng = random.Random(seed)
        bm = bmesh.new()
        r = Euler(turn or (rng.uniform(0, 6), rng.uniform(0, 6), rng.uniform(0, 6))).to_matrix()
        for _ in range(faces):
            p = Vector((rng.gauss(0, 1), rng.gauss(0, 1), rng.gauss(0, 1))).normalized()
            k = max(abs(c) for c in p) ** -0.7
            bm.verts.new(r @ Vector([c * k * s / 2 for c, s in zip(p, size)]) + Vector(at))
        bmesh.ops.convex_hull(bm, input=bm.verts)
        tint = rng.uniform(0.75, 1.15) if tint is None else tint
        for f in bm.faces:
            pts = [v.co.copy() for v in f.verts]
            if (pts[1] - pts[0]).cross(pts[2] - pts[0]).dot(sum(pts, Vector()) / len(pts) - Vector(at)) < 0:
                pts.reverse()
            self.face(pts, layer, None, tint)
        bm.free()

    # -- walls

    def wall(self, a, b, height, thick, layer, stands, cell=(0.25, 0.2), foot=-1.2, tint=1.0, jag=0.07):
        """A wall from a to b (x, z), standing where stands(u, y) says so: u metres along it, y up. Broken edges are ragged."""
        a, b = Vector((a[0], 0, a[1])), Vector((b[0], 0, b[1]))
        length = (b - a).length
        run = (b - a) / length
        out = run.cross(Vector((0, 1, 0)))  # to the right-hand side of a wall that runs along +x: +z
        n, m = max(1, round(length / cell[0])), max(1, round(height / cell[1]))
        cu, cy = length / n, height / m
        solid = np.zeros((n + 2, m + 2), bool)
        for i in range(n):
            for j in range(m):
                solid[i + 1, j + 1] = stands((i + 0.5) * cu, (j + 0.5) * cy)
        for j in range(1, m + 1):  # nothing hangs in the air: every stone needs one below it or beside it that is held up
            held = solid[:, j - 1] if j > 1 else np.ones(n + 2, bool)
            row = solid[:, j].copy()
            keep = row & held
            for _ in range(5):  # lintels bridge up to five cells
                keep = row & (keep | np.roll(keep, 1) | np.roll(keep, -1))
            solid[:, j] = keep
        shift = self.rng.uniform(0, 50)

        def corner(i, j, side):
            """A grid corner on one face of the wall; loosened where the wall is broken around it."""
            around = solid[i:i + 2, j:j + 2]
            du = dy = dw = 0.0
            if j > 0 and not around.all() and 0 < i < n:
                q = Vector((i * 3.1 + shift, j * 3.7, side * 1.9))
                du, dy, dw = noise.noise(q) * jag * 1.6, noise.noise(q + Vector((9, 0, 0))) * jag * 1.4, noise.noise(q + Vector((0, 9, 0))) * jag
            y = foot if j == 0 else j * cy + dy
            return a + run * (i * cu + du) + out * side * (thick / 2 - max(0.0, dw)) + Vector((0, y, 0))

        for i in range(n):
            for j in range(m):
                if not solid[i + 1, j + 1]:
                    continue
                at = lambda di, dj, s: corner(i + di, j + dj, s)
                k = tint * (1 + 0.06 * noise.noise(Vector((i * 0.4 + shift, j * 0.5, 3))))
                self.face([at(0, 0, 1), at(1, 0, 1), at(1, 1, 1), at(0, 1, 1)], layer, run, k)
                self.face([at(1, 0, -1), at(0, 0, -1), at(0, 1, -1), at(1, 1, -1)], layer, -run, k)
                if not solid[i + 1, j + 2]:
                    self.face([at(0, 1, 1), at(1, 1, 1), at(1, 1, -1), at(0, 1, -1)], layer, run, k * 1.05)
                if j and not solid[i + 1, j]:
                    self.face([at(0, 0, -1), at(1, 0, -1), at(1, 0, 1), at(0, 0, 1)], layer, run, k * 0.8)
                if not solid[i, j + 1]:
                    self.face([at(0, 0, -1), at(0, 0, 1), at(0, 1, 1), at(0, 1, -1)], layer, out, k)
                if not solid[i + 2, j + 1]:
                    self.face([at(1, 0, 1), at(1, 0, -1), at(1, 1, -1), at(1, 1, 1)], layer, out, k)

    # -- debris

    def heap(self, at, radii, height, layer="core", seed=0, rings=11, spokes=34, tint=0.95, dip=0.5):
        """A mound that runs out into the ground."""
        grid = []
        for r in range(rings + 1):
            line = []
            for s in range(spokes):
                t, a = r / rings, math.tau * s / spokes
                k = 1 + 0.25 * noise.noise(Vector((math.cos(a) * 1.5, math.sin(a) * 1.5, seed + 0.5)))
                x, z = math.cos(a) * t * radii[0] * k, math.sin(a) * t * radii[1] * k
                y = height * (1 - t * t) ** 1.3 * (1 + 0.5 * noise.noise(Vector((x * 0.9, z * 0.9, seed)))) + (0.16 * noise.noise(Vector((x * 2.3, z * 2.3, seed + 7))) + 0.10 * noise.noise(Vector((x * 6, z * 6, seed)))) * (1 - t ** 4) - dip * t ** 6
                line.append(Vector((at[0] + x, at[1] + y, at[2] + z)))
            grid.append(line)
        for r in range(rings):
            for s in range(spokes):
                e = (s + 1) % spokes
                q = [grid[r][s], grid[r][e], grid[r + 1][e], grid[r + 1][s]]
                for tri in ((q[0], q[1], q[2]), (q[0], q[2], q[3])):
                    self.face(tri, layer, (1, 0, 0), tint)

    def scatter(self, count, spot, size, layers, seed):
        """Fallen masonry: `spot(rng)` gives x, y, z."""
        rng = random.Random(seed)
        for k in range(count):
            s = rng.uniform(*size) * (1 if rng.random() < 0.8 else 1.7)
            layer = rng.choice(layers)
            if layer == "brick" and rng.random() < 0.5:
                self.box(spot(rng), (0.25, 0.075, 0.12), "brick", (rng.uniform(-0.6, 0.6), rng.uniform(0, 6), rng.uniform(-0.5, 0.5)), rng.uniform(0.6, 1.0))
            else:
                self.lump(spot(rng), (s * 1.3, s * 0.8, s), layer, seed * 1000 + k, tint=rng.uniform(0.8, 1.2))

    # -- output

    def write(self, path, soot=lambda p: 0.0, reach=2.2, rays=36, longest=0.7):
        """Triangles, each corner darkened by how much sky it sees and by soot: position, normal, tint, layer, uv."""
        tris = []
        for points, layer, uvs, tint in self.faces:
            for i in range(1, len(points) - 1):
                tris.append(((points[0], uvs[0]), (points[i], uvs[i]), (points[i + 1], uvs[i + 1]), layer, tint))
        fine = []
        while tris:  # enough corners to carry the shade
            a, b, c, layer, tint = tris.pop()
            edges = [((b[0] - a[0]).length, 0), ((c[0] - b[0]).length, 1), ((a[0] - c[0]).length, 2)]
            size, k = max(edges)
            if size <= longest:
                fine.append((a, b, c, layer, tint))
                continue
            p, q, r = ((a, b, c), (b, c, a), (c, a, b))[k]
            mid = ((p[0] + q[0]) / 2, ((p[1][0] + q[1][0]) / 2, (p[1][1] + q[1][1]) / 2))
            tris += [(p, mid, r, layer, tint), (mid, q, r, layer, tint)]
        points = [corner[0] for t in fine for corner in t[:3]]
        tree = BVHTree.FromPolygons(points, [(i, i + 1, i + 2) for i in range(0, len(points), 3)])
        rng = random.Random(7)
        sky = [Vector((rng.gauss(0, 1), abs(rng.gauss(0, 1)) + 0.1, rng.gauss(0, 1))).normalized() for _ in range(rays)]
        memo, out = {}, []
        for a, b, c, layer, tint in fine:
            normal = (b[0] - a[0]).cross(c[0] - a[0])
            if normal.length < 1e-10:
                continue
            normal.normalize()
            middle = (a[0] + b[0] + c[0]) / 3
            for p, uv in (a, b, c):
                key = (*(round(v, 2) for v in p), *(round(v, 1) for v in normal))
                if key not in memo:
                    start = p.lerp(middle, 0.12) + normal * 0.01
                    seen = [d for d in sky if d.dot(normal) > 0.05]
                    free = sum(tree.ray_cast(start, d, reach)[0] is None for d in seen)
                    down = 0.55 if len(seen) < 6 else 1.0
                    ground = min(1.0, 0.55 + 0.45 * max(0.0, p.y) / 0.5) if normal.y < 0.5 else 1.0
                    memo[key] = (0.30 + 0.70 * free / max(1, len(seen))) * down * ground
                light = memo[key] * tint * (1 - soot(p))
                out.append((*p, *normal, light, layer, *uv))
        data = np.array(out, "<f4")
        with open(path, "wb") as f:
            f.write(struct.pack("<I", len(data)) + data.tobytes())
        return len(data) // 3
