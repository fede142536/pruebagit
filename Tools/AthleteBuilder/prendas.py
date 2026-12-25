"""Moldes de las prendas (malla de cuadriláteros, Y arriba) a partir del cuerpo: camiseta corta o larga, short, pantalón largo, medias."""

import numpy as np, bpy, bmesh
from mathutils import Vector
from ropa import make, arrays, cut, smooth, normals, subdivided, zup, back
import mh


def boundary_loops(bm):
    """Bordes abiertos como listas ordenadas de vértices."""
    ed = dict.fromkeys(e for e in bm.edges if e.is_boundary)  # no un conjunto: su orden cambia en cada corrida
    out = []
    while ed:
        e = next(iter(ed))
        del ed[e]
        loop = [e.verts[0], e.verts[1]]
        while True:
            n = next((x for x in loop[-1].link_edges if x in ed), None)
            if n is None:
                break
            del ed[n]
            w = n.other_vert(loop[-1])
            if w is loop[0]:
                break
            loop.append(w)
        out.append(loop)
    return out


def largest(bm):
    seen, best = set(), []
    for f in bm.faces:
        if f in seen:
            continue
        st, part = [f], []
        seen.add(f)
        while st:
            g = st.pop()
            part.append(g)
            for e in g.edges:
                for h in e.link_faces:
                    if h not in seen:
                        seen.add(h)
                        st.append(h)
        if len(part) > len(best):
            best = part
    keep = set(best)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f not in keep], context='FACES')
    bmesh.ops.delete(bm, geom=[x for x in bm.verts if not x.link_faces], context='VERTS')


def even(loop):
    """Reparte los vértices de un borde cerrado a distancias parecidas (sobre la misma curva)."""
    p = np.array([x.co for x in loop])
    c = np.r_[p, p[:1]]
    s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(c, axis=0), axis=1))]
    n = len(p)
    L = s[-1]
    best, off = None, 0
    for o in np.linspace(0, L / n, 9, endpoint=False):
        q = (np.arange(n) * L / n + o) % L
        d = np.abs(q - s[:-1]).sum()
        if best is None or d < best:
            best, off = d, o
    q = (np.arange(n) * L / n + off) % L
    r = np.stack([np.interp(q, s, c[:, k]) for k in range(3)], 1)
    for x, a in zip(loop, r):
        x.co = a


def tube(bm, loop, target, rings):
    """Prolonga un borde hacia abajo hasta target(vértice de arriba) en varios anillos."""
    top = [x.co.copy() for x in loop]
    last = loop
    bot = [Vector(target(np.array(c))) for c in top]
    for r in range(1, rings + 1):
        t = r / rings
        ease = t * t * (3 - 2 * t)
        new = []
        for a, b in zip(top, bot):
            new.append(bm.verts.new((a.x + (b.x - a.x) * ease, a.y + (b.y - a.y) * ease, a.z + (b.z - a.z) * t)))
        for i in range(len(new)):
            bm.faces.new((last[i], last[(i + 1) % len(last)], new[(i + 1) % len(new)], new[i]))
        last = new
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return last


def polar(points, center, bins=72):
    """Radio máximo por ángulo alrededor del eje vertical, alisado."""
    d = points - center
    a = np.arctan2(d[:, 0], d[:, 2])
    r = np.hypot(d[:, 0], d[:, 2])
    k = ((a + np.pi) / (2 * np.pi) * bins).astype(int) % bins
    m = np.zeros(bins)
    np.maximum.at(m, k, r)
    i = np.arange(bins)
    ok = m > 0
    m = np.interp(i, i[ok], m[ok], period=bins)
    for _ in range(3):
        m = np.maximum(m, (np.roll(m, 1) + np.roll(m, -1)) / 2)
    g = np.exp(-np.arange(-6, 7) ** 2 / 8.0)
    g /= g.sum()
    return np.convolve(np.r_[m[-6:], m, m[:6]], g, 'valid')


def at_angle(profile, a):
    n = len(profile)
    q = (a + np.pi) / (2 * np.pi) * n - 0.5
    return np.interp(q, np.arange(n), profile, period=n)


