"""alta.py: junta las piezas finas, define paños y costuras, despliega (UV), empaca y hornea la oclusión. Guarda alta.npz."""

import sys, time
import numpy as np, bpy, mh, prendas, bmesh, ropa
from ropa import normals, smooth, zup, back

t0 = time.time()
c = np.load('cuerpo.npz')
bones = c['bones']
b = mh.Base()
ropa.clear()
PARTS = ['camiseta', 'short', 'media', 'rodilla', 'antebrazo', 'mano', 'guante', 'botin', 'cuello']
ss = lambda x, a, b: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
SCALE = dict(camiseta=1.0, short=0.95, media=0.95, rodilla=0.8, antebrazo=1.0, mano=1.7, guante=1.5, botin=1.45, cuello=1.35)


HEM, HEM_SIDE = 0.876, 0.014  # ruedo de la camiseta (m): a la altura de la cadera, un poco más alto a los costados

JACKET_HEM = 0.800  # el saco tapa la cadera


def shorten(v, f, *per_point, hem=HEM):
    """Corta la camiseta a la altura del ruedo: la simulada llega a medio muslo y parecía una túnica."""
    v = v.copy()
    line = hem + HEM_SIDE * np.clip(np.abs(v[:, 0]) / 0.18, 0, 1) ** 2
    d = v[:, 1] - line
    d[np.abs(v[:, 0]) > 0.215] = 1
    keep = [q for q in f if (d[q] > 0).any()]
    below = np.unique([i for q in keep for i in q if d[i] <= 0])
    v[below, 1] = line[below]
    ids = np.unique(np.concatenate([np.array(q) for q in keep]))
    mp = -np.ones(len(v), int)
    mp[ids] = np.arange(len(ids))
    return (v[ids], [[int(mp[i]) for i in q] for q in keep]) + tuple(p[ids] for p in per_point)


CROTCH, APART = 0.855, 0.004


def separate(v, f):
    """Separa las dos piernas del short: en la simulación los ruedos se cruzan por el medio y con el cuerpo en movimiento quedaba una tela tendida entre las piernas."""
    v = v.copy()
    low = v[:, 1] < CROTCH
    root = np.arange(len(v))

    def top(i):
        while root[i] != i:
            root[i] = root[root[i]]
            i = root[i]
        return i

    for q in f:
        if low[q].all():
            r = top(q[0])
            [root.__setitem__(top(i), r) for i in q[1:]]
    lab = np.array([top(i) if low[i] else -1 for i in range(len(v))])
    big = [k for k in np.argsort(-np.bincount(lab[low], minlength=len(v)))[:2]]
    k = 1 - ss(v[:, 1], CROTCH - 0.03, CROTCH)
    for b_ in big:
        m = lab == b_
        sd = np.sign(np.median(v[m, 0]))
        x = np.maximum(v[m, 0] * sd, APART)
        print('pierna del short', sd, m.sum(), 'cruzados', (v[m, 0] * sd < 0).sum(), 'hasta', -(v[m, 0] * sd).min().round(4))
        v[m, 0] = sd * (x * k[m] + v[m, 0] * sd * (1 - k[m]))
    return v


def load(n):
    z = np.load(f'ropa-{n}.npz')
    v, f = z['v'], [[int(i) for i in q if i >= 0] for q in z['f']]
    if n in ('short', 'pantalon'):
        return separate(v, f), f, z
    if n not in ('camiseta', 'manga', 'saco'):
        return v, f, z
    v, f, sl = shorten(v, f, z['sl'], hem=JACKET_HEM if n == 'saco' else HEM)
    return v, f, dict(v=v, sl=sl)


def sub(v, f, keep):
    """Se queda con las caras donde keep(centro)."""
    cen = np.array([v[q].mean(0) for q in f])
    k = keep(cen)
    g = [q for q, a in zip(f, k) if a]
    ids = np.unique(np.concatenate([np.array(q) for q in g]))
    mp = -np.ones(len(v), int)
    mp[ids] = np.arange(len(ids))
    return v[ids], [[int(mp[i]) for i in q] for q in g]


