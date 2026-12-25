#!/usr/bin/env python3
"""Canta los cánticos propios del juego: una tribuna sintetizada (sin grabaciones de nadie) con melodías escritas para POTRERO.

Uso: python3 cantar.py <carpeta de salida>      (necesita numpy y ffmpeg con libvorbis)

Cada canto es una lista de (sílaba, nota, tiempos). Lo cantan decenas de voces, cada una con su timbre, su afinación y su
demora; se suman bombo, redoblante y platillo, y el eco del estadio. El final se pliega sobre el principio: el archivo se
repite sin que se note el corte. Mismo resultado siempre (semilla fija).
"""
import subprocess, sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path
import numpy as np

RATE, CONTROL = 24000, 200          # muestras por segundo del sonido y de las curvas de afinación y timbre
VOICES, TOP = 44, 5200.0            # cuántas gargantas y hasta qué frecuencia cantan
# Resonancias de la boca (Hz) y fuerza de cada sonido; cantando fuerte la primera resonancia sube.
MOUTH = {"a": ((780, 1300, 2650, 3500), 1.0), "e": ((520, 1850, 2600, 3500), .95), "o": ((540, 920, 2550, 3400), 1.0),
         "l": ((380, 1250, 2600, 3400), .42), "m": ((290, 1050, 2300, 3300), .30), "v": ((330, 1150, 2400, 3300), .28),
         "d": ((300, 1650, 2600, 3400), .10), "s": ((450, 1500, 2600, 3500), .06), "-": ((540, 920, 2550, 3400), 0.0)}
WIDTH, LEVEL = (95, 120, 170, 230), (1.0, .62, .34, .2)

# Melodías propias. Nota en semitonos sobre LA2 (110 Hz); los tiempos son negras.
CANTOS = {
    "canto_1": dict(bpm=104, base=110.0, drum="lento", notes=[
        ("o", 7, 1.5), ("o", 7, .5), ("o", 10, 1), ("o", 12, 1), ("o", 10, 1.5), ("o", 7, .5), ("o", 5, 2),
        ("o", 5, 1.5), ("o", 5, .5), ("o", 7, 1), ("o", 10, 1), ("o", 7, 3), ("-", 0, 1),
        ("o", 12, 1.5), ("o", 12, .5), ("o", 10, 1), ("o", 12, 1), ("o", 15, 1.5), ("o", 12, .5), ("o", 10, 2),
        ("o", 10, 1), ("o", 7, 1), ("o", 5, 1), ("o", 3, 1), ("o", 0, 3), ("-", 0, 1)]),
    "canto_2": dict(bpm=132, base=123.5, drum="murga", notes=[
        ("da", 7, .5), ("le", 7, .5), ("da", 9, .5), ("le", 7, .5), ("da", 4, .5), ("le", 0, 1), ("-", 0, .5),
        ("da", 7, .5), ("le", 7, .5), ("da", 9, .5), ("le", 11, .5), ("da", 12, .5), ("le", 12, 1), ("-", 0, .5),
        ("da", 12, .5), ("le", 12, .5), ("da", 11, .5), ("le", 9, .5), ("da", 11, .5), ("le", 9, .5), ("o", 7, 1),
        ("va", 5, .5), ("mos", 5, .5), ("va", 4, .5), ("mos", 2, .5), ("o", 0, 1.5), ("-", 0, .5),
        ("da", 4, .5), ("le", 4, .5), ("da", 5, .5), ("le", 4, .5), ("da", 2, .5), ("le", 0, 1), ("-", 0, .5),
        ("da", 4, .5), ("le", 5, .5), ("da", 7, .5), ("le", 9, .5), ("da", 7, .5), ("le", 7, 1), ("-", 0, .5),
        ("va", 12, .5), ("mos", 12, .5), ("va", 11, .5), ("mos", 11, .5), ("va", 9, .5), ("mos", 9, .5), ("va", 7, .5), ("mos", 7, .5),
        ("da", 5, .5), ("le", 7, .5), ("da", 4, .5), ("le", 2, .5), ("o", 0, 1.5), ("-", 0, .5)]),
    "canto_3": dict(bpm=116, base=116.5, drum="murga", notes=[
        ("lo", 0, .5), ("lo", 3, .5), ("lo", 7, 1), ("lo", 7, .5), ("lo", 8, .5), ("lo", 7, 1),
        ("lo", 5, .5), ("lo", 7, .5), ("lo", 5, .5), ("lo", 3, .5), ("lo", 2, 1.5), ("-", 0, .5),
        ("lo", -2, .5), ("lo", 2, .5), ("lo", 5, 1), ("lo", 5, .5), ("lo", 7, .5), ("lo", 5, 1),
        ("lo", 3, .5), ("lo", 5, .5), ("lo", 3, .5), ("lo", 2, .5), ("lo", 0, 1.5), ("-", 0, .5),
        ("va", 7, .5), ("mos", 7, .5), ("va", 12, 1), ("va", 7, .5), ("mos", 7, .5), ("va", 10, 1),
        ("o", 8, .5), ("o", 10, .5), ("o", 8, .5), ("o", 7, .5), ("o", 5, 1.5), ("-", 0, .5),
        ("va", 8, .5), ("mos", 8, .5), ("va", 7, .5), ("mos", 5, .5), ("va", 7, .5), ("mos", 5, .5), ("va", 3, .5), ("mos", 2, .5),
        ("o", 0, 1), ("o", 2, .5), ("o", -1, .5), ("o", 0, 1.5), ("-", 0, .5)]),
}


