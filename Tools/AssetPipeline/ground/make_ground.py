"""Sculpts four seamless ground tiles: blender -b --python make_ground.py -- <work folder> [size]

Every tile is a height field, 4 x 4 m, stamped with boot prints, clods, stones, splinters or grass that wrap at the edges.
Writes <work>/ground_<layer>_colour.png (tint around middle grey, height in alpha) and _normal.png
(slope along world x and z in red and green, roughness in blue). Uses Blender only for numpy and saving images.
"""
import os
import sys
import bpy
import numpy as np

args = sys.argv[sys.argv.index("--") + 1:]
work = args[0]
N = int((args[1:] or [2048])[0])
METRES = float((args[2:] or [4.0])[0])
PX = METRES / N
freq = np.hypot(np.fft.fftfreq(N)[:, None], np.fft.rfftfreq(N)[None, :]) * N  # waves per tile


def noise(rng, low, high, slope=1.0):
    """Seamless noise with details between low and high waves per tile; mean 0, deviation 1."""
    band = np.where((freq >= low) & (freq <= high), 1.0 / np.maximum(freq, 1.0) ** (slope + 0.5), 0.0)
    field = np.fft.irfft2(np.fft.rfft2(rng.standard_normal((N, N))) * band, (N, N))
    return (field - field.mean()) / field.std()


def blur(field, metres):
    waves = metres / METRES
    return np.fft.irfft2(np.fft.rfft2(field) * np.exp(-2.0 * (np.pi * freq * waves) ** 2), (N, N))


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


