"""exporta.py <carpeta destino>: junta la ropa, la cabeza y el pelo en athlete.bytes (mallas) y detail.jpg (2048×1024: ropa | cara y pelo)."""

import sys, struct, pickle, os
import numpy as np, pelo, pose
from PIL import Image

dst = sys.argv[1]
os.makedirs(dst, exist_ok=True)
B = pickle.load(open('baja.pkl', 'rb'))
C = pickle.load(open('cabeza.pkl', 'rb'))
FLIP = np.array([-1.0, 1, 1])
out = bytearray(b'ATH1')
w = lambda f, *a: out.extend(struct.pack('<' + f, *a))
arr = lambda a, t: out.extend(np.ascontiguousarray(np.asarray(a), dtype=t).tobytes())
# ---- Imagen: a la izquierda la ropa (1024²); a la derecha, arriba la cara (relieve | máscaras) y abajo el relieve del pelo (lacio | rizado).
load = lambda n: np.asarray(Image.open(n).convert('RGB'))[::-1] / 255.0
A = np.zeros((1024, 2048, 3))
A[:, :1024] = load('detalle.png')
A[512:, 1024:1536] = load('cabeza-relieve.png')
A[512:, 1536:] = load('cabeza-mascaras.png')
fl = A[512:, 1024:1536, 2].copy()
q = int(C['eye_at'][0] * 1024 + 0.5)
A[512:, 1024:1536, 2] = 0.40 + 0.60 * fl
A[1024 - q :, 1024 : 1024 + q, 2] = fl[512 - q :, :q]  # el ojo guarda su negro
for kind in (0, 1):
    r = pelo.cached(kind)
    A[:512, 1024 + 512 * kind : 1536 + 512 * kind] = np.concatenate([r[..., :2] * 0.5 + 0.5, r[..., 2:]], -1)
im = Image.fromarray((np.clip(A[::-1], 0, 1) * 255 + 0.5).astype(np.uint8))
im.save('atlas.png')
im.save(os.path.join(dst, 'detail.jpg'), quality=89, subsampling=0)
U = lambda u: np.clip(np.asarray(u) * [0.5, 1] * 65535 + 0.5, 0, 65535)
UH = lambda u: np.clip((np.asarray(u) * [0.25, 0.5] + [0.5, 0.5]) * 65535 + 0.5, 0, 65535)
arr(B['bones'] * FLIP, 'f4')


TRUNK = [pose.NAMES.index(n) for n in ('Pelvis', 'Spine', 'Chest', 'Neck')]
HALF = {pose.NAMES.index(n): len(pose.NAMES) + i for i, n in enumerate(('ShoulderL', 'ShoulderR', 'HipL', 'HipR'))}  # el mismo orden que SkinnedBodyGeometry.HalfTurnBones


def two(W):
    """
    Los dos huesos que mueven cada punto y cuánto pesa el primero. Entre el tronco y un brazo o un muslo se pasa por el hueso auxiliar de esa articulación, que gira la mitad: la tela
    del medio gira entera con él en vez de promediar dos posiciones opuestas, que con el brazo en alto la estrangulaba.
    """
    o = np.argsort(-W, 1, kind='stable')[:, :2]
    a, b = np.take_along_axis(W, o, 1).T
    k = a / np.maximum(a + b, 1e-9)
    for limb, half in HALF.items():
        for i in (0, 1):
            m = (o[:, i] == limb) & np.isin(o[:, 1 - i], TRUNK) & (k <= 0.995)
            s = np.where(i == 0, k, 1 - k)[m]  # cuánto va con el brazo o el muslo
            o[m] = np.where((s > 0.5)[:, None], [[half, limb]], np.c_[o[m, 1 - i], np.full(len(s), half)])
            k[m] = np.where(s > 0.5, 2 - 2 * s, 1 - 2 * s)
    flip = k < 0.5
    o[flip], k[flip] = o[flip][:, ::-1], 1 - k[flip]
    one = k > 0.995
    return o[:, 0], np.where(one, o[:, 0], o[:, 1]), np.where(one, 255, np.clip(np.round(k * 255), 128, 255))


Q = lambda p: np.round(np.asarray(p) * 16384).astype(int)


def unique(rows):
    u, first, inv = np.unique(rows, axis=0, return_index=True, return_inverse=True)
    return first, inv.ravel()


