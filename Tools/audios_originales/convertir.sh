#!/usr/bin/env bash
# Prepara los audios que aportó el usuario el 27/12/2026 (D-318): mono, 32 kHz y 64 kb/s como los demás, a volumen parejo con los sonidos que ya tiene el juego.
# Si se consigue una versión mejor de alguno, basta reemplazar el original con el mismo nombre y correr esto.
# Uso: Tools/audios_originales/convertir.sh        (requiere ffmpeg)
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
out="$here/../../Game/Assets/Football/Resources/Audio"

# convertir <original> <destino> <filtros>
convertir() {
  ffmpeg -v error -y -i "$here/$1" -map 0:a -map_metadata -1 -af "$3" -ac 1 -ar 32000 -c:a libmp3lame -b:a 64k "$out/$2"
  echo "$2 <- $1"
}

# El grito sudamericano entra con el gol (sin la décima de silencio del principio) y se apaga solo: el original termina cortado.
convertir "Grito de Gol - Hinchada. (Audio) - Enzo Portillo.mp3" goal_shout_south.mp3 "atrim=start=0.1,asetpts=PTS-STARTPTS,volume=3.5dB,afade=t=out:st=4.1:d=0.8"
# El festejo europeo, sin el murmullo previo, para que estalle junto con el gol.
convertir "TunePocket-Football-Soccer-Goal-Crowd-Cheer-Preview.mp3" europe_cheer.mp3 "atrim=start=1.05,asetpts=PTS-STARTPTS,volume=1.5dB,alimiter=limit=0.8:level=0,afade=t=in:d=0.08"
convertir "TunePocket-Football-Soccer-Match-Ambiance-Preview.mp3" europe_ambient.mp3 "volume=-1dB"
convertir "TunePocket-Referee-Wistle-Preview.mp3" europe_whistle.mp3 "atrim=end=2,volume=-1dB"
convertir "TunePocket-World-Cup-Refery-Whistles-Preview.mp3" europe_final_whistle.mp3 "atrim=end=5.2,volume=-1.5dB"
