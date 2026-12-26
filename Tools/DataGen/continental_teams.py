#!/usr/bin/env python3
"""Genera Data/teams/continental.json: los rivales de Libertadores y Sudamericana con plantel real (D-196).

Uso: python3 continental_teams.py CARPETA   (páginas de en.wikipedia.org guardadas como 00.html, 01.html... en el orden de
Data/balance/career.json → Continental.Clubs).

Nombre, dorsal, nacionalidad y línea (arquero, defensor, medio, delantero) salen de la página. El puesto fino y la media son
estimaciones propias: la media de los 14 mejores de cada club se ajusta a la fuerza que ya tenía en career.json.
"""
import hashlib, html, json, os, re, sys

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..')
MAX_SQUAD = 28
YOUTH = re.compile(r'youth|reserve', re.I)
WANTED = re.compile(r'current squad|first[- ]team|^squad$|^first team|players under contract', re.I)

# camiseta, segundo color, dibujo, pantalón, medias | alternativa: camiseta, segundo color, pantalón y medias. Aproximados y sin escudos.
KITS = {
    'Flamengo': ('FLA', '#C8102E #111111 Band #FFFFFF #C8102E', '#FFFFFF #C8102E #FFFFFF'),
    'Palmeiras': ('PAL', '#006437 #FFFFFF Solid #FFFFFF #006437', '#FFFFFF #006437 #006437'),
    'Botafogo': ('BOT', '#111111 #FFFFFF Stripes #111111 #FFFFFF', '#FFFFFF #111111 #FFFFFF'),
    'Atlético Mineiro': ('CAM', '#111111 #FFFFFF Stripes #111111 #FFFFFF', '#FFFFFF #111111 #FFFFFF'),
    'Fluminense': ('FLU', '#8A1538 #00613C Stripes #FFFFFF #FFFFFF', '#FFFFFF #8A1538 #FFFFFF'),
    'Internacional': ('INT', '#E5050F #FFFFFF Solid #FFFFFF #E5050F', '#FFFFFF #E5050F #E5050F'),
    'São Paulo': ('SAO', '#FFFFFF #D50032 Band #FFFFFF #FFFFFF', '#D50032 #111111 #111111'),
    'Atlético Nacional': ('NAL', '#00853F #FFFFFF Stripes #FFFFFF #00853F', '#FFFFFF #00853F #FFFFFF'),
    'Millonarios': ('MIL', '#1547B0 #FFFFFF Solid #FFFFFF #1547B0', '#FFFFFF #1547B0 #1547B0'),
    'Junior': ('JUN', '#D0021B #FFFFFF Stripes #1B3C8C #D0021B', '#FFFFFF #1B3C8C #FFFFFF'),
    'Colo-Colo': ('CCO', '#FFFFFF #111111 Solid #111111 #FFFFFF', '#111111 #FFFFFF #111111'),
    'Universidad de Chile': ('UCH', '#12339B #E5050F Solid #12339B #12339B', '#FFFFFF #12339B #FFFFFF'),
    'Palestino': ('PLS', '#FFFFFF #007A3D Stripes #007A3D #FFFFFF', '#111111 #CE1126 #111111'),
    'LDU Quito': ('LDU', '#FFFFFF #1B2A6B Solid #FFFFFF #FFFFFF', '#1B2A6B #FFFFFF #1B2A6B'),
    'Independiente del Valle': ('IDV', '#111111 #1C63B7 Stripes #111111 #111111', '#FFFFFF #1C63B7 #FFFFFF'),
    'Barcelona SC': ('BSC', '#FFD100 #111111 Solid #111111 #FFD100', '#111111 #FFD100 #111111'),
    'Peñarol': ('PEN', '#FFD100 #111111 Stripes #111111 #111111', '#FFFFFF #111111 #FFFFFF'),
    'Nacional': ('NAC', '#FFFFFF #1B3C8C Solid #1B3C8C #1B3C8C', '#D0021B #FFFFFF #D0021B'),
    'Liverpool de Montevideo': ('LIV', '#1B2A6B #111111 Stripes #111111 #111111', '#FFFFFF #1B2A6B #FFFFFF'),
    'Cerro Porteño': ('CER', '#1A2F7C #C8102E Stripes #1A2F7C #1A2F7C', '#FFFFFF #1A2F7C #FFFFFF'),
    'Olimpia': ('OLI', '#FFFFFF #111111 Band #111111 #FFFFFF', '#111111 #FFFFFF #111111'),
    'Universitario': ('UNI', '#F3E3B3 #8A1538 Solid #111111 #111111', '#8A1538 #F3E3B3 #8A1538'),
    'Alianza Lima': ('ALI', '#1B2A6B #FFFFFF Stripes #1B2A6B #1B2A6B', '#FFFFFF #1B2A6B #FFFFFF'),
    'The Strongest': ('STR', '#FFD100 #111111 Stripes #111111 #111111', '#FFFFFF #111111 #FFFFFF'),
    'Bolívar': ('BOL', '#6CACE4 #FFFFFF Solid #6CACE4 #6CACE4', '#1B2A6B #6CACE4 #1B2A6B'),
    'Carabobo': ('CAR', '#7A1F3D #FFFFFF Solid #7A1F3D #7A1F3D', '#FFFFFF #7A1F3D #FFFFFF'),
    'Cruzeiro': ('CRU', '#0033A0 #FFFFFF Solid #FFFFFF #FFFFFF', '#FFFFFF #0033A0 #0033A0'),
    'Grêmio': ('GRE', '#0D80BF #111111 Stripes #111111 #FFFFFF', '#FFFFFF #0D80BF #FFFFFF'),
    'Corinthians': ('COR', '#FFFFFF #111111 Solid #111111 #FFFFFF', '#111111 #FFFFFF #111111'),
    'Vasco da Gama': ('VAS', '#111111 #FFFFFF Sash #111111 #111111', '#FFFFFF #111111 #FFFFFF'),
    'Bahia': ('BAH', '#FFFFFF #0060AE Solid #0060AE #E5050F', '#0060AE #E5050F #0060AE'),
    'Fortaleza': ('FOR', '#0B3D91 #D0021B Band #0B3D91 #0B3D91', '#FFFFFF #0B3D91 #FFFFFF'),
    'Santa Fe': ('SFE', '#D0021B #FFFFFF Solid #FFFFFF #D0021B', '#FFFFFF #D0021B #FFFFFF'),
    'Tolima': ('TOL', '#7A1F3D #FFD100 Solid #7A1F3D #7A1F3D', '#FFFFFF #7A1F3D #FFFFFF'),
    'Deportivo Cali': ('CAL', '#00753A #FFFFFF Solid #FFFFFF #00753A', '#FFFFFF #00753A #FFFFFF'),
    'Universidad Católica': ('UCA', '#FFFFFF #1547B0 Band #1547B0 #FFFFFF', '#1547B0 #FFFFFF #1547B0'),
    'Cobresal': ('COB', '#F26B21 #FFFFFF Solid #00753A #F26B21', '#FFFFFF #F26B21 #FFFFFF'),
    "O'Higgins": ('OHI', '#6CACE4 #FFFFFF Solid #111111 #6CACE4', '#111111 #6CACE4 #111111'),
    'Emelec': ('EME', '#1E5AA8 #FFFFFF Solid #FFFFFF #1E5AA8', '#9AA0A6 #1E5AA8 #1E5AA8'),
    'Aucas': ('AUC', '#FFD100 #D0021B Solid #D0021B #FFD100', '#D0021B #FFD100 #D0021B'),
    'Universidad Católica del Ecuador': ('UCE', '#6CACE4 #FFFFFF Solid #FFFFFF #6CACE4', '#FFFFFF #6CACE4 #FFFFFF'),
    'Defensor Sporting': ('DEF', '#5B2A86 #FFFFFF Solid #111111 #5B2A86', '#FFFFFF #5B2A86 #FFFFFF'),
    'Montevideo City Torque': ('TOR', '#6CACE4 #FFFFFF Solid #FFFFFF #6CACE4', '#1B2A6B #6CACE4 #1B2A6B'),
    'Danubio': ('DAN', '#FFFFFF #111111 Sash #111111 #FFFFFF', '#111111 #FFFFFF #111111'),
    'Guaraní': ('GUA', '#FFD100 #111111 Stripes #111111 #111111', '#FFFFFF #111111 #FFFFFF'),
    'Nacional de Asunción': ('NAS', '#FFFFFF #1B3C8C Solid #1B3C8C #D0021B', '#D0021B #FFFFFF #D0021B'),
    'Sol de América': ('SOL', '#1547B0 #FFFFFF Solid #FFFFFF #1547B0', '#FFFFFF #1547B0 #FFFFFF'),
    'Melgar': ('MEL', '#D0021B #111111 Stripes #111111 #111111', '#FFFFFF #D0021B #FFFFFF'),
    'Cienciano': ('CIE', '#D0021B #FFFFFF Solid #FFFFFF #D0021B', '#FFFFFF #D0021B #FFFFFF'),
    'Wilstermann': ('WIL', '#D0021B #1B3C8C Solid #1B3C8C #D0021B', '#FFFFFF #D0021B #FFFFFF'),
    'Blooming': ('BLO', '#5BA4DB #FFFFFF Solid #5BA4DB #5BA4DB', '#FFFFFF #5BA4DB #FFFFFF'),
    'Deportivo Táchira': ('TAC', '#FFD100 #111111 Stripes #111111 #111111', '#FFFFFF #111111 #FFFFFF'),
}
COUNTRIES = {
    'Argentina': 'ARG', 'Brazil': 'BRA', 'Uruguay': 'URU', 'Paraguay': 'PAR', 'Chile': 'CHI', 'Colombia': 'COL', 'Ecuador': 'ECU', 'Peru': 'PER',
    'Bolivia': 'BOL', 'Venezuela': 'VEN', 'Spain': 'ESP', 'Italy': 'ITA', 'Portugal': 'POR', 'Mexico': 'MEX', 'France': 'FRA', 'Germany': 'GER',
    'England': 'ENG', 'United_States': 'USA', 'Panama': 'PAN', 'Costa_Rica': 'CRC', 'Angola': 'ANG', 'Netherlands': 'NED'}
