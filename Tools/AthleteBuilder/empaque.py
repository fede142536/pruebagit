"""Empaca islas de UV en el cuadrado 0–1: gira cada una a su caja más chica y las acomoda por línea de horizonte, con la mayor escala que entre."""

import numpy as np


def islands(faces_uv, ids):
    """Etiqueta de isla por cara: caras que comparten vértice y UV. ids: (F,4) vértices o -1; faces_uv: (F,4,2)."""
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components

    F = len(ids)
    ok = ids >= 0
    fi = np.repeat(np.arange(F)[:, None], 4, 1)[ok]
    k = np.c_[ids[ok], np.round(faces_uv[ok] * 1e5).astype(int)]
    _, inv = np.unique(k, axis=0, return_inverse=True)
    inv = inv.ravel()
    n = inv.max() + 1
    g = coo_matrix((np.ones(len(fi)), (fi, inv + F)), shape=(F + n, F + n))
    return np.unique(connected_components(g, directed=False)[1][:F], return_inverse=True)[1]


def fit(sizes, order, s, gap, span=1.0):
    sky = [(0.0, 0.0, span)]
    pos = {}  # tramos (x, alto, ancho)
    for i in order:
        w, h = sizes[i] * s + gap
        best = None
        for k in range(len(sky)):
            x = sky[k][0]
            if x + w > span + 1e-9:
                break
            y = max(t[1] for t in sky if t[0] < x + w - 1e-9 and t[0] + t[2] > x + 1e-9)
            if y + h <= span + 1e-9 and (best is None or (y + h, x) < best[:2]):
                best = (y + h, x, y)
        if best is None:
            return None
        top, x, y = best
        pos[i] = (x, y)
        new = []
        for a, hh, ww in sky:
            if a + ww <= x + 1e-9 or a >= x + w - 1e-9:
                new.append((a, hh, ww))
                continue
            if a < x - 1e-9:
                new.append((a, hh, x - a))
            if a + ww > x + w + 1e-9:
                new.append((x + w, hh, a + ww - x - w))
        new.append((x, top, w))
        sky = sorted(new)
    return pos


def pack(faces_uv, ids, gap=0.010, span=1.0):
    """Devuelve las UV empacadas dentro de [0, span]²."""
    isl = islands(faces_uv, ids)
    n = isl.max() + 1
    ok = ids >= 0
    own = np.repeat(isl[:, None], 4, 1)
    out = faces_uv.copy()
    size = np.zeros((n, 2))
    turn, low = [], []
    for i in range(n):
        p = faces_uv[(own == i) & ok]
        best = None
        for a in np.radians(np.arange(0, 90, 2.0)):
            R = np.array([[np.cos(a), -np.sin(a)], [np.sin(a), np.cos(a)]])
            q = p @ R.T
            d = np.ptp(q, 0)
            if best is None or d.prod() < best[0] - 1e-12:
                best = (d.prod(), R, q.min(0), d)
        R, lo, d = best[1:]
        if d[0] > d[1]:
            R = np.array([[0, -1], [1, 0]]) @ R
            q = p @ R.T
            lo, d = q.min(0), np.ptp(q, 0)
        turn.append(R)
        low.append(lo)
        size[i] = d
    big = size.max(1) > 0.02 * size.max()
    a, b, sol = 0.0, 20.0, None
    for order in (np.argsort(-size[:, 1]), np.argsort(-size.prod(1))):
        lo, hi = a, b
        for _ in range(26):
            m = (lo + hi) / 2
            r = fit(size, order, m, gap, span)
            if r is not None:
                lo = m
                sol = (m, r) if sol is None or m > sol[0] else sol
            else:
                hi = m
    s, pos = sol
    for i in range(n):
        k = (own == i) & ok
        out[k] = (faces_uv[k] @ turn[i].T - low[i]) * s + np.array(pos[i]) + gap / 2
    return out, isl, s
