"""cabeza.py: malla liviana de la cabeza (12 caras), ojos, grilla del pelo y texturas (relieve + sombra, máscaras). Guarda cabeza.pkl y cabeza-*.png."""

import sys, time, pickle
import numpy as np, bpy, mh, tela, empaque
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from scipy.ndimage import distance_transform_edt, gaussian_filter
from scipy.interpolate import PchipInterpolator
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from ropa import zup, back

t0 = time.time()
SIZE = 512
ss = lambda x, a, b: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
b = mh.Base()
z = np.load('caras.npz')
X = z['x']
base = z['base']
MEAN = X.mean(0)
rig = mh.Rig()
names, W0 = rig.matrix(len(b.v))

# ---- Caras de la malla: cabeza y cuello; sin boca por dentro ni cuencas.
idx = [i for i, g in enumerate(b.g) if g == 'body' and base[b.f[i]][:, 1].min() > 1.50 and np.abs(base[b.f[i]][:, 0]).max() < 0.10]
ids = np.array([list(b.f[i]) + ([-1] if len(b.f[i]) == 3 else []) for i in idx])
uv = np.array([[b.vt[t] for t in b.ft[i]] + ([[0, 0]] if len(b.ft[i]) == 3 else []) for i in idx])
isl = empaque.islands(uv, ids)
cnt = [np.flatnonzero(isl == k) for k in range(isl.max() + 1)]
cen = lambda q: base[ids[q][ids[q] >= 0]].mean(0)
head = max(cnt, key=len)
neck = next(q for q in cnt if base[ids[q][ids[q] >= 0]][:, 1].min() < 1.51)
mouth = next(q for q in cnt if q is not head and q is not neck and abs(cen(q)[0]) < 0.002)
sock = [q for q in cnt if len(q) < 300 and abs(cen(q)[0]) > 0.02]
cut = lambda p: (p[..., 1] - 1.553) + np.where(p[..., 2] > -0.012, 0.74 * (p[..., 2] + 0.012), -0.02 * (p[..., 2] + 0.012))
neck = np.array([i for i in neck if cut(base[ids[i][ids[i] >= 0]]).max() > 0 and np.abs(base[ids[i][ids[i] >= 0]][:, 0]).max() < 0.088])
hset, mset = set(ids[head].ravel()) - {-1}, set(ids[mouth].ravel()) - {-1}
rim = {s: sorted(hset & (set(ids[q].ravel()) - {-1})) for s, q in (('L', max(sock, key=lambda q: cen(q)[0])), ('R', min(sock, key=lambda q: cen(q)[0])))}
# La boca se cierra: los dos bordes internos de los labios se juntan.
lip = np.array(sorted(hset & mset))
up = lip[
    base[lip][:, 1]
    >= np.interp(
        base[lip][:, 0],
        *(lambda q: (q[:, 0], q[:, 1]))(
            np.array(
                sorted(
                    [[x0, base[lip][np.abs(base[lip][:, 0] - x0) < 0.003][:, 1].mean()] for x0 in np.linspace(-0.026, 0.026, 27) if (np.abs(base[lip][:, 0] - x0) < 0.003).any()]
                )
            )
        )
    )
]


def close(v):
    v = v.copy()
    lo_ = np.setdiff1d(lip, up)
    o = v.copy()
    for A, B_ in ((up, lo_), (lo_, up)):
        for i in A:
            d = np.abs(o[B_][:, 0] - o[i, 0])
            w = np.exp(-((d / 0.0015) ** 2)) + 1e-9
            v[i, 1:] = (o[i, 1:] + (o[B_][:, 1:] * w[:, None]).sum(0) / w.sum()) / 2
    return v


loop = np.load('borde-cuello.npy')
la = np.degrees(np.arctan2(loop[:, 0], loop[:, 2] - 0.0))
lo_ = np.argsort(la)
la, ly = la[lo_], loop[lo_, 1]


def tuck(v):
    """La piel del cuello entra debajo de la camiseta: por debajo de su borde se acerca al eje."""
    v = v.copy()
    k = np.isin(np.arange(len(v)), np.unique(ids[neck]))
    p = v[k]
    c = p[:, 1] - np.interp(np.degrees(np.arctan2(p[:, 0], p[:, 2])), la, ly, period=360)
    q = (1 - ss(c, -0.002, 0.012))[:, None]
    ax = np.array([0, 0, -0.012])
    d = (p - ax) * [1, 0, 1]
    r = np.linalg.norm(d, axis=1, keepdims=True)
    v[k] = p - d / np.maximum(r, 1e-6) * (0.0085 * q + np.clip(-c - 0.002, 0, 0.03)[:, None] * 0.9)
    return v