HOME = {'Brasil': 'BRA', 'Colombia': 'COL', 'Chile': 'CHI', 'Ecuador': 'ECU', 'Uruguay': 'URU', 'Paraguay': 'PAR', 'Perú': 'PER', 'Bolivia': 'BOL', 'Venezuela': 'VEN'}
STYLES = ['Balanced', 'Possession', 'Counter Attack', 'High Press', 'Defensive']
# Puestos según el dorsal habitual; el resto se reparte en este orden para que no falte ninguno.
BY_NUMBER = {'DF': {2: 'DFC', 6: 'DFC', 3: 'LI', 4: 'LD'}, 'MF': {5: 'MCD', 8: 'MC', 10: 'MCO'}, 'FW': {9: 'DC', 7: 'ED', 11: 'EI'}}
BY_NUMBER_BR = {'DF': {3: 'DFC', 4: 'DFC', 2: 'LD', 6: 'LI'}, 'MF': BY_NUMBER['MF'], 'FW': BY_NUMBER['FW']}
NEED = {'DF': ['DFC', 'DFC', 'LD', 'LI', 'DFC', 'DFC', 'LD', 'LI'], 'MF': ['MCD', 'MC', 'MC', 'MCO', 'MCD', 'MC', 'MI', 'MD'], 'FW': ['DC', 'EI', 'ED', 'DC', 'EI', 'ED']}


