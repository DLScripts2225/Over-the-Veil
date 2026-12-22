"""Sculpts the campaign map's visible relief from the rules map: rivers of rain carve ridges and valleys into the ranges,
and coastlines get fine detail. Run: blender -b --python make_relief.py -- <folder with base.f32>
Reads and writes raw float32, 1536 x 1024. Rules (land, terrain kind, movement) never read the result."""
import sys, os, time
import numpy as np

W, H, CELL = 1536, 1024, 96.0 / 1536
folder = sys.argv[sys.argv.index("--") + 1]
base, coast, river, city, road = np.fromfile(os.path.join(folder, "base.f32"), np.float32).reshape(5, H, W).astype(np.float64)
rng = np.random.default_rng(1914)


def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)


def blur(a, sigma):
    """Gaussian blur, sigma in map units, edges repeated."""
    s = sigma / CELL
    r = max(1, int(3 * s))
    k = np.exp(-0.5 * (np.arange(-r, r + 1) / s) ** 2)
    k /= k.sum()
    n = 1 << int(np.ceil(np.log2(max(a.shape) + 4 * r)))
    for axis in (0, 1):
        pad = [(0, 0), (0, 0)]
        pad[axis] = (r, r)
        p = np.pad(a, pad, mode="edge")
        kf = np.fft.rfft(k, n)
        kf = kf[:, None] if axis == 0 else kf[None, :]
        out = np.fft.irfft(np.fft.rfft(p, n, axis=axis) * kf, n, axis=axis)
        a = np.take(out, np.arange(2 * r, 2 * r + a.shape[axis]), axis=axis)
    return a


def resize(a, h, w):
    """Smooth resampling of a grid of points spread evenly over the same rectangle."""
    y, x = np.linspace(0, a.shape[0] - 1, h), np.linspace(0, a.shape[1] - 1, w)
    y0, x0 = np.minimum(y.astype(int), a.shape[0] - 2), np.minimum(x.astype(int), a.shape[1] - 2)
    ty, tx = (y - y0)[:, None], (x - x0)[None, :]
    ty, tx = ty * ty * (3 - 2 * ty), tx * tx * (3 - 2 * tx)
    row = lambda r: a[r][:, x0] * (1 - tx) + a[r][:, x0 + 1] * tx
    return row(y0) * (1 - ty) + row(y0 + 1) * ty


def fbm(size, octaves, gain=0.5):
    """Noise in -1..1; size = width of the largest blobs in map units."""
    total, amp, norm = np.zeros((H, W)), 1.0, 0.0
    for _ in range(octaves):
        grid = rng.uniform(-1, 1, (int(64 / size) + 2, int(96 / size) + 2))
        total += amp * resize(grid, H, W)
        norm += amp
        amp *= gain
        size *= 0.5
    return total / norm


# Coast: the rules' outline, smoothed off its grid, with bays and headlands too small to matter to anyone but the eye.
near_city = smooth(0.1, 0.9, city)
sd = blur(coast, 0.12) + near_city * (0.30 * fbm(1.6, 5, 0.6))
sd = np.where(city < 0.0, np.maximum(sd, np.minimum(coast, 0.3)), sd)

# Lowland: gentle ground every range drains onto. Railways and rivers run through passes and valleys.
floor = blur(np.minimum(base, 0.42), 0.6)
floor = blur(np.minimum(floor, 0.14 + 0.3 * river), 0.12)
ranges = blur(np.maximum(base - 0.40, 0), 0.45) / 1.15
massifs = np.clip(0.8 + 1.1 * fbm(2.6, 4, 0.65), 0.15, None)
quiet = smooth(0.0, 0.8, city) * (0.25 + 0.75 * smooth(0.15, 1.1, road)) * smooth(0.1, 0.9, river) * smooth(0.05, 1.2, sd)
uplift = np.clip(ranges * massifs * quiet, 0, None)

ERODE, AREA_POWER, STEEPEST = 1.9, 0.45, 1.75
NEIGHBOURS = [(-1, -1), (-1, 0), (-1, 1), (0, -1), (0, 1), (1, -1), (1, 0), (1, 1)]


def erode(h, level_floor, up, cell, steps, dt):
    """Stream-power erosion: ground rises, water takes the steepest way down and cuts deeper the more of it there is."""
    gh, gw = h.shape
    active = up > 0.012
    active[[0, -1], :] = False
    active[:, [0, -1]] = False
    ids = np.flatnonzero(active)
    flat_h, flat_up = h.ravel().copy(), up.ravel()
    offsets = np.array([dy * gw + dx for dy, dx in NEIGHBOURS])
    reach = np.array([cell * (2 ** 0.5 if dy and dx else 1) for dy, dx in NEIGHBOURS])
    area = np.zeros(gh * gw)
    for step in range(steps):
        flat_h[ids] += dt * flat_up[ids] * (1 + 0.1 * rng.uniform(-1, 1, len(ids)))
        drop = (flat_h[ids][:, None] - flat_h[ids[:, None] + offsets]) / reach
        best = drop.argmax(1)
        into = np.where(drop[np.arange(len(ids)), best] > 0, ids + offsets[best], ids)
        order = np.argsort(flat_h[ids])
        src, dst, dist = ids[order].tolist(), into[order].tolist(), reach[best][order].tolist()
        water = np.full(gh * gw, cell * cell).tolist()
        for i in range(len(src) - 1, -1, -1):
            if dst[i] != src[i]:
                water[dst[i]] += water[src[i]]
        area = np.array(water)
        cut = (ERODE * dt * area[ids][order] ** AREA_POWER / reach[best][order]).tolist()
        z = flat_h.tolist()
        for i in range(len(src)):
            s, d = src[i], dst[i]
            if s == d:
                continue
            v = (z[s] + cut[i] * z[d]) / (1 + cut[i])
            top = z[d] + STEEPEST * dist[i]
            z[s] = v if v < top else top
        flat_h = np.array(z)
    return flat_h.reshape(gh, gw), area.reshape(gh, gw)


ground = None
for shrink, steps, dt in ((4, 220, 0.05), (2, 45, 0.03), (1, 14, 0.02)):
    start = time.time()
    h, w = H // shrink, W // shrink
    low, up = resize(floor, h, w), resize(uplift, h, w)
    ground = low + rng.uniform(0, 0.35, (h, w)) * (up > 0.012) if ground is None else np.maximum(resize(ground, h, w), low)
    ground, water = erode(ground, low, up, CELL * shrink, steps, dt)
    print(f"[relief] {w} x {h}: {time.time() - start:.0f} s, highest {ground.max():.2f}", flush=True)

# Bring the ranges back to about the height they had, soften single-cell spikes, and lay the towns flat again.
rise = np.maximum(ground - floor, 0)
rise *= 2.45 / np.quantile(rise[ranges > 0.8], 0.995)
rise = 0.55 * rise + 0.45 * blur(rise, CELL * 0.8)
relief = floor + rise + 0.02 * fbm(2.5, 4, 0.4) * smooth(0.3, 1, sd)
level = blur(floor, 0.5)
relief = level + (relief - level) * smooth(0.0, 0.55, city)
relief = np.maximum(relief, 0.09) * smooth(-0.02, 0.16, sd)
print(f"[relief] height {relief.min():.2f}..{relief.max():.2f}")

np.stack([relief, sd, np.log2(water / (CELL * CELL)) / 16]).astype(np.float32).tofile(os.path.join(folder, "relief.f32"))
print("[relief] wrote relief.f32")
