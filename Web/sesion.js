// Juega solo en un navegador sin ventana. Sirve para probar la página y para grabar qué código usa el juego (ver Tools/build-web.sh).
// Uso: node sesion.js <html> <historial|partido|entrada|rendimiento|cantos|musica|recursos|cancha|festejo|carrera|memoria|teclado|menus|guardado|nube|copia|motor|retomar|pendiente|salir|version|ajustes|campeon|final|previa|informe|cambios|pases|mercado|gestion|offside|tabla|titulo|penales|tiros|tanda|tarjetas|faltas|obras|guion|tecnicos|titular|entreno|pared|formaciones|ligas|tribunas|pretemporada|estadisticas|var|previo|contrato|estadios|pintura|clasicos|deudas|posiciones> [--perfil archivo] [--capturas carpeta] [--segundos n] [--semilla n] [--textos archivo] [--idioma en-US] [--memoria MB] [--club puesto en la lista] [--toques "TEXTO>TEXTO"]
const { chromium } = require('playwright'), fs = require('fs'), path = require('path');
const [html, plan, ...rest] = process.argv.slice(2), option = n => { const i = rest.indexOf(n); return i < 0 ? null : rest[i + 1]; };
const POLICY = "default-src 'none'; script-src 'unsafe-inline' 'wasm-unsafe-eval'; style-src 'unsafe-inline'; img-src data: blob:; media-src data: blob:; font-src data:; connect-src 'self'";
const limit = Date.now() + 1000 * (+option('--segundos') || 60), shots = option('--capturas');
let seed = +option('--semilla') || { partido: 11, cancha: 22, carrera: 33, menus: 44 }[plan] || 5;
const random = () => (seed = (seed * 48271) % 2147483647) / 2147483647;

