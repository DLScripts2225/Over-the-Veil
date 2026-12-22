"""The Mud-Dead: corpses of no-man's-land in rags of three armies, caked with mud, violet light in their eyes."""
import common as C
import faces as F
import headgear as H
import materials as M
import outfit
import parts as P

MOVES = "undead"
FACES = [({**shape, "head/head-age-incr": 1.0, "neck/neck-scale-horiz-decr": 0.6}, None, hair, 0.5) for shape, _, hair, _ in (F.GAUNT, F.OLD, F.DARK)]
RAGS = [(0.078, 0.088, 0.066), (0.095, 0.120, 0.142), (0.125, 0.092, 0.052)]
CLODS = [(0.4, 1.36, 0.10), (-1.2, 1.18, 0.12), (2.6, 1.32, 0.15), (-2.6, 1.10, 0.13), (1.5, 0.95, 0.12)]


def build(face=0):
    def wear(human, surface):
        clay = M.wool("clay", M.MUD, mud_line=2.0)
        out = C.belt_on(surface, M.leather("webbing", (0.035, 0.024, 0.016), mud_line=1.2), M.steel("rust", (0.10, 0.045, 0.022), 0.4, 0.8))
        out.append(C.shoulder_strap(surface, -1, M.leather("strap", (0.035, 0.024, 0.016), mud_line=1.3)))
        for angle, z, size in CLODS[face:face + 3]:  # earth that came up out of the ground with him
            lump = C.bag(surface, "clod", angle, z, (size, size * 0.55, size * 0.9), clay, 0.010, triangles=90)
            P.displace(lump, lambda p, n: 0.018 * P.fbm(p, 15))
            out.append(lump)
        paint = C.steel_paint((0.070, 0.055, 0.038), 0.85)
        return out + (H.stahlhelm(human, paint) if face == 0 else H.adrian(human, paint) if face == 1 else [])
    dead = M.skin("skin", (0.200, 0.205, 0.175), (0.115, 0.120, 0.098), 0.12)
    rig, made = outfit.dress(FACES[face], M.wool("tunic", RAGS[face], mud_line=0.98, wear=0.9, mud_strength=0.8), wear, coat="greatcoat" if face == 1 else "tunic", baggy=0.015,
                             trousers=M.wool("trousers", (0.070, 0.070, 0.062), mud_line=0.66, mud_strength=0.85), legs_material=M.wool("puttees", (0.06, 0.05, 0.04), mud_line=0.8),
                             skin=dead, eyes=M.glow("eyes", (0.75, 0.55, 1.0)))
    for o in made:
        if o.name.split(".")[0] in ("skirt", "coat"):  # torn hems and sleeves
            P.displace(o, lambda p, n: 0.012 * P.fbm(p, 12) + 0.006 * P.ridge(p, 19))
        if o.name.startswith("skirt"):
            for v in o.data.vertices:
                v.co.z += P.smooth(1.0, 0.60 if face == 1 else 0.80, v.co.z) * 0.16 * max(0.0, P.fbm(v.co, 6) + 0.25)
    return rig, made
