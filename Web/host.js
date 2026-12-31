// Pantalla de inicio, tamaño, toques, sonido y guardado. Une la página con el juego (Web/WebHost.cs).
'use strict';
(() => {
  const $ = id => document.getElementById(id), canvas = $('c'), stage = $('stage'), touch = matchMedia('(pointer:coarse)').matches;
  const MAX_SHORT_SIDE = 1080;     // más píxeles no se notan en un teléfono y cuestan fotogramas
  const STAMPS = '~fechas', CLOUD_WAIT = 8000, CLOUD_PAUSE = 5000, CLOUD_PIECE = 200000; // milisegundos y letras por pedazo (un documento admite 256 KB)
  let E = null, running = false, rotated = false, vw = 0, density = 1, last = 0, frames = 0;

  // ---------------------------------------------------------------- Archivos que trae la página
  const files = new Map(), text = new Map(), images = new Map(), encoder = new TextEncoder();
  for (const s of document.querySelectorAll('script.res')) {
    const n = s.dataset.n;
    if (s.dataset.k === 't') text.set(n, s.textContent); else files.set(n, Uint8Array.from(atob(s.textContent), c => c.charCodeAt(0)));
    s.remove();
  }
  // La versión para descargar (D-368) trae adentro lo que la página normal tiene al lado: abierta como archivo suelto, no puede leer otros.
  const packed = new Map();
  for (const s of document.querySelectorAll('script.pack')) {
    const t = atob(s.textContent), b = new Uint8Array(t.length);
    for (let i = 0; i < t.length; i++) b[i] = t.charCodeAt(i);
    packed.set(s.dataset.n, b); s.remove();
  }
  // Los temas de las hinchadas («cantos») y las canciones de los menús («musica») van al lado de la página y se bajan de a uno, cuando van a sonar.
  function isMusic(n) { return n.startsWith('Audio/music_'); }
  const SONG_RATE = 24000;         // muestras por segundo: alcanza para una tribuna y ocupa la mitad de memoria
  const songs = new Map(JSON.parse($('songs').textContent).map(n => [n, (isMusic(n) ? 'musica/' : 'cantos/') + n.split('/').pop() + '.mp3']));
  // Los sonidos y las imágenes que pesan van en «recursos» y se bajan mientras abre la página (D-233). Si alguno no llega, el juego usa su reemplazo.
  const BESIDE_TRIES = 3, BESIDE_PAUSE = 1000, BESIDE_WAIT = 20000; // intentos, pausa entre ellos y lo más que se espera con el juego ya listo (milisegundos)
  const pause = ms => new Promise(ok => setTimeout(ok, ms));
  let closed = false; // el juego ya abrió: una imagen que llega tarde no se usa; un sonido, sí
  const beside = Promise.all(Object.entries(JSON.parse($('beside').textContent)).map(async ([n, url]) => {
    if (packed.has(n)) return void files.set(n, packed.get(n));
    for (let i = 1; ; i++) {
      try { const r = await fetch(url); if (!r.ok) throw new Error('respuesta ' + r.status); const d = new Uint8Array(await r.arrayBuffer()); if (!closed || n.startsWith('Audio/')) files.set(n, d); return; }
      catch (e) { if (i === BESIDE_TRIES) return console.warn('No llegó ' + url + ': ' + (e?.message || e)); await pause(BESIDE_PAUSE * i); }
    }
  }));
  const bytes = n => files.get(n) || (text.has(n) ? (files.set(n, encoder.encode(text.get(n))), files.get(n)) : null);
  const spanish = true; // la página es para jugar en castellano, aunque el navegador o la app de Claude estén en inglés
  const words = {};
  for (const [k, v] of Object.entries(JSON.parse(text.get(spanish ? 'ui_es' : 'ui_en')))) if (k.startsWith('web.')) words[k.slice(4)] = v;

  // ---------------------------------------------------------------- Guardado: IndexedDB y, si no se puede, localStorage
  const store = {
    db: null, local: false, when: {}, memory: new Map(),
    // Cuándo cambió cada archivo: decide cuál vale cuando también hay copia en la cuenta.
    async open() {
      try {
        this.db = await new Promise((ok, no) => { const r = indexedDB.open('potrero', 1); r.onupgradeneeded = () => r.result.createObjectStore('files'); r.onsuccess = () => ok(r.result); r.onerror = () => no(r.error); setTimeout(() => no(new Error('sin respuesta')), 4000); });
        return await new Promise((ok, no) => { const o = [], r = this.db.transaction('files').objectStore('files').openCursor(); r.onsuccess = () => { const c = r.result; if (c) { o.push([c.key, c.value]); c.continue(); } else ok(o); }; r.onerror = () => no(r.error); });
      } catch (e) { this.db = null; }
      try {
        localStorage.setItem('potrero:prueba', '1'); localStorage.removeItem('potrero:prueba'); this.local = true;
        return Object.keys(localStorage).filter(k => k.startsWith('potrero/')).map(k => [k.slice(8), localStorage.getItem(k)]);
      } catch (e) { return []; }
    },
    get works() { return !!this.db || this.local; },
    // Cada transacción lee la última versión confirmada de las fechas. Una
    // escritura posterior nunca arrastra la fecha de una operación abortada.
    put(n, v, at) { this.change(n, v, at); },
    remove(n, at) { this.change(n, null, at); },
    change(n, v, at) {
      const when = at || Date.now(), done = () => {
        this.when[n] = when;
        if (!at) cloud.push(n);
      };
      const failed = e => {
        console.warn('No se pudo guardar ' + n, e);
        if (!this.warned && cloud.keeps(n)) {
          this.warned = true;
          alert(spanish ? 'No se pudo guardar. Liberá espacio antes de salir y volvé a guardar.' :
            'Save failed. Free up storage and save again before leaving.');
        }
      };
      try {
        if (this.db) {
          const t = this.db.transaction('files', 'readwrite'), files = t.objectStore('files');
          t.oncomplete = done;
          t.onabort = () => failed(t.error);
          const r = files.get(STAMPS);
          r.onsuccess = () => {
            let stamps;
            try { stamps = JSON.parse(r.result || '{}') || {}; } catch { stamps = {}; }
            try {
              if (v == null) files.delete(n); else files.put(v, n);
              files.put(JSON.stringify({ ...stamps, [n]: when }), STAMPS);
              if (t.commit) t.commit();
            } catch { t.abort(); }
          };
          return;
        }
        if (this.local) {
          const key = 'potrero/' + n, old = localStorage.getItem(key);
          if (v == null) localStorage.removeItem(key); else localStorage.setItem(key, v);
          try { localStorage.setItem('potrero/' + STAMPS, JSON.stringify({ ...this.when, [n]: when })); }
          catch (e) {
            if (old == null) localStorage.removeItem(key); else localStorage.setItem(key, old);
            throw e;
          }
        } else if (v == null) this.memory.delete(n); else this.memory.set(n, v);
        done();
      } catch (e) { failed(e); }
    },
    async get(n) {
      if (this.db) return new Promise((ok, no) => { const r = this.db.transaction('files').objectStore('files').get(n); r.onsuccess = () => ok(r.result); r.onerror = () => no(r.error); });
      return this.local ? localStorage.getItem('potrero/' + n) : this.memory.get(n);
    }
  };

  // ---------------------------------------------------------------- Copia en la cuenta (solo publicada en claude.ai)
  // La carrera sigue aunque el navegador borre sus datos o se entre desde otro aparato. Cada archivo va comprimido y en pedazos.
  const cloud = {
    list: null, ready: false, waiting: new Set(), timer: 0, busy: false,
    keeps: n => /\.potrero$|^kits\.json$/.test(n), // carreras, torneo y camisetas; los ajustes son de cada aparato
    async squeeze(v) { return base64(new Uint8Array(await new Response(new Blob([v]).stream().pipeThrough(new CompressionStream('gzip'))).arrayBuffer())); },
    async expand(z) { return new Response(new Blob([Uint8Array.from(atob(z), c => c.charCodeAt(0))]).stream().pipeThrough(new DecompressionStream('gzip'))).text(); },
    /** Lee la copia; null si no hay cuenta, no hay conexión o tarda demasiado (entonces en esta visita tampoco se escribe, para no pisar algo más nuevo). */
    async open() {
      if (!globalThis.claude?.use) return null;
      const read = (async () => {
        const [db, user] = await Promise.all([claude.use('db'), claude.use('user')]), id = db && user && await user.id();
        if (!id) return null;
        this.list = db.collection('data/users/' + id);
        const all = await this.list.get();
        return all.metadata.fromCache ? null : new Map(all.docs.map(d => [d.id, d.data()]));
      })().catch(e => { console.warn('Copia en la cuenta', e); return null; });
      const docs = await Promise.race([read, new Promise(ok => setTimeout(ok, CLOUD_WAIT, null))]);
      if (!docs) return null;
      this.ready = true;
      const found = new Map();
      for (const [id, d] of docs) {
        if (!id.endsWith('~0')) continue;
        const n = id.slice(0, -2), parts = [...Array(d.parts).keys()].map(i => docs.get(n + '~' + i));
        if (parts.every(p => p && p.when === d.when)) found.set(n, { when: d.when, gone: !!d.gone, text: () => this.expand(parts.map(p => p.data).join('')) });
      }
      return found;
    },
    /** Junta lo guardado en el navegador con la copia: de cada archivo queda el más nuevo. */
    async merge(saved) {
      const mine = new Map(saved);
      try { store.when = JSON.parse(mine.get(STAMPS) || '{}'); } catch (e) { /* sin fechas: gana la copia */ }
      mine.delete(STAMPS);
      const theirs = await this.open();
      if (!theirs) return mine;
      for (const [n, f] of theirs) {
        if (f.when <= (store.when[n] || 0)) continue;
        try {
          if (f.gone) { mine.delete(n); store.remove(n, f.when); } else { const v = await f.text(); mine.set(n, v); store.put(n, v, f.when); }
        } catch (e) { console.warn('Copia dañada ' + n, e); }
      }
      for (const n of new Set([...mine.keys(), ...Object.keys(store.when)])) if (this.keeps(n) && (store.when[n] || 0) > (theirs.get(n)?.when || 0)) this.push(n);
      return mine;
    },
    push(n) { if (!this.keeps(n)) return; this.waiting.add(n); clearTimeout(this.timer); this.timer = setTimeout(() => this.flush(), CLOUD_PAUSE); },
    async flush() {
      clearTimeout(this.timer);
      if (!this.ready || this.busy || !this.waiting.size) return;
      this.busy = true;
      for (const n of [...this.waiting]) {
        this.waiting.delete(n);
        try {
          const when = store.when[n], v = await store.get(n), z = v == null ? '' : await this.squeeze(v), parts = Math.max(1, Math.ceil(z.length / CLOUD_PIECE));
          for (let i = parts - 1; i >= 0; i--) await this.list.doc(n + '~' + i).set({ when, parts, gone: v == null, data: z.slice(i * CLOUD_PIECE, (i + 1) * CLOUD_PIECE) });
        } catch (e) {
          console.warn('Copia en la cuenta de ' + n, e);
          if (e?.code !== 'unavailable' && e?.code !== 'resource_exhausted') { this.ready = false; break; }
          this.waiting.add(n); break;
        }
      }
      this.busy = false;
      if (this.waiting.size) this.timer = setTimeout(() => this.flush(), 6 * CLOUD_PAUSE);
    }
  };
  const base64 = b => { let s = ''; for (let i = 0; i < b.length; i += 8192) s += String.fromCharCode.apply(null, b.subarray(i, i + 8192)); return btoa(s); };

  // ---------------------------------------------------------------- Copia en un archivo: descargar el progreso y volver a subirlo
  const copy = {
    downloads: null, waiting: null,
    start() {
      $('out').textContent = words.copy_out; $('in').textContent = words.copy_in; $('copy').hidden = false;
      $('copy').onclick = e => e.stopPropagation(); // que no empiece el partido
      $('file').onclick = e => e.stopPropagation();
      $('out').onclick = () => this.waiting ? this.cancel(words.copy_kept) : this.save();
      $('in').onclick = () => { if (this.waiting) this.restore(this.waiting); else { $('file').value = ''; $('file').click(); } };
      $('file').onchange = () => { const f = $('file').files[0]; if (f) this.read(f); };
      globalThis.claude?.use?.('downloads').then(d => { this.downloads = d; }, () => { });
    },
    say(t) { $('note').textContent = t; },
    /** Todo lo guardado (carreras, torneo, camisetas, marcas y ajustes) en un solo archivo de texto. Los partidos a medias no: son de este aparato (D-232). */
    async pack() {
      const saved = {};
      for (const n of Object.keys(store.when)) { const v = /^partido.*\.curso$/.test(n) ? null : await store.get(n); if (v != null) saved[n] = { fecha: store.when[n], datos: await cloud.squeeze(v) }; }
      return Object.keys(saved).length ? JSON.stringify({ juego: 'POTRERO', formato: 1, fecha: Date.now(), archivos: saved }) : null;
    },
    async save() {
      try {
        const data = await this.pack();
        if (!data) return this.say(words.copy_none);
        const d = new Date(), two = v => String(v).padStart(2, '0'), filename = 'potrero-' + d.getFullYear() + '-' + two(d.getMonth() + 1) + '-' + two(d.getDate()) + '.json';
        if (this.downloads) await this.downloads.save({ filename, data });
        else if (globalThis.claude?.use) return this.say(words.copy_app);
        else { const a = document.createElement('a'); a.href = URL.createObjectURL(new Blob([data], { type: 'application/json' })); a.download = filename; a.click(); setTimeout(() => URL.revokeObjectURL(a.href), 60000); }
        this.say(words.copy_done.replace('{0}', filename));
      } catch (e) { console.warn('Copia', e?.code || e); if (e?.code !== 'declined') this.say(e?.code === 'rate_limited' ? words.copy_wait : words.copy_app); }
    },
    /** Abre el archivo entero antes de tocar nada: si está dañado o es de otra cosa, lo guardado queda como estaba. */
    async read(file) {
      const found = new Map(); let when = 0;
      try {
        const d = JSON.parse(await file.text());
        if (d.juego !== 'POTRERO' || d.formato !== 1) throw new Error('otro formato');
        when = +d.fecha;
        for (const [n, f] of Object.entries(d.archivos)) { if (!/^[\w-]+(\.[\w-]+)+$/.test(n)) throw new Error('nombre ' + n); const v = await cloud.expand(f.datos); atob(v); found.set(n, v); }
        if (!found.size) throw new Error('vacío');
      } catch (e) { console.info('Archivo que no sirve: ' + (e?.message || e)); return this.say(words.copy_bad); }
      const mine = Object.keys(store.when), clash = (await Promise.all([...found.keys()].filter(n => cloud.keeps(n) && mine.includes(n)).map(n => store.get(n)))).some(v => v != null);
      this.stamp = new Date(when).toLocaleString(spanish ? 'es-AR' : 'en', { day: 'numeric', month: 'numeric', year: 'numeric', hour: '2-digit', minute: '2-digit', hourCycle: 'h23' });
      if (!clash) return this.restore(found);
      this.waiting = found; $('in').classList.add('sure'); $('in').textContent = words.copy_sure; $('out').textContent = words.copy_no; $('go').hidden = true; $('start').onclick = null;
      this.say(words.copy_ask.replace('{0}', this.stamp));
    },
    cancel(t) { this.waiting = null; $('in').classList.remove('sure'); $('in').textContent = words.copy_in; $('out').textContent = words.copy_out; $('go').hidden = false; $('start').onclick = $('go').onclick; this.say(t); },
    async restore(found) {
      try {
        for (const [n, v] of found) { store.put(n, v); E.Restore(n, v); }
        E.Boot(); E.Frame(.016); cloud.flush();
        this.cancel(words.copy_back.replace('{0}', this.stamp));
      } catch (e) { console.error(e); message(words.error, words.reload, () => location.reload()); }
    }
  };

  // ---------------------------------------------------------------- Sonido
  const clips = new Map(), sources = new Map();
  let ac = null, master = null, paused = false, volume = 1, lock = null;
  // Las canciones de los menús duran hasta ocho minutos: descomprimidas enteras ocuparían 46 MB o más. Se leen de a poco, como en una casetera (suena una sola por vez).
  const tape = new Audio(); tape.preload = 'auto'; let tapeOut = null, tapeClip = 0;
  const rewind = (id, c) => new Promise((ok, no) => {
    if (clips.get(id) !== c) return no(new Error('ya no hace falta'));
    tapeClip = id; tape.onloadedmetadata = () => ok(tape.duration); tape.onerror = () => no(new Error(tape.error?.message || 'no se puede leer')); tape.src = c.tape;
  });
  const roll = r => { if (r?.node?.tape && !paused && !document.hidden) tape.play().catch(() => { }); }; // si el navegador todavía no deja, el próximo toque lo repite
  const play = r => {
    const c = clips.get(r.clip);
    if (ac && c?.length && !r.node && tapeClip === r.clip) {
      r.gain = ac.createGain(); r.gain.gain.value = r.volume; r.gain.connect(master); tapeOut.connect(r.gain);
      r.node = { tape: true, stop() { tape.pause(); }, disconnect() { tapeOut.disconnect(); } };
      tape.loop = r.loop; tape.currentTime = Math.min(r.at, c.length); return roll(r);
    }
    if (!ac || !c?.buffer || r.node) return;
    r.gain = ac.createGain(); r.gain.gain.value = r.volume; r.gain.connect(master);
    r.node = ac.createBufferSource(); r.node.buffer = c.buffer; r.node.loop = r.loop; r.node.playbackRate.value = r.pitch || 1; r.node.connect(r.gain);
    r.node.start(0, r.loop ? r.at % c.buffer.duration : Math.min(r.at, c.buffer.duration));
  };
  const stop = id => { const r = sources.get(id); sources.delete(id); if (r?.node) { try { r.node.stop(); } catch (e) { } r.node.disconnect(); r.gain.disconnect(); } };
  const audioState = () => { if (ac) { master.gain.value = volume; (paused || document.hidden ? ac.suspend() : ac.resume()).catch(() => { }); if (paused || document.hidden) tape.pause(); else sources.forEach(roll); } };
  function unlockAudio() {
    if (ac) return audioState();
    try { ac = new AudioContext({ latencyHint: 'interactive' }); } catch (e) { return; }
    master = ac.createGain(); master.connect(ac.destination); tapeOut = ac.createMediaElementSource(tape);
    tape.play().catch(() => { }); tape.pause(); // con el dedo en la pantalla queda habilitada para todas las canciones
    audioState();
    sources.forEach(play);
  }
  const makeBuffer = (n, rate) => new AudioBuffer({ length: Math.max(1, n), numberOfChannels: 1, sampleRate: rate });

  // ---------------------------------------------------------------- Lo que el juego puede pedir
  let heap = null;
  const imports = {
    log: (level, t) => console[level > 1 ? 'error' : level ? 'warn' : 'log'](t),
    meshUpload: Gfx.meshUpload, meshFree: Gfx.meshFree, textureUpload: Gfx.textureUpload, textureFree: Gfx.textureFree, targetCreate: Gfx.targetCreate, targetSeal: Gfx.targetSeal, glyph: Gfx.glyph, advance: Gfx.advance, present: Gfx.present, gpuTime: Gfx.gpuTime,
    textureFile: (id, path, filter, clamp) => Gfx.textureImage(id, images.get(path), filter, clamp),
    resourceSize: p => { const b = bytes(p); return b ? b.length : songs.has(p) ? 0 : -1; },
    resourceRead: (p, into) => { heap.u8().set(bytes(p), into); },
    storePut: (n, v) => store.put(n, v), storeDelete: n => store.remove(n),
    profile: (p, n) => { globalThis.__profile = heap.u8().slice(p, p + n); },
    heapMegabytes: () => heap.u8().buffer.byteLength / 1048576 | 0,
    vibrate: ms => { try { navigator.vibrate?.(ms); } catch (e) { } },
    keepAwake: on => { if (on) navigator.wakeLock?.request('screen').then(l => { lock = l; }, () => { }); else { lock?.release().catch(() => { }); lock = null; } },
    keyboardOpen: (t, hint) => { $('kbt').value = t; $('kbt').placeholder = hint; if (rotated) return keys.open(t, hint); $('kb').classList.add('on'); $('kbt').focus(); },
    keyboardClose: () => closeKeyboard(1),
    audioMaster: (v, p) => { volume = v; paused = !!p; audioState(); },
    clipSamples: (id, p, n, rate) => { const b = makeBuffer(n, rate); b.copyToChannel(heap.f32().slice(p >> 2, (p >> 2) + n), 0); clips.set(id, { buffer: b }); },
    clipFile: (id, path) => {
      const c = { buffer: null, failed: false }, far = songs.get(path); clips.set(id, c);
      const data = packed.has(path) ? Promise.resolve(packed.get(path).slice().buffer) : far ? fetch(far).then(r => { if (!r.ok) throw new Error('respuesta ' + r.status); return r.arrayBuffer(); }) : Promise.resolve(bytes(path).slice().buffer);
      if (far && isMusic(path)) {
        data.then(d => { c.tape = URL.createObjectURL(new Blob([d], { type: 'audio/mpeg' })); return rewind(id, c); }).then(n => { c.length = n; sources.forEach(r => { if (r.clip === id) play(r); }); }, e => { if (clips.get(id) !== c) return; c.failed = true; console.warn('Sonido ' + path + ': ' + (e?.message || e)); });
        return;
      }
      data.then(d => new OfflineAudioContext(1, 1, far ? SONG_RATE : 44100).decodeAudioData(d)).then(b => { c.buffer = b; sources.forEach(r => { if (r.clip === id) play(r); }); }, e => { c.failed = true; console.warn('Sonido ' + path + ': ' + (e?.message || e)); });
    },
    clipState: id => { const c = clips.get(id); return !c ? 0 : c.buffer || c.length ? 2 : c.failed ? 3 : 1; },
    clipFree: id => { const c = clips.get(id); clips.delete(id); if (c?.tape) { if (tapeClip === id) { tapeClip = 0; tape.onerror = null; tape.pause(); tape.removeAttribute('src'); } URL.revokeObjectURL(c.tape); } },
    clipLength: id => { const c = clips.get(id); return c?.length || c?.buffer?.duration || 0; },
    sourcePlay: (id, clip, at, pitch, v, loop) => { stop(id); const r = { clip, at, pitch, volume: v, loop: !!loop, node: null }; sources.set(id, r); play(r); },
    sourceVolume: (id, v) => { const r = sources.get(id); if (r) { r.volume = v; r.gain?.gain.setTargetAtTime(v, ac.currentTime, .02); } },
    sourceStop: stop,
    sourceShot: (clip, v) => { const b = clips.get(clip)?.buffer; if (!ac || !b) return; const g = ac.createGain(), n = ac.createBufferSource(); g.gain.value = v; n.buffer = b; n.connect(g).connect(master); n.onended = () => g.disconnect(); n.start(); }
  };

  // ---------------------------------------------------------------- Pantalla y toques
  function layout() {
    vw = innerWidth; const vh = innerHeight;
    rotated = touch && vh > vw; // con el teléfono parado el juego igual se ve apaisado
    const w = rotated ? vh : vw, h = rotated ? vw : vh;
    density = Math.min(devicePixelRatio || 1, MAX_SHORT_SIDE / h);
    if (!touch) density = Math.max(1, density);
    stage.style.width = w + 'px'; stage.style.height = h + 'px';
    stage.style.transform = rotated ? 'translate(' + vw + 'px,0) rotate(90deg)' : 'none';
    const W = Math.max(1, Math.round(w * density)), H = Math.max(1, Math.round(h * density));
    if (canvas.width !== W || canvas.height !== H) { canvas.width = W; canvas.height = H; }
    Gfx.size(W, H);
    const s = getComputedStyle($('probe')), p = k => parseFloat(s['padding' + k]) * density || 0;
    const [l, t, r, b] = rotated ? [p('Top'), p('Right'), p('Bottom'), p('Left')] : [p('Left'), p('Top'), p('Right'), p('Bottom')];
    if (E) { E.Setup(W, H, l, t, r, b, 160 * density, touch, Gfx.gpu(), spanish); Gfx.resetGlyphs(); E.GlyphsLost(); }
  }
  const spot = e => { const x = rotated ? e.clientY : e.clientX, y = rotated ? vw - e.clientX : e.clientY; return [x * density, canvas.height - y * density]; };
  function pointer(kind) {
    return e => {
      if (!running) return;
      e.preventDefault();
      if (kind === 0) { unlockAudio(); try { canvas.setPointerCapture(e.pointerId); } catch (x) { } }
      const [x, y] = spot(e);
      if (e.pointerType === 'mouse') { if (kind !== 0 || e.button === 0) E.Mouse(kind, x, y); } else E.Touch(e.pointerId, kind, x, y);
    };
  }
  canvas.addEventListener('pointerdown', pointer(0)); canvas.addEventListener('pointermove', pointer(1)); canvas.addEventListener('pointerup', pointer(2)); canvas.addEventListener('pointercancel', pointer(2));
  canvas.addEventListener('contextmenu', e => e.preventDefault());
  canvas.addEventListener('wheel', e => { if (running) { e.preventDefault(); E.Wheel(-Math.sign(e.deltaY)); } }, { passive: false });
  const typing = () => $('kb').classList.contains('on') || keys.on;
  addEventListener('keydown', e => { if (!running || typing()) return; if (!e.repeat) E.Key(e.code, true); if (e.key.length === 1) E.Typed(e.key); if (/^(Arrow|Space|Tab|Backspace)/.test(e.code)) e.preventDefault(); });
  addEventListener('keyup', e => { if (running) E.Key(e.code, false); });
  function closeKeyboard(state) { if (!typing()) return; $('kb').classList.remove('on'); $('kbt').blur(); keys.close(); E.Keyboard($('kbt').value, state); }
  $('kbt').addEventListener('input', () => E.Keyboard($('kbt').value, 0));
  $('kb').addEventListener('submit', e => { e.preventDefault(); closeKeyboard(1); });
  // Teclado propio, acostado como el juego. El texto vive en el mismo recuadro que usa el teclado del teléfono.
  const keys = (() => {
    const ROWS = ['qwertyuiop', 'asdfghjklñ', '^zxcvbnm<', "áéíóúü_-'"], HOLD = 420, REPEAT = 70, letters = [];
    const icon = d => '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="' + d + '"/></svg>', SHIFT = icon('M12 4 4 12h4v7h8v-7h4z'), ERASE = icon('M9 5h12v14H9l-6-7zM12 9l6 6M18 9l-6 6');
    let on = false, upper = false, fresh = false, shift = null, label = null, value = null, timer = 0;
    const text = () => $('kbt').value;
    function show() { value.textContent = text(); value.parentNode.classList.toggle('all', fresh && !!text()); shift.classList.toggle('up', upper); for (const b of letters) b.textContent = upper ? b.dataset.k.toUpperCase() : b.dataset.k; }
    function write(t) { $('kbt').value = t.slice(0, $('kbt').maxLength); fresh = false; upper = !t || /[\s\-']$/.test(t); show(); E.Keyboard(text(), 0); }
    const add = c => write((fresh ? '' : text()) + (upper ? c.toUpperCase() : c)), erase = () => write(fresh ? '' : text().slice(0, -1));
    const act = { '^': () => { upper = !upper; show(); }, '<': erase, _: () => { if (text() && !fresh) add(' '); } };
    function button(html, name, press, repeat) {
      const b = document.createElement('button'); b.type = 'button'; b.className = name; b.innerHTML = html;
      const end = () => { clearTimeout(timer); b.classList.remove('held'); };
      b.addEventListener('pointerdown', e => { e.preventDefault(); clearTimeout(timer); b.classList.add('held'); press(); if (repeat) { const again = () => { press(); timer = setTimeout(again, REPEAT); }; timer = setTimeout(again, HOLD); } });
      for (const n of ['pointerup', 'pointercancel', 'pointerleave']) b.addEventListener(n, end);
      return b;
    }
    function build() {
      const row = () => $('pad').appendChild(document.createElement('div')), top = row();
      label = top.appendChild(document.createElement('div')); label.id = 'kl';
      const box = top.appendChild(document.createElement('div')); box.id = 'kv'; value = box.appendChild(document.createElement('span'));
      box.addEventListener('pointerdown', e => { e.preventDefault(); fresh = false; show(); });
      const done = button(words.ok, 'go', () => { }); done.addEventListener('click', () => closeKeyboard(1)); top.appendChild(done); // al soltar: si no, el mismo toque seguiría en el juego
      for (const r of ROWS) {
        const line = row();
        for (const c of r) {
          const b = button(c === '^' ? SHIFT : c === '<' ? ERASE : c === '_' ? words.space : c, c === '_' ? 'space' : c === '^' || c === '<' ? 'wide sign' : /[a-zñ]/.test(c) ? '' : 'sign', act[c] || (() => add(c)), c === '<');
          if (c === '^') { shift = b; b.setAttribute('aria-label', words.shift); } else if (c === '<') b.setAttribute('aria-label', words.erase); else if (c !== '_') { b.dataset.k = c; letters.push(b); }
          line.appendChild(b);
        }
      }
    }
    return {
      get on() { return on; },
      // Lo que ya estaba escrito queda marcado: la primera letra lo reemplaza.
      open(t, hint) { if (!value) build(); on = fresh = upper = true; label.textContent = hint; show(); $('keys').classList.add('on'); },
      close() { on = false; clearTimeout(timer); $('keys').classList.remove('on'); }
    };
  })();
  addEventListener('resize', layout);
  document.addEventListener('visibilitychange', () => { if (running) { E.Hidden(document.hidden); audioState(); last = 0; if (document.hidden) cloud.flush(); } });
  addEventListener('pagehide', () => { if (running) E.Hidden(true); });
  canvas.addEventListener('webglcontextlost', e => { e.preventDefault(); if (running) { E.Hidden(true); running = false; } message(words.lost, words.reload, () => location.reload()); });

  // ---------------------------------------------------------------- Ciclo
  let failures = 0, want = 0, nextFpsCheck = 0;
  function tick(now) {
    if (!running) return;
    requestAnimationFrame(tick);
    if (document.hidden) return;
    if (!last) { last = now - 16; }
    // Evitar un cruce JS/WASM en cada refresco, incluso en cuadros descartados.
    if (now >= nextFpsCheck) {
      want = 1000 / Math.max(24, E.TargetFps());
      nextFpsCheck = now + 250;
    }
    if (now - last < want - 5) return;
    const dt = (now - last) / 1000; last = now;
    if (Gfx.full) { Gfx.resetGlyphs(); E.GlyphsLost(); }
    if (frames++ % 20 === 0) Gfx.quality(E.Quality());
    try { (globalThis.__frame || E.Frame)(dt); } catch (e) { if (failures++ < 5) console.error(e); }
  }
  function message(note, button, action) { $('start').style.display = ''; $('note').textContent = note; $('go').textContent = button; $('go').disabled = !action; $('go').onclick = $('start').onclick = action ? e => { e.stopPropagation(); action(); } : null; }

  async function play_() {
    unlockAudio();
    if (touch) { try { await document.documentElement.requestFullscreen({ navigationUI: 'hide' }); await screen.orientation.lock('landscape'); } catch (e) { /* el visor no lo permite: el juego gira solo */ } }
    $('start').style.display = 'none'; $('start').onclick = null; $('copy').hidden = true;
    layout(); last = 0; running = true; requestAnimationFrame(tick);
  }

  $('kbok').textContent = words.ok;
  message('', words.loading, null);
  layout();
  addEventListener('core-ready', async () => {
    try {
      if (!Gfx.start(canvas)) return message(words.no_webgl, words.reload, () => location.reload());
      const faces = [['P0', 'Barlow-Medium'], ['P1', 'BarlowCondensed-Bold'], ['P2', 'BarlowCondensed-ExtraBoldItalic']].map(([n, f]) => { const face = new FontFace(n, bytes('Fonts/' + f)); document.fonts.add(face); return face.load(); });
      const picture = async n => images.set(n, await createImageBitmap(new Blob([bytes(n)]), { imageOrientation: 'flipY', premultiplyAlpha: 'none' }));
      const saved = store.open().then(s => cloud.merge(s));
      const core = await loadCore(imports);
      heap = core.heap; Gfx.heap(heap); globalThis.__heapBytes = () => heap.u8().buffer.byteLength;
      await Promise.race([beside, pause(BESIDE_WAIT)]); closed = true;
      await Promise.all([...faces, ...[...files.keys()].filter(n => /^(MiniStadium|Athlete\/detail)/.test(n)).map(picture)]);
      for (const [n, v] of await saved) core.exports.Restore(n, v);
      E = globalThis.__E = core.exports; layout(); E.Boot(); E.Frame(.016);
      message(cloud.ready ? words.hint_cloud : store.works ? words.hint : words.no_storage, words.play, play_);
      copy.start();
    } catch (e) { console.error(e); message(words.error + ' ' + (e?.message || e), words.reload, () => location.reload()); }
  }, { once: true });
})();