class Tile:
    def __init__(self, seed):
        self.rng = np.random.default_rng(seed)
        self.height = np.zeros((N, N))
        self.tint = np.ones((N, N, 3))
        self.rough = np.full((N, N), 0.92)

    def patch(self, reach):
        """A random spot: wrapped row and column indices, and turned local coordinates in metres."""
        r = int(reach / PX) + 2
        cx, cy, turn = self.rng.uniform(0, N), self.rng.uniform(0, N), self.rng.uniform(0, 2 * np.pi)
        ix, iy = np.arange(int(cx) - r, int(cx) + r + 1), np.arange(int(cy) - r, int(cy) + r + 1)
        x, y = np.meshgrid((ix - cx) * PX, (iy - cy) * PX)
        c, s = np.cos(turn), np.sin(turn)
        return np.ix_(iy % N, ix % N), x * c + y * s, y * c - x * s

    def boot_prints(self, count, depth):
        for _ in range(count):
            at, x, y = self.patch(0.24)
            side = self.rng.choice((-1.0, 1.0))
            u = np.clip((x + 0.15) / 0.30, 0, 1)  # heel to toe
            width = np.interp(u, (0, 0.08, 0.2, 0.42, 0.72, 0.9, 1), (0.018, 0.034, 0.037, 0.031, 0.051, 0.040, 0.012))
            across = np.abs(y - side * 0.012 * np.sin(u * 3.0)) / width
            shape = np.maximum(across, np.abs(x) / 0.15) + self.rng.uniform(0, 0.10) * np.sin(x * 31 + y * 47)
            press = depth * self.rng.uniform(0.5, 1.0)
            nails = 0.18 * smooth(0.55, 0.9, np.cos(x * 2 * np.pi / 0.024) * np.cos(y * 2 * np.pi / 0.024))
            inside = smooth(1.22, 0.80, shape)
            ground = self.height[at]
            arch = 0.45 * np.exp(-((u - 0.36) / 0.07) ** 2)  # the instep barely touches
            floor = ground[inside > 0.5].mean() - press * (1 - arch) if (inside > 0.5).any() else 0.0
            pushed = np.exp(-((shape - 1.32) / 0.17) ** 2) * press * 0.42
            self.height[at] = ground * (1 - inside) + (floor + ground * 0.12 - nails * press) * inside + pushed
            self.rough[at] -= 0.16 * inside

    def stones(self, count, small, large, tints, sink=0.35, faces=9, flat=0.7):
        """Angular stones: the lowest of a few tilted planes, so every stone has facets and sharp edges."""
        sizes = np.sort(small * (large / small) ** self.rng.power(0.55, count))  # small ones first, large ones on top
        for size in sizes:
            at, x, y = self.patch(size * 1.5)
            top = np.full(x.shape, size * flat)
            for k in range(faces):
                a = (k + self.rng.uniform(-0.35, 0.35)) * 2 * np.pi / faces
                steep = self.rng.uniform(0.7, 3.0)
                top = np.minimum(top, (size * self.rng.uniform(0.7, 1.05) - x * np.cos(a) - y * np.sin(a)) * steep)
            tilt = self.rng.uniform(-0.18, 0.18, 2)
            top += x * tilt[0] + y * tilt[1] - size * sink
            self.lay(at, top, tints[self.rng.integers(len(tints))], 0.80)

    def slabs(self, count, length, width, thick, tints, rough, ragged=0.0):
        """Bricks and splinters: flat bars with broken ends."""
        for _ in range(count):
            long, wide = self.rng.uniform(*length) / 2, self.rng.uniform(*width) / 2
            at, x, y = self.patch(long * 1.25 + wide)
            ends = long * (1 + ragged * np.sin(y / wide * self.rng.uniform(2, 5) + self.rng.uniform(0, 6)))
            edge = np.minimum(ends - np.abs(x), (wide - np.abs(y)))
            top = np.minimum(edge * 4.0, self.rng.uniform(*thick)) + x * self.rng.uniform(-0.12, 0.12)
            top = np.where(edge > 0, top - 0.004, -1.0)
            self.lay(at, top, tints[self.rng.integers(len(tints))], rough)

    def lay(self, at, top, tint, rough):
        ground = blur_cache(self)[at]
        shows = smooth(-0.001, 0.001, ground + top - self.height[at])
        self.height[at] = np.maximum(self.height[at], ground + top)
        shade = np.asarray(tint) * self.rng.uniform(0.78, 1.18)
        self.tint[at] = self.tint[at] * (1 - shows[..., None]) + shade * shows[..., None]
        self.rough[at] = self.rough[at] * (1 - shows) + rough * shows

    def grass(self, count, length, lift, tints):
        """Flattened dead blades, drawn as rows of dots."""
        steps, rng = 110, self.rng
        t = np.linspace(0, 1, steps)[None, :]
        lean = noise(rng, 1, 4)  # neighbours lie the same way
        for part in range(4):  # later layers lie on top
            n = count // 4
            x, y = rng.uniform(0, N, (n, 1)), rng.uniform(0, N, (n, 1))
            a = lean[y.astype(int) % N, x.astype(int) % N] * 1.1 + rng.normal(0, 0.55, (n, 1))
            long, bend = rng.uniform(*length, (n, 1)) / PX, rng.normal(0, 0.9, (n, 1))
            px, py = x + np.cos(a + bend * t) * long * t, y + np.sin(a + bend * t) * long * t
            tint = np.asarray(tints)[rng.integers(len(tints), size=n)] * rng.uniform(0.65, 1.25, (n, 1))
            top = (part * 0.35 + rng.uniform(0.4, 1.0, (n, 1))) * lift * np.sin(np.pi * (0.12 + 0.8 * t))
            for off in (-1, 0, 1):
                ix = np.round(px - np.sin(a) * off).astype(int) % N
                iy = np.round(py + np.cos(a) * off).astype(int) % N
                h = top - abs(off) * 0.0012
                np.maximum.at(self.height, (iy, ix), h)
                mine = self.height[iy, ix] <= h + 1e-9
                self.tint[iy[mine], ix[mine]] = np.repeat(tint[:, None, :], steps, 1)[mine]

    def finish(self, name, contrast=1.0):
        h = self.height
        hollow = sum(np.clip(blur(h, r) - h, 0, None) / r for r in (0.012, 0.04, 0.12))
        shade = np.exp(-1.5 * hollow)
        raised = np.clip((h - blur(h, 0.05)) / 0.012, -1, 1)
        colour = self.tint * (shade * (1 + 0.10 * raised * contrast))[..., None]
        colour *= 0.42 / colour.mean()  # the game multiplies this by the battlefield's own mud colours
        low, high = np.percentile(h, (0.5, 99.5))
        level = 0.1 + 0.9 * np.clip((h - low) / (high - low), 0, 1)
        slope_x = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) / (2 * PX)
        slope_z = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) / (2 * PX)
        size = np.sqrt(slope_x ** 2 + slope_z ** 2 + 1)
        srgb = np.where(colour <= 0.0031308, colour * 12.92, 1.055 * np.clip(colour, 1e-6, 1) ** (1 / 2.4) - 0.055)
        save(f"ground_{name}_colour", np.dstack([np.clip(srgb, 0, 1), level]))
        save(f"ground_{name}_normal", np.dstack([0.5 - 0.5 * slope_x / size, 0.5 - 0.5 * slope_z / size,
                                                 np.clip(self.rough, 0.05, 1), np.ones((N, N))]))
        print("INFO", name, "height", round((high - low) * 100, 1), "cm")


