# Arquitectura

## 1. Principio rector

Separar el **núcleo de simulación en C# puro** de la **presentación en Unity**. Todo lo que decide qué pasa (gestión, economía, calendarios, reglas, física del balón, IA) vive en `Core` y se prueba con `dotnet test` sin editor. Unity solo dibuja, reproduce sonido y traduce el toque en comandos.

```
┌────────────────────────── Game (Unity) ──────────────────────────┐
│  UI (uGUI)         HUD de partido   Input táctil   Presentation  │
│        │                 │               │            (arte)    │
└────────┼─────────────────┼───────────────┼───────────────────────┘
         │ lee estado      │ lee snapshot  │ comandos
┌────────▼─────────────────▼───────────────▼───────────────────────┐
│                         Core (C# puro)                           │
│  Management  Competitions  MatchSim  MatchCore  Persistence      │
│                        Domain   Common                            │
└───────────────────────────────────────────────────────────────────┘
```

Regla de dependencias: `Game → Core`; dentro de `Core`: `Management`, `Competitions`, `MatchSim`, `MatchCore`, `Persistence` → `Domain` → `Common`. Nunca al revés ni entre hermanos (se comunican por eventos/interfaces).

## 2. Estructura del repositorio

```
/Core                    C# puro (netstandard2.1)
  /Common                RNG con semilla, bus de eventos, tiempo, utilidades
  /Domain                Club, Player, Staff, Stadium, Finance, Fixture, Tactic…
  /Management            economía, fichajes, cantera, contratos, socios, directiva
  /Competitions          calendarios, tablas, copas, sorteos, desempates
  /MatchSim              motor estadístico rápido (modo Simular)
  /MatchCore             motor de partido en tiempo real SIN gráficos (propuesta, ver DECISIONS D-03)
  /Persistence           SQLite, repositorios, migraciones versionadas
/Game/Assets/Football    capa Unity (el proyecto de Unity lo crea el usuario; se le copia esta carpeta)
  /Runtime               presentación del partido (MatchScreen, MatchView…), pantallas de menú y de carrera (uGUI creado por código), entrada táctil, audio
  /Editor                scripts del editor (construcción del APK, importación de audio, configuración del proyecto)
  /Resources             datos copiados de /Data (equipos, balance, textos) y animaciones
/Tests                   NUnit (núcleo) · /Game/Tests (Unity Test Framework)
/Tools                   HeadlessSim (simulación masiva y volcado de balance), SkinCheck, AthleteBuilder (cuerpo de los jugadores), mixamo (animaciones), benchmark
/Data                    JSON/CSV: base de datos ficticia, balance, localización
/Docs                    GDD, ARCHITECTURE, ROADMAP, BALANCE, DECISIONS
```

En Unity, `Core` se consume como **assembly definitions** (`asmdef`) o como DLL compilada desde `Core/`; la decisión de empaquetado se fija en la Fase 0 (D-02).

## 3. Núcleo de simulación

### 3.1 Determinismo
- Un único `IRandom` con semilla inyectable (xoshiro/PCG). Cada subsistema recibe su propio flujo derivado (`rng.Fork("transfers")`) para que añadir azar en un sitio no altere otros.
- El tiempo es una entrada (`SimClock`), nunca `DateTime.Now`.
- En el partido, el paso de simulación es **fijo (60 Hz)**; el render interpola. Misma semilla + mismos inputs ⇒ mismo resultado bit a bit en el mismo build.
- Coma flotante: se usa `float` con orden de operaciones fijo; la reproducibilidad entre plataformas distintas **no** se promete (D-05).

### 3.2 Eventos
Bus de eventos tipado y sin allocations (`EventBus<T>` con structs). Ejemplos: `GoalScored`, `PlayerInjured`, `MatchFinished`, `TransferCompleted`, `MonthClosed`. Los sistemas se suscriben; no se llaman entre sí.

### 3.3 Modelo de datos único
`Player` y `Team` son las **mismas entidades** para gestión, Simular y partido 3D. El partido consume una vista inmutable (`PlayerMatchView`) con atributos efectivos ya modificados por forma, moral, fatiga y lesión; el resultado vuelve como `MatchReport` (eventos, minutos, estadísticas) y la gestión lo aplica.

### 3.4 Datos y balance
Todo parámetro de balance está en `Data/balance/*.json` con esquema y validación. Sin números mágicos en código; las pruebas leen los mismos archivos.