def smooth(x, seconds):
    n = max(1, int(seconds * CONTROL)); k = np.hanning(n + 2)[1:-1]
    return np.convolve(np.pad(x, (n, n), mode="edge"), k / k.sum(), "same")[n:-n]


def voice(rng, song, total):
    """Una garganta: suma de armónicos con el timbre de cada sonido."""
    beat = 60 / song["bpm"]; steps = int(total * CONTROL) + 1
    pitch, power, mouth = np.zeros(steps), np.zeros(steps), np.zeros((steps, 4)); mouth[:] = MOUTH["o"][0]
    late, size = rng.normal(.02, .032), rng.uniform(.93, 1.13)
    high = rng.random() < .22                                       # chicos y mujeres: una octava arriba
    if high: size *= 1.1
    at, last = 0.0, 7
    for syllable, note, beats in song["notes"]:
        a, b = int((at + late + rng.normal(0, .012)) * CONTROL), int((at + beats * beat + late) * CONTROL); at += beats * beat
        a, b = max(0, a), min(steps, max(a + 4, b))
        note = last if syllable == "-" else note; last = note
        pitch[a:b] = note
        sounds = list(syllable); short = int(.055 * CONTROL)
        spans = []
        if len(sounds) == 1: spans = [(sounds[0], a, b)]
        else:
            tail = int(.07 * CONTROL) if len(sounds) == 3 else 0
            spans = [(sounds[0], a, a + short), (sounds[1], a + short, b - tail)] + ([(sounds[2], b - tail, b)] if tail else [])
        for s, i, j in spans: mouth[i:j] = MOUTH[s][0]; power[i:j] = MOUTH[s][1]
        if syllable != "-": power[b - int(.03 * CONTROL):b] *= .45      # se nota dónde empieza cada sílaba
    drift = smooth(rng.normal(0, 1, steps), .5); drift *= .16 / (drift.std() + 1e-9)
    semis = smooth(pitch, .06) + rng.normal(0, .17) + drift + .12 * np.sin(2 * np.pi * rng.uniform(4.6, 6) * np.arange(steps) / CONTROL + rng.uniform(0, 6))
    f0 = song["base"] * 2 ** (semis / 12) * (2 if high else 1)
    power, mouth = smooth(power, .035), np.stack([smooth(mouth[:, k], .045) for k in range(4)], 1) * size
    n = int(total * RATE); t = np.arange(n) / RATE * CONTROL; grid = np.arange(steps)
    f = np.interp(t, grid, f0); phase = np.cumsum(f) / RATE; out = np.zeros(n)
    rough = 1 + .16 * smooth(rng.normal(0, 1, steps), .02) * 3             # voz gastada de gritar
    for h in range(1, int(TOP / f0.min()) + 1):
        w = h * f0; gain = np.zeros(steps)
        for k in range(4): gain += LEVEL[k] / (1 + ((w - mouth[:, k]) / WIDTH[k]) ** 2)
        gain = (gain + .012) * h ** -.35 * power * rough * np.clip((TOP - w) / 600, 0, 1)
        out += np.interp(t, grid, gain) * np.sin(2 * np.pi * (h * phase + rng.random()))
    breath = rng.normal(0, 1, n); breath = np.diff(breath, prepend=0) * np.interp(t, grid, power) * .02
    return (out + breath) * rng.uniform(.6, 1.15)


def fold(x, n):
    """Lo que sobra después del final suena encima del principio."""
    out = np.zeros(n)
    for i in range(0, len(x), n): p = x[i:i + n]; out[:len(p)] += p
    return out


