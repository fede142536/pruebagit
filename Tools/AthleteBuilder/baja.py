"""baja.py: de las piezas finas a las mallas livianas (de cerca, intermedia y de lejos) con pesos, UV y dobladillos, y la textura de detalle (relieve en RG, sombra de contacto en B). Guarda baja.npz y detalle.png."""

import sys, time
import numpy as np, bpy, mh, tela
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from scipy.spatial import cKDTree
from scipy.ndimage import distance_transform_edt
from ropa import zup, back, normals
import pose, alta, ropa, pesos

t0 = time.time()
SIZE = 1024
FLOOR = 0.36
PARTS = alta.PARTS
z = np.load('alta.npz')
V, F, part, panel, UV, AO = (z[k] for k in ('v', 'f', 'part', 'panel', 'uv', 'ao'))
c = np.load('cuerpo.npz')
bones = c['bones']
b = mh.Base()
ropa.clear()
LEVELS = (0, 1, 2)  # de cerca, intermedia y de lejos
TARGET = {  # triángulos de cada pieza en cada nivel, antes de cortarla por los límites de color
    'camiseta': (900, 430, 170),
    'short': (400, 200, 84),
    'media': (110, 56, 18),
    'antebrazo': (84, 44, 18),
    'mano': (300, 84, 28),
    'guante': (280, 84, 28),
    'botin': (290, 120, 46),
}
KNEE = (((0.455, 0.505, 0.527, 0.548, 0.572, 0.600, 0.640, 0.735), 10), ((0.462, 0.515, 0.550, 0.595, 0.735), 8), ((0.470, 0.540, 0.600, 0.735), 6))  # piel de la rodilla: alturas (m) de los anillos y columnas
REGION = dict(skin=0, shirt=1, sleeve=2, collar=3, shorts=4, sock=5, stripe=6, boot=7, sole=8, heel=9, glove=10, strap=11)
ss = lambda x, a, b: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))

e = np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[F[:, 3] >= 0][:, [2, 3]], F[F[:, 3] >= 0][:, [3, 0]]])
e = np.r_[e, e[:, ::-1]]
deg = np.maximum(np.bincount(e[:, 0], minlength=len(V)), 1)[:, None]
for _ in range(10):
    AO = 0.5 * AO + 0.5 * np.stack([np.bincount(e[:, 0], AO[e[:, 1], k], len(V)) for k in range(AO.shape[1])], 1) / deg
BODY = c['rest'][: mh.BODY]
names, W = mh.Rig().matrix(len(b.v))
BW = pesos.game_weights(b, W, names)[: mh.BODY]
ARM = c['arm'][: mh.BODY]
TREE = cKDTree(BODY)


def weigh(p, sleeve=None, sigma=0.016):
    d, i = TREE.query(p, k=48)
    w = np.exp(-((d - d[:, :1]) ** 2) / (2 * sigma**2)) * np.exp(-(d - d[:, :1]) / 0.02)
    if sleeve is not None:
        a = ARM[i]
        w = w * (sleeve[:, None] * a + (1 - sleeve[:, None]) * (1 - a) + 0.01)
    r = (w[..., None] * BW[i]).sum(1)
    return r / r.sum(1, keepdims=True)


ID = {n: i for i, n in enumerate(pose.NAMES)}
print('huesos', ID)
BEND = (1.06, 1.17, 1.275)  # alturas (m) donde el tronco pasa de un hueso a otro; la tela tiene un corte en cada una
# Adelante, la tela pasa de los muslos a la pelvis entre estas alturas; en el medio va con la pelvis, y a esta distancia (m) ya sigue a su muslo. Debajo de la entrepierna (las dos
# últimas alturas) cada pierna del short va por su lado.
HANG = (0.80, 1.06, 0.085, 0.80, 0.876)
FOLD = 0.05  # en las prendas largas, a esta distancia (m) del codo o de la rodilla la tela ya va entera con un hueso
# Axila: la tela pasa del cuerpo al brazo entre estas distancias a la costura de la manga (m, del lado del cuerpo y del de la manga), y en la costura lo acompaña en esta parte;
# más arriba pasa a los pesos de la piel entre dos alturas: atrás las primeras y adelante las segundas, para que el escudo no se estire al levantar el brazo.
ARMHOLE = (0.05, 0.09, 0.35, (1.36, 1.46), (1.44, 1.52))


def level(v, t, body, heights=BEND, snap=0.009):
    """Corta el tronco de la camiseta a la altura de cada hueso (los puntos casi a esa altura se llevan a ella): sin eso los triángulos largos ondulan la franja al doblarse."""
    v = v.copy()
    own = np.zeros(len(v), bool)
    own[t[body]] = True
    own[t[~body]] = False
    W = np.zeros((len(v), 1))
    for y in heights:
        k = own & (np.abs(v[:, 1] - y) < snap)
        v[k, 1] = y
        n = len(v)
        keep = t[~body]
        v, W, cut_ = split(v, W, t[body], None, np.array([0, y, 0]), np.array([0, 1.0, 0]), True)
        t = np.r_[cut_, keep]
        body = np.r_[np.ones(len(cut_), bool), np.zeros(len(keep), bool)]
        own = np.r_[own, np.ones(len(v) - n, bool)]
    return v, t, body


def armhole(v, t, sleeve):
    """Distancia con signo (m) de cada punto fino de una camiseta a la costura de la manga: positiva en la manga."""
    e = np.concatenate([t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]]])
    e = e[(sleeve[e[:, 0]] > 0.5) != (sleeve[e[:, 1]] > 0.5)]
    d = cKDTree(v[e].mean(1)).query(v)[0]
    return np.where(sleeve > 0.5, d, -d)