## 4. Motor de partido

Dos motores calibrados entre sí:

| Motor | Uso | Coste |
|---|---|---|
| `MatchSim` (estadístico) | Modo *Simular*, temporadas masivas, calibración económica | Microsegundos por partido |
| `MatchCore` (tiempo real) | Modos *Jugar* y *Ver*; también headless para calibrar | 60 Hz, 22 agentes + balón |

`MatchCore` contiene la física del balón, el movimiento de jugadores, las reglas, el árbitro y la IA, todo en C# puro y **sin PhysX**: cinemática propia de paso fijo. Motivos: determinismo, pruebas sin editor, rendimiento predecible en móvil, simulación headless de miles de partidos. Unity recibe un **snapshot por tick** (posiciones, orientaciones, estado de animación, eventos) y lo dibuja.

```
Input táctil ──► IntentBuffer ──► MatchCore.Tick(dt)
                                      │  física balón → movimiento → reglas → IA
                                      ▼
                                MatchSnapshot (buffers reutilizados)
                                      │
                    Unity: interpolación → animación/cámara/HUD/audio
```

### IA
Tres capas por jugador: **posicionamiento** (zona dinámica según formación, rol y balón), **decisión** (utility AI con considerandos ponderados por atributos y táctica), **ejecución** (error en pase/tiro según atributos y dificultad). Los parámetros de dificultad se inyectan desde datos; no hay rama de código "trampa".

### 4.1 `MatchCore` en la práctica (Fase 1)

- **Sistema de coordenadas.** Origen en el centro del campo; X a lo largo (105 m), Y a lo ancho (68 m), Z altura. El equipo local
  ataca hacia +X en la primera parte y los equipos cambian de lado en el descanso. En la capa Unity: `x → x`, `Y → z`, `Z → y`.
  Con `AttackDirection = +1`, "izquierda" del equipo es +Y.
- **Paso fijo de 60 Hz.** La presentación acumula tiempo real, llama a `Tick()` las veces necesarias e interpola entre dos
  `MatchSnapshot`.
- **Datos.** Toda la configuración (campo, balón, jugadores, reglas, IA, 5 dificultades, 5 estilos) está en `MatchConfig`, serializable
  a `Data/balance/match.json` (una prueba verifica que el archivo coincide con los valores por defecto).
- **IA en tres capas.** (1) *Planes de equipo* cada 0,18 s: quién presiona, quién da apoyo, quién persigue un balón suelto y el
  marcaje; (2) *decisión* con balón: se puntúan tiros, pases, centros y conducciones por valor esperado (probabilidad de éxito ×
  amenaza del punto de destino − riesgo de perder el balón) con ruido según el atributo Decisions; (3) *ejecución* con error
  angular y de velocidad según atributos, presión y dificultad.
- **Reglas** como funciones puras en `Rules` (límites del campo, saques, fuera de juego, faltas, tarjetas) y el motor las aplica.
- **Control humano.** `SetHuman(team, true)` + `SetInput(team, input)` cada frame. El movimiento y el esprint se mantienen; los
  botones son impulsos de un solo paso. Pase con auto-apuntado graduable, disparo con potencia, centro, entrada y cambio de jugador.
- **Sin allocations por paso** (verificado por prueba: 0 bytes en 6.000 pasos) y **determinista** (100/100 ejecuciones idénticas).

### 4.2 Gestión (Fases 2–4, núcleo)

- **Contrato del partido en `Domain/Match`**: `PlayerMatchView`, `MatchTeamSetup`, formaciones, estilo, roles, estadísticas y
  `MatchReport`. Así `MatchCore` y `MatchSim` (hermanos) dependen solo de `Domain`.
- **`MatchSim`**: `QuickMatchSimulator.Play(home, away, rng, config, report)` → `MatchReport` en microsegundos. Calibrado con
  datos medidos en `MatchCore` (`Data/balance/matchsim.json`).
- **`Management`**: `SeasonClock` (sobre `SimClock`) publica `WeekPassed` y `MonthClosed` en el `EventBus`; `FinanceSystem`,
  `Inbox` y otros escuchan. `MatchPreparation` arma el equipo con atributos efectivos; `ReportApplier` aplica el informe.
  Scouting, mercado, cantera, vestuario e historia viva son clases independientes que se comunican por eventos.
