"""piezas.py: medias, botines, manos, guantes, rodillas (lado izquierdo del jugador, +X). Guarda ropa-<nombre>.npz."""

import sys, time
import numpy as np, bpy, bmesh, mh, pose, ropa
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from ropa import make, arrays, cut, smooth, normals, subdivided, zup, back, KW, LEGS
from prendas import largest, rim, boundary_loops, even

ropa.clear()
c = np.load('cuerpo.npz')
b = mh.Base()
F = b.faces('body')
rest, bones, arm = c['rest'], c['bones'], c['arm'][: mh.BODY]
body = rest[: mh.BODY]
fan = lambda f: [t for q in f for t in ([q] if len(q) < 5 else [[q[0], q[i], q[i + 1]] for i in range(1, len(q) - 1)])]
pad = lambda f: np.array([list(q) if len(q) == 4 else list(q) + [-1] for q in fan(f)])


def save(n, v, f, **k):
    np.savez(f'ropa-{n}.npz', v=v, f=pad(f), **k)
    print(n, len(v), len(f), v.min(0).round(3), v.max(0).round(3))


def piece(v, keep, cuts, levels):
    """Parte del cuerpo donde keep, cortada por planos (punto, normal hacia lo que se tira)."""
    o = make('p', zup(v), F)
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bm.verts.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[x for x, k in zip(list(bm.verts), keep) if not k], context='VERTS')
    for co, no in cuts:
        cut(bm, zup(np.array(co, float)), zup(np.array(no, float) / np.linalg.norm(no)))
    largest(bm)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0008)
    bm.to_mesh(o.data)
    bm.free()
    r = subdivided(o, levels)
    bpy.data.objects.remove(o)
    return r


ss = lambda x, a, b: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
left = body[:, 0] > 0
leg = left & (arm < 0.02)
knee, ankle = bones[13], bones[14]

# Media: pegada a la pierna, con canillera, doblez arriba y arrugas en el tobillo.
v, f = piece(body, leg & (body[:, 1] < 0.56), [((0, 0.505, 0), (0, 1, 0)), ((0, 0.070, 0), (0, -1, 0))], 2)
v = smooth(v, f, 6)
n = normals(v, f)
y = v[:, 1]
a = np.arctan2(v[:, 0] - knee[0], v[:, 2] - (-0.03))
guard = ss(y, 0.13, 0.19) * (1 - ss(y, 0.37, 0.43)) * np.clip(np.cos(a), 0, 1) ** 1.5
cuff = ss(y, 0.458, 0.462)
calm = 1 - cuff
wrinkle = (
    np.sin(y * 330 + 2.2 * np.sin(a * 2 + 1)) * ss(y, 0.06, 0.09) * (1 - ss(y, 0.13, 0.18)) * 1.6 + np.sin(y * 150 + 3 * np.sin(a + 0.7)) * 0.7 * ss(y, 0.10, 0.2) * calm
) * 0.001
v = v + n * ((0.0035 + guard * 0.006 + cuff * 0.0022 + wrinkle * calm) * ss(y, 0.075, 0.115) - 0.004 * (1 - ss(y, 0.078, 0.10)))[:, None]
save('media', v, f)

# Rodilla: piel entre la media y el short.
v, f = piece(body, leg & (body[:, 1] < 0.80) & (body[:, 1] > 0.42), [((0, 0.735, 0), (0, 1, 0)), ((0, 0.465, 0), (0, -1, 0))], 2)
save('rodilla', v, f)

# Brazo y mano.
sh, el, wr = bones[6], bones[7], bones[8]
u = (el - sh) / np.linalg.norm(el - sh)
v, f = piece(body, left & (arm > 0.6), [(sh + u * 0.10, -u)], 1)
save('brazo', v, f)

# Guante: mano abierta, dedos gruesos y muñequera.
r = mh.Rig()
names, W = r.matrix(len(b.v))
w = mh.macro(**KW)
w.update(LEGS)
m0 = mh.morph(b, w) / 10
p, mats = pose.posed(r, m0, names, W)
s = pose.HEIGHT / (p[: mh.BODY, 1].max() - p[: mh.BODY, 1].min())
y0 = p[: mh.BODY, 1].min()
bn = pose.bones(r, m0, mats)
z0 = (bn[14][2] + bn[18][2]) / 2 + 0.035
g, _ = pose.posed(r, m0, names, W, fingers={2: (4, 6, 5), 3: (5, 7, 5), 4: (6, 8, 6), 5: (7, 9, 6)}, thumb=(2, 3, 4))
g = (g[: mh.BODY] - [0, y0, z0]) * s
fo = (wr - el) / np.linalg.norm(wr - el)
v, f = piece(g, left & (arm > 0.6), [(wr - fo * 0.055, -fo)], 1)
v = smooth(v, f, 5)
n = normals(v, f)
al = (v - wr) @ fo
strap = ss(al, -0.056, -0.05) * (1 - ss(al, 0.002, 0.008))
v = v + n * (0.0052 + strap * 0.002)[:, None]
v = smooth(v, f, 3)
save('guante', v, f)


# Botín: se cierra el pie, se borran los dedos y se le hace suela, cordones y talonera.
def taubin(v, f, times):
    for _ in range(times):
        v = smooth(v, f, 1, 0.5)
        v = smooth(v, f, 1, -0.53)
    return v


