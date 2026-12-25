"""Malla humana de MakeHuman (CC0): lee la base, le aplica las formas (targets), arma sus articulaciones y la lleva a la pose de reposo del juego. Solo numpy."""

import json, os
import numpy as np

MH = os.path.join(os.environ.get('MAKEHUMAN', 'makehuman'), 'makehuman', 'data')  # copia de https://github.com/makehumancommunity/makehuman
BODY = 13380  # los primeros vértices son el cuerpo; el resto, ayudas (ropa, pelo, ojos, pestañas, articulaciones)
_cache = {}


class Base:
    """base.obj con sus grupos."""

    def __init__(self):
        v, vt, f, ft, grp, name = [], [], [], [], [], ''
        for line in open(os.path.join(MH, '3dobjs/base.obj')):
            if line.startswith('v '):
                v.append([float(x) for x in line.split()[1:4]])
            elif line.startswith('vt '):
                vt.append([float(x) for x in line.split()[1:3]])
            elif line.startswith('g '):
                name = line.split()[1]
            elif line.startswith('f '):
                p = [q.split('/') for q in line.split()[1:]]
                f.append([int(q[0]) - 1 for q in p])
                ft.append([int(q[1]) - 1 if len(q) > 1 and q[1] else 0 for q in p])
                grp.append(name)
        self.v = np.array(v)
        self.vt = np.array(vt)
        self.f = f
        self.ft = ft
        self.g = np.array(grp)

    def faces(self, prefix):
        """Caras (listas de 3 o 4 índices) de los grupos que empiezan así."""
        return [self.f[i] for i in range(len(self.f)) if self.g[i].startswith(prefix)]


def target(path):
    """Desplazamientos de una forma: índices y vectores (decímetros)."""
    if path not in _cache:
        idx, d = [], []
        for line in open(os.path.join(MH, 'targets', path + '.target')):
            p = line.split()
            if len(p) == 4 and not line.startswith('#'):
                idx.append(int(p[0]))
                d.append([float(x) for x in p[1:]])
        _cache[path] = (np.array(idx, int), np.array(d).reshape(-1, 3))
    return _cache[path]


def morph(base, weights):
    """Vértices de la base con las formas dadas ({ruta: peso})."""
    v = base.v.copy()
    for path, w in weights.items():
        if abs(w) > 1e-6:
            i, d = target(path)
            v[i] += d * w
    return v


def macro(muscle=0.75, weight=0.45, height=0.6, ideal=0.6, race=(1.0, 0.0, 0.0)):
    """Pesos de las formas generales de un varón joven. race = (caucásico, africano, asiático), suma 1."""
    w = {}
    for r, k in zip(('caucasian', 'african', 'asian'), race):
        w[f'macrodetails/{r}-male-young'] = k

    def tri(x, lo, mid, hi):
        return {lo: max(0, 1 - 2 * x), hi: max(0, 2 * x - 1), mid: 1 - abs(2 * x - 1)}

    M, W = tri(muscle, 'minmuscle', 'averagemuscle', 'maxmuscle'), tri(weight, 'minweight', 'averageweight', 'maxweight')
    for m, a in M.items():
        for ww, b in W.items():
            k = a * b
            if k <= 0:
                continue
            w[f'macrodetails/universal-male-young-{m}-{ww}'] = k
            h = 'maxheight' if height > 0.5 else 'minheight'
            w[f'macrodetails/height/male-young-{m}-{ww}-{h}'] = k * abs(2 * height - 1)
            p = 'idealproportions' if ideal > 0.5 else 'uncommonproportions'
            w[f'macrodetails/proportions/male-young-{m}-{ww}-{p}'] = k * abs(2 * ideal - 1)
    return w


class Rig:
    """Esqueleto de MakeHuman con sus pesos."""

    def __init__(self):
        s = json.load(open(os.path.join(MH, 'rigs/default.mhskel')))
        w = json.load(open(os.path.join(MH, 'rigs/default_weights.mhw')))
        self.bones, self.joints, self.w = s['bones'], s['joints'], w['weights']

    def joint(self, v, name):
        return v[self.joints[name]].mean(0)

    def head(self, v, bone):
        return self.joint(v, self.bones[bone]['head'])

    def tail(self, v, bone):
        return self.joint(v, self.bones[bone]['tail'])

    def matrix(self, n):
        """Pesos como matriz (vértices × huesos)."""
        names = list(self.bones)
        idx = {b: i for i, b in enumerate(names)}
        W = np.zeros((n, len(names)))
        for b, l in self.w.items():
            if b in idx and l:
                a = np.array(l)
                W[a[:, 0].astype(int), idx[b]] += a[:, 1]
        s = W.sum(1, keepdims=True)
        W = np.divide(W, s, out=np.zeros_like(W), where=s > 0)
        return names, W


def rot(axis, deg):
    axis = np.asarray(axis, float) / np.linalg.norm(axis)
    a = np.radians(deg)
    K = np.array([[0, -axis[2], axis[1]], [axis[2], 0, -axis[0]], [-axis[1], axis[0], 0]])
    return np.eye(3) + np.sin(a) * K + (1 - np.cos(a)) * K @ K


def between(a, b):
    a = a / np.linalg.norm(a)
    b = b / np.linalg.norm(b)
    c = np.cross(a, b)
    s = np.linalg.norm(c)
    return np.eye(3) if s < 1e-9 else rot(c, np.degrees(np.arctan2(s, a @ b)))