def blur_cache(tile):
    """The soft ground that things lie on; taken once, before the first object."""
    if not hasattr(tile, "soft"):
        tile.soft = blur(tile.height, 0.03)
    return tile.soft


def save(name, rgba):
    image = bpy.data.images.new(name, N, N, alpha=True)
    image.colorspace_settings.name = "Non-Color"
    image.alpha_mode = "CHANNEL_PACKED"
    image.pixels.foreach_set(rgba[::-1].astype(np.float32).ravel())  # Blender's first row is the bottom
    image.filepath_raw = os.path.join(work, name + ".png")
    image.file_format = "PNG"
    image.save()


STONE = [(0.95, 0.93, 0.88), (0.75, 0.74, 0.72), (1.15, 1.10, 1.00), (0.62, 0.60, 0.58)]
BRICK = [(1.10, 0.62, 0.48), (0.88, 0.50, 0.40), (1.05, 0.76, 0.64)]
WOOD = [(1.05, 0.85, 0.62), (0.70, 0.58, 0.45)]
STRAW = [(1.30, 1.12, 0.72), (1.05, 0.90, 0.58), (0.85, 0.78, 0.50), (1.45, 1.30, 0.92), (0.62, 0.52, 0.36)]


def soil(tile, amount, waves=(2, 9)):
    rng = tile.rng
    tile.height += amount * 0.55 * noise(rng, *waves, 1.4) + amount * 0.22 * noise(rng, 10, 60, 1.2)
    tile.height += 0.0010 * noise(rng, 80, 700, 0.4)
    tone = 1 + 0.10 * noise(rng, 2, 14) + 0.07 * noise(rng, 40, 600, 0.3)
    warm = 0.018 * noise(rng, 2, 10)
    tile.tint *= np.clip(np.dstack([tone + warm, tone, tone - warm]), 0.4, 1.7) * (1.04, 0.99, 0.93)


def mud():
    t = Tile(11)
    soil(t, 0.020)
    t.height += 0.014 * (1 - np.abs(noise(t.rng, 5, 26, 1.0))).clip(-1, 1)  # kneaded ridges
    t.boot_prints(46, 0.030)
    t.stones(2600, 0.005, 0.050, [(0.95, 0.94, 0.92), (1.05, 1.0, 0.95)], sink=0.30, faces=7, flat=0.6)  # clods
    t.height = blur(t.height, 0.0018)
    t.rough -= 0.22 * smooth(0.2, -1.2, (t.height - blur(t.height, 0.2)) / 0.012)
    t.finish("mud")


def trampled():
    t = Tile(23)
    soil(t, 0.008)
    t.boot_prints(64, 0.010)
    t.stones(2600, 0.003, 0.020, STONE, sink=0.35, faces=7)
    t.slabs(90, (0.05, 0.22), (0.004, 0.012), (0.003, 0.007), WOOD, 0.9, 0.05)
    t.grass(900, (0.05, 0.16), 0.004, STRAW)
    t.finish("trampled")


def rubble():
    t = Tile(37)
    soil(t, 0.018)
    t.stones(5200, 0.004, 0.030, STONE, faces=7)
    t.slabs(46, (0.09, 0.22), (0.09, 0.115), (0.03, 0.055), BRICK, 0.85, 0.12)
    t.stones(330, 0.03, 0.125, STONE + BRICK[:1], sink=0.30)
    t.slabs(70, (0.12, 0.55), (0.012, 0.05), (0.008, 0.02), WOOD, 0.9, 0.08)
    t.finish("rubble")


def grass():
    t = Tile(53)
    soil(t, 0.012)
    t.height -= t.height.max()
    t.grass(52000, (0.08, 0.30), 0.020, STRAW)
    t.finish("grass", 1.6)


if __name__ == "__main__":
    for build in (mud, trampled, rubble, grass):
        build()
