#!/usr/bin/env bash
# Vuelve a generar el cuerpo de los jugadores (Resources/Athlete/athlete.bytes y detail.jpg) a partir de la malla humana de MakeHuman. Ver LEEME.md.
#
#   MAKEHUMAN=<copia de github.com/makehumancommunity/makehuman> Tools/AthleteBuilder/construir.sh            todo (unos 6 minutos)
#   MAKEHUMAN=… Tools/AthleteBuilder/construir.sh --sin-tela    sin volver a simular la ropa (1 minuto): para retocar recortes, pesos, caras o textura
#
# Necesita gcc y un Python 3.13 con: pip install bpy numpy scipy pillow   (bpy es Blender como biblioteca; no hace falta instalar Blender)
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; root="$(cd "$here/../.." && pwd)"
export MAKEHUMAN="$(cd "${MAKEHUMAN:?falta la carpeta de MakeHuman}" && pwd)" TELA_SO="${TRABAJO:-$here/trabajo}/libtela.so"
mkdir -p "${TRABAJO:-$here/trabajo}"; cd "${TRABAJO:-$here/trabajo}"   # acá quedan las mallas intermedias (no se versionan)

step() { echo "— $1"; python3 "$here/$1.py" "${@:2}"; }

gcc -O3 -march=native -ffast-math -fopenmp -shared -fPIC -o libtela.so "$here/tela.c" -lm
if [ "${1:-}" != "--sin-tela" ]; then
  step ropa                                                                        # el cuerpo, en la pose de reposo y con los brazos abiertos
  step vestir short & a=$!; step vestir pantalon & b=$!; wait $a; wait $b          # cada prenda cae sobre el cuerpo; la de arriba, sobre la de abajo
  step vestir camiseta & a=$!; step vestir manga & b=$!; wait $a; wait $b
  step vestir saco                                                                  # el saco del DT, sobre el pantalón largo
fi
step piezas                                                                        # medias, botines, guantes y piel a la vista
step alta                                                                          # malla fina con toda la ropa y su lugar en la textura
step baja                                                                          # mallas livianas del juego, pesos y relieve de los pliegues
step caras                                                                         # dieciocho caras inventadas
step cabeza                                                                        # cabeza, cuello, casco del pelo y máscaras
step exporta "${DESTINO:-$root/Game/Assets/Football/Resources/Athlete}"