- **`Competitions`**: calendario (todos contra todos y `TwoZones` para ligas de 20 o más clubes), tablas, promedios, zonas y eliminatorias.
- **Textos**: el núcleo guarda claves (`news.injury`); los textos están en `Data/locale/news.es.json` y `news.en.json`.
  Los de la interfaz, en `Data/locale/ui.es.json` y `ui.en.json` (lector `Common/StringTable`).
- **`Career`** (22/11/2026): `CareerSession` orquesta la temporada día a día sobre `SeasonClock`: partidos ajenos con
  `MatchSim`, el del usuario en 3D (`PrepareUserMatch` / `CompleteUserMatch`) o simulado, finanzas, obras, ojeadores, ofertas
  de rivales con el libro abierto, vestuario, buzón y fin de temporada (descensos por promedios, clasificados por la tabla
  anual, retiros al cuerpo técnico, juveniles). Todo el estado vive en `CareerData`; el azar sale de la semilla y la fecha,
  así una partida cargada sigue igual que si nunca se hubiera guardado (hay prueba). Modo Torneo: el mismo orquestador con
  una sola rueda. El Nacional B en zonas juega dos ruedas con receso en el medio (D-329). Parámetros en `Data/balance/career.json`.
- **Club y DT** (D-22): `BoardExpectations`, `MatchAttendanceCalculator` y `TicketPricingAdvisor`, `SupporterRequestSystem`,
  `StadiumRemodelingSystem` y `ManagementRatingSystem` son funciones puras en `Management/` con su configuración
  serializable; `CareerSession` (archivos parciales `.Club` y `.Overview`) las conecta con el reloj (`WeekPassed` avanza las
  obras, `MonthClosed` revisa caja y popularidad, `HomeMatchPlayed` lleva público y precio a las finanzas).

- **Capa «Football Manager»** (D-131 a D-148): `CareerSession` se reparte en archivos parciales, uno por sistema: `Training`, `Board`/`Jobs` (directiva y ofertas de trabajo),
  `Reports` (informe del rival y análisis del partido, con `MatchAnalyzer` en `Management/`), `Medical`, `Dressing` (personalidad y `Relationships`), `Agents`,
  `International` (convocatorias), `Shortlist`, `Instructions`, `AiWorld` (fichajes y técnicos de la IA), `Assistant`, `DataCenter`, `Derbies`, `Checkpoint`, `Press`.
  Todos se enganchan al reloj diario/semanal de `CareerSession.cs` y consumen el RNG `_dayRng` (o un `Fork`).
- **Estado sin cambiar el formato de guardado:** lo que no cabe en `CareerData` va como texto en `Data.Ops.Blobs[clave]` (`paint.now`, `paint.plan`, `training`, `shop.levels` (nivel de la tienda, D-353), `joboffers`, `boardwarn`, `analysis`, `load`,
  `rushed`, `mentors`, `precontracts`, `deadline`, `callups`, `intlwindow`, `shortlist`, `instructions`, `h2h`, `derbywarn`, `checkpoint`, `press`). `SyncPending` lo escribe y
  `RestorePending` lo lee con cada parte protegida: un texto dañado deja esa parte por defecto y la partida igual carga.
- **Noticias:** toda clave `news.*` lleva plantilla en `news.es/en.json` y categoría en `NewsCategories`; los argumentos que son números y no ids de jugador se listan en `CareerScreen.NumericNewsArgs`.

## 5. Persistencia

- **SQLite** para carrera y guardados; el esquema tiene `schema_version` y migraciones incrementales numeradas (en código, `Core/Persistence/Migrations.cs`) con prueba que migra desde cada versión anterior.
- Repositorios detrás de interfaces (`IClubRepository`…); el dominio no conoce SQL.
- Guardado atómico (transacción + archivo temporal) y copia de seguridad rotativa: `AtomicSave` (hecho, con pruebas).
- Migraciones actuales: v1 inicial, v2 contratos, v3 cláusulas y personalidad, v4 finanzas e instalaciones, v5
  competiciones, v6 estado del plantel, cuerpo técnico y scouting, v7 noticias e historia, v8 estado de la partida
  (fecha, temporada, club, semilla, modo y táctica del usuario), v9 estadísticas de temporada, v10 DT, datos de clubes,
  estadios y obras, socios, historial de entradas, fichajes e historial del medidor; v11–v19 reserva, retiros, eventos, sponsors y más
  (ver el archivo); v20 préstamos, lista de transferibles y cláusulas de recompra. `CareerFile` está en la versión 14.
