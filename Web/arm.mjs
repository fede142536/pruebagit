// Corre el motor de la página ya armada en un procesador ARM de 32 bits emulado (el Android del Galaxy A13) y lo compara con esta computadora.
// Uso: node arm.mjs <html> <node de armv7>. Lo llama «Tools/build-web.sh --arm», que consigue el emulador. Ver D-216.
import fs from 'fs'; import os from 'os'; import path from 'path'; import { spawn } from 'child_process'; import { fileURLToPath, pathToFileURL } from 'url';
const [html, other] = process.argv.slice(2);

if (other !== '--jugar') {
  const run = (exe, args) => new Promise(ok => { const p = spawn(exe, args), o = []; p.stdout.on('data', d => o.push(d)); p.stderr.on('data', d => o.push(d)); p.on('close', code => ok({ code, lines: Buffer.concat(o).toString().trim().split('\n') })); });
  const me = [fileURLToPath(import.meta.url), html, '--jugar'];
  const [here, arm] = await Promise.all([run(process.execPath, me), run('qemu-arm-static', ['-L', '/usr/arm-linux-gnueabihf', other, '--max-old-space-size=900', '--max-semi-space-size=16', ...me])]);
  const wrong = [];
  if (here.code || arm.code) wrong.push('terminó mal: aquí ' + here.code + ', en ARM ' + arm.code, ...here.lines.slice(-4), ...arm.lines.slice(-4));
  for (const l of arm.lines) if (/^aviso /.test(l) || /\[[a-z_]+\.[a-z0-9_.]+\]/i.test(l)) wrong.push(l.slice(0, 300));
  arm.lines.forEach((l, i) => { if (l !== here.lines[i]) { const mine = String(here.lines[i]); let k = 0; while (k < l.length && l[k] === mine[k]) k++; const from = Math.max(0, k - 60); wrong.push('distinto (renglón ' + i + ', letra ' + k + '): «' + l.slice(from, k + 140) + '» y aquí «' + mine.slice(from, k + 140) + '»'); } });
  console.log('ARM de 32 bits: ' + (wrong.length ? 'FALLÓ' : 'igual que en esta computadora (' + arm.lines.length + ' controles)')); wrong.slice(0, 12).forEach(w => console.log('  ' + w));
  process.exit(wrong.length ? 1 : 0);
}

// ---- Dentro de cada procesador: la página sin pantalla, con lo justo de un navegador para que arranque.
const page = fs.readFileSync(html, 'utf8'), tags = [];
for (const m of page.matchAll(/<script type="text\/plain" class="(\w+)"([^>]*)>([^<]*)<\/script>/g)) tags.push({ kind: m[1], textContent: m[3], dataset: Object.fromEntries([...m[2].matchAll(/data-(\w+)="([^"]*)"/g)].map(d => [d[1], d[2]])), remove() { this.gone = true; } });
globalThis.document = { querySelectorAll: () => tags.filter(t => t.kind === 'bin' && !t.gone), querySelector: q => tags.find(t => t.kind === 'bin' && q.includes('"' + t.dataset.n + '"')) };
const files = new Map(tags.filter(t => t.kind === 'res').map(t => [t.dataset.n, new Uint8Array(t.dataset.k === 't' ? Buffer.from(t.textContent, 'utf8') : Buffer.from(t.textContent, 'base64'))]));
const ready = new Promise(ok => { globalThis.dispatchEvent = ok; }), temp = path.join(os.tmpdir(), 'potrero-' + process.pid + '.mjs');
fs.writeFileSync(temp, /<script type=module>([\s\S]*?)<\/script>/.exec(page)[1].replaceAll('https://potrero.invalid/', pathToFileURL(os.tmpdir()) + '/'));
try { await import(pathToFileURL(temp)); await ready; } finally { fs.unlinkSync(temp); }

let heap = null;
const own = {
  log: (level, t) => { if (level && !/material base/.test(t)) console.log('aviso ' + t.replace(/\s+/g, ' ')); },
  resourceSize: p => files.get(p)?.length ?? -1, resourceRead: (p, into) => { heap.u8().set(files.get(p), into); },
  // Ocho decimales, lo mismo que reserva UiPainter: escribir de más pisa la memoria del juego.
  glyph: (f, s, px, c, into) => { heap.u8().fill(0, into, into + 32); }, advance: () => .5, clipLength: () => 1
};
const names = [...fs.readFileSync(path.join(path.dirname(fileURLToPath(import.meta.url)), 'Js.cs'), 'utf8').matchAll(/JSImport\("(\w+)"/g)].map(m => m[1]);
const core = await loadCore(Object.fromEntries(names.map(n => [n, own[n] || (() => 0)]))), E = core.exports; heap = core.heap;
E.Setup(1600, 720, 0, 0, 0, 0, 300, true, 'prueba', true); E.Boot();
const step = n => { for (let i = 0; i < n; i++) E.Frame(1 / 30); }, seen = () => E.Labels().split('\n').map(l => /^(-?\d+) (-?\d+) (.*)$/.exec(l)).filter(Boolean);
// El sueldo que ofrece el club sale de la semilla de la carrera, que es otra en cada corrida: no se compara.
const show = title => console.log(title + ': ' + seen().map(m => m[3]).join(' | ').replace(/(Sueldo por semana \| )US\$[\d.]+/, '$1US$'));
const tap = t => { const m = seen().find(m => m[3].startsWith(t)); if (!m) throw new Error('no está «' + t + '»: ' + seen().map(m => m[3]).join(' | ').slice(0, 300)); E.Touch(1, 0, +m[1], +m[2]); step(1); E.Touch(1, 2, +m[1], +m[2]); step(3); show(t); };
step(2); show('inicio');
for (const t of ['MODO CARRERA', 'NUEVA CARRERA', 'ELEGIR CLUB', 'DIRIGIR ESTE CLUB']) tap(t);
for (const [seed, indoor, rain] of [[1, false, false], [3, false, true], [4, true, false]]) console.log('partido ' + seed + ': ' + E.Rehearse(seed, indoor, rain).replace(/ en .*/, ''));
process.exit(0);
