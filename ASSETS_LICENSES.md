# Assets de terceros

Uso personal, sin monetización. Los audios los aportó el usuario (descargados de bibliotecas gratuitas); **el origen y la licencia salen de los
nombres de archivo y no están verificados** contra la página de cada sonido: confirmarlos antes de compartir el juego con otras personas.

| Archivo en `Game/Assets/Football/Resources/Audio/` | Original | Origen probable | Uso en el juego |
|---|---|---|---|
| `music_menu.mp3` | `substancial-latin-loop-brazil-154637.mp3` | Pixabay (autor «substancial») | Música de los menús; nunca en el partido ni en la pausa |
| `crowd_ambient.mp3` | `freesound_community-football-crowd-3-69245.mp3` | Pixabay / Freesound (comunidad) | Hinchada de fondo del partido (subida 15,5 dB el 25/12/2026: casi no se oía) |
| `canto_1.ogg`, `canto_2.ogg`, `canto_3.ogg` | Hechos para el juego con `Tools/ChantMaker/cantar.py` (25/12/2026) | **Propios**: voces sintetizadas y melodías nuevas, sin grabaciones de terceros | Cánticos de la tribuna cuando no se pueden cargar las grabaciones (la página web sin internet) |
| `crowd_cheer.mp3` | `vishiv-crowd-cheering-in-stadium-435357_1.mp3` | Pixabay (autor «vishiv») | Grito de gol |
| `boca_song_1.mp3` | `La12_QUIERO_QUEMAR_EL_GALLINERO.mp3` (aportado por el usuario) | Grabación de la hinchada «La 12»; **licencia desconocida, uso personal** | Ambiente de los partidos de Boca Juniors (se recortó el silencio inicial y final) |
| `boca_song_2.mp3` | `La12_Se_ores_soy_de_Boca_y_lo_sigo_a_todos_lados.mp3` (aportado por el usuario) | ídem | ídem |

| `boca_song_3.mp3`, `boca_song_4.mp3` | `La12_-_Canciones_de_Boca__Esta_es_la_barra_de_Boca.mp3`, `La12_-_SIEMPRE_ESTAR__A_TU_LADO_BOCA_JUNIORS_QUERIDO.mp3` (aportados por el usuario, 24/11/2026) | Hinchada «La 12»; **licencia desconocida, uso personal** | Partidos de Boca de local (prioridad) |
| `music_magalenha.mp3` | `Magalenha - Sergio Mendes.mp3` (aportado por el usuario) | Grabación comercial con derechos de autor; **solo uso personal, no distribuir** | Música de los menús (alterna con `music_menu.mp3`). También en la página web **privada** del usuario, por su pedido (D-231) |
| `songs/*.mp3` (13 temas) | Cómo olvidar (Los Auténticos Decadentes), Para no olvidar (Calamaro), Cuando yo muera (Rubén Rada), Estás para ganar (Johny Tolengo), No me arrepiento de este amor y Se me ha perdido un corazón (Gilda), Mi historia entre tus dedos (Grignani), Bad moon rising (Creedence), Y dale alegría a mi corazón (Fito Páez), Beso a beso (La Mona Jiménez), Una calle nos separa (Leo Dan), El negro José (Roberto Ternán), Dale vieja dale (Los Pugliese) — aportados por el usuario, 24/11/2026 | Grabaciones comerciales con derechos de autor; **solo uso personal, no distribuir ni publicar el APK** | Temas que suenan al azar durante los partidos |

| `music_chega_de_saudade.mp3`, `music_insensatez.mp3`, `music_garota_de_ipanema.mp3`, `music_desafinado.mp3`, `music_wave.mp3` | `Baila Nova - Chega de Saudade / Insensatez / Garota de Ipanema / Desafinado / Wave.mp3` (aportados por el usuario, 24/11/2026) | Grabaciones comerciales con derechos de autor; **solo uso personal, no distribuir** | Música de los menús (se elige cuáles suenan en Ajustes → Audio). También en la página web **privada** del usuario, por su pedido (D-231) |
| `goal_shout_south.mp3` | `Grito de Gol - Hinchada. (Audio) - Enzo Portillo.mp3` (aportado por el usuario, 27/12/2026) | Autor según el archivo: Enzo Portillo; **licencia desconocida, uso personal** | Grito en los goles del local en las canchas sudamericanas (D-318) |
| `europe_ambient.mp3`, `europe_cheer.mp3`, `europe_whistle.mp3`, `europe_final_whistle.mp3` | `TunePocket-Football-Soccer-Match-Ambiance / Football-Soccer-Goal-Crowd-Cheer / Referee-Wistle / World-Cup-Refery-Whistles -Preview.mp3` (aportados por el usuario, 27/12/2026) | TunePocket: **muestras de un catálogo pago, sin licencia y con la voz de marca de agua del sitio** (menos el silbato); **solo uso personal, no distribuir**. Para usarlas en serio hay que conseguir las versiones con licencia | Partidos con un club europeo de local (D-318) |

