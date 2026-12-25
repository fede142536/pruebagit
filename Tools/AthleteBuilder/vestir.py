"""vestir.py <short|pantalon|camiseta|manga|saco> [niveles]: simula una prenda y la guarda en ropa-<nombre>.npz."""

import sys, time
import numpy as np, tela, mh, prendas, ropa

name = sys.argv[1]
levels = int(sys.argv[2]) if len(sys.argv) > 2 else 2
t = time.time()
c = np.load('cuerpo.npz')
b = mh.Base()
F = [list(f) for f in b.faces('body')]
ropa.clear()
rest, wide = c['rest'][: mh.BODY], c['wide'][: mh.BODY]
bones, bw, arm = c['bones'], c['bw'], c['arm']
pad = lambda f: np.array([list(q) if len(q) == 4 else list(q) + [-1] for q in f])
unpad = lambda f: [[int(i) for i in q if i >= 0] for q in f]
fine = dict(stretch=1e-9, compress=1e-3, shear=1e-5, bend=4e-3, gravity=2.5, substeps=26, threads=2)
if name in ('short', 'pantalon'):
    k = dict(hem=0.612, flare=1.42, ease=0.010) if name == 'short' else dict(hem=0.085, flare=1.34, ease=0.012)
    v, f = prendas.shorts(b, c['rest'], bones, dict(arm=arm), levels=levels, **k)
    al = np.zeros_like(v)
    al[:, 1] = 1
    free = np.where(v[:, 1] > v[:, 1].max() - 0.02, 0.0, 1.0)
    w = 1 + (0.08 if name == 'short' else 0.06) * np.clip((0.99 - v[:, 1]) / 0.1, 0, 1)
    x = tela.drop(v, f, rest, rest, F, along=al, wide=w, tall=1.0 if name == 'short' else 1.02, hem=prendas.rim(v, f, 0.014), free=free, frames=45, move=0, **fine)
    sl = np.zeros(len(v))
else:
    long = name in ('manga', 'saco')
    if name == 'saco':  # más largo y entallado
        v, f, sl = prendas.shirt(b, c['wide'], bw, arm, levels=levels, long=True, cuff=1.20, hem=0.775, chest=0.020, waist=0.026, hip=0.030)
    else:
        v, f, sl = prendas.shirt(b, c['wide'], bw, arm, levels=levels, long=long, cuff=1.22 if not long else 1.30, hem=0.872)
    al = np.where((sl > 0.5)[:, None], 0, np.array([0, 1.0, 0]))
    for s0 in (6, 9):
        m = (sl > 0.5) & ((v[:, 0] > 0) == (bw[s0][0] > 0))
        a = bw[s0 + 1] - bw[s0]
        al[m] = a / np.linalg.norm(a)
    w = np.where(sl > 0.5, 1.05, 1 + 0.10 * np.clip((1.42 - v[:, 1]) / 0.16, 0, 1))
    z = np.load('ropa-short.npz' if not long else 'ropa-pantalon.npz')
    u, g = z['v'], unpad(z['f'])
    keep = u[:, 1] > 0.80
    g = [q for q in g if all(keep[i] for i in q)]  # choca también con lo que lleva abajo
    A = np.r_[wide, u]
    B = np.r_[rest, u]
    G = F + [[i + len(rest) for i in q] for q in g]
    x = tela.drop(v, f, A, B, G, along=al, wide=w, tall=1.015 if long else 1.0, hem=prendas.rim(v, f, 0.016), frames=60, move=25, reach=0.035, **fine)
print(name, len(v), 'vértices', round(time.time() - t, 1), 's', x.min(0).round(3), x.max(0).round(3))
np.savez(f'ropa-{name}.npz', v=x, f=pad(f), flat=v, sl=sl)