def drums(song, n, rng):
    beat = 60 / song["bpm"]; out = np.zeros(n + RATE * 2); beats = round(n / RATE / beat)
    def put(at, sound, level): i = int((at * beat + rng.normal(0, .006)) * RATE); i = max(0, i); out[i:i + len(sound)] += sound * level
    t = np.arange(int(.42 * RATE)) / RATE
    bass = np.sin(2 * np.pi * (58 * t + 34 * .045 * (1 - np.exp(-t / .045)))) * np.exp(-t / .13) + rng.normal(0, .25, len(t)) * np.exp(-t / .008)
    s = np.arange(int(.16 * RATE)) / RATE; snare = (np.diff(rng.normal(0, 1, len(s)), prepend=0) * .6 + .5 * np.sin(2 * np.pi * 190 * s)) * np.exp(-s / .045)
    c = np.arange(int(.5 * RATE)) / RATE; cymbal = np.diff(np.diff(rng.normal(0, 1, len(c)), prepend=0), prepend=0) * np.exp(-c / .14) * .35
    bar = {"lento": ([0, 1.5, 2, 3], [1, 3], [0]), "murga": ([0, .75, 1.5, 2, 2.75, 3.5], [1, 2.5, 3, 3.25], [0, 1.5, 3])}[song["drum"]]
    for b in range(0, beats, 4):
        for sound, spots, level in ((bass, bar[0], 1.0), (snare, bar[1], .3), (cymbal, bar[2], .22)):
            for x in spots: put(b + x, sound, level * rng.uniform(.8, 1.1))
    return fold(out, n)


def low(x, cut):
    """Filtro suave que deja pasar lo grave (en frecuencia, circular: no rompe la repetición)."""
    f = np.fft.rfftfreq(len(x), 1 / RATE); return np.fft.irfft(np.fft.rfft(x) / np.sqrt(1 + (f / cut) ** 4), len(x))


def sing(name, folder):
    song = CANTOS[name]; rng = np.random.default_rng(sum(map(ord, name)) * 101)
    seconds = sum(b for _, _, b in song["notes"]) * 60 / song["bpm"]; n = int(seconds * RATE); total = seconds + .4
    near, far = np.zeros(n), np.zeros(n)
    for v in range(VOICES):
        x = fold(voice(rng, song, total), n); x = np.roll(x, int(rng.uniform(0, .035) * RATE))
        if v < VOICES // 4: near += x
        far += np.roll(x, int(rng.uniform(.01, .05) * RATE)) * .8
    voices = near * .7 + low(far, 2600); voices /= voices.std()
    kit = drums(song, n, rng); kit /= np.abs(kit).max()
    m = int(1.7 * RATE); tail = rng.normal(0, 1, m) * np.exp(-np.arange(m) / RATE / .42); tail[:int(.012 * RATE)] = 0
    dry = voices + kit * 2.4
    wet = np.fft.irfft(np.fft.rfft(dry) * np.fft.rfft(np.pad(tail, (0, n - m))), n); wet = low(wet, 2300); wet *= dry.std() / wet.std()
    crowd = low(rng.normal(0, 1, n), 900); crowd /= crowd.std()
    mix = dry + wet * .55 + crowd * .10
    mix = np.fft.irfft(np.fft.rfft(mix) * (np.fft.rfftfreq(n, 1 / RATE) > 45), n)
    mix = np.tanh(mix / mix.std() * .24 * 1.5) / 1.5; mix *= .9 / np.abs(mix).max()
    out = Path(folder) / (name + ".ogg")
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-f", "f32le", "-ar", str(RATE), "-ac", "1", "-i", "-", "-map_metadata", "-1", "-fflags", "+bitexact", "-flags:a", "+bitexact", "-c:a", "libvorbis", "-q:a", "0", str(out)],
                   input=mix.astype("<f4").tobytes(), check=True)
    return "%s: %.1f s, %d KB, %.1f dB" % (name, seconds, out.stat().st_size // 1024, 20 * np.log10(mix.std()))


if __name__ == "__main__":
    target = Path(sys.argv[1]); target.mkdir(parents=True, exist_ok=True)
    for name, song in CANTOS.items(): assert sum(b for _, _, b in song["notes"]) % 4 == 0, name + ": los compases no cierran"
    with ProcessPoolExecutor(3) as pool: print(*pool.map(sing, CANTOS, [target] * len(CANTOS)), sep="\n")
