"""Puente con el simulador de tela (tela.c)."""

import ctypes, os, numpy as np

_l = ctypes.CDLL(os.path.abspath(os.environ.get('TELA_SO', 'libtela.so')))
D = ctypes.POINTER(ctypes.c_double)
I = ctypes.POINTER(ctypes.c_int)
_d = lambda a: a.ctypes.data_as(D)
_i = lambda a: a.ctypes.data_as(I)


def tris(faces):
    out = []
    for f in faces:
        for k in range(1, len(f) - 1):
            out.append((f[0], f[k], f[k + 1]))
    return np.array(out, np.int32)


def links(faces, nv):
    """Aristas, diagonales de cada cara y pares opuestos (doblez) de una malla de cuadriláteros."""
    ed, di, nb = set(), set(), [set() for _ in range(nv)]
    fv = [set() for _ in range(nv)]
    for f in faces:
        n = len(f)
        for i in range(n):
            a, b = f[i], f[(i + 1) % n]
            ed.add((min(a, b), max(a, b)))
            nb[a].add(b)
            nb[b].add(a)
            fv[a].update(f)
        if n == 4:
            di.add((min(f[0], f[2]), max(f[0], f[2])))
            di.add((min(f[1], f[3]), max(f[1], f[3])))
    be = set()
    for v in range(nv):
        l = sorted(nb[v])
        for i, a in enumerate(l):
            for b in l[i + 1 :]:
                if b not in fv[a] and (min(a, b), max(a, b)) not in ed:
                    be.add((min(a, b), max(a, b)))
    return np.array(sorted(ed), np.int32), np.array(sorted(di), np.int32), np.array(sorted(be), np.int32)


def drop(
    x,
    faces,
    bodyA,
    bodyB,
    bfaces,
    rest=None,
    free=None,
    along=None,
    wide=1.0,
    tall=1.0,
    hem=None,
    frames=60,
    substeps=20,
    move=30,
    stretch=1e-8,
    compress=2e-5,
    shear=4e-6,
    bend=2e-3,
    scale=1.0,
    thick=0.003,
    mu=0.6,
    gravity=9.8,
    damp=0.004,
    reach=0.03,
    selfd=0.0,
    threads=4,
    gain=None,
):
    """Deja caer la tela. rest: forma que define los largos; scale: cuánto más grande que esa forma; gain: factor de largo por vértice."""
    nv = len(x)
    e, d, b = links(faces, nv)
    r = x if rest is None else rest
    L = lambda p: np.linalg.norm(r[p[:, 0]] - r[p[:, 1]], axis=1) * (scale if gain is None else (gain[p[:, 0]] + gain[p[:, 1]]) / 2 * scale)
    E = np.ascontiguousarray(np.concatenate([e, d, b]).astype(np.int32))
    l0 = np.concatenate([L(e), L(d), L(b)])
    if along is not None:  # más tela a lo ancho (perpendicular a la caída) que a lo largo
        q = r[E[:, 0]] - r[E[:, 1]]
        q /= np.maximum(np.linalg.norm(q, axis=1, keepdims=True), 1e-12)
        a = along[E[:, 0]] + along[E[:, 1]]
        a /= np.maximum(np.linalg.norm(a, axis=1, keepdims=True), 1e-12)
        c2 = (q * a).sum(1) ** 2
        w2 = wide if np.isscalar(wide) else (wide[E[:, 0]] + wide[E[:, 1]]) / 2
        l0 = l0 * np.sqrt(tall**2 * c2 + w2**2 * (1 - c2))
    cs = np.concatenate([np.full(len(e), stretch), np.full(len(d), shear), np.full(len(b), 1e6)])
    cc = np.concatenate([np.full(len(e), compress), np.full(len(d), compress * 2), np.full(len(b), bend)])
    if hem is not None:  # el dobladillo (tela doble) no se arruga
        h = np.minimum(hem[E[:, 0]], hem[E[:, 1]])
        cc = np.exp(np.log(cc) * (1 - h) + np.log(2e-7) * h)
    X = np.ascontiguousarray(x.astype(float).copy())
    w = np.ones(nv) if free is None else np.ascontiguousarray(free.astype(float))
    T = np.ascontiguousarray(tris(bfaces))
    A = np.ascontiguousarray(bodyA.astype(float))
    B = np.ascontiguousarray(bodyB.astype(float))
    c = ctypes.c_double
    _l.simular(
        nv,
        _d(X),
        _d(w),
        len(E),
        _i(E),
        _d(l0),
        _d(cs),
        _d(cc),
        len(A),
        _d(A),
        _d(B),
        len(T),
        _i(T),
        frames,
        substeps,
        move,
        c(thick),
        c(mu),
        c(gravity),
        c(damp),
        c(reach),
        c(selfd),
        threads,
    )
    return X


def paint(uv, attr, W, H):
    """uv: (T,3,2); attr: (T,3,K). Devuelve imagen (H,W,K) y máscara; fila 0 abajo."""
    uv = np.ascontiguousarray(uv.astype(float))
    attr = np.ascontiguousarray(attr.astype(float))
    k = attr.shape[2]
    out = np.zeros((H, W, k))
    m = np.zeros((H, W), np.uint8)
    _l.pintar(len(uv), _d(uv), _d(attr), k, W, H, _d(out), m.ctypes.data_as(ctypes.POINTER(ctypes.c_ubyte)))
    return out, m > 0