X = np.array([tuck(close(v)) for v in X])
MEAN = X.mean(0)
K = np.r_[head, neck]
F = ids[K]
U0 = uv[K]
L0 = np.r_[np.zeros(len(head), int), np.ones(len(neck), int)]
# Nacimiento del pelo: altura según el ángulo alrededor de la cabeza (0 = frente, 180 = nuca). Por encima va siempre el pelo, así que esa piel no se dibuja.
HA = [0, 20, 34, 44, 52, 58, 62, 65, 79, 83, 90, 103, 108, 116, 130, 150, 180]
HY = [1.797, 1.799, 1.796, 1.784, 1.766, 1.748, 1.722, 1.690, 1.690, 1.722, 1.731, 1.729, 1.700, 1.674, 1.652, 1.641, 1.637]
hairline = lambda a: np.interp(a, HA, HY)
AR = 0.0745 * np.pi / 180


def azimuth(p):
    return np.degrees(np.arctan2(np.abs(p[..., 0]), p[..., 2] - 0.03))


def edge_distance(a, y, xs, ys):
    """Distancia con signo (m) a la curva ys(xs) en el plano desplegado; positiva por encima."""
    q = np.stack([a * AR, y], -1)
    P = np.stack([np.array(xs) * AR, np.array(ys)], -1)
    best = np.full(a.shape, 9.0)
    for i in range(len(P) - 1):
        d = P[i + 1] - P[i]
        w = np.clip(((q - P[i]) @ d) / (d @ d), 0, 1)
        best = np.minimum(best, np.linalg.norm(q - P[i] - w[..., None] * d, axis=-1))
    return np.where(y > np.interp(a, xs, ys), best, -best)


DH = edge_distance(azimuth(MEAN), MEAN[:, 1], HA, HY)
under = lambda q, m: DH[q[q >= 0]].min() < m
FULL = F
keep = np.array([under(q, 0.022) for q in F])
F, U0, L0 = F[keep], U0[keep], L0[keep]
g_ = coo_matrix((np.ones((F >= 0).sum()), (np.repeat(np.arange(len(F))[:, None], 4, 1)[F >= 0], F[F >= 0] + len(F))), shape=(len(F) + len(MEAN),) * 2)
cc = connected_components(g_, directed=False)[1][: len(F)]
keep = cc == np.bincount(cc).argmax()
print('caras sueltas quitadas', (~keep).sum())
F, U0, L0 = F[keep], U0[keep], L0[keep]

# UV: la isla de la cara queda como está y el cuello se despliega a continuación, con la costura en la nuca: así no hay corte en la mandíbula.
me = bpy.data.meshes.new('uv')
u_ = np.unique(F[F >= 0])
mp = -np.ones(len(MEAN), int)
mp[u_] = np.arange(len(u_))
me.from_pydata(zup(MEAN[u_]).tolist(), [], [[int(mp[i]) for i in q if i >= 0] for q in F])
me.update()
o = bpy.data.objects.new('uv', me)
bpy.context.scene.collection.objects.link(o)
bpy.context.view_layer.objects.active = o
o.select_set(True)
layer = me.uv_layers.new(name='uv')
size = [int((q >= 0).sum()) for q in F]
flat = np.concatenate([U0[i][:n] for i, n in enumerate(size)])
own = np.repeat(L0, size)
start = np.c_[flat[:, 1], -flat[:, 0]]
start[own == 1] = 0
layer.data.foreach_set('uv', start.ravel())
layer.pin_ensure()
layer.pin.foreach_set('value', own == 0)
P_ = MEAN[u_]
back_ = [bool(abs(P_[e.vertices[0]][0]) < 1e-4 and abs(P_[e.vertices[1]][0]) < 1e-4 and P_[e.vertices[0]][2] < 0.0) for e in me.edges]
me.edges.foreach_set('use_seam', back_)
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.unwrap(method='ANGLE_BASED', margin=0.0)
bpy.ops.object.mode_set(mode='OBJECT')
flat = np.empty(len(flat) * 2)
me.uv_layers[0].data.foreach_get('uv', flat)
flat = flat.reshape(-1, 2)
print('fijas movidas', np.abs(flat[own == 0] - start[own == 0]).max().round(5))
UV = np.zeros_like(U0)
at = np.r_[0, np.cumsum(size)]
for i, n in enumerate(size):
    UV[i, :n] = flat[at[i] : at[i] + n]
