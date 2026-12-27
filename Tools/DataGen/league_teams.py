"""Genera Data/teams/leagues.json (clubes de las ligas vivas que no estaban en el juego) y completa los de Brasil y Uruguay de continental.json (D-314).

Uso: python3 Tools/DataGen/league_teams.py   (y después Tools/build-core.sh, que lo copia a Unity)
Lee Tools/DataGen/leagues_source.json (datos de Wikipedia, CC BY-SA 4.0; lo arma league_wiki.py) y Tools/DataGen/league_clubs.py (datos y estimaciones propias).
Los clubes que ya estaban conservan a sus jugadores en el mismo orden: solo se les ajusta la media y el puesto, se les pone la edad y se suman los que faltan al
final (los identificadores de una carrera guardada salen del lugar en la lista).
"""
import hashlib
import json
import os
import re
import sys
import unicodedata

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from league_clubs import BORN as BORN_TEXT, LEAGUES  # noqa: E402

BORN = {name.strip(): int(row[:4]) for row in BORN_TEXT.strip().split('\n') for name in row[5:].split(',')}
ROOT = os.path.join(HERE, '..', '..')
TEAMS = os.path.join(ROOT, 'Data', 'teams')
AGES_ON = 2026          # año de las edades: el de la temporada con la que empieza la carrera
MAX_SQUAD, MIN_SQUAD, KEEPERS = 27, 18, 3
SAMPLE = 14             # jugadores que definen la fuerza del club (como LevelSample en el juego)
GAP, SPREAD, FLOOR = 6.0, 3.0, 14  # cuánto por debajo de la fuerza queda, en promedio, un suplente sin media propia; cuánto varía; y lo más bajo
FAME = 60000.0          # largo de artículo que ya no suma más prominencia
FIRST_AGE, LAST_AGE = 16, 42
LINE_OF = {'POR': 'GK', 'DFC': 'DF', 'LD': 'DF', 'LI': 'DF', 'MCD': 'MF', 'MC': 'MF', 'MCO': 'MF', 'MD': 'MF', 'MI': 'MF', 'ED': 'FW', 'EI': 'FW', 'DC': 'FW'}
ORDER = {p: i for i, p in enumerate(['POR', 'LD', 'DFC', 'LI', 'MCD', 'MC', 'MCO', 'MD', 'MI', 'ED', 'EI', 'DC'])}
NEED = {'DF': ['DFC', 'DFC', 'LD', 'LI', 'DFC', 'DFC', 'LD', 'LI'], 'MF': ['MCD', 'MC', 'MC', 'MCO', 'MCD', 'MC', 'MI', 'MD'], 'FW': ['DC', 'EI', 'ED', 'DC', 'EI', 'ED']}
CODES = {'Argentina': 'ARG', 'Brazil': 'BRA', 'Uruguay': 'URU', 'Paraguay': 'PAR', 'Chile': 'CHI', 'Colombia': 'COL', 'Ecuador': 'ECU', 'Bolivia': 'BOL', 'Venezuela': 'VEN',
         'Spain': 'ESP', 'Italy': 'ITA', 'Portugal': 'POR', 'Belgium': 'BEL', 'Guinea': 'GUI', 'Morocco': 'MAR', 'Panama': 'PAN', 'Angola': 'ANG', 'SPA': 'ESP', 'KVX': 'KOS',
         'SER': 'SRB', 'SLO': 'SVN', 'LTU': 'LIT', 'NIG': 'NGA'}
TIERS = {'B': 'Big', 'M': 'Mid', 'D': 'Development'}


def seed(*parts):
    return int(hashlib.sha256('|'.join(map(str, parts)).encode()).hexdigest()[:8], 16)


def plain(name):
    """Nombre sin acentos ni mayúsculas, para comparar."""
    text = name.replace('ı', 'i').replace('ø', 'o').replace('Ø', 'O').replace('đ', 'd').replace('Đ', 'D').replace('ł', 'l').replace('Ł', 'L').replace('’', "'")
    return ''.join(c for c in unicodedata.normalize('NFD', text) if not unicodedata.combining(c)).lower()


def stars_of(text, names, club, problems):
    """{nombre completo: (puesto, media)} de las figuras escritas a mano; «=» pide el nombre exacto."""
    found = {}
    for item in filter(None, (x.strip() for x in text.split(','))):
        words = item.split(' ')
        rating = int(words.pop())
        position = words.pop() if words[-1] in LINE_OF else 'POR'
        key = plain(' '.join(words))
        exact = [n for n in names if plain(n) == key.lstrip('=')]
        whole = [n for n in names if re.search(r'(?<!\w)' + re.escape(key) + r'(?!\w)', plain(n))]
        match = exact or ([] if key.startswith('=') else whole)
        if len(match) != 1:
            problems.append(f'{club}: «{" ".join(words)}» → {match or "nadie"}')
            continue
        if match[0] in found:
            problems.append(f'{club}: {match[0]} está dos veces')
        found[match[0]] = (position, rating)
    return found


def age_of(born):
    age = AGES_ON - born
    return age if FIRST_AGE <= age <= LAST_AGE else 0


