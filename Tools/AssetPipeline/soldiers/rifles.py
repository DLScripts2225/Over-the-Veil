"""Rifles, modelled at RIFLE_REST with the muzzle towards -Y and bound to the "Rifle" bone."""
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
