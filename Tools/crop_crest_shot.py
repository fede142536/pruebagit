#!/usr/bin/env python3
"""
Recorta un escudo de una captura de pantalla de celular (la imagen principal de un resultado de búsqueda) y lo deja como PNG de 256×256 con fondo transparente
en Game/Assets/MisEscudos/Resources/Crests/<club>.png (el nombre es el de CrestLibrary.SlugOf). Solo uso personal (D-69).
Uso: python3 Tools/crop_crest_shot.py captura.jpg nombre_de_archivo [--mode checker|gray] [--top 0.09] [--bottom 0.54]
 - checker: escudo amarillo/negro sobre el damero transparente de Wikipedia (se queda con lo muy saturado o muy oscuro);
 - gray: escudo blanco/marrón sobre fondo gris liso o de cemento (se queda con lo muy claro o con color).
--levels=1.13: multiplica el brillo (los blancos de una foto de un escudo de relieve salen grisáceos); --top/--bottom: franja vertical de la captura donde está la imagen principal (fracción del alto).
"""
import os
import sys
import numpy as np
from PIL import Image, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(os.path.dirname(HERE), 'Game', 'Assets', 'MisEscudos', 'Resources', 'Crests')
SIZE = 256


def components(mask):
    """Componentes conexas de una máscara booleana (4-vecinos): lista de (área, caja, píxeles)."""
    from collections import deque
    h, w = mask.shape
    seen = np.zeros_like(mask, dtype=bool)
    found = []
    for sy in range(h):
        for sx in range(w):
            if not mask[sy, sx] or seen[sy, sx]:
                continue
            q = deque([(sy, sx)])
            seen[sy, sx] = True
            ys, xs = [], []
            while q:
                y, x = q.popleft()
                ys.append(y)
                xs.append(x)
                for ny, nx in ((y + 1, x), (y - 1, x), (y, x + 1), (y, x - 1)):
                    if 0 <= ny < h and 0 <= nx < w and mask[ny, nx] and not seen[ny, nx]:
                        seen[ny, nx] = True
                        q.append((ny, nx))
            found.append((len(ys), (min(xs), min(ys), max(xs), max(ys)), (np.array(ys), np.array(xs))))
    return found


def main():
    args = [a for a in sys.argv[1:] if not a.startswith('--')]
    opts = dict(a[2:].split('=') for a in sys.argv[1:] if a.startswith('--') and '=' in a)
    src, name = args[0], args[1]
    mode = opts.get('mode', 'checker')
    top, bottom = float(opts.get('top', 0.09)), float(opts.get('bottom', 0.54))
    img = Image.open(src).convert('RGB')
    w, h = img.size
    box = (0, int(h * top), w, int(h * bottom))
    crop = img.crop(box)
    # reduce para segmentar rápido; el recorte final sale de la imagen completa
    scale = 0.5
    small = crop.resize((int(crop.width * scale), int(crop.height * scale)), Image.LANCZOS)
    hsv = np.array(small.convert('HSV')).astype(float) / 255.0
    sat, val = hsv[..., 1], hsv[..., 2]
    if mode == 'checker':
        mask = (sat > 0.45) | (val < 0.22)
    else:
        mask = (val > 0.86) & (sat < 0.12) | (sat > 0.28) | (val < 0.30) & (sat > 0.1)
    comps = sorted(components(mask), key=lambda c: -c[0])
    main_area, (x0, y0, x1, y1), _ = comps[0]
    keep = np.zeros_like(mask)
    for area, (a0, b0, a1, b1), (ys, xs) in comps:
        # componentes grandes dentro (o justo encima de) la caja del escudo, como la estrella de Platense
        if area >= main_area * 0.01 and a0 >= x0 - 10 and a1 <= x1 + 10 and b1 <= y1 + 10 and b0 >= y0 - (y1 - y0) * 0.35:
            keep[ys, xs] = True
    # rellena huecos (letras y diseños interiores) y suaviza el borde
    from scipy import ndimage
    keep = ndimage.binary_closing(keep, iterations=2)
    keep = ndimage.binary_fill_holes(keep)
    ys, xs = np.nonzero(keep)
    bx0, by0, bx1, by1 = xs.min(), ys.min(), xs.max(), ys.max()
    pad = 3
    bx0, by0 = max(0, bx0 - pad), max(0, by0 - pad)
    bx1, by1 = min(keep.shape[1] - 1, bx1 + pad), min(keep.shape[0] - 1, by1 + pad)
    alpha_small = Image.fromarray((keep * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.0))
    alpha = alpha_small.resize(crop.size, Image.LANCZOS)
    rgba = crop.convert('RGBA')
    rgba.putalpha(alpha.point(lambda v: 255 if v > 200 else (0 if v < 60 else int((v - 60) * 255 / 140))))
    fx0, fy0, fx1, fy1 = int(bx0 / scale), int(by0 / scale), int((bx1 + 1) / scale), int((by1 + 1) / scale)
    shield = rgba.crop((fx0, fy0, fx1, fy1))
    ratio = min(SIZE / shield.width, SIZE / shield.height)
    shield = shield.resize((max(1, int(shield.width * ratio)), max(1, int(shield.height * ratio))), Image.LANCZOS)
    gain = float(opts.get('levels', 1.0))
    if gain != 1.0:
        arr = np.array(shield).astype(float)
        arr[..., :3] = np.clip(arr[..., :3] * gain, 0, 255)
        shield = Image.fromarray(arr.astype(np.uint8), 'RGBA')
    out = Image.new('RGBA', (SIZE, SIZE), (0, 0, 0, 0))
    out.alpha_composite(shield, ((SIZE - shield.width) // 2, (SIZE - shield.height) // 2))
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, name + '.png')
    out.save(path)
    print(path, shield.size)


if __name__ == '__main__':
    main()
