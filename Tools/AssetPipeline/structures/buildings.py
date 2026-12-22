"""A garden wall, a farm and a church, each as the war found them and in three worse states."""
import math
import random
from mathutils import Vector, noise
from solid import Solid


def rough(u, seed, scale=0.6):
    return noise.noise(Vector((u * scale, seed * 1.7, 0.3)))


def holes(spots):
    """Shell holes: (u, y, radius) each, with a ragged rim."""
    def inside(u, y):
        for k, (hu, hy, r) in enumerate(spots):
            a = math.atan2(y - hy, u - hu)
            if math.hypot(u - hu, y - hy) < r * (1 + 0.35 * noise.noise(Vector((math.cos(a) * 1.6, math.sin(a) * 1.6, k + hu)))):
                return True
        return False
    return inside


def opening(u, y, at, wide, low, high, arch=0.0):
    if abs(u - at) > wide / 2 or y < low:
        return False
    return y < high + arch * (1 - (2 * abs(u - at) / wide) ** 1.6)


def garden_wall(stage):
    s = Solid(20 + stage)
    if stage < 3:
        top = lambda u: (2.0 + 0.25 * rough(u, 3, 1.4) - (1.1 if u > 2.9 else 0) - stage * (0.35 + 0.5 * (rough(u, 9, 0.9) + 0.3)) - (1.1 if stage == 2 and 1.0 < u < 2.6 else 0))
        gone = holes([(1.7, 1.75, 0.45)] if stage == 0 else [(1.6, 1.4, 0.75)])
        s.wall((-1.8, 0), (1.8, 0), 2.4, 0.36, "brick", lambda u, y: y < top(u) and not gone(u, y), cell=(0.2, 1 / 7), jag=0.05)
    drop = (0.12, 0.22, 0.34, 0.42)[stage]
    s.heap((0.3, -0.06, 0), (1.5 + 0.35 * stage, 0.75 + 0.2 * stage), drop, "debris", stage)
    s.scatter(50 + 40 * stage, lambda r: (r.gauss(0.2, 0.9), r.uniform(0.0, drop * 0.7), r.gauss(0, 0.42 + 0.12 * stage)), (0.10, 0.24), ("brick", "brick", "debris"), 5 + stage)
    return s, lambda p: 0.10 * stage


def tiled_slope(s, x0, x1, ridge, eave, half, side, keep, seed):
    """Rafters, battens and what is left of the tiles on one side of a roof; keep(x, t) with t = 0 at the eave, 1 at the ridge."""
    rise = ridge - eave
    at = lambda x, t, lift=0.0: Vector((x, eave + rise * t + lift, side * half * (1 - t)))
    n = round((x1 - x0) / 0.62)
    for k in range(n + 1):
        x = x0 + (x1 - x0) * k / n
        reach = 0.0
        while reach < 1.0 and keep(x, reach + 0.12) > -0.55:
            reach += 0.12
        if reach > 0.1:
            s.beam(at(x, -0.06), at(x + 0.05 * rough(k, seed, 3), min(1.0, reach)), 0.09, 0.13, tint=s.rng.uniform(0.45, 0.75))
    cols, rows = round((x1 - x0) / 0.32), 11
    for i in range(cols):
        for j in range(rows):
            x, t = x0 + (i + 0.5) * (x1 - x0) / cols, (j + 0.5) / rows
            if keep(x, t) < 0:
                continue
            a, b = x - (x1 - x0) / cols / 2, x + (x1 - x0) / cols / 2
            t0, t1 = j / rows - 0.012, (j + 1) / rows
            lift = 0.10 + 0.02 * rough(i * 3 + j, seed, 2)
            q = [at(a, t0, lift + 0.03), at(b, t0, lift + 0.03), at(b, t1, lift), at(a, t1, lift)]
            under = [p - Vector((0, 0.045, 0)) for p in q]
            if side < 0:
                q.reverse(); under.reverse()
            tint = s.rng.uniform(0.75, 1.1)
            s.face(q, "tiles", (side, 0, 0), tint)
            s.face(under[::-1], "timber", (1, 0, 0), 0.5)
            for k in range(4):
                s.face([under[k], under[(k + 1) % 4], q[(k + 1) % 4], q[k]], "tiles", None, tint * 0.8)


