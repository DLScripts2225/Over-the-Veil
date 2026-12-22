"""Radiant Cuirassiers: dark blue tunic, gilded cuirass with a shining sun, steel helmet with a horsehair mane, straight sabre."""
import math
import common as C
import faces as F
import headgear as H
import horse
import materials as M
import outfit
import parts as P
import tailor as T
from common import RIFLE_REST
from mathutils import Matrix, Vector

MOVES = "mounted"
FACES = [F.BROAD, F.GAUNT, F.DARK]
BLACK = (0.012, 0.010, 0.009)
HORSES = [((0.078, 0.042, 0.024), (0.020, 0.013, 0.010), BLACK), ((0.105, 0.056, 0.031), (0.066, 0.036, 0.021), (0.072, 0.038, 0.021)), ((0.040, 0.026, 0.019), (0.014, 0.011, 0.009), BLACK)]


def sabre():
    """Straight cavalry sword, point to -Y, gripped at RIFLE_REST."""
    steel, brass, wire = M.steel("blade", (0.42, 0.43, 0.45), 0.95, 0.22), M.steel("hilt", (0.42, 0.28, 0.10), 0.9, 0.35), M.leather("grip", (0.02, 0.014, 0.010))
    at = lambda x, y, z: RIFLE_REST + Vector((x, y, z))
    out = [C.share(P.tube("blade", [at(0, -0.06, 0), at(0, -0.55, 0), at(0, -0.96, 0), at(0, -1.03, 0)], [0.017, 0.015, 0.012, 0.001], steel, 6, flat=0.28, up=(0, 0, 1)), 40),
           C.share(P.tube("grip", [at(0, 0.075, 0), at(0, 0.0, 0), at(0, -0.06, 0)], [0.015, 0.018, 0.015], wire, 8), 40), C.share(P.disc("pommel", 0.019, 0.022, Matrix.Translation(at(0, 0.082, 0)) @ Matrix.Rotation(math.pi / 2, 4, "X"), brass, 10), 26)]
    out.append(C.share(P.disc("guard", 0.040, 0.010, Matrix.Translation(at(0, -0.062, 0.012)) @ Matrix.Rotation(math.pi / 2, 4, "X"), brass, 14, 1.3), 40))
    for x in (-0.020, 0.0, 0.020):
        out.append(C.share(P.tube("bow", [at(x, -0.060, 0.045), at(x * 1.6, -0.015, 0.062), at(x, 0.050, 0.045), at(0, 0.085, 0.010)], 0.0045, brass, 6), 30))
    return [P.bind_to(o, {"Rifle": 1.0}) for o in out]


def helmet(human):
    steel, brass = M.steel("helmetsteel", (0.40, 0.41, 0.43), 0.9, 0.30), M.steel("helmetbrass", (0.46, 0.30, 0.10), 0.9, 0.34)
    out = H.adrian(human, steel, brass)
    k = C.Skull(human)
    top = k.top + 0.026
    comb = [Vector((0, k.cy + (k.ry + 0.010) * math.cos(a), 1.70 + (top - 1.675) * math.sin(a))) for a in (0.35 + i * (math.pi - 0.95) / 14 for i in range(15))]
    out.append(C.share(P.tube("comb", comb, [0.008 + 0.009 * math.sin(math.pi * i / 14) ** 0.7 for i in range(15)], brass, 8, flat=2.0), 110))
    back = k.cy + k.ry
    mane = P.tube("horsehair", [Vector((0, k.cy + 0.05, top + 0.030)), Vector((0, back + 0.020, top - 0.02)), Vector((0, back + 0.060, 1.66)), Vector((0, back + 0.065, 1.54)), Vector((0, back + 0.070, 1.40)), Vector((0, back + 0.065, 1.32))],
                  [0.012, 0.026, 0.034, 0.038, 0.032, 0.006], M.wool("horsehair", BLACK, mud_line=0.0), 10, up=(1, 0, 0), flat=0.7)
    P.subdivide(mane, 2)
    P.displace(mane, lambda p, n: 0.010 * P.fbm(p, 16.0, (1, 1, 0.2)))
    out += [C.share(mane, 170), C.share(P.tube("plume", [Vector((-k.rx + 0.002, k.cy - 0.02, 1.70)), Vector((-k.rx + 0.004, k.cy - 0.015, 1.77)), Vector((-k.rx + 0.012, k.cy - 0.005, 1.85))], [0.010, 0.017, 0.004], M.wool("plume", (0.30, 0.025, 0.018), mud_line=0.0), 8), 40)]
    return H.on_head(*out) or out


def wear(human, surface):
    gilt, brass = M.steel("cuirass", (0.50, 0.38, 0.19), 0.92, 0.30), M.steel("gold", (0.62, 0.40, 0.12), 0.95, 0.30)
    light, hide = M.glow("sun", (1.0, 0.82, 0.42)), M.leather("webbing", (0.085, 0.045, 0.024))
    form = T.form(human, 0.034)
    out = [T.plate(form, (-1.50, 1.50), (1.055, 1.450), gilt, 0.006, 0.014, "breastplate", C.CHEST, 360, 0.060), T.plate(form, (1.64, 4.64), (1.055, 1.44), gilt, 0.0, 0.012, "backplate", C.CHEST, 260)]
    out.append(T.line_on(form, [(-1.47 + 2.94 * k / 20, 1.062) for k in range(21)], 0.0075, brass, 0.028, "trim", 120, C.CHEST))
    out.append(T.line_on(form, [(0.20 * math.sin(a), 1.315 + 0.030 * math.cos(a)) for a in (k * math.tau / 16 for k in range(17))], 0.0055, light, 0.018, "sun", 90, C.CHEST))
    out += [T.line_on(form, [(0.30 * math.sin(a), 1.315 + 0.046 * math.cos(a)), (0.50 * math.sin(a), 1.315 + 0.078 * math.cos(a))], 0.0055, light, 0.018, "sun", 14, C.CHEST) for a in (k * math.tau / 8 for k in range(8))]
    out.append(C.neck_ring("collar", M.wool("collar", (0.200, 0.040, 0.034), mud_line=0.0), 0.0090, 2.6, z=1.494, size=(0.067, 0.071)))
    return out + C.belt_on(surface, hide, brass) + helmet(human) + sabre()


def build(face=0):
    rig, made = outfit.dress(FACES[face], M.wool("tunic", (0.040, 0.052, 0.095), mud_line=0.70), wear, trousers=M.wool("breeches", (0.200, 0.040, 0.034), mud_line=0.62), legs="boots", boots=(0.020, 0.015, 0.012), hem=0.88)
    return rig, made + horse.build(*HORSES[face])