- `SqlCareerRepository` guarda y lee una partida completa sobre todas las tablas, en una transacción (`AtomicSave`).
- En el teléfono, Unity no trae un proveedor de SQLite: la partida se guarda con `CareerFile` (binario propio con versión,
  mismo contenido que las tablas) y `AtomicSave.WriteFile` (temporal, reemplazo atómico y respaldos).

## 6. Capa Unity

Implementada en `Game/Assets/Football/Runtime` (Fase 1; **sin ejecutar aún en Unity**):

| Archivo | Responsabilidad |
|---|---|
| `Bootstrap` / `GameRoot` | Arranque automático, estado (menú → partido → resultado), ajustes del dispositivo |
| `MatchScreen` | Bucle de paso fijo con acumulador, interpolación entre dos `MatchSnapshot`, HUD, pausa, avisos |
| `MatchView` | Campo (3 mallas), jugadores, balón, cámara de transmisión; convierte coordenadas del motor a Unity |
| `TouchControls` | Joystick flotante, botones contextuales, zurdos, tiro con carga; produce un `MatchInput` por fotograma |
| `PointerInput` | Toques, ratón y teclado con el sistema de entrada nuevo o el antiguo |
| `UiKit` / `MenuScreen` / `ResultScreen` | Interfaz creada por código, sin `EventSystem` |
| `DebugPanel` | FPS, tiempo de fotograma p99, recolecciones de basura, asignaciones, memoria, latencia estimada |
| `Materials` | Materiales planos sin iluminación a partir de un material base en `Resources` |
| `CareerScreen` + `CareerPage` | Contenedor de la carrera (cabecera, barra de 5 secciones, área segura) y base de cada pantalla: `ManagerCreationScreen`, `CareerClubSelectScreen`, `CareerHubScreen`, `CareerObjectivesScreen`, `CareerFinanceScreen`, `CareerStadiumScreen`; `CareerController` las une con `CareerSession` |
| `PlayerModel` + `SkinnedBodyGeometry` | Jugador: una malla con `SkinnedMeshRenderer` de 20 huesos (24 con el cuerpo real: hombros y caderas tienen un auxiliar que gira la mitad), sin basura por fotograma (D-23); la geometría y los pesos se arman sin Unity y se prueban con `Tools/SkinCheck`. En calidad BAJA el cuerpo es procedural; desde MEDIA, el de `AthleteBody` |
| `AthleteBody` + `AthleteSkin` | Cuerpo humano con ropa simulada, dieciocho caras y la textura de pliegues, cara y pelo (D-222). Los archivos de `Resources/Athlete` los genera `Tools/AthleteBuilder` |
| `ClipPlayer` + `LivingPose` | Movimiento: animaciones de Mixamo adaptadas al esqueleto (`Tools/mixamo`) y, encima, mirada, inclinación en curvas y frenadas, y respiración (valores en `view_tuning.json`, `Living`) |
| `PoseInertia`, `StrideBlend`, `LimbReach`, `PostureLayer`, `BodyLanguage` | Peso y gestos: cambios de animación con impulso, pies que no patinan y qué hace con las manos el que espera (D-223) |
| `ClothSway` | Tela suelta: cinco resortes por persona; el shader de jugadores reparte el movimiento (D-223) |
| `FanWardrobe`, `FanPoses`, `FigurePose`, `FigureBaker`, `StudioPhoto`, `CrowdAtlas`, `LiveFans` | Hinchada: personas vestidas y posadas que se fotografían una vez al armar el estadio; en la tribuna cada una es un rectángulo animado por `FootballCrowdSprite.shader`, y en los festejos las primeras filas son figuras 3D (D-223) |
| `RefereeRunner` (núcleo) | Recorrido del árbitro: diagonal en juego y lugar en cada pelota parada; `MatchOfficials` lo dibuja (D-367) |
| `ManagerStage`, `CoachActing`, `ManagerPortraits` | Creación del DT: escenario con estadio, gestos (los comparten los DT de `MatchOfficials`) y retratos (D-223) |
| `HugCircle`, `HugArms`, `FootShade` | Abrazos: a quién agarra cada brazo, y cómo lo rodea hasta apoyar la mano en la espalda; y la sombra de contacto bajo los pies (D-243) |
| `CelebrationCamera`, `BenchHuddle` | Festejos: reparto de planos (solo cuentas) y el banco abrazado con el DT (D-224) |
| `EntranceScript`, `ChampionScript`, `EndingScript` (con sus `…Poses`), `InflatableTunnel`, `ChampionStage`, `SolidBuilder`, `PaperRain` | Entrada de los equipos (D-230), fiesta de campeón (D-234) y final del partido según cómo terminó (D-235; lo lee `MatchEnding` en el núcleo): guion, lugares y cámaras en cuentas puras; gestos y escenografía aparte |
| `SceneRotation`, `PartyPoses` | Qué versión de la entrada y del final toca en cada partido (cuatro de cada una, por turno: D-274 y D-275), y los gestos de cuerpo entero del salto, la cuna y la panzada (D-273) |
| `MatchEngine.Skills`, `SkillConfig` | Lo que cambia cada atributo en la cancha de once: definición, tiro, pase, visión y sacrificio (D-343) |
| `MatchView.Penalty` | Cámara, mira y toque sobre el arco en los penales a mano (D-271; las reglas están en `MatchEngine.Penalty`) |
| `CareerWorksScreen` | Todas las obras del club juntas (D-272; las junta `CareerSession.Works`) |
| `CareerPreSeasonScreen` | Pretemporada (D-322 a D-324, D-327, D-328): línea de tiempo, plan, torneos y amistosos, en el verano y a mitad de año (`PreSeasonPlan.MidYear`). La lógica está en `CareerSession.PreSeason` y `.PreSeasonMatches`; sus partidos usan identificadores propios (`CareerSession.IsPreSeason`) y no entran en `Data.Fixtures` |
| `CareerDealScreen` | Negociación de un pase (D-330): club a la izquierda, jugador a la derecha. Se abre con `ICareerHost.OpenDeal`. La lógica está en `CareerSession.Deals`: `MakeOffer` y `PayReleaseClause` solo crean un `ClubAgreement`; el fichaje se cierra con `NegotiateTerms`. |
| `CareerStaffScreen` | Cuerpo técnico (D-332): puestos, reclutadores, candidatos, cursos y despidos. La lógica está en `CareerSession.Staff`; `StaffEffect` da lo que aporta cada puesto. |
| `CareerContractScreen` | El contrato del DT (D-339): propuesta, oferta, renovación o vigente. Se abre con `ICareerHost.OpenCoachContract`. La lógica está en `CareerSession.Contract` (`Proposal`, `DemandNow`, `Performance`, `SignProposal`, `AskForMore`) |
| `CareerMatchdayScreen` | La previa (D-333 a D-336). Pregunta a `CareerSession.Matchday` (`RefereeOf`, `ConditionsOf`, `TripOf`, `SetTripPlan`) |
| `MatchScreen.Var`, `MatchView.Var`, `VarPanel`, `RefereePoses` | El VAR en el partido (D-334): siguen la fase `Review` del motor (`MatchEngine.Var`), que decide todo |
| `CareerStadiumScreen`, `StandMap` | Obras del estadio: mapa de tribunas, estacionamiento, equipamiento, servicios y tienda. La lógica está en `StadiumRemodelingSystem`; las ventas de la tienda, en `CareerSession.Shop` (D-353) |
| `PaintPanel`, `MatchView.Paint` | Mantenimiento del estadio (D-357): elegir colores y tribunas de pie o con plateas, y verlos en la cancha. Reglas en `StadiumCareSystem` y `CareerSession.Care`; el dato compartido es `StandPaint`. |
| `MatchView.Derby` | La fiesta de los clásicos (D-363): papelitos y humo, con `DerbyTuning`. Se enciende con `StadiumLook.Derby`, que sale de `TeamCatalog.IsClassic` |
| `CareerSession.Debts`, `CareerSession.Champions` | Consecuencias de la caja en rojo (D-364) y supercopas (D-358) |
| `PlayerPit` | Túnel propio del local, hoy solo Boca (D-356): camino, piso, cámaras y construcción. Lo usan `EntranceScript`, `EndingScript` y la salida final. |
| `CareerStatsScreen` | Estadísticas de los jugadores (D-325): tablas, resumen del equipo y hoja de cada uno. Los números salen de `CareerSession.PlayerStats` (acumulado en `AddSeasonStats`, guardado como texto en `OperationsState.Blobs`); el orden y los puestos, de `PlayerStatTable` |
| `CrestArt`, `ClubCrest`, `ChestCrests`, `KitSprite` | Escudos de fantasía (menús y pecho de los jugadores, a color) y camisetas de los menús: la forma y la luz se calculan una vez y cada club pone sus colores (D-238) |
| `CrestLibrary`, `CrestFit` | Escudos que pone el usuario: dónde se buscan, y cómo se limpian para todos los lugares (D-242) y se encajan en el pecho (D-239) |
| `StandBanners`, `BannerCanvas`, `BrushFont`, `ClothSheet`, `ClubWords` | Trapos, banderas y telón: se pintan una vez al armar el estadio, con los apodos de `Resources/crowd_words.json` (D-224) |
| `StadiumLook` | De quién es el estadio, capacidad, ocupación y andamios; lo comparten `MatchView` y la vista isométrica |
| `MatchView.Stands` | Tribunas, techo, palcos, luces y estructura según el estilo del club (`Core/Data/StadiumStyles`, `Data/teams/stadiums.json`; D-341). `Balcony` arma el frente entre las dos bandejas (D-345); `BuildBoxTower` y `BuildCornerTowers`, los palcos de Boca y las torres de Independiente (D-346). Lo construido en la carrera llega en `StadiumLook.Built` y se elige en `StandMap` (D-347). `Ring` dibuja las esquinas en curva continua (D-348) |
| `MatchView.Backdrop`, `SceneryMesh` | Cielo, horizonte y barrio detrás del estadio: una malla que se pinta antes que todo (D-341) |