def hips(p, k):
    """
    Cuánto sigue la tela a los muslos (0–1), a partir del peso de la piel k. Es la misma cuenta para la camiseta y para el short que queda debajo: si no, al levantar la pierna uno
    asoma por el otro.
    """
    front = ss(p[:, 2], -0.03, 0.05)
    middle = np.clip(np.abs(p[:, 0]) / HANG[2], 0, 1)
    apart = 1 - ss(p[:, 1], HANG[3], HANG[4])
    return (np.maximum(k, 1 - ss(p[:, 1], 0.79, 0.862)) * (1 - front) + (1 - ss(p[:, 1], HANG[0], HANG[1])) * front) * (middle + (1 - middle) * apart)


def clothes(p, W, seam=None, long=False):
    """
    Pesos de la ropa. El tronco se reparte por altura, así una franja sigue derecha al doblarse. En una camiseta (seam: distancia a la costura de la manga), la axila se reparte por
    esa distancia, porque con los pesos de la piel la costura se abría en dientes al mover el brazo. Las prendas cortas no siguen al codo ni a la rodilla; las largas (long), sí.
    """
    y = p[:, 1]
    left_ = p[:, 0] > 0
    R = np.zeros_like(W)
    a, b2, c2 = np.clip((y - BEND[0]) / (BEND[1] - BEND[0]), 0, 1), np.clip((y - BEND[1]) / (BEND[2] - BEND[1]), 0, 1), ss(y, 1.55, 1.63) * 0.5
    R[:, ID['Pelvis']] = 1 - a
    R[:, ID['Spine']] = a * (1 - b2)
    R[:, ID['Chest']] = b2 * (1 - c2)
    R[:, ID['Neck']] = c2

    def limb(names, share):
        """Suma un brazo o una pierna, del lado que corresponde; en las prendas largas, lo de abajo de la articulación va con el hueso siguiente."""
        nonlocal R
        k = share(np.clip(sum(np.where(left_, W[:, ID[n + 'L']], W[:, ID[n + 'R']]) for n in names), 0, 1))
        R = R * (1 - k[:, None])
        for s_, own in (('L', left_), ('R', ~left_)):
            top, joint, end = (bones[ID[n + s_]] for n in names)
            low = ss((p - joint) @ (end - top) / np.linalg.norm(end - top), -FOLD, FOLD) * long
            R[:, ID[names[0] + s_]] += k * own * (1 - low)
            R[:, ID[names[1] + s_]] += k * own * low

    if seam is not None:
        ahead = ss(p[:, 2], -0.02, 0.03)
        pit = 1 - ss(y, *(back_ + (front_ - back_) * ahead for back_, front_ in zip(ARMHOLE[3], ARMHOLE[4])))
        body = ss(y, 1.10, 1.25)
        t = np.clip(seam / np.where(seam < 0, ARMHOLE[0], ARMHOLE[1]), -1, 1)
        t = t * (3 - t * t) / 2
        arm = np.where(t > 0, ARMHOLE[2] + (1 - ARMHOLE[2]) * t, ARMHOLE[2] * (1 + t) * body)
        limb(('Shoulder', 'Elbow', 'Wrist'), lambda k: np.maximum(k * body, ss(seam, 0, ARMHOLE[1])) * (1 - pit) + arm * pit)
    limb(('Hip', 'Knee', 'Ankle'), lambda k: hips(p, k) * (True if seam is None else seam < 0))  # la manga larga cuelga a la misma altura que el ruedo: no es del cuerpo
    return R


def knee(rows, n):
    """
    Piel de la rodilla en anillos parejos sobre la pierna, con sus pesos: el de abajo va entero con la pantorrilla, adentro de la media, y los del medio se doblan de a poco.
    Aligerada como las demás piezas, su borde quedaba con dientes que se abrían al doblarla.
    """
    skin = BVHTree.FromPolygons(BODY.tolist(), [f for f in b.faces('body') if BODY[f][:, 0].min() > 0 and 0.40 < BODY[f][:, 1].mean() < 0.80])
    around = lambda m, count: np.array([skin.ray_cast(Vector(m), Vector((np.sin(a), 0, np.cos(a))))[0] for a in np.arange(count) * 2 * np.pi / count])
    v = []
    for y in rows:
        m = np.array([bones[13][0], y, bones[13][2]])
        for _ in range(3):
            m = around(m, 24).mean(0)
        v.append(around(m, n))
    v = np.concatenate(v)
    t = []
    for j in range(len(rows) - 1):
        for i in range(n):
            p, q = j * n + i, j * n + (i + 1) % n
            t += [(p, q, q + n), (p, q + n, p + n)]
    W = np.zeros((len(v), 20))
    r = v - thigh_axis(v)
    back = ss(-r[:, 2] / np.linalg.norm(r, axis=1), 0.0, 0.7)  # adelante la rodilla se redondea; atrás es un pliegue y pasa de golpe, si no los anillos se cruzaban
    W[:, ID['KneeL']] = 1 - ss(v[:, 1], 0.498 + 0.026 * back, 0.578 - 0.026 * back)
    W[:, ID['HipL']] = 1 - W[:, ID['KneeL']]
    return v, np.array(t), W


def alone(W, name):
    """La media va entera con la pierna (si su borde siguiera al muslo, se rompía al doblar la rodilla) y el brazo entero con sus huesos, como la manga que lo cubre: si no, asomaba."""
    W = W.copy()
    if name == 'media':
        for s_ in 'LR':
            W[:, ID['Knee' + s_]] += W[:, ID['Hip' + s_]]
            W[:, ID['Hip' + s_]] = 0
    if name == 'antebrazo':
        W[:, [i for n, i in ID.items() if n[:-1] not in ('Shoulder', 'Elbow', 'Wrist')]] = 0
        W /= W.sum(1, keepdims=True)
    return W


