"""pelo.py: mosaicos de pelo de 512×512 (relieve en RG y sombra entre mechones en B). 0 = lacio, mechones cortos y desparejos; 1 = rizado. Cada uno cubre media cabeza: del frente a la nuca a lo ancho y del remolino al nacimiento a lo alto; la otra mitad es su espejo."""

import numpy as np
from scipy.ndimage import gaussian_filter, map_coordinates

M = 8
W, H = 512 - 2 * M, 512 - 2 * M
blur = lambda a, s: gaussian_filter(a, s, mode='wrap')
unit = lambda a: (a - a.mean()) / a.std()


def strands(rng, length, wave, across):
    """Ruido arrastrado a lo largo de un campo de direcciones (convolución de línea): pelos de cierto largo que se abren y se cierran."""
    noise = blur(rng.random((H, W)), (0.45, across))
    bend = unit(blur(rng.random((H, W)), (44, 26))) * wave
    y, x = np.mgrid[:H, :W].astype(float)
    out = np.zeros((H, W))
    w = 0.0
    at = lambda a, py, px: map_coordinates(a, [py % H, px % W], order=1, mode='grid-wrap')
    for sign in (1, -1):
        px, py = x.copy(), y.copy()
        for k in range(length):
            g = np.exp(-((k / (0.55 * length)) ** 2))
            out += g * at(noise, py, px)
            w += g
            a = at(bend, py, px)
            px += sign * np.sin(a)
            py += sign * np.cos(a)
    return unit(out / w)


def tile(kind, seed):
    rng = np.random.default_rng(seed)
    if kind == 0:  # mechones: matas anchas con pelos finos encima
        h = 2.4 * np.tanh(strands(rng, 74, 0.34, 5.2) * 0.9) + 0.9 * strands(rng, 56, 0.36, 2.2) + 0.6 * strands(rng, 50, 0.28, 0.9)
        k = 0.62
    else:  # rulos: resortes chicos, cada uno con su giro y su altura
        n = 1500
        y, x = np.mgrid[:H, :W]
        h = np.full((H, W), -2.0)
        for cx, cy, r, p, sg, z in zip(rng.random(n) * W, rng.random(n) * H, rng.uniform(9, 19, n), rng.uniform(0, 6.28, n), rng.choice([-1, 1], n), rng.uniform(-0.9, 0.5, n)):
            m = int(r) + 1
            iy, ix = np.mgrid[int(cy) - m : int(cy) + m + 2, int(cx) - m : int(cx) + m + 2]
            dx, dy = ix - cx, iy - cy
            d = np.hypot(dx, dy)
            q = d < r
            iy, ix = iy[q] % H, ix[q] % W
            h[iy, ix] = np.maximum(h[iy, ix], (2.2 * np.sqrt(1 - (d[q] / r) ** 2) + 0.50 * np.sin(d[q] * 0.78 + sg * np.arctan2(dy[q], dx[q]) + p) + z))
        h = blur(h, 0.75) + 0.22 * strands(rng, 9, 1.4, 0.8)
        k = 0.52
    h = blur(h, 0.5)
    gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) / 2
    gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) / 2
    q = 1 / np.sqrt(1 + (gx * k) ** 2 + (gy * k) ** 2)
    low = unit(h - blur(h, 6))
    occ = np.clip(0.74 + 0.20 * low, 0.25, 1)
    pad = lambda a: np.pad(a, M, mode='wrap')
    return np.stack([pad(-gx * k * q), pad(-gy * k * q), pad(occ)], -1)


def cached(kind):
    """El mosaico, guardado entre corridas mientras este archivo no cambie."""
    import hashlib, os

    at = f'pelo-{kind}-{hashlib.sha1(open(__file__, "rb").read()).hexdigest()[:10]}.npy'
    if not os.path.exists(at):
        np.save(at, tile(kind, 5 + kind))
    return np.load(at)