Principios generales de la capa Unity:

- **UI de gestión:** uGUI creado por código (D-10), horizontal, barra de secciones. Vistas sin lógica: leen el estado del núcleo.
- **HUD de partido:** overlay ligero y horizontal.
- **Presentación:** modelos, materiales, audio y VFX detrás de interfaces (`IPlayerAvatarFactory`, `IStadiumView`, `IAudioBank`); los placeholders son procedurales y se reemplazan sin tocar lógica.
- **Contenido pesado:** `Resources` (sin Addressables por ahora).
- **Escenas y prefabs:** se crean preferentemente por código/Editor scripts para que sean reproducibles y revisables en git.

## 7. Rendimiento móvil

- Cero allocations por frame en partido: `struct`, `Span<T>`, buffers preasignados, pooling de efectos y UI.
- Render: LODs, GPU instancing, atlas, ASTC, público con impostors, sombras escalables.
- Perfiles Bajo/Medio/Alto/Auto con reducción dinámica ante *thermal throttling*; selector 30/60 FPS y modo ahorro de batería.
- Panel de depuración (FPS, memoria, draw calls, temperatura si se puede) y escena de benchmark reproducible (misma semilla, mismo recorrido).

## 8. Estrategia de pruebas

| Nivel | Herramienta | Qué cubre |
|---|---|---|
| Unitarias del núcleo | NUnit + `dotnet test` | Dominio, economía, calendarios, reglas, física, migraciones |
| Propiedades/invariantes | NUnit (semillas múltiples) | El dinero se conserva, calendarios sin conflictos, tablas coherentes |
| Determinismo | NUnit | Misma semilla ⇒ mismo resultado; snapshot de hashes |
| Simulación masiva | `Tools/HeadlessSim` | 1.000 partidos/temporadas: sin crashes, métricas en rango |
| Capa Unity | Unity Test Framework | Adaptadores, UI, escenas cargan |
| Rendimiento | Escena de benchmark | FPS, GC, memoria en dispositivo de referencia |

**CI** (GitHub Actions): `dotnet build` + `dotnet test` en cada push. La compilación de Unity en CI requiere licencia y queda fuera del alcance inicial; se verifica en la máquina del usuario.

## 9. Riesgos de arquitectura

| Riesgo | Mitigación |
|---|---|
| Divergencia entre `MatchSim` y `MatchCore` | Calibración continua con simulación headless; prueba de distribución en CI |
| IA de 22 agentes costosa en gama baja | Decisiones a frecuencia reducida por agente (p. ej. 10 Hz) escalonadas; medición temprana en Fase 1 |
| SQLite nativo en iOS/Android | Spike en Fase 0 con la librería elegida, en ambas plataformas |
| Float no determinista entre CPUs | No se promete reproducibilidad entre plataformas; sí dentro de un build/plataforma |
| Escenas Unity difíciles de revisar en git | Construcción por código, serialización en texto forzada |