bpy.data.objects.remove(o)
real = F >= 0
lo, hi = UV[real].min(0), UV[real].max(0)
print('desplegado', lo.round(3), hi.round(3), 'cuello', UV[L0 == 1][real[L0 == 1]].min(0).round(3), UV[L0 == 1][real[L0 == 1]].max(0).round(3))
# La cara se agranda dentro de la textura y la nuca y el cuello se achican.
mid = UV[real][np.abs(MEAN[F[real]][:, 0]) < 1e-4][:, 0]
mid = np.median(mid)
half_ = max(mid - lo[0], hi[0] - mid)
gx = PchipInterpolator([-1, -0.60, -0.46, 0, 0.46, 0.60, 1], [-1, -0.80, -0.715, 0, 0.715, 0.80, 1])
gy = PchipInterpolator([0, 0.30, 0.45, 0.52, 0.72, 0.93, 1], [0, 0.17, 0.285, 0.375, 0.665, 0.955, 1])
UV = np.where(
    real[..., None], np.stack([0.5 + 0.4925 * gx(np.clip((UV[..., 0] - mid) / half_, -1, 1)), 0.0075 + 0.985 * gy(np.clip((UV[..., 1] - lo[1]) / (hi[1] - lo[1]), 0, 1))], -1), 0
)

T = np.concatenate([F[:, [0, 1, 2]], F[F[:, 3] >= 0][:, [0, 2, 3]]])
TU = np.concatenate([UV[:, [0, 1, 2]], UV[F[:, 3] >= 0][:, [0, 2, 3]]])
TL = np.concatenate([L0, L0[F[:, 3] >= 0]])


def smooth_normals(v, t):
    fn = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
    fl = fn / np.maximum(np.linalg.norm(fn, axis=1, keepdims=True), 1e-15)
    n = np.zeros_like(v)
    for k in range(3):
        a, c = v[t[:, (k + 1) % 3]] - v[t[:, k]], v[t[:, (k + 2) % 3]] - v[t[:, k]]
        g = np.arccos(np.clip((a * c).sum(1) / np.maximum(np.linalg.norm(a, axis=1) * np.linalg.norm(c, axis=1), 1e-15), -1, 1))
        np.add.at(n, t[:, k], fl * g[:, None])
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)


# ---- Reducción de media cabeza (borde en x = 0) y espejo. Se reduce con más cuero cabelludo del que se dibuja: así el borde que se come la reducción queda bajo el pelo.
WIDE = FULL[[under(q, 0.05) for q in FULL]]
WIDE = np.concatenate([WIDE[:, [0, 1, 2]], WIDE[WIDE[:, 3] >= 0][:, [0, 2, 3]]])


def half(n, detail):
    H = [q for q in WIDE if MEAN[q][:, 0].min() > -1e-4]
    H = np.array(H)
    u = np.unique(H)
    mp = -np.ones(len(MEAN), int)
    mp[u] = np.arange(len(u))
    m = bpy.data.meshes.new('h')
    m.from_pydata(zup(MEAN[u]).tolist(), [], mp[H].tolist())
    m.update()
    o = bpy.data.objects.new('h', m)
    bpy.context.scene.collection.objects.link(o)
    p = MEAN[u]
    d = lambda c, r: np.exp(-(((p - np.array(c)) / r) ** 2).sum(1))
    imp = np.clip(
        1.0 * d((0.033, 1.717, 0.122), (0.022, 0.016, 0.03))
        + 0.9 * d((0.0, 1.675, 0.145), (0.017, 0.016, 0.03))
        + 1.0 * d((0.0, 1.647, 0.135), (0.028, 0.013, 0.03))
        + 0.35 * d((0.0, 1.61, 0.125), (0.04, 0.02, 0.04)),
        0,
        1,
    )
    ear = (p[:, 0] > 0.068) & (np.abs(p[:, 1] - 1.70) < 0.032) & (np.abs(p[:, 2] - 0.027) < 0.02)
    imp[ear] = 0.45
    jaw = ss(p[:, 1], 1.525, 1.55) * (1 - ss(p[:, 1], 1.65, 1.68))
    imp = np.maximum(imp, 0.30 * jaw)
    g = o.vertex_groups.new(name='w')
    [g.add([i], float(1 - 0.92 * w), 'REPLACE') for i, w in enumerate(imp)]
    q = o.modifiers.new('d', 'DECIMATE')
    q.ratio = n / len(H)
    q.vertex_group = 'w'
    q.vertex_group_factor = detail
    q.use_collapse_triangulate = True
    bpy.context.view_layer.update()
    dg = o.evaluated_get(bpy.context.evaluated_depsgraph_get())
    e = dg.to_mesh()
    v = np.empty(len(e.vertices) * 3)
    e.vertices.foreach_get('co', v)
    v = back(v.reshape(-1, 3))
    f = np.array([list(x.vertices) for x in e.polygons])
    dg.to_mesh_clear()
    bpy.data.objects.remove(o)
    e_ = {}
    for q in f:
        for i, j in ((0, 1), (1, 2), (2, 0)):
            k = (min(q[i], q[j]), max(q[i], q[j]))
            e_[k] = e_.get(k, 0) + 1
    rim_ = np.zeros(len(v), bool)
    rim_[[i for k, c in e_.items() if c == 1 for i in k]] = True
    mid = (rim_ & (np.abs(v[:, 0]) < 3e-3)) | (np.abs(v[:, 0]) < 3e-4)
    print('en el eje', mid.sum(), 'corridos hasta', np.abs(v[mid, 0]).max().round(5))
    v[mid, 0] = 0
    r = v * [-1, 1, 1]
    mp = np.where(mid, np.arange(len(v)), len(v) + np.arange(len(v)))
    return np.r_[v, r], np.r_[f, mp[f][:, ::-1]]


