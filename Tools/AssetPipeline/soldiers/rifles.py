"""Rifles, modelled at RIFLE_REST with the muzzle towards -Y and bound to the "Rifle" bone."""
import math
from mathutils import Matrix, Vector
import materials as M
import parts as P
from common import RIFLE_REST, share


def at(y, z, x=0.0):
    """y forward along the barrel, z up from the grip."""
    return RIFLE_REST + Vector((x, -y, z))


def stock(points, material, name, sides=10):
    return P.tube(name, [at(y, z) for y, z, _, _ in points], [w for _, _, w, _ in points], material, sides, flat=points[0][3])


def lebel():
    """Lebel Mle 1886 with its long cruciform bayonet."""
    walnut, iron = M.wood("walnut", (0.150, 0.072, 0.032)), M.steel("gunmetal", (0.060, 0.060, 0.064), 0.85, 0.38)
    blade = M.steel("blade", (0.36, 0.36, 0.37), 0.9, 0.30)
    out = [
        share(stock([(-0.365, -0.055, 0.021, 2.6), (-0.350, -0.055, 0.0225, 0), (-0.20, -0.034, 0.0205, 0), (-0.085, -0.008, 0.0165, 0), (0.0, 0.004, 0.0155, 0), (0.05, 0.008, 0.017, 0)], walnut, "butt"), 120),
        share(stock([(0.04, 0.012, 0.0205, 1.35), (0.20, 0.014, 0.0215, 0), (0.45, 0.018, 0.0185, 0), (0.80, 0.022, 0.0155, 0)], walnut, "forestock"), 90),
        share(P.box("receiver", (0.036, 0.200, 0.046), Matrix.Translation(at(0.11, 0.030)), iron, 0.009, 2), 60),
        share(P.tube("barrel", [at(0.18, 0.040), at(0.60, 0.040), at(0.935, 0.040)], [0.0125, 0.0105, 0.0090], iron, 8), 48),
        share(P.tube("bolt", [at(0.055, 0.040), at(0.055, 0.036, 0.034), at(0.050, 0.018, 0.058)], [0.006, 0.0055, 0.010], iron, 6), 40),
        share(P.tube("guard", [at(0.02, -0.012), at(0.035, -0.040), at(0.085, -0.042), at(0.105, -0.010)], 0.0045, iron, 5), 36),
        share(P.box("buttplate", (0.040, 0.007, 0.115), Matrix.Translation(at(-0.368, -0.055)), iron, 0.003, 1), 20),
        share(P.box("sight", (0.016, 0.045, 0.016), Matrix.Translation(at(0.26, 0.058)), iron, 0.003, 1), 16),
        share(P.box("band", (0.040, 0.016, 0.052), Matrix.Translation(at(0.46, 0.024)), iron, 0.006, 1), 24),
        share(P.box("nosecap", (0.034, 0.030, 0.044), Matrix.Translation(at(0.795, 0.026)), iron, 0.006, 1), 24),
        share(P.tube("hilt", [at(0.835, 0.018), at(0.945, 0.018)], 0.0115, M.steel("hiltbrass", (0.30, 0.20, 0.09), 0.8, 0.45), 8, flat=1.3), 32),
        share(P.tube("blade", [at(0.945, 0.018), at(1.25, 0.018), at(1.455, 0.018)], [0.0068, 0.0052, 0.0008], blade, 4), 24),
        share(P.tube("rifle_sling", [at(-0.23, -0.080), at(-0.10, -0.095), at(0.12, -0.085), at(0.32, -0.050), at(0.45, -0.008)], 0.013, M.leather("riflesling", (0.09, 0.045, 0.022)), 6, flat=0.18), 60),
    ]
    for o in out:
        P.bind_to(o, {"Rifle": 1.0})
    return out


