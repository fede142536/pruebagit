#!/usr/bin/env python3
"""Lee las medidas que guarda `Web/sesion.js <plan> --revisar archivo` y dice qué textos quedaron descentrados en su botón, salidos, encimados o con letra ilegible.

Uso: python3 Web/revisar_textos.py [--pantallas] archivo.jsonl [más archivos]. Todo en unidades del lienzo (1080 de alto). Sale con 1 si encuentra algo.
Con --pantallas dice además qué pantallas tienen su contenido cargado a un lado (muchas lo están a propósito: es una ayuda, no una falla).
"""
import json
import os
import re
import sys

CENTER, EDGE, OVERLAP = 5.0, 2.0, 4.0   # cuánto se perdona: corrido, salido y encimado
SMALLEST = 22.0                         # letra más chica que se lee en un celular (UiKit.MinLetter pide 25; la carrera se dibuja al 88 % para dejar lugar a su barra)
BUTTON_HEIGHT = 150.0                   # hasta esta altura, un recuadro es un botón o una placa

# A propósito: el título del menú va sobre un trazo de pincel corrido (D-227); el total de obras deja lugar a CONTRATAR; el rótulo de la distancia de cámara va
# entre sus dos botones; las vacaciones de la línea de tiempo tienen encima, en parte, el velo de lo que ya pasó.
ON_PURPOSE = re.compile(r'^(FÚTBOL DE PRIMERA|TOTAL REMODELACIÓN\b.*|DISTANCIA|VACACIONES \d+ días)$', re.S)
# Iniciales dentro del escudo de los clubes sin imagen: son dibujo, el nombre va al lado.
INITIALS = re.compile(r'^[A-ZÑ]{2,4}$')
# Nombres y números de los jugadores en la cancha: siguen a cada uno y se cruzan cuando ellos se cruzan.
PLAYER = re.compile(r'^\d+( [^\d]+)?$')
# El cartel «31 Márquez» pasa por detrás de los botones cuando el jugador va por ese costado.
FOLLOWING = re.compile(r'^\d+ [^\d]+$')


def floating():
    """Rótulos que acompañan al jugador o que entran deslizándose: la carga del tiro y del centro, y la placa del goleador."""
    folder = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Data', 'locale')
    words = set()
    for name in ('ui.es.json', 'ui.en.json'):
        with open(os.path.join(folder, name), encoding='utf-8') as file:
            words.update(re.findall(r'"mx\.charge\.\d+": "([^"]+)"', file.read()))
    return re.compile(r"^(\d+(\+\d+)?'.*|" + '|'.join(re.escape(w) for w in sorted(words)) + ')$', re.S)


FLOATING = floating()


def load(line):
    screen = json.loads(line)
    k = 1080.0 / screen['h']
    if screen['w'] / screen['h'] < 16 / 9:
        k = 1920.0 / screen['w']
    boxes, texts = [], []
    for order, row in enumerate(screen['boxes'].splitlines()):
        part = row.split(' ')
        if part[0] in 'IO':
            x0, y0, x1, y1 = (float(v) * k for v in part[1:5])
            boxes.append((min(x0, x1), min(y0, y1), max(x0, x1), max(y0, y1), order, part[0] == 'O'))
        else:
            x0, y0, x1, y1 = (float(v) * k for v in part[4:8])
            if x1 > x0 and ' '.join(part[8:]).strip():
                texts.append(dict(anchor=int(part[1]), size=float(part[2]) * k, lines=int(part[3]), box=(x0, y0, x1, y1), order=order,
                                  text=re.sub(r'<[^>]+>', '', ' '.join(part[8:])).strip()))
    return screen['name'], screen['w'] * k, boxes, texts


def inside(box, x, y):
    return box[0] <= x <= box[2] and box[1] <= y <= box[3]


