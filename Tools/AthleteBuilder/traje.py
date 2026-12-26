"""traje.py: la ropa de los DT. El saco (con solapas, camisa, corbata, botones y bolsillos), la campera deportiva (cierre, cuello alto y franjas) y el pantalón con franja. Lo llama baja.py."""

import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

NAMES = ['saco', 'campera', 'jogging']
BUTTON, NECK, OPEN, SHUT = 1.100, 1.500, 0.080, 0.0015  # alturas del botón y del cuello (m), y media abertura arriba y en el botón
HEM, TRIM = 0.800, 0.812
ss = lambda x, a, b: (lambda t: t * t * (3 - 2 * t))(np.clip((np.asarray(x, float) - a) / (b - a), 0, 1))


def gap(y):
    """Media abertura del saco a una altura: la V de las solapas y, abajo del botón, los delanteros que se separan."""
    y = np.asarray(y, float)
    return np.where(y > BUTTON, SHUT + (y - BUTTON) / (NECK - BUTTON) * (OPEN - SHUT), SHUT + np.clip((BUTTON - y) / (BUTTON - HEM), 0, 1) ** 2.2 * 0.045)


class Surface:
    """Una prenda liviana sobre la que se apoyan las otras piezas: cada punto que se apoya toma los huesos del lugar donde cae, así se mueven juntos."""

    def __init__(s, v, t, W):
        s.v, s.t, s.W = v, t, W
        s.tree = BVHTree.FromPolygons(v.tolist(), t.tolist())

    def hit(s, origin, toward, lift):
        d = np.array(toward, float)
        d /= np.linalg.norm(d)
        at, n, i, _ = s.tree.ray_cast(Vector(np.array(origin, float).tolist()), Vector(d.tolist()))
        if at is None:
            at, n, i, _ = s.tree.find_nearest(Vector(np.array(origin, float).tolist()))
        p = np.array(at)
        n = np.array(n)
        n = n if n @ d < 0 else -n
        a, b, c = s.v[s.t[i]]
        k = np.linalg.lstsq(np.r_[np.stack([a, b, c], 1), [[1, 1, 1]]], np.r_[p, 1], rcond=None)[0]
        w = np.maximum(k @ s.W[s.t[i]], 0)
        return p - d * lift, w / w.sum()

    def front(s, x, y, lift):
        """Punto a la vista desde adelante."""
        return s.hit((x, y, 0.6), (0, 0, -1), lift)

    def around(s, degrees, y, lift, z=-0.015):
        """Punto a la vista desde un rumbo (0 = adelante, 90 = izquierda)."""
        a = np.radians(degrees)
        o = np.array([np.sin(a), 0, np.cos(a)])
        return s.hit(o * 0.7 + [0, y, z], -o, lift)

    def slope(s, neck, degrees, y, far, lift):
        """Punto a cierta distancia del cuello bajando por el hombro: un rayo de costado pegaría en la punta del hombro."""
        a = np.radians(degrees)
        o = np.array([np.sin(a), 0, np.cos(a)])
        m = (o + [0, 1, 0]) / np.sqrt(2)
        c = neck.around(degrees, y, 0, -0.012)[0] + (o - [0, 1, 0]) * far / np.sqrt(2)
        p, w = s.hit(c + m * 0.12, -m, lift)
        if np.linalg.norm(p - c) > 0.045:  # el rayo pasó por encima del borde: ahí la pieza se apoya en el cuello
            near = np.array(s.tree.find_nearest(Vector(c.tolist()))[0])
            p, w = c + m * (lift + 0.004), s.hit(near + m * 0.02, -m, 0)[1]
        return p, w


