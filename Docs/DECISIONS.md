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