def check(boxes, texts):
    # Lo que quedó debajo de una ventana no se mira.
    shown = [t for t in texts if not any(b[4] > t['order'] and (b[5] or b[2] - b[0] > 500 and b[3] - b[1] > 300)
                                         and inside(b, (t['box'][0] + t['box'][2]) / 2, (t['box'][1] + t['box'][3]) / 2) for b in boxes)]
    for t in shown:
        if ON_PURPOSE.match(t['text']) or FLOATING.match(t['text']):
            continue
        if t['size'] < SMALLEST - 0.6 and not INITIALS.match(t['text']):
            yield 'CHICO', t['size'], t
        x0, y0, x1, y1 = t['box']
        cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
        around = [b for b in boxes if b[4] < t['order'] and inside(b, cx, cy) and b[2] - b[0] > 30 and b[3] - b[1] > t['size'] * 0.8]
        # Lo que quedó tapado por la ventana donde está el texto no es su recuadro.
        window = max((b[4] for b in around if b[2] - b[0] > 500 and b[3] - b[1] > 300), default=-1)
        around = [b for b in around if b[4] >= window]
        if not around:
            continue
        b = min(around, key=lambda b: (b[2] - b[0]) * (b[3] - b[1]))
        out = max(b[0] - x0, x1 - b[2], b[1] - y0, y1 - b[3])
        if out > EDGE and not PLAYER.match(t['text']):  # el número sigue al jugador y puede pasar por el borde de un panel
            yield 'SALIDO', out, t
        if b[3] - b[1] > BUTTON_HEIGHT:
            continue
        mates = [o for o in shown if o is not t and inside(b, (o['box'][0] + o['box'][2]) / 2, (o['box'][1] + o['box'][3]) / 2)]
        # Con un dibujo a un costado del recuadro (la flecha de INTERIOR), el texto se centra en lo que queda.
        drawing = any(o is not b and b[4] < o[4] < t['order'] and o[2] - o[0] < (b[2] - b[0]) * 0.4 and inside(b, (o[0] + o[2]) / 2, (o[1] + o[3]) / 2)
                      and not x0 < (o[0] + o[2]) / 2 < x1 for o in boxes)
        if t['anchor'] % 3 == 1 and not mates and not drawing and abs(cx - (b[0] + b[2]) / 2) > CENTER:
            yield 'CORRIDO', cx - (b[0] + b[2]) / 2, t
        if not mates and abs(cy - (b[1] + b[3]) / 2) > CENTER:
            yield 'ALTO/BAJO', cy - (b[1] + b[3]) / 2, t
    for i, a in enumerate(shown):
        for b in shown[i + 1:]:
            w = min(a['box'][2], b['box'][2]) - max(a['box'][0], b['box'][0])
            h = min(a['box'][3], b['box'][3]) - max(a['box'][1], b['box'][1])
            if w > OVERLAP and h > OVERLAP and not (PLAYER.match(a['text']) and PLAYER.match(b['text'])) \
                    and not any(p.match(t['text']) for p in (FLOATING, FOLLOWING) for t in (a, b)):  # la carga del tiro va a propósito por encima de los botones (PlayerHud)
                yield 'ENCIMADO', min(w, h), dict(a, text=a['text'][:40] + ' / ' + b['text'][:40])


def spread(width, boxes, texts):
    """Cuánto está corrido el conjunto de la pantalla respecto del centro (solo menús: algo que ocupe más de la mitad del ancho)."""
    parts = [b for b in boxes if b[2] - b[0] < width * 0.9 and b[0] > 0 and b[2] < width] + [t['box'] for t in texts]
    if not parts:
        return 0.0
    left, right = min(p[0] for p in parts), max(p[2] for p in parts)
    return (left + right - width) / 2 if right - left > width * 0.5 else 0.0


def main():
    found = {}
    screens = 0
    whole = '--pantallas' in sys.argv
    for path in (a for a in sys.argv[1:] if a != '--pantallas'):
        with open(path, encoding='utf-8') as lines:
            for line in lines:
                name, width, boxes, texts = load(line)
                screens += 1
                off = spread(width, boxes, texts)
                if whole and abs(off) > CENTER:
                    title = max(texts, key=lambda t: t['size'])
                    found.setdefault(('PANTALLA', title['text'][:40], round(off)), (name, off, title['box'], title['text'][:60], []))[4].append(name)
                for kind, much, t in check(boxes, texts):
                    key = (kind, re.sub(r'\d+', '#', t['text'][:60]), round(t['box'][0] / 40))
                    found.setdefault(key, (name, much, t['box'], t['text'][:90], []))[4].append(name)
    for (kind, *_), (name, much, box, text, seen) in sorted(found.items(), key=lambda f: (f[0][0], f[1][0])):
        print(f'{kind:9} {much:6.1f}  {name:28} x{(box[0] + box[2]) / 2:5.0f} y{(box[1] + box[3]) / 2:5.0f}  «{text}» ({len(seen)})')
    print(f'{screens} pantallas, {len(found)} textos para revisar')
    return 1 if found else 0


if __name__ == '__main__':
    sys.exit(main())
