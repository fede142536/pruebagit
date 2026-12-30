# Decisiones (ADR ligeras)

Formato: contexto → decisión → consecuencias. Estado: **Propuesta** hasta que el usuario apruebe el plan (D-01 a D-06 quedaron aprobadas e implementadas al avanzar el proyecto, salvo lo que cada una señala).

## D-01 · Motor y lenguaje — Aceptada (implementada)
**Decisión:** Unity (LTS vigente; propongo Unity 6 LTS), C#, URP.
**Por qué:** un solo código para Android e iOS, ecosistema móvil maduro (Addressables, UI Toolkit, Test Framework), herramientas de perfilado y C# compartible con el núcleo. Alternativas descartadas: Unreal (más pesado en móvil y memoria, C++ aumenta el coste de iterar en solitario), Godot (menos tooling 3D móvil y de perfilado, ecosistema más pequeño para este alcance).
**Consecuencias:** el editor de Unity no está en el entorno de nube; la capa Unity solo se compila y prueba en la máquina del usuario.

## D-02 · Núcleo en C# puro y empaquetado — Aceptada (DLL versionada, ver D-09)
**Decisión (cerrada en Fase 0):** `Core` como proyecto .NET `netstandard2.1` (C# 9, compatible con Unity 6), sin paquetes NuGet, probado con NUnit/`dotnet test` en CI. En Unity se consume como **DLL precompilada**: `Tools/build-core.sh` la genera y copia a `Game/Assets/Plugins/Core/`. Se descartó asmdef porque Unity compilaría las carpetas `obj/` y `bin/` y no admite recursos embebidos; por eso las migraciones SQL son código C#, no archivos `.sql`.
**Convención reforzada por el compilador:** todo miembro público requiere comentario XML (CS1591 es error).
**Por qué:** verificabilidad en CI sin editor y límites de dependencia que el compilador hace cumplir.
**Consecuencias:** sin APIs de Unity en `Core` (vectores propios `Vec2/Vec3` en structs).

## D-03 · Motor de partido en tiempo real sin PhysX (`MatchCore`) — Aceptada por el usuario
**Contexto:** el prompt original coloca el motor 3D jugable dentro de `/Game/Match` (Unity) y deja el estadístico en `Core/MatchSim`.
**Decisión:** añadir `Core/MatchCore`: física del balón, movimiento, reglas, árbitro e IA en C# puro con paso fijo de 60 Hz. `Game/Match` solo dibuja un snapshot por tick.
**Por qué:**
- *Determinismo y pruebas:* PhysX no es determinista ni se ejecuta sin Unity.
- *Calibración:* permite simular miles de partidos headless para alinear *Jugar/Ver* con *Simular* (requisito de la sección 10 del prompt).
- *Rendimiento móvil:* control total de allocations y de coste por tick.
**Costo:** escribir física del balón y colisiones simples propias. Es asumible: el fútbol necesita pocas colisiones (balón-suelo, balón-poste/larguero, jugador-jugador simplificado).
**Alternativa:** física de Unity con ajustes — más rápido al inicio, pero pierde determinismo, pruebas y calibración.

## D-04 · Persistencia — Aceptada (SQLite en pruebas y `CareerFile` en el teléfono)
**Decisión:** SQLite con migraciones numeradas y repositorios tras interfaces. Librería concreta (p. ej. `sqlite-net` con SQLitePCLRaw) a validar con un spike en Android e iOS en la Fase 0.
**Avance (Fase 0):** el núcleo no depende de ningún proveedor: repositorios y migrador usan `System.Data.Common` (`DbConnection`). Las pruebas usan `Microsoft.Data.Sqlite`; en Unity/Android habrá que proporcionar una `DbConnection` equivalente.
**Pendiente (requiere Unity y el Galaxy A13):** spike que demuestre abrir, migrar y leer la base en el dispositivo. Candidatos: Mono.Data.Sqlite o `Microsoft.Data.Sqlite` con SQLitePCLRaw y binarios nativos Android (arm64-v8a/armeabi-v7a). Plan B: JSON versionado + SQLite solo para consultas pesadas.

## D-05 · Determinismo — Aceptada
**Decisión:** semilla única, flujos derivados por subsistema, paso fijo. Se garantiza reproducibilidad **dentro de la misma plataforma y build**; no entre arquitecturas de CPU distintas (coma flotante).
**Consecuencia:** los guardados no dependen de reproducir una simulación; guardan estado, no semillas de replay.

## D-06 · Base de datos ficticia e importador — Reemplazada en parte (el importador no existe; por pedido del usuario hay nombres reales, D-12/D-37/D-66)
**Decisión:** datos por defecto 100 % inventados en `Data/` (JSON), con esquema validado. `Tools/DbImporter` importa CSV/JSON del usuario. No se incluyen nombres, escudos ni equipaciones con licencia.

## D-08 · Dispositivo de referencia y plataforma inicial — Aceptada
**Decisión:** Samsung Galaxy A13 (SM-A135M, Android 14) como dispositivo de referencia; Android primero. Objetivo principal: **30 FPS estables en perfil Bajo**. 60 FPS queda como objetivo para gama media-alta, sin dispositivo para medirlo por ahora.
**Consecuencias:** el presupuesto de CPU/GPU se diseña para gama baja desde el inicio (IA escalonada, pocas sombras, público con impostors, resolución dinámica). Si funciona en el A13, funcionará en gamas superiores.

## D-09 · DLL del núcleo versionada en el repositorio — Aceptada
**Contexto:** el usuario no tiene .NET instalado en su PC y no conoce Unity. **Decisión:** `Game/Assets/Plugins/Core/Football.Core.dll`
(Release, netstandard2.1, ~85 KB) se guarda en el repositorio; `Tools/build-core.sh` la regenera. **Riesgo:** puede quedar desfasada
respecto a `Core/`. **Mitigación:** regenerarla en cada cambio del núcleo (anotado en `CLAUDE.md`); más adelante, un paso de CI que la
compare.

## D-10 · La capa Unity se construye por código — Aceptada
Sin escenas ni prefabs que montar a mano: `Bootstrap` (`RuntimeInitializeOnLoadMethod`) crea el juego al cargar cualquier escena;
la interfaz, el campo y los jugadores se generan por código con formas simples. Ventajas: reproducible, revisable en git y sin pasos
manuales para el usuario. El único activo "de archivo" es un material base que crea un script del editor (para que su shader entre en
la compilación). El arte definitivo se enchufará después sin tocar la lógica.

## D-11 · Entrada táctil independiente del sistema de entrada de Unity — Aceptada
`PointerInput` usa `#if ENABLE_INPUT_SYSTEM` para soportar el sistema nuevo (`EnhancedTouch`) o el antiguo (`UnityEngine.Input`) según
cómo esté configurado el proyecto, y la interfaz hace su propia detección de toques (sin `EventSystem`). Evita depender de la
plantilla de proyecto que elija el usuario.

## D-12 · Plantillas reales de seis clubes argentinos — Aceptada (a pedido del usuario)
**Contexto:** el prompt original pedía una base ficticia y que el usuario cargara los datos reales por su cuenta. El usuario pidió
después, de forma explícita, los planteles reales de Boca, River, Racing, Estudiantes, San Lorenzo e Independiente con medias.
**Decisión:** `Data/teams/argentina.json` (formato editable, con copia en `Game/Assets/Football/Resources/teams.json`) contiene esos
planteles armados con búsquedas web del 20-21/11/2026. Transfermarkt bloquea el acceso automático y sus condiciones prohíben
extraer datos, y Wikipedia no fue accesible desde la sesión; por eso las listas salen de medios y sitios de clubes, con fechas
distintas, y pueden tener errores. **Las medias son estimaciones propias** (no de EA FC ni de Transfermarkt). Solo nombres y colores:
sin escudos, logotipos ni diseños oficiales de camisetas.
**Uso:** personal. Si el repositorio es público, conviene hacerlo privado o quitar el archivo antes de compartirlo.
El juego sigue funcionando sin el archivo (usa dos equipos ficticios).
**Ampliación (23/11/2026, a pedido del usuario):** nueve clubes más (Vélez, Defensa y Justicia, Banfield, Lanús, Gimnasia, Talleres,
Belgrano, Rosario Central y Newell's), camisetas titular y alternativa (patrones nuevos: V y mitades) y rivalidades
(`Rivalries`, nivel `RivalryLevel`). Las páginas de plantel no se pudieron abrir desde la sesión (dominios bloqueados): solo
se cargaron los nombres que aparecieron en búsquedas web, y cada plantel se completó hasta 22 con jugadores «Juvenil ficticio
XXX-n» para que se pueda jugar. Están marcados para que el usuario los reemplace.

**Actualización (22/11/2026, pedido del usuario): planteles completos de los nueve clubes nuevos.** Se quitaron todos los
«Juvenil ficticio». Vélez, Defensa y Justicia, Banfield, Lanús, Gimnasia, Talleres, Belgrano, Rosario Central y Newell's
tienen 20–22 jugadores reales con dorsal, tomados de la sección «Plantel 2026» de cada club en Wikipedia en español (leída el
22/11/2026; los cedidos y los que figuran sin dorsal no se incluyen). Los jugadores que ya estaban conservan su media y su
puesto; los nuevos llevan una media **estimada por nosotros** (algo por debajo de la del plantel, más alta para figuras
conocidas) y el puesto general de la fuente (arquero, defensor central, mediocampista central, delantero) salvo casos
conocidos. Se descartaron los que ya no figuran en esos planteles (por ejemplo, Guido Herrera en Talleres). Una prueba exige
20–22 jugadores con dorsal y ningún ficticio en esos nueve clubes.

## D-13 · Defensa por posición y táctica en vivo — Aceptada (pedido del usuario: «enfocate en el gameplay del partido»)
**Decisión:** la probabilidad de una entrada depende de la geometría (orientación del defensor, si está delante o detrás del
poseedor y si este acaba de recortar), no solo de los atributos. La IA contiene (se planta entre el poseedor y su portería) y solo
entra con buenas opciones; un compañero cubre su espalda. La mentalidad y la presión se pueden cambiar en vivo y la IA las adapta al
marcador, siempre de forma visible (aviso en pantalla), nunca como ayuda oculta.
**Por qué:** que defender exija posicionarse y que el regate premie el momento justo, con efectos medibles (ver `BALANCE.md` §1.1).
**Consecuencias:** el estilo de cada equipo pasa a ser una copia propia dentro del partido (`TeamState.Style`) para poder ajustarlo
sin tocar la configuración compartida.

## D-14 · Modo 3 contra 3 en cancha cerrada — Aceptada (pedido del usuario)
**Decisión:** el mismo motor (`MatchCore`) juega con equipos de cualquier tamaño; el modo cerrado es solo datos
(`MatchConfig.CreateIndoor()`, guardado en `Data/balance/match_indoor.json`): campo de 40 × 20 m con paredes que devuelven el
balón, porterías de 3 × 2 m, sin fuera de juego y distancias de la IA escaladas. Formación `3v3`: arquero, un jugador de
apoyo y un delantero; se eligen automáticamente los mejores del plantel.
**Por qué:** reutiliza física, reglas, IA y controles ya probados, y el modo se calibra con la misma herramienta.
**Consecuencias:** no hay saques de banda, de esquina ni de puerta en ese modo; las faltas y los penales sí existen.
**Actualización (22/11/2026, pedido del usuario): potrero sin arqueros.** La formación `3v3` pasa a ser cierre, armador y
pivote (ningún puesto de arquero) y el arco mide 2,4 × 1,4 m. El motor detecta el equipo sin arquero (`TeamState.HasKeeper`)
y entonces: no hay atajadas ni balón en las manos, el saque de puerta lo hace el más cercano, el remate apunta lejos del
defensor más cercano al arco y el «cierre» tapa el arco. La alineación del 3v3 es 3 titulares + 3 suplentes sin puesto de
arquero obligatorio; las alineaciones 3v3 guardadas antes (con arquero) se descartan.

## D-15 · Visual de jugadores, cambios y ajustes construidos por código — Aceptada (pedido del usuario)
**Decisión:** el juego no tiene prefabs, rigs ni texturas; todo se construye por código. Por eso se adaptan los pedidos:
- Shader propio `Football/Player` (URP, sin texturas): luz de borde y suciedad en la parte baja que crece con los minutos. Un
  solo material por color, con valores globales (`_FootballRim`, `_FootballDirt`) en lugar de `MaterialPropertyBlock`, que
  rompería el agrupado SRP. Si el shader no es compatible, se usa el material plano de siempre. En calidad BAJA se apaga el borde.
- Inclinación en curvas (física: atan(v·ω/g), a la mitad), sombra que se achica al despegarse, contextura determinista
  (arqueros, más altos) y dorsal en la etiqueta del nombre (no hay atlas de números porque las figuras no tienen texturas).
- Cambios y formaciones viven en el núcleo (`MatchEngine.Squad.cs`, `Formations`) como datos, no como ScriptableObjects, para
  que los pruebe `dotnet test`. La pizarra para arrastrar jugadores se reemplaza por tocar dos jugadores para intercambiarlos.
- Ajustes: catálogo único (`SettingsCatalog`) que marca cuáles se cambian en vivo; la pausa muestra solo esos.
**Consecuencias:** no hay volumen de «relatos» (no hay relator) ni calidad de sombras (no hay sombras reales).
**Ampliación (23/11/2026):** estadio con público (figuras simples agrupadas por tribuna con colores por vértice; densidad según
el perfil gráfico) que salta en los goles, carteles LED (una malla con un material propio cuyo color se anima), postes y
travesaño cilíndricos, zonas de césped gastado y luz direccional suave en el shader de jugadores (medio Lambert, apagada en
calidad BAJA). **No hay sombras proyectadas en tiempo real**: los materiales son sin iluminación (decisión de rendimiento
para el A13) y una sombra real exigiría materiales iluminados de URP y otra pasada de dibujo; se mantienen las sombras de
contacto (discos) que se achican con la altura. Se puede reconsiderar para el perfil ALTO cuando haya mediciones en el teléfono.

## D-16 · Núcleo de gestión antes de cerrar la Fase 1 — Aceptada (pedido explícito del usuario, 23/11/2026)
**Contexto:** el roadmap dice no avanzar de fase sin confirmación; el usuario pidió de forma explícita los módulos de las
Fases 2 a 4. **Decisión:** se construyeron en `Core/` con pruebas, sin interfaz, mientras la Fase 1 sigue pendiente de
validarse en el teléfono. **Arquitectura:** el contrato del partido pasó a `Domain/Match` para respetar la regla de
dependencias (`MatchCore` y `MatchSim` son hermanos). `MatchSim` no imita a `MatchCore` por código: se calibra con datos
medidos (goles según diferencia de fuerza y efecto de cada estilo) y una prueba de 500 partidos lo verifica.
**Consecuencias:** si cambia el balance de `MatchCore`, hay que volver a medir y actualizar `matchsim.json`
(procedimiento en `BALANCE.md` §7). Los planteles de los 9 clubes nuevos están incompletos (ver D-12).

## D-07 · Ramas e hitos en la nube — Aceptada
Las sesiones de nube desarrollan en la rama asignada por la sesión; los hitos se marcan con tags (`fase-N`) en lugar de una rama por hito.

---

## Stack final propuesto

| Capa | Tecnología | Justificación |
|---|---|---|
| Motor | Unity LTS + URP | Ver D-01 |
| Núcleo | C# netstandard2.1 + NUnit | Ver D-02 |
| Partido | `MatchCore` propio, paso fijo 60 Hz | Ver D-03 |
| UI gestión | UI Toolkit | Tablas/listas densas y estilos reutilizables |
| HUD partido | uGUI/overlay ligero | Coste bajo por frame |
| Datos | SQLite + JSON | Ver D-04, D-06 |
| Contenido pesado | Addressables | Instalación inicial ligera |
| CI | GitHub Actions (`dotnet test`) | Verificación automática del núcleo |

## Riesgos principales

| Tipo | Riesgo | Probabilidad / impacto | Mitigación |
|---|---|---|---|
| Técnico | **Alcance enorme** (gestión profunda + partido 3D + competiciones): es un proyecto de años para un equipo | Alta / Alto | Fases con puertas de validación; Fase 1 primero; priorizar profundidad en pocos sistemas antes que amplitud |
| Técnico | **La sensación de control táctil** no se puede verificar en la nube | Alta / Alto | Playtest temprano en tu dispositivo; instrumentación de latencia; parámetros de control en datos |
| Técnico | 22 agentes con IA en móvil de gama baja | Media / Alto | IA escalonada, medición en Fase 1, perfiles gráficos y de IA |
| Técnico | SQLite nativo en iOS/Android | Media / Medio | Spike en Fase 0; plan B en D-04 |
| Técnico | No hay Unity ni .NET aquí: parte del código no se compila en mi entorno | Cierta / Medio | Núcleo en C# puro verificable; capa Unity con pasos exactos para ti; no se declara verificado lo no ejecutado |
| Arte | Calidad "AAA" visual exige modelos, animaciones (motion capture), estadios y audio que no se generan con código | Cierta / Alto | Capa de arte intercambiable; placeholders ahora; assets definitivos CC0 o propios/encargados después |
| Licencias | Clubes, jugadores, escudos y equipaciones reales están protegidos | Cierta / Alto | Base ficticia + importador que ejecutas tú bajo tu responsabilidad; registro en `ASSETS_LICENSES.md`; nunca se distribuyen datos con licencia en el repo |
| Licencias | Assets "gratis" con licencia ambigua | Media / Medio | Solo CC0/MIT/equivalente con URL y fecha registradas |
| Técnico | El A13 es gama baja (GPU modesta, poca RAM): el rendimiento es el principal riesgo de la Fase 1 | Alta / Alto | Medición temprana en el dispositivo; perfil Bajo por defecto; 30 FPS como objetivo |
| Distribución | Compilar para iOS exige Mac + cuenta de desarrollador; instalar en tu propio dispositivo caduca (7 días con cuenta gratuita) | Media / Medio | Empezar por Android; iOS cuando haya Mac |

## D-17 · Identidad POTRERO, portada en un túnel y textos es/en — Aceptada (pedido del usuario)
**Decisión:** el juego se llama **POTRERO**. El menú ya no tiene un partido de fondo: una portada estilo consola (`TitleStage`)
muestra el túnel de un estadio de noche con la salida al campo iluminada y tres jugadores de cuerpo entero; el del medio viste
la camiseta del club favorito (el equipo local elegido) y los de los costados van rotando de club cada 6 s. Arriba a la derecha,
tres tarjetas con la camiseta dibujada y el nombre de esos clubes (sin escudos oficiales). Los textos del menú y de las cámaras
salen de `Data/locale/ui.es.json` / `ui.en.json` (lector propio `StringTable` en el núcleo, con pruebas); el idioma es el del
teléfono (inglés o, si no, español). Los textos antiguos de otras pantallas se irán pasando a esos archivos.
**Por qué:** la portada es más liviana que simular un partido de fondo y da identidad; los textos dejan de estar en el código.
**Consecuencias:** se elimina `MenuBackdrop.cs`; `build-core.sh` copia `ui_es.json` y `ui_en.json` a `Resources`.

## D-18 · Cuatro cámaras y repetición desde el césped — Aceptada (pedido del usuario)
**Decisión:** modos TV (zoom dinámico y anticipación), táctica panorámica, lateral baja y PRO (detrás del jugador controlado),
elegibles en Ajustes y en los ajustes rápidos de la pausa; el cambio de modo es un paso suave (`TransitionSpeed`). Todas las
cámaras usan `targetDisplay = 0` y solo hay una activa dibujando la pantalla. La repetición del gol se ve dos veces: plano de
transmisión y luego a ras del césped detrás del arco. Valores en `view_tuning.json`.

## D-19 · Cuerpos esculpidos continuos y shader de jugador mejorado — Aceptada (pedido del usuario)
**Decisión:** los jugadores se arman con mallas continuas generadas por código (`AnatomyKit`): cada pieza es una sucesión de
secciones ovaladas con distinta profundidad delante y detrás (`Ring`), con vértices compartidos para que las normales sean
suaves. Tronco en V con trapecios y pectorales, pelvis con glúteos, pantalón que cae sobre el muslo, muslo con cuádriceps y
rótula, pierna con gemelo y tobillo fino, botín con puntera, caña, lengüeta y suela, brazo con deltoides y bíceps, codo
articulado (nuevo pivote animado), antebrazo, mano con pulgar, cuello, cráneo con pómulos, mandíbula y mentón, nariz, orejas y
ojos. Peinados deterministas: corto, degradé, melena con vincha, rulos y rapado, con barba y bigote opcionales. El diseño de la
camiseta (rayas, franja, banda, V, mitades) es una «piel» que sigue la forma del tronco, ya no cajas que asomaban.
El shader `Football/Player` suma difuso envolvente, borde sutil, pliegues en la tela y brillo especular en botines y pelo; el
tipo de material va en el alfa del color del vértice, así sigue habiendo un único material por jugador (SRP Batcher, sin
`MaterialPropertyBlock`, sin objetos por fotograma). En calidad BAJA se apagan sombreado, pliegues y brillos.
**Por qué:** las primitivas sueltas se veían como un muñeco de piezas; sin rig ni modelos importados, esta es la forma más
liviana de lograr volumen anatómico en gama baja.
**Consecuencias:** se eliminan `MeshKit.Limb` y `MeshKit.Torso`; geometría verificada por cálculo (mallas cerradas y orientadas
hacia fuera), pero el aspecto final solo se puede juzgar en Unity.

## D-20 · Orquestador de carrera, Torneo y guardado en el teléfono — Aceptada (pedido del usuario)
**Decisión:** `CareerSession` une todos los sistemas de gestión día a día. Temporada argentina simplificada: Apertura y
Clausura a una rueda (localía invertida), tabla del torneo, tabla anual y promedios de 3 temporadas; al final descienden 2
por promedios (sin segunda división todavía: bajan reputación y lo anuncia el buzón) y se clasifican 4 por la tabla anual.
El Torneo usa el mismo orquestador con una sola rueda y campeón. Edad, potencial y atributos detallados de los jugadores del
archivo se generan con la semilla a partir de su media (el archivo no los trae). El perfil de mercado de cada club es fijo
por club; los rivales ofrecen solo por jugadores que pueden pagar. La partida se guarda en SQLite (`SqlCareerRepository`,
migración 8 con el estado de la partida) y, en Unity, en un archivo binario propio (`CareerFile`) porque Unity en Android no
trae SQLite; los dos guardan lo mismo y hay prueba de que una partida cargada continúa idéntica. El usuario juega siempre
como lado 0 del motor 3D; si es visitante, el informe se da vuelta antes de cargarlo. Abandonar un partido de carrera lo
simula. Los seguimientos de ojeadores en curso y las ofertas recibidas sin responder no se guardan (se pierden al cerrar).
**Por qué:** cerrar el ciclo jugable de la carrera sin dependencias nativas nuevas.
**Consecuencias:** `career.json` nuevo en `Data/balance`; `build-core.sh` copia a `Resources` también `career`, `finance`,
`management`, `matchsim` y las noticias.

## D-21 · Saque IFAB, ficha del jugador, selector con escudos y controles en arco — Aceptada (pedido del usuario)
**Decisión:**
- **Saque del medio:** un solo ejecutante en el círculo, de frente a su arco, y dos receptores atrás (ver `BALANCE.md` §1.11).
- **Atributos fijos por jugador:** la variación individual de los atributos de los jugadores del archivo se genera con su
  nombre como semilla (`PlayerCards.RandomFor`), no con la del partido, para que la ficha muestre lo mismo que se juega.
  Pierna hábil, altura y edad (que `teams.json` no trae) se estiman igual, de forma determinista (D-12).
- **Ficha:** carta (OVR, puesto, pierna, altura, edad y RIT/TIR/PAS/REG/DEF/FÍS), atributos destacados, mapa de puestos
  compatibles, físico y moral, y estadísticas (temporada en la carrera; el partido en curso en la pausa; ninguna en el
  amistoso). Se abre manteniendo presionado un jugador en la alineación y en la pausa, y tocándolo en el Plantel de la
  carrera. Las estadísticas de temporada se guardan (migración 9 y archivo de partida versión 2; la versión 1 se sigue leyendo).
- **Escudo procedural** (`ClubCrest`): silueta de escudo, diseño de la camiseta titular, colores y siglas; ningún escudo real.
- **Presentación previa** (solo 11v11): toma panorámica de cada mitad, pizarra táctica sobre el césped con las líneas del
  dibujo y fichas flotando sobre los titulares (silueta, OVR, puesto, flecha de forma y apellido); placa con escudo; SALTAR.
- **Controles:** arco de 4 botones abajo a la derecha (PASE, FILTRADO, TIRO/DESPEJE, ESPRINT); sin balón, las mismas casillas
  son PRESIÓN, 2ª MARCA y BARRER. CAMBIAR, CENTRO y ARQUERO quedan como botones chicos sobre el arco. El FILTRADO ya no es
  opcional en Ajustes (siempre está en el arco). DESPEJE reemplaza a TIRO en el campo propio.
- **Estadio:** pista perimetral azul, césped más vivo, LED continuos, tribunas más cerca, bancos de suplentes y fotógrafos
  en el lateral de la cámara. **Figura:** cabeza al 85 % y cuello más largo (≈7,5 cabezas), cejas, boca y franja en las medias.
**Consecuencias:** los partidos amistosos con equipos del archivo ya no varían los atributos de un partido a otro.

## D-22 · Modo Carrera completo: DT, directiva, entradas, socios, obras del estadio y medidor de gestión — Aceptada (pedido del usuario)
**Decisión:**
- **DT propio** (`ManagerProfile`): nombre, apellido, nacionalidad (Argentina de fábrica), uno de 6 avatares y traje o buzo.
  Popularidad inicial 80; la directiva lo despide por debajo de 25 (`career.json` → `Board.FireThreshold`). El despido
  termina la carrera: se borra la partida y se vuelve a crear un DT.
- **Datos institucionales** de los 15 clubes en `argentina.json` (bloque `Club`): fundación, estadio y capacidad reales;
  presupuesto de fichajes, masa salarial y valor **estimados por nosotros** (1 USD = 1.400 ARS), y jerarquía Grande /
  Media tabla / En desarrollo. Sin escudos reales (D-12).
- **Directiva**: cinco objetivos (nacional, continental, juvenil, finanzas y exposición de marca) con prioridad
  1 CRÍTICA a 4 BAJA según la jerarquía; la popularidad cambia con resultados, clásicos, caja y el balance de fin de temporada.
- **Público por partido** (`MatchAttendanceCalculator`): importancia ×1,45 final de copa, ×1,35 clásico, ×1,25 decisivo,
  ×1,00 normal y ×0,65 sin nada en juego; racha, posición respecto de lo esperado, ánimo y malestar de los socios, y
  elasticidad del precio. La taquilla y los consumos van al libro contable. El estadio 3D muestra esa ocupación
  (`StadiumLook`): cada asiento se llena o no según un hash fijo.
- **Entradas**: cuatro niveles (Popular, Normal, Alta, Premium) y ajuste fino para el próximo partido; `TicketPricingAdvisor`
  da un rango ideal por partido (verde ideal, amarillo elevado, rojo excesivo).
- **Socios** (`SupporterRequestSystem`): si el precio supera el rango, piden una rebaja por el buzón; aceptar mejora la
  relación, ignorar sube el malestar. Con malestar sostenido sobre 75 hay repudio, menos público y piden la salida del DT.
- **Estadio** (`StadiumRemodelingSystem`): cuatro categorías × tres niveles con costo y semanas (tribunas +4.000/+8.000/
  +12.000 asientos en 16–20/32–36/48–52 semanas; parking +1.000/+2.500/+5.000 plazas en 10/20/32; equipamiento 6/14/24;
  servicios 8/18/30). Una obra por categoría; cuenta regresiva semanal; al terminar se aplica y avisa. Durante una
  ampliación de tribunas se cierra una parte del estadio y se ven andamios en el 3D y en la vista isométrica.
- **Medidor de gestión** (0–100): hinchas 35 %, plantel y fichajes 35 %, presupuesto 30 %, con cada factor y sus puntos
  a la vista («Refuerzo X: +4 pts»).
- **Copa Argentina** por eliminación directa con todos los clubes (la tabla de liga no la mezcla). Clima del partido
  determinista (`ForecastOf`, por mes y semilla).
- **Persistencia**: migración 10 (DT, datos de clubes, estadios, obras, socios, historial de precios, fichajes e historial
  del medidor) y archivo de partida versión 3 (lee las versiones 1 y 2).
- **Unity**: creación del DT (con figura 3D en traje o buzo), elección de club con expectativas, Central con calendario
  de 5 días, Oficina y objetivos, Finanzas (anillo de ingresos y precio en vivo) y Remodelación del estadio; barra de
  5 botones abajo. Plantilla y Mercado son las de antes, achicadas para dejar lugar a la barra.
**Consecuencias:** las partidas guardadas antes de esta versión se leen con datos de fábrica para lo nuevo (DT sin nombre,
estadio inicial del club). Todos los números de estos sistemas están en `Data/balance/career.json`.

## D-23 · Jugador con una sola malla y 20 huesos (`SkinnedMeshRenderer`) — Aceptada (pedido del usuario)
**Decisión:** el jugador deja de ser un conjunto de mallas por articulación (`AnatomyKit`, D-19, eliminado) y pasa a ser
**una sola malla** dibujada por un `SkinnedMeshRenderer` con 20 huesos (raíz, pelvis, columna, pecho, cuello, cabeza,
hombro/codo/muñeca y cadera/rodilla/tobillo/puntera de cada lado). La arma `SkinnedBodyGeometry` sin Unity:
- Piezas esculpidas por secciones que se solapan en las articulaciones; cada vértice lleva hasta dos huesos con pesos
  suaves según su distancia a la articulación (codos, rodillas, hombros, cuello e ingle), así las costuras no se abren al
  doblar. Calidad de piel `Bone2`.
- Ropa con bordes: ruedo de la camiseta sobre el pantalón, botamanga abierta, borde de la manga, puño enrollado de la media
  y franja; pliegues y trama en el shader. Botines con suela, lengüeta y cuatro tapones.
- Cara con arco superciliar, nariz, pómulos, mentón y orejas aparte; seis peinados (corto, degradé, melena con vincha, rulos,
  rapado y jopo) y barba o candado elegidos por hash. Proporción de 7,6 cabezas (cabeza al 80 %).
- Shader (sigue compatible con el agrupado SRP, sin `MaterialPropertyBlock`): calidez subdérmica en la penumbra de la piel,
  brillo de sudor que crece con los minutos, tela mate con trama fina y pliegues según una máscara por zona (UV0) y pegados a
  la tela con la posición de reposo (UV1). Si el shader no está, la misma malla se dibuja con un material plano por color.
- Animación procedural sin basura por fotograma: la de antes más giro de pelvis y contragiro del pecho, inclinación en las
  curvas repartida entre raíz, pelvis y columna, apoyo del pie (suela paralela al césped, puntera que se dobla al despegar y
  pelvis que baja para que el pie de apoyo toque el suelo; no es IK completa ni bloquea el deslizamiento) y mirada al balón
  repartida entre cuello y cabeza con topes anatómicos (también hacia arriba y abajo).
**Mediciones sin Unity** (`dotnet run --project Tools/SkinCheck`): 2.394–2.582 triángulos con camiseta lisa según peinado
y vello (hasta 2.570 con rayas; 2.326 el DT de traje); 0 pesos inválidos; al doblar 100° el hueco en codo y rodilla queda en
0,5–1,5 cm con pesos contra 4,5–6,1 cm con piel rígida; hombro a 80°: 2,6 cm contra 3,7 cm.
**Consecuencias:** 22 mallas con huesos por partido (antes ~9 objetos por jugador). Falta medir en el Galaxy A13 el costo de
la piel por GPU/CPU y confirmar 0 B de basura por fotograma con el perfilador.

## D-24 · Primera División completa: 30 clubes, torneos por zonas y selectores paginados — Aceptada (pedido del usuario, 22/11/2026)
**Decisión:**
- **Datos** (`Data/teams/argentina.json`, copia en `Game/Assets/Football/Resources/teams.json`): se agregan 15 clubes
  (Huracán, Argentinos Juniors, Godoy Cruz, Tigre, Platense, Unión de Santa Fe, Instituto, Atlético Tucumán, Central Córdoba de
  Santiago del Estero, Barracas Central, Sarmiento de Junín, Independiente Rivadavia, Deportivo Riestra, Aldosivi y San Martín de
  San Juan) y los 15 anteriores quedan intactos. Cada uno trae sigla de 3 letras, camisetas titular y alternativa, estilo y
  formación, ciudad, fundación, estadio y capacidad (de Wikipedia), estacionamiento y estado inicial del césped, jerarquía
  (Media tabla o En desarrollo), presupuestos y valor del club (estimaciones propias en la escala de los demás) y rivalidades.
- **Planteles reales** de 22 jugadores por club, sin ficticios: nombres, dorsales y fecha de nacimiento (edad real en
  `PlayerDefinition.Age`) salen de las páginas de plantel de es.wikipedia.org (Instituto, de en.wikipedia.org porque la versión
  española trae solo 13). **Limitaciones, a corregir editando el archivo:** esas páginas solo distinguen arquero, defensor,
  mediocampista y delantero, así que las posiciones finas (lateral, volante central o por afuera, extremo) se infirieron del
  dorsal; Godoy Cruz y San Martín de San Juan no traen dorsales (se asignaron por la costumbre del puesto); no traen pierna hábil
  ni altura (se siguen estimando de forma fija, D-21); y la selección de los 22 entre los 30–50 de cada página se hizo con
  un criterio propio (numeración de primer equipo y edad), por lo que puede faltar algún titular. **Las medias son estimaciones
  propias** (once inicial entre 65,7 y 71,7 según el club; mínimo 62; el máximo individual es 75).
- **Torneos por zonas** (`FixtureGenerator.TwoZones`, `career.json` → `ZoneSplitFrom` = 20): con 30 clubes un todos contra todos
  son 29 fechas por torneo y dos torneos no entran en el año. Desde 20 clubes cada torneo se juega en dos zonas de 15 (serpentina
  por reputación): 14 partidos de zona y 1 interzonal, en 15 fechas. En zonas impares, cada fecha los dos clubes libres se
  cruzan entre sí; en zonas pares se agrega una fecha final entre los de igual cabeza de serie. Con menos de 20 clubes, todo igual
  que antes. La tabla del torneo es general (todos juegan 15), la anual suma Apertura y Clausura (30 partidos) y los promedios
  y descensos usan los mismos puntos por partido. **Pendiente:** los playoffs entre zonas y que los cruces interzonales sean los
  clásicos (hoy los fija el sorteo de los libres).
- **Copa Argentina**: con 30 clubes son 5 rondas; se corrigió que el club que pasa directo en una ronda impar quedara fuera en las
  siguientes (antes solo se recuperaba en la primera).
- **UI**: el selector del amistoso pagina la grilla de escudos (16 por página) y filtra por jerarquía; el de la carrera tiene contador
  y filtro y muestra la ciudad; la tabla de Central pagina de a 15 (abre en la página del club del usuario).
**Consecuencias:** `career.json` gana `ZoneSplitFrom`; `ClubInfo` gana `City`, `ParkingSpaces` y `Pitch` (opcionales: sin ellos
valen los de la jerarquía); las partidas guardadas con 15 clubes siguen cargando porque el fixture ya está guardado.


## D-25 · Jugador: extremidades continuas, AO pintado, decales por atlas, sombra proyectada, anclaje de pies y LOD — Aceptada (pedido del usuario)
**Decisión (amplía D-23 y reemplaza la parte de D-15 que decía «sin texturas ni atlas de números»):**
- **Extremidades** de una sola superficie (cadera–tobillo, hombro–muñeca) con tres anillos de soporte en cada flexión y pesos de dos huesos por cadena; el botín mezcla con el hueso de la puntera. Oclusión ambiental pintada en el color de los vértices (14–25 % bajo el mentón, axilas, entrepierna, mangas, ruedos y medias).
- **Atlas R8 de 256×256 (64 KB)** generado por código (`PlayerAtlasData`/`PlayerAtlas`) y publicado como textura global `_FootballAtlas`; la camiseta trae proyección plana en UV2–UV4 (dorsal de 1 o 2 dígitos en la espalda y escudo en el pecho). Un solo material, sin `MaterialPropertyBlock`.
- **Cara** con cuencas, arco superciliar, pómulos, labios y mentón en la geometría (columnas cada 7° al frente) e iris, esclerótica y labios en el color de los vértices; **pelo y barba** de mechones.
- **Sombra proyectada**: segunda pasada `PlanarShadow` (`SRPDefaultUnlit`, stencil) en `FootballPlayer.shader`, solo en calidad MEDIA y ALTA; el público usa `Football/Crowd` (`UsePass` del cuerpo). Los jugadores se dibujan en la cola 2100 para quedar después de la cancha.
- **Animación**: cadencia acompasada con la velocidad del suelo, amortiguación `1 − e^(−λ·dt)` de la pose pedida respecto de la zancada base y anclaje de pies con IK de dos huesos (el pie de apoyo también al patear).
- **LOD** de dos niveles sobre el mismo esqueleto: ~2.520 triángulos de cerca y ~840 desde 24 m de la cámara (histéresis de 2 m).
**Sin ejecutar en Unity:** el `UsePass`, el stencil (requiere buffer de profundidad con stencil), `SetShaderPassEnabled` y la IK son lo que más probablemente necesite ajustes en el dispositivo. Medido sin Unity (`Tools/SkinCheck`): triángulos, pesos, una sola superficie por extremidad, AO y proyección de decales.

## D-26 · 45 minutos por parte con tiempo agregado, repetición en cancha cerrada y cámara más baja — Aceptada (pedido del usuario, 23/11/2026)
**Decisión:**
- **Reloj**: el 3 contra 3 también muestra 45 minutos por parte (antes 20); la duración real sigue siendo la que se elige (2, 3 o 5 min por parte).
- **Tiempo agregado** (`RulesConfig.Stoppage*`, `MinAddedMinutes` = 1, `MaxAddedMinutes` = 7): al terminar la hora reglamentaria de cada parte el motor anuncia
  los minutos que sumaron los hechos de esa parte (gol 0,75; cambio 0,5; lesión 1,5; expulsión 1; amarilla 0,25; penal 1), redondeados hacia arriba. El reloj
  sigue contando (45:00, 46:10…) y un cartel «+N» y un aviso lo anuncian; el partido termina al cumplirse. `Minute` es el reloj de pantalla (la segunda parte vuelve a
  empezar en 45) y `PlayedMinute` el minuto jugado de verdad (para minutos de jugadores y cambios). Los hechos guardan su parte (`MatchEvent.Half`) y la placa
  escribe «45+2'».
- **Repetición**: en la cancha cerrada la segunda pasada (a ras del césped detrás del arco) quedaba del otro lado de la pared y solo mostraba la pared; ahora esa
  cancha repite una sola vez desde la cámara de transmisión, y al terminar la cámara vuelve de golpe a su sitio y se reinicia la interpolación del partido.
- **Césped**: se quitan las manchas de «desgaste» (óvalos oscuros en las áreas y el círculo central).
- **Cámara de transmisión**: altura 13 m y distancia 34 m (≈ 21° sobre el horizonte; antes 21 m y 30 m, ≈ 35°). Se ajusta en `view_tuning.json`.
**Medición** (1000 partidos, semilla 1): 2,79 goles por partido (antes 2,69; el tiempo agregado suma ≈ 4 % de juego) dentro del objetivo 2,4–2,9;
sin excepciones ni partidos sin terminar. Pase 85,9 %.

## D-27 · Reloj que arranca con el puntapié, cansancio por minutos de partido, marcas de equipo y DT editable — Aceptada (pedido del usuario, 23/11/2026)
- **Reloj**: no corre mientras se espera el saque del medio (inicio de cada parte y después de cada gol); arranca con el puntapié. Antes la espera de la persona (hasta 8 s) gastaba minutos.
- **Desgaste**: `RulesConfig.FatigueReferenceHalf` (180 s) y `FatigueFactor` (1,25). El gasto de resistencia se mide en minutos de partido: con partes de 2 minutos reales
  se acelera (180/120) para que a los 75' el cansancio sea el mismo con 2 que con 5. Medición (500 partidos): resistencia al final 66,7 % (antes 71 %), la más baja 30 %;
  2,63 goles por partido, pase 85,6 %.
- **11 contra 11**: los jugadores se agrandan un 22 % y llevan una marca en el piso (celeste el equipo de la persona, rojo el rival).
- **DT**: nombre y apellido se escriben con el teclado (la computadora lee texto con `PointerInput.Typed`; el celular usa el teclado en pantalla). Retroceso borra y Enter termina.
- **Buzón**: los récords mostraban la clave de texto y trataban la marca como si fuera un jugador; ahora se lee «¡Récord! Mayor goleada (diferencia de goles): 5 (Club)».

## D-28 · El final de cada parte espera a que termine la jugada — Aceptada (pedido del usuario, 23/11/2026)
- Al cumplirse el tiempo agregado el árbitro no corta una jugada de gol: la parte termina en la primera pelota parada que cierra la jugada
  (lateral, saque de arco o saque del medio después de un gol). Un córner o un tiro libre se dejan ejecutar; un **penal** nunca se corta
  (`PenaltyPending`): termina como gol, fuera o atajada, y la parte acaba en la pelota parada siguiente.
- Márgenes en `RulesConfig` (`match.json`): `EndPlaySoftMinutes` 0,75 (pasado ese margen, si el balón está lejos de las dos áreas —`DangerZoneFraction` 0,5— y no hay
  un tiro en el aire, se corta: `HalfEndReason.PlayOver`) y `EndPlayHardMinutes` 6 (seguro: nunca se espera más, salvo un penal). `MatchEngine.LastHalfEndReason` dice por qué terminó.
- **Medición** (1000 partidos, semilla 1): 2,90 goles por partido (esperar sin límite daba 3,07; cortar al instante, 2,66), pase 85,7 %. El resto del tiempo agregado es el mismo.
- Pruebas: `AiNeverKeepsDribblingInsideTheBox` admite 270 ticks (la secuencia de azar cambió y el pase de 233 ticks en la prórroga es legítimo);
  `Ai_SubstitutesAnInjuredPlayerFirst` admite que un cambio ya pedido salga antes. **No hay una prueba que fuerce un penal justo al final**: la regla se apoya en `PenaltyPending`, ya probado.

## D-29 · Audio real de hinchada y música, cancha táctica y jugador más humano — Aceptada (pedido del usuario, 23/11/2026)
- **Audio**: la hinchada de fondo, el grito de gol y los cánticos de Boca son archivos de `Resources/Audio` (registrados en `ASSETS_LICENSES.md`); se conserva el murmullo
  sintético solo como respaldo si falta el archivo. Los cánticos de Boca suenan a tramos de 18–34 s desde un punto al azar del archivo, con 12–40 s de silencio, solo si el
  equipo local es «Boca Juniors». La música de los menús (nuevo ajuste «MÚSICA DE LOS MENÚS») suena en todo menos en el partido, **pausa incluida**, con fundido. El azar del audio es
  de presentación (semilla por reloj), no de juego.
- **Táctica**: «PLANTEL Y TÁCTICA» dibuja una cancha con cada jugador en su puesto de la formación (sigue la formación, los intercambios y los cambios). Tocar un punto equivale a tocar su fila.
- **Jugador**: hombros y brazos más juntos al torso (huesos de hombro a ±0,235 m, antes ±0,26), manga con hombro redondeado, muslos y pantorrillas más gruesos, tronco con pendiente de trapecio,
  cuello de la camiseta y 14 lados en el tronco. LOD0 2.540–2.870 triángulos (antes 2.450–2.790).
- **Aviso «EL PARTIDO DEJÓ DE AVANZAR»**: se quedaba pegado aunque el partido siguiera; ahora se retira apenas deja de cumplirse la condición.
- `Tools/SkinCheck --ply ruta [lod]` vuelca la malla con colores para mirarla fuera de Unity.

## D-30 · Primer toque y cabezazo, informe de benchmark y lista de verificación — Aceptada (pedido del usuario, 23/11/2026)
- **Animación**: nuevas acciones `Control` (primer toque) y `Header` (cabezazo). El motor las publica al ganar la posesión un jugador de campo (`HeaderHeight` 1,25 m,
  `TouchDisplaySeconds` 0,4 s en `match.json`); son solo presentación y no cambian el juego (mismas métricas). En 4 minutos hubo 517 controles y **ningún cabezazo**: el balón casi siempre viaja por el piso, así que el cabezazo queda implementado pero rara vez se verá.
  En Unity `PlayerModel` anima el control (muslo arriba, pierna que cede, brazos abiertos) y el cabezazo (arco hacia atrás, salto, cabeceo).
- **Modelo real (CC0)**: no se pudo incorporar. El entorno de nube no llega a los sitios de descarga (Quaternius, Kenney, Poly Pizza) ni tiene Blender. Queda como tarea del usuario: descargar un pack humanoide con licencia clara y registrarlo en `ASSETS_LICENSES.md`.
  El rig actual de 20 huesos admite retargeting, pero **no se escribió el importador sin poder probarlo**.
- **Benchmark**: el informe final suma asignaciones por segundo, ajustes gráficos y GPU, y se guarda en `benchmark_report.txt` (carpeta de datos de la aplicación).
- `Docs/VERIFICACION_EN_CELULAR.md`: lista de lo que nunca se ejecutó en Unity, con objetivos medibles.

## D-31 · Pruebas de carrera, dificultad y asignaciones; reacciones de la hinchada y APK por script — Aceptada (pedido del usuario, 23/11/2026)
- **Carrera**: 5 temporadas simuladas mostraron planteles que crecían sin tope (los contratos no vencen) y sueldos iguales para todos los clubes con ingresos muy distintos. Se ajusta la masa salarial inicial a la facturación estimada
  y los clubes de la computadora sueltan el excedente (`MaxAiSquadSize` 32, `MinAiGoalkeepers` 3). Números en `BALANCE.md` §12. Queda pendiente que los fichajes de la computadora también paguen según el club.
- **Núcleo sin basura**: `AllocationTests` mide 0 bytes por tick y 0 al copiar el estado. No reemplaza el benchmark en el celular (IL2CPP y Unity pueden asignar por su cuenta).
- **Hinchada**: reacciones breves tomadas del archivo del grito (¡ooh! en remates y atajadas, protesta más grave en faltas, amarillas, rojas y offsides), con enfriamiento de 1,6 s para que no se pisen.
- **APK**: `CONSTRUIR_APK.bat` compila sin abrir Unity (`BuildAndroid.BuildBatch`) y, si hay un celular con depuración USB y `adb`, lo instala. **No se probó**: requiere Unity y Android SDK.

## D-32 · Cuerpo humano importado (Quaternius, CC0) — Aceptada (pedido del usuario, 23/11/2026)
- El usuario aportó el pack «Universal Base Characters» (gratuito, CC0). El juego no puede leer glTF sin un paquete extra y el modelo trae 12.500 triángulos y texturas de 2K–4K, así que se **convierte fuera de Unity**
  (`Tools/ImportHumanoid/convert.py`) a un archivo propio de 84 KB: cuerpo del cuello para abajo en pose A, reducido (LOD0 ≈ 3.700 triángulos, LOD1 ≈ 760), pesos sobre los 20 huesos del juego y una región por vértice.
  Sin texturas: se pinta por vértice con los colores del club (camiseta, short, medias, botín, guantes del arquero, pantalón largo, manga larga). Los diseños (rayas, franja, banda, V, mitades) también por vértice, con bordes algo irregulares de cerca.
- **Cabeza, pelo, cara y barba siguen siendo procedurales** (peinados y rasgos por jugador); el modelo importado no trae cabeza útil para eso. Cuello y cuello de camiseta son piezas procedurales.
- Se usa en calidad MEDIA y ALTA; en BAJA (y si falta el archivo) queda el cuerpo procedural de siempre. Jugador completo: 4.540 triángulos en LOD0 y 970 en LOD1 (antes 2.700 y 860). **Costo en el A13 sin medir**: si baja el FPS, bajar `LOD0_TRIS` en `convert.py` o usar calidad BAJA.
- `BindPositions` pasó de campo a propiedad: con el cuerpo importado el esqueleto del juego toma las posiciones de ese modelo (muslo 0,43 m, pierna 0,46 m, altura 1,82 m con cabeza).
- Sin verificar en Unity: la apariencia con la luz y el shader del juego, la deformación al correr y patear (los pesos se redujeron de 4 huesos a 2), el anclaje de los pies y el tamaño del dorsal. Lo único comprobado es la malla armada (SkinCheck) y una vista previa por software.
- Se quitaron del repositorio las texturas del pack (30 MB, sin uso) y los modelos pasaron a `ThirdParty/`.

## D-33 · Canciones de La 12 continuas en los partidos de Boca — Aceptada (pedido del usuario, 23/11/2026)
- Los cánticos de Boca ahora son dos canciones de La 12 que se encadenan **sin silencios** durante todo el partido: cuando a la que suena le quedan 3 s, la otra entra con fundido cruzado; arranca por una al azar y después se alternan.
  Antes sonaban a tramos al azar con 12–40 s de silencio (decisión de D-29), que el usuario percibió como baches. Se recortó además el silencio de ~2 s que tenía la primera canción al principio y al final.
- Solo suenan si el equipo local es «Boca Juniors». Se retiró el archivo anterior de cánticos. Las canciones son de origen y licencia desconocidos (uso personal): ver `ASSETS_LICENSES.md`.

## D-34 · Alineación del modo carrera: once inicial y banco a elección del DT — Aceptada (pedido del usuario, 23/11/2026)
- Antes la carrera armaba sola el once y el banco (el mejor de cada línea). Ahora `UserTactics.Lineup` guarda lo que elige el DT («ids de titulares por puesto ; ids de suplentes») y `MatchPreparation.Resolve` lo respeta puesto por puesto.
  Si un elegido no puede jugar (lesión, sanción o ya no está en el club) lo reemplaza el mejor disponible para ese puesto, sin tocar el resto; los suplentes que no puedan jugar se descartan. Sin elección (o texto inválido) sigue la alineación automática de siempre.
- Banco de hasta 9 (`MatchPreparation.BenchSize`). Se guarda en el archivo de la partida (versión 4) y en SQLite (migración 11). Las partidas viejas cargan con alineación automática.
- Pantalla `CareerLineupScreen` (botón «ARMAR ONCE Y BANCO» en Plantilla): cancha con el once, banco y no convocados; se toca un jugador y otro para intercambiarlos; «AUTOMÁTICA» devuelve la elección a la computadora. Sin verificar en Unity.
- Al cambiar de formación se mantiene el orden de los titulares (el jugador i sigue en el puesto i): conviene revisar el once después de cambiar el dibujo. No hay penalización por jugar fuera de posición en los atributos.

## D-35 · Pase de primera, cambios visibles en el once y modo carrera de visitante — Aceptada (pedido del usuario, 23/11/2026)
- **Pase de primera**: si la persona pulsa un botón de golpeo mientras un pase de un compañero viene hacia ella (balón suelto, tocado por último por un compañero), la orden espera hasta
  `HumanFirstTimeBuffer` (1,5 s; antes solo 0,2 s) y, al recibir, el jugador espera `FirstTimeControlDelay` (0,03 s; antes 0,18 s) y pasa o patea. Si el rival se queda con el balón la orden se descarta; fuera de juego vuelve a valer 0,2 s
  (para no disparar un saque manual por error). Medido: de primera 0,033 s con el balón; sin pedirlo antes, 0,183 s. Solo afecta a la persona (la IA no cambia: mismas métricas).
- **Cambios en Plantel y táctica**: al pedir un cambio, el que entra aparece ya en su puesto de la lista y de la cancha («ENTRA POR …») y en el banco como «(ENTRA)»; se hace en el próximo parón, como siempre.
- **Carrera de visitante**: el estadio ya era el del local (capacidad y obras), pero la tribuna, los carteles y el marcador usaban los colores del usuario. Ahora el dueño de casa va a la izquierda del marcador, la tribuna lleva sus colores y el visitante usa su camiseta alternativa si se confunden.
  Los cánticos de La 12 suenan **solo si Boca es el dueño de casa**; de visitante queda la hinchada genérica. El rótulo LOCAL/VISITANTE de la presentación sigue al dueño de casa.
  Sin verificar en Unity. El usuario sigue siendo el equipo 0 del motor (ataca hacia +X): el lado de la cancha no cambia.

## D-36 · Modo carrera: calendario, historial, cruces de la copa y cartel de campeón — Aceptada (pedido del usuario, 23/11/2026)
- **Calendario** (`CareerCalendarScreen`, botón en la Central): todos los partidos del club en una temporada (Apertura, Copa y Clausura) con el resultado (verde ganó, amarillo empató, rojo perdió; en la copa, el que definió por penales) y los que faltan; flechas para ver temporadas anteriores. Se lee de `Data.Fixtures`, que conserva todas las temporadas.
- **Historial** (`CareerHistoryScreen`): cada competición con su campeón y cómo terminó el usuario (campeón, puesto, o hasta qué ronda llegó en la copa) y el conteo de títulos. Se calcula de los partidos guardados: **no hay datos nuevos que guardar** y las partidas viejas ya lo tienen.
- **Cruces de la copa**: la Central tiene una cuarta pestaña COPA con todos los cruces de la ronda del usuario (con flechas para otras rondas y el club que pasó directo); se abre sola cuando el próximo partido es de copa. Antes mostraba la tabla del torneo, que en esas fechas está en cero.
- **Cartel de campeón**: al terminar una competición (la última fecha o la final) aparece un cartel: «¡CAMPEÓN!» con estrellas si ganó el usuario, o el final del torneo con el campeón y la posición del usuario. También llega una noticia al buzón. `CareerSession.TakeCeremonies`; las competiciones que ya habían terminado al cargar una partida no se anuncian de nuevo.
- La Central ya no dibuja las camisetas de los dos equipos (queda el escudo) y la calificación pasó de círculos a estrellas pequeñas (`UiKit.StarSprite`, también en la selección de equipos y de club).
- El mensaje de fin de temporada ahora dice que se pulse AVANZAR para empezar la siguiente (la temporada nueva se arma al avanzar, no al jugar el último partido).
- Sin verificar en Unity: distribución de las pantallas nuevas y legibilidad de las tablas.
- **Menú de la carrera arriba (ajuste posterior)**: la barra de secciones (Central, Plantilla, Mercado, Oficina, Finanzas) pasó de abajo a arriba, en la fila de Guardar y Salir; abajo quedan la cabecera del club (nombre, fecha, caja, DT) y la línea de estado.
  Así los botones propios de cada pantalla (Calendario, Historial, paginadores, Volver) ya no se pisan con la barra ni con la línea de estado. Las pantallas de alineación, calendario e historial subieron su borde inferior a y = 160.

## D-37 · Primera y Nacional B, contratos y renovaciones, jugadores libres y buscador por nombre — Aceptada (pedido del usuario, 23/11/2026)
- **Divisiones**: al crear la carrera se elige cuántos clubes juegan Primera (30 = todos, sin Nacional B; 24, 22, **20 (predeterminado)**, 18 o 16; el Nacional B tiene como mínimo 6). Empiezan en Primera los mejores por su puesto en la tabla anual anterior
  (`ClubInfo.AnnualRank`, editable en `argentina.json`) o, **sin ese dato —que es lo que hay hoy, no tengo la tabla real—, por la media de los 11 mejores del plantel**; el resto juega el Nacional B. Con menos de 24 clubes, Apertura y Clausura son todos contra todos; el Nacional B, un torneo ida y vuelta. La Copa Argentina sigue siendo de los 30.
- **Ascensos y descensos**: los dos últimos de los **promedios** (puntos por partido de las últimas 3 temporadas, ligas de Primera y de Nacional B) bajan; los dos primeros del Nacional B suben; el tercero del Nacional B juega la **promoción** (ida y vuelta) contra el club de Primera que quedó
  `PlayoffFromBottom` = 3 puestos antes del final de los promedios (el 17.º con 20 clubes); el ganador juega en Primera. La cantidad de clubes de cada división no cambia. Un ascendido arrastra el promedio que hizo en el Nacional B (simplificación: no se descuenta).
  Hay cartel de ascenso/descenso, noticias y la promoción figura en el calendario y el historial.
- **Contratos**: duran como mucho 5 años y vencen al cerrar la temporada (`Contract.ExpiresOn.Year ≤ temporada`). El usuario renueva desde **Plantilla → CONTRATOS** (más años de los que le quedan, hasta 5; los veteranos solo aceptan contratos cortos; pide +10 % de sueldo; se niega si está descontento o si el sueldo no entra en el presupuesto de sueldos).
  Si no se renueva, **se va libre**. Los clubes de la computadora renuevan a casi todos (los de menor nivel del plantel tienen más chances de irse) y los que quedan cortos firman a los mejores libres.
- **Jugadores libres**: aparecen en el mercado con «LIBRE» (con filtro «SOLO LIBRES»); se firman sin transferencia, con sueldo propio de libre (70 % del de mercado) y 1 a 5 años a elección. Los libres que pasaron la edad de retiro no figuran (equivale a haberse retirado: no se agregó un indicador nuevo).
- **Buscador por nombre** en el mercado: se escribe con el teclado (físico o en pantalla), sin importar mayúsculas ni tildes, y la lista se actualiza mientras se tipea.
- **Guardado**: archivo de la partida versión 5 y migración 12 de SQLite (`division` por club y `primera_size`); las partidas viejas cargan con una sola división.
- Sin verificar en Unity: pantallas de contratos y de elección de cantidad de clubes, buscador y firma de libres.

## D-38 · El pie llega al balón al patear — Aceptada (pedido del usuario, 23/11/2026)
- El motor suelta el balón en el primer instante del golpeo, pero la animación de tiro dedicaba el 40 % (0,18 s) a armar la pierna: el balón salía antes de que el pie llegara. Ahora el armado dura el 12 % (≈ 0,05 s) y el pase alcanza su punto de contacto al 15 %.
  Es solo visual (el motor no cambia). Sin verificar en Unity. La sincronización fina requiere animaciones de captura de movimiento con un instante de contacto marcado (pendiente del pack de animaciones).

## D-39 · «Fútbol vintage» (Primera de 20 + Nacional de 29) y tabla completa — Aceptada (pedido del usuario, 23/11/2026)
- **Modalidades de carrera**: al elegir club hay un botón de modo. **Clásico** = los 30 clubes de siempre (con el selector de cantidad de D-37 y sin cambios). **Fútbol vintage** = **49 clubes**: Primera de **20** (los mejores 20 de la tabla anual 2026 que pasó el usuario)
  y **Nacional de 29** (los puestos 21 a 30 de esa tabla, más Godoy Cruz y San Martín (SJ), más 17 clubes del Nacional B/Primera Nacional). El Torneo, los amistosos y el modo clásico solo ven los 30 originales (`TeamDefinition.VintageOnly`, `CareerSession.PoolFor`).
- **Tabla anual 2026**: `ClubInfo.AnnualRank` ahora lleva el puesto real de cada club (datos de las capturas del usuario). Los 30 clubes viejos y los 2 vintage con puesto (Gimnasia de Mendoza 17.º, Estudiantes de Río Cuarto 30.º) se reparten por ese puesto; Godoy Cruz y San Martín no figuran y juegan el Nacional.
- **Nacional de 29**: se juega como la Primera grande: **dos zonas** (cabezas de serie por reputación en serpentina) más cruces interzonales, a una rueda (`StartSecondDivision` usa `FixtureGenerator.TwoZones` desde `ZoneSplitFrom` clubes; con menos, ida y vuelta como antes). Ascensos/descensos y promoción son los de D-37 (siguen siendo 20 y 29 clubes).
- **Clubes nuevos (17)**: nombre real, pero **planteles GENERADOS** (nombres ficticios, medias estimadas 55–74, 22 jugadores con dorsal y edad) y camiseta, estadio y capacidad aproximados. Se crean con `Tools/DataGen/vintage_clubs.py` (determinista, idempotente). Son editables en `argentina.json`.
  Para que los jugadores del Nacional sean reales hay que cargar los planteles a mano (mismo formato que los 30 de Primera); el juego los toma sin cambiar código.
- **Tabla de posiciones de la Central**: ahora muestra PTS, PJ, PG, PE, PP, GF, GC y DG, con la sigla del club para que entren las diez columnas (los promedios muestran PROM).
- Sin verificar en Unity: botón de modo en la elección de club (se movieron título, filtro y cantidad), legibilidad de la tabla con diez columnas y la zona del Nacional en el calendario. Núcleo probado con `dotnet test` (`VintageModeTests`).

## D-40 · El saque de banda sale de las manos — Aceptada (video del usuario, 23/11/2026)
- Con el saque de banda, el sacador levantaba las dos manos pero el balón salía rodando desde los pies. Ahora el balón sale desde `ThrowInReleaseHeight` (2 m, sobre la cabeza) con un arco de `ThrowInLoftDeg` (28°) (`KickPass` detecta el saque de banda); el sacador ya mostraba la acción `ThrowIn`, verificado con prueba.
- Las animaciones de `ThirdParty/Quaternius_UniversalAnimationLibrary` (D-38/ASSETS_LICENSES) **todavía no están integradas**: por eso el movimiento no cambió. Pendiente: herramienta de conversión de clips al esqueleto de 20 huesos y reproducción en `SkinnedBodyGeometry`.
- Pendiente de detallar con el usuario: «movilidad de los arqueros muy mala» (¿desplazamiento, zambullidas o animación?).

## D-41 · Ofertas con motivo, nivel igual en carrera y amistosos, dorsales y renovaciones negociadas — Aceptada (pedido del usuario, 23/11/2026)
- **Ofertas rechazadas**: el pie de la Central mostraba la **caja**, no el presupuesto de fichajes (el límite real de las ofertas); ahora muestra los dos (`FICHAJES`) y la oferta dice el motivo exacto: libro cerrado, sin presupuesto (con las cifras) o rechazada por el club (`CareerSession.CheckOffer`, `OfferBlock`).
- **Nivel de los jugadores**: en carrera la «media» salía unos 10 puntos más alta que en los amistosos (77 contra 67 de promedio) porque se mostraba el promedio de los atributos propios del puesto, que están por encima de la media por construcción (`RosterFactory.FillAttributes`). **Los partidos no cambian** (los atributos son los mismos). Lo que se muestra ahora es `RosterFactory.DisplayRating` (descuenta ese sesgo) en la plantilla, mercado, alineación, ficha y presentación: carrera y amistosos muestran el mismo número, el del archivo de equipos. Valor de mercado y sueldos siguen calculándose con los atributos (la economía no se recalibra).
- **Córner**: un toque en la pantalla salta la espera del sacador (`MatchInput.SkipWait`); el sacador aparece en el balón.
- **Dorsales**: cada jugador lleva su dorsal (`Player.ShirtNumber`, del archivo si lo trae; sin repetir en el club). En Plantilla se marca un jugador y `+`/`-` cambian el dorsal (si otro lo lleva, intercambian). El partido usa el dorsal del jugador. Guardado: archivo v6 y migración 13.
- **Nombres**: nombre de pila = primera palabra, apellido = el resto (antes «Lautaro Di» / «Lollo»); la plantilla y el mercado muestran el nombre completo.
- **Edades**: la carrera ya respeta la edad del archivo; **351 de 671 jugadores del archivo no tienen edad** y reciben una al azar (19–33). Falta cargar las reales en `argentina.json` (campo `Age`): no puedo inventarlas con seguridad.
- **Renovaciones negociadas** (reemplazan a la automática): cada jugador pide sueldo (más si es ambicioso, menos si es leal), años mínimos (más si es joven) y, si es de los mejores y juega poco, que se le prometa ser titular. El usuario ofrece sueldo, años y promesa; el jugador **se toma de 3 a 14 días** para contestar (más los ambiciosos) y acepta, contraoferta (hasta 3 rondas) o se niega y se va libre; con la moral baja se niega en el acto. Parámetros en `career.json`. Guardado: archivo v7 y migración 14.
- Sin verificar en Unity: pantalla de contratos rediseñada, botones de dorsal y toque para saltar la espera del córner.

## D-42 · Menú principal en carrusel, tema «Noche + verde cancha» — Aceptada (diseño aportado por el usuario, 23/11/2026)
- El usuario subió un diseño del menú (`Menu_Principal.dc.html`, con tres temas y dos disposiciones). La miniatura que acompañaba muestra la combinación **carrusel + «Noche + verde cancha» (2b)**, y esa es la que se aplicó: tarjetas de modo que se deslizan (la elegida grande con su descripción, las demás chicas), puntos de posición abajo a la izquierda, botón de acción abajo a la derecha, líneas de cancha tenues de fondo y los tres clubes de la portada como etiquetas arriba a la derecha («TU CLUB»). Tocar una tarjeta la elige, tocar la elegida o el botón la abre, deslizar pasa a la siguiente (`MainMenuScreen`).
- **Qué no se copió**: la tipografía Barlow (el proyecto no la tiene; se usa la fuente del juego), los íconos de las tarjetas (eran SVG; Unity no los lee) y el engranaje de ajustes (Ajustes ya es una tarjeta). El fondo es plano, así que **las figuras 3D de la portada quedan tapadas** en este menú (siguen en el código; se vuelven a ver bajando la opacidad de `FondoNoche`).
- Solo cambia el menú principal: el resto de las pantallas conserva su tema. Sin verificar en Unity.

## D-43 · Tema «Noche + verde cancha» en carrera, pausa y partido — Aceptada (diseño aportado por el usuario, 23/11/2026)
- Se subió `Pantallas.dc.html` (3a alineación, 3b HUD, 3c pausa, 3d plantel en partido, 3e–3i carrera) y `Career_Bar.dc.html`. **Aplicado**: (1) la paleta de `UiTheme` (verde césped sobre verde casi negro, texto claro, líneas y acento claro; nuevos `OnAccent`, `Line`, `AccentStrong`, `Danger`) que usan todas las pantallas del juego: el tema cambia en toda la carrera, las pestañas y el resto de los menús; (2) la barra de la carrera: GUARDAR relleno con texto oscuro, SALIR con borde, pestaña activa resaltada; (3) la **pausa** (3c): acciones a la izquierda (REANUDAR relleno, AJUSTES RÁPIDOS y SALIR AL MENÚ con borde, este en rojo), panel TÁCTICA a la derecha con selectores segmentados (mentalidad de 5 opciones y presión de 3, se aplican con un toque) y la charla del entretiempo al centro; (4) el **HUD** (3b): colores de los botones táctiles con la paleta (TIRO y PASE destacados, el resto neutros; despeje y barrida en rojo).
- **No aplicado todavía** (cambia la disposición, no solo los colores): alineación 3a, plantel y táctica en partido 3d, y las pantallas de carrera 3e–3i (Central, Plantilla, Mercado, Oficina, Finanzas). Ya toman la paleta nueva, pero conservan su disposición. El HUD no cambió de forma (botones circulares) ni de posición.
- Sin verificar en Unity.

## D-44 · Menú ordenado y estilo «plano técnico» en todas las pantallas — Aceptada (capturas del usuario, 23/11/2026)
- **Menú principal**: el fondo ahora cubre toda la pantalla (antes dejaba franjas a los costados), márgenes uniformes de 90 unidades, se quitaron las líneas de áreas que se cruzaban con las tarjetas y el texto de las tarjetas ya no se superpone: en la tarjeta grande el título va arriba y la descripción debajo; en las chicas, el título abajo.
- **Estilo de las pantallas** (de `Pantallas.dc.html`): `UiTheme.Frame` dibuja los paneles con borde fino y una marca verde en cada esquina (se usa en todos los paneles de la carrera), las tablas llevan separadores finos y encabezados en verde claro, el fondo de todos los menús lleva las líneas de la cancha tenues (marco, línea media y círculo) y el marcador del partido lleva el reloj verde con texto oscuro.
- **Sigue sin aplicarse** la reorganización de las pantallas de carrera (la disposición actual ya es parecida a la de los diseños, pero no idéntica) ni la forma del HUD. Pendiente de revisar con capturas del usuario pantalla por pantalla. Sin verificar en Unity.

## D-45 · Manual de diseño POTRERO V1 aplicado al resto del juego — Aceptada (PDF del usuario, 23/11/2026)
- El PDF «Manual de diseño» fija: plano técnico (líneas finas, esquinas rectas, marcas «+» en las esquinas), **un solo verde** de acento, pulgares primero, botón primario relleno abajo a la derecha y los secundarios solo con contorno, selectores segmentados de 2 a 5 opciones, etiquetas de prioridad solo con contorno (crítica roja, alta/media ámbar, baja neutra), tarjeta de modo elegida con sombra sólida, barra de pestañas de la carrera de 36–40 px (en el lienzo de 844 px; aquí ≈ 84 unidades), nada de texto menor a 10 px y un solo color de estado por elemento.
- **Aplicado**: marcas «+» en las esquinas de todos los paneles (`UiTheme.Frame`, ahora también en la elección de equipos y el partido amistoso); **todos los botones secundarios con contorno fino** (`UiKit.Button`); etiquetas de prioridad con contorno en la elección de club (con ámbar y rojo del manual); barra de pestañas de la carrera más alta (84 unidades) con GUARDAR/SALIR a juego; sombra sólida de la tarjeta elegida en el menú principal.
- Las pantallas «Creá tu entrenador» (3l) y «Elegí tu club» (3m) ya tenían la misma disposición que los diseños (formulario a la izquierda y vista previa a la derecha; tres columnas con selector de modo, cantidad y filtro arriba); con esto toman también el estilo. **Pendiente**: la tipografía Barlow Condensed (no está en el proyecto: habría que agregar la fuente con licencia abierta) y los íconos de línea. Sin verificar en Unity.

## D-46 · Menús de la carrera contra `Pantallas.dc.html` — Aceptada (pedido del usuario, 23/11/2026)
- Se comparó cada pantalla de carrera con su diseño (3e Central, 3f Plantilla, 3g Mercado, 3h Oficina, 3i Finanzas): **la disposición ya coincide** (columnas, paneles, tabla, tira de calendario, mosaicos y detalle, filtros y acciones); lo que no coincidía eran los estados y los colores. Cambios: los botones y mosaicos **elegidos** muestran el contorno claro (verde 900) sobre fondo verde 100 (`OutlineSkin`), la tira de calendario resalta el día de hoy y marca con borde verde los días con partido (`UiTheme.FrameEdge`), el pedido de los socios es un panel con contorno ámbar (antes marrón relleno), el cartel de campeón usa el panel del diseño, y los **colores de estado** son los del manual (verde de acento, ámbar y rojo `#e0685a`: contratos por vencer, barras de objetivos, prioridades); las barras usan la pista gris del manual.
- No se rehízo la disposición ni se movieron elementos: sin capturas de cómo se ve hoy en Unity, mover coordenadas a ciegas arriesga dejar pantallas rotas. Si alguna pantalla no se parece a su diseño, se corrige con una captura. Sin verificar en Unity.

## D-47 · Nombres completos en las tablas y fondo opaco en los menús — Aceptada (captura del usuario, 23/11/2026)
- La tabla de posiciones de la Central muestra el **nombre completo** del club (se recorta con «…» solo si no entra, p. ej. «Central Córdoba (Santiago del Es…»): para eso la Central se reorganizó con tres columnas de otro ancho (izquierda 500, partido 560, tabla 760 unidades). Lo mismo en los cruces de la copa, el calendario y el mercado.
- El fondo de todos los menús (`UiTheme.Background`) pasó a ser **opaco** (antes 82 % y dejaba ver las figuras 3D de la portada detrás de la carrera). Sin verificar en Unity.

## D-48 · Alineación unificada y jugadores libres iniciales — Aceptada (pedido del usuario, 23/11/2026)
- **Una sola vista de alineación** (`LineupBoard`, la de la foto de la pantalla «Alineación» del amistoso): cancha verde con los once como fichas (media dentro, puesto arriba, apellido abajo), dibujo con flechas, media del equipo, y columnas de suplentes y no convocados. La usan: la alineación del amistoso, **la del modo carrera** (antes una cancha vertical con colores por línea; ahora fichas del color de la camiseta del club, con flechas de dibujo y paginado de no convocados) y la **presentación previa al partido** (antes una pizarra 3D con la cámara sobre el campo; ahora la misma pantalla para el equipo propio y luego el rival, con SALTAR). El panel **PLANTEL Y TÁCTICA** del partido conserva sus tres columnas (como el diseño 3d) y pasa a pintar las fichas con la camiseta y la media, y a usar la paleta común.
- **Jugadores libres**: `argentina.json` tiene la clave `FreeAgents` (16 jugadores de la lista del usuario: nombre, puesto y edad reales de su captura; **la media es una estimación mía** a partir del valor de mercado y la edad). Se crean al empezar la carrera sin club ni contrato y se firman desde el mercado (SOLO LIBRES) sin transferencia. Para que los de 34 a 36 años no figuren como retirados, `RetirementAge` pasó de 34 a 37. Se pueden agregar más jugadores en esa clave con el mismo formato.
- Sin verificar en Unity.

## D-49 · Nacionalidad, cupo de extranjeros, más libres, orden/filtro de plantilla y contratos a trueque — Aceptada (pedido del usuario, 23/11/2026)
- **Nacionalidad** (`Player.Nationality`, `PlayerDefinition.Nationality`; archivo v8 y migración 15). La de los libres sale de las capturas del usuario; la de los clubes **la completé de memoria** para unos 40 extranjeros conocidos (Boca arranca con el cupo completo: Montero, Villa, Romero, Merentiel, Valencia, Bareiro) y **el resto figura como argentino: puede tener errores, se corrige en `argentina.json`**.
- **Libres**: ahora 86 (16 + 70 de las cinco capturas: argentinos, uruguayos, paraguayos, colombianos y chilenos), con la media **estimada** por valor de mercado y edad (`Tools/DataGen/free_agents.py`). Los que figuraban también en un plantel (p. ej. Vietto en San Lorenzo, Facundo González en River) se quitaron del plantel: manda la lista. `FreeAgentMaxAge` = 40 para que Cavani y Jara figuren.
- **Cupo de extranjeros** (reglamento de la Liga Profesional): máximo **6 con contrato** por club y **5 en la planilla** de cada partido. Fichar (oferta, cláusula o libre) con el cupo completo muestra un **cartel de alerta** y no se concreta; vendiendo o liberando a uno se puede. La alineación del partido nunca lleva más de 5 extranjeros (la automática reemplaza al de menor media; una elegida a mano con más no se guarda). **No implementado**: la regla de «2 con 10 partidos en su selección» (no hay datos de partidos internacionales), los nacionalizados (campo no cargado) ni los préstamos al exterior. Los clubes de la computadora respetan el cupo al completar plantel.
- **Plantilla**: columna NAC (extranjeros resaltados), **orden por cualquier columna** tocando su encabezado (ascendente, descendente, sin orden) y filtros por puesto (arqueros, defensores, medios, delanteros) y por nacionalidad (argentinos, extranjeros con su cupo, o una nacionalidad).
- **Contratos**: se **ofrece primero**; el jugador no muestra sus pretensiones hasta responder con una contraoferta. La decisión es un **trueque**: pesa sueldo, años y rol (figura, titular, rotación, suplente) según su personalidad (los ambiciosos valoran más el rol, los leales menos el sueldo), así que aceptar el mismo sueldo con menos años, o menos sueldo con un rol más importante, puede ser suficiente; pagar de más suma hasta un tope; si reclama minutos, el rol pesa el doble. Se puede aceptar lo que pide con un botón (se firma al instante) u ofrecer más o menos. Parámetros en `career.json`. Archivo v9 y migración 16.
- Sin verificar en Unity.

## D-50 · Minimapa con cancha, giros de la IA, salida al vestuario y medición de asignaciones — Aceptada (pedido del usuario, 24/11/2026)
- **Minimapa**: dibuja el contorno de la cancha (bordes, línea media, círculo central y las dos áreas, con proporciones reglamentarias). Se quitó «TU CLUB» del menú principal.
- **Giros de la IA al recibir el balón**: medido en simulaciones sin pantalla (`OwnerTurningTests`), el poseedor giraba de media **179° de más** en los primeros 1,5 s y **uno de cada cinco daba más de una vuelta** (decidía un rumbo nuevo para conducir o proteger el balón en cada decisión, con ruido, y cambiaba de lado). Ahora el rumbo elegido se sostiene `OwnerCommitDecisions` = 2 decisiones (un pase o un tiro sí lo interrumpen; `TurnPenalty`, un castigo por girar, queda en 0 porque con la persistencia alcanza y empeoraba la presión del jugador): el giro de más baja a la mitad o menos y no hay vueltas enteras. Balance en 300 partidos sin pantalla: 2,47 goles por partido y 84,8 % de pase (dentro de la banda). Se aflojaron tres pruebas sensibles a la semilla (robar el balón presionando: más de la mitad en vez del 55 %; el cierre del partido tras el tiempo agregado y el arquero que vuelve al arco en cancha cerrada) porque la IA decide distinto.
- **Fin del partido**: los jugadores dejan de correr, caminan a la banda de los bancos, los dos equipos se saludan en dos filas enfrentadas (9 s) y después entran al **túnel de vestuarios** (en el medio de la banda de la cámara, con hueco en los carteles LED) de a uno, escalonados y a ritmos distintos (primero el local, los arqueros más lentos); un toque lo salta y aparece el resumen. Es solo visual: el motor ya había terminado. No aplica a la prueba de rendimiento.
- **Asignaciones (prueba de rendimiento: 587 KB/s)**: con `AllocationTests`, el motor y la copia de la instantánea asignan **menos de 64 B por paso (en la práctica 0)**, así que la basura viene de la capa Unity. Revisé las rutas calientes (etiquetas, radar, HUD, marcador) y no encontré asignaciones por fotograma. La cifra del panel era una diferencia de la memoria de Mono, que **en el editor incluye lo que asigna el propio editor**; ahora se mide con el contador «GC Allocated In Frame» de Unity (exacto por fotograma). Para ubicar el resto hace falta el Profiler de Unity (módulo de memoria, filtrando `GC.Alloc`) o medir en el celular.

## D-51 · Temas musicales en los partidos y Magalenha en el menú — Aceptada (pedido del usuario, 24/11/2026)
- Todos los partidos tienen temas de fondo, uno tras otro con fundido cruzado de 3 s y sin silencios. Con **Boca de local**, 3 de cada 4 temas son de La 12 (4 archivos); el resto, y todos los temas de los demás equipos, salen al azar de un repertorio de 13 (sin repetir el anterior). Azar de presentación (semilla por reloj), no de juego.
- Memoria en el A13: solo hay 2 temas cargados a la vez; el siguiente se carga con `Resources.LoadAsync` mientras suena el actual y el anterior se descarga al terminar el fundido. El primero se carga sincrónicamente al empezar el partido.
- Los temas de estudio suenan a 0,55 (la hinchada de La 12, a 0,8) y respetan el volumen «estadio».
- Menú: «Magalenha» (Sergio Mendes) alterna con la música anterior; arranca por una al azar y pasa a la otra al terminar.
- Peso: `Resources/Audio` pasó de 3,7 a 17 MB. Dos archivos subidos («La colita», «It's a heartache») estaban dañados y quedaron fuera.
- **Sin probar en Unity.** Si al cambiar de tema se nota un tirón, en el Inspector hay que poner los clips de `Audio/songs` y `boca_song_*` en «Load Type: Streaming».

## D-52 · Estadio con gradas escalonadas, techo y torres de luz — Aceptada (pedido del usuario, 24/11/2026)
- Las tribunas dejan de ser cajas planas de un color: cada anillo son 5 escalones de 1,1 m de profundidad y 0,55 m de alto (cemento en tonos por anillo, escalones alternados), con **pasillos** oscuros cada 18 m, un **muro** al fondo y, con 2 anillos o más (capacidad > 20.000), **techo** sobre los últimos 3 escalones con columnas en los pasillos.
- El público es una fila por escalón (antes 2 por anillo), en 3 mallas (una por tribuna) y sin figuras sobre los pasillos. La cabecera izquierda es la «popular» del local (casi todos con su camiseta); la derecha tiene mucha gente del visitante; el lateral es mezclado.
- Cuatro **torres de reflectores** en las esquinas (poste y panel de 15 lámparas), sin luces reales. Todo lo fijo sale en las mallas agrupadas por color (el estadio sumó ~6 colores, o sea unas pocas llamadas de dibujo más).
- Separación del público: `CrowdSpacing` 2,4 / 1,6 / 1,1 m (bajo / medio / alto; antes 2,2 / 1,4 / 0,95), porque hay más filas. Estimado en calidad alta: ~5.000 figuras (~240.000 vértices).
- **Sin medir en Unity**: hay que mirar los FPS en el A13 en calidad media y alta; si bajan, subir `CrowdSpacing` o quitar filas alternas.
- Sin tocar: la vista isométrica de la pantalla del estadio (`CareerStadiumScreen`), que sigue con su dibujo propio.

## D-53 · Ningún texto se sale de su recuadro — Aceptada (pedido del usuario, 24/11/2026)
- Causa: `UiKit.Label` creaba los textos con desborde horizontal libre; un texto más largo que su recuadro se salía y pisaba al vecino (caso visto: «PRIMERA: 20 CLUBES · NACIONAL: 29» sobre el botón de filtro).
- `UiKit.Label` y `UiKit.Button` ajustan ahora el texto a su recuadro (`UiKit.FitToBox`: se achica hasta el 55 % de la letra y, si aún no entra, pasa a otra línea). Las etiquetas de botón dejan 10 unidades de margen a cada lado y siguen al botón si se lo redimensiona (`UiButton.Place`). Se desactiva con `fit: false` (solo las etiquetas sobre los jugadores, que cambian cada cuadro). Quien cambie el tamaño de letra después de crear un texto debe usar `UiKit.SetFontSize`.
- Fila superior del selector de club re-medida (modo 290, cantidad 400, filtro 270, contador 110) para que no se pisen ni se achique de más.
- Texto de ayuda de la pausa movido a `ui_es/ui_en.json` (`match.tactic_help`), estaba incrustado en el código.
- `Tools/ui_text_audit.py [--lang es|en]` mide con Liberation Sans (igual que la Arial de Unity) los textos de claves de idioma y avisa si alguno no entra ni achicado. No cubre los textos armados en ejecución (nombres, números): el club más largo, «Central Córdoba (Santiago del Estero)», mide 646 en una caja de 540 y ahora se achica.
- **Sin probar en Unity**: el ajuste automático de Unity (`resizeTextForBestFit`) hay que mirarlo en pantalla; el audio de solapes entre botones hermanos arrojó solo casos de estados alternativos (no visibles a la vez).

## D-54 · Pase sin botón, arqueros, descanso, clima, público local y gradas de cuatro anillos — Aceptada (pedido del usuario, 24/11/2026)
- **Pase «solo»**: la causa era un *mal toque* aleatorio del motor (`HeavyTouchRate`): al correr rápido con la pelota, hasta 0,3 veces por segundo se escapaba hacia delante sin que se pulsara nada. Con el jugador que controla la persona ahora solo ocurre con un rival a menos de `HumanHeavyTouchRange` (4 m) y con la mitad de probabilidad (`HumanHeavyTouchScale`). Prueba nueva: 20 carreras de 8 s con cancha vacía, ninguna pérdida (antes fallaba).
- **IA y compañeros solos**: al elegir a quién pasar, el premio `FreeTeammateWeight` (0,06) se reparte entre los pases **centrado en el promedio** según la distancia del rival más cercano al receptor (`FreeTeammateRange` 8 m). Sin centrar, cualquier peso subía los pases de 65 a 106 por equipo y bajaba los goles a 1,5–2,2; centrado y con 0,06: goles 2,50, pase 85,6 % (600 partidos). Efecto medido: el rival más cercano al receptor pasa de 10,56 a 10,91 m. Es un empujón chico a propósito; subirlo cuesta goles.
- **Arqueros**: (1) la estirada se compromete: una vez en el aire no corrige su punto de llegada por variaciones menores de `KeeperDiveRetarget` (1,2 m); (2) en pantalla, el lado de la estirada y hacia dónde mira el cuerpo se fijan al lanzarse (antes se recalculaban cada cuadro y el arquero giraba en el aire); (3) con el balón en las manos, este queda **delante del pecho** (`KeeperHoldForward` 0,32 m, `KeeperHoldHeight` 1,2 m; antes sobre la barriga a 1,0 m, que se veía en la «pera») y los brazos lo abrazan con las manos a los costados. El modelo no tiene dedos: «cerrar las manos» se resuelve juntándolas contra el balón.
- **Descanso**: con `MatchEngine.ManualHalfTime` (activo en los partidos jugables, no en el benchmark ni en las simulaciones) el motor se detiene al final del primer tiempo con el campo **como estaba**, el menú se abre con la charla y los cambios, y el segundo tiempo arranca (`StartSecondHalf`: posiciones, saque del medio y cartel «SEGUNDO TIEMPO») al cerrar el menú. Los cambios del descanso se hacen en el acto.
- **Clima**: `MatchWeather` pasó a `Core/Domain`. El pronóstico de la carrera ya no es solo un texto: el partido usa ese cielo. Los amistosos eligen clima en «Ajustes del partido» (al azar 55 % sol / 25 % nublado / 20 % lluvia, o fijo). **Lluvia**: césped más oscuro y mojado, lluvia dibujada (380 gotas en una malla que sigue al balón), velo azul oscuro sobre la imagen, ruido de lluvia, y en el juego el balón rueda más (`RainRollScale` 0,8) y los controles fallan más (`RainMiscontrolScale` 1,3). **Nublado**: velo gris y césped algo apagado, sin cambios de juego. No hay niebla ni noche: los materiales del estadio no usan luces de Unity.
- **Estadio**: hasta **4 anillos** (el cuarto, con más de 60.000 de capacidad y en los amistosos), con las torres de luz detrás de las gradas. **Todo el público es del local**, con los colores de las camisetas titular y suplente de su club.
- **Textos**: el aviso de saque y los demás avisos de partido llevan contorno oscuro para leerse sobre el público; el resumen final del benchmark ahora entra en su recuadro (ajuste automático, D-53).
- **Medidor de basura**: el benchmark imprime las asignaciones **por parte del cuadro** (`AllocProbe`: controles, motor, eventos/marcador, vistas previas, dibujo, radar, aro del jugador, nombres, resto). La causa de los ~1.000 KB/s aún no está ubicada; esa lista la dirá en la próxima corrida.
- **Animaciones Quaternius**: el pack (UAL1) solo trae locomoción y gestos sueltos (Idle, Walk, Jog, Sprint, Jump, Roll, Punch, Push, Death…): **no tiene patear, entrada, estirada de arquero ni saque de banda**. No se integró porque exige retargetear 65 huesos a nuestros 20 y no cubriría los movimientos de fútbol; ver la propuesta en el mensaje de entrega.
- Pruebas: `OwnerTurningTests` acepta 80° (antes 70°; medía 72,5° tras cambiar la secuencia de azar; sin el arreglo medía 179°).

## D-55 · Cinco canciones más en el menú y selector de canciones — Aceptada (pedido del usuario, 24/11/2026)
- Menú: 7 canciones (el loop brasileño, Magalenha y cinco de Baila Nova). Suenan una tras otra, empezando por una encendida al azar y siguiendo en orden. En **Ajustes → Audio** hay una fila por canción (SÍ/NO) y «CANCIONES ENCENDIDAS: n / 7» que las apaga o enciende todas. La elección se guarda (`GameSettings.MenuSongs`, máscara de bits); si se apaga la que suena, pasa a la siguiente encendida; con todas apagadas el menú queda en silencio. No se cambia en el partido (ahí la música no suena).
- La pantalla de ajustes muestra ahora dos columnas (el audio tiene 13 filas).
- Audio en `Resources/Audio` recodificado a mono y con `.meta` de *Streaming* para las canciones de menú (ver `ASSETS_LICENSES.md`); **los `.meta` están escritos a mano y sin probar en Unity**: si Unity los rehace o muestra un error de importación, ajustar «Load Type: Streaming» desde el Inspector.
- Se subieron 5 archivos, no 2 como decía el mensaje: están los 5 en el menú.

## D-56 · Dorsal y escudo en espejo — Corregido (reporte del usuario, 24/11/2026)
- El dorsal de la espalda se veía espejado (un 12 se leía como «S1»). En `SkinnedBodyGeometry.AddDecal` el sentido horizontal del parche estaba al revés para ejes de mano izquierda de Unity: ahora la espalda usa `0.5 + x/ancho` y el escudo del pecho `0.5 − (x − centro)/ancho`. `Tools/SkinCheck` sigue en orden. **Sin ver en Unity**: confirmar con una captura de espaldas; el escudo conserva su lugar en el pecho (si estuviera en el lado equivocado, se cambia el signo de `CrestPatchX`).
- Botones de ataque y defensa: ya cambian según la situación (`TouchControls.SetContext`); ver el mensaje de entrega.

## D-57 · Animaciones de fútbol de Mixamo en los jugadores — Aceptada (pedido del usuario, 24/11/2026)
- **Importador** (`Tools/mixamo/`, Python con numpy): lee los FBX de `ThirdParty/Mixamo_Soccer`, los **retargetea** al esqueleto de 20 huesos del juego y escribe `Resources/Anim/clips.bytes` (156 KB, 20 clips a 30 fps, rotaciones locales en int16). Cada hueso del juego copia la orientación en el mundo de su hueso de Mixamo respecto de la pose de referencia (T-pose), corregida por la diferencia entre ambas poses de referencia (brazos en T contra pose A) y por el cambio de ejes de mano derecha a la izquierda de Unity (espejo en X). Se quita el avance horizontal del cuerpo (lo mueve el motor) y se conserva la altura y el vaivén de la pelvis, a la escala de la pierna del juego (0,998). `python3 Tools/mixamo/import_animations.py --preview` dibuja hojas de esqueletos para revisar las poses sin Unity; el manifiesto es `Tools/mixamo/clips.json` (qué archivo y qué tramo de cada uno).
- **Reproducción** (`AnimClips`, `ClipPlayer`, enganchado al final de `PlayerModel.Pose`): reposo (el arquero tiene el suyo), caminata, trote, carrera y esprint según la velocidad del suelo (con histéresis y cadencia proporcional a la velocidad), patada, pase, tiro (en carrera, otro), primer toque, cabezazo, barrida, tropiezo, saque de banda (con la pose de espera), estirada a cada lado (la de la izquierda es la derecha espejada), achique del arquero y balón en las manos. Los cambios se mezclan con un fundido de 0,14 s, también desde y hacia la animación procedural, que queda para lo que no tiene clip: **entrada de pie y festejo**. Sin asignaciones por fotograma. Si falta el archivo, todo sigue como antes.
- La estirada fija el lado y hacia dónde mira el cuerpo al lanzarse (mira al balón; el clip ya se tira de costado).
- **Sin ver en Unity.** Lo revisado: formato del archivo con un lector independiente, y hojas de esqueletos de las 20 animaciones. Lo que puede salir mal y hay que mirar: pies que patinan al correr, manos y muñecas (el cuerpo no tiene dedos), el instante del golpe respecto de la salida del balón, y la barrida y la estirada, que recortan y aceleran el clip a la duración del motor (0,55 s + 0,6 s de recuperación la primera).
- Sin usar por ahora (están en `ThirdParty`): trote hacia atrás y de costado, giros al caminar, cojear, levantarse, atajadas y saques del arquero, remates especiales. Se pueden sumar en `clips.json`.

## D-58 · Saques: el ejecutante se da vuelta y el lateral sale con el gesto — Corregido (reporte del usuario, 24/11/2026)
- **El arquero se giraba para atrás y pateaba** en el saque de arco: llegaba al balón de espaldas al campo (iba al punto «detrás del balón» desde adelante) y pateaba de un salto. Ahora, al llegar, el ejecutante **se queda quieto y se da vuelta** hacia donde va a sacar (`TakerTurnRate` 7 rad/s) antes de ejecutar: hacia adentro en un lateral, hacia el balón en los demás saques. Espera hasta `TakerFaceTolerance` (0,5 rad) o `TakerFaceTimeout` (1,2 s).
- **Lateral**: el ejecutante se pega a la línea (`ThrowInReach` 0,6 m, `ThrowInStandOutside` 0,35 m), levanta el balón (queda arriba de su cabeza durante la espera) y el gesto empieza `ThrowInReleaseDelay` = 0,5 s antes de que el balón salga (lo que tarda la animación en soltarlo). Antes salía el balón al llegar y el gesto empezaba después. Mientras camina a la línea ya no lleva los brazos levantados.
- El arquero saca (saque de arco, despeje) con su **patada de arquero** de Mixamo (`keeper_kick`).
- Prueba nueva: en 12 partidos (75 saques) el ejecutante mira hacia adentro o hacia el campo rival y en el lateral el balón sale ≥ 0,4 s después de empezar el gesto.
- **Sin ver en Unity**: confirmar que el giro previo se ve natural (giro en el lugar) y que el balón sale en el momento de soltarlo.

## D-59 · Introducción de TV antes del partido — Aceptada (pedido del usuario, 24/11/2026)
- Después de las dos pantallas de alineación (`TacticalPresentation`) y solo en 11 contra 11 (no en el benchmark): el **visitante y 3 s después el local** salen del túnel de a uno (cada 0,28 s, al trote suave) y se ubican en dos filas frente a la cámara, junto a la banda de los bancos; cada equipo **posa para la foto** (2,6 s, con una cámara baja de frente) y por último todos **corren a su puesto de saque** (escalonados) mientras la cámara vuelve a la transmisión. Duración ≈ 20 s. La placa de TV muestra LOCAL o VISITANTE con el nombre del club y su dibujo cuando empieza a salir cada equipo y en cada foto, y la hinchada ruge en cada una. Sin música: hinchada y el pitazo del saque.
- Un toque en cualquier parte salta la secuencia (también PASE o TIRO). **Ajustes → Gráficos → INTRODUCCIÓN DE LOS EQUIPOS** la apaga (se guarda).
- Es solo visual, como la salida del final: `MatchView.BeginTeamIntro` pone a cada jugador según el tiempo (hidden mientras está en el túnel); el motor espera. Todas las cifras (tiempos, separaciones, alturas de cámara) son constantes `Intro*` de `MatchView`.
- **Sin ver en Unity**: confirmar los encuadres (la toma general abarca las dos filas, la de la foto el equipo entero), los tiempos y que la cámara no atraviesa los bancos ni el túnel. Sin árbitro, capitanes ni moneda (nivel «medio» elegido); la pose de la foto es la de reposo porque «Male Action Pose» es una estocada.

## D-60 · Fichas de las alineaciones: siempre del color del club — Aceptada (pedido del usuario, 24/11/2026)
- En todas las pantallas de alineación (amistoso, carrera, presentación y «Plantel y táctica» del partido) la ficha va **siempre del color de la camiseta del club** y el número de la media en **blanco o casi negro, el que más contraste da** (relación de contraste de la WCAG con la luminancia relativa; antes era un umbral de brillo). Antes la ficha cambiaba de color según el estado (naranja la elegida, gris el no disponible, ámbar el cambio pedido) y el número se pintaba de naranja si jugaba fuera de posición.
- Ese estado pasó a un **anillo** detrás de la ficha (`LineupBoard.Token.Ring`): verde-agua para la ficha elegida, rojo para no disponible o expulsado, naranja para fuera de posición o cambio pedido; sin anillo, sin aviso.
- **Sin ver en Unity**: confirmar que el anillo se lee sobre el césped y que con camisetas blancas o muy claras la ficha se distingue (el borde ya lo da el fondo oscuro de la cancha; si hiciera falta, un contorno fino).

## D-61 · Traspasos: transferibles, ofertas, cesiones y recompra — Aceptada (pedido del usuario, 24/11/2026)
- **Lista de transferibles con precio**: cada jugador del plantel puede marcarse «en venta» (con precio, por defecto su valor × `ListedAskFactor`) y/o «cedible». Los marcados reciben ofertas con más frecuencia (`ListedOfferChancePerWeek`) y el múltiplo del precio pedido que ofrecen depende del perfil del club comprador (`ListedOfferMean`).
- **Ofertas por jugadores que no están en la lista**: llegan al valor de mercado, por debajo o por encima según el perfil del club (`UnlistedOfferMean/Spread`). Cada una trae la **postura del jugador** (`PlayerStance`: quiere irse / duda / quiere quedarse), calculada según si es titular, la reputación del club comprador, personalidad, edad y moral. «Hablar con el jugador» muestra esa postura; si duda, se lo puede retener con una **mejora de contrato** (+`KeepRaise` de sueldo y `KeepYears` años; sube la moral). Rechazar a quien quería irse le baja la moral; venderlo contra su voluntad también (`SoldAgainstWillMorale`).
- **Cesiones**: se puede ceder (los de la lista, o por oferta) y **pedir cesiones** a otros clubes desde Mercado. Dos tipos: **préstamo hasta fin de temporada** (vuelve solo) y **préstamo con compra obligatoria** (si juega `LoanMinMinutes`, al cerrar la temporada el club que lo tiene lo compra por el monto pactado). El sueldo se reparte según `BorrowerWageShare`; `WeeklyWages` lo contempla.
- **Recompra**: al aceptar una venta se puede fijar una cláusula de 1 a `BuybackMaxYears` años con un monto mínimo de `BuybackMinFactor` × el precio de venta. Se ejerce desde Traspasos → Cesiones mientras el libro esté abierto.
- Las ofertas pendientes se pierden al cerrarse el libro. **No se guardan en el archivo** (solo listas, préstamos y recompras: `CareerFile` versión 10). El repositorio SQL no persiste estos datos nuevos.
- Todas las cifras en `career.json`; textos en `ui.*`/`news.*`. Pruebas en `TransferTests`.
- **Sin ver en Unity**: la pantalla nueva `CareerTransfersScreen` (botón TRASPASOS en Mercado; botones PEDIR CESIÓN en el panel de acciones) compila con los stubs pero no se ejecutó. Confirmar que no se solapan las posiciones y que cada botón responde.

## D-62 · Reserva y desarrollo de juveniles — Aceptada (pedido del usuario, 24/11/2026)
- **Reserva simulada** (plantel aparte, sin partidos jugables): la camada anual de la cantera llega a la reserva (`PlayerCondition.InReserve`), con contrato de juvenil (`YouthWageFactor` × el sueldo de un profesional) y sin debut. `Squad(clubId)` es ahora **solo primera**; `ReserveSquad` y `FullRoster` completan. Cada semana (lunes) los mejores `ReserveStarters` de la reserva suman 90 min y los siguientes `ReserveBench`, 30 (no cuentan en `SeasonMinutes` de primera). Su moral tiende a 65 si juegan y a 35 si no.
- **Subir y bajar**: edad mínima para primera **16**. **Subir** da contrato profesional (sueldo de profesional, `PromotedContractYears`). **Bajar** solo si **ya debutó en primera** (`Debuted`, se marca al jugar un partido), tiene **≤ 21 años** (`MaxReserveAge`) y hay lugar (`MaxReserveSize` 24). Los jugadores que ya existían al empezar cuentan como debutados.
- **Al superar los 21**: al cierre de temporada firman contrato de primera. **Decisión mía**: en el club del usuario siempre (aviso en el buzón; luego puede venderlos o cederlos); en los de la computadora, si están a nivel (`AiPromoteRank`/`AiPromoteMargin`), y si no se van libres. La computadora también sube canteranos a nivel cada temporada y antes de fichar libres. Reserva de la computadora limitada a `MaxAiReserveSize` (10); si la del usuario se pasa de 24, se suelta al de menor potencial.
- **Desarrollo** (hasta `DevMaxAge` 24 años, en primera y reserva): puntos de atributo semanales = `DevPointsPerWeek` × edad × minutos × moral × entrenador de juveniles × cercanía al potencial; se frena y se detiene en el **potencial**, que es **oculto**: el usuario ve una estimación (`VisiblePotential`, error según su entrenador de juveniles y, en ajenos, según el ojeo). Hasta ahora **no existía ningún desarrollo**: los planteles solo bajaban con los retiros. Efecto colateral: las medias de la liga se sostienen en lugar de caer, los sueldos (exponenciales en la media) suben y la caja de los clubes más débiles queda más justa en 5 temporadas; la prueba de 5 temporadas sigue pasando.
- Persistencia: `CareerFile` versión 11 (reserva, debut, progreso). El repositorio SQL no guarda estos campos. No hay declive por edad para los veteranos (pendiente).
- Unity: pantalla `CareerReserveScreen` (botón RESERVA Y JUVENILES en Plantilla), con pestañas Reserva / Primera (jóvenes). **Sin ver en Unity**.
- Pendiente: tabla de reserva/liga visible, partidos jugables de reserva, declive de veteranos y ajuste fino de `DevPointsPerWeek` jugando una carrera real.

## D-63 · Estadísticas de la reserva, declive de veteranos y retiro anunciado — Aceptada (pedido del usuario, 24/11/2026)
- **Estadísticas de partidos de los juveniles**: la reserva juega cada semana con probabilidad `ReserveMatchChance` (60 %); los que juegan suman partido, y al azar goles, asistencias (según su línea y su media, `ReserveGoalChance`) y una nota (según media, moral y azar). Se guardan aparte (`Data.ReserveStats`) de las de primera (`SeasonStats`) y se reinician cada temporada. La pantalla de reserva muestra por jugador: partidos, goles, asistencias y nota en la reserva, y partidos y minutos en primera, más moral; un botón **ORDEN** ordena por potencial, media, nota, partidos, minutos en primera o edad, para ver quién juega más o menos. El `*` marca al que todavía no debutó. Los datos de la reserva son simulados (no hay partidos reales de reserva).
- **Declive** desde los 30: cada jugador tiene un comienzo **al azar entre 30 y 33 años, fijo por jugador** (`DeclineMinAge`, `DeclineOnsetSpread`) y una velocidad personal (0,5–1,5); la pérdida semanal crece con los años desde que empezó y varía al azar cada semana. Cae sobre todo en atributos físicos (65 %) y el resto en los de su línea; los arqueros y los profesionales declinan más despacio.
- **Retiro**: edad de retiro **34** (antes 37) y 20 % más de probabilidad por cada año sobre esa edad. Se sortea **al empezar la temporada** (determinista por jugador y temporada); el jugador del club del usuario que se retirará **lo anuncia en el buzón** («última temporada») y figura en dorado y con aviso en Contratos. Al terminar la temporada se retiran los anunciados (con el mismo destino de antes: cuerpo técnico o salón de la fama). En partidas viejas no hay anuncios la primera temporada.
- Persistencia: `CareerFile` versión 12 y migración SQL 17 (reserva, debut, desarrollo, declive, retiro anunciado y estadísticas de la reserva). El repositorio SQL sigue sin guardar las listas de transferibles, préstamos y recompras de D-61.
- **Sin ver en Unity**: columnas nuevas de la pantalla de reserva (fuente 19; revisar que entren), botón ORDEN y el dorado de Contratos.
- Pendiente: ajustar el ritmo del declive y la edad de retiro jugando carreras largas; el declive baja la media de la liga, que antes solo crecía por la cantera.

## D-64 · Sistema de equipaciones por máscara (datos, material y shader) — Aceptada (pedido del usuario, 24/11/2026)
- Primera parte del nuevo sistema de camisetas del manual: `KitData` (patrón y colores `#RRGGBB` serializables en JSON, con los 6 patrones `PLANO_TECNICO`, `BASTONES`, `BANDA_DIAGONAL`, `FRANJA_HORIZONTAL`, `MITADES`, `MANGAS_CONTRASTE` y la paleta del manual), `KitRenderer` (un material compartido y un `MaterialPropertyBlock` reutilizado; pinta camiseta, short y medias sin crear materiales) y el shader `Football/Kit` (`Resources/FootballKit.shader`).
- **Máscara**: atlas de 8 celdas (6 camisetas + short + medias), RGB: R base, G secundario, B detalle (prioridad B > G > R), leído con `step(0,5)` y filtro Point: cortes netos, sin degradados. Se pinta por código (`KitRenderer.BuildMaskAtlas`, 2048×256, sin mipmaps, lineal) y se puede reemplazar por arte propio con esos mismos ajustes. Luz de dos tonos (`step`) con la luz del estadio; sin brillo. La grilla técnica y las marcas «+» solo se dibujan en vista previa (`technicalGrid`).
- Decisiones mías: la camiseta lisa de los clubes (`Solid`) y la V (`Chevron`), que no existen en el catálogo nuevo, se convierten a `PLANO_TECNICO` (sin grilla en cancha); la línea del short y las franjas de las medias usan el color de detalle; en `MANGAS_CONTRASTE` mangas, puños y cuello usan el secundario; en la banda diagonal la espalda queda lisa para que se lea el dorsal; el recuadro liso del dorsal se aplica a bastones, banda, franja y mitades.
- Compromiso conocido: con propiedades por instancia (para usar `MaterialPropertyBlock` + GPU instancing) el material queda fuera del SRP Batcher; los renderers con huesos no usan instancing.
- **No integrado todavía** al `PlayerModel` actual (malla única con color por vértice y shader `Football/Player`) ni a `KitShowroom`: necesita mallas de prendas con la convención de UV de `KitRenderer` (frente en la mitad izquierda, espalda en la derecha). Falta también el editor y el selector de camisetas, el dorsal en Barlow Condensed y el escudo real como textura.
- **Sin ver en Unity**: el shader no se compiló; el C# se compiló contra stubs y las máscaras se renderizaron con el código real para revisar las formas.

## D-65 · Editor de camisetas, sexto patrón en cancha y escudos — Aceptada (delegado por el usuario, 24/11/2026)
- **Escudos**: se mantiene el escudo procedural (`ClubCrest`, D-12: sin escudos oficiales). No se agrega soporte de PNG hasta que haya imágenes que usar.
- **Jugadores en cancha**: el cuerpo ya dibuja el diseño de la camiseta con geometría y color por vértice (rayas, franja, banda, V, mitades); en lugar de reemplazarlo por el sistema de máscaras (D-64), que necesita otras mallas y no se puede probar sin Unity, se le agregó el sexto patrón del manual, **mangas en contraste** (`KitPattern.Sleeves`: las mangas van en el color secundario; el cuello ya lo hacía). `KitRenderer` y el shader `Football/Kit` quedan listos para mallas de prendas nuevas, sin usar.
- **Editor** (`KitEditorScreen`, botón EDITAR CAMISETA en la pantalla de equipos del amistoso): edita la camiseta CASA del club elegido (patrón con los seis del manual y muestras cuadradas para camiseta, secundario, short y medias), con el jugador 3D en vivo. GUARDAR la escribe en `kits.json` (`KitStore`, carpeta de datos del juego) y la aplica a todos los modos (también carrera y torneo, que leen el mismo catálogo); RESTAURAR vuelve a la original del archivo de equipos. Los colores del editor son la paleta del manual más seis de uso común en los clubes.
- Limitaciones: no edita la VISITANTE ni el dorsal (los dorsales se editan en la plantilla); el color de detalle del manual se iguala al secundario en cancha; la camiseta lisa y la V de los clubes se muestran como LISA en el editor (la V se pierde al guardar).
- **Sin ver en Unity**: la pantalla nueva (posiciones, textos, muestras), el botón en la pantalla de equipos y el patrón de mangas sobre el cuerpo.

## D-66 · Realismo y escudos reales para uso personal — Aceptada (pedido del usuario, 24/11/2026)
- El usuario aclaró que el juego es de uso personal y lo quiere lo más realista posible. Esto **reemplaza lo decidido en D-65 sobre los escudos**: se admiten escudos reales, pero **los aporta el usuario**; el repositorio no los incluye ni los descarga (son marcas registradas y el repositorio está en GitHub).
- `CrestLibrary` busca `Resources/Crests/<club>.png` (nombre en minúsculas, sin tildes, con guiones bajos); `ClubCrest` lo muestra en lugar del procedural en todas las pantallas. Carpeta recomendada: `Assets/MisEscudos/Resources/Crests` (fuera de lo que `ACTUALIZAR_JUEGO.bat` sincroniza, así no se borran). La lista de nombres está en `Docs/COMO_AGREGAR_ESCUDOS.md`; la carpeta está en `.gitignore`.
- **Pendiente**: el escudo real todavía no se ve en el pecho de la camiseta durante el partido (ahí el escudo es una de las variantes procedurales del atlas de decals); requiere pasar la textura al atlas o a otro decal. Se hará cuando el usuario tenga las imágenes.
- **Sin ver en Unity**: el escudo real en las tarjetas, la ficha del club y la carrera.

## D-67 · Realismo de competiciones, fase 1: fases finales y Trofeo de Campeones — Aceptada (pedido del usuario, 24/11/2026)
- El usuario pidió «todo el realismo» y eligió empezar por las **competiciones** (liga con fase final, Copa Argentina y Supercopa, Libertadores y Sudamericana) y verificar los datos buscando en internet. Fuentes consultadas para el formato 2026: ESPN Deportes («cómo será el formato de los torneos del fútbol argentino 2026»), La Nación, Ámbito y la página de Wikipedia de la Liga Profesional 2026. **No se confirmó contra el reglamento oficial de la AFA**, y las fuentes se contradicen en detalles (descensos, desde cuándo rige el nuevo reparto de cupos).
- **Hecho en esta fase**: el Apertura y el Clausura tienen **fase final** (`AperturaPlayoff`, `ClausuraPlayoff`): los 8 mejores de cada zona (16 clubes) se cruzan en octavos (1.º de una zona contra el 8.º de la otra, y así en llave estándar), cuartos, semis y final, **a partido único con penales** si empatan; de local el mejor ubicado de la fase regular (la final no se juega en cancha neutral, simplificación). El **campeón del torneo es el que gana la final**, no el primero de la tabla; la fase regular queda «en curso» hasta entonces. El **Trofeo de Campeones** (campeón del Apertura contra el del Clausura, partido único; si es el mismo club no se juega) se arma cuando terminan las dos fases finales. El calendario se alargó (`BreakBetweenTournaments` 21 → 56 días) y la temporada completa entra en el año calendario (prueba). La tabla anual y los promedios siguen contando solo la fase regular.
- Con menos clubes (sin zonas) y en el modo Torneo no hay fase final. El buzón avisa si el club del usuario clasificó o quedó afuera.
- **Pendiente de esta línea** (próximas fases): Campeón de Liga por tabla agregada de las dos fases regulares; Copa Argentina de 64 equipos con su calendario y Supercopa; Copa Libertadores y Sudamericana (cupos: campeón del Apertura, del Clausura y de la Copa Argentina, más los mejores de la tabla anual, con reordenamiento si repiten) con rivales extranjeros; descenso según el reglamento vigente; formato 2027 (30 fechas todos contra todos y dos fases finales por año, anunciado en octubre de 2026).
- **Sin ver en Unity**: la interfaz de carrera muestra las fases finales con los mismos textos de la copa (octavos, cuartos, semis, final) y el nombre de la competición; hay que revisar el Hub y el calendario.

## D-68 · La media sube o baja según el rendimiento y la edad; rivales reales en las copas internacionales — Aceptada (pedido del usuario, 24/11/2026)
- **Rendimiento**: cada semana la media se mueve de a poco según qué tan bien juega el jugador respecto de lo que se espera de su nivel. `PerformanceIndex` (−1 a 1) compara su forma (media móvil de sus notas, también las de la reserva simulada) con la nota esperada para su media (6,0 + 0,03 por cada punto sobre 65: a los mejores se les pide más). Efecto según la edad: **jóvenes** (hasta 24): crecen entre 0,5× y 1,4× según rinden (nunca retroceden por rendir mal); **madurez** (de 25 hasta que empieza su declive): suben o bajan ±`DriftPointsPerWeek` (0,2) por semana según rindan, con techo de `DriftOverPotential` (3) puntos sobre su potencial; **veteranos** (declive desde los 30–33): rendir bien frena el declive (0,6×) y rendir mal lo acelera (1,4×). El cambio de una temporada es de uno o pocos puntos de media (probado: de 0,5 a 4 puntos con rendimiento extremo sostenido; sin cambio si rinde lo esperado). Corre todas las semanas del año, durante toda la carrera.
- Se guarda la media al empezar cada temporada (`SeasonStartRating`) y la pantalla de reserva (columna MEDIA, «72 +2») y la de contratos («Media +2 esta temporada») muestran cuánto cambió. `CareerFile` versión 13, migración SQL 18.
- **Convocatoria de emergencia** (`MatchSquad`): si en primera quedan menos de 18 jugadores disponibles (lesiones, sanciones, retiros), se convoca a los mejores de la reserva desde los 16 años, que siguen en la reserva y debutan al jugar. Antes, un club con menos de 11 disponibles hacía fallar el partido. Los clubes de la computadora también fichan un arquero libre si les falta (mínimo `MinAiGoalkeepers`) aunque el plantel esté completo.
- **Rivales de las copas internacionales: reales** (Libertadores y Sudamericana), decisión del usuario. Se hará en la fase 3 de las competiciones (D-67): hace falta un archivo de datos con los clubes de otros países (nombre, país, nivel estimado), con la misma salvedad de D-12 (nombres reales, medias estimadas por nosotros, uso personal, sin escudos en el repositorio) y la verificación en internet de los participantes de cada edición.
- **Sin ver en Unity**: el cambio de media en las columnas de reserva y en el detalle de contratos.

## D-69 · Festejos con bailes, intro con ambiente y tribuna, medidor de asignaciones y escudos del usuario — Aceptada (pedido del usuario, 24/11/2026)
- **Animaciones nuevas** (Mixamo, subidas por el usuario; las de la raíz del repositorio se movieron a `ThirdParty/Mixamo_Soccer` y se borraron las copias idénticas «- copia»): se agregaron a `clips.bytes` los bailes y festejos (`celebrate_gangnam`, `robot`, `wave`, `victory`, `fist`, `clap`) y, ya cargadas pero **sin usar todavía**, desplazamiento lateral (`strafe_left/right`), retroceso (`run_back`, `jog_back`), `injured_walk`, `stand_up`, `fallen`, `dismiss` y `point`. Falta `Charge` (sin clip).
- **Festejo**: el goleador corre hacia el córner pero se detiene a `CelebrationRunMeters` (12 m) y baila (un baile distinto en cada gol, en orden rotativo); hasta `CelebrationMates` (3) compañeros de campo cercanos corren a festejar con él y bailan alrededor. La pausa del gol pasó de 2,5 a 6 s para que se vea y la cámara de festejo dura lo que la pausa menos 0,4 s. Los compañeros reutilizan `PlayerAction.Celebrate` (motor).
- **Introducción**: el volumen de la hinchada solo se actualizaba en juego, por eso la presentación táctica, la introducción de TV y el plano aéreo no tenían ambiente; ahora se actualiza también ahí (`IntroAmbience`). La cámara de la introducción mira hacia el lateral de los bancos y el túnel, donde no había tribuna (solo se construía la del lado de enfrente): se agregó una **tribuna con público en ese lateral** (`TribunaCercana`), detrás de los bancos, que solo se muestra durante las presentaciones para no tapar la cámara de juego.
- **Rendimiento (benchmark del usuario)**: PC Intel HD 4000, 33 FPS, 993 KB/s de asignaciones y 29 recolecciones; el medidor por partes devolvía 0 porque `GC.GetAllocatedBytesForCurrentThread` no funciona con Mono. `AllocProbe` ahora usa el tamaño del montón de Mono (`Profiler.GetMonoUsedSizeLong`) cuando eso pasa, así el próximo benchmark dice qué parte del cuadro asigna. Las asignaciones del núcleo ya son cero (prueba), así que el resto está en la capa de Unity. **Todavía no se corrigió ninguna** (no hay datos por parte).
- **Escudos** (D-66): el usuario subió tres hojas (`Game/Assets/escudos completos*.jfif`); `Tools/slice_crests.py` las recorta y deja 47 PNG transparentes en `Game/Assets/MisEscudos/Resources/Crests` (30 de Primera de la hoja «Los nuevos 30 del 2026» y 17 de la Primera Nacional, estos identificados a ojo). Ahora **se versionan en el repositorio** (privado, uso personal) y `ACTUALIZAR_JUEGO.bat` los copia sin borrar. Son de baja resolución. Faltan Deportivo Madryn y Mitre. El prueba de giro del dueño del balón pasó a 90° (era 80°) porque el cambio de pausa de gol movió la medición estadística un punto (antes del arreglo: 179°).
- **Sin ver en Unity**: bailes (el loop de los largos puede dar un salto al repetir), compañeros festejando, tribuna cercana en la intro, sonido en la intro, escudos reales en pantallas.

## D-70 · Eventos inesperados, indicadores de gestión y sponsors por categoría — Aceptada (pedido del usuario, 28/11/2026)
- **Indicadores** (0–100, empiezan en 50, `OperationsState` dentro de `CareerData.Ops`; el pedido los llama `CareerState`): **Respeto del Plantel**, **Confianza del Vestuario** y **Manejo del Club**. Hoy solo los mueven los eventos y los sponsors (no cambian por sí solos otras reglas del juego: conectarlos, por ejemplo, a la moral o a la directiva queda pendiente).
- **Eventos** (`CareerEventManager`, `Data/events.json`, 10 eventos con tres decisiones cada uno): cada día sin partido, si pasaron `EventMinDaysBetween` (6) días desde el último, con probabilidad `EventChancePerDay` (0,4) se sortea entre los eventos que cumplen sus condiciones (`DaysToMatch`, `LosingStreak`, `WinningStreak`, `ClubBudget`, `Weather`, `TeamMorale`, `Injuries`), su enfriamiento y su máximo por temporada, con peso. El evento queda **pendiente y bloquea el calendario** (`DayOutcome.EventPending`; se guarda con la partida). Cada decisión mueve los tres indicadores y puede afectar al protagonista, a los dos jugadores o al equipo: moral, energía (cambio porcentual del estado físico; se recupera con el descanso diario), suspensión por partidos, riesgo de lesión y caja (ingreso como Premios, gasto como Mantenimiento: no se agregaron categorías). Los textos salen de `ui.*` por clave (`event.<id>.title/.desc/.opt.<opción>`); las pistas de impacto («RESPETO + · CONFIANZA -») se arman de los efectos.
- **Sponsors** (`SponsorManager`, `Data/sponsors.json`, 9 sponsors ficticios, 3 por categoría): la categoría sale de la jerarquía del club (`Big` → 3 candidato, `Mid` → 2 regional, `Development` → 1 barrio); solo se ofrecen los 3 de esa categoría, al empezar la carrera y **cada temporada** (ATRÁS = seguir sin sponsor esa temporada). Firmar cobra la firma y estampa `shirtText`. Diez tipos de desafío medibles con los datos que ya hay (tarjetas rojas, victorias de local, evitar los últimos, puesto en la tabla anual, minutos de juveniles, fase final, derrotas/victorias en clásicos, título, ronda de la Copa) y tres momentos de evaluación: mitad de temporada (al terminar el Apertura con su fase final), cierre y al instante (`ImmediateOnFail`, después de cada partido). Si falla uno **obligatorio**: se rescinde, se pierde el bono, se resta la penalidad (5/10/18) del Manejo del Club y se borra el texto de la camiseta, y aparece el popup crítico; si todo se cumple al cierre se cobra el bono (+3 de Manejo del Club); si solo falla uno no obligatorio, el contrato termina sin bono.
- **Dinero**: los archivos usan las unidades del pedido («$4.000» = 4000) y `OpsMoneyScale` (100.000) las convierte a dinero del juego (cajas de miles de millones): **cifra a ojo, hay que ajustarla jugando**.
- **Interfaz** (`EventPopupUI`, `SponsorSelectionUI`, `SponsorShirt`): popup modal con velo al 88 %, caja de 2 px verde (roja en la rescisión) y marcas «+» en las esquinas; tarjetas de sponsors con vista previa de la camiseta. **Pendientes**: (1) el estampado se ve en las vistas previas 2D (el texto en el pecho, con recuadro liso si la camiseta tiene bastones), pero **todavía no en los jugadores 3D del partido** (el modelo solo dibuja dorsal y escudo; hace falta un decal de texto); `KitData.shirtText` y `KitRenderer.ChestPrintOf` dejan resuelta la regla de color y recuadro; (2) la tipografía Barlow Condensed/Barlow no está en el proyecto (se usa la fuente por defecto de Unity); (3) los textos del manual a 844×390 se escalaron al lienzo de 1920×1080 del juego.
- Persistencia: `CareerFile` versión 14 y migración SQL 19 (un texto `clave=valor`). Sin ver en Unity.

## D-71 · Revisión de compatibilidad con el Galaxy A13 (tres agentes) — Aceptada (pedido del usuario, 29/11/2026)
- **Conclusión**: el rechazo «la app no es compatible con el teléfono» no tiene causa en el código del juego: no hay plugins nativos, ni NuGet, ni shaders o formatos de textura fuera de GLES3/Mali, ni API de Unity inexistente en 6.x. Lo decide el instalador con las carpetas `lib/` y el manifiesto del APK; no se pudo ver esa configuración (el `ProjectSettings` está en el proyecto del usuario) ni el código exacto del rechazo (`INSTALL_FAILED_*`). Hipótesis, por probabilidad: APK viejo solo de 64 bits; ABI/`uses-feature`/minSdk distintos de lo esperado en Unity 6.6; punto de entrada o perfil de compilación que anulan los ajustes. **Hace falta** `Builds/INFO_APK.txt`, el modelo exacto del teléfono y la salida de `adb install` (ahora guardada en `Builds/instalacion.txt`).
- **Cambios**: `BuildAndroid` borra el APK anterior, fija **OpenGL ES 3 como única API gráfica** (sin requisito de Vulkan) y escribe `INFO_APK.txt` (arquitecturas, API mínima y objetivo, gráficos, versión de Unity); `CONSTRUIR_APK.bat` muestra `abilist` y la API del teléfono y guarda el resultado de `adb install`; **audio** importado por código en streaming, mono y Vorbis (`AudioImportSettings`: los .meta no llegan al proyecto porque el .bat los excluye); `link.xml` protege `UniversalRenderPipelineAsset` del recorte de IL2CPP (el perfil gráfico usa reflexión) y avisa si una propiedad no se pudo fijar; la vitrina de camisetas usa profundidad de 24 bits (el stencil de la sombra proyectada).
- **Pendientes de la revisión (sin hacer)**: shader propio y barato para el público (hoy reutiliza el del jugador: ~3.700 hinchas, ~180k vértices en calidad media) y partir sus mallas para culling; pasadas DepthOnly en los shaders del jugador y del público si el asset de URP usa depth priming; crear las 3 vitrinas bajo demanda (≈10 MB); nombres sobre los jugadores (22 textos con sombra) solo para el controlado y el que tiene el balón; escudos del usuario a 256 px y compresión; `UploadMeshData(true)` en las mallas estáticas; medir la construcción de los 22 jugadores (riesgo de ANR) y las asignaciones con el nuevo medidor. No se pudo medir nada en un A13.

## D-72 · Avance día a día y tres modos de partido en la central — Aceptada (pedido del usuario, 29/11/2026)
- **Avance**: el botón principal de la central es **AVANZAR UN DÍA** (`CareerSession.AdvanceDay()`); así entre partidos se puede visitar plantilla, mercado, juveniles, etc. y el calendario se detiene en los eventos inesperados (`EventPending`), en el día de partido y en el fin de temporada. **HASTA EL PARTIDO** conserva el avance anterior (`AdvanceToNextMatch`, que también se detiene ante un evento).
- **Elección de modo** (tarjeta modal al pulsar JUGAR PARTIDO el día de partido): **JUGAR** (como hasta ahora), **RESULTADO RÁPIDO** (`SimulateUserMatch`; muestra una tarjeta con el marcador final) y **VISTA TÁCTICA** (`CareerAction.Watch` → `MatchScreen.BeginCareer(..., spectate: true)`): la IA juega por los dos equipos con la dificultad de la carrera, duración real de cada parte, semilla normal, presentación, festejos, repeticiones y pausa/entretiempo conservados; sin controles táctiles, HUD del jugador, flecha de saque ni indicador de cambio, **cámara táctica**, y sin `AllocProbe`, panel de depuración ni informe de medición (eso sigue solo en el benchmark). El resultado vuelve por la misma vía que un partido jugado (`CompleteUserMatch`).
- Se quitó la clave `career.simulate` y se agregaron `career.advance_match` y `career.mode.*` (es/en). **Sin ver en Unity**: compila contra los stubs; falta comprobar el diseño de la tarjeta y que la IA del equipo 0 sin humano se comporte igual que en el benchmark.

## D-73 · Auditoría con cinco revisores (29/11/2026) — Aceptada (pedido del usuario)
Se revisó por lectura y con simulaciones el núcleo de carrera, el motor de partido, la interfaz de carrera, el partido 3D y los datos/documentos. Todo lo de Unity quedó **sin ejecutar**.
- **Corregido**: jugador libre ya retirado (`OperationsState.Retired`, persistido en el texto de `Ops`) que volvía a firmar; plantel del usuario por debajo de la formación (reserva sin límite de edad y fichajes libres de urgencia, noticia `news.emergency_signing`) en vez de excepción; rescisión inmediata de sponsors (`OnUserMatchPlayed` ahora se llama al jugar); ids de staff duplicados (generador compartido en `LivingHistory.NextStaffId`); `InReserve`/`Debuted` al liberar o fichar; jugador cedido ya no se puede «comprar» a sí mismo; cupo de extranjeros del comprador al aceptar ofertas; promesas rotas contadas doble; firmar sponsor ya no borra las rojas; sponsors evaluados antes de cambiar la división; tiro libre **indirecto** en fuera de juego y pelota a tierra tras lesión (`Restart.Indirect`); `career.json` regenerado; 20 animaciones duplicadas fuera del repo; licencias de escudos y CLAUDE.md alineados con D-69.
- **Unity (sin ver)**: autoguardado (tras avanzar, resultado rápido, evento, sponsor y al pausar la app); modales de la central que bloqueaban mal toques; Atrás en el resultado de carrera dejaba `_careerMatch` activo (congelaba el siguiente amistoso); salir tras el pitazo final ya no re-simula; expulsado ya no deja el partido esperando un toque; radar, vibración, joystick flotante y HUD de repetición en vista táctica; avisos tapados en las pantallas de inicio; estado de la central entre partidas.
- **Pendiente (no corregido)**: (1) *(cerrado en D-74)*; (2) *(parcial en D-75: minutos, lesiones y doble amarilla del simulador)*; (3) *(cerrado en D-75: penales)*; (4) prórroga y tanda de penales sin habilidad en las copas; (5) ofertas pendientes, ojeadores y ceremonias no se guardan; (6) *(cerrado en D-75)*; (7) staff «Manager» por retiro sin uso; (8) *(parcial en D-75)* textos incrustados que quedan en `MatchScreen`/`MatchSetupScreen`, claves muertas y voseo mezclado; (9) rendimiento: `ClipPlayer` sin culling y radar cada fotograma *(nombres y audio, D-75)*; (10) `BALANCE.md` histórico: recalibrar a 2,5–2,9 goles; (11) números mágicos del motor y de `MatchSim` fuera de JSON; (12) ordenar `DECISIONS.md` (D-07 fuera de lugar, estados «Propuesta») y `ARCHITECTURE.md`.

## D-74 · Cierre de lo crítico y alto de la auditoría (29/11/2026) — Aceptada (pedido del usuario)
- **Duración de la parte** (`MatchScreen`): el motor juega siempre su `HalfDuration` calibrado (180 s; sus tasas son por segundo de simulación y 120/300 s daban 0,73/1,99 goles por equipo en lugar de 1,14). La duración elegida (2/3/5 min) se logra **reproduciendo la simulación más rápido o más lento** (`180 / (minutos × 60)`) y la velocidad del juego (LENTA 0,6 / NORMAL 0,75 / RÁPIDA 1) lo multiplica: **más lenta = el partido dura más en tiempo real** (antes la duración real era fija y la velocidad solo cambiaba el ritmo). El benchmark no cambia. Sin medir en Unity.
- **MatchSim recalibrado** (ajuste moderado): `BaseGoals` 1,33→1,27, `StrengthSensitivity` 0,074→0,072, `Openness` 0,3→0,25, `StrengthSaturation` 80→75 (`Data/balance/matchsim.json` regenerado). Hay **dos referencias del 3D que no coinciden**: la prueba `MatchSimTests` (equipos generados; 1,35 goles por equipo con diferencia 0) y los equipos de `argentina.json` con HeadlessSim (≈1,15); el ajuste queda entre las dos (HeadlessSim `--sim`, 2.000 partidos: 2,52 goles por partido, 7+ goles 3,4 %→3,5 %: la cola larga sigue). Pendiente: unificar cómo se mide el 3D y volver a calibrar. El simulador tampoco respeta minutos de entrada/salida, lesiones ni doble amarilla.
- **Guardado SQL** (migración 20): tablas `loans`, `listings` y `buybacks`; prueba de ida y vuelta.
- **Menú principal**: el toque se decide al soltar y solo si el dedo no se desplazó (antes, deslizar desde una tarjeta la abría o la seleccionaba).

## D-75 · Pendientes medios de la auditoría (29/11/2026) — Aceptada
- **Penales del 3D**: sin marca encima y con `RulesConfig.PenaltyErrorFactor` (0,5) el error del tiro baja; conversión medida ≈ 78 % (antes 53 %; real ≈ 76 %).
- **Renovaciones**: las negociaciones se borran al cerrar la temporada, la renovación directa cancela la vigente y una respuesta pendiente ya no firma si el contrato se alargó mientras tanto o la oferta no entra en el presupuesto de sueldos.
- **MatchSim**: los remates caen dentro de los minutos en que el tirador estaba en la cancha; la segunda amarilla es roja (como en el 3D); un lesionado deja de sumar minutos. La prueba de ciclo acepta que los minutos totales sean algo menores a 11×90.
- **Unity (sin ver)**: el tema que se precargaba se descarga al salir del partido; los nombres sobre los jugadores solo mueven su `RectTransform` si se desplazaron un píxel; la medición del panel de depuración solo corre si está visible; 30 textos fijos de `MatchScreen` pasan a `ui.*` (`mx.*`).
- `ARCHITECTURE.md`, estados de D-01…D-06 y GDD (iOS) puestos al día.

## D-76 · Prórroga, tanda de penales con pateadores elegidos y guardado de pendientes (29/11/2026) — Aceptada (pedido del usuario)
- **Prórroga**: en una eliminatoria (copa o fase final; `CareerSession.IsCup`) empatada a los 90 minutos se juegan **dos tiempos de 15 minutos** sin tiempo agregado (`RulesConfig.ExtraTimeHalfMinutes`). En el 3D el motor la juega (`MatchEngine.ExtraTimeAllowed`, `Half` 3 y 4, eventos `ExtraTimeStart`/`ExtraTimeHalf`, cambio de lados, saca el local; antes de empezar se abre la pausa para tácticas y cambios). En el resultado rápido y en los partidos de la IA la simula el núcleo (`CareerConfig.ExtraTimeGoalShare`: 28 % de los goles esperados de un partido, repartidos entre los jugadores de campo). Los goles del partido **incluyen** los de la prórroga; `MatchReport.ExtraTime` y `Ops.ExtraTimeFixtures` lo marcan.
- **Tanda** (`PenaltyShootout`): 5 disparos por equipo, alternados; termina antes si uno ya no alcanza al otro; si siguen empatados, desde el sexto disparo patea **uno por equipo** y termina en la primera ronda en que uno convierte y el otro falla. Los cinco primeros de la lista son los designados y el resto el orden de la muerte súbita (si se acaba la lista, se vuelve a empezar). Probabilidad de convertir: `ShootoutBaseChance` 0,76 + calidad del pateador (Finishing y Composure) − calidad del arquero (Reflexes y Positioning), con piso y techo. Solo patean los que están en la cancha al final. La tanda se resuelve **en el núcleo** (no se juega en 3D) y se muestra con cada disparo en el resultado; `Fixture.HomePenalties/AwayPenalties` guardan el marcador y `Knockout.Winner` lo respeta.
- **Orden de pateadores**: pantalla `CareerPenaltiesScreen` (desde la alineación: PENALES ›; subir/bajar y AUTOMÁTICO); se guarda en `Ops.PenaltyOrder`. La IA usa a los mejores por calidad.
- **Guardado**: ofertas pendientes, ojeadores y ceremonias sin ver (antes se perdían al cargar) viajan como texto en `Ops.Blobs` (sin cambiar el esquema de `CareerFile` ni de SQL). Omitir el partido (resultado rápido) guarda en el acto, con prórroga y penales incluidos.
- **Sin ver en Unity**: la pantalla de pateadores, la pausa antes de la prórroga y el texto de la tanda en el resultado. Pendiente: jugar la tanda en 3D (hoy es instantánea) y la quinta sustitución extra de la prórroga.

> Dato del teléfono de pruebas (capturas del usuario, 29/11/2026), para D-71: **SM-A135M** (Galaxy A13 4G, Exynos 850), Android 14, One UI 6.1, kernel 4.19, parche de seguridad 5/2/2026. Con Android 14 y API objetivo reciente, la instalación no debería rechazarse por la versión de Android; sigue faltando el texto exacto del error (o `adb install`) y `Builds/INFO_APK.txt`.

## D-77 · Goles del 3D al rango real (30/11/2026) — Aceptada (respuesta del usuario: «subir a unos 2,7»)
- Ajuste de `MatchConfig`: `KeeperSaveBase` 0,45→0,36, `ShotAngleErrorDeg` 12→9,5, `ShotEagerness` 1,6→2,8, `ShootZoneDistance` 22→26 y `ShootMaxRange` 30→32 (más remates y algo más de precisión; 4,6 tiros por equipo). HeadlessSim, 2.000 partidos: **2,63 goles por partido** (antes 2,34), empates 27 %. El 3 contra 3 conserva su calibración (`ShotAngleErrorDeg` 12 propio). `MatchSimConfig.BaseGoals` 1,27→1,32 (simulador: 2,56). «Goles / xG» sube a ≈1,12: el xG del informe quedó algo bajo respecto de los goles y habría que recalibrar `XgCalibration`.

## D-78 · Ex jugadores que dirigen clubes de la IA (30/11/2026) — Aceptada (respuesta del usuario)
- Los líderes y profesionales que se retiran y pasan al cuerpo técnico (rol `Manager`, capacidad 1–20) **dirigen su club de la computadora**: sus atributos efectivos en los partidos se multiplican por `1 + AiManagerMaxBonus × (capacidad − 10) / 10` (`CareerConfig.AiManagerMaxBonus` = 0,03: capacidad 20 da +3 %, capacidad 1 resta ≈2,7 %). Aplica a los partidos simulados y a los que juega el usuario contra ellos.
- **Competiciones continentales (en curso)**: se investigó con fuentes en `Docs/INVESTIGACION_COMPETICIONES.md` (Libertadores y Sudamericana 2026, Copa Argentina, formato de Liga 2027, cupos). Es una primera pasada: todo lo marcado «parcial» o «no verificado» se contrasta con CONMEBOL/AFA/LPF antes de pasar a `Data/`.

## D-79 · Ajustes pedidos por el usuario tras probar (30/11/2026) — Aceptada
1. **Cuerpo «de superhéroe»**: el cuerpo importado (Quaternius) es muy atlético; al leerlo (`HumanoidBody.Parse`) se afina de la cintura para arriba (ancho ×0,84 y profundidad ×0,92 con transición suave entre 0,95 y 1,32 m, también en los huesos). Las animaciones no cambian (son rotaciones). Si se sigue viendo exagerado, bajar `SlimWidth`/`SlimDepth`. Más animaciones: se pueden bajar de Mixamo (el cuerpo y la animación son cosas distintas).
2. **Sponsor 3**: la vista previa de la camiseta se achicó (escala 2,2) y se corrió a la derecha de la tarjeta 3 (marco desde x = 1420).
3. **Avanzar**: un solo botón AVANZAR; avanza un día por toque y se frena solo ante un evento inesperado, el día de partido, el fin de temporada o un despido. Se quitó HASTA EL PARTIDO.
4. **Eventos**: se oculta la prioridad (queda interna, ordena el sorteo). Cada decisión muestra sus consecuencias con números y color: indicadores (respeto, confianza, manejo) en una línea; moral/energía de a quién afecta (jugador, los dos o el equipo), suspensión, riesgo de lesión y caja en otra. Verde = conviene, rojo = perjudica.
5. **Fichar libres = negociar**: la pantalla de Mercado muestra lo que pide el jugador (sueldo, años y rol) y se ofrece con −5 %/+5 %, años y rol (`CareerSession.NegotiateFreeAgent`). Si la oferta lo conforma (sueldo, años y rol se compensan entre sí, como en las renovaciones) firma en el acto con esas condiciones; si no, contesta qué le molestó y qué pide, y esas condiciones quedan cargadas.
6. **Edad** en la plantilla (columna nueva entre NAC y Media; el orden por columna se desplazó).
7. **Reserva vacía**: una partida nueva (o una guardada sin reserva) arranca con juveniles de 16 a 19 años en cada club (tres camadas, hasta el máximo de la reserva).
8. **Camisetas reales**: las 42 fotos se pasaron a PNG de 360 px en `Game/Assets/MisCamisetas/Resources/Kits` (`<club>_tit.png`/`_sup.png`; las imágenes con las dos camisetas, de Boca, River, Racing, San Lorenzo, Independiente y Godoy Cruz, se partieron por la mitad) y los originales quedaron en `Tools/camisetas_originales/`. El editor de equipación tiene **CAMISETA REAL**, que muestra las fotos de la primera y la segunda equipación. Además se corrigieron en `argentina.json` los colores y diseños de 25 equipaciones (Argentinos, Banfield, Belgrano, Boca visitante, Central Córdoba, Defensa, Estudiantes visitante, Gimnasia visitante, Godoy Cruz visitante, Huracán, Independiente Rivadavia, Independiente visitante, Lanús local, Racing visitante, River visitante, Rosario Central visitante, Talleres, Tigre, Unión). `ACTUALIZAR_JUEGO.bat` copia `MisCamisetas` sin borrar. Los diseños tienen solo 6 patrones: los aros horizontales se aproximan con «Franja».

## D-80 · Correcciones del partido 3D tras probar (30/11/2026) — Aceptada (pedido del usuario)
1. **Pase «de espaldas»**: el golpeo gira el cuerpo hacia donde sale el balón (`p.Heading = angle` en pase, centro y remate; no en los saques, que ya se preparan mirando al frente) y la puntería empeora con el cuerpo de espaldas al destino (`AiConfig.KickTurnError` 0,6: hasta +60 % de error). En Unity el modelo gira a 540°/s como máximo (`PlayerModel`): un cambio brusco de rumbo se ve como giro y no como salto.
2. **Saque de arco**: el arquero tiene un gesto antes de soltar (`GoalKickReleaseDelay` 0,7 s, igual que el saque de banda), mira al campo (no al balón) y la espera previa baja de 2,0 a 1,2 s para que el juego sea fluido.
3. **Choques y giros de la IA** (11 contra 11): esquive de jugadores (`PlayerConfig.AvoidRadius` 2,2 m, `AvoidStrength` 3: los compañeros siempre; los rivales salvo el que presiona, el que persigue el balón o la persona que controla), trastabilleo desde 5,5 m/s (antes 3) y giro más pausado de los jugadores parados (`IdleTurnScale` 0,5, `IdleTurnFactor` 0,25 y zona muerta de 0,6 rad). Medido en 200 partidos: choques con caída 55 → 15 por partido; giro sobre sí mismos 14.700° → 8.300° por jugador. El 3 contra 3 conserva sus valores.
4. **Lluvia**: ya no suena (se oye la hinchada); queda el efecto visual y el juego se vuelve algo más difícil: balón que rueda más, controles peores (×1,3) y, nuevo, pases y remates un 12 % menos precisos (`WeatherConfig.RainKickErrorScale`).
5. **Defensa**: el marcaje al hombre pesa menos frente a la posición de zona (`MarkBlend` 0,65 → 0,45) y se activa a menos distancia (`MarkRadius` 14 → 11 m). Con el esquive, los defensores dejan de acumularse sobre el mismo atacante. Es una mejora de parámetros: una IA de líneas defensivas completa (líneas coordinadas, coberturas escalonadas) sigue **pendiente**.
6. **Córners**: el que saca trota (antes caminaba) al balón, la espera previa baja de 2,4 a 2,0 s y el tiempo máximo hasta el balón de 4 a 1,2 s; en un córner corto se espera a lo sumo 2,5 s a que el compañero llegue cerca del banderín. Antes se perdían varios minutos de juego (cada segundo de simulación son 15 minutos de partido).
7. **Lesionados**: el lesionado que sigue en la cancha conserva el 80 % de sus habilidades (`InjurySkillFactor`) y el 60 % de su velocidad (antes 70 %), y en pantalla **cojea** (se inclina, se balancea de lado, se hunde en cada paso y arrastra una pierna). El snapshot trae `Injured[]`.
- Diagnóstico nuevo: `MatchEngine.Collisions` y `MatchPlayer.IdleTurnDegrees`.
- **Sin ver en Unity**: el giro limitado del cuerpo, el gesto del arquero y la cojera.

## D-81 · Avance automático, camisetas reales en club y sponsor, y pantalla previa al partido (30/11/2026) — Aceptada (pedido del usuario)
1. **Avance automático**: AVANZAR hace pasar los días solos, **un día cada 1,5 s** (`CareerHubScreen.AutoDaySeconds`), y el botón pasa a **PARAR** (rojo) para quedarse en el día que se quiera. Se frena solo ante un evento inesperado, el día de partido, el fin de temporada o un despido; espera mientras haya un popup o una tarjeta abiertos y se detiene al salir de la central. Cada día se guarda en silencio (autoguardado).
2. **Camisetas reales**: nueva vista `KitView` (foto de `Assets/MisCamisetas/Resources/Kits` si existe; si no, la camiseta plana con los colores del club). Se usa en la **elección de club** (titular y alternativa) y en el **sponsor** (la foto de la camiseta titular del club con el nombre del sponsor encima del pecho; sin foto, la camiseta plana de antes).
3. **Pantalla previa al partido** (al pulsar JUGAR PARTIDO el día del encuentro): **camiseta** (toca la titular o la alternativa; por defecto la titular y, de visitante, la alternativa si se confunde con la del local; avisa si se parece a la del rival, que entonces sale con la suya alternativa), **alineación** (formación, estilo, media del once, no disponibles y si es automática o elegida; ELEGIR ALINEACIÓN abre la alineación y al terminar vuelve a esta pantalla gracias a `ICareerHost.OpenFrom/TakeBack`) y **modo de juego** (jugar, resultado rápido o vista táctica). La camiseta elegida llega al motor por `CareerController.KitChoice`. Sin ver en Unity.

## D-82 · Rendimiento en el A13, APK compatible y textos fijos a es/en (30/11/2026) — Aceptada (pedido del usuario)
1. **APK «no es compatible»**: hipótesis = Unity 6 trae por defecto solo ARM64 y Vulkan al compilar con *File ▸ Build*. `BuildAndroid.ApplyAndroidSettings()` fija IL2CPP, **ARMv7 + ARM64**, minSdk 24, horizontal, APK (no AAB) y **solo GLES3**; `AndroidSettingsEnforcer` (`[InitializeOnLoad]`) la aplica al abrir el proyecto, así que sirve también con *File ▸ Build Settings*. Sin verificar en el teléfono: si persiste, se necesita el mensaje exacto de instalación o `adb install` / `Builds/INFO_APK.txt`.
2. **Rendimiento**: los jugadores fuera de cámara (`PlayerModel.OnCamera`) solo mueven su posición y animan 1 de cada 4 fotogramas (`MatchView.OffscreenPoseMask`); el radar se redibuja a 20 Hz (`Radar.UpdateInterval`); los nombres sobre los jugadores pasan por defecto a «solo el tuyo y el del balón» (`NameMode.Controlled`). Sin medir: lo mide el usuario con el benchmark.
3. **Textos**: las pantallas de ajustes del partido, ajustes, resultado, controles de teclado, las etiquetas de ajustes y dificultades, las mentalidades, los gritos, las charlas, los banners del partido y las abreviaturas de puestos salen ahora de `ui.es.json` / `ui.en.json` (`Locale.Get`, `Locale.Many`). La auditoría `Tools/ui_text_audit.py` da 0.

## D-83 · Línea defensiva coordinada, limpieza de constantes y claves, y cupos continentales (etapa 1) (30/11/2026) — Aceptada (pedido del usuario)
1. **Línea defensiva** (11 contra 11, equipos con arquero): al defender, los zagueros (DFC, LI, LD) que no presionan ni cubren se alinean con una **profundidad común** (el promedio de sus anclas) con peso `AiConfig.DefLineWeight` 0,7. La línea **sube** 3 m si el poseedor está presionado y **baja** 3 m si tiene tiempo; nunca pasa del balón (`DefLineBallMargin`). El lado contrario al balón queda hasta 4 m más atrás (`DefLineStagger`: coberturas escalonadas). Medido en 800 partidos: 2,60 goles por partido (antes 2,60 en la misma semilla). Se probó que los zagueros no se separan más que el escalonado más una tolerancia. **Pendiente**: trampa del fuera de juego y salto coordinado.
2. **Arquero que no suelta**: nuevo tope `AiConfig.KeeperMaxHold` (3 s de simulación): si el arquero tiene el balón en las manos más que eso, despeja. Apareció en una prueba (equipo humano sin entrada) y evita partidos trabados.
3. **Números fijos a JSON**: las 126 constantes `const float` de `MatchEngine.*` pasaron a `MatchConfig.Tuning` (`Data/balance/match.json` y `match_indoor.json`), con los mismos valores (mismo resultado en simulación). Quedan como constantes los enteros de tamaño de buffer y las de `Ballistics`, `BallPhysics`, `PlayerMotion`, `Rules` y `RosterFactory`.
4. **Claves de texto muertas**: se borraron 41 claves sin uso de `ui.es.json` / `ui.en.json` (se verificó cada una contra el código y los datos de eventos y sponsors). **Pendiente**: tuteo/voseo (hay «Elegí», «Tocá», «Mirá» en 8 textos); se decide con el usuario cuál usar.
5. **Cupos continentales (etapa 1)**: `Core/Competitions/ContinentalQualification` y `CareerSession.Continental`. Desde 2027, Argentina tiene **6 cupos a la Libertadores** (campeón del Apertura, del Clausura y de la Copa Argentina si juegan en Primera y no se repiten; el resto, de la tabla anual) y **6 a la Sudamericana** (los siguientes de la tabla anual). Se reparten al cerrar cada temporada (`ContinentalConfig` en `career.json`), se guardan en `OperationsState.Blobs` (`continental.<año>`, sin cambiar esquemas), llegan al buzón y dan reputación. **Los cupos de 2027 son una estimación**: salen del orden de la tabla anual previa del archivo de datos, no de la lista oficial (no se pudo consultar la fuente desde este entorno). Queda pendiente verificar los reglamentos de CONMEBOL/AFA/LPF (los medios discrepan en el cupo del noveno de la tabla anual) y las repescas.
6. **Etapa 2 (sin hacer)**: clubes extranjeros con fuerza propia, sorteo de grupos (8 grupos de 4), calendario contra las ventanas FIFA, partidos del usuario y fase final; después Supercopa y Trofeo de Campeones.

## D-84 · Pantalla previa con las camisetas de los dos equipos, saque de arco natural, sponsor en el pecho y presupuesto de fichajes (30/11/2026) — Aceptada (pedido del usuario)
1. **Camisetas del juego, no fotos**: `KitView.UsePhotos = false`; en la elección de club, la pantalla previa y el sponsor se ve la camiseta digital (la que visten los jugadores), escalada al recuadro. Las fotos de `MisCamisetas` quedan sin uso hasta decidir cómo copiar su diseño al modelo digital (**pendiente**: sacar colores y diseño de cada foto).
2. **Pantalla previa tipo PES**: local a la izquierda y visitante a la derecha, cada uno con sus dos camisetas (titular y alternativa) para elegir; la alineación queda en el centro y el modo de juego en una fila abajo. `ICareerHost.RivalKitChoice` junto a `KitChoice`; por defecto titular para los dos y, si se confunden, el visitante usa la alternativa; si aun así se parecen, aviso. `GameRoot` usa las dos elecciones (antes forzaba la alternativa del rival).
3. **Sponsor**: el texto del pecho baja a dos renglones y se achica (`resizeTextForBestFit`) hasta entrar en el recuadro de la camiseta.
4. **Saque de arco**: (a) el que saca se queda quieto al llegar a menos de `TakerStopDistance` 0,35 m del punto (antes trotaba sobre el lugar mientras corría la espera); (b) el gesto de patada que arranca con el armado no se repite al soltar el balón (`AfterKick` ya no lo cambia a «pase», que reiniciaba la animación un segundo después). (c) **El balón que sale sigue su camino**: en saques de banda, de arco y córner (11 contra 11) rueda hasta `BallOutLinger` 1,0 s o hasta frenarse (`BallOutLingerMinSpeed`), y recién entonces va al punto de saque; **un toque o clic lo salta**. Sin ver en Unity: el efecto en la cámara y el momento exacto del golpe del arquero (el clip `keeper_kick` dura 1,0 s y el balón sale a los 0,7 s del armado).
5. **Presupuesto de fichajes**: los presupuestos del archivo de equipos están en dólares y el juego (valores, sueldos, caja) en pesos: se multiplican por `CareerConfig.PesosPerUsd` (1.400, el cambio de D-48). Boca pasa de $35 M a $49.000 M y puede pagar a la estrella más cara; la caja inicial nunca es menor que ese presupuesto. Ya no hay un «ofreces $12.766 M y tienes $35 M». Afecta también a los clubes de la computadora (ahora pueden fichar). Solo en partidas nuevas.
6. **Mercado**: nueva columna **Pos** en la lista de jugadores.

## D-85 · Auditoría de partidos: remates y atajadas, ritmo, cambios de la IA y tanda de penales jugable (30/11/2026) — Aceptada (pedido del usuario)
**Auditoría** (`AuditProbeTests`, pruebas explícitas: juegan 80-120 partidos IA contra IA y cuentan violaciones): sin errores de coherencia (goles de eventos, de jugadores y marcador; minutos; titulares; cambios ≤ 5; expulsados; saques tras gol; fuera de juego; balón fuera de cancha o trabado). Hallazgos de balance, resueltos abajo.
1. **Remates y atajadas**: antes 4,6 remates por equipo, 17-25 % de atajadas y 59 % de los tiros al arco eran gol. Ahora ~6,6 remates por equipo, ~1,5 paradas, ~53 % de atajadas, con ~2,5 goles por partido. Ajustes: `ShotEagerness` 6, `ShootZoneDistance` 28, `ShootMaxRange` 34, `ShotMissValue` 0,08, `XgScale` 1,0, `ShotAngleErrorDeg` 7, `KeeperSaveBase` 0,40 (el 3 contra 3 conserva sus valores de antes). **Un remate bloqueado por un defensor de campo ya no cuenta como tiro al arco.** El simulador rápido sube a 6,6 remates (`BaseShots`) y 0,40 al arco. No llega a los ~12 remates reales: el techo lo pone la cantidad de posesiones por partido (21 por equipo).
2. **Ritmo**: `SafeMarginToLine` 0 y `ClearanceSideDistance` 20 → ~4,5 saques de banda por partido (antes 1,6); `ParryOverBarChance` 0,6 → ~2,3 córners (antes 1,2); `OffsideMargin` −3 y `OffsideAwarenessBase` 0,1: los delanteros se pasan de la línea de vez en cuando → ~0,35 fueras de juego por equipo y partido (antes 0,01). Subir más el fuera de juego no cambia nada (queda en ~0,4 por falta de atacantes adelantados).
3. **Cambios de la IA**: hasta 5 según el marcador (pierde 5, empata 4, gana 3; `AiRotationSubstitutionsLosing/Drawing`), repartidos en las 3 ventanas (varios cambios por ventana), con 5 minutos entre ventanas (`AiSubstitutionSpacing`) y por el marcador: el que pierde (desde el 68') mete atacantes por defensores y el que gana (desde el 78') al revés. Los lesionados salen primero. Promedio 3,8 cambios por equipo (antes 3,0). El simulador rápido pasa a 4.
4. **Tanda de penales jugable**: `ShootoutState` (reglas, disparo por disparo; `PenaltyShootout.Run` lo usa y da exactamente los mismos resultados que antes). `MatchEngine.BeginShootout(pateadores local, pateadores visitante, primero)` arranca la tanda tras la prórroga empatada: cada penal es real (pateador designado, arquero, balón físico), todos al mismo arco, el resto de los jugadores en el círculo central. **La persona apunta con el joystick (a qué palo) y elige la fuerza** (cualquier botón patea; sin la persona, patea la IA); el arquero siempre lo maneja la IA. Los goles de la tanda no suman al marcador ni a las estadísticas (eventos `ShootoutStart/Goal/Miss`, `MatchReport.Shootout`). `MatchScreen` la arranca sola al terminar un partido de eliminatoria empatado, con el marcador «PENALES OOX 2 - 1 OXX»; la carrera toma la tanda jugada (`CareerSession.ResolveShootout`) y, si la persona era visitante, se invierten los lados (`CareerController.Swapped`). Conversión de los penales con la IA: ~74 % (`PenaltyErrorFactor` 0,75, antes con el balance nuevo daba 86 %). **Sin ver en Unity**: la tanda en pantalla (cámara, aviso, apuntado con el joystick), la posición de cada jugador en el círculo y cómo se ve el pateador designado. **Pendiente**: que la persona maneje al arquero (hoy ataja la IA) y la cámara detrás del arco.

## D-86 · Copas continentales, etapa 2: sorteo, grupos, eliminatorias y calendario (30/11/2026) — Aceptada (pedido del usuario)
Pedido adicional del mismo día: los **gritos y las indicaciones del DT** pasan a un **cuadro de diálogo chico** (arriba a la izquierda, 3,5 s, texto de 22 pt; también el aviso de que el rival cambia de actitud) y el cartel blanco de **minutos agregados** desaparece (ya figuran en el marcador). Sin ver en Unity.
1. **`ContinentalCup`** (Core): 32 participantes, sorteo de 8 grupos de 4 con 4 bombos por fuerza y sin dos clubes del mismo país en un grupo; fase de grupos de 6 fechas ida y vuelta (96 partidos), octavos, cuartos y semifinales a doble partido (gana el global, si no, penales) y final a partido único (125 partidos por copa). Clasifican los dos primeros de cada grupo: el primero cruza con el segundo del grupo vecino y juega la vuelta de local. Las fases siguientes se arman solas (`Advance`) y la copa se guarda como texto en `OperationsState.Blobs` (`cup0`, `cup1`) sin cambiar los esquemas de guardado.
2. **Clubes extranjeros**: 26 por copa en `career.json` (`Continental.Clubs`: nombre, país, fuerza estimada por nosotros entre 50 y 77) con los cupos de Argentina de la etapa 1 (6 por copa) hacen los 32. Si Argentina tuviera menos de 6, se completa con los extranjeros más fuertes de la otra copa. **Las fuerzas y la lista de clubes son estimaciones nuestras**, sin verificar contra las listas oficiales de 2027.
3. **Calendario** (`ContinentalRules`, también en JSON): fechas de grupos los miércoles desde el inicio de la temporada (días 72, 86, 100, 114, 128 y 142: abril a junio), octavos en agosto, cuartos en septiembre, semifinales en octubre y final el día 296 (no choca con la liga: se juega los lunes). **La temporada no cierra hasta que terminen las dos copas.** Cada día `TickContinental` juega los partidos de la fecha **por la fuerza de los equipos** (goles de Poisson: 1,45 de local y 1,0 de visitante a igualdad, `StrengthSensitivity` 0,06 por punto): la fuerza de un club del juego es la media de sus 14 mejores jugadores.
4. **Avisos** (buzón): sorteo del grupo del club del usuario con sus rivales, cada resultado del usuario con la fase, «pasa a…», «quedó eliminado» y el campeón de cada copa. Los clubes del juego que avanzan suman 1 de reputación por fase y el campeón 5.
5. **El usuario no juega todavía los partidos continentales**: se simulan solos y se avisa el resultado. Hace falta (etapa 2b) armar los planteles de los clubes extranjeros, hacer jugable el partido (3D o resultado rápido) con fatiga y lesiones, una pantalla con los grupos y las eliminatorias, premios, taquilla, y decidir si el 3.º de la Libertadores pasa a la Sudamericana (hoy no). Las partidas guardadas antes de esto no tienen copas hasta la temporada siguiente.

## D-87 · Copas continentales, etapa 2b: partidos jugables, global de la serie, premios y pantalla de grupos (30/11/2026) — Aceptada (pedido del usuario)
1. **El usuario juega sus partidos continentales** (3D, resultado rápido o vista táctica, como cualquier otro): el día del partido `AdvanceDay` se detiene (`UserMatchToday`) con un partido «virtual» (`PendingUserFixture` con `Id` negativo, fuera del calendario de las ligas). Si ese día tiene liga o copa nacional, esos tienen prioridad y el continental se simula. Los demás partidos de la fecha siguen simulándose por la fuerza de los equipos.
2. **Rivales extranjeros**: club virtual con identificador negativo (`CareerData.ForeignClubs`, no se guarda: sale de las copas guardadas) y plantel de relleno (`RosterFactory`, 11 + 7 suplentes de la fuerza del club, identificadores negativos para no chocar con jugadores reales, nombres genéricos «Club 1…»). Camiseta de relleno con color estable sacado del nombre (`ForeignKits`; la alternativa es blanca). **La fuerza de los clubes del juego usa ahora la misma escala que los extranjeros** (`DisplayRating`; antes la inflaba ~10 puntos).
3. **Global de la serie**: octavos, cuartos y semifinales a doble partido. `MatchEngine.AggregateLead` (ventaja de la persona en la ida): la prórroga y los penales se juegan si el **global** queda igualado (`EndedTied`, `EndHalf`), no el partido; la vuelta y la final son «eliminatorias» (`PendingKnockout`), la ida y los grupos no. La tanda jugada (D-85) y la simulada se guardan en el partido; `ShootoutText` ya soporta rivales extranjeros.
4. **Premios** (solo el usuario; dólares × `PesosPerUsd`, la Sudamericana al 40 %): salida a la fase de grupos 1,5 M, victoria 0,3 M y empate 0,1 M por partido de grupos, llegar a octavos 0,7 M, cuartos 1,0 M, semifinales 1,5 M, final 2,5 M y campeón 8 M (`ContinentalRules`, en `career.json`). Se anotan como `FinanceCategory.Prizes`.
5. **Pantalla**: en la central, una quinta solapa **Continental** (solo si el club juega una copa) con la tabla de su grupo; tocarla otra vez alterna con la lista de sus partidos. El título del partido de hoy dice «Copa Libertadores · Fase de grupos · fecha 3» o «Octavos de final · ida». Nuevo aviso «subcampeón».
6. **Sin ver en Unity** (nada de esto): la solapa nueva (cinco solapas de 142 px en lugar de cuatro), el partido contra un rival extranjero con plantel genérico, la camiseta de relleno y la prórroga en la vuelta con global igualado. **Pendiente**: calendario del usuario con los partidos continentales (hoy solo aparecen el día en que se juegan), taquilla y asistencia de esos partidos, fatiga entre partidos a mitad de semana, bracket completo de eliminatorias en pantalla, 3.º de grupo de la Libertadores a la Sudamericana, y planteles reales de los clubes extranjeros.

## D-88 · Camisetas digitales con cuello, puños y escudo (30/11/2026) — Aceptada (pedido del usuario)
`KitPreview` (la camiseta plana de la elección de club, la pantalla previa, el selector de equipos y el sponsor) ahora dibuja: **cuello** con vivo y escote, **mangas** un 10 % más oscuras con **puño** del color secundario, **escudo del club** en el pecho izquierdo (el PNG de `MisEscudos` si existe; si no, el procedural), sombra en el ruedo y, en el pantalón, **cintura** y separación de piernas. El vivo usa el color secundario; si se confunde con la camiseta (por ejemplo Lanús, lisa granate), pasa a blanco u oscuro según la luz. El sponsor baja al centro del pecho para no tapar el escudo. `KitPreview.Set(colores, club)`; sin club no hay escudo. Sin ver en Unity: tamaño del escudo y del cuello a escala reducida (en la pantalla previa la camiseta se achica a 190 × 240 px).

## D-89 · Camisetas digitales con forma natural, escudo a la izquierda de quien la usa y suplente de Boca (30/11/2026) — Aceptada (pedido del usuario)
1. **Forma natural**: `KitPreview` ya no arma la camiseta con rectángulos. `KitSprite` (nuevo) dibuja en una textura (160×115, la del pantalón 100×48) la silueta con hombros inclinados, cuello redondo con vivo, mangas anguladas con puño, ruedo más oscuro y borde suavizado (2×2 muestras). El diseño (rayas, franja, banda, V, mitades, mangas) se recorta a esa forma. Cada equipación se dibuja una sola vez y se guarda (unos 70 KB por camiseta).
2. **Escudo**: va en el pecho del lado izquierdo de quien la usa, que es el **derecho de la imagen**, como en las fotos reales. Usa el PNG real de `MisEscudos/Resources/Crests` (`CrestLibrary`) y, si falta (Madryn, Mitre), el escudo procedural.
3. **Tercer color**: `KitDefinition.Tertiary` (opcional) y el diseño `BandCenter`: franja del secundario con el centro del terciario. La suplente de Boca queda como en la foto: camiseta blanca, franja de pecho azul con el centro amarillo (azul fino arriba y abajo), cuello y puños azules. En 3D el diseño cae en "franja horizontal" (sin el centro amarillo).
4. **Archivos**: `KitSprite.cs` nuevo; cambian `UiTheme.cs`, `TeamCatalog.cs`, `KitData.cs`, `Core/Data/TeamDefinitions.cs`, `Data/teams/argentina.json` (y su copia) y la prueba de patrones válidos.
5. **Sin ver en Unity**: la forma y el escudo se comprobaron con una imagen calculada con el mismo código (`KitSprite.PaintShirt`) y los PNG reales; falta verlo en el teléfono.

## D-90 · Proporciones más naturales y peinados rediseñados (30/11/2026) — Aceptada (pedido del usuario)
1. **Cuerpo del partido** (el importado, calidad MEDIA y ALTA): `HumanoidBody.Slim` ya no solo estrecha el tronco. Ahora (a) tronco más angosto arriba (`SlimWidth` 0,84→0,80, `SlimDepth` 0,92→0,90), (b) **hombros con caída** (`SlopePerMetre`, máx. 5 cm) en lugar de percha recta, (c) **brazos ×0,82 y piernas ×0,88** alrededor de su eje, con transición gradual desde la articulación para que no se despeguen del tronco (`Thinned`; manos y pies intactos) y (d) cabeza un 6 % más grande (`HeadSizeFactor` 1,06→1,12). Los huesos se mueven igual que los vértices; las animaciones no cambian. Si algo se ve fino de más, se ajustan `ArmThin`, `LegThin` y `SlimWidth`.
2. **Peinados** (`SkinnedBodyGeometry.BuildHair`, mismos índices 0–5): corto con volumen, patillas y flequillo de lado; degradé con costados al ras y volumen arriba; melena con vincha (masa larga a la nuca y los costados); rulos (casquete con bucles); rapado como sombra del pelo sobre la piel; jopo peinado hacia delante. Sirven para el cuerpo importado y el procedural.
3. **Presupuesto de triángulos**: LOD0 media 2.740 (tope 2.750) y LOD1 máx. 893 (tope 900); `Tools/SkinCheck` sin fallas.
4. **No cambia**: el cuerpo procedural de calidad BAJA conserva sus proporciones. **Sin ver en Unity**: solo se comprobó con el dibujo de la malla real y SkinCheck.

## D-91 · Piel: suavidad explícita con zona T y borde cálido (30/11/2026) — Aceptada (pedido del usuario)
Auditoría contra la lista de «Mask Map / SSS simulado / flujo de producción»: **ya estaban** el SSS simulado barato (calor subdérmico en la penumbra), la luz de borde, el sudor creciente por vértice (máscara en la UV) y el shader compatible con SRP Batcher; **no se aplican** Mask Map empaquetado (no hay texturas de personaje: color y material van por vértice, la única textura es el atlas R8 de 64 KB), Texture Arrays, Character Creator/MetaHuman (sin acceso desde la nube) ni GPU Instancing en jugadores (son `SkinnedMeshRenderer`, que Unity no instancia; el shader de equipaciones sí lo declara).
Se agrega en `FootballPlayer.shader` (y sus propiedades en `FootballCrowd.shader`): **`_SkinSmoothness` 0,3** (piel seca, mate) que sube con el sudor hasta +`_SkinTZoneBoost` 0,25 según la máscara, así la **zona T** (frente y, ahora, nariz con `SweatNose`) brilla más que brazos y piernas; y **borde cálido de la piel** (`_SkinRimColor`, `_SkinRimStrength` 0,3) en lugar del borde casi blanco, que queda para tela y pelo. Solo calidad MEDIA y ALTA (en BAJA no hay luz ni borde). **Sin ver en Unity**: la comparación es una aproximación calculada con las mismas fórmulas, no una captura del juego.

## D-92 · Franja y demás diseños de la camiseta con borde nítido en el cuerpo importado (30/11/2026) — Aceptada (pedido del usuario)
**Problema**: en el cuerpo del partido el diseño (franja, rayas, banda, V, mitades) se pintaba por vértice sobre una malla de pocos triángulos: los bordes salían con flecos y degradados. **Solución** (`SkinnedBodyGeometry.EmitPatternTriangles`): los triángulos de la camiseta se **cortan por los planos donde cambia el diseño** (franja: dos alturas; rayas: seis planos; banda cruzada y V: planos inclinados; mitades: x = 0) y cada pedazo lleva un color plano, así el borde es recto sin importar el tamaño del triángulo. El diseño termina donde empieza la manga (`PatternSleeveX` 0,185 m); las mangas siguen del color base (y en «mangas en contraste» se pintan por hueso, como antes). Los triángulos enteros fuera del diseño conservan sus vértices (normal suave); los cortados llevan vértices propios, así que la zona del diseño se ve con caras planas, coherente con el estilo de baja poligonación. Costo: unos cientos de triángulos más por jugador solo en LOD0 con diseño. `Tools/SkinCheck` (cuerpo procedural) sin fallas. **Sin ver en Unity**.

## D-93 · Camiseta separada del cuerpo, cuello más marcado y apellido en la espalda (30/11/2026) — Aceptada (pedido del usuario)
1. **Camiseta separada** (cuerpo importado, `SkinnedBodyGeometry.ShapeShirt`): los vértices de la camiseta se inflan 1,1 cm a lo largo de su normal (grosor de tela; `HumanoidBody.Lod.Normals`), el **ruedo** cae 3 cm sobre el pantalón y sale 1,2 cm, y la **manga** se abre un 16 % en sus últimos 5 cm alrededor del eje del brazo. Ya no se ve como un traje pegado: el ruedo hace labio sobre el short y la manga queda suelta. El borde del diseño sigue nítido (D-92).
2. **Cuello**: `ImportedCollar`, una banda más alta y ancha (hasta y = 1,553) que sobresale de la tela inflada, del color secundario.
3. **Apellido encima del dorsal**: `PlayerNames` arma por código una textura R8 de 128×320 (40 KB, 32 filas) con los apellidos en una fuente de puntos de 5×7 (sin tildes, hasta 12 letras) y la publica como `_FootballNames`; el shader la lee en una franja sobre el parche del número. La fila viaja en el canal de decales (`DecalData.z` en la espalda; en el pecho sigue siendo la variante del escudo). `MatchView` recibe los nombres (`shirtNames`) y `MatchScreen` los pasa. Un solo material y sin `MaterialPropertyBlock`.
4. **Tinta con contraste**: si el número o el nombre caen sobre una franja o raya de su mismo color, pasan a blanco u oscuro (`InkOver`).
5. **Sin ver en Unity**: forma, cuello, nombre y número se comprobaron con un dibujo calculado con el mismo código y la lógica del shader; faltan el teléfono y el A13 (el aspecto del nombre sobre la curva de los hombros y la medición de triángulos). Quedan finísimas líneas oscuras en algunas aristas del dibujo de prueba (puede ser del dibujo, no del juego): si se ven en Unity, se revisan los cortes del diseño.

## D-94 · La camiseta llega hasta el cuello y la tinta se lee sobre cualquier color (30/11/2026) — Aceptada (pedido del usuario)
1. **Camiseta hasta el cuello**: en el cuerpo base la piel sube sobre los hombros (trapecios) y la tela parecía arrancar del hombro. `HumanoidBody.ShirtToNeck` convierte esa piel (y > 1,47 m y a más de 5 cm del eje del cuello) en camiseta; la abertura queda alrededor del cuello, que sigue siendo piel. El cuello de la camiseta (`ImportedCollar`) pasa a ser una banda limpia de unos 7 cm de alto que asienta sobre la tela (antes asomaban aristas entre la tela y la banda).
2. **Dorsal y nombre con contraste**: la tinta sigue siendo el color secundario si contrasta con la camiseta y, si no, blanco u oscuro; ahora **ambos llevan además un contorno** del color opuesto a la tinta (oscuro si la tinta es clara, claro si es oscura), dibujado en el shader con cuatro lecturas extra de textura solo dentro del parche. Así se leen sobre franjas, rayas, bandas o mitades de cualquier color (se quitó el cambio de tinta por píxel de D-93, que dejaba números de dos colores).
3. **Sin ver en Unity**; el dibujo de prueba calcula la misma lógica del shader. Queda por medir el costo del contorno en el A13 (solo afecta los píxeles del dorsal y el nombre).

## D-95 · Cara con textura (30/11/2026) — Aceptada (pedido del usuario)
La cara deja de pintarse por vértice (ojos borrosos de 1,2 cm por vértice) y pasa a una **textura RGBA32 de 128×128 (64 KB)** dibujada por código, `FaceAtlas` (publicada como `_FootballFace`, una sola para todos los jugadores). Cada canal es una máscara que el shader tiñe con el color del jugador: **R** cejas (con el color del pelo, que viaja en la tinta del vértice), **G** ojos (esclerótica) y labios (según la altura), **B** iris y pupila (con un brillo), **A** sombras: párpados, línea del párpado, cuencas, ojeras, puente y fosas de la nariz, surco nasolabial, línea de la boca y poros (valor 0,05 = sin sombra, así los poros oscurecen y aclaran un poco). Se proyecta de frente sobre la cabeza (`DecalMode.Face`, `DecalUv.z` = 2 solo en el frente; no hace falta otro canal de malla ni material). La piel sigue siendo el color del vértice (todas las pieles), y `FaceTextured` vuelve a pintar los rasgos por vértice si el shader de jugadores no está (material plano). Costo: una lectura de textura en los píxeles de la cara; 64 KB de memoria. Sin cambios de triángulos (`Tools/SkinCheck` sin fallas).
**Límites**: una sola cara base (cambian piel, pelo, cejas y peinado); la nariz es una pieza aparte y no recibe la textura (su sombra se pinta en la cara alrededor); sin mapas de relieve. **Sin ver en Unity**: la imagen es un cálculo con la misma lógica del shader.

## D-96 · Boca más masculina, cuatro rostros con barba incipiente y peinado de trenzas (30/11/2026) — Aceptada (pedido del usuario)
1. **Boca**: los labios eran un óvalo grande («de galletita»). Ahora son finos y casi rectos (el de arriba más delgado, el de abajo algo más lleno), se afinan hacia las comisuras, la línea de la boca baja un poco en los costados y la línea se dibuja con más fuerza; el color de los labios sale de la piel del jugador (más rojiza y oscura: `FaceLipTone`), así se adapta a cada tono.
2. **Cuatro rostros** en la misma textura (`FaceAtlas`, 256×256 = 256 KB, grilla de 2 × 2; antes una sola cara de 64 KB): cambian la separación y el tamaño de los ojos, el grosor y arco de las cejas, el ancho y grosor de la boca, la sombra de la nariz y la **barba incipiente** (puntos del color del pelo en mandíbula, mentón y bigote; 0, 10, 50 y 85 %). Cada jugador usa uno (`BodySpec.FaceVariant`, `MatchView`: `(i·3 + 1) mod 4`; viaja en `DecalData.z` de la cabeza). Costo: la lectura de textura es la misma; +192 KB de memoria.
3. **Trenzas** (peinado 6, `MatchView.HairStyles` pasa a 7): filas de frente a nuca pintadas en el shader sobre el casquete (flag 3 en el canal de decales; meridianos alrededor del eje frente-nuca, con trama), con el cuero cabelludo visible entre filas. **Sin triángulos extra** (un primer intento con mechones sueltos se descartó: quedaban como púas).
4. `Tools/SkinCheck` sin fallas (mide los peinados 0–5). **Sin ver en Unity**.

## D-97 · Botines con suela, cordones y franja; medias con canillera y puño enrollado (30/11/2026) — Aceptada (pedido del usuario)
**Botines** (cuerpo importado, `EmitBootTriangles`): el botín se corta por planos como el diseño de la camiseta y queda con **suela clara** (oscura si el botín es claro) hasta los 2,4 cm, **cordones** blancos sobre el empeine y una **franja lateral** en diagonal por el lado de afuera (del color opuesto al botín). Cada jugador lleva un color de botín (`MatchView.BootColors`: negro, blanco, naranja, azul, amarillo, rojo, gris; paso primo para repartirlos parejo; antes todos negros). Los tapones no se dibujan en el cuerpo importado: quedarían bajo el césped. **Medias** (`ShapeShirt`): tela 4 mm más gruesa, **canillera** que abulta 7 mm al frente de la espinilla (se ve de perfil) y **puño superior enrollado** (hasta +6 mm) en un tono 20 % más oscuro, además de la franja del club que ya tenían. Solo LOD0; el cuerpo procedural de calidad BAJA conserva sus botines y medias. `Tools/SkinCheck` sin fallas. Sin ver en Unity; el botín del modelo base es bajo y de forma redondeada: el detalle más fino exigiría un modelo de pie propio.

## D-98 · Presupuesto de triángulos del cuerpo importado, orejas y nariz (30/11/2026) — Aceptada
1. **Medición** (cuerpo importado, LOD0 = jugador cercano, LOD1 = a más de 24 m): tras camiseta con diseño, botines y medias el jugador llegaba a **6.240–8.118 triángulos (media 7.074)**, contra ≈4.600 antes de esos cambios. Se recortó: los botines se cortan solo con 4 planos (suela y cordones; se quitó la franja lateral) y los cortes de la V se limitan al lado de cada brazo (`GuardBuffer`: no parte triángulos del otro lado); además cada triángulo se corta en 24 pedazos como máximo (`MaxCutPieces`). Resultado: **LOD0 media 5.823 (5.102–6.304) y LOD1 media 1.209**. Sin diseño ni peinado con mechones queda en ≈5.100.
2. **Orejas**: disco ovalado de 3 anillos y 8 lados con un borde (hélix) más marcado, en lugar de la piedra de 5 caras; **nariz**: dos alas en la base. +≈150 triángulos por jugador cercano (media final LOD0 5.975).
3. **Pendiente de medir en el A13**: con 22 jugadores cercanos serían ≈130.000 triángulos; en un partido normal casi todos están a más de 24 m (LOD1, ≈26.000). Si el benchmark no llega, la primera palanca es el LOD0 (menos planos de diseño y sin nombre/cinturón de sombras) y subir `LodDistance` a menos metros.
4. `Tools/SkinCheck` sin fallas; sin ver en Unity.

## D-99 · Galería de calidad y tres escudos nuevos (30/11/2026) — Aceptada (pedido del usuario)
1. **Escudos**: el usuario pasó capturas de Platense, Deportivo Madryn y Mitre; `Tools/crop_crest_shot.py` las recorta (segmenta por color según el fondo: damero transparente de Wikipedia o gris liso), rellena los huecos, deja un PNG de 256×256 con fondo transparente y, para el de relieve de Platense, sube el brillo de los blancos. Platense reemplaza al recorte borroso anterior; Madryn y Mitre eran los dos que faltaban: **49 de 49 clubes con imagen**. Registrado en `ASSETS_LICENSES.md` (solo uso personal).
2. **Galería de calidad** (`GalleryScreen`, entrada «GALERÍA DE CALIDAD» del menú principal): una sección para revisar las mejoras sin jugar. Pestañas: **Jugadores** (figura 3D con club y equipación, peinado, color de pelo, rostro, vello facial, piel, botines, arquero, vista girando/frente/espalda y cuerpo de calidad alta o baja para compararlos), **Escudos** (los 49 en páginas; en naranja los que usan el escudo dibujado), **Camisetas** (titular y suplente digitales con escudo, 8 clubes por página), **Estadios** y **Público** (anillos de tribuna, obra, clima y ocupación; «VER EN PARTIDO» abre un partido de vista táctica con ese estadio, `MatchScreen.BeginGallery`, y al salir vuelve a la galería sin pantalla de resultado), **Cuerpo técnico** (DT con traje o buzo del club) y **Árbitros** (cinco colores de camiseta). Textos en `ui.es.json`/`ui.en.json` (`gal.*`, `menu.gallery*`); `KitShowroom.SetFixedHeading` y `SettingsCatalog.SetImportedBody` son los únicos cambios en código existente, más `MatchView.BootColors` público.
3. **Hallazgo de la revisión**: **los árbitros y el cuerpo técnico no existen en el partido** (el banco solo tiene jugadores sentados, y no hay árbitro dibujado). La galería los muestra tal como quedarían y lo dice en pantalla; falta decidir si se agregan al partido.
4. **Sin ver en Unity**: la galería compila contra los stubs y su diseño se comprobó con una imagen armada con los mismos datos (escudos reales y camisetas de `KitSprite`); falta abrirla en el teléfono.

## D-100 · Árbitro, asistentes y directores técnicos en el partido; escudos sin restos de vecinos (30/11/2026) — Aceptada (pedido del usuario)
1. **Oficiales en el partido** (`MatchOfficials`, creado y actualizado desde `MatchView`): son figuras de presentación con el mismo cuerpo de los jugadores (no entran en el motor, no tocan el resultado). El **árbitro** acompaña la jugada: se coloca a 9 m del balón del lado del centro de la cancha (a 6 m en pelota parada), corre hasta 5,6 m/s con aceleración suave y mira hacia donde corre o al balón. Su camiseta es de las cinco posibles (negra, amarilla, roja, verde, azul) la que más se diferencia de los dos equipos y de los dos arqueros. Los **dos asistentes** corren por las bandas siguiendo el balón (cada uno cubre su mitad más 8 m de solape) con otra camiseta. Cada **director técnico** (traje el local, buzo con los colores del club el visitante) recorre su área técnica junto al banco: se queda quieto 5–13 s mirando el partido, camina a otro punto y **festeja 4 s cuando su equipo hace un gol**. Se ocultan en la presentación de TV y la salida del campo. En calidad gráfica BAJA solo se dibuja el árbitro. Cuesta cinco figuras más (≈ +6.000 triángulos cercanos, pasan al modelo lejano con la distancia como los jugadores): **medir en el A13**. La galería de calidad usa el mismo aspecto (`MatchOfficials.Look`).
2. La manga larga (DT) ya no se abre en el puño (`ShapeShirt`, parámetro `longSleeves`); el flare era para camisetas.
3. **Escudos**: las hojas se recortaron en grilla fija y varios escudos traían, sobre todo arriba, pedazos de los vecinos y motitas. `Tools/clean_crests.py` se queda con el escudo (componente más grande) y sus piezas internas o doradas (estrellas), borra lo que toca el borde sin ser el escudo, las tiras finas pegadas arriba o abajo y las motitas, vuelve a recortar y re-centra en 256×256: 58 piezas borradas en los 49 PNG. Los escudos que ya venían cortados por la hoja no se pueden reconstruir (hacen falta mejores imágenes).
4. **Sin ver en Unity**.

## D-101 · Árbitros según las fotos, firmes en la presentación y alineaciones de a tres estilo transmisión (30/11/2026) — Aceptada (pedido del usuario)
1. **Árbitros**: seis camisetas como en las fotos del usuario (negra, amarilla, verde flúor, celeste, roja y turquesa), pantalón y botines negros y medias del color de la camiseta (con puño oscuro); el árbitro y los dos asistentes visten igual. Los asistentes llevan un **banderín** (mástil y paño mitad amarillo y mitad rojo) en la mano derecha, colgado del hueso de la muñeca (`PlayerModel.Attach`). Se elige la camiseta que más se diferencia de los dos equipos y los arqueros.
2. **Postura de los árbitros formados → jugadores en la presentación**: `PlayerModel.Attention` (firmes): parado derecho, piernas rectas, **brazos caídos pegados al cuerpo** (los gira hacia adentro lo que el cuerpo importado trae abierto, ≈ 17,6°, menos 6° de hueco) y codo casi estirado; no reproduce clips (`ClipPlayer.Suppress`, la pose procedural se mezcla desde la última). `MatchView` lo activa mientras posan frente a la cámara en la introducción de TV.
3. **Alineaciones de a tres** (`IntroLineup`, estilo FIFA 20 de las capturas): la «foto» de cada equipo de la introducción se reemplaza por una presentación en grupos de tres (el arquero y los dos primeros, y así hasta los once; 2,4 s cada grupo y 0,7 s de plano abierto al final). La cámara va sobre cada grupo (`IntroCamera`) y la interfaz muestra arriba a la izquierda el escudo, el nombre del club y el dibujo de la formación con los once números (resaltados los tres en cámara; el lugar sale de las posiciones de saque, `MatchView.IntroSlot`), una banda con el número y el apellido bajo los pies de cada uno (color de la camiseta, franja del secundario) y al pie los suplentes. Las placas de TV vuelven en los planos abiertos. Agrega unos 19 s a la introducción (un toque la salta, como antes).
4. **Sin ver en Unity**: la forma de la pose se comprobó girando los brazos de la malla; la pantalla de alineaciones, con una imagen armada con las mismas medidas. Falta ver el encuadre de la cámara y que las bandas queden bajo los pies en el teléfono.

## D-102 · Caras afinadas: volumen, rasgos distintos y barba como sombra (30/11/2026) — Aceptada (pedido del usuario)
1. **`FaceAtlas`** (solo textura, sin cambios de malla ni de costo en el partido: sigue siendo una RGBA de 256×256): se agregan sombras de **ala de la nariz, sombra bajo la punta, puente central, cuenca bajo la ceja, hueco bajo el pómulo, sien, línea de la mandíbula, mentón y hueco bajo el labio inferior**, y **pestañas** que engrosan el párpado hacia afuera.
2. **Cuatro caras más distintas**: cada variante tiene su propio ancho de nariz, puente, pómulos, mandíbula y cuenca (`NoseWidth`, `NoseBridge`, `Cheek`, `Jaw`, `Socket`).
3. **Boca** más ancha y más fina, con poco rosado (`LipTint`): se lee por su línea y su sombra, no como una mancha de color.
4. **Barba**: más puntos pero más tenues (`StubbleDensity`, `StubbleInk`), para que se lea como sombra de barba y no como suciedad.
5. **`Tools/SkinCheck`** no compilaba (le faltaban `PlayerNames`, `FaceAtlas` y los tipos de textura en el shim); corregido.
6. **Sin ver en Unity**: el resultado se comprobó con el mismo código del atlas dibujado sobre la malla real con mi emulador, no con el shader de Unity. Las fotos de referencia de PES de la sesión anterior ya no están a mano; para acercarse más a una cara concreta hacen falta fotos de frente y de perfil.

## D-103 · Caras según las referencias de FC/FIFA: labios con arco, vello facial sólido, tonos de piel oscuros (30/11/2026) — Aceptada (pedido del usuario)
1. **Labios** (`FaceAtlas.Lips`): arco de cupido (dos picos y muesca al centro), labio inferior más lleno y surco bajo la nariz; el color sale del tono de piel de cada jugador (el shader ya lo hacía), así que sirve para pieles oscuras.
2. **Vello facial por variante** (`Face.Beard`): 0 sin barba, 1 sombra de barba (puntos tenues), 2 candado con bigote (sólido, se afina hacia el mentón), 3 barba corta completa con patillas. Reemplaza los puntos sueltos que se veían como suciedad.
3. `Tools/SkinCheck/Shim.cs`: los tipos de textura quedan bajo `#if !SHIM_HAS_TEXTURES` para poder compartirlo con el proyecto de vistas previas.
4. **Pendiente de las referencias** (no hecho): peinados rizado corto, fade con cima y decolorado (el color ya se puede elegir; falta la forma rizada), trenzas pegadas más finas.
5. **Sin ver en Unity**: vistas previas con el mismo código del atlas sobre la malla real y cuatro tonos de piel, sin el shader de Unity.

## D-104 · Tres peinados nuevos según las referencias: rizado corto, fade alto y rizos con degradé (30/11/2026) — Aceptada (pedido del usuario)
1. `MatchView.HairStyles` pasa de 7 a **10**. Nuevos: **7 rizado corto** (bucles chicos y pegados sobre la coronilla, los costados y la nuca, con la frente despejada), **8 fade alto** (cima plana y ancha sobre costados al ras) y **9 rizos con degradé** (bucles arriba, costados al ras; con pelo rubio da el decolorado de las referencias).
2. Los costados al ras de los fades usan la misma técnica del rapado: el casquete se mezcla con la piel (`FadedSidesSkinShare`).
3. Sin geometría nueva de costo alto: 5.3–5.9 mil triángulos en LOD0 con el cuerpo importado (el promedio era 5.9 mil), y pocos bucles en LOD1/«bajo». `Curl` pasa de 6 a 8 lados (los rulos del peinado 3 también se ven menos facetados).
4. **Cambia el reparto de peinados**: como la asignación usa `% HairStyles`, algunos jugadores y DT cambian de peinado respecto de la versión anterior.
5. Textos: `gal.hairstyle.7…9` en es/en; copias de Unity regeneradas.
6. `Tools/SkinCheck`: el tope de LOD0 del cuerpo procedural sube de 2.750 a 3.200 triángulos. Ya fallaba antes de este cambio (media 2.909) porque el cuerpo creció con botines, caras y peinados.
7. **Sin ver en Unity**: vistas previas con el mismo código sobre la malla real (sin shader de Unity). Las **trenzas finas con raya al medio** de la referencia de Ekitike no se tocaron: las trenzas actuales (peinado 6) siguen siendo las del shader.

## D-105 · Público más variado, ola en la hinchada, banderas y trapos (30/11/2026) — Aceptada (pedido del usuario)
1. **`FanShapes`** (archivo nuevo, geometría pura): cada hincha sale de un hash de su lugar y puede ser **chico** (1 de 12), **de pie** (1 de 5), **calvo** (1 de 6) o tener los **brazos en alto** (1 de 7); el **pelo** tiene 6 tonos. Entrega cajas a un `BoxSink`, así el estadio las agrupa en mallas y las vistas previas las leen igual.
2. **Costo por calidad**: baja, igual que antes (torso y cabeza, 24 triángulos); media, + pelo (36); alta, + brazos en alto (39 de promedio). Estimado en alta con ~5.000 figuras: unos 200 mil triángulos (antes ~120 mil). **Sin medir en Unity ni en el A13**: si baja la fluidez en calidad alta, quitar los brazos (`arms = false` en `CrowdRow`).
3. **Ola**: cada tribuna se parte en 6 tramos (18 mallas en vez de 3, mismo material) que suben y bajan con desfase, siempre con un balanceo suave y más fuerte tras un gol. Cero asignaciones por cuadro: solo se mueven 18 `Transform`.
4. **Banderas y trapos** (calidad media y alta): banderas con palo en los pasillos de las tribunas y trapos de franjas colgados del muro del fondo, con los colores del local en la cabecera izquierda y el lateral, y los del visitante en la derecha. Son cajas fijas agrupadas por color (unas pocas llamadas de dibujo más).
5. **No toqué** el shader del público (comparte la pasada del cuerpo de los jugadores), la iluminación nocturna ni la vista isométrica de la pantalla del estadio.
6. **Sin ver en Unity**: la imagen de control usa la geometría real de `FanShapes` con un rasterizador propio, no el juego. Los trapos no están en el estadio de «Cancha cerrada» (3 vs 3).

## D-106 · Hinchas con forma, movimiento de la hinchada y detalles del estadio (30/11/2026) — Aceptada (pedido del usuario)
1. **Hinchas con forma** (`FanShapes` + `FanMeshes`): se acabaron las cajas en calidad media y alta. Torso de seis lados (cintura, pecho ancho y hombros que bajan al cuello, 28 triángulos), cabeza ovoide (12 en media, 24 con mentón en alta), gorro de pelo (6) y brazos de cinco lados (13) en los que levantan los brazos. Las mallas unitarias son únicas y compartidas, con normales suaves; los hombros siguen la fila (giro de 90° en las cabeceras).
2. **Costo**: baja, igual que antes (24 triángulos por hincha); media ~45; alta ~61. Estimado con ~2.400 figuras en media: ~110 mil triángulos (antes ~86 mil); en alta, con ~5.000, ~300 mil (antes ~200 mil). **Sin medir en Unity ni en el A13.** Palancas si baja la fluidez: usar `HeadSimple` en alta, quitar los brazos en alto o subir `CrowdSpacing`.
3. **Movimiento**: cada tribuna se parte en tramos y pisos (hasta ~72 mallas con 4 anillos; con 1–2 anillos, 12–36), cada uno con su desfase: balanceo suave siempre y ola. **La hinchada se agita según la pelota**: cuanto más cerca de un arco (32 m), más sube, más rápido y más se balancea esa cabecera (el lateral, 70 %); la agitación sube y baja gradualmente. Tras un gol salta como antes, con la ola. Cero asignaciones por cuadro.
4. **Banderas**: el paño va aparte del palo y flamea (desplazamiento de ±0,16 m a lo largo de la fila, más rápido con la hinchada agitada).
5. **Estadio**: salidas de pasillo oscuras en el muro (detrás de los trapos), vallas metálicas con postes delante de la primera fila, luces en el borde del techo (con 2 anillos o más) y **una pantalla gigante en cada cabecera**, sobre el techo o el muro, con un material propio que late despacio y destella en blanco con los goles. Nada de esto se arma en la cancha cerrada.
6. **No se tocó** el shader del público (comparte la pasada del cuerpo de los jugadores), la luz nocturna ni la vista isométrica de la pantalla del estadio. Las piezas fijas del estadio siguen usando el material plano sin luz.
7. **Sin ver en Unity**: la imagen de control usa las mallas reales de `FanShapes` con un rasterizador propio (no el juego). `Tools/SkinCheck/Shim.cs` ahora incluye los operadores de `Quaternion` para poder compartirlo.

## D-107 · Partidos de noche, rebote de cada hincha en el shader y estadio isométrico completo (30/11/2026) — Aceptada (pedido del usuario)
1. **Clima «Noche»** (`MatchWeather.Night`, valor 3): solo cambia la imagen; el juego es idéntico al del cielo despejado (prueba: `Rain_MakesTheBallRollFarther` y `Rain_RaisesMiscontrol…` comprueban que la noche no altera el balón ni los controles). Se elige en la configuración del partido (ahora cinco botones: al azar, soleado, nublado, lluvia, noche), está en la galería y entra en el «al azar» de los amistosos con 15 % (antes, el soleado cubría de 0,45 a 1; ahora de 0,60 a 1). **La carrera no genera noche** (su pronóstico sigue con tres cielos). El valor guardado de los ajustes pasa a admitir 0–4.
2. **Aspecto de noche** (`MatchView`): césped y pista al 62 % con tinte azulado, estadio (escalones, muros, techo, columnas, trapos, vallas) al 50 %; las lámparas de las torres y las luces del techo, los carteles LED y las pantallas gigantes quedan brillantes porque son la fuente de luz. El público recibe menos luz (`Materials.SetCrowdLight`: ganancia 0,6 y ambiente 0,2 en vez de 0,95 y 0,3; cada partido la fija al armar el estadio) y una capa azul tenue cubre la imagen. Los jugadores no se oscurecen, para que se vean bien.
3. **Rebote en la GPU** (`FootballPlayer.shader`, `FootballCrowd.shader`): nueva propiedad `_CrowdBounce` (0 en jugadores, 1 en el público; dentro del `CBUFFER` de las dos pasadas) y dos globales, `_FootballCrowd` (agitación de la cabecera izquierda, la derecha y el lateral; festejo) y `_FootballCrowdPitch` (medio largo y ancho). Dos ondas continuas sobre la posición mueven en vertical cada vértice del público: los vecinos quedan desfasados y no hay saltos entre las piezas de una misma figura (a propósito no se usa un identificador por hincha, que partiría a los que caen entre dos celdas). Con el rebote en la GPU, los tramos de C# se mueven solo el 35 % y no saltan (el salto lo hace el shader); si el shader del público no funciona, todo vuelve al movimiento por tramos de D-106.
4. **Pantalla isométrica del estadio** (`CareerStadiumScreen`): ahora muestra el público con los colores del club, el techo (con 2 anillos o más, `StadiumLook.RoofMinTiers`), las cuatro torres de luz, una pantalla en cada cabecera, los arcos y las franjas de corte del césped.
5. **Sin ver en Unity**: no se pudo compilar el shader (no hay Unity ni compilador de HLSL aquí): se comprobó la sintaxis a mano y que el resto compila contra stubs. **Si el público o los jugadores salen rosados, es el shader**: revertir `FootballPlayer.shader` y `FootballCrowd.shader` (los cambios están en un solo commit). Los colores de la noche son una estimación y hay que verlos en el celular.

## D-108 · Arte de la hinchada: telón, banderones de ídolos, trapos, cintas y estructura de la tribuna (30/11/2026) — Aceptada (pedido del usuario, según sus fotos de hinchadas)
1. **Patrones tomados de las fotos** (La 12, Godoy Cruz, San Lorenzo, trapos de barrio): trapos largos con escudo y frase; telón gigante con el diseño de la camiseta sobre la cuesta de la cabecera popular; banderones verticales de ídolos; cintas diagonales en los colores del club; fajas de color entre pisos; alambrado alto en las cabeceras; pantalla con el escudo y el nombre del club.
2. **`BannerArt`** (geometría pura): imagen de celdas con fuente de píxeles de 5×7 (A–Z, 0–9, `-`, `.`, `!`; sin acentos ni Ñ: el texto pasa por `Normalize`), contorno de una celda, escudo con el diseño de la camiseta y busto genérico de ídolo (16×20 celdas; **no se parece a nadie**). `Rects()` junta las celdas vecinas del mismo color en pocos rectángulos (se dibujan como cajas). La separación entre letras deja lugar al contorno.
3. **`StandDecor`**: `StandPlane` (plano inclinado de cada tribuna con su inclinación real, 26,6°) para apoyar telones y banderones **sobre la cuesta** a 1,45–1,5 m (por encima de las cabezas); trapos colgados del muro del fondo; cintas diagonales a 1,15 m (por debajo de los banderones, así no tapan el texto); carteles con escudo y nombre.
4. **Colocación** (`MatchView.BuildHinchadaArt`): telón con el nombre corto del club y el diseño de su camiseta (franjas, rayas, banda…) en la cabecera izquierda, con un banderón de ídolo a cada lado; 2 trapos en la cabecera local, 2 en el lateral y 1 en la visitante (con 4 frases de `crowd.banner.0…3` y la leyenda `crowd.idol`, en es/en); 7, 5 y 3 cintas. Solo en calidad media y alta. El tamaño se ajusta a la cuesta de cada estadio (1 a 4 anillos).
5. **Estructura**: fajas con los colores del club al frente de cada piso; alambrado de 3,3 m con tres barandas en las cabeceras; escudo sobre cada pantalla gigante y, debajo, cartel con el nombre del club (se mantienen brillantes de noche).
6. **Costo**: cajas fijas agrupadas por color. Con un club típico, unas 1.500 a 2.300 cajas (≈ 18 a 28 mil triángulos) y unos 15 colores más (de noche, los mismos con otro tono): pocas llamadas de dibujo extra. **Sin medir en Unity ni en el A13.**
7. **Sin ver en Unity**: la imagen de control usa la misma geometría con una tribuna de ejemplo (1,1 × 0,55 m por escalón, dos anillos, 40 m de cabecera) y un rasterizador propio, no el juego. **No se hizo humo de color** (hace falta transparencia, que el material plano del estadio no tiene) ni los paraguas de la hinchada de Godoy Cruz.

## D-109 · Calidad automática y panel de diagnóstico ampliado (30/11/2026) — Aceptada (propuesta del asistente, pedida por el usuario)
1. **Por qué**: en las últimas tandas se sumaron costos (público con forma, shader de rebote, trapos, pantallas, noche) que no se pudieron medir en el A13. En vez de adivinar, el juego mide y se adapta, y el usuario puede mandar números.
2. **`PerformanceGovernor`** (`Core/Common`, con 10 pruebas): lógica pura que decide un **escalón de carga** (0 = calidad completa; máximo 4) mirando los tiempos de fotograma. Baja un escalón si el promedio suavizado supera el objetivo en un 18 % durante 3 s seguidos; sube uno (como máximo cada 40 s) si va al ritmo objetivo; ignora los primeros 6 s (compilación de shaders) y los tirones de más de 0,25 s; tras cada cambio vuelve a medir desde cero; si una subida fracasa en menos de 15 s, ese escalón queda como **piso** y no se repite la prueba. Los parámetros están en `GovernorConfig` (valores de fábrica; no se leen de un JSON todavía).
3. **Qué hace cada escalón** (`GraphicsQuality.SetLoad`, `MatchView.ApplyLoad`, `Materials.SetPlanarShadows`): 1 = escala de render −8 %; 2 = −16 % y sin MSAA; 3 = −24 %, sin sombra proyectada y la mitad de los tramos de público; 4 = −32 % (con piso de 55 %), un cuarto del público y sin paños de banderas. Todo es reversible y no vuelve a armar mallas (se activan o desactivan tramos ya creados).
4. **Persistencia**: el escalón y el piso aprendidos se guardan (`football.loadstep`, `football.loadfloor`) y el partido siguiente empieza con ellos. Ajuste «Calidad automática» (encendido por defecto) solo en el menú principal: la lista de la pausa tiene 18 lugares y ya estaba llena. Con el regulador apagado vuelve el perfil completo.
5. **Dónde no actúa**: en el benchmark (mide a calidad fija) ni en las vistas de la galería; tampoco mide durante la pausa. Con límite de 30 FPS, un celular que sostiene justo 30 se ve «al ritmo objetivo» y por eso la subida es una *prueba* y no una certeza.
6. **Panel de depuración** (`DebugPanel.Extra`, también en el informe del benchmark): calidad y paso, tiempo medido, resolución de render, MSAA, sombras, figuras del público (y el porcentaje dibujado), triángulos del público y del estadio fijo, nivel de detalle y si el rebote es en GPU. Guía de uso en `Docs/VERIFICACION_EN_CELULAR.md`.
7. **Sin probar en Unity**: se probó la lógica del regulador (pruebas) y que el resto compila contra stubs. Los pasos y sus umbrales son una estimación a calibrar con los números reales del A13. Cambia la lectura de `QualitySettings`/URP por reflexión como antes (puede fallar en silencio si el recorte de código quita las propiedades: ver `link.xml`).

## D-110 · Eventos inesperados con diseño de «noticia» e ilustración propia (30/11/2026) — Aceptada (pedido del usuario, según su ejemplo de captura)
1. **Referencia**: la tarjeta de noticia de un juego de gestión (fondo oscuro, titular grande en mayúsculas con el nombre del jugador resaltado en amarillo, bajada, imagen detrás del texto y botón amarillo de acción). Se tomó el diseño y la jerarquía visual; las imágenes y los textos no se copian.
2. **`EventPopupUI`** (rediseñada): tarjeta de 1.500 × 820 con borde dorado (rojo para el contrato rescindido); arriba la **ilustración** (470 px de alto) que se funde con el fondo de la tarjeta; sobre ella, una **etiqueta de categoría** (barra dorada y texto: VESTUARIO, FINANZAS, PRENSA…), el **protagonista en amarillo** («A. GÓMEZ Y B. LÓPEZ»), el **titular** en negrita (hasta 76 pt, se achica si no entra), y la **bajada** con los nombres en negrita amarilla. Abajo, las **tres decisiones en columnas** (número, título y consecuencias en verde o rojo) y el botón **RESOLVER** amarillo, gris mientras no se elija (con el aviso «ELEGÍ UNA DECISIÓN PARA CONTINUAR»). La lógica (`Session.ResolveEvent`, `Closed`, el aviso de rescisión) no cambia.
3. **`EventArt` / `ArtCanvas`** (pura, sin Unity; imágenes de control en `Docs`/scratchpad): un lienzo de píxeles de 640 × 200 con formas de bordes suaves, degradados, brillos, viñeta y grano; una escena por evento (reloj tarde, vestuario con rayo, lluvia sobre la cancha, hinchada con trapo y bengalas, gráfico de caja a la baja con monedas, joven promesa bajo un reflector, luna con brazalete de capitán, asado con guirnalda, cruz roja con pulso, micrófono y diario, contrato roto) y una genérica. Las camisetas de las figuras llevan los colores del club del jugador. Sin archivos de imagen: se genera al abrir el popup (35–70 ms en esta máquina; en el A13, estimado 0,1–0,3 s, una sola vez) y la textura se libera al cerrar.
4. **Textos nuevos** (es/en, paridad): `event.<id>.tag` ×10, `event.pick` y `sponsor.rescinded.tag`.
5. **Lo que no se hizo**: el carrusel de varias noticias (la carrera deja un solo evento pendiente a la vez) y el rediseño del menú principal de la carrera (clasificación y estadísticas del equipo junto a la noticia), que queda como posible siguiente paso.
6. **Sin ver en Unity**: la maqueta usa las medidas del código y las ilustraciones reales, pero con otra tipografía (la del juego es la fuente por defecto de Unity); hay que mirar que el titular y las consecuencias no se salgan de sus recuadros (el ajuste automático de `UiKit` los achica si hace falta).

## D-111 · Versión para Windows (notebook con Intel HD Graphics 4000) (30/11/2026) — Aceptada (pedido del usuario, con los datos de su equipo)
1. **Equipo de destino** (datos que pasó el usuario): Windows 10 Pro 22H2 de 64 bits, Core i5-3210M (2 núcleos, 2012), 8 GB, Intel HD Graphics 4000 (DirectX 11, sin Vulkan ni Direct3D 12), SSD, sin pantalla táctil. Es una máquina sin Unity: el juego se arma en la PC de desarrollo y se copia el `.zip`.
2. **`BuildWindows`** (`Editor/BuildWindows.cs`, menú *Football > Construir juego para Windows (notebook)* y `CONSTRUIR_WINDOWS.bat`): backend **Mono** (no exige Visual Studio), **solo Direct3D 11** (con la HD 4000 otras API dan pantalla negra), ventana de 1280 × 720 redimensionable, una sola copia abierta, sin build de desarrollo. Deja `Builds/Windows/POTRERO.exe` (+ `LEEME.txt` con las teclas) y `Builds/POTRERO_Windows.zip`; borra las carpetas de depuración de Unity. No cambia el nombre del producto (lo comparten Android y Windows).
3. **Por plataforma en el juego**: perfil gráfico inicial **bajo** en una PC con gráficos integrados de Intel (`GameSettings.DefaultQuality`; medio en el celular y en una PC con otra placa); **pantalla completa** con F11 o desde Ajustes (`Fullscreen`, `SettingsCatalog.ApplyWindow`; no hace nada en el celular ni en el editor); **botones táctiles apagados** en la PC por defecto (`ScreenButtons`: queda el de pausa; se reactivan desde Ajustes > Controles). Los dos ajustes nuevos son «solo ordenador» (`SettingItem.DesktopOnly`, no aparecen en el celular) y no están en la pausa (su lista de 18 lugares está llena).
4. **Ya existía**: teclado (WASD, J/K/L/I/R/Q/E/F/Tab/G/Esc, reasignables), mouse como toque, mando, escritura del nombre con teclado físico, calidad automática y panel de depuración (D-109). La guía está en `Docs/COMO_PROBAR_EN_WINDOWS.md`.
5. **Sin probar**: no se pudo compilar ni ejecutar nada en Windows. Se comprobó que la capa del juego compila contra stubs de Unity y que los textos pasan la auditoría; el script del editor usa las mismas funciones que `BuildAndroid`. El rendimiento en la HD 4000 y el i5 de 2 núcleos no está medido: es el principal riesgo.

## D-112 — El cambio de jugador es solo manual y el pase guardado exige un pase real en camino (30/11)

1. **Problema** (reporte del usuario): al querer quitarle la pelota a la IA, el control saltaba solo a otro jugador, y a veces el jugador pasaba sin que se pulsara nada.
2. **Cambio de jugador**: se eliminaron los dos cambios automáticos de `UpdateHumanControl` (el del «compañero que llega primero» con balón suelto y el de «mucho más cerca del balón»). Ahora el control solo cambia al pulsar CAMBIAR (al más cercano al balón, sin contar al actual, también con balón suelto), o cuando el equipo recupera el balón (pasa al poseedor), cuando viene un pase real hacia un compañero (pasa al receptor) o si el controlado es expulsado. `AiConfig.SwitchHysteresis` quedó sin uso.
3. **Pase sin pedirlo**: la orden de pase de primera (buffer de 1,5 s) se armaba con solo que el último en tocar fuera un compañero, así que un botón pulsado con el balón suelto se ejecutaba al recuperarlo. Ahora `IsPassComingTo` exige un pase en vuelo cuyo receptor sea el jugador controlado.
4. Pruebas nuevas/ajustadas: el control no se mueve solo, CAMBIAR elige al más cercano al balón, el pase de primera sigue funcionando (hook `TestMarkPass`).

## D-113 — Cabezas de MakeHuman: herramienta de importación y recursos (etapa 1, 1/12)

1. **Hecho**: `Tools/import_heads.py` corta la cabeza de un cuerpo exportado de MakeHuman en el cuello más angosto, la simplifica por cuádricas (`fast_simplification`) a ~1.400 triángulos de piel + ~120 de ojos y la guarda en un binario compacto (versión 2: ~40 KB, vértices en mm, puntos de referencia de ojos, nariz, mentón y boca). Salieron `Resources/Heads/head_a|b|c.bytes` (a partir de `cabeza_02`, `cabeza_03`, `exports`). Vista previa en `Docs/entrada/makehuman/vista_previa_cabezas.png` (dibujada con el rasterizador propio, no con Unity).
2. **No hecho (a propósito)**: el juego todavía no usa estos archivos; la cabeza procedural sigue siendo la única. Falta el cargador, atar la malla al hueso `Head`, reubicar la cara de `FaceAtlas` y el pelo con los puntos de referencia, y medir.
3. **Presupuesto**: el cuerpo entero de LOD0 tiene un tope de 3.200 triángulos; una cabeza de ~1.500 no entra sin subirlo o sin bajar otras partes. Hay que decidirlo con mediciones en el A13 (la cabeza nueva sería solo para calidad alta, con la procedural como respaldo).

## D-114 — Cabezas de MakeHuman en el juego, detrás de una opción (etapa 2, 1/12)

1. **Hecho**: `ImportedHead` (lector del archivo de `Tools/import_heads.py`) y `SkinnedBodyGeometry.BuildImportedHead`: la cabeza de MakeHuman se ata rígidamente al hueso `Head`, ajustada al marco de la cabeza procedural (altura hasta la coronilla del cráneo, ancho y fondo ×1,08 de esa escala) para que el pelo, la barba y las orejas sigan calzando. Los ojos van aparte (esclerótica clara, iris oscuro por posición) y los labios llevan un tinte suave. La cabeza se elige por `FaceVariant` entre las tres instaladas.
2. **Opción**: Ajustes → Gráficos → «Cabezas reales (MakeHuman)», **apagada de fábrica**; solo vale en calidad media o alta y solo en el detalle completo (LOD 0). El LOD 1 y la calidad baja siguen con la cabeza procedural. Se aplica en los partidos que empiecen después.
3. **Costo medido (sin Unity)**: +~820 triángulos y +~410 vértices por jugador cercano (≈ +12 % sobre un jugador de 6.500 triángulos con el cuerpo importado). Los 22 jugadores cercanos suman unos 18.000 triángulos más: **no se probó en el A13**; por eso la opción nace apagada.
4. **Verificación**: `dotnet run --project Tools/SkinCheck -- --heads Game/Assets/Football/Resources/Heads` comprueba que las tres cabezas se leen, suman triángulos dentro de lo esperado, quedan atadas al hueso de la cabeza y llegan a una altura razonable (todo en orden); vista previa en `Docs/entrada/makehuman/vista_previa_en_el_juego.png` (procedural vs MakeHuman, tres peinados), dibujada con el código real de la malla. La capa de Unity compila contra los stubs. **No se vio en Unity.**
5. **Cejas y vello**: las cejas son dos bultos aplastados sobre los ojos (color del pelo); la barba y el bigote bajan `_faceShift` (la diferencia de altura de la boca entre la cabeza importada y la procedural) para no quedar sobre la nariz. Vista previa: `Docs/entrada/makehuman/vista_previa_cejas_y_vello.png`.
6. **Pendiente**: la cara pintada (`FaceAtlas`) no se usa con la cabeza nueva (gestos, cejas de otros estilos); más cabezas (hoy 3); revisar el color de la piel con la luz real; medir en el A13.

### D-114 (adenda, 1/12): párpados intactos
`Tools/import_heads.py` rompía los párpados al simplificar (un ojo quedaba rasgado). Ahora los triángulos a menos de 14 mm de cada ojo no se simplifican y el resto se simplifica sin mover su borde (`preserve_border`) y se suelda después. Las tres cabezas se regeneraron (≈1.400 triángulos de piel + 120 de ojos, igual que antes). Contrapartida: el resto de la cara queda algo más anguloso; si hace falta, subir `--tris`.

## D-115 — Balance de remates: más peso a la zona de peligro (1/12)
Detalle y mediciones en `Docs/BALANCE.md` §1.5. Se cambiaron `ThreatBase/Scale/Exponent`, `ShotEagerness` y `KeeperSaveBase` del 11 contra 11 (el 3 contra 3 los conserva en su preajuste) y se regeneraron `match.json` y `match_indoor.json` con `--dump-config`. Sin Unity de por medio: se midió con `Tools/HeadlessSim` y la suite completa.

## D-116 — Presentación de los equipos: marcador, líneas, nombres, público y salida en pares (1/12)

Reporte del usuario (capturas y dos videos de referencia de «entradas» de PES/Football Life):
1. **Marcador viejo en el segundo partido** («1 a 0 con 6 minutos cuando recién salen»): no corría el motor; durante la presentación el HUD no se actualizaba y quedaban el marcador y el reloj del partido anterior. Ahora `MatchScreen` llama a `UpdateHud()` al armar el partido.
2. **Alineación por líneas**: la cámara y las bandas con los nombres iban de a tres jugadores. Ahora siguen la formación (`MatchView.IntroLinesFor`): 4-4-2 → arquero, 4 defensores, 4 mediocampistas, 2 delanteros; 4-2-3-1 → 1-4-2-3-1; 3-5-2 → 1-3-5-2. Si el nombre no sirve (cancha cerrada) vuelve a los tríos. `IntroLineup` admite hasta cinco bandas (se angostan con cuatro o cinco) y la cámara se aleja con las líneas largas.
3. **Nombres flotando en la presentación y en las repeticiones**: las etiquetas de nombres quedaban en el lienzo con las posiciones del partido anterior o del momento del gol. Se ocultan al armar el partido y al empezar una repetición, y reaparecen al volver a jugar (`NameTags.Show`).
4. **Tribunas «vacías»**: la causa más probable es el regulador de carga (D-102…D-111), que adelgazaba el público a la mitad o a la cuarta parte desde el escalón 3 y guardaba ese escalón para los partidos siguientes (en la PC, con el editor, lo alcanza enseguida). Ahora el público es lo último que se toca: solo en el escalón 4 y solo a la mitad. **No se vio en Unity**: hay que confirmar con el panel de depuración (línea «Público»: debe decir 100 %).
5. **Salida en pares con cartel del partido** (videos de referencia): los dos equipos salen juntos del túnel, de a pares (antes el local salía 3 s después), y mientras salen aparece el cartel con los dos escudos y los nombres (`MatchupCard`); después siguen las alineaciones por líneas. **Todavía no están**: la toma desde adentro del túnel, los árbitros al frente, los niños de la mano de los jugadores ni el nombre del estadio.
6. **`CONSTRUIR_WINDOWS.bat`**: el registro de la construcción terminaba justo después de abrir el proyecto, que es lo que pasa cuando el editor de Unity tiene el proyecto abierto. Ahora el `.bat` avisa si hay un `Unity.exe` en ejecución y, si falla, muestra las últimas 40 líneas del registro. **No se pudo comprobar la causa** con el registro recibido (venía cortado).

### D-116 (adenda, 1/12): árbitros al frente y nombre del estadio
- `MatchOfficials.IntroUpdate`: el árbitro y los dos asistentes salen del túnel 1,2 s antes que los jugadores, caminan hasta el centro de las dos filas, esperan firmes mirando a la cámara y, cuando los jugadores corren a sus puestos, siguen hasta el centro del campo (después retoman su comportamiento normal). Antes estaban ocultos durante toda la presentación.
- El cartel del partido muestra el nombre del estadio (`StadiumLook.Name`, el del club local en la carrera; en los amistosos no hay y la línea queda vacía).
- **Sigue sin hacerse**: la toma desde adentro del túnel (hay que armar el túnel por dentro y formar a los jugadores ahí) y los niños de la mano (22 figuras animadas más: costo en el A13 sin medir). Si se hacen, conviene empezar por el túnel.

## D-117 — Más entretenimiento: carrera, momento del partido y presentación (1/12)

Pedido del usuario: ideas 2, 3, 5, 6, 7, 8, 9, 10 y 12 de la lista de entretenimiento. Qué se hizo y qué no:

- **2 · Más llegadas al área — probado y NO logrado.** Se agregó (y se retiró) una «ruptura» de los atacantes al área cuando el equipo está en el último tercio, y se probaron los parámetros de centros, apoyos y profundidad de área: los remates de menos de 11 m quedan en ~0,35–0,40 por equipo en todos los casos (`Docs/BALANCE.md` §1.3 y §1.5). El techo no es el desmarque sino que el poseedor casi nunca elige pasar o centrar hacia esa zona: hace falta cambiar la decisión del poseedor (valor de pasar al compañero en el área, ganancia de los centros), que es trabajo de motor aparte. No se dejó código sin efecto medible.
- **3 · Momento (momentum)**: `MatchMomentum` (Core): remates, córners, palos, goles y balón en el último tercio suman empuje a un equipo y se enfría solo (vida media 45 s; `MomentumConfig`). **Solo informativo**: no toca la IA ni la física (no cambia el balance). Entra en `MatchSnapshot.MomentumBalance`; el público de la cabecera del equipo que domina se agita aunque la pelota no esté cerca (`MatchView.UpdateCrowd`). No hay todavía una barra en pantalla.
- **5 · Pelota parada**: nueva rutina de córner **SEGUNDO PALO** (`CornerRoutine.FarPost`): atacantes y centro al palo lejano; sale en el selector de córners de la táctica. Los tiros libres no se tocaron.
- **6 · Historias**: nuevas condiciones de eventos `AfterEvent` (un evento sigue a otro dentro de una ventana de días) y `RivalMatch` (semana de clásico/derbi). Dos historias de tres tomas: la promesa de la cantera (`youth_wonder` → `youth_wonder_offer`: un club grande ofrece dinero) y el referente que piensa en el retiro (`veteran_farewell` → `veteran_tribute`: el homenaje). Los capítulos siguientes no recuerdan al mismo jugador (no se guarda su id): hablan de «una de las promesas» y «el referente».
- **9 · Clásicos**: semana de clásico con `classic_press` (la prensa te provoca) y `classic_fans` (la hinchada en el entrenamiento, solo en derbis o clásicos).
- **7 · Objetivos de la directiva con premio**: al cerrar la temporada, cada objetivo cumplido suma presupuesto de fichajes (fracción por prioridad: 20 %, 12 %, 8 %, 4 %; `BoardConfig.ObjectiveRewardShare`) y llega un aviso al buzón. Antes solo movía la popularidad.
- **8 · Vestuario con personalidad**: ya existían jerarquía, química y rasgos (líder, temperamental, ambicioso). Se sumaron eventos que los usan (el referente, la hinchada en el entrenamiento). No hay conflictos nuevos entre jugadores.
- **10 · Toma de la boca del túnel**: la presentación suma 3,4 s de cámara a ras del suelo frente a la boca del túnel mientras salen el trío arbitral y los primeros pares. **No** es una toma desde adentro del túnel (eso exige armar el interior).
- **12 · Festejos personalizados**: cada jugador tiene un festejo preferido (según su dorsal y su cara) que repite dos veces antes de pasar al siguiente baile (antes el reparto era global y rotaba). No hay festejos nuevos.

## D-118 — Jugadores más lentos, más pases y entradas más fáciles (1/12)
Mediciones y razones en `Docs/BALANCE.md` §1.6. Velocidades 4,1–7,6 m/s, `DribbleBase` 0,20, `KeeperSaveBase` 0,47, entradas de la persona con +0,25 de probabilidad y 1,7 m de alcance. `match.json` y `match_indoor.json` regenerados con `--dump-config`; el 3 contra 3 no cambia. Hay que **jugarlo** para confirmar la sensación: si sigue rápido, bajar `MaxTopSpeed` de a 0,3 m/s; si falta o sobra pase, mover `DribbleBase` entre 0,15 y 0,25.

## D-119 — Moneda de la carrera (USD) y menús de baldosas (1/12)

Pedido del usuario (con capturas de FIFA/FC): moneda en dólares configurable, menús de inicio y de la carrera como los de las fotos, y jugabilidad (ver D-118).

1. **Moneda**: los montos del juego siguen guardados en pesos; se muestran en **dólares por defecto** (`CareerConfig.DefaultCurrency = "USD"`, `PesosPerDollar = 1000`) o en pesos. La elección es **por carrera** y se guarda con la partida (`CareerSession.Currency`, en `Ops.Blobs["currency"]`: una partida vieja sin ese dato toma la moneda de fábrica). `CareerMoney` (Core) es la única fuente del formato: la pantalla (`CareerText.Money/Price`) y los avisos del buzón (`FormatMoney/FormatPrice`) lo usan. Formatos: `US$2,5 M`, `US$250 K`, `US$8`; en pesos queda `$25 M` y `$8.000`. Se cambia en **TEMPORADA/OFICINA → baldosa «Moneda»**. Cotización 1.000 pesos por dólar: una entrada de 8.000 pesos son US$8 y una caja de 3.300 millones son US$3,3 M; si no te cierra la escala, `PesosPerDollar` está en `Data/balance/career.json`.
2. **Menú principal** (`MainMenuScreen`): el carrusel se reemplazó por una **cuadrícula de baldosas** (4 columnas): título arriba a la izquierda, descripción, qué hace al entrar y un número de fondo; tocar una baldosa la abre. Maqueta con los textos reales en `Docs/entrada/menu_principal_maqueta.png` (dibujada aparte, no es una captura del juego).
3. **Carrera**: la barra de arriba pasa a **CENTRAL · PLANTILLA · TRASPASOS · OFICINA · TEMPORADA**. CENTRAL abre la central de siempre; las otras abren un menú de baldosas (`CareerTileMenu`) que lleva a las pantallas que ya existían (plantel, alineación, contratos, reserva, penales, mercado, transferibles, objetivos, finanzas, estadio, calendario, historial, tablas). Las pantallas no se rehicieron: solo cambió la forma de llegar. En el torneo (sin mercado ni oficina) las pestañas muestran solo lo que existe.
4. **Sin hacer**: iconos en las baldosas (hoy llevan número de fondo; el tipo de letra no garantiza símbolos), la foto del jugador y el progreso a la derecha de la central, y la tarjeta de «notificaciones» con la cara del jugador de las capturas. El **flujo para empezar una carrera nueva** no tiene aún un paso «configurar carrera» (la moneda se elige adentro).
5. **No se vio en Unity**: la geometría de las baldosas se comprobó con una maqueta; falta ver cómo se leen los textos largos con la letra real.

### D-119 (adenda, 1/12): iconos en las baldosas y central con jugador destacado y progreso
- **Iconos**: las baldosas llevan un icono arriba a la derecha (reemplaza al número de fondo), dibujado con rectángulos y círculos (`TileIcons`, 19 iconos: pelota, cancha, copa, engranaje, llave, cuadro, velocímetro, camiseta, documento, persona, arco, lupa, flechas, portafolio, moneda, estadio, calendario, reloj, tabla). Se ven con la tinta de la baldosa y se recortan con el color de su fondo (cambia al resaltarla). Maqueta de los iconos dibujados aparte en `Docs/entrada/iconos_baldosas_maqueta.png`.
- **Central de la carrera**: en el lugar del pedido de los socios (cuando no hay ninguno) aparece **«Jugador destacado»**: el mejor del plantel por media, con su dorsal en un círculo, nombre, puesto, media y forma. Abajo, bajo el calendario de cinco días, una tira de **progreso de la temporada**: partidos jugados de los que tiene el club y objetivos de la directiva cumplidos (barras). En el torneo se oculta el destacado y los objetivos.
- **Sigue sin hacerse**: la foto real del jugador (no hay retratos: es un círculo con el dorsal) y la tarjeta de «notificaciones» con mensaje del jugador (el buzón de siempre cumple esa función a la izquierda). No se vio en Unity.

### D-119 (adenda 2, 1/12): iconos de la entrada de los equipos
- Cinco iconos nuevos en `TileIcons`: **Casa** (local), **Bandera** (visitante), **Silbato** (árbitro), **Túnel** y **Toque** (saltar; todavía sin lugar en pantalla). `IconView` dibuja un icono suelto en cualquier pantalla (las baldosas ya los usaban).
- **Cartel del partido** (`MatchupCard`): icono de casa y «LOCAL» bajo el escudo local, bandera y «VISITANTE» bajo el visitante, el estadio con su icono, y en las esquinas el túnel y el silbato. La tarjeta crece de 250 a 290 de alto para que los iconos no pisen la franja de abajo.
- **Alineación de TV** (`IntroLineup`): el dibujo de la cancha con la formación a la derecha del encabezado, con el color del club.
- Maquetas: `Docs/entrada/maquetas/5_entrada_cartel.png` y `6_iconos_entrada.png` (las genera `Tools/maquetas_ui.py`). No se vio en Unity.

## D-120 — Niños en la entrada: descartados; notificaciones de la carrera con temas y avisos (1/12)

1. **Niños de la mano en la entrada de los equipos: no se hacen** (decisión del usuario: «solo los jugadores»). Salen de la lista de pendientes.
2. **Temas de las noticias** (`NewsCategories`, Core): plantel, fichajes, contratos, directiva y socios, club y estadio, competiciones; cada clave `news.*` tiene el suyo (una prueba falla si se agrega una clave sin tema). El despido y el cierre de temporada (`news.manager_sacked`, `news.season_end`) **no se pueden apagar**.
3. **Activar o apagar temas**: `CareerSession.IsNewsEnabled / SetNewsEnabled`; un tema apagado **no guarda** sus noticias en el buzón (no se pierden de vista: directamente no llegan). La elección se guarda con la partida (`Ops.Blobs["newsoff"]`). Se cambia en **OFICINA → baldosa «Notificaciones»** (un renglón por tema con su interruptor).
4. **Alerta de notificación nueva**: tarjeta emergente arriba con campana, tema y texto (5 s) en cualquier pantalla de la carrera; **insignia con la cantidad** sobre la pestaña CENTRAL mientras no se haya visto; y en el buzón de la central, título «BUZÓN · N nuevas», las nuevas marcadas con un punto y en color de alerta.
5. **Filtro del buzón**: botón junto al título que recorre TODAS y cada tema.
6. Maquetas: `Docs/entrada/maquetas/7_notificaciones.png` y `8_aviso_noticia.png`. No se vio en Unity. Las noticias que ya había al abrir una partida no disparan aviso.

## D-121 — Remates dentro del área y tiros libres con jugada elegida (1/12)
Detalle y mediciones en `Docs/BALANCE.md` §1.7 y §1.8. Resumen: el ataque entra más al área (conducción ×3 en el último tercio) y casi todos los remates salen desde dentro del área, con menos remates en total (3,5 por equipo) y los mismos goles (2,5). Los de menos de 11 m siguen en ~0,25: no se pudo moverlos con parámetros. Los tiros libres tienen cuatro jugadas elegibles desde la táctica (`FreeKickRoutine`); el equipo de la persona y la IA empiezan en MIXTO. `match.json` y `match_indoor.json` regenerados; el 3 contra 3 no cambia.

## D-122 — Cámara elegible en la vista táctica y tribunas llenas en todos los perfiles (1/12)

1. **Vista táctica**: forzaba la cámara «táctica» (panorámica desde arriba). Ahora usa la **cámara que tengas elegida** (por defecto la de transmisión) y hay un **botón «CÁMARA: …» arriba a la derecha**, junto a la pausa, que pasa a la siguiente cámara (transmisión, táctica, lateral baja, profesional) en pleno partido —también en los partidos normales—; la elección se guarda. Aparece solo en juego (no en la presentación, la repetición ni la pausa). El botón no tiene atajo de teclado todavía.
2. **Tribunas vacías (segunda vez)**: además del regulador de carga (D-116), la causa de fondo era la **separación entre hinchas por perfil gráfico**: 2,4 m en BAJO (más del doble que en ALTO, 1,1 m). El menú de inicio pone BAJO en las PC con gráficos integrados de Intel, así que ahí las tribunas se veían ralas aunque la ocupación fuera del 94 %. Ahora BAJO usa 1,3 m, MEDIO y ALTO 1,1 m: todos llenan la tribuna y el perfil solo cambia el detalle de cada figura. Costo: unas 1,8 veces más figuras en BAJO; si el dispositivo no da, el regulador adelgaza (escalón 4, a la mitad). No se midió en equipos reales.
3. **Escalón de carga guardado**: versiones anteriores guardaban el escalón que adelgaza el público y los partidos siguientes arrancaban con tribunas a medias. Ahora lo guardado nunca llega a ese escalón (se recorta a 3 al leerlo y al guardarlo), así que una instalación con un valor viejo se corrige sola.
4. **No se vio en Unity.** Si siguen ralas, la línea «Público» del panel de depuración dice cuántas figuras hay y qué porcentaje se dibuja.

## D-123 — Mando de PlayStation 4 (y Xbox/genérico)
- **Partido:** el mapeo ya existente se completa: la cruceta también mueve (respaldo del stick), ✕ pase, ○ tiro/barrida, □ pase filtrado, △ centro, R1 esprint, L1 cambiar, R2 presionar, L2 despejar, R3 segunda marca, Share arquero, Options pausa.
- **Menús, pausa, vista táctica y final de partido:** el mando maneja un **cursor** (sticks o cruceta; ✕ = toque con apoyar/mantener/soltar, ○ u Options = volver). Se inyecta como un puntero más (`PadPointerId`), por lo que toda pantalla existente funciona sin cambios. El cursor aparece al mover el mando y se oculta si se usa ratón o dedo. Se dibuja con `OnGUI` (solo mientras es visible).
- **Vibración:** `Haptics.Pulse` también hace vibrar el mando 0,2 s (`PointerInput.Rumble`, con apagado temporizado).
- **Ayuda:** línea `keys.pad` en la pantalla de Controles (es/en).
- **Sin verificar en Unity:** compila contra stubs con `ENABLE_INPUT_SYSTEM`; falta probar con un DualShock 4 real (Windows lo expone como Gamepad por cable o Bluetooth; la vibración por Bluetooth puede no funcionar según el controlador).

## D-124 — Presentación: formación fiel, árbitros en su puesto y público con cuerpo
- El dibujo de la formación en la presentación (`IntroLineup`) se arma por líneas de la formación (1-4-4-2…), centrado y parejo; antes copiaba las posiciones de saque, que achatan la formación y dejaban líneas incompletas.
- Al soltar a los equipos, los asistentes trotan (8 m/s) hasta su línea de banda y el árbitro al centro, así que están listos al terminar la presentación (antes iban todos al centro y corrían después).
- Los carteles de la presentación (alineación y cartel de los dos escudos) se ocultan siempre que la presentación no corre, para que no queden de fondo al meter un gol.
- Público: separación 1,0/0,85/0,8 m (antes 1,3/1,1/1,1) y brazos caídos (manga y antebrazo) en las figuras de detalle medio y alto. Sin verificar en Unity: costo de triángulos en el A13; si baja el rendimiento, subir `CrowdSpacing` en el nivel bajo.

## D-125 — Botones del mando configurables, con perfiles de ataque y defensa
- `PadBindings` guarda (PlayerPrefs) un botón por acción en dos perfiles: **ataque** (pase, tiro, filtrado, centro, esprint, cambiar, arquero) y **defensa** (presionar, segunda marca, barrer, despejar, esprint, cambiar, arquero). Un mismo botón puede hacer cosas distintas en cada perfil; dentro de un perfil no se repite (intercambian).
- Rige el perfil de ataque si el poseedor es del equipo del jugador (`MatchScreen` fija `PointerInput.PadAttacking` cada fotograma); con la pelota suelta se mantiene el último. Por defecto: ataque ✕ pase, ○ tiro, □ filtrado, △ centro; defensa R2 presionar, R3 segunda marca, ○ barrer, L2 despejar; R1 esprint, L1 cambiar y Share arquero en ambos (los ○ y □/△ coinciden con lo que había).
- Pantalla Ajustes → Controles: botón central rota TECLADO / MANDO·ATAQUE / MANDO·DEFENSA; tocar una fila y pulsar un botón del mando; Options cancela; «Restablecer» afecta al perfil visible. Nombres de botones en es/en sin glifos especiales (la tipografía puede no tenerlos). Options sigue siendo pausa y no es asignable.
- Sin verificar en Unity (compila con stubs).

## D-126 — Jugabilidad al estilo FIFA/PES (primera tanda)
Pedido: aplicar todo lo que FIFA/PES tienen en la cancha y POTRERO no (menos las mejoras visuales/de TV). Datos en `MovesConfig` (`Data/balance/match.json`), lógica en `MatchEngine.Moves.cs`, pruebas en `MovesTests`.
- **Variantes de pase y tiro** con modificadores mantenidos: *Alto* (pase aéreo, filtrado aéreo, tiro en globo sobre el arquero) y *Fino* (pase rasante y fuerte; tiro colocado con efecto: menos potencia, más puntería, apunta afuera del palo y se cierra con Magnus).
- **Regate** (impulso con balón): bicicleta (joystick al frente), amague (de costado) o ruleta (hacia atrás). Sale bien según regate y agilidad del jugador, menos la presión rival; si sale bien, la entrada rival se reduce (`SkillTackleScale`); si sale mal, el balón se escapa. Con *cooldown* y costo de resistencia; contenerlo lo vuelve más difícil.
- **Contener** (mantener, sin balón): el defensor retrocede de cara al poseedor sin entrar. **Proteger el balón** (mantener): más lento, la entrada se reduce a la mitad. **Choque de hombro**: se decide por la fuerza de cada uno; puede ser falta.
- **Pedir desmarque** (impulso con balón): el compañero más alineado con el joystick corre a la espalda de la defensa (respetando el fuera de juego).
- **Pie hábil**: ~22 % zurdos (hash del jugador); patear hacia el lado del pie malo agrega error según su técnica (`WeakFootError`).
- **Personalidad**: la arrancada del regate depende de la aceleración; la fuerza decide los choques; el regate y la agilidad, los regates.
- **IA**: si lleva demasiado en el área sin tiro posible, ya no gambetea ni espera (solo pasa o centra); corrigió un caso de 6 s con el balón en el área que apareció al cambiar la aleatoriedad.
- **Controles**: nuevas acciones configurables en teclado (U alto, O fino, Espacio regate, Z contener, X proteger, C choque, V desmarque) y en el mando: perfil de ataque (L2 alto, R2 fino, R3 regate, L3 proteger, cruceta ↑ desmarque) y de defensa (✕ contener, △ choque). La cruceta pasa a ser asignable (si se usa, deja de mover).
- Animaciones procedurales provisorias para amague, bicicleta, ruleta, choque y protección.
- **Pendiente** (siguientes tandas): botones táctiles para las jugadas nuevas, que la IA también regatee, pared (1-2), marca individual elegida, barrera ajustable y jugadas ensayadas de córner, presets de táctica durante el partido, simulación para ganar faltas, acciones extra del arquero (salir a cortar, saque largo), ley de la ventaja y tarjetas por reincidencia, y balón mojado/césped pesado.

## D-127 — Jugabilidad (tanda 2): IA que regatea, arquero y ventaja
- **Regates de la IA** (`TryAiSkill`): al conducir con un rival de frente a menos de 4,5 m, un buen regateador intenta bicicleta/amague/ruleta hacia el lado libre, con la misma regla de éxito y fallo que la persona (`MovesConfig.AiSkill*`). Prueba: ocurre, pero en menos de 1 de cada 20 pasos.
- **Arquero**: sale a atrapar el balón aéreo rival que cae en su área si llega antes (`KeeperClaimsHighBall`, con predicción del punto de caída); y tras retener el balón saca largo (pase en parábola) a un compañero adelantado y libre antes de limitarse a despejar (`KeeperDistributionTarget`).
- **Ley de la ventaja**: si el equipo ofendido conserva el balón, avanzó al menos 40 % de la cancha y ningún otro rival le está encima, el árbitro deja seguir (evento `Advantage`, cartel «VENTAJA»); si pierde el balón en 3 s se cobra la falta donde ocurrió; si no, sigue el juego. Nunca en penales. La tarjeta se muestra igual.
- **Tácticas rápidas** en pleno partido (`TacticStep`): cinco niveles, de ultraofensiva a cerrar el partido (`TacticPreset*`); teclado 1/2 y cruceta ←/→ en el mando.
- **Efecto en el balance**: goles ~2,4 por partido en 200 partidos headless (antes ~2,7): el arquero ataja más balones aéreos; dentro de la banda aceptada.
- **Pendiente**: botones táctiles de todas las jugadas nuevas (el usuario aún no puede generar el APK), pared (1-2), marca individual elegida, barrera ajustable, simular faltas, tarjetas por reincidencia, balón mojado y césped pesado.

## D-128 — Correcciones tras probar en Unity: público, goles en contra, saques cortos y pelotazos
- **Tribunas vacías en pleno partido**: el regulador de carga adelgazaba el público a la mitad desde el escalón 4 (en el editor, con pocos FPS, ocurría enseguida). Ahora el público **nunca se adelgaza** (`MatchView.ApplyLoad`); si la carga no alcanza, se acepta la caída de cuadros.
- **Goles en contra**: 18 cada 100 partidos (6 % de los goles), casi todos de centrales con pases atrás flojos hacia su propio arco. El arquero ahora (1) va a buscar el pase que es para él, y (2) sale a parar cualquier balón suelto que vaya hacia su arco aunque lo haya tocado un compañero (`KeeperStopsBallHeadedForGoal`). Quedaron 3 cada 100 partidos.
- **Pelotazo que pica y el defensor pasa de largo**: `InterceptTime` trataba el balón aéreo como si rodara. Ahora cuenta desde que baja a la altura de control, con el pique (conserva el 82 % de la velocidad) y la deceleración posterior; el defensor corre hacia donde el balón será jugable.
- **Saques con el botón de pase** (arco, tiro libre, córner): jugada corta y rasa a un compañero a menos de 28 m (`RestartShortPassDistance`); el pelotazo es el centro, o el modificador «alto». El pase corto del arquero usa el gesto de pase, no su patada.
- **Gol en contra**: la cámara acompaña al autor, que se queda quieto con las manos en la cabeza (`PlayerAction.Dejected`, pose provisoria). El festejo del goleador ya existía (baile y compañeros que se suman).

## D-129 — Tabla de posiciones completa con zonas, goleadores y asistidores
- Nueva sección de la carrera `Standings` (`CareerStandingsScreen`), con botón «TABLA COMPLETA» en la Central: puesto, escudo y club, PTS, PJ, GF, GC, DG y **ZONA**, al estilo de las tablas de TV (referencia aportada por el usuario). Pestañas torneo en juego / anual / promedios; 15 filas por página, que abre en la página del club del usuario. A la derecha, **top 5 de goleadores y de asistidores** de la liga del usuario (se resaltan los del club propio).
- Zonas (`CareerSession.ZoneOf`, formato argentino ya del juego): tabla anual → primeros 6 **Libertadores**, siguientes 6 **Sudamericana** (`ContinentalConfig`); torneo → el líder es **campeón** (entra a la Libertadores); Nacional B → los primeros `PromotedClubs` **ascienden**; y en cualquier tabla los últimos `RelegatedClubs` de los **promedios** figuran como **descenso**.
- Goleadores/asistidores (`TopScorers`/`TopAssisters`): salen de `SeasonStats`, que se acumula con todos los partidos simulados de la liga (no solo los del usuario); filtrados por división, orden por cantidad y, a igualdad, menos partidos.
- Nota: los cupos reales a la Libertadores por título (campeón de Apertura, Clausura y Copa) se reparten al cerrar la temporada; la zona de la tabla anual es la proyección de la posición actual.
- Sin verificar en Unity (maqueta con PIL y compilación con stubs).

## D-130 — Reacciones a faltas y tarjetas, y órdenes del DT en vivo
- **Faltas** (`MatchEngine.React`): el que la comete protesta (`PlayerAction.Protest`: brazos abiertos, balanceo) y el que la recibe sufre (`Hurt`: agachado agarrándose la pierna); ambos se quedan en el lugar durante la pelota parada (`FoulReactionSeconds` 2,6 s), salvo el rival del saque si está dentro de la distancia reglamentaria (protesta caminando) y en los penales (todos salen del área). Con ventaja no hay `Hurt`.
- **Tarjetas**: el amonestado protesta más (`CardProtestSeconds` 3,4 s). El árbitro se acerca al jugador, se para a 2,2 m, **levanta el brazo con la tarjeta** (amarilla o roja, `MatchOfficials.ShowCard`, accesorio en la muñeca derecha) durante 2,4 s y vuelve a su sitio. Las poses son procedurales y provisorias; `ClipPlayer` suelta cualquier clip para estas acciones (no hay clips).
- **Órdenes del DT sin pausar**: cuatro órdenes preelegidas (Ajustes → Controles, también en la pausa; por defecto Encarar más ↑, Perder tiempo ↓, Presión tras pérdida ←, Buscar al 9 →) que se dan con la **cruceta** del mando o las teclas 3 a 6; repetir la orden activa la cancela. Con mando conectado se ve en pantalla una cruz con las cuatro órdenes (la activa en dorado). Guardadas en `GameSettings.ShoutSlots`.
- **Mando**: la cruceta ya no mueve al jugador (es de las órdenes); los stick siguen moviendo y la cruceta sigue moviendo el cursor en los menús. «Pedir desmarque» y las tácticas rápidas del D-127 quedan sin botón en el mando (nuevo valor `PadButton.None`) hasta que se les asigne uno; en teclado siguen en V, 1 y 2.
- Sin verificar en Unity. Pendiente: botones táctiles para las órdenes del DT (APK).

## D-131 — Entrenamiento (primera mejora estilo Football Manager)
Pedido del usuario: incorporar lo que falta de Football Manager (todo menos las conferencias de prensa). Hoja de ruta, en este orden: **1 entrenamiento ✅**, 2 junta/estabilidad del DT (ya existen popularidad, objetivos y despido; falta la confianza por separado y las ofertas de otros clubes), 3 informes del partido y del rival, 5 cuerpo médico y carga, 6 personalidad y relaciones, 7 agentes y negociación, 8 selección, 9 listas de ojeo, 10 asistente técnico, 11 centro de datos, 12 tácticas más finas, 13 clubes con vida propia.
- **Plan** (`TrainingPlan`, se guarda como texto en `Ops.Blobs["training"]`, sin cambiar el formato de guardado): enfoque (equilibrado, físico, técnico, ataque, defensa, recuperación) e intensidad (suave, normal, fuerte). Valores en `TrainingConfig` (`career.json`).
- **Efectos** (solo el club del usuario): la intensidad multiplica el progreso semanal (0,75 / 1 / 1,3), la recuperación física diaria (1,3 / 1 / 0,7), el riesgo semanal de lesionarse entrenando (0,2 / 0,6 / 1,5 %) y la moral (+0,4 / 0 / −0,8 por semana). El enfoque encauza el 60 % de los puntos hacia los atributos del grupo. Recuperación descansa mejor (×1,35), se lesiona la mitad y progresa menos (×0,6).
- **Individual**: hasta 3 jugadores (≤ 31 años), cada uno con un atributo; suma 0,14 puntos por semana (menos con la edad), no progresa lesionado y respeta el potencial con un margen de 2; el buzón avisa cada punto ganado y las lesiones de entrenamiento.
- **UI**: baldosa «Entrenamiento» en el menú del plantel (`CareerTrainingScreen`). Sin verificar en Unity.

## D-132 — Junta directiva, reputación del DT y ofertas de trabajo (FM 2)
- Ya existían popularidad con la directiva, objetivos, socios y los tres puntajes del vestuario (Respeto, Confianza, Manejo del club). Se agrega lo que faltaba.
- **Advertencia** (`CheckBoardWarning`): bajo `WarnPopularity` (40) la directiva avisa una sola vez (`news.board_warning`) hasta que la popularidad sube 10 puntos más.
- **Reputación del DT** (`ReviewManagerCareer`, al cerrar la temporada): suma por objetivo cumplido (+2) y por título (+4), resta por incumplido (−1) y por despido (−6). Antes no se movía nunca.
- **Ofertas de trabajo** (`JobOffers`, guardadas en `Ops.Blobs["joboffers"]`): con la popularidad ≥ 70 al cerrar la temporada, hasta 3 clubes **con más reputación** que el actual y a menos de +12 de la del DT lo quieren contratar; tras un **despido**, hasta 3 clubes a menos de +4 de su reputación (ya no es fin de la carrera: solo termina si rechaza todas o no hay ninguna).
- **Aceptar** (`AcceptJob`): cambia de club, sin despido y con popularidad 65, y reinicia lo que es del DT y no del club: socios, sponsor, tácticas, historial de fichajes y de entradas, entrenamiento, negociaciones y ojeadores; el buzón pasa a seguir al club nuevo.
- **UI**: pantalla «Ofertas de trabajo» (`CareerJobsScreen`), con baldosa en la pestaña Oficina cuando hay ofertas y, tras un despido, como pantalla de salida. Sin verificar en Unity.

## D-133 — Informes del partido y del rival (FM 3)
- **Análisis del último partido** (`MatchAnalyzer`, umbrales en `AnalysisConfig`): números (goles esperados, posesión, remates, precisión de pases, faltas) y hasta 6 comentarios por reglas, de más a menos importante: mala o buena suerte (goles esperados contra resultado), posesión estéril o contraataque, definición floja o letal, pases imprecisos, defensa sólida o superada, indisciplina, mejor y peor jugador y titulares agotados. Se guarda como texto en `Ops.Blobs["analysis"]`.
- **Mapa de calor** (`TeamReport.Heat`, 12 × 8): el motor anota cada 0,5 s dónde están los jugadores de campo, orientado hacia el arco rival. Solo existe en los partidos jugados en 3D: el simulador rápido no tiene posiciones.
- **Informe del rival** (`RivalReport`): puesto, puntos, goles por partido, últimos cinco resultados (G/E/P), tres figuras, goleador y asistidor de la temporada, línea más fuerte y más débil, bajas y consejos (explotar su línea débil, marcar al goleador, aprovechar su mala racha…).
- **UI**: botón «INFORMES» en la Central y pantalla `CareerReportScreen` con las solapas «Informe del rival» y «Último partido» (con el mapa pintado por celdas). Sin verificar en Unity.

## D-134 — Cuerpo médico y carga de partidos (FM 4)
- **Estado físico al salir a la cancha** (`PlayerMatchView.Fitness`): quien no recuperó empieza con menos resistencia (`UnfitStartStamina` 0,5 por punto que le falta) y se lesiona más durante el partido (`UnfitInjuryWeight` 3). Antes todos arrancaban llenos y el estado físico solo bajaba un poco los atributos.
- **Carga** (`UpdateLoads`, guardada en `Ops.Blobs["load"]`): minutos jugados con enfriamiento semanal (65 % se conserva). **Riesgo de lesión** (`InjuryRiskOf`): 0,5 × cansancio + 0,3 × carga sobre el umbral + 0,15 × edad (desde 30) + 0,4 si volvió antes de tiempo; niveles bajo, medio (≥ 0,3) y alto (≥ 0,55).
- **Apurar la recuperación** (`RushRecovery`): vuelve en la mitad de los días (mínimo 3 para poder apurar), una sola vez; en el primer partido que juegue puede **recaer** (35 %, menos con buen fisioterapeuta: −2 % por punto de capacidad) con 14 a 28 días de baja; la ventana se cierra al jugar o a los 30 días.
- **UI**: pantalla «Cuerpo médico» (`CareerMedicalScreen`, baldosa en el menú del plantel): físico, carga, riesgo y bajas por jugador, con los lesionados primero y el botón de apurar. Sin verificar en Unity.

## D-135 — Personalidad y relaciones (FM 5)
- Ya había seis rasgos de personalidad, jerarquía del vestuario (líderes), química entre los que juegan juntos y promesas de minutos. Se agrega lo que faltaba.
- **Relaciones** (`Relationships`, parámetros en `RelationshipConfig`): afinidad entre dos jugadores calculada de datos fijos (misma nacionalidad, edades parecidas, mismo año de llegada, misma línea, una variación personal y choques de carácter: temperamental con temperamental o ambicioso, ambicioso con líder; líder con profesional suma). No se guarda nada. **Amigos** (afinidad ≥ 0,45) encadenados forman **grupitos** de tres o más; **peleados** (≤ −0,45).
- **Efecto mensual** (`DressingMonth`): cada grupito acerca la moral de sus miembros a la del grupo (20 %); dos peleados que juegan juntos de titulares pierden 3 de moral y el buzón avisa de la pelea.
- **Mentoría** (`SetMentor`, guardada en `Ops.Blobs["mentors"]`): un veterano (≥ 27 años) acompaña a un joven (≤ 22), hasta 2 protegidos por mentor. El protegido progresa ×1,15 (×1,25 con mentor profesional o líder) y cada 26 semanas puede adoptar el rasgo del mentor (profesional o líder: 60 %; temperamental: 40 %). La pareja se cancela sola si uno deja el club.
- **UI**: pantalla «Vestuario» (`CareerDressingScreen`, baldosa del plantel): rasgo, peso, grupito y moral de cada jugador, sus amigos y peleados, y la elección del mentor. Sin verificar en Unity.

## D-136 — Agentes, precontratos y cierre de la ventana (FM 6)
- Ya existían cláusulas (recompra, venta futura, bonos por partidos, cláusula de rescisión), préstamos y ventana de pases. Se agrega lo que faltaba.
- **Representantes** (`Agents`, `AgentConfig`): cada jugador tiene uno fijo (sale de su identificador): razonable (45 %), codicioso (30 %) o leal (25 %). La comisión de una transferencia la paga el comprador aparte del monto (5 / 10 / 3 %) y entra en el control de presupuesto de la oferta; un contrato nuevo (libre o precontrato) cobra comisión en semanas de sueldo (10 / 20 / 6) más una prima de firma si es codicioso (8 semanas), y el codicioso pide +10 % de sueldo y el leal −5 %. Se paga de la caja y el buzón avisa.
- **Precontratos** (`SignPreContract`, guardados en `Ops.Blobs["precontracts"]`): hasta 3 jugadores de otros clubes con el contrato por vencer (menos de 180 días) se firman desde ya; llegan libres al cerrar la temporada (su club no los renueva) con el sueldo de hoy; la comisión se paga al firmar.
- **Día de cierre** (`IsDeadlineDay`): en los últimos 3 días de cada ventana (enero, febrero, julio) el buzón avisa y se buscan 2 veces más ofertas por los jugadores del usuario.
- **UI**: pantalla «Precontratos y agentes» (`CareerAgentsScreen`, baldosa del mercado) con el representante, la comisión y el aviso de cierre. Sin verificar en Unity.

## D-137 — Selección nacional (FM 7)
- **Fechas FIFA** (`InternationalConfig`, `CareerSession.International.cs`): cinco ventanas por temporada (marzo, junio, septiembre, octubre, noviembre) de 9 días. El primer día cada club cede a sus mejores jugadores de nacionalidad local (hasta 3, mínimo 66 de media, no los de reserva ni los lesionados): `PlayerCondition.AwayDays` > 0 los saca de `Available`, así que no entran en la alineación ni en el parte médico como disponibles.
- **Regreso**: al terminar la ventana vuelven con la forma limitada a 70 % y, los del usuario, con 6 % de lesionarse en el viaje. El buzón avisa de convocatorias, lesiones y regresos; los convocados suben 3 de moral.
- Estado guardado en `Ops.Blobs["callups"]` (más la marca de ventana `intlwindow`); formato de partida sin cambios.
- **UI**: la pantalla «Cuerpo médico» muestra «Selección N d» para los convocados. Sin verificar en Unity.

## D-138 — Lista de ojeo y objetivos de fichaje (FM 8)
- **Lista de ojeo** (`CareerSession.Shortlist.cs`, `ShortlistConfig`): hasta 25 jugadores de otros clubes o libres, cada uno con prioridad (alta, media, baja) y un precio tope opcional. Guardada en `Ops.Blobs["shortlist"]` ("jugador|prioridad|tope|situación|avisó;…"); el formato de partida no cambia.
- **Avisos** (cada lunes, `ShortlistWeek`): el buzón avisa una sola vez por cambio cuando un objetivo queda **libre**, su contrato está **por vencer** (menos de 180 días, entonces sirve el precontrato) o su **valor de mercado baja del tope**. Si el jugador llega al club del usuario o se retira, sale solo de la lista.
- **UI**: botón SEGUIR/QUITAR en el mercado (junto a OJEAR) y pantalla «Lista de ojeo» (`CareerShortlistScreen`, baldosa del mercado) para ver situación, valor y tope y cambiar prioridad y tope. Sin verificar en Unity.

## D-139 — Instrucciones tácticas más finas (FM 11)
- `TeamStyle` suma cinco instrucciones, todas neutras por defecto (un equipo sin tocarlas juega exactamente igual que antes): **ritmo** (`Tempo`, 0..1: escala el intervalo de decisión del poseedor entre ×0,65 y ×1,35, `AiConfig.TempoSpan`), **lado de ataque** (`AttackFocus`, −1 izquierda … +1 derecha, según el sentido de ataque: premia con `FocusWeight` los pases por ese lado), **contraataque** (`CounterAttack`: tras recuperar el balón, 6 s con +0,25 de juego directo), **trampa del offside** (`OffsideTrap`: la línea defensiva coordinada sube 4 m más) y **pérdida de tiempo** (`TimeWasting`, 0..1: con ventaja, los saques se demoran hasta el factor del grito «perder tiempo»).
- Código en `MatchEngine.Instructions.cs`; `Tactics.Apply` las conserva al cambiar mentalidad o presión. Parámetros en `AiConfig` (`match.json`).
- En la carrera se guardan en `Ops.Blobs["instructions"]` (formato de partida sin cambios) y `UserStyle()` las aplica. El `MatchSim` (resultado rápido) no las usa.
- **UI**: pantalla «Instrucciones» (`CareerInstructionsScreen`, baldosa del plantel). No hay botones en el partido ni en el amistoso. Sin verificar en Unity.

## D-140 — Clubes y ligas con vida propia (FM 12)
- **Traspasos entre clubes de la computadora** (`CareerSession.AiWorld.cs`, `AiWorldConfig` en `career.json`): cada lunes con la ventana abierta, hasta 2 compradores con presupuesto de fichajes (6 intentos) buscan a un jugador de otro club de la computadora cuya media esté entre −2 y +8 del nivel de su plantel (promedio de sus 14 mejores), de hasta 33 años, sano, con contrato y sin cesión, y que su valor por 1,25 entre en el presupuesto. Se respeta el plantel mínimo del vendedor (22), los arqueros mínimos, el máximo del comprador (32) y el cupo de extranjeros. Se paga entre 0,95 y 1,25 veces el valor de mercado con `Transfer()` (la plata cambia de manos, no se crea) y el jugador firma 3–4 años con al menos su sueldo anterior. Nunca interviene el club del usuario.
- **Avisos**: el buzón informa los traspasos de jugadores de media ≥ 72 y avisa si un objetivo de la lista de ojeo fue fichado por otro club (`news.target_sold`; sale de la lista).
- **Técnicos**: el primer lunes de cada mes, un técnico de la computadora cuyo equipo sumó 0,7 puntos por partido o menos en los últimos 6 (con 6 jugados) es despedido con 35 % de probabilidad (máximo 2 por mes en toda la liga). Lo reemplaza el mejor técnico libre o uno nuevo con capacidad parecida (±2); el buzón avisa. Como el bono del técnico ya afectaba a los planteles de la IA (`ApplyAiManager`), los cambios se notan en el juego.
- Sin cambios en el formato de partida ni en la capa Unity.

## D-141 — Asistente técnico con consejos (FM 9)
- `CareerSession.AssistantAdvice()` (`CareerSession.Assistant.cs`, `AssistantConfig`) devuelve hasta 6 consejos ordenados por importancia, reutilizando `Insight` (clave `assistant.*` + datos): arqueros o líneas cortas entre los disponibles, titulares con riesgo alto de lesión, figuras (los 14 mejores) descontentas, lesionadas o con el contrato por vencer, juveniles de la reserva que ya rinden como el plantel, sueldos al 95 % del presupuesto y la línea débil del próximo rival. Si no hay nada, dice que todo está en orden.
- Solo aconseja, no decide ni cambia nada; no guarda estado ni toca el formato de partida. No depende de un asistente contratado (el club no tiene ese puesto): los umbrales están en `career.json`.
- **UI**: pantalla «Asistente técnico» (`CareerAssistantScreen`, baldosa del plantel). Sin verificar en Unity.

## D-142 — Centro de datos (FM 10) — la pantalla la reemplaza D-325
- `SeasonSummary()` y `SquadSeasonStats(sort)` (`CareerSession.DataCenter.cs`) calculan, sin guardar estado nuevo, el resumen de la temporada del usuario (partidos, goles, puntos y puntos por partido, local y visitante, vallas invictas, partidos sin marcar, rachas, mayor victoria, peor derrota y últimos 10 resultados; todas las competiciones de la temporada) y la tabla de jugadores con partidos, goles, asistencias y nota media, ordenable por nota, goles, asistencias o partidos.
- **UI**: pantalla «Centro de datos» (`CareerDataCenterScreen`, baldosa del plantel). Como el menú del plantel pasó a 11 baldosas (instrucciones, asistente y datos), `CareerTileMenu` admite 12 y las baldosas bajan de 290 a 236 de alto para que entren 3 filas. **No se vio en Unity**: si algún texto de baldosa no entra, hay que ajustar `TileHeight`.

## D-143 — Rivalidades y clásicos en la carrera (N3)
- Las rivalidades ya existían en los datos (nivel rivalidad / derbi / clásico) y movían la asistencia, las faltas del motor y la popularidad en los clásicos. Se agrega lo que faltaba (`CareerSession.Derbies.cs`, `DerbyConfig` en `career.json`):
  - **Ánimo**: los jugadores que participaron ganan (+2 / +3 / +5) o pierden (−2 / −4 / −6) moral según el nivel; la popularidad del DT suma o resta un extra (0,5 a 1,5).
  - **Buzón**: aviso 7 días antes del partido (una sola vez) y una noticia con el resultado (ganado, empatado o perdido).
  - **Historial** contra cada rival (G-E-P, goles), guardado en `Ops.Blobs["h2h"]` (formato de partida sin cambios): `HeadToHeadWith` y `UserRivalries`.
  - **Asistente**: consejo «se viene el clásico» con el historial.
- No hay pantalla nueva: el historial se puede leer por la API, pero todavía no se muestra en Unity.

## D-144 — Objetivos de temporada: revisión de mitad de año (N2)
- Los objetivos de la directiva (éxito nacional y continental, juveniles, finanzas, marca), su pantalla y el premio en presupuesto de fichajes al cerrar la temporada **ya existían**. Se agrega lo que faltaba: avisar a tiempo (`CareerSession.Checkpoint.cs`, `CheckpointConfig`).
- **Revisión del 1 de julio** (una vez por temporada): el buzón informa cuántos objetivos están cumplidos hoy y cuántos en riesgo (avance menor a 60 %), y avisa uno por uno de los críticos o importantes en riesgo; cada objetivo crítico en riesgo resta 2 de popularidad.
- El **asistente** suma un consejo con el objetivo importante más flojo. `ObjectiveChecks()` queda disponible para mostrarlo en Unity (aún sin pantalla propia).

## D-145 — Prensa y rumores (N1)
- **Sin conferencias de prensa** (el usuario las descartó): la prensa es un flujo de titulares en el buzón (`CareerSession.Press.cs`, `PressConfig`), hasta 2 por lunes, que no se repiten en 6 semanas (`Ops.Blobs["press"]`, sin cambiar el formato de partida).
- **Titulares**: racha de 4 victorias (elogio, +0,7 de popularidad), 6 partidos sin perder (+0,35), 3 derrotas seguidas (crítica, −0,8), puntero (+0,7) o zona de descenso (−0,8; desde 6 partidos jugados), una figura con moral menor a 30 que habla con la prensa (−0,4 de popularidad y −1 de moral del jugador), rumor de que otro club sigue a una de las 5 figuras de hasta 31 años (35 % semanal; su moral sube 1) y rumor que te vincula con un objetivo prioritario de la lista de ojeo (35 %).
- Las noticias son del tema «Directiva y socios» (se pueden apagar desde Notificaciones). Los rumores son solo ambiente: no generan ofertas reales.
- `TeamSeasonSummary` suma la racha de derrotas (`LossStreak`).

## D-146 · Revisión con agentes de FM1–FM12, N1–N3 y jugabilidad

Cuatro revisores (motor, núcleo de carrera, capa Unity, datos/pruebas) leyeron lo reciente. Corregido tras verificar cada hallazgo:
- **Motor:** el poseedor ya no se paraliza si no quedan opciones tras el tiempo en el área (retiene); el pase «a ras» no se convierte en globo; el mapa de calor tolera `HeatSampleTicks` ≤ 0; la orden de carrera se reinicia en cada saque inicial; la ventaja se cancela si el beneficiado ya tiró a puerta.
- **Carrera:** la IA ya no ficha a un jugador con precontrato del usuario; un blob guardado dañado no impide cargar la partida (cada restauración es tolerante); al aceptar otro club se descartan h2h, análisis, prensa y aviso de clásico; la carga médica de un recién llegado no se infla; los convocados no sufren lesión de entrenamiento y no se pisa una baja previa al volver.
- **Unity (sin ejecutar):** noticias con argumentos numéricos ya no se muestran como nombres; teclas de la pantalla Controles ya no se superponen (15 filas por columna); la pausa en vivo muestra las 22 opciones; INFORMES ya no tapa la barra de progreso; `UsesDpad` no cuenta «sin asignar»; protección de nombres de una palabra; mensaje de lista de ojeo llena; errata en `news.deadline_day`.
- **Pendiente (anotado):** pestaña «Último partido» de Informes (comentarios sobre el mapa de calor), selección por índice en Ojeo/Médico, choque de teclas por defecto con teclas guardadas, números mágicos de Reports/Medical/Press, pruebas débiles señaladas por el revisor, documentación general (ARCHITECTURE/ROADMAP/BALANCE) y la regla de pase atrás al arquero.

## D-147 · Números mágicos de informes, médico y prensa a `career.json`

Los umbrales del informe del rival y del análisis (`AnalysisConfig`: forma, línea débil, goleador, bajas, pases mínimos, nota baja, agotados), la edad de riesgo de lesión (`MedicalConfig.AgeRiskFrom/AgeRiskSpan`) y las fracciones de la prensa (`PressConfig.UnbeatenPraiseShare/LeakCriticismShare/LeakMoraleHit`) pasaron del código a datos, con los mismos valores. Sin cambio de comportamiento. Quedan fuera las prioridades del asistente y las constantes de hash (identificadores internos, no balance).

## D-148 · Pendientes de la capa Unity tras la revisión

- **Informes → «Último partido»:** los comentarios pasan a la columna izquierda, bajo los datos, y el mapa de calor queda solo a la derecha; en la solapa del rival los datos se angostan para no pisar los consejos.
- **Ojeo y Médico:** la selección sigue al jugador (por id) cuando la lista se reordena (prioridad, apurar recuperación).
- **Teclas:** al cargar, si una tecla por defecto de una acción nueva choca con una ya guardada, la acción nueva pasa a una tecla libre (F1–F8) o queda sin asignar; nunca dos acciones con la misma tecla.
- Sin ejecutar en Unity: solo compilado contra stubs.

## D-149 · Pruebas más estrictas y documentación al día

Pruebas reforzadas tras la revisión: la persistencia de convocados y de la lista de ojeo ahora guarda, borra y recarga de verdad (ganchos `TestSavePending/TestLoadPending`); el riesgo médico, el pago al agente, el objetivo crítico y la lista de ojeo tras ventas afirman un resultado concreto (se quitaron tautologías y un `Assert.Pass` que dependía de la semilla). Hallazgo real: el tiro colocado desde el borde acierta menos a puerta que el normal (25 frente a 34 de 120), así que la prueba dejó de afirmar lo contrario y exige conservar al menos el 60 %. `CLAUDE.md`, `ARCHITECTURE.md`, `ROADMAP.md` y `BALANCE.md` reflejan la capa Football Manager.

## D-150 · Regla del pase atrás

El arquero ya no toma con las manos un balón que un compañero de campo le pasó con el pie (incluye saques de banda): lo recibe y lo juega con los pies (`MatchPlayer.FeetOnly`, `KeeperHolding` falso), como un jugador de campo, hasta que lo patea. Se activa con `Rules.BackpassRule` (por defecto sí). Cualquier otro toque del balón, un tiro, un despeje o una atajada normal no cuentan como pase atrás. Se eligió «jugar con los pies» y no tiro libre indirecto para no castigar a la IA ni al jugador por un gesto que el motor no distingue; el efecto es el mismo: pierde la ventaja de tomarlo con las manos y queda expuesto a la presión. Medido con 200 partidos: 2,35 goles con la regla y 2,42 sin ella (mismo ruido). La prueba `OwnerTurningTests` pasó a tolerar 0,03 (2 vueltas en ~100 posesiones ya daban 0,02). Pendiente en Unity: la animación del arquero ya muestra el control con el pie solo si `KeeperHolding` es falso; no se probó en Unity.

## D-151 · Jugadores iguales en todas las partidas

**Problema (reporte del usuario):** al empezar una temporada nueva las medias, las edades y a veces los apellidos cambiaban entre actualizaciones. Causas halladas: (1) los atributos de cada jugador se sorteaban con el azar de la partida (±5 por atributo), así que la media mostrada se movía respecto de la del archivo; (2) los 349 jugadores de los 16 clubes grandes **no tienen edad en `argentina.json`** y se sorteaba una distinta en cada partida; (3) la reserva inicial de juveniles (nombres ficticios) también salía de la semilla de la partida.
**Cambio:** la carrera usa el mismo generador por nombre que los amistosos (`PlayerCards.RandomFor`), corrige los atributos para que la **media mostrada coincida exactamente con `Rating` del archivo** (`RosterFactory.FillAttributesExact`), la edad y el día de nacimiento sin dato salen de un hash del nombre (`PlayerCards.AgeOf`) y la reserva inicial se genera con una semilla propia de cada club. Prueba `CareerPlayerDataTests`: dos partidas con semillas distintas dan los mismos jugadores (edad, media y atributos).
**Lo que NO resuelve:** la estabilidad no vuelve real el dato. Las medias son una estimación nuestra (D-12), 349 edades son estimadas y los juveniles son ficticios. Para datos reales hay que cargarlos en `argentina.json` (`Rating`, `Age`) desde una fuente verificable.

## D-152 · Planteles reales de Boca, River, Racing, Independiente y San Lorenzo (hojas del usuario)

El usuario pasó una hoja de cálculo con los planteles 2026 de cinco clubes (dorsal, nacionalidad, puesto general, nombre y **edad**). Se cargaron en `argentina.json` con un script de fusión: los jugadores que ya estaban conservan su `Rating` y su puesto fino y reciben la edad, el dorsal y la nacionalidad de la hoja; los nuevos entran con **media provisional** (cuarto inferior del plantel) y puesto genérico (lista en `Data/teams/PENDIENTES_MEDIAS.md`); los que ya no figuran se quitaron; los marcados «Descartado / Sin ficha» no se cargaron. Los sufijos «Canterano», «Lesionado», «Capitán» y «Cesión» se descartaron del nombre. Los apellidos repetidos dentro de un club llevan `ShortName` («K. Giménez»).
**Consecuencias:** Boca (48), San Lorenzo (47) e Independiente (36) tienen planteles largos que incluyen juveniles; los clubes de la computadora arrancan sobre el tope de 32 y bajan al cerrar la temporada, y `PromoteAiYouth` no sube juveniles a un plantel lleno. Boca tiene 11 extranjeros, por encima del cupo de 6: no se puede fichar otro hasta vender, sin penalizar el estado actual. Pruebas ajustadas (cupo, tamaño de plantel, edad máxima de la ficha, sorteo del clásico de Boca). Quedan 11 clubes grandes sin edad real.

## D-153 · Césped con vida y reserva para los no convocados

**Césped (pedido del usuario: «parece un piso verde»; luego «que se vea vivo, real»):** el campo del partido usa una **textura procedural** (`PitchTexture`, 1536 px de ancho, generada una vez y reutilizada) en una sola malla con un material sin iluminación: franjas de corte claras y oscuras con borde suave, manchones de sol y sombra, moteado, veta fina del pasto en el sentido del corte y zonas gastadas con borde irregular frente a los arcos, en los puntos penales y en el medio. El primer intento (rectángulos planos de color) se descartó porque se veía como camuflaje. Colores, intensidades, tamaño y semilla en `view_tuning.json` (sección `Pitch`); el ruido es determinista (sin `Random`). El clima oscurece la textura con el color del material. La cancha cerrada 3 contra 3 queda lisa. **Sin probar en Unity:** compila contra stubs y el generador se ejecutó fuera de Unity para ver su resultado, pero falta verlo en pantalla (sobre todo el `_BaseMap` del material base, que si no existe deja el verde liso) y medir memoria y tiempo de generación en el A13.
**Reserva (pedido del usuario):** los jugadores de primera que no fueron convocados (menos de `ReserveIdleMinutesBelow` = 20 min en la semana, sanos y en el club; incluye suplentes que no entraron) juegan el partido semanal de la reserva, hasta `ReserveFirstTeamMax` = 8 por club, los de más media primero. Efecto: suman partido y nota en `ReserveStats` (la forma se mueve), 90 min de desarrollo, +2 de moral y gastan un poco de estado físico (`ReserveFirstTeamFitnessCost`). Si la reserva no juega esa semana, no hay efecto. Rige para todos los clubes, no solo el del usuario. Sin cambio en el formato de guardado.
**Límite:** no se distingue «convocado que no entró» de «no convocado»: ambos cuentan como sin minutos. Si se quiere, hay que guardar la lista de convocados de cada partido.

## D-154 · Estadio más vivo: cielo, resplandor de focos y luz sobre el césped

**Pedido del usuario:** revisar el estadio y hacerlo más vivo y real. **Revisión:** la geometría ya era rica (gradas, techos, torres, pantallas, público animado, banderas, carteles), pero todo era de colores planos, el fondo era un negro liso, los reflectores eran cajas sin brillo y el césped no recibía sombra de las tribunas.
**Cambios (todos baratos para el A13 y con valores en `view_tuning.json`, sección `Stadium` y `Pitch`):** (1) el fondo de la cámara es un cielo según el clima (sol, nublado, lluvia, noche); (2) cada reflector tiene un resplandor (cuadrado con textura radial, `GlowTexture`, material `Sprites/Default`) más fuerte con mal clima o de noche; (3) la textura del césped se oscurece hacia el borde (sombra de las tribunas) y gana algo de luz bajo los cuatro focos. **Sin probar en Unity**: compila contra stubs; el cielo y el resplandor no tienen vista previa. Lo que más falta para un aspecto «real» (texturas de cemento y asientos, iluminación y sombras reales, postprocesado, entorno) necesita decisiones y assets del usuario; ver la respuesta de esa sesión.

## D-155 · Estadio estilo maqueta: asientos por sector, cubiertas con faja y fachada con nervaduras

**Pedido del usuario** (con capturas de maquetas de estadios como referencia): acercar el estadio a ese aspecto, enfocado en la versión de Windows. **Qué dan realismo en las referencias:** tribunas con asientos de color por sector, cubiertas con estructura y borde de color, fachada con relieve y focos.
**Cambios (en `MatchView`):** (1) cada escalón lleva franjas de asientos de los colores del club local por sector entre pasillos (alternadas por sector y por piso, algo apagadas), con hueco de apoyapiés; (2) las cubiertas llevan una faja con el color del club en el borde; (3) **solo en calidad ALTA** (Ajustes → calidad, pensada para Windows): cabios (vigas) bajo la cubierta y nervaduras verticales en la cara exterior del muro del fondo. Todo son cajas fijas que se agrupan por color (unas pocas llamadas de dibujo más; el costo es de memoria de mallas, no de GPU). **Sin probar en Unity** (compila contra stubs, sin vista previa): hay que mirarlo y ajustar `SeatTone`, el ancho de los sectores y la altura de las nervaduras. No se hizo la tribuna curva (bowl) de las maquetas: pide rehacer la geometría de las gradas y queda para decidir.

## D-156 · Tribuna curva: esquinas redondeadas que cierran el estadio

**Pedido del usuario (con el ok):** la tribuna curva de las maquetas. **Equipo de destino:** el notebook con Intel HD 4000, así que no se agrega iluminación real ni sombras; todo es geometría fija agrupada por color.
**Diseño:** las tribunas rectas (lateral y cabeceras) ahora sobresalen solo `CornerInset` (2 m) de las esquinas del campo (antes 30 y 20 m en total) y cada esquina se cierra con arcos concéntricos de radio «desplazamiento de la fila − CornerInset», centrados en la punta de las rectas, así la curva empalma con ellas sin huecos (comprobado en planta: error de empalme 0). Cada arco se arma con piezas rectas de hasta `CurveSegment` (2,2 m) giradas según la tangente (`ForCorner`). Las esquinas llevan escalones, asientos por sector con pasillos, muro, fajas de piso, baranda, cubierta (faja, columnas, luces) y, en calidad ALTA, cabios y nervaduras; el público se coloca en filas en arco (`CrowdArc`) con el estilo de la cabecera vecina. Las esquinas de este lado del campo van con la tribuna cercana (solo visibles en las presentaciones).
**Compensación:** al acortarse las rectas el público de los laterales baja unos cientos de figuras y las esquinas aportan unas 600; el total queda parecido o algo menor. Los escalones que no llegan a curvar (desplazamiento ≤ `CornerInset`) quedan rectos.
**Interruptor:** `Stadium.CurvedStands` en `view_tuning.json` (falso = las tribunas rectas de antes). **Sin probar en Unity:** compila contra stubs. Posibles ajustes al verlo: `CornerInset`, `CurveSegment` (más chico = más suave y más cajas), las banderas y la hinchada de las rectas (se acortaron) y las vallas de las esquinas.

## D-157 — Ronda 1 de revisión con 5 agentes (motor, carrera, estadio, interfaz, pruebas)

**Pedido del usuario:** que los agentes revisen todo el juego y se corrija hasta que no queden fallos importantes. Cinco revisores leyeron el código por áreas; se corrigió lo verificado.

- **Motor:** un expulsado con un cambio pedido ya no «revive» (el cambio se cancela y el suplente vuelve al banco); el arquero del usuario no puede retener el balón más de `HumanKeeperMaxHold` (6 s, reglamento) — antes podía congelar el partido; en el 3 vs 3 sin arquero el primer jugador ya no queda excluido de perseguir la pelota (`FirstOutfield`); los intervalos de lesiones y cambios de la IA usan el minuto jugado (no retroceden al empezar el segundo tiempo), los umbrales siguen en el minuto del reloj.
- **Carrera:** el potencial de los jugadores del archivo real va en la escala del crecimiento (`Overall` + 2 por año hasta los 24, en `CareerConfig`): antes 131 de 203 jóvenes arrancaban «en su techo» y nunca crecían. Efecto: los jóvenes con proyección valen algo más en el mercado. Un jugador con retiro anunciado no firma precontrato (y si se retira, no llega); los técnicos retirados solo se quedan en su club si el puesto está libre (antes los clubes acumulaban DT y sueldos); no se pueden pedir prestados juveniles de la reserva ajena, ni «subir» o renovar a un cedido; transferidos, cedidos y liberados pierden la marca de reserva; el próximo id de juvenil se guarda con la partida (guardar/cargar ya no cambia los juveniles futuros); un guardado dañado en ofertas/ojeadores/ceremonias ya no impide cargar; al cambiar de club se limpian los transferibles del club anterior y los seguidos que pasan a ser propios.
- **Datos:** quitados tres jugadores cargados en dos clubes (se mantuvo la versión de la planilla del usuario); prueba nueva que lo vigila, con lista de homónimos conocidos. Tigre quedó sin lateral izquierdo: la prueba exige al menos un lateral.
- **Estadio:** la última franja de asientos ya no queda fuera de la tribuna; la cancha cerrada vuelve a tener esquinas cerradas; las esquinas cercanas tienen en cuenta el hueco de los bancos (y las cabeceras se alargan de ese lado); los carteles LED de las cabeceras ya no quedan enterrados en el primer escalón; rincón interior de cada esquina tapado; sin ranuras en la cubierta curva; si el shader de reserva no admite textura, el césped queda verde liso (antes podía salir blanco en placas como la HD 4000); textura del césped con filtrado trilineal y 1024 px en calidad BAJA; fuga de un material por partido.
- **Interfaz:** atrás/Esc/○ dentro de la carrera vuelve a la central (antes salía de la carrera); en el menú principal hay que pulsarlo dos veces para salir; el ✕ con el que se toca JUGAR o REANUDAR ya no dispara un pase al soltarlo; el primer ✕ que hace aparecer el cursor del mando no toca a ciegas; en la pausa, atrás dentro de un submenú vuelve a la pausa; la guía de controles se abre con su botón (antes tapaba cinco ajustes que se cambiaban a ciegas); la pantalla de teclas ya no tiene filas debajo de las ayudas.

**Pendiente para la ronda 2:** textos fijos en código (teclas, ayuda de controles, panel táctico) a es/en; atajadas del arquero (~19 % de los tiros al arco) contra el objetivo de BALANCE.md; arquero nunca expulsado; detalles de prórroga y MatchSim; vallas cruzadas en las esquinas; clima sobre tribunas; números fijos en `Transfers`/`VisiblePotential`. **Sin probar en Unity:** la capa Unity compila contra stubs.

## D-158 — Ronda 2 de revisión: textos a es/en, vallas y atajadas

- **Textos:** las etiquetas de teclas y acciones, la guía de controles, los mensajes del panel de táctica (cambios, córners, tiros libres, marca) y varios avisos pasan a `ui.es.json`/`ui.en.json` (claves `key.*`, `tac.*`, `controls.help`, `team.*`). Cumple la regla de CLAUDE.md de no incrustar textos.
- **Vallas:** con tribunas curvas las vallas rectas terminan en la esquina del campo y ya no se cruzan.
- **Atajadas (decisión, sin cambio):** el simulador da ~0,27 paradas por equipo (≈18 % de los tiros al arco); BALANCE.md aspira a más. Se probó subir `ShotEagerness` y `KeeperSaveBase`: los tiros casi no suben y los goles bajan de 2,5 (fuera del rango 2,5–2,9). Subir las paradas exige más remates, es decir, reequilibrar la posesión, y eso se decide jugando en Unity. El arquero tampoco se expulsa (no hay quién ocupe el arco).
- **Docs:** conteo de pruebas actualizado (755).

## D-159 — Tema «Mosaico de colores» y cinco ranuras de Modo Carrera

- **Tema (el usuario eligió la opción D de cinco propuestas):** se abandona el verde monótono. Fondos y paneles en gris oscuro neutro, texto blanco, acento global azul y un color propio por modo (`UiTheme.Mosaic`: amistoso verde, potrero azul, carrera naranja, torneo rosa, ajustes violeta, benchmark cian, galería amarillo). Las baldosas del menú principal llevan una cinta de su color y se rellenan entera al elegirlas; las del menú de carrera y la pestaña activa de la barra usan el color de su sección. Los colores con significado (verde bueno, rojo peligro, ámbar aviso, dorado) no cambian. Solo hay colores en datos de interfaz: la cancha y los modelos 3D no se tocan. No se pudo ver en Unity; las maquetas eran renders de PIL.
- **Ranuras:** el Modo Carrera tiene hasta 5 partidas independientes (`carrera_1.potrero` … `carrera_5.potrero`, con sus respaldos rotativos). Al entrar se ve la lista: una ranura libre ofrece «Nueva carrera» (sigue la creación del DT y la elección de club), una ocupada muestra club, DT, temporada y fecha y ofrece «Continuar» y «Borrar» (el borrado pide un segundo toque). Una carrera nueva nunca pisa una existente. Si el DT es despedido sin ofertas, solo se borra la ranura en juego. La carrera única de versiones anteriores (`carrera.potrero`) pasa sola a la ranura 1 si está libre. El Torneo conserva su archivo propio.
- **Núcleo:** `CareerSlots` (rutas, migración, resumen sin cargar la partida, primera ranura libre, borrado) con 6 pruebas; un archivo dañado se informa como tal y se puede borrar.

## D-160 — Planteles y equipos nuevos desde un Excel (.xlsx)

- **Pedido del usuario:** poder actualizar los planteles cuando quiera subiendo un Excel (uso en PC) y poder sumar equipos nuevos, por ejemplo los de Libertadores y Sudamericana.
- **Libro:** tres hojas, `Equipos` (nombre, sigla, estilo, formación, colores de camiseta), `Jugadores` (equipo, nombre, dorsal, posición, media, nacionalidad, edad, nombre corto) y `Libres`. Las columnas se reconocen por su título (sin importar mayúsculas, tildes ni orden). Lector y escritor de `.xlsx` propios (`XlsxFile`, un zip con XML: sin librerías ni licencias).
- **Reglas:** un equipo con filas en `Jugadores` reemplaza todo su plantel; los equipos que no aparecen quedan como están; un nombre que no existe en la base es un equipo nuevo (necesita al menos 11 jugadores y un portero). Cada fila inválida se rechaza con su número y motivo sin tocar el resto; un plantel que no se puede jugar se descarta y queda el anterior. La hoja `Libres` reemplaza la lista de libres solo si está presente.
- **Dónde:** en Ajustes → «Plantillas (Excel)». En la PC el archivo está en `Documentos\POTRERO\planteles.xlsx`; el modelo anterior queda como `planteles_anterior.xlsx`. Lo importado se guarda completo como `planteles_activo.xlsx` en la carpeta de datos del juego y se aplica sobre los equipos de fábrica al arrancar (por eso los cambios se ven al reiniciar, y «Restaurar originales» solo borra ese archivo).
- **Equipos nuevos:** se insertan antes de los exclusivos de Fútbol vintage (la lista clásica sigue siendo prefijo de la completa) y entran a la liga como clubes de la categoría baja. Pruebas: temporada completa con +1 y +2 clubes, en la liga clásica y en vintage. Las carreras ya guardadas conservan sus planteles.
- **Pendiente (etapa 2):** que los rivales de Libertadores/Sudamericana usen planteles reales importados en vez de equipos genéricos de relleno; exige guardar esos equipos en la partida de carrera.
- **Sin probar en Unity:** la pantalla nueva compila contra los stubs; el núcleo (lectura, validación, fusión, ida y vuelta con `argentina.json`) sí tiene pruebas.

## D-161 — Ligas de los equipos nuevos: columnas Liga y Copa, rivales reales en las copas

- **Pedido del usuario:** los equipos nuevos del Excel deben poder pertenecer a una liga y jugar solo en ella. Elegido entre tres alcances: columnas de liga con copas de planteles reales (se descartaron «solo categoría argentina» y «ligas jugables completas», que cambian calendario, guardados y copas).
- **Hoja `Equipos`:** dos columnas nuevas. `Liga`: vacío o «Argentina» = liga argentina (Nacional B por defecto, como hasta ahora); cualquier otro nombre (Brasil, Uruguay…) = club de otra liga. `Copa`: `Libertadores` o `Sudamericana` (solo para clubes de otras ligas; un club argentino clasifica por la tabla).
- **Qué hace un club de otra liga:** no entra a la liga argentina (ni a la clásica, ni a vintage, ni al Torneo); aparece en los amistosos (y en el menú) y, si tiene `Copa`, es rival real de esa copa con su plantel y sus colores, en lugar del equipo genérico de relleno del mismo nombre. No se puede dirigir un club de otra liga (decisión del usuario al elegir el alcance).
- **Reglas de validación:** un club argentino existente no puede pasar a otra liga (ni al revés); copa desconocida o puesta a un club argentino se ignora con aviso; cada caso se informa en pantalla.
- **Datos y guardados:** `TeamDefinition.League`/`Cup` (opcionales: los archivos anteriores siguen válidos). Los clubes de otras ligas van al final de la lista completa, de modo que los clásicos y vintage conservan su índice. La partida no guarda los planteles de otras ligas: al cargarla se vuelven a dar desde los equipos importados (`CareerSession.SetForeignTeams`); las copas ya sorteadas conservan sus participantes, y desde la temporada siguiente se usan los planteles importados vigentes.
- **Pruebas:** columnas Liga/Copa y su ida y vuelta por Excel, rechazo de cambios inválidos, la liga argentina sin clubes de otras ligas (temporada completa), el club real presente una sola vez en su copa y partido armado con sus propios jugadores. Pantallas Unity sin ejecutar.

## D-162 — Desgaste por partido en la carrera y entrenamiento individual desde una lista

**Contexto.** El usuario pidió que cada partido de la carrera desgaste a los titulares, que la energía se recupere por completo en cerca de una semana y que, jugando cada 3 días, haya jugadores cansados. También pidió asignar entrenamientos individuales desde una lista en vez de uno por uno.

**Decisión.**
- `ReportApplier.Apply`: el estado físico tras el partido es `min(previo, StaminaLeft) − MatchWearPer90 × minutos/90` (nuevo `ManagementConfig.MatchWearPer90 = 0.12`). La recuperación diaria baja de 0,12 a 0,10 (`FitnessRecoveryPerDay`). Con un partido por semana llega descansado al siguiente; cada 3 días se acumula cansancio (prueba `MatchWear_FullyRecoversInAboutAWeek...`). Aplica a todos los clubes por igual. Afecta a los atributos efectivos con `FitnessPenalty` y al riesgo de lesión, como antes.
- Entrenamiento individual: `SetIndividualTrainingMany`, `SuggestIndividualTraining`, `ClearAllIndividualTraining` e `IndividualSlots`; los lugares suben de 3 a 5 (`TrainingConfig.IndividualSlots`). La pantalla muestra una lista paginada de candidatos (se toca al jugador para sumarlo o quitarlo y su atributo para cambiarlo), con «Sugerir» y «Quitar todos».
- La prueba `Market_ReleaseClause...` dependía del azar (finanzas rivales y cupo de extranjeros): ahora fija presupuestos rivales altos y prueba cada oferta que llega.

**Pendiente de validar por el usuario:** que el ritmo de cansancio se sienta bien; ajustar `MatchWearPer90` y `FitnessRecoveryPerDay` en `Data/balance/management.json`. Pantalla Unity sin ejecutar.

## D-163 — Jugabilidad: movimiento más ágil, recepción suave, saques con gesto sincronizado y PASE en saques

**Contexto.** El usuario reportó (tras probar): movimientos pesados, recepción de pases poco natural, animaciones de córner/banda/arco que terminan antes de que salga el balón, y que en saques de banda y de arco el botón PASE no servía (solo TIRO, y se perdía el balón).

**Decisión.**
- Movimiento (`PlayerConfig`): aceleración 3,8–7,4 → 4,8–8,6 m/s², frenado 8 → 10, giro 8,5 → 10 rad/s, penalización de giro 0,09 → 0,07, velocidad con el cuerpo desalineado 0,2 → 0,35, giro quieto 0,5 → 0,7. Medido con `HeadlessSim` (600 partidos, semilla 2): goles 2,51 → ~2,35, pases completados 87 %; queda al borde del rango 2,4–2,9, vigilar.
- Recepción: el balón ya no salta al pie; baja y se acomoda delante del jugador en `ReceptionSettleSeconds = 0,16`.
- Saques con gesto: banda, arco, córner y tiro libre usan el mismo armado y el balón sale cuando el gesto conecta. Tiempos medidos sobre `clips.bytes`: banda 0,42 s (`throw`), patada de arquero 0,73 s (`keeper_kick`), pie 0,33 s (`kick`). Antes, el córner y el tiro libre soltaban el balón en el primer cuadro del gesto, y el saque de arco de un jugador de campo esperaba 0,7 s con un clip de 0,37 s.
- PASE en saques: la asistencia buscaba compañero en un cono estrecho y, sin candidato, pateaba a ciegas. Ahora usa un cono mínimo de 60° (`RestartPassAngleDeg`), el saque de arco alcanza 45 m (`GoalKickPassDistance`) y, si no hay nadie en esa dirección, elige el mejor compañero de todos.

**Pendiente de validar por el usuario:** que el movimiento y la recepción se sientan bien (los números salen de la simulación, no del control táctil) y que no queden desfases en las animaciones; los tiempos se ajustan en `Data/balance/match.json`. La parte de Unity no se ejecutó.

## D-164 — «Pase que no hice»: la pelota ya no se escapa sola a quien maneja la persona

**Contexto.** El usuario volvió a ver que, con mucho tiempo la pelota, el jugador «hace un pase» sin que lo pida. Pidió simular 1000 partidos y corregir errores.

**Hallazgo.** Prueba nueva `PhantomPassTests`: la persona solo mueve el joystick (ningún botón) durante partidos completos. En 100 partidos hubo ~3,9 patadas por partido de un jugador controlado que no las pidió: eran los **malos toques** (`HeavyTouchRate`) con un rival a menos de 4 m, que lanzan la pelota hacia delante y se ven como un pase (D-54 los había reducido, no eliminado). Ningún otro camino patea solo en juego abierto.

**Decisión.** `HumanHeavyTouchScale` pasa de 0,5 a 0: al jugador que controla la persona no se le escapa la pelota sola; las pérdidas siguen viniendo de entradas rivales y regates fallidos. Resultado: 0 patadas fantasma en 1000 partidos. Quedan, por reglamento y a propósito: el arquero del usuario suelta el balón a los 6 s (`HumanKeeperMaxHold`) y un saque que la persona no ejecuta en 8 s lo hace la IA.

**Simulación de 1000 partidos (semilla 7, `HeadlessSim`):** 0 excepciones, 0 partidos sin terminar, 0 estados inválidos (NaN o fuera del campo). Como el movimiento más ágil (D-163) había bajado los goles a 2,30, se subió `ShotEagerness` de 8 a 10: ~2,36 goles, pases completados 87 %.

## D-165 — Simular temporadas desde el calendario

**Contexto.** El usuario pidió poder simular temporadas completas, o hasta donde él defina, entrando al calendario del Modo Carrera.

**Decisión.** `CareerSession.Simulate(goal, amount, date)` (núcleo, `CareerSession.Simulation.cs`) repite `AdvanceDay()` y simula los partidos del usuario con `SimulateUserMatch()`. Cuatro objetivos: hasta una fecha (de 7 en 7 días; si ese día hay partido queda sin jugar para jugarlo en 3D), una cantidad de partidos, fin de la temporada en curso, o N temporadas seguidas. Devuelve un `SimulationSummary` (días, partidos, G/E/P, temporadas cerradas, motivo de parada). Se frena sola cuando el usuario debe decidir: evento inesperado, despido o elección de sponsor de la temporada nueva (la elección no se automatiza); más un tope de días de seguridad. En Unity, el botón SIMULAR del calendario abre un panel modal (modos, cantidad con +/-, resultado) y al terminar guarda la partida (autoguardado). 4 pruebas nuevas (792 en total).

**Sin ejecutar:** el panel de Unity solo se compiló contra stubs; falta probarlo en el editor/teléfono.

## D-166 — Perfil gráfico «PC» y pelo/barba modelados sobre la cabeza real (7/12)

**Contexto.** El usuario va a enfocarse en la versión de PC (notebook con Intel HD 4000) y pidió mejores gráficos, con los jugadores lo más humanos posible: «siguen siendo piezas geométricas ensambladas». La vista previa de D-114 lo confirmaba: la cabeza de MakeHuman era aceptable, pero el pelo eran bloques y la barba, tablas.

**Decisión 1 — perfil «PC» (calidad 3, solo ordenador).** `GraphicsQuality.PcLevel`: como ALTA (100 %, MSAA 4x) más filtrado anisotrópico 16x, las **cabezas reales siempre activas** (aunque la opción «Cabezas reales» esté apagada) y el jugador con el detalle completo (LOD 0) hasta `PcDetailScale` = 2 veces más lejos (48 m). El resto del juego lo trata como ALTA (público, banderas). En el celular el selector sigue con tres perfiles. El perfil inicial en una PC con placa propia es PC; con gráficos integrados de Intel pasa a MEDIA (antes BAJA): la calidad automática baja sola si no alcanza. **Sin medir en la HD 4000**: es el principal riesgo; si no se sostienen los FPS, MEDIA o BAJA.

**Decisión 2 — cabezas de más resolución.** `Tools/import_heads.py --tris 3000` (antes 1.400): la cara deja de ser anguleada (ojos, nariz, labios, orejas se leen). Los archivos `Resources/Heads/head_*.bytes` se regeneraron (~32 KB cada uno). Costo: ~2.700 triángulos más por jugador cercano que la cabeza procedural, solo con la cabeza real activa (perfil PC o la opción manual); el celular no la usa por defecto. `SkinCheck` ahora tolera hasta 3.400.

**Decisión 3 — pelo y barba como cascarones (`SkinnedBodyGeometry.HairShell.cs`).** Con la cabeza importada, el peinado ya no son bloques: es un casquete propio de 40 × 22 celdas que se apoya en la cabeza trazando rayos desde su centro (el primer golpe, así la oreja no lo agranda; el resultado por cabeza se guarda), con línea de nacimiento del pelo al frente, costados y nuca, espesor y degradé según el peinado (corto, degradé, rulos, rapado, jopo, rizado corto, fade alto, rizos con degradé), ondulaciones suaves para los rulos y color que se funde con la piel en el borde. La barba, el candado y el bigote siguen los triángulos de la mandíbula y el labio (sin los huecos de los mechones). **Melena (2) y trenzas (6)** siguen siendo piezas armadas porque caen por debajo de la cabeza; las cejas siguen siendo dos bultos chicos. Con la cabeza procedural (celular, calidad baja) nada cambia.

**Verificación:** `SkinCheck` (malla real compilada fuera de Unity y dibujada con rasterizador propio, sombreado plano): `Docs/entrada/makehuman/vista_previa_pelo_modelado.png`. Las 792 pruebas del núcleo pasan y la capa Unity compila contra stubs. **Nada se vio en Unity**: faltan la luz real, la suavidad de normales y el costo en la HD 4000.

**Lo que sigue limitando el realismo** (no se tocó): la piel es de color plano, sin textura ni mapa de normales; la cara pintada (`FaceAtlas`) no se usa con la cabeza importada, así que no hay cejas pobladas, párpados ni gestos; hay solo tres cabezas; el pelo largo y las trenzas siguen armados con piezas. Los siguientes pasos más rentables son textura de piel y de cara, más cabezas y pelo largo modelado.

## D-167 — Textura de cara para las cabezas importadas (7/12)

**Contexto.** Seguimiento de D-166: la cabeza real tenía piel de color plano y cejas de dos bultos. El pedido era darle textura de piel y de cara.

**Decisión.** `FaceAtlas` (la textura 2 × 2 compartida `_FootballFace`) ahora tiene dos modos. `FaceAtlas.Configure(rasgos)` —lo llama `SettingsCatalog.UseImportedHeads`— hace que las celdas 0, 1 y 2 sean las de las tres cabezas importadas; sin cabezas importadas quedan las cuatro caras procedurales de siempre. En el modo importado se reutiliza el dibujo procedural llevando cada punto de la cabeza real al espacio del diseño (`ToDesignY`: lineal por tramos entre mentón, boca, nariz y ojos; la separación de los ojos fija la escala en x). Se pinta: **cejas** con pelitos (que cambian por cabeza), **sombras** de cuencas, párpados, puente y fosas de la nariz, surcos nasolabiales, hueco bajo el labio y mandíbula, **poros**, **labios** con la línea de la boca, y un **rubor** leve en mejillas y punta de la nariz (en el canal G, que el shader ya mezcla con un tono más rojizo). **No** se pinta el ojo (esclerótica, iris, pupila, línea del párpado): son malla, y tampoco la barba (ya es geometría, D-166). Las cejas de bulto solo se arman si no hay shader de jugadores. El LOD lejano, con cabeza procedural, queda sin cara pintada cuando se usan cabezas importadas (a más de 24–48 m no se distingue).
`SkinnedBodyGeometry` ata la textura con el mismo `DecalMode.Face` de siempre (la celda va en `decalData.z`) y expone `FaceLandmarksOf`. **No se tocó el shader.**

**Boca.** El punto «boca» que adivinaba `Tools/import_heads.py` caía bastante lejos de los labios en la cabeza b (0,04 m). Se agregó `--mouth` y se regeneraron las tres cabezas con la altura medida sobre el dibujo (0,0438, 0,0765 y 0,0668 m sobre el corte del cuello). Si se importan cabezas nuevas hay que medir ese valor a ojo.

**Verificación.** `SkinCheck --heads … --atlas ruta.raw` genera la textura y comprueba que cada cara importada tiene cejas, labios y ningún iris; vista previa frontal (izquierda sin textura, derecha con ella; las cabezas con piel de color fijo y sombreado simple) en `Docs/entrada/makehuman/vista_previa_textura_cara.png`. 792 pruebas del núcleo, la capa Unity compila contra stubs. **Nada se vio en Unity**: faltan la luz real, el filtrado de la textura y el color real de la piel.

**Lo que no se hizo.** La piel del cuerpo (brazos y piernas) sigue de color plano con sombras de oclusión; no hay mapa de normales ni textura de piel por jugador (tono más allá del color). Las caras siguen siendo tres: dos jugadores con la misma cabeza se distinguen solo por peinado, barba y tono. Dar la mirada (dirección y brillo de los ojos) y cejas más gruesas son las mejoras siguientes más baratas.

## D-168 — Ojos y cejas de las cabezas importadas (7/12)

**Contexto.** Seguimiento de D-167: las cejas eran finas y el ojo era la malla decimada de MakeHuman, que dejaba esquirlas blancas en las comisuras y un iris sin detalle.

**Decisión.**
- **Ojos pintados en una celda propia** (`FaceAtlas.EyeCell` = 3, ya libre en el modo importado) a 4 veces la resolución de la cara (0,06 × 0,065 m por celda): esclerótica con venas suaves, iris con fibras radiales, anillo límbico, pupila, brillo y sombras de párpado. El canal B del shader ya dibuja iris y pupila; el color del iris es constante (marrón).
- **Globos oculares propios** (`BuildEyeballs`, `SkinnedBodyGeometry.HairShell.cs`): dos casquetes semiesféricos (radio 1,18 cm) centrados en los puntos de ojo de la cabeza ajustada, que reemplazan la malla de ojo importada cuando hay shader de jugadores (`FaceTextured`). Se proyectan con `DecalMode.Eye`. Sin shader, se mantiene el camino anterior.
- **Cejas** más gruesas y más pobladas (`BrowBulk`) y a una altura medida sobre el ojo (`BrowReach`).
- `ImportedHead.MaxHeads = 3` (el instalador descarta cabezas de más; el atlas solo tiene 3 celdas de cara).
- `SkinCheck --atlas` comprueba además que la celda de ojo tiene iris (> 900 px), pupila (> 150 px) y pupila menor que el iris.

**Verificación.** Vista previa en `Docs/entrada/makehuman/vista_previa_ojos.png` (render propio de `SkinCheck`/script, no Unity). 792 pruebas del núcleo pasan; la capa Unity compila contra stubs. **Nada se vio en Unity.**

**Limitaciones.** Color de iris igual para todos (está fijo en el shader, que no se tocó); la mirada no sigue la pelota; sin pestañas de geometría; en la cabeza b queda una pequeña muesca oscura bajo la pupila y en la c una arriba (el párpado de la malla corta un poco el globo): se ve solo de cerca. Siguientes mejoras: color de ojo por jugador (requiere tocar el shader), más cabezas, pelo largo modelado.

## D-169 — Doce rostros y pelo largo modelado (7/12)

**Contexto.** Seguimiento de D-166 a D-168: había solo tres cabezas (dos jugadores de la misma cabeza se distinguían por peinado y barba) y la melena y las trenzas seguían siendo piezas armadas.

**Decisión 1 — más rostros.** No hay más cabezas de MakeHuman en el repositorio (solo `exports.obj`, `cabeza_02.obj` y `cabeza_03.obj`) ni forma de exportar otras desde la nube, así que cada cabeza base se **deforma** en la carga (`ImportedHead.Reshape`, 3 formas derivadas por base): mandíbula y pómulos más anchos o angostos, mentón adelantado o más largo, nariz más saliente o ancha. Los pesos se apagan hacia los ojos y el corte del cuello, así que ojos, boca y unión con el cuerpo no se mueven y **la textura de cara de la base sigue alineada** (las formas derivadas comparten su celda, `ImportedHead.CellOf`; la textura sigue siendo la de 2 × 2 y el shader no se tocó). `ImportedHead.Installed` pasa a tener 12 cabezas (las 3 bases primero, la posición *i* es de la base *i* % 3). El rango de `FaceVariant` es ahora `FaceAtlas.Looks` = 12 (con la cabeza procedural se siguen repitiendo las 4 caras de la textura: `FaceVariant % Variants`); `FaceStep` de `MatchView` pasa de 3 a 5 para seguir siendo primo con 12. La galería y los árbitros usan el nuevo rango.
**Límite:** cejas y ojos (pintados) son los de la base, así que dos rostros de la misma base difieren en la forma, no en las cejas ni en el color de ojos.

**Decisión 2 — pelo largo.** Melena (2) y trenzas (6) dejan de ser piezas armadas cuando hay cabeza importada: ambos usan el casquete que copia el cráneo (D-166).
- *Melena:* casquete bajo + **cortina** (`EmitCurtain`, 30 × 10 celdas) que cae por los costados y la nuca hasta el cuello/hombros, con el radio del cráneo medido por rayos a tres alturas (acotado por una elipse para ignorar las orejas, y sin angostarse hacia el cuello), largo irregular, leve acampanado y ondulación; y **vincha** blanca modelada como cinta (`EmitHeadband`) que se apoya en la frente y pasa por encima del pelo.
- *Trenzas:* casquete del cuero cabelludo con las filas pintadas en el shader (`DecalMode.Braids`) más 6 trenzas colgantes hechas de cuentas encadenadas.
Costo medido con `SkinCheck`: +1.224 triángulos la melena y +1.456 las trenzas sobre el peinado corto (solo cabeza real activa, perfil PC o la opción manual).

**Verificación.** `SkinCheck --heads` comprueba las 12 cabezas (se arman, van atadas al hueso de la cabeza, altura razonable) y los dos peinados largos (agregan triángulos y no pasan de ~2.600); vistas previas en `Docs/entrada/makehuman/vista_previa_doce_rostros.png` y `vista_previa_pelo_largo.png` (render propio sin textura de cara). 792 pruebas del núcleo; la capa Unity compila contra stubs. **Nada se vio en Unity**: faltan la luz real, el roce del pelo con los hombros al correr (la cortina va rígida con la cabeza y baja hasta ~8 cm bajo el cuello) y el costo en la HD 4000.

**Pendiente.** Pelo que se mueva (cola o melena con inercia), color de ojos por jugador (shader), cabezas importadas nuevas desde MakeHuman (con `Tools/import_heads.py`) para más variedad real, y el rapado/degradé de las trenzas.

## D-170 — Color de ojos por jugador (7/12)

**Decisión.** Cada jugador tiene su color de iris: `SkinnedBodyGeometry.EyeColorOf(spec)` lo saca del rostro (`FaceVariant`, siempre el mismo para el mismo jugador) de una paleta de 8 (4 marrones, avellana, verde, gris azulado, azul); con piel oscura (luminancia < 0,42) es siempre marrón. Los globos oculares (D-168) llevan ese color en la tinta del vértice y la marca `EyeFlag` = 2,3 en el canal de decales; el shader (`FootballPlayer.shader`, una línea) tiñe el iris con la tinta cuando la marca es ≥ 2,15 y conserva el marrón fijo para las caras pintadas (cabeza procedural). La marca 2,3 queda por debajo de la de las trenzas (3).
**Sin ejecutar en Unity:** el shader no se pudo compilar aquí; es un cambio de una línea (`lerp(FaceIris, input.ink, step(2.15h, flag))`). Si el iris se viera mal, revertir esa línea devuelve el marrón único.

**Pendiente que no se hizo: pelo con inercia.** La melena y las trenzas siguen rígidas con la cabeza. Moverlas exige huesos nuevos (cambia el esqueleto de 20 huesos y el retargeteo de animaciones) o un desplazamiento en el vertex shader con datos por vértice; ninguno de los dos se puede validar sin Unity y rompería el resto si falla, así que queda para cuando haya una prueba en el editor.

## D-171 — Regate y fintas con desplazamiento suave y efecto sobre el rival (7/12)

**Contexto.** Pedido de pulir regate, fintas, tiros y pases. Al revisarlo: el regate bien hecho (amague, bicicleta, ruleta) movía al jugador 1,1 m **de golpe** (se veía como un salto) y no hacía nada al defensor más que bajarle la probabilidad de quitar el balón.

**Decisión (núcleo, `MatchEngine.Moves.cs`).**
- El desplazamiento se recorre en `SkillGlideSeconds` = 0,22 s, más rápido al principio (`GlideSkill`, desde `MovePlayers`), en vez de teletransportarse.
- Los rivales de frente a hasta `WrongFootRange` = 2,8 m (coseno ≥ `WrongFootFrontCos` = 0,3; no arqueros) quedan **mal parados** `WrongFootSeconds` = 0,4 s (menos con más agilidad) y corren a `WrongFootSpeed` = 45 % de su velocidad máxima. Los de atrás no se ven afectados.
- Números en `Data/balance/match.json` y `match_indoor.json` (regenerados). 2 pruebas nuevas (794 en total, incluidas las de balance de goles, que siguen pasando).

**Lo que NO se tocó: tiros y pases.** Las animaciones de armado/golpe ya existen (`PlayerModel`), pero el balón sale en el instante de la orden mientras la pierna todavía arma: el desfasaje entre el golpe visual y la salida del balón es lo que más probablemente se sienta «tosco». Sincronizarlo (retrasar la salida hasta el contacto, o adelantar el contacto de la animación) cambia la sensación de respuesta y no se puede juzgar sin jugarlo, así que queda a la espera de tu opinión tras probar. **Sin ejecutar en Unity:** el desplazamiento suave y la finta se prueban en el núcleo, pero cómo se ven con las animaciones (el modelo aún usa su clip de amague de 0,55 s) hay que mirarlo en el juego.

## D-172 — Golpe sincronizado con la salida del balón (7/12)

**Contexto.** El motor suelta el balón en el primer instante de un pase o tiro, pero la pierna llegaba al balón unos 50 ms después (armado procedural de 54 ms en el tiro y 48 ms en el pase): con un tiro a 25 m/s el balón ya iba ~1,2 m adelante cuando el pie lo tocaba.

**Decisión (solo capa visual; el motor y su respuesta no cambian).**
- **Clips de Mixamo** (`ClipPlayer`): se calcula una sola vez por clip el segundo del golpe (`AnimClip.ContactTime`: el fotograma de mayor velocidad de cadera + rodilla de una pierna, en el primer 75 % del clip) y los gestos de pase, tiro y patada arrancan `ContactLead` = 0,03 s antes de ese contacto en vez de por el principio (la mezcla con la pose anterior, 0,14 s, suaviza el salto). Medido sobre `clips.bytes`: el contacto cae en 0,03 s (patada y pase), 0,07 s (tiro parado), 0,23 s (tiro corriendo) y 0,13 s (patada del arquero); por eso solo cambian de forma visible el tiro en carrera y el del arquero, que perdían 0,2 y 0,1 s en armado.
- **Animación procedural** (`PlayerModel`): el contacto baja de 54 a 27 ms en el tiro (`ShotWindUp` 0,06) y de 48 a 26 ms en el pase (`PassContact` 0,08).

**Costo.** Se pierde parte del armado visible de la pierna (el golpe arranca ya casi en el balón); es lo que corresponde a un motor que suelta el balón de inmediato. La alternativa, retrasar la salida del balón ~60 ms, agregaría demora a cada pase y tiro y no se hizo.
**Sin ejecutar en Unity.** La detección del contacto se probó leyendo `clips.bytes` fuera del juego (heurística por velocidad de la pierna); si en algún clip cae mal, ajustar `ContactLead` o fijar `ContactTime` a mano.

## D-173 — Defensa y pases: pase con más adelanto y marcas que cortan la línea de pase (7/12)

**Contexto.** Los pases largos llegaban atrás del receptor en carrera (el adelanto era fijo, `PassLeadTime`) y los marcadores se ubicaban solo entre su rival y el arco, sin molestar la línea de pase hacia él.

**Decisión (solo núcleo; todo en `AiConfig`, sin números mágicos).**
- **Adelanto de pase según distancia** (`PassTargetPoint`): hasta `PassLeadFreeDistance` = 15 m igual que antes; pasada esa distancia suma `PassLeadPerMetre` = 0,015 s por metro, con tope `PassLeadMax` = 1,0 s. Lo usan el pase de la IA, la asistencia del pase humano y la salida del arquero.
- **Marcador que corta la línea** (`MarkLaneShare` = 0,5, `MarkLaneRange` = 30 m): cuando su rival está cerca del balón, el marcador se corre del lado del arco hacia el portador; el efecto se desvanece linealmente con la distancia al balón (a 30 m o más, marca como antes).
- 2 pruebas nuevas (adelanto largo > corto; el marcador corta la línea cerca del balón y no lejos). Total: 796.

**Medido (HeadlessSim, 200 partidos, semilla 1; antes → después).** Goles/partido 2,31 → 2,23; pases completados 87,4 % → 87,1 %; intercepciones 3,78 → 3,74. El balance casi no se mueve.

**No se tocó:** los tiros. **Sin ejecutar en Unity:** cómo se siente el pase largo y el cierre de líneas de pase hay que juzgarlo jugando.

## D-174 — Barrera en los tiros libres directos (7/12)

**Contexto.** En un tiro libre directo cercano al arco, los defensores no armaban barrera: se ubicaban por zonas en el área y el tiro entraba por una línea libre.

**Decisión (solo núcleo; parámetros en `TuningConfig`).**
- Al empezar un tiro libre **directo** a entre `WallMinDistance` (14 m) y `FreeKickDirectMaxDistance` (30 m) del arco, y con arquero en el equipo (no en 3 vs 3 sin arqueros), el rival arma una barrera con los defensores de campo más cercanos al balón: `WallSizeNear` = 4 hasta `WallNearDistance` (22 m) y `WallSizeFar` = 3 más lejos.
- Se paran a `SetPieceDistance` + margen del balón, sobre la línea balón-arco, separados `WallSpacing` = 0,7 m.
- No hay barrera en tiros libres indirectos (fuera de juego, pelota a tierra) ni lejos del arco.
- 2 pruebas nuevas (barrera sobre la línea; sin barrera lejos o en indirecto). Total: 798.

**Medido (HeadlessSim, 200 partidos, semilla 1).** Goles/partido 2,23 → 2,17; pases 87,1 % igual. La baja es chica y esperable (los libres directos ya no entran tan fácil).

**No incluido:** los atacantes no se meten en la barrera ni hay saltos de la barrera; el rematador no busca el palo de la barrera. **Sin ejecutar en Unity:** cómo se ve la barrera en el 3D (animación, camino de los jugadores) hay que verlo jugando.

## D-175 — Córners y laterales: hombres en los palos y marca en el lateral (7/12)

**Contexto.** En el córner nadie cubría los palos (los defensores iban por zonas o marcando a un rival) y en el lateral los rivales se alejaban 9,15 m del balón, como en cualquier pelota parada, sin marcar a nadie.

**Decisión (solo núcleo; parámetros en `TuningConfig`).**
- **Córner:** el defensor del puesto `PostGuardNearSlot` (2) cubre el palo del lado del córner y el del `PostGuardFarSlot` (3), el opuesto, ambos apenas dentro de la línea de gol (`PostGuardInset` = 0,6 m). Vale con marca por zonas y hombre a hombre.
- **Lateral:** el rival se queda a `ThrowInDefendDistance` = 2 m (reglamento) en lugar de 9,15 m, y los dos defensores más cercanos a los puntos donde se ofrecen los compañeros del que saca los marcan, `ThrowMarkDistance` = 1,5 m del lado de su arco. El punto de oferta se factorizó en `ThrowOfferSpot`.
- 2 pruebas nuevas (3 casos). Total: 801.

**Medido.** HeadlessSim 200 partidos, semilla 1: goles 2,25 (antes 2,17), pases 87,1 % (igual), intercepciones 3,81 (3,70). En `AnEasierRival…` (victorias del local contra rival nivel 2/1/0, 300 partidos) la base daba 13/35/79 % y con el cambio 14/31/75 %: sin cambio real. **La prueba subió de 100 a 300 partidos por nivel**: con 100 el ruido (±4 puntos por cifra) hacía fallar el umbral de 8 puntos con una semilla desafortunada; con 300 pasa y tarda ~1 min más.

**No incluido:** córner y lateral de la IA con jugadas ensayadas más variadas, saque largo de lateral, rematador que busca el palo libre. **Sin ejecutar en Unity:** cómo se ven los hombres de palo y los marcadores en el 3D, y cuánto cambia la dificultad de sacar rápido un lateral, hay que juzgarlo jugando.

## D-176 — Córners variados de la IA y lateral largo (7/12)

**Contexto.** La IA sin jugada elegida sacaba siempre el córner «mixto» (atacantes repartidos igual) y todos los laterales tenían el mismo alcance (25 m, 14 m/s ≈ 17 m de vuelo).

**Decisión (solo núcleo; `AiConfig`/`TuningConfig`).**
- **Córner de la IA:** si el equipo no es humano y su jugada es «mixta», se sortea en cada córner (`PickCornerRoutine`): corto con `CornerShortChance` = 15 %, y el resto repartido en partes iguales entre palo cercano, palo lejano y punto penal. Si el DT eligió una jugada, se respeta siempre. Todo el código que miraba `team.Corners` usa ahora la jugada del córner en curso (`_cornerRoutine`).
- **Lateral largo** (`ThrowInLimits`): en el último tercio y con un lanzador de fuerza ≥ 0,7 (`ThrowLongMinStrength`), el alcance sube a 34 m y la velocidad a 20 m/s (`ThrowLongMaxDistance`, `ThrowLongMaxSpeed`), de modo que puede buscar el área. Vale para humanos y para la IA cuando el saque lo elige el motor.
- **No se hizo** que el rematador del tiro libre apunte «al palo libre de la barrera»: el tiro ya se dirige al lado opuesto al que cubre el arquero y la barrera tapa el centro; sin verlo en pantalla no se justifica complicarlo.
- 2 pruebas nuevas; las pruebas de rutinas de córner comparan contra «palo lejano» (el «mixto» de la IA ahora es aleatorio). Total: 803.

**Medido (HeadlessSim 200 partidos, semilla 1).** Goles 2,25 → 2,27; intercepciones 3,81 → 3,83; pases 87,1 %.
**Sin ejecutar en Unity:** cómo se ve el lateral largo (la animación de lanzamiento es la misma) y si las cuatro jugadas se distinguen a simple vista.

## D-177 — Variedad de arqueros: colocación y juego con los pies (7/12)

**Contexto.** Los arqueros solo se distinguían por reflejos/manos al atajar. `GoalkeeperPositioning` solo entraba en la fórmula de la atajada y `Distribution` no se usaba en ningún lado: todos se paraban a la misma distancia del arco, salían a achicar desde la misma distancia y pasaban con su atributo de pase de jugador de campo.

**Decisión (solo núcleo; `AiConfig`).**
- **Colocación (`GoalkeeperPositioning`):** multiplica la distancia del arquero al arco por `1 ± KeeperDepthStyle` (0,4: de 0,6× a 1,4×) y la distancia desde la que sale a achicar un mano a mano por `1 ± KeeperRushStyle` (0,3). Un arquero «líbero» sube y sale desde lejos; uno de línea se queda pegado al arco. El valor medio no cambia nada.
- **Juego con los pies (`Distribution`):** los pases del arquero (saque de arco, salida, achique) usan su `Distribution` en lugar de `Passing`, tanto al ejecutarlos como al evaluarlos la IA (`PassingSkill`).
- 3 pruebas nuevas. Total: 806.

**Medido (HeadlessSim 200 partidos, semilla 1).** Goles 2,27 → 2,21; pases 87,1 → 87,3 %; intercepciones 3,83. Dentro del ruido.
**No incluido:** variedad visual (altura, camiseta, cara propia del arquero) y una animación distinta para el saque de pie de un líbero. **Sin ejecutar en Unity:** no se miró cómo se ve un arquero adelantado al lado de uno pegado a la línea.

## D-178 — Inercia del pelo: no se implementa (7/12)

**Pedido.** Que el pelo largo y las trenzas se muevan con el cuerpo (inercia al frenar, girar y correr).

**Análisis.** Las dos vías posibles chocan con decisiones vigentes y no se pueden verificar sin Unity:
- **Shader con balanceo por vértice:** necesita un valor distinto por jugador (aceleración/velocidad) en cada cuadro, es decir, un `MaterialPropertyBlock` o un material por jugador. Rompe D-15 (un solo material compartido, sin `MaterialPropertyBlock`, malla fusionada) y el agrupamiento que sostiene el rendimiento en el A13.
- **Huesos de pelo (cadena de 2–3 huesos por cabeza con resorte):** el esqueleto es de 20 huesos y las animaciones de Mixamo se retargetean a ese esqueleto (D-… importador); agregar huesos exige repesar las mallas de pelo, ampliar el retargeteo y simular el resorte en `PlayerModel` sin asignaciones por cuadro. Es un cambio de varias capas cuyo resultado solo se juzga viéndolo moverse.

**Decisión.** No se hace a ciegas. Queda registrado el diseño por si más adelante se quiere con prueba en Unity: 2 huesos hijos de la cabeza (`HairBack`, `HairSide`), pesos solo en las mallas de pelo largo y trenzas, resorte amortiguado alimentado con la velocidad de la cabeza, apagado en calidad baja.

## D-179 — Amistosos con todos los equipos del juego, incluidos los de las copas (7/12)

**Pedido.** En amistosos poder elegir todos los equipos del juego, también los que juegan las copas.

**Contexto.** La lista de amistosos era `TeamCatalog.Teams` (los clásicos y los extranjeros con plantel importado). Los ~50 clubes extranjeros de Libertadores y Sudamericana (`career.json` → `Continental.Clubs`) solo existen como nombre, país y fuerza; en la carrera se les arma un plantel genérico al jugar contra ellos.

**Decisión.**
- **Núcleo:** `ForeignClubTeams.Build` convierte cada `ForeignClub` en un `TeamDefinition` válido: 18 jugadores de la fuerza del club (media del once ≈ fuerza), nacionalidad según el país, colores, estilo y formación derivados del nombre con un hash estable (siempre el mismo equipo). 2 pruebas nuevas (todos los clubes por defecto son válidos y su media sigue su fuerza; determinismo). Total: 808.
- **Unity:** `TeamCatalog.FriendlyTeams` = `AllTeams` (mismo orden, así que los índices guardados siguen valiendo, e incluye los de «Fútbol vintage») + los clubes de copa que no tengan ya un plantel real importado (por nombre). La selección de equipos, el rival aleatorio, la convocatoria guardada y el ajuste de índices usan esa lista; la carrera y el torneo siguen con los suyos (`CareerIndex` evita que un club solo de amistosos llegue a la carrera). Las camisetas editadas se aplican también a estos clubes (`KitStore.ApplyExtra`).
- Los clubes de copa son **ficticios en plantel** (jugadores «Club N»): solo el nombre, el país y la fuerza son los de la configuración. Si el usuario importa un Excel con el club real, el importado reemplaza al genérico.

**Sin ejecutar en Unity:** compilado contra stubs; no se vio la grilla con ~100 clubes ni el tiempo de armar las tarjetas al abrir la pantalla.

## D-180 — Perfiles fijos de jugador (atributos y potencial) en `argentina.json`

**Pedido:** que cada jugador tenga atributos, media y potencial fijos, investigados en Internet, y un ranking de los mejores.

**Qué se hizo:** `PlayerDefinition` suma `Potential` y `Attrs` (24 enteros en el orden de `AttributeSet.All`). `PlayerProfile` los lee y, si el jugador juega fuera de su puesto, desplaza el perfil entero (misma regla que antes). Sin perfil (equipos importados, ficticios) se siguen generando desde la media. El partido 3D y la carrera usan el mismo perfil; la media mostrada sale de los atributos (`DisplayRating` = media del archivo ±1). En la carrera, el potencial del archivo solo se usa si el jugador trae edad; sin edad, la carrera sortea una y deduce el potencial como antes. El importador de Excel conserva perfil y potencial de los jugadores que ya existían. Generador: `Tools/PlayerProfiles` (determinista por nombre) + `Data/teams/player_research.json`.

**Honestidad sobre las fuentes:** Sofifa, Transfermarkt, FBref, FIFAIndex y Futbin están bloqueados desde el entorno; la búsqueda web solo devuelve resúmenes. Solo 10 jugadores tienen media ajustada con cifras halladas (EA FC 26): Di María 82, Almada 80, Paredes 79, Ascacíbar 77, A. Moreno 77, Battaglia 76, Botta 76, Braida 76, Figal 73, Barinaga 71. El resto (≈1.200) es **criterio propio**: la media del archivo, estilos por puesto y edad, y potencial por edad; los estilos y potenciales de unas 35 figuras y promesas los fijé a mano. No son datos oficiales.

**Limitación conocida:** los homónimos (p. ej. «Mateo Mendoza») comparten semilla y, si están investigados, también estilo.

## D-181 — Repetición manual de jugadas con cámara libre

**Pedido:** ver repeticiones durante el partido, avanzar y retroceder la jugada, elegir cámaras (una libre) y poder investigar cada parte de la cancha enfocada en la pelota o en uno de los 22 jugadores.

**Qué se hizo (capa Unity, sin ejecutar en Unity):** en la pausa hay un botón «REPETICIÓN DE JUGADA». Abre `MatchReview` sobre la historia que ya guardaba `MatchScreen` (ahora 40 s en vez de 5 s, ≈1,5 MB) con el partido en pausa. Empieza 5 s antes del presente reproduciendo a ×0,5. Controles: línea de tiempo arrastrable, −1 s / +1 s, paso a paso, reproducir, reversa, pausa y velocidad (×0,25 / ×0,5 / ×1). Cámaras: TV, táctica, lateral, detrás del arco (con histéresis de 8 m para no saltar de arco) y **libre**. Foco: pelota, cualquiera de los 22 jugadores (botones ‹ › o tocándolo en pantalla) o un punto del césped. La libre orbita (arrastrar), acerca (pellizco o rueda), y con dos dedos o WASD mueve el foco; las demás cámaras siguen al foco elegido. Esc o VOLVER regresa a la pausa y restaura la cámara del juego. Textos en `rv.*` / `mx.review` (es/en).

**Sin cambios en el núcleo.** `PointerInput` suma `Scroll` (rueda del ratón). La repetición automática del gol sigue igual.

**Pendiente de probar en Unity:** sensibilidad de la órbita, tamaño de los botones en el A13 y consumo de memoria del historial.

## D-182 — Potencial en la ficha del jugador

`PlayerCardInfo.Potential` (0 = desconocido, y entonces no se muestra). En amistosos sale del archivo (`argentina.json`); en la carrera, del potencial del jugador convertido a la escala de la media que se muestra, nunca por debajo de ella. La ficha lo muestra bajo el puesto como «POT n» (en verde si aún puede crecer). En la ficha de un suplente o de un jugador en cancha durante el partido no hay dato, así que no aparece.

## D-183 — Jaula de la cancha cerrada con texturas de «Mini Stadium»

El usuario aportó el modelo «Mini Stadium» (Sketchfab, sparshgupta, CC Attribution) para el 3 contra 3 y los entrenamientos. Medido: 441 000 triángulos, de los cuales 300 000 son el alambrado y 77 000 las líneas del piso; inviable en el A13. **No se importa el modelo.** Se usan sus texturas (reducidas a 512 px, ≈115 KB) y se replica el aspecto con geometría propia en `MatchView.BuildCourtSurround`: piso de césped con la textura, zócalo de baldosas de 2,4 m alrededor de las paredes, y alambrado de postes cada 2,5 m con tres barandas hasta 4,6 m (todo mezclado en la malla estática). Si las texturas no están en `Resources/MiniStadium`, queda el verde liso de siempre. Originales movidos a `ThirdParty/MiniStadium/`. Sin ejecutar en Unity.

**Pendiente:** modo «Entrenamiento» (práctica libre en esa cancha): hay que decidir qué incluye (sin rival, con pasivos, ejercicios).

## D-184 · Simulación sin frenos por eventos inesperados
- **Problema:** cada evento inesperado detenía la simulación automática (casi una vez por semana).
- **Decisión:** `CareerSession.Simulate(..., autoResolveEvents)`; la pantalla de calendario lo activa siempre. Con la opción, `CareerEventManager.AutoResolve()` elige la decisión de mejor puntaje (respeto + confianza + manejo + moral, menos riesgo de lesión, suspensiones y gasto) y la simulación sigue. Al terminar se informa cuántos eventos se resolvieron solos (`sim.events_auto`).
- **Se sigue frenando** por despido, elección de sponsor y tope de seguridad. El avance día a día manual no cambia: allí el evento sí se decide a mano.
- **Sin ejecutar en Unity** (solo núcleo probado; pantalla compilada contra stubs).

## D-185 · Saques: carrera falsa del que saca, pases de la persona, barrera y tiro libre, pito de la ventaja
- **Arqueros que «corren en el lugar» y patean tarde:** la causa estaba en la vista (`MatchView.RunUpOffset`): en el saque de arco y el córner corría al que saca 2,4 m en diagonal y le forzaba una velocidad de carrera durante toda la espera. Se eliminó. Ahora el que saca camina al balón, se frena, se da vuelta y hace el gesto; el balón sale a los 0,73 s (arquero), igual que mostraban las mediciones del motor.
- **Pases de la persona en saques (arco, banda, medio):** el pase elegía al compañero por alineación con el joystick (premiaba al más adelantado y lejano, fácil de cortar). Ahora (`ChooseHumanTarget(..., safe: true)`) manda la seguridad: compañero libre de marca, camino despejado y cerca; en el lateral se priorizan los dos que se ofrecen. Medido con una persona que corre al balón: saque de arco 60/60 y saque del medio 60/60 llegan a un compañero; el lateral sube de 9/60 a ~20/60 (la IA logra 48/60; el balón del lateral es aéreo y depende de que la persona anticipe).
- **Tiro libre:** (1) el que patea esperaba lo mismo que un lateral y la barrera no llegaba a armarse: ahora espera hasta `SetUpMaxWait` 4 s a que la barrera esté a `WallReadyTolerance` 1,2 m de su lugar y la barrera corre en vez de caminar; (2) el compañero que recibió la falta quedaba pegado al balón y el tiro rebotaba en él: se espera a que nadie esté a menos de `SetUpClearDistance` 2,5 m y los compañeros se alejan de ese radio. Prueba nueva: `RestartQualityTests`.
- **Pito en la ventaja:** el motor emite `Foul` y enseguida `Advantage`; la vista silbaba con el `Foul`. Ahora no silba si le sigue una ventaja (`MatchScreen.AdvantageFollows`). Si la ventaja se pierde y se cobra la falta, hoy tampoco suena el silbato (no hay evento propio).
- **Sin ejecutar en Unity:** la animación del arquero y el silbato son cambios de la capa Unity; el resto está medido en el núcleo.

## D-186 — Rendimiento en GPU integrada (benchmark del notebook Intel HD 4000)

**Medición del usuario (calidad Alta, benchmark):** 28,5 FPS de promedio, p99 123 ms; en el editor 17–30 FPS. Causa: GPU (1,09 M de triángulos con 10.008 figuras de público a detalle 2, MSAA 4x y sombras). «Medido 0,0 ms» es normal: el regulador está apagado en el benchmark. Las ~200 KB/s de asignaciones son del editor (las del juego suman ~1,3 KB/s).
**Cambios (sin vaciar las tribunas, decisión previa del usuario):** Alto usa MSAA 2x (4x queda en PC); el detalle 2 del público (cabeza con mentón y brazos) solo en el perfil PC, Alto usa el 1; el regulador apaga MSAA desde el escalón 1 y la sombra proyectada desde el 2 (antes 2 y 3).
**Sin verificar en Unity:** las cifras de mejora deben medirse repitiendo el benchmark. Pendiente: la valla LED del lateral cercano tapa la vista con la cámara baja; no se tocó sin saber qué lado ocupa la cámara.

## D-187 — Árbitros: sin árbitros en el 3 vs 3 y distancia a los jugadores

En la cancha cerrada (3 vs 3, `Config.Walls`) no se crean árbitros, asistentes ni directores técnicos (el asistente quedaba dentro de la cancha). En el 11 vs 11 el árbitro aparta su punto de los jugadores (`MatchOfficials.KeepClearOfPlayers`, 3,5 m). La «miniatura» no es una escala distinta (los árbitros usan escala 1): se veía pequeño por estar lejos de la cámara. (Incorrecto: los jugadores están agrandados y los árbitros no lo estaban; corregido en D-235.) Sin verificar en Unity.

## D-188 — Cámara: no entra en la tribuna cercana

Video 3 del usuario: con la pelota pegada a la línea cercana la cámara de transmisión (`z = camZ − distancia·escala`) quedaba detrás de los escalones de la tribuna cercana y el muro azul tapaba un tercio de la pantalla. Ahora su `z` se limita a `−(mitad del ancho + NearStandGap − 0,5)` (`CameraStandClearance`). Los demás puntos de los videos (jugadores chicos por la distancia de cámara, textos de «SAQUE DE ARCO» sobre el campo) no se cambiaron. Sin verificar en Unity.

## D-189 — Presión, pase de primera, ritmo y cámara más cerca

Pedido del usuario tras ver el juego fluido: acercar la cámara, IA más inteligente (presiona cuando tiene la pelota el usuario y al perder el balón), pases de primera y juego más ágil.
- **Contrapresión** (`TeamState.CounterPressTimer`, `AiConfig.CounterPressSeconds` 3,5 s, `CounterPressTriggerScale` 1,6): al perder el balón, el equipo presiona de inmediato con dos jugadores y desde más lejos. Presión base: `PressTrigger` 14→17 m y el segundo presionador entra con intensidad ≥ 0,4 (antes 0,6). El 3 vs 3 conserva su 9 m.
- **Pase de primera de la persona:** además del pase apuntado al jugador controlado, ahora vale cuando el balón de un compañero viene hacia él a ≤ `FirstTimeRange` 14 m (pase al espacio o apuntado a otro), con la espera de 1,5 s.
- **Ritmo:** `ControlDelay` 0,18→0,12 s, `ReceptionSettleSeconds` 0,16→0,10 s y `OwnerDecisionInterval` 0,22→0,16 s (la IA decide antes y retiene menos).
- **Cámara:** altura 13→11,5 m y distancia 34→29 m (`view_tuning.json`/`ViewTuning`).
Sin ejecutar en Unity; el balance (goles, pases) se mide con HeadlessSim.

## D-190 — Reclutamiento de divisiones inferiores

Pedido del usuario: reclutar juveniles de las provincias de Argentina con hasta 5 reclutadores. Decisiones tras dos rondas de preguntas:
- **Conviven** la cantera anual automática y los reclutados; la reserva tiene tope común `MaxReserveSize` 24 (`SignProspect` devuelve `ReserveFull`).
- **Reclutadores** (`Recruiter`): hasta `MaxRecruiters` 5; Experiencia y Opinión de 0 a 5 estrellas. Sueldo semanal = `RecruiterWageBase` + `RecruiterWagePerStar` × (exp + opinión), cobrado los lunes (categoría `Wages`). Se ofrecen `PoolSize` 8 y se renuevan cada `PoolRefreshDays` 180.
- **Viaje** (`StartRecruitTrip`): provincia a elección (23 + CABA, con `ProvinceTalent`) y 3/6/9/12 meses; viáticos `TripExpensePerMonth` × meses, pagados al salir. Candidatos = `CandidatesByMonths` {4,8,12,16} × (`ExperienceBaseScale` + `ExperienceScalePerStar` × experiencia). Más meses y más Opinión = más potencial; la Opinión también achica el margen de error del informe (`ReportHalfWidth*`).
- **Informe:** lista de candidatos de 15 a 17 años con rango de potencial y media estimada; el usuario ficha a los que quiere (contrato de juvenil, como la cantera) y el resto se pierde a los `ProspectValidDays` 90. Los de 15 solo pueden estar en la reserva; el debut sigue desde 16 (`MinFirstTeamAge`).
- **A los 18:** un juvenil de reserva puede pedir salir (`LeaveRequestChance`, máx. `MaxOpenLeaveRequests` 3, plazo `LeaveRequestDays` 30). El usuario le ofrece contrato profesional (acepta según moral y nivel de la cantera; si acepta sube a primera, si rechaza se va libre) o lo deja ir. Sin respuesta, se va al vencer el plazo. `AgeOutReserve` (> 21) se mantiene.
- Estado persistido en blobs (`recruiters`, `rtrips`, `prospects`, `leavereq`, `origins`, `recruitpool`). Pantalla `CareerRecruitingScreen` (tres solapas: reclutadores, informes, salidas) en el menú del plantel; **sin ejecutar en Unity**.
- Pruebas: `RecruitingTests` (13), que avanzan semanas llamando al paso semanal del reclutamiento y no a la liga completa.

## D-191 — Reclutamiento: correcciones y comodidad

- **Pedidos de salida menos frecuentes** (corrige D-190): `LeaveRequestChance` 0,10 → 0,02 por semana, ajustada por `LeaveChance(p)` según moral, minutos en primera y prestigio del club, entre `LeaveChanceMin` y `LeaveChanceMax`. Con valores medios pide salir en el año cerca del 65 % de los de 18 o más; contento y en un club grande, cerca del 44 %.
- **Potencial:** la solapa Salidas mostraba el valor real; ahora usa `VisiblePotentialRange` (la estimación de siempre ± su error, el real siempre cae dentro).
- **Comodidad:** `SortedProspects` (potencial, media, edad, posición, vencimiento, siempre con datos del informe), destino y fecha de regreso de cada viaje (`TripOf`) y despido con doble toque, que avisa si se pierden los viáticos.
- **Diseño:** título, solapas y botones dentro del marco; la provincia elegida se ve entre las flechas.
- **Verificación:** la capa `Runtime` compila contra los ensamblados de referencia de Unity 2021.3 (NuGet `UnityEngine.Modules` y `Unity3D.UnityEngine.UI`), sin la rama del Input System. No equivale a ejecutarla en Unity 6.6.

## D-192 — Reclutamiento: profundidad

- **Puesto pedido** (`RecruitTrip.Focus`): el viaje trae menos candidatos (`FocusCandidatesScale` 0,75), pero al menos el 60 % (`FocusShare`) juega en ese puesto.
- **Provincia de origen** (`Recruiter.Home`): ahí trae 25 % más de candidatos y +3 de potencial medio. **Experiencia:** cada 18 meses de viaje completados suma una estrella de Experiencia (tope 5), y con ella sube el sueldo. La Opinión no cambia.
- **Competencia** (`RivalChance`): pasados 14 días del informe, cada semana otro club puede fichar a un candidato. Se calcula con el potencial del informe, no con el real, para no revelarlo: 0,6 % por punto sobre 60, máximo 15 %. Si se espera hasta el vencimiento se pierde cerca de 1 de cada 3 con estimación 66 y de 2 de cada 3 con 77. El fichado sigue su carrera en la reserva del otro club. La pantalla muestra el interés (nadie, bajo, alto).
- **Compensación** (`YouthCompensation`): el juvenil que se va (lo dejan ir, rechaza el contrato o vence el plazo) ficha por un club que pueda pagar el 20 % de su valor más 1.000.000 por año de formación. El dinero sale de la caja de ese club. Si ninguno puede, queda libre.
- Las partidas guardadas con el formato de D-190/D-191 cargan igual: la provincia de origen se asigna por identificador.
- Pantalla compilada contra las referencias de Unity 2021.3; sin ejecutar en Unity.

## D-193 — Arqueros que atajan, más llegadas y córners

- **Error corregido:** `RecordShot` contaba «al arco» sobre el remate anterior, no sobre el que acababa de salir. Las cifras viejas de tiros al arco del informe estaban mal.
- **Arqueros:** `KeeperSaveBase` 0,42 → 0,83 y `KeeperComfortTime` 0,8 → 0,6 s; además desvían al costado los tiros cruzados (`TryParryAroundThePost`), lo que da córner.
- **Más llegadas:** pases algo más rápidos (`PassArrivalSpeed` 7 → 8,3), más peso al avance (`ThreatScale` 1,1) y remates mejor dirigidos (`ShotAngleErrorDeg` 7 → 3,5). El ritmo alto ahora le resta valor a conducir (`TempoCarryCost`).
- **Tiro de la persona:** apuntar a un costado mandaba el tiro 1 m afuera del palo; ahora apunta 0,6 m adentro (`HumanAimOverflow` −0,6; en la cancha chica −0,3).
- Resultado en `BALANCE.md` §1.10: los goles por partido quedan iguales.

## D-194 — Paredes, juego aéreo, córners ensayados y marca personal

- **Pared** (`MatchEngine.OneTwo.cs`): pase corto y pique al espacio; el compañero la devuelve de primera si hay lugar. La usa también la IA (`AiOneTwoRate`).
- **Juego aéreo** (`MatchEngine.Aerial.cs`, `AerialConfig`): antes un centro caía y lo controlaba el más cercano. Ahora los que llegan lo disputan de cabeza según Cabeceo, Salto y Fuerza; el atacante remata, el defensor rechaza y el arquero puede descolgarlo. Los jugadores de la persona solo cabecean si se pide con TIRO (o DESPEJE al defender); si no, la bajan. En la cancha de 3 contra 3 no se aplica.
- **Córners:** el sacador pateaba antes de que los atacantes llegaran al área, y solo del 1 al 3 % de los centros terminaba en remate. Ahora la IA espera (con tope de `SetUpMaxWait`) a tener cinco en su lugar. La persona saca cuando quiere. Dos jugadas nuevas: **al borde del área** y **llegada desde atrás**.
- **Marca personal** (`SetManMark`): un jugador sigue a un rival elegido.
- En la espera de un tiro libre, los compañeros rodean el balón en vez de cruzarle por encima.

## D-195 — Botones táctiles de jugadas y órdenes del DT

- **Con balón:** REGATE, PARED, CUERPO (mantener) y PEDIR. **Sin balón:** CONTENER (mantener) y CHOQUE. Se esconden con Ajustes → Controles → BOTONES DE JUGADAS.
- **Gesto en lugar de más botones:** deslizar el dedo al soltar PASE, TIRO o CENTRO; hacia arriba sale alto, hacia abajo sale fino.
- **DT:** botón junto a la pausa con las cuatro órdenes elegidas en Ajustes y la táctica más ofensiva o más defensiva, sin pausar.
- **PARED:** tecla T; en el mando no tiene botón por defecto (están todos ocupados) y se asigna en Ajustes.
- **Marca personal y córners nuevos** en Pausa → PLANTEL Y TÁCTICA.
- La capa compila contra las referencias de Unity 2021.3; **sin ejecutar en Unity**: tamaño, posición y comodidad de los botones hay que probarlos en el teléfono.

## D-196 — Rivales reales en la Libertadores y la Sudamericana

- `Data/teams/continental.json`: 50 de los 52 clubes extranjeros que ya usaba la carrera, con jugadores, dorsales, nacionalidad y línea tomados de Wikipedia en inglés (diciembre de 2026). **Cobresal y O'Higgins** no tienen una tabla de plantel utilizable y siguen con el plantel genérico.
- **Son estimaciones nuestras:** las medias (ajustadas a la fuerza que cada club ya tenía en `career.json`), el puesto exacto dentro de la línea y los colores de las camisetas. No se agregó ningún escudo.
- Los genera `Tools/DataGen/continental_teams.py` a partir de las páginas descargadas; `Tools/build-core.sh` copia el resultado a Unity. Sin el archivo, el juego vuelve a los planteles genéricos.
- Estos clubes son solo rivales de copa: no aparecen en el selector de equipos. Un Excel importado por el usuario tiene prioridad.
- Afecta también a las partidas ya empezadas, porque los planteles extranjeros se leen al cargar.

## D-197 — Economía estable en varias temporadas

- **Problema medido** (4 carreras de 8 temporadas): el dinero se acumulaba. Los diez clubes grandes pasaban de 29.400 M a 76.000 M de caja media y el club del usuario, de unos 23.000 M a 84.000–113.000 M.
- **Gastos de funcionamiento** (`FinanceCategory.Operations`): cada mes, una parte de los ingresos corrientes, de 0 % con reputación 45 a 40 % con 90. También los paga el club del usuario y se ven en Finanzas.
- **Fin de temporada de la IA** (`BalanceAiBudgets`): ajusta sueldos a lo que ingresó (los clubes en deuda los bajan) y renueva su presupuesto de fichajes, que antes se gastaba una vez y no volvía.
- `CareerLongRunTests` exige que la caja media de la IA no se duplique ni caiga a la mitad en 5 temporadas y baja de 10 a 8 los clubes en deuda tolerados. Medición en `BALANCE.md` §12.

## D-198 — Guía del primer día

- Una carrera nueva abre una sola vez la pantalla del Asistente con cinco pasos: equipo, entrenamiento, directiva, mercado y calendario. Cada uno tiene un botón IR y queda tildado; «atrás» vuelve a la guía.
- Se puede esconder. Al completarla o esconderla, la pantalla vuelve a mostrar los consejos del asistente. El avance se guarda con la partida; las carreras anteriores y el Torneo no la muestran.
- **Sin ejecutar en Unity.**

## D-199 — Modo Entrenamiento

- **Menú principal → ENTRENAMIENTO**, en la cancha cerrada y con el equipo de los amistosos. Cierra lo pendiente de D-183. Tres ejercicios:
  - **Práctica libre:** tus tres jugadores contra un arquero, que devuelve la pelota cuando la atrapa.
  - **Tiros libres:** barrera de dos y arquero, desde un lugar distinto cada vez.
  - **Penales:** tus jugadores patean por turno.
- Sin reloj, faltas, cansancio, cambios ni repeticiones. El marcador cuenta goles e intentos, y no hay límite de tiempo para patear.
- **Núcleo:** `MatchEngine.Practice.cs`, `PracticeConfig` y la formación `Formations.IndoorKeeper`. El arco pasa a 3 × 2 m porque hay arquero; los partidos de 3 contra 3 no cambian.
- **Ajuste medido** (equipos de 70, apuntando a los costados): la persona convierte 15–19 % de los tiros libres y 65 % de los penales. Al principio los tiros libres daban 0,1 %: el error de tiro era el del 3 contra 3 sin arquero (12°, ahora 4°) y la barrera tapaba todo el arco (ahora cubre el palo más cercano).
- **Sin ejecutar en Unity.**

## D-200 — Correcciones: camiseta de arquero en 3 contra 3 y textos traducibles

- En el 3 contra 3 un jugador por equipo vestía de arquero aunque no hay arquero. Ahora solo lo hace quien juega en ese puesto (`MatchView` recibe si cada equipo tiene arquero).
- Pasan a `ui.es/en.json` los textos que estaban fijos en español: placas de cambio y lesión, ayuda de los saques, botones táctiles, plantel y táctica, elección de equipos, alineaciones y resumen del partido. Quedan en español solo los mensajes de error y el informe de rendimiento, que son para nosotros.
- **Cobresal y O'Higgins** siguen con plantel genérico: Wikipedia en español tampoco publica la tabla de su plantel.
- **Sin ejecutar en Unity.**

## D-201 — Entrenamiento: desafíos, tutorial, mano a mano y defensa

- **Ejercicios nuevos:** mano a mano (arrancas con la pelota a 15 m y solo queda el arquero) y defensa (dos rivales contra ti y un compañero; sale bien si recuperas la pelota, sale de la cancha o pasan 12 s).
- **Tutorial:** diez lecciones, seis con la pelota y cuatro sin ella. Cada una explica un botón y avanza cuando la jugada sale dos veces. Muestra los botones de jugadas aunque estén apagados en Ajustes.
- **Desafíos:** 10 intentos con medalla de bronce, plata y oro (`PracticeConfig.Challenges`). El récord queda guardado en el dispositivo, no en la partida.
- **Opciones:** quién patea (o por turnos) y, en los tiros libres, lado y distancia.
- **Ajuste medido** con la IA jugando sola (equipos de 70): tiros libres 32 %, penales 77 %, mano a mano 68 %, defensa 80 %. Una persona simulada que apunta a los costados: tiros libres 17–18 %, penales 68 %. Falta medirlo con personas reales.
- **Sin ejecutar en Unity.**

## D-202 — Carrera: el dinero parado se reclama y hay en qué gastarlo

- **Reclamo por la caja** (`InvestmentConfig`): se espera que el club invierta por año, en fichajes u obras, el 30 % de lo que le sobra por encima de nueve meses de ingresos. Si no lo hace, la presión sube de a poco: primero pregunta la directiva, después protestan los hinchas (baja la relación con los socios) y al final baja la popularidad, nunca por debajo de 40. Por esto solo no despiden a nadie. Los primeros diez meses en un club no cuentan.
- Acumular caja sin invertir ya no suma popularidad, y las obras cuentan como dinero del club en el objetivo de finanzas; si no, invertir habría sido un castigo.
- **Proyectos** (Oficina → Proyectos, `ProjectConfig`): complejo de inferiores, centro de alto rendimiento, nueva bandeja del estadio y museo. De 2 a 4 etapas de 26 a 32 semanas; cada etapa se paga al empezar y da su mejora al terminar. Uno por vez. Si no alcanza el dinero, la obra espera: nunca deja deuda. En total cuestan 69.500 M.
- **Dos mejoras que no hacían nada:** subir de nivel el predio de entrenamiento ahora hace crecer más al plantel (+4 % por nivel). Ampliar el «Estadio» desde Finanzas cobraba y no agregaba lugares; ese botón ahora lleva a la pantalla de remodelación.
- **Sin ejecutar en Unity.**

## D-203 — Resumen de fin de temporada

- Al terminar el año se abre solo: goleador, mejor jugador, mejor fichaje (mínimo 8 partidos) y once datos comparados con la temporada anterior. Después se elige el sponsor. Queda en Temporada → Resumen de temporadas.
- Se guarda con la partida. Las temporadas jugadas antes de esta versión no tienen resumen.
- **Sin ejecutar en Unity.**

## D-204 — Rivales con identidad

- Antes, en la carrera, todos los clubes de la computadora jugaban con el mismo estilo neutro. Ahora cada uno usa el estilo de su archivo o, si figura «Equilibrado», el que mejor le queda a su plantel: posesión, contraataque, presión alta o defensivo. Dura hasta que cambia el DT; el nuevo lo decide con el plantel que encuentra. Las partidas guardadas la reciben al cargarlas.
- Algunos clubes son además **especialistas en pelota parada**: ganan más por arriba en sus córners y tiros libres. Sus remates tras córner suben de 17 % a cerca de 25 % (400 partidos por valor). Como hay pocos córners por partido, casi no cambia el resultado final.
- Se ve en Informes → Rival, con un consejo por estilo, y en un aviso al empezar el partido.
- **Estilos emparejados**, porque si no la tabla la decidía el estilo: presión alta baja y contraataque y defensivo suben (medidas en `BALANCE.md`, sección 3). También cambia lo que rinde el estilo que elige el usuario. El 3 contra 3 conserva los suyos.
- **Sin ejecutar en Unity.**

## D-205 — La IA cierra la banda por la que más la atacan

- Si el 55 % de los ataques recientes de la persona va por una misma banda, el rival corre su bloque hacia ese lado al defender y se avisa en pantalla; la otra banda queda más libre. Repartir el juego lo deshace. Solo reacciona a la persona, nunca entre equipos de la computadora.
- Es suave a propósito: medido con 3,5 m, el bloque se movía poco más de 1 m de promedio; quedó en 5 m. No se midió cuánto le complica el partido a una persona: hay que probarlo en el teléfono.
- **Sin ejecutar en Unity.**

## D-206 — Mapa de tiros y zonas de ataque

- La pantalla final muestra desde dónde remató cada equipo (tamaño = calidad de la ocasión, dorado = gol, apagado = desviado) y qué parte de sus ataques fue por izquierda, centro y derecha. No aparece en los partidos simulados rápido, que no tienen posiciones.
- Tras ver la maqueta: solo se dibujan los dos tramos de ataque, más grandes; los goles van encima de todo; los puntos son más chicos y con borde; hay una leyenda, y las estadísticas usan letra más grande. Las líneas salen de las medidas de cada cancha, así que también sirve en el 3 contra 3.
- **Error corregido:** el mapa de calor de Informes estaba espejado: la banda derecha se dibujaba arriba, donde va la izquierda.
- **Sin ejecutar en Unity.**

## D-207 · Tema «Noche de estadio», pantalla de Proyectos y presupuesto real de fichajes

Pedido del usuario: darle diseño a los textos y al juego, con capturas de otros juegos como inspiración. **De esas imágenes se tomó solo el estilo** (letra inclinada, cortes diagonales, pinceladas, luces de estadio); no se copió ninguna, porque tienen dueño.

1. **Tipografías** (`UiArt`): Barlow para textos, Barlow Condensed para botones y títulos (todo texto de 30 o más usa la inclinada, 15 % más grande porque es angosta). Licencia OFL. Si faltan los archivos se usa la integrada de Unity.
2. **Piezas por código** (`UiArtPixels`, sin Unity): panel de esquinas cortadas, contorno, tinte, cinta inclinada, pincelada y fondo. Se generan una vez y se comparten. El contorno de cada botón pasó de 4 imágenes a 1.
3. **Colores**: azul noche con acento azul y detalles dorados; siguen los colores propios de cada modo y sección.
4. **Partido**: marcador y placa de TV con cintas inclinadas; el grito de gol va sobre una pincelada del color de la camiseta.
5. **Proyectos**: la obra en marcha lleva borde y cartel dorados, fecha estimada, costo total, lo ya ganado y una barra por etapa; la barra de presión tiene título y marcas.
6. **Números según el idioma** (`NumberText`): «5.000» y «4,5» en español. Lo que se guarda sigue en formato invariante.
7. **Error corregido**: el premio de la directiva se sumaba cada año al presupuesto de fichajes sin mirar la caja, y al fichar solo se controlaba el presupuesto. Ahora `SpendableOnTransfers` es el menor entre presupuesto y caja, y el premio no lleva el presupuesto por encima de la caja.

**Sin ver en Unity.** Se dibujaron maquetas del menú, Proyectos y el marcador; el resto de las pantallas hereda el tema y hay que revisarlo.

## D-208 · Repaso de todas las pantallas: datos mal mostrados y elementos encimados

Se dibujaron 40 pantallas con el código real de los menús, sin Unity, y se corrigió lo que se vio mal.

1. **Valor del club**: el archivo lo trae en dólares y se guardaba como si fueran pesos («US$336 K» para un grande). Ahora se convierte con `PesosPerUsd`, igual que el presupuesto. También pesaba en el medidor de gestión: la nota de cada fichaje compara lo que costó con el valor del club, así que un fichaje caro que rendía mal restaba siempre el máximo. Las partidas guardadas se convierten solas al abrirlas (por debajo de `MinClubValuePesos` el valor está en dólares).
2. **Noticias**: `NewsArgs` dice qué dato es un jugador, un monto o una instalación. Antes se tomaba por jugador cualquier número que coincidiera con un identificador («estará G. Paoli días de baja»), y los montos salían en pesos sin formato. Una noticia nueva con un identificador o un monto tiene que agregarse ahí.
3. **Una sola media**: el jugador destacado, el informe del rival, el entrenamiento, los precontratos, la reserva y los informes de reclutamiento usan `VisibleRating` o `DisplayRating`, la misma de la plantilla y la ficha. `PlayerRatings.Overall` queda para cálculos internos. La línea más fuerte y la más débil del rival se muestran sin número, porque se comparan en esa escala interna.
4. **Pantallas reacomodadas**: Central, partido amistoso, editor de camiseta, ajustes, alineación, sponsor, finanzas, reserva, oficina, crear entrenador, entrenamiento, plantilla, notificaciones, posiciones, baldosas, ficha del jugador, eventos y avisos. Las tablas vacías ya no dejan rayas y las siglas de los escudos dibujados llevan una placa oscura.

La diferencia entre el tipo de cambio de los archivos (1.400) y el de la pantalla (1.000) se resolvió en D-209.

**Sin ejecutar en Unity.** La figura 3D y la pantalla del partido no se pueden dibujar así.

## D-209 · Un solo tipo de cambio: 1.650 pesos por dólar

Pedido del usuario. Había dos: `PesosPerUsd` (1.400, para leer los archivos) y `PesosPerDollar` (1.000, para mostrar), y por eso todo lo que venía del archivo se veía 40 % más alto. Queda solo `PesosPerDollar` = 1.650: el presupuesto y el valor de un club se ven iguales que en el archivo.

- **Lo que nace en pesos** (sueldos, obras, sponsors, precios de jugadores) no cambia por dentro; en dólares se ve 39 % más bajo.
- **Lo que nace en dólares** (presupuesto y valor de los clubes, premios de copas) vale 18 % más en pesos, así que los clubes compran un poco más. Medido en `BALANCE.md`: la economía sigue estable.
- **Partidas guardadas**: conservan sus pesos, sin retocarlas; en dólares se ven más bajas que antes.
- También se corrigió el aviso «Contrato rescindido», con el texto encima del titular.

**Sin ejecutar en Unity.**

## D-210 · Todo lo de la formación en una sola pantalla, y repaso de Traspasos

Pedido del usuario: que al armar la formación esté todo ahí. Estaba repartido en cuatro pantallas.

- **Plantilla → Formación y táctica** (`CareerLineupScreen`): la cancha y el dibujo están siempre a la vista y a la derecha hay cuatro solapas: once y banco; táctica (sin balón, estilo y roles por línea); instrucciones; penales.
- Se eliminaron `CareerInstructionsScreen` y `CareerPenaltiesScreen`, con sus baldosas. Las reglas y lo guardado no cambian. **Plantel** muestra la táctica como resumen, para que se edite en un solo lugar.
- El amistoso no cambia: ahí el dibujo y el once ya estaban juntos, y el estilo es el del club.
- **Traspasos**: el mercado abre con resultados, sus filtros muestran cada valor entre los botones, nada se sale de los marcos, los precontratos se ordenan por la media que se ve y los clubes se leen más completos.

**Sin ejecutar en Unity.** Los toques de la pantalla nueva se probaron con el código real de los menús, fuera de Unity.

## D-211 · Partidos: remates más variados, localía, más roce, finales con tensión y lluvia que se nota

Pedido del usuario (mejoras 1, 2, 3 y 5 de la lista, y que la lluvia no haga ruido pero influya). Solo cancha de once: el 3 contra 3 y la práctica conservan sus valores.

- **Remates** (`FinishingConfig`): con espacio la IA se mete más antes de patear, los buenos rematadores prueban de lejos, el que desborda busca el centro atrás con compañeros llegando al área, dos van al rebote y hay **voleas**. Un jugador de la persona solo hace una volea si se pide TIRO. La volea usa la animación de remate que ya existe.
- **Localía** (`CrowdConfig`, `MatchTeamSetup.HomeSupport`): con la cancha llena el local falla menos y gana más entradas, y al visitante le pesa según su serenidad; en los clásicos, más. En la carrera depende de la ocupación y de cuánta gente entra; la final continental es neutral. Vale también en los partidos simulados.
- **Roce**: casi el doble de faltas, con menos tarjetas por falta. Las entradas del jugador que maneja la persona conservan la probabilidad de falta de antes (`HumanFoulScale`). El fuera de juego subió poco: 0,26 → 0,31 por equipo.
- **Finales** (`EndgameConfig`): perdiendo por poco, la IA adelanta el equipo y saca rápido; perdiendo por uno en los últimos 4 minutos manda al **arquero** a cabecear los córners y tiros libres cercanos (el de la persona, solo con la mentalidad más ofensiva). Ganando, demora los saques y lleva la pelota al banderín. Con el arco vacío la IA patea de lejos.
- **Lluvia**: se borró el código del ruido (ya estaba apagado). La pelota patina y pica menos, al arquero se le escapa más, se resbala, la barrida llega más lejos, cansa más y la IA prueba de lejos. Un aviso lo cuenta al empezar. También cuenta en los partidos simulados de la carrera.
- El simulador rápido se recalibró contra el motor nuevo.

**Sin ejecutar en Unity.** Mediciones en `BALANCE.md`.

## D-212 · Nombres de jugadores más fáciles de leer

Pedido del usuario, con una captura de Formación donde costaba leerlos. Las filas usaban la letra angosta de los botones y en la cancha los apellidos eran chicos y las líneas los cruzaban.

- **`LineupBoard`** (formación de la carrera, alineación del amistoso y presentación previa): cada fila tiene columnas de puesto, nombre y media, con la letra ancha de los datos. En la cancha el apellido es 35 % más grande y va sobre una placa oscura; el puesto pasó adentro de la ficha y la cancha se agrandó para que no se encimen.
- **Cambios durante el partido y Entrenamiento**: la misma letra ancha (`UiKit.NameFont`); la cancha del panel de cambios se ensanchó y sus apellidos crecieron.
- **Regla**: la letra angosta queda para títulos y botones; los nombres de jugadores van con la de datos.
- Los avisos de la carrera pasaron al pie, a la derecha: pisaban el botón «Automática».

**Sin ejecutar en Unity.** Se revisó con capturas hechas con el código real de los menús, fuera de Unity.

## D-213 · Cámara: bandas y córners siempre a la vista, distancia a elección y panel propio

Pedido del usuario: con la cámara «Transmisión TV» se perdían las líneas de banda y los córners, y los ajustes de cámara costaban de encontrar en la pausa.

- **Causa**: el tope de D-188 frenaba la cámara casi encima de la banda de abajo, así que la línea quedaba siempre fuera del cuadro. El tope ya no hacía falta durante el juego, porque la tribuna cercana se oculta. Queda solo para las tomas a baja altura.
- **Encuadre** (`CameraFraming`, márgenes en `view_tuning.json`): la cámara deja de bajar antes de perder la banda de este lado y avanza lo necesario para mostrar la pelota, el fondo y el córner. Los bancos y el túnel se ocultan cuando la cámara está detrás de ellos.
- **Distancia**: de 80 % a 170 % de la de D-189, 110 % por defecto. Vale para las cuatro cámaras al jugar; no cambia festejos, repeticiones ni la prueba de rendimiento.
- **Panel propio** (`CameraPanel`): se abre con el botón «CÁMARA» de arriba a la derecha (antes pasaba a la cámara siguiente) o con «CÁMARA» en la pausa. Detiene el partido y deja ver la cancha mientras se ajusta. La cámara salió de Ajustes rápidos y tiene su sección en Ajustes.

Medido con las cuentas del encuadre, cámara ya asentada, posiciones de la pelota cada 4 m, pantallas 16:9 y 20:9, cámara de TV al 110 %: la banda cercana, con la pelota de ese lado, pasa de verse en el 0 % de las posiciones al 92 % (100 % desde 140 %); el córner, con la pelota cerca, del 50 % al 100 %. En «Lateral baja», al 110 %: banda 58 %, córner 83 %.

**Sin ejecutar en Unity.**

## D-214 · APK «no es compatible»: control de la APK terminada y API mínima 26

Pedido del usuario: encontrar la causa. D-71 y D-82 cambiaron ajustes sin poder comprobar la APK que salía.

- **Causa más probable**: la APK instalada no trae `lib/armeabi-v7a`. Los usuarios del Galaxy A13 con Exynos (SM-A135) informan que su Android es de 32 bits aunque el chip sea de 64. **Falta confirmarlo** mirando la carpeta `lib` de la APK del usuario. El código no lo causa: no hay plugins nativos y Unity 6.6 conserva ARMv7 (visto en UnityCsReference 6000.6.12f1).
- **Por qué pudo seguir pasando**: los ajustes se aplicaban, pero nada revisaba el resultado. Una APK vieja, o una hecha por otro camino con otros ajustes, salía sin aviso.
- **Error propio encontrado**: se pedía API mínima 24 y Unity 6.6 exige 26. Daba un error en cada apertura del proyecto, y Unity avisa que en una versión próxima no compilará; ahí se perderían el menú Football y los ajustes automáticos. Ahora es 26 (Android 8); el A13 salió con Android 12.
- **`AndroidApkGuard`**: vale para el menú Football, Build Profiles y Build And Run. Antes de construir corrige los ajustes y pide repetir si no servían; al terminar abre la APK y falla si no trae el código del juego para 32 bits.

Probado fuera de Unity, con piezas simuladas y APK falsas. **Sin ejecutar en Unity ni en el teléfono.**

## D-215 · El juego completo en una sola página web

Pedido del usuario: jugar en el celular sin APK y sin la notebook cerca, con «solo un html, tipo artefacto». Es el mismo juego (menús, Modo Carrera, torneo, partidos, 3 contra 3, entrenamiento), no una versión aparte.

- **Cómo**: Unity no puede exportar a un archivo suelto y acá no se puede instalar. `Web/Unity/` reemplaza la parte de UnityEngine que usa el juego, y así `Game/Assets/Football/Runtime` y `Core/` se compilan **sin tocarlos** a WebAssembly. `Web/gl.js` dibuja con WebGL 2 (mismos cálculos de luz, tela y dorsales que `FootballPlayer.shader`) y `Web/host.js` se ocupa de toques, sonido, teclado y guardado. Lo que se cambie en el juego vale para las dos versiones; si se usa algo nuevo de Unity, hay que sumarlo a `Web/Unity/`.
- **Tamaño**: 14,2 MB (el límite de la página publicada es 16). Se graba qué métodos usa el juego (`Web/sesion.js` juega solo) y solo esos se compilan a código nativo; el resto se interpreta. Sin eso eran 18,6 MB.
- **Guardado**: en el navegador y, si está publicada en claude.ai, también en el espacio privado de la cuenta. De cada archivo queda el más nuevo; si la copia no se pudo leer al entrar, en esa visita no se escribe. Los ajustes no se copian: son de cada aparato.
- **Idioma**: siempre castellano, aunque el navegador esté en inglés. La versión de Unity sigue tomando el idioma del teléfono. (Se cambió creyendo que era la causa de los textos raros en el A13; no lo era: ver D-216.)
- **Quedan afuera** los escudos y fotos de camisetas que aportó el usuario, las canciones comerciales y los cánticos (se ven los escudos dibujados por el juego y suenan el ambiente y la música propia), y la importación de Excel. La página tiene nombres reales: va **privada**.
- **Arreglos que aparecieron al probar y que también valen para Unity**: el marcador y los botones ya no tapan la presentación de los equipos; el dibujo de la camiseta (franja, banda, bastones) ya no se ve facetado; desaparecieron las motas de tinta al costado del dorsal; el «0» no lleva la barra que lo confundía con otro número; en el 3 contra 3 se quitó el alambrado del lado de la cámara, que tapaba a los jugadores.

Probado en Chromium sin tarjeta gráfica, con las mismas restricciones de una página publicada: un amistoso y un 3 contra 3 completos, carrera nueva, recorrido al azar de pantallas, guardado y copia en la cuenta (con una cuenta simulada). La lógica y la preparación del dibujo llevan 1,5 ms por fotograma, y 6 ms con el procesador frenado a la cuarta parte. **Sin probar en el Galaxy A13**: ahí falta medir los fotogramas por segundo reales, que dependen de su tarjeta gráfica. Los arreglos de Unity están **sin ejecutar en Unity**.

## D-216 · Versión web sin SIMD: en el A13 el juego se quedaba sin textos ni balance

El usuario mandó capturas de su Galaxy A13: en lugar de los textos salían sus claves (`[app.title]`, `[menu.friendly]`).

- **Causa**: en Android de 32 bits, el primer compilador de WebAssembly de Chrome (Liftoff) genera mal alguna de las instrucciones SIMD que .NET usa para pasar un archivo a texto. Todo JSON leído así llegaba roto: textos, noticias, clubes de las copas, balance del partido, carrera, economía. El juego seguía con valores de fábrica, sin avisar en pantalla.
- **Cómo se confirmó**: el mismo programa, en procesadores emulados, falla igual que en las capturas en ARM de 32 bits; anda bien en ARM de 64, y también en 32 bits si se usa solo el otro compilador de Chrome. No se aisló qué instrucción es.
- **Arreglo**: `WasmEnableSIMD=false` en `Web/PotreroWeb.csproj`. La página baja a 14,0 MB y el motor tarda lo mismo (226 ms por partido contra 227).
- **Para que no se repita**: `Tools/build-web.sh --arm` corre la página ya armada en ARM de 32 bits emulado y la compara con esta computadora: textos del inicio, crear una carrera y tres partidos. Falla con la página anterior y pasa con la nueva. Va antes de cada entrega.
- **De paso**: que el error salga solo en 32 bits confirma que el Android de este teléfono es de 32 bits, la causa que D-214 daba como más probable para la APK.

Las carreras creadas con la página anterior quedaron con nombres rotos y valores de fábrica: conviene borrarlas y empezar de nuevo. **Falta que el usuario lo confirme en su teléfono.**

## D-217 · Botones del partido: un juego para atacar y otro para defender, siempre en los mismos lugares

Pedido del usuario, con una captura de su A13: «Reorganiza los botones, porque se pierden. Cuando ataco debe mostrar las opciones de ataque y cuando defiendo lo mismo». Reemplaza la distribución de D-21 y D-195.

- **Qué fallaba**: botones de unos 6 mm, casi transparentes y repartidos sobre la cancha; el nombre se escribía encima del ícono; CENTRO y FILTRADO dependían de un ajuste apagado; el botón DT tapaba el de cámara.
- **Distribución**: tres anillos alrededor de la esquina. Los lugares no cambian; cambia lo que hay en cada uno.

| Lugar | Atacando (azul) | Defendiendo (naranja) |
|---|---|---|
| Esquina, el más grande | PASE | PRESIÓN |
| Primer anillo | ESPRINT · FILTRADO · TIRO (en campo propio, DESPEJE) | ESPRINT · CAMBIAR · BARRER |
| Segundo anillo | REGATE · PARED · PEDIR · CENTRO (campo rival y saques) · CUERPO | CONTENER · CHOQUE · 2ª MARCA · ARQUERO (no en el 3 contra 3) |

- **Cuándo cambian** (`PossessionSide`): enseguida si alguien lleva el balón; en los saques, según quién saca. Con el balón suelto se mantiene el ataque salvo que un rival lo haya tocado hace más de medio segundo. En 12 partidos de máquina contra máquina los botones cambian 38,7 veces por partido en lugar de 48.
- **Toques accidentales**: durante 0,2 s después del cambio se ignora un toque nuevo en los botones que cambiaron, para que un CAMBIAR no salga como FILTRADO. ESPRINT, pausa y DT responden siempre.
- **Ajustes**: se quitan «pase filtrado» y «centro» (ahora están siempre). Quedan «botones de jugadas», tamaño, zurdos y opacidad, que ahora va de 50 a 85 %. Medidas y tiempos en `view_tuning.json`.
- **De paso**: el botón de cámara va pegado a DT; el panel de cámara baja para que el marcador no tape «TRANSMISIÓN TV»; las órdenes del DT van en dos columnas; la guía de controles y la ficha de la Reserva mostraban «\n» en lugar de cortar el renglón.
- **Cancha azul**: en 2 de cada 100 momentos la pista azul se veía por encima del césped, en triángulos enormes. Las dos superficies estaban a milímetros una de otra. Ahora la pista es un marco alrededor del césped, sin nada debajo.

Probado: 950 pruebas; 224 combinaciones de pantalla, zurdos, tamaño, situación y órdenes abiertas sin botones que se pisen ni se salgan; la página completa en Chromium. **Sin probar en el A13 ni en Unity.**

## D-218 · Versión web: descargar y subir el progreso

El usuario preguntó si las actualizaciones borran el progreso y pidió poder descargarlo y volver a subirlo.

- **No lo borran.** Comprobado con su propia carrera: se guardó antes de una actualización y siguió intacta después. La partida está en el navegador y en su cuenta de Claude, no en la página.
- **Botones** en la pantalla de entrada: DESCARGAR PROGRESO y SUBIR PROGRESO. El archivo lleva todo lo guardado, con la fecha de cada cosa.
- **Al subir**, el archivo se abre entero antes de tocar nada: si está dañado o es de otra cosa, lo guardado queda como estaba. Si va a reemplazar una partida, muestra la fecha de la copia y pide confirmar. Lo que no está en el archivo no se toca.
- El juego arranca de nuevo con los archivos recuperados sin recargar la página (`WebHost.Boot`).
- Prueba nueva `copia` en `Web/sesion.js`, dentro de `--probar`: descarga, borra todo, sube y comprueba que la carrera vuelva.

Desde la app de Claude para Android no se pueden guardar archivos: la página lo avisa y pide abrirla en Chrome.

## D-219 · Festejos de gol: jugadores, hinchada y cámaras

Pedido del usuario: «Mejora los festejos de gol, tanto de los jugadores como de la hinchada, hacelos más reales y emocionantes».

**Jugadores** (`GoalCelebration`, `MatchEngine.Celebration.cs`). El momento decide cuánto se festeja:

| Situación | Festejo | Dura |
|---|---|---|
| Perdiendo o empatando cerca del final | Saca la pelota de la red y la lleva corriendo al medio | 4,5 s |
| Goleada (4 o más de diferencia) | Corto, sin exagerar | 4,5 s |
| Gol común | El preferido del jugador: corrida al córner, deslizada de rodillas, manos a las orejas o beso al escudo | 6,5 a 8,5 s |
| Definición por penales | Corre hacia sus compañeros, que vienen todos desde el medio | 8,5 s |

- Los compañeros corren a abrazarlo y los demás saltan alrededor. Los rivales se lamentan y vuelven caminando; el arquero queda de rodillas; el técnico levanta los brazos y el otro baja la cabeza.
- En el 3 contra 3 el goleador corre hacia el medio: entre cuatro paredes no hay tribuna.
- El festejo no cambia el partido: ni el azar, ni la energía, ni el reloj dependen de cuál salga (hay una prueba).

**Hinchada** (toda del local, D-54). Con un gol propio: brazos en alto, avalancha hacia la baranda, papelitos, humo y bengalas con los colores del club, destellos de cámaras y carteles que alternan los colores (2,5 cambios por segundo, por fotosensibilidad). El grito dura más cuanto más importa el gol. Con un gol visitante: lamento, silencio y nadie salta.

**Cámara** (`CelebrationCamera`): la jugada, el goleador de frente, un corte a la tribuna y el abrazo. Mientras tanto se ocultan botones, radar, nombres y aros. Un toque lo salta, salvo en los primeros 0,8 s, para que el toque del remate no se lo coma.

**De paso**
- La red era una pared gris: ahora son hilos y se ve la tribuna a través.
- Los nombres ya no aparecen en el primer fotograma de la repetición.
- `XgCalibration` pasa de 11,3 a **7,3**. Con 800 partidos, el xG no igualaba a los goles ni antes ni después de este cambio (0,77 en los dos motores); con 7,3 da 1,00. Solo cambia el informe, no el juego.

Los ajustes están en `match.json` (sección `Celebration`) y `view_tuning.json` (sección `Celebration`). Prueba nueva `festejo` en `Web/sesion.js`: fuerza un gol de cada tipo y una tanda, y comprueba que después se siga jugando.

Probado: 963 pruebas y la página en Chromium, con capturas de cada festejo. **Sin probar en el A13 ni en Unity**; el sonido tampoco se pudo escuchar acá.

## D-220 · Córners sin espera y gestos de festejo que se ven

Pedido del usuario: «En los corners tarda mucho en que llegue el jugador a patearlo, permite suprimir ese tiempo para no perder minutos de juego».

**Medido antes de tocar nada**: el córner de la máquina tardaba 5,9 s y gastaba 1,5 minutos de partido; el propio, 3 s de promedio (hasta 10), y al sacarlo había solo 3,4 compañeros en el área. En total se iban unos 4,5 minutos por partido esperando córners.

**Ahora** (`MatchEngine.Corner.cs`, `Rules.CornerCut`)
- La pelota sale, la imagen corta y ya están todos en su lugar: el que patea en la pelota, unos 7 compañeros en el área y los rivales marcando.
- **El reloj se detiene** desde que la pelota sale hasta el saque: 0 minutos perdidos.
- El propio se puede sacar apenas aparece la escena y no hay límite de tiempo para apuntar. El rival saca solo, 0,9 s después del corte (`CornerDelay`).
- Tocar la pantalla saltea también la pelota que rueda afuera.
- Un botón apretado de la jugada anterior no saca el córner (`CornerInputGrace`, 0,2 s): nadie patea sin que se lo pidan.
- Con `CornerCut` apagado en `match.json` vuelve lo de antes.

**Cámara**: encuadre propio (`CornerView*` en `view_tuning.json`) con el que patea y el área a la vista, y corrido según de qué lado estén los botones, también con controles para zurdos. Fundido de 0,3 s desde negro. El cartel «TIRO DE ESQUINA» se borra en el corte.

**Festejos**: al sacar las fotos se vio que el corte a la hinchada tapaba las manos a las orejas y el beso al escudo.
- La tribuna aparece cuando el goleador terminó su gesto. El gesto dura 1,5 s contados desde que frena; el baile, 2 s.
- Los compañeros lo siguen de atrás en vez de correr encima de él (`ChaseDistance`, `ChaseFactor`).
- Quedan cuatro bailes: el puño y el aplauso, a esa distancia, parecían un jugador quieto. Los otros arrancan donde ya hay movimiento.
- El marcador de los penales pasa arriba, junto al resultado: tapaba la cara del que festeja.
- Las gotas de lluvia se afinan cerca de la cámara (parecían postes) y las cintas de la tribuna llevan los dos colores del club.

**Pruebas**: `CornerCutTests` (8) y cuatro casos nuevos en `CelebrationTests`. `FreeTeammateTests` pasa de 12 a 60 partidos: con 12, el ruido (±0,17 m) era casi tan grande como el efecto que mide (0,3 m).

**Sin probar en el A13 ni en Unity.**

## D-221 · El arquero ataja con las manos

Pedido del usuario: «Al hacer un tiro de larga distancia, la pelota sale atajada por el arquero a varios metros del arquero, lo muestra como paradón y la animación está mal».

**Causa** (medida antes de tocar nada, 200 partidos)
- El alcance del arquero se agrandaba hasta 2,2 veces cuando tenía tiempo de sobra (`KeeperComfortReach`), justo lo que pasa en un tiro lejano. La atajada se resolvía apenas la pelota entraba en ese radio: en los tiros de más de 22 m, a **5,15 m** del cuerpo en promedio (máximo 6,03).
- Se tiraba hasta 1,05 s antes de que la pelota llegara, y el clip de la estirada corría el cuerpo 2,1 m más de lo que lo movía el motor.
- Toda atajada decía «¡PARADÓN!».

**Ahora** (`MatchEngine.Keeper.cs`, `Saves` en `match.json`)
- El arquero calcula por dónde va a pasar la pelota a la altura de sus manos (con roce, comba y pique), se perfila con pasos cortos de costado y se lanza a `LaunchSeconds` (0,42 s) o menos del contacto.
- La pelota sigue su viaje hasta las manos: recién ahí se agarra, se desvía o se manda por encima. Ya no hay un radio que la frene.
- Si va al cuerpo la espera de pie, o arrodillado si viene baja. Si no llega a atajarla, se queda corto, llega tarde o se vence para el otro lado: la pelota nunca lo atraviesa.
- Agarrada en el piso, estirado o arrodillado (`KneelSeconds` 0,8 s), la retiene, se levanta y recién entonces juega.
- `MatchEvent.Great` marca las difíciles (probabilidad menor a `GreatChance`, o muy estirado): solo esas dicen «¡PARADÓN!». Las demás, «¡ATAJÓ!» (`mx.save_easy`).

**En pantalla**
- El clip arranca para que las manos lleguen justo con la pelota, y los brazos se estiran hasta ella (cinemática inversa de dos huesos en `PlayerModel.ReachFor`).
- Atrapada, la pelota va con las manos, y al incorporarse la trae al pecho.
- La cámara de TV se adelanta hacia el arco mientras viaja un remate (`ShotView*` en `view_tuning.json`): antes el arquero quedaba abajo de los botones justo al atajar.

**Los córners**: con la pelota llegando de verdad a las manos, el arquero agarraba tiros esquinados y los córners bajaron a 1,8 por partido (lo detectó la suite). Estirado agarra menos que parado (`DivingCatch` 0,7, `StandingCatch` 1,2) y manotea más al costado y por arriba (`ParryAroundPostChance` 0,9, `ParryOverBarChance` 0,75): 2,7 por partido.

**Se fueron** `KeeperDiveRetarget` y `KeeperComfortReach` de `match.json`: reemplazan lo dicho sobre ellos en D-54 y en el punto 1.9 de `BALANCE.md`.

**Pruebas**: `KeeperSaveTests` (6).

**Sin probar en el A13 ni en Unity.**

## D-222 · Jugadores reales: cuerpo humano, ropa simulada y gestos

Pedido del usuario: «Necesito que le des más realismo a los jugadores».

**Un error viejo que lo explicaba en parte**
- El juego cierra todas las pantallas al arrancar. Desde D-146, `GalleryScreen.Hide()` apagaba en ese momento el cuerpo detallado (`_highBody` nacía encendido y `_originalHighBody`, apagado): en los partidos siempre se vio el cuerpo procedural, el de calidad BAJA. Los comentarios de D-166 («siguen siendo piezas geométricas ensambladas») se hicieron mirando ese cuerpo.
- Corregido. `Tools/build-web.sh --probar` ahora falla si el partido no usa el cuerpo real (`WebHost.Body`).

**El cuerpo** (`Tools/AthleteBuilder`, reemplaza a D-32 y a las cabezas de D-114, D-166 y D-167)
- Malla humana de MakeHuman (dominio público) con contextura de futbolista, sobre los mismos 20 huesos.
- Camiseta, pantalón y medias se cortan sobre ese cuerpo y se simulan como tela que cae. El resultado se reduce a dos mallas livianas y los pliegues, costuras y dedos quedan en una textura de relieve (`detail.jpg`), una sola para todos: sigue habiendo un único material (D-15).
- Dieciocho caras inventadas (nueve de piel clara y nueve de piel oscura), con cejas, barba, nacimiento del pelo y labios en máscaras; los diez peinados pasan a ser cascarones con mechones o rulos.
- Cuatro huesos auxiliares (hombros y caderas) giran la mitad que el suyo. Con dos huesos por punto, un brazo en alto estrangulaba el hombro; así la manga se une al cuerpo en los festejos, los laterales y las estiradas.
- El escudo pasa al lado del corazón: estaba en el derecho.
- El cuerpo técnico usa el mismo cuerpo, con buzo y pantalón largo.

**La luz** (`FootballPlayer.shader` y `Web/gl.js`, misma cuenta en los dos): relieve y sombra de contacto de la textura, luz de cielo y de pasto, brillo del pelo y hombros más suaves.

**El movimiento** (`LivingPose`, valores en `view_tuning.json`, `Living`)
- Cada jugador sigue la pelota con el cuello y la cabeza, con pausas y miradas propias. El que la lleva alterna entre la pelota y el juego.
- El cuerpo se inclina hacia adentro en las curvas, adelante al arrancar y atrás al frenar.
- Los que están quietos respiran y pasan el peso de una pierna a la otra (animación nueva, en dos versiones espejadas y a destiempo), con los pies en su lugar.
- El arquero espera de pie y se pone en guardia recién cuando la pelota está cerca.
- Las animaciones de Mixamo se volvieron a adaptar al esqueleto nuevo (`Tools/mixamo`): los codos y los pies ya no se tuercen.

**La presentación de los equipos** va limpia: sin botones, radar, marcador ni aros, que tapaban a los jugadores justo cuando se los ve de cerca. El cartel del partido pasa abajo (tapaba las caras) y la cámara del túnel sube por encima de las cabezas (los jugadores la atravesaban).

**De paso**: el radar no volvía después de un gol (desde D-219). Ahora se ve solo mientras se juega: vuelve al reanudarse el juego y no queda congelado durante la repetición.

**Costo**
- Con la cámara del partido (38 figuras, todas con la malla de lejos): de 33.600 a 38.200 triángulos de jugadores, y de 352.600 a 357.200 en total (+1,3 %). Las llamadas de dibujo son las mismas.
- De cerca: de unos 2.900 a 6.500 triángulos por jugador, en la presentación, los festejos y las repeticiones. Para que las cámaras próximas no lo paguen mientras se juega, la malla de lejos entra a los 16 m y no a los 24 (ampliadas cuatro veces, a esa distancia no se distinguen). Total del fotograma contra la versión anterior: táctica +1 %, lateral baja −1 %, PRO +5 %, TV al 80 % de distancia −1 %.
- Preparar un fotograma tarda lo mismo (0,5 ms de mediana en la nube). Dibujarlo por software, que sirve solo para comparar, pasa de 57 a 61 ms: es el relieve en cada píxel de los jugadores.
- La página pasa de 14,1 a 15,0 MB (el tope es 16).

**Se fueron** `HumanoidBody.cs`, `ImportedHead.cs`, `SkinnedBodyGeometry.HairShell.cs`, `Resources/Humanoid/`, `Resources/Heads/`, `Tools/ImportHumanoid/`, `Tools/import_heads.py` y el ajuste «Cabezas reales».

**Pruebas**: `Tools/SkinCheck -- --athlete` revisa las mallas (pesos, normales, triángulos, medias con la rodilla doblada); el shader de Unity se compiló con DXC, sin Unity.

**Sin probar en el A13 ni en Unity.**

## D-223 · Hinchada, ropa y movimientos con vida propia, y el DT de cuerpo real

**Pedido**: «estilizar los movimientos de los jugadores, de la ropa y de la hinchada, especialmente lo último», y aplicarlo también a la pantalla donde se elige al DT.

**La hinchada** (`FanWardrobe`, `FanPoses`, `FigureBaker`, `CrowdAtlas`, `LiveFans`, `FootballCrowdSprite.shader`)
- Al armar el estadio se visten 21 personas con el mismo cuerpo que los jugadores (camisetas del local, abrigos, ropa de calle, gorras, bufandas), se las posa en 12 momentos y se les saca una foto. En las tribunas cada hincha es un rectángulo con su foto: hay la misma cantidad de gente o más, con forma, y se dibujan muchos menos triángulos que con los muñecos.
- Cada uno decide solo qué hace (mira, se sienta, canta, aplaude, salta, sufre) según el partido y cuánto le cuesta sumarse. Banderas, trapos y telones se mueven con el viento.
- En los festejos, las primeras filas de la cabecera son personas en tres dimensiones. Todos siguen siendo del local (D-54).

**La ropa** (`ClothSway`, shader de jugadores): ruedo, mangas y pantalones son pesos colgados de un resorte: se atrasan al arrancar, siguen de largo al frenar y flamean al correr. El cálculo por persona son cinco vectores; el resto lo hace la placa.

**Los movimientos** (`PoseInertia`, `StrideBlend`, `LimbReach`, `PostureLayer`, `BodyLanguage`): los cambios de animación conservan el impulso, el pie no patina, y el que espera pone las manos en la cintura, pide la pelota, señala o aplaude. Dos compañeros ya no caminan en círculos antes del saque inicial: el motor les daba el mismo lugar.

**El DT**
- Ropa nueva cortada y simulada como la de los jugadores (`Tools/AthleteBuilder/traje.py`): saco con solapas, camisa, corbata, botones y bolsillos; y conjunto deportivo con cierre, cuello alto y franjas. Van en `athlete.bytes` como tres piezas más.
- Seis personas distintas de verdad: cara, pelo (dos con canas), barba, contextura y anteojos propios. Los iconos planos pasan a ser retratos de esas mismas personas (`ManagerPortraits`), también en la oficina de la directiva.
- En la creación está parado al borde de la cancha, de noche, con la hinchada del club preseleccionado cantando detrás (`ManagerStage`). Cruza los brazos, piensa, mira el reloj, se acomoda el saco, da indicaciones (`CoachActing`), y al cambiarlo da una vuelta con la ropa en movimiento.
- Los DT del costado de la cancha llevan la misma ropa, con la corbata del club, y hacen los mismos gestos mientras están parados.
- El guardado no cambia: siguen siendo los avatares 0 a 5, pero **su aspecto es otro** en las carreras ya empezadas.

**Costo** (medido en la nube, por software: sirve para comparar versiones, no como FPS)
- Triángulos por fotograma con la cámara de TV: de 358.700 a 80.400. Llamadas de dibujo: de 163 a 119. Dibujar: de 59 a 33 ms de mediana.
- A cambio, armar el estadio tarda algo más: el cuadro más largo al empezar un partido pasa de 0,9–1,0 a 1,1–1,4 s (se fotografía al público).
- La pantalla del DT abre con un cuadro de 0,15–0,18 s y saca un retrato por cuadro. En calidad BAJA usa el muñeco simple, sin los gestos.
- La página pasa de 15,0 a 15,5 MB (el tope es 16): para lo próximo que pese hay que achicar algo.

**La prueba de 32 bits estaba rota**: `Web/arm.mjs` escribía 36 bytes por letra donde el juego reserva 32 y pisaba la memoria de al lado. Era solo del programa de prueba (`gl.js` escribe 32), pero recién ahora se notó.

**Pruebas**: SkinCheck con los dos cuerpos, capa Unity compilada contra los sustitutos de `Web/Unity`, y una prueba nueva del saque inicial en el núcleo.

**Sin probar en el A13 ni en Unity.**

## D-224 · Cuatro botones por fase, festejos con cambio de cámaras y trapos con los apodos

**Pedido**: botones como los de la referencia (EA FC Mobile), con funciones unificadas y menos cantidad; festejos que pasen por el goleador, otros jugadores, los hinchas y el banco abrazado con el DT; y trapos y banderas más realistas, con los apodos que pasó el usuario.

**Botones** (`TouchControls`, `view_tuning.json`): cuatro en ataque y cuatro en defensa, siempre en los mismos lugares. Lo que antes eran botones sueltos ahora es deslizar el dedo sobre uno.

| Fase | Tocar | Deslizar arriba | Deslizar abajo |
|---|---|---|---|
| Ataque | PASE | centro (en campo propio, por alto) | pared |
| Ataque | FILTRADO | por alto | pedir la pelota |
| Ataque | TIRO (despeje en campo propio) | globo | colocado |
| Ataque | ESPRINT · REGATE | regate (también con un toque) | cubrir con el cuerpo |
| Defensa | PRESIÓN | segunda marca | — |
| Defensa | CAMBIAR | arquero | — |
| Defensa | BARRER | choque | — |
| Defensa | ESPRINT · CONTENER | — | contener |

**Festejos**
- El núcleo elige además a los dos compañeros más cercanos que no llegan al goleador: se buscan y se abrazan. El arquero y los demás levantan los brazos un rato (`CelebrationConfig.FarSeconds`). El festejo dura 8 s, y 11,5 s los más emocionantes; un toque lo saltea, como siempre.
- `CelebrationCamera.Plan` reparte los planos: transmisión, corrida, gesto de frente y desde abajo, y después hinchada, banco y compañeros (el orden cambia en cada gol), con el abrazo de todos al final. Si falta tiempo se acortan los planos y, si no alcanza, se saca alguno.
- Mientras el goleador hace su gesto, los compañeros esperan detrás: antes le tapaban la cara.
- Con gol visitante no hay plano de la tribuna (toda la hinchada es local, D-54). En 3 contra 3 y en calidad BAJA no hay banco.
- `BenchHuddle`: cuatro o cinco suplentes festejan con cuerpo propio y el DT (`MatchOfficials.JoinBench`) corre a abrazarse con ellos.

**Trapos y banderas** (`StandBanners`, `BannerCanvas.Weather`, `ClothSheet.Tied`)
- Siete trapos largos y seis cortos distintos, al doble de resolución. La tela tiene arrugas, paños cosidos, dobladillo con puntadas, marcas de haber estado doblada, manchas y color lavado. Las letras son de pincel, con pulso, zonas secas y alguna chorreada.
- Van atados a la baranda con sogas: la tela se vence entre atadura y atadura, cada uno a su altura.
- `Resources/crowd_words.json` tiene los apodos y el nombre de la hinchada de los diez clubes que pasó el usuario. Se busca por nombre exacto (Independiente no es Independiente Rivadavia). Los demás clubes usan su nombre y frases inventadas.
- No se sacó público ni se tocó el shader.

**Costo** (en la nube, por software: sirve para comparar versiones, no como FPS): con la cámara de TV, 82.800 triángulos contra 80.400 y las mismas 119 llamadas; dibujar, 38 contra 34–36 ms; el cuadro más largo al empezar un partido, 1,24–1,26 contra 1,14–1,20 s (la imagen de las telas tiene el doble de tamaño). En el festejo se suman los cinco suplentes. La página pasa de 15,5 a 15,6 MB (el tope es 16).

**La página que se juega sola** (`Web/sesion.js`) buscaba el botón CENTRO, que ya no existe: fallaba y cortaba el armado de la página nueva. Ahora desliza el dedo como una persona, también en los toques al azar.

**Pruebas**: 983 en el núcleo (una nueva: los que quedan lejos también festejan), SkinCheck con los dos cuerpos, la página jugada sola y su núcleo en 32 bits. **Sin probar en el A13 ni en Unity.**

## D-225 · La prueba de rendimiento no se tilda y las tribunas cantan en la web — Aceptada (pedido del usuario, 25/12/2026)
«Revisa la prueba de rendimiento, se tilda el artefacto cuando la quiero hacer. También revisa que se escuchen los cánticos de las tribunas».

**Por qué se tildaba.** Se sumaban tres cosas:
1. **La medición costaba más que el juego.** El panel pedía en cada cuadro la memoria en uso (`GC.GetTotalMemory`), y en la web eso recorre todos los objetos del juego uno por uno: el 56 % del procesador (`major_iterate_objects`, visto con un perfil). Un partido común no lo hace. Ahora cuenta los bytes asignados, que es gratis, y la memoria que muestra es la que ocupa la página.
2. **Corría con la calidad completa fija**, sin la calidad automática que hace fluido al partido común. Ahora mide lo mismo que se juega: arranca con lo que el teléfono ya aprendió, se sigue acomodando y el informe dice en qué paso quedó.
3. **No avisaba nada.** Armar el estadio congela la pantalla (1,2 s en la nube; más en un A13). `LoadingScreen` muestra «PREPARANDO EL PARTIDO…» antes de empezar cualquier partido, y la prueba dice qué porcentaje lleva y cómo salir. Dura un minuto y medio en vez de cinco.

Medido en la nube, sin dibujar: 0,6 ms de procesador por cuadro contra 1,4–1,9. **El tilde no se pudo reproducir acá tal cual** (esta computadora la terminaba): son las causas medidas, falta confirmarlo en el A13. `Web/sesion.js rendimiento` la juega entera en cada entrega; antes no se probaba sola.

**Cánticos.** En la página no había ninguno: las grabaciones de La 12 y las canciones quedaron afuera a propósito (D-215) y el juego no tenía con qué reemplazarlas. Además el murmullo estaba grabado a −36 dB y sonaba al 16 %. Ahora:
- Tres **cantos propios** (`Resources/Audio/canto_*.ogg`, 207 KB) hechos con `Tools/ChantMaker/cantar.py`: 44 voces sintetizadas, cada una con su timbre, afinación y demora, más bombo, redoblante, platillo y eco. Melodías nuevas y sílabas que sirven para cualquier club («dale», «vamos», «oh», «lo»). Se repiten sin corte 50 s y se encadenan con el fundido de siempre.
- Suenan solo si faltan las grabaciones: en Unity siguen La 12 y el repertorio del usuario.
- El murmullo subió 15,5 dB en el archivo.

Grabando lo que sale por el parlante en Chromium, un amistoso pasó de −31,5 a −21 dB, con canto continuo. Nadie los escuchó todavía: se controló la señal, no el gusto.

## D-226 · Los temas de las hinchadas del repositorio también suenan en la página — Aceptada (pedido del usuario, 25/12/2026)
«Respecto a los cánticos me refería a las canciones que están cargadas en el repo, para boca y para los demás equipos». Cambia lo que D-215 dejaba afuera y corrige el alcance de D-225.

- Los 17 temas (4 de La 12 y 13 del repertorio general, 13 MB) van **al lado** de la página, en `cantos/`: no caben adentro (tope de 16 MB). `Web/bundle.py` los copia a `Builds/cantos/` y anota la lista. El juego baja el que suena y el siguiente; los demás, cuando toquen. Se decodifican a 24 kHz para ocupar la mitad de memoria.
- Mismas reglas que en Unity: con Boca de local, tres de cada cuatro son de La 12; con otro club, solo el repertorio general.
- Mientras un tema baja, el fundido lo espera. Si no llega (sin internet), los cantos propios de D-225 cubren el resto del partido.
- **Privacidad**: son grabaciones de terceros que aportó el usuario, algunas comerciales. Se suben solo porque la página es privada y de uso personal: no se comparte ni se hace pública.

Probado en Chromium grabando la salida: el tema suena, el siguiente entra sin silencio, y con Vélez de local no aparece ninguno de La 12. `Web/sesion.js cantos` lo controla con y sin internet. Los archivos en la página de claude.ai y el A13 solo los puede confirmar el usuario.

## D-227 · El juego se llama «Fútbol de Primera» y el inicio va centrado — Aceptada (pedido del usuario, 25/12/2026)
«Llama al juego fútbol de primera. El inicio debe estar centrado, xq esta perfilado a la izquierda». Reemplaza el nombre de D-17.

- **Nombre** nuevo en la portada de la página, el menú, los avisos, la pestaña y el ícono del teléfono (APK, sin probar en Unity). El modo «Potrero 3 contra 3» no cambia: ahí es el lugar donde se juega.
- **Siguen diciendo POTRERO, a propósito**, los nombres internos, de archivos y de carpetas (el guardado del navegador, la marca de la copia de progreso, `Documentos\POTRERO`, `POTRERO.exe`). Cambiarlos podría dejar sin encontrar las partidas guardadas y las copias ya descargadas. Por lo mismo, el nombre del producto de Unity cambia solo mientras se arma la APK.
- **Inicio**: título, botón, texto y botones de progreso centrados en la portada, con las bandas en espejo; en el menú, título y lema centrados sobre las baldosas y sin el rótulo «INICIO» de la derecha. Las medidas de la portada salen del recuadro del juego y no de la ventana, así con el teléfono parado queda igual.

## D-228 · El arquero no persigue al delantero y se tira a los pies una sola vez — Aceptada (pedido del usuario, 25/12/2026)
«En el entrenamiento, el arquero rival barre al delantero y lo persigue así hasta la mitad de la cancha». Reproducido: salía hasta 17,9 m de su arco (el medio está a 20) y pasaba hasta 12,7 s seguidos deslizándose acostado. Eran tres causas:

- **Distancia**: la cancha cerrada usaba los 15 m de la grande. Ahora `KeeperRushDistance` es 9 m ahí; en cancha de 11 no cambia.
- **No abandonaba**: si el rival se aleja del arco (`KeeperGiveUpSpeed`, `KeeperGiveUpFacing`) deja de salir y vuelve. Vale para todas las canchas.
- **Pose**: el gesto de tirarse a los pies (`PlayerAction.Rush`) se mostraba durante toda la corrida. Ahora corre de pie y se tira solo al disputar la pelota: si falla, queda en el lugar `SmotherSeconds` (1,15 s) hasta levantarse, y el delantero no lo arrastra al pasar.

Mano a mano jugado por una persona simulada (12 semillas, antes → ahora): derecho al arco 31 % → 35 % de gol; remate a 7 m 31 % → 24 %; remate a 4 m 19 % → 19 %; amagar al costado 0 % → 45 %. En cancha de 11 (400 partidos) los goles por partido casi no se mueven (ver `BALANCE.md`).

La prueba de giros del poseedor medía solo 90 posesiones y tres casos la volteaban: ahora mide el triple con el mismo límite (con 2.900 posesiones: 1,37 % antes, 1,49 % ahora).

La frase del menú pasa a «Liga argentina · Carrera y partidos».

## D-229 · El partido entra en la memoria del teléfono y el teclado va en el mismo sentido que el juego — Aceptada (pedido del usuario, 25/12/2026)
Dos errores vistos en el Galaxy A13, en la página. **«estadio: OutOfMemoryException»** al entrar a un partido de la carrera. Reproducido con una carrera nueva y la memoria limitada a 304 MB: faltaba en el primer partido, que pedía 396.

- **Causa**: la foto de la hinchada viste a cada persona con el cuerpo real, y todas esas mallas (57 MB), más las del estadio y los jugadores, quedaban enteras en la memoria del programa además de en la placa gráfica (82 de los 118 MB en uso eran copias).
- **Arreglo**: cada malla terminada llama a `Mesh.UploadMeshData(true)`: pasa a la placa y suelta la copia, antes de armar la siguiente. En la web, además, lo mismo con las texturas que el juego no vuelve a leer. Vale también para Unity (es lo que hacen los modelos importados con «Read/Write» apagado). Nada cambia a la vista.
- **Máximo declarado**: 512 MB en vez de los 2 GB de fábrica, y 128 al abrir. Un V8 de 32 bits intenta reservar el máximo entero; en el emulador ARM, con el espacio de direcciones casi lleno, con 2 GB la memoria crecía hasta 304 MB y con 512 hasta 400 o más.
- **Medido** (carrera nueva, dos partidos seguidos): 396 MB → 184, y el segundo partido no suma. No medido en el A13.

**Teclado de costado**: la app de Claude deja el teléfono parado y el juego se dibuja acostado, pero el teclado de Android sale parado y tapaba el campo. En ese caso la página usa un teclado propio acostado como el juego (`keys` en `Web/host.js`): letras, eñe, acentos, guion y apóstrofe; lo que ya estaba escrito queda marcado y la primera letra lo reemplaza. Con el teléfono de costado sigue el teclado del teléfono.

`Tools/build-web.sh --probar` suma los planes `memoria` y `teclado`, y corre todos con un límite de 256 MB.

## D-230 · La entrada de los equipos: manga, recibimiento, saludo de capitanes y arenga — Aceptada (pedido del usuario, 25/12/2026)
«Rediseña la entrada de los equipos, hazla más emocionante y auténtica». Reemplaza la de D-116 (salían trotando de un cajón, posaban y corrían a sus puestos). Es un guion de nueve tomas con corte, como una transmisión; un toque la salta en cualquier momento.

| Toma | Qué se ve | Segundos |
|---|---|---|
| Caras | Adentro de la manga: los dos equipos en fila, la cámara pasa entre ellos y uno se persigna, otro salta, otro se acomoda | 2,7 |
| Espaldas | Desde atrás, con los nombres y dorsales, hacia la luz de la cancha | 2,3 |
| Salida | A ras del césped: el árbitro con la pelota en las manos, los capitanes saludando, bengalas, humo y papelitos | 4,6 |
| Popular | El telón que se despliega y la hinchada saltando; aparece la franja con los dos clubes | 3,2 |
| Aérea | Los dos equipos caminando a formarse a cada lado de los árbitros | 2,9 |
| Formaciones | Línea por línea, con los carteles de siempre | hasta 11,5 |
| Sorteo | Los capitanes se dan la mano y el árbitro tira la moneda | 3,4 |
| Arenga | La ronda del local, por fuera y desde el piso mirando hacia arriba | 3,4 |
| A la cancha | Corren a sus puestos y la cámara baja a la del partido | 3 |

Dura 37 s (antes 41,5).

- **Partes**: `EntranceScript` (guion, lugares y cámaras; cuentas puras), `EntrancePoses` (gestos), `InflatableTunnel` (la manga con los colores del local; reemplaza al cajón también en la salida del final), `PaperRain` (papelitos) y `MatchView.Entrance`. Todas las cifras están en `ViewTuning.Entrance` y en la sección `Entrance` de `view_tuning.json`.
- **Sonido**: adentro de la manga la hinchada se oye apagada y se escuchan los tapones; al salir estalla la cancha. Usa el tema del local si está.
- **Se mantiene lo pedido antes**: sin niños de la mano (D-120), sin nombres flotando ni marcador viejo (D-116), firmes y con los brazos abajo al formarse (D-101), toda la hinchada del local (D-54). La pelota tiene su tamaño real en estas tomas (en el partido se dibuja agrandada).
- **Papelitos pegados a la cámara**: los del comienzo (se notaba en el 3 contra 3) tapaban media pantalla; ahora se achican al acercarse.
- **Medido** (página completa, sin placa de video): 0,3 a 0,8 ms de programa por cuadro (antes 0,3 a 0,7) y 269.000 triángulos en la toma más cargada (antes 258.000). Solo los jugadores más cercanos llevan todo el detalle (`DetailShare`): sin eso eran 396.000. Memoria: 184 MB tras dos partidos, igual que en D-229.
- `Tools/build-web.sh --probar` suma el plan `entrada`: la mira entera sin tocar nada y exige que presente a los dos equipos y termine sola.
- **Sin ver** en el Galaxy A13 ni en Unity.

## D-231 · La música de los menús del repositorio también suena en la página — Aceptada (pedido del usuario, 26/12/2026)
«Fíjate la música del juego, para que uses la que está en el repo». En Unity ya sonaban las siete canciones (D-51); la página traía una sola, la de 44 segundos, y la repetía. Magalenha y las cinco de Baila Nova quedaban afuera desde D-215 y no caben adentro.

- Las seis van **al lado**, en `musica/` (15 MB), como los cánticos (D-226): se bajan de a una, cuando van a sonar. `music_menu` sigue adentro y suena si las otras no llegan.
- **Se leen de a poco** desde el archivo comprimido, con un reproductor de la página. Descomprimida entera, como los cánticos, Desafinado (8 minutos) ocuparía 46 MB.
- `GameAudio`: si una canción no se puede cargar pasa a la siguiente encendida; si falla una vuelta entera, espera 20 s. Antes se quedaba en silencio.
- **Privacidad**: igual que en D-226, son grabaciones de terceros que aportó el usuario; se suben solo porque la página es privada.

Probado en Chromium escuchando la salida (`Web/sesion.js musica`): suenan las seis, una tras otra, y sin internet la de adentro; también dentro de un marco aislado como el de claude.ai. Falta oírla en el A13.

## D-232 · Un partido a medias se retoma donde quedó — Aceptada (pedido del usuario, 26/12/2026)
Si entraba una llamada el partido quedaba en pausa, pero si el teléfono cerraba la página había que jugarlo de nuevo.

- **No se guarda la foto del partido, se guarda lo que se hizo** (desde D-246, las dos cosas): la semilla, los equipos tal como salieron y cada orden de la persona (joystick, botones, cambios, táctica, gritos, charlas). Al volver se arma el mismo partido y se repite lo jugado sin dibujarlo. El motor es determinista, así que queda exactamente igual, y no hay que guardar a mano los cientos de datos internos del motor.
- `MatchTape` graba y repite: **toda orden de la persona pasa por ahí**, nunca directo a `_engine` (una prueba revisa `MatchScreen` y `TacticsPanel`). `MatchBookmark` es el archivo: unos 140 KB en un partido entero, 200 si llega a los penales. Al terminar de repetir se compara `StateHash`; si no coincide (el juego se actualizó), se avisa y el partido se juega de nuevo.
- **Se guarda** al ir a segundo plano, al terminar y cada 20 s en la primera pelota parada. Hay uno solo, el último.
- **Al abrir el juego** aparece un aviso con el resultado y el minuto. En los amistosos se sigue o se descarta. En la carrera y el torneo se puede dejar para después: el botón de ese día pasa a decir SEGUIR PARTIDO y va directo. Siempre vuelve en pausa.
- `partido.curso` no va a la copia de la cuenta ni a la del archivo: con otro procesador los decimales pueden redondear distinto. Se borra al terminar o abandonar el partido, al simularlo o al borrar la partida.
- El entrenamiento, la prueba de rendimiento y la galería no se retoman.
- **De paso**: el toque para saltar la espera en una pelota parada (D-146) nunca llegaba al motor; ahora llega, y solo cuenta en una parte libre de la pantalla (ni un botón ni el joystick). La ayuda del saque ya no se lee detrás de la pausa.

Probado con `MatchTapeTests` (partidos al azar cortados en seis momentos, incluidos el alargue y la tanda de penales: terminan igual que el original) y en Chromium cerrando la página en pleno partido (`Web/sesion.js retomar` y `pendiente`). **Sin probar** en el A13 ni en Unity.

## D-233 · Los sonidos y las imágenes que pesan van al lado de la página — Aceptada (pedido del usuario, 26/12/2026)
La página no puede pasar de 16 MB (16.777.216 bytes) y quedaban 54 KB: no entraba nada nuevo.

- Salieron cinco archivos a `recursos/`: el ambiente y el grito de la tribuna, `music_menu` y las dos texturas de la cancha cerrada (1,2 MB, que adentro ocupaban 1,6). **Se bajan mientras la página abre**, a la vez que el motor, con tres intentos cada uno.
- **Solo va afuera lo que el juego sabe reemplazar** si no llega: hinchada sintética, piso liso, otra canción. El motor, los datos, los cuerpos y los movimientos siguen adentro, así que la página abre igual. `Athlete/detail` (756 KB) queda adentro a propósito: sin esa imagen los jugadores vuelven al cuerpo simple.
- Reemplaza lo dicho en D-231: `music_menu` ya no viene adentro, pero se baja al abrir y queda en memoria, así que sigue sonando si después se corta internet.
- `bundle.py` dice cuánto lugar queda y avisa si baja de 512 KB. Si hace falta más: el motor (`dotnet.native.wasm`) ocupa 6,9 MB.

Probado en Chromium con los archivos y sin ninguno (`Web/sesion.js recursos`).

## D-234 · Salir campeón se festeja en la cancha — Aceptada (pedido del usuario, 26/12/2026)
Ganar un título terminaba igual que cualquier partido: los equipos se iban al vestuario y el campeonato se leía en un mensaje. Ahora la fiesta ocupa el lugar de esa salida.

- **Ocho tomas, unos 30 segundos**: abrazo del plantel, el capitán agarra la copa, la levanta (papelitos, humo, bengalas), el DT la levanta con el equipo alrededor, vuelta olímpica de costado y de frente, el equipo cara a cara con su hinchada, y la foto. Un toque la salta (los primeros instantes no cuentan, para que no se la coma el último pase).
- **Cuándo**: lo dice el núcleo (`CareerSession.TitleWith`), con el resultado recién terminado: final de copa, de la fase final del Apertura o el Clausura, Trofeo de Campeones, copa continental, o un torneo por puntos que queda asegurado aunque falten fechas (una sola vez). El ascenso y los amistosos no cuentan. En la cancha cerrada no hay ceremonia.
- **Si se gana de visitante**, la tribuna es del dueño de casa (D-54): se queda muda y con las manos en la cabeza, no suena su canción y se saltea la toma con la hinchada. De local la gente salta y canta.
- **La copa, el arco inflable y el podio son un diseño propio**, con los colores del campeón; no imitan ningún trofeo real.
- **Partes**: `ChampionScript` (guion, lugares y cámaras; cuentas puras), `ChampionPoses` (gestos), `ChampionStage` (podio, arco, copa), `SolidBuilder` (piezas simples en una sola malla), `ChampionCard` (cartel y flash) y `MatchView.Champions`. Las cifras están en `ViewTuning.Champion` y en la sección `Champion` de `view_tuning.json`.
- **Correr con los brazos en alto**: el torso de un gesto ya no sigue la inclinación de la carrera (`ActSteady`); antes los brazos terminaban apuntando hacia adelante.
- **Medido** (página completa, sin placa de video): 0,5 a 0,9 ms de programa por cuadro y hasta 208.000 triángulos, menos que la entrada de los equipos (269.000). La página pesa 15,2 millones de bytes.
- **Probado** con `CareerTitlesTests` y en Chromium: `Web/sesion.js campeon` (entera y salteada; va en `--probar`) y `titulo`, que juega el modo Torneo ganando todos los partidos: la fiesta salió en la fecha 14, al asegurar el Apertura, y en ninguna otra. `titulo` tarda más de un minuto y se corre aparte.
- **Sin ver** en el Galaxy A13 ni en Unity.

## D-235 · El final del partido cuenta cómo terminó — Aceptada (pedido del usuario, 26/12/2026)
Ganar un clásico en el último minuto y empatar un amistoso terminaban igual: saludo en dos filas junto a la banda y salida al vestuario, casi siempre fuera de cuadro. Ahora, después del pitazo, hay entre una y cuatro tomas que dependen del resultado (de 4 a 15 segundos). Un toque las salta.

- **Lo decide el núcleo** (`MatchEnding.Read`, con el partido terminado): quién ganó (en una eliminatoria, quién sigue), qué tuvo de especial y con qué ánimo quedó cada equipo. Por orden: penales, gol decisivo desde el minuto 85, remontada de dos goles, clásico, eliminatoria, goleada por cuatro. Los límites están en `Ending`, en `match.json`. No usa el azar ni cambia el partido: el equilibrio es el mismo.
- **Las tomas** (`EndingScript`):

| Cómo terminó | De local | De visitante |
|---|---|---|
| Triunfo sobre la hora, por penales, dado vuelta, clásico o eliminatoria | montonera, banco abrazado con el DT, saludo de la mano a la popular, los mismos de frente | montonera, banco, la tribuna muda, media ronda saltando delante de ella |
| Triunfo común o goleada | saludo a la popular y de frente | media ronda y saludo con el rival |
| Empate sobre la hora a favor | montonera y aplauso a la gente | montonera y saludo con el rival |
| Empate | saludo con el rival y aplauso a la gente | saludo con el rival |
| Derrota común | uno sentado en el césped y otro que lo consuela; aplauso a la gente | lo mismo, y saludo con el rival |
| Derrota que duele | el que se sienta, la protesta al árbitro (clásico, sobre la hora o eliminatoria) y la tribuna que sufre | el que se sienta y la protesta |

- **En la cancha cerrada** va solo la primera toma, con la cámara más cerca y sin árbitro. Si se gana un título sigue la fiesta de D-234. El entrenamiento y la prueba de rendimiento no cambian.
- **La gente** es del dueño de casa (D-54). Hay hinchas de cerca que ahora también saben sufrir y aplaudir (`CrowdFeeling`). El sonido suma una silbatina y un aplauso sintetizados: se chifla cuando el local pierde un partido que duele y también **durante el partido, pidiendo la hora**, si gana por uno en el tiempo agregado.
- **Un cartel** al pie muestra escudos, resultado y una frase («¡El clásico es de Boca Juniors!»), con textos en los dos idiomas. La rivalidad de los amistosos y torneos sale del archivo de equipos solo para esto: no se la pasa al partido.
- **El árbitro ya no es una miniatura.** En el 11 contra 11 los jugadores se agrandan un 22 % y los árbitros habían quedado en tamaño real. La explicación que se dio antes (que se veía chico por estar lejos) era incorrecta. Los DT siguen en tamaño real, como los suplentes del banco.
- **Medido** (página sin compilar por adelantado, sin placa de video): hasta 153.000 triángulos, contra 208.000 de la fiesta de campeón.
- **Probado** con `MatchEndingTests` y en Chromium con `Web/sesion.js final`, que va en `--probar`: tres finales enteros hasta el resumen y dos salteados. `--probar` corre ahora de a diez navegadores: con los veinte a la vez se agotaba la memoria de la computadora. El sonido se midió con un analizador de frecuencias.
- **Sin ver** en el Galaxy A13 ni en Unity.

## D-236 · La banda sale del hombro izquierdo — Aceptada (corrección del usuario, 26/12/2026)
La banda de River bajaba del hombro derecho del jugador. En las fotos de camisetas que subió el usuario (River y las dos de Banfield) y en el escudo baja del **hombro izquierdo a la cadera derecha**, adelante y atrás.

- **Causa**: en el modelo, la izquierda del jugador es −X. La banda y las mitades se habían escrito pensando en la derecha de quien mira.
- **Corregido** en el cuerpo real, el de reserva, la camiseta de los menús (`KitSprite`), banderas, trapos y telones (`BannerArt`) y el escudo dibujado (`ClubCrest`). Alcanza a River, Banfield, Vasco da Gama y Danubio.
- **Mitades (Newell's)**: tenía el mismo error, solo en la cancha. El negro va del lado izquierdo del jugador, como en la foto.
- **Escudo del pecho y número**: ahora la banda les pasa por debajo, y del mismo color se perdían. Las camisetas con banda usan tinta neutra (negra en River), con su contorno.
- **Probado** con `Tools/SkinCheck` en los dos cuerpos: mide de qué lado cae el color. Fallaba antes de la corrección.

**Prueba de rendimiento en el Galaxy A13** (página, versión del 26/12 anterior a D-235; captura del usuario): 29,7 FPS de media con límite de 30, fotograma medio 33,4 ms y p99 33,5 ms, sin recolecciones de basura, con las 15.606 personas del público. Calidad Media con el regulador en el escalón 1 (render al 78 %, sin suavizado de bordes). Cumple el número de B2 (p99 ≤ 40 ms), pero en una prueba de un minuto y no de cinco. Las asignaciones (8,9 KB/s) siguen sin llegar a cero (B3).

## D-237 · Camisetas que no se confunden, la V de Vélez y nombres que se leen — Aceptada (pedido del usuario, 26/12/2026)
Cuatro correcciones de aspecto. No cambian el juego, el balance ni las partidas guardadas.

**1. La V.** En la cancha, las banderas y el escudo dibujado salía como una «Λ». Ahora baja de los hombros y se junta en el pecho, como en la foto que subió el usuario, y no pasa por la espalda para que se lea el número. El escudo del pecho usa tinta neutra, porque la V le pasa por debajo.

**2. Camisetas que se confunden** (`KitContrast`, en el núcleo).
- **Antes** se comparaba solo el color principal. No veía que rayas rojas y blancas son iguales a rayas blancas y rojas (Estudiantes–Barracas, Unión–Barracas), y a veces cambiaba al rival por una camiseta peor (Boca–Talleres: los dos oscuros).
- **Ahora** cuenta los dos colores y cuánta tela ocupa cada uno. La diferencia es cuánto habría que cambiar una camiseta para que quede con los colores de la otra; desde 0,5 se distinguen.
- **Orden**: titulares si se distinguen; si no, cambia el visitante; si no alcanza, el local; al final, los dos. Si nada alcanza, la combinación más clara. En un amistoso se respeta lo elegido mientras se distinga y la pantalla avisa quién cambia.
- **Por qué 0,5**: deja a los clásicos con sus titulares (Estudiantes–Gimnasia da 0,53) y separa los pares iguales, que dan menos de 0,1. En los 870 cruces entre los 30 equipos de Primera siempre hay una combinación desde 0,5; con la regla anterior y las mismas camisetas, 142 quedaban por debajo.
- **Límite conocido**: Estudiantes–Barracas da 0,71, pero los dos llevan rojo. La alternativa era cambiar también al local.

**3. Cinco camisetas según las fotos del usuario**: Vélez suplente (azul noche con la V azul), Huracán titular (mangas rojas), y Lanús, Sarmiento y Godoy Cruz suplentes (blancas lisas).

**4. Nombres** (`TeamDefinition.CommonName`, `CardName`). Los clubes con nombres de más de 15 letras mostraban la sigla dos veces. Ahora llevan un nombre común en los datos: «Gimnasia (Mza.)», «Estudiantes RC», «Ind. Rivadavia». El nombre completo no cambia, porque la carrera busca a los clubes por él.

**Encontrado al probar: la tela se abría.** Al cortar la camiseta por el borde del diseño, un triángulo se partía y su vecino no; con el cuerpo doblado se veía una raja. Con la V había entre 1,4 y 2,8 m de costura abierta, y con rayas o franja entre 0,3 y 0,5 m, en la unión con las mangas. Ahora el corte se decide borde por borde, así los dos vecinos coinciden.

**Probado**: 1017 pruebas del núcleo (todos los cruces de Primera, nombres únicos y que entran). `Tools/SkinCheck` mide la forma de la V y que ningún diseño deje costuras abiertas; las dos mediciones fallaban antes. Fotos en la versión web. Sin ver en el A13 ni en Unity.

## D-238 · Camisetas y escudos más vivos — Aceptada (pedido del usuario, 26/12/2026)
«Haz las camisetas y los escudos más vivos.» Solo cambia el aspecto: ni el juego, ni el balance, ni las partidas guardadas.

**1. Escudos** (`CrestArt`, nuevo). Antes eran catorce rectángulos planos. Ahora es un dibujo con silueta curva, marco de metal con bisel, el diseño de la camiseta adentro, brillo de esmalte y una cinta con las siglas.
- Usa solo los colores del club: sigue siendo un escudo de fantasía, no el real (D-12). Donde el usuario puso su imagen (`CrestLibrary`), se ve la suya.
- El marco es del segundo color si es un color vivo; si es blanco o negro, plateado.
- Por debajo de 40 de alto no lleva siglas, que eran una mancha: va una versión de marco grueso que se reconoce en miniatura.

**2. El escudo del pecho es el del club, a color** (`ChestCrests`, nuevo). Antes era uno de seis dibujos genéricos en una sola tinta.
- Una textura compartida de 384×192 con ocho lugares; cuando faltan, se reusa el que hace más que nadie pide. El material de los jugadores sigue siendo uno solo.
- Lo llevan titulares, arqueros, suplentes con camiseta o buzo y el DT de buzo. Los árbitros llevan una insignia negra y dorada.
- En Unity llevaba el escudo dibujado aunque el club tuviera la imagen del usuario; lo cambió D-239.

**3. Camisetas de los menús** (`KitSprite`). De 160×115 a 240×172 píxeles, con volumen, pliegues, costuras, cuello cerrado por detrás y un filo de luz para que las oscuras no se pierdan en el fondo. La forma y la luz se calculan una vez para todas y después cada club solo pone sus colores.

**4. Color** (`KitColors.Vivid`, ajustable en `view_tuning.json`, sección `Kit`). Cada color de club se acerca a su versión pura y se aclara apenas, con el mismo tono. El blanco, el negro y los grises no cambian. Los datos de los equipos quedan como estaban, tomados de las fotos.
- La elección de camisetas (D-237) ahora compara los colores que se ven. Con los viejos, tres cruces con equipos del ascenso quedaban por debajo de 0,5. En los 870 de Primera, el mínimo es 0,51.
- Al retomar un partido se leen los colores ya realzados, sin aplicar el realce dos veces.

**5. En la cancha.** La tela conserva su color a contraluz, donde se apagaba casi a negro. El número va en blanco o negro cuando lo cruza una franja: el amarillo de Boca se perdía sobre la suya.

**Probado**: 1017 pruebas del núcleo, `Tools/SkinCheck` con los dos cuerpos y la página completa con `--probar` y `--arm`.
- **Costo**: dibujando por software el peor plano (jugadores de cerca), 81,3 ms contra 80,6 sin el escudo ni el cambio de la tela, cerca del 1 %.
- **Memoria**: 184 MB tras dos partidos, igual que antes. La primera versión llegaba a 221: los moldes de los escudos se guardaban con decimales y cada dibujo pedía un borrador nuevo. Ahora son bytes y el borrador se reutiliza.
- **Sin ver** en el Galaxy A13 ni en Unity.

## D-239 · En Unity, el pecho lleva los escudos que subió el usuario — Aceptada (pedido del usuario, 26/12/2026)
«Sí, que lleven en el pecho los escudos que subí.» Donde hay imagen en `MisEscudos` (49 clubes), los jugadores, los suplentes y el DT de buzo llevan esa; en los demás clubes sigue el escudo dibujado de D-238. **En la página no cambia nada**: las imágenes del usuario no van ahí.

- **Lectura** (`ChestCrests.Read`): Unity importa las imágenes sin permiso de lectura y comprimidas, así que la placa la copia a una textura temporal y de ahí se leen los píxeles. No depende de cómo esté importada la imagen. Pasa solo cuando aparece un club nuevo (al elegirlo o al armar el partido), nunca durante el juego.
- **Encaje** (`CrestFit`, nuevo): saca los márgenes transparentes, centra el escudo lo más grande posible sin deformarlo y lo achica promediando.
- **Restos del recorte**: las imágenes tienen puntitos sueltos alrededor. Se borra toda pieza suelta menor al 1,2 % de la principal. En las 49, el resto más grande mide 0,9 % y la estrella más chica, 1,7 %. Los archivos del usuario no se tocan, y en los menús se ven como están.
- Si la imagen no se puede leer o está vacía, queda el dibujado.
- En el editor de camisetas, el escudo de imagen no cambia con los colores; el dibujado sí.

**Probado**: `Tools/SkinCheck` revisa el encaje (proporción, centrado, margen, bordes, estrella y restos). Las 49 imágenes, por el mismo código, encuentran su club y no pisan a los demás. Compila contra las librerías de Unity 2021. **Sin ver** en Unity ni en el Galaxy A13: la copia a través de la placa es lo único que aquí se reemplazó por una equivalente.

## D-240 · Cabecear los centros de jugada, córner y tiro libre — Aceptada (pedido del usuario, 26/12/2026)
«Permite cabecear cuando reciben un centro de jugada, corner o tiro libre.» Antes casi no se podía: en un tiro libre nunca, y en un córner según el lado que se atacara.

**Causas encontradas.** El motor calculaba la caída sin el freno del aire (en un córner erraba hasta 10 m), así que el jugador elegido esperaba donde la pelota no caía. El efecto del córner salía hacia un lado u otro según el arco. En los tiros libres nadie iba al área.

**Cómo queda, para la persona**
- **Mientras viene el centro**, un aro en el césped marca dónde cae, el botón TIRO pasa a decir **CABEZAZO** y la cámara encuadra el área y el arco. La orden se puede dar antes de que llegue: queda guardada.
- **TIRO** cabecea al arco, **PASE** la baja a un compañero. Sin apretar nada, nadie cabecea: la controla (D-112). Defendiendo, cualquier botón de patear o PRESIÓN la despeja.
- **El centro** busca al compañero mejor ubicado para cabecear, donde va a estar cuando caiga. En un córner o tiro libre, sin tocar el joystick, un toque va al mejor ubicado y cargar el botón, al que está más lejos; con el joystick se elige el lugar, como siempre.
- **Tiro libre a menos de 40 m**: la escena se corta y los jugadores ya están en el área, como en los córners (D-215). Si hubo tarjeta, primero se ve.
- **El salto**: el que cabecea despega lo que le falta para llegar a la pelota (hasta 46 cm). La animación lo hacía parado.

**Medido** (400 jugadas de cada una, contra una defensa de la máquina): llega a cabecear en 44 % de los centros abiertos, 44 % de los córners y 55 % de los tiros libres (antes 9–24 %, 0–31 % y 0 %). Terminan en gol 12–18 %, 7–12 % y 19–24 %. La pelota se toca a unos 20 cm de la cabeza; antes, a 60–85.

**Equilibrio entre máquinas** en `Docs/BALANCE.md`: casi igual. La prueba de los cien partidos apuntaba a 2,5 goles, un valor viejo: ahora al medido, 2,75.

## D-241 · Tiro y pase de primera, sin acomodarse — Aceptada (pedido del usuario, 26/12/2026)
«Perfecciona el tiro o pase de primera, sin tener que esperar a acomodarse o recibir bien la pelota.»

- **Vale apretar antes**: con un pase o un centro en viaje hacia el jugador, el botón (apretado o mantenido) queda en espera hasta 3 s y sale **en el primer contacto**, con la fuerza cargada hasta ahí. Con la pelota suelta, sin un pase propio en viaje, la orden no se guarda: así no vuelve el pase que salía solo (D-112).
- **Va a buscarla**: el jugador se mueve al punto donde se cruza con la pelota, aunque el joystick apunte al arco para dirigir el tiro. Antes, apuntar lo alejaba de la pelota.
- **De aire**: si viene entre la rodilla y el pecho, es volea; más alta, cabezazo.
- **Cuesta algo**: el error es mayor cuanto más rápida venga la pelota, cuanto más haya que girar y cuanto menos técnica tenga el jugador.
- Si se aprieta después de recibir, el control de la persona dura 0,03 s: sale casi enseguida.

**Medido** (400 pases por caso): sin joystick sale de primera entre el 83 y el 98 % (antes 0–85 %); con el joystick apuntando al arco, entre el 58 y el 94 % (antes 0–3 %), salvo el pase muy lento, que se lo lleva el rival. Todo en `MatchConfig.FirstTime` y `Data/balance/match.json`. Archivo nuevo: `MatchEngine.FirstTime.cs`.

**Partidos a medias**: uno guardado con la versión anterior no se puede retomar, porque el motor cambió. La carrera no se toca.

## D-242 · Los escudos de los menús, sin puntitos — Aceptada (pedido del usuario, 26/12/2026)
«Limpia también los puntitos de los escudos en los menús.» Los escudos que subió el usuario ahora se limpian una sola vez, al mostrarse, y de ahí los usan los menús, la carrera y el pecho (`CrestLibrary.Find`, `CrestFit.Clean`). **Los archivos no se tocan**, y si se reemplaza uno, se limpia solo.

- Además de las piezas sueltas (D-239), se borran las motitas unidas al escudo por píxeles casi transparentes: las piezas se cuentan solo con píxeles firmes. Las estrellas y los laureles quedan.
- De los 49 escudos, 44 tenían algo que borrar. Tarda hasta 3 ms por escudo en la máquina de pruebas, más la lectura desde la placa. La galería cuenta los escudos sin limpiarlos.
- Los bordes dentados son del recorte de unas hojas chicas (40–60 píxeles por escudo): eso solo mejora con imágenes más grandes.
- La página no cambia: ahí van los dibujados. **Sin ver** en Unity.

## D-243 · Festejos: abrazos que cierran y sombras que apoyan — Aceptada (pedido del usuario, 26/12/2026)
«Pule las sombras y los movimientos en los festejos, se abrazan y los brazos quedan sin cerrarse.» Los abrazos eran una pose fija: los brazos quedaban en el aire si el otro no estaba justo donde la pose lo suponía.

**Abrazos** (`HugCircle`, `HugArms`, `MatchView.Hugs`)
- Cada brazo busca al compañero que tiene de su lado y **lo rodea de verdad**: el hombro, el codo y la muñeca se acomodan en cada cuadro hasta que la mano queda apoyada en la espalda del otro, con la palma plana.
- Un brazo va por arriba del hombro y el otro por abajo. Si por abajo atravesaría las costillas, va por arriba. Si sobra brazo, la mano sigue por la espalda, para que el codo no salga en punta; si no llega, descansa en el hombro.
- Vale para la ronda del gol, los dos amigos, el DT con el suplente, la montonera del campeón, los finales y el saludo con el rival. Al cambiar de compañero, primero baja el brazo.
- En el núcleo: cada compañero toma el lugar más cercano, sin cruzarse, y los que esperaban al lado **trotan** esos dos pasos (`CloseFactor`) en vez de salir en un pique, inclinados; en 3 contra 3 los dos lo abrazan de frente y no por la espalda; los amigos primero frenan y se miran, y recién ahí se abrazan.
- Los gestos entran y salen suaves (`PlayerModel.Act`).
- Mientras el goleador hace su gesto, cada uno espera en el lugar que tiene más cerca (`TakePlaces`) y primero llega y después se da vuelta: antes cruzaban por el medio o caminaban de costado.
- A paso lento el cuerpo no se inclina en el giro (`PlayerModel.PartyLean`): uno que daba dos pasos quedaba torcido como en un pique.
- En el corte a la tribuna, la gente de cerca ya aparece acomodada: antes, por un cuadro, las dos primeras filas se veían vacías (`LiveFans.Show`).

**Sombras** (`FootShade`, `Materials.SetShadowDepth`)
- Una **mancha suave bajo los pies**, que se achica cuando salta y crece si está en el piso: antes la figura parecía flotar. Es un cuadrado por persona, solo de cerca.
- La sombra proyectada ahora depende del clima: plena con sol, a la mitad con nublado, más clara con lluvia y algo más clara de noche. Antes era igual de dura siempre.

**Medido** en un programa aparte, con el cuerpo real: en las 7 formaciones del juego (ronda de 1 a 4, amigos, montonera de 4 y de 10) los brazos no entran en el cuerpo del otro (menos de 1 cm). En 60 rondas al azar, más desparejas, el promedio del peor brazo de cada una es 1,5 cm, y 3 pasan de 3 cm (máximo 7). Los valores están en `view_tuning.json` (`Hug`, `Shade`).

**Costo** en el festejo de un gol, en la computadora de desarrollo y contra la página anterior: de 0,4–0,9 a 0,3–1,0 ms por cuadro, los mismos triángulos y hasta 12 dibujos más. En el A13 no está medido.

**Visto** en la versión web, en todos esos casos. **Sin ver** en Unity ni en el A13.

## D-244 · Ajustes de los partidos en una carrera ya empezada — Aceptada (pedido del usuario, 26/12/2026)
«Permite cambiar la configuración de los partidos a una carrera ya empezada.» La dificultad, los minutos y la velocidad eran una sola para todo el juego: desde la carrera no se llegaba a ellas, y jugar un amistoso cambiaba las de la carrera sin avisar.

- **Cada carrera (y cada torneo) tiene los suyos** y se guardan con la partida (`CareerSession.MatchOptions`, sin cambiar el formato del guardado). Hasta que se tocan por primera vez valen los generales del menú principal: a nadie le cambia nada al actualizar.
- **Dónde**: en **OFICINA → Ajustes de los partidos** y en **«Antes del partido»**, con un botón que además muestra lo elegido; al volver, sigue la misma pantalla con las camisetas elegidas. En el torneo, que no tiene oficina, solo en la segunda.
- **Cuándo valen**: desde el próximo partido. Con uno a medias, los minutos y la velocidad cambian al seguirlo; la dificultad sigue siendo la del comienzo, porque el partido se retoma repitiendo lo jugado (D-232) y con otra no saldría igual. La pantalla lo avisa.
- En la misma pantalla, los **nombres** sobre los jugadores y la **introducción** de los equipos, que siguen siendo de todo el juego. El clima de la carrera sale del pronóstico y el resultado rápido no usa la dificultad.
- Al salir de la pantalla se guarda solo.

**Probado** en la versión web con el plan `ajustes` de `--probar`: se cambian antes de un partido, el partido los usa, siguen al cerrar y abrir la página, y un amistoso no los toca. Archivos nuevos: `CareerMatchOptions.cs` y `CareerMatchOptionsScreen.cs`. **Sin ver** en Unity ni en el A13.

## D-245 · Recepción de pases en movimiento — Aceptada (pedido del usuario, 26/12/2026)
«Muchas veces me muevo y no recibe por más que esté muy cerca de la pelota.»

**Causa.** Sin tocar el joystick, el que iba a recibir buscaba la pelota solo. Al tocarlo, corría a donde apuntaba el joystick **sin mirar la pelota**: con la pelota viniendo de atrás o de costado, un toque alcanzaba para que le pasara a medio metro. Medido con el mismo pase de 15 m, llegaba a su pie el 92 % quieto, el 74 % yendo hacia la pelota, el 29 % corriendo adelante, el 5 % en diagonal y el 0 % hacia los costados.

**Ahora** (`MatchEngine.Reception`):
- El joystick **elige en qué punto del camino de la pelota la recibe**, entre los que alcanza a llegar: para adelante la espera más lejos, hacia ella sale a buscarla. Si apunta a otro lado, va al punto más cercano a lo que pide.
- Si un rival llega antes a ese punto, sale a buscarla antes.
- **Pelota suelta a un paso**: el joystick más o menos en esa dirección se corrige hacia ella. No vale para los pases ni los tiros del rival, ni si la persona se aleja.
- Si la pelota ya le pasa por al lado, **estira la pierna** (1,25 m), y puede controlar un pase algo más fuerte, con más riesgo de que se le escape.
- Tiene un límite de tiempo desde el pase: no se queda corriendo delante de la pelota. En fuera de juego no la busca.
- Es solo para el jugador que maneja la persona. Sigue sin pasar nada que no pida (D-112), y la máquina no cambia.

**Medido** con el mismo pase: del 98 al 100 % en todas las direcciones, en 1,05 a 1,38 s. En partidos completos, con una mano al azar en el joystick contra la máquina, los pases que llegan a su destinatario pasan del 22 % al 66 % y los que corta el rival, del 63 % al 29 %. Una persona no juega al azar: esos números sirven para comparar, no para anticipar.

Valores en `Data/balance/match.json` (`Reception`). Pruebas: `ReceptionTests`. **Sin probar** con los dedos en el A13.

## D-246 · El partido pendiente sobrevive a las actualizaciones y a salir del juego — Aceptada (pedido del usuario, 26/12/2026)
«Quiero reanudar un partido pendiente y no me deja.»

**Causa.** Un partido a medias se retomaba **repitiendo lo jugado** (D-232), y eso solo da lo mismo con la misma versión del motor. Cada actualización que lo tocaba (los cabezazos y el tiro de primera, por ejemplo) dejaba el partido guardado sin salida y lo borraba. Reproducido: guardado con la página anterior y abierto en la nueva, contestaba «Ese partido ya no se puede retomar». Además:
- Salir desde la pausa borraba el amistoso, y el de la carrera lo simulaba, sin preguntar.
- Había un solo lugar: jugar un amistoso pisaba el pendiente de la carrera.

**Ahora**
- **Foto del partido** (`MatchEngine.Picture`): junto con lo jugado se guarda el estado (marcador, reloj, posiciones, cansancio, tarjetas, cambios, estadísticas). Primero se intenta la repetición exacta, que da el mismo instante. Si la versión cambió, sigue desde la foto: mismo minuto, resultado y jugadores, con la pelota parada para el que la tenía. En pausa avisa que el juego se actualizó.
- **Los guardados antes de esto**, que no tienen foto, también siguen: con el minuto, el resultado y los cambios y la táctica que hizo la persona, desde un saque del medio y con un cansancio estimado. No vuelven los goleadores, las tarjetas ni los cambios del rival.
- **Un pendiente por cada partida de la carrera, uno del torneo y uno de amistoso** (`MatchResume`). Al abrir el juego pregunta por el último; los demás esperan en su lugar.
- **Salir pregunta**: GUARDAR Y SALIR, ABANDONAR EL PARTIDO o SEGUIR JUGANDO. En la carrera, abandonar simula el resultado, y lo dice.
- Al entrar a Partido amistoso con uno pendiente, ofrece seguirlo o descartarlo.

**Probado** con `MatchTapeTests` (incluye un archivo de la versión anterior y cortes en juego, alargue y penales) y en la versión web con `--probar`: `salir` (amistoso y carrera pendientes a la vez) y `version` (retoma un partido guardado con la página anterior). **Sin ver** en Unity ni en el A13. Un partido que la versión anterior ya descartó no se recupera.

## D-247 · La central de la carrera: asuntos por resolver y buzón de noticias — Aceptada (pedido del usuario, 26/12/2026)
«La parte izquierda del menú no se entiende, haz algo con las notificaciones porque se pierden.» La columna izquierda juntaba textos sueltos y cada noticia nueva empujaba a la anterior.

- **Columna izquierda en tres partes**: el club y el torneo, **PARA RESOLVER** y **NOTICIAS**.
- **PARA RESOLVER** (`CareerSession.Matters`) sale del estado de la partida, no de las noticias: ofertas por jugadores, pedido de los socios, ofertas de trabajo, juveniles que piden irse, titulares que no pueden jugar, respuestas de renovación, candidatos de los reclutadores y contratos por vencer. Un asunto queda en la lista **hasta que se resuelve**, se haya leído o no el aviso; al tocarlo abre su pantalla.
- **NOTICIAS** muestra las últimas, con fecha, tema y un punto en las que no se leyeron. **VER TODAS** abre el buzón: filtros por tema, páginas y «marcar leídas». Al tocar una noticia se abre lo que corresponde.
- **CENTRAL** lleva un número con lo que falta ver, visible desde las otras secciones.
- **Menos ruido**: un récord es noticia cuando cae una marca de **otra temporada**. Antes, la primera fecha de una carrera nueva dejaba tres páginas de «¡Récord!», porque el primer gol ya lo era. Una lesión entrenando avisa una sola vez, con los días de baja (antes, dos), y se acortaron los textos que quedaban diminutos.
- Dos sucesos elegían mal al protagonista: «Un referente piensa en el retiro» podía tocarle a alguien de 27 años (ahora, desde la edad de retiro) y «El capitán pide descanso», a un suplente juvenil (ahora, el titular más líder y con más años).

Pantallas nuevas: `CareerInboxWidgets.cs` y `CareerInboxScreen.cs`. Pruebas: `ReleaseTests` (asuntos), `ClubSystemsTests` y `OperationsTests`.

## D-248 · Energía a la vista y descanso que recupera una parte — Aceptada (pedido del usuario, 26/12/2026)
«El 11 debe mostrar la energía disponible, al terminar el primer tiempo debe recuperar energía, pero no toda.»

- **A la vista** en la formación de la carrera y en «Plantel y táctica» del partido: barra bajo cada jugador y porcentaje en la lista, también en los suplentes. Verde desde 75 %, ámbar desde 50 % y rojo por debajo (`EnergyText`).
- **En el entretiempo vuelve el 35 % de lo gastado**, y antes del alargue el 12 %, nunca más que lo que tenía al entrar. Se aplica al terminar el primer tiempo: al elegir los cambios ya se ve la energía con la que cada uno va a empezar el segundo.
- Para que el final del partido siga pesando igual, correr cansa un 12 % más: en partidos simulados los resultados no cambiaron de forma apreciable. Valores en `match.json` (`HalfTimeRecovery`, `ExtraTimeRecovery`).

## D-249 · Liberar jugadores — Aceptada (pedido del usuario, 26/12/2026)
«Permite liberar jugadores, eso perjudica mi reputación con el plantel, hinchas y dirigencia, pero achica el plantel y tiene un costo para el club.»

- **Dónde**: en PLANTILLA («LIBERAR A …») y en CONTRATOS («RESCINDIR CONTRATO»). Antes de confirmar muestra la indemnización, el sueldo que se deja de pagar, cuántos quedan y cuánto cae cada relación.
- **Costo**: el 60 % de los sueldos que le quedan por cobrar, con un mínimo de 8 semanas. Sale de la caja.
- **Reputación**: baja el ánimo de los compañeros (más el de sus amigos), la relación con los socios y la confianza de la dirigencia. Depende de cuánto pesa: liberar al último del plantel casi no se nota y liberar a una figura cuesta caro. Cada rescisión más en la misma temporada molesta un 30 % más.
- **Límites**: tienen que quedar 18 jugadores y 2 arqueros, y la caja tiene que alcanzar. No vale para los que están a préstamo. El liberado no acepta volver en esa temporada.

Valores en `career.json` (`Release`). Archivos: `CareerSession.Release.cs` y `ReleaseDialog.cs`. Pruebas: `ReleaseTests`.

## D-250 · Escena de los cambios durante el partido — Aceptada (pedido del usuario, 26/12/2026)
«Haz una animación para cuando hay cambios durante el partido.»

- **Los propios**: el cuarto árbitro levanta el **cartel con los números** (rojo el que sale, verde el que entra), el que entra espera al lado, el que sale llega aplaudiendo, se chocan las manos y el otro entra corriendo. Una placa abajo dice quién sale y quién entra. Uno solo dura 5,3 s; si son varios, el cartel pasa todos los números y se cruzan juntos (tres, 7,3 s).
- **Los del rival** son más cortos (4 s), sin la toma del cartel. En **3 contra 3** no hay cuarto árbitro ni cartel.
- **En el entretiempo**: se ven al volver, y solo los que entran, porque los otros ya se fueron.
- **No hace perder tiempo**: el reloj está detenido, un toque la saltea y espera a que terminen un festejo o una repetición.
- El que entra tiene su cara, su número y su nombre. Antes, la figura en la cancha seguía siendo la del que salió.

Archivos nuevos: `ChangeScript.cs`, `ChangeBoard.cs`, `ChangeCard.cs`, `MatchView.Changes.cs` y `MatchScreen.Changes.cs`. Valores en `view_tuning.json` (`Change`). Se prueba con el plan `cambios` de `--probar`.

## D-251 · Orden de la presentación y sorteo — Aceptada (pedido del usuario, 26/12/2026)
«En la animación pre partido la formación de mi equipo está primera, debe respetar el orden local visitante. También varía en los saques y en las elecciones de lado para atacar.»

- La presentación empieza por el **local**, también en la pizarra táctica: de visitante, primero se ve al dueño de casa.
- **Sorteo antes de cada partido** (`MatchEngine.Toss`): quién saca y hacia qué arco ataca cada uno salen por separado, con la semilla del partido. En el segundo tiempo saca el otro y cambian de arco, y lo mismo en el alargue. Una placa lo dice durante el saludo de los capitanes («SORTEO · Saca …»).
- Las simulaciones masivas no sortean, así que siguen siendo comparables con las anteriores.

Se prueba con `TossTests` y con el plan `previa` de `--probar`.

## D-252 · Tribuna del lado de la cámara y letra de las tablas — Aceptada (pedido del usuario, 26/12/2026)
- «En la repetición del lado de la cámara se ve que no hay tribunas»: esa tribuna no se dibujaba porque la cámara de transmisión la tiene a la espalda. Ahora se dibuja cuando **entra en el cuadro** (`MatchView.SeesNearSide`): detrás del arco, con la cámara libre y con la que sigue al jugador.
- Si se cortaba el festejo con un toque, el «¡GOOOL!» quedaba tapando la repetición. Corregido.
- «Agranda un poco la letra en las tablas»: la letra de todas las tablas sale del alto de la fila (52 %) y no de un número fijo, con más aire entre columnas. También crecieron los textos de los paneles y los botones de la carrera.
- El marcador ya no tapa el título de «Plantel y táctica», ni el cartel de «Fin del primer tiempo» se lee detrás de la charla.

D-247 a D-252 se vieron en la versión web. **Sin ver** en Unity ni en el A13.

## D-253 · Dorsales: uno cambia, los demás quedan — Aceptada (pedido del usuario, 26/12/2026)
«Edito uno y se modifican varios números. Si un jugador toma el número de otro, el viejo debe tomar el siguiente libre y dejar los demás como están.»

- **La causa**: los botones − y + guardaban cada número por el que se pasaba. Para ir del 9 al 15 había que cruzar el 10, el 11, el 12…, y en cada paso se intercambiaba con el que lo llevaba.
- **Ahora** el botón DORSAL abre una grilla del 1 al 99: los libres se ven claros y los ocupados, apagados. Al tocar uno ocupado dice quién lo lleva y a qué número pasa. No cambia nada hasta confirmar.
- El que pierde el número toma el **siguiente libre** hacia arriba, contando el que se acaba de dejar: si el 17 toma el 10, el otro pasa al 17. Si no queda ninguno más arriba, toma el primero libre desde el 2. Nadie más se mueve. Los de la Reserva también ocupan número.

Archivo nuevo: `ShirtNumberDialog.cs`. Pruebas: `ShirtNumberTests`.

## D-254 · Rival que presiona y no se desordena — Aceptada (pedido del usuario, 26/12/2026)
«Revisa la presión del rival, es muy leve. También cuando ataco, que se desordenan fácilmente.»

- **Presión**: el que sale a buscar la pelota no frena antes de llegar, y otro salta sobre el que va a recibir mientras la pelota viaja. Crece con la **dificultad** y con el estilo del rival.
- **Orden**: los centrales cuidan su lugar y el que sale a presionar es un volante, salvo que la jugada ya esté cerca del área. Los marcadores se pegan más al jugador que les toca cuanto más cerca está del arco, y los que quedaron lejos vuelven corriendo.
- **Cansancio**: como corren más, el pique gasta menos energía. Al final del partido llegan con la misma que antes.
- El **3 contra 3** queda igual (hay una prueba que lo verifica).

Valores en `match.json` (`Block`) y mediciones en `Docs/BALANCE.md`. Archivos nuevos: `BlockConfig.cs` y `MatchEngine.Block.cs`. Pruebas: `BlockTests`.

## D-255 · La máquina ataca hacia adelante y encara — Aceptada (pedido del usuario, 26/12/2026)
«Cuando atacan juegan para atrás y no trasladan mucho si están solos contra el arco.»

- **Solo contra el arco**: si nadie llega a cortarlo, corre hacia el arco con toques más cortos y define cerca, en vez de frenar o pasarla.
- **Con espacio** conduce hacia adelante antes de buscar un compañero.
- **Menos pase atrás**: de la mitad de la cancha en adelante cuesta más elegirlo, salvo que esté apretado. Sacar la pelota desde el fondo sigue igual.
- **Pases al espacio** por delante del compañero que pica, solo si llega antes que el rival.

Valores en `match.json` (`Carry`). Pruebas: `BlockTests`. Los goles por partido siguen dentro del objetivo.

## D-256 · Los pases se hacen en enero-febrero y julio-agosto — Aceptada (pedido del usuario, 26/12/2026)
«Limita los traspasos de enero a febrero y de julio a agosto. Puedo recibir ofertas en otros meses, pero los jugadores se tienen que ir en esas ventanas, también aplica para mis compras.»

- **Se negocia todo el año, se cambia de club en las ventanas.** Con el libro abierto, el pase se hace en el momento. Con el libro cerrado queda **acordado** y se hace solo el primer día del libro siguiente (1 de julio o 1 de enero).
- Vale para ventas, compras, cláusulas, préstamos, recompras y para los juveniles de la reserva que fichan por otro club. Entre los clubes de la computadora tampoco hay pases fuera de fecha.
- **La plata** de una compra acordada queda reservada y se paga cuando llega el jugador. Si ese día la caja no alcanza, el pase se cae y nadie paga nada.
- **Mientras tanto** el jugador sigue en su club y juega. No se lo puede vender dos veces, liberar ni renovar. Si se le vencía el contrato en diciembre no queda libre: ya firmó con el club que lo compró.
- **Ofertas fuera de fecha**: llegan menos seguido (40 % de lo habitual), y cualquier oferta vale 30 días.
- **A la vista**: TRASPASOS tiene la solapa ACORDADOS, el plantel muestra «Se va 01/07» y arriba dice hasta cuándo está abierto el libro o qué día abre.
- **No dependen del libro**: los jugadores libres, las rescisiones y los precontratos por vencimiento.
- **Avisos**: si se juntan más de tres noticias (por ejemplo, al simular un mes), un solo cartel dice cuántas hay y al tocarlo abre el buzón, en vez de pasar de a una tapando la pantalla. Lo que el usuario acaba de acordar no se anuncia de nuevo: ya lo dice el pie.

Valores en `career.json` (`TransferWindowMonths`, `ClosedWindowOfferScale`, `OfferValidDays`, `SoldAheadYears`). Archivo nuevo: `CareerSession.Agreed.cs`. Las partidas guardadas siguen sirviendo. Pruebas: `AgreedDealTests` y el plan `pases` de `Tools/build-web.sh --probar`, que cambia un dorsal, vende en marzo y comprueba que el jugador se va recién en julio.

## D-257 · La lista de ojeo funciona de punta a punta — Aceptada (pedido del usuario, 26/12/2026)
«Revisa la lista de ojeo, creo que no funciona.»

**Causa**: OJEAR mandaba al ojeador, pero no sumaba al jugador a la lista; solo lo hacía SEGUIR. Cuando llegaba el informe, la noticia abría una lista vacía. Y desde la lista no se podía negociar.

- **OJEAR suma al jugador a la lista** y dice cuántos días tarda el informe. Si la lista está llena, se lo mira igual y se avisa.
- **Columna OJEO**: muestra «en 14 días» mientras lo miran y después el porcentaje que se conoce. Con el informe, la media pasa de aproximada a real.
- **NEGOCIAR** abre el mercado con ese jugador elegido, y volver regresa a la lista.
- **Vacía**, ofrece BUSCAR JUGADORES.

Pruebas: `CareerShortlistTests` y el plan `mercado` de `Tools/build-web.sh --probar`.

## D-258 · Fichar en clubes de la Libertadores, la Sudamericana y el Nacional B — Aceptada (pedido del usuario, 26/12/2026)
«Permite fichar jugadores de equipos de la libertadores y la sudamericana, además de los de argentina (primera y nacional b).»

- **Todos los clubes del archivo venden**: ofertas, cláusula, cesión, ojeo y lista valen igual que con uno de Primera.
- **No se simulan ni se guardan sus planteles.** Salen siempre iguales del archivo y de la temporada: con los años crecen, bajan, se retiran y los reemplaza otro. A la partida solo entra el jugador que el usuario ojea, sigue o ficha; el que se fue no aparece dos veces.
- **Partidas empezadas**: sirven sin cambios. En una carrera solo de Primera, los del Nacional B también están en el mercado.
- **Edades**: ese archivo no las trae y se estiman por el nombre. Un titular ya no puede dar 18 años (`RegularAge`). **Siguen siendo estimaciones, como las medias.**
- **El cupo de extranjeros no cambió** (D-49): 6 con contrato. Boca arranca con 11, así que para sumar a otro extranjero antes se tienen que ir 6. Los argentinos que juegan afuera no ocupan cupo. El cartel ahora dice cuántos hay y cuántos se tienen que ir.

Valores en `career.json` (`Outside`). Archivos nuevos: `OutsideMarket.cs` y `CareerSession.Outside.cs`. Pruebas: `OutsideMarketTests`.

## D-259 · El mercado empieza por los filtros — Aceptada (pedido del usuario, 26/12/2026)
«En los traspasos permite primero filtrar por liga, equipo, posición, rango edad y rango media.»

- **Primero, la pantalla de filtros**: liga, equipo, posición, edad desde y hasta, media desde y hasta, nombre y solo libres. La liga y el equipo se eligen en una grilla; la edad y la media tienen además rangos listos (hasta 20, 21 a 25…).
- **Se ve cuántos jugadores cumplen** antes de abrir la lista, el estado del libro de pases y el cupo de extranjeros.
- **Después, la lista**, con páginas y el jugador elegido al costado. FILTROS vuelve sin perder lo elegido.
- Las ligas son Primera, Nacional B, Libertadores, Sudamericana y los equipos de cada país.

Archivos nuevos: `CareerSession.Market.cs` en el núcleo, `CareerMarketFilters.cs` y `PickerDialog.cs` en `Game/Assets/Football/Runtime`.

## D-260 · Contra una persona, el rival aprieta con más gente — Aceptada (pedido del usuario, 26/12/2026)
Al filmar la presión (D-254) se vio que contra una persona seguía saliendo uno solo, sobre todo si el rival juega a defenderse.

- **Sale antes y sale un segundo**: `HumanPressBoost` (0,35) se suma a la presión del estilo del rival y crece con la dificultad. Con 0,5 no mejora más.
- Solo en cancha de 11 y contra una persona. Máquina contra máquina y el 3 contra 3 quedan igual.

Mediciones en `Docs/BALANCE.md`. Prueba: `BlockTests.AgainstAPerson_TwoRivalsGoOut_FromProfessionalUp`.

## D-261 · Tiempo agregado según lo que se perdió — Aceptada (pedido del usuario, 26/12/2026)
«En el primer tiempo es de 2 minutos y en el segundo de 7. Debe contemplar el tiempo perdido, no ser un número fijo.»

- **El árbitro anota lo que se pierde en cada parte**: goles y festejos, cambios, lesiones, tarjetas y penales, y demoras de los saques. Al llegar al final repone eso.
- **Cada tiempo tiene su cuenta.** Un primer tiempo trabado puede agregar más que el segundo.
- **Se avisa el motivo** principal junto con los minutos.

Archivo: `MatchEngine.AddedTime.cs`. Prueba: `StoppageTimeTests`. Mediciones en `Docs/BALANCE.md`.

## D-262 · El rival sale a jugar y reacciona a cómo va el partido — Aceptada (pedido del usuario, 26/12/2026)
«Los partidos son siempre yo atacando, el contrario no ataca nada. Los partidos deben ser divertidos, no ser un aplastamiento mío contra el rival.»

- **Si lo dominan o va perdiendo, se adelanta y ataca con más gente.** Le cuesta más perder la pelota y falla menos pases.
- **Si es él quien domina, afloja**, para que tampoco aplaste a la persona.
- Crece con la dificultad: en las fáciles reacciona poco. Solo en cancha de 11 y contra una persona.

Es una ayuda para que el partido se dispute, no una simulación pura; se puede bajar en `match.json` (`Rival`). Archivos: `RivalConfig.cs` y `MatchEngine.Rival.cs`. Prueba: `RivalTests`.

## D-263 · Lateral y offside bien cobrados — Aceptada (pedido del usuario, 26/12/2026)
«Saco y se borra la pelota y saca el contrario.» «Cuando cobran es tiro libre y no offside.»

- **Lateral, causa**: en 1 de cada 20 saques la pelota volvía a salir enseguida y la regla se lo daba al rival. Ahora se apoya sobre la línea, sale siempre hacia adentro, buscando a un compañero.
- **Offside**: cartel «¡OFFSIDE!», el juez de línea levanta el banderín y la ayuda dice quién saca. El saque es rápido, sin barrera ni cámara de tiro libre.
- **Menos errores**: hay una tolerancia para las jugadas en línea y los compañeros que controla la máquina cuidan su posición antes del pase.

Pruebas: `RestartQualityTests`, `MatchScenarioTests` y el plan `offside` de `Tools/build-web.sh --probar`, que lo provoca para cada equipo y comprueba que no se anuncie como tiro libre.

## D-264 · Movimiento con peso y cuerpos redondeados a media distancia — Aceptada (pedido del usuario, 26/12/2026)
«Prioriza las mecánicas fluidas de movimiento de los jugadores y arqueros. En las animaciones siguen habiendo cuerpos cuadrados y no estilizado.»

- **El giro tiene inercia**: cuanto más rápido corre un jugador, más abierta es la curva. El que maneja la persona y el que espera un pase responden 1,4 veces más rápido.
- **El que llegó, se queda**: no vuelve a arrancar por unos centímetros. El arquero no se mueve de más con la pelota lejos.
- **Los cuerpos cuadrados** eran la malla de lejos (1.000 triángulos), que se usaba desde los 16 metros, o sea en casi todo el partido. Ahora hay una de 2.500 hasta los 46 metros. La tribuna sigue con la liviana.
- Si el teléfono no llega, la malla media se usa hasta la mitad de esa distancia. **Falta medirlo en el Galaxy A13.**
- La puntería de los pases subió un poco (`PassAngleErrorDeg` 5,6 → 3,6) para que el acierto siga en lo real.

Valores en `match.json` (`Player`). Prueba: `MovementTests`. `athlete.bytes` creció 128 KB.

## D-265 · Revisar una oferta y pedir más — Aceptada (pedido del usuario, 26/12/2026)
«En las ofertas de traspaso permite contraofertar, para pedir más plata en caso de que quiera, permite revisar la oferta.»

- **Revisar**: al abrir una oferta se ve cuánto pagan frente al valor del jugador, su temporada, su lugar en el plantel, su contrato y su edad. Desde el mercado se llega con REVISAR.
- **PEDIR MÁS**: se elige el monto con − y +, y un aviso dice si suena razonable, ambicioso o arriesgado.
- **El club responde**: acepta, mejora su oferta, dice su última palabra o se levanta de la mesa. Escucha hasta tres pedidos.
- **Cada club tiene un límite que no dice.** Sale de su perfil, su presupuesto y el valor del jugador. Cargar la partida otra vez no cambia la respuesta.
- **Aceptar no vende**: falta la firma del usuario. Una respuesta renueva los 30 días de la oferta.
- En una cesión se negocia el porcentaje del sueldo; en una con compra, el precio.

Valores en `career.json` (`Counter…`). Las ofertas de las partidas ya empezadas se conservan. Archivos nuevos: `CareerSession.Counter.cs` y `CareerTransfersScreen.Offer.cs`. Pruebas: `CounterOfferTests` y el plan `pases`.

## D-266 · La tabla completa, completa — Aceptada (pedido del usuario, 26/12/2026)
«La tabla completa no lo está» (captura de su carrera: 13 clubes de 20, sin ganados, empatados ni perdidos, y nombres cortados).

- **Todos los clubes a la vez, sin páginas**: en dos mitades, una al lado de la otra. La letra no se achica (D-252): sale del alto de la fila, y con 20 clubes las filas son más altas que antes (75 contra 51). Con 30 clubes quedan casi igual (51,6).
- **Todas las columnas**: PTS, PJ, PG, PE, PP, GF, GC y DG. Los promedios ahora muestran también los puntos y los partidos que se dividen.
- **Zonas**: una franja de color por puesto en vez de una columna entera, y arriba qué significa cada color.
- **Goleadores y asistidores** pasan a su propia solapa, con los diez primeros de cada uno (antes, cinco).
- **Nombres sin cortar**: si el completo no entra, va el nombre común de D-237 («Gimnasia LP», «Gimnasia (Mza.)»). También en la tabla de la Central.
- **VOLVER** pasa arriba a la derecha, para darle el alto de la pantalla a la tabla.

**Encontrado al probar: los marcados en rojo podían no ser los que descienden.** Con promedios iguales, la tabla desempataba por un orden y el descenso por otro. Ahora hay uno solo (`AveragesOrder`): a igual promedio baja el peor ubicado en la tabla anual. Vale para la tabla, los descensos, la promoción y la importancia de los partidos. Es una simplificación: en la realidad se juega un desempate.

Archivo nuevo: `StandingsBoard.cs`. Pruebas: `CareerStandingsTests`, `CompetitionTests` y el plan `tabla` de `--probar`, que cuenta los puestos, busca las columnas y falla si hay un nombre cortado.

## D-267 · Una oferta que se ve, se puede firmar — Aceptada (corrección, 26/12/2026)
Encontrado al probar D-266. Un club podía ofertar por un extranjero **sin tener cupo**: la oferta quedaba en la lista y al aceptarla respondía «ya no vale». Con Boca, que tiene muchos extranjeros, pasaba seguido.

- Un club solo oferta por quien puede inscribir y pagar.
- Si después se queda sin cupo o gasta el dinero, retira la oferta al día siguiente (o en el momento, si fue por otro trato con el mismo club) y el buzón dice el motivo.
- Pedir más tampoco contesta «la oferta queda en…» si ya no la puede cumplir.

Pruebas: `CounterOfferTests`.

## D-268 · Defender al que encara y niveles que se notan — Aceptada (pedido del usuario, 26/12/2026)
«Revisa los niveles de dificultad, no hay diferencia entre ninguno. También, revisa los huecos que dejan los defensa, es fácil agarrar la pelota, gambetear a todos y patear al arco vacío, no es real que sea siempre así. Corregí eso, dale dificultad a los partidos.»

Medido antes de tocar nada: una persona simulada que solo gambetea ganaba entre el 98 y el 100 % de los partidos **en los cinco niveles**. Las causas:

- El que salía a presionar era el más cercano, casi siempre uno **ya superado**, que corría de atrás.
- El que estaba del lado del arco **retrocedía sin salir** hasta el área, y los demás miraban caminando.
- Llevar la pelota no costaba velocidad.
- El nivel cambiaba también a **los compañeros de la persona**, así que se compensaba solo. El arquero atajaba igual en todos.

Qué cambia:

- **Sale el que está entre la pelota y el arco**, y le va a la pelota. El superado da la vuelta por detrás.
- **Los demás se cierran corriendo** sobre el camino al arco.
- **Con la pelota se corre un poco menos** (del 88 al 96 % según el regate). Vale para los dos equipos.
- **El nivel es del rival.** Los compañeros juegan siempre en Profesional; las ayudas a la persona (puntería y asistencia de pase) siguen siendo las del nivel elegido.
- **Cada nivel cambia tres cosas nuevas**: cuánto gana el rival los duelos (`Duel`), cuánto cuida la pelota (`LoseBall`) y cuánto ataja su arquero, más si achicó (`KeeperSave`). Los penales no cambian.
- Al elegir el nivel, un renglón dice qué cambia.

La dificultad sube por decisión y ejecución: nadie corre más por estar en Leyenda. En cancha de 3 contra 3 la defensa no cambia; los niveles, sí.

Valores en `match.json` (`Duel` y `Difficulties`); mediciones en `BALANCE.md`. Archivos nuevos: `DuelConfig.cs` y `MatchEngine.Duel.cs`. Pruebas: `RunnerDefenseTests`, que juega 100 partidos con una persona simulada (`SoloRunner`) y falla si los niveles se vuelven a parecer.

## D-269 · Guardar y cerrar enseguida ya no pierde el partido — Aceptada (corrección, 26/12/2026)
Encontrado al probar D-268, en la versión web. Con el aparato ocupado, si la página se cerraba apenas se guardaba, el navegador descartaba la escritura: el partido a medias (o la carrera) quedaba como estaba antes.

- Cada guardado se confirma en el mismo momento (`commit`), sin esperar la respuesta del navegador.
- Medido guardando 130 KB y recargando al instante, con el procesador ocupado: antes se perdían 55 de 120; ahora, **0 de 120**.

Archivo: `Web/host.js`. Prueba: el plan `salir` de `--probar`.

## D-270 · En el córner en contra se despeja o se sale jugando — Aceptada (pedido del usuario, 26/12/2026)
«En los corners en contra, permite despejar o pasar la pelota, no están esas opciones.»

- Desde que el rival acomoda la pelota aparecen **PASE** y **DESPEJE** (en lugar de PRESIÓN y BARRER, que ahí no sirven). Los otros dos botones no se mueven (D-224).
- Se tocan **antes de que llegue la pelota**: el jugador que manejas va a buscarla y la juega de primera, con la cabeza o con el pie. El despeje sale lejos del arco; el pase, a un compañero hacia donde apunta el joystick.
- Un cartel lo explica mientras el rival acomoda la pelota. Vale también para cualquier pelota suelta en el área propia.
- Medido con 60 córners en contra: en 39 la jugó un defensor como se le pidió; en los demás llegó antes el rival o el arquero. Es una disputa, no una garantía.

Archivo: `MatchEngine.Clearing.cs`. Pruebas: `ClearingTests` y el plan `penales`.

## D-271 · Los penales se patean y se atajan a mano — Aceptada (pedido del usuario, 26/12/2026)
«Permite patear los penales y atajarlos manualmente.» Vale para el penal en el partido, la tanda y la práctica del Entrenamiento.

- **Patear**: la mira se mueve con el joystick o tocando el arco. Se mantiene TIRO para cargar la fuerza y se suelta para que corra. Más fuerza da menos tiempo al arquero, pero abre el tiro: el aro de la mira crece con la carga.
- **Atajar**: se elige el palo igual, y ATAJAR lo confirma. El cuerpo del pateador insinúa el lado un instante antes de pegarle. No es seguro: a veces engaña.
- La cámara va detrás del pateador en los dos casos, con el arco entero a la vista.
- El rival no se entera de lo que elige la persona: decide con el azar con semilla y con los penales anteriores de esa tanda (si siempre se patea al mismo lado, se acuerda).
- Sin tocar nada, el penal se patea solo al terminar el tiempo de espera: el partido no se traba.
- El arquero de la persona se tira hasta donde llega (`DiveFar`), igual que el de la máquina: con el joystick a fondo pasaba de largo.

Mediciones en `BALANCE.md`. La guía de Ajustes → Controles suma los penales y los córners, a dos columnas y con letra más grande. Archivos: `MatchEngine.Penalty.cs` y `PenaltyConfig.cs` en el núcleo; `MatchView.Penalty.cs` (nuevo) en la capa Unity. Pruebas: `PenaltyTests`, `ShootoutTests` y los planes `penales` y `tanda`.

## D-272 · Todas las obras del club en una sola pantalla — Aceptada (pedido del usuario, 26/12/2026)
«Permite ver en un solo lugar las remodelaciones que estoy haciendo.» Las obras estaban repartidas entre Instalaciones, Estadio y Proyectos.

- **OBRAS EN MARCHA** (Modo Carrera → Oficina) junta las tres: qué se hace, qué va a dar, cuánto avanzó, cuándo termina y cuánto se pagó. También avisa si una está parada por falta de dinero.
- Arriba, cuántas hay, lo pagado y la próxima en terminar. A la derecha, las terminadas hace poco. Abajo, dónde empezar otra.
- Al tocar una se abre la pantalla donde se maneja. No cambia ninguna regla: solo lee lo que ya existía.

Archivos nuevos: `CareerSession.Works.cs` y `CareerWorksScreen.cs`. Pruebas: `ClubWorksTests` y el plan `obras`.

## D-273 · Tres festejos nuevos, y todos se turnan — Aceptada (pedido del usuario, 26/12/2026)
«Haz tres animaciones diferentes para: la entrada de los equipos, para la celebración de los goles y para el final de los partidos. La idea es rotarlas y usar las viejas y las nuevas.»

- **Salto con giro**: llega corriendo de espaldas a la tribuna, salta, gira en el aire y cae con los brazos abiertos.
- **La cuna**: mece un bebé imaginario y los compañeros se le ponen a los lados a hacer lo mismo.
- **La panzada**: se tira de panza hacia la gente, resbala y termina de rodillas.
- Con los cuatro de antes son **siete**. No se repite ninguno hasta que salieron todos; el orden cambia de un partido a otro (sale de la semilla). Los goles con motivo propio (sobre la hora, el que descuenta apurado, el penal que define la tanda) siguen eligiendo el suyo.
- El festejo favorito de cada jugador deja de existir: repetía siempre el mismo.

Tiempos en `match.json` (`Celebration`). Archivo nuevo: `PartyPoses.cs`. Pruebas: `CelebrationTests` y el plan `festejo` (`--solo 7,8,9` para ver solo los nuevos).

## D-274 · Tres entradas nuevas — Aceptada (pedido del usuario, 26/12/2026)
Se suman a la de D-230 y se turnan en orden: una por partido, y se recuerda cuál toca aunque se cierre el juego (`SceneRotation`).

- **Desde el aire**: la cámara baja sobre el estadio hasta la manga, los equipos salen caminando y, después de las formaciones, los dos planteles se saludan uno por uno.
- **A la carrera**: el local sale corriendo entre papelitos y va a saludar a su popular. Cierra con la arenga.
- **La foto**: los capitanes al frente, los botines que pisan el césped, los equipos vistos desde arriba y la foto de cada once, con destellos.

Las cuatro conservan lo que se pidió antes: orden de local y visitante, las dos formaciones, el resultado del sorteo (D-251), y un toque las saltea. Duran entre 30 y 36 segundos.

Archivo nuevo: `SceneRotation.cs`. Pruebas: los planes `entrada` y `entradas`.

## D-275 · Tres finales nuevos — Aceptada (pedido del usuario, 26/12/2026)
Se suman al de D-235, también por turno. Cada uno sigue contando **cómo terminó**: cambia según el ánimo del equipo de la persona (triunfo, empate, derrota, derrota con bronca) y si juega de local.

- **Desde arriba**: el árbitro pita, cada uno reacciona a su manera, y la cámara baja del cielo sobre la ronda del que ganó, con los otros tirados en el césped. Termina en la manga.
- **Con la gente**: todo el equipo se tira de panza frente a la popular y la fiesta se ve desde la tribuna, entre los hinchas. Si empató, se saludan los capitanes; si perdió, uno queda solo, boca arriba.
- **Con el DT**: el plantel lo lanza por el aire. Si empató, se saludan los dos técnicos; si perdió, el DT va a abrazar a un jugador.

En la cancha cerrada (3 contra 3) sigue siempre el de antes: los nuevos necesitan la tribuna y la manga. Un toque lo saltea y dura entre 8 y 16 segundos. Ajustes en `view_tuning.json` (`Ending`).

Pruebas: los planes `finales` y `amargos` (`--version 2 --animo local,bronca` para ver solo algunos).

## D-276 · El pateador, detrás de la pelota; el saque de arco, ordenado — Aceptada (pedido del usuario, 27/12/2026)
«Cuando es saque de meta, ordena los jugadores, generalmente luego de un corner el rival saca y hay muchos jugadores en el área. Revisa las faltas, a veces el pateador está mirando delante de la pelota.»

- **Falta y córner.** El pateador se para siempre del lado contrario al que va a patear y de frente a la pelota; si llega desde adelante, la rodea en vez de quedarse ahí. Si la persona gira el joystick mucho, se reacomoda.
- **Saque de arco.** Antes de sacar, los rivales salen del área y cada uno vuelve a su lugar. Si después de un córner están lejos, un corte de cámara los deja ubicados, para no perder minutos esperando.

Mediciones en `BALANCE.md`. Archivo nuevo del núcleo: `MatchEngine.Taker.cs`. Pruebas: `TakerTests` y el plan `pateadores`.

## D-277 · Pateadores a elección: penales, tiros libres y córners — Aceptada (pedido del usuario, 27/12/2026)
«Permite elegir los pateadores de falta y corners.» Antes solo se podía ordenar a los de los penales. Ahora hay una lista por cada cosa y tres lugares donde elegir:

- **Antes del partido**: Formación → solapa **PATEADORES**, con PENALES, TIROS LIBRES y CÓRNERS. Se ordena la lista (PRIMERO, SUBIR, BAJAR) y patea el primero que esté en la cancha. AUTOMÁTICA vuelve a la del asistente. Queda guardado en la carrera.
- **Durante el partido**: en el panel del DT, tres botones PATEA PENALES / TIROS LIBRES / CÓRNERS.
- **Con la pelota quieta**: el cartel «PATEA: 10 PAREDES ›» cambia de pateador con un toque (o con CAMBIAR), sin gastar tiempo de juego.

Las faltas lejos del arco las sigue sacando el que está más cerca, para no demorar. Como el pateador ahora se acomoda detrás de la pelota (D-276), la espera del córner de la máquina (`CornerDelay`) bajó de 0,9 a 0,8 s: el córner del rival no tarda más que antes (2,15 s contra 2,23 de mediana, 60 partidos). Archivos nuevos del núcleo: `MatchEngine.Takers.cs`, `TakerDuty.cs`. Se quitaron los textos `penalties.hint` y `penalties.col.*`, que ya no se usan.

## D-278 · Poco tiempo agregado cuando el partido está definido — Aceptada (pedido del usuario, 27/12/2026)
«Cuando hay mucha diferencia de gol, no es necesario sumar muchos minutos.» El agregado sigue saliendo del tiempo perdido (D-261), pero con tres goles de diferencia no pasa de **2 minutos**, y con cuatro o más, de **1**. En una llave de ida y vuelta cuenta la diferencia que menos define, así no se corta una serie abierta. Con cuatro goles en un tiempo pasó de 4,7 minutos a 1,9 de promedio; con cinco o más, de 5,5 a 1,1 (el máximo, de 9 a 2). Los partidos parejos no cambian. Números en `match.json` (`Rules`).

## D-279 · Más FPS: automático, 60 si el teléfono llega y 30 si no — Aceptada (pedido del usuario, 27/12/2026)
«Podés subir los fps?» El juego tenía un tope de 30 de fábrica. **LÍMITE DE FPS** pasa a tener tres valores: **AUTOMÁTICO** (de fábrica), 30 y 60.

- En automático cada partido empieza a 60. Si el teléfono no llega, primero se resigna calidad (resolución, suavizado y sombra proyectada; **nunca** los cuerpos ni el público) y, si ni así, pasa a 30 parejos y recupera la calidad: un ritmo parejo se ve mejor que uno alto que salta.
- Si no llega en dos partidos seguidos, empieza directo en 30. Vuelve a probar cuando se cambia la calidad, la resolución o el límite.
- Quien tenía guardado 30 (era el valor de fábrica) pasa a automático; quien había elegido 60 sigue en 60.
- La prueba de rendimiento dice si sostuvo 60 y cuántos milisegundos trabajan el procesador y la placa de video (si el teléfono deja medirlo; en Unity hace falta *Frame Timing Stats*).
- En la web, la profundidad ya no se copia a la memoria al final de cada fotograma, y el césped se lee con filtro 2 en vez de 4 (no se nota la diferencia).

**¿Conviene suprimir las manos u otras partes?** Se puede, pero no rinde: las manos son 2 de los 20 huesos y animarlas cuesta menos del 3 % del trabajo del procesador, que ya sobra (0,6 ms por fotograma en la PC de pruebas). El tope era el límite de 30 y, en el A13, la placa de video, que dibuja lo mismo haya o no animación en las manos. No se quitó nada.

**No está medido en el A13**: en la última prueba dio 29,7 FPS con el tope en 30, así que no se sabe cuánto margen tiene.

## D-280 · Animaciones más fluidas: se corrigen los saltos medidos — Aceptada (pedido del usuario, 27/12/2026)
«Tratá de mejorar las animaciones, que sean más fluidas.» Se midió, en un partido de la máquina a 60 FPS, cuánto cambia de golpe la velocidad de manos, tobillos, cabeza y cadera. Había 106 saltos de más de 9 cm por minuto de jugador; quedaron 40, y casi todos son golpes a la pelota o tropiezos. Causas:

- **Curva suave entre fotogramas** (`ClipCurve`): las animaciones vienen a 30 por segundo y se unían en línea recta; a 60 FPS y en las repeticiones lentas se notaba cada tramo.
- **Error en el pique**: por encima de 6 m/s la mezcla que exagera la zancada daba vuelta los signos a mitad de camino y las piernas saltaban de una pose a otra (`PoseMix`).
- **El cuerpo subía y bajaba** hasta 8 cm en cada paso al acelerar, porque las piernas se inclinaban con el tronco. Ahora se inclina sobre todo el tronco, y la corrección de altura pasa de un pie al otro de a poco.
- **Giros con peso** (`HeavyTurn`): el cuerpo y la cadera arrancan y frenan el giro en vez de ir de cero a 540° por segundo en un fotograma.
- **Bicicleta, amague y protesta** iban atados a la zancada: las piernas vibraban unas 25 veces por segundo. Ahora van con el reloj.

Números en `view_tuning.json` (`Stride` y `Living`).

## D-281 · El aviso de noticias va al pie y no tapa botones — Aceptada (error encontrado al probar, 27/12/2026)
En la carrera, el cartel «NUEVA NOTIFICACIÓN» salía arriba, justo sobre las solapas de cada pantalla (TRANSFERIBLES, OFERTAS, CESIONES…). Si llegaba una noticia en el momento de tocar una solapa, el toque caía en el cartel y el juego se iba a la Central. Lo mostró la prueba `pases` de la página: fallaba una vez de cada tantas.

- El aviso es ahora un renglón al pie, sobre la línea de estado, donde no hay botones. Tocarlo sigue abriendo el buzón.
- Los mensajes de estado («Acordado: se hace el 01/07…») usan ese mismo renglón, así que la noticia espera tres segundos para no taparlos.
- La prueba `pases` comprueba que el aviso no quede a la altura de las solapas.

## D-282 · El perfil de la página se vuelve a grabar cuando el código cambia — Aceptada (error encontrado al medir, 27/12/2026)
La página compila a código nativo solo los métodos que figuran en un perfil grabado antes; el resto se interpreta. Las animaciones nuevas (D-280) no estaban en ese perfil y duplicaban el costo del procesador: de 0,69 a 1,33 ms por cuadro en la nube.

- Grabado de nuevo con `Tools/build-web.sh --perfil`, el costo volvió al de antes: 1,49 ms por cuadro a ritmo real contra 1,59 de la versión anterior. La página pasó de 15,7 a 16,3 MB (el límite es 16,8).
- `build-web.sh` guarda una huella del código junto con el perfil y avisa al construir si quedó viejo. Para entregar hay que hacerlo con `--perfil`.
- La página está cerca del límite: lo próximo que pese va a `Builds/recursos`.

## D-283 · Mercado de técnicos: ofertas todo el año, renunciar y seguir sin club — Aceptada (pedido del usuario, 27/12/2026)
«Permitir recibir ofertas para dirigir otros equipos, aceptarlas o no por mejor sueldo o mejor equipo. Renunciar y esperar a que en el mercado se abra una oferta de un equipo sin DT.» Antes las ofertas solo llegaban al cerrar la temporada o tras un despido, no decían cuánto pagaban y, sin ofertas, la carrera terminaba.

- **El DT tiene contrato**: sueldo por semana (sale de la reputación y del plantel del club) y año de vencimiento. Si va bien, el club lo renueva y le sube el sueldo. Se suma lo ganado en toda la carrera.
- **Los clubes se quedan sin técnico durante el año**, por malos resultados o porque otro club se lleva al suyo, y buscan reemplazo unos días. En ese lapso pueden llamar al usuario, que también se puede **postular**.
- **La oferta dice en qué es mejor**: MEJOR EQUIPO, MEJOR SUELDO, la reputación y la posición de los dos clubes, y los dos sueldos. Se acepta, se rechaza o se **pide más** (una vez; el club puede mejorar o plantarse, nunca retira la oferta).
- **Renunciar**: con contrato vigente cuesta 3 puntos de reputación; en el último año, nada. Se sigue **sin club**: pasan los días, se ven tablas y buzón, y «ESPERAR UNA OFERTA» avanza hasta que llame alguien. Nadie espera más de 35 días.
- **El despido ya no termina la carrera**: se puede seguir sin club, igual que al renunciar.
- El «cartel» (0 a 100) decide quién llama: la reputación propia más parte de la del club que se dirige.
- Al dejar un club se borran los carteles de fin de torneo que quedaron sin ver: en el club nuevo decían «Terminaste en el puesto 6» por un torneo dirigido en el anterior.
- Números en `career.json` (`Jobs.Market`). Las partidas viejas reciben un contrato al cargarlas.

## D-284 · Con la pelota en las manos del arquero, los rivales se van — Aceptada (error señalado por el usuario, 27/12/2026)
«Cuando agarra la pelota mi arquero con las manos, los delanteros rivales no dejan sacar libremente.» El que presionaba trataba al arquero como a cualquiera con la pelota: se le paraba a 1 metro, y el saque le pegaba en el cuerpo.

- Mientras la tiene en las manos nadie lo presiona: los rivales salen del área corriendo y esperan a más de 12 metros.
- Durante un segundo y hasta 7 metros, el saque pasa: no lo pueden tapar encima.
- El arquero de una persona tiene 8 segundos para sacar (antes 6). El de la máquina espera hasta 2 segundos a que le dejen lugar, en vez de reventarla apurado.
- Con la pelota **en los pies** (pase atrás) lo siguen presionando: es la regla.
- Pasado el tiempo agregado, la jugada termina cuando la agarra el arquero.
- Números en `match.json` y `match_indoor.json` (`KeeperBall`).

## D-285 · El once inicial es fijo; lo que se cambia antes de jugar vale solo ese partido — Aceptada (pedido del usuario, 27/12/2026)
«Así no tengo que armar la alineación inicial cada partido.» Había una sola alineación: cambiarla antes de un partido la cambiaba para siempre.

- **ONCE INICIAL** (desde el menú) vale para todos los partidos: once, banco, dibujo, estilo, instrucciones y pateadores.
- **ALINEACIÓN DE HOY** (desde la previa del partido) empieza como una copia del once inicial. Lo que se cambie ahí se usa en ese partido y después se descarta. «VOLVER AL ONCE INICIAL» lo descarta antes.
- La pantalla dice siempre cuál de las dos se está editando, y la previa avisa «Cambios solo para este partido».
- Un lesionado o suspendido **conserva su lugar** en el once inicial: el partido lo reemplaza y vuelve solo cuando está disponible.
- El plan del partido se guarda con la partida.

## D-286 · La altura del tiro la elige la carga, y la barra lo dice antes de soltar — Aceptada (error señalado por el usuario, 27/12/2026)
«Siempre la barra de tiro está en rojo y el disparo sale rasante, no alto.» La barra se llenaba en 0,8 segundos y desde la mitad ya iba al rojo, sin que el rojo quisiera decir nada. Y la altura del tiro era al azar: no dependía de la carga, y como el cálculo no contaba el freno del aire, de lejos llegaba casi un metro más abajo de lo apuntado.

- **Más tiempo apretado, más alta**: un toque sale rasante, a media carga va a media altura, casi a fondo va al ángulo y a fondo se va por arriba. Vale para el tiro en movimiento, el tiro libre y la volea.
- **La barra dice qué va a salir**: RASANTE, MEDIA ALTURA (verde), AL ÁNGULO (amarillo), SE VA ALTA (rojo). El rojo es solo eso, y una marca blanca muestra hasta dónde se puede cargar.
- La barra y la palabra se dibujan por encima de los botones: atacando hacia la derecha quedaban tapadas. La barrita del botón usa el mismo color.
- La carga completa tarda 1,2 segundos (antes 0,8), para poder elegir.
- Los tiros de la máquina no cambiaron.
- Números en `match.json` y `match_indoor.json` (`Tuning.HumanShot…`) y `view_tuning.json` (`Hud`, `Controls`).

## D-287 · La red cede con la pelota, y la pelota no sale del arco — Aceptada (error señalado por el usuario, 27/12/2026)
«Muchas veces la pelota rompe la red en los goles y la red no se mueve. Si la pelota entra en el arco no debe salir.» El fondo de la red era una placa rígida que se corría al cruzar la línea, no cuando pegaba la pelota; los costados y el techo no existían para la pelota, y el tope estaba 40 cm detrás de la red dibujada.

- **La red es del partido, no del dibujo**: fondo, costados y techo frenan la pelota y ceden según la fuerza del tiro (hasta 85 cm). Una vez adentro no vuelve a cruzar la línea; queda en el arco hasta que la van a buscar.
- **Se ve ceder donde pega**: los hilos se estiran hasta la pelota, vuelven con un rebote y ondulan. Cuelga solo de los palos y del travesaño: las esquinas también se mueven, así que un tiro al ángulo se lleva la red puesta.
- Un tiro que se va por el costado la hunde desde afuera y no la atraviesa. Si da en el palo, la red tiembla.
- Quieta no cuesta nada: la malla se recalcula solo mientras se mueve (`GoalNet.cs`).
- Números en `match.json` y `match_indoor.json` (`Net`) y `view_tuning.json` (`Net`).

## D-288 · El córner va de palo a palo, y un aro marca dónde cae — Aceptada (error señalado por el usuario, 27/12/2026)
«El centro es con toda la potencia y llega al primer palo.» La carga iba de 12 a 45 metros, y casi todo ese recorrido caía antes del arco. Además el punto se calculaba en el piso y no a la altura de la cabeza, sin contar la comba. PASE, sin deslizar, la mandaba fuerte y por el piso a un defensor.

- **Un toque de PASE** es un centro al compañero mejor ubicado para cabecear.
- **Mantenerlo** la lleva del primer palo al segundo. La barra dice PRIMER PALO, AL MEDIO o SEGUNDO PALO, y un **aro en el césped** marca dónde cae. El joystick cambia la dirección.
- TIRO y CENTRO hacen lo mismo en el córner. El pase corto sigue: PASE con un compañero a menos de 14 metros hacia donde se apunta.
- En el tiro libre al costado del área, CENTRO funciona igual y TIRO va al arco.
- Como la pelota está quieta, el centro sale con la mitad del error de uno en movimiento.
- Números en `match.json` y `match_indoor.json` (`Rules.SetPieceCross…`, `Aerial.CrossAimSteps`).

## D-289 · En el córner no van los once: quedan jugadores atrás y uno arriba — Aceptada (error señalado por el usuario, 27/12/2026)
«Están todos los jugadores en el área y si recupera la pelota el rival o yo queda mano a mano con el arquero, corre 90 metros solo.» Era una regla del motor: en un córner o un tiro libre cercano, todos menos el arquero y un defensor iban al área, en los dos equipos.

- **El que ataca** manda a cabecear a los mejores de arriba, deja uno en la medialuna para el rebote y **tres cuidando la contra**: uno sobre el hombre que quedó arriba, uno de último y uno en la mitad.
- **El que defiende** pone uno en cada palo, uno en la entrada del área y el resto a marcar, y **deja al más rápido arriba**. Con expulsados defienden todos.
- Quedan menos atrás si se juega el empate sobre la hora (o con el DT en «muy ofensivo»), y más si se cuida la ventaja.
- Cada uno sostiene su lugar hasta que la pelota sale del área: antes, con el primer rechazo, los defensores volvían a su puesto y el segundo remate los encontraba mal parados.
- El 3 contra 3 no cambió. Números en `match.json` (`BoxPlay`), código en `MatchEngine.BoxRoles.cs`.

## D-290 · Los laterales cierran cuando el ataque viene por el medio — Aceptada (error señalado por el usuario, 27/12/2026)
«Cuando atacan por el centro los laterales no se involucran en la defensa.» Se quedaban a unos 19 metros del centro aunque la pelota estuviera en la puerta del área.

- Con la pelota por el medio, cerca del arco propio, el lateral **se cierra al lado de su central**: tapa el pase, sale a presionar o cubre.
- Si la pelota va por la otra banda, se cierra más y marca al que entra por el segundo palo. En su banda sale a la marca como siempre, y lejos del arco sigue abierto.
- Con defensas más juntas bajaban los goles. Se compensó con un poco más de puntería en los remates (`Ai.ShotAngleErrorDeg` y `Ai.ShotLoftErrorDeg`), para los dos equipos.
- Números en `match.json` (`Block.Tuck…`).

## D-291 · El entrenamiento sirve para todo el plantel, se nota en la cancha y muestra resultados — Aceptada (error señalado por el usuario, 27/12/2026)
«Revisa los entrenamientos, creo que no están funcionando.» Tenía razón en lo que importa. El enfoque y la intensidad solo hacían crecer a los de **hasta 24 años**; a los demás no les cambiaba nada. «Sugerir» ponía a trabajar a chicos de 16 años de la reserva. Y ninguna pantalla decía quién había mejorado.

- **Trabaja todo el plantel**, hasta los 33 años: cada semana cada jugador puede subir un punto en lo que se eligió. Se puede pasar el potencial en 2 puntos de media, no más.
- **Puesta a punto**: un enfoque sostenido dos o tres semanas suma hasta 4 puntos en esos atributos durante los partidos (3 en los físicos), y lo que no se trabaja resta 1 o 2. Equilibrado deja todo normal, como los rivales. Se pierde de a poco al cambiar de enfoque.
- **RESULTADOS** en la pantalla: quién mejoró en la semana, en qué, cuánto lleva en la temporada y cómo cambió su media. El buzón manda un aviso por semana.
- El **entrenamiento individual** sube un punto cada cuatro a seis semanas, empieza por los de primera y avisa cuando un jugador llegó a su techo.
- Los arqueros trabajan lo suyo (reflejos, blocaje, colocación, saque) y no la definición.
- Menos lesiones entrenando: a intensidad normal, de 16 a 8 por temporada; fuerte, de 36 a 19.
- El modo Entrenamiento de la cancha se revisó ejercicio por ejercicio y funciona: no se tocó.
- Números en `career.json` (`Training`).

## D-292 · Historial de los mercados de fichajes — Aceptada (pedido del usuario, 27/12/2026)
«Muestra el historial de los mercados de fichajes.» La carrera no guardaba los pases: solo quedaba el aviso en el buzón.

- En TRASPASOS hay una baldosa nueva, **HISTORIAL**: una página por ventana, con quién se fue, de dónde a dónde, cómo y por cuánto. Se ven los de tu club o los de todos, por fecha o por monto. Arriba dice cuánto gastaste, cuánto cobraste y cuál fue el pase más caro.
- Se anota cada pase en el momento en que el jugador se muda, venga de donde venga: compras, ventas, libres, préstamos, recompras y rescisiones.
- En una partida ya empezada el historial **arranca desde ahora**: los pases anteriores no quedaron guardados y no se inventan.

## D-293 · Pared: el que toca pica y tú manejas al que recibe — Aceptada (pedido del usuario, 27/12/2026)
«Permite que el jugador que lanza primero la pelota se largue en carrera y el que recibe, déjame que yo dé el pase, así espero que el jugador en carrera se encuentre solo.» Antes la devolución era automática y el control seguía con el que picaba.

- PARED toca al compañero mejor puesto y **el control pasa a él**. El que tocó sale en carrera a buscar un hueco lejos de su marca y sin quedar en fuera de juego.
- Si no hay nadie donde apuntas (o no apuntaste), la toca con el **mejor ubicado de alrededor**. Antes el botón no hacía nada.
- Un **aro en el césped** lo acompaña: naranja mientras está marcado, verde cuando está solo y el pase llega. PASE sin mover el joystick se la da a él; con el joystick, a donde apuntes. También se puede devolver de primera, gambetear o patear.
- **La IA hace lo mismo**: el que recibe aguanta la pelota y la devuelve cuando el que pica quedó solo; si no se libera, sigue la jugada.
- La lección PARED del entrenamiento se aprueba cuando la devolución llega.
- Números en `match.json` (`Moves.OneTwo…`), código en `MatchEngine.OneTwo.cs`. La prueba `pared` de la página la hace con los gestos táctiles.

## D-294 · Los que no tienen la pelota buscan el espacio — Aceptada (pedido del usuario, 27/12/2026)
«Los futbolistas sin balón pueden buscar el espacio, tanto para mí y para la IA.» Se quedaban en su puesto de la formación aunque estuvieran marcados.

- Cada uno mira varios lugares alrededor de su puesto y va al que está más libre, con línea de pase y sin encimarse con un compañero. Lo lejos que se aleja depende del puesto: el delantero y el enganche mucho, el volante central poco, los centrales nada.
- El lateral **pasa al ataque** por su banda cuando la pelota va por ahí. El otro se queda.
- **Rupturas**: cuando el que la lleva levanta la cabeza y tiene un segundo para pasarla, un delantero o volante pica a la espalda de la defensa, sin adelantarse a la línea. Uno por equipo a la vez.
- Vale igual para los dos equipos; leer mejor el juego (atributos) hace elegir mejor. El 3 contra 3 conserva lo suyo.
- Números en `match.json` (`OffBall`), código en `MatchEngine.OffBall.cs`.

## D-295 · Cada formación juega distinto y ninguna gana sola — Aceptada (pedido del usuario, 27/12/2026)
«Cada alineación tiene sus particularidades, que se sienta eso, y no quiero que haya una formación rota.» Solo cambiaban los puestos: el estilo era el mismo.

| | A qué juega | Le va bien contra | Le cuesta |
|---|---|---|---|
| 4-4-2 | dos líneas juntas, directo, centros y dos puntas que pican | pareja con la 4-3-3 | 3-5-2, 4-2-3-1, 4-3-1-2 |
| 4-3-3 | extremos abiertos, presión alta, defensa adelantada | 3-5-2 | deja la espalda: hace y recibe goles |
| 4-2-3-1 | doble pivote, enganche, toque paciente | 4-4-2 | 3-5-2, 4-3-1-2 |
| 3-5-2 | carrileros de ida y vuelta, gente en el medio | 4-4-2, 4-2-3-1 | 4-3-3 |
| 4-3-1-2 | rombo angosto, paredes, laterales que pasan | 4-4-2, 4-2-3-1 | las bandas: pareja con 4-3-3 y 3-5-2 |

- Se equilibraron **jugando todas contra todas** con planteles iguales (7.500 partidos en la medición final): terminan entre 1,28 y 1,40 puntos por partido, cuando el promedio es 1,35. Una prueba lo vigila.
- La formación sin pelota aporta su parte defensiva (presión, altura de la línea, bloque) y la de con pelota, la ofensiva. Cada parte actúa solo en su momento: en la primera versión la defensa adelantada de la 4-3-3 también empujaba a los delanteros, y caían en fuera de juego.
- **Se elige viendo las cinco juntas**: tocando el nombre de la formación en la alineación (amistoso y carrera) o en la pausa aparecen el dibujo, a qué juega, su fuerte, su flojo, la media de tu once con cada una y con qué juega el rival.
- **En la carrera todos los rivales jugaban 4-4-2.** Ahora cada club tiene la suya: la de su archivo o, si no, la que mejor le queda a su plantel y su estilo. Cambia con el DT, y el informe del rival la dice con un consejo. Las partidas guardadas la reciben al abrirlas.
- La **3-5-2 no se podía elegir en la carrera**: faltaba en la lista. Corregido.
- Los partidos simulados tienen los mismos cruces, más suaves (`matchsim.json`).
- Números en `match.json` (`Shapes`) y `career.json` (`Identity`), código en `FormationProfile.cs` y `MatchEngine.Shape.cs`. La prueba `formaciones` de la página las elige en el amistoso, la pausa y la carrera.

## D-296 · Las fichas de la formación no se tapan — Aceptada (27/12/2026)

- Mirando las cinco formaciones en la pantalla, en la 3-5-2 el líbero tapaba al arquero y en la 4-3-3 quedaba a medias la energía del volante central: hay cinco puestos casi en fila por el medio.
- Ahora el dibujo **aparta lo justo las fichas que se pisan**, por el lado que menos haya que moverlas y con los dos costados iguales. Vale para el once (amistoso y carrera), la presentación del partido y la pausa. Es solo el dibujo: los puestos en la cancha no cambian.
- El historial de mercados muestra los clubes largos con su **nombre corto** («Godoy Cruz») en vez de cortados con puntos.
- Se sacó de la alineación el aviso «Toca la formación para comparar las cinco»: junto a los otros dos hacía que todo quedara en letra chica y en dos renglones. El botón azul del centro es el que abre la comparación.
- Código en `LineupBoard.Spread`. La prueba `formaciones` de la página mide la separación en las cinco.

## D-297 · El motor va comprimido dentro de la página — Aceptada (27/12/2026)

- Con lo nuevo, la página quedó a **1 KB del límite de 16 MB**. Sacar más archivos al costado (D-233) no alcanzaba: lo que pesa es el motor compilado, y ese tiene que estar sí o sí.
- Ahora el motor va **comprimido (gzip) y el navegador lo abre al arrancar**: la página pasó de 16,0 a **8,6 MB** y quedan 7,4 MB libres. Los navegadores que ya podían correr el juego saben hacerlo; el guardado ya usaba lo mismo.
- Tiempo de apertura medido con el procesador frenado cuatro veces, cuatro aperturas de cada una en dos tandas: antes 8,2–9,9 s, ahora 8,2–10,8 s (promedio 8,8 y 9,0 s): igual, dentro de lo que varía de una apertura a otra.
- Código en `Web/bundle.py`.

## D-298 · En el saque del medio, el que saca está del lado de su arco — Aceptada (pedido del usuario, 27/12/2026)
«En los saques de inicio, el jugador está detrás de la pelota, corregí eso.»
- El que sacaba esperaba en un lugar y, para patear, tenía que rodear la pelota o **la atravesaba**: por eso se lo veía mal parado.
- Ahora espera ya colocado, a un paso y del lado de su propio arco, mirando a quien le va a dar el pase. Es la misma regla de tiros libres y córners (D-276).
- Código en `MatchEngine.Taker.cs` y `MatchEngine.Referee.cs`.

## D-299 · El arquero con la pelota: camina, tiene seis segundos reales y la puede jugar con el pie — Aceptada (pedido del usuario, 27/12/2026)
- **Las piernas se mueven.** Con la pelota en las manos el cuerpo repetía la pose de «parado» y se deslizaba. Ahora camina y corre con los brazos ocupados.
- **Seis segundos reales**, para el del usuario y el de la IA. Se contaban en tiempo de simulación, que corre distinto según la duración de partido elegida. Una cuenta regresiva se ve en la cancha; al cumplirse, **la saca solo** hacia donde esté mejor.
- **AL PIE**: el arquero baja la pelota y sale jugando. Desde ahí es un jugador más: se la pueden sacar y no puede volver a agarrarla con la mano hasta que la toque otro. El botón aparece solo con la pelota en las manos.
- La IA también lo hace, si no tiene a nadie a menos de 14 m y más cuanto mejor juega con los pies.
- De paso se cerraron dos trampas: soltarla y volver a agarrarla para empezar la cuenta otra vez, y quedársela en las manos afuera del área.
- Números en `match.json` (`KeeperBall`), código en `MatchEngine.KeeperBall.cs`. La prueba `arquero` de la página lo mide: 6,0 s.

## D-300 · Hacer salir al arquero a tapar — Aceptada (pedido del usuario, 27/12/2026)
- Con un rival a menos de 34 m del arco, **mantener CAMBIAR** hace salir al arquero; al soltarlo, vuelve. En el teclado y el mando tiene su propia tecla.
- Cerca del que patea achica: cubre 1,7 m a cada lado. Es una decisión, no una ventaja: si sale, el rival de la IA puede **picarla por arriba o gambetearlo**, y cuanto más lejos salió, más lo busca.
- Medido en un mano a mano desde 28 m: 61 % de gol sin salir, **35 % saliendo**; en ángulo, 50 % y 28 %. Tenerlo siempre afuera sale caro: 1,73 goles en contra por partido, contra 1,43.
- Números en `match.json` (`KeeperRush`), código en `MatchEngine.KeeperRush.cs`.

## D-301 · Una sola pantalla de equipo, antes y durante el partido — Aceptada (pedido del usuario, 27/12/2026)
«Las funciones que se repiten no tienen el mismo diseño, por ejemplo las formaciones.»
- La formación, los cambios, el estilo, las instrucciones y los pateadores estaban escritos **dos veces**, con otro dibujo y otros nombres en el once inicial y en la pausa. Ahora hay una sola hoja (`SquadSheet`) y una sola lista de opciones (`TacticChoices`), que usan las dos pantallas y el amistoso.
- Elegir club se ve igual en la carrera y en el torneo.
- Al unirlas aparecieron cosas que se podían en un lado y no en el otro. En el partido ahora se cambia también **el estilo y las instrucciones**, y las jugadas elegidas en la carrera (córners, faltas, marcas) ya vienen puestas.
- Se corrigió, además: elegir otro pateador olvidaba al anterior; los roles automáticos borraban los del estilo; algunos números salían con punto y otros con coma; la descripción del torneo prometía cosas que ese modo no tiene.
- Los partidos a medias guardan el estilo (foto del partido, versión 5). Los guardados antes se abren igual.

## D-302 · Los clubes de la IA venden con criterio — Aceptada (27/12/2026)
El usuario preguntó si hay errores para corregir. En el mercado había uno: cualquier club vendía a cualquiera, a precio de tabla, al primero con la plata.

| Ventas entre clubes de la IA (8 carreras de 2 años) | Antes | Ahora |
|---|---|---|
| Titulares vendidos | 93 % | **61 %** |
| A un club bastante peor | 13 % | **0 %** |
| Revendidos antes del año | 34 % | **0,4 %** |
| Precio sobre el valor | 1,10 | **1,32** |

- Un titular cuesta más (y una figura, mucho más), no se va a un club bastante peor, quien compra tiene que mejorar su once y el que recién llegó no se vende.
- El nivel de la liga y la distancia entre los de arriba y los de abajo quedan igual que antes: no se juntan todas las figuras en un club.
- Números en `career.json` (`AiWorld`), código en `CareerSession.AiWorld.cs`.

## D-303 · La carrera no se cae con el plantel corto — Aceptada (27/12/2026)
- Vendiendo, rescindiendo o dejando vencer contratos hasta tener menos de once, **cerrar el mes o abrir la alineación cortaba el juego**. Y el fichaje de urgencia que lo evita podía traer a un lesionado: quedaban diez y se cortaba igual.
- Ahora el club se completa antes de armar el once, y solo con jugadores que puedan jugar.
- Se encontró con una prueba que toca todo al azar: 83.628 acciones en carreras enteras, sin errores después de corregirlo.

## D-304 · 162 edades verificadas — Aceptada (27/12/2026)
- Las edades del archivo de equipos eran estimadas. Se cargaron **162 fechas de nacimiento de Wikipedia** (edad al 1/12/2026); quedan 65 jugadores que no se pudieron verificar y siguen como estimación. Los casos con homónimos dudosos se dejaron afuera.
- Con la edad se recalcularon el potencial y los atributos de esos jugadores. **Solo vale para carreras nuevas**: en las empezadas cada jugador ya tiene su historia.

## D-305 · La pelota no aparece en otro lado — Aceptada (27/12/2026)
Buscando errores, un control cuadro por cuadro mostró que la pelota **saltaba unas 36 veces por partido**, hasta 2,2 m:
- **Mal control** (16 por partido): aparecía en el piso y en el centro del cuerpo, aunque viniera a 1,90 m. Ahora se va desde donde la tocó y cae.
- **Recepción**: bajar una pelota alta duraba siempre una décima, viniera de donde viniera. Ahora tarda lo que tarda en llegar al pie.
- **Gambeta o choque con giro**: pasaba al otro lado del cuerpo en un cuadro. Ahora se acomoda.
- **Arquero**: se le pegaba al pecho desde 2 m. Ahora la lleva con las manos.
- **Volada imposible**: a quemarropa el arquero podía recorrer el arco a 47 m/s. Ahora nunca pasa de su mejor volada (7,5 m/s), con los mismos goles.
- **Remate de la IA a una pelota que todavía baja**: no contaba la altura y se iba por arriba.
- En 300 partidos después de corregirlo: ningún salto de la pelota. Queda uno del arquero, una vez cada 37 partidos, cuando agarra una pelota pegada a la línea de fondo: suavizarlo arriesga un gol en contra absurdo.
- Una prueba (`BallContinuityTests`) lo vigila. Números en `match.json` (`Player.ReceptionSettleSpeed`, `Player.CarryJump`, `Saves.GatherSpeed`).

## D-306 · Pruebas de estrés — Aceptada (27/12/2026)
- Además de las pruebas de siempre, se corrieron partidos y carreras con **controles y órdenes al azar**, revisando en cada paso que nada se trabe, se salga de la cancha ni quede en un estado imposible: 745 partidos de 11 contra 11, 635 de 3 contra 3, 546 guardando y retomando en cualquier momento, y 8 carreras.
- De ahí salieron D-303 y D-305. Lo que no cubren: lo que depende de Unity y del celular.

## D-307 · Los jugadores no giran sobre sí mismos — Aceptada (27/12/2026)
- **Causa:** el motor solo sabía mover a un jugador hacia donde miraba. Para correrse medio metro al costado o retroceder tenía que darse vuelta entero, dar el paso y volver a girar hacia la pelota.
- Ahora camina **de costado y hacia atrás** mirando la jugada: de frente va rápido, de costado menos y de espaldas menos todavía. Y si viene de girar mucho para un lado, no completa la vuelta.
- Vueltas enteras que se ven por partido: **de 141 a unas 30**; medias vueltas que se deshacen enseguida: de 157 a 101.
- En el 3 contra 3, sin esas vueltas la IA definía mejor y los goles subían de 6,5 a 7,4: se le bajó un poco la puntería (`IndoorShotError`) y quedaron en 6,5. Los tiros de la persona no cambian.
- Números en `match.json` (`Player.Step…`, `Player.Unwind…`), código en `PlayerMotion.cs`, prueba `MovementTests`.

## D-308 · Defender se entiende y funciona — Aceptada (27/12/2026)
El pedido: que no sea fácil, pero que los botones hagan lo que dicen. Lo que se encontró:
- **PRESIÓN** corría hacia donde estaba la pelota, no hacia donde iba, y con el dedo en PRESIÓN no se puede tocar ESPRINT: llegaba tarde siempre. Ahora le corta el paso y corre a fondo sola.
- **2ª MARCA** muchas veces elegía al mismo que ya presionaba. Ahora sale otro, por el lado contrario, y no se cambia a cada rato.
- **Los botones avisan:** BARRER se ilumina cuando el rival está a tiro y CAMBIAR cuando hay un compañero mejor ubicado.
- Uno contra uno manteniendo PRESIÓN: se recupera el 74 % (antes 62 %), en 3,2 s (antes 4,3), con las mismas faltas. Con 2ª marca: 53 % (antes 45 %).
- Para que no quede regalado se subió la firmeza del rival desde el nivel Amateur (`Difficulties.Duel`); la diferencia entre niveles sigue igual de marcada.

## D-309 · Barra de precisión y mira hasta los palos y afuera — Aceptada (27/12/2026)
- Penal: se apunta, se mantiene TIRO para la fuerza y, al soltar, el que patea toma carrera y **una aguja recorre la barra: un toque en cualquier lado la frena**. En el verde, la pelota va a donde se apuntó.
- **Tarde** se abre y se levanta; **temprano** sale mordida, baja y hacia el medio; sin tocar, sale muy desviada. El verde es más ancho con un buen pateador y con poca fuerza, y cambia de lugar en cada penal.
- **La mira llega a los palos, al travesaño y afuera:** apuntando al palo pega en el palo (29 de 30) y apuntando afuera se va afuera.
- La IA no usa barra: patea con sus atributos, como antes.
- Números en `match.json` (`Precision`), código en `MatchEngine.Precision.cs` y `PrecisionMeter.cs`.

## D-310 · Tiro libre cerca del área como un penal — Aceptada (27/12/2026)
- Hasta 32 m y con el arco a la vista, la cámara se pone **detrás de la pelota**, con la barrera y el arco de frente, la mira, la barra de precisión y **el recorrido marcado con puntos**.
- Desde ahí también se puede jugar: PASE al compañero y, deslizando hacia arriba, CENTRO. Desde más lejos o muy de costado sigue la cámara de siempre, porque es un centro.
- **El arquero espera sobre la línea** (`FreeKick.KeeperDepth`), tapado por la barrera los primeros 0,3 s (`KeeperBlind`), y al palo le cuesta más (`CornerPenalty`). Antes esperaba a 4 o 5 m del arco, como en una jugada: todo lo que bajaba justo bajo el travesaño le pasaba por encima (67 % de gol, hasta apuntando al medio) y lo demás le quedaba servido.
- **El globito tampoco es trampa:** ante una pelota que le pasaría por arriba se mete debajo del travesaño (`KeeperUnderBar`), y la fuerza mínima subió de 19 a 22,5 m/s (`SpeedMin`). Antes, el toque más suave bajo el travesaño entraba 3 de cada 4 veces, hasta al medio.
- Ahora, en el verde y a 25 m: al ángulo entra entre 3 y 4 de cada 10; al medio, 1 de cada 20. Con la aguja tarde, ninguno de 150. Le vale igual a la IA: gol directo entre 9 y 14 de cada 100.
- El árbitro se corre al costado para no tapar.

## D-311 · Comba: interior y exterior del pie — Aceptada (27/12/2026)
- **TIRO deslizado hacia un costado** le da comba para ese lado, y el botón dice con qué parte del pie: un diestro la cierra a la izquierda con el **interior** y la abre a la derecha con el **exterior**; un zurdo, al revés. El exterior dobla menos y es más difícil.
- Vale en jugada, tiro libre, córner y saque de arco. El jugador abre o cierra el pie al pegarle.
- **La IA también la usa**, según su técnica y si le tapan el tiro derecho: en 12 partidos, 37 con el interior y 7 con el exterior. En los córners la cierra hacia el arco o la abre según el lado.
- Los partidos entre equipos de la IA quedan en 2,78 goles (objetivo 2,5 a 2,9).
- Números en `match.json` (`Curve`), código en `MatchEngine.Curve.cs`, pruebas `DeadBallTests`.

## D-312 · Entrenamiento: atajar penales — Aceptada (27/12/2026)
- Séptimo ejercicio de ENTRENAMIENTO: el rival patea, la persona elige el palo y toca ATAJAR. Con práctica libre o desafío de 10, con marca propia.
- **Mirar cómo se perfila el que patea ayuda:** en 120 penales, quieto en el medio se atajan 12; adivinando, 34; leyendo el cuerpo, 40.
- **Sin esperas** (`Practice.RestartDelay`): en el entrenamiento todos arrancan ya en su lugar, así que no se espera como en un partido. El rival patea cada 5 s (antes 7), y en PENALES y TIROS LIBRES se puede patear a los 0,5 s (antes 2,8 y 1,7).

## D-313 · Tarjetas que funcionan y se ven — Aceptada (27/12/2026)
- **Por qué parecían rotas:** contra una persona el rival casi no cometía faltas (0,4 por partido: una amarilla cada 15 o 20 partidos y ninguna roja), la tarjeta no miraba cómo había sido la falta, el árbitro casi no llegaba a mostrarla y el expulsado desaparecía.
- **El rival ahora hace faltas:** unas 3 por partido y hasta 15 si se lo gambetea todo el tiempo. Se calma a partir de la tercera, se cuida en su área y el amonestado mete menos la pierna: gambetear sin parar no regala penales ni expulsiones, y la diferencia de gol por nivel quedó como estaba.
- **La tarjeta depende de la falta:** empujón, desde atrás, choque, barrida o barrida desde atrás; suma si corta un ataque, si el jugador ya hizo varias y según su agresividad. El **último hombre** que corta una ocasión clara ve la roja (en el área, penal y amarilla). El arquero no se va expulsado. Números en `match.json` (`Cards`), código en `CardConfig.cs` y `MatchEngine.Cards.cs`.
- **Se ve:** la cámara se acerca, el árbitro levanta la tarjeta (en la doble amarilla, primero la amarilla y después la roja) y el expulsado se va caminando. Un toque la saltea. Debajo del marcador quedan las tarjetas de cada equipo y el amonestado lleva la suya junto al nombre y en PLANTEL Y TÁCTICA.
- Si echan a un defensor, uno de los de arriba ocupa su lugar.
- **En la carrera:** cinco amarillas o la doble amarilla cuestan un partido; la roja directa, dos. Con cuatro el jugador queda **apercibido** (aviso, plantel y once inicial). La cuenta empieza de cero cada temporada.
- En el 3 contra 3 las tarjetas siguen con sus números de antes.

## D-314 · Ligas vivas de Brasil, Uruguay, España, Inglaterra e Italia — Aceptada (27/12/2026)
- Pedido del usuario: «arrancá con esas cinco ligas, equipos y ligas vivas». Quedan para más adelante las otras ligas y poder dirigir afuera.
- **Datos:** `Data/teams/leagues.json` (78 clubes, 2034 jugadores) y los clubes de Brasil y Uruguay que ya estaban en `continental.json`, puestos al día. Nombres, dorsales, nacionalidad y años de nacimiento salen de Wikipedia; **las medias, los puestos finos y los colores son estimación propia**. Los escudos los dibuja el juego: los reales, solo si los sube el usuario (D-66).
- **Edades:** la mitad de los jugadores (1339 de 2580) tiene su año de nacimiento, y entre ellos están casi todas las figuras. La mayoría sale de la fuente; 317, de Inglaterra e Italia sobre todo, se completaron a mano (`BORN` en `league_clubs.py`) porque la descarga se cortó con 60 de los 96 clubes. El resto lleva una edad estimada, siempre la misma.
- Se generan con `Tools/DataGen/league_wiki.py` y `league_teams.py`; lo que se edita a mano está en `league_clubs.py`. La formación de cada club es la que mejor aprovecha a sus figuras: con la que salía por estilo, Bellingham, De Bruyne y Arrascaeta iban al banco.
- **En la carrera cada liga juega sus partidos** en sus fechas reales: las sudamericanas dentro del año y las europeas de agosto a mayo. Al empezar en enero, las europeas ya van por la mitad.
- **TEMPORADA → LIGAS DEL MUNDO:** tabla, goleadores, partidos fecha por fecha y campeones de cada año. Tocar un club muestra sus jugadores en el mercado. Cuando una termina, llega la noticia.
- **Se conectan con lo demás:** los cupos de Libertadores y Sudamericana de Brasil y Uruguay salen de su tabla, y un club que vende o compra jugadores cambia de fuerza.
- **Simplificado a propósito:** no hay descensos, porque faltan sus segundas divisiones, y la liga uruguaya se juega a dos ruedas, sin Apertura, Clausura ni Intermedio.
- Se guarda solo lo jugado (`OperationsState.Blobs`), así las carreras ya empezadas también las tienen desde ahora. Números en `career.json` (`World`), código en `WorldLeague.cs` y `CareerSession.World.cs`.

## D-315 · Fichar en las ligas del mundo — Aceptada (27/12/2026)
- Los jugadores de las cinco ligas están en el mercado, con los mismos filtros (liga, equipo, puesto, edad y media).
- **Una figura que juega a un nivel mucho más alto no quiere venir**, ni pagando la cláusula, ni a préstamo ni con el contrato por vencer. Acepta hasta 3 puntos por encima del club, 1 más por cada año desde los 30 y 3 más si es argentina: un veterano que vuelve al país es posible. Si el club crece, vienen mejores. La ficha lo avisa antes de ofertar.
- **Precio de las figuras:** desde 80 de media el valor sube más rápido (`EliteFrom`, `EliteValuePerRating` en `management.json`). Antes un delantero de 89 costaba unos 19 millones de dólares. En la liga argentina no cambia casi nada (a lo sumo, a 1 de cada 100 jugadores).
- El cupo de extranjeros sigue igual (el usuario pidió dejarlo así).

## D-316 · Elegir liga en amistosos y torneos — Aceptada (27/12/2026)
- **Amistoso:** arriba de la grilla se elige la liga (Primera, Nacional B, las cinco nuevas y los países que solo tienen clubes de copa). Se abre en la liga del club elegido, ALEATORIO sortea entre los que se ven y el filtro por jerarquía sigue.
- La grilla usa siempre las mismas 16 tarjetas y calcula cada media recién cuando se ve: con 179 clubes, armar todas juntas se notaría en el teléfono.
- Los ajustes guardan los equipos **por nombre**: con el número de orden, sumar clubes cambiaba el equipo que cada uno tenía elegido.
- **Torneo:** botón LIGA en la ficha del club. Con una liga de otro país juegan todos contra todos, a una rueda, y no rige el cupo de extranjeros, que es una regla argentina. La carrera sigue siendo en la Argentina.

## D-317 · Figuras con su media y apellidos completos — Aceptada (27/12/2026)
- **Media de las figuras:** un arquero no podía verse por encima de 81, ni un delantero por encima de 89, porque los atributos de su puesto llegaban a 100. Courtois (89) salía con 81. Para compensar, el generador le subía todo lo demás y terminaba corriendo como un puntero.
- Lo que no entra en la escala se guarda aparte como **puntos de élite** (`AttributeSet.Elite`): cuentan para la media que se ve y para el valor de mercado, y **en la cancha no dan ninguna ventaja**. Si el jugador se viene abajo con los años, se apagan solos.
- Se guardan con la carrera (`elite_points`) y con el partido a medias (versión 4; las anteriores se siguen leyendo).
- En los amistosos la media es la misma que en el selector, también en los jugadores sin perfil propio.
- **Apellidos:** había tres funciones distintas para cortarlos. Ahora hay una (`PersonName`): «De Bruyne», «van Dijk», «de la Fuente», «Vinícius Jr.». En la espalda van sin tildes ni letras especiales; antes «Militão» salía «MILITO».

## D-318 · Cada continente suena distinto: Europa con su tribuna, Sudamérica con su grito de gol — Aceptada (pedido del usuario, 27/12/2026)
«Lo que tienen nombre en inglés, usalos para las hinchadas de los países europeos. Hay un grito de gol que podés usarlo para cuando hay un gol en las ligas de Sudamérica».

- **Quién decide**: el dueño de casa, como siempre (D-54). Cada liga dice de qué continente es (`Continent` en `Data/balance/career.json`); los clubes sin liga propia en el juego son sudamericanos.
- **Europa** (España, Inglaterra e Italia): ambiente, festejo de gol, silbato y los tres silbatos del final. **No suenan los temas de las hinchadas argentinas**: en su lugar el ambiente va más fuerte, para que el estadio quede igual de lleno.
- **Sudamérica**: el gol del local arranca con el grito nuevo y el estadio lo sigue con el festejo de siempre, que dura más. Los temas (La 12 con Boca, el repertorio con los demás) no cambian. El gol visitante sigue siendo lamento y silencio: la tribuna es toda del local.
- **Archivos**: los originales del usuario están en `Tools/audios_originales`, fuera de Unity para que la app no los cargue dos veces; `convertir.sh` arma las versiones del juego (mono, 32 kHz, volumen parejo). Se cargan al empezar el partido y se descargan al salir. En la página van en `cantos/`. Si alguno no llega, suena lo de siempre.
- **Marca de agua**: los cuatro de TunePocket son muestras («Preview»). Tres tienen una voz grabada encima: ambiente (segundos 9, 34 y 61), festejo (6) y silbatos del final (2,6). Medido comparando las formas de onda; un reconocedor de voz la entiende como «tunepocket dot com». **No se la sacó**: está puesta para que la muestra no reemplace al archivo con licencia. Con las versiones sin voz, basta reemplazar los originales con el mismo nombre y correr `convertir.sh`. **El usuario eligió dejarlas así por ahora** (28/12/2026: «Dejá los audios de TunePocket por ahora»).

Probado en Chromium con `Web/sesion.js tribunas`: qué archivos pide cada país, qué arranca en un gol local, en uno visitante y al final, y el reemplazo sin internet. En Unity compila; no se ejecutó.

## D-319 · La liga conserva su nivel con los años: cantera corregida y rivales que fichan libres — Aceptada (pedido del usuario, 28/12/2026)
«Sí, corregí la cantera y los fichajes de los rivales». Medido antes de tocar nada: en 10 temporadas los rivales bajaban de 68,6 a 52,5 de media y el usuario terminaba jugando solo.

- **Causa 1, la escala de los juveniles.** El juego tiene dos escalas: la media que se ve y la del crecimiento, unos diez puntos más alta. El techo de los chicos se pensaba en la primera y se guardaba en la segunda: el que prometía 58 se frenaba en 48. La reserva y los informes de los reclutadores mostraban ese número sin convertir. Ahora se piensa y se muestra siempre como la media que se ve (`RosterFactory.ShownPotential`), y se convierte al guardarlo (`YouthIntake.FillLevel`).
- **Causa 2, los rivales no fichaban libres.** Solo completaban el plantel a fin de año, y primero con sus canteranos: quedaban unos 180 jugadores de 65 o más sin club. Ahora:
  - **Todo el año**: cada lunes, entre todos, firman hasta cuatro libres que les sirven (`FreeSigningsPerWeek`). El libre elige el mejor club en el que entraría en la rotación. Con el plantel o los sueldos completos, el club solo lo toma si deja ir a uno peor de esa línea, y no suelta a quien llegó hace menos de un año. Son pocos por semana para que el usuario llegue a ficharlos; si se va uno de su lista de ojeo, le avisa.
  - **Al cerrar la temporada**: completan el plantel por la línea en la que más les falta, de a uno por club, y eligen entre su canterano y el mejor libre. El canterano gana si está a cuatro puntos o menos.
  - **Al recortar el plantel o no renovar**: a los jóvenes se los mira también por su techo, así no se va primero la promesa.
- **Las mismas reglas que el usuario**: cupo de extranjeros y presupuesto de sueldos. Además, un club en deuda no suma sueldos y el que paga más de lo que ingresa los baja de a poco (`AiWageTrim`).
- **Cantera**: techo medio 59 con cantera de nivel 1 (uno de cada diez pasa de 70 y uno de cada cien, de 79). Subir la cantera, el entrenador, el complejo y la opinión de los reclutadores suman menos puntos que antes por escalón: esos valores compensaban el error de escala y sin él daban juveniles exagerados. Los clubes de más prestigio reciben chicos algo mejores que los demás.
- **Partidas ya empezadas**: al cargarlas se corrige el techo de los juveniles una sola vez, en todos los clubes por igual. Los jugadores reales no cambian. Una liga que ya se había debilitado deja de caer, pero no recupera de golpe lo perdido.

Medición en `BALANCE.md`. `CareerLongRunTests` exige ahora que el nivel de los rivales no se mueva más de 1,5 puntos en cinco temporadas.

## D-320 · Cuatro errores de la carrera corregidos — Aceptada (pedido del usuario, 28/12/2026)
«Sí, corregí los cuatro errores y actualizá la página». Los cuatro salieron de la revisión anterior, con un programa que los repite; cada uno tiene ahora su prueba (`AuditFixes2Tests`), escrita y vista fallar antes de corregir.

- **El club que se deja casi vacío.** La IA solo completaba planteles al cerrar la temporada. Con menos de once, el partido de ese club fallaba, el día no avanzaba y la temporada no terminaba nunca. Ahora:
  - Al irse la persona (renuncia, despido u otro club), el plantel se completa **en el momento**, por la línea en la que más le falta, con tres arqueros como mínimo.
  - **Cada lunes** se revisan los clubes de la IA que quedaron cortos o sin arquero (`RefillShortSquads`).
  - Antes de **cualquier** partido, si no llegan a once, suben juveniles o firman libres de urgencia. Antes solo valía para el club de la persona.
  - Los partidos que hubieran quedado sin jugar por este error se juegan al avanzar: las carreras trabadas siguen.
- **Torneo suelto.** No hay directiva que eche a nadie. Con un club flojo pasaba en la mitad de los casos (6 de 12 en la Argentina, 8 de 12 en Uruguay) y se borraba el torneo. Un torneo guardado con el despido hecho se puede seguir.
- **Récord de goles en una temporada.** La cuenta vivía solo en memoria: al abrir la partida empezaba de cero (37 goles reales, 6 guardados). Ahora sale de las estadísticas guardadas, y si la marca había quedado corta en la temporada en curso se corrige sola, sin anunciarla. Los goles de copa internacional también cuentan, como en la ficha del jugador. Las marcas cortas de temporadas ya cerradas no se pueden recuperar.
- **Noticia con paréntesis vacío.** El rumor sobre un jugador libre tiene su propio texto (`news.press_link_free`).

## D-321 · Quitarle la pelota a la IA: presión y barrida que funcionan — Aceptada (pedido del usuario, 28/12/2026)
«Corregí la defensa del jugador persona. Xq la presión ni las barridas funcionan, es muy difícil quitarle la pelota a la IA». Medido antes de tocar nada, con una persona simulada que ve con un cuarto de segundo de demora.

**Por qué no funcionaban**
- **PRESIÓN**: el jugador llegaba al rival el 70 % de las veces, pero le entraba menos de la mitad. Encima del rival, el 79 % del tiempo era la espera de un segundo entre entrada y entrada, y la mitad del tiempo estaba de costado o atrás, donde no metía el pie. Además, más de la mitad de los rivales tocaban la pelota antes de 0,15 segundos: reflejos que nadie tiene.
- **BARRER**: iba a donde apuntaba el dedo, que siempre es donde el rival **estaba**. Y cuando la sacaba, la pelota salía para adelante: solo una de cada tres quedaba en el equipo.

**Qué cambia** (`humanDefence` y `rules` en `match.json`)
- PRESIÓN mete el pie también de costado y desde atrás, salvo pegado a la espalda, con menos probabilidad que de frente.
- **Insistir sirve**: cada entrada fallada al mismo rival hace más fácil la siguiente. La espera baja de 1 a 0,8 segundos.
- El rival que recibe con la persona yéndole encima **necesita dominar la pelota** antes de jugarla. Dos de cada cinco veces la toca igual de primera, y cerca del arco no espera nunca. Apurado, erra más pases.
- Apretando PRESIÓN, el jugador estira la pierna y corta el pase que le pasa al lado.
- BARRER **apunta solo** a donde se van a cruzar. Si el joystick pide claramente otro lado, manda el joystick. La pelota sale para el compañero más cercano, y barrer bien puesto es menos falta.
- Las ayudas son solo para el jugador que se maneja. El de la 2ª MARCA juega solo y sigue como antes: dárselas a los dos volvía los partidos un paseo.
- ¡QUITAR! se ilumina con la misma regla con la que se entra. La ayuda en pantalla lo explica.

**Para que siga habiendo partido**: el rival conserva la pelota mejor cuando lo están superando (`KeepBall`, D-262, sin cambios) y en Leyenda la pierde menos (`LoseBall` 0,6 → 0,45). La IA contra la IA no cambia: todo esto vale solo con una persona enfrente.

**3 contra 3**: conserva su presión, que ya sacaba la mitad de las pelotas. Solo cambia la barrida.

Probado y descartado: que el rival pierda el paso cuando se le entra (no sumaba), que la barrida deje la pelota al pie (se perdía más que pasándola) y subir la firmeza del rival al ser gambeteado (no compensaba nada).

La prueba de la persona que gambetea sola pasa a aceptar hasta 3,8 goles de ventaja en Profesional (antes 2). Con una muestra tres veces mayor, la versión anterior ya daba 2,3; ahora da 3,0. Ese jugador simulado presiona los noventa minutos sin demora, algo que ninguna persona hace.

## D-322 · Pretemporada: vacaciones, preparación y estado físico — Aceptada (pedido del usuario, 28/12/2026)
«Crea las pretemporadas. Antes de cada inicio de temporada […] planea el tiempo de vacaciones y entrenamientos para preparar el físico para el inicio de temporada». Entre la última fecha y el debut había semanas vacías: el calendario pasaba y el plantel seguía igual.

- **Cuándo.** Empieza al cerrar cada temporada y termina en el debut. Una carrera nueva arranca el 4 de enero, tres semanas antes de la primera fecha, con el plantel recién vuelto (antes, el 18). El Torneo suelto no tiene pretemporada.
- **Vacaciones o trabajo.** Se eligen las semanas de preparación (de 2 a 6; con el calendario de entonces entraban 4, ver D-327); los días que quedan son las vacaciones. Con menos de 14 días vuelven con pocas ganas (−6 de moral); con 21 o más, contentos (+4), pero cada día parado cuesta físico, más a los de 29 años o más y a los de poca resistencia.
- **Cada semana, un trabajo**: físico (el que más acerca a la forma, y cansa), equilibrado, técnico, ataque, defensa o recuperación. Hasta el debut manda ese plan; el de ENTRENAMIENTO vuelve después, sin tocarse.
- **Se ve antes de elegir**: con qué energía llega el plantel y con cuál llegan los rivales, que también se preparan. Llegar mal se nota en los primeros partidos: arrancan con menos energía. La diferencia se borra jugando, en un mes. Entrenar en pretemporada lesiona una vez y media lo que en el año.
- **Sin ventaja escondida**: el plan de base deja parejo con los rivales. Rinde más el que planifica, y no hay que tocar nada para seguir.
- **Partidas guardadas.** Una carrera anterior que está entre dos temporadas empieza la pretemporada con los días que le queden. Si el campeonato ya arrancó, la tiene al año siguiente.
- **Dónde.** TEMPORADA → PRETEMPORADA (`CareerPreSeasonScreen`): línea de tiempo con vacaciones, semanas, partidos y debut, y tres vistas: PLAN, TORNEOS y AMISTOSOS. El plan sin revisar y las invitaciones salen en PARA RESOLVER; el paso 2 de la guía del primer día lleva ahí.
- Los ajustes están en `preSeason`, en `career.json`.

## D-323 · Torneos de verano: varias invitaciones, con rivales y premios distintos — Aceptada (pedido del usuario, 28/12/2026)
«Los mini torneos, permite que reciba varias ofertas, cada una con equipos diferentes y con un premio diferente según los equipos».

- **Hasta cuatro invitaciones por pretemporada**, que llegan en días distintos y vencen tres días antes de empezar. Hay diez torneos con nombres inventados: en Mar del Plata, Córdoba, Salta, el Río de la Plata, Brasil, el Pacífico, Miami, el Mediterráneo, Madrid y Londres. A los de Europa y Miami invitan solo a clubes con prestigio.
- **Tres formatos**: partido único; triangular, todos contra todos; y cuadrangular, con semifinal, final y tercer puesto. El partido único y el cuadrangular, si hay empate, van directo a los penales; el triangular se define por puntos.
- **El premio sale de los equipos**: del prestigio y el nivel de los que participan. Boca cobra unos US$ 255.000 por ganar un cuadrangular en Chile y US$ 1.430.000 por ganarle a Atlético de Madrid, Napoli y Betis. Hay tres pagos: por ir, por salir segundo y por ser campeón.
- **Un viaje largo cansa** y se dice en la oferta. Un torneo que choca con otro partido no se puede aceptar, y la pantalla dice por qué.
- **Los partidos se juegan** en la cancha, en vista táctica o con resultado rápido, como los oficiales. Ganar la final tiene su fiesta de campeón (D-234).
- Las invitaciones que ya no se pueden aceptar no quedan en PARA RESOLVER.

## D-324 · Amistosos contra cualquier club, con ingresos — Aceptada (pedido del usuario, 28/12/2026)
«La posibilidad de crear amistosos contra cualquier equipo y ambos generan ingresos para el club».

- **Cualquier club del juego**: Primera, Nacional B, las cinco ligas de afuera y los de las copas. Se elige liga, rival, fecha y si es de local o de visitante. Hasta cuatro por pretemporada, con tres días entre partidos y tres antes del debut.
- **Lo que deja se ve antes de arreglarlo**: público, recaudación y lo que le queda al club. De local se paga al visitante, más caro cuanto más grande; de visitante paga el local. Se pueden cancelar hasta dos días antes.
- **Sirven para el físico, no para la tabla.** Cansan, dan ritmo y pueden lesionar; en la forma y la moral pesan la mitad que un partido oficial. No cuentan para goles, tarjetas, minutos ni récords.
- **Finanzas**: los premios y las recaudaciones de verano tienen su rubro, «Pretemporada».
- **De paso, un error viejo corregido**: los partidos de **local** de Libertadores y Sudamericana contra clubes de otro país no se podían empezar en 3D, porque el público se calculaba con un rival que no estaba en la liga. Tiene su prueba.
- **Pruebas ajustadas** por la fecha nueva de inicio: una copa continental espera 105 días en lugar de 90; la de rendimiento anual quita el trabajo de la semana de pretemporada, que antes no existía; y la de reclutamiento se detiene al llegar el informe.

## D-325 · Sección ESTADÍSTICAS: general, ataque, defensa y arqueros — Aceptada (pedido del usuario, 28/12/2026)
«Crea una sección para ver las estadísticas de los jugadores. No la encuentro en el juego, quiero ver estadísticas generales y de ataque y defensa».

- **Por qué no se encontraba.** Existía «Centro de datos» (D-142), última de las once baldosas de PLANTILLA y solo con partidos, goles, asistencias y nota. Se reemplaza: no quedan dos pantallas para lo mismo.
- **Dónde está.** Botón ESTADÍSTICAS en la CENTRAL, al lado de TABLA COMPLETA, y tercera baldosa de PLANTILLA. También en el Torneo suelto.
- **Cinco solapas.** GENERAL (partidos, titular, minutos, goles, asistencias, tarjetas, nota), ATAQUE (remates, al arco, puntería, goles esperados, pases), DEFENSA (recuperaciones, pases cortados, quites, remates tapados, faltas, vallas invictas), ARQUEROS (atajadas, porcentaje, goles recibidos) y EQUIPO (la campaña y quién es el primero en cada cosa).
- **Se ordena tocando el título** de la columna. El mejor de cada columna va en dorado, salvo en lo que cuesta caro (tarjetas, faltas, goles recibidos). En porcentajes, promedios y nota hace falta haber jugado o intentado al menos un cuarto que el que más (`playerStats.RankingShare`): uno de uno no es el mejor definidor del año.
- **Mi plantel o toda la liga**, en la temporada que se juega. Del plantel se guardan además las últimas 15 temporadas (`SeasonsKept`), que se recorren con las flechas; en la pretemporada se abre la que terminó.
- **Tocar un jugador abre su hoja**: todos los números, lo que hace cada 90 minutos, en qué puesto está entre los suyos y sus temporadas anteriores. Desde ahí se va a la ficha.
- **Qué se cuenta de nuevo.** El motor en tiempo real y el simulador llevan por jugador los pases cortados y los remates tapados. Cuentan los partidos oficiales; los de verano no (D-324).
- **Partidas guardadas.** Una carrera empezada conserva goles, asistencias y nota; lo demás se cuenta desde la actualización, y la pantalla lo avisa. Sin dato se muestra una raya, no un cero. Un partido a medias guardado con la versión anterior se sigue abriendo (muestra `partido-v5.curso`).
- **Costo**: unos 50 KB en una partida de 740 KB; la tabla de toda la liga se arma en 4 ms.

## D-326 · El simulador rápido reparte los números como el partido en la cancha — Aceptada (28/12/2026)
Al ver los números juntos aparecieron diferencias entre los partidos que se juegan y los que se simulan: el simulador seguía calibrado con un motor viejo.

- **Asistencias**: las daban los volantes defensivos y los defensores, porque usaban el reparto de los pases. Ahora las dan sobre todo los de arriba, como en la cancha. Faltas, tarjetas y recuperaciones también tienen su propio reparto por línea.
- **Remates** 6,6 → 4,5 por equipo, 56 % al arco (antes 40 %); **pases** 60 → 76, con 81 % de acierto (antes 86 %); **recuperaciones** 16,8 → 18,9. Suma quites, pases cortados y remates tapados.
- **Los resultados no cambian**: los goles esperados son los mismos. En ocho temporadas de comparación, goles, goleadores y nota media quedan iguales (`Docs/BALANCE.md`).

## D-327 · Hasta seis semanas de trabajo y segunda pretemporada a mitad de año — Aceptada (pedido del usuario, 28/12/2026)
«Permite elegir hasta 6 semanas de trabajo en la pretemporada. También permite que haya pretemporada […] entre junio y julio, entre el fin del torneo y el inicio del otro. Al menos en Argentina es así. En Europa posiblemente solo de junio a julio que arrancan las ligas».

- **Por qué no se llegaba a seis.** D-322 ya las preveía, pero la Promoción terminaba el 16 de diciembre y solo quedaban 40 días. Ahora la Promoción se juega a los 3 y a los 6 días de la última fecha, y el Trofeo de Campeones a los 7: el año cierra a más tardar entre el 5 y el 6 de diciembre y entran seis semanas más unas vacaciones cortas. El mínimo de vacaciones baja de 7 a 5 días. El plan de base son cuatro semanas.
- **Receso de mitad de año.** Empieza cuando el club juega su último partido oficial del semestre (como mucho 56 días antes) y termina en la primera fecha del Clausura. Trae lo mismo que la de verano: vacaciones, trabajo de cada semana, hasta cuatro invitaciones, hasta cuatro amistosos, e ingresos. De lo que se puso a punto entrenando queda la mitad. Los demás clubes de Primera también paran y vuelven igual de cortos de físico.
- **Junio libre de verdad.** El Clausura arranca el 26 de julio en todos los formatos (con 30 clubes arrancaba el 28 de junio). La fase de grupos de las copas continentales termina a fines de mayo y la Copa Argentina salta el receso: semifinales el 29 de julio y final el 16 de septiembre.
- **Con 22 clubes** las fechas ocupan casi todo el año: el Clausura arranca el 12 de julio y a mitad de año entran hasta tres semanas. En el verano, seis.
- **El Nacional B no para** *(cambiado en D-329)*: sus clubes solo tienen la de verano y sus jugadores no pierden físico en julio.
- **Europa, solo junio y julio.** Los torneos con clubes europeos (Madrid, Londres, Mediterráneo, Miami) invitan a mitad de año. En enero esos clubes están compitiendo: se les puede arreglar un amistoso, porque se pidió poder jugar contra cualquiera, pero llegan a pleno. En julio están de preparación, según la primera fecha de su liga. Se suma la Copa Mendoza, solo de invierno; Mar del Plata y Atlántico quedan solo para el verano. Dirigir clubes europeos todavía no existe; cuando exista, usará este mismo calendario.
- **Partidas guardadas.** Siguen con las fechas que ya tenían sorteadas este semestre. Si el club ya no tiene partidos hasta el Clausura y faltan al menos 22 días, la pretemporada empieza al día siguiente.
- Los ajustes están en `career.json` (`ClausuraFirstDay`, `ClausuraLastDay`, `CupRoundDays`, `PlayoffDelayDays`, `TrofeoDelayDays` y `preSeason`).

## D-328 · La pretemporada de mitad de año depende solo de los resultados; textos centrados en todas las pantallas — Aceptada (pedido del usuario, 28/12/2026)
«Depende de los resultados las pretemporadas se organizan o no. Si en ese hueco de mayo a julio no hay partidos es correcto armarlas. Pero si hay, lo ideal es que no. […] Corregí los textos, algunos están descentrados».

- **Regla única.** La pretemporada empieza al día siguiente del último partido oficial del club en el semestre. Si le queda algún partido antes del Clausura (cruces, Copa Argentina, copa continental), no se organiza. Antes, además, esperaba a fines de mayo y a que terminaran los cruces de los demás: al que quedaba afuera en abril no le servía de nada. Ahora empieza hasta 90 días antes del Clausura (`MidYearMaxDays`).
- **Partidos que todavía no están en el calendario.** Los cruces se arman ronda por ronda, así que también se mira si el club clasificó o ganó el último: mientras pueda seguir jugando, no hay pretemporada. Si al quedar libre faltan menos de 22 días, tampoco. Los demás clubes siguen parando como mucho 56 días.
- **La simulación frena ahí.** Al simular hasta una fecha o una cantidad de partidos, se detiene el día en que empieza la pretemporada: simulando 30 días de corrido se perdían las semanas que se podían elegir. Quien simula temporadas enteras no se detiene y queda con el plan por defecto.
- **Textos.** Se midieron en unas 750 pantallas con la versión web. Corregidos: GUARDAR y SALIR sobresalían del panel; la línea de tiempo de la pretemporada (VACACIONES tapado a medias, HOY y DEBUT fuera de lugar, rivales de los torneos sin centrar); CANCELAR al elegir de una lista; NUEVA CARRERA; la creación del DT; FIRMAR CONTRATO; el historial; EMPEZAR del entrenamiento; el cartel de los equipos del amistoso; las pestañas y la explicación de la galería; los beneficios de los proyectos; y los avisos de contratos y traspasos y los nombres largos de «Antes del partido», que se salían del recuadro.
- **Flechas que no se pueden usar.** Quedan en su lugar, apagadas (`UiButton.SetUsable`), en vez de esconderse: el texto entre las dos sigue centrado. Con una sola página no se muestra «Página 1/1».
- **Revisión permanente.** `Tools/build-web.sh --probar` mide los textos de cada pantalla que recorre (`Web/revisar_textos.py`) y falla si hay alguno corrido de su botón, salido de su recuadro o encimado con otro. Lo que está así a propósito figura en ese archivo.

## D-329 · Todo de «vos», letra mínima legible y Nacional B de dos ruedas — Aceptada (pedido del usuario, 28/12/2026)
«Haz la 1, 2 y 3. La 4, no juego en inglés», sobre cuatro correcciones propuestas.

- **Voseo.** El juego mezclaba «Creá» y «Tocá» con «Toca», «Elige» y «tienes». Se pasaron a «vos» unos 135 textos de pantallas y noticias. Reemplaza la costumbre anterior de usar formas neutras. Una prueba (`SpanishTexts_AlwaysSpeakWithVos`) falla si vuelve a aparecer una forma de «tú».
- **Letra mínima.** `UiKit.MinLetter` = 25: ninguna pantalla puede pedir menos. La carrera se dibuja al 88 % para dejar lugar a su barra, así que ahí 25 equivale a 22. Los textos largos todavía se achican para entrar, y ahí estaba lo peor (había renglones de 16). `Web/revisar_textos.py` avisa («CHICO») si algo queda por debajo de 22. Quedan afuera las iniciales dentro del escudo de los clubes sin imagen: el nombre está al lado.
- **Qué se reacomodó para que entrara.** Las explicaciones de «Antes del partido»; los nombres de los clubes al elegir equipo; las ayudas de táctica e instrucciones; los títulos de las tablas, con la letra angosta; los asuntos «Para resolver», con el plazo a continuación de la frase; las noticias de la central, tres en vez de cuatro y con lugar para leerlas enteras (todas siguen en el buzón); y los próximos días del calendario: cuatro más anchos en vez de cinco, con L o V junto al día y el rival debajo.
- **Nacional B.** Con 24 clubes o más se jugaba una sola rueda de zonas, que terminaba en abril: ocho meses sin partidos. Ahora son dos, la segunda con la localía invertida desde fines de julio, y termina en noviembre. Cada club juega entre 23 y 28 partidos en vez de 12 a 14. Cada rueda se reparte en 18 semanas (`SecondDivisionWheelWeeks`) con fines de semana libres intercalados, para que el receso no dure tres meses. Con menos de 24 clubes sigue como estaba: todos contra todos, ida y vuelta, de corrido.
- **Pretemporada de mitad de año en el Nacional B.** Con receso entre las ruedas, sus clubes también la tienen, con la misma regla de D-328. El receso se deduce del calendario: las partidas guardadas terminan la temporada con las fechas que ya tenían y toman el formato nuevo en la siguiente.
- **Inglés.** No se revisa, por decisión del usuario. Los archivos en inglés solo mantienen las mismas claves.

## D-330 · Traspasos en dos pasos — Aceptada (pedido del usuario, 28/12/2026)
«Transferencias: hazlas más realistas.»
- **Qué estaba mal.** Alcanzaba con que el club aceptara (o con pagar la cláusula) para que el jugador llegara ese mismo día, con el sueldo que ya tenía y sin opinar. El precio salía solo de la edad y la media, y los clubes ofertaban por jugadores que no necesitaban.
- **Una sola pantalla, dos pasos.** `CareerDealScreen` reemplaza los controles del panel del mercado. Paso 1, el club: monto, al contado o en cuotas, parte de una venta futura, cláusula o cesión. Paso 2, el jugador: sueldo, años y rol. Con un libre solo queda el segundo. Las respuestas siguen siendo en el momento, para no sumar esperas.
- **Precio según el caso.** Pesan la importancia del jugador en su club (figura, titular o suplente), los años de contrato que le quedan y un recargo del 35 % si vende el clásico rival. La pantalla dice en palabras por qué piden lo que piden.
- **El jugador decide.** Pide más si baja de nivel y menos si sube; con cuatro rondas sin acuerdo se cansa y no escucha ofertas por 30 días. No vienen los titulares de un club claramente mejor ni los que se identifican con el clásico. El acuerdo con el club vale 14 días.
- **Cuotas.** 40 % al firmar y dos cuotas, una cada seis meses, con 8 % de recargo. La deuda no puede pasar del 60 % de la caja.
- **Venta futura.** 10, 20 o 30 % para el que vende, a cambio de menos plata hoy. Vale al comprar y al vender. Excluye la recompra.
- **Ofertas con sentido.** Ofertan los clubes que necesitan ese puesto. Los de afuera pagan un 25 % más, pero de ellos no se conserva recompra ni porcentaje.
- **Sueldo que no entra.** La misma pantalla ofrece pasar de fichajes a sueldos lo justo para que entre.

## D-331 · Presupuesto que se entiende — Aceptada (pedido del usuario, 28/12/2026)
«Presupuesto: no lo termino de entender.»
- **Qué estaba mal.** Se veían cifras sueltas sin decir qué frenaba un gasto. Además, el presupuesto del usuario no se renovaba nunca: solo crecía vendiendo.
- **Dos respuestas arriba de todo.** «Podés gastar X» en fichajes y «Te quedan X por semana» en sueldos. Debajo, de dónde salen: lo que dio la directiva, el freno de la caja, lo apartado, las cuotas que se deben, el tope y en qué se va.
- **La caja, aparte.** De ahí salen sueldos, pases y obras; se ve lo que entró y salió en 30 días. Cada pase entre fichajes y sueldos dice en el botón cuánto se saca y cuánto se gana.
- **Se renueva cada temporada**, con entre el 20 y el 45 % de la caja según la confianza de la directiva; si quedaba más, se conserva.
- **Pedir más, una vez por temporada:** hace falta popularidad de 55 y plata de sobra en la caja.
- Los sueldos de menos de US$10 K se muestran con un decimal.

## D-332 · Cuerpo técnico en un solo lugar — Aceptada (pedido del usuario, 28/12/2026)
«El plantel "tecnico": ordenalo y que este en un solo lugar todos los empleados del club que forman parte del staff. Permite contratar, despedir o mejorarlos. Que tengan peso en el plantel de futbolistas.»
- **Qué estaba mal.** Se veían cuatro empleados dentro de Finanzas y un botón que los subía dos puntos sin costo; los reclutadores estaban en otra pantalla y varios puestos no hacían nada.
- **PLANTILLA → CUERPO TÉCNICO** (`CareerStaffScreen`): el técnico, siete puestos y los reclutadores, con nivel, sueldo y lo que aporta cada uno. Preparador físico y psicólogo son nuevos.
- **Contratar:** candidatos por puesto que se renuevan cada tanto. **Despedir:** indemnización y, si era de los buenos, baja el ánimo del plantel. **Mejorar:** un curso cuesta plata y semanas, suma un punto y sube el sueldo; cada uno tiene un techo.
- **Peso en el plantel.** Ayudante y entrenador de arqueros: progreso. Preparador físico: energía y lesiones al entrenar. Médico: duración de lesiones y recaídas. Psicólogo: ánimo. DT de juveniles: cantera. Ojeador: semanas para conocer a un jugador. Con nivel medio el efecto es neutro, así las partidas empezadas siguen igual.
- Todo cuenta en el tope de sueldos. Los números están en `career.json` (`Deals`, `Budget`, `Staff`).

## D-333 · Árbitros con nombre y estilo — Aceptada (pedido del usuario, 28/12/2026)
«Haz todas menos la 5», sobre seis propuestas para que el juego sea más realista. La 5 (charla con el plantel) no se hace.
- **Cuatro estilos:** parejo, el que deja jugar (menos faltas y tarjetas), el que saca tarjetas enseguida y el localista (cobra menos al de casa y más al visitante). Los nombres son inventados.
- **Quién dirige.** Se sortea con la semilla de la partida. En las copas continentales, uno de un tercer país. En los amistosos, uno cualquiera. En el 3 contra 3 no hay.
- **Se ve antes de jugar:** en LA PREVIA, con el historial del club con ese árbitro; en el renglón de la pantalla previa al partido y en la presentación.
- Vale igual para la persona y para la máquina, y también en los partidos simulados.
- La insignia del árbitro pasa a blanca y negra: la dorada parecía el escudo de Boca.

## D-334 · VAR corto y salteable — Aceptada (pedido del usuario, 28/12/2026)
- **Qué se revisa.** Goles con un último pase muy finito, penales por un roce, faltas en el borde del área y entradas de roja. Nada más.
- **Poco y corto.** Aparece en uno de cada cuatro partidos, dura unos seis segundos y se saltea con un toque. El reloj no corre; se suma un minuto de descuento.
- **Lo que se ve.** El árbitro se lleva la mano al auricular, marca la pantalla y da la decisión. Abajo, un panel dibuja la línea y los centímetros, el borde del área o la tarjeta. La tribuna espera en silencio y después festeja o protesta.
- **Cambia el partido de verdad.** Un gol anulado sale del marcador, de los goleadores y del mapa de tiros.
- Está en Primera, copas y amistosos; no en el Nacional B, la pretemporada, la tanda de penales ni el 3 contra 3. Se apaga en Ajustes.
- Un partido guardado en plena revisión se retoma ahí mismo (formato v6).

## D-335 · Césped que se gasta — Aceptada (pedido del usuario, 28/12/2026)
- Cada partido gasta la cancha, más con lluvia y menos cuanto mejor es el campo. Se recupera con los días: rápido en verano, lento en invierno.
- **Qué cambia.** Gastada, la pelota corre menos y pica mal, cuesta más el pase corto, se cansa más y hay más lesiones. Afecta a los dos equipos. Se ven los manchones.
- **Resembrar:** cuesta 120 millones de pesos y tarda doce días. Se hace en el estadio, y un aviso llega cuando conviene. Los rivales también resiembran.

## D-336 · Viajes y altura — Aceptada (pedido del usuario, 28/12/2026)
- **Viajes.** A más de 250 km el visitante llega con menos energía, y si es muy lejos tarda más en reponerse. Vale para todos los clubes.
- **Altura.** Desde los 1.500 m la visita se cansa más rápido y la pelota corre distinto. Pesa lo que hay de diferencia con la cancha propia.
- **Tres formas de viajar,** elegidas en LA PREVIA: normal, sin costo; chárter, que cansa menos; y viajar antes, que baja a la mitad el efecto de la altura. El buzón avisa cuatro días antes si el viaje es largo o hay altura; si no se elige nada, se viaja normal.
- **LA PREVIA** (`CareerMatchdayScreen`) junta árbitro, VAR, clima, cancha y viaje en una sola pantalla. Se abre desde la tarjeta del partido y desde TEMPORADA.
- La tarjeta del próximo partido ahora también muestra los de copas continentales, que se salteaba.

## D-337 · Torneo de reserva — Aceptada (pedido del usuario, 28/12/2026)
- Las reservas de los clubes de la división juegan una rueda, una fecha por semana de liga, con tabla, goleadores, campeón y un premio chico.
- **Juegan los chicos.** Los de primera sin convocar solo completan el equipo y casi no hacen los goles; el nivel del equipo es el de la cantera. La primera versión los ponía de titulares y los goleadores eran suplentes de primera.
- **Quién pide lugar en primera:** por goles, por nota o por tener ya nivel de titular. Se avisa una vez por temporada, y su nombre queda en dorado en la lista.
- Está en RESERVA Y CANTERA, pestaña TORNEO.

## D-338 · La ley del offside, punto por punto — Aceptada (pedido del usuario, 28/12/2026)
«Revisa la ley del offside en el juego», con el resumen de la Regla 11.
- **Ya se cumplía:** se juzga cuando el compañero la toca; mitad de cancha, pelota y penúltimo rival (aunque salga el arquero); en línea, habilitado; se cobra solo si interviene; el palo, la atajada y el rebote en un rival no habilitan; el rival que la juega a propósito, sí; no hay en saque de arco, lateral ni córner; tiro libre indirecto donde intervino.
- **Faltaba la interferencia sin tocarla.** No vale el gol si un adelantado le tapaba la visión al arquero o lo tenía encima: la pelota queda en la red y el cartel dice por qué. Tampoco puede disputarle la pelota a un rival; si el rival se queda con ella, sigue la jugada.
- **Rebote en un compañero.** Un mal control o un rebote en uno del mismo equipo borraba el offside. Ahora es un toque nuevo y se mide de nuevo.
- **Desvío al barrerse.** Una barrida de la máquina que apenas desvía la pelota ya no habilita al adelantado.
- **VAR con un pase viejo.** Podía anular un gol de córner, de lateral o tras un robo por un pase anterior a esa jugada. Ahora solo mira el último pase de la jugada del gol.
- **Pase atrás.** Vale lo que dice la IFAB: habilita estar detrás de la pelota al salir el pase, no la dirección en que va.
- **Tolerancia.** Sin VAR, el asistente deja seguir hasta 35 cm (duda a favor del que ataca); con VAR, un gol se revisa al centímetro. Se mide el centro del cuerpo, no cada parte.
- Pruebas: `OffsideLawTests` y el plan `offside` de la página. Mediciones en `BALANCE.md`.

## D-339 · Contratos del DT con exigencias — Aceptada (pedido del usuario, 28/12/2026)
«Permití los contratos de los técnicos. Al elegir un equipo el mismo debe plantear expectativas de logros y las debo cumplir. Si no las hago me despiden, los contratos son por una determinada cantidad de años o meses. Dependiendo la categoría del club las exigencias varían. Puedo renovar o no […] Dependiendo de mi rendimiento otros clubes me vienen a buscar, pueden ser de mejor calidad o no.»
- **Una exigencia excluyente por contrato.** Primera: los grandes y los de media tabla piden un puesto (parte de la cantidad de equipos: 22 %, 53 %); los chicos, no descender. Primera Nacional: los grandes piden ascender y los demás un puesto (35 %, 70 %). Los otros cuatro objetivos siguen moviendo solo la popularidad.
- **Se responde al cerrar la temporada.** Si no se cumplió, despido; un título ese año salva. La popularidad debajo del mínimo también despide, como antes. Las quejas de los hinchas pesan menos en clubes chicos y solo piden la salida del DT si además no se está cumpliendo.
- **Plazo:** 6 meses, 1 año o 2 años y medio según cuánto cartel tiene el DT frente al club; vence a fines de junio o de diciembre. El de junio también se evalúa al vencer.
- **Tomar un club empezado el año:** la exigencia se afloja hasta fin de temporada según dónde está el equipo, y después rige la completa.
- **Renovar:** el club propone 60 días antes del final si hoy se cumple. Si el equipo rindió de más, pide más. Se firma, se deja para después o se rechaza: en ese caso se cumple el contrato y se queda libre sin costo de reputación. Quien no contesta hasta 15 días después del final sigue en el club.
- **Pedir una mejora, una sola vez:** sueldo, tiempo o exigencia. «No descender» no se negocia.
- **Rendimiento** (puesto frente a lo pedido y puntos recientes): bueno, llaman clubes de hasta 16 puntos más de reputación; malo y todavía con trabajo, solo clubes más chicos que ofrecen empezar de nuevo.
- **Pantalla:** `CareerContractScreen`, una sola para propuesta, oferta, renovación y contrato vigente. Se abre al empezar la carrera, desde OFICINA → MI CONTRATO y desde VER CONTRATO en el mercado de técnicos.
- **Carreras guardadas:** el contrato viejo sigue y toma la exigencia que corresponde al club.
- Con `FireThreshold` en 0 nadie despide. En torneos sueltos no hay contrato.
- Pruebas: `CareerContractTests` y el plan `contrato` de la página. Mediciones en `BALANCE.md`.

## D-340 · Los delanteros no se van solos al arco — Aceptada (pedido del usuario, 29/12/2026)
«He visto que los delanteros sin sentido se acercan al arco en momentos del partido. Tanto míos como de la ia.»
- **Causa 1, solo la IA:** `OffsideMargin` valía −6: sus delanteros se paraban 6 m detrás de la defensa rival. Era un ajuste viejo (D-146) para que hubiera offsides. Ahora esperan en la línea.
- **Causa 2, los dos equipos:** la línea solo se miraba con la pelota en los pies de un compañero. En un saque, con la pelota suelta o en poder del rival, cada uno volvía a su puesto del dibujo, que podía quedar detrás de la defensa. Ahora `OnsideSpot` lo limita siempre: ni más allá del penúltimo rival ni de la pelota; en campo propio no hay límite.
- **Sigue igual lo que sí tiene sentido:** ruptura, pared, desmarque pedido, llegada al área cuando un compañero desborda, rebote, córner y tiro libre al área.
- **Los offsides** ahora salen de picar antes de tiempo (`BreakEarlyChance`), más seguido cuanto peor se ubica el jugador, y solo en la IA. Son menos que antes: de 1,1–1,2 a 0,3–0,4 por partido entre dos IA.
- **Formaciones:** sin ese adelanto, la 4-4-2 y la 3-5-2 perdían terreno y la 4-3-1-2 sacaba ventaja. Las dos primeras juegan un poco más juntas (`Compactness` 0,10 y 0,12) y vuelven a quedar parejas.
- Vale para la cancha de once; el 3 contra 3 no tiene offside y no cambia.
- Pruebas: `OnsideShapeTests`, `OffBallTests`. Mediciones en `BALANCE.md`.

## D-341 · Un estadio propio para cada club, con su barrio detrás — Aceptada (pedido del usuario, 29/12/2026)
«Revisa los estadios, para todos los equipos son los mismos. Dale personalidad a cada uno, dependiendo del equipo el estadio es más grande o chico. Si para un equipo chico, usa el estadio actual, pero agrega algo en el fondo para reemplazar el fondo gris.»
- **Causa:** los amistosos usaban siempre el mismo estadio lleno de cuatro anillos, y en la carrera solo cambiaba la cantidad de anillos.
- **Datos:** `Data/teams/stadiums.json` tiene un estilo por club (177): altura de cada costado, tribunas más o menos empinadas, esquinas cerradas o abiertas, techo, estructura (mástiles, arco, torres macizas o una torre), luces, palcos, alambrado, colores y entorno. Es una versión simplificada y propia, **sin marcas ni dibujos oficiales**. Se edita a mano.
- **Tamaño:** sale de la capacidad (`StadiumStyles.Rows`), escalón por escalón: hasta 20.000 personas, la bandeja única de siempre; desde ahí crece hasta 20 escalones a los 80.000. Nunca supera al estadio de antes, así que dibujar no cuesta más. (Desde D-345, los de 40.000 o más suman una segunda bandeja.) En la carrera, al ampliar tribunas el estadio crece y suma su techo y sus palcos.
- **Capacidad de 32 clubes sudamericanos** que no la tenían: aproximada por nosotros, solo para el dibujo.
- **Fondo:** `MatchView.Backdrop` dibuja cielo con nubes o estrellas, el horizonte del lugar (cordillera, sierras, mar, río, puerto, campo o ciudad) y las calles de alrededor, con las ventanas prendidas de noche. Es una sola malla con color por vértice que se pinta antes que todo. Lo tienen todos los estadios.
- **Un club que no está en el archivo** (creado o sede de un torneo de verano) recibe un estilo que sale de su nombre, siempre el mismo.
- **Partidos guardados:** el formato no cambia; al retomar, la capacidad se deduce del club y de los anillos guardados.
- **No cambian** la cancha cerrada del 3 contra 3 ni el estadio de la prueba de rendimiento (las mediciones se siguen pudiendo comparar), salvo el fondo de esta última.
- **De paso:** los amistosos muestran el nombre del estadio, y el césped se dibuja en cuadros: con dos triángulos enormes, en alguna imagen tapaba las líneas y las piernas.
- Pruebas: `StadiumStylesTests` y el plan `estadios` de la página.

## D-342 · Repliegue: nadie mira la jugada desde adelante — Aceptada (pedido del usuario, 29/12/2026)
«Revisa los huecos que dejan los defensores de la IA y los míos.» Se midió, se propuso y se aprobó.
- **Causa:** con el rival cerca del área, solo el 19 % de los volantes estaba del lado del arco; los centrales que salían volvían trotando; y las marcas se repartían por puesto, así que alguien quedaba suelto.
- **Volantes que bajan** (`DropBehindBall`): desde 60 m del arco propio se van metiendo detrás de la pelota; los de banda, 18 m más tarde. Los delanteros quedan para la contra.
- **Vuelta a fondo** (`RecoverySpeed`): el que fue superado por la pelota corre a máxima velocidad.
- **Rival suelto cerca del arco** (`MarkTheDangerous`): se reparte primero, empezando por el más cercano al arco. No toca al jugador que maneja la persona ni a quien tiene marca personal.
- **Vale para los dos equipos.** En el 3 contra 3 no cambia nada.
- De paso: la barrida de la persona gana la pelota el 48 % de las veces (42 % antes, medido con 600 casos).
- Pruebas: `RealFatigueTests`. Mediciones en `BALANCE.md`.

## D-343 · Cada atributo pesa lo que dice — Aceptada (pedido del usuario, 29/12/2026)
«Quiero que revises las medias y dime si influyen en el rendimiento.» La velocidad pesaba más que todo lo demás junto; definición, tiro, pase, visión y sacrificio casi no se notaban.
- **Velocidad:** la diferencia entre el más lento y el más rápido es menor (5,1 a 7,2 m/s; antes 4,1 a 7,6).
- **Definición y tiro:** más puntería, remates más cerca del palo y menos chance para el arquero. En penales y tiros libres manda la barra de precisión, como antes.
- **Pase y visión:** pases más justos, más difíciles de cortar y más fáciles de controlar; la visión encuentra al compañero libre y al que pica.
- **Sacrificio (`WorkRate`):** cuánto corre sin la pelota, cuánto baja y hasta dónde sale a tomar a un rival.
- Todo en `SkillConfig` (`Config.Skills`), solo en la cancha de once. El xG del informe se recalibró.
- **Formaciones:** con estos cambios se reemparejaron la 4-2-3-1 (más junta) y la 3-5-2 (carrileros que suben un poco menos).

## D-344 · Cansancio real — Aceptada (pedido del usuario, 29/12/2026)
«Sí, el cansancio hazlo real.»
- **En el partido depende del puesto**, como en los datos publicados: los de banda y los volantes son los que más corren a alta intensidad, y los centrales, los que menos. Ya no termina todo el mundo fundido.
- **El cansado regula:** trota más despacio, pero el pique lo hace igual, con lo que le queda. La duración elegida del partido no cambia cuánto se cansan.
- **El resultado rápido usa las mismas cuentas** (`MatchSimConfig.StaminaAfter`): puesto, resistencia, energía con la que llega y minutos. Antes un equipo cansado jugaba igual que uno entero.
- **Entre partidos** se recupera por día una parte de lo que falta: mucho al principio y poco al final. A las 48–72 horas todavía se nota y en una semana está entero.
- **Edad:** hasta los 22 se recupera algo más rápido; después de los 30, 5 % más lento por año (criterio nuestro, sin fuente).
- **Sin castigo doble:** llegar cansado bajaba los atributos y además la energía inicial. Las dos cosas siguen, pero más suaves (`FitnessPenalty` 0,08 y `UnfitStartStamina` 0,35).
- **Rotación:** la alineación automática y los rivales hacen descansar al cansado si hay otro parecido (`TiredPoints`: 3 puntos de media por cada 10 % de energía). **El once que eligió el DT no se toca** (D-285).
- El 3 contra 3 conserva su propio cansancio.
- Pruebas: `RealFatigueTests`. Mediciones y fuentes en `BALANCE.md`.

## D-345 · Segunda bandeja en los estadios grandes — Aceptada (pedido del usuario, 29/12/2026)

«Podés agregarle otra bandeja a los estadios de equipos grandes para simular que son más grandes?»

- **Quiénes:** los de 40.000 personas o más (`UpperCapacity` en `stadiums.json`): 12 de la Argentina y 53 del exterior. Los demás quedan igual. En la carrera, al ampliar tribunas y llegar a esa capacidad aparece la bandeja.
- **Cómo es:** los mismos escalones más 5 a 8 (de 20 a 28 en los más grandes), cortados al 58 %. Entre las dos bandejas hay un frente de 3,2 m más un escalón, con balcón que vuela sobre las últimas filas, antepecho con los colores del club, luces y trapos colgados. Donde el club tiene palcos, van en ese frente.
- **Un solo corte para todo el estadio:** las bandejas empalman en las esquinas. Una tribuna baja que llegaría con menos de 4 escalones arriba se queda con una sola.
- El telón, las tiras y las banderas de la popular ocupan la bandeja de abajo; la de arriba tiene sus banderas.
- **Costo** en triángulos por imagen, con la cámara de TV: River, el más grande, de 116.400 a 130.800 (+12 %), con las mismas llamadas de dibujo; Racing, igual que antes. Mirando todo el estadio, River +22 %. Entra en 256 MB. En el A13 no está medido.
- La prueba de rendimiento y el 3 contra 3 conservan su estadio.
- Pruebas: `StadiumStylesTests` y el plan `estadios` de la página.

## D-346 · Las canchas de Boca, River, Independiente, Racing y San Lorenzo, según sus fotos — Aceptada (pedido del usuario, 29/12/2026)

«Podés replicar en el juego esas canchas» (con fotos de las cinco).

- **Boca:** herradura de tres bandejas (azul, amarilla y azul) y, enfrente de la cámara, la torre vertical de palcos con cinco pisos de balcones con gente. Las dos esquinas de ese lado quedan abiertas.
- **River:** vuelta completa y ovalada, dos bandejas, butacas blancas y grises.
- **Independiente:** cuatro tribunas separadas de dos bandejas, con una torre roja en cada esquina.
- **Racing:** óvalo con techo en toda la vuelta, butacas a franjas celestes y blancas, pasto alrededor y la torre blanca y fina.
- **San Lorenzo:** una sola bandeja alta y empinada, franjas azules y rojas, y la platea techada separada de las otras tres tribunas.
- **Cómo:** campos nuevos en `StadiumStyle` (`Trays`, `Tower`, `OpenFar`, `Round`, `Gap`, `CornerTowers`, `Seats`, `Stripes`) y la estructura `Needle`. Sirven para cualquier otro club desde `stadiums.json`.
- **Límites:** en el óvalo se curvan las esquinas (15 a 21 m de radio) y los lados siguen rectos; para que la curva no pise los carteles, las tribunas se alejan (`Gap`). Con la tribuna llena, el público tapa casi todo el color de las butacas. No se dibujan los escudos ni las letras pintadas en las tribunas, ni la fachada de afuera, que ninguna cámara del juego muestra. De qué lado queda cada tribuna respecto de la cámara es criterio nuestro.
- Pruebas: `StadiumStylesTests` y el plan `estadios`.
- **Costo** con la cámara de TV: River 134.100 triángulos por imagen (130.800 con D-345); Racing 113.400 (igual); Boca 94.600; todos entran en 256 MB. En el A13 no está medido.

## D-347 · La Bombonera corregida y bandejas nuevas tribuna por tribuna, con mapa — Aceptada (pedido del usuario, 29/12/2026)

«Revisá el estadio de Boca, las esquinas. Al remodelar cualquier estadio, permití crear una o varias bandejas y mostrar un mapa del estadio con las tribunas que quiero crear. En la parte de los palcos de la cancha de Boca es solo palco, no hay tribunas, son plateas y palcos.»

- **Esquinas de Boca:** las tres bandejas doblan hacia los palcos y terminan contra una torre azul con mástil en cada punta (`Sweep`); antes quedaban abiertas. Las dos del lado de la cámara son más redondas. Corrige lo de D-346.
- **Palcos de Boca:** platea abajo, un piso vidriado y tres de balcones de cemento claro con baranda y tabiques, y techo con luces. La gente está sentada (`BoxSeatedShare`) y no hay telón, tiras ni banderas de la hinchada.
- **Mapa** (`StandMap`, solapa TRIBUNAS de REMODELAR ESTADIO): la cancha desde arriba con las cuatro tribunas. Cada toque suma una bandeja; cuando no entra otra, las quita. Muestra lo que hay, lo elegido y lo que está en obra. Se eligen varias y se contratan juntas como una sola obra.
- **Hasta cuatro bandejas por tribuna**, para que también se pueda ampliar un estadio que ya tiene tres. Donde hay palcos no se agregan bandejas sino hasta dos pisos de palcos.
- **Costo, lugares y semanas** en `career.json` (`TraySeats`, `TrayCost`, `TrayWeeks`), parecidos por lugar a los niveles de antes. Las obras simultáneas tardan lo de la más larga más el 35 % de las otras, y cada lado en obra cierra el 8 % de la cancha.
- **Lo construido se ve en el partido:** crece solo esa tribuna y el resto queda igual (`StadiumStyles.Rows` con `StandBuild`). Mientras dura la obra hay andamios en esa tribuna, salvo en la del lado de la cámara y en los palcos.
- **Partidas viejas:** una obra de tribunas ya contratada termina como antes. Lo construido se guarda aparte (`stands.built`, `stands.plan`) y el partido a medias lo recuerda (formato 6, muestra `partido-v7.curso`).
- **Límite:** las esquinas llegan hasta la altura de la más baja de las dos tribunas que unen, como hasta ahora.
- **Costo gráfico** con la cámara de TV: Boca 96.100 triángulos (94.600 antes); River con cuatro bandejas en todo el estadio, el peor caso, 160.200 (134.100 sin ampliar). Entran en 256 MB. En el A13 no está medido.
- Pruebas: `StandPlanTests`, `MatchTapeTests` y los planes `obras` y `estadios` (`--bandejas`) de la página.

## D-348 · Esquinas en curva lisa, cambios en cualquier orden y colores de libre y ocupado — Aceptada (pedido del usuario, 29/12/2026)

«Suavizá las esquinas de los estadios, tratá de que sea lo más fiel a las fotos. En el partido 3D, al hacer cambios, permití seleccionar primero el suplente. Mostrá solo los suplentes disponibles en el banco; ahora muestra a todos y los cambios hechos. También realzá los colores de los objetos disponibles y los libres (por ejemplo, los dorsales).»

- **Esquinas:** cada fila, muro, faja, baranda y techo de una esquina es ahora un tramo de anillo continuo (`MatchView.Ring`, `MeshMerge.Ribbon`) con la luz corrida, en lugar de cajas rectas de 4 m. Los pasillos suben derechos hacia afuera y las franjas de butacas se abren en abanico.
- **Radios** según las fotos, en `stadiums.json`: Boca 9 m, River 26, Racing 30, San Lorenzo e Independiente 11. Los estadios cerrados sin radio propio, también los chicos, doblan a 6 m (`SoftRound`, `SoftGap`). Los de tribunas separadas siguen con las esquinas abiertas y la cancha cerrada de 3 contra 3 no cambia.
- **Independiente:** la bandeja de abajo da la vuelta por las esquinas y las torres, ahora redondas, quedan detrás; las bandejas altas siguen separadas. Corrige lo de D-346.
- **Límite:** cuanto más grande el radio, más se alejan las tribunas de los carteles (`Gap`), porque la curva no puede pisarlos.
- **Cambios:** se toca primero al que entra o primero al que sale. Con el suplente elegido, los once se marcan en verde. El banco muestra solo a los que pueden entrar; el que ya entró no aparece. La otra columna muestra únicamente los cambios pedidos que faltan hacer, y si no hay ninguno se esconde.
- **Colores:** verde, libre o disponible (`UiTheme.Available`); casi negro, ocupado (`UiTheme.Taken`); dorado, el actual; azul, el elegido. Se usa en los dorsales, con leyenda, y en el banco y los no convocados del once inicial, el amistoso y el partido. En el once inicial, el que no puede jugar sigue en rojo.
- **Costo gráfico** con la cámara de TV: baja, porque se dibujan solo las caras que se ven. Triángulos por imagen: River 93.700 (134.100 antes), Racing 83.700 (113.400), Boca 76.700 (96.100). En el A13 no está medido.
- Pruebas: `StadiumStylesTests` y los planes `estadios`, `formaciones` (cambio empezando por el suplente) y `pases` (dorsales) de la página.

## D-349 · Los cambios de la ventana se ven, se corrigen y se anulan — Aceptada (pedido del usuario, 29/12/2026)

«Al hacer cambios en los partidos permití ver quién salió en esa ventana para poder cancelar el cambio en caso de error o para cambiarlo por un jugador diferente.»

- **Causa:** con el juego detenido el cambio se hacía en el acto y ya no figuraba en ningún lado.
- **Ahora** todo cambio queda pedido hasta que el partido sigue (o empieza el segundo tiempo). La columna ESTA VENTANA muestra quién entra y quién sale.
- Tocando un cambio, en la columna o en la cancha: otro suplente reemplaza al que entra, otro titular reemplaza al que sale, y ANULAR ESTE CAMBIO borra solo ese. Sin nada elegido, ANULAR CAMBIOS borra todos.
- Lo anulado no gasta cupo ni ventana. Un cambio de una ventana anterior no se deshace, como en el reglamento.
- Corrige lo de D-348: la columna ya mostraba solo lo pendiente, pero con el juego parado quedaba vacía.
- Pruebas: `SubstitutionTests`, `MatchTapeTests` y el plan `formaciones` de la página.

## D-350 · Al volver de la alineación el menú de la pausa ya está — Aceptada (pedido del usuario, 29/12/2026)

«Al volver de la alineación la pantalla está sin las opciones, debo tocar la pantalla de nuevo para que aparezca el menú.»

- **Causa:** VOLVER cerraba el panel, pero las opciones se recalculaban recién con el toque siguiente. Pasaba lo mismo al salir de AJUSTES RÁPIDOS; se corrigieron los dos.
- Prueba: el plan `formaciones` de la página revisa que REANUDAR esté sin otro toque.

## D-351 · Entre varios se la sacan — Aceptada (pedido del usuario, 29/12/2026)

«Durante los partidos, 4 jugadores no le pueden sacar la pelota a la IA o a mí, no es real.»

- **Causa:** solo los dos que presionan (y la segunda marca) intentaban quitarla; los demás acompañaban. Además, estar rodeado no hacía más difícil conservarla.
- **Ahora** el que está a 2,4 m de la pelota también va a buscarla, y desde tres rivales encima cada uno suma 20 puntos a la chance de quitarla (hasta 40), con menos faltas. Vale igual para la persona y para la IA.
- Contra uno o dos rivales no cambia nada: la gambeta sigue sirviendo. En 3 contra 3 tampoco.
- Los números están en `match.json` (`Duel`) y las mediciones en `BALANCE.md`.
- Pruebas: `CrowdTests`.

## D-352 · Faltas: menos choques después de barrer y a la vista de quién fueron — Aceptada (pedido del usuario, 29/12/2026)

«Muchas veces barro y cobran falta para mí. Revisá las faltas y cómo las cobrás y para quién, corregí los errores.»

- **Lo que se revisó:** la falta siempre fue del que la hizo y el tiro libre del otro equipo. Lo que confundía eran tres cosas:
  1. Tras una barrida limpia, el rival le pegaba enseguida al que recibía la pelota: 13 de las 35 faltas posteriores a una barrida de la persona eran de la IA. Durante dos segundos después de una barrida, disputar esa pelota casi no termina en falta (`ScrambleSeconds`, `ScrambleFoulScale`).
  2. El cartel TIRO LIBRE tapaba en el acto al de la falta. Ahora dice FALTA DE (apellido) y abajo para quién es el tiro libre o el penal.
  3. Si había ley de ventaja, el silbato llegaba segundos después, pegado a otra jugada. Ahora avisa que se terminó la ventaja y de quién había sido la falta.
- Pruebas: `CrowdTests`; el cartel se ve en el plan `tarjetas` de la página.

## D-353 · La tienda del club — Aceptada (pedido del usuario, 29/12/2026)

«El merchandising que figura en el presupuesto no veo la opción de crear algo que lo maneje; si no hay, permití crear algo y poder mejorarlo como las otras partes que se remodelan.»

- **Causa:** el merchandising entraba solo con el nivel 2 de SERVICIOS y ninguna pantalla lo decía.
- **Ahora** hay una solapa TIENDA en REMODELAR ESTADIO con tres niveles: local en la cancha, tienda grande con venta por internet y megatienda con venta al exterior. Cada tarjeta dice cuánto vende por mes, cuánto cuesta y cuánto tarda. La obra aparece en VER OBRAS y la tienda se dibuja al lado del estadio.
- En FINANZAS, RESUMEN, al lado de Merchandising hay un botón ABRIR TIENDA, MEJORAR TIENDA o TIENDA EN OBRA que lleva ahí.
- **Ventas:** dependen de la reputación del club y del nivel (`MerchPerReputation` en `career.json`: 1,2, 4 y 7 millones por punto y por mes). Un club de 86 puntos paga el primer nivel en unos 9 meses.
- **Partidas viejas:** quien ya tenía (o estaba pagando) el nivel 2 de servicios conserva una tienda de nivel 2 y cobra lo mismo que antes. El nivel se guarda aparte (`shop.levels`). En adelante, SERVICIOS ya no trae la tienda.
- Límite: los clubes de la computadora no abren tiendas, igual que no hacen otras obras.
- Pruebas: `ClubShopTests` y el plan `obras` de la página.

## D-354 · Cambios: sale el que se eligió y se ven los del rival — Aceptada (pedido del usuario, 30/12/2026)

«Posiblemente la IA esté usando más ventanas y cambios de los permitidos y revisá los míos. Cambié de posición un jugador, luego cambié a uno y me hizo el cambio por otro.»

- **Causa del cambio equivocado:** con un cambio ya pedido, tocar a otro jugador de la cancha le pasaba el cambio a ese (venía de D-349). Ahora dos de la cancha siempre cambian de puesto y el que se iba sigue siendo el mismo; el que entra ocupa el puesto nuevo. El cartel dice los dos nombres: «Entra Costa por Villa».
- **La IA cumple:** en 90 partidos simulados nadie pasó de 5 cambios ni de 3 ventanas. Los del entretiempo cuentan como cambios pero no gastan ventana, que es lo que podía parecer una cuarta. PLANTEL Y TÁCTICA muestra ahora los cambios y las ventanas que usó el rival.
- Pruebas: `SubstitutionTests` (cuenta los cambios jugador por jugador, sin fiarse del contador del motor) y el plan `formaciones` de la página.

## D-355 · Menos minutos es un partido más corto, no más rápido — Aceptada (pedido del usuario, 30/12/2026)

«Cambié de 3 a 2 minutos y cambió la velocidad del juego también sin que la toque. Quiero que los partidos duren menos, no jugar más rápido.»

- **Causa:** el motor jugaba siempre tiempos de 180 s y la pantalla los pasaba más rápido o más lento para que entraran en los minutos elegidos: con 2 minutos iba a 1,5× y con 5, a 0,6×.
- **Ahora** los minutos fijan cuánto dura cada tiempo en el motor, y la velocidad depende solo de VELOCIDAD DEL JUEGO.
- Al lado de los minutos se lee cuánto dura el partido de verdad, con pausas, festejos y adicionado: con velocidad normal, unos 7 minutos con 2 por tiempo, 10 con 3 y 17 con 5 (`Hud.RealTimeFactor`, estimado sobre los 10 minutos que midió el usuario).
- Consecuencia: al jugarse menos rato hay menos goles y menos remates (mediciones en `BALANCE.md`). El reloj, el cansancio y el adicionado siguen en minutos de partido.
- Un partido a medias sigue con la duración con la que empezó. El formato del partido guardado pasa a la versión 7 (`HalfSeconds`); los anteriores se leen con 180 s.
- Pruebas: `MatchTapeTests` (muestra `partido-v8.curso`) y el plan `ajustes`.

## D-356 · Boca sale por la escalera del lado de las plateas — Aceptada (pedido del usuario, 30/12/2026)

«La entrada a la cancha de los jugadores de Boca es por un túnel que está del lado de las plateas. […] los de Boca cuando son locales deben salir por ahí. Los visitantes por el túnel inflable actual.»

- En La Bombonera hay un pozo con escalera pegado a la platea y paralelo a la banda, como en la foto: escalones azules, paredes oscuras, reborde claro y baranda azul (`PlayerPit`, medidas y cámaras en `view_tuning.json`, `Pit`).
- Con Boca local, el equipo espera en el pasillo de abajo, sube, dobla y sale a la cancha en las cuatro entradas. Al terminar el partido se va por el mismo lugar. El visitante y los árbitros usan la manga inflable.
- El dato es del estadio (`"Pit": true` en `stadiums.json`): sirve para otro club que tenga una entrada así.
- La toma que mostraba a los dos equipos juntos en la manga muestra ahora solo a Boca en su pasillo.
- Límite: el recorrido y las proporciones son una estimación a partir de la foto.

## D-357 · Mantenimiento del estadio: pintura, colores y plateas — Aceptada (pedido del usuario, 30/12/2026)

«También aplica que hay que hacerles mantenimiento a los estadios (pintarlos y poder elegir el color de las tribunas y asientos, cambiar tribunas de pie por plateas, etc).»

- REMODELAR ESTADIO tiene una solapa PINTURA con el estado de la pintura, 13 colores para las butacas, el segundo color y las paredes, y un botón por tribuna: DE PIE o PLATEA. Lo elegido se ve en la vista del estadio antes de contratar.
- **Se gasta** con las semanas y los partidos en casa (`UpkeepPerWeek`, `UpkeepPerMatch`). Por debajo del 50 % se ve descolorida, llega un aviso y va hasta un 12 % menos de gente. La primera partida empieza en 80 %.
- **De pie o platea:** con butacas entra el 65 % de la gente y la entrada de ese sector vale 1,8 veces; la tribuna de pie canta más. Se puede volver atrás. Mientras dura la obra, esa tribuna está cerrada. Los palcos no se cambian.
- En la cancha 3D se ven los colores, la pintura gastada, las butacas y los paraavalanchas de las tribunas de pie. Los estadios europeos y 20 sudamericanos arrancan con butacas en todos lados (`Seated`, estimado).
- Se guarda en `Data.Ops.Blobs` (`paint.now`, `paint.plan`): las partidas viejas siguen, con los colores de siempre.
- Límite: los clubes de la computadora no pintan ni se les gasta, igual que con las demás obras.
- Pruebas: `StadiumCareTests` y el plan `pintura` de la página.

## D-358 · Ascensos, descensos y copas entre campeones como en la AFA de hoy — Aceptada (pedido del usuario, 30/12/2026)

«Revisá los ascensos y descensos si funcionan bien. También revisá los campeonatos entre campeones según el formato de la AFA actual.»

- **Descensos:** bajan dos: el peor promedio y el último de la tabla anual. Si es el mismo club, baja por promedios y el segundo es el anteúltimo de la anual. Solo cuentan los puntos de Primera.
- **Ascensos:** los ganadores de las dos zonas del Nacional juegan la final por el primer ascenso; el que la pierde entra al reducido, que da el segundo. Con el Nacional chico, en una sola zona, sigue el formato anterior.
- **Campeones:** el Trofeo de Campeones cruza a los del Apertura y el Clausura, y el primero de la tabla anual es Campeón de Liga. Al año siguiente se juegan la Supercopa Argentina (Trofeo de Campeones contra Copa Argentina) y la Supercopa Internacional (Campeón de Liga contra Trofeo de Campeones), en un día libre de los dos clubes.
- **Fuera:** la Recopa de Campeones, que la AFA postergó sin fecha (10/12/2026), y los descensos del Nacional al Federal A: no están esos clubes.
- Los cruces del reducido van cada 3 días y las vacaciones se cuentan desde el último partido del club: sin eso, la final corrida dejaba una pretemporada de cinco semanas en lugar de seis.
- Pruebas: `CareerAfaFormatTests`.

## D-359 · Las selecciones llaman a los mejores que juegan — Aceptada (pedido del usuario, 30/12/2026)

«Las selecciones convocan jugadores que no juegan, la idea es que sea al revés. Deben convocar a los mejores de los equipos.»

- **Causa:** se llevaban hasta tres argentinos de **cada** club mirando solo la media: unos 90 por fecha, con suplentes incluidos.
- **Ahora** la Argentina arma una lista de 26 por líneas (3 arqueros, 8 defensores, 8 volantes y 7 delanteros) con los mejores de toda la liga. Pide haber jugado la mitad de los minutos de su club y suma la forma y la continuidad. Las otras nueve selecciones llevan hasta 6, y ningún club pierde a más de 4.
- Antes de la tercera fecha todavía no se sabe quién juega y no se piden minutos.
- Números en `career.json` (`International`). Pruebas: `CareerInternationalTests`.

## D-360 · Los niveles difíciles se adaptan a tu plantel y a cómo jugás — Aceptada (pedido del usuario, 30/12/2026)

«Los niveles de dificultad no tienen grandes diferencias, terminó siempre ganando por 3 o más goles en Leyenda.»

- **Causa:** la dificultad cambiaba al rival, pero no compensaba el plantel: con jugadores 16 puntos mejores se ganaba el 85 % en Leyenda, y las pruebas usaban una persona simulada que jugaba peor que una real.
- **Ahora** Clase Mundial y Leyenda achican la diferencia de plantel en lo que es oficio (`Rise`, `Craft`): pase, definición, colocación, marca, reflejos. **La velocidad y la fuerza no se tocan.** Rige desde el saque inicial.
- Con un plantel 8 puntos mejor, en Leyenda una persona experta gana 30, empata 40 y pierde 30 de cada 100, y golea en 5. Mediciones en `BALANCE.md`.
- En Leyenda con planteles iguales se pierde 8 de cada 10. Es a propósito: es el nivel más alto. Se ajusta con `Rise` y `Craft` en `match.json`.
- Pruebas: `ExpertDifficultyTests`, con `ExpertHuman`, que juega como alguien que conoce el juego.

## D-361 · Sin contacto no hay falta — Aceptada (pedido del usuario, 30/12/2026)

«A veces se cobran faltas cuando la pelota la tiene un jugador mío y no pasó nada, la falta fue "fantasma".»

- **Causas:** la falta se sorteaba por cercanía, aunque el rival estuviera de espaldas o sin tocarlo (entre 20 y 24 % de las faltas), y la ley de ventaja la cobraba tarde, cuando ya nadie la había visto y la pelota era de otro.
- **Ahora** hace falta contacto (`FoulContact`) y que el que la comete esté yendo hacia el otro (`FoulFacing`). La ventaja espera como mucho 0,8 s y solo si la pelota sigue siendo de quien recibió la falta.
- Quedan entre 0 y 2 %, con la misma cantidad de faltas por partido (`FoulBase`, `HumanFoulScale`).
- Los goles por partido entre máquinas son 2,47 (500 partidos). La meta de la prueba, que seguía en 2,75, pasa a 2,45.
- Pruebas: `MatchScenarioTests`.

## D-362 · Medialuna del área y los cinco grandes en el fútbol vintage — Aceptada (pedido del usuario, 30/12/2026)

«Agregá el semicírculo en el borde del área grande en cada lado.» «Al seleccionar fútbol vintage, Racing de Avellaneda debe estar en Primera, quitá al último peor equipo. Los 5 grandes deben estar.»

- La medialuna sale de las medidas de la cancha: el tramo del círculo de 9,15 m con centro en el punto penal que queda fuera del área. La cancha 3v3 no la lleva.
- En vintage, Boca, River, Racing, Independiente y San Lorenzo arrancan siempre en Primera, con cualquier cantidad de clubes; el lugar se lo dejan los de peor plantel. Vale para carreras nuevas.
- Pruebas: `VintageModeTests` y los planes `clasicos` y `deudas` de la página.

## D-363 · Los clásicos son una fiesta — Aceptada (pedido del usuario, 30/12/2026)

«En los clásicos […] agregá papelitos en la cancha, humo de colores en las tribunas, banderas y trapos. Debe ser una fiesta en las tribunas.»

- Papelitos tirados en el césped (más cerca de los arcos), lluvia al empezar cada tiempo y con los goles del local, columnas de humo de los colores del club por tandas durante todo el partido, y el doble de banderas y trapos. Son los colores del **local**, sea quien sea.
- Vale en amistosos, torneos y carrera, en las dos canchas de cada clásico. Se sumaron a los que ya estaban: Colón–Unión, Vélez–Ferro, Chacarita–Atlanta, Central Córdoba–Mitre, Los Andes–Temperley, Almirante Brown–Morón y Gimnasia (Mza.)–Independiente Rivadavia; Huracán–San Lorenzo sube a clásico. Las partidas viejas los aprenden al abrirse.
- Todo es una malla fija y otra de cuadrados que miran a la cámara: sin memoria nueva por fotograma. Cantidades por calidad gráfica en `DerbyTuning`. Los papelitos a menos de 9 m de la cámara no se dibujan, para no tapar la jugada.
- Pruebas: el plan `clasicos` de la página. **Sin medir en el A13.**

## D-364 · Vivir en rojo se paga — Aceptada (pedido del usuario, 30/12/2026)

«Permití también consecuencias duras para el mal manejo de las cuentas en los clubes.»

- Cada semana seguida con la caja en rojo acerca a la próxima consecuencia. Con una deuda de más de tres meses de sueldos, cuenta doble; cada semana al día borra dos.

| Semana | Qué pasa |
|---|---|
| 1 | Aviso de la directiva y baja la popularidad |
| 3 | Sueldos atrasados: cae el ánimo del plantel |
| 5 | Inhibición: no se puede fichar, ni libres ni préstamos |
| 8 | Quita de 3 puntos, que se repite cada 6 semanas (tope de 9 por temporada) |
| 11 | Los acreedores venden un jugador al 60 % de su valor, con el mercado abierto |
| 18 | La directiva echa al técnico |

- Se ve en RESUMEN de finanzas, en PARA RESOLVER, en las noticias y en las tablas (puntos con `*`). La quita vale en el torneo, la anual y los promedios.
- **Los demás clubes también:** recortan sueldos, venden y, a las 16 semanas, arreglan con los acreedores y arrancan de cero sin plata para fichar. En cinco temporadas simuladas, entre 0 y 6 clubes por año recibieron una quita.
- Quien toma un club nuevo no hereda las semanas en rojo.
- Números en `career.json` (`Debt`). Pruebas: `CareerDebtTests` y el plan `deudas`.

## D-365 · El arquero tapa el arco esté donde esté la pelota — Aceptada (pedido del usuario, 30/12/2026)

> «Revisa el posicionamiento del arbitro, parece que va libre por la cancha y también la del arquero, se adelanta mucho y en los corners no cubre el arco, esta fuera cubriendo un palo.»

- Causa: se paraba sobre la recta del centro del arco a la pelota. En un córner esa recta corre sobre la línea de fondo: quedaba a 0 m de la línea y a 4,76 m del medio, afuera del palo (3,66 m). Medido en 24 partidos.
- Ahora el costado y la distancia a la línea se calculan por separado (`CoverGoal`): siempre entre los palos y al menos a 1,2 m de la línea. Con la pelota cerca y al costado tapa su palo; desde lejos y sobre el fondo, donde viene un centro y no un tiro, espera cerca del medio.
- Espera más atrás: 3,3–3,5 m de la línea con la pelota lejos (antes 4,6–4,8). Si quedó salido vuelve a la carrera. Cuando su equipo pierde sobre el final y ataca, espera a 18 m y no a 32. Sigue saliendo a tapar el mano a mano (D-300).
- El 3 contra 3 conserva sus distancias. Pruebas: `KeeperCoverTests` y el plan `posiciones` de la página.

## D-366 · El arquero sale a los centros solo si llega — Aceptada (pedido del usuario, 30/12/2026)

- Causa: iba a donde la pelota picaría en el piso, no a donde la cabecean. En 94 salidas a córners se quedó con una, y el cabezazo lo encontraba a 7–9 m del arco: el 28 % de los córners terminaba en gol.
- Ahora va al punto donde baja a la altura de la cabeza, solo si está a menos de 5,5 m del medio del arco y llega con tiempo de saltar. Si no, se queda en su arco para el cabezazo.
- A otro balón aéreo lejos de su arco no sale si un rival llega antes.

## D-367 · El recorrido del árbitro — Aceptada (pedido del usuario, 30/12/2026)

> «Revisa el posicionamiento del arbitro, parece que va libre por la cancha y también la del arquero, se adelanta mucho y en los corners no cubre el arco, esta fuera cubriendo un palo.»

- Causa: seguía un punto entre la pelota y el centro de la cancha, que saltaba de lado cada vez que la pelota cruzaba el medio, y otro empujón por cada jugador cercano. Estaba por delante de la jugada un tercio del tiempo.
- `RefereeRunner` (núcleo, `RefereeRun` en `match.json`): corre en diagonal de área a área, unos metros por detrás de la pelota según quién ataca y del lado contrario al asistente de esa mitad. Parado, no se mueve por toques cortos.
- Lugar propio en cada pelota parada: borde del área en el córner, medio campo en el saque de arco, altura de la barrera en el tiro libre cercano, adentro de la cancha en el lateral.
- Le deja el paso al que viene corriendo y a la jugada. Solo se ve: no toca la pelota ni cambia el partido.
- Pruebas: `RefereeRunnerTests` y el plan `posiciones`.

## D-368 · Versión para descargar en un solo archivo — Aceptada (pedido del usuario, 30/12/2026)

> «Cuando lo descargo no se escuchan los mismos cánticos, se oye una música robotica y no tienen música los menus. Como arreglas eso?»

- Causa: los temas y la música van al lado de la página (D-226, D-231, D-233). Abierta como archivo suelto no puede leerlos (el navegador no deja leer archivos vecinos), así que usaba la hinchada sintética y los menús quedaban mudos.
- `Tools/build-web.sh` arma además `Builds/potrero-completo.html`, con todo ese audio y las dos imágenes del piso adentro. La página publicada no cambia (límite de 16 MB).
- El archivo pesa mucho más y no se comparte: trae grabaciones que aportó el usuario. Sigue sin escudos ni fotos de camisetas.
- Pruebas: plan `completo` (archivo suelto, sin internet).

## D-369 · La barra de energía no queda suelta — Aceptada (pedido del usuario, 30/12/2026)

> «Fíjate que en la animación de entrada hay una barra de energía. Corregi eso.»

- Causa: al ocultar las barras del jugador solo se apagaba el panel; volvía a prenderse en el partido siguiente con la barra del último fotograma. Además, en el entretiempo la pausa se abre en medio del fotograma y la barra se dibujaba después, sobre el menú.
- Ocultar, pausar y animar un cambio apagan las barras (`PlayerHud.Clear`), y no se dibujan con el partido en pausa.

## D-370 · El Nacional B se ve junto a las demás ligas — Aceptada (pedido del usuario, 30/12/2026)

> «Permiti ver el nacional b junta a las demás ligas, las ligas de ascenso no las puedo ver.»

- Causa: la carrera solo mostraba la tabla de la división propia, y «Ligas del mundo» solo tenía las extranjeras.
- La pantalla pasa a llamarse «Ligas y ascenso» y suma el Nacional B (y la Primera, si se dirige en el ascenso), con tabla, goleadores, fechas y campeones.
- No hay otras ligas de ascenso (ni argentinas ni de afuera): faltan sus planteles. Una carrera sin Nacional B (empezada antes con 30 clubes en una sola división) no muestra la solapa.