def two(W):
    """Los dos huesos que más pesan, con el resto repartido."""
    o = np.argsort(-W, 1)[:, :2]
    a, b2 = np.take_along_axis(W, o, 1).T
    k = a / np.maximum(a + b2, 1e-9)
    o[:, 1] = np.where(k > 0.995, o[:, 0], o[:, 1])
    return o, np.where(k > 0.995, 1, k)


def tri_of(f):
    return np.concatenate([f[:, [0, 1, 2]], f[f[:, 3] >= 0][:, [0, 2, 3]]])


def decimate(v, t, n):
    m = bpy.data.meshes.new('d')
    m.from_pydata(zup(v).tolist(), [], t.tolist())
    m.update()
    o = bpy.data.objects.new('d', m)
    bpy.context.scene.collection.objects.link(o)
    q = o.modifiers.new('d', 'DECIMATE')
    q.ratio = min(1, n / len(t))
    q.use_collapse_triangulate = True
    bpy.context.view_layer.update()
    v, f = ropa.arrays(o)
    bpy.data.objects.remove(o)
    return v, np.array([list(x) for x in f])


def ironed(v, t, passes=30):
    """La tela planchada, sin achicarla (Taubin)."""
    e = np.unique(np.sort(np.concatenate([t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]]]), 1), axis=0)
    a, b2 = np.r_[e[:, 0], e[:, 1]], np.r_[e[:, 1], e[:, 0]]
    deg = np.maximum(np.bincount(a, minlength=len(v)), 1)[:, None]
    for k in (0.5, -0.53) * passes:
        v = v + k * (np.stack([np.bincount(a, v[b2, i], len(v)) for i in range(3)], 1) / deg - v)
    return v


def smooth_normals(v, t):
    e1, e2 = v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]
    fn = np.cross(e1, e2)
    fn /= np.maximum(np.linalg.norm(fn, axis=1, keepdims=True), 1e-12)
    n = np.zeros_like(v)
    for k in range(3):
        a, b2 = v[t[:, (k + 1) % 3]] - v[t[:, k]], v[t[:, (k + 2) % 3]] - v[t[:, k]]
        ang = np.arccos(np.clip((a * b2).sum(1) / np.maximum(np.linalg.norm(a, axis=1) * np.linalg.norm(b2, axis=1), 1e-12), -1, 1))
        np.add.at(n, t[:, k], fn * ang[:, None])
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)


def normals_from(near, v):
    """Normales de la malla de cerca en los puntos de la de lejos: el relieve se calculó sobre ellas, y así un triángulo grande o torcido no se oscurece."""
    tree = BVHTree.FromPolygons(near['v'].tolist(), near['t'].tolist())
    n = []
    for q in v:
        at, _, i, _ = tree.find_nearest(Vector(q))
        a, b2, c2 = near['v'][near['t'][i]]
        k = np.linalg.lstsq(np.r_[np.stack([a, b2, c2], 1), [[1, 1, 1]]], np.r_[np.array(at), 1], rcond=None)[0]
        n.append(k @ near['n'][near['t'][i]])
    n = np.array(n)
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)


def folded(v, t):
    """Triángulos doblados sobre sí mismos: miran para otro lado que la tela de alrededor y se ven como una mancha oscura."""
    f = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
    size = np.linalg.norm(f, axis=1)
    return ((f / np.maximum(size, 1e-12)[:, None])[:, None] * smooth_normals(v, t)[t]).sum(2).min(1) < 0.15


def apron(v):
    """El ruedo delantero de la camiseta (0–1): va mitad con cada muslo, y al levantar uno sus pliegues se darían vuelta."""
    return (1 - ss(v[:, 1], 0.90, 0.97)) * ss(v[:, 2], -0.02, 0.04) * (1 - ss(np.abs(v[:, 0]), 0.11, 0.17))


def lighten(v, t, n, far, shirt=False):
    """Aligera una prenda sin triángulos doblados: donde un pliegue los deja, se plancha solo esa zona y se prueba de nuevo. De lejos se plancha todo: los pliegues están en la textura."""
    v = ironed(v, t) if far else v + (ironed(v, t, 40) - v) * apron(v)[:, None] if shirt else v
    best = None
    for turn in range(12):
        a, f = decimate(v, t, n)
        bad = folded(a, f)
        if best is None or bad.sum() < best[0]:
            best = (bad.sum(), a, f)
        if not bad.any():
            break
        near = 1 - ss(cKDTree(a[f[bad]].mean(1)).query(v)[0], 0.03, 0.08)
        v = v + (ironed(v, t, 8) - v) * near[:, None]
    print('  doblados', best[0], 'en', turn + 1, 'vueltas')
    return best[1:]