def vote(f, lab, times=6):
    """Quita dientes y caras sueltas del límite entre paños."""
    e = {}
    for i, q in enumerate(f):
        for j in range(len(q)):
            e.setdefault((min(q[j], q[(j + 1) % len(q)]), max(q[j], q[(j + 1) % len(q)])), []).append(i)
    p = np.array([x for x in e.values() if len(x) == 2])
    n = lab.max() + 1
    for _ in range(times):
        c = np.zeros((len(f), n))
        c[np.arange(len(f)), lab] += 1.5
        np.add.at(c, (p[:, 0], lab[p[:, 1]]), 1)
        np.add.at(c, (p[:, 1], lab[p[:, 0]]), 1)
        lab = c.argmax(1)
    return lab


sh, el, wr = bones[6], bones[7], bones[8]
fo = (wr - el) / np.linalg.norm(wr - el)
ua = (el - sh) / np.linalg.norm(el - sh)


def loop_of(v, f, key):
    """Borde abierto con mayor key(centro), ordenado."""
    nx = {}
    cnt = {}
    for q in f:
        for i in range(len(q)):
            k = (q[i], q[(i + 1) % len(q)])
            cnt[k] = 1
    for i, j in cnt:
        if (j, i) not in cnt:
            nx[i] = j
    out, seen = [], set()
    for s in nx:
        if s in seen:
            continue
        l = [s]
        seen.add(s)
        while nx.get(l[-1]) is not None and nx[l[-1]] not in seen:
            l.append(nx[l[-1]])
            seen.add(l[-1])
        out.append(l)
    return max((l for l in out if len(l) > 8), key=lambda l: key(v[l].mean(0)))


def resample(p, n, start):
    c = np.r_[p, p[:1]]
    s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(c, axis=0), axis=1))]
    i = int(np.argmin(((p - start) ** 2).sum(1)))
    q = (np.arange(n) * s[-1] / n + s[i]) % s[-1]
    return np.stack([np.interp(q, s, c[:, k]) for k in range(3)], 1)