class Kit:
    """Junta las piezas de una prenda."""

    def __init__(s, normals):
        s.V, s.N, s.T, s.W, s.R, s.count, s.normals = [], [], [], [], [], 0, normals

    def add(s, v, t, W, region, n=None):
        t = np.asarray(t)
        s.V.append(v)
        s.N.append(s.normals(v, t) if n is None else n)
        s.T.append(t + s.count)
        s.W.append(W)
        s.R.append(np.full(len(t), region) if np.isscalar(region) else region)
        s.count += len(v)

    def grid(s, rows, region, out, closed=False):
        """Tira de filas de (punto, huesos); out: hacia dónde mira (función del centro de cada triángulo)."""
        m = len(rows[0])
        v = np.array([p for r in rows for p, _ in r])
        W = np.array([w for r in rows for _, w in r])
        t = []
        for j in range(len(rows) - 1):
            for i in range(m if closed else m - 1):
                a, b = j * m + i, j * m + (i + 1) % m
                t += [(a, b, b + m), (a, b + m, a + m)]
        t = np.array(t)
        f = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
        if (f * out(v[t].mean(1))).sum() < 0:
            t = t[:, ::-1]
        s.add(v, t, W, region)

    def result(s):
        t = np.concatenate(s.T)
        return dict(v=np.concatenate(s.V), n=np.concatenate(s.N), t=t, W=np.concatenate(s.W), reg=np.concatenate(s.R), u=np.full((len(t), 3, 2), -2.0))


def compact(v, W, t, *more):
    k = np.unique(t)
    m = np.zeros(len(v), int)
    m[k] = np.arange(len(k))
    return (v[k], W[k], m[t]) + tuple(x[k] for x in more)


AHEAD = lambda c: np.tile([0, 0, 1.0], (len(c), 1))
OUTWARD = lambda c: (c - [0, 0, -0.015]) * [1, 0, 1]


def base(g, name, target, lod, passes):
    """Prenda larga aligerada, con sus pesos y la normal de la malla fina."""
    v, f, z = g['alta'].load(name)
    f = g['tri_of'](np.array([list(q) if len(q) == 4 else list(q) + [-1] for q in f]))
    v = g['ironed'](v, f, passes)
    tree = g['cKDTree'](v)
    fine = g['smooth_normals'](v, f)
    a, t = g['lighten'](v, f, target, lod, False)
    sl = z['sl'][tree.query(a)[1]]
    if not lod:
        a, t, _ = g['level'](a, t, sl[t].max(1) < 0.5)
    near = tree.query(a)[1]
    sl = z['sl'][near]
    W = g['clothes'](a, g['weigh'](a, sl, 0.02), g['armhole'](v, f, z['sl'])[near], True)
    return a, t, W, (lambda p: fine[tree.query(p)[1]]), (lambda p: z['sl'][tree.query(p)[1]])


def arm_frame(g, v):
    """Eje del brazo más cercano a cada punto: lugar sobre el eje, distancia desde el codo hacia la mano y vector que sale del eje."""
    B, ID = g['bones'], g['ID']
    side = np.where(v[:, 0] > 0, 'L', 'R')
    axis, down = np.zeros_like(v), np.zeros(len(v))
    for s in 'LR':
        sh, el, wr = (B[ID[n + s]] for n in ('Shoulder', 'Elbow', 'Wrist'))
        u, w = (el - sh) / np.linalg.norm(el - sh), (wr - el) / np.linalg.norm(wr - el)
        m = side == s
        q = (v[m] - el) @ w
        axis[m] = np.where((q > 0)[:, None], el + q[:, None] * w, sh + ((v[m] - sh) @ u)[:, None] * u)
        down[m] = q
    return axis, down, v - axis