class Param:
    """Superficie fina de una pieza separada por paños: da la UV del punto más cercano de un paño."""

    def __init__(s, pi):
        k = part == pi
        s.f = F[k]
        s.lab = panel[k]
        s.uv = UV[k]
        s.T, s.U, s.L = [], [], []
        for q in ((0, 1, 2), (0, 2, 3)):
            ok = s.f[:, q[2]] >= 0
            s.T.append(s.f[ok][:, q])
            s.U.append(s.uv[ok][:, q])
            s.L.append(s.lab[ok])
        s.T, s.U, s.L = np.concatenate(s.T), np.concatenate(s.U), np.concatenate(s.L)
        s.all = BVHTree.FromPolygons(V.tolist(), s.T.tolist())
        s.by = {l: (np.flatnonzero(s.L == l), BVHTree.FromPolygons(V.tolist(), s.T[s.L == l].tolist())) for l in np.unique(s.L)}

    def label(s, p):
        return np.array([s.L[s.all.find_nearest(Vector(q))[2]] for q in p])

    def at(s, p, l):
        idx, tree = s.by[l]
        loc, _, i, _ = tree.find_nearest(Vector(p))
        t = idx[i]
        a, b2, c2 = V[s.T[t]]
        q = np.array(loc)
        v0, v1, v2 = b2 - a, c2 - a, q - a
        d00, d01, d11, d20, d21 = v0 @ v0, v0 @ v1, v1 @ v1, v2 @ v0, v2 @ v1
        den = d00 * d11 - d01 * d01
        v_, w_ = ((d11 * d20 - d01 * d21) / den, (d00 * d21 - d01 * d20) / den) if abs(den) > 1e-18 else (0, 0)
        return s.U[t][0] * (1 - v_ - w_) + s.U[t][1] * v_ + s.U[t][2] * w_


def split(v, W, t, reg, co, no, side, d=None):
    """Corta los triángulos con un plano (o por el cero del campo d) para que el límite entre colores sea nítido; side(region) dice cuáles se cortan."""
    d = (v - co) @ no if d is None else d
    v, W = list(v), list(W)
    out, cache = [], {}

    def mid(i, j):
        k = (min(i, j), max(i, j))
        if k not in cache:
            s = d[i] / (d[i] - d[j])
            v.append(v[i] + (v[j] - v[i]) * s)
            W.append(W[i] + (W[j] - W[i]) * s)
            cache[k] = len(v) - 1
        return cache[k]

    for q in t:
        e_ = d[q]
        if not (side and (e_ > 1e-6).any() and (e_ < -1e-6).any()):
            out.append(tuple(q))
            continue
        if (np.abs(e_) <= 1e-6).any():
            k = int(np.argmin(np.abs(e_)))
            a, b2, c2 = q[k], q[(k + 1) % 3], q[(k + 2) % 3]
            m = mid(b2, c2)
            out += [(a, b2, m), (a, m, c2)]
            continue
        s = e_ > 0
        k = int(np.flatnonzero(s if s.sum() == 1 else ~s)[0])
        a, b2, c2 = q[k], q[(k + 1) % 3], q[(k + 2) % 3]
        ab, ac = mid(a, b2), mid(a, c2)
        out += [(a, ab, ac), (ab, b2, c2), (ab, c2, ac)]
    return np.array(v), np.array(W), np.array(out)


def keep_side(v, W, t, at, along):
    """Corta por un plano (punto y dirección) y se queda con lo que está del lado de la dirección."""
    v, W, t = split(v, W, t, None, at, along, True)
    t = t[(v[t].mean(1) - at) @ along > 0]
    k = np.unique(t)
    m = np.zeros(len(v), int)
    m[k] = np.arange(len(k))
    return v[k], W[k], m[t]


def rims(t):
    e = {}
    [e.__setitem__((q[i], q[(i + 1) % 3]), 1) for q in t for i in range(3)]
    return [(i, j) for i, j in e if (j, i) not in e]


def seam_field():
    """Distancia con signo (m) de cada punto fino de la camiseta a la costura de la manga: positiva en la manga, negativa en el cuerpo, suavizada para que la costura no tenga escalones."""
    k = part == PARTS.index('camiseta')
    f, l = F[k], panel[k] >= 2
    e = {}
    for q, a in zip(f, l):
        for i in range(4):
            e.setdefault((min(q[i], q[(i + 1) % 4]), max(q[i], q[(i + 1) % 4])), []).append(a)
    line = np.concatenate([V[i] + (V[j] - V[i]) * np.linspace(0, 1, 9)[:, None] for (i, j), a in e.items() if len(a) == 2 and a[0] != a[1]])
    votes = np.zeros((len(V), 2))
    [np.add.at(votes, (f[:, c_], l.astype(int)), 1) for c_ in range(4)]
    ids = np.unique(f)
    d = np.zeros(len(V))
    d[ids] = cKDTree(line).query(V[ids])[0] * np.where(votes[ids, 1] > votes[ids, 0], 1, np.where(votes[ids, 1] < votes[ids, 0], -1, 0))
    E = np.array(list(e))
    E = np.r_[E, E[:, ::-1]]
    dg = np.maximum(np.bincount(E[:, 0], minlength=len(V)), 1)
    for _ in range(12):
        d = 0.4 * d + 0.6 * np.bincount(E[:, 0], d[E[:, 1]], len(V)) / dg
    return d


def split_seam(par, v, W, t, field, snap=0.006):
    """Corta la malla por la costura; los puntos que ya están casi sobre ella se corren hasta tocarla. Devuelve también la distancia de cada punto."""
    v = v.copy()
    d = np.zeros(len(v))
    for i in range(len(v)):
        loc, _, k, _ = par.all.find_nearest(Vector(v[i]))
        q = par.T[k]
        a, b2, c2 = V[q]
        e1, e2, p = b2 - a, c2 - a, np.array(loc) - a
        g = np.array([[e1 @ e1, e1 @ e2], [e1 @ e2, e2 @ e2]])
        x = np.linalg.solve(g + np.eye(2) * 1e-14, [e1 @ p, e2 @ p])
        f0, f1, f2 = field[q]
        d[i] = f0 + x[0] * (f1 - f0) + x[1] * (f2 - f0)
        if abs(d[i]) < snap:
            y = np.linalg.solve(g + np.eye(2) * 1e-14, [f1 - f0, f2 - f0])
            gr = e1 * y[0] + e2 * y[1]
            v[i] -= gr * d[i] / max(gr @ gr, 0.25)
            d[i] = 0
    n = len(v)
    v2, W2, t2 = split(v, W, t, None, None, None, True, d)
    d2 = np.r_[d, np.zeros(len(v2) - n)]
    return v2, W2, t2, d2


