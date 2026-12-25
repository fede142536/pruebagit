"""Pesos del cuerpo de MakeHuman llevados a los 20 huesos del juego."""

import numpy as np, pose

GROUP = [
    ('Pelvis', ('root', 'pelvis', 'spine05')),
    ('Spine', ('spine04', 'spine03')),
    ('Chest', ('spine02', 'spine01', 'clavicle', 'shoulder01', 'breast')),
    ('Neck', ('neck',)),
    ('Shoulder', ('upperarm',)),
    ('Elbow', ('lowerarm',)),
    ('Wrist', ('wrist', 'finger', 'metacarpal')),
    ('Hip', ('upperleg',)),
    ('Knee', ('lowerleg',)),
    ('Ankle', ('foot',)),
    ('Toe', ('toe',)),
]


def game_weights(b, W, names):
    G = np.zeros((len(b.v), 20))
    for i, n in enumerate(names):
        g = next((g for g, p in GROUP if n.startswith(p)), 'Head')
        s = n[-1] if n[-2:-1] == '.' else ''
        G[:, pose.NAMES.index(g + s if g + s in pose.NAMES else g)] += W[:, i]
    return G
