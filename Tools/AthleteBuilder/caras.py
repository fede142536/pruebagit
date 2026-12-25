"""caras.py: doce caras inventadas (combinaciones al azar de formas) sobre la misma malla. Guarda caras.npz: posiciones por cara en la pose del juego."""

import sys, time
import numpy as np, mh, pose
from ropa import KW, LEGS

N = 18  # doce para pieles claras y trigueñas y seis para pieles oscuras
# Mezcla de formas de cráneo de la malla base por cara; las últimas seis van con pieles oscuras.
RACE = [
    (0.85, 0.05, 0.10),
    (0.70, 0.10, 0.20),
    (0.95, 0.0, 0.05),
    (0.60, 0.15, 0.25),
    (0.80, 0.20, 0.0),
    (0.55, 0.10, 0.35),
    (0.75, 0.0, 0.25),
    (0.65, 0.30, 0.05),
    (0.90, 0.05, 0.05),
    (0.65, 0.05, 0.30),
    (0.75, 0.15, 0.10),
    (0.85, 0.0, 0.15),
    (0.15, 0.80, 0.05),
    (0.05, 0.90, 0.05),
    (0.25, 0.70, 0.05),
    (0.10, 0.80, 0.10),
    (0.20, 0.75, 0.05),
    (0.0, 0.95, 0.05),
]
# Rasgos que varían: (carpeta/nombre sin sentido, sentidos, tope, ¿par izquierda-derecha?)
VARY = [
    ('head/head-scale-horiz', 'decr incr', 0.45, 0),
    ('head/head-scale-vert', 'decr incr', 0.35, 0),
    ('chin/chin-width', 'decr incr', 0.55, 0),
    ('chin/chin-height', 'decr incr', 0.5, 0),
    ('chin/chin-bones', 'decr incr', 0.7, 0),
    ('chin/chin-prominent', 'decr incr', 0.5, 0),
    ('nose/nose-scale-horiz', 'decr incr', 0.4, 0),
    ('nose/nose-scale-vert', 'decr incr', 0.45, 0),
    ('nose/nose-hump', 'decr incr', 0.55, 0),
    ('nose/nose-point', 'down up', 0.4, 0),
    ('nose/nose-width1', 'decr incr', 0.5, 0),
    ('nose/nose-volume', 'decr incr', 0.4, 0),
    ('nose/nose-curve', 'concave convex', 0.4, 0),
    ('mouth/mouth-scale-horiz', 'decr incr', 0.5, 0),
    ('mouth/mouth-lowerlip-volume', 'decr incr', 0.5, 0),
    ('mouth/mouth-upperlip-volume', 'decr incr', 0.5, 0),
    ('mouth/mouth-angles', 'down up', 0.3, 0),
    ('mouth/mouth-trans', 'down up', 0.25, 0),
    ('cheek/@cheek-bones', 'decr incr', 0.7, 1),
    ('cheek/@cheek-volume', 'decr incr', 0.55, 1),
    ('cheek/@cheek-inner', 'decr incr', 0.5, 1),
    ('eyes/@eye-scale', 'decr incr', 0.35, 1),
    ('eyes/@eye-height2', 'decr incr', 0.4, 1),
    ('eyes/@eye-corner2', 'down up', 0.45, 1),
    ('eyes/@eye-trans', 'in out', 0.35, 1),
    ('eyes/@eye-eyefold', 'down up', 0.5, 1),
    ('eyebrows/eyebrows-trans', 'down up', 0.55, 0),
    ('eyebrows/eyebrows-angle', 'down up', 0.5, 0),
    ('forehead/forehead-temple', 'decr incr', 0.6, 0),
    ('forehead/forehead-scale-vert', 'decr incr', 0.4, 0),
    ('ears/@ear-scale', 'decr incr', 0.4, 1),
    ('ears/@ear-wing', 'decr incr', 0.6, 1),
]
SHAPES = ['oval', 'rectangular', 'round', 'square', 'diamond', 'triangular', 'invertedtriangular']


def face(i, rng):
    """Formas de la cara i."""
    w = {}
    for path, dirs, top, pair in VARY:
        a = rng.normal(0, 0.55)
        k = min(1, abs(a)) * top
        d = dirs.split()[int(a > 0)]
        for s in ('lr' if pair else ' '):
            w[(path.replace('@', s + '-') + '-' + d)] = k
    for s in rng.choice(SHAPES, 2, replace=False):
        w[f'head/head-{s}'] = rng.uniform(0.1, 0.45)
    w['head/head-age-incr'] = rng.uniform(0.0, 0.35)
    w['head/head-fat-decr'] = rng.uniform(0.0, 0.5)
    w['chin/chin-jaw-drop-decr'] = 0.1
    for s in 'lr':
        w[f'eyes/{s}-eye-bag-decr'] = 0.4
    return w


def variants(seed=11):
    b = mh.Base()
    r = mh.Rig()
    names, W = WM = r.matrix(len(b.v))
    w = mh.macro(**KW)
    w.update(LEGS)
    v = mh.morph(b, w) / 10
    p, m = pose.posed(r, v, names, W)
    body = p[: mh.BODY]
    y0 = body[:, 1].min()
    s = pose.HEIGHT / (body[:, 1].max() - y0)
    bn = pose.bones(r, v, m)
    z0 = (bn[14][2] + bn[18][2]) / 2 + 0.035
    off = np.array([0, y0, z0])
    base = (p - off) * s
    anchor = (bn[5] - off) * s
    ss = lambda x, a, c: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (c - a), 0, 1))
    k = ss(base[:, 1], 1.555, 1.645)[:, None]
    out = []
    for i in range(N):
        rng = np.random.default_rng(seed + i * 7)
        q = mh.macro(**{**KW, 'race': RACE[i], 'weight': 0.40})
        q.update(face(i, rng))
        u = mh.morph(b, q) / 10
        h = r.head(u, 'head')
        g = (u - h) * s + anchor
        out.append(base * (1 - k) + g * k)
    return b, base, np.array(out)


if __name__ == '__main__':
    t = time.time()
    b, base, X = variants(int(sys.argv[1]) if len(sys.argv) > 1 else 11)
    np.savez('caras.npz', x=X, base=base)
    print('caras', X.shape, round(time.time() - t, 1))