SURF = {}
for sd in (1, -1):
    k = np.flatnonzero(MEAN[T].mean(1)[:, 0] * sd > 0)
    SURF[sd] = (k, BVHTree.FromPolygons(MEAN.tolist(), T[k].tolist()))
TF = np.concatenate([FULL[:, [0, 1, 2]], FULL[FULL[:, 3] >= 0][:, [0, 2, 3]]])
ALL = BVHTree.FromPolygons(MEAN.tolist(), TF.tolist())


def bary(p, tri, V=None):
    a, c, d = (MEAN if V is None else V)[tri]
    v0, v1, v2 = c - a, d - a, np.array(p) - a
    d00, d01, d11, d20, d21 = v0 @ v0, v0 @ v1, v1 @ v1, v2 @ v0, v2 @ v1
    q = d00 * d11 - d01 * d01
    if abs(q) < 1e-20:
        return np.array([1.0, 0, 0])
    y, w = (d11 * d20 - d01 * d21) / q, (d00 * d21 - d01 * d20) / q
    return np.array([1 - y - w, y, w])


def attach(p):
    """Cada punto, como combinación de tres vértices de la malla fina: así sigue a cualquier cara."""
    I, B = [], []
    for q in p:
        loc, _, i, _ = ALL.find_nearest(Vector(q))
        I.append(TF[i])
        B.append(bary(loc, TF[i]))
    return np.array(I), np.array(B)


follow = lambda I, B, V: (V[I] * B[..., None]).sum(1)


def mirror_of(v, t):
    """Los mismos triángulos del otro lado (half dejó cada punto y su espejo a la misma distancia en la lista)."""
    n = len(v) // 2
    return np.where(np.abs(v[t][..., 0]) < 1e-9, t, t + n)[:, ::-1]


def hidden(v, t):
    """Triángulos que quedan enteros más de 9 mm adentro del pelo (se mira en varios puntos: uno grande puede cruzar la sien)."""
    g = np.array([(i, j, 6 - i - j) for i in range(7) for j in range(7 - i)]) / 6
    p = np.einsum('kc,tcd->tkd', g, v[t])
    return edge_distance(azimuth(p), p[..., 1], HA, HY).min(1) > 0.009


def improve(v, t, passes=6):
    """Da vuelta las diagonales que dejan astillas o caras torcidas respecto de la malla fina: sin ellas el relieve se ve como una cicatriz."""
    NT = smooth_normals(MEAN, TF)

    def cost(q):
        p = v[list(q)]
        c = np.cross(p[1] - p[0], p[2] - p[0])
        a2 = np.linalg.norm(c)
        e = max(np.linalg.norm(p[i] - p[i - 1]) for i in range(3))
        flat_ = a2 / max(e * e, 1e-12)  # alto sobre lado mayor
        if a2 < 1e-10:
            return 9.0
        loc, _, i, _ = ALL.find_nearest(Vector(p.mean(0)))
        n = (NT[TF[i]] * bary(loc, TF[i])[:, None]).sum(0)
        n /= np.linalg.norm(n)
        far_ = np.linalg.norm(np.array(loc) - p.mean(0)) / max(e, 1e-6)
        return (1 - c @ n / a2) + 1.2 * max(0, 0.16 - flat_) / 0.16 + 3 * far_

    t = [tuple(int(x) for x in q) for q in t]
    C = [cost(q) for q in t]
    total = 0
    for _ in range(passes):
        E = {}
        done = 0
        touched = set()
        for k, q in enumerate(t):
            for i in range(3):
                E[(q[i], q[(i + 1) % 3])] = k
        for (a, b), k in list(E.items()):
            m = E.get((b, a))
            if m is None or a > b or k in touched or m in touched:
                continue
            c = next(x for x in t[k] if x not in (a, b))
            d = next(x for x in t[m] if x not in (a, b))
            if c == d or (c, d) in E or (d, c) in E:
                continue
            x, y = (c, d, b), (d, c, a)
            cx, cy = cost(x), cost(y)
            if cx + cy < C[k] + C[m] - 0.02 and max(cx, cy) < 1.2:
                t[k], t[m], C[k], C[m] = x, y, cx, cy
                touched |= {k, m}
                done += 1
        total += done
        if not done:
            break
    print('diagonales dadas vuelta', total, 'peor cara', round(max(C), 2))
    return np.array(t)