SEAM = seam_field()
out = []
H = {}
WAIST, BOOT_TOP, UP = np.array([0, 0.955, 0]), np.array([0, 0.095, 0]), np.array([0, 1.0, 0])
SOLE, SOLE_UP = np.array([0, 0.0185, 0]), np.array([0, 1.0, -0.02])
k_ = np.load('ropa-botin.npz')
r_ = np.array(sorted({i for e_ in rims(tri_of(k_['f'])) for i in e_}))
r_ = k_['v'][r_] - [bones[14][0], 0, bones[14][2]]
a_ = np.degrees(np.arctan2(r_[:, 0], r_[:, 2]))
o_ = np.argsort(a_)
MOUTH = lambda a, x=a_[o_], y=np.hypot(r_[o_, 0], r_[o_, 2]): np.interp(a, x, y, period=360)  # radio de la boca del botín según el ángulo
SH, EL = bones[6], bones[7]
UA = (EL - SH) / np.linalg.norm(EL - SH)


HIDDEN = 0.022  # m que se afina el extremo escondido del brazo y del muslo: al levantarlos la tela se retrasa respecto de la piel y ese borde la atravesaba


def tucked(name, v, lod):
    """Lo que queda debajo de otra prenda se mete hacia adentro (m, por nivel de detalle): con mallas livianas, si no, asoma por la tela."""
    r, q = np.zeros_like(v), np.zeros(len(v))
    if name == 'rodilla':  # el borde de abajo, adentro de la media, y el de arriba, adentro del short
        r = (v - thigh_axis(v)) * [1, 0, 1]
        q = (1 - ss(v[:, 1], (0.478, 0.490, 0.505)[lod], (0.500, 0.528, 0.565)[lod])) * (0.004, 0.009, 0.016)[lod] + ss(v[:, 1], 0.64, 0.735) * HIDDEN
    elif name in ('short', 'pantalon'):  # la cintura, debajo de la camiseta: que no asome al agacharse
        r = (v - [0, 0, -0.01]) * [1, 0, 1]
        q = ss(v[:, 1], 0.862, 0.905) * (0.020, 0.026, 0.032)[lod]
    v = v - r / np.maximum(np.linalg.norm(r, axis=1, keepdims=True), 1e-6) * q[:, None]
    if name == 'rodilla':
        return beneath(v, thigh_axis(v), ss(v[:, 1], 0.605, 0.63), 'short', lod)
    if name == 'antebrazo':
        t = (v - SH) @ UA
        v, r = beneath(v, SH + t[:, None] * UA, 1 - ss(t, 0.180, 0.205), 'camiseta', lod), v - SH - t[:, None] * UA
        return v - r / np.maximum(np.linalg.norm(r, axis=1, keepdims=True), 1e-6) * ((1 - ss(t, 0.150, 0.190)) * HIDDEN)[:, None]
    return v


def thigh_axis(v):
    """Punto del eje del muslo a la altura de cada punto."""
    return bones[13] + (bones[12] - bones[13]) * ((v[:, 1] - bones[13][1]) / (bones[12][1] - bones[13][1]))[:, None]


def beneath(v, axis, cover, garment, lod, gap=(0.005, 0.0065, 0.009)):
    """Mete la piel que tapa una prenda (cover: 0 a la vista, 1 tapada) por debajo de esa prenda ya aligerada, midiendo desde el hueso hacia afuera: si no, asomaba por sus caras planas."""
    g = next(o for o in out if o['part'] == PARTS.index(garment) and o['lod'] == lod)
    tree = BVHTree.FromPolygons(g['v'].tolist(), g['t'].tolist())
    v = v.copy()
    for i in np.flatnonzero(cover > 0):
        r = v[i] - axis[i]
        d = np.linalg.norm(r)
        wall = tree.ray_cast(Vector(axis[i]), Vector(r / d))[3]
        if wall is not None:
            v[i] -= r / d * max(0, d - (wall - gap[lod])) * cover[i]
    return v


def far_collar(shirt):
    """De lejos el cuello es una cinta apoyada en el borde de la camiseta liviana: la banda de cerca quedaba tapada por ella."""
    v, t, n = shirt['v'], shirt['t'], shirt['n']
    nxt = {i: j for i, j in rims(t) if min(v[i][1], v[j][1]) > 1.45 and max(abs(v[i][0]), abs(v[j][0])) < 0.14}
    loop = [next(iter(nxt))]
    while nxt[loop[-1]] != loop[0]:
        loop.append(nxt[loop[-1]])
    p, m = v[loop], n[loop]
    side = np.cross(np.roll(p, -1, 0) - np.roll(p, 1, 0), m)
    side /= np.linalg.norm(side, axis=1, keepdims=True)
    away = (side * (p - p.mean(0))).sum(1).mean()
    side *= np.sign(away)
    k = len(loop)
    q = np.r_[p + m * 0.004 + side * 0.013, p + m * 0.003 - side * 0.003 + [0, 0.007, 0]]
    i = np.arange(k)
    j = (i + 1) % k
    f = np.r_[np.c_[i, j, k + j], np.c_[i, k + j, k + i]]
    fn = np.cross(q[f[:, 1]] - q[f[:, 0]], q[f[:, 2]] - q[f[:, 0]])
    if (fn * m[f[:, 0] % k]).sum() < 0:
        f = f[:, ::-1]
    return q, f, np.r_[m, side * -0.3 + m * 0.95], np.r_[shirt['W'][loop], shirt['W'][loop]]


