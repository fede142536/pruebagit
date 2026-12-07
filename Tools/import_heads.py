#!/usr/bin/env python3
"""Extrae la cabeza de un cuerpo exportado de MakeHuman (OBJ), la simplifica y la guarda en un archivo compacto.

Uso: python3 Tools/import_heads.py entrada.obj salida.bytes [--tris 1400] [--eye-tris 120] [--preview prefijo]

Formato (little endian), unidades en mm relativas al centro del corte del cuello (x derecha del modelo, y arriba, z adelante):
  4 bytes  "HEAD", uint8 versión (2), uint8 reservado, uint16 vértices, uint16 triángulos de piel, uint16 triángulos de ojos
  15 × float32  puntos de referencia en metros: ojo izq, ojo der, punta de nariz, mentón, boca (x,y,z cada uno; ver LANDMARKS)
  int16 × 3 × vértices (mm); uint16 × 3 × (triángulos de piel + triángulos de ojos)
Las normales se calculan al cargar. No se guarda UV (la cara se pinta con FaceAtlas).
"""
import struct, sys, argparse
import numpy as np

BODY_VERTS = 13380  # MakeHuman 1.x: vértices 0..13379 son el cuerpo; el resto, los ojos
LANDMARKS = ("eye_left", "eye_right", "nose_tip", "chin", "mouth")


def load(path):
    verts, faces, group = [], [], ""
    for line in open(path):
        if line.startswith("v "):
            verts.append([float(x) for x in line.split()[1:4]])
        elif line.startswith("f "):
            idx = [int(p.split("/")[0]) - 1 for p in line.split()[1:]]
            for k in range(1, len(idx) - 1):
                faces.append((idx[0], idx[k], idx[k + 1]))
    return np.array(verts), np.array(faces)


def neck_cut(body):
    """Altura del cuello más angosto por debajo del mentón."""
    top = body[:, 1].max()
    best_y, best_w = None, 9.0
    for y in np.arange(top - 0.30, top - 0.20, 0.004):
        m = (body[:, 1] >= y) & (body[:, 1] < y + 0.004)
        if m.sum() < 8:
            continue
        w = np.ptp(body[m, 0]) * np.ptp(body[m, 2])
        if w < best_w:
            best_w, best_y = w, y
    return best_y + 0.002


def cluster(V, T, cell):
    """Simplificación por agrupación de vértices en una rejilla; descarta triángulos degenerados."""
    keys = np.floor(V / cell).astype(np.int64)
    _, inverse = np.unique(keys, axis=0, return_inverse=True)
    inverse = inverse.ravel()
    n = inverse.max() + 1
    out = np.zeros((n, 3)); cnt = np.zeros(n)
    np.add.at(out, inverse, V); np.add.at(cnt, inverse, 1)
    out /= cnt[:, None]
    T2 = inverse[T]
    ok = (T2[:, 0] != T2[:, 1]) & (T2[:, 1] != T2[:, 2]) & (T2[:, 0] != T2[:, 2])
    T2 = T2[ok]
    key = np.sort(T2, axis=1)
    _, first = np.unique(key, axis=0, return_index=True)
    T2 = T2[np.sort(first)]
    used = np.unique(T2)
    remap = -np.ones(n, dtype=np.int64); remap[used] = np.arange(len(used))
    return out[used], remap[T2]


def simplify(V, T, target, preserve_border=False):
    """Simplificación cuádrica (conserva mejor labios, párpados y orejas que la agrupación en rejilla)."""
    import fast_simplification
    ratio = max(0.0, 1.0 - target / len(T))
    P, F = fast_simplification.simplify(V.astype(np.float32), T.astype(np.int32), target_reduction=ratio, agg=7, preserve_border=preserve_border)
    return P.astype(np.float64), F.astype(np.int64)


def simplify_keeping_eyes(V, T, target, centres, radius):
    """Simplifica la cabeza pero deja intactos los triángulos cercanos a los ojos (los párpados se rompen si se simplifican).
    El resto se simplifica sin mover su borde y después se sueldan los vértices coincidentes."""
    near = np.zeros(len(V), bool)
    for c in centres:
        near |= np.linalg.norm(V - c, axis=1) < radius
    zone = near[T].any(axis=1)
    keep, rest = T[zone], T[~zone]
    ids = np.unique(rest); remap = -np.ones(len(V), dtype=np.int64); remap[ids] = np.arange(len(ids))
    budget = max(200, target - len(keep))
    P, F = simplify(V[ids], remap[rest], budget, preserve_border=True)
    # Unir: vértices de la zona intacta primero, luego los simplificados (los del borde coinciden en posición y se sueldan).
    allv = np.vstack([V, P]); allf = np.vstack([keep, F + len(V)])
    key = np.round(allv * 1e6).astype(np.int64)
    _, first, inverse = np.unique(key, axis=0, return_index=True, return_inverse=True)
    inverse = inverse.ravel()
    tris = inverse[allf]
    ok = (tris[:, 0] != tris[:, 1]) & (tris[:, 1] != tris[:, 2]) & (tris[:, 0] != tris[:, 2])
    tris = tris[ok]
    used = np.unique(tris); rm = -np.ones(len(first), dtype=np.int64); rm[used] = np.arange(len(used))
    return allv[first][used], rm[tris]