def build(n, detail):
    v, t = half(n, detail)
    pos = v[t].mean(1)[:, 0] > 0
    right = improve(v, t[pos])
    t = np.r_[right, mirror_of(v, right)]
    t = t[~hidden(v, t)]
    used = np.unique(t)
    mp = -np.ones(len(v), int)
    mp[used] = np.arange(len(used))
    v, t = v[used], mp[t]
    I, B = attach(v)
    cen = v[t].mean(1)
    u = np.zeros((len(t), 3, 2))
    for i, (q, c) in enumerate(zip(t, cen)):
        k, tr = SURF[1 if c[0] > 0 else -1]
        for j in range(3):
            loc, _, h, _ = tr.find_nearest(Vector(v[q[j]]))
            u[i, j] = (TU[k[h]] * bary(loc, T[k[h]])[:, None]).sum(0)
    return dict(I=I, B=B, t=t, u=u, v=v)


near, middle, far = build(750, 1.2), build(230, 0.9), build(72, 0.6)
print('malla', [len(m['t']) for m in (near, middle, far)], [len(m['v']) for m in (near, middle, far)], round(time.time() - t0, 1), flush=True)

# ---- Ojos: esfera apoyada en el borde de los párpados.
R = 0.0122
eyes = []
for v in X:
    p = v[rim['L']]
    c = p.mean(0) - [0, 0, R * 0.9]
    for _ in range(30):
        d = p - c
        l = np.linalg.norm(d, axis=1)
        J = -d / l[:, None]
        r = l - R - 0.0002
        c = c - np.linalg.lstsq(np.r_[J, np.eye(3) * 0.05], np.r_[r, np.zeros(3)], rcond=None)[0]
    eyes.append(c)
eyes = np.array(eyes)
print('ojos', eyes.mean(0).round(4), 'párpado', np.ptp(X[:, rim['L']], axis=1).mean(0).round(4))


# ---- Pelo.
# Grilla del pelo: del remolino al nacimiento, columnas alineadas con sienes, patillas y orejas.
def edge_point(q):
    """Punto de la piel donde nace el pelo a un azimut dado (grados), apenas adentro del pelo."""
    rad = np.radians(q)
    d = Vector((np.sin(rad), 0, np.cos(rad)))
    y = hairline(abs(q)) + 0.0015
    c = Vector((0, y, 0.03))
    hit = ALL.ray_cast(c + d * 0.3, -d, 0.3)[0]
    return np.array(hit)


def grid(cols, rows):
    from mathutils import Matrix

    a = np.array(cols)
    full = np.r_[a, -a[-2:0:-1]]
    O = Vector((0, 1.735, 0.028))
    top = Vector((0, 1, -0.32)).normalized()
    p, uu = [], []
    ends = [Vector(edge_point(q)) for q in full]
    for t in rows:
        for q, e in zip(full, ends):
            d = (e - O).normalized()
            ax = top.cross(d)
            w = Matrix.Rotation(top.angle(d) * t, 3, ax) @ top if ax.length > 1e-9 else top
            hit = ALL.ray_cast(O + w * 0.3, -w, 0.3)[0]
            p.append(np.array(e if t == 1 else hit))
            uu.append(((q / 360 + 0.5) % 1.0, t))
    return np.array(p), np.array(uu), len(full)


G = {
    0: grid([0, 14, 28, 40, 50, 58, 65, 78, 84, 94, 104, 112, 126, 144, 162, 180], [0, 0.16, 0.32, 0.48, 0.62, 0.75, 0.86, 0.94, 1.0]),
    1: grid([0, 22, 44, 65, 84, 104, 126, 150, 180], [0, 0.25, 0.5, 0.72, 0.88, 1.0]),
    2: grid([0, 40, 65, 90, 112, 145, 180], [0, 0.4, 0.75, 1.0]),
}

