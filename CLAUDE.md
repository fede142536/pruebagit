# CLAUDE.md — Juego de fútbol móvil (gestión + partidos)

Videojuego de fútbol para **Android** (objetivo actual: Samsung Galaxy A13, gama baja; iOS queda para cuando haya un Mac): **Modo Carrera** (gestión tipo Football Manager) + **partidos 3D jugables** (tipo FIFA/PES). Uso personal: sin monetización, sin anuncios, offline-first.

Documentos de referencia: `Docs/GDD.md`, `Docs/ARCHITECTURE.md`, `Docs/ROADMAP.md`, `Docs/DECISIONS.md`, `Docs/BALANCE.md`. `ASSETS_LICENSES.md` se crea cuando haya assets que registrar.

## Estado actual

**Fase 0 completada. Fase 1 (corte vertical jugable): núcleo hecho y probado; la capa Unity está escrita pero sin ejecutar en Unity** (D-03 aprobada; el usuario tiene PC con Windows y un Galaxy A13). Falta que el usuario la pruebe y reporte mediciones y sensaciones. **Por pedido explícito del usuario (D-16, D-20), el núcleo de las Fases 2–4 (gestión, `MatchSim`, competiciones, migraciones, orquestador `Career`) ya existe en `Core/` con pruebas, y las pantallas de Modo Carrera y Torneo están escritas en Unity sin probar.** **Modo Carrera ampliado estilo Football Manager (D-131 a D-148, D-196 a D-198, D-202 a D-204, D-244, D-247 a D-249, D-253, D-256 a D-259, D-265 a D-272, D-277, D-281, D-283, D-285, D-291, D-292, D-295, D-301 a D-304, D-313 a D-368): entrenamiento, directiva, informes, médico, vestuario, agentes, selección, ojeo, mercado de técnicos, contratos del DT con exigencias, asistente, estadísticas de los jugadores, instrucciones, cansancio real y rotación, IA con vida propia, prensa, clásicos, pretemporada, mantenimiento del estadio, clubes en rojo con sanciones, clásicos con fiesta, árbitros con estilo, césped que se gasta, viajes con altura y torneo de reserva; núcleo probado (1763 pruebas), pantallas Unity sin ejecutar.** El juego se llama **Fútbol de Primera** (D-227; antes POTRERO, que sigue en nombres internos, archivos y carpetas para no perder partidas). **No se avanza de fase sin confirmación explícita del usuario.** Al terminar cada fase: ejecutar pruebas, resumir qué funciona y qué no, y detenerse.

## Comandos

| Acción | Comando | Disponible desde |
|---|---|---|
| Compilar el núcleo | `dotnet build Core/Core.sln` | Fase 0 ✅ |
| Pruebas del núcleo | `dotnet test Core/Core.sln` | Fase 0 ✅ |
| DLL del núcleo para Unity | `Tools/build-core.sh` (copia a `Game/Assets/Plugins/Core/`) | Fase 0 ✅ |
| Simulación masiva headless | `dotnet run -c Release --project Tools/HeadlessSim -- --matches 1000 --seed 1` (opciones: `--difficulty`, `--away-difficulty`, `--rating`, `--home-support 1`, `--rain`, `--ascii 12`, `--var`, `--referee 0-3`, `--wear 0-1`, `--altitude metros`, `--away-drain 1.35`, `--dump-config ruta`, `--config ruta`) | Fase 1 ✅ |
| Simulador rápido (`MatchSim`) con las mismas métricas | `dotnet run -c Release --project Tools/HeadlessSim -- --sim --matches 1000 --seed 1` | Fase 2 ✅ |
| Regenerar archivos de balance | `--dump-config`, `--indoor --dump-config`, `--dump-sim-config`, `--dump-finance-config`, `--dump-management-config`, `--dump-career-config` (cada uno con la ruta en `Data/balance/`) | ✅ |
| Alineaciones y torneo entre equipos de un archivo | `dotnet run -c Release --project Tools/HeadlessSim -- --teams Data/teams/argentina.json --matches 10` | Fase 1 ✅ |
| Juego completo en una sola página web (`Builds/potrero.html`; `--rapido` para probar cambios, `--probar` la juega sola, `--arm` la corre en 32 bits como el A13: ambas antes de cada entrega, D-216; `--probar` también revisa que no haya textos descentrados ni con letra ilegible, D-328, D-329; si avisa que el perfil quedó viejo, `--perfil`, D-282) | `Tools/build-web.sh` (necesita `dotnet workload install wasm-tools`) | ✅ |
| Malla del jugador sin Unity (triángulos, pesos, costuras) | `dotnet run --project Tools/SkinCheck` (procedural) y con `-- --athlete Game/Assets/Football/Resources/Athlete/athlete.bytes` (cuerpo real) | ✅ |
| Regenerar el cuerpo real de los jugadores (D-222) | `MAKEHUMAN=<copia del repositorio> Tools/AthleteBuilder/construir.sh` (ver su `LEEME.md`) | ✅ |
| Pruebas Unity (EditMode/PlayMode) | desde el editor, o `Unity -runTests -batchmode -projectPath Game` | Fase 1 |
| Benchmark reproducible | escena `Game/Benchmark` + script `Tools/benchmark.md` | Fase 1 |