def gewehr98():
    """Mauser Gewehr 98: pistol grip, straight bolt, tall rear sight and the broad-pointed "butcher" bayonet."""
    walnut, iron = M.wood("walnut", (0.125, 0.062, 0.030)), M.steel("gunmetal", (0.055, 0.055, 0.060), 0.85, 0.38)
    blade = M.steel("blade", (0.34, 0.34, 0.35), 0.9, 0.32)
    out = [
        share(stock([(-0.360, -0.060, 0.022, 2.5), (-0.345, -0.060, 0.0235, 0), (-0.20, -0.040, 0.0200, 0), (-0.075, -0.020, 0.0185, 0), (-0.02, -0.004, 0.0165, 0), (0.05, 0.006, 0.0180, 0)], walnut, "butt"), 120),
        share(stock([(0.04, 0.010, 0.0215, 1.35), (0.20, 0.012, 0.0225, 0), (0.45, 0.018, 0.0195, 0), (0.79, 0.022, 0.0160, 0)], walnut, "forestock"), 90),
        share(P.tube("handguard", [at(0.24, 0.036), at(0.50, 0.036)], [0.0165, 0.0145], walnut, 8), 32),
        share(P.box("receiver", (0.034, 0.215, 0.040), Matrix.Translation(at(0.115, 0.032)), iron, 0.009, 2), 60),
        share(P.tube("barrel", [at(0.20, 0.040), at(0.60, 0.040), at(0.900, 0.040)], [0.0125, 0.0100, 0.0088], iron, 8), 48),
        share(P.tube("bolt", [at(0.030, 0.040), at(0.030, 0.040, 0.040), at(0.030, 0.040, 0.066)], [0.006, 0.0055, 0.0105], iron, 6), 40),
        share(P.tube("guard", [at(0.015, -0.014), at(0.030, -0.042), at(0.075, -0.044), at(0.100, -0.012)], 0.0045, iron, 5), 36),
        share(P.box("buttplate", (0.042, 0.007, 0.118), Matrix.Translation(at(-0.363, -0.060)), iron, 0.003, 1), 20),
        share(P.box("sight", (0.018, 0.070, 0.024), Matrix.Translation(at(0.235, 0.062)), iron, 0.004, 1), 16),
        share(P.box("band", (0.042, 0.016, 0.054), Matrix.Translation(at(0.47, 0.024)), iron, 0.006, 1), 24),
        share(P.box("nosecap", (0.034, 0.045, 0.046), Matrix.Translation(at(0.780, 0.026)), iron, 0.006, 1), 24),
        share(P.tube("hilt", [at(0.800, 0.010), at(0.925, 0.010)], 0.0115, M.wood("hiltwood", (0.07, 0.035, 0.018)), 8, flat=1.35), 32),
        share(P.box("crossguard", (0.014, 0.010, 0.050), Matrix.Translation(at(0.930, 0.018)), iron, 0.002, 1), 16),
        share(P.tube("blade", [at(0.930, 0.010), at(1.18, 0.010), at(1.235, 0.007), at(1.300, 0.012)], [0.0110, 0.0135, 0.0125, 0.0010], blade, 6, flat=0.28), 40),
        share(P.tube("rifle_sling", [at(-0.23, -0.085), at(-0.10, -0.098), at(0.12, -0.085), at(0.32, -0.050), at(0.46, -0.008)], 0.013, M.leather("riflesling", (0.06, 0.032, 0.018)), 6, flat=0.18), 60),
    ]
    for o in out:
        P.bind_to(o, {"Rifle": 1.0})
    return out


IRON = lambda: M.steel("gunmetal", (0.055, 0.055, 0.060), 0.85, 0.40)


def held(parts):
    return [P.bind_to(o, {"Rifle": 1.0}) for o in parts]


def sling():
    return share(P.tube("rifle_sling", [at(-0.23, -0.085), at(-0.10, -0.098), at(0.12, -0.085), at(0.32, -0.050), at(0.46, -0.008)], 0.013, M.leather("riflesling", (0.12, 0.085, 0.045)), 6, flat=0.18), 60)


def enfield():
    """Short Magazine Lee-Enfield: wood to the snub muzzle, box magazine, long sword bayonet."""
    wood, iron, blade = M.wood("beech", (0.150, 0.078, 0.036)), IRON(), M.steel("blade", (0.34, 0.34, 0.35), 0.9, 0.32)
    return held([
        share(stock([(-0.345, -0.062, 0.0225, 2.5), (-0.330, -0.062, 0.0240, 0), (-0.20, -0.042, 0.0200, 0), (-0.075, -0.022, 0.0180, 0), (-0.01, -0.004, 0.0165, 0)], wood, "butt"), 100),
        share(stock([(0.05, 0.010, 0.0225, 1.45), (0.25, 0.014, 0.0235, 0), (0.50, 0.020, 0.0215, 0), (0.735, 0.026, 0.0200, 0)], wood, "forestock"), 100),
        share(P.tube("handguard", [at(0.22, 0.040), at(0.50, 0.040), at(0.730, 0.040)], [0.0190, 0.0175, 0.0165], wood, 8), 36),
        share(P.box("receiver", (0.038, 0.200, 0.046), Matrix.Translation(at(0.090, 0.030)), iron, 0.009, 2), 60),
        share(P.box("magazine", (0.026, 0.085, 0.060), Matrix.Translation(at(0.135, -0.042)), iron, 0.006, 1), 24),
        share(P.tube("bolt", [at(0.010, 0.042), at(0.010, 0.036, 0.036), at(0.012, 0.016, 0.050)], [0.006, 0.0055, 0.0105], iron, 6), 40),
        share(P.tube("guard", [at(0.010, -0.014), at(0.025, -0.042), at(0.065, -0.044), at(0.090, -0.012)], 0.0045, iron, 5), 36),
        share(P.box("nosecap", (0.042, 0.050, 0.064), Matrix.Translation(at(0.750, 0.030)), iron, 0.010, 2), 40),
        share(P.box("buttplate", (0.042, 0.007, 0.118), Matrix.Translation(at(-0.348, -0.062)), M.steel("brass", (0.33, 0.22, 0.09), 0.85, 0.42), 0.003, 1), 20),
        share(P.tube("hilt", [at(0.735, -0.014), at(0.850, -0.014)], 0.0115, wood, 8, flat=1.35), 32),
        share(P.tube("blade", [at(0.850, -0.014), at(1.15, -0.014), at(1.240, -0.014), at(1.285, -0.010)], [0.0115, 0.0110, 0.0100, 0.0010], blade, 6, flat=0.28), 40), sling()])


