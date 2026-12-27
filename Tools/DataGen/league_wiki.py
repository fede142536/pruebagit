"""Arma Tools/DataGen/leagues_source.json (nombre, dorsal, nacionalidad, línea y año de nacimiento de cada plantel) a partir de lo leído de Wikipedia.

Uso: python3 -I Tools/DataGen/league_wiki.py <planteles.json> <fichas.json>
  planteles.json: {"País/Artículo del club": [[sección, [{no, nat, pos, name, link, other}, ...]], ...]}, las plantillas «fs player» del artículo de cada club.
  fichas.json: {"pages": {título: {"d": descripción corta («… (born 1999)»), "n": largo del artículo}}, "red": {redirección: título}}, de la API.
Los datos de Wikipedia se usan con licencia CC BY-SA 4.0. Un jugador cedido figura solo en el club donde juega ahora.
"""
import json
import os
import re
import sys

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..')
OUT = os.path.join(ROOT, 'Tools', 'DataGen', 'leagues_source.json')
LINES = ('GK', 'DF', 'MF', 'FW')
SHORT = 24  # con menos jugadores que estos se suman los juveniles del mismo artículo
YOUTH = re.compile(r'youth|reserve|academy|primavera|under|next gen|sub-|divisiones', re.I)
AWAY = re.compile(r'^\s*(?:\{\{small\||<small>)?\s*(?:at \[\[|on loan (?:to|at)\b)')
# El mismo jugador en dos artículos sin aclaración de préstamo: vale el club donde figura con dorsal o al que llegó último.
SETTLED = {'Franco Romero (footballer, born 1995)': 'Uruguay/Peñarol', 'Facundo Silvera (footballer, born 1997)': 'Uruguay/Montevideo City Torque',
           'Alisson (footballer, born 1993)': 'Brasil/Fluminense FC', 'Rafael Haller': 'Uruguay/Boston River'}


def main(squads_file, cards_file):
    squads, cards = json.load(open(squads_file)), json.load(open(cards_file))
    pages, redirects = cards['pages'], cards['red']

    def card(link):
        for _ in range(3):
            if link in pages:
                return pages[link]
            if link not in redirects:
                break
            link = redirects[link]
        return {}

    def year(link):
        m = re.search(r'born[^()]*?(\d{4})', (link or '') + ' ' + card(link).get('d', ''))
        return int(m.group(1)) if m else 0

    result, known, total = {}, 0, 0
    for club, blocks in squads.items():
        first = list(blocks[0][1])
        if len(first) < SHORT:
            first += [p for title, players in blocks[1:] if YOUTH.search(title) for p in players]
        rows, seen = [], set()
        for p in first:
            name, link = re.sub(r'\s+', ' ', p['name']).strip(), p['link']
            if not name or p['pos'] not in LINES or AWAY.search(p['other']) or name in seen or SETTLED.get(link, club) != club:
                continue
            seen.add(name)
            born = year(link) if link else 0
            rows.append([int(p['no'] or 0), p['nat'], p['pos'], name, born, card(link).get('n', 0) if link else 0])
            known, total = known + (born > 0), total + 1
        result[club] = rows
    with open(OUT, 'w') as f:
        body = ',\n'.join(json.dumps(k, ensure_ascii=False) + ': [\n' + ',\n'.join('  ' + json.dumps(r, ensure_ascii=False) for r in rows) + ']' for k, rows in result.items())
        f.write('{\n"Source": "en.wikipedia.org, artículo de cada club (plantel actual) y descripción de cada jugador, consultados el 26 y 27/12/2026. CC BY-SA 4.0.",\n"Squads": {\n' + body + '\n}}\n')
    print(f'{len(result)} clubes, {total} jugadores, {known} con año de nacimiento')


main(sys.argv[1], sys.argv[2])
