"""Lleva el cuerpo de MakeHuman a la pose de reposo del juego: piernas verticales, brazos abiertos ARM grados respecto de la vertical, codos casi rectos, palmas hacia los muslos y dedos flojos."""

import numpy as np, mh

ARM = 24.0  # grados entre el brazo y la vertical
HEIGHT = 1.83  # alto del jugador (m)
FINGERS = {2: (14, 24, 16), 3: (18, 28, 18), 4: (22, 32, 20), 5: (26, 34, 22)}  # flexión de cada falange (grados), índice a meñique, mano relajada


def world(rig, v, turns):
    """Matrices (R, t) por hueso a partir de giros en el mundo alrededor de la cabeza de cada hueso, heredados por sus hijos."""
    done = {}

    def solve(b):
        if b in done:
            return done[b]
        p = rig.bones[b].get('parent')
        R0, t0 = solve(p) if p else (np.eye(3), np.zeros(3))
        h = rig.head(v, b)
        h1 = R0 @ h + t0
        R = R0
        if b in turns:
            R = turns[b](R0, h1, v)
        done[b] = (R, h1 - R @ h)
        return done[b]

    for b in rig.bones:
        solve(b)
    return done


def skin(v, names, W, mats):
    out = np.zeros_like(v)
    for i, b in enumerate(names):
        R, t = mats[b]
        w = W[:, i]
        k = w > 0
        out[k] += (v[k] @ R.T + t) * w[k, None]
    none = W.sum(1) <= 0
    out[none] = v[none]
    return out


def posed(rig, v, names, W, fingers=FINGERS, arm=ARM, thumb=(8, 10, 12)):
    """Devuelve los vértices en la pose de reposo y las articulaciones que usa el juego."""
    turns = {}
    for s, sx in (('L', 1), ('R', -1)):
        a = np.radians(arm)
        down = np.array([sx * np.sin(a), -np.cos(a), 0.0])
        fore = np.array([sx * np.sin(a * 0.82), -np.cos(a * 0.82), 0.14])
        fore /= np.linalg.norm(fore)
        ua, la, wr, ul, ll, ft = (f'{n}.{s}' for n in ('upperarm01', 'lowerarm01', 'wrist', 'upperleg01', 'lowerleg01', 'foot'))

        def toward(b0, b1, want):
            return lambda R0, h1, v, b0=b0, b1=b1, want=want: mh.between(R0 @ (rig.head(v, b1) - rig.head(v, b0)), want) @ R0

        # El hombro baja con el brazo: la clavícula acompaña una parte.
        turns[f'clavicle.{s}'] = lambda R0, h1, v, sx=sx: mh.rot([0, 0, 1], -sx * 4.0) @ R0
        turns[ua] = toward(ua, la, down)
        turns[la] = toward(la, wr, fore)

        # Muñeca: mano alineada con el antebrazo y palma hacia el muslo.
        def hand(R0, h1, v, s=s, sx=sx, fore=fore):
            along = R0 @ (rig.head(v, f'finger3-1.{s}') - rig.head(v, f'wrist.{s}'))
            R = mh.between(along, fore + np.array([0, 0, 0.05])) @ R0
            across = R @ (rig.head(v, f'finger2-1.{s}') - rig.head(v, f'finger5-1.{s}'))
            axis = fore
            across -= axis * (across @ axis)
            want = np.array([0, 0, 1.0])
            want -= axis * (want @ axis)
            c = across / np.linalg.norm(across)
            w = want / np.linalg.norm(want)
            ang = np.degrees(np.arctan2(np.cross(c, w) @ axis, c @ w))
            return mh.rot(axis, ang * 0.85) @ R

        turns[wr] = hand
        for f, bend in fingers.items():
            for k, deg in enumerate(bend, 1):

                def curl(R0, h1, v, f=f, s=s, sx=sx, deg=deg):
                    ax = R0 @ (rig.head(v, f'finger2-1.{s}') - rig.head(v, f'finger5-1.{s}'))
                    return mh.rot(ax, -sx * deg) @ R0

                turns[f'finger{f}-{k}.{s}'] = curl
        for k, deg in enumerate(thumb, 1):

            def curl(R0, h1, v, s=s, sx=sx, deg=deg):
                ax = R0 @ np.cross(rig.tail(v, f'finger1-3.{s}') - rig.head(v, f'finger1-1.{s}'), rig.head(v, f'finger2-1.{s}') - rig.head(v, f'finger1-1.{s}'))
                return mh.rot(ax, deg) @ R0

            turns[f'finger1-{k}.{s}'] = curl
        turns[ul] = toward(ul, ll, np.array([0, -1.0, 0.012]))
        turns[ll] = toward(ll, ft, np.array([0, -1.0, -0.03]))

        # El pie queda apoyado y mira al frente, apenas abierto.
        def foot(R0, h1, v, s=s, sx=sx):
            d = rig.head(v, f'toe3-1.{s}') - rig.head(v, f'foot.{s}')
            yaw = np.degrees(np.arctan2(d[0], d[2]))
            return mh.rot([0, 1, 0], sx * 5.0 - yaw)

        turns[ft] = foot
    mats = world(rig, v, turns)
    return skin(v, names, W, mats), mats


JOINTS = {
    'Pelvis': 'spine05',
    'Spine': 'spine03',
    'Chest': 'spine01',
    'Neck': 'neck01',
    'Head': 'head',
    'Shoulder': 'upperarm01',
    'Elbow': 'lowerarm01',
    'Wrist': 'wrist',
    'Hip': 'upperleg01',
    'Knee': 'lowerleg01',
    'Ankle': 'foot',
    'Toe': 'toe3-1',
}


def bones(rig, v, mats):
    """Los 20 huesos del juego en la pose de reposo (mano derecha, X a la izquierda del jugador)."""

    def at(b):
        R, t = mats[b]
        return R @ rig.head(v, b) + t

    out = [np.zeros(3)] + [at(JOINTS[n]) for n in ('Pelvis', 'Spine', 'Chest', 'Neck', 'Head')]
    for s in 'LR':
        out += [at(f'{JOINTS[n]}.{s}') for n in ('Shoulder', 'Elbow', 'Wrist')]
    for s in 'LR':
        out += [at(f'{JOINTS[n]}.{s}') for n in ('Hip', 'Knee', 'Ankle', 'Toe')]
    return np.array(out)


NAMES = [
    'Root',
    'Pelvis',
    'Spine',
    'Chest',
    'Neck',
    'Head',
    'ShoulderL',
    'ElbowL',
    'WristL',
    'ShoulderR',
    'ElbowR',
    'WristR',
    'HipL',
    'KneeL',
    'AnkleL',
    'ToeL',
    'HipR',
    'KneeR',
    'AnkleR',
    'ToeR',
]


def athlete(base, rig, WM, kw, faces=None, **pose_args):
    """Cuerpo completo (con ayudas) en reposo, a escala y con los pies en y = 0; más los 20 huesos."""
    names, W = WM
    w = mh.macro(**kw)
    w.update(faces or {})
    v = mh.morph(base, w) / 10
    p, mats = posed(rig, v, names, W, **pose_args)
    b = bones(rig, v, mats)
    body = p[: mh.BODY]
    y0 = body[:, 1].min()
    s = HEIGHT / (body[:, 1].max() - y0)
    z0 = (b[14][2] + b[18][2]) / 2 + 0.035
    f = lambda q: (q - [0, y0, z0]) * s
    b = f(b)
    b[0] = 0
    return f(p), b