# ---- Texturas en el espacio de la cara.
S2 = SIZE * 2
N = smooth_normals(MEAN, T)
img, mk = tela.paint(TU, np.c_[MEAN, N][T], S2, S2)
P = img[..., :3]
a = azimuth(P)
x, y, zc = P[..., 0], P[..., 1], P[..., 2]
ax = np.abs(x)
rng = np.random.default_rng(3)
grain = gaussian_filter(rng.random((S2, S2)), 0.8)
grain = (grain - grain.mean()) / grain.std()
face = mk & (zc > 0.05)
yb = np.interp(ax, [0.008, 0.014, 0.024, 0.034, 0.044, 0.053], [1.7345, 1.7365, 1.7392, 1.7405, 1.7385, 1.7335])
wb = np.interp(ax, [0.008, 0.012, 0.020, 0.034, 0.046, 0.054], [0.0010, 0.0033, 0.0040, 0.0032, 0.0022, 0.0004])
brow = face * (1 - ss(np.abs(y - yb) / np.maximum(wb, 1e-4), 0.40, 1.45)) * ss(ax, 0.0085, 0.013) * (1 - ss(ax, 0.050, 0.055))
soft_ = gaussian_filter(rng.random((S2, S2)), 2.2)
soft_ = (soft_ - soft_.mean()) / soft_.std()
hairs = np.sin(ax * 1500 + (y - yb) * 1100 + soft_ * 0.8) * 0.5 + 0.5
brow = np.clip(brow * (0.80 + 0.16 * hairs + 0.07 * soft_), 0, 1)
rl = MEAN[rim['L']] * 1.0
rp = np.abs(P * [1, 0, 0]) + P * [0, 1, 1]
from scipy.spatial import cKDTree

o = np.argsort(np.arctan2(rl[:, 1] - rl[:, 1].mean(), rl[:, 0] - rl[:, 0].mean()))
q = rl[o]
q = np.concatenate([q + (np.roll(q, -1, 0) - q) * k / 12 for k in range(12)])
dl, il = cKDTree(q).query(rp)
upper = q[il][..., 1] > rl[:, 1].mean() + 0.0004
lash = face * (1 - ss(dl, np.where(upper, 0.0006, 0.0002), np.where(upper, 0.0021, 0.0010))) * np.where(upper, 1.0, 0.55)
red = np.clip(np.maximum(brow, lash), 0, 1)
ym = 1.6475 - 0.0020 * (ax / 0.0235) ** 2
k = np.clip(1 - (ax / 0.0245) ** 2, 0, 1)
yU = ym + 0.0086 * k**0.75 - 0.0014 * np.exp(-((x / 0.0028) ** 2)) + 0.0007 * np.exp(-(((ax - 0.006) / 0.003) ** 2))
yL = ym - 0.0104 * k**0.62
inside = np.minimum(yU - y, y - yL)
lips = (mk & (zc > 0.112) & (ax < 0.0246)) * ss(inside, -0.0008, 0.0010)
blush = (
    np.exp(-(((ax - 0.038) / 0.016) ** 2 + ((y - 1.688) / 0.013) ** 2)) * 0.16 * (zc > 0.06)
    + np.exp(-((x / 0.012) ** 2 + ((y - 1.678) / 0.012) ** 2)) * 0.15 * (zc > 0.12)
    + 0.22 * ((ax > 0.071) & (np.abs(y - 1.70) < 0.03) & (np.abs(zc - 0.027) < 0.02))
)
green = np.clip(np.maximum(lips, blush * mk), 0, 1)
dh = edge_distance(a, y, HA, HY)
ear = (ax > 0.0705) & (np.abs(y - 1.6995) < 0.0275) & (np.abs(zc - 0.0265) < 0.016)
fine = gaussian_filter(rng.random((S2, S2)), (7, 1.3))
fine = np.tanh((fine - fine.mean()) / fine.std())
wide = gaussian_filter(rng.random((S2, S2)), (9, 5))
wide = np.tanh((wide - wide.mean()) / wide.std())
scalp = mk * ss(dh + fine * 0.0016 + wide * 0.0014, -0.0050, 0.0035) * ~ear * (y > 1.60)
BA, BT = [0, 9, 13, 18, 26, 40, 52, 60, 66, 80, 84, 95, 180], [1.6665, 1.6670, 1.6620, 1.6530, 1.6475, 1.6500, 1.6620, 1.6760, 1.6950, 1.6950, 1.665, 1.60, 1.50]
NA, NB = [0, 30, 45, 60, 75, 84, 180], [1.5935, 1.5950, 1.6000, 1.6100, 1.6230, 1.640, 1.75]
top = -edge_distance(a, y, BA, BT)
low = edge_distance(a, y, NA, NB)
under = ss(zc, 0.066, 0.082) * (y < 1.605) + (y >= 1.605)
lipout = 1 - ss(inside - np.maximum(0, ax - 0.0215) * 1.6, -0.0026, -0.0004) * (zc > 0.112)
beard = mk * ss(top + grain * 0.0012, -0.0010, 0.0125) * ss(low, -0.003, 0.012) * under * lipout * ~ear * (a < 86)
gw = 0.0165 + 0.0125 * ss(y, 1.598, 1.632)
goat = 1 - ss(ax + grain * 0.0007, gw - 0.001, gw + 0.006)
goat = goat * ((y < 1.632) | (ax > 0.0185) | (y > 1.652))
field = np.clip(beard * (0.58 + 0.42 * goat), 0, 1)
blue = np.clip(np.maximum(scalp, field) * (1 + 0.05 * grain), 0, 1)
ix = distance_transform_edt(~mk, return_distances=False, return_indices=True)
fill = lambda m: m[ix[0], ix[1]]
masks = np.stack([fill(red), fill(green), fill(blue)], -1)