def mannlicher():
    """Mannlicher M1895: straight-pull bolt, magazine housing ahead of the trigger, short knife bayonet."""
    wood, iron, blade = M.wood("walnut", (0.105, 0.052, 0.026)), IRON(), M.steel("blade", (0.34, 0.34, 0.35), 0.9, 0.32)
    return held([
        share(stock([(-0.360, -0.062, 0.022, 2.5), (-0.345, -0.062, 0.0235, 0), (-0.20, -0.042, 0.0200, 0), (-0.075, -0.022, 0.0185, 0), (0.05, 0.004, 0.0185, 0)], wood, "butt"), 110),
        share(stock([(0.04, 0.010, 0.0215, 1.35), (0.25, 0.013, 0.0215, 0), (0.55, 0.020, 0.0185, 0), (0.800, 0.024, 0.0160, 0)], wood, "forestock"), 90),
        share(P.box("receiver", (0.034, 0.215, 0.044), Matrix.Translation(at(0.100, 0.032)), iron, 0.009, 2), 60),
        share(P.box("magazine", (0.026, 0.100, 0.052), Matrix.Translation(at(0.130, -0.034)), iron, 0.006, 1), 24),
        share(P.tube("barrel", [at(0.20, 0.040), at(0.60, 0.040), at(0.920, 0.040)], [0.0120, 0.0100, 0.0088], iron, 8), 48),
        share(P.tube("bolt", [at(-0.005, 0.042), at(-0.005, 0.042, 0.034), at(-0.005, 0.042, 0.052)], [0.006, 0.0055, 0.0110], iron, 6), 40),
        share(P.tube("guard", [at(0.010, -0.014), at(0.022, -0.042), at(0.060, -0.044), at(0.085, -0.030)], 0.0045, iron, 5), 36),
        *(share(P.box("band", (0.040, 0.014, 0.052), Matrix.Translation(at(y, 0.026)), iron, 0.006, 1), 24) for y in (0.46, 0.790)),
        share(P.tube("hilt", [at(0.830, 0.008), at(0.930, 0.008)], 0.0115, wood, 8, flat=1.35), 32),
        share(P.tube("blade", [at(0.930, 0.008), at(1.10, 0.008), at(1.175, 0.010)], [0.0110, 0.0110, 0.0010], blade, 6, flat=0.28), 36), sling()])


def mp18():
    """Bergmann MP 18 submachine gun with its snail drum."""
    wood, iron = M.wood("walnut", (0.125, 0.062, 0.030)), IRON()
    dark = M.steel("vent", (0.004, 0.004, 0.004), 0.2, 0.9)
    holes = [share(P.disc("vent", 0.007, 0.002, Matrix.Translation(at(y, 0.040, x * 0.0205)) @ Matrix.Rotation(x * math.pi / 2, 4, "Z"), dark, 6), 8)
             for y in (0.30, 0.345, 0.39, 0.435) for x in (-1, 1)]
    return held([
        share(stock([(-0.330, -0.055, 0.022, 2.5), (-0.315, -0.055, 0.0235, 0), (-0.18, -0.036, 0.0200, 0), (-0.05, -0.012, 0.0190, 0), (0.10, 0.004, 0.0215, 0), (0.235, 0.010, 0.0200, 0)], wood, "butt"), 150),
        share(P.tube("receiver", [at(-0.04, 0.040), at(0.250, 0.040)], 0.0185, iron, 12), 50),
        share(P.tube("jacket", [at(0.250, 0.040), at(0.475, 0.040), at(0.485, 0.040)], [0.0205, 0.0205, 0.012], iron, 12), 60),
        share(P.tube("feed", [at(0.170, 0.040, 0.010), at(0.170, 0.030, 0.110)], [0.017, 0.017], iron, 8, flat=1.5), 32),
        share(P.tube("drum", [at(0.170, 0.024, 0.105), at(0.170, 0.021, 0.145)], 0.052, iron, 16), 64),
        share(P.tube("bolt", [at(0.080, 0.046), at(0.080, 0.046, -0.038)], [0.005, 0.008], iron, 6), 24),
        share(P.tube("guard", [at(0.010, -0.014), at(0.025, -0.044), at(0.065, -0.046), at(0.090, -0.008)], 0.0045, iron, 5), 36), *holes])