def jacket(g, level):
    lod = min(level, 1)  # la intermedia tiene las mismas piezas que la de lejos, con más puntos
    R, kit = g['REGION'], Kit(g['smooth_normals'])
    v, t, W, fine, sleeve = base(g, 'saco', (1800, 640, 260)[level], lod, 30)
    own = Surface(v, t, W)
    # Puño de la camisa: lo último de la manga.
    B, ID = g['bones'], g['ID']
    sl = sleeve(v)
    _, down, _ = arm_frame(g, v)
    end = np.percentile(down[sl > 0.5], 99) - 0.020
    # Puño y ruedo parejos: se recorta el borde que dejó la tela.
    v, W, t = g['split'](v, W, t, None, None, None, True, np.where(sl > 0.5, end - down, 1.0))
    c = v[t].mean(1)
    t = t[(sleeve(c) < 0.5) | (arm_frame(g, c)[1] < end)]
    v, W, t = g['split'](v, W, t, None, None, None, True, v[:, 1] - TRIM)
    t = t[v[t].mean(1)[:, 1] > TRIM]
    v, W, t = compact(v, W, t)
    if not lod:
        v, W, t = g['split'](v, W, t, None, None, None, True, np.where(sleeve(v) > 0.5, arm_frame(g, v)[1] - (end - 0.014), -1.0))
    # Los delanteros abiertos.
    for s in (1, -1):  # un corte por cada borde: con el valor absoluto, un triángulo que cruza el medio no se cortaba
        v, W, t = g['split'](v, W, t, None, None, None, True, v[:, 0] * s - gap(v[:, 1]))
    c = v[t].mean(1)
    t = t[(c[:, 2] < 0) | (np.abs(c[:, 0]) > gap(c[:, 1]))]
    v, W, t = compact(v, W, t)
    c = v[t].mean(1)
    arm = sleeve(c) > 0.5
    reg = np.where(arm, R['sleeve'], R['shirt'])
    if not lod:
        reg[arm & (arm_frame(g, c)[1] > end - 0.014)] = R['collar']
    kit.add(v, t, W, reg, fine(v))
    # Camisa: lo que asoma por la abertura.
    n = (7, 5, 3)[level]
    under = lambda ys: [[own.front(x * (gap(y) + 0.030), min(y, 1.480), -0.008) for x in np.linspace(-1, 1, n)] for y in ys]
    bib = under(np.linspace(1.07, 1.480, (11, 6, 4)[level]))
    kit.grid(bib + [[(g['BODY_SURFACE'].front(x * 0.070, 1.512, 0.004)[0], w) for x, (_, w) in zip(np.linspace(-1, 1, n), bib[-1])]], R['collar'], AHEAD)  # y termina debajo del cuello
    kit.grid(under((0.86, 0.96, 1.07)), R['shorts'], AHEAD)
    # Corbata: nudo y pala.
    blade = [(1.522, 0.0185, 0.0085), (1.504, 0.0190, 0.0125), (1.482, 0.0175, 0.0135), (1.464, 0.0120, 0.008), (1.444, 0.0150, 0.002), (1.33, 0.021, -0.001), (1.22, 0.028, -0.002), (1.13, 0.033, -0.004), (1.055, 0.034, -0.007)]
    blade = blade if not lod else [blade[i] for i in (0, 3, 6, 8)]
    chest = lambda x, y, up: own.front(x, y, up) if y < 1.49 else (g['BODY_SURFACE'].front(x, y, up + 0.004)[0], own.front(x, 1.47, 0)[1])  # arriba ya no hay saco: el nudo se apoya en el cuello
    kit.grid([[chest(x * w, y, up + (0.004 if x == 0 else -0.001) + 0.002 * lod) for x in (-1, -0.55, 0, 0.55, 1)[:: 1 + lod]] for y, w, up in blade], R['tie'], AHEAD)
    # Cuello de la camisa, doblado, con las puntas a los lados del nudo.
    high = lambda a: 1.527 + 0.079 * ss(abs(a), 10, 120)
    skin = g['BODY_SURFACE']
    turn = np.linspace(3.5, 356.5, (25, 15, 9)[level])
    rows = [[], [], [], []]
    for a in turn:
        a = a if a < 180 else a - 360
        y, point = high(a), 1 - ss(abs(a), 22, 60)
        for k, (drop, lift) in enumerate(((0.028, 0.004), (0.004, 0.0075), (0.0, 0.0105))):
            p, _ = skin.around(a, y - drop, lift, -0.012)
            rows[k].append((p, None))
        back, w = own.slope(skin, a, y - 0.024, 0.019, 0.0035)
        tip, wt = own.front(np.sign(a) * (0.016 + 0.024 * min(1, abs(a) / 22)), 1.470 + 0.02 * ss(abs(a), 20, 50), 0.0045)
        low, w = back * (1 - point) + tip * point, w * (1 - point) + wt * point
        rows[3].append((low, w))
    neck = np.zeros(W.shape[1])
    neck[ID['Chest']], neck[ID['Neck']] = 0.55, 0.45
    rows = [[(p, neck if w is None else w * 0.5 + neck * 0.5) for p, w in r] for r in rows]
    kit.grid(rows if not lod else [rows[1], rows[3]], R['collar'], OUTWARD)
    # Solapas y cuello del saco.
    for s in (1, -1):
        cut = [(0, 0.0), (0.12, 0.018), (0.3, 0.036), (0.5, 0.050), (0.68, 0.060), (0.76, 0.064), (0.795, 0.036)] if not lod else [(0, 0.004), (0.5, 0.050), (0.76, 0.064), (0.795, 0.036)]
        rows = []
        for k, w in cut:
            y = BUTTON + (NECK - BUTTON) * k
            x = gap(y)
            rows.append([own.front(s * (x + w * q - 0.0015), y + (0.012 if k > 0.7 and q == 1 and w > 0.05 else 0), (0.0015 + 0.0050 * h) * (1 + lod)) for q, h in ((0, 0.4), (0.5, 1.1), (1, 0.7))])
        kit.grid(rows, R['lapel'], AHEAD)
    around = []
    for a in np.linspace(24, 336, (23, 15, 9)[level]):
        a = a if a < 180 else a - 360
        side, f = np.sign(a), 1 - ss(abs(a), 24, 62)
        y = 1.498 + 0.090 * ss(abs(a), 24, 125)
        inner, w0 = own.slope(skin, a, y, 0.008, 0.009 + 0.004 * lod)
        mid, w2 = own.slope(skin, a, y, 0.027, 0.0105)
        outer, w1 = own.slope(skin, a, y, 0.053, 0.006 + 0.005 * lod)
        if f > 0:
            yk = BUTTON + (NECK - BUTTON) * 0.82
            fi, wi = own.front(side * (gap(yk) - 0.0015), yk, 0.005)
            fo, wo = own.front(side * (gap(yk) + 0.050), yk + 0.004, 0.0065)
            inner, w0, outer, w1 = inner * (1 - f) + fi * f, w0 * (1 - f) + wi * f, outer * (1 - f) + fo * f, w1 * (1 - f) + wo * f
        mid = mid * (1 - f) + ((inner + outer) / 2 + (0, 0, 0.002)) * f
        around.append([(inner, w0), (mid, w0 * 0.5 + w1 * 0.5), (outer, w1)])
    kit.grid([[r[k] for r in around] for k in ((0, 1, 2) if not lod else (0, 2))], R['lapel'], lambda c: OUTWARD(c) + [0, 0.15, 0])
    if lod:
        return kit.result()
    # Botones, tapas de los bolsillos y pañuelo.
    for x, y in ((0.013, BUTTON - 0.012), (float(gap(1.0)) + 0.016, 1.0)):
        ring = [own.front(x + 0.0085 * np.cos(a), y + 0.0085 * np.sin(a), 0.0035) for a in np.arange(8) * np.pi / 4]
        c0 = own.front(x, y, 0.0055)
        kit.add(np.array([c0[0]] + [p for p, _ in ring]), [(0, 1 + i, 1 + (i + 1) % 8) for i in range(8)], np.array([c0[1]] + [w for _, w in ring]), R['button'])
    for s in (1, -1):
        rows = [[own.around(s * a, y - 0.010 * (a - 36) / 32, up) for a in np.linspace(36, 68, 6)] for y, up in ((0.958, 0.0005), (0.955, 0.0045), (0.914, 0.0040))]
        kit.grid(rows, R['lapel'], OUTWARD)
    pocket = np.linspace(0.103, 0.163, 4)
    kit.grid([[own.front(x, y + (x - 0.103) * 0.16, up) for x in pocket] for y, up in ((1.327, 0.0065), (1.308, 0.0045))], R['lapel'], AHEAD)
    kit.grid([[own.front(x, y + (x - 0.103) * 0.16, up) for x in (0.108, 0.120, 0.132, 0.146, 0.158)] for y, up in ((1.343, 0.0045), (1.326, 0.0055))], R['collar'], AHEAD)
    return kit.result()