El entorno de nube **no trae Unity ni .NET SDK preinstalados**; el SDK de .NET 8 se instala con `apt-get update && apt-get install -y dotnet-sdk-8.0` (los hosts de Microsoft están bloqueados, el repositorio de Ubuntu no). Unity no se puede instalar aquí. Lo que no se pueda ejecutar aquí (compilar Unity, medir FPS, probar el control táctil) se entrega con los pasos exactos que debe ejecutar el usuario en su máquina. Nunca se declara verificado algo que no se ejecutó.

## Arquitectura (resumen; detalle en `Docs/ARCHITECTURE.md`)

- `Core/` — C# puro (netstandard2.1), **sin dependencias de Unity**. Dominio (incluido el contrato del partido en `Domain/Match`), `Management`, `Competitions`, `Career`, `MatchSim`, `MatchCore`, `Persistence`, `Common`. Se prueba con `dotnet test`.
- `Game/Assets/Football/` — capa Unity (`Runtime/` presentación, UI y entrada; `Editor/` scripts del editor). Solo **lee** el estado del núcleo (`MatchSnapshot`) y le envía comandos (`MatchInput`). El proyecto de Unity en sí lo crea el usuario con Unity Hub y se le copian `Assets/Football` y `Assets/Plugins` (ver `Docs/COMO_PROBAR_EN_ANDROID.md`).
- `Game/Assets/Plugins/Core/Football.Core.dll` — DLL del núcleo **versionada**: regenerarla con `Tools/build-core.sh` y confirmarla en cada cambio de `Core/`.
- `Web/` — versión web (D-215): `Unity/` reemplaza lo que el juego usa de UnityEngine y compila `Runtime/` y `Core/` sin tocarlos a WebAssembly; `gl.js` y `host.js` son la página. Si `Runtime/` empieza a usar algo nuevo de Unity, sumarlo ahí.
- `Tests/` — NUnit para el núcleo.
- `Docs/` — documentación viva.

Reglas:
1. Dependencias en un solo sentido: `Game → Core`. Nunca al revés.
2. Comunicación entre sistemas por **eventos/mensajes e interfaces**, no por referencias directas.
3. **Todo el azar** pasa por el RNG con semilla inyectable (`Core/Common`). Prohibido `System.Random` o `UnityEngine.Random` en lógica de juego.
4. Un solo modelo de datos de jugador/equipo compartido por gestión, simulación rápida y partido 3D.
5. Balance y configuración en datos (JSON/ScriptableObject), **sin números mágicos**.
6. Sin lógica de negocio en `MonoBehaviour`; sin `Find*` ni búsquedas costosas en `Update`.
7. Cero allocations por frame durante el partido (pooling, structs, buffers reutilizados).

## Convenciones de código