def shirt(b, wide, bw, arm, sleeve=0.215, hem=0.858, long=False, chest=0.012, waist=0.030, hip=0.022, cuff=1.30, levels=1, neck=1.584):
    """Camiseta sobre el cuerpo con los brazos abiertos. Devuelve vértices, caras y cuáles son manga."""
    F = b.faces('body')
    o = make('camiseta', zup(wide[: mh.BODY]), F)
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bm.verts.ensure_lookup_table()
    lay = bm.verts.layers.float.new('arm')
    for i, x in enumerate(bm.verts):
        x[lay] = arm[i]
    is_arm = lambda f: all(x[lay] > 0.35 for x in f.verts)
    for side in (6, 9):
        sh, el, wr = bw[side], bw[side + 1], bw[side + 2]
        a = (wr - el) if long else (el - sh)
        a = a / np.linalg.norm(a)
        at = wr - a * 0.012 if long else sh + a * sleeve
        cut(bm, zup(at), zup(a), [f for f in bm.faces if is_arm(f) and (f.calc_center_median().x > 0) == (sh[0] > 0)])
    top = 1.035
    cut(bm, zup(np.array([0, top, 0])), zup(np.array([0, -1.0, 0])), [f for f in bm.faces if not is_arm(f)])
    for front, n in ((True, np.array([0, 1.0, 0.74])), (False, np.array([0, 1.0, -0.02]))):  # cuello: baja adelante y queda recto en la nuca
        cut(bm, zup(np.array([0, neck, -0.012])), zup(n / np.linalg.norm(n)), [f for f in bm.faces if not is_arm(f) and (-f.calc_center_median().y > -0.012) == front])
    largest(bm)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0015)
    # Holgura del torso: desde el pecho cae casi recto.
    for x in bm.verts:
        if x[lay] < 0.5:
            x[lay] = max(0.0, x[lay])
    body = wide[: mh.BODY]
    trunk = arm[: mh.BODY] < 0.3
    c = np.array([0, 0, -0.012])
    ring = lambda y0, y1: polar(body[trunk & (body[:, 1] > y0) & (body[:, 1] < y1)], c)
    pc, ph = ring(1.20, 1.30), ring(0.84, 1.02)
    hang = np.maximum(pc * 0.985, ph)
    loops = boundary_loops(bm)
    low = min(loops, key=lambda l: np.mean([x.co.z for x in l]))

    def target(p):
        q = back(p)
        d = q - c
        a = np.arctan2(d[0], d[2])
        r = at_angle(hang, a) + hip
        return zup(np.array([c[0] + np.sin(a) * r, hem, c[2] + np.cos(a) * r]))

    even(low)
    last = tube(bm, low, target, 9)
    bm.verts.ensure_lookup_table()
    bm.to_mesh(o.data)
    at_arm = np.array([x[lay] for x in bm.verts])
    bm.free()
    g = o.vertex_groups.new(name='a')
    for i, w in enumerate(at_arm):
        if w > 0:
            g.add([i], float(w), 'REPLACE')
    v, f = subdivided(o, levels)
    d = o.evaluated_get(bpy.context.evaluated_depsgraph_get())
    bpy.data.objects.remove(o)
    # Qué es manga: por el eje del brazo.
    sl = np.zeros(len(v))
    for side in (6, 9):
        sh, el, wr = bw[side], bw[side + 1], bw[side + 2]
        a = (el - sh) / np.linalg.norm(el - sh)
        q = v - sh
        al = q @ a
        rd = np.linalg.norm(q - al[:, None] * a, axis=1)
        m = ((v[:, 0] > 0) == (sh[0] > 0)) & (np.abs(v[:, 0]) > 0.16) & (al > -0.02) & (v[:, 1] > 1.0)
        dist = np.minimum(rd, 1)
        sl = np.maximum(sl, np.where(m & (dist < 0.085), np.clip((al + 0.02) / 0.07, 0, 1), 0))
    v = v + normals(v, f) * chest
    d = v - c
    a = np.arctan2(d[:, 0], d[:, 2])
    r = np.hypot(d[:, 0], d[:, 2])
    k = np.clip((1.23 - v[:, 1]) / 0.13, 0, 1)
    k = k * k * (3 - 2 * k) * (1 - sl)
    want = np.minimum(at_angle(hang, a) + hip, r + waist)
    new = r + np.maximum(want - r, 0) * k
    v[:, 0] = c[0] + d[:, 0] * new / np.maximum(r, 1e-6)
    v[:, 2] = c[2] + d[:, 2] * new / np.maximum(r, 1e-6)
    for side in (6, 9):
        sh, el, wr = bw[side], bw[side + 1], bw[side + 2]
        m = (sl > 0.01) & ((v[:, 0] > 0) == (sh[0] > 0))
        a = (el - sh) / np.linalg.norm(el - sh)
        q = v[m] - sh
        al = q @ a
        if long:
            e = (wr - el) / np.linalg.norm(wr - el)
            q2 = v[m] - el
            al2 = q2 @ e
            low2 = al2 > 0
            ax = np.where(low2[:, None], el + al2[:, None] * e, sh + al[:, None] * a)
            t = np.clip(al / 0.2, 0, 1)
        else:
            ax = sh + al[:, None] * a
            t = np.clip(al / sleeve, 0, 1)
        v[m] = ax + (v[m] - ax) * (1 + (cuff - 1) * t[:, None])
    v = smooth(v, f, 10)
    return v, f, sl