def arc_projector():
    """The Tempest Sappers' conductor lance: copper coils round an insulated barrel, ending in a forked electrode."""
    wood, iron = M.wood("walnut", (0.070, 0.040, 0.026)), IRON()
    copper, spark = M.steel("copper", (0.42, 0.17, 0.07), 0.9, 0.35), M.glow("spark", (0.25, 0.85, 1.0))
    coils = [share(P.tube("coil", [at(y, 0.030), at(y + 0.022, 0.030)], r, copper, 14), 56) for y, r in ((0.20, 0.040), (0.25, 0.042), (0.30, 0.040), (0.35, 0.036), (0.40, 0.032))]
    rings = [share(P.tube("ring", [at(y, 0.030), at(y + 0.010, 0.030)], 0.034, spark, 12), 48) for y in (0.232, 0.282, 0.332, 0.382)]
    prongs = [share(P.tube("prong", [at(0.62, 0.030), at(0.68, 0.030 + z, x), at(0.80, 0.030 + z * 0.7, x * 0.7)], [0.007, 0.006, 0.002], copper, 6), 30) for x, z in ((0.030, 0.0), (-0.030, 0.0), (0.0, 0.032))]
    return held([
        share(stock([(-0.300, -0.050, 0.022, 2.2), (-0.285, -0.050, 0.0240, 0), (-0.15, -0.030, 0.0200, 0), (0.00, 0.002, 0.0200, 0), (0.18, 0.014, 0.0230, 0)], wood, "butt"), 110),
        share(P.box("receiver", (0.060, 0.190, 0.075), Matrix.Translation(at(0.095, 0.036)), iron, 0.012, 2), 70),
        share(P.tube("barrel", [at(0.18, 0.030), at(0.62, 0.030), at(0.63, 0.030)], [0.020, 0.017, 0.024], iron, 10), 60),
        share(P.disc("dial", 0.020, 0.008, Matrix.Translation(at(0.10, 0.045, 0.030)) @ Matrix.Rotation(math.pi / 2, 4, "Z"), spark, 12), 24),
        share(P.box("spark", (0.016, 0.016, 0.016), Matrix.Translation(at(0.765, 0.038)), spark, 0.006, 2), 40), *coils, *rings, *prongs])


def blight_projector():
    """The Alchemists' sprayer: a long pressure lance with a glass chamber, a valve wheel and a wide nozzle."""
    iron, brass, venom = IRON(), M.steel("brass", (0.33, 0.22, 0.09), 0.85, 0.42), M.glow("venom", (0.35, 1.0, 0.25))
    wood = M.wood("walnut", (0.070, 0.040, 0.026))
    wheel = [at(0.17 + 0.030 * math.cos(a), 0.085 + 0.030 * math.sin(a)) for a in (k * math.tau / 12 for k in range(12))]
    return held([
        share(stock([(-0.260, -0.030, 0.020, 2.0), (-0.12, -0.015, 0.0190, 0), (0.02, 0.0, 0.0190, 0)], wood, "butt"), 70),
        share(P.tube("barrel", [at(0.00, 0.020), at(0.55, 0.020), at(0.86, 0.020)], [0.021, 0.019, 0.015], brass, 12), 70),
        share(P.tube("glass", [at(0.26, 0.020), at(0.30, 0.020), at(0.44, 0.020), at(0.48, 0.020)], [0.022, 0.034, 0.034, 0.022], venom, 12), 90),
        *(share(P.tube("ferrule", [at(y, 0.020), at(y + 0.018, 0.020)], 0.037, iron, 12), 48) for y in (0.262, 0.460)),
        share(P.tube("nozzle", [at(0.86, 0.020), at(0.90, 0.020), at(0.96, 0.020)], [0.018, 0.030, 0.038], iron, 12), 60),
        share(P.disc("mouth", 0.030, 0.002, Matrix.Translation(at(0.959, 0.020)), venom, 12), 24),
        share(P.tube("wheel", wheel, 0.004, iron, 5, closed=True, up=(1, 0, 0)), 72), share(P.tube("spindle", [at(0.17, 0.035), at(0.17, 0.085)], 0.006, iron, 6, up=(0, 1, 0)), 20),
        share(P.tube("hose", [at(0.02, 0.005), at(-0.02, -0.080), at(-0.10, -0.150), at(-0.20, -0.160)], 0.014, M.leather("hose", (0.03, 0.028, 0.026)), 8), 60)])