def collar(loop, n, ribs):
    """Banda del cuello de la camiseta: tubo apoyado en el borde, de 1,7 cm, que se dobla hacia adentro. Devuelve v, f y UV propias."""
    r = resample(loop, n, np.array([0, 1.6, -0.2]))
    g = np.exp(-np.arange(-8, 9) ** 2 / (2 * (n / 60.0) ** 2 + 1e-9))
    g /= g.sum()
    k = max(1, n // 24)
    for _ in range(4):
        r = (np.roll(r, k, 0) + 2 * r + np.roll(r, -k, 0)) / 4
    cen = r.mean(0)
    axis = np.array([0, 1.0, 0.32])
    axis /= np.linalg.norm(axis)
    out = r - cen
    out -= (out @ axis)[:, None] * axis
    out /= np.linalg.norm(out, axis=1, keepdims=True)
    rows = []
    prof = (
        [(-0.0055, 0.0030), (-0.001, 0.0042), (0.006, 0.0040), (0.0125, 0.0020), (0.0150, -0.0012), (0.0135, -0.0040), (0.004, -0.0055)]
        if ribs
        else [(-0.0055, 0.0030), (0.006, 0.0042), (0.0150, 0.0004), (0.012, -0.0042)]
    )
    dense = [prof[0]] + [((1 - t) * a[0] + t * b[0], (1 - t) * a[1] + t * b[1]) for a, b in zip(prof, prof[1:]) for t in ((0.25, 0.5, 0.75, 1) if ribs else (1,))]
    for h, o in dense:
        rows.append(r + axis * h + out * (o + (0.0007 * np.sin(np.arange(n) * 2 * np.pi / n * ribs)[:, None] if ribs and h > -0.004 else 0)))
    v = np.concatenate(rows)
    m = len(rows)
    f = []
    for j in range(m - 1):
        for i in range(n):
            f.append([j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i])
    return v, f, m


if __name__ == '__main__':
    V, Fc, part, panel, off = [], [], [], [], 0
    loops = {}
    for pi, name in enumerate(PARTS):
        if name in ('antebrazo', 'mano'):
            v, f, _ = load('brazo')
            al = lambda p: (p - wr) @ fo
            v, f = sub(v, f, (lambda p: al(p) < 0.012) if name == 'antebrazo' else (lambda p: al(p) > -0.004))
        elif name == 'cuello':
            v0, f0, _ = load('camiseta')
            L = v0[loop_of(v0, f0, lambda p: p[1])]
            L = L if np.cross(L[len(L) // 4] - L.mean(0), L[len(L) // 2] - L.mean(0))[1] > 0 else L[::-1]
            np.save('borde-cuello.npy', L)
            v, f, rows = collar(L, 330, 110)
        else:
            v, f, z = load(name)
        # Orientación hacia afuera y paños.
        cen = np.array([v[q].mean(0) for q in f])
        n = normals(v, f)
        fn = np.array([n[q].mean(0) for q in f])
        lab = np.zeros(len(f), int)
        if name == 'camiseta':
            sl = np.array([z['sl'][q].mean() for q in f])
            arm = sl > 0.5
            for k, (s0, m) in enumerate(((6, cen[:, 0] > 0), (9, cen[:, 0] < 0))):
                a = (bones[s0 + 1] - bones[s0]) / np.linalg.norm(bones[s0 + 1] - bones[s0])
                q = cen - bones[s0]
                w = q - (q @ a)[:, None] * a
                lab[arm & m] = 2 + 2 * k + (w[arm & m][:, 2] < 0)
            side = np.interp(cen[:, 1], [0.8, 1.0, 1.2, 1.40, 1.50, 1.6], [-0.005, -0.005, -0.010, -0.018, -0.030, -0.030])
            lab[~arm] = (cen[~arm][:, 2] < side[~arm]) * 1
        elif name == 'short':
            lab = (cen[:, 0] < 0) * 2 + (cen[:, 2] < np.interp(cen[:, 1], [0.6, 0.85, 1.03], [-0.022, -0.01, -0.005])) * 1
        elif name == 'media':
            lab = (cen[:, 2] < np.interp(cen[:, 1], [0.06, 0.12, 0.3, 0.5], [-0.045, -0.045, -0.045, -0.03])) * 1
        elif name == 'rodilla':
            lab = (cen[:, 2] < -0.025) * 1
        elif name in ('antebrazo', 'mano', 'guante'):
            # Dorso y palma: la normal de la mano mira hacia afuera del cuerpo.
            out = np.cross(fo, np.array([0, 0, 1.0]))
            out = out if out[0] > 0 else -out
            if name == 'antebrazo':
                q = cen - el
                ax = np.where(((cen - el) @ fo > 0)[:, None], fo, ua)
                w = q - (q * ax).sum(1)[:, None] * ax
                lab = ((w @ out) < 0) * 1
            else:
                lab = ((fn @ out) < 0) * 1
        elif name == 'botin':
            cz = np.linspace(cen[:, 2].min(), cen[:, 2].max(), 30)
            xc = np.interp(cen[:, 2], cz, [(lambda q: (q.min() + q.max()) / 2)(cen[abs(cen[:, 2] - zz) < 0.01][:, 0]) for zz in cz])
            lab = np.where((fn[:, 1] < -0.55) & (cen[:, 1] < 0.025), 2, (cen[:, 0] < xc - 0.002) * 1)
        elif name == 'cuello':
            lab = np.zeros(len(f), int)
        if name != 'cuello':
            lab = vote(f, lab, 10 if name in ('mano', 'guante') else 6)
        V.append(v)
        Fc += [[i + off for i in q] for q in f]
        part += [pi] * len(f)
        panel += list(lab)
        off += len(v)
        print(name, len(v), 'paños', np.bincount(lab), flush=True)
    V = np.concatenate(V)
    part = np.array(part)
    panel = np.array(panel)
    N = np.zeros_like(V)
    m = bpy.data.meshes.new('alta')
    m.from_pydata(zup(V).tolist(), [], Fc)
    m.update()
    o = bpy.data.objects.new('alta', m)
    bpy.context.scene.collection.objects.link(o)
    bpy.context.view_layer.objects.active = o
    o.select_set(True)
    bm = bmesh.new()
    bm.from_mesh(m)
    bm.faces.ensure_lookup_table()
    key = part * 10 + panel
    first = {}
    col = PARTS.index('cuello')
    for e in bm.edges:
        lf = e.link_faces
        if len(lf) == 2:
            a, c2 = lf[0].index, lf[1].index
            if key[a] != key[c2]:
                e.seam = True
    # La banda del cuello se abre por la nuca.
    base = off - 330 * rows
    bm.verts.ensure_lookup_table()
    for j in range(rows - 1):
        e = bm.edges.get((bm.verts[base + j * 330], bm.verts[base + (j + 1) * 330]))
        if e:
            e.seam = True
    bm.to_mesh(m)
    bm.free()
    m.uv_layers.new(name='uv')
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.unwrap(method='ANGLE_BASED', margin=0.001)
    print('despliegue', round(time.time() - t0, 1), flush=True)
    bpy.ops.uv.select_all(action='SELECT')
    bpy.ops.uv.average_islands_scale()
    bpy.ops.object.mode_set(mode='OBJECT')
    nl = len(m.loops)
    uv = np.empty(nl * 2)
    m.uv_layers[0].data.foreach_get('uv', uv)
    uv = uv.reshape(-1, 2)
    lf = np.repeat(np.arange(len(Fc)), [len(q) for q in Fc])
    uv *= np.array([SCALE[PARTS[p]] for p in part[lf]])[:, None]
    P = np.array([list(q) if len(q) == 4 else list(q) + [-1] for q in Fc])
    st = np.r_[0, np.cumsum([len(q) for q in Fc])][:-1]
    UV = np.zeros((len(Fc), 4, 2))
    for k in range(4):
        ok = P[:, k] >= 0
        UV[ok, k] = uv[st[ok] + k]
    import empaque

    UV, isl, scale = empaque.pack(UV, P, gap=0.009, span=1.0)
    print('empaque', isl.max() + 1, 'islas', round(time.time() - t0, 1), flush=True)
    # Oclusión: cada vértice mira alrededor; el guante y la mano se hornean por separado porque ocupan el mismo lugar.
    bpy.data.objects.remove(o)
    body = c['rest'][: mh.BODY]
    hd = [f for f in b.faces('body') if body[f][:, 1].min() > 1.50 and np.abs(body[f][:, 0]).max() < 0.13]
    ao = np.ones((len(V), 2))
    vp = np.zeros(len(V), int)
    vp[P[:, 0]] = part
    vp[P[:, 1]] = part
    vp[P[:, 2]] = part
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = 40
    w = bpy.data.worlds.new('w')
    sc.world = w
    sc.render.bake.target = 'VERTEX_COLORS'
    sides = [i for i, n in enumerate(PARTS) if n not in ('camiseta', 'short', 'cuello')]
    for skip in ('guante', 'mano'):
        use = part != PARTS.index(skip)
        F1 = [q for q, k in zip(Fc, use) if k]
        mir = np.isin(part, sides) & use
        F2 = [[i + len(V) for i in q[::-1]] for q, k in zip(Fc, mir) if k]
        F3 = [[i + 2 * len(V) for i in q] for q in hd]
        A = np.r_[V, V * [-1, 1, 1], body]
        m = bpy.data.meshes.new('ao')
        m.from_pydata(zup(A).tolist(), [], F1 + F2 + F3)
        m.update()
        m.polygons.foreach_set('use_smooth', [True] * len(m.polygons))
        o = bpy.data.objects.new('ao', m)
        sc.collection.objects.link(o)
        bpy.context.view_layer.objects.active = o
        o.select_set(True)
        mat = bpy.data.materials.new('ao')
        mat.use_nodes = True
        m.materials.append(mat)
        at = m.color_attributes.new('ao', 'FLOAT_COLOR', 'POINT')
        m.color_attributes.active_color = at
        n1 = len(F1)
        for k, dist in enumerate((0.05, 0.35)):
            w.light_settings.distance = dist
            bpy.ops.object.bake(type='AO')
            col = np.empty(len(A) * 4)
            at.data.foreach_get('color', col)
            x = col.reshape(-1, 4)[: len(V), 0]
            only = (vp == PARTS.index('guante')) if skip == 'mano' else (vp != PARTS.index('guante'))
            ao[only, k] = x[only]
        bpy.data.objects.remove(o)
        print('oclusión', skip, round(time.time() - t0, 1), flush=True)
    np.savez('alta.npz', v=V, f=P, part=part, panel=panel, uv=UV, ao=ao, isl=isl)
    print('listo', len(V), len(Fc), round(time.time() - t0, 1), ao.min(0), ao.mean(0))