def remesh(v, f, size):
    o = make('r', zup(v), f)
    q = o.modifiers.new('r', 'REMESH')
    q.mode = 'VOXEL'
    q.voxel_size = size
    bpy.context.view_layer.update()
    r = arrays(o)
    bpy.data.objects.remove(o)
    return r


o = make('pie', zup(body), F)
bm = bmesh.new()
bm.from_mesh(o.data)
bm.verts.ensure_lookup_table()
bmesh.ops.delete(bm, geom=[x for x, k in zip(list(bm.verts), leg & (body[:, 1] < 0.24)) if not k], context='VERTS')
cut(bm, zup(np.array([0, 0.17, 0])), zup(np.array([0, 1.0, 0])))
largest(bm)
bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary])
bm.to_mesh(o.data)
bm.free()
v, f = arrays(o)
bpy.data.objects.remove(o)
v, f = remesh(v, fan(f), 0.004)
n = normals(v, f)
front = ss(v[:, 2], 0.055, 0.10)
v = v + n * (0.0075 * front)[:, None]
v, f = remesh(v, f, 0.0045)  # engorda los dedos hasta unirlos
v = taubin(v, f, 45)
tb = ss(v[:, 2], 0.06, 0.10)[:, None]
w = smooth(v, f, 40)
n0 = normals(w, f)
w = w + n0 * 0.006
v = v * (1 - tb) + w * tb
v = taubin(v, f, 10)
n = normals(v, f)
v = v + n * (0.0015 + 0.0015 * (1 - ss(v[:, 2], -0.05, 0.0)))[:, None]
v, f = remesh(v, f, 0.0024)
v = taubin(v, f, 10)
cz = np.linspace(v[:, 2].min() + 0.004, v[:, 2].max() - 0.004, 40)
sl = [v[abs(v[:, 2] - z) < 0.006][:, 0] for z in cz]
xc = np.interp(v[:, 2], cz, [(q.min() + q.max()) / 2 for q in sl])
v[:, 0] = xc + (v[:, 0] - xc) * (0.90 - 0.05 * (1 - ss(v[:, 2], -0.06, 0.02)))
v[:, 1] = np.maximum(v[:, 1], 0.004 + 0.007 * ss(v[:, 2], 0.115, 0.19) ** 1.5 + 0.002 * ss(-v[:, 2], 0.05, 0.09))
v = smooth(v, f, 2)  # suela plana con la punta apenas levantada
# Puntera: más alta y redonda que el pie, que en la punta es muy bajo.
grow = np.interp(v[:, 2], [0.10, 0.135, 0.150, 0.1625, 0.175, 0.184, 0.19], [1, 1.02, 1.08, 1.17, 1.30, 1.45, 1.5])
foot_ = 0.004 + 0.007 * ss(v[:, 2], 0.115, 0.19) ** 1.5
v[:, 1] = foot_ + (v[:, 1] - foot_) * grow
v = smooth(v, f, 3)
o = make('b', zup(v), fan(f))
bm = bmesh.new()
bm.from_mesh(o.data)
for fr, no in ((True, np.array([0, 1.0, -0.22])), (False, np.array([0, 1.0, 0.16]))):
    cut(bm, zup(np.array([0, 0.090, -0.028])), zup(no / np.linalg.norm(no)), [q for q in bm.faces if (-q.calc_center_median().y > -0.028) == fr])
largest(bm)
bm.to_mesh(o.data)
bm.free()
v, f = arrays(o)
bpy.data.objects.remove(o)
f = fan(f)
n = normals(v, f)
lo, hi = v[:, 2].min(), v[:, 2].max()
cz = np.linspace(lo + 0.004, hi - 0.004, 40)
sl = [v[abs(v[:, 2] - z) < 0.006][:, 0] for z in cz]
xc = np.interp(v[:, 2], cz, [(q.min() + q.max()) / 2 for q in sl])
half = np.interp(v[:, 2], cz, [np.ptp(q) / 2 for q in sl])
base = 0.004 + 0.007 * ss(v[:, 2], 0.115, 0.19) ** 1.5
sole = 1 - ss(v[:, 1] - base, 0.0105, 0.0125)
h = sole * 0.0022
dx = v[:, 0] - xc + 0.004
up = ss(n[:, 1], 0.30, 0.5)
zl, zh = 0.012, 0.078
mid = ss(v[:, 2], zl - 0.004, zl) * (1 - ss(v[:, 2], zh, zh + 0.005))
row = np.sin((v[:, 2] - zl + np.abs(dx) * 0.3) * 2 * np.pi / 0.0125)
h += up * (np.abs(dx) < 0.015) * mid * np.clip(row, 0, 1) ** 0.7 * 0.0024
h -= up * ss(np.abs(dx), 0.0165, 0.018) * (1 - ss(np.abs(dx), 0.0195, 0.021)) * mid * 0.0014
heel = (1 - ss(v[:, 2], -0.058, -0.055)) * (1 - sole)
h += heel * 0.0012
toe = np.abs((v[:, 2] - 0.098) + (dx / np.maximum(half, 1e-3)) ** 2 * 0.030)
h -= (1 - ss(toe, 0.0008, 0.0022)) * (1 - sole) * 0.0014
panel = ss(np.abs(dx) / np.maximum(half, 1e-3), 0.86, 0.93) * ss(v[:, 1], 0.02, 0.024) * ss(v[:, 2], -0.02, -0.012) * (1 - ss(v[:, 2], 0.055, 0.063))
h += panel * 0.0012
v = v + n * h[:, None]
save('botin', v, f, sole=sole, heel=heel)