def rim(v, faces, width):
    """1 en los bordes abiertos y 0 a partir de width metros de ellos."""
    cnt = {}
    for f in faces:
        for i in range(len(f)):
            k = (min(f[i], f[(i + 1) % len(f)]), max(f[i], f[(i + 1) % len(f)]))
            cnt[k] = cnt.get(k, 0) + 1
    from scipy.spatial import cKDTree

    e = sorted({i for k, c in cnt.items() if c == 1 for i in k})
    d, _ = cKDTree(v[e]).query(v)
    return np.clip(1.5 - d / width, 0, 1)


def shorts(b, rest, bones, W_leg, hem=0.625, top=1.03, ease=0.010, flare=1.30, crotch=0.018, levels=1, fit=False):
    """Short (o pantalón largo si hem llega al tobillo): del talle a hem, con la boca más ancha."""
    F = b.faces('body')
    arm = W_leg['arm'][: mh.BODY]
    o = make('short', zup(rest[: mh.BODY]), F)
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bm.verts.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[x for x, a in zip(list(bm.verts), arm) if a > 0.02], context='VERTS')
    cut(bm, zup(np.array([0, hem, 0])), zup(np.array([0, -1.0, 0])))
    cut(bm, zup(np.array([0, top, 0])), zup(np.array([0, 1.0, 0])))
    largest(bm)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0015)
    for l in boundary_loops(bm):
        even(l)
    bm.to_mesh(o.data)
    bm.free()
    v, f = subdivided(o, levels)
    bpy.data.objects.remove(o)
    fork = min(p[1] for p in v[np.abs(v[:, 0]) < 0.004])
    v = v + normals(v, f) * ease
    v = smooth(v, f, 25 if not fit else 8)
    hipL = bones[12]
    hipR = bones[16]
    for s, (hp, kn, an) in ((1, bones[12:15]), (-1, bones[16:19])):
        m = v[:, 0] * s > 0
        q = v[m]
        y = q[:, 1]
        ax = np.where((y > kn[1])[:, None], hp + (kn - hp) * ((hp[1] - y) / (hp[1] - kn[1]))[:, None], kn + (an - kn) * ((kn[1] - y) / (kn[1] - an[1]))[:, None])
        ax[:, 1] = y
        t = np.clip((fork + 0.02 - y) / (fork + 0.02 - max(hem, 0.60)), 0, 1)
        t = t * t * (3 - 2 * t)
        k = 1 + (flare - 1) * t
        w = q.copy()
        w[:, 0] = ax[:, 0] + (q[:, 0] - ax[:, 0]) * k
        w[:, 2] = ax[:, 2] + (q[:, 2] - ax[:, 2]) * k
        # La tela no cruza al otro lado: la costura interna queda cerca del centro.
        inner = w[:, 0] * s < 0.006
        w[inner, 0] = np.maximum(w[inner, 0] * s, 0.004 + 0.02 * t[inner]) * s
        v[m] = w
    d = np.clip(1 - np.abs(v[:, 0]) / 0.06, 0, 1) * np.clip(1 - np.abs(v[:, 1] - fork) / 0.06, 0, 1)
    v[:, 1] -= d * crotch
    return smooth(v, f, 6), f