STRIPE, ZIP = 0.010, 0.0035  # media franja y medio cierre (m)


def track_top(g, level):
    lod = min(level, 1)
    R, kit = g['REGION'], Kit(g['smooth_normals'])
    v, t, W, fine, sleeve = base(g, 'manga', (1300, 520, 220)[level], lod, 12)
    own = Surface(v, t, W)

    def stripe(p):
        """Franja del hombro al puño, por afuera del brazo."""
        axis, _, out = arm_frame(g, p)
        side = np.sign(p[:, 0])
        k = np.where(sleeve(p) > 0.5, out[:, 0] * side, p[:, 1] - 1.47) > 0
        return k & (np.abs(p[:, 0]) > 0.085), p[:, 2] - np.interp(np.abs(p[:, 0]), [0.17, 0.21], [-0.012, 0]) - axis[:, 2] * ss(np.abs(p[:, 0]), 0.17, 0.21)

    for s in (1, -1):
        v, W, t = g['split'](v, W, t, None, None, None, True, stripe(v)[1] * s - STRIPE)
        if not lod:
            v, W, t = g['split'](v, W, t, None, None, None, True, v[:, 0] * s - ZIP)
    c = v[t].mean(1)
    reg = np.where(sleeve(c) > 0.5, R['sleeve'], R['shirt'])
    own_, off = stripe(c)
    reg[(own_ & (np.abs(off) < STRIPE)) | ((c[:, 2] > 0) & (np.abs(c[:, 0]) < ZIP) & (lod == 0))] = R['trim']
    kit.add(v, t, W, reg, fine(v))
    # Cuello alto, abierto un dedo adelante.
    skin, ID = g['BODY_SURFACE'], g['ID']
    neck = np.zeros(W.shape[1])
    neck[ID['Chest']], neck[ID['Neck']] = 0.5, 0.5
    rows = [[], [], [], []]
    for a in np.linspace(5, 355, (25, 15, 9)[level]):
        a = a if a < 180 else a - 360
        k = ss(abs(a), 5, 130)
        low, w = own.slope(skin, a, 1.507 + 0.080 * k, 0.020, 0.0025)
        rows[0].append((low, w))
        for r, (up, lift) in enumerate(((0.022, 0.012), (0.045, 0.014), (0.030, 0.009))):
            p, _ = skin.around(a, 1.507 + 0.080 * k + up, lift + 0.007 * (1 - k), -0.012)
            rows[r + 1].append((p, w * 0.4 + neck * 0.6))
    rows = rows if not lod else [rows[0], rows[2]]
    kit.grid(rows[:3], R['sleeve'], OUTWARD)
    if not lod:
        kit.grid(rows[2:], R['trim'], lambda c: -OUTWARD(c))
        x = np.array([-0.0035, 0.0035])
        kit.grid([[own.front(q, y, 0.004) for q in x] for y in (1.492, 1.462)], R['button'], AHEAD)  # el tirador del cierre
    return kit.result()