def farm(stage):
    s = Solid(40 + stage)
    w, d, eave, ridge = 4.0, 2.8, 2.7, 5.0
    if stage < 3:
        cut = (0.0, 0.9, 1.9)[stage]
        hit = {0: [(6.7, 2.6, 0.9)], 1: [(6.4, 1.9, 1.5), (1.6, 2.7, 0.8)], 2: [(6.0, 1.3, 1.7), (3.2, 1.7, 1.1)]}[stage]
        front_gone, back_gone = holes(hit), holes([(2.2, 2.5, 0.9 + 0.5 * stage)])
        line = lambda u, k: eave - cut * (0.55 + 0.6 * (rough(u, k) + 0.35)) + 0.12 * rough(u, k + 4, 2.5)

        def front(u, y):
            if y > line(u, 1) or front_gone(u, y):
                return False
            return not (opening(u, y, 3.9, 1.1, -1, 2.0) or opening(u, y, 1.6, 0.95, 0.9, 2.0) or opening(u, y, 6.2, 0.95, 0.9, 2.0))

        def back(u, y):
            return y < line(u, 2) and not back_gone(u, y) and not (opening(u, y, 5.6, 0.95, 0.9, 2.0) or opening(u, y, 2.4, 0.95, 0.9, 2.0))

        def gable(seed, lost):
            limit = lambda u: eave + (ridge - eave) * (1 - abs(u - d) / d)
            return lambda u, y: y < limit(u) - lost * (0.7 + 0.8 * (rough(u, seed) + 0.3)) + 0.1 * rough(u, seed + 2, 3) and not opening(u, y, d, 0.7, 3.0, 3.8, 0.1)

        s.wall((-w, d), (w, d), 3.0, 0.38, "brick", front, cell=(0.25, 1 / 7))
        s.wall((w, -d), (-w, -d), 3.0, 0.38, "brick", back, cell=(0.25, 1 / 7))
        s.wall((-w, -d), (-w, d), 5.2, 0.38, "brick", gable(5, (0.0, 0.5, 2.6)[stage]), cell=(0.25, 1 / 7))
        s.wall((w, d), (w, -d), 5.2, 0.38, "brick", gable(6, (1.7, 2.6, 3.5)[stage]), cell=(0.25, 1 / 7))
        s.wall((-0.4, d), (-0.4, -d), 2.6, 0.28, "brick", lambda u, y: y < 2.5 - cut * 0.9 + 0.5 * rough(u, 8, 0.9) and not opening(u, y, 3.6, 0.9, -1, 1.95), cell=(0.25, 1 / 7), tint=1.1)
        # The chimney stands on the west gable, where it lasted longest.
        if stage < 2:
            tall = 6.0 if stage == 0 else 5.3
            for wall in (((-w + 0.1, 0.45), (-w + 0.9, 0.45)), ((-w + 0.9, -0.45), (-w + 0.1, -0.45)), ((-w + 0.9, 0.45), (-w + 0.9, -0.45)), ((-w + 0.1, -0.45), (-w + 0.1, 0.45))):
                s.wall(*wall, tall, 0.24, "brick", lambda u, y: y < tall - 0.3 + 0.3 * rough(u, 11, 2), cell=(0.2, 1 / 7), foot=0.0, jag=0.03)
        if stage < 2:
            edge = (0.4, -1.7)[stage]
            for side in (1, -1):
                keep = lambda x, t, side=side: (edge - x) * 0.5 + 0.55 * rough(x * 2 + t * 5, 13 + side, 0.8) - (0.55 if side > 0 and t > 0.55 else 0.0) - (0.5 if stage else 0.0)
                tiled_slope(s, -w + 0.05, w - 0.6, ridge, eave, d + 0.15, side, keep, 17 + side)
            s.beam((-w, ridge - 0.06, 0), (edge + 0.9, ridge - 0.12, 0.02), 0.14, 0.18, tint=0.55)
        for k, x in enumerate((-2.9, -1.7, 0.8, 2.0)):  # ceiling beams, some fallen in
            if k < (3, 2, 0)[stage]:
                s.beam((x, eave - 0.15, -d), (x, eave - 0.15, d), 0.16, 0.20, tint=0.6)
            else:
                s.beam((x, eave - 0.6 - 0.4 * stage, -d + 0.2), (x + 0.7, 0.25, d - 0.9), 0.16, 0.20, tint=0.5)
    else:
        for spot in (((-w, d), (-w + 1.2, d)), ((-w, -d), (-w, -d + 1.6)), ((w, d - 0.9), (w, -d + 1.0)), ((0.8, -d), (2.6, -d))):
            s.wall(*spot, 1.2, 0.38, "brick", lambda u, y: y < 0.75 + 0.5 * rough(u, 21, 1.6), cell=(0.25, 1 / 7))
    fill = (0.25, 0.45, 0.75, 1.05)[stage]
    s.heap((1.9, -0.05, 0.6), (2.6 + 0.6 * stage, 2.7 + 0.25 * stage), fill, "debris", 3 + stage)
    if stage:
        s.heap((-1.6 if stage > 1 else 2.6, -0.05, 0.4 if stage > 1 else 2.6), (2.6, 2.3), fill * 0.75, "debris", 9 + stage)
    s.scatter((110, 200, 300, 380)[stage], lambda r: (r.gauss(1.2 if stage < 2 else 0.2, 1.9), r.uniform(0, fill * 0.55), r.gauss(0.6, 1.5)), (0.12, 0.34), ("brick", "brick", "debris", "tiles"), 31 + stage)
    for k in range((3, 6, 9, 11)[stage]):
        r = random.Random(k * 7 + stage)
        a = r.uniform(0, math.tau)
        x, z = r.gauss(0.9, 1.4), r.gauss(0.3, 1.2)
        s.beam((x, r.uniform(0.1, 0.5 + fill), z), (x + 2.0 * math.cos(a), r.uniform(0.1, 0.4 + fill * 0.8), z + 2.0 * math.sin(a)), 0.12, 0.15, tint=r.uniform(0.3, 0.6))
    burnt = lambda p: max(0.0, min(0.55, (0.35 + 0.1 * stage) * (0.5 + noise.noise(p * 0.45 + Vector((4, 1, 2))) * 1.4)))
    return s, burnt