Los originales del 27/12/2026 están en `Tools/audios_originales`, con el script que los prepara.

Las canciones de los menús (`music_*.mp3`) llevan un `.meta` con el audio en modo *Streaming* (se lee del disco mientras suena en vez de descomprimirse entera: una canción de 8 minutos serían ~85 MB de memoria) y mono; Unity las recomprime al exportar.

Sin usar: «La colita» (La Sonora Colombiana) e «It's a heartache» (Bonnie Tyler) llegaron dañados (621 bytes, sin audio); si se vuelven a subir, basta agregarlos a `SongPaths` en `GameAudio.cs`.

Se recodificaron con ffmpeg a MP3 (hinchada, cánticos y temas: mono, 32 kHz, 64 kb/s, sin silencios en los extremos y a volumen parejo con `loudnorm` −20 LUFS; música de menús: estéreo, 44,1 kHz, 96 kb/s) para que pesen menos en el celular.

## Cuerpo de los jugadores

| Archivo | Origen | Licencia | Uso |
|---|---|---|---|
| `Game/Assets/Football/Resources/Athlete/athlete.bytes`, `detail.jpg` | Derivados con `Tools/AthleteBuilder` de la malla base, las formas, el esqueleto y los pesos de **MakeHuman**, https://github.com/makehumancommunity/makehuman (copia del 25/12/2026). La ropa, el pelo, las caras y la textura son propios | CC0 1.0 (sección C de su `LICENSE.md`: la malla base y los datos son de dominio público) | Cuerpo, ropa y cabezas de los jugadores en calidad MEDIA o más (D-222) |
| `ThirdParty/Quaternius_UniversalBaseCharacters/*` (modelos `Superhero_Male/Female_FullBody`) | Quaternius, «Universal Base Characters Kit» (versión gratuita), https://quaternius.com | CC0 1.0 (ver `License_Standard.txt` del pack) | **Ya no se usa**: era el cuerpo de los jugadores hasta D-222 |
| `ThirdParty/Quaternius_UniversalAnimationLibrary/UAL1_Standard*.glb` | Quaternius, «Universal Animation Library» (Standard), https://quaternius.com (subido por el usuario, 23/11/2026) | CC0 1.0 (ver `License.txt` del pack) | 43 animaciones (reposo, caminar, trotar, correr, salto, caída, golpes…) para reemplazar las procedurales; mismo esqueleto de 65 huesos que el cuerpo |


Las texturas del pack no se usan (el juego pinta por vértice con los colores de cada club); se quitaron del repositorio para no sumar 30 MB. Siguen en la descarga original.

## Animaciones de fútbol (Mixamo)

| Archivo | Origen | Licencia | Uso |
|---|---|---|---|
| `ThirdParty/Mixamo_Soccer/*.fbx` (unas 98 animaciones + `X Bot.fbx`; se quitaron 20 duplicados «- copia», idénticos byte a byte) | Mixamo (Adobe), descargadas por el usuario el 24/11/2026 | Términos de Mixamo: uso gratuito en proyectos propios; **no redistribuir las animaciones sueltas** | Patear, entradas, atajadas, estiradas, saque de banda, cabezazos y trote en 8 direcciones (a integrar al esqueleto del juego) |
| `Game/Assets/Football/Resources/Anim/clips.bytes` | Derivado de las animaciones de Mixamo de arriba con `Tools/mixamo/import_animations.py` (retargeteado a 20 huesos, recortado, sin malla) | Mismos términos de Mixamo; **solo uso personal, no redistribuir el archivo suelto** | 20 animaciones que mueven a los jugadores en el partido |

## Escudos de clubes (aportados por el usuario)

| Archivo | Origen | Licencia | Uso |
|---|---|---|---|
| `Game/Assets/MisEscudos/Resources/Crests/*.png` y las hojas `Game/Assets/escudos completos*.jfif` | Capturas aportadas por el usuario (24/11/2026, D-69); recortadas con `Tools/slice_crests.py` | **Marcas registradas de sus clubes**; sin licencia de redistribución | **Solo uso personal. El repositorio debe seguir siendo privado: no publicarlo ni compartir el APK con estos escudos.** |
| `Game/Assets/MisEscudos/Resources/Crests/platense.png`, `deportivo_madryn.png`, `mitre_santiago_del_estero.png` | Capturas de pantalla del celular aportadas por el usuario (30/11/2026: escudo de relieve de Platense, y los de Madryn y Mitre de Wikipedia); recortadas con `Tools/crop_crest_shot.py` (Platense reemplaza al recorte borroso anterior) | **Marcas registradas de sus clubes**; sin licencia de redistribución | **Solo uso personal** (igual que arriba). |