- Legibilidad primero: nombres claros, funciones cortas, una responsabilidad por clase.
- Comentarios XML (`/// <summary>`) en toda clase y método público: propósito, parámetros, retorno.
- Textos de interfaz siempre desde archivos de recursos (es/en); nunca incrustados en código.  En español, siempre de «vos» (D-329).
- Toda lógica del núcleo lleva pruebas unitarias. Las pruebas de balance se expresan como datos medibles, no opiniones.

## Contenido y licencias

- **Escudos reales: solo si los pone el usuario** (D-66): no se agrega ninguno por iniciativa propia (los PNG que subió el usuario están versionados en `Game/Assets/MisEscudos` por su pedido, D-69: repositorio privado, solo uso personal); `CrestLibrary` usa los PNG de `Assets/MisEscudos/Resources/Crests` de su proyecto (ver `Docs/COMO_AGREGAR_ESCUDOS.md`) y, si no hay imagen, el escudo procedural. **Sin otros logotipos ni diseños oficiales.** Por pedido explícito del usuario (D-12), `Data/teams/argentina.json` tiene nombres reales de jugadores de los 30 clubes de Primera con medias **estimadas por nosotros**; es para uso personal. El juego debe seguir funcionando sin ese archivo (equipos ficticios de reserva). Tras editarlo, `Tools/build-core.sh` lo copia a `Game/Assets/Football/Resources/teams.json` (una prueba verifica que coinciden). Las ligas de Brasil, Uruguay, España, Inglaterra e Italia (D-314) están en `Data/teams/leagues.json` y `continental.json`: se regeneran con `python3 Tools/DataGen/league_teams.py` (lo que se edita a mano, en `league_clubs.py`). El estadio de cada club (D-341) está en `Data/teams/stadiums.json`: un club nuevo necesita su entrada.
- Solo assets con licencia clara (CC0/MIT o equivalente), registrados en `ASSETS_LICENSES.md` (fuente, autor, licencia, URL, fecha).
- La capa de arte es intercambiable: la lógica no depende de modelos, texturas ni audio concretos.

## Entrega al usuario

- El usuario actualiza su proyecto de Unity descargando el ZIP de la rama. **Copiar carpetas encima de las viejas le mezcló versiones**
  (errores CS0111 por archivos duplicados). En cada entrega, indicarle que use `ACTUALIZAR_JUEGO.bat` (en la raíz del repositorio:
  sincroniza `Assets/Football` y `Assets/Plugins/Core` con `robocopy /MIR`, borrando archivos que ya no existen). Si se renombra o
  elimina un archivo de `Game/Assets`, mencionarlo explícitamente.
- Su proyecto está en `C:\Users\Charly\Juego de futbol` (Unity 6.6, plantilla Universal 3D con Input System).
- Versión para Windows (notebook con Intel HD Graphics 4000, sin Unity): `CONSTRUIR_WINDOWS.bat` deja `Builds\POTRERO_Windows.zip`; pasos en `Docs/COMO_PROBAR_EN_WINDOWS.md` (D-111).
- Versión para el navegador del celular, sin notebook: página privada en claude.ai; pasos en `Docs/COMO_JUGAR_EN_EL_NAVEGADOR.md` (D-215). Sin los escudos ni las fotos que aportó el usuario; los temas de las hinchadas (D-226), los sonidos de cada continente (D-318) y las canciones de los menús (D-231) sí, por su pedido: van al lado, en `Builds/cantos` y `Builds/musica`, y se suben con la página junto con `Builds/recursos` (D-233: sonidos e imágenes que pesan; la página sola no puede pasar de 16 MB). Para descargarla se entrega `Builds/potrero-completo.html`, un solo archivo con ese audio adentro (D-368). **Nunca hacerla pública ni compartirla.**

## Flujo de trabajo y git

- Commits pequeños y descriptivos, pruebas verdes antes de cada commit.
- Una rama por hito cuando el entorno lo permita; en sesiones de nube se desarrolla en la rama que asigne la sesión y cada hito se marca con un tag (`fase-0`, `fase-1`, …).
- Decisiones relevantes → `Docs/DECISIONS.md`. Máximo 5 preguntas agrupadas al usuario cuando el coste de error sea alto; en lo demás, decidir con criterio y documentar.
- Idioma de documentación y comunicación: español. Código e identificadores: inglés.