def church(stage):
    s = Solid(60 + stage)
    w, d, high = 4.3, 2.7, 3.8
    tx = -w + 1.45  # the tower stands at the west end
    cell = (0.25, 0.25)
    if stage < 3:
        cut = (0.0, 1.0, 2.2)[stage]
        windows = lambda u, y: any(opening(u, y, c, 0.8, 1.3, 2.5, 0.55) for c in (1.1, 2.9, 4.7))
        line = lambda u, k: high - cut * (0.6 + 0.6 * (rough(u, k) + 0.3)) - max(0.0, u - 3.4) * 0.45 + 0.2 * rough(u, k + 3, 2.2)
        gone = holes([(4.0, 3.2, 0.9)] if stage == 0 else [(3.6, 2.4, 1.2 + 0.3 * stage)])
        other = holes([(1.8, 3.4, 0.8 + 0.5 * stage)])
        s.wall((-w + 2.9, d), (w, d), 4.2, 0.55, "stone", lambda u, y: y < line(u, 1) and not windows(u, y) and not gone(u, y), cell=cell)
        s.wall((w, -d), (-w + 2.9, -d), 4.2, 0.55, "stone", lambda u, y: y < line(5.7 - u, 2) and not windows(5.7 - u, y) and not other(u, y), cell=cell)
        s.wall((w, d), (w, -d), 5.8, 0.55, "stone", lambda u, y: y < 3.4 - cut * 0.9 + 1.5 * rough(u, 6, 0.9) + (1.0 - abs(u - d)) and not opening(u, y, d, 1.5, 1.2, 2.9, 0.9), cell=cell)
        top = (8.2, 5.6, 2.9)[stage]

        def tower(seed, door=False):
            def stands(u, y):
                if y > top - (1.2 + 0.5 * stage) * (0.5 + rough(u + seed * 2.9, seed, 0.5)) - (1.5 if seed in (2, 3) and stage < 2 else 0) * u / 2.9:
                    return False
                if door and opening(u, y, 1.45, 1.2, -1, 1.9, 0.5):
                    return False
                return not opening(u, y, 1.45, 0.75, 5.0, 6.3, 0.45) and not (not door and opening(u, y, 1.45, 0.35, 2.6, 3.5, 0.2))
            return stands

        q = [(tx - 1.45, 1.45), (tx + 1.45, 1.45), (tx + 1.45, -1.45), (tx - 1.45, -1.45)]
        for k in range(4):
            s.wall(q[k], q[(k + 1) % 4], 9.0, 0.6, "stone", tower(k + 1, door=k == 3), cell=cell, tint=0.95)
        for x in (tx - 1.75, tx + 1.75):  # buttresses
            for z in (1.6, -1.6):
                h = min(top * 0.6, 3.6 + 0.4 * rough(x + z, 3, 1))
                s.box((x if x < tx else x - 0.2, h / 2 - 0.5, z), (0.55, h + 1.0, 0.55), "stone", tint=0.9, along=(1, 0, 0))
        for x in (0.8, 2.9):
            s.box((x, 0.9, d + 0.42), (0.5, 3.0, 0.45), "stone", tint=0.9)
            s.box((x, 0.9, -d - 0.42), (0.5, 3.0, 0.45), "stone", tint=0.9)
        for k, x in enumerate((-0.6, 0.9, 2.4)):  # what is left of the roof
            if stage == 0 and k < 2:
                for side in (1, -1):
                    s.beam((x, high - 0.05, side * d), (x + 0.05, high + 2.1 - (0.9 if side < 0 and k else 0), side * (0.05 if not (side < 0 and k) else 1.1)), 0.16, 0.2, tint=0.45)
                s.beam((x, high + 0.1, -d), (x, high + 0.1, d), 0.18, 0.22, tint=0.45)
            else:
                s.beam((x, high - 1.1 - cut * 0.4, -d + 0.2), (x + 1.0, 0.3, d - 1.0), 0.18, 0.22, tint=0.4)
    else:
        q = [(tx - 1.45, 1.45), (tx + 1.45, 1.45), (tx + 1.45, -1.45), (tx - 1.45, -1.45)]
        for k in range(4):
            s.wall(q[k], q[(k + 1) % 4], 1.9, 0.6, "stone", lambda u, y, k=k: y < 1.0 + 1.1 * rough(u + k * 3, 23, 0.8), cell=cell)
        for spot in (((0.4, d), (2.3, d)), ((w, 1.2), (w, -1.6)), ((2.6, -d), (0.3, -d))):
            s.wall(*spot, 1.3, 0.55, "stone", lambda u, y: y < 0.8 + 0.6 * rough(u, 25, 1.3), cell=cell)
    fill = (0.30, 0.55, 0.95, 1.25)[stage]
    s.heap((1.4, -0.05, 0.2), (3.0 + 0.3 * stage, 2.6 + 0.3 * stage), fill * 0.8, "core", 13 + stage)
    s.heap((tx + 0.3, -0.05, 1.2), (2.2 + 0.4 * stage, 2.2 + 0.3 * stage), fill, "core", 19 + stage)
    s.scatter((90, 160, 240, 300)[stage], lambda r: (r.gauss(-0.4, 2.3), r.uniform(0, fill * 0.6), r.gauss(0.5, 1.6)), (0.18, 0.48), ("stone", "stone", "core"), 41 + stage)
    for k in range((2, 4, 6, 7)[stage]):
        r = random.Random(k * 11 + stage)
        a, x, z = r.uniform(0, math.tau), r.gauss(1.2, 1.2), r.gauss(0.2, 1.0)
        s.beam((x, r.uniform(0.2, 0.6 + fill), z), (x + 2.2 * math.cos(a), r.uniform(0.1, 0.5 + fill * 0.7), z + 2.2 * math.sin(a)), 0.16, 0.18, tint=r.uniform(0.3, 0.55))
    return s, lambda p: max(0.0, min(0.5, 0.30 * (0.4 + noise.noise(p * 0.4) * 1.5)))
