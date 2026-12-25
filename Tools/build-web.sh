#!/usr/bin/env bash
# Arma el juego completo como una sola página (Builds/potrero.html): se abre en el navegador del celular, sin instalar nada.
#
#   Tools/build-web.sh            versión para jugar (unos 2 minutos; la primera vez graba antes el uso del juego, 3 minutos más)
#   Tools/build-web.sh --perfil   vuelve a grabar qué código usa el juego (después de cambios grandes) y arma la página
#   Tools/build-web.sh --rapido   para probar cambios: compila en 1 minuto, pero el juego corre varias veces más lento
#   Tools/build-web.sh --probar   juega solo la página ya armada (partido, 3v3, carrera, guardado…) y avisa si algo falla
#
# Necesita .NET 8 con «dotnet workload install wasm-tools», Python 3 y, para grabar y probar, Node con Playwright.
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

play() { # página, segundos por sesión, y si se graba el perfil
  local pids=() failed=0 plan
  for plan in partido cancha carrera menus motor ${4:-}; do
    node "$web/sesion.js" "$1" "$plan" --segundos "$2" ${3:+--perfil "$3/$plan.aotprofile"} > "$out/sesion-$plan.log" 2>&1 & pids+=($!)
  done
  for pid in "${pids[@]}"; do wait "$pid" || failed=1; done
  for plan in partido cancha carrera menus motor ${4:-}; do tail -n 3 "$out/sesion-$plan.log"; done
  return $failed
}

case "${1:-}" in
  --rapido) publish rapido "$out/potrero-rapido.html" -p:RunAOTCompilation=false; exit ;;
  --probar) play "$out/potrero.html" 45 "" "guardado nube"; exit ;;
  --perfil) rm -rf "$web/perfil" ;;
esac

if [ ! -d "$web/perfil" ]; then
  publish perfil "$out/potrero-perfil.html" -p:RunAOTCompilation=false -p:GrabarPerfil=true -- --perfil
  mkdir -p "$out/perfil"
  play "$out/potrero-perfil.html" 60 "$out/perfil"
  mv "$out/perfil" "$web/perfil"
fi
publish completo "$out/potrero.html" -p:RunAOTCompilation=true
