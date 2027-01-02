#!/usr/bin/env python3
"""Junta la publicación de WebAssembly y la página en UN solo archivo HTML, sin nada que cargar de afuera.
Uso: bundle.py <AppBundle> <carpeta Web> <carpeta Resources> <salida.html> [--perfil]   (--perfil: graba qué métodos usa el juego)
La página marca con <!--ENGINE--> dónde va el motor y con <!--RESOURCES--> los datos; el motor queda como loadCore(funciones) -> { exports, heap }."""
import base64, gzip, json, shutil, re, sys
from pathlib import Path


def module(src: str, name: str) -> str:
    """Convierte un módulo de .NET en una función que devuelve lo que exportaba (en un artefacto no se pueden importar archivos)."""
    src = re.sub(r"//# sourceMappingURL=.*", "", src).replace("import.meta.url", '"https://potrero.invalid/_framework/' + name + '"')
    exports = []

    def take(m):
        for part in m.group(1).split(","):
            a, _, b = part.strip().partition(" as ")
            exports.append((b or a, a))
        return ""

    src = re.sub(r"export\{([^}]*)\};?", take, src)
    src, n = re.subn(r"export default (\w+);?", lambda m: exports.append(("default", m.group(1))) or "", src)
    assert exports, "sin exportaciones: " + name
    return "(()=>{" + src + "\nreturn{" + ",".join(json.dumps(k) + ":" + v for k, v in exports) + "}})()"


# Lo que va en la página. Quedan afuera a propósito los escudos y las fotos de camisetas.
# Los temas de las hinchadas y los sonidos de cada continente (carpeta «cantos», D-226 y D-318) y las canciones de los menús («musica», D-231) van al lado: la página es privada, para uso personal de quien los aportó.
TEXTS = "career continental crowd_words events finance leagues management match match_indoor matchsim news_en news_es sponsors stadiums teams player_refs ui_en ui_es view_tuning".split()
BINARIES = ["MiniStadium/friendly_ground.jpg", "Anim/clips.bytes", "Athlete/athlete.bytes", "Athlete/detail.jpg",
            "Fonts/Barlow-Medium.ttf", "Fonts/BarlowCondensed-Bold.ttf", "Fonts/BarlowCondensed-ExtraBoldItalic.ttf",
            "Audio/canto_1.ogg", "Audio/canto_2.ogg", "Audio/canto_3.ogg"]
# Al lado, en «recursos», y se bajan mientras abre la página (D-233): la página sola no puede pasar de 16 MB. Acá va solo lo que el juego sabe reemplazar si no llega
# (hinchada sintética, piso liso, otra canción); lo que hace falta sí o sí queda adentro.
BESIDE = ["MiniStadium/court_grass.jpg", "MiniStadium/court_tile.jpg", "Audio/crowd_ambient.mp3", "Audio/crowd_cheer.mp3", "Audio/music_menu.mp3"]
LIMIT, SPARE = 16 * 1024 * 1024, 512 * 1024


def resources(root: Path) -> str:
    parts = []
    for n in TEXTS:
        text = json.dumps(json.loads((root / (n + ".json")).read_text(encoding="utf-8-sig")), ensure_ascii=False, separators=(",", ":")).replace("<", "\\u003c")
        parts.append('<script type="text/plain" class="res" data-k="t" data-n="%s">%s</script>' % (n, text))
    for n in BINARIES:
        parts.append('<script type="text/plain" class="res" data-k="b" data-n="%s">%s</script>' % (n.rsplit(".", 1)[0], base64.b64encode((root / n).read_bytes()).decode()))
    return "\n".join(parts)


def pack(html: str, assets: Path, tracks: list, out: Path):
    """La versión para descargar (D-368): la misma página con todo lo que va al lado adentro, porque abierta como archivo suelto no puede leer otros."""
    parts = "".join('<script type="text/plain" class="pack" data-n="%s">%s</script>\n' % (p.relative_to(assets).with_suffix("").as_posix(), base64.b64encode(p.read_bytes()).decode())
                    for p in tracks + [assets / n for n in BESIDE])
    mark = '<script type="application/json" id="songs">'
    assert html.count(mark) == 1, mark
    out.write_text(html.replace(mark, parts + mark), encoding="utf-8")
    print(out, round(out.stat().st_size / 1048576, 1), "MB")