# Cómo se le dice al club cuando el nombre completo no entra en una tarjeta (hasta 15 letras, D-237).
COMMON = {
    'Atlético Mineiro': 'Atl. Mineiro',
    'Atlético Nacional': 'Atl. Nacional',
    'Universidad de Chile': 'U. de Chile',
    'Independiente del Valle': 'Ind. del Valle',
    'Liverpool de Montevideo': 'Liverpool (Mvd)',
    'Universidad Católica': 'U. Católica',
    'Universidad Católica del Ecuador': 'U. Católica Ec.',
    'Defensor Sporting': 'Defensor Sp.',
    'Montevideo City Torque': 'City Torque',
    'Nacional de Asunción': 'Nacional (Asu)',
    'Deportivo Táchira': 'Dep. Táchira',
}

def text(cell):
    return re.sub(r'\s+', ' ', html.unescape(re.sub('<[^>]+>', '', cell)).replace('\xa0', ' ')).strip()


def clean(name):
    name = re.sub(r'\[[^\]]*\]', '', name)
    return re.sub(r'\s*\(.*$', '', name).strip(' *†‡')


def squad(page, wanted=WANTED):
    """Filas (dorsal, línea, bandera o sigla, nombre, tiene artículo) del plantel actual."""
    rows = []
    for part in re.split(r'(?=<h[23456][ >])', page):
        head = re.match(r'<h\d[^>]*>(.*?)</h\d>', part, re.S)
        title = text(head.group(1)) if head else ''
        if not wanted.search(title) or re.search('loan', title, re.I):
            continue
        for row in re.findall(r'<tr class="vcard agent">(.*?)</tr>', part, re.S):
            cells = re.findall(r'<td.*?>(.*?)</td>', row, re.S)
            flag = re.search(r'Flag_of_(?:the_)?([^"./]+)', row)
            rows.append((text(cells[0]), text(cells[1]), flag.group(1) if flag else '', clean(text(cells[-1])), 'class="new"' not in cells[-1] and '<a ' in cells[-1]))
    return rows