## Fotos de camisetas de clubes (aportadas por el usuario)

| Archivo | Origen | Licencia | Uso |
|---|---|---|---|
| `Game/Assets/MisCamisetas/Resources/Kits/*.png` (48 imágenes, reducidas a 360 px; originales en `Tools/camisetas_originales/`) | Fotos de productos y de prensa aportadas por el usuario el 30/11/2026 (varias llevan marcas de agua de sitios de fútbol) | **Imágenes y marcas registradas de terceros**; sin licencia de redistribución | **Solo uso personal y como referencia en pantalla** (el partido dibuja las camisetas con colores y diseños propios). El repositorio debe seguir siendo privado. |

## Cuerpos y cabezas de MakeHuman (entrada)

| Archivo en `Docs/entrada/makehuman/` | Origen | Licencia | Uso |
|---|---|---|---|
| `cabeza_02.obj`, `cabeza_03.obj`, `exports.obj` (+ `.mtl`), `models.mhm`, `brown_eye.png` | Creados por el usuario con MakeHuman 1.2.1 alpha (base y ojos del programa), https://static.makehumancommunity.org | La base y los recursos del sistema de MakeHuman son CC0 (los modelos exportados no llevan restricción); **a confirmar en la página del programa** | Referencia. Las cabezas que salieron de estos archivos se reemplazaron en D-222; ya no se usan en el juego |

## Cancha cerrada «Mini Stadium» (Sketchfab)

| Archivo | Origen | Licencia | Uso |
|---|---|---|---|
| `ThirdParty/MiniStadium/mini_stadium.fbx`, `Grass001_2K_Color.jpeg`, `Grass001_2K_Roughness.jpeg`, `b_san6_ardesia_nera_60x60_rt.jpeg` | Modelo «Mini Stadium» de **sparshgupta** en Sketchfab (descargado por el usuario el 08/12/2026; la URL exacta no se guardó: pegarla aquí) | **CC Attribution** (según la página de descarga; la versión de la licencia no figuraba). Hay que dar crédito al autor | El `.fbx` (441 000 triángulos) **no se usa en el juego**: queda como referencia fuera de `Game/`. De él salen las dos texturas reducidas a 512 px |
| `Game/Assets/Football/Resources/MiniStadium/court_grass.jpg`, `court_tile.jpg` | Reducción (512×512) de `Grass001_2K_Color.jpeg` y de `b_san6_ardesia_nera_60x60_rt.jpeg` | Igual que arriba; el origen de cada textura dentro del paquete **no está confirmado** (el nombre «Grass001» sugiere ambientCG, CC0, sin verificar) | Piso de césped y zócalo de baldosas de la cancha cerrada (3 contra 3); si faltan, el juego usa el verde liso de antes |

**Crédito:** «Mini Stadium» por sparshgupta (Sketchfab), CC Attribution.

## Datos de planteles extranjeros (Wikipedia)

| Archivo | Origen | Licencia | Uso |
|---|---|---|---|
| `Data/teams/continental.json` (y su copia en `Resources/`) | Tablas de plantel de los artículos de cada club en Wikipedia en inglés (https://en.wikipedia.org), descargadas en diciembre de 2026 | CC BY-SA 4.0 (https://creativecommons.org/licenses/by-sa/4.0/) | Nombres, dorsales, nacionalidad y línea de 50 clubes. Medias, puesto exacto y colores: estimación propia |
| `Data/teams/leagues.json` (y su copia en `Resources/`) y `Tools/DataGen/leagues_source.json` | Tablas de plantel y descripción breve de los artículos de clubes y jugadores en Wikipedia en inglés, consultadas el 26 y 27/12/2026 | CC BY-SA 4.0 | Nombres, dorsales, nacionalidad, línea y año de nacimiento de los clubes de Brasil, Uruguay, España, Inglaterra e Italia. Medias, puesto exacto y colores: estimación propia |

**Crédito:** colaboradores de Wikipedia.

## Tipografías

| Archivo | Origen | Licencia | Uso |
|---|---|---|---|
| `Game/Assets/Football/Resources/Fonts/Barlow-Medium.ttf`, `BarlowCondensed-Bold.ttf`, `BarlowCondensed-ExtraBoldItalic.ttf` | «Barlow», Copyright 2017 The Barlow Project Authors (Jeremy Tribby), https://github.com/google/fonts/tree/main/ofl/barlow y `ofl/barlowcondensed` (descargadas el 23/12/2026) | SIL Open Font License 1.1 (texto en `Barlow_OFL.txt`, junto a los archivos) | Textos, botones y títulos |