(async () => {
  const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  const page = await (await browser.newContext({ viewport: { width: 915, height: 412 }, deviceScaleFactor: shots ? 2 : .5, hasTouch: true, isMobile: true, locale: option('--idioma') || 'es-AR' })).newPage();
  const problems = [];
  page.on('console', m => { if (m.type() === 'error' || m.type() === 'warning' && !/ReadPixels|material base/.test(m.text())) problems.push(m.text().slice(0, 700)); });
  page.on('pageerror', e => problems.push(e.message.slice(0, 700)));
  await page.route('http://potrero.test/', r => r.fulfill({ body: fs.readFileSync(html), headers: { 'content-type': 'text/html; charset=utf-8', 'content-security-policy': POLICY } }));
  // Los temas de las hinchadas, que en la página van al lado.
  const served = []; let online = true;
  await page.route('http://potrero.test/cantos/*', r => { const f = path.join(path.dirname(html), 'cantos', path.basename(new URL(r.request().url()).pathname)); if (!online) return r.abort(); served.push(path.basename(f)); return r.fulfill({ path: f, contentType: 'audio/mpeg' }); });
  // Los sonidos y las imágenes que pesan, que se bajan mientras abre la página (D-233).
  let lost = false; await page.route('http://potrero.test/recursos/*', r => lost ? r.abort() : r.fulfill({ path: path.join(path.dirname(html), 'recursos', path.basename(new URL(r.request().url()).pathname)) }));
  const played = []; // canciones de los menús
  await page.route('http://potrero.test/musica/*', r => { const f = path.join(path.dirname(html), 'musica', path.basename(new URL(r.request().url()).pathname)); if (!online) return r.abort(); played.push(path.basename(f, '.mp3')); return r.fulfill({ path: f, contentType: 'audio/mpeg' }); });
  if (plan === 'musica' || plan === 'tribunas' || plan === 'completo') await page.addInitScript(() => { // escucha lo que sale por el parlante
    const join = AudioNode.prototype.connect; let ear = null; const wave = new Float32Array(2048);
    AudioNode.prototype.connect = function (to, ...a) { if (to instanceof AudioDestinationNode) { ear = this.context.createAnalyser(); ear.fftSize = 2048; join.call(this, ear); } return join.call(this, to, ...a); };
    // Qué sonidos arrancan: cada uno se reconoce por lo que dura, y los que van en bucle no son de una sola vez.
    window.__started = []; const start = AudioBufferSourceNode.prototype.start; AudioBufferSourceNode.prototype.start = function (...a) { __started.push(+this.buffer.duration.toFixed(1)); return start.apply(this, a); };
    window.__loud = () => { if (!ear) return 0; ear.getFloatTimeDomainData(wave); return Math.sqrt(wave.reduce((s, v) => s + v * v, 0) / wave.length); };
  });
  // Cuenta de mentira con el mismo contrato que claude.use('db'): sirve para probar la copia sin publicar nada.
  const account = new Map();
  await page.exposeFunction('__get', () => [...account]); await page.exposeFunction('__set', (id, d) => { account.set(id, JSON.parse(d)); });
  if (plan === 'nube') await page.addInitScript(() => {
    const doc = id => ({ set: d => { const t = JSON.stringify(d); if (t.length > 262144) return Promise.reject({ code: 'invalid_argument' }); return __set(id, t); } });
    const db = { collection: () => ({ doc, get: async () => ({ metadata: { fromCache: false }, docs: (await __get()).map(([id, d]) => ({ id, data: () => d })) }) }) };
    window.claude = { use: async n => n === 'db' ? db : n === 'user' ? { id: async () => 'u1' } : null };
  });
  // Memoria máxima, como en un teléfono de 32 bits: pasado el límite, no crece más.
  if (option('--memoria')) await page.addInitScript(mb => { const grow = WebAssembly.Memory.prototype.grow; WebAssembly.Memory.prototype.grow = function (n) { if (this.buffer.byteLength + n * 65536 > mb * 1048576) throw new RangeError('sin memoria'); return grow.call(this, n); }; }, +option('--memoria'));
  const open = async () => {
    await page.goto(plan === 'completo' ? 'file://' + path.resolve(path.dirname(html), 'potrero-completo.html') : 'http://potrero.test/'); // la versión para descargar, como archivo suelto (D-368)
    await page.waitForFunction(() => !document.getElementById('go').disabled, null, { timeout: 60000 });
    await page.evaluate(() => {
      // Sin tarjeta gráfica, dibujar es lo más lento: solo se dibuja el fotograma que se fotografía.
      const G = WebGL2RenderingContext.prototype; window.__draw = false;
      // Salvo las imágenes que se dibujan una sola vez y quedan guardadas (la foto de la hinchada): se reconocen porque llevan versiones reducidas que se arman al terminarlas.
      const once = new Set(), store = G.texStorage2D, reduce = G.generateMipmap;
      G.texStorage2D = function (t, levels, ...r) { if (levels > 1) once.add(this.getParameter(this.TEXTURE_BINDING_2D)); return store.call(this, t, levels, ...r); };
      G.generateMipmap = function (t) { once.delete(this.getParameter(this.TEXTURE_BINDING_2D)); return reduce.call(this, t); };
      for (const n of ['drawElements', 'drawArrays', 'drawElementsInstanced', 'drawArraysInstanced', 'blitFramebuffer', 'clear']) { const f = G[n]; G[n] = function (...a) { if (window.__draw || once.size) f.apply(this, a); }; }
      document.getElementById('start').style.display = 'none';
      window.step = (n, dt = 1 / 30) => { for (let i = 0; i < n; i++) __E.Frame(dt); };
      window.touch = (x, y, held = 2) => { __E.Touch(1, 0, x, y); step(held); __E.Touch(1, 2, x, y); step(3); };
      window.labels = () => __E.Labels().split('\n').filter(Boolean).map(l => { const m = /^(-?\d+) (-?\d+) (.*)$/.exec(l); return { x: +m[1], y: +m[2], t: m[3] }; });
    });
  };
  await open();
  let n = 0;
  // Con --revisar guarda las medidas de cada pantalla vista: Web/revisar_textos.py dice qué textos quedaron descentrados, salidos o encimados.
  const measured = new Set();
  const measure = async name => {
    if (!option('--revisar')) return;
    const m = await page.evaluate(() => ({ w: document.getElementById('c').width, h: document.getElementById('c').height, boxes: __E.Boxes() })), id = m.boxes.replace(/[\d.]+/g, '');
    if (measured.has(id)) return; measured.add(id); fs.appendFileSync(option('--revisar'), JSON.stringify({ name: plan + '/' + name, ...m }) + '\n');
    if (shots && /^paseo/.test(name)) { fs.mkdirSync(shots, { recursive: true }); await page.evaluate(() => { __draw = true; step(1); }); await page.screenshot({ path: path.join(shots, name + '.png') }); await page.evaluate(() => { __draw = false; }); }
  };
  const shot = async name => { await measure(name); if (!shots) return; fs.mkdirSync(shots, { recursive: true }); await page.evaluate(() => { __draw = true; step(1); }); await page.screenshot({ path: path.join(shots, String(n++).padStart(2, '0') + '-' + name + '.png') }); await page.evaluate(() => { __draw = false; }); };
  const step = (k, dt) => page.evaluate(([k, dt]) => step(k, dt), [k, dt]);
  const key = async code => { await page.evaluate(c => { __E.Key(c, true); step(2); __E.Key(c, false); step(2); }, code); };
  const read = new Set();
  const labels = async () => { const all = await page.evaluate(() => labels()); all.forEach(l => read.add(l.t)); return all; };
  const has = async re => (await labels()).some(l => re.test(l.t));
  let signs = true; // al elegir club, la carrera empieza por el contrato (D-339): los planes que no lo prueban lo firman y siguen
  const tap = async (re, must = true) => {
    const l = (await labels()).find(l => re.test(l.t));
    if (!l) { if (must) throw new Error('no se ve ' + re + ' entre: ' + (await labels()).map(l => l.t).join(' | ').slice(0, 900)); return false; }
    await page.evaluate(([x, y]) => touch(x, y), [l.x, l.y]);
    if (signs && /DIRIGIR ESTE CLUB/.test(re.source)) { await page.evaluate(() => step(30)); await tap(/^FIRMAR EL CONTRATO$/); }
    return true;
  };
  // Apoya el dedo en un botón y lo desliza hacia arriba (1) o hacia abajo (−1): la segunda y la tercera función de cada uno.
  const slide = async (re, way) => {
    const l = (await labels()).find(l => re.test(l.t)); if (!l) throw new Error('no se ve ' + re);
    await page.evaluate(([x, y, way]) => { const d = document.getElementById('c').height * .16 * way; __E.Touch(1, 0, x, y); step(2); __E.Touch(1, 1, x, y + d); step(4); __E.Touch(1, 2, x, y + d); step(3); }, [l.x, l.y, way]);
  };
  const left = () => limit - Date.now();
  const seen = new Set();
  // Toca textos al azar: recorre pantallas que nadie pensó en listar.
  const wander = async (taps, avoid) => {
    let last = '', same = 0;
    for (let i = 0; i < taps && left() > 0; i++) {
      await measure('paseo-' + i); const all = (await labels()).filter(l => !avoid.test(l.t)), key0 = all.map(l => l.t).join('|');
      same = key0 === last ? same + 1 : 0; last = key0;
      if (await page.evaluate(() => { const on = document.getElementById('kb').classList.contains('on'); if (on) document.getElementById('kbok').click(); return on; })) continue;
      if (option('--ver')) console.log(all.map(l => l.t).join(' | ').slice(0, 300));
      const quit = all.find(l => /^SALIR AL MENÚ/.test(l.t));
      if (quit) { await page.evaluate(([x, y]) => touch(x, y), [quit.x, quit.y]); continue; }
      if (!all.length || same > 4 || random() < .05 || all.some(l => /^\d\d:\d\d$/.test(l.t))) { await key('Escape'); continue; }
      const go = all.find(l => /^AVANZAR$|^CONTINUAR|^SIMULAR$|^EMPEZAR$/.test(l.t)), l = go && random() < .15 ? go : all[Math.floor(random() * all.length)]; seen.add(l.t);
      await page.evaluate(([x, y]) => touch(x, y), [l.x, l.y]);
    }
    console.log('textos distintos tocados:', seen.size);
  };
  // Juega con el joystick y los botones en pantalla, a la velocidad que dé la máquina.
  const play = async frames => page.evaluate(([frames, s]) => {
    let seed = s; const rnd = () => (seed = (seed * 48271) % 2147483647) / 2147483647, c = document.getElementById('c'), W = c.width, H = c.height;
    const skip = /^(II|DT|SALIR|CÁMARA)/; let buttons = labels().filter(l => l.x > W * .7 && l.y < H * .6 && !skip.test(l.t));
    __E.Touch(1, 0, W * .15, H * .25); step(1);
    for (let i = 0; i < frames; i += 12) {
      const a = rnd() * 6.283, r = H * .12; __E.Touch(1, 1, W * .15 + Math.cos(a) * r, H * .25 + Math.sin(a) * r);
      const b = rnd() < .5 && buttons.length ? buttons[Math.floor(rnd() * buttons.length)] : null;
      if (b) { __E.Touch(2, 0, b.x, b.y); step(2 + Math.floor(rnd() * 8), 1 / 60); const d = rnd() < .4 ? H * .16 * (rnd() < .5 ? -1 : 1) : 0; if (d) { __E.Touch(2, 1, b.x, b.y + d); step(2, 1 / 60); } __E.Touch(2, 2, b.x, b.y + d); }
      step(6, 1 / 30);
    }
    __E.Touch(1, 2, W * .15, H * .25); step(2);
  }, [frames, Math.floor(random() * 1e6) + 1]);
  const untilEnd = async (minutes, name) => {
    for (let i = 0; i < minutes * 6 && left() > 0; i++) {
      await play(600);
      if (i === 1) await shot(name);
      for (const re of [/^SEGUNDO TIEMPO|^REANUDAR|^CONTINUAR|^SEGUIR/, /^SALTAR/]) if (await has(re)) { await shot(name + '-menu'); await tap(re, false); }
      if (await has(/REVANCHA|FINAL DEL PARTIDO|FIN DEL PARTIDO/)) { await shot(name + '-final'); return true; }
    }
    return false;
  };

  const GO = [/^ABANDONAR EL PARTIDO/, /^SALIR AL MENÚ/, /^JUGAR$/, /^JUGAR PARTIDO/, /^AVANZAR/, /^CONTINUAR|^SEGUIR/];
  // Partidos a medias: el reloj del partido; cerrar la página en pleno partido y volver a abrirla; arrancar a jugar, y seguir desde donde quedó.
  const clock = async () => (await labels()).map(l => l.t).find(t => /^\d+:\d\d$/.test(t));
  const close = async () => { await page.evaluate(() => __E.Hidden(true)); const at = await clock(); await page.waitForTimeout(800); await open(); await step(5); return at; };
  const kick = async () => { await step(60); await tap(/^SALTAR/, false); await step(20); await page.evaluate(() => touch(400, 200)); await step(120); };
  const resume = async (at, name, go) => {
    const from = Date.now(); if (!await has(/^REANUDAR/)) { await tap(go); await step(6); } const took = Date.now() - from, now = await clock(); await shot(name + '-pausa');
    console.log(name + ': se fue en', at, '- volvió en', now, '-', took, 'ms'); if (now !== at) throw new Error('no volvió al mismo momento'); if (!await has(/^REANUDAR/)) throw new Error('no volvió en pausa');
    await tap(/^REANUDAR/); await play(300); const later = await clock(); await shot(name + '-sigue'); if (later === now) throw new Error('el partido no siguió');
  };
  // Modo Carrera: deja pasar los días (30 o más) desde el calendario.
  const go = async days => { await tap(/^TEMPORADA$/); await tap(/^CALENDARIO/); await tap(/^SIMULAR$/); for (let i = 0; i < (days - 30) / 7; i++) await tap(/^\+$/); await tap(/^EMPEZAR/); await step(30); if (await has(/^NO RENOVAR$/)) { if (signs) { await tap(/^FIRMAR EL CONTRATO$/); await step(20); await go(days); } return; } if (await has(/Te despidieron/)) return; await tap(/^CERRAR/); await step(160); };
  const PLANS = {
    async partido() {
      await tap(/^PARTIDO AMISTOSO/); await shot('equipos'); await tap(/^CONTINUAR/); await tap(/^2$/, false); await shot('ajustes'); await tap(/^JUGAR|^CONTINUAR|^EMPEZAR/);
      await step(60); if (await page.evaluate(() => __E.Body()) !== 'real') throw new Error('los jugadores salen con el cuerpo liviano'); await shot('presentacion'); await tap(/^SALTAR/, false); await step(20); await shot('entrada'); await step(200); await page.evaluate(() => touch(400, 200)); await step(120);
      console.log('final:', await untilEnd(12, 'partido'));
    },
    // La entrada de los equipos sin tocar nada (D-230): los dos clubes, las formaciones de ambos y la pelota en juego sola, sin hacer esperar de más.
    // Sin --version se ven las cuatro, que se turnan de un partido a otro.
    async entrada(versions = [0, 1]) { // las otras dos, en el plan «entradas»: así cada uno termina a tiempo
      const only = option('--version');
      for (const version of only ? [+only] : versions) {
      await open(); await step(5); await page.evaluate(v => __E.ForceScene(v), version); await tap(/^AHORA NO/, false); await tap(/^PARTIDO AMISTOSO/); await tap(/^CONTINUAR/); await tap(/^JUGAR|^CONTINUAR|^EMPEZAR/); await step(60); await tap(/^SALTAR/, false);
      let seconds = 0, versus = false; const lineups = new Set(), every = only ? .5 : 6;
      while (seconds < 45 && !(await has(/^(PASE|PRESIÓN)$/))) { // saque quien saque
        await step(15); seconds += .5; const all = (await labels()).map(l => l.t); versus = versus || all.includes('V');
        if (all.some(t => /^SUPLENTES/.test(t))) lineups.add(all.find(t => /^SUPLENTES/.test(t))); if (seconds % every === 0) await shot('entrada-' + version + '-' + seconds.toFixed(1).padStart(4, '0'));
      }
      console.log('la entrada ' + version + ' dura', seconds, 's'); if (seconds >= 45) throw new Error('la entrada no termina'); if (!versus || lineups.size !== 2) throw new Error('faltó presentar a los equipos');
      }
    },
    // Cada club, su estadio y su entorno (D-341). Con --clubes "A,B" se eligen; con --clima 0 a 3, el cielo; con --pintura pared,butacas,segundo,estado,de pie, los colores (D-357).
    async estadios() {
      const trays = option('--bandejas');
      const clubs = (option('--clubes') || "Boca Juniors,Barracas Central,Independiente Rivadavia,Newcastle United").split(','), sky = option('--clima'), seen = new Set();
      await open(); await step(5); await tap(/^AHORA NO/, false); await tap(/^PARTIDO AMISTOSO/); await tap(/^CONTINUAR/); await tap(/^JUGAR|^CONTINUAR|^EMPEZAR/); await step(20); if (trays) await page.evaluate(t => __E.ForceTrays(...t.split(',').map(Number)), trays);
      for (const [i, club] of clubs.entries()) {
        await page.evaluate(w => __E.ForceWeather(w), sky ? +sky : i % 4); const paint = option('--pintura'); if (paint) await page.evaluate(p => { const [w, s, a, u, t] = p.split(','); __E.ForcePaint(w, s, a, +u, +t); }, paint);
        const error = await page.evaluate(c => __E.ForceMatch(c, c === 'Chacarita Juniors' ? 'Atlanta' : 'Chacarita Juniors', true), club); if (error) throw new Error(club + ': ' + error);
        await step(20); const info = await page.evaluate(() => __E.StadiumInfo()); console.log(info); if (/ERROR/.test(info) || !info.startsWith(club)) throw new Error('mal estadio: ' + info); seen.add(info.split('|').slice(1, 8).join('|'));
        await kick(); await step(40); await shot('estadio-' + i + '-juego');
        await page.evaluate(() => { __E.ForceEye(-34, 21, -44, 12, 3, 16); }); await step(2); await shot('estadio-' + i + '-general'); await page.evaluate(() => { __E.ForceEye(30, 9, 4, -52, 9, 20); }); await step(2); await shot('estadio-' + i + '-popular'); await page.evaluate(() => { __E.ForceEye(0, 0, 0, 0, 0, 0); });
      }
      if (seen.size < clubs.length) throw new Error('hay estadios repetidos');
    },
    // La fiesta de los clásicos (D-363): papelitos, humo, banderas y trapos. Con --cruces "A/B,C/D" se eligen; el último de la lista sin clásico sirve para comparar.
    async clasicos() {
      const pairs = (option('--cruces') || 'Boca Juniors/River Plate,Newell\'s Old Boys/Rosario Central,Huracán/San Lorenzo,Boca Juniors/Tigre').split(',');
      await open(); await step(5); await tap(/^AHORA NO/, false); await tap(/^PARTIDO AMISTOSO/); await tap(/^CONTINUAR/); await tap(/^JUGAR|^CONTINUAR|^EMPEZAR/); await step(20);
      for (const [i, pair] of pairs.entries()) {
        const [club, rival] = pair.split('/'), error = await page.evaluate(([c, r]) => __E.ForceMatch(c, r, true), [club, rival]); if (error) throw new Error(club + ': ' + error);
        await step(20); await shot('clasico-' + i + '-entrada'); await kick(); await step(25); await shot('clasico-' + i + '-juego');
        for (const [name, eye] of [['popular', [10, 7, 4, -52, 8, 16]], ['general', [-34, 21, -44, 12, 3, 16]], ['area', [-20, 13, 0, -44, 0, 0]], ['otra', [20, 13, 0, 44, 0, 0]]]) { await page.evaluate(e => { __E.ForceEye(...e); }, eye); await step(2); await shot('clasico-' + i + '-' + name); }
        await page.evaluate(() => { __E.ForceEye(0, 0, 0, 0, 0, 0); });
      }
    },
    // Mal manejo de las cuentas (D-364): con la caja en rojo se atrasan los sueldos, el club queda inhibido y le quitan puntos. Antes, el fútbol vintage con los cinco grandes en Primera (D-362).
    async deudas() {
      const all = async () => (await labels()).map(l => l.t).join(' | ');
      await tap(/^MODO CARRERA/); await tap(/^NUEVA CARRERA/); await tap(/^ELEGIR CLUB/); await step(4); await tap(/^MODO: /); await step(6);
      const racing = async () => /\| Racing (Club|\(Avellaneda\))/.test(await all()); for (let i = 0; i < 48 && !(await racing()); i++) { await tap(/^>$/); await step(2); } if (!(await racing()) || !(await has(/^JUGARÁS EN PRIMERA$/))) throw new Error('Racing no está en Primera'); await shot('vintage');
      await tap(/^MODO: /); await step(4); await tap(/^DIRIGIR ESTE CLUB/); await step(30); await tap(/^FIRMA US/); await tap(/^FIRMAR CONTRATO/); await step(20);
      const no = await page.evaluate(() => __E.ForceCash(-37500)); if (no) throw new Error(no); await page.evaluate(() => __E.ForceJob());
      const look = async name => { await tap(/^OFICINA$/); await step(4); await tap(/^FINANZAS Y/i); await step(4); await shot(name); console.log(name, (await all()).slice(0, 900)); };
      await go(30); await look('rojo'); if (!/ATRASADOS|INHIBIDO|ROJO|QUITA/.test(await all())) throw new Error('las finanzas no avisan la deuda'); await go(30); await look('inhibido'); await tap(/^INICIO$|^CENTRAL$/, false); await step(4); await shot('central');
      await tap(/^TEMPORADA$/); await step(4); await shot('temporada'); await tap(/^POSICIONES|^TABLA/i, false); await step(5); await shot('tabla');
    },
    // Mantenimiento del estadio (D-357): se eligen colores y una tribuna pasa a plateas, se contrata, y al terminar queda así. Después, cómo se ve en la cancha.
    async pintura() {
      const all = async () => (await labels()).map(l => l.t).join(' | ');
      await tap(/^MODO CARRERA/); await tap(/^NUEVA CARRERA/); await tap(/^ELEGIR CLUB/); await tap(/^DIRIGIR ESTE CLUB/); await step(30); await tap(/^FIRMA US/); await tap(/^FIRMAR CONTRATO/); await step(20);
      const no = await page.evaluate(() => __E.ForceCash(400000)); if (no) throw new Error(no);
      await tap(/^OFICINA$/); await step(4); await tap(/^OBRAS EN MARCHA$/i); await step(4); await tap(/^REMODELAR ESTADIO$/); await step(4); await tap(/^PINTURA$/); await step(3); await shot('pintura');
      if (!/De pie/i.test(await all())) throw new Error('no se puede elegir de pie o plateas: ' + (await all()).slice(0, 900));
      await tap(/^DE PIE$/); await step(3); await shot('pintura-plan'); await tap(/^CONTRATAR/); await step(4); await shot('pintura-obra');
      const bad = await page.evaluate(() => __E.ForceWorks()); if (bad) throw new Error(bad); await tap(/^VER OBRAS$/, false); await step(3); await go(8); await shot('pintura-lista');
      console.log('pintura: contratada y terminada');
    },
    // La salida a la carrera y la foto de los equipos (D-274).
    async entradas() { await this.entrada([2, 3]); },
    // La prueba de rendimiento, entera: avisa antes de congelarse, dice cuánto lleva y termina con el informe.
    async rendimiento() {
      await page.evaluate(() => { const l = labels().find(l => /^PRUEBA DE/.test(l.t)); __E.Touch(1, 0, l.x, l.y); step(2); __E.Touch(1, 2, l.x, l.y); step(1); });
      if (!(await has(/^PREPARANDO/))) throw new Error('no avisa que está preparando el partido');
      await step(60); if (!(await has(/^PRUEBA EN MARCHA/))) throw new Error('no dice cuánto lleva'); await shot('en-marcha'); console.log(await page.evaluate(() => __E.StadiumInfo()));
      let done = false; for (let i = 0; i < 80 && !done; i++) { await step(100); done = await has(/FPS medios/); }
      if (!done) throw new Error('la prueba de rendimiento no termina'); await shot('informe');
    },
    // Con internet se piden los temas de las hinchadas (el que suena y el que sigue); sin internet, canta la hinchada propia y el partido sigue.
    async cantos() {
      const begin = async () => { await tap(/^PARTIDO AMISTOSO/); await tap(/^CONTINUAR/); await tap(/^JUGAR|^CONTINUAR|^EMPEZAR/); await step(30); };
      const listen = async () => { for (let i = 0; i < 30; i++) { await step(3); await page.waitForTimeout(50); } };
      await begin(); await listen(); console.log('temas pedidos:', served.join(', ')); if (served.filter(s => s !== 'goal_shout_south.mp3').length !== 2) throw new Error('no pidió el tema que suena y el que sigue');
      online = false; await open(); await begin(); await listen(); const lost = problems.filter(p => /Sonido Audio|ERR_FAILED/.test(p)); problems.splice(0, problems.length, ...problems.filter(p => !lost.includes(p)));
      if (!lost.length) throw new Error('no se enteró de que faltan los temas'); await tap(/^SALTAR/, false); await step(200);
    },
    // Cada continente con lo suyo (D-318): en España, su ambiente, su festejo y sus silbatos, sin temas argentinos; en la Argentina, los temas y el grito de gol. Sin internet, lo de siempre.
    async tribunas() {
      const LENGTHS = { ambiente: 74.8, festejo: 14.4, silbato: 2.1, final: 5.3, grito: 5, comun: 30.1 }, near = (all, name) => all.some(d => Math.abs(d - LENGTHS[name]) <= .15);
      const begin = async country => {
        served.length = 0; await open(); await page.evaluate(() => { document.getElementById('start').style.display = ''; }); await page.click('#go'); await step(5); await tap(/^AHORA NO/, false); await step(5); await tap(/^PARTIDO AMISTOSO/); await step(5);
        if (await tap(/^DESCARTAR/, false)) await step(5); if (country && !(await has(new RegExp('^' + country + '$')))) { await tap(/^ARGENTINA · PRIMERA$/); await step(4); await tap(new RegExp('^' + country + '$')); await step(4); await tap(/^REAL MADRID$/i); await step(4); } // el juego recuerda el club para la próxima
        await tap(/^CONTINUAR/); await tap(/^JUGAR|^CONTINUAR|^EMPEZAR/); for (let i = 0; i < 20; i++) { await step(3); await page.waitForTimeout(60); }
      };
      const goal = async team => { // el volumen se mide en tiempo real, que es como corre el sonido
        await page.evaluate(() => { __started.length = 0; }); let what = ''; for (let i = 0; i < 40; i++) { what = await page.evaluate(t => { const r = __E.ForceGoal(t, 1); if (/^no hay/.test(r)) { touch(400, 200); step(30); } return r; }, team); if (!/^no hay/.test(what)) break; }
        await page.evaluate(() => { for (let i = 0; i < 90; i++) { step(1); if (labels().some(l => /GO+L!/.test(l.t))) return; } }); const loud = []; for (let i = 0; i < 12; i++) { await step(3, .06); await page.waitForTimeout(170); loud.push(await page.evaluate(() => __loud())); }
        return { started: await page.evaluate(() => __started), loud: Math.max(...loud).toFixed(3) };
      };
      const europe = ['europe_ambient.mp3', 'europe_cheer.mp3', 'europe_final_whistle.mp3', 'europe_whistle.mp3'];
      let g; await begin(''); console.log('Argentina pide:', served.join(', ')); if (!served.includes('goal_shout_south.mp3') || served.some(s => europe.includes(s))) throw new Error('no pidió lo de Sudamérica');
      await kick(); g = await goal(0); console.log('gol en la Argentina:', JSON.stringify(g)); if (!near(g.started, 'grito') || !near(g.started, 'comun') || near(g.started, 'festejo') || +g.loud < .02) throw new Error('no suena el grito de gol');
      await step(400, 1 / 30); g = await goal(1); console.log('gol visitante:', JSON.stringify(g)); if (near(g.started, 'grito')) throw new Error('la tribuna local gritó un gol visitante');
      await begin('ESPAÑA'); console.log('España pide:', served.join(', ')); if ([...served].sort().join() !== europe.join()) throw new Error('no pidió lo de Europa, o pidió temas argentinos'); if (!near(await page.evaluate(() => __started), 'ambiente')) throw new Error('no suena el ambiente europeo');
      await kick(); g = await goal(0); console.log('gol en España:', JSON.stringify(g)); if (!near(g.started, 'festejo') || near(g.started, 'grito') || +g.loud < .02) throw new Error('el gol europeo no suena como tiene que sonar');
      await page.evaluate(() => { __started.length = 0; }); for (let i = 0; i < 40 && !near(await page.evaluate(() => __started), 'silbato'); i++) await play(120); if (!near(await page.evaluate(() => __started), 'silbato')) throw new Error('no suena el silbato europeo');
      const no = await page.evaluate(() => { __started.length = 0; return __E.ForceEnding('1:1:20', false); }); if (no) throw new Error(no); await step(80); if (!near(await page.evaluate(() => __started), 'final')) throw new Error('no suenan los tres silbatos del final: ' + JSON.stringify(await page.evaluate(() => __started)) + ' ' + (await labels()).map(l => l.t).join(' | ').slice(0, 300));
      online = false; await begin('ESPAÑA'); await kick(); g = await goal(0); console.log('sin internet:', JSON.stringify(g)); if (!near(g.started, 'comun') || +g.loud < .01) throw new Error('sin internet no suena el festejo de siempre');
      problems.splice(0, problems.length, ...problems.filter(p => !/Sonido Audio|ERR_FAILED/.test(p)));
    },
    // Las canciones de los menús: suenan las seis que van al lado y la de adentro, una tras otra; sin internet, la de adentro (D-231).
    async musica() {
      const begin = async () => { await page.evaluate(() => { document.getElementById('start').style.display = ''; }); await page.click('#go'); }; // el sonido solo arranca con un toque de verdad
      const hears = async () => { let most = 0; for (let i = 0; i < 60 && most < .004; i++) { await page.waitForTimeout(100); most = Math.max(most, await page.evaluate(() => __loud())); } if (most < .004) throw new Error('no suena: ' + (played[played.length - 1] || 'la de adentro')); return most.toFixed(3); };
      await begin(); await hears();
      for (let i = 0; i < 200 && new Set(played).size < 6; i++) { // las de ocho minutos pasan rápido; cada una se escucha un momento
        const before = played.length; await step(100, .1); if (played.length > before) console.log(played[played.length - 1], 'volumen', await hears());
      }
      console.log('canciones pedidas:', played.join(', ')); if (new Set(played).size !== 6) throw new Error('faltan canciones de los menús');
      online = false; await open(); await begin(); await step(300); console.log('sin internet, volumen', await hears());
      problems.splice(0, problems.length, ...problems.filter(p => !/Sonido Audio|ERR_FAILED/.test(p)));
    },
    // La versión para descargar (D-368): abierta como archivo suelto y sin internet, suenan la música de los menús y los temas de la hinchada.
    async completo() {
      await page.context().setOffline(true); await open();
      const hears = async what => { let most = 0; for (let i = 0; i < 80 && most < .004; i++) { await page.waitForTimeout(100); most = Math.max(most, await page.evaluate(() => __loud())); } if (most < .004) throw new Error('no suena ' + what); return most.toFixed(3); };
      await page.evaluate(() => { document.getElementById('start').style.display = ''; }); await page.click('#go'); await step(5);
      console.log('música del menú, volumen', await hears('la música del menú'));
      await tap(/^AHORA NO/, false); await tap(/^PARTIDO AMISTOSO/); await tap(/^CONTINUAR/); await tap(/^JUGAR|^CONTINUAR|^EMPEZAR/); await page.evaluate(() => { __started.length = 0; });
      for (let i = 0; i < 40; i++) { await step(3); await page.waitForTimeout(150); }
      const long = await page.evaluate(() => __started.filter(d => d > 6)); console.log('sonidos largos que arrancaron (segundos):', long.join(', '));
      if (!long.some(d => d > 14 && Math.abs(d - 30.1) > .2)) throw new Error('no arrancó ningún tema de la hinchada');
      console.log('partido, volumen', await hears('el partido'));
    },
    // Si no llega nada de «recursos», el juego abre igual con sus reemplazos: hinchada sintética, piso liso y los menús con las otras canciones.
    async recursos() {
      lost = true; await open(); await tap(/^POTRERO 3 CONTRA 3/); await tap(/^CONTINUAR/, false); await tap(/^JUGAR|^CONTINUAR|^EMPEZAR/, false); await step(150); await play(120); await shot('sin-recursos');
      if (!await has(/^\d+:\d\d$/)) throw new Error('el partido no arrancó'); const missing = problems.filter(p => /No llegó recursos|ERR_FAILED/.test(p)); problems.splice(0, problems.length, ...problems.filter(p => !missing.includes(p)));
      if (missing.filter(p => /No llegó/.test(p)).length !== 5) throw new Error('no avisó qué faltó: ' + missing.join(' | '));
    },
    async cancha() {
      await tap(/^POTRERO 3 CONTRA 3/); await tap(/^CONTINUAR/, false); await tap(/^JUGAR|^CONTINUAR|^EMPEZAR/, false); await step(150); await shot('cancha');
      console.log('final:', await untilEnd(11, 'tresvtres'));
    },
    // Un gol de cada festejo, del local y del visitante, en las dos canchas: que se festeje, se repita y se vuelva a jugar.
    async festejo() {
      const force = (team, style) => page.evaluate(([team, style]) => { for (let i = 0; i < 1500; i++) { const r = __E.ForceGoal(team, style); if (!/^no hay/.test(r)) return r; if (i % 90 === 89) touch(400, 200); step(1); } return 'nunca se volvió a jugar: ' + labels().map(l => l.t).join('|'); }, [team, style]);
      const goal = () => page.evaluate(() => { for (let i = 0; i < 90; i++) { step(1); if (labels().some(l => /GO+L!/.test(l.t))) return true; } return false; });
      const only = option('--solo') && option('--solo').split(',').map(Number); // por ejemplo --solo 7,8,9 para fotografiar los nuevos
      for (const [court, styles] of only ? [[/^PARTIDO AMISTOSO/, only.map(s => [0, s])]] : [[/^PARTIDO AMISTOSO/, [[0, 1], [1, 2], [0, 3], [1, 4], [0, 5], [1, 5], [0, 6], [0, 7], [1, 8], [0, 9]]], [/^POTRERO 3 CONTRA 3/, [[0, 1], [1, 2], [0, 5], [1, 8]]]]) {
        await open(); await step(5); await tap(/^AHORA NO/, false); await step(5); await tap(court); await step(5); if (await tap(/^DESCARTAR/, false)) console.log('descartado el partido que quedó a medias'); await step(5); await tap(/^CONTINUAR/, false); await tap(/^JUGAR|^CONTINUAR|^EMPEZAR/, false); await step(60); await tap(/^SALTAR/, false); await step(20); await page.evaluate(() => touch(400, 200)); await step(90);
        for (const [team, style] of styles) {
          const what = await force(team, style); if (/^nunca|^no hay/.test(what)) throw new Error(what);
          const yes = await goal(); console.log((/3 CONTRA/.test(court) ? '3v3 ' : '') + (team ? 'visitante ' : 'local ') + what + (yes ? '' : ' (no fue gol)'));
          if (!yes) continue;
          if (await has(/^PASE$|^TIRO$/)) throw new Error('los botones tapan el festejo');
          for (const s of only ? Array(30).fill(9) : [20, 50, 45, 60]) { await step(s); await shot('festejo-' + team + '-' + style); }
        }
        if (only || /3 CONTRA/.test(court)) continue;
        // Los córners no hacen esperar: el propio se puede sacar enseguida, el rival sale solo y mientras tanto el reloj del partido no corre.
        for (const [team, side] of [[0, 1], [0, -1], [1, 1], [1, -1]]) {
          const [out, taken] = await page.evaluate(([team, side]) => {
            const ask = (t, s) => { const m = /^(.*?) ?([\d.]+)?$/.exec(__E.ForceCorner(t, s)); return { what: m[1].startsWith('se juega') ? 'se juega' : m[1], minute: +m[2] }; }; // después de «se juega» puede venir el detalle de la jugada
            for (let i = 0; i < 1500; i++) { if (!/^no hay/.test(ask(team, side).what)) break; if (i % 90 === 89) touch(400, 200); step(1); }
            let from = null; for (let i = 0; i < 60 * 6; i++) { step(1, 1 / 60); const now = ask(-1, 0); if (!from && now.what !== 'se juega') from = { at: i, minute: now.minute }; if (from && now.what === (team ? 'se juega' : 'espera a la persona')) return [from, { at: i, minute: now.minute }]; }
            return [from, null];
          }, [team, side]);
          if (!out || !taken) throw new Error('el córner del equipo ' + team + ' nunca se pudo sacar');
          const wait = (taken.at - out.at) / 60, lost = taken.minute - out.minute; console.log('córner ' + (team ? 'rival' : 'propio') + ': ' + wait.toFixed(2) + ' s, ' + lost.toFixed(2) + ' min');
          if (wait > (team ? 3 : 1.8) || lost > .1) throw new Error('el córner volvió a hacer esperar');
          await shot('corner-' + team + side);
          if (!team) { await slide(/^PASE$/, 1); await step(30); } // el centro es deslizar PASE hacia arriba
        }
        await force(0, 1); await step(200); const won = await page.evaluate(() => { let r = ''; for (let i = 0; i < 40000 && !r; i++) { r = __E.ForceShootout(); step(1); if (i % 60 === 59) touch(400, 200); } return r; });
        if (!/^[01]$/.test(won)) throw new Error('la tanda no terminó: ' + won + ' ' + (await labels()).map(l => l.t).join('|'));
        console.log('tanda: ganó ' + won); for (const s of [20, 50, 45, 60]) { await step(s); await shot('tanda'); }
      }
    },
    async historial() {
      for (const re of [/^MODO CARRERA/, /^NUEVA CARRERA/, /^ELEGIR CLUB/, /^DIRIGIR ESTE CLUB/, /^FIRMA US/, /^FIRMAR CONTRATO/]) {
        await tap(re); await step(20);
      }
      for (let i = 0; i < 4 && await tap(/^(CONTINUAR|SEGUIR|SIGUIENTE|CERRAR)$/, false); i++) await step(6);
      await tap(/^TEMPORADA$/); await step(4); await tap(/^HISTORIAL$/i); await step(4);
      await tap(/^POR TEMPORADA$/); await step(4); await shot('balance');
      if (!(await has(/GANADOS/)) || !(await has(/0  *\/  *0  *\/  *0/))) throw new Error('Falta el balance inicial');
      await tap(/^POR COMPETICIÓN$/); await step(4);
      if (!(await has(/^TU RESULTADO$/))) throw new Error('No volvió al detalle');
    },
    async carrera() {
      for (const [i, re] of [/^MODO CARRERA/, /^NUEVA CARRERA/, /^ELEGIR CLUB/, /^DIRIGIR ESTE CLUB/].entries()) { await tap(re); await step(20); await shot('nueva' + i); }
      await wander(600, /BORRAR|ELIMINAR|^SALIR$|RENUNCI|^JUGAR/); await shot('carrera-fin');
    },
    // El recorrido que dejó sin memoria al Galaxy A13 (D-229): carrera nueva, varias pantallas, días que pasan y, sin recargar, dos partidos con todo dibujado.
    async memoria() {
      const used = () => page.evaluate(() => __heapBytes() / 1048576 | 0), MOST = 260; let matches = 0;
      for (const re of [/^MODO CARRERA/, /^NUEVA CARRERA/, /^ELEGIR CLUB/, /^DIRIGIR ESTE CLUB/]) { await tap(re); await step(20); }
      await tap(/^FIRMA US/); await tap(/^FIRMAR CONTRATO/); await step(20); console.log('carrera nueva:', await used(), 'MB');
      for (const re of [/^ESCONDER LA GUÍA/, /^PLANTILLA$/, /^TRASPASOS$/, /^OFICINA$/, /^TEMPORADA$/, /^CENTRAL$/]) { await tap(re, false); await step(20); }
      console.log('después de recorrerla:', await used(), 'MB');
      for (let i = 0, same = 0; i < 400 && matches < 2; i++) {
        const all = await labels(), go = GO.find(re => all.some(l => re.test(l.t))); if (option('--ver')) console.log(all.map(l => l.t).join(' | ').slice(0, 2500), '->', go);
        const choice = all.some(l => l.t === 'RESOLVER') && all.filter(l => /^[1-3]$/.test(l.t)).pop(); // un problema del vestuario pide decidir
        if (choice) { await page.evaluate(([x, y]) => touch(x, y), [choice.x, choice.y]); await step(5); await tap(/^RESOLVER/); }
        else if (go) { await tap(go); same = 0; } else if (++same > 40) throw new Error('la carrera se quedó en: ' + all.map(l => l.t).join(' | ').slice(-900)); // los avisos se van solos
        await step(20);
        const broken = (await labels()).find(l => /^Algo no se pudo/.test(l.t)); if (broken) throw new Error(broken.t + ' (' + await used() + ' MB)');
        if (await has(/^SALTAR|^Tocá la pantalla/)) { await step(60); console.log('partido ' + ++matches + ':', await used(), 'MB'); await tap(/^SALTAR/, false); await step(90); await shot('partido'); await step(60); await key('Escape'); }
      }
      if (matches < 2) throw new Error('no llegó a jugar dos partidos'); if (await used() > MOST) throw new Error('usa más de ' + MOST + ' MB: en el teléfono no entra');
    },
    // Con el teléfono parado el juego va acostado: el teclado propio sale en el mismo sentido y escribe el nombre del DT con toques de verdad (D-229).
    async teclado() {
      await page.setViewportSize({ width: 412, height: 780 }); await step(5);
      for (const re of [/^MODO CARRERA/, /^NUEVA CARRERA/]) { await tap(re); await step(20); }
      await shot('dt'); const from = (await labels()).map(l => l.t);
      await tap(/^Carlos$/); await step(5);
      if (!await page.isVisible('#keys') || await page.isVisible('#kb')) throw new Error('no salió el teclado propio'); await shot('teclado');
      const press = async k => { const b = page.locator('#pad button').filter({ hasText: new RegExp('^' + k + '$', 'i') }); const r = await b.boundingBox(); await page.touchscreen.tap(r.x + r.width / 2, r.y + r.height / 2); };
      for (const k of 'juan') await press(k); await press('ESPACIO'); for (const k of 'íñx') await press(k); const e = await page.locator('#pad button[aria-label=Borrar]').boundingBox(); await page.touchscreen.tap(e.x + e.width / 2, e.y + e.height / 2);
      const wrote = await page.inputValue('#kbt'); await shot('escrito'); if (wrote !== 'Juan Íñ') throw new Error('escribió «' + wrote + '»');
      await press('LISTO'); await step(5); await shot('listo'); if (await page.isVisible('#keys')) throw new Error('el teclado no se cerró'); if (!await has(/^Juan Íñ/)) throw new Error('el nombre no llegó al juego: ' + (await labels()).map(l => l.t).filter(t => !from.includes(t)).join('|'));
    },
    // Crea una carrera, cierra la página, la vuelve a abrir y comprueba que siga ahí.
    async guardado() {
      for (const re of [/^MODO CARRERA/, /^NUEVA CARRERA/, /^ELEGIR CLUB/, /^DIRIGIR ESTE CLUB/]) { await tap(re); await step(20); }
      await tap(/^GUARDAR/, false); await step(60); await page.waitForTimeout(800);
      await open(); await tap(/^MODO CARRERA/); await step(20); await shot('ranuras'); await tap(/^CONTINUAR/); await step(30); await shot('seguida');
      if (!await has(/BOCA|Boca/)) throw new Error('la carrera volvió sin su club');
    },
    // La copia en un archivo: se descarga, se borra todo, se sube y la carrera vuelve; un archivo cualquiera no cambia nada; y antes de pisar algo, pregunta.
    async copia() {
      const wipe = () => page.evaluate(() => new Promise(ok => { const r = indexedDB.open('potrero', 1); r.onsuccess = () => { const t = r.result.transaction('files', 'readwrite'); t.objectStore('files').clear(); t.oncomplete = ok; }; }));
      const front = () => page.evaluate(() => { document.getElementById('start').style.display = ''; document.getElementById('copy').hidden = false; });
      const back = () => page.evaluate(() => { document.getElementById('start').style.display = 'none'; });
      const upload = async (name, text) => { await front(); await page.setInputFiles('#file', { name, mimeType: 'application/json', buffer: Buffer.from(text) }); await page.waitForTimeout(700); return page.textContent('#note'); };
      const career = async () => { await back(); await tap(/^MODO CARRERA/); await step(20); const yes = await has(/^CONTINUAR/); return yes; };
      await front(); if (shots) await page.screenshot({ path: path.join(shots, 'inicio.png') }); await back();
      for (const re of [/^MODO CARRERA/, /^NUEVA CARRERA/, /^ELEGIR CLUB/, /^DIRIGIR ESTE CLUB/]) { await tap(re); await step(20); }
      await step(60); await page.waitForTimeout(800); await front();
      const [file] = await Promise.all([page.waitForEvent('download'), page.click('#out')]), text = fs.readFileSync(await file.path(), 'utf8');
      console.log('copia:', file.suggestedFilename(), text.length, Object.keys(JSON.parse(text).archivos).join(' '));
      await wipe(); await open(); if (await career()) throw new Error('la carrera no se borró');
      await open(); console.log(await upload('foto.json', '{"otra":"cosa"}')); console.log(await upload('rota.json', text.slice(0, -400) + '"}}}')); if (await career()) throw new Error('un archivo malo cambió el progreso');
      await open(); console.log(await upload('buena.json', text)); if (!await career()) throw new Error('la carrera no volvió'); await tap(/^CONTINUAR/); await step(30); if (!await has(/BOCA|Boca/)) throw new Error('volvió sin su club');
      await page.waitForTimeout(800); await open(); if (!await career()) throw new Error('la carrera recuperada no quedó guardada');
      await open(); console.log(await upload('buena.json', text)); if (shots) await page.screenshot({ path: path.join(shots, 'reemplazar.png') });
      if (await page.textContent('#in') !== 'REEMPLAZAR') throw new Error('no preguntó antes de pisar el progreso');
      await page.click('#out'); console.log(await page.textContent('#note')); await upload('buena.json', text); await page.click('#in'); await page.waitForTimeout(700); console.log(await page.textContent('#note')); if (!await career()) throw new Error('no volvió tras reemplazar');
    },
    // La copia en la cuenta: se borra lo guardado en el navegador y la carrera tiene que volver; si se borra la carrera, no tiene que revivir.
    async nube() {
      const wipe = () => page.evaluate(() => new Promise(ok => { const r = indexedDB.open('potrero', 1); r.onsuccess = () => { const t = r.result.transaction('files', 'readwrite'); t.objectStore('files').clear(); t.oncomplete = ok; }; }));
      for (const re of [/^MODO CARRERA/, /^NUEVA CARRERA/, /^ELEGIR CLUB/, /^DIRIGIR ESTE CLUB/]) { await tap(re); await step(20); }
      await step(60); await page.waitForTimeout(6500); console.log('en la cuenta:', [...account].map(([id, d]) => id + ' ' + d.data.length).join(', '));
      await wipe(); await open(); await tap(/^MODO CARRERA/); await step(20); if (!await has(/^CONTINUAR/)) throw new Error('la copia no volvió');
      await tap(/^BORRAR/); await step(10); await tap(/SEGURO/); await step(60); await page.waitForTimeout(6500);
      await wipe(); await open(); await tap(/^MODO CARRERA/); await step(20); if (await has(/^CONTINUAR/)) throw new Error('revivió una carrera borrada');
    },
    // El motor solo, sin dibujar: canchas, lluvia, alargue y penales con varias semillas.
    async motor() { for (let i = 1; i < 60 && left() > 0; i++) console.log(await page.evaluate(i => __E.Rehearse(i, i % 4 === 0, i % 3 === 0), i)); },
    // Un partido a medias (D-232): se cierra la página en pleno partido y, al volver, sigue en el mismo segundo; el descartado no vuelve.
    async retomar() {
      await tap(/^PARTIDO AMISTOSO/); await tap(/^CONTINUAR/); await tap(/^JUGAR|^CONTINUAR|^EMPEZAR/); await kick(); await play(+option('--jugado') || 600);
      let at = await close(); if (!await has(/SIN TERMINAR/)) throw new Error('no avisa del partido a medias: ' + (await labels()).map(l => l.t).join(' | ')); await shot('aviso'); await resume(at, 'amistoso', /^SEGUIR JUGANDO/);
      at = await close(); await resume(at, 'otra vez', /^SEGUIR JUGANDO/); await close(); await tap(/^AHORA NO/); await step(5); await tap(/^PARTIDO AMISTOSO/); await step(5); await shot('al-empezar-otro'); await tap(/^DESCARTAR/); await step(200); await page.waitForTimeout(800); await open(); await step(5); if (await has(/SIN TERMINAR/)) throw new Error('volvió uno descartado');
    },
    // El de la carrera espera en su partida: se puede dejar para después y sigue al tocar JUGAR (D-232).
    async pendiente() {
      for (const re of [/^MODO CARRERA/, /^NUEVA CARRERA/, /^ELEGIR CLUB/, /^DIRIGIR ESTE CLUB/]) { await tap(re); await step(20); }
      await tap(/^FIRMA US/); await tap(/^FIRMAR CONTRATO/); await step(20); await tap(/^ESCONDER LA GUÍA/, false); await tap(/^CENTRAL$/); await step(20);
      for (let i = 0; ; i++) {
        const all = await labels(), go = GO.find(re => all.some(l => re.test(l.t))), choice = all.some(l => l.t === 'RESOLVER') && all.filter(l => /^[1-3]$/.test(l.t)).pop();
        if (option('--ver')) console.log(all.map(l => l.t).join(' | ').slice(0, 400), '->', go);
        if (all.some(l => /^SALTAR|^Tocá la pantalla/.test(l.t))) break; if (i > 300) throw new Error('no llegó al partido: ' + all.map(l => l.t).join(' | ').slice(-900));
        if (choice) { await page.evaluate(([x, y]) => touch(x, y), [choice.x, choice.y]); await step(5); await tap(/^RESOLVER/); } else if (go) await tap(go); await step(20);
      }
      await kick(); await play(600); const at = await close(); if (!await has(/^AHORA NO/)) throw new Error('no avisa del partido de la carrera'); await shot('aviso-carrera'); await tap(/^AHORA NO/); await step(5);
      await tap(/^MODO CARRERA/); await step(20); await tap(/^CONTINUAR/); await step(30); await shot('central'); await resume(at, 'carrera', /^SEGUIR PARTIDO/);
    },
    // Un partido guardado con una versión anterior del juego, donde el motor hacía otra cosa, sigue desde el mismo minuto (D-246).
    async version() {
      await page.evaluate(v => new Promise((ok, no) => { const o = indexedDB.open('potrero', 1); o.onsuccess = () => { const t = o.result.transaction('files', 'readwrite'); t.objectStore('files').put(v, 'partido.curso'); t.oncomplete = ok; t.onerror = no; }; }),
        fs.readFileSync(path.join(__dirname, 'muestras', 'partido-pagina-anterior.b64'), 'utf8'));
      await open(); await step(5); if (!await has(/^Amistoso · minuto 56$/)) throw new Error('no avisa del partido a medias'); await shot('aviso');
      await tap(/^SEGUIR JUGANDO/); await step(6); await shot('vuelta'); if (!await has(/^El juego se actualizó/)) throw new Error('no avisa que sigue en otra versión');
      await resume('56:00', 'de otra versión', /^nada/); if (await has(/^El juego se actualizó/)) throw new Error('el aviso quedó en el partido');
      console.log('final:', await untilEnd(12, 'partido'));
    },
    // Salir desde la pausa pregunta (D-246): guardado queda pendiente, abandonado se pierde, y el amistoso y el de la carrera no se pisan.
    async salir() {
      const leave = async re => { await key('Escape'); await step(5); if (!await has(/^SALIR AL MENÚ/)) { await key('Escape'); await step(5); } await tap(/^SALIR AL MENÚ/); await step(5); await shot('salir'); const at = await clock(); await tap(re); await step(20); return at; };
      const none = async what => { if (await has(/SIN TERMINAR/)) throw new Error(what); };
      await tap(/^PARTIDO AMISTOSO/); await tap(/^CONTINUAR/); await tap(/^JUGAR|^CONTINUAR|^EMPEZAR/); await kick(); await play(400);
      const friendly = await leave(/^GUARDAR Y SALIR/); await none('avisó apenas salió');
      for (const re of [/^MODO CARRERA/, /^NUEVA CARRERA/, /^ELEGIR CLUB/, /^DIRIGIR ESTE CLUB/]) { await tap(re); await step(20); }
      await tap(/^FIRMA US/); await tap(/^FIRMAR CONTRATO/); await step(20); await tap(/^ESCONDER LA GUÍA/, false); await tap(/^CENTRAL$/); await step(20);
      for (let i = 0; ; i++) {
        const all = await labels(), go = GO.find(re => all.some(l => re.test(l.t))), choice = all.some(l => l.t === 'RESOLVER') && all.filter(l => /^[1-3]$/.test(l.t)).pop();
        if (all.some(l => /^SALTAR|^Tocá la pantalla/.test(l.t))) break; if (i > 300) throw new Error('no llegó al partido: ' + all.map(l => l.t).join(' | ').slice(-900));
        if (choice) { await page.evaluate(([x, y]) => touch(x, y), [choice.x, choice.y]); await step(5); await tap(/^RESOLVER/); } else if (go) await tap(go); await step(20);
      }
      await kick(); await play(500); const career = await leave(/^GUARDAR Y SALIR/); await shot('carrera'); if (!await has(/^Partido guardado en el minuto/)) throw new Error('no dice que quedó guardado');
      // Al cerrarse, la página avisa (pagehide) y ahí se guarda lo último; sin ese aviso, hasta un segundo queda sin copiar.
      await page.evaluate(() => __E.Hidden(true)); await open(); await step(5); if (!await has(/^Modo Carrera · minuto/)) throw new Error('no avisa del último'); await tap(/^AHORA NO/); await step(5);
      await tap(/^PARTIDO AMISTOSO/); await step(5); await resume(friendly, 'el amistoso', /^SEGUIR JUGANDO/); await leave(/^ABANDONAR/);
      await tap(/^PARTIDO AMISTOSO/); await step(5); await none('siguió uno abandonado'); if (!await has(/^CONTINUAR/)) throw new Error('no se puede empezar otro'); await open(); await step(5);
      await tap(/^AHORA NO/); await step(5); await tap(/^MODO CARRERA/); await step(20); await tap(/^CONTINUAR/); await step(30); await resume(career, 'el de la carrera', /^SEGUIR PARTIDO/);
    },
    // Los ajustes de los partidos de una carrera ya empezada (D-244): se cambian antes de un partido, el partido los usa, quedan guardados, los generales no se tocan y, a medias, la dificultad sigue.
    async ajustes() {
      const expect = async (what, re) => { if (!await has(re)) throw new Error(what + ': ' + (await labels()).map(l => l.t).join(' | ').slice(0, 900)); };
      const pace = async (what, want) => { const is = await page.evaluate(() => __E.Pace()); console.log(what + ':', is); if (is !== want) throw new Error(what + ': se juega con ' + is + ' y no con ' + want); };
      const prematch = async () => { // pasan los días hasta «Antes del partido»
        for (let i = 0; !await has(/^AJUSTES:/); i++) {
          const all = await labels(), go = GO.find(re => all.some(l => re.test(l.t))), choice = all.some(l => l.t === 'RESOLVER') && all.filter(l => /^[1-3]$/.test(l.t)).pop();
          if (i > 300) throw new Error('no llegó al partido: ' + all.map(l => l.t).join(' | ').slice(-900));
          if (choice) { await page.evaluate(([x, y]) => touch(x, y), [choice.x, choice.y]); await step(5); await tap(/^RESOLVER/); } else if (go) await tap(go); await step(20);
        }
      };
      for (const re of [/^MODO CARRERA/, /^NUEVA CARRERA/, /^ELEGIR CLUB/, /^DIRIGIR ESTE CLUB/]) { await tap(re); await step(20); }
      await tap(/^FIRMA US/); await tap(/^FIRMAR CONTRATO/); await step(20); await tap(/^ESCONDER LA GUÍA/, false); await tap(/^CENTRAL$/); await step(20);
      await prematch();
      await expect('sin tocarlos valen los generales', /^AJUSTES: PROFESIONAL · 3 MIN · VELOCIDAD NORMAL$/); await shot('previa');
      await tap(/^AJUSTES:/); await step(5); await shot('ajustes'); for (const re of [/^LEYENDA$/, /^5$/, /^RÁPIDA$/]) { await tap(re); await step(3); } await shot('elegidos');
      await tap(/^VOLVER$/); await step(5); await expect('la previa no los muestra', /^AJUSTES: LEYENDA · 5 MIN · VELOCIDAD RÁPIDA$/); await shot('previa-nueva');
      await tap(/^JUGAR$/); await kick(); await pace('el partido', '4 5.00'); await play(300); const at = await close(); await tap(/^AHORA NO/); await step(5);
      await tap(/^MODO CARRERA/); await step(20); await tap(/^CONTINUAR/); await step(30); await tap(/^OFICINA$/); await step(5); await shot('oficina'); await tap(/^AJUSTES DE LOS PARTIDOS$/); await step(5);
      await expect('no avisa del partido a medias', /^Tenés un partido a medias/); await tap(/^2$/); await step(3); await shot('a-medias'); await tap(/^CENTRAL$/); await step(20);
      await tap(/^SEGUIR PARTIDO/); await step(6); if (await clock() !== at) throw new Error('no siguió en ' + at + ' sino en ' + await clock()); await pace('el partido a medias conserva su duración', '4 5.00'); // D-355
      await close(); await tap(/^AHORA NO/); await step(5); await tap(/^PARTIDO AMISTOSO/); await tap(/^CONTINUAR/); await tap(/^JUGAR/); await step(20); await pace('un amistoso sigue con los generales', '2 4.00');
      await close(); await tap(/^AHORA NO|^DESCARTAR/, false); await step(5); await tap(/^TORNEO/); await tap(/^EMPEZAR/); await step(20); await prematch(); await tap(/^AJUSTES:/); await step(5); await tap(/^MUNDIAL$/); await step(3); await tap(/^VOLVER$/); await step(5); await expect('el torneo no los guarda', /^AJUSTES: MUNDIAL · 3 MIN · VELOCIDAD NORMAL$/); await shot('torneo');
    },
    // La fiesta de campeón (D-234): entera, con el cartel y hasta el resultado; y salteada con un toque.
    async campeon() {
      const END = /^FINAL DEL PARTIDO/;
      const begin = async () => { await step(5); await tap(/^PARTIDO AMISTOSO/); await tap(/^CONTINUAR/); await tap(/^JUGAR|^CONTINUAR|^EMPEZAR/); await kick(); await play(60); const no = await page.evaluate(() => __E.ForceTitle('Apertura 2027')); if (no) throw new Error(no); };
      await begin(); await step(90); if (await has(END)) throw new Error('no hubo fiesta'); await page.evaluate(() => { const c = document.getElementById('c'); touch(c.width / 2, c.height / 2); }); await step(30); if (!await has(END)) throw new Error('el toque no la saltó');
      await close(); await begin(); let seconds = 0, card = 0;
      for (; seconds < 60 && !await has(END); seconds += .5) { await step(15); if ((await labels()).some(l => /^¡CAMPEÓN!/.test(l.t))) card++; if (seconds % 3 === 0) await shot('fiesta-' + String(seconds).padStart(2, '0')); }
      console.log('la fiesta duró', seconds, 's, el cartel', card / 2, 's'); if (!card || seconds < 20 || seconds >= 60) throw new Error('la fiesta no salió entera');
    },
    // El final de un partido según cómo terminó: entero, con su cartel, hasta el resumen; y salteado con un toque. En la cancha grande, de visitante y en el 3 contra 3.
    async final() {
      const END = /^FINAL DEL PARTIDO/; let first = true;
      const go = async (mode, rival, home, goals, phrase, whole) => {
        if (!first) await close(); first = false; await step(5); await tap(mode); await tap(/^CONTINUAR/); await tap(/^JUGAR|^CONTINUAR|^EMPEZAR/); await kick();
        if (rival) { const no = await page.evaluate(([r, h]) => __E.ForceMatch('Boca Juniors', r, h), [rival, home]); if (no) throw new Error(no); await kick(); }
        const no = await page.evaluate(g => __E.ForceEnding(g, false), goals); if (no) throw new Error(no); await step(80); // el pitazo, un segundo y medio, y el cartel
        if (!(await has(phrase))) throw new Error('no se ve ' + phrase + ' entre: ' + (await labels()).map(l => l.t).join(' | ').slice(0, 400));
        if (await has(/^ESPRINT/)) throw new Error('quedaron los botones a la vista');
        await shot('final'); if (!whole) { await page.evaluate(() => { const c = document.getElementById('c'); touch(c.width / 2, c.height / 2); }); await step(20); if (!await has(END)) throw new Error('el toque no lo saltó: ' + phrase); return; }
        let s = 0; for (; s < 30 && !await has(END); s += .5) { await step(15); if (s % 2 === 0) await shot('final'); } if (s < 6 || s >= 30) throw new Error('el final duró ' + s + ' s'); console.log(String(phrase), 'duró', s + 2.6, 's');
      };
      await go(/^PARTIDO AMISTOSO/, 'River Plate', true, '1:1:20,0:2:60,0:2:92', /lo ganó sobre la hora!$/, true); // abrazo, banco, saludo y de frente
      await go(/^PARTIDO AMISTOSO/, 'Racing Club', true, '1:1:20,1:1:22,0:1:23,1:2:93', /./, true);               // derrota: el que se sienta y el aplauso
      await go(/^PARTIDO AMISTOSO/, 'River Plate', false, '0:1:30', /^¡El clásico es de/, true);                    // de visitante: la tribuna muda y la ronda
      await go(/^PARTIDO AMISTOSO/, 'Rosario Central', true, '0:1:30,1:2:40', /^Empate$/, false);
      await go(/^POTRERO 3 CONTRA 3/, null, true, '0:1:20', /^¡?(Triunfo de|El clásico)/, false);
    },
    // Las versiones nuevas del final (D-275), con distintos ánimos. --version 2 --animo local,bronca para ver solo algunas.
    async finales(some = [[1, 'epico'], [2, 'local'], [3, 'visitante']]) {
      const END = /^FINAL DEL PARTIDO/, MOODS = { epico: ['River Plate', true, '1:1:20,0:2:60,0:2:92'], local: ['Racing Club', true, '0:1:30'], visitante: ['Racing Club', false, '0:1:30'], empate: ['Rosario Central', true, '0:1:30,1:2:40'], derrota: ['Racing Club', true, '1:1:20'], bronca: ['Racing Club', true, '1:2:93'] };
      const only = option('--version'), moods = option('--animo'), list = only ? (moods || Object.keys(MOODS).join()).split(',').map(m => [+only, m]) : some;
      let first = true;
      for (const [version, mood] of list) {
        const [rival, home, goals] = MOODS[mood]; if (!first) await close(); first = false;
        await step(5); await page.evaluate(v => __E.ForceScene(v), version); await tap(/^PARTIDO AMISTOSO/); await tap(/^CONTINUAR/); await tap(/^JUGAR|^CONTINUAR|^EMPEZAR/); await kick();
        const no = await page.evaluate(([r, h]) => __E.ForceMatch('Boca Juniors', r, h), [rival, home]); if (no) throw new Error(no); await kick();
        const bad = await page.evaluate(g => __E.ForceEnding(g, false), goals); if (bad) throw new Error(bad); await step(42);
        let s = 0; for (; s < 30 && !await has(END); s += .5) { await step(15); if (await has(/^ESPRINT/)) throw new Error('quedaron los botones a la vista'); if (only || s % 3 === 0) await shot('final-' + version + '-' + mood); }
        console.log('final ' + version + ', ' + mood + ': ' + s + ' s'); if (s < 5 || s >= 30) throw new Error('el final duró ' + s + ' s');
      }
    },
    async amargos() { await this.finales([[1, 'derrota'], [2, 'bronca'], [3, 'empate'], [3, 'derrota']]); },
    // De visitante, el dueño de casa se presenta primero; el sorteo dice quién saca y cambia de un partido a otro. Después, un gol con sus repeticiones y el once con la energía.
    async previa() {
      await step(5); await tap(/^PARTIDO AMISTOSO/); await tap(/^CONTINUAR/); await tap(/^JUGAR|^CONTINUAR|^EMPEZAR/); await kick(); const kicks = new Set();
      for (const home of [false, true]) {
        const no = await page.evaluate(h => __E.ForceMatch('Boca Juniors', 'Racing Club', h), home); if (no) throw new Error(no); await step(5); const order = []; let toss = '';
        for (let i = 0, on = 0; i < 160 && on < 4; i++) { if (await has(/^(PASE|PRESIÓN)$/)) on++;
          await step(15); const all = (await labels()).map(l => l.t), team = all.find(t => /^(BOCA JUNIORS|RACING CLUB)/.test(t)); if (i < 2 || team && order.at(-1) !== team.slice(0, 4)) { await shot('previa-' + (home ? 'local' : 'visitante')); }
          if (team && order.at(-1) !== team.slice(0, 4)) order.push(team.slice(0, 4)); const t = all.find(x => /^saca /i.test(x)); if (t && !toss) { toss = t; await step(8); await shot('sorteo'); }
        }
        console.log(home ? 'de local' : 'de visitante', order.join(' > '), '·', toss); if (order[0] !== (home ? 'BOCA' : 'RACI')) throw new Error('se presentó primero ' + order[0]); if (!toss) throw new Error('no se ve el sorteo'); kicks.add(toss);
      }
      const forced = await page.evaluate(() => { for (let i = 0; i < 900; i++) { const r = __E.ForceGoal(0, 1); if (!/^no hay/.test(r)) return r; step(1); } return ''; }); if (!forced) throw new Error('no se pudo hacer el gol');
      await page.evaluate(() => { for (let i = 0; i < 90 && !labels().some(l => /GO+L!/.test(l.t)); i++) step(1); }); await step(60); await page.evaluate(() => touch(400, 200)); for (let i = 0; i < 12; i++) { await step(30); await shot('repeticion'); }
      await page.evaluate(() => touch(400, 200)); await step(90); await tap(/^II$/); await step(10); await tap(/^PLANTEL Y T/); await step(10); await shot('energia'); if (!(await has(/^\d+%$/))) throw new Error('el once no muestra la energía: ' + (await labels()).map(l => l.t).join(' | ').slice(0, 500));
    },
    // Tiro, red y córner (D-286 a D-288): la altura sale de la carga, la barra lo dice antes de soltar, la pelota no atraviesa la red ni vuelve a salir, y el córner cae donde marca el aro.
    async tiros() {
      const ball = async () => { const v = (await page.evaluate(() => __E.BallInfo())).split(' '); return { x: +v[0], y: +v[1], z: +v[2], v: +v[3], phase: v[4], net: v[5] === '1', end: +v[6] }; };
      const force = async what => { let no = 'x'; for (let i = 0; i < 160 && no; i++) { no = await page.evaluate(what); if (no) { if (i % 4 === 3) await page.evaluate(() => touch(400, 200)); await step(15); } } if (no) throw new Error('no se pudo armar: ' + no); };
      const down = async re => { await page.waitForTimeout(260); const l = (await labels()).find(l => re.test(l.t)); if (!l) throw new Error('no se ve ' + re + ' entre ' + (await labels()).map(l => l.t).join(' | ').slice(0, 400)); await page.evaluate(([x, y]) => { __E.Touch(5, 0, x, y); step(1, 1 / 60); }, [l.x, l.y]); return l; };
      const up = l => page.evaluate(([x, y]) => { __E.Touch(5, 2, x, y); step(1, 1 / 60); }, [l.x, l.y]);
      const near = end => page.evaluate(e => __E.CloseUp(e * 46.5, 2.6, -8.5, e * 53.6, 1.15, 0, 34), end); // de cerca, para ver ceder la red
      const word = async list => (await labels()).map(l => l.t).find(t => list.includes(t)) || '';
      await step(5); await tap(/^PARTIDO AMISTOSO/); await tap(/^CONTINUAR/); await tap(/^JUGAR|^CONTINUAR|^EMPEZAR/); await kick();
      const no = await page.evaluate(() => __E.ForceMatch('Boca Juniors', 'River Plate', true)); if (no) throw new Error(no); await kick();
      const heights = ['RASANTE', 'MEDIA ALTURA', 'AL ÁNGULO', 'SE VA ALTA'], posts = ['PRIMER PALO', 'AL MEDIO', 'SEGUNDO PALO']; let last = -1, goals = 0;
      for (const [frames, wanted] of [[6, 'RASANTE'], [34, 'MEDIA ALTURA'], [52, 'AL ÁNGULO'], [80, 'SE VA ALTA']]) {
        await force(() => __E.ForceChance(17)); await step(6, 1 / 60); const finger = await down(/^TIRO$/); await step(frames, 1 / 60); const said = await word(heights); await shot('barra-' + frames); await up(finger);
        let at = null, top = 0, deep = 0, wide = 0, back = false, went = false, since = 0;
        for (let i = 0; i < 260; i++) { await step(1, 1 / 60); const b = await ball(); if (at === null && b.x > -.3 && b.x < 3) at = b.z; if (b.net) { went = true; top = Math.max(top, b.z); deep = Math.max(deep, b.x); wide = Math.max(wide, Math.abs(b.y)); if (b.x < 0) back = true; } if (went && since++ % 3 === 0 && since < 20) { if (since % 2) await shot('tv-' + frames); await near(b.end); await shot('red-' + frames); await page.evaluate(() => __E.CloseUp(0, 0, 0, 0, 0, 0, 0)); } if (went && !b.net) break; }
        console.log(wanted + ': la barra dijo «' + said + '», llegó a ' + (at === null ? '¿?' : at.toFixed(2)) + ' m' + (went ? ', gol; fondo ' + deep.toFixed(2) + ' m, costado ' + wide.toFixed(2) + ', altura ' + top.toFixed(2) : ', no entró'));
        if (said !== wanted) throw new Error('la barra decía «' + said + '» y tenía que decir «' + wanted + '»'); if (at === null || at <= last) throw new Error('más carga no la levantó: ' + at + ' después de ' + last); last = at; goals += went;
        if (back) throw new Error('la pelota salió del arco después del gol'); if (deep > 2.5 || wide > 4.3 || top > 2.9) throw new Error('la pelota atravesó la red');
      }
      if (goals < 2) throw new Error('casi ninguna entró: ' + goals);
      const drops = [];
      for (const [frames, wanted] of [[26, 'PRIMER PALO'], [46, 'AL MEDIO'], [70, 'SEGUNDO PALO']]) {
        await force(() => __E.ForceSetPiece('corner', 0)); for (let i = 0; i < 200 && !/^espera/.test(await page.evaluate(() => __E.ForceCorner(-1, 0))); i++) await step(3); await step(10);
        const finger = await down(/^PASE$/); await step(frames, 1 / 60); const said = await word(posts); await shot('corner-' + frames); await up(finger);
        let drop = null, highest = 0; for (let i = 0; i < 260 && drop === null; i++) { await step(1, 1 / 60); const b = await ball(); highest = Math.max(highest, b.z); if (highest > 2.4 && b.z < 2.25) drop = 3.66 - b.y; if (i === 40) await shot('corner-vuelo'); }
        console.log('córner ' + wanted + ': la barra dijo «' + said + '», cayó a ' + (drop === null ? '¿?' : drop.toFixed(1)) + ' m del primer palo (el segundo está a 7,3)');
        if (said !== wanted) throw new Error('córner: decía «' + said + '» y tenía que decir «' + wanted + '»'); drops.push(drop); await step(60);
      }
      if (drops.some(d => d === null) || drops[0] < -3 || drops[0] > 3 || !(drops[1] > drops[0]) || !(drops[2] > drops[1]) || drops[2] < 4.5) throw new Error('el córner no va de palo a palo: ' + drops.map(d => d && d.toFixed(1)));
    },
    // Penales a mano (D-271) y córner en contra (D-270): se patea con la mira y se ataja eligiendo el palo; en el córner aparecen PASE y DESPEJE.
    async penales() {
      const info = async () => { const v = (await page.evaluate(() => __E.MatchInfo())).split(' '); return { goals: [+v[0], +v[1]], phase: v[2], scene: v[3] === '1', turn: v[4], run: v[5] === '1', clear: v[6] === '1', saves: [+v[7], +v[8]], bar: v[9] === '1', needle: +v[10], spot: +v[11], half: +v[12], miss: +v[13] }; };
      const strike = async (off = 0) => { /* un toque en cualquier lado cuando la aguja llega al verde (D-309) */ for (let i = 0; i < 160; i++) { const s = await info(); if (s.bar && s.needle >= s.spot + off - .02) { await page.evaluate(() => { const c = document.getElementById('c'); __E.Touch(5, 0, c.width * .3, c.height * .4); step(1); __E.Touch(5, 2, c.width * .3, c.height * .4); }); return; } await step(1, 1 / 60); } throw new Error('la barra no llegó: ' + JSON.stringify(await info())); };
      const until = async (what, ok, frames = 900) => { for (let i = 0; i < frames; i += 3) { const s = await info(); if (ok(s)) return s; if (i % 90 === 0) await tap(/^SALTAR|^Tocá la pantalla/, false); await step(3); } throw new Error('no llegó: ' + what + ' ' + JSON.stringify(await info())); };
      const force = async (kind, team) => { let no = 'x'; for (let i = 0; i < 80 && no; i++) { no = await page.evaluate(([k, t]) => __E.ForceSetPiece(k, t), [kind, team]); if (no) { if (i % 6 === 5) await page.evaluate(() => touch(400, 200)); await step(15); } } if (no) throw new Error(kind + ': ' + no); };
      const buttons = async (what, yes, not) => { const seen = (await labels()).map(l => l.t); for (const t of yes) if (!seen.includes(t)) throw new Error(what + ': falta ' + t + ' entre ' + seen.join(' | ').slice(0, 400)); for (const t of not) if (seen.includes(t)) throw new Error(what + ': sobra ' + t); };
      const goal = [.5, .62]; // el arco queda en el centro de la pantalla
      const press = (x, y, n = 1) => page.evaluate(([x, y, n]) => { const c = document.getElementById('c'); __E.Touch(3, 0, c.width * x, c.height * y); step(2); __E.Touch(3, 2, c.width * x, c.height * y); step(n); }, [x, y, n]);
      const hold = async (re, frames) => { await page.waitForTimeout(250); /* al cambiar de dueño la pelota los botones ignoran el dedo 0,2 s de reloj (SwapGuardSeconds) y acá los cuadros van más rápido */ const l = (await labels()).find(l => re.test(l.t)); if (!l) throw new Error('no se ve ' + re); await page.evaluate(([x, y, n]) => { __E.Touch(4, 0, x, y); step(n); __E.Touch(4, 2, x, y); step(1); }, [l.x, l.y, frames]); };
      await step(5); await tap(/^PARTIDO AMISTOSO/); await tap(/^CONTINUAR/); await tap(/^JUGAR|^CONTINUAR|^EMPEZAR/); await kick();
      const no = await page.evaluate(() => __E.ForceMatch('Boca Juniors', 'River Plate', true)); if (no) throw new Error(no); await kick();
      let goals = 0, saves = 0; const rounds = +option('--veces') || 2;
      for (let i = 0; i < rounds; i++) {
        await until('juego', s => s.phase === 'Playing'); await step(20); await force('penal', 0); await until('patear', s => s.turn === 'patea'); await step(25);
        await buttons('patear', ['TIRO'], ['PASE', 'ATAJAR', 'BARRER']); if (!i) await shot('patear'); await press(i % 2 ? .37 : .63, goal[1]); if (!i) await shot('patear-mira');
        const before = await info(); await hold(/^TIRO$/, 14); await until('carrera', s => s.run && s.bar); await step(20); await buttons('carrera', ['¡YA!'], ['TIRO', 'PASE']); if (!i) await shot('patear-carrera'); await strike(i % 3 === 2 ? .2 : 0); await step(3); const hit = await info(); if (!i) await shot('patear-justo'); console.log('aguja:', JSON.stringify({ needle: hit.needle, spot: hit.spot, half: hit.half, miss: hit.miss })); if (i % 3 !== 2 && hit.miss) throw new Error('tocó en el verde y no lo tomó');
        await until('salió', s => s.phase !== 'SetPiece'); for (let k = 0; k < 6; k++) { await step(4, 1 / 60); if (!i) await shot('patear-tiro'); } await step(30); const after = await info(); goals += after.goals[0] > before.goals[0]; if (!i) await shot('patear-despues');
      }
      for (let i = 0; i < rounds; i++) {
        await until('juego', s => s.phase === 'Playing', 2400); await step(20); await force('penal', 1); await until('atajar', s => s.turn === 'ataja'); await step(20);
        await buttons('atajar', ['ATAJAR'], ['PRESIÓN', 'TIRO', 'BARRER']); await press(i % 2 ? .38 : .62, goal[1]); if (!i) await shot('atajar');
        const before = await info(); await until('carrera', s => s.run); await step(20); if (!i) await shot('atajar-carrera'); await tap(/^ATAJAR$/);
        await until('salió', s => s.phase !== 'SetPiece'); for (let k = 0; k < 6; k++) { await step(4, 1 / 60); if (!i) await shot('atajar-tiro'); } await step(30); const after = await info(); saves += after.goals[1] === before.goals[1]; if (!i) await shot('atajar-despues');
      }
      await until('juego', s => s.phase === 'Playing', 2400); await step(20); await force('corner', 1); await until('córner', s => s.clear && s.phase === 'SetPiece'); await step(8);
      await buttons('córner en contra', ['PASE', 'DESPEJE', 'CAMBIAR'], ['PRESIÓN', 'BARRER', 'TIRO']); await shot('corner'); await tap(/^DESPEJE$/); await until('centro', s => s.phase === 'Playing'); for (let k = 0; k < 8; k++) { await step(6); await shot('corner-despues'); }
      console.log('penales pateados:', goals, 'goles de', rounds, '· del rival:', saves, 'sin gol de', rounds);
    },
    // Las tarjetas (D-313): la toma del árbitro, el expulsado que se va y las marcas del marcador, los nombres y la formación.
    async tarjetas() {
      const info = async () => (await page.evaluate(() => __E.CardInfo())).split(' ');
      const until = async (what, ok, frames = 1500) => { for (let i = 0; i < frames; i += 3) { const s = await info(); if (ok(s)) return s; if (i % 90 === 0) await tap(/^SALTAR|^Tocá la pantalla/, false); await step(3); } throw new Error('no llegó: ' + what + ' ' + (await info()).join(' ')); };
      await step(5); await tap(/^PARTIDO AMISTOSO/); await tap(/^CONTINUAR/); await tap(/^JUGAR|^CONTINUAR|^EMPEZAR/); await kick();
      const no = await page.evaluate(() => __E.ForceMatch('Boca Juniors', 'River Plate', true)); if (no) throw new Error(no); await kick();
      for (const [kind, team, name] of [['amarilla', 1, 'amarilla'], ['doble', 1, 'doble'], ['amarilla', 0, 'propia'], ['roja', 1, 'roja']]) {
        await until('juego', s => s[0] === 'Playing', 3000); await step(20);
        let bad = 'x'; for (let i = 0; i < 80 && bad; i++) { bad = await page.evaluate(([k, t]) => __E.ForceSetPiece(k, t), [kind, team]); if (bad) await step(15); } if (bad) throw new Error(name + ': ' + bad);
        await step(10); await shot('tarjeta-' + name + '-antes'); await until('toma', s => s[1] === '1', 900) /* el VAR puede revisar antes */; await step(14); await shot('tarjeta-' + name + '-1'); await step(40); await shot('tarjeta-' + name + '-2');
        if (name === 'propia') { await step(6); await page.evaluate(() => touch(420, 150)); await step(4); const s = await info(); if (s[1] !== '0') throw new Error('un toque no saltea la toma'); }
        await until('vuelta', s => s[1] === '0', 240); await step(30); await shot('tarjeta-' + name + '-3'); await step(60); await shot('tarjeta-' + name + '-4');
      }
      const s = await info(); if (s[2] !== '1' || s[3] !== '0' || s[4] !== '2' || s[5] !== '2') throw new Error('cuenta de tarjetas: ' + s.join(' '));
      // El menú del partido: la ficha del amonestado lleva su tarjeta.
      await until('juego', s => s[0] === 'Playing', 3000); await step(30); await shot('tarjetas-juego');
      await tap(/^II$/); await step(10); await tap(/^PLANTEL Y T/); await step(10); await shot('tarjetas-plantel');
    },
    // Tiros libres con mira (D-310) y comba (D-311): la cámara va detrás de la pelota, los puntos marcan el recorrido, TIRO a los costados le da comba y PASE sigue estando.
    async faltas() {
      const info = async () => { const v = (await page.evaluate(() => __E.MatchInfo())).split(' '); return { goals: [+v[0], +v[1]], phase: v[2], scene: v[3] === '1', turn: v[4], run: v[5] === '1', clear: v[6] === '1', saves: [+v[7], +v[8]], bar: v[9] === '1', needle: +v[10], spot: +v[11], half: +v[12], miss: +v[13] }; };
      const strike = async (off = 0) => { /* un toque en cualquier lado cuando la aguja llega al verde (D-309) */ for (let i = 0; i < 160; i++) { const s = await info(); if (s.bar && s.needle >= s.spot + off - .02) { await page.evaluate(() => { const c = document.getElementById('c'); __E.Touch(5, 0, c.width * .3, c.height * .4); step(1); __E.Touch(5, 2, c.width * .3, c.height * .4); }); return; } await step(1, 1 / 60); } throw new Error('la barra no llegó: ' + JSON.stringify(await info())); };
      const until = async (what, ok, frames = 900) => { for (let i = 0; i < frames; i += 3) { const s = await info(); if (ok(s)) return s; if (i % 90 === 0) await tap(/^SALTAR|^Tocá la pantalla/, false); await step(3); } throw new Error('no llegó: ' + what + ' ' + JSON.stringify(await info())); };
      const force = async (kind, team) => { let no = 'x'; for (let i = 0; i < 80 && no; i++) { no = await page.evaluate(([k, t]) => __E.ForceSetPiece(k, t), [kind, team]); if (no) { if (i % 6 === 5) await page.evaluate(() => touch(400, 200)); await step(15); } } if (no) throw new Error(kind + ': ' + no); };
      const buttons = async (what, yes, not) => { const seen = (await labels()).map(l => l.t); for (const t of yes) if (!seen.includes(t)) throw new Error(what + ': falta ' + t + ' entre ' + seen.join(' | ').slice(0, 400)); for (const t of not) if (seen.includes(t)) throw new Error(what + ': sobra ' + t); };
      const goal = [.5, .62]; // el arco queda en el centro de la pantalla
      const press = (x, y, n = 1) => page.evaluate(([x, y, n]) => { const c = document.getElementById('c'); __E.Touch(3, 0, c.width * x, c.height * y); step(2); __E.Touch(3, 2, c.width * x, c.height * y); step(n); }, [x, y, n]);
      const hold = async (re, frames) => { await page.waitForTimeout(250); /* al cambiar de dueño la pelota los botones ignoran el dedo 0,2 s de reloj (SwapGuardSeconds) y acá los cuadros van más rápido */ const l = (await labels()).find(l => re.test(l.t)); if (!l) throw new Error('no se ve ' + re); await page.evaluate(([x, y, n]) => { __E.Touch(4, 0, x, y); step(n); __E.Touch(4, 2, x, y); step(1); }, [l.x, l.y, frames]); };
      await step(5); await tap(/^PARTIDO AMISTOSO/); await tap(/^CONTINUAR/); await tap(/^JUGAR|^CONTINUAR|^EMPEZAR/); await kick();
      const no = await page.evaluate(() => __E.ForceMatch('Boca Juniors', 'River Plate', true)); if (no) throw new Error(no); await kick();
      const slide = async (re, dx, dy, frames, name) => { await page.waitForTimeout(260); const l = (await labels()).find(l => re.test(l.t)); if (!l) throw new Error('no se ve ' + re); await page.evaluate(([x, y, dx, dy, n]) => { __E.Touch(4, 0, x, y); step(4); __E.Touch(4, 1, x + dx, y + dy); step(n); }, [l.x, l.y, dx, dy, frames]); if (name) await shot(name); await page.evaluate(([x, y]) => { __E.Touch(4, 2, x, y); step(1); }, [l.x + dx, l.y + dy]); };
      const W = await page.evaluate(() => document.getElementById('c').width);
      const kicks = [['izquierda', .42, .50, -W * .09], ['derecha', .60, .50, W * .09], ['derecho', .60, .56, 0], ['afuera', .75, .45, 0]]; let goals = 0;
      for (const [name, x, y, dx] of kicks) {
        await until('juego', s => s.phase === 'Playing', 2400); await step(20); await force('falta', 0); await until('patear', s => s.turn === 'falta'); await step(40);
        await buttons('falta', ['TIRO', 'PASE'], ['FILTRADO', 'ESPRINT', 'ATAJAR']); if (name === 'izquierda') await shot('falta'); await press(x, y); await step(2); await shot('falta-' + name);
        const before = await info(); await slide(/^TIRO$/, dx, 0, 12, 'falta-' + name + '-comba'); await until('carrera', s => s.run && s.bar); await step(16); if (name === 'izquierda') await shot('falta-carrera'); await strike(); await step(3);
        await until('salió', s => s.phase !== 'SetPiece'); for (let k = 0; k < 5; k++) { await step(9, 1 / 60); await shot('falta-' + name + '-vuelo'); } await step(20); await shot('falta-' + name + '-despues'); goals += (await info()).goals[0] > before.goals[0];
      }
      await until('juego', s => s.phase === 'Playing', 2400); await step(20); await force('falta', 0); await until('pase', s => s.turn === 'falta'); await step(40); await page.waitForTimeout(260);
      await slide(/^PASE$/, 0, W * .09, 14, 'falta-centro'); await until('salió', s => s.phase !== 'SetPiece'); await step(20); await shot('falta-centro-vuelo');
      for (const kind of ['corner', 'arco']) { await until('juego', s => s.phase === 'Playing', 2400); await step(20); await force(kind, 0); await until(kind, s => s.phase === 'SetPiece'); await step(90); await slide(/^TIRO$/, -W * .09, 0, 12, kind + '-comba'); await step(30); await shot(kind + '-vuelo'); await until('salió', s => s.phase !== 'SetPiece'); }
      // En jugada: TIRO muestra las cuatro variantes y, hacia un costado, sale con comba (BallInfo antes y después).
      for (const [name, dx] of [['interior', -W * .09], ['exterior', W * .09]]) { await until('juego', s => s.phase === 'Playing', 2400); let bad = 'x'; for (let i = 0; i < 80 && bad; i++) { bad = await page.evaluate(() => __E.ForceChance(20)); if (bad) { if (i % 6 === 5) await page.evaluate(() => touch(400, 200)); await step(15); } } if (bad) throw new Error(bad); await step(8); await slide(/^TIRO$/, dx, 0, 16, 'jugada-' + name); for (let k = 0; k < 4; k++) { await step(6, 1 / 60); await shot('jugada-' + name + '-vuelo'); } }
      console.log('tiros libres con mira:', goals, 'goles de', kicks.length);
    },
    // La tanda jugada a mano y el entrenamiento de penales (D-271): todos los tiros propios los patea la persona y los del rival los ataja.
    async tanda() {
      const info = async () => { const v = (await page.evaluate(() => __E.MatchInfo())).split(' '); return { phase: v[2], turn: v[4], run: v[5] === '1' }; };
      await step(5); await tap(/^PARTIDO AMISTOSO/); await tap(/^CONTINUAR/); await tap(/^JUGAR|^CONTINUAR|^EMPEZAR/); await kick();
      const no = await page.evaluate(() => __E.ForceMatch('Boca Juniors', 'River Plate', true)); if (no) throw new Error(no); await kick(); await play(60);
      let last = '', kicks = 0, dives = 0, done = '';
      for (let i = 0; i < 2500 && !/^[01]$/.test(done); i++) {
        if (i < 40 || i % 20 === 0) done = await page.evaluate(() => __E.ForceShootout());
        const s = await info(); if (s.turn === last) { await step(6); continue; } last = s.turn;
        if (s.turn === 'patea') { await step(12); if (!kicks) await shot('tanda-patear'); const x = kicks % 2 ? .38 : .62; await page.evaluate(x => { const c = document.getElementById('c'); touch(c.width * x, c.height * .58); }, x); await tap(/^TIRO$/); kicks++; }
        if (s.turn === 'ataja') { await step(12); if (!dives) await shot('tanda-atajar'); await page.evaluate(x => { const c = document.getElementById('c'); touch(c.width * x, c.height * .58); }, dives % 2 ? .4 : .6); await tap(/^ATAJAR$/); dives++; }
      }
      const sudden = kicks > 7 && dives > 7; /* muerte súbita que se alarga: ya se jugó a mano de sobra */ if ((!/^[01]$/.test(done) && !sudden) || kicks < 3 || dives < 3) throw new Error('la tanda no se jugó a mano: ' + [done, kicks, dives]); console.log('tanda: pateó', kicks, 'atajó', dives, 'ganó', done || 'sigue en muerte súbita');
      await open(); await step(5); await tap(/^AHORA NO/, false); await step(5); await tap(/^ENTRENAMIENTO/); await step(5); await tap(/^PENALES$/); await step(5); await tap(/^PRACTICAR$/); await step(60); await tap(/^SALTAR|^DESCARTAR/, false); await step(60);
      for (let i = 0; i < 4; i++) { for (let k = 0; k < 200 && (await info()).turn !== 'patea'; k++) await step(6); await step(12); if (!i) await shot('practica'); await tap(/^TIRO$/); await step(40); if (!i) await shot('practica-tiro'); } console.log('práctica: cuatro penales');
      // Atajar penales (D-312): el rival patea y la persona elige el palo; el marcador cuenta los que no entraron.
      await open(); await step(5); await tap(/^AHORA NO/, false); await step(5); await tap(/^ENTRENAMIENTO/); await step(5); await tap(/^ATAJAR PENALES$/); await step(5); await shot('entreno-menu'); await tap(/^PRACTICAR$/); await step(60); await tap(/^SALTAR|^DESCARTAR/, false); await step(60); let saved = 0;
      const ready = async () => { const v = await info(); return v.turn === 'ataja' && v.phase === 'SetPiece' && !v.run; };
      for (let i = 0; i < 4; i++) { for (let k = 0; k < 400 && await ready(); k++) await step(3); /* el que ya empezó se deja pasar */ for (let k = 0; k < 600 && !await ready(); k++) await step(3); if (!await ready()) throw new Error('no llegó el penal en contra'); await step(6); if (!i) await shot('practica-atajar'); await page.evaluate(x => { const c = document.getElementById('c'); touch(c.width * x, c.height * .58); }, i % 2 ? .4 : .6); await page.waitForTimeout(220); await tap(/^ATAJAR$/); for (let k = 0; k < 60 && (await info()).turn === 'ataja'; k++) await step(3); for (let k = 0; k < 8; k++) { await step(3); const extra = (await labels()).find(l => /^(PRESIÓN|CAMBIAR|BARRER|DESPEJE|PASE)$/.test(l.t)); if (extra) throw new Error('después del penal aparece ' + extra.t); } if (!i) await shot('practica-atajar-tiro'); saved++; } await step(60); await shot('practica-atajar-fin'); console.log('práctica: cuatro penales en contra');
    },
    // Pausa y descanso. El informe solo propone, la orden se puede apagar y los cambios se comparten con el plantel.
    async informe() {
      const check = async re => { if (!await has(re)) throw new Error('Falta ' + re + ' en ' + (await labels()).map(l => l.t).join(' | ').slice(0, 1200)); };
      const report = async () => {
        await tap(/^INFORME DEL DT/); await step(4);
        for (const re of [/^Posesión$/, /^Remates$/, /^Goles esperados$/, /^MAPA DE TIROS/, /^BANCO Y CAMBIOS/]) await check(re);
      };
      await step(5); await tap(/^PARTIDO AMISTOSO/); await tap(/^CONTINUAR/); await tap(/^JUGAR|^CONTINUAR|^EMPEZAR/); await kick();
      const bad = await page.evaluate(() => __E.ForceMatch('Boca Juniors', 'River Plate', false));
      if (bad) throw new Error(bad);
      await kick();
      let foul = '';
      for (let i = 0; i < 120; i++) {
        foul = await page.evaluate(() => __E.ForceSetPiece('amarilla', 0));
        if (!foul) break;
        await step(12);
      }
      if (foul) throw new Error(foul);
      await step(200); await tap(/^SALTAR/, false); await step(60);
      await tap(/^II$/); await step(5); await shot('pausa');
      const before = await clock();
      await report(); await check(/^Amarilla/); await shot('informe');
      await tap(/^TOCAR EN CORTO$/); await check(/^ORDEN ACTIVA/);
      await tap(/^BUSCAR AL 9$/); await check(/^ORDEN ACTIVA/); await shot('orden');
      await tap(/^BUSCAR AL 9$/); await check(/^ÓRDENES DEL DT/);
      await tap(/^CAMBIAR$/); await check(/^ANULAR$/); await shot('pedido');
      await tap(/^ANULAR$/); await check(/^CAMBIAR$/);
      await tap(/^VOLVER$/); await step(3);
      if (await clock() !== before) throw new Error('El reloj avanzó en pausa');
      await tap(/^REANUDAR/); await step(12);
      const error = await page.evaluate(() => __E.ForceBreak());
      if (error) throw new Error(error);
      await step(25);
      await check(/^Tocá la pantalla para seguir/);
      if (await has(/^CALMADO/)) throw new Error('La charla tapó la salida de los jugadores');
      await shot('salida-al-descanso'); await step(110); await shot('descanso'); await check(/^CALMADO/);
      await report(); await check(/Sin gastar ventana/);
      await tap(/^CAMBIAR$/); await check(/^ANULAR$/); await shot('descanso-pedido');
      await tap(/^PLANTEL Y T/); await step(4); await shot('descanso-plantel');
      await tap(/^VOLVER/); await step(4); await check(/^CALMADO/);
      await report(); await check(/^ANULAR$/); await tap(/^VOLVER/); await tap(/^CALMADO/);
      await tap(/^REANUDAR/);
      for (let i = 0; i < 45 && !await has(/^CAMBIOS? EN/); i++) await step(5);
      await check(/^CAMBIOS? EN/); await shot('cambio');
    },
    // Los cambios durante el partido: la escena de la banda con su placa, entera y salteada con un toque; uno, varios juntos, los del rival y en el 3 contra 3. Después vuelven los botones.
    async cambios() {
      const go = async (what, team, count, whole) => {
        let names = 'no'; for (let i = 0; i < 60 && /^no/.test(names); i++) { await step(8); names = await page.evaluate(([t, n]) => __E.ForceChange(t, n), [team, count]); }
        if (/^no/.test(names)) throw new Error(what + ': ' + names); const last = names.split(',')[0].split(' ').pop().toUpperCase(); await step(20);
        const seen = (await labels()).map(l => l.t); if (!seen.some(t => /^CAMBIOS? EN/.test(t)) || !seen.some(t => t.startsWith('▲') && t.includes(last))) throw new Error(what + ': no se ve la placa de ' + names + ': ' + seen.join(' | ').slice(0, 300));
        if (seen.some(t => /^ESPRINT|^PRESIONAR/.test(t))) throw new Error(what + ': quedaron los botones a la vista');
        let s = 20; if (whole) { for (; s < 500 && await has(/^CAMBIOS? EN/); s += 10) { if (s % 20 === 0) await shot(what); await step(10); } } else { await shot(what); await page.evaluate(() => { const c = document.getElementById('c'); touch(c.width / 2, c.height / 2); }); await step(4); }
        if (await has(/^CAMBIOS? EN/)) throw new Error(what + ': no terminó'); await step(6); await shot(what + '-despues'); console.log(what, names, whole ? 'duró ' + (s / 30).toFixed(1) + ' s' : 'salteado');
        if (!(await labels()).some(l => /ESPRINT|PRESIONAR|PASE|TIRO/.test(l.t))) throw new Error(what + ': no volvieron los botones');
      };
      await step(5); await tap(/^PARTIDO AMISTOSO/); await tap(/^CONTINUAR/); await tap(/^JUGAR|^CONTINUAR|^EMPEZAR/); await kick();
      const no = await page.evaluate(() => __E.ForceMatch('Boca Juniors', 'River Plate', true)); if (no) throw new Error(no); await kick();
      await go('uno', 0, 1, true); await go('rival', 1, 2, true); await go('toque', 0, 1, false);
      // En el entretiempo el partido espera en el menú: los que entran se ven al volver, y nadie recupera toda la energía.
      const none = await page.evaluate(() => __E.ForceBreak()); if (none) throw new Error(none); await step(30);
      if (!await has(/^Tocá la pantalla para seguir/)) throw new Error('Falta la escena del entretiempo');
      await page.evaluate(() => touch(400, 200)); await step(4);
      if (!await has(/^CALMADO/)) throw new Error('El toque no abrió el descanso');
      await shot('descanso'); const fresh = await page.evaluate(() => __E.ForceChange(0, 2)); if (/^no/.test(fresh)) throw new Error('descanso: ' + fresh);
      await tap(/^PLANTEL Y T/); await step(6); await shot('descanso-plantel'); await tap(/^VOLVER/); await step(6); await tap(/^CALMADO/, false); await step(6); await shot('descanso-charla'); await tap(/^REANUDAR|^SEGUNDO|^JUGAR/, false);
      let on = false; for (let i = 0; i < 40 && !on; i++) { await step(5); on = await has(/^CAMBIOS? EN/); } if (!on) throw new Error('descanso: no se ven los que entran: ' + (await labels()).map(l => l.t).join(' | ').slice(0, 400)); for (let i = 0; i < 5; i++) { await step(15); await shot('segundo-tiempo'); } await step(200);
      await close(); await step(5); await tap(/^POTRERO 3 CONTRA 3/); await tap(/^CONTINUAR/); await tap(/^JUGAR|^CONTINUAR|^EMPEZAR/); await kick(); await go('tresvtres', 0, 1, true);
    },
    // El club del torneo se elige en la misma ficha que el de la carrera (D-301).
    async clubtorneo() {
      const all = async () => (await labels()).map(l => l.t).join(' | ');
      await tap(/^TORNEO/); await step(4); const first = await all(); if (!/CÓMO SE JUEGA/.test(first) || !/TITULAR/.test(first)) throw new Error('no es la ficha: ' + first.slice(0, 500)); if (/EXPECTATIVAS|Presupuesto|JUGARÁS EN/.test(first)) throw new Error('muestra cosas de la carrera');
      const club = async () => (await all()).match(/(\d+) \/ 30/)[1]; const at = await club(); await tap(/^>$/); await step(4); if (await club() === at) throw new Error('la flecha no cambia el club'); await shot('otro'); await tap(/^<$/); await step(4); if (await club() !== at) throw new Error('la flecha no vuelve'); await shot('elegido');
      await tap(/^EMPEZAR$/); await step(20); if (!(await has(/^GUARDAR$/))) throw new Error('no empezó'); await tap(/^GUARDAR$/); await step(6); await open(); await step(5); await tap(/^TORNEO/); await step(4); await shot('con-guardado'); await tap(/^CONTINUAR PARTIDA$/); await step(20); if (!(await has(/^GUARDAR$/))) throw new Error('no siguió'); console.log('torneo: se elige, empieza y se continúa');
    },
    // La pretemporada (D-322 a D-324): una invitación aceptada y otra rechazada, un amistoso arreglado que se juega en la cancha y se cobra, el torneo hasta el final y, al año siguiente, las vacaciones.
    async pretemporada() {
      const all = async () => (await labels()).map(l => l.t), text = async () => (await all()).join(' | '), need = async (re, what) => { if (!re.test(await text())) throw new Error(what + ': ' + (await text()).slice(0, 900)); };
      const plan = async () => { await tap(/^TEMPORADA$/); await step(4); await tap(/^PRETEMPORADA$/i); await step(4); };
      await tap(/^MODO CARRERA/); await tap(/^NUEVA CARRERA/); await tap(/^ELEGIR CLUB/); await tap(/^DIRIGIR ESTE CLUB/); await step(30); await tap(/^FIRMA US/); await tap(/^FIRMAR CONTRATO/); await step(20); await tap(/^ESCONDER LA GUÍA/, false); await step(4);
      await plan(); await need(/CÓMO LLEGAN AL DEBUT/, 'no se ve el plan'); await shot('plan'); await tap(/^Técnico$/); await step(4); await shot('elegir-trabajo'); await tap(/^Recuperación$/); await step(4); if (await has(/^DE ACUERDO/)) throw new Error('al tocar el plan no quedó confirmado');
      await tap(/^TORNEOS/); await step(4); await shot('torneos'); const offers = (await all()).filter(t => t === 'ACEPTAR').length; if (offers < 2) throw new Error('hay ' + offers + ' invitaciones');
      await tap(/^ACEPTAR$/); await step(4); await need(/ACEPTADO/, 'no aceptó'); const before = (await all()).filter(t => t === 'RECHAZAR').length; await tap(/^RECHAZAR$/); await step(4); if ((await all()).filter(t => t === 'RECHAZAR').length >= before) throw new Error('no rechazó'); await shot('aceptado');
      await tap(/^AMISTOSOS$/); await step(4); await shot('amistosos'); await tap(/^ARREGLAR AMISTOSO/); await step(4); await need(/Amistoso arreglado/, 'no se arregló'); await need(/CANCELAR/, 'no está en la lista'); await shot('arreglado');
      await tap(/^VOLVER$/); await step(4); await tap(/^CALENDARIO$/); await step(4); await shot('calendario'); await need(/Amistoso/, 'no está en el calendario'); await tap(/^CENTRAL$/); await step(6); await shot('central'); await tap(/^VER TODAS/); await step(6); await shot('noticias'); if (/(pre|news|matter)\.[a-z_]+/.test(await text())) throw new Error('hay claves sin traducir: ' + (await text()).match(/(pre|news|matter)\.[a-z_.]+/)[0]); await tap(/^CENTRAL$/); await step(4);
      let played = 0; // el primero se juega en la cancha; los del torneo también, ganando, hasta el título
      for (let i = 0; i < 400 && left() > 0 && played < 3; i++) {
        const now = await labels(), go = GO.find(re => now.some(l => re.test(l.t))), choice = now.some(l => l.t === 'RESOLVER') && now.filter(l => /^[1-3]$/.test(l.t)).pop();
        if (option('--ver')) console.log(now.map(l => l.t).join(' | ').slice(0, 300), '->', go);
        if (now.some(l => /^SALTAR|^Tocá la pantalla/.test(l.t))) { await shot('partido-' + played); await kick(); await shot('partido-' + played + '-juego');
          // El primero se deja a medias: al volver sigue en el mismo segundo (D-232).
          if (!played) { await play(300); const at = await close(); await tap(/^AHORA NO/); await step(5); await tap(/^MODO CARRERA/); await step(20); await tap(/^CONTINUAR/); await step(30); await resume(at, 'de verano', /^SEGUIR PARTIDO/); }
          await page.evaluate(() => __E.ForceTitle('')); played++; await step(400); await shot('partido-' + played + '-final'); continue; }
        if (choice) { await page.evaluate(([x, y]) => touch(x, y), [choice.x, choice.y]); await step(5); await tap(/^RESOLVER/); } else if (go) { if (/JUGAR/.test(String(go))) await shot('antes-' + played); await tap(go); } await step(20);
      }
      if (played < 3) throw new Error('solo se jugaron ' + played + ' partidos: ' + (await text()).slice(-600));
      for (let i = 0; i < 40 && !(await has(/^TEMPORADA$/)); i++) { const now = await labels(), go = GO.find(re => now.some(l => re.test(l.t))); if (go) await tap(go); await step(20); }
      await plan(); await tap(/^TORNEOS/); await step(4); await need(/¡CAMPEÓN!/, 'no figura el título'); await shot('campeon'); await tap(/^AMISTOSOS$/); await step(4); await shot('jugados'); await tap(/^VOLVER$/); await step(4); await tap(/^OFICINA$/); await step(4); await tap(/^FINANZAS Y ENTRADAS$/i); await step(4); await shot('finanzas');
      // A mitad de año y al terminar la temporada (D-327): en las vacaciones se puede llegar a seis semanas de trabajo, y cada receso trae sus propias invitaciones.
      const rest = async (opener, name) => {
        let there = false; for (let i = 0; i < 24 && !there && left() > 0; i++) { await tap(/^TEMPORADA$/); await tap(/^CALENDARIO/); await tap(/^SIMULAR$/); await tap(/^EMPEZAR/); await step(120); for (let k = 0; k < 6; k++) { if (!(await tap(/^ENTENDIDO$/, false))) await tap(/^CONTINUAR$|^CERRAR/, false); await step(4); } await plan(); there = await has(/^De vacaciones/) && (await all()).some(t => opener.test(t)); if (!there) await tap(/^VOLVER$/); await step(3); }
        if (!there) throw new Error('no llegaron las vacaciones: ' + name); await tap(/^PLAN$/, false); await step(4); await shot(name); for (let k = 0; k < 4 && !(await has(/^6 semanas de trabajo$/)); k++) { await tap(/^\+$/); await step(4); }
        await need(/6 semanas de trabajo/, name + ': no llega a seis semanas'); await shot(name + '-seis'); await tap(/^-$/); await step(4); await need(/5 semanas de trabajo/, name + ': no resta semanas'); await tap(/^TORNEOS/); await step(4); await shot(name + '-torneos'); if (!(await has(/^ACEPTAR$/))) throw new Error(name + ': sin invitaciones'); await tap(/^VOLVER$/); await step(4); };
      const safe = await page.evaluate(() => __E.ForceJob()); if (safe) throw new Error(safe); // un despido por malos resultados cortaba la prueba
      await rest(/^DEBUT\s+\d+\/0?7/, 'receso'); await rest(/^DEBUT\s+\d+\/0?1/, 'verano'); console.log('pretemporada:', offers, 'invitaciones,', played, 'partidos en la cancha, seis semanas a mitad de año y en el verano');
    },
    // El VAR (D-334): gol anulado, gol que vale, penal que no era, penal corregido y roja del monitor; con el césped gastado (D-335) y salteable con un toque.
    async var() {
      const info = async () => { const v = (await page.evaluate(() => __E.VarInfo())).split(' '); return { phase: v[0], said: v[1] === '1', count: +v[2], goals: [+v[3], +v[4]], scene: v[5] === '1' }; };
      const until = async (what, ok, frames = 1500) => { for (let i = 0; i < frames; i += 3) { const s = await info(); if (ok(s)) return s; if (i % 90 === 0 && s.phase !== 'Review') await tap(/^SALTAR|^Tocá la pantalla/, false); await step(3); } throw new Error('no llegó: ' + what + ' ' + JSON.stringify(await info())); };
      await step(5); await tap(/^PARTIDO AMISTOSO/); await shot('presentacion-a'); await tap(/^CONTINUAR/); await tap(/^JUGAR|^CONTINUAR|^EMPEZAR/); await step(60); await shot('presentacion'); await kick();
      await page.evaluate(() => __E.ForceWear(.75)); const no = await page.evaluate(() => __E.ForceMatch('Boca Juniors', 'River Plate', true)); if (no) throw new Error(no); await kick();
      await until('juego', s => s.phase === 'Playing', 3000); await step(60); await shot('cancha-gastada'); let seen = 0;
      for (const [kind, team] of [['anulado', 1], ['justo', 0], ['nohay', 1], ['adentro', 0], ['afuera', 0], ['roja', 0]]) {
        await until('juego', s => s.phase === 'Playing', 3000); await step(20); const before = await info();
        let bad = 'x'; for (let i = 0; i < 80 && bad; i++) { bad = await page.evaluate(([k, t]) => __E.ForceReview(k, t), [kind, team]); if (bad) await step(15); } if (bad) throw new Error(kind + ': ' + bad);
        await until(kind + ' revisión', s => s.phase === 'Review', 2400); await step(25); await shot('var-' + kind + '-1');
        if (!(await info()).scene) throw new Error(kind + ': no se ve la toma'); await step(50); await shot('var-' + kind + '-2');
        if (kind === 'afuera') { await page.evaluate(() => touch(420, 150)); await step(4); if (!(await info()).said) throw new Error('un toque no saltea la espera'); }
        const at = await until(kind + ' veredicto', s => s.said, 900); await step(25); await shot('var-' + kind + '-3'); seen++;
        if (kind === 'anulado' && at.goals[1] !== before.goals[1]) throw new Error('el gol anulado quedó en el marcador'); if (/var\.[a-z_]+/.test((await labels()).map(l => l.t).join(' '))) throw new Error('claves sin traducir');
        const after = await until(kind + ' sigue', s => s.phase !== 'Review', 900); await step(30); await shot('var-' + kind + '-4'); if (kind !== 'anulado' && kind !== 'justo' && kind !== 'roja' && after.count !== before.count + 1) throw new Error(kind + ': revisiones ' + after.count);
      }
      console.log('var:', seen, 'revisiones, goles', (await info()).goals.join('-'));
    },
    // La previa (D-333 a D-336) y el torneo de reserva (D-337): árbitro, cancha y viaje en una pantalla, elegir cómo viajar, resembrar y la tabla de la reserva.
    async previo() {
      const text = async () => (await labels()).map(l => l.t).join(' | '), need = async (re, what) => { if (!re.test(await text())) throw new Error(what + ': ' + (await text()).slice(0, 900)); };
      const keys = async () => { const t = await text(), bad = t.match(/\b(matchday|reserve|stadium|referee|news)\.[a-z_]+/); if (bad) throw new Error('sin traducir: ' + bad[0]); };
      const clear = async () => { for (let k = 0; k < 4; k++) for (const re of [/^ENTENDIDO$/, /^FIRMA US/, /^FIRMAR CONTRATO/, /^CONTINUAR$/, /^CERRAR$/]) { await tap(re, false); await step(2); } await tap(/^CENTRAL$/, false); await step(4); for (let k = 0; k < 3; k++) { await tap(/^CONTINUAR$/, false); await step(4); } };
      const week = async (less = 6) => { await tap(/^TEMPORADA$/); await step(6); await tap(/^CALENDARIO/); await step(6); await tap(/^SIMULAR$/); for (let i = 0; i < Math.abs(less); i++) await tap(less > 0 ? /^-$/ : /^\+$/, false); await tap(/^EMPEZAR/); await step(60); await tap(/^CERRAR/, false); await step(20); await clear(); };
      const league = async name => { await tap(/^PLANTILLA$/); await step(4); await tap(/^RESERVA Y CANTERA$/i); await step(4); await tap(/^TORNEO$/); await step(4); await keys(); await shot(name); await tap(/^RESERVA$/); await step(4); await shot(name + '-plantel'); await tap(/^CENTRAL$/); await step(4); };
      await tap(/^MODO CARRERA/); await tap(/^NUEVA CARRERA/); await tap(/^ELEGIR CLUB/); await tap(/^DIRIGIR ESTE CLUB/); await step(30); await tap(/^FIRMA US/); await tap(/^FIRMAR CONTRATO/); await step(20); await tap(/^ESCONDER LA GUÍA/, false); await step(4); await tap(/^CENTRAL$/); await step(4); await shot('central');
      await tap(/^LA PREVIA$/); await step(4); await need(/EL ÁRBITRO.*LA CANCHA.*EL VIAJE/, 'no está la previa'); await keys(); await shot('primera'); await tap(/^VOLVER$/); await step(4); if (!(await has(/^LA PREVIA$/))) throw new Error('VOLVER no lleva a la central'); await league('torneo-vacio'); await week(3); // las semanas dejan de caer justo el día del partido
      let trips = 0, high = false, worn = false, homes = 0; const late = option('--altura'); // con --altura salta a la segunda temporada, la primera con copas continentales
      if (late) { for (let i = 0; i < 4; i++) await week(-8); await week(-4); await week(45); } // la cantidad de días queda guardada entre una simulación y la otra
      for (let i = 0; i < 30 && left() > 0 && !(late ? high : trips && worn && homes && i > 8); i++) {
        await week(); if (!(await tap(/^LA PREVIA$/, false))) continue; await step(4); const now = (await text()).replace(/Listo: [^|]*/g, ''); await keys(); // «Listo: CHÁRTER.» queda al pie y no es una opción
        if (/VIAJAR ANTES|CHÁRTER/.test(now)) {
          const up = /de altura/.test(now); if (!trips || up && !high) { await shot(up ? 'altura' : 'viaje'); await tap(up ? /VIAJAR ANTES/ : /CHÁRTER/); await step(4); await need(/ya viajó|✓ (VIAJAR ANTES|CHÁRTER)/, 'no quedó elegido'); await shot((up ? 'altura' : 'viaje') + '-elegido'); } trips++; high = high || up;
        } else if (/IR AL ESTADIO/.test(now)) {
          if (!homes++) { await shot('local'); await page.evaluate(() => __E.ForcePitch(.62)); await tap(/^VOLVER$/); await step(4); await tap(/^LA PREVIA$/); await step(4); }
          if (/resembrarla/.test(await text()) && !worn) { worn = true; await shot('gastada'); await tap(/^IR AL ESTADIO$/); await step(6); await shot('estadio'); await tap(/^RESEMBRAR/); await step(4); await need(/Resiembra: faltan/, 'no empezó la resiembra'); await shot('resiembra'); }
        }
        await tap(/^CENTRAL$/); await step(4); if (i === 8) await league('torneo');
      }
      await league('torneo-final'); console.log('previa:', trips, 'viajes', high ? '(con altura)' : '(sin altura)', homes, 'de local', worn ? 'y una resiembra' : 'sin resembrar'); if (!trips || !homes) throw new Error('faltaron viajes o partidos de local');
    },
    // Las estadísticas de los jugadores (D-325): se llega desde la central y desde PLANTILLA; cada solapa trae sus números, se ordena tocando un título, y la temporada que terminó queda para ver.
    async estadisticas() {
      const all = async () => (await labels()).map(l => l.t), text = async () => (await all()).join(' | '), need = async (re, what) => { if (!re.test(await text())) throw new Error(what + ': ' + (await text()).slice(0, 900)); };
      const top = async col => { const now = await labels(), head = now.find(l => l.t === col); if (!head) throw new Error('no está la columna ' + col); return now.filter(l => Math.abs(l.x - head.x) < 8 && l.y < head.y && /^([\d.,]+%?|—)$/.test(l.t)).sort((a, b) => Math.abs(a.y - head.y) - Math.abs(b.y - head.y)).map(l => l.t === '—' ? -1 : parseFloat(l.t.replace(/\./g, '').replace(',', '.'))); };
      const falls = async (col, least) => { const v = await top(col); if (v.length < least || v.some((n, i) => i && n > v[i - 1])) throw new Error(col + ' no quedó ordenada: ' + v.join(' ')); return v; };
      await tap(/^MODO CARRERA/); await tap(/^NUEVA CARRERA/); await tap(/^ELEGIR CLUB/); await tap(/^DIRIGIR ESTE CLUB/); await step(30); await tap(/^FIRMA US/); await tap(/^FIRMAR CONTRATO/); await step(20); await tap(/^ESCONDER LA GUÍA/, false); await step(4); await tap(/^CENTRAL$/); await step(4);
      await tap(/^ESTADÍSTICAS$/); await step(4); await need(/Todavía no hay partidos jugados/, 'no explica que todavía no hay números'); await shot('vacia'); await tap(/^VOLVER$/); await step(4); if (!(await has(/^TABLA COMPLETA$/))) throw new Error('VOLVER no lleva a la central');
      await go(150); await shot('central'); await tap(/^PLANTILLA$/); await step(4); await shot('plantilla'); await tap(/^ESTADÍSTICAS$/i); await step(4); await shot('general'); await need(/PJ.*MIN.*GOL.*NOTA/, 'no están los números generales');
      await tap(/^GOL$/); await step(4); const goals = await falls('GOL', 12); if (!(goals[0] > 0)) throw new Error('nadie hizo goles'); await shot('goles');
      await tap(/^ATAQUE$/); await step(4); await shot('ataque'); await falls('GOL', 12); await tap(/^REM$/); await step(4); const shots = await falls('REM', 12);
      await tap(/^DEFENSA$/); await step(4); await shot('defensa'); await falls('REC', 12); await tap(/^QUI$/); await step(4); const tackles = await falls('QUI', 12); await tap(/^CORT$/); await step(4); const cuts = await falls('CORT', 12); await tap(/^QUI$/); await step(4); await shot('quites');
      await tap(/^ARQUEROS$/); await step(4); await shot('arqueros'); const saves = await falls('ATAJ', 1); if (!(shots[0] > 5 && tackles[0] > 5 && cuts[0] > 2 && saves[0] > 5)) throw new Error('números muy bajos: ' + [shots[0], tackles[0], cuts[0], saves[0]].join(' '));
      await tap(/^EQUIPO$/); await step(4); await shot('equipo'); await need(/LOS PRIMEROS DEL PLANTEL.*Goles/, 'no están los primeros del plantel');
      await tap(/^ATAQUE$/); await step(4); await tap(/^VIENDO: MI PLANTEL$/); await step(4); await need(/Página 1\/[1-9]\d/, 'la liga no tiene varias páginas'); await shot('liga'); await tap(/^>$/, false); await step(4);
      await tap(/^DEFENSA$/); await step(4); const first = (await labels()).find(l => /^\s{3,}\S/.test(l.t)); await page.evaluate(([x, y]) => touch(x, y), [first.x, first.y]); await step(4); await shot('hoja-liga'); await need(/VOLVER A LA TABLA.*Puesto/, 'no abre la hoja del jugador');
      const name = (await all())[0]; await tap(/^FICHA$/i); await step(6); await shot('ficha'); await key('Escape'); await step(4); await need(/VOLVER A LA TABLA/, 'atrás desde la ficha no vuelve a la hoja'); await key('Escape'); await step(4); await need(/ARQUEROS/, 'atrás desde la hoja no vuelve a la tabla');
      await tap(/^VIENDO: TODA LA LIGA$/); await step(4); await tap(/^GENERAL$/); await step(4); if (/stats\.[a-z_]+/i.test(await text())) throw new Error('hay claves sin traducir');
      // Termina la temporada: los números de la que pasó siguen ahí.
      const clear = async () => { await tap(/^CENTRAL$/, false); await step(6); for (let k = 0; k < 4; k++) for (const re of [/^ENTENDIDO$/, /^FIRMA US/, /^FIRMAR CONTRATO/, /^CONTINUAR$/, /^CERRAR$/]) { await tap(re, false); await step(4); } await tap(/^CENTRAL$/, false); await step(4); };
      for (let i = 0; i < 12 && left() > 0 && !/MEJOR FICHAJE/.test(await text()); i++) { await clear(); await tap(/^TEMPORADA$/); await tap(/^CALENDARIO/); await tap(/^SIMULAR$/); await tap(/^EMPEZAR/); await step(190); await tap(/^CERRAR/, false); await step(20); }
      await need(/MEJOR FICHAJE/, 'no terminó la temporada'); await tap(/^CONTINUAR$/); await step(6); await clear();
      await shot('central-enero'); await tap(/^ESTADÍSTICAS$/); await step(6); await shot('temporada-anterior'); await need(/2026.*Página 1/, 'en enero no muestra la temporada que terminó'); await tap(/^>$/, false); await step(4); await need(/2027.*Todavía no hay partidos jugados/, 'la temporada nueva no empieza de cero'); await tap(/^<$/); await step(4); await need(/2026/, 'no vuelve a la temporada anterior');
      // Con la nueva empezada, la hoja de un jugador muestra lo que hizo el año pasado.
      await clear(); await tap(/^TEMPORADA$/); await tap(/^CALENDARIO/); await tap(/^SIMULAR$/); for (let i = 0; i < 9; i++) await tap(/^\+$/); await tap(/^EMPEZAR/); await step(190); await tap(/^CERRAR/, false); await step(20); await clear();
      await tap(/^ESTADÍSTICAS$/); await step(6); await need(/2027.*VIENDO: MI PLANTEL.*Página/, 'no abre la temporada que se juega'); await tap(/^MIN$/); await step(4); let past = false; // el que no jugó acá el año pasado lo dice; entre los que más juegan, alguno viene de antes
      for (let row = 1; row <= 6 && !past; row++) {
        const now = await labels(), num = now.find(l => l.t === String(row) && now.some(n => n.t === '#' && Math.abs(n.x - l.x) < 8)), who = now.find(l => Math.abs(l.y - num.y) < 3 && l.x > num.x && /[a-záéíóúñ]{2}/.test(l.t));
        await page.evaluate(([x, y]) => touch(x, y), [who.x, who.y]); await step(4); past = /TEMPORADAS ANTERIORES EN EL CLUB.*2026/.test(await text()); if (past) { await shot('hoja'); break; }
        await need(/TEMPORADAS ANTERIORES EN EL CLUB.*Es su primera temporada/, 'la hoja no dice que no hay temporadas anteriores'); await tap(/^VOLVER A LA TABLA$/); await step(4);
      }
      if (!past) throw new Error('ninguna hoja muestra la temporada anterior');
      // En un torneo suelto también están.
      await open(); await step(5); await tap(/^TORNEO/); await tap(/^EMPEZAR/); await step(20); await clear(); await tap(/^ESTADÍSTICAS$/); await step(4); await need(/Todavía no hay partidos jugados/, 'no están en el torneo'); await shot('torneo');
      console.log('estadísticas: goleador', goals[0], '· remates', shots[0], '· quites', tackles[0], '· cortes', cuts[0], '· atajadas', saves[0]);
    },
    // Las ligas de otros países (D-314 a D-316): se eligen en el amistoso y en el torneo, se juegan solas en la carrera, y a sus figuras no se las convence así nomás.
    async ligas() {
      const all = async () => (await labels()).map(l => l.t), text = async () => (await all()).join(' | '), timed = [], quick = async (name, re) => { const t = Date.now(); await tap(re); timed.push(name + ' ' + (Date.now() - t)); await step(4); };
      await quick('amistoso', /^PARTIDO AMISTOSO/); await shot('amistoso'); await quick('ligas', /^ARGENTINA · PRIMERA$/); await shot('amistoso-ligas');
      for (const t of ['BRASIL', 'URUGUAY', 'ESPAÑA', 'INGLATERRA', 'ITALIA']) if (!(await has(new RegExp('^' + t + '$')))) throw new Error('falta ' + t + ' en: ' + (await text()).slice(0, 600));
      await quick('españa', /^ESPAÑA$/); await shot('amistoso-espana'); if (!/ · {2}20/.test(await text())) throw new Error('no son 20 clubes: ' + (await text()).slice(0, 600)); await tap(/^REAL MADRID$/i); await step(4); await shot('amistoso-elegido');
      await tap(/^CONTINUAR/); await tap(/^JUGAR|^CONTINUAR|^EMPEZAR/); await step(60); if (!/REAL MADRID/i.test(await text())) throw new Error('no juega el elegido: ' + (await text()).slice(0, 600)); await shot('amistoso-presentacion'); await kick(); await shot('amistoso-partido');
      await open(); await step(5); await tap(/^AHORA NO/, false); await step(3); await tap(/^PARTIDO AMISTOSO/); await step(4); if (!(await has(/^ESPAÑA$/))) throw new Error('no recuerda el club elegido: ' + (await text()).slice(0, 600)); await key('Escape'); await step(5);
      await tap(/^TORNEO/); await step(4); await quick('liga del torneo', /^LIGA: /); await shot('torneo-ligas'); await quick('inglaterra', /^INGLATERRA$/); await shot('torneo-inglaterra'); if (!/20 clubes, todos contra todos/.test(await text())) throw new Error('no dice cómo se juega: ' + (await text()).slice(0, 600));
      await quick('empezar', /^EMPEZAR$/); await step(20); await shot('torneo-empezado'); if (!(await has(/^GUARDAR$/))) throw new Error('no empezó: ' + (await text()).slice(0, 600)); await open(); await step(5);
      await tap(/^MODO CARRERA/); await tap(/^NUEVA CARRERA/); await tap(/^ELEGIR CLUB/); await quick('dirigir', /^DIRIGIR ESTE CLUB/); await step(30); await tap(/^FIRMA US/); await tap(/^FIRMAR CONTRATO/); await step(20); for (let i = 0; i < 4 && await tap(/^(CONTINUAR|SEGUIR|SIGUIENTE|CERRAR)$/, false); i++) await step(6);
      const world = async () => { await tap(/^TEMPORADA$/); await step(4); await quick('ligas del mundo', /^LIGAS Y ASCENSO/i); if (!(await has(/^NACIONAL B$/))) throw new Error('no está el Nacional B: ' + (await text()).slice(0, 600)); }; await world(); await shot('mundo-inicio'); await key('Escape'); await step(4); await go(120); await world(); await shot('mundo-tabla');
      for (const [view, name] of [[/^GOLEADORES$/, 'goleadores'], [/^FECHAS$/, 'fechas'], [/^CAMPEONES$/, 'campeones'], [/^TABLA$/, 'tabla']]) { await quick(name, view); await shot('mundo-' + name); }
      if (!/PRIMERA ZONA|ZONA [AB]|Reducido|reducido/i.test(await text())) throw new Error('el Nacional B sin zonas ni reducido: ' + (await text()).slice(0, 900));
      await quick('brasil', /^BRASIL$/); await shot('mundo-brasil'); await quick('nacional', /^NACIONAL B$/); await shot('mundo-nacional'); await quick('italia', /^ITALIA$/); await shot('mundo-italia'); await quick('inter', /^Inter$/); await shot('mercado-inter'); const star = (await all()).find(t => /^\S+ \S+ {2}[A-Z]{3}$/.test(t)); if (star) { await tap(new RegExp('^' + star)); await step(4); await shot('mercado-figura'); await tap(/^OFERTAR$/, false); await step(4); await shot('no-quiere-venir'); if (!/no acepta venir|no quiere venir|nivel/i.test(await text())) console.log('sin aviso: ' + (await text()).slice(0, 900)); }
      console.log('cada toque (ms):', timed.join(' · '));
    },
    // Un torneo de verdad, ganando todos los partidos: la fiesta tiene que salir en el que da el título, y en ningún otro.
    async titulo() {
      await tap(/^TORNEO/); await tap(/^EMPEZAR/); await step(20); let games = 0, title = null;
      for (let i = 0; left() > 0 && !title; i++) {
        const all = await labels(), go = GO.find(re => all.some(l => re.test(l.t)));
        if (option('--ver')) console.log(all.map(l => l.t).join(' | ').slice(0, 300), '->', go);
        if (!all.some(l => /^SALTAR|^Tocá la pantalla/.test(l.t))) { if (go) await tap(go); await step(10); continue; }
        await kick(); await page.evaluate(() => __E.ForceTitle('')); games++;
        for (let k = 0; k < 40 && !title; k++) { await step(15); const now = (await labels()).map(l => l.t); if (now.some(t => /para saltar la fiesta/.test(t))) title = 'campeón'; if (now.some(t => GO.some(re => re.test(t)))) break; }
      }
      if (!title) throw new Error('no hubo fiesta en ' + games + ' partidos'); await step(300); await shot('titulo'); console.log('campeón en el partido', games, (await labels()).map(l => l.t).join(' | ').slice(0, 200));
    },
    // Toca los textos pedidos, en orden (separados por «>»), y muestra lo que quedó a la vista.
    // Toca los textos en orden; además: @nombre saca una foto, *n deja pasar n cuadros #x,y toca un punto de la pantalla (de 1920 × 1080), ?texto lo toca sólo si está y ~ resuelve con la primera opción el suceso que se haya abierto.
    async guion() {
      for (const t of (option('--toques') || '').split('>').filter(Boolean)) {
        if (t[0] === '@') { await step(3); await shot(t.slice(1)); } else if (t[0] === '*') await step(+t.slice(1));
        else if (t[0] === '#') { const [x, y] = t.slice(1).split(',').map(Number); await page.evaluate(([x, y]) => { const c = document.getElementById('c'); touch(c.width / 2 + (x - 960) * c.height / 1080, y * c.height / 1080); }, [x, y]); await step(10); }
        else if (t === '~') { if (await has(/^RESOLVER$/)) { await page.evaluate(() => touch(innerWidth / 2 - 480 * innerHeight / 1080, innerHeight * .648)); await step(5); await tap(/^RESOLVER$/); await step(10); } }
        else if (t[0] === '?') { await tap(new RegExp(t.slice(1)), false); await step(4); } else { await tap(new RegExp(t)); await step(4); }
      }
      await step(20); await shot('guion'); console.log((await labels()).map(l => l.t).join(' | ')); },
    // La tabla completa: todos los clubes de Primera a la vista a la vez, con todas las columnas y sin nombres cortados.
    async tabla() {
      await tap(/^MODO CARRERA/); await tap(/^NUEVA CARRERA/); await tap(/^ELEGIR CLUB/); await tap(/^DIRIGIR ESTE CLUB/); await step(30); await tap(/^FIRMA US/); await tap(/^FIRMAR CONTRATO/); await step(20);
      const texts = async () => (await labels()).map(l => l.t);
      await go(44); await tap(/^CENTRAL$/); await step(6); await tap(/^ESCONDER LA GUÍA$/, false); await step(4); await tap(/^TABLA COMPLETA$/); await step(6);
      for (const [tab, columns] of [['TORNEO', 'PTS PJ PG PE PP GF GC DG'], ['ANUAL', 'PTS PJ PG PE PP GF GC DG'], ['PROMEDIOS', 'PTS PJ PROM']]) {
        await tap(new RegExp('^' + tab + '$')); await step(4); await shot(tab.toLowerCase()); const all = await texts(), place = i => all.some((t, k) => t === String(i) && /[a-zà-ú]{3}/.test(all[k + 1] || '')); let clubs = 0; while (place(clubs + 1)) clubs++; // un puesto es un número con un club al lado: los goles no cuentan
        if (tab === 'TORNEO') { const zone = clubs; clubs = 0; for (let k = 0; k + 1 < all.length; k++) if (/^\d+$/.test(all[k]) && +all[k] >= 1 && +all[k] <= zone && /[a-zà-ú]{3}/.test(all[k + 1])) clubs++; } // dos zonas, cada una con sus puestos (D-358)
        if (clubs < 20) throw new Error(tab + ': solo ' + clubs + ' clubes'); if (all.some(t => t.includes('…'))) throw new Error(tab + ': hay nombres cortados: ' + all.filter(t => t.includes('…')).join(', '));
        for (const c of columns.split(' ')) if (all.filter(t => t === c).length !== 2) throw new Error(tab + ': falta la columna ' + c); console.log(tab + ':', clubs, 'clubes a la vista');
      }
      await tap(/^GOLEADORES$/); await step(4); await shot('goleadores'); if (!await has(/^MÁXIMOS ASISTIDORES$/)) throw new Error('no están los asistidores'); await tap(/^VOLVER$/); await step(4); if (!await has(/^TABLA COMPLETA$/)) throw new Error('VOLVER no vuelve a la Central');
    },
    // Las obras del club en un solo lugar: se empiezan dos del estadio, dos instalaciones y un proyecto, cada uno en su pantalla, y se ven las cinco juntas mientras pasan los días (D-272).
    // Pateadores (D-276): se eligen en la Formación de la carrera, en el panel del DT y tocando el cartel mientras la pelota espera.
    async pateadores() {
      const all = async () => (await labels()).map(l => l.t), text = async re => (await all()).find(t => re.test(t)) || '';
      await tap(/^MODO CARRERA/); await tap(/^NUEVA CARRERA/); await tap(/^ELEGIR CLUB/); await tap(/^DIRIGIR ESTE CLUB/); await step(30); await tap(/^FIRMA US/); await tap(/^FIRMAR CONTRATO/); await step(20); await tap(/^ESCONDER LA GUÍA/, false);
      await tap(/^PLANTILLA$/); await step(6); await tap(/^ONCE INICIAL/); await step(6); await tap(/^PELOTA PARADA$/); await step(6); await shot('penales');
      const rows = async (name = /[a-zé] [A-ZÁÉÍÓÚÑ]/) => { const l = await labels(), num = l.filter(x => /^\d+$/.test(x.t)), at = n => { const k = num.filter(x => x.t === String(n)).map(x => l.filter(y => Math.abs(y.y - x.y) < 4 && y.x > x.x && name.test(y.t))[0]).filter(Boolean)[0]; return k; }; return [1, 2, 3, 4, 5, 6].map(at); };
      for (const duty of [/^TIROS LIBRES$/, /^CÓRNERS$/]) {
        await tap(duty); await step(4); const before = await rows(); if (!before[4]) throw new Error('no se ve la lista: ' + (await all()).join(' | ').slice(0, 900));
        await page.evaluate(([x, y]) => touch(x, y), [before[4].x, before[4].y]); await step(4); await tap(/^PRIMERO$/); await step(4); const after = await rows();
        console.log(String(duty), before.map(r => r && r.t).join(', '), '→', after.map(r => r && r.t).join(', ')); if (after[0].t !== before[4].t || after[1].t !== before[0].t) throw new Error('no quedó primero'); await shot('lista');
      }
      await open(); await step(5); await tap(/^PARTIDO AMISTOSO/); await tap(/^CONTINUAR/); await tap(/^JUGAR|^CONTINUAR|^EMPEZAR/); await kick();
      const no = await page.evaluate(() => __E.ForceMatch('Boca Juniors', 'River Plate', true)); if (no) throw new Error(no); await kick();
      const force = async kind => { let bad = 'x'; for (let i = 0; i < 80 && bad; i++) { bad = await page.evaluate(k => __E.ForceSetPiece(k, 0), kind); if (bad) { if (i % 6 === 5) await page.evaluate(() => touch(400, 200)); await step(15); } } if (bad) throw new Error(kind + ': ' + bad); };
      for (const kind of ['corner', 'falta', 'lejos', 'penal']) {
        await step(30); await force(kind); let who = ''; for (let i = 0; i < 60 && !who; i++) { await step(6); who = await text(/^PATEA: /); }
        if (kind === 'lejos') { if (who) throw new Error('en una falta lejana no se elige'); await shot(kind); continue; } if (!who) throw new Error(kind + ': no se ve quién patea: ' + (await all()).join(' | ').slice(0, 400)); await step(10); await shot(kind);
        await tap(/^PATEA: /); await step(3); const next = await text(/^PATEA: /); console.log(kind, who, '→', next); if (!next || next === who) throw new Error(kind + ': no cambió el pateador'); await step(20); await shot(kind + '-cambiado');
        if (kind !== 'penal') { await page.waitForTimeout(400); /* recién cambiados los botones, 0,2 s de reloj no aceptan toques: la prueba juega más rápido que el reloj */ await tap(/^PASE$/); await step(60); if (await text(/^PATEA: /)) throw new Error(kind + ': no pateó'); }
      }
      // En el partido es la misma hoja (D-301): se elige en la misma lista, con las mismas letras y en el mismo lugar.
      await tap(/^II$/); await step(10); await tap(/^PLANTEL Y T/); await step(10); await tap(/^PELOTA PARADA$/); await step(4); await page.waitForTimeout(260); await tap(/^CÓRNERS$/); await step(4); const surname = /^[A-ZÁÉÍÓÚÑ].*[a-zñé]{3}/, before = await rows(surname);
      await page.evaluate(([x, y]) => touch(x, y), [before[4].x, before[4].y]); await step(4); await shot('dt'); await tap(/^PRIMERO$/); await step(4); const after = await rows(surname); await shot('dt-elegido');
      if (after[0].t !== before[4].t || !(await text(/^Orden de pateadores guardado/))) throw new Error('el panel no lo cambió: ' + (await all()).join(' | ').slice(0, 600)); console.log('panel del DT:', after[0].t, 'patea los córners');
    },
    async obras() {
      const all = async () => (await labels()).map(l => l.t).join(' | '), open = async () => { await tap(/^OFICINA$/); await step(4); await tap(/^OBRAS EN MARCHA$/i); await step(4); };
      await tap(/^MODO CARRERA/); await tap(/^NUEVA CARRERA/); await tap(/^ELEGIR CLUB/); await tap(/^DIRIGIR ESTE CLUB/); await step(30); await tap(/^FIRMA US/); await tap(/^FIRMAR CONTRATO/); await step(20);
      await open(); if (!/No hay obras en marcha/.test(await all())) throw new Error('sin obras no lo dice: ' + (await all()).slice(0, 500)); await shot('vacia');
      const no = await page.evaluate(() => __E.ForceCash(400000)); if (no) throw new Error(no);
      await tap(/^REMODELAR ESTADIO$/); await step(4); await tap(/^TIENDA$/); await step(2); if (!/todavía no tiene tienda/.test(await all())) throw new Error('no invita a abrir la tienda: ' + (await all()).slice(0, 900)); await tap(/^TRIBUNAS$/); await step(2); await shot('mapa'); for (const side of [/^CABECERA IZQUIERDA$/, /^LATERAL DE ENFRENTE$/, /^LATERAL DE ENFRENTE$/]) await tap(side); await step(2); if (!/3 obras, /.test(await all())) throw new Error('el mapa no suma las bandejas: ' + (await all()).slice(0, 900)); await shot('mapa-plan'); await tap(/^TIENDA$/); await step(2); await tap(/^NIVEL 1$/); await step(2); await shot('tienda'); await tap(/^EQUIPAMIENTO$/); await tap(/^NIVEL 2$/); await step(2); await tap(/^CONTRATAR OBRA$/); await step(4); await shot('estadio'); await tap(/^VER OBRAS$/); await step(4);
      await open(); await tap(/^REMODELAR ESTADIO$/); await step(4); await tap(/^TRIBUNAS/); await step(3); if (!/en obra/.test(await all())) throw new Error('el mapa no muestra la obra: ' + (await all()).slice(0, 900)); await shot('mapa-en-obra'); await tap(/^VER OBRAS$/); await step(4);
      await tap(/^AMPLIAR INSTALACIONES$/); await step(4); for (const i of [0, 1]) { const b = (await labels()).filter(l => /^AMPLIAR US/.test(l.t))[i]; await page.evaluate(([x, y]) => touch(x, y), [b.x, b.y]); await step(4); }
      await open(); await tap(/^PROYECTOS$/); await step(4); const start = (await labels()).filter(l => l.t === 'EMPEZAR')[3]; await page.evaluate(([x, y]) => touch(x, y), [start.x, start.y]); await step(4); await shot('proyectos'); await tap(/^VER OBRAS$/); await step(4); await shot('empezadas');
      const ends = async () => (await labels()).filter(l => /^Termina el /.test(l.t)).length; if (await ends() !== 6) throw new Error('no están las seis obras: ' + (await all()).slice(0, 900));
      await go(65); await open(); await shot('avanzadas'); const now = await all(); if (!/TERMINADAS/.test(now) || !/Obra terminada/.test(now)) throw new Error('no muestra lo que terminó: ' + now.slice(0, 900));
      if ((now.match(/\| ([1-9]\d?) % /g) || now.match(/[1-9]\d?%/g) || []).length < 3) throw new Error('las obras no avanzan: ' + now.slice(0, 900)); await tap(/^VOLVER$/); await step(3); if (!/Estadio y obras|Presupuesto|Finanzas/i.test(await all())) throw new Error('VOLVER no vuelve al menú de oficina: ' + (await all()).slice(0, 500));
      // La tienda terminó: vende todos los meses, se ve en el resumen de finanzas y desde ahí se mejora (D-353).
      await tap(/^Finanzas y entradas$/i); await step(4); await tap(/^RESUMEN$/); await step(4); if (!/Merchandising {3}US\$[1-9]/.test(await all())) throw new Error('la tienda no vende: ' + (await all()).slice(0, 900)); await shot('finanzas'); await tap(/^MEJORAR TIENDA$/); await step(4); if (!/Hoy la tienda vende US\$/.test(await all())) throw new Error('no lleva a la tienda: ' + (await all()).slice(0, 900)); await shot('tienda-hecha');
      const bad = await page.evaluate(() => __E.ForceWorks()); if (bad) throw new Error(bad); await go(8); await open(); await shot('tribunas-listas'); if (!/Tribunas nuevas listas/.test(await all())) throw new Error('no avisa que terminaron las tribunas: ' + (await all()).slice(0, 900)); await tap(/^REMODELAR ESTADIO$/); await step(4); await tap(/^TRIBUNAS/); await step(3); if (!/4 bandejas/.test(await all()) || !/sumados: 2/.test(await all())) throw new Error('el mapa no muestra lo construido: ' + (await all()).slice(0, 900)); await shot('mapa-listo');
      console.log('obras: seis juntas (con la tienda), avanzan y al terminar pasan a la lista de terminadas');
    },
    // Los pases fuera de fecha: en marzo se acuerda una venta, el jugador se queda y se va recién con el libro abierto. Y el dorsal: se elige en la grilla y solo cambian dos.
    async pases() {
      const all = async () => (await labels()).map(l => l.t).join(' | ');
      await tap(/^MODO CARRERA/); await tap(/^NUEVA CARRERA/); await tap(/^ELEGIR CLUB/); await tap(/^DIRIGIR ESTE CLUB/); await step(30); await tap(/^FIRMA US/); await tap(/^FIRMAR CONTRATO/); await step(20);
      const numbers = async () => new Map((await labels()).map(l => /^(\d+)  (\D+)$/.exec(l.t)).filter(Boolean).map(m => [m[2], +m[1]]));
      await tap(/^PLANTILLA$/); await tap(/^PLANTEL/); await step(4); const before = await numbers(); await tap(/^DORSAL/); await step(3); await shot('dorsal'); await tap(/^2$/); await step(3); const note = await all(); await shot('dorsal-ocupado');
      if (!/El 2 lo lleva/.test(note)) throw new Error('la grilla no dice quién lleva el número'); await tap(/^PONERLE EL 2/); await step(4); const after = await numbers(), moved = [...before].filter(([who, n]) => after.has(who) && after.get(who) !== n);
      if (moved.length < 1 || moved.length > 2) throw new Error('cambiaron ' + moved.length + ' dorsales: ' + JSON.stringify(moved)); await shot('dorsal-listo');
      const list = async () => { await tap(/^TRASPASOS$/); await step(3); if (await has(/^TRANSFERIBLES Y/)) await tap(/^TRANSFERIBLES Y/); await step(3); };
      await list(); const mine = (await labels()).map(l => l.t).filter(t => /^\S+ \S+$/.test(t) && /[a-zé]$/.test(t) && !/^Elegí/.test(t)).slice(0, 6); for (const who of mine) { await tap(new RegExp('^' + who + '$')); await step(2); await tap(/^EN VENTA: NO/); await step(2); }
      await go(58); await list(); if (!/Libro cerrado: abre el 01\/07/.test(await all())) throw new Error('en marzo el libro tenía que estar cerrado: ' + (await all()).slice(0, 300));
      await tap(/^OFERTAS/); await step(3); const names = (await labels()).map(l => l.t), sold = mine.find(who => names.includes(who)); if (!sold) throw new Error('no llegó ninguna oferta fuera de fecha: ' + names.join(' | ').slice(0, 400));
      let shared = false; for (const who of mine.filter(w => names.includes(w))) { await tap(new RegExp('^' + who + '$')); await step(3); if (!(await tap(/^VENTA FUTURA: NADA$/, false))) continue; /* solo entre clubes de la liga: de uno que se va afuera no se conserva nada */ await step(3); await shot('venta-futura'); for (let i = 0; i < 3; i++) await tap(/^VENTA FUTURA/); shared = await has(/^VENTA FUTURA: NADA$/); break; } if (!shared) throw new Error('ninguna oferta deja pedir parte de la venta futura');
      await tap(new RegExp('^' + sold + '$')); await step(3); await shot('oferta'); if (!(await has(/te dan \d+ % (más|menos)/))) throw new Error('la oferta no dice cuánto pagan frente al valor');
      await tap(/^PEDIR MÁS$/); await step(3); await shot('pedir'); if (!(await has(/^Suena razonable$/))) throw new Error('no avisa cómo cae el pedido'); await tap(/^ENVIAR PEDIDO$/); await step(3); await shot('respuesta');
      if (!/Aceptan!|suben a|Suben a|No suben más/.test(await all())) throw new Error('el club no respondió: ' + (await all()).slice(0, 500)); if (await has(/^DEJARLO ASÍ$/)) { await tap(/^DEJARLO ASÍ$/); await step(3); } await tap(/^ACEPTAR/); await step(3); if (!/Acordado: se hace el 01\/07/.test(await all())) throw new Error('no quedó acordado: ' + (await all()).slice(-700));
      await tap(/^ACORDADOS/); await step(3); await tap(new RegExp('^' + sold + '$')); await step(3); await shot('acordado'); await step(110); const news = (await labels()).find(l => /^NUEVAS? NOTIFICACI/.test(l.t)), tab = (await labels()).find(l => /^TRANSFERIBLES/.test(l.t)); if (news && news.y > tab.y / 2) throw new Error('el aviso de noticias tapa las solapas'); if (news) await shot('aviso'); await tap(/^TRANSFERIBLES/); await step(3); if (!(await has(new RegExp('^' + sold + '$')))) throw new Error('se fue antes de tiempo');
      await go(128); await list(); for (let i = 0; i < 5 && !/Libro ABIERTO/.test(await all()); i++) { await tap(/^TEMPORADA$/); await tap(/^CALENDARIO/); await tap(/^SIMULAR$/); for (let k = 0; k < 26; k++) await tap(/^-$/); for (let k = 0; k < 3; k++) await tap(/^\+$/); await tap(/^EMPEZAR/); await step(30); await tap(/^CERRAR/); await step(160); await list(); } /* la simulación frena donde empieza la pretemporada (D-328) */ if (!/Libro ABIERTO hasta el 31\/08/.test(await all())) throw new Error('en julio el libro tenía que estar abierto: ' + (await all()).slice(0, 300));
      await tap(/^ACORDADOS/); await step(3); if (await has(new RegExp('^' + sold + '$'))) throw new Error('sigue acordado con el libro abierto'); await tap(/^TRANSFERIBLES/); await step(3); if (await has(new RegExp('^' + sold + '$'))) throw new Error('el pase no se hizo'); await shot('julio'); console.log('dorsales que cambiaron:', JSON.stringify(moved), '· vendido en marzo y entregado en julio:', sold);
    },
    // El mercado: primero los filtros (liga, equipo, posición, edad y media), después la lista; ojear deja al jugador en la lista de ojeo, el informe llega y desde ahí se negocia. Y se ficha a un argentino de un club de la Libertadores.
    // Fuera de juego: se cobra como tal (cartel, bandera del línea y ayuda) y no como un tiro libre cualquiera, a favor y en contra.
    async offside() {
      await tap(/^PARTIDO AMISTOSO/); await tap(/^CONTINUAR/); await tap(/^2$/, false); await tap(/^JUGAR|^CONTINUAR|^EMPEZAR/); await kick();
      for (const team of [0, 1]) {
        const seen = await page.evaluate(async team => {
          let said = ''; for (let i = 0; i < 900; i++) { said = __E.ForceCorner(team, 5); if (said === 'pase al adelantado') break; if (i % 60 === 59) touch(400, 200); step(1); }
          for (let i = 0; i < 240; i++) { step(1, 1 / 60); const all = labels().map(l => l.t); if (all.some(t => /OFFSIDE|FUERA DE JUEGO/i.test(t))) return { all }; }
          return { all: null, said, now: labels().map(l => l.t).join(' | ') };
        }, team);
        if (!seen.all) { await shot('offside-no'); throw new Error('no se cobró el offside del equipo ' + team + ': ' + seen.said + ' · ' + seen.now); } await step(25); await shot('offside-' + team);
        if (seen.all.concat((await labels()).map(l => l.t)).some(t => /TIRO LIBRE/i.test(t))) throw new Error('lo anuncia como tiro libre: ' + seen.all.join(' | '));
        await step(70); await shot('offside-' + team + '-saque'); await tap(/^PASE$/, false); await step(60);
      }
      let screened = null; // el adelantado no la toca, pero le tapa la visión al arquero: la pelota entra y no es gol (D-338)
      for (let k = 0; k < 12 && !screened; k++) {
        let armed = ''; for (let i = 0; i < 30 && !(armed = await page.evaluate(() => __E.ForceCorner(0, 6))).startsWith('remate'); i++) { await page.waitForTimeout(260); /* SwapGuardSeconds */ await tap(/^PASE$/, false); await step(20); } // si espera un saque de la persona, saca
        if (!armed.startsWith('remate')) throw new Error('no se pudo armar el remate: ' + armed);
        screened = await page.evaluate(() => {
          for (let i = 0; i < 90; i++) { step(1, 1 / 60); const all = labels().map(l => l.t); if (all.some(t => /TAPABA LA VISIÓN/.test(t))) return all; if (all.some(t => /GO+L!/.test(t))) throw new Error('contó un gol con el arquero tapado'); } return null;
        });
      }
      if (!screened) throw new Error('no se cobró el offside del que tapa al arquero');
      if (!screened.some(t => /OFFSIDE/.test(t))) throw new Error('no dice offside: ' + screened.join(' | ')); await step(8); await shot('offside-tapado'); await step(60); await shot('offside-tapado-saque');
    },
    async mercado() {
      const all = async () => (await labels()).map(l => l.t).join(' | '), timed = [];
      const pick = async re => { const t = Date.now(); await tap(re); timed.push(Date.now() - t); await step(3); };
      const count = async () => { const l = (await labels()).map(x => x.t), i = l.findIndex(t => /jugador(es)? cumplen? con lo que buscás/.test(t)); if (i < 1) throw new Error('no se ve cuántos jugadores hay: ' + l.join(' | ').slice(0, 400)); return +l[i - 1].replace(/\D/g, ''); };
      await tap(/^MODO CARRERA/); await tap(/^NUEVA CARRERA/); await tap(/^ELEGIR CLUB/); await tap(/^DIRIGIR ESTE CLUB/); await step(30); await tap(/^FIRMA US/); await tap(/^FIRMAR CONTRATO/); await step(20);
      const market = async () => { for (let i = 0; i < 4 && await tap(/^(CONTINUAR|SEGUIR|SIGUIENTE|CERRAR)$/, false); i++) await step(6); await tap(/^OFICINA$/); await step(4); await tap(/^TRASPASOS$/); await step(4); await tap(/^MERCADO Y/); await step(4); };
      await market(); const total = await count(); await shot('filtros'); await pick(/^TODAS LAS LIGAS$/); await shot('ligas');
      for (const t of ['PRIMERA DIVISIÓN', 'NACIONAL B', 'COPA LIBERTADORES', 'COPA SUDAMERICANA']) if (!(await has(new RegExp('^' + t + '$')))) throw new Error('falta la liga ' + t);
      await pick(/^COPA LIBERTADORES$/); const cup = await count(); await pick(/^TODOS LOS EQUIPOS$/); await shot('equipos'); await pick(/^Flamengo$/); const club = await count(); await shot('elegidos');
      if (!(club > 10 && club < cup && cup < total)) throw new Error('los filtros no achican la búsqueda: ' + [total, cup, club].join(' > '));
      await pick(/^26 A 30$/); await pick(/^73 A 79$/); if ((await count()) >= club) throw new Error('la edad y la media no filtran'); await pick(/^LIMPIAR FILTROS$/); if ((await count()) !== total) throw new Error('limpiar los filtros no vuelve a todos');
      await pick(/^TODAS LAS LIGAS$/); await pick(/^COPA LIBERTADORES$/); await pick(/^TODOS LOS EQUIPOS$/); await pick(/^Flamengo$/); await pick(/^VER JUGADORES$/); await step(3); await shot('lista');
      const abroad = (await labels()).map(l => l.t).find(t => /^\S+ \S+ {2}[A-Z]{3}$/.test(t)); if (!abroad) throw new Error('no hay a quién ojear: ' + (await all()).slice(0, 600));
      const last = abroad.replace(/ {2}[A-Z]{3}$/, '').split(' ').pop(); await tap(new RegExp('^' + abroad)); await step(4); await tap(/^OJEAR$/); await step(4); await shot('ojeado');
      await tap(/^NEGOCIAR EL PASE$/); await step(4); await shot('negociar'); await tap(/^OFERTAR AL CLUB$/); await step(4); if (!/No se permite fichar más extranjeros/.test(await all())) throw new Error('no avisó el cupo de extranjeros'); await tap(/^Tocá para cerrar/); await step(3); await tap(/^VOLVER$/); await step(4);
      await tap(/^LISTA DE OJEO$/); await step(4); await shot('ojeo'); if (!(await has(new RegExp(last + '$'))) || !/en \d+ días/.test(await all())) throw new Error('el ojeado no quedó en la lista: ' + (await all()).slice(0, 500));
      await tap(new RegExp(last + '$')); await step(4); await shot('ojeo-elegido'); await tap(/^NEGOCIAR$/); await step(4); if (!(await has(/^OFERTAR AL CLUB$/))) throw new Error('negociar no abre al jugador');
      await tap(/^VOLVER$/); await step(4); await market(); await step(4); await tap(/^LIMPIAR FILTROS$/); await step(2); await tap(/^TODAS LAS LIGAS$/); await step(3); await tap(/^COPA LIBERTADORES$/); await step(3); await tap(/^TODOS LOS EQUIPOS$/); await step(3); await tap(/^Flamengo$/); await step(3); await tap(/^VER JUGADORES$/); await step(4);
      let home; for (let i = 0; i < 4 && !home; i++) { const names = (await labels()).map(l => l.t); home = names.find((t, k) => names[k + 1] === 'Flamengo' && !/ {2}[A-Z]{3}$/.test(t)); if (!home) { await tap(/^>$/); await step(3); } }
      if (!home) throw new Error('no hay un argentino en el club'); await tap(new RegExp('^' + home + '$')); await step(4); await tap(/^NEGOCIAR EL PASE$/); await step(4); await tap(/^USAR LA CLÁUSULA/); await step(4); if (await tap(/^HACER LUGAR/, false)) await step(3); await shot('jugador'); await tap(/^OFRECER CONTRATO$/); await step(6); await shot('fichado'); if (!/Ya es jugador de tu club/.test(await all()) || (await has(/^OFRECER CONTRATO$/))) throw new Error('el fichaje no se hizo: ' + (await all()).slice(-600)); await tap(/^VOLVER$/); await step(4);
      await go(30); await market(); await tap(/^LISTA DE OJEO/); await step(4); await shot('informe'); if (!(await has(new RegExp(last + '$'))) || /en \d+ días/.test(await all())) throw new Error('el informe no llegó a la lista: ' + (await all()).slice(0, 500));
      await tap(/^PLANTILLA$/); await step(3); await tap(/^PLANTEL/); await step(4); console.log('todos', total, '· Libertadores', cup, '· Flamengo', club, '· ojeado:', abroad, '· fichado:', home, '· cada toque (ms):', timed.join(' ')); for (let i = 0; i < 4 && !(await all()).includes(home); i++) { await tap(/^(PUESTO|POS)[^|]*: /i); await step(3); } if (!(await all()).includes(home)) throw new Error('el fichado no está en el plantel');
    },
    // Traspasos en dos pasos, presupuesto y cuerpo técnico (D-330 a D-332).
    async gestion() {
      const all = async () => (await labels()).map(l => l.t).join(' | '), need = async (re, what) => { if (!re.test(await all())) throw new Error(what + ': ' + (await all()).slice(0, 900)); };
      await tap(/^MODO CARRERA/); await tap(/^NUEVA CARRERA/); await tap(/^ELEGIR CLUB/); await tap(/^DIRIGIR ESTE CLUB/); await step(30); await tap(/^FIRMA US/); await tap(/^FIRMAR CONTRATO/); await step(20); await tap(/^ESCONDER LA GUÍA/, false);
      const clear = async () => { for (let i = 0; i < 4 && await tap(/^(CONTINUAR|SEGUIR|SIGUIENTE|CERRAR)$/, false); i++) await step(6); };
      await clear(); await tap(/^OFICINA$/); await step(4); await tap(/^PLANTILLA$/); await step(4); await shot('menu'); await tap(/^CUERPO TÉCNICO$/i); await step(5); await shot('staff'); await need(/VACANTE/, 'no hay ningún puesto vacío');
      await tap(/^Psicólogo$/); await step(3); await tap(/^BUSCAR CANDIDATOS$/); await step(4); await shot('candidatos'); await need(/CANDIDATOS: Psicólogo/, 'no se ven los candidatos'); await tap(/^CONTRATAR$/); await step(4); await shot('contratado');
      if (/Psicólogo \| VACANTE/.test(await all())) throw new Error('no se contrató: ' + (await all()).slice(0, 900));
      await tap(/^Médico$/); await step(3); await shot('medico'); if (await tap(/^CAPACITAR/, false)) { await step(4); await need(/Está estudiando/, 'no empezó el curso'); }
      await tap(/^DESPEDIR$/); await step(3); await shot('despedir'); await tap(/^¿SEGURO/); await step(4); await need(/Médico \| VACANTE/, 'no se lo despidió'); await tap(/^BUSCAR CANDIDATOS$/); await step(4); await tap(/^CONTRATAR$/); await step(4); await tap(/^VOLVER$/); await step(4);
      await tap(/^OFICINA$/); await step(4); await tap(/^FINANZAS Y/i); await step(4); await tap(/^PRESUPUESTO$/); await step(4); await shot('presupuesto'); await need(/Podés gastar.*Te quedan/, 'no se entiende el presupuesto');
      await tap(/^PEDIR MÁS A LA DIRECTIVA$/); await step(4); await shot('directiva'); await tap(/^PASAR .* DE FICHAJES/); await step(4); await shot('movido');
      await tap(/^TRASPASOS$/); await step(4); await tap(/^MERCADO Y/); await step(4); await tap(/^TODAS LAS LIGAS$/); await step(3); await tap(/^PRIMERA DIVISIÓN$/); await step(3); await tap(/^70 A 72$|^73 A 79$/); await step(3); await tap(/^VER JUGADORES$/); await step(5);
      const names = (await labels()).map(l => l.t), rows = names.filter((t, k) => /^\S+ \S+( \S+)*$/.test(t) && /^(ARQ|LD|LI|DFC|DEF|MC|MCD|MCO|MD|MI|ED|EI|DC|SD|CAD|CAI)$/.test(names[k + 2] || '')); if (!rows.length) throw new Error('no hay jugadores: ' + names.slice(0, 60).join(' | '));
      let signed = '';
      for (const who of rows.slice(0, 8)) {
        await tap(new RegExp('^' + who.replace(/[.*+?^${}()|[\]\\]/g, '\\$&') + '$')); await step(4); if (!signed) await shot('elegido'); if (!(await tap(/^NEGOCIAR EL PASE$/, false))) continue; await step(4); await shot('club');
        if (await has(/^OFERTAR AL CLUB$/)) {
          await tap(/^PAGO: AL CONTADO$/); await step(3); await tap(/^VENTA FUTURA: NADA$/); await step(3); await shot('cuotas');
          for (let i = 0; i < 4 && await has(/^OFERTAR AL CLUB$/); i++) { await tap(/^OFERTAR AL CLUB$/); await step(4); if (i === 0) await shot('respuesta'); for (let k = 0; k < 3 && /rechazó la oferta/.test(await all()); k++) { await tap(/^\+10%$/); await step(2); if (k === 2) await tap(/^OFERTAR AL CLUB$/); await step(3); } }
          if (await has(/^OFRECER CONTRATO$/)) { await shot('paso2'); await tap(/^-5%$/); await tap(/^-5%$/); await tap(/^-5%$/); await tap(/^-5%$/); await step(3); await tap(/^OFRECER CONTRATO$/); await step(4); await shot('pide'); await tap(/^OFRECER CONTRATO$/, false); await step(4); await shot('firma'); if (/Ya es jugador de tu club|PASE ACORDADO/.test(await all())) signed = who; }
        }
        await tap(/^VOLVER$/); await step(4); if (signed) break;
      }
      console.log('fichado en cuotas:', signed || 'nadie', '·', (await all()).slice(0, 200)); if (!signed) throw new Error('no se pudo fichar a ninguno: ' + (await all()).slice(0, 900));
      await tap(/^OFICINA$/); await step(4); await tap(/^FINANZAS Y/i); await step(4); await tap(/^PRESUPUESTO$/); await step(4); await shot('presupuesto-despues'); await need(/Debés en cuotas/, 'no se ve lo que se debe');
      await go(30); await clear(); await shot('despues');
    },
    // Mercado de técnicos (D-283): se mira el contrato, se renuncia, se espera sin club, llega una oferta, se pide más y se firma con el club nuevo.
    async tecnicos() {
      const all = async () => (await labels()).map(l => l.t).join(' | '), need = async (re, what) => { if (!re.test(await all())) throw new Error(what + ': ' + (await all()).slice(0, 700)); };
      const market = async () => { for (let i = 0; i < 4 && await tap(/^(CONTINUAR|SEGUIR|SIGUIENTE|CERRAR)$/, false); i++) await step(6); await tap(/^OFICINA$/); await step(4); if (!(await has(/^MERCADO DE TÉCNICOS$/i))) { console.log('OFICINA no abrió:', (await all()).slice(0, 260)); await shot('oficina-no'); await step(30); await tap(/^OFICINA$/); await step(4); } await tap(/^MERCADO DE TÉCNICOS$/i); await step(5); };
      await tap(/^MODO CARRERA/); await tap(/^NUEVA CARRERA/); await tap(/^ELEGIR CLUB/); await tap(/^DIRIGIR ESTE CLUB/); await step(30); await tap(/^FIRMA US/); await tap(/^FIRMAR CONTRATO/); await step(20); await tap(/^ESCONDER LA GUÍA/, false);
      await market(); await shot('mercado'); await need(/TU SUELDO.*por semana/, 'no se ve el sueldo'); await need(/CLUBES SIN TÉCNICO/, 'no se ven los clubes sin técnico');
      await tap(/^RENUNCIAR$/); await step(4); await shot('renuncia'); await tap(/^NO, ME QUEDO$/); await step(4); if (await has(/^SÍ, RENUNCIO$/)) throw new Error('la pregunta no se cerró');
      await tap(/^VOLVER$/); await step(4); if (await has(/^RENUNCIAR$/)) throw new Error('no volvió'); let called = false;
      for (let i = 0; i < 5 && !called; i++) { await go(30); await market(); called = await has(/^VER CONTRATO$/); if (called) await shot('oferta-con-club'); else await tap(/^VOLVER$/); await step(3); } console.log('oferta con club:', called);
      if (!called) await market(); await tap(/^RENUNCIAR$/); await step(4); await tap(/^SÍ, RENUNCIO$/); await step(6); await shot('sin-club'); await need(/SIN CLUB/, 'no quedó sin club');
      if (await has(/^PLANTILLA$/)) throw new Error('sin club se ve la plantilla'); await tap(/^TABLAS$/); await step(4); await shot('sin-club-tablas'); await tap(/^VOLVER$/); await step(4); await tap(/^BUZÓN$/); await step(4); await shot('sin-club-buzon'); await tap(/^VOLVER$/); await step(4); await need(/ESPERAR UNA OFERTA/, 'no volvió al mercado');
      for (let i = 0; i < 40 && await has(/^RECHAZAR$/); i++) { await tap(/^RECHAZAR$/); await step(4); }
      if (await tap(/^(POSTULARME|PROBAR SUERTE)$/, false)) { await step(4); await shot('postulado'); await need(/Te postulaste a/, 'no avisó la postulación'); }
      await tap(/^ESPERAR UNA OFERTA$/); await step(20); await need(/VER CONTRATO/, 'no llegó ninguna oferta'); await need(/Exige /, 'la oferta no dice qué exige'); await shot('oferta');
      await tap(/^VER CONTRATO$/); await step(5); await need(/LO QUE TE EXIGE EL CLUB/, 'no abrió el contrato'); await shot('contrato-oferta'); await tap(/^MÁS SUELDO$/); await step(4); await shot('pedir-mas'); await need(/aceptó: |no aceptó/, 'no contestó'); console.log('mensaje:', (await labels()).map(x => x.t).find(t => /aceptó/.test(t)));
      await step(30); await page.waitForTimeout(1500); await open(); await step(5); await tap(/^MODO CARRERA/); await tap(/^CONTINUAR$/); await step(30); await need(/VER CONTRATO/, 'al volver a entrar se perdió la oferta'); await shot('al-volver');
      await tap(/^VER CONTRATO$/); await step(5); await need(/Ya pediste/, 'se olvidó de lo que se pidió'); await tap(/^FIRMAR EL CONTRATO$/); await step(30); await shot('club-nuevo'); await need(/Sos el nuevo técnico de/, 'no firmó'); await tap(/^FIRMA US/, false); await step(3); await tap(/^FIRMAR CONTRATO/, false); await step(20); if (!(await has(/^PLANTILLA$/))) throw new Error('no se ve el club nuevo: ' + (await all()).slice(0, 500));
      if (await has(/^FINAL DEL /)) throw new Error('muestra un torneo jugado con el club anterior'); await tap(/^PLANTILLA$/); await step(5); await shot('plantel-nuevo'); await go(30); await market(); await shot('mercado-nuevo'); await need(/por semana/, 'no hay contrato nuevo');
    },
    // El contrato del DT (D-339): se lee y se firma al elegir club, se mira en la oficina y, al acercarse el final, llega la renovación (o el despido si no se cumplió).
    async contrato() {
      const all = async () => (await labels()).map(l => l.t).join(' | '), need = async (re, what) => { if (!re.test(await all())) throw new Error(what + ': ' + (await all()).slice(0, 700)); };
      signs = false; await tap(/^MODO CARRERA/); await tap(/^NUEVA CARRERA/); await tap(/^ELEGIR CLUB/); await step(5); for (let i = 0; i < +(option('--club') || 0); i++) { await tap(/^>$/); await step(2); } await need(/EXCLUYENTE/, 'la elección de club no dice qué es excluyente'); await shot('elegir-club'); await tap(/^DIRIGIR ESTE CLUB/); await step(30);
      await need(/LO QUE TE EXIGE EL CLUB/, 'no se ve el contrato'); await need(/Terminar entre los \d+ primeros|No descender|Ascender/, 'no dice qué exige'); await need(/fines de (junio|diciembre) de \d+/, 'no dice hasta cuándo'); await shot('propuesta');
      await tap(/^MENOS EXIGENCIA$/); await step(4); await need(/aceptó|no se negocia/, 'no contestó'); await shot('pedir'); await tap(/^FIRMAR EL CONTRATO$/); await step(20); await need(/Firmaste con/, 'no firmó'); await shot('sponsor');
      await tap(/^FIRMA US/); await tap(/^FIRMAR CONTRATO/); await step(20); await tap(/^ESCONDER LA GUÍA/, false); await step(4);
      const mine = async () => { for (let i = 0; i < 4 && await tap(/^(CONTINUAR|SEGUIR|SIGUIENTE|CERRAR)$/, false); i++) await step(6); await tap(/^OFICINA$/); await step(4); await shot('oficina'); await tap(/^MI CONTRATO$/i); await step(5); };
      await mine(); await need(/Te queda/, 'no se ve lo que falta del contrato'); await shot('vigente'); await tap(/^MERCADO DE TÉCNICOS$/); await step(4); await need(/TU RENDIMIENTO/, 'no se ve el rendimiento'); await shot('mercado'); await tap(/^VOLVER$/); await step(4); await tap(/^VOLVER$/); await step(4);
      const signed = /NO RENOVAR/, fired = /Te despidieron/; let end = '';
      for (let i = 0; i < 26 && !end && left() > 0; i++) { await go(30); if (await has(signed)) end = 'renovación'; else if (await has(fired)) end = 'despido'; else await tap(/^FIRMA US/, false) && (await tap(/^FIRMAR CONTRATO/, false), await step(10)); if (i === 5) { await mine(); await shot('a-mitad-de-ano'); await tap(/^VOLVER$/); } }
      console.log('terminó en:', end || 'nada', '·', (await all()).slice(0, 300)); await shot('final'); if (!end) throw new Error('en dos años no hubo ni renovación ni despido');
      if (end === 'renovación') { await tap(/^NO RENOVAR$/); await step(4); await need(/SÍ, NO RENUEVO/, 'no pidió confirmar'); await shot('no-renovar'); await tap(/^FIRMAR EL CONTRATO$/); await step(10); await need(/Renovaste con/, 'no renovó'); await shot('renovado'); }
      else { await tap(/^ENTENDIDO$/, false); await step(6); await shot('despedido'); await need(/Te despidieron porque/, 'no dice por qué lo echaron'); await tap(/^SEGUIR SIN CLUB$/); await step(6); await shot('sin-club'); }
    },
    // El once inicial es fijo: lo que se cambia antes de jugar vale solo para ese partido (D-285). Y con la pelota en las manos del arquero, los rivales se van y dejan sacar (D-284).
    // Entrenamiento de la carrera (D-291): se elige ATAQUE y FUERTE, pasan unas semanas y la pantalla tiene que decir quién mejoró, en qué y cuánto rinde. Después, la cancha: cada ejercicio arranca y responde.
    async entreno() {
      const all = async () => (await labels()).map(l => l.t), text = async re => (await all()).find(t => re.test(t)) || '';
      const train = async () => { for (let i = 0; i < 4 && !(await has(/^ENTRENAMIENTO$/)); i++) { await tap(/^PLANTILLA$/); await step(10); } await tap(/^ENTRENAMIENTO$/); await step(8); };
      await tap(/^MODO CARRERA/); await tap(/^NUEVA CARRERA/); await tap(/^ELEGIR CLUB/); await tap(/^DIRIGIR ESTE CLUB/); await step(30); await tap(/^FIRMA US/); await tap(/^FIRMAR CONTRATO/); await step(20); await tap(/^ESCONDER LA GUÍA/, false);
      await train(); await shot('entreno-vacio'); if (!(await text(/^Todavía no hay resultados/))) throw new Error('no avisa que falta el primer informe: ' + (await all()).join(' | ').slice(0, 600));
      await tap(/^ATAQUE$/); await step(3); await tap(/^FUERTE$/); await step(3); if (!/Definición/.test(await text(/^Trabaja/))) throw new Error('no dice qué trabaja');
      await tap(/^INDIVIDUAL/); await step(4); await tap(/^SUGERIR$/); await step(4); await shot('entreno-individual'); if (!(await text(/^INDIVIDUAL \(5 DE 5\)/))) throw new Error('no completó los lugares');
      await tap(/^CENTRAL$/); await step(6); let games = 0;
      for (let i = 0; i < 400 && games < 4; i++) {
        if (await has(/^ELEGIR ALINEACIÓN$/)) { await tap(/^RESULTADO RÁPIDO$/); games++; await step(60); continue; }
        if (await has(/^RESOLVER$/)) { const two = (await labels()).filter(l => l.t === '2').at(-1); if (two) await page.evaluate(([x, y]) => touch(x, y), [two.x, two.y]); await step(4); }
        for (const re of [/^RESOLVER$/, /^JUGAR PARTIDO/, /^(CERRAR|SEGUIR|CONTINUAR)$/, /^AVANZAR$/, /^CENTRAL$/]) if (await tap(re, false)) break; await step(40);
      }
      for (let i = 0; i < 12 && await tap(/^(CERRAR|SEGUIR|CONTINUAR)$/, false); i++) await step(20);
      await shot('entreno-central'); await train(); await tap(/^RESULTADOS$/); await step(4); await shot('entreno-resultados'); const report = await text(/^Última semana/);
      if (!report || !(await text(/en la temporada$/)) || !(await text(/^\+\d+ en cancha/))) throw new Error('el informe no muestra resultados: ' + (await all()).join(' | ').slice(0, 900));
      console.log('entrenamiento tras', games, 'partidos:', report.replace(/\n/g, ' '), '· puesta a punto', (await all()).filter(t => /en cancha$/.test(t)).join(', '));
      await tap(/^INDIVIDUAL/); await step(4); await shot('entreno-individual-despues'); console.log((await all()).filter(t => /%$|techo$/.test(t)).join(' | '));
      for (const drill of ['PRÁCTICA LIBRE', 'TIROS LIBRES', 'PENALES', 'MANO A MANO', 'DEFENSA']) {
        await open(); await step(5); await tap(/^ENTRENAMIENTO$/); await step(6); await tap(new RegExp('^' + drill)); await step(6); if (drill === 'PRÁCTICA LIBRE') await shot('cancha-menu'); await tap(/^PRACTICAR$/, false);
        let on = false; for (let i = 0; i < 60 && !on; i++) { await step(10); on = await has(/^(TIRO|PASE|PRESIÓN|BARRER|ESPRINT)$/); } if (!on) throw new Error(drill + ': no arrancó: ' + (await all()).join(' | ').slice(0, 500));
        const score = async () => (await all()).filter(t => /^\d+$/.test(t)).join('/'), before = await score(); await step(30);
        for (let i = 0; i < 6; i++) { await page.waitForTimeout(280); await tap(drill === 'DEFENSA' ? /^BARRER$/ : /^TIRO$/, false); await step(70); } await shot('cancha-' + drill.toLowerCase().replace(/ /g, '-'));
        console.log('cancha', drill, before, '→', await score(), '|', (await all()).filter(t => /GOL|INT|CORTASTE|RIVAL/.test(t)).join(' · ').slice(0, 160)); await close(false);
      } },
    // La pared con los gestos de verdad: PASE hacia abajo, la persona pasa a manejar al que recibe y se la devuelve cuando el aro se pone verde (D-293).
    async pared() {
      const info = async () => (await page.evaluate(() => __E.OneTwoInfo())).split(' '), tries = 10; let mine = 0, free = 0, given = 0, reached = 0;
      await step(5); await tap(/^PARTIDO AMISTOSO/); await tap(/^CONTINUAR/); await tap(/^JUGAR|^CONTINUAR|^EMPEZAR/); await kick(); const no = await page.evaluate(() => __E.ForceMatch('Boca Juniors', 'Racing Club', true)); if (no) throw new Error(no);
      for (let t = 0; t < tries; t++) {
        let bad = 'x'; for (let i = 0; i < 160 && bad; i++) { bad = await page.evaluate(() => __E.ForceBuildUp(0)); if (bad) { if (i % 4 === 3) await page.evaluate(() => touch(400, 200)); await step(15); } } if (bad) throw new Error(bad);
        await step(2, 1 / 60); await page.waitForTimeout(260); await slide(/^PASE$/, -1); let now = await info(), runner = -1, control = false, sent = false;
        for (let i = 0; i < 240; i++) {
          if (now[0] === 'no') { if (sent && +now[1] === runner) { reached++; await shot('devuelta-' + t); break; } if (runner >= 0 ? !sent || +now[1] >= 0 : i > 40) break; }
          else { runner = +now[3]; if (now[1] === '1' && !control) { control = true; mine++; await shot('recibe-' + t); }
            if (!sent && now[0] === 'recibe' && now[2] === '1') { free++; await shot('libre-' + t); await page.waitForTimeout(260); await tap(/^PASE$/, false); sent = true; given++; } }
          await step(1, 1 / 60); now = await info();
        }
      }
      console.log('paredes', tries, '· la persona maneja al que recibe', mine, '· quedó solo', free, '· se la devolvió', given, '· la recibió', reached);
      if (mine < tries * .8) throw new Error('el control no pasa al que recibe'); if (free < 3 || reached < 2) throw new Error('casi nunca queda solo o no le llega');
    },
    // Las cinco formaciones a la vista en el amistoso, en la pausa y en la carrera: tocar una la elige. Y la hoja del partido es la misma que la de la carrera (D-301).
    async formaciones() {
      const all = async () => (await labels()).map(l => l.t), shape = /^\d(-\d)+$/, now = async () => (await all()).find(t => shape.test(t));
      const pick = async (name, photo) => { await tap(shape); await step(4); const seen = (await all()).filter(t => shape.test(t)); await shot(photo); if (new Set(seen).size !== 5 || !(await has(/^ELEGIR FORMACIÓN$/))) throw new Error(photo + ': no se ven las cinco: ' + seen);
        const card = (await labels()).filter(l => l.t === name).at(-1); await page.waitForTimeout(260); await page.evaluate(([x, y]) => touch(x, y), [card.x, card.y]); await step(6); if (await has(/^ELEGIR FORMACIÓN$/) || (await now()) !== name) throw new Error(photo + ': quedó ' + await now() + ' en vez de ' + name); await shot(photo + '-elegida'); };
      await step(5); await tap(/^PARTIDO AMISTOSO/); await step(6); await tap(/^EDITAR ALINEACIÓN$/); await step(6); await pick('4-3-1-2', 'amistoso'); await tap(/^(LISTO|VOLVER|ATRÁS|GUARDAR)$/); await step(6); await tap(/^CONTINUAR/); await tap(/^JUGAR|^CONTINUAR|^EMPEZAR/); await kick(); const no = await page.evaluate(() => __E.ForceMatch('Boca Juniors', 'Racing Club', true)); if (no) throw new Error(no);
      for (let i = 0; i < 80 && !(await has(/^(PASE|PRESIÓN)$/)); i++) { if (i % 4 === 3) await page.evaluate(() => touch(400, 200)); await step(15); } await tap(/^II$/); await step(6); await tap(/^PLANTEL Y T/); await step(6); await pick('3-5-2', 'pausa'); const tabs = /^(ONCE Y BANCO|TÁCTICA|INSTRUCCIONES|PELOTA PARADA)$/, roles = /^(POR|LD|LI|DFC|MCD|MC|MCO|MD|MI|ED|EI|DC|SD)$/;
      const half = async () => page.evaluate(() => document.getElementById('c').width / 2), tokens = async () => { const h = await half(); return (await labels()).filter(l => roles.test(l.t) && l.x < h); };
      const layout = async () => { const out = {}; for (const t of ['ONCE Y BANCO', 'TÁCTICA', 'INSTRUCCIONES', 'PELOTA PARADA']) { await page.waitForTimeout(260); await tap(new RegExp('^' + t + '$')); await step(4); out[t] = (await labels()).filter(l => tabs.test(l.t) || /^(Estilo|Laterales|Ritmo|Contraataque|Marca en pelota parada|PENALES|CÓRNERS|JUGADA: .*|VOLVER|Sin balón)$/.test(l.t)).map(l => (l.t.startsWith('JUGADA') ? 'JUGADA' : l.t) + '@' + Math.round(l.x) + ',' + Math.round(l.y)).sort().join(' '); } return out; };
      const inMatch = await layout(), matchTokens = (await tokens()).map(l => l.t + '@' + Math.round(l.x) + ',' + Math.round(l.y)).sort().join(' '); for (const t of ['TÁCTICA', 'INSTRUCCIONES', 'PELOTA PARADA']) { await tap(new RegExp('^' + t + '$')); await step(4); await shot('partido-' + t.toLowerCase().replace(' ', '-')); await page.waitForTimeout(260); }
      const option = async (tab, row, want) => { await page.waitForTimeout(260); await tap(new RegExp('^' + tab + '$')); await step(4); const at = (await labels()).find(l => l.t === row), scale = await page.evaluate(() => document.getElementById('c').height / 1080), value = async () => { const a = (await labels()).find(l => l.t === row); return (await labels()).filter(l => l.x > a.x + 262 * scale && Math.abs(l.y - a.y) < 52 * scale).sort((p, q) => Math.abs(p.y - a.y) - Math.abs(q.y - a.y))[0]; }; for (let i = 0; i < 9 && (await value()).t !== want; i++) { const v = await value(); await page.waitForTimeout(260); await page.evaluate(([x, y]) => touch(x, y), [v.x, v.y]); await step(3); } if ((await value()).t !== want) throw new Error(row + ': quedó ' + (await value()).t); };
      await option('TÁCTICA', 'Estilo', 'Contraataque'); await option('INSTRUCCIONES', 'Ritmo', 'Vertiginoso'); if (!(await has(/^Sí, por el estilo$/))) throw new Error('el estilo de contraataque no se ve en las instrucciones'); await shot('partido-elegido');
      await tap(/^ONCE Y BANCO$/); await step(4); await page.waitForTimeout(260); const touchAt = async l => { await page.evaluate(([x, y]) => touch(x, y), [l.x, l.y]); await step(4); await page.waitForTimeout(260); }; await touchAt((await tokens())[8]); await shot('partido-elegido-uno');
      const h = await half(), bench = (await labels()).filter(l => /^(DC|MC|MCO|ED|EI|DFC|LD|LI|MCD|MD|MI)$/.test(l.t) && l.x > h)[2]; await touchAt(bench); await shot('partido-cambio'); if (!(await has(/^Entra .* por /))) throw new Error('no se pidió el cambio: ' + (await all()).join(' | ').slice(0, 900));
      await tap(/^ANULAR CAMBIOS$/); await step(4); if (!(await has(/^Se anularon/)) || await has(/^Entra$/)) throw new Error('no se anuló'); await touchAt((await tokens())[8]); await touchAt(bench);
      // También al revés: primero el que entra (D-348). El que ya está pedido no sigue en el banco.
      const benchNames = async () => { const l = await labels(), first = l.find(x => x.t === 'SUPLENTES'), roles2 = l.filter(x => roles.test(x.t) && x.x > h && Math.abs(x.x - bench.x) < 12); return roles2.map(r => l.filter(y => Math.abs(y.y - r.y) < 6 && y.x > r.x && /[a-zé]{2}/.test(y.t))[0]).filter(Boolean).map(x => ({ t: x.t, x: r0(x), y: x.y })); }, r0 = x => x.x;
      const free = await benchNames(); await touchAt(free[3]); await shot('partido-entra-primero'); if (!(await has(/^Entra .*tocá en la cancha a quién sale/))) throw new Error('no deja elegir primero al suplente: ' + (await all()).join(' | ').slice(0, 900));
      await touchAt((await tokens())[5]); if (!(await has(/^Entra .* por /))) throw new Error('no se pidió el cambio al revés: ' + (await all()).join(' | ').slice(0, 900)); const rest = await benchNames(); if (rest.length !== free.length - 1 || rest.some(x => x.t === free[3].t)) throw new Error('el que entra sigue en el banco: ' + rest.map(x => x.t)); await shot('partido-final');
      // Los cambios de esta ventana se ven y se corrigen: se toca uno, entra otro por el mismo, y se anula solo ese (D-349). Al volver, el menú de la pausa ya está (D-350).
      const entering = async () => { const l = await labels(), rows = l.filter(x => x.t === 'Entra'); return rows.map(r => l.filter(y => Math.abs(y.y - r.y) < 6 && y.x > r.x && /[a-zé]{2}/.test(y.t))[0]).filter(Boolean); };
      const was = await entering(); if (was.length !== 2) throw new Error('no se ven los dos cambios: ' + (await all()).join(' | ').slice(0, 900)); await touchAt(was[0]); await shot('partido-cambio-tocado'); if (!(await has(/^ANULAR ESTE CAMBIO$/))) throw new Error('el cambio no se puede tocar');
      const other = (await benchNames())[0]; await touchAt(other); const fixed = (await entering()).map(x => x.t); if (fixed.length !== 2 || !fixed.includes(other.t) || fixed.includes(was[0].t)) throw new Error('no entró el otro por el mismo: ' + fixed + ' (tocado ' + other.t + ')'); await shot('partido-cambio-corregido');
      await touchAt((await entering())[0]); await tap(/^ANULAR ESTE CAMBIO$/); await step(4); if ((await entering()).length !== 1) throw new Error('no anuló solo ese'); await shot('partido-cambio-anulado');
      await tap(/^VOLVER/); await step(6); await shot('partido-volver'); if (!(await has(/^PLANTEL Y T/)) || !(await has(/^REANUDAR/))) throw new Error('al volver no está el menú: ' + (await all()).join(' | ').slice(0, 500));
      await close(false); await step(5);
      await tap(/^MODO CARRERA/); await tap(/^NUEVA CARRERA/); await tap(/^ELEGIR CLUB/); await tap(/^DIRIGIR ESTE CLUB/); await step(30); await tap(/^FIRMA US/); await tap(/^FIRMAR CONTRATO/); await step(20); await tap(/^ESCONDER LA GUÍA/, false);
      await tap(/^PLANTILLA$/); await step(6); await tap(/^ONCE INICIAL/); await step(6); await pick('3-5-2', 'carrera');
      const inCareer = await layout(), careerTokens = (await tokens()).map(l => l.t + '@' + Math.round(l.x) + ',' + Math.round(l.y)).sort().join(' '); for (const t of ['TÁCTICA', 'INSTRUCCIONES', 'PELOTA PARADA']) { await tap(new RegExp('^' + t + '$')); await step(4); await shot('carrera-' + t.toLowerCase().replace(' ', '-')); await page.waitForTimeout(260); }
      for (const t in inCareer) if (inCareer[t] !== inMatch[t]) throw new Error(t + ' no está igual en el partido y en la carrera:\n' + inMatch[t] + '\n' + inCareer[t]); if (careerTokens !== matchTokens) throw new Error('las fichas no están en el mismo lugar:\n' + matchTokens + '\n' + careerTokens); await tap(/^ONCE Y BANCO$/); await step(4); console.log('la hoja es la misma en el partido y en la carrera');
      // Cada ficha con su nombre y su energía, sin pisar a otra.
      for (let k = 0; k < 5; k++) {
        const [scale, half] = await page.evaluate(() => { const c = document.getElementById('c'); return [c.height / 1080, c.width / 2]; }), at = (await labels()).filter(l => roles.test(l.t) && l.x < half).map(l => [l.x / scale, l.y / scale]);
        if (at.length !== 11) throw new Error('fichas a la vista: ' + at.length); let worst = 1e9;
        for (let i = 0; i < 11; i++) for (let j = 0; j < i; j++) { const dx = Math.abs(at[i][0] - at[j][0]), dy = Math.abs(at[i][1] - at[j][1]); worst = Math.min(worst, Math.max(dx / 120, dy / 90)); }
        const name = await now(); await shot('fichas-' + name); console.log(name, 'separación', worst.toFixed(2)); if (worst < .97) throw new Error(name + ': hay fichas encimadas'); await tap(/^>$/); await step(4);
      }
      console.log('formaciones: amistoso, pausa y carrera');
    },
    async titular() {
      const all = async () => (await labels()).map(l => l.t), text = async re => (await all()).find(t => re.test(t)) || '';
      const shape = async () => (await all()).find(t => /^\d(-\d)+$/.test(t));
      await tap(/^MODO CARRERA/); await tap(/^NUEVA CARRERA/); await tap(/^ELEGIR CLUB/); await tap(/^DIRIGIR ESTE CLUB/); await step(30); await tap(/^FIRMA US/); await tap(/^FIRMAR CONTRATO/); await step(20); await tap(/^ESCONDER LA GUÍA/, false);
      await tap(/^PLANTILLA$/); await step(6); await tap(/^ONCE INICIAL/); await step(6); await tap(/^>$/); await step(5); const base = await shape(), done = async () => { await tap(/^(LISTO|VOLVER)$/); await step(6); }; await shot('once-inicial');
      if (!(await text(/^Vale para todos los partidos/))) throw new Error('no dice que vale para todos: ' + (await all()).join(' | ').slice(0, 600)); await done(); await tap(/^CENTRAL$/); await step(6);
      const ready = /^ELEGIR ALINEACIÓN$/, match = async () => { for (let i = 0; i < 90 && !(await has(ready)); i++) { if (await has(/^RESOLVER$/)) { const two = (await labels()).filter(l => l.t === '2').at(-1); await page.evaluate(([x, y]) => touch(x, y), [two.x, two.y]); await step(4); } for (const re of [/^RESOLVER$/, /^JUGAR PARTIDO/, /^(CERRAR|SEGUIR|CONTINUAR)$/, /^AVANZAR$/]) if (await tap(re, false)) break; await step(50); } if (!(await has(ready))) { await shot('sin-partido'); throw new Error('no llegó el partido: ' + (await all()).join(' | ').slice(0, 700)); } };
      await match(); await shot('previa'); if (!(await all()).some(t => t.includes(base))) throw new Error('la previa no sale con el once inicial ' + base);
      await tap(/^ELEGIR ALINEACIÓN$/); await step(6); if (!(await text(/^SOLO PARA EL PARTIDO DE HOY/))) throw new Error('no dice que es solo para hoy: ' + (await all()).join(' | ').slice(0, 600)); await tap(/^>$/); await step(4); await tap(/^>$/); await step(5); const today = await shape(); await shot('solo-hoy');
      if (today === base) throw new Error('no cambió el dibujo de hoy'); await done(); await shot('previa-hoy'); if (!(await all()).some(t => t.includes(today)) || !(await all()).some(t => /Cambios solo para este partido/.test(t))) throw new Error('la previa no muestra el cambio: ' + (await all()).join(' | ').slice(0, 700));
      await tap(/^VOLVER$/); await step(6); await tap(/^PLANTILLA$/); await step(6); await tap(/^ONCE INICIAL/); await step(6); if (await shape() !== base) throw new Error('el once inicial cambió: ' + await shape()); await shot('base-intacta'); await done(); await tap(/^CENTRAL$/); await step(6);
      await match(); if (!(await all()).some(t => /Cambios solo para este partido/.test(t))) throw new Error('se perdió el cambio de hoy'); await tap(/^RESULTADO RÁPIDO$/); await step(80); await match(); await shot('previa-siguiente');
      if (!(await all()).some(t => t.includes(base)) || (await all()).some(t => /Cambios solo para este partido/.test(t))) throw new Error('el partido siguiente no sale con el once inicial: ' + (await all()).join(' | ').slice(0, 700)); console.log('once inicial', base, '· solo por un partido', today, '· al siguiente vuelve', base);
      await open(); await step(5); await tap(/^PARTIDO AMISTOSO/); await tap(/^CONTINUAR/); await tap(/^JUGAR|^CONTINUAR|^EMPEZAR/); await kick(); const no = await page.evaluate(() => __E.ForceMatch('Boca Juniors', 'River Plate', true)); if (no) throw new Error(no); await kick();
      let bad = 'x'; for (let i = 0; i < 60 && bad; i++) { bad = await page.evaluate(() => __E.ForceSetPiece('manos', 0)); if (bad) await step(15); } if (bad) throw new Error('manos: ' + bad); await step(4); await shot('arquero-rodeado');
      const info = async () => (await page.evaluate(() => __E.KeeperInfo(0))).split(' '); const seen = []; for (let i = 0; i < 4; i++) { await step(30); seen.push((await info()).join(' ')); } await shot('arquero-libre'); console.log('arquero cada segundo (quién la tiene, último toque, rival más cercano):', seen.join(' · '));
      const last = await info(); if (last[0] !== 'arquero' || +last[2] < 9) throw new Error('los rivales no lo dejan sacar'); await page.waitForTimeout(260); /* los botones recién cambiados no aceptan toques por 0,2 s de reloj, y sin dibujar cuatro segundos de juego pasan antes */ await tap(/^PASE$/); await step(20); const after = await info(); await shot('arquero-saca'); console.log('al sacar:', after.join(' ')); if (after[0] === 'arquero' || after[1] !== '0') throw new Error('no pudo sacar');
    },
    // El arquero tapa el arco en los córners y espera cerca de la línea; el árbitro tiene su lugar y no se pone encima de nadie (D-365 a D-367).
    async posiciones() {
      const force = async (kind, team) => { let bad = 'x'; for (let i = 0; i < 160 && bad; i++) { bad = await page.evaluate(([k, t]) => __E.ForceSetPiece(k, t), [kind, team]); if (bad) { if (i % 4 === 3) await page.evaluate(() => touch(400, 200)); await step(15); } } if (bad) throw new Error(kind + ': ' + bad); };
      const keeper = async team => { const v = (await page.evaluate(t => __E.KeeperInfo(t), team)).split(' '); return { out: 52.5 - +v[8] * +v[3], y: +v[4], end: +v[8] }; };
      const referee = async () => { const v = (await page.evaluate(() => __E.RefereeInfo())).split(' ').map(Number); return { x: v[0], y: v[1], bx: v[2], by: v[3], ball: Math.hypot(v[0] - v[2], v[1] - v[3]), near: v[4] }; };
      const eye = (...a) => page.evaluate(a => __E.ForceEye(...a), a);
      await tap(/^PARTIDO AMISTOSO/); await tap(/^CONTINUAR/); await tap(/^JUGAR|^CONTINUAR|^EMPEZAR/); await kick(); const no = await page.evaluate(() => __E.ForceMatch('Boca Juniors', 'River Plate', true)); if (no) throw new Error(no); await kick();
      let far = 0, count = 0, close = 0, out = [];
      for (let i = 0; i < 60; i++) { if (i % 20 === 0) for (let k = 0, bad = 'x'; k < 60 && bad; k++) { bad = await page.evaluate(x => __E.ForceBall(x < 2 ? 1 : 0, x === 1 ? 24 : -6, 9), i / 20); if (bad) { await page.evaluate(() => touch(400, 200)); await step(15); } } await step(10); const r = await referee(), k = await keeper(1); count++; far += r.ball; close += r.near < 1.5 ? 1 : 0; out.push(k.out); if (i % 20 === 10) { await eye((r.x + r.bx) / 2, 17, Math.min(r.y, r.by) - 22, (r.x + r.bx) / 2, 0, (r.y + r.by) / 2); await step(1); await shot('arbitro-juego-' + i); await eye(0, 0, 0, 0, 0, 0); } }
      out.sort((a, b) => a - b); console.log('jugando: árbitro a', (far / count).toFixed(1), 'm de la pelota de media, encima de alguien', close, 'de', count, '· arquero rival a', out[count >> 1].toFixed(1), 'm de la línea');
      if (far / count > 26 || close > count / 6) throw new Error('el árbitro no acompaña la jugada'); if (out[count >> 1] > 4.2) throw new Error('el arquero espera adelantado');
      for (const team of [1, 0]) {
        await force('corner', team); await step(150); const k = await keeper(1 - team), r = await referee();
        await eye(k.end * 34, 7, 0, k.end * 52.5, 1, 0); await step(2); await shot('corner-arquero-' + team); await eye(k.end * 16, 15, -r.y * 0.4, k.end * 47, 0, 0); await step(2); await shot('corner-arbitro-' + team); await eye(0, 0, 0, 0, 0, 0);
        console.log('córner del equipo', team, '· arquero a', k.out.toFixed(1), 'm de la línea y', k.y.toFixed(1), 'del medio · árbitro a', r.near.toFixed(1), 'm del jugador más cercano');
        if (Math.abs(k.y) > 2.2 || k.out < 0.6 || k.out > 3) throw new Error('el arquero no tapa el arco');
        if (r.near < 1.5) throw new Error('el árbitro está encima de un jugador');
        await page.evaluate(() => touch(400, 200)); await step(400);
      }
    },

    // Saque del medio, el arquero con la pelota (piernas, AL PIE, seis segundos) y salir a tapar con CAMBIAR apretado (D-298 a D-300).
    async arquero() {
      const all = async () => (await labels()).map(l => l.t), info = async () => { const v = (await page.evaluate(() => __E.KeeperInfo(0))).split(' '); return { who: v[0], last: v[1], x: +v[3], y: +v[4], left: +v[5], feet: v[6] === '1', rush: v[7] === '1', end: +v[8] }; };
      const force = async (kind, team) => { let bad = 'x'; for (let i = 0; i < 160 && bad; i++) { bad = await page.evaluate(([k, t]) => __E.ForceSetPiece(k, t), [kind, team]); if (bad) { if (i % 4 === 3) await page.evaluate(() => touch(400, 200)); await step(15); } } if (bad) throw new Error(kind + ': ' + bad); };
      const move = (phase, dx, dy) => page.evaluate(([p, dx, dy]) => { const c = document.getElementById('c'), W = c.width, H = c.height; __E.Touch(1, p, W * .15 + dx * H * .14, H * .25 + dy * H * .14); }, [phase, dx, dy]);
      const near = (x, y, from, look) => page.evaluate(([x, y, fx, fy, h, f]) => __E.CloseUp(x + fx, h, y + fy, x, 1, y, f), [x, y, ...from, look]), far = () => page.evaluate(() => __E.CloseUp(0, 0, 0, 0, 0, 0, 0));
      await step(5); await tap(/^PARTIDO AMISTOSO/); await tap(/^CONTINUAR/); await tap(/^JUGAR|^CONTINUAR|^EMPEZAR/); await kick(); const no = await page.evaluate(() => __E.ForceMatch('Boca Juniors', 'Racing Club', true)); if (no) throw new Error(no); await kick();
      for (const team of [1, 0]) { await force('saque', team); await step(team ? 30 : 60, 1 / 60); await shot('saque-' + team); await near(0, 0, [0, -9, 3], 34); await step(2, 1 / 60); await shot('saque-cerca-' + team); await far(); if (!team) await tap(/^PASE$/, false); await step(120, 1 / 60); }
      await force('manos', 0); await step(20, 1 / 60); let at = await info(); await shot('manos'); const buttons = (await all()).join(' | ');
      for (const b of ['AL PIE', 'PASE', 'DESPEJE', 'ESPRINT']) if (!buttons.includes(b)) throw new Error('falta ' + b + ': ' + buttons.slice(0, 700)); if (/FILTRADO|REGATE/.test(buttons)) throw new Error('sobran botones: ' + buttons.slice(0, 700)); if (!/TU ARQUERO: \d/.test(buttons)) throw new Error('no muestra la cuenta');
      await move(0, 0, 0); await step(1, 1 / 60); await move(1, 0, 1); for (let i = 0; i < 6; i++) { await step(12, 1 / 60); const k = await info(); await near(k.x, k.y, [-k.end * 4.2, -3.2, 1.7], 30); await step(1, 1 / 60); await shot('camina-' + i); } await move(2, 0, 1); await far(); const walked = await info(); await step(2, 1 / 60);
      if (Math.hypot(walked.x - at.x, walked.y - at.y) < 2) throw new Error('no se movió'); await page.waitForTimeout(260); await tap(/^AL PIE$/); await step(30, 1 / 60); at = await info(); await shot('al-pie'); await near(at.x, at.y, [-at.end * 4.2, -3.2, 1.7], 30); await step(1, 1 / 60); await shot('al-pie-cerca'); await far(); await step(1);
      if (at.who !== 'arquero' || !at.feet || at.left >= 0) throw new Error('no la bajó: ' + JSON.stringify(at)); if (!(await has(/^FILTRADO$/)) || await has(/^AL PIE$/)) throw new Error('los botones no volvieron'); await page.waitForTimeout(260); await tap(/^PASE$/); await step(60);
      await force('manos', 0); const from = (await info()).left; let held = 0; for (; held < 600 && (await info()).who === 'arquero'; held += 6) await step(6, 1 / 60); await step(20, 1 / 60); await shot('seis-segundos'); console.log('en las manos', (held / 60).toFixed(1), 's de', from.toFixed(1), 'y la suelta sola'); if (from > 6 || Math.abs(held / 60 - from) > .4) throw new Error('no la soltó a los seis segundos');
      const out = async hold => { let button; for (let i = 0; i < 4 && !button; i++) { if (i) { console.log('se arma de nuevo el mano a mano:', JSON.stringify(await info())); await tap(/^CAMBIAR$/, false); await step(120, 1 / 60); } await force('solo', 1); await step(6, 1 / 60); button = (await labels()).find(l => /^CAMBIAR\sSALIR$/.test(l.t)); } if (!button) throw new Error('CAMBIAR no dice SALIR: ' + (await all()).join(' | ').slice(0, 700)); await page.waitForTimeout(260); if (hold) await page.evaluate(([x, y]) => __E.Touch(3, 0, x, y), [button.x, button.y]);
        let most = 0; for (let i = 0; i < 20; i++) { await step(6, 1 / 60); const k = await info(); most = Math.max(most, 52.5 - Math.abs(k.x)); if (i === 11 || i === 19) await shot((hold ? 'sale-' : 'espera-') + i); } if (hold) await page.evaluate(([x, y]) => __E.Touch(3, 2, x, y), [button.x, button.y]); await step(300, 1 / 60); return most; }; // si se tiró, que llegue a levantarse antes de la próxima
      const waits = await out(false), comes = await out(true); console.log('en 2 s: esperando llega a', waits.toFixed(1), 'm de su línea; saliendo, a', comes.toFixed(1)); if (comes < waits + 2) throw new Error('no sale');
    },
    async menus() { await wander(600, /MODO CARRERA|^JUGAR|PRUEBA DE REND|IMPORTAR|EXPORTAR/); await shot('menus-fin'); }
  };
  let failed = null;
  try { await PLANS[plan](); } catch (e) { failed = e; }
  if (option('--perfil')) {
    const data = await page.evaluate(() => { __E.StopProfile(); let s = ''; for (const x of globalThis.__profile) s += String.fromCharCode(x); return btoa(s); });
    fs.writeFileSync(option('--perfil'), Buffer.from(data, 'base64'));
  }
  if (option('--textos')) fs.writeFileSync(option('--textos'), [...read].join('\n'));
  console.log(plan + ': ' + (failed ? 'FALLÓ ' + failed.message : 'bien') + ' · errores del juego: ' + problems.length); [...new Set(problems)].slice(0, 6).forEach(p => console.log('  ' + p));
  await browser.close(); process.exit(failed || problems.length ? 1 : 0);
})().catch(e => { console.error(e); process.exit(1); });