for pi, name in enumerate(PARTS):
    par = Param(pi) if name != 'cuello' else None
    for lod in LEVELS:
        if name == 'cuello' and lod:
            v, t, nn, W = far_collar(next(o for o in out if o['part'] == PARTS.index('camiseta') and o['lod'] == lod))
            nn /= np.linalg.norm(nn, axis=1, keepdims=True)
            u = np.full((len(t), 3, 2), -2.0)
            reg = np.full(len(t), REGION['collar'])
        elif name == 'cuello':
            # La banda se arma con pocos puntos sobre la misma curva y toma las UV por fila y ángulo.
            n = 22
            v, f, rows = alta.collar(np.load('borde-cuello.npy'), n, 0)
            d_ = (v - v.mean(0)) * [1, 0, 1]
            v = v + (d_ / np.maximum(np.linalg.norm(d_, axis=1, keepdims=True), 1e-6) * 0.007 + [0, 0.006, 0]) * lod
            hv, hf, hr = alta.collar(np.load('borde-cuello.npy'), 330, 110)
            hu = np.zeros((hr, 331, 2))
            hu_f = UV[part == pi]
            for j in range(hr - 1):
                q = hu_f[j * 330 : (j + 1) * 330]
                hu[j, :330] = q[:, 0]
                hu[j, 330] = q[-1, 1]
                hu[j + 1, :330] = q[:, 3]
                hu[j + 1, 330] = q[-1, 2]
            pr = np.array([0, 8, 16, 20]) if hr == 25 else np.linspace(0, hr - 1, rows).round().astype(int)
            t, u = [], []
            for j in range(rows - 1):
                for i in range(n):
                    a, b2, c2, d = j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i
                    ua, ub = i * 330 // n, (i + 1) * 330 // n
                    q = [hu[pr[j], ua], hu[pr[j], ub], hu[pr[j + 1], ub], hu[pr[j + 1], ua]]
                    t += [(a, b2, c2), (a, c2, d)]
                    u += [[q[0], q[1], q[2]], [q[0], q[2], q[3]]]
            t, u = np.array(t), np.array(u)
            W = clothes(v, weigh(v, np.zeros(len(v)), 0.03), np.full(len(v), -1.0))
            nn = smooth_normals(v, t)
            fn = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
            reg = np.full(len(t), REGION['collar'])
            if ((v - v.mean(0))[:n] * nn[:n]).sum() < 0:
                t = t[:, ::-1]
                u = u[:, ::-1]
                nn = -nn
        else:
            T = par.T
            ids = np.unique(T)
            mp = -np.ones(len(V), int)
            mp[ids] = np.arange(len(ids))
            sl = None
            if name == 'rodilla':
                v, t, W = knee(*KNEE[lod])
            else:
                v, t = lighten(V[ids], mp[T], TARGET[name][lod], lod, name == 'camiseta') if name in ('camiseta', 'short') else decimate(V[ids], mp[T], TARGET[name][lod])
                if name == 'camiseta':
                    k = np.load('ropa-camiseta.npz')
                    arm_tree, arm_d = cKDTree(k['v']), armhole(k['v'], tri_of(k['f']), k['sl'])
                    sl = k['sl'][arm_tree.query(v)[1]]
                W = alone(weigh(v, sl, 0.02 if name in ('camiseta', 'short') else 0.012), name)
            if name == 'short':
                W = clothes(v, W)
            if name == 'media' and lod:
                r_ = sorted({i for e_ in rims(t) for i in e_ if v[i][1] > 0.4})
                v[r_, 1] = v[r_, 1].max()  # al aligerarla, el borde de arriba quedaba con una muesca
            if name == 'media':
                if not lod:  # de lejos la raya de la media llega hasta el borde: un corte menos
                    v, W, t = split(v, W, t, None, np.array([0, 0.478, 0]), np.array([0, 1.0, 0]), True)
                v, W, t = split(v, W, t, None, np.array([0, 0.452, 0]), np.array([0, 1.0, 0]), True)
            if name == 'botin' and lod < 2:
                v, W, t = split(v, W, t, None, SOLE, SOLE_UP, True)
            seat = (
                lambda q, m: q
                - (q - [bones[14][0], 0, bones[14][2]])
                * [1, 0, 1]
                / np.maximum(np.linalg.norm((q - [bones[14][0], 0, bones[14][2]]) * [1, 0, 1], axis=1, keepdims=True), 1e-6)
                * m[:, None]
            )
            if name == 'media':  # la media entra en la boca del botín: se corta a esa altura y no pasa de su borde
                if not lod:
                    v, W, t = split(v, W, t, None, np.array([0, 0.102, 0]), np.array([0, 1.0, 0]), True)
                q_ = v - [bones[14][0], 0, bones[14][2]]
                r_ = np.hypot(q_[:, 0], q_[:, 2])
                most = MOUTH(np.degrees(np.arctan2(q_[:, 0], q_[:, 2]))) - (0.0035, 0.0045, 0.0060)[lod]
                v = seat(v, np.maximum(r_ - most, 0) * (1 - ss(v[:, 1], 0.1025, 0.135)))
            if name == 'botin':
                r_ = sorted({i for e_ in rims(t) for i in e_})
                m_ = np.zeros(len(v))
                m_[r_] = -0.0022
                v = seat(v, m_)
            # Lo que tapa otra prenda no se dibuja: la cintura, el brazo adentro de la manga y, de lejos, la media adentro del botín.
            cut_ = dict(short=(WAIST, -UP), antebrazo=(SH + UA * 0.15, UA), media=(BOOT_TOP, UP)).get(name if name != 'media' or lod else None)
            if cut_:
                v, W, t = keep_side(v, W, t, *cut_)
            v = tucked(name, v, lod)
            if name == 'camiseta':  # la costura de la manga: se cortan los triángulos por ella para que el color cambie en una línea limpia
                v, W, t, side_ = split_seam(par, v, W, t, SEAM)
                v, t, body_ = level(v, t, side_[t].sum(1) <= 0, () if lod else BEND)
                near_ = arm_tree.query(v)[1]
                W = clothes(v, weigh(v, k['sl'][near_], 0.02), arm_d[near_])
            nn = normals_from(next(o for o in out if o['part'] == pi and o['lod'] == 0), v) if lod else smooth_normals(v, t)
            cen = v[t].mean(1)
            lab = par.label(cen)
            reg = np.full(len(t), dict(camiseta=1, short=4, media=5, rodilla=0, antebrazo=0, mano=0, guante=10, botin=7)[name])
            if name == 'camiseta':  # cerca de la costura manda la costura (no la etiqueta fina, que tiene dientes)
                reg = np.where(body_, REGION['shirt'], REGION['sleeve'])
            if name == 'media':
                reg[(cen[:, 1] > 0.452) & ((cen[:, 1] < 0.478) | (lod > 0))] = REGION['stripe']
            if name == 'botin':
                low_ = (cen - SOLE) @ SOLE_UP < 0
                if lod == 2:  # sin el corte de la suela, los triángulos del costado quedan del color del botín
                    low_ &= (
                        np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])[:, 1]
                        / np.maximum(np.linalg.norm(np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]), axis=1), 1e-12)
                        < -0.7
                    )
                reg[low_] = REGION['sole']
                reg[(reg == 7) & (cen[:, 2] < -0.060)] = REGION['heel']
            if name == 'guante':
                fo = (bones[8] - bones[7]) / np.linalg.norm(bones[8] - bones[7])
                reg[(cen - bones[8]) @ fo < 0.004] = REGION['strap']
            u = np.array([[par.at(v[i], l) for i in q] for q, l in zip(t, lab)])
        out.append(dict(part=pi, lod=lod, v=v, n=nn, t=t, u=u, W=W, reg=reg))
        print(name, lod, len(v), 'v', len(t), 't', round(time.time() - t0, 1), flush=True)