def main():
    bundle, web, assets, out = (Path(a) for a in sys.argv[1:5])
    fw = bundle / "_framework"
    boot = json.loads((fw / "blazor.boot.json").read_text())
    res = boot["resources"]
    files = list(res["wasmNative"]) + list(res["assembly"]) + [f for v in res.get("vfs", {}).values() for f in v]
    js = (fw / "dotnet.js").read_text()
    for var, mod in (("e", "runtime"), ("t", "native")):
        js, n = re.subn(r"import\(%s\.resolvedUrl\)" % var, "Promise.resolve(PotreroModules.%s)" % mod, js)
        assert n == 1, "cambió dotnet.js: revisar el empaquetado"
    # El motor va comprimido y el navegador lo abre al arrancar (D-297): en la página pesa menos de la mitad.
    parts = ['<script type="text/plain" class="bin" data-n="%s">%s</script>' % (f, base64.b64encode(gzip.compress((fw / f).read_bytes(), 9, mtime=0)).decode()) for f in files]
    parts.append("<script type=module>\nconst PotreroModules={};\nPotreroModules.runtime=" + module((fw / "dotnet.runtime.js").read_text(), "dotnet.runtime.js").replace("</script", "<\\/script")
                 + ";\nPotreroModules.native=" + module((fw / "dotnet.native.js").read_text(), "dotnet.native.js").replace("</script", "<\\/script")
                 + ";\nconst{dotnet}=" + module(js, "dotnet.js").replace("</script", "<\\/script")
                 + ";\nconst BOOT=" + json.dumps(boot) + """;
globalThis.loadCore=async functions=>{
  const bin=n=>{const e=document.querySelector('.bin[data-n="'+n+'"]'),s=atob(e.textContent),b=new Uint8Array(s.length);for(let i=0;i<s.length;i++)b[i]=s.charCodeAt(i);e.remove();return new Blob([b]).stream().pipeThrough(new DecompressionStream('gzip'))};
  const names=[...document.querySelectorAll('.bin')].map(e=>e.dataset.n);
  const rt=await dotnet.withResourceLoader((type,name)=>{
    if(type==='manifest'||name.endsWith('blazor.boot.json'))return Promise.resolve(new Response(JSON.stringify(BOOT),{headers:{'content-type':'application/json'}}));
    const n=names.find(x=>x===name||x.endsWith('/'+name)||name.endsWith(x));
    return n?Promise.resolve(new Response(bin(n),{headers:{'content-type':n.endsWith('.wasm')?'application/wasm':'application/octet-stream'}})):undefined;
  })PROFILE.create();
  rt.setModuleImports('potrero',functions);
  await rt.runMain('Potrero.dll',[]).catch(()=>{});
  return{exports:(await rt.getAssemblyExports('Potrero.dll')).Football.Web.WebHost,heap:{u8:()=>rt.localHeapViewU8(),i32:()=>rt.localHeapViewI32(),f32:()=>rt.localHeapViewF32()}};
};
dispatchEvent(new Event('core-ready'));
</script>""")
    profile = ".withConfig({aotProfilerOptions:{writeAt:'Football.Web.WebHost::StopProfile',sendTo:'Football.Web.WebHost::DumpProfile'}})" if "--perfil" in sys.argv else ""
    parts[-1] = parts[-1].replace("PROFILE.create()", profile + ".create()")
    html = (web / "page.html").read_text(encoding="utf-8")
    songs = sorted(assets.glob("Audio/boca_song_*.mp3")) + sorted(assets.glob("Audio/songs/*.mp3")) + sorted(assets.glob("Audio/europe_*.mp3")) + [assets / "Audio/goal_shout_south.mp3"]
    music = [m for m in sorted(assets.glob("Audio/music_*.mp3")) if "Audio/" + m.name not in BESIDE]
    for folder, tracks in (("cantos", songs), ("musica", music), ("recursos", [assets / n for n in BESIDE])):
        (out.parent / folder).mkdir(exist_ok=True)
        for t in tracks:
            shutil.copyfile(t, out.parent / folder / t.name)
    listed = '<script type="application/json" id="songs">%s</script>\n' % json.dumps([str(s.relative_to(assets).with_suffix("")) for s in songs + music])
    listed += '<script type="application/json" id="beside">%s</script>\n' % json.dumps({n.rsplit(".", 1)[0]: "recursos/" + Path(n).name for n in BESIDE})
    for mark, text in (("/*DATA:gl*/", (web / "gl.js").read_text(encoding="utf-8")), ("/*DATA:host*/", (web / "host.js").read_text(encoding="utf-8")),
                       ("<!--RESOURCES-->", listed + resources(assets)), ("<!--ENGINE-->", "\n".join(parts))):
        assert html.count(mark) == 1, mark
        html = html.replace(mark, text)
    out.write_text(html, encoding="utf-8")
    if out.name == "potrero.html":
        pack(html, assets, songs + music, out.with_name("potrero-completo.html"))
    size = out.stat().st_size
    print(out, round(size / 1048576, 1), "MB · quedan", (LIMIT - size) // 1024, "KB")
    if size > LIMIT - SPARE:
        print("AVISO: la página está por pasar el límite de 16 MB: mover algo más a BESIDE", file=sys.stderr)


main()