def seed(*parts):
    return int(hashlib.sha256('|'.join(map(str, parts)).encode()).hexdigest()[:8], 16)


def build(club, page, fallback):
    rows = squad(page)
    if len(rows) < 18:
        rows = max(rows, fallback(page), key=len)
    if len(rows) < 22:
        rows = rows + squad(page, YOUTH)
    seen, players = set(), []
    for number, line, flag, name, linked in rows:
        if not name or name in seen or line not in ('GK', 'DF', 'MF', 'FW'):
            continue
        seen.add(name)
        n = int(number) if number.isdigit() else 0
        value = seed(club['Name'], name) % 700 / 100.0 - 3.5 + (2.5 if linked else 0) + (2.5 if 1 <= n <= 11 else 0.5 if n <= 23 else -1.5 if n > 40 else 0)
        nation = flag if re.fullmatch('[A-Z]{3}', flag) else COUNTRIES.get(flag, HOME[club['Country']])
        players.append(dict(name=name, n=n, line=line, nation=nation, value=value))
    if len(players) < 18:
        return None
    keepers = sorted((p for p in players if p['line'] == 'GK'), key=lambda p: -p['value'])[:3]
    field = sorted((p for p in players if p['line'] != 'GK'), key=lambda p: -p['value'])[:MAX_SQUAD - len(keepers)]
    numbers = BY_NUMBER_BR if club['Country'] == 'Brasil' else BY_NUMBER
    for line in ('DF', 'MF', 'FW'):
        need, group = list(NEED[line]), [p for p in field if p['line'] == line]
        for p in group:
            fixed = numbers[line].get(p['n'])
            if fixed in need:
                p['pos'] = fixed
                need.remove(fixed)
        for i, p in enumerate(q for q in group if 'pos' not in q):
            p['pos'] = need.pop(0) if need else NEED[line][i % len(NEED[line])]
    for p in keepers:
        p['pos'] = 'POR'
    chosen = keepers + field
    top = sorted((p['value'] for p in chosen), reverse=True)[:14]
    shift = club['Strength'] - sum(top) / len(top)
    order = {'POR': 0, 'LD': 1, 'DFC': 2, 'LI': 3, 'MCD': 4, 'MC': 5, 'MCO': 6, 'MD': 7, 'MI': 8, 'ED': 9, 'EI': 10, 'DC': 11}
    chosen.sort(key=lambda p: (order[p['pos']], -p['value']))
    used = set()
    for p in chosen:  # un dorsal repetido o vacío queda en 0: el juego asigna uno libre
        p['n'] = 0 if p['n'] in used else p['n']
        used.add(p['n'])
    code, home, away = KITS[club['Name']]
    shirt, second, pattern, shorts, socks = home.split()
    shirt2, second2, shorts2 = away.split()
    h = seed(club['Name'])
    return {
        'Name': club['Name'], 'ShortName': code, **({'CommonName': COMMON[club['Name']]} if club['Name'] in COMMON else {}), 'Style': STYLES[h % 5], 'Formation': ['4-3-3', '4-4-2'][h // 5 % 2],
        'Home': {'Shirt': shirt, 'Secondary': second, 'Pattern': pattern, 'Shorts': shorts, 'Socks': socks},
        'Away': {'Shirt': shirt2, 'Secondary': second2, 'Pattern': 'Solid', 'Shorts': shorts2, 'Socks': shirt2},
        'League': club['Country'], 'Cup': 'Libertadores' if club['Cup'] == 0 else 'Sudamericana',
        'Players': [{'Name': p['name'], 'Number': p['n'], 'Position': p['pos'], 'Rating': round(p['value'] + shift), 'Nationality': p['nation']} for p in chosen]}


def plain_table(page):
    """Páginas que usan una tabla simple o el formato «No. Position Player» (sin la clase habitual)."""
    start = re.search(r'Current squad|First[- ]team squad', page)
    chunk = re.split(r'<h[234][ >]', page[start.start():])[0] if start else ''
    rows = []
    for row in re.findall(r'<tr[^>]*>(.*?)</tr>', chunk, re.S):
        flag = re.search(r'Flag_of_(?:the_)?([^"./]+)', row)
        line = re.search(r'>\s*(GK|DF|MF|FW)\s*<', row)
        cells = [text(c) for c in re.findall(r'<td.*?>(.*?)</td>', row, re.S)]
        if flag and line and cells:
            i = next((k for k, c in enumerate(cells) if c == line.group(1)), -1)
            names = [c for c in cells[i + 1:] if re.search('[A-Za-z]{3}', c)] if i >= 0 else []
            if names:
                rows.append((cells[0], line.group(1), flag.group(1), clean(names[0]), True))
    return rows


def main(folder):
    clubs = json.load(open(os.path.join(ROOT, 'Data/balance/career.json')))['Continental']['Clubs']
    teams, missing = [], []
    for i, club in enumerate(clubs):
        path = os.path.join(folder, f'{i:02d}.html')
        team = build(club, open(path).read(), plain_table) if os.path.exists(path) else None
        lines = [p['Position'] for p in team['Players']] if team else []
        if len(lines) >= 18 and lines.count('POR') >= 1 and lines.count('DFC') >= 2 and lines.count('DC') >= 1:
            teams.append(team)
        else:
            missing.append((club['Name'], len(lines)))
    data = {'Source': 'en.wikipedia.org, artículo de cada club, sección de plantel actual (consultado el 23/12/2026). Texto con licencia CC BY-SA 4.0.',
            'Updated': '2026-12-23',
            'Notes': 'Nombre, dorsal, nacionalidad y línea reales según la fuente. Medias, puesto fino, estilo y formación: ESTIMACIÓN PROPIA. Colores aproximados, sin escudos. Generado por Tools/DataGen/continental_teams.py.',
            'Teams': teams}
    out = json.dumps(data, ensure_ascii=False, indent=2)
    out = re.sub(r'\{\s+("Name": [^{}\[\]]*?"Rating"[^{}\[\]]*?)\s+\}', lambda m: '{' + re.sub(r'\s*\n\s*', ' ', m.group(1)) + '}', out)
    open(os.path.join(ROOT, 'Data/teams/continental.json'), 'w').write(out + '\n')
    print(len(teams), 'clubes;', sum(len(t['Players']) for t in teams), 'jugadores; sin plantel:', missing)


if __name__ == '__main__':
    main(sys.argv[1])