def eye_mesh(V, T, origin, target):
    """Los dos ojos (vértices posteriores a los del cuerpo), simplificados."""
    ids = np.arange(BODY_VERTS, len(V))
    tri = T[(T >= BODY_VERTS).all(axis=1)]
    remap = -np.ones(len(V), dtype=np.int64); remap[ids] = np.arange(len(ids))
    P, F = simplify(V[ids] - origin, remap[tri], target)
    return P, F


def landmarks(V, eyes, cut_y, top):
    mid = len(eyes) // 2
    order = np.argsort(eyes[:, 0])
    left = eyes[order[:mid]].mean(0); right = eyes[order[mid:]].mean(0)
    face = V[(V[:, 1] > cut_y) & (np.abs(V[:, 0]) < 0.02)]
    nose = face[np.argmax(face[:, 2])]
    chin_pool = face[face[:, 2] > face[:, 2].max() - 0.06]
    chin = chin_pool[np.argmin(chin_pool[:, 1])]
    eye_y = (left[1] + right[1]) / 2
    mouth_pool = face[(face[:, 1] > chin[1] + 0.02) & (face[:, 1] < (nose[1] + chin[1]) / 2)]
    mouth = mouth_pool[np.argmax(mouth_pool[:, 2])]
    return [left, right, nose, chin, mouth]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("obj"); ap.add_argument("out")
    ap.add_argument("--tris", type=int, default=1400, help="triángulos de la piel de la cabeza")
    ap.add_argument("--eye-zone", type=float, default=0.014, help="radio (m) alrededor de cada ojo que no se simplifica")
    ap.add_argument("--eye-tris", type=int, default=120, help="triángulos de los dos ojos juntos")
    ap.add_argument("--mouth", type=float, help="altura (m, relativa al corte del cuello) de la línea de la boca; reemplaza la que adivina el programa, que falla en algunas cabezas")
    ap.add_argument("--preview")
    a = ap.parse_args()
    V, T = load(a.obj)
    body = V[:BODY_VERTS]
    top = body[:, 1].max()
    cut = neck_cut(body)
    keep = np.zeros(len(V), bool); keep[:BODY_VERTS] = body[:, 1] >= cut
    is_eye = np.arange(len(V)) >= BODY_VERTS
    tri_ok = keep[T].all(axis=1)
    Th = T[tri_ok]
    used = np.unique(Th)
    remap = -np.ones(len(V), dtype=np.int64); remap[used] = np.arange(len(used))
    H = V[used]; Th = remap[Th]
    ring = H[np.abs(H[:, 1] - cut) < 0.006]
    origin = np.array([ring[:, 0].mean(), cut, ring[:, 2].mean()])
    eyes = V[BODY_VERTS:] - origin
    H = H - origin
    marks = landmarks(H, eyes, 0.0, top - cut)
    if a.mouth is not None:
        marks[4] = np.array([0.0, a.mouth, marks[2][2] - 0.008])  # la boca va al centro, un poco detrás de la punta de la nariz
    H2, T2 = simplify_keeping_eyes(H, Th, a.tris, [marks[0], marks[1]], a.eye_zone)
    E, ET = eye_mesh(V, T, origin, a.eye_tris)
    print(f"{a.obj}: cabeza {len(H)} vértices {len(Th)} triángulos -> {len(H2)} vértices {len(T2)} triángulos; ojos {len(E)} vértices {len(ET)} triángulos; alto {top-cut:.3f} m")
    # Un solo arreglo de vértices: primero la piel, después los ojos (los triángulos de los ojos van aparte, con sus índices ya desplazados).
    allv = np.vstack([H2, E]); allt = np.vstack([T2, ET + len(H2)])
    if len(allv) > 65535:
        sys.exit("demasiados vértices")
    mm = np.round(allv * 1000).astype("<i2")
    with open(a.out, "wb") as f:
        f.write(b"HEAD" + struct.pack("<BBHHH", 2, 0, len(allv), len(T2), len(ET)))
        f.write(struct.pack("<15f", *np.array(marks).ravel()))
        f.write(mm.tobytes()); f.write(allt.astype("<u2").tobytes())
    for n, m in zip(LANDMARKS, marks):
        print(f"  {n}: {m.round(3)}")
    if a.preview:
        sys.path.insert(0, __import__("os").path.dirname(a.preview) or ".")
        np.save(a.preview + ".v.npy", allv); np.save(a.preview + ".t.npy", allt); np.save(a.preview + ".e.npy", np.array([len(T2)]))


if __name__ == "__main__":
    main()
