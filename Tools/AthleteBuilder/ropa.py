"""Ropa del jugador: la recorta del cuerpo, le da holgura y la deja caer con la simulación de tela de Blender. Guarda npz con la malla simulada (Y arriba)."""

import sys, time, json
import numpy as np, bpy, bmesh
from mathutils import Vector
from mathutils.bvhtree import BVHTree
import mh, pose

KW = dict(muscle=0.78, weight=0.44, height=0.6, ideal=0.7)
LEGS = {f'armslegs/{s}-{p}-muscle-incr': k for s in 'lr' for p, k in (('upperleg', 0.35), ('lowerleg', 0.3))}


def clear():
    """Vacía la escena de Blender."""
    bpy.ops.wm.read_factory_settings(use_empty=True)


def zup(v):
    v = np.asarray(v, float)
    return np.stack([v[..., 0], -v[..., 2], v[..., 1]], -1)


def back(v):
    v = np.asarray(v, float)
    return np.stack([v[..., 0], v[..., 2], -v[..., 1]], -1)


def make(name, v, faces):
    m = bpy.data.meshes.new(name)
    m.from_pydata(v.tolist(), [], [list(map(int, f)) for f in faces])
    m.update()
    m.polygons.foreach_set('use_smooth', [True] * len(m.polygons))
    o = bpy.data.objects.new(name, m)
    bpy.context.scene.collection.objects.link(o)
    return o


def arrays(o):
    """Vértices (Y arriba) y caras de un objeto con sus modificadores aplicados en el fotograma actual."""
    d = o.evaluated_get(bpy.context.evaluated_depsgraph_get())
    m = d.to_mesh()
    v = np.empty(len(m.vertices) * 3)
    m.vertices.foreach_get('co', v)
    f = [list(p.vertices) for p in m.polygons]
    d.to_mesh_clear()
    return back(v.reshape(-1, 3)), f


def cut(bm, co, no, faces=None):
    """Corta con un plano y borra lo que queda del lado de la normal."""
    geom = [e for e in (bm.faces if faces is None else faces)]
    ed = dict.fromkeys(e for f in geom for e in f.edges)  # sin repetidos y siempre en el mismo orden
    ve = dict.fromkeys(x for f in geom for x in f.verts)
    r = bmesh.ops.bisect_plane(bm, geom=geom + list(ed) + list(ve), dist=1e-5, plane_co=co, plane_no=no, clear_outer=False)
    n = Vector(no).normalized()
    c = Vector(co)
    mine = set(r['geom']) | set(geom)
    live = [f for f in bm.faces if faces is None or f in mine]
    gone = [f for f in live if f.is_valid and (f.calc_center_median() - c).dot(n) > 0]
    bmesh.ops.delete(bm, geom=gone, context='FACES')


def smooth(v, faces, times, k=0.5, fixed=None):
    n = len(v)
    a = np.concatenate([np.array([[f[i], f[(i + 1) % len(f)]] for i in range(len(f))]) for f in faces])
    a = np.concatenate([a, a[:, ::-1]])
    a = np.unique(a, axis=0)
    deg = np.bincount(a[:, 0], minlength=n)[:, None]
    for _ in range(times):
        s = np.zeros_like(v)
        np.add.at(s, a[:, 0], v[a[:, 1]])
        w = v + (s / np.maximum(deg, 1) - v) * k
        if fixed is not None:
            w[fixed] = v[fixed]
        v = w
    return v


def normals(v, faces):
    n = np.zeros_like(v)
    for f in faces:
        p = v[f]
        c = np.cross(p[1] - p[0], p[2] - p[0]) if len(f) == 3 else np.cross(p[2] - p[0], p[3] - p[1])
        n[f] += c
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)


def subdivided(o, levels):
    s = o.modifiers.new('s', 'SUBSURF')
    s.levels = levels
    s.subdivision_type = 'CATMULL_CLARK'
    s.boundary_smooth = 'PRESERVE_CORNERS'
    bpy.context.view_layer.update()
    v, f = arrays(o)
    o.modifiers.remove(s)
    return v, f


def push_out(v, faces, tree, gap):
    """Aleja de la piel lo que quedó a menos de gap (m)."""
    out = v.copy()
    for i, p in enumerate(zup(v)):
        loc, no, _, d = tree.find_nearest(Vector(p))
        if loc is None:
            continue
        s = (Vector(p) - loc).dot(no)
        if s < gap:
            out[i] = back(np.array(loc + no * gap))
    return out


def cloth(o, mass=0.18, tension=12, bending=0.35, quality=10, pin=None, damping=6, self_distance=0.004, friction=12, pressure=None, shrink=0.0):
    c = o.modifiers.new('tela', 'CLOTH')
    s = c.settings
    s.quality = quality
    s.mass = mass
    s.tension_stiffness = s.compression_stiffness = tension
    s.shear_stiffness = tension * 0.35
    s.bending_stiffness = bending
    s.tension_damping = s.compression_damping = s.shear_damping = damping
    s.bending_damping = 0.5
    s.air_damping = 1.5
    s.shrink_min = shrink
    if pin is not None:
        g = o.vertex_groups.new(name='pin')
        for i, w in enumerate(pin):
            if w > 0:
                g.add([i], float(w), 'REPLACE')
        s.vertex_group_mass = 'pin'
    k = c.collision_settings
    k.collision_quality = 4
    k.distance_min = 0.003
    k.use_self_collision = True
    k.self_distance_min = self_distance
    k.friction = friction
    return c


def collider(o, outer=0.002, friction=18):
    m = o.modifiers.new('choque', 'COLLISION')
    o.collision.thickness_outer = outer
    o.collision.thickness_inner = 0.02
    o.collision.cloth_friction = friction


def run(frames):
    sc = bpy.context.scene
    sc.frame_start = 1
    sc.frame_end = frames
    t = time.time()
    for f in range(1, frames + 1):
        sc.frame_set(f)
        if f % 10 == 0:
            print('  fotograma', f, round(time.time() - t, 1), flush=True)


def body_pair():
    """Cuerpo con los brazos abiertos (para vestirlo) y en la pose de reposo, con el mismo tamaño y lugar."""
    b = mh.Base()
    r = mh.Rig()
    WM = r.matrix(len(b.v))
    rest, bones = pose.athlete(b, r, WM, KW, LEGS)
    names, W = WM
    w = mh.macro(**KW)
    w.update(LEGS)
    v = mh.morph(b, w) / 10
    p, m = pose.posed(r, v, names, W)
    body = p[: mh.BODY]
    y0 = body[:, 1].min()
    s = pose.HEIGHT / (body[:, 1].max() - y0)
    bn = pose.bones(r, v, m)
    z0 = (bn[14][2] + bn[18][2]) / 2 + 0.035
    q, mq = pose.posed(r, v, names, W, arm=52.0)
    wide = (q - [0, y0, z0]) * s
    bw = pose.bones(r, v, mq)
    bw = (bw - [0, y0, z0]) * s
    arm = sum(W[:, i] for i, n in enumerate(names) if n.startswith(('upperarm', 'lowerarm', 'wrist', 'finger', 'metacarpal')))
    return b, rest, wide, bones, bw, arm


if __name__ == '__main__':
    t0 = time.time()
    b, rest, wide, bones, bw, arm = body_pair()
    F = b.faces('body')
    np.savez('cuerpo.npz', rest=rest, wide=wide, bones=bones, bw=bw, arm=arm)
    print('cuerpo', round(time.time() - t0, 1))
    for n, q in zip(pose.NAMES, bones):
        print(f'{n:10s}', q.round(3), end='  ')