def friendly(tri, size=16):
    """Orden de triángulos que más aprovecha los últimos vértices que calculó la placa (Forsyth): cada uno se calcula casi una sola vez por dibujo."""
    count = int(tri.max()) + 1
    users = [[] for _ in range(count)]
    for i, q in enumerate(tri):
        for x in q:
            users[x].append(i)
    place = [-1] * count

    def score(x):
        if not users[x]:
            return -1.0
        fresh = 0.0 if place[x] < 0 else 0.75 if place[x] < 3 else (1 - (place[x] - 3) / (size - 3)) ** 1.5
        return fresh + 2.0 * len(users[x]) ** -0.5  # primero los que ya están a mano y los que casi no tienen más triángulos

    worth = [score(x) for x in range(count)]
    total_ = np.array([sum(worth[x] for x in q) for q in tri])
    cache, order, best = [], [], -1
    while len(order) < len(tri):
        if best < 0:
            best = int(np.argmax(total_))
        order.append(best)
        total_[best] = -np.inf
        for x in tri[best]:
            users[x].remove(best)
        cache = list(tri[best]) + [x for x in cache if x not in tri[best]]
        for i, x in enumerate(cache):
            place[x] = i if i < size else -1
            worth[x] = score(x)
        best, top = -1, -np.inf
        for x in cache:
            for i in users[x]:
                total_[i] = sum(worth[y] for y in tri[i])
                if total_[i] > top:
                    best, top = i, total_[i]
        cache = cache[:size]
    return tri[order]


def renumber(tri, count):
    """Numera los vértices en el orden en que aparecen; devuelve los triángulos y de qué vértice sale cada uno."""
    order, source = np.full(count, -1), []
    for x in tri.ravel():
        if order[x] < 0:
            order[x] = len(source)
            source.append(x)
    return order[tri], np.array(source)


w('B', len(B['parts']))
total = [0, 0, 0]
for lod in (0, 1, 2):
    for pi, name in enumerate(B['parts']):
        o = next(q for q in B['out'] if q['part'] == pi and q['lod'] == lod)
        t, u = o['t'], U(o['u']).astype(int)
        b0, b1, k = two(o['W'])
        corner = t.ravel()
        rows = np.c_[corner, u.reshape(-1, 2), np.repeat(o['reg'], 3)]
        first, inv = unique(rows)
        src = corner[first]
        tri, back = renumber(friendly(inv.reshape(-1, 3)[:, ::-1]), len(first))
        n, src, R = len(back), src[back], rows[first][back]
        w('HH', n, len(tri))
        arr(Q(o['v'][src] * FLIP), 'i2')
        arr(np.round(o['n'][src] * FLIP * 127), 'i1')
        arr(R[:, 1:3], 'u2')
        arr(b0[src], 'u1')
        arr(b1[src], 'u1')
        arr(k[src], 'u1')
        arr(R[:, 3], 'u1')
        arr(tri, 'u2')
        total[lod] += len(tri)
# ---- Cabezas.
faces = len(C['eyes'])
w('B', faces)
arr(C['eyes'] * FLIP, 'f4')
ex, ey, eh = C['eye_at']
w('5f', C['eye_radius'], ex * 0.25 + 0.5, ey * 0.5 + 0.5, eh * 0.25, eh * 0.5)
for l in C['lods']:
    t, u = l['t'], UH(l['u']).astype(int)
    corner = t.ravel()
    rows = np.c_[corner, u.reshape(-1, 2)]
    first, inv = unique(rows)
    tri, back = renumber(friendly(inv.reshape(-1, 3)[:, ::-1]), len(first))
    first = first[back]
    src = corner[first]
    b0, b1, k = two(l['w'])
    nw = l['pos'].shape[1]
    cols = l['cols']
    ng = l['grid'].shape[1]
    w('HHHBB', nw, len(first), len(t), cols, ng // cols)
    arr(b0, 'u1')
    arr(b1, 'u1')
    arr(k, 'u1')
    arr(np.clip(np.round(l['dh'] * 1000), -127, 127), 'i1')
    arr(np.round(l['beard'] * 255), 'u1')
    arr(src, 'u2')
    arr(rows[first][:, 1:3], 'u2')
    arr(tri, 'u2')
    arr(np.clip(l['grid_uv'] * 65535, 0, 65535), 'u2')
    arr(np.round(l['grid_dh']), 'u1')
    for f in range(faces):
        arr(Q(l['pos'][f] * FLIP), 'i2')
        arr(Q(l['grid'][f] * FLIP), 'i2')
    print('cabeza', nw, 'v', len(first), 'v con uv', len(t), 't', 'pelo', cols, ng // cols)
open(os.path.join(dst, 'athlete.bytes'), 'wb').write(out)
print('athlete.bytes', len(out), 'detail.jpg', os.path.getsize(os.path.join(dst, 'detail.jpg')), 'triángulos en archivo', total)
