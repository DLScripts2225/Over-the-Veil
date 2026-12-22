"""Seven more men, as (face shape, whiskers, hair colour, stubble); poilu.FACES and landser.FACES hold the first six."""
import common as C


def both(name, weight):
    return {f"cheek/l-cheek-{name}": weight, f"cheek/r-cheek-{name}": weight}


GAUNT = ({"head/head-rectangular": 0.6, **both("volume-decr", 1.0), **both("bones-incr", 0.6), "nose/nose-hump-incr": 0.6, "head/head-age-incr": 0.6}, None, C.DARK, 1.0)
BROAD = ({"head/head-square": 0.7, "nose/nose-volume-incr": 0.5, "nose/nose-width2-incr": 0.4, "chin/chin-width-incr": 0.6, "head/head-fat-incr": 0.2}, "moustache", C.BROWN, 0.9)
YOUNG = ({"head/head-round": 0.5, "head/head-age-decr": 0.7, "nose/nose-point-width-decr": 0.4, **both("volume-incr", 0.2)}, None, C.BROWN, 0.25)
OLD = ({"head/head-oval": 0.4, "head/head-age-incr": 1.0, **both("volume-decr", 0.6), "nose/nose-scale-vert-incr": 0.5}, "moustache", C.GREY, 1.0)
DARK = ({"head/head-diamond": 0.5, **both("bones-incr", 0.8), "nose/nose-hump-incr": 0.8, "chin/chin-prominent-incr": 0.4}, "moustache", C.DARK, 1.0)
BEARDED = ({"head/head-rectangular": 0.5, "nose/nose-width3-incr": 0.4, "head/head-age-incr": 0.5}, "beard", C.DARK, 1.0)
FAIR = ({"head/head-invertedtriangular": 0.4, "chin/chin-cleft-incr": 0.5, "nose/nose-greek-incr": 0.5, **both("volume-decr", 0.4)}, None, C.FAIR, 0.7)