def track_trousers(g, lod):
    o = next(o for o in g['out'] if o['part'] == len(g['PARTS']) + 1 and o['lod'] == lod)
    B, ID = g['bones'], g['ID']

    def stripe(p):
        s = np.where(p[:, 0] > 0, 1, -1)
        z = np.interp(p[:, 1], [B[ID['AnkleL']][1], B[ID['KneeL']][1], B[ID['HipL']][1]], [B[ID['AnkleL']][2], B[ID['KneeL']][2], B[ID['HipL']][2]])
        x = np.interp(p[:, 1], [B[ID['AnkleL']][1], B[ID['HipL']][1]], [B[ID['AnkleL']][0], B[ID['HipL']][0]])
        return p[:, 0] * s > x, p[:, 2] - z

    v, W, t = o['v'], o['W'], o['t']
    for s in (1, -1):
        v, W, t = g['split'](v, W, t, None, None, None, True, stripe(v)[1] * s - STRIPE)
    tree = g['cKDTree'](o['v'])
    d, i = tree.query(v, k=3)
    n = (o['n'][i] / np.maximum(d, 1e-6)[..., None]).sum(1)
    n /= np.linalg.norm(n, axis=1, keepdims=True)
    own_, off = stripe(v[t].mean(1))
    reg = np.where(own_ & (np.abs(off) < STRIPE), g['REGION']['trim'], g['REGION']['shorts'])
    return dict(v=v, n=n, t=t, W=W, reg=reg, u=np.full((len(t), 3, 2), -2.0))


def build(g):
    g = dict(g)
    f = np.array([q for q in g['b'].faces('body')])
    tri = np.concatenate([f[:, [0, 1, 2]], f[:, [0, 2, 3]]]) if f.ndim == 2 else np.array([t for q in f for t in ([q[:3], [q[0], q[2], q[3]]] if len(q) == 4 else [q])])
    keep = (g['ARM'][tri].max(1) < 0.2) & (g['BODY'][tri][:, :, 1].min(1) > 1.3)
    g['BODY_SURFACE'] = Surface(g['BODY'], tri[keep], g['BW'])
    for lod in g['LEVELS']:
        yield 'saco', lod, jacket(g, lod)
        yield 'campera', lod, track_top(g, lod)
        yield 'jogging', lod, track_trousers(g, lod)