# ---- Relieve respecto de la malla liviana y sombra de contacto.
bpy.ops.object.select_all(action='DESELECT')
hv = [MEAN]
hf = [q.tolist() for q in T]
n0 = len(MEAN)
eg = []
for sd in (1, -1):
    c = eyes.mean(0) * [sd, 1, 1]
    g = np.linspace(-1.2, 1.2, 14)
    E = np.array([[np.sin(i) * np.cos(j), np.sin(j), np.cos(i) * np.cos(j)] for j in g for i in g]) * R + c
    hf += [[n0 + j * 14 + i, n0 + j * 14 + i + 1, n0 + (j + 1) * 14 + i + 1, n0 + (j + 1) * 14 + i] for j in range(13) for i in range(13)]
    hv.append(E)
    n0 += len(E)
A = np.concatenate(hv)
m = bpy.data.meshes.new('ao')
m.from_pydata(zup(A).tolist(), [], hf)
m.update()
m.polygons.foreach_set('use_smooth', [True] * len(m.polygons))
o = bpy.data.objects.new('ao', m)
sc = bpy.context.scene
sc.collection.objects.link(o)
bpy.context.view_layer.objects.active = o
o.select_set(True)
mat = bpy.data.materials.new('ao')
mat.use_nodes = True
m.materials.append(mat)
at = m.color_attributes.new('ao', 'FLOAT_COLOR', 'POINT')
m.color_attributes.active_color = at
sc.render.engine = 'CYCLES'
sc.cycles.device = 'CPU'
sc.cycles.samples = 96
w = bpy.data.worlds.new('w')
sc.world = w
sc.render.bake.target = 'VERTEX_COLORS'
occ = np.ones(len(A))
for dist, k in ((0.012, 0.55), (0.06, 0.45)):
    w.light_settings.distance = dist
    bpy.ops.object.bake(type='AO')
    col = np.empty(len(A) * 4)
    at.data.foreach_get('color', col)
    occ *= np.clip(col.reshape(-1, 4)[:, 0], 0, 1) ** k
occ = occ[: len(MEAN)]
print('sombra', round(time.time() - t0, 1), flush=True)
hi_, m1 = tela.paint(TU, np.c_[N, occ][T], S2, S2)
v = near['v']
t = near['t']
u = near['u']
ln = smooth_normals(v, t)
r3 = lambda q: np.repeat(q[:, None], 3, 1)
p = v[t]
lo_, m2 = tela.paint(u, np.concatenate([ln[t], r3(p[:, 1] - p[:, 0]), r3(p[:, 2] - p[:, 0]), r3(u[:, 1] - u[:, 0]), r3(u[:, 2] - u[:, 0])], 2), S2, S2)
ok = m1 & m2
nl_ = lo_[ok]
n = nl_[:, :3] / np.linalg.norm(nl_[:, :3], axis=1, keepdims=True)
d1, d2, u1, u2 = nl_[:, 3:6], nl_[:, 6:9], nl_[:, 9:11], nl_[:, 11:13]
a_, b_ = np.cross(d2, n), np.cross(n, d1)
sg = np.sign((d1 * a_).sum(1))[:, None]
Tn = (a_ * u1[:, :1] + b_ * u2[:, :1]) * sg
Bn = (a_ * u1[:, 1:] + b_ * u2[:, 1:]) * sg
k = 1 / np.sqrt(np.maximum(np.maximum((Tn * Tn).sum(1), (Bn * Bn).sum(1)), 1e-20))[:, None]
M = np.stack([Tn * k, Bn * k, n], 2)
h = hi_[ok][:, :3]
h /= np.maximum(np.linalg.norm(h, axis=1, keepdims=True), 1e-9)
q = np.linalg.solve(M + np.eye(3) * 1e-9, h[..., None])[..., 0]
q /= np.linalg.norm(q, axis=1, keepdims=True)
bad = q[:, 2] < 0.2
q[bad] = [0, 0, 1]
print('relieve', np.degrees(np.arccos(np.clip(q[:, 2], -1, 1))).mean().round(1), 'grados; descartados', bad.mean().round(4))
rel = np.zeros((S2, S2, 3))
crease = 1 - 0.55 * np.exp(-(((y - ym) / 0.0007) ** 2)) * (zc > 0.112) * (ax < 0.0238)
strand = 1 - ss(dh, -0.004, 0.003) * ~ear * (y > 1.60) * (0.10 - 0.16 * fine) * 1.3
rel[ok] = np.c_[q[:, :2], np.clip(hi_[ok][:, 3] * crease[ok] * strand[ok], 0, 1)]
ix2 = distance_transform_edt(~ok, return_distances=False, return_indices=True)
rel = rel[ix2[0], ix2[1]]
down = lambda m: m.reshape(SIZE, 2, SIZE, 2, 3).mean((1, 3))
rel, masks = down(rel), down(masks)
from PIL import Image