for name, target in (('manga', (1200, 480, 180)), ('pantalon', (1000, 380, 140))):
    fv, k = (lambda r: (r[0], dict(f=np.array([list(q) if len(q) == 4 else list(q) + [-1] for q in r[1]]), sl=r[2]['sl'] if name == 'manga' else None)))(alta.load(name))
    ff = tri_of(k['f'])
    fv = ironed(fv, ff, 12)  # estas prendas no llevan la textura de pliegues: quedan los grandes, y los que se doblaban sobre sí mismos (se veían como un tajo) se alisan
    tree = cKDTree(fv)
    fine_n = smooth_normals(fv, ff)
    for lod in LEVELS:
        v, t = lighten(fv, ff, target[lod], lod, name == 'manga')
        if name == 'manga' and not lod:
            v, t, _ = level(v, t, k['sl'][tree.query(v)[1]][t].max(1) < 0.5)
        near_ = tree.query(v)[1]
        sl = k['sl'][near_] if name == 'manga' else None
        W = clothes(v, weigh(v, sl, 0.02), armhole(fv, ff, k['sl'])[near_] if name == 'manga' else None, True)
        if name == 'pantalon':
            v, W, t = keep_side(v, W, t, WAIST, -UP)
            v = tucked(name, v, lod)
        nn = fine_n[tree.query(v)[1]]
        cen = v[t].mean(1)
        reg = np.full(len(t), 1 if name == 'manga' else 4)
        if name == 'manga':
            reg[sl[t].mean(1) > 0.5] = 2
        u = np.full((len(t), 3, 2), -2.0)
        out.append(dict(part=len(PARTS) + (name == 'pantalon'), lod=lod, v=v, n=nn, t=t, u=u, W=W, reg=reg))
        print(name, lod, len(v), 'v', len(t), 't', round(time.time() - t0, 1), flush=True)

import traje

REGION.update(tie=12, button=13, trim=14, lapel=15)
for i_, (name, lod, o) in enumerate(traje.build(globals())):  # el traje y el conjunto deportivo de los DT
    out.append(dict(o, part=len(PARTS) + 2 + traje.NAMES.index(name), lod=lod))
    print(name, lod, len(o['v']), 'v', len(o['t']), 't', round(time.time() - t0, 1), flush=True)

# Textura: relieve de la malla fina respecto de la liviana de cerca.
Tn, Un, An = [], [], []
N = np.zeros_like(V)
for q in ((0, 1, 2), (0, 2, 3)):
    ok = F[:, q[2]] >= 0
    Tn.append(F[ok][:, q])
    Un.append(UV[ok][:, q])
Tn, Un = np.concatenate(Tn), np.concatenate(Un)
N = smooth_normals(V, Tn)
hi, mh_ = tela.paint(Un, np.c_[N, AO, V][Tn], SIZE * 2, SIZE * 2)
WHERE = hi[..., 3 + AO.shape[1] :]  # de qué punto del cuerpo fino sale cada lugar de la textura
INSIDE = np.array([(i, j, 6 - i - j) for i in range(7) for j in range(7 - i)]) / 6


def astray(p, u):
    """A qué distancia (m) está lo que un triángulo toma de la textura de lo que tiene debajo: un triángulo grande puede salirse de su paño y pisar otro."""
    at = np.clip((np.einsum('kc,tcd->tkd', INSIDE, u) * SIZE * 2).astype(int), 0, SIZE * 2 - 1)
    far = np.linalg.norm(WHERE[at[..., 1], at[..., 0]] - np.einsum('kc,tcd->tkd', INSIDE, p), axis=2)
    return np.where(mh_[at[..., 1], at[..., 0]], far, 0.03).max(1)  # el hueco entre paños repite el borde: molesta poco


