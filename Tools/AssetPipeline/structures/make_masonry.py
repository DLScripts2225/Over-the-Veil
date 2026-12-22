"""Six seamless building surfaces, 2 x 2 m: blender -b --python make_masonry.py -- <work folder> 1024 2

Uses the tools of ground/make_ground.py; u runs along the wall or the grain, v runs up.
"""
import os
import sys
import numpy as np

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "ground"))
import make_ground as g
from make_ground import N, PX, Tile, blur, noise, smooth

X, Y = np.meshgrid((np.arange(N) + 0.5) * PX, (np.arange(N) + 0.5) * PX)


def courses(tile, length, height, joint, proud, tints, wobble=0.004, chip=0.35, mortar=(0.92, 0.90, 0.84)):
    """Rows of blocks, every other row shifted by half a block, in uneven mortar."""
    rng = tile.rng
    x = X + wobble * noise(rng, 2, 9)
    y = Y + wobble * noise(rng, 2, 9)
    row = np.floor(y / height).astype(int)
    x = x + (row % 2) * length / 2
    rows, cols = round(g.METRES / height), round(g.METRES / length)
    col = np.floor(x / length).astype(int) % cols
    row %= rows
    u, v = x % length, y % height
    edge = np.minimum(np.minimum(u, length - u), np.minimum(v, height - v)) - joint / 2
    edge += 0.0022 * noise(rng, 30, 140, 0.6)
    pick = lambda low, high: rng.uniform(low, high, (rows, cols))[row, col]
    lift = pick(0.55, 1.1) * proud + (u / length - 0.5) * pick(-1, 1) * proud * 0.5 + (v / height - 0.5) * pick(-1, 1) * proud * 0.6
    broken = np.where(pick(0, 1) < chip, 0.7 * proud * np.clip(noise(rng, 30, 150, 0.7) - 0.4, 0, 2), 0.0)
    block = smooth(0.0, 0.007, edge)
    face = lift - broken + 0.0007 * noise(rng, 60, 400, 0.3)
    bed = 0.0016 * noise(rng, 30, 300, 0.4)
    tile.height += face * block + bed * (1 - block)
    colour = np.asarray(tints)[rng.integers(len(tints), size=(rows, cols))][row, col] * pick(0.78, 1.15)[..., None]
    tile.tint[:] = colour * block[..., None] + np.asarray(mortar) * (1 - block)[..., None]
    tile.rough += -0.06 * block


def weather(tile, dark=0.30, streak=0.10):
    """Soot, damp and runs of rain."""
    rng = tile.rng
    stain = smooth(-0.3, 1.6, noise(rng, 1, 9))
    runs = np.clip(noise(rng, 8, 90, 0.5).mean(0, keepdims=True) * 9 + 0.8 * noise(rng, 2, 8), 0, 2) / 2
    tile.tint *= (1 - dark * stain - streak * runs)[..., None]
    tile.tint *= (1 + 0.07 * noise(rng, 50, 500, 0.3))[..., None]


def brick():
    t = Tile(101)
    courses(t, 0.25, 2 / 28, 0.012, 0.006, [(1.15, 0.52, 0.36), (0.92, 0.40, 0.28), (1.25, 0.66, 0.46), (0.70, 0.34, 0.27), (1.05, 0.48, 0.30)])
    weather(t)
    t.finish("brick")


def stone():
    t = Tile(113)
    courses(t, 0.5, 0.25, 0.014, 0.011, [(1.05, 0.98, 0.84), (0.92, 0.86, 0.74), (1.12, 1.04, 0.88), (0.80, 0.77, 0.70)], wobble=0.008, chip=0.6)
    t.height += 0.0022 * noise(t.rng, 10, 70)
    weather(t, 0.32, 0.14)
    t.finish("stone")


def tiles():
    t = Tile(127)
    courses(t, 0.2, 2 / 14, 0.006, 0.004, [(1.10, 0.55, 0.40), (0.85, 0.42, 0.33), (0.72, 0.42, 0.36), (1.0, 0.62, 0.48)], chip=0.3, mortar=(0.25, 0.23, 0.22))
    t.height += 0.016 * (1 - (Y % (2 / 14)) / (2 / 14))  # each row lies on the one below
    weather(t, 0.45)
    t.finish("tiles")


def concrete():
    """Cast between rough boards: the boards' edges, grain and nail heads, then pits and stains."""
    t = Tile(139)
    rng, boards = t.rng, 10
    wide = g.METRES / boards
    y = Y + 0.003 * noise(rng, 1, 6)
    row = np.floor(y / wide).astype(int) % boards
    v = y % wide
    step = rng.uniform(-0.0045, 0.0045, boards)[row]
    seam = np.exp(-(np.minimum(v, wide - v) / 0.004) ** 2) * 0.004
    grain = np.fft.irfft2(np.fft.rfft2(noise(rng, 20, 420, 0.3)) * np.exp(-(np.fft.rfftfreq(N)[None, :] * N / 9) ** 2), (N, N))
    t.height += step + seam + 0.0011 * grain / grain.std() + 0.0012 * noise(rng, 4, 30)
    pits = np.clip(noise(rng, 45, 130, 0.2) - 1.9, 0, 1)
    t.height -= 0.007 * pits
    tone = rng.uniform(0.90, 1.08, boards)[row] + 0.05 * grain / grain.std()
    t.tint[:] = np.asarray((1.0, 0.975, 0.91)) * tone[..., None]
    weather(t, 0.34, 0.16)
    rust = np.clip(noise(rng, 3, 26) - 1.6, 0, 1)
    t.tint *= 1 - rust[..., None] * np.asarray((0.15, 0.40, 0.55))
    t.finish("concrete")


def timber():
    t = Tile(151)
    rng = t.rng
    along = lambda low, high, stretch: np.fft.irfft2(np.fft.rfft2(noise(rng, low, high, 0.4)) * np.exp(-(np.fft.rfftfreq(N)[None, :] * N / stretch) ** 2), (N, N))
    grain, crack = along(6, 300, 4), along(20, 160, 3)
    grain, crack = grain / grain.std(), np.clip(crack / crack.std() - 1.7, 0, 1)
    t.height += 0.0016 * grain - 0.010 * crack
    t.tint[:] = np.asarray((1.12, 0.95, 0.74)) * (1 + 0.16 * grain - 0.5 * crack)[..., None]
    weather(t, 0.35, 0.0)
    t.finish("timber")


def core():
    """Freshly broken wall or concrete: stones set in mortar."""
    t = Tile(163)
    t.height += 0.010 * noise(t.rng, 3, 20) + 0.002 * noise(t.rng, 60, 400, 0.4)
    t.stones(2600, 0.006, 0.035, g.STONE, sink=0.45, faces=7)
    t.stones(150, 0.03, 0.06, g.STONE, sink=0.5)
    t.tint *= (1.05, 1.0, 0.92)
    t.finish("core")


if __name__ == "__main__":
    for build in (brick, stone, tiles, concrete, timber, core):
        build()
