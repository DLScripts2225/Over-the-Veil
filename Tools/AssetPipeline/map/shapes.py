"""Small solid shapes with a colour per face, for models a few centimetres tall on the campaign map.
Godot axes: x right, y up, z towards the viewer. An alpha of 0 marks a lit window."""
import math
import random
import struct
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

STONE, PALE, BRICK = (0.70, 0.65, 0.56), (0.80, 0.77, 0.69), (0.50, 0.31, 0.25)
SLATE, TILE, COPPER = (0.27, 0.29, 0.33), (0.60, 0.33, 0.23), (0.36, 0.55, 0.47)
IRON, GOLD, COBBLE = (0.42, 0.34, 0.27), (0.86, 0.68, 0.30), (0.60, 0.56, 0.48)
SOOT, LIT = (0.16, 0.145, 0.13), (1.0, 0.76, 0.36, 0.0)


class Shape:
    def __init__(self, seed=0):
        self.tris, self.rng = [], random.Random(seed)

    def face(self, points, colour):
        """A flat face, corners anticlockwise seen from outside."""
        c = tuple(colour) + (1.0,) * (4 - len(colour))
        for i in range(1, len(points) - 1):
            self.tris.append((points[0], points[i], points[i + 1], c))

    def shade(self, colour, spread=0.10):
        k = 1 + self.rng.uniform(-spread, spread)
        return tuple(min(1, v * k) for v in colour[:3])

    def prism(self, base, top, colour, cap=None):
        """Side walls between two rings of points (anticlockwise seen from above), and a lid."""
        n = len(base)
        for i in range(n):
            j = (i + 1) % n
            self.face([base[i], base[j], top[j], top[i]], colour)
        self.face(top, cap or colour)

    def ring(self, x, y, z, r, n, turn=0.0):
        return [(x + r * math.cos(turn + math.tau * i / n), y, z - r * math.sin(turn + math.tau * i / n)) for i in range(n)]

    def cylinder(self, x, y, z, r0, r1, h, colour, n=10, turn=0.0, cap=None):
        self.prism(self.ring(x, y, z, r0, n, turn), self.ring(x, y + h, z, max(r1, 1e-4), n, turn), colour, cap)

    def cone(self, x, y, z, r, h, colour, n=5, turn=0.0):
        base = self.ring(x, y, z, r, n, turn)
        for i in range(n):
            self.face([base[i], base[(i + 1) % n], (x, y + h, z)], colour)

    def corners(self, x, z, w, d, yaw, y):
        c, s = math.cos(yaw), math.sin(yaw)
        return [(x + a * w / 2 * c + b * d / 2 * s, y, z - a * w / 2 * s + b * d / 2 * c) for a, b in ((-1, 1), (1, 1), (1, -1), (-1, -1))]

    def box(self, x, y, z, w, h, d, colour, yaw=0.0, cap=None, taper=1.0):
        self.prism(self.corners(x, z, w, d, yaw, y), self.corners(x, z, w * taper, d * taper, yaw, y + h), colour, cap)

    def gable(self, x, y, z, w, h, d, wall, roof, yaw=0.0, pitch=0.7, lit=0.0):
        """A house or hall with its ridge along w; lit = chance of a lit window on each long side."""
        self.box(x, y, z, w, h, d, wall, yaw)
        a, b, c, e = self.corners(x, z, w * 1.04, d * 1.14, yaw, y + h)
        rise = d * 0.5 * pitch
        mid = lambda p, q: ((p[0] + q[0]) / 2, p[1] + rise, (p[2] + q[2]) / 2)
        left, right = mid(a, e), mid(b, c)
        self.face([a, b, right, left], roof)
        self.face([c, e, left, right], tuple(v * 0.93 for v in roof[:3]))
        self.face([b, c, right], wall)
        self.face([e, a, left], wall)
        for side in (1, -1):
            if self.rng.random() < lit:
                ox, oz = side * (d / 2 + 0.0015) * math.sin(yaw), side * (d / 2 + 0.0015) * math.cos(yaw)
                p, q, _, _ = self.corners(x + ox, z + oz, w * 0.5, 0.0, yaw, y + h * 0.35)
                up = lambda k: (k[0], k[1] + h * 0.32, k[2])
                self.face([p, q, up(q), up(p)] if side > 0 else [q, p, up(p), up(q)], LIT)

    def dome(self, x, y, z, r, colour, n=12, rise=1.0, lantern=True):
        steps, last = 5, self.ring(x, y, z, r, n)
        for k in range(1, steps + 1):
            a = math.pi / 2 * k / steps
            now = self.ring(x, y + rise * r * math.sin(a), z, max(r * math.cos(a), r * 0.1), n)
            self.prism(last, now, colour)
            last = now
        if lantern:
            self.cylinder(x, y + rise * r, z, r * 0.16, r * 0.14, r * 0.35, PALE, 6)
            self.cylinder(x, y + rise * r + r * 0.35, z, r * 0.18, 0, r * 0.45, GOLD, 6)

    def bar(self, a, b, r, colour):
        """A square beam between two points."""
        a, b = Vector(a), Vector(b)
        d = (b - a).normalized()
        side = d.cross(Vector((0, 1, 0)) if abs(d.y) < 0.9 else Vector((1, 0, 0))).normalized()
        up = side.cross(d)
        ring = lambda p: [tuple(p + (side * i + up * j) * r) for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        self.prism(ring(a)[::-1], ring(b)[::-1], colour)

    def batter(self, cut, jag, first=0):
        """Shells a part down to a jagged stump: nothing is left above cut, and what is left is blackened."""
        rng = self.rng
        heights = {}
        for i in range(first, len(self.tris)):
            *points, c = self.tris[i]
            new = []
            for p in points:
                key = (round(p[0] / 0.03), round(p[2] / 0.03))
                limit = heights.setdefault(key, max(0.004, cut + rng.uniform(-jag, jag)))
                new.append((p[0], min(p[1], limit), p[2]))
            dark = rng.uniform(0.35, 0.8)
            self.tris[i] = (*new, tuple(v * dark + s * (1 - dark) for v, s in zip(c[:3], SOOT)) + (1.0,))

    def rubble(self, x, z, r, count):
        for _ in range(count):
            a, k = self.rng.uniform(0, math.tau), r * math.sqrt(self.rng.random())
            s = self.rng.uniform(0.008, 0.022)
            colour = self.shade(self.rng.choice((STONE, BRICK, SOOT)), 0.25)
            self.box(x + k * math.cos(a), 0, z + k * math.sin(a), s, s * 0.6, s * 1.3, colour, self.rng.uniform(0, 3), taper=0.6)

    def write(self, path, reach=0.16, rays=40):
        """Flat-shaded corners, with how much sky each one sees multiplied into its colour: position, normal, colour."""
        points = [Vector(p) for t in self.tris for p in t[:3]]
        tree = BVHTree.FromPolygons(points, [(i, i + 1, i + 2) for i in range(0, len(points), 3)])
        rng = random.Random(7)
        sky = [Vector((rng.gauss(0, 1), abs(rng.gauss(0, 1)), rng.gauss(0, 1))).normalized() for _ in range(rays)]
        out, memo = [], {}
        for k, (*_, colour) in enumerate(self.tris):
            pa, pb, pc = points[3 * k:3 * k + 3]
            normal = (pb - pa).cross(pc - pa)
            if normal.length < 1e-10:
                continue
            normal.normalize()
            middle = (pa + pb + pc) / 3
            for p in (pa, pb, pc):
                key = (*(round(v, 4) for v in p), *(round(v, 1) for v in normal))
                if key not in memo:
                    start = p.lerp(middle, 0.08) + normal * 0.002
                    seen = [d for d in sky if d.dot(normal) > 0.05]
                    free = sum(tree.ray_cast(start, d, reach)[0] is None for d in seen)
                    memo[key] = 0.55 + 0.45 * free / max(1, len(seen))
                light = memo[key] if colour[3] > 0.5 else 1.0
                out.append((*p, *normal, colour[0] * light, colour[1] * light, colour[2] * light, colour[3]))
        data = np.array(out, "<f4")
        with open(path, "wb") as f:
            f.write(struct.pack("<I", len(data)) + data.tobytes())
        return len(data) // 3
