#!/usr/bin/env bash
# Arma el juego completo como una sola página (Builds/potrero.html): se abre en el navegador del celular, sin instalar nada.
#
#   Tools/build-web.sh            versión para jugar (unos 2 minutos; la primera vez graba antes el uso del juego, 3 minutos más)
#   Tools/build-web.sh --perfil   vuelve a grabar qué código usa el juego (después de cambios grandes) y arma la página
#   Tools/build-web.sh --rapido   para probar cambios: compila en 1 minuto, pero el juego corre varias veces más lento
#   Tools/build-web.sh --probar   juega solo la página ya armada (partido, 3v3, carrera, guardado…) y avisa si algo falla
#   Tools/build-web.sh --arm      corre la página ya armada en un procesador de 32 bits emulado, como el del Galaxy A13 (hacerlo antes de cada entrega)
#
# Necesita .NET 8 con «dotnet workload install wasm-tools», Python 3 y, para grabar y probar, Node con Playwright.
# Para --arm: apt-get install qemu-user-static libc6-armhf-cross libstdc++6-armhf-cross libatomic1-armhf-cross
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
web="$root/Web"; out="$root/Builds"; assets="$root/Game/Assets/Football/Resources"
mkdir -p "$out"

publish() { # nombre de la compilación, archivo de salida, opciones de dotnet…, y «--» antes de las del empaquetador
  local name="$1" page="$2"; shift 2
  local options=(); while [ $# -gt 0 ] && [ "$1" != "--" ]; do options+=("$1"); shift; done; [ $# -gt 0 ] && shift
  dotnet publish "$web/PotreroWeb.csproj" -c Release --nologo -v quiet "${options[@]}" \
    "-p:IntermediateOutputPath=obj/$name/" "-p:OutputPath=bin/$name/" -o "$web/bin/$name-publish"
  python3 "$web/bundle.py" "$web/bin/$name/AppBundle" "$web" "$assets" "$page" "$@"
}

arm() { # página
  local version=v22.12.0 dir="$web/bin/arm"; local name="node-$version-linux-armv7l"
  if [ ! -x "$dir/$name/bin/node" ]; then
    mkdir -p "$dir"
    (cd "$dir" && curl -sSfO "https://nodejs.org/dist/$version/$name.tar.xz" && curl -sSf "https://nodejs.org/dist/$version/SHASUMS256.txt" | grep "$name.tar.xz" | sha256sum -c --quiet - && tar xf "$name.tar.xz" && rm "$name.tar.xz")
  fi
  node "$web/arm.mjs" "$1" "$dir/$name/bin/node"
}

# Huella del código que corre en la página: si cambia, el perfil quedó viejo.
code_mark() { (cd "$web/.." && find Core Game/Assets/Football/Runtime Web -name '*.cs' -not -path '*/obj/*' -not -path '*/bin/*' -print0 | sort -z | xargs -0 sha256sum | sha256sum | cut -c1-16); }

play() { # página, segundos por sesión, y si se graba el perfil
  local pids=() failed=0 plan
  for plan in partido entrada campeon final rendimiento cancha festejo carrera menus motor ${4:-}; do
    while (( $(jobs -rp | wc -l) >= 10 )); do sleep .3; done # cada una abre un navegador: más de diez a la vez agotan la memoria de la computadora
    node "$web/sesion.js" "$1" "$plan" --segundos "$2" ${LIMITE:+--memoria "$LIMITE"} ${3:+--perfil "$3/$plan.aotprofile"} ${TEXTOS:+--revisar "$TEXTOS/$plan.jsonl"} > "$out/sesion-$plan.log" 2>&1 & pids+=($!)
  done
  for pid in "${pids[@]}"; do wait "$pid" || failed=1; done
  for plan in partido entrada campeon final rendimiento cancha festejo carrera menus motor ${4:-}; do tail -n 3 "$out/sesion-$plan.log"; done
  return $failed
}

case "${1:-}" in
  --rapido) publish rapido "$out/potrero-rapido.html" -p:RunAOTCompilation=false; exit ;;
  --probar) TEXTOS="$out/textos"; mkdir -p "$TEXTOS"; rm -f "$TEXTOS"/*.jsonl; bien=0
    LIMITE=256 play "$out/potrero.html" 60 "" "cantos musica recursos guardado nube copia memoria teclado retomar pendiente salir version ajustes previa informe cambios pases mercado gestion offside tabla penales faltas tiros tanda pateadores obras entradas finales amargos tecnicos titular entreno pared formaciones arquero clubtorneo tribunas pretemporada estadisticas var previo contrato estadios pintura clasicos deudas posiciones completo" || bien=1 # 256 MB: lo que puede dar un teléfono de 32 bits (D-229)
    python3 "$web/revisar_textos.py" "$TEXTOS"/*.jsonl || bien=1; exit $bien ;; # textos descentrados, salidos de su recuadro o encimados (D-328)
  --arm) arm "$out/potrero.html"; exit ;;
  --perfil) rm -rf "$web/perfil" "$web/obj/completo" "$web/bin/completo" ;; # la compilación no se entera de que cambió el perfil: se rehace entera
esac

if [ ! -d "$web/perfil" ]; then
  publish perfil "$out/potrero-perfil.html" -p:RunAOTCompilation=false -p:GrabarPerfil=true -- --perfil
  mkdir -p "$out/perfil"
  play "$out/potrero-perfil.html" 60 "$out/perfil"
  code_mark > "$out/perfil/codigo.txt"
  mv "$out/perfil" "$web/perfil"
fi
# Solo se compila a código nativo lo que está en el perfil; lo que se agregó después corre interpretado y puede duplicar el costo de cada cuadro (D-282).
[ "$(code_mark)" = "$(cat "$web/perfil/codigo.txt" 2>/dev/null)" ] || echo "AVISO: el código cambió desde que se grabó el perfil. Lo nuevo corre más lento: para entregar, Tools/build-web.sh --perfil"
publish completo "$out/potrero.html" -p:RunAOTCompilation=true
