#!/usr/bin/env python3
"""
Limpia los escudos de Game/Assets/MisEscudos/Resources/Crests: las hojas se recortaron en una grilla fija y a varios escudos les quedaron, sobre todo arriba,
pedazos de los escudos vecinos y motitas sueltas. Por cada PNG se queda con el escudo (la componente más grande) y con sus piezas separadas que son parte del
diseño (estrellas, letras), y borra lo que toca el borde de la imagen sin ser el escudo o es una motita lejos de él. Después vuelve a recortar al contorno y lo
centra en 256×256 con fondo transparente (los escudos que ya llegan cortados por la hoja no se pueden reconstruir).
Uso: python3 Tools/clean_crests.py [--dry] [--sheet salida.png]
"""
import os
import sys
import numpy as np
from PIL import Image
from scipy import ndimage

HERE = os.path.dirname(os.path.abspath(__file__))
FOLDER = os.path.join(os.path.dirname(HERE), 'Game', 'Assets', 'MisEscudos', 'Resources', 'Crests')
SIZE = 256
ALPHA_MIN = 40
SPECK_AREA = 10           # píxeles: más chico y lejos del escudo es una motita
EDGE_SHARE = 0.20         # una pieza que toca el borde y mide menos de esta parte del escudo es un pedazo de otro escudo
SLIVER_HEIGHT = 8         # alto máximo de una tira pegada arriba o abajo que se borra aunque no toque el borde


def clean(image):
    """Devuelve (imagen limpia de 256×256, cantidad de piezas borradas)."""
    arr = np.array(image.convert('RGBA'))
    mask = arr[..., 3] > ALPHA_MIN
    labels, count = ndimage.label(mask, structure=np.ones((3, 3)))
    if count == 0:
        return image, 0
    areas = ndimage.sum(mask, labels, range(1, count + 1))
    main = int(np.argmax(areas)) + 1
    boxes = ndimage.find_objects(labels)
    my0, my1, mx0, mx1 = boxes[main - 1][0].start, boxes[main - 1][0].stop, boxes[main - 1][1].start, boxes[main - 1][1].stop
    h, w = mask.shape
    removed = 0
    for i in range(1, count + 1):
        if i == main:
            continue
        ys, xs = boxes[i - 1]
        area = areas[i - 1]
        touches = ys.start == 0 or xs.start == 0 or ys.stop == h or xs.stop == w
        inside = ys.start >= my0 and ys.stop <= my1 and xs.start >= mx0 and xs.stop <= mx1
        height, width = ys.stop - ys.start, xs.stop - xs.start
        thin_strip = height <= SLIVER_HEIGHT and width >= 2.5 * height and (ys.stop <= my0 + SLIVER_HEIGHT or ys.start >= my1 - SLIVER_HEIGHT) and not inside
        speck = area < SPECK_AREA and not inside
        mean = arr[labels == i][:, :3].astype(float).mean(axis=0)
        gold_star = area >= 25 and max(height, width) <= 2 * min(height, width) and mean[0] > 140 and mean[1] > 110 and mean[0] >= mean[2] + 40   # las estrellas doradas se quedan aunque toquen el borde
        piece = touches and area < areas[main - 1] * EDGE_SHARE and not gold_star
        if piece or speck or thin_strip:
            arr[labels == i] = 0
            removed += 1
    keep = arr[..., 3] > ALPHA_MIN
    ys, xs = np.nonzero(keep)
    pad = 2
    box = (max(0, xs.min() - pad), max(0, ys.min() - pad), min(w, xs.max() + 1 + pad), min(h, ys.max() + 1 + pad))
    shield = Image.fromarray(arr).crop(box)
    ratio = min(SIZE / shield.width, SIZE / shield.height)
    shield = shield.resize((max(1, int(shield.width * ratio)), max(1, int(shield.height * ratio))), Image.LANCZOS)
    out = Image.new('RGBA', (SIZE, SIZE), (0, 0, 0, 0))
    out.alpha_composite(shield, ((SIZE - shield.width) // 2, (SIZE - shield.height) // 2))
    return out, removed


def main():
    dry = '--dry' in sys.argv
    total = 0
    cleaned = []
    for name in sorted(os.listdir(FOLDER)):
        if not name.endswith('.png'):
            continue
        path = os.path.join(FOLDER, name)
        result, removed = clean(Image.open(path))
        if removed:
            total += removed
            print('%-45s %d piezas' % (name, removed))
        cleaned.append((name, result))
        if not dry:
            result.save(path)
    print('piezas borradas:', total)
    if '--sheet' in sys.argv:
        out = sys.argv[sys.argv.index('--sheet') + 1]
        cell = 200
        sheet = Image.new('RGB', (cell * 7, cell * ((len(cleaned) + 6) // 7)), (60, 90, 160))
        for i, (_, im) in enumerate(cleaned):
            bg = Image.new('RGBA', (cell, cell), (60, 90, 160, 255))
            bg.alpha_composite(im.resize((cell - 8, cell - 8), Image.LANCZOS), (4, 4))
            sheet.paste(bg.convert('RGB'), ((i % 7) * cell, (i // 7) * cell))
        sheet.save(out)


if __name__ == '__main__':
    main()