def positions(players):
    """Puesto fino de los que no lo tienen a mano: se cubre primero lo que le falta al plantel."""
    for line, need in NEED.items():
        group = [p for p in players if p['line'] == line]
        left = list(need)
        for p in group:
            if p.get('pos') in left:
                left.remove(p['pos'])
        for i, p in enumerate(p for p in group if 'pos' not in p):
            p['pos'] = left.pop(0) if left else need[i % len(need)]
    for p in players:
        if p['line'] == 'GK':
            p['pos'] = 'POR'


def rate(players, strength):
    """Medias: las figuras conservan su orden y el promedio de los catorce mejores da la fuerza del club."""
    fixed = sorted((p['star'] for p in players if 'star' in p), reverse=True)[:SAMPLE]
    if len(fixed) == SAMPLE:
        shift = strength - sum(fixed) / SAMPLE
        for p in players:
            if 'star' in p and abs(shift) >= 0.5:
                p['star'] += shift
    others = [p for p in players if 'star' not in p]
    for p in others:
        p['value'] = strength - GAP + (seed(p['name'], 'media') % 1000 / 1000.0 - 0.5) * 2 * SPREAD + 3.0 * min(1.0, p['fame'] / FAME) - (3.0 if p.get('young') else 0.0)
    ceiling = min([strength + 1.0] + ([sorted(fixed)[len(fixed) // 3]] if fixed else []))
    low, high = -10.0, 10.0
    for _ in range(40):
        shift = (low + high) / 2
        final = [p['star'] if 'star' in p else min(ceiling, p['value'] + shift) for p in players]
        if sum(sorted(final, reverse=True)[:SAMPLE]) / SAMPLE < strength:
            low = shift
        else:
            high = shift
    shift = max(-1.0, min(shift, 4.0))  # con pocas figuras se acercan a la fuerza del club; con muchas, quedan donde les toca a los suplentes
    for p in players:
        value = p['star'] if 'star' in p else max(strength - FLOOR, min(ceiling, p['value'] + shift))
        p['rating'] = int(round(value))


def read(rows, stars, home):
    """Jugadores de la fuente con lo que se sabe de cada uno."""
    players = []
    for number, nation, line, name, born, length in rows:
        born = born or BORN.get(name)
        code = CODES.get(nation, nation if re.fullmatch('[A-Z]{3}', nation or '') else home)
        p = dict(name=name, n=number, line=line, nation=code, age=age_of(born) if born else 0, fame=length)
        p['young'] = 0 < p['age'] < 20
        if name in stars:
            p['pos'], p['star'] = stars[name]
            p['line'] = LINE_OF[p['pos']]
        players.append(p)
    return players


def choose(players):
    """El plantel que entra: tres arqueros y los de campo con media propia, dorsal bajo y más artículo."""
    rank = lambda p: (-('star' in p), -p.get('star', 0), -(min(1.0, p['fame'] / FAME) + (0.5 if 1 <= p['n'] <= 30 else 0.0)))
    keepers = sorted((p for p in players if p['line'] == 'GK'), key=rank)[:KEEPERS]
    return keepers + sorted((p for p in players if p['line'] != 'GK'), key=rank)[:MAX_SQUAD - len(keepers)]


SHORT = {'Vinícius Júnior': 'Vinícius Jr.', 'Luiz Júnior': 'Luiz Júnior'}  # la última palabra no es el apellido


def line(p):
    return {'Name': p['name'], **({'ShortName': SHORT[p['name']]} if p['name'] in SHORT else {}), 'Number': p['n'], 'Position': p['pos'], 'Rating': p['rating'], 'Nationality': p['nation'], **({'Age': p['age']} if p['age'] else {})}


def club_info(f):
    return {'Founded': int(f['founded']), 'Stadium': f['stadium'], 'Capacity': int(f['capacity']), 'Tier': TIERS[f['tier']], 'City': f['city']}


def new_team(f, country, rows, problems):
    stars = stars_of(f['stars'], [r[3] for r in rows], f['name'], problems)
    players = choose(read(rows, stars, {'Brasil': 'BRA', 'Uruguay': 'URU'}.get(country, '')))
    positions(players)
    rate(players, float(f['strength']))
    players.sort(key=lambda p: (ORDER[p['pos']], -p['rating']))
    used = set()
    for p in players:  # un dorsal repetido o vacío queda en 0: el juego asigna uno libre
        p['n'] = 0 if p['n'] in used else p['n']
        used.add(p['n'])
    shirt, second, pattern, shorts, socks = f['home'].split()
    shirt2, second2, shorts2 = f['away'].split()
    return {'Name': f['name'], 'ShortName': f['code'], **({'CommonName': f['common']} if f['common'] and f['common'] != f['name'] else {}), 'Style': f['style'], 'Formation': f['formation'],
            'Home': {'Shirt': shirt, 'Secondary': second, 'Pattern': pattern, 'Shorts': shorts, 'Socks': socks},
            'Away': {'Shirt': shirt2, 'Secondary': second2, 'Pattern': 'Solid', 'Shorts': shorts2, 'Socks': shirt2},
            'League': country, 'Club': club_info(f), 'Players': [line(p) for p in players]}


def enrich(team, f, country, rows, problems):
    """Un club que ya estaba: mismos jugadores en el mismo orden, con edad y media al día, y los que faltan al final."""
    by_name = {plain(r[3]): r for r in rows}
    names = [p['Name'] for p in team['Players']] + [r[3] for r in rows if plain(r[3]) not in {plain(p['Name']) for p in team['Players']}]
    stars = stars_of(f['stars'], names, f['name'], problems)
    old = []
    for p in team['Players']:
        row = by_name.pop(plain(p['Name']), None)
        q = dict(name=p['Name'], n=p['Number'], line=LINE_OF[p['Position']], pos=p['Position'], nation=p['Nationality'], age=age_of((row and row[4]) or BORN.get(p['Name']) or 0) or p.get('Age', 0), fame=row[5] if row else 0)
        q['young'] = 0 < q['age'] < 20
        if q['name'] in stars:
            q['pos'], q['star'] = stars[q['name']]
            q['line'] = LINE_OF[q['pos']]
        old.append(q)
    fresh = [p for p in read([r for r in rows if plain(r[3]) in by_name], stars, {'Brasil': 'BRA', 'Uruguay': 'URU'}[country]) if 'star' in p]
    used = {p['n'] for p in old}
    for p in fresh:
        p['n'] = 0 if p['n'] in used else p['n']
        used.add(p['n'])
    rate(old + fresh, float(f['strength']))
    team['Players'] = [line(p) for p in old + fresh]
    team['Club'] = club_info(f)
    team['Formation'] = f['formation'] or team['Formation']


def dump(data, path):
    text = json.dumps(data, ensure_ascii=False, indent=2)
    text = re.sub(r'\{\s*"Name": ("(?:[^"\\]|\\.)*"(?:,\s*"ShortName": "(?:[^"\\]|\\.)*")?),\s*"Number": (\d+),\s*"Position": "(\w+)",\s*"Rating": (\d+),\s*"Nationality": "(\w*)"(?:,\s*"Age": (\d+))?\s*\}',
                  lambda m: f'{{"Name": {re.sub(chr(10) + " *", " ", m[1])}, "Number": {m[2]}, "Position": "{m[3]}", "Rating": {m[4]}, "Nationality": "{m[5]}"' + (f', "Age": {m[6]}' if m[6] else '') + '}', text)
    with open(path, 'w') as out:
        out.write(text + '\n')


def main():
    squads = json.load(open(os.path.join(HERE, 'leagues_source.json')))['Squads']
    continental = json.load(open(os.path.join(TEAMS, 'continental.json')))
    existing = {t['Name']: t for t in continental['Teams']}
    fields = ['article', 'name', 'common', 'code', 'city', 'founded', 'stadium', 'capacity', 'tier', 'strength', 'formation', 'style', 'home', 'away', 'stars']
    teams, problems = [], []
    for country, text in LEAGUES.items():
        for raw in filter(None, text.strip().split('\n')):
            f = dict(zip(fields, raw.split('|')))
            rows = squads[country + '/' + f['article']]
            if f['code'] == '=':
                enrich(existing[f['name']], f, country, rows, problems)
                team = existing[f['name']]
            else:
                team = new_team(f, country, rows, problems)
                teams.append(team)
            top = sorted((p['Rating'] for p in team['Players']), reverse=True)[:SAMPLE]
            lines = [p['Position'] for p in team['Players']]
            if abs(sum(top) / SAMPLE - float(f['strength'])) > 1.0 or len(lines) < MIN_SQUAD or lines.count('POR') < 1 or lines.count('DFC') < 2 or lines.count('DC') < 1:
                problems.append(f"{f['name']}: fuerza {sum(top) / SAMPLE:.1f} (pedida {f['strength']}), {len(lines)} jugadores")
    listed = {raw.split('|')[1] for text in LEAGUES.values() for raw in text.strip().split('\n')}
    for t in continental['Teams']:  # un club de esos países que no figura en su primera división: sigue en las copas y el mercado, pero no en la liga
        if t['League'] in LEAGUES and t['Name'] not in listed:
            t['LowerDivision'] = True
    dump({'Source': 'en.wikipedia.org, artículo de cada club, plantel actual (consultado el 26 y 27/12/2026). Texto con licencia CC BY-SA 4.0.', 'Updated': '2026-12-27',
          'Notes': 'Nombre, dorsal, nacionalidad, línea y edad (cuando la fuente la da) reales según la fuente. Medias, puesto fino, estilo, formación y jerarquía: ESTIMACIÓN PROPIA. '
                   'Colores aproximados, sin escudos. Generado por Tools/DataGen/league_teams.py.', 'Teams': teams}, os.path.join(TEAMS, 'leagues.json'))
    dump(continental, os.path.join(TEAMS, 'continental.json'))
    everyone = [p for t in teams for p in t['Players']]
    print(f"{len(teams)} clubes nuevos, {len(everyone)} jugadores, {sum('Age' in p for p in everyone)} con edad")
    print('\n'.join(problems))


main()