EYE = 56
used_ = down(np.repeat(ok[..., None], 3, 2).astype(float))[..., 0] > 0
print('recuadro del ojo, píxeles ocupados', used_[-EYE:, :EYE].sum())
g_ = (np.arange(EYE) + 0.5 - EYE / 2) / (EYE / 2 - 3)
ex, ey = np.meshgrid(g_, g_)
er = np.hypot(ex, ey)
ea = np.arctan2(ey, ex)
IR, PU = 0.524, 0.165
fib = 0.5 + 0.5 * np.sin(ea * 23 + 2.0 * np.sin(ea * 5))
iris = 1 - ss(er, IR - 0.035, IR + 0.035)
pupil = 1 - ss(er, PU - 0.03, PU + 0.03)
limb = ss(er, IR - 0.15, IR - 0.02) * iris
eocc = np.where(True, 1 - 0.25 * ss(er, 0.75, 1.0), 0) * (1 - iris) + iris * (0.62 + 0.16 * fib + 0.22 * ss(-ey, -0.1, 0.4) - 0.25 * limb)
eocc = eocc * (1 - pupil) * (1 - 0.72 * ss(ey, 0.12, 0.62)) * (1 - 0.25 * ss(-ey, 0.45, 0.8))
rel[-EYE:, :EYE] = np.stack([ex * 0, ex * 0, eocc], -1)
masks[-EYE:, :EYE] = np.stack([np.clip(0.62 * limb + pupil, 0, 1), 0.42 * ss(np.abs(ex), 0.55, 1.0) * (1 - iris), iris], -1)
EYE_AT = (EYE / 2 / SIZE, 1 - EYE / 2 / SIZE, (EYE / 2 - 3) / SIZE)
enc = np.concatenate([rel[..., :2] * 0.5 + 0.5, rel[..., 2:]], -1)
Image.fromarray((np.clip(enc[::-1], 0, 1) * 255 + 0.5).astype(np.uint8)).save('cabeza-relieve.png')
Image.fromarray((np.clip(masks[::-1], 0, 1) * 255 + 0.5).astype(np.uint8)).save('cabeza-mascaras.png')

# ---- Pesos de los huesos en la malla fina (cuello, cabeza y pecho) y paquete final.
import pesos

GW = pesos.game_weights(b, W0, names)
pack = dict(eyes=eyes, eye_radius=R, eye_at=EYE_AT, lods=[])
for l, m in enumerate((near, middle, far)):
    pos = np.array([follow(m['I'], m['B'], v) for v in X])
    pos[:, np.abs(m['v'][:, 0]) < 1e-9, 0] = 0
    w = (GW[m['I']] * m['B'][..., None]).sum(1)
    w[:, 5] += w[:, 6:].sum(1) * 0
    gp, gu, gn = G[l]
    gI, gB = attach(gp)
    vv = m['v']
    pack['lods'].append(
        dict(
            t=m['t'],
            u=m['u'],
            pos=pos,
            w=w,
            mean=vv,
            dh=edge_distance(azimuth(vv), vv[:, 1], HA, HY),
            beard=(1 - ss(vv[:, 1], 1.682, 1.706)) * ss(vv[:, 2], 0.0, 0.03),
            grid=np.array([follow(gI, gB, v) for v in X]),
            grid_uv=gu,
            grid_dh=np.clip(edge_distance(azimuth(gp), gp[:, 1], HA, HY) * 1000, 0, 255),
            cols=gn,
        )
    )
pickle.dump(pack, open('cabeza.pkl', 'wb'))
print('listo', round(time.time() - t0, 1))