for o in out:
    if o['part'] >= len(PARTS) or PARTS[o['part']] == 'cuello':
        continue
    p = o['v'][o['t']]
    e0 = astray(p, o['u'])
    if o['lod']:
        par = Param(o['part'])
        for i in np.flatnonzero(e0 > 0.035):  # se prueba con los otros paños y queda el que menos se aparta
            tries = np.array([[par.at(q, l) for q in p[i]] for l in par.by])
            e = astray(np.repeat(p[i][None], len(tries), 0), tries)
            if e.min() < e0[i]:
                o['u'][i] = tries[e.argmin()]
    e1 = astray(p, o['u'])
    print('fuera de su paño', PARTS[o['part']], o['lod'], (e0 > 0.035).sum(), '→', (e1 > 0.035).sum(), 'peor', e1.max().round(3))
U, A = [], []
for o in out:
    if o['lod']:
        continue
    k = o['u'][:, 0, 0] >= 0
    if not k.any():
        continue
    t, u = o['t'][k], o['u'][k]
    p = o['v'][t]
    r = lambda x: np.repeat(x[:, None], 3, 1)
    U.append(u)
    A.append(np.concatenate([o['n'][t], r(p[:, 1] - p[:, 0]), r(p[:, 2] - p[:, 0]), r(u[:, 1] - u[:, 0]), r(u[:, 2] - u[:, 0])], 2))
lo, ml = tela.paint(np.concatenate(U), np.concatenate(A), SIZE * 2, SIZE * 2)
ok = mh_ & ml
nl = lo[ok]
n = nl[:, :3] / np.linalg.norm(nl[:, :3], axis=1, keepdims=True)
d1, d2, u1, u2 = nl[:, 3:6], nl[:, 6:9], nl[:, 9:11], nl[:, 11:13]
a, b2 = np.cross(d2, n), np.cross(n, d1)
sg = np.sign((d1 * a).sum(1))[:, None]
T = (a * u1[:, :1] + b2 * u2[:, :1]) * sg
B = (a * u1[:, 1:] + b2 * u2[:, 1:]) * sg
k = 1 / np.sqrt(np.maximum(np.maximum((T * T).sum(1), (B * B).sum(1)), 1e-20))[:, None]
M = np.stack([T * k, B * k, n], 2)
h = hi[ok][:, :3]
h /= np.maximum(np.linalg.norm(h, axis=1, keepdims=True), 1e-9)
x = np.linalg.solve(M + np.eye(3) * 1e-9, h[..., None])[..., 0]
x /= np.linalg.norm(x, axis=1, keepdims=True)
bad = x[:, 2] < 0.15
x[bad] = [0, 0, 1]
print('relieve', round(time.time() - t0, 1), 'inclinación media', np.degrees(np.arccos(np.clip(x[:, 2], -1, 1))).mean().round(1), 'descartados', bad.mean().round(4))
img = np.zeros((SIZE * 2, SIZE * 2, 3))
img[..., 2] = 0
occ = np.clip(hi[ok][:, 3], 0, 1) ** 0.9 * (0.42 + 0.58 * np.clip(hi[ok][:, 4], 0, 1) ** 0.8)
img[ok] = np.c_[x[:, :2], FLOOR + (1 - FLOOR) * occ]
ix = distance_transform_edt(~ok, return_distances=False, return_indices=True)
img = img[ix[0], ix[1]]
img = img.reshape(SIZE, 2, SIZE, 2, 3).mean((1, 3))
small = ok.reshape(SIZE, 2, SIZE, 2).any((1, 3))
edge = np.ones_like(small)
edge[1:-1, 1:-1] = small[1:-1, 1:-1]
room = distance_transform_edt(~edge)
# Un parche liso para la tela sin relieve propio (buzo y pantalón del cuerpo técnico), en el hueco más grande que dejan las piezas.
y, x_ = np.unravel_index(room.argmax(), room.shape)
r_ = min(14, int(room[y, x_]) - 2)
img[y - r_ : y + r_ + 1, x_ - r_ : x_ + r_ + 1] = (0, 0, 1.0)
smooth_spot = ((x_ + 0.5) / SIZE, (y + 0.5) / SIZE)
print('parche liso', smooth_spot, 'radio', r_)
q = np.zeros_like(img)
q[..., :2] = img[..., :2] * 0.5 + 0.5
q[..., 2] = img[..., 2]
from PIL import Image

Image.fromarray((np.clip(q[::-1], 0, 1) * 255 + 0.5).astype(np.uint8)).save('detalle.png')
Image.open('detalle.png').save('detalle.jpg', quality=90, subsampling=0)
import os

print('jpg', os.path.getsize('detalle.jpg'), 'png', os.path.getsize('detalle.png'))
for o in out:
    q = o['u'][:, 0, 0]
    o['u'][q == -2] = smooth_spot
import pickle

pickle.dump(dict(out=out, bones=bones, parts=PARTS + ['manga', 'pantalon'] + traje.NAMES, region=REGION), open('baja.pkl', 'wb'))
print(
    'listo',
    round(time.time() - t0, 1),
    'triángulos',
    [
        sum(
            len(o['t']) * (1 if PARTS[o['part']] in ('camiseta', 'short', 'cuello') else 2)
            for o in out
            if o['lod'] == l and o['part'] < len(PARTS) and PARTS[o['part']] != 'guante'
        )
        for l in LEVELS
    ],
)
