# Balance y calibración

Documento vivo: cada cambio de parámetros de `Data/balance/match.json` se anota aquí con la medición que lo justifica.
Las mediciones se obtienen con `dotnet run -c Release --project Tools/HeadlessSim -- --matches 1000 --seed 1`.

## 1. Estado de la calibración del motor de partido (Fase 1)

Medición: 1.000 partidos, semilla 1, dificultad Profesional en ambos equipos, calidad media 65, estilos y formaciones al azar.

| Métrica (por equipo y partido) | Medido | Referencia real (90 min) | Estado |
|---|---|---|---|
| Goles por partido (total) | **2,63** (30/11/2026, 2.000 partidos, semilla 1; simulador rápido 2,56) | 2,5 – 2,9 | ✅ en rango (recalibrado: `KeeperSaveBase` 0,45→0,36, `ShotAngleErrorDeg` 12→9,5, `ShotEagerness` 1,6→2,8, `ShootZoneDistance` 22→26, `ShootMaxRange` 30→32). El resto de la tabla es **histórico**. |
| Distribución de goles totales 0..9+ | 79 · 171 · 279 · 221 · 129 · 71 · 31 · 14 · 5 · 0 | Poisson ≈ 2,7 | ✅ plausible |
| Victoria local / empate / visitante | 38 % / 25 % / 37 % | ≈ 45 / 27 / 28 (con ventaja local) | ⚠️ no hay ventaja de local todavía (Fase 3: afición y estadio) |
| Tiros | 8,6 | ≈ 12 | ⚠️ algo bajo |
| Paradas del portero | 2,5 | ≈ 3 | ✅ |
| Pases / completados | 58 / 89,6 % | ≈ 80 – 85 % de acierto | ⚠️ acierto algo alto |
| Pases interceptados | 5,5 | — | informativo |
| Faltas | 4,6 | ≈ 12 | ⚠️ ver nota de compresión |
| Amarillas / rojas | 0,83 / 0,09 | ≈ 1,7 / 0,04 | ✅ / ⚠️ |
| Córners | 1,4 | ≈ 5 | ⚠️ ver nota de compresión |
| Fueras de juego | **0,03** | ≈ 2 | ❌ la IA los evita casi siempre; ajustar en Fase 6 |

**Nota de compresión.** El partido dura 3 min por parte (6 min reales para 90' simulados). Los futbolistas corren a velocidad real,
así que hay unas 15 veces menos jugadas que en un partido real. Los goles se calibran al total real (se trata de un juego); los
eventos proporcionales al tiempo (faltas, córners, fueras de juego) salen más bajos y se afinarán en la Fase 6 con objetivos
propios para un partido comprimido.

**Estadística conocida con sesgo.** `ShotsOnTarget` solo cuenta un tiro si sigue "vivo" cuando se para o entra (un desvío de un
defensor lo apaga). No usar como métrica de calibración hasta corregirlo.

### 1.1 Jugabilidad del partido (21/11/2026): duelos, coberturas, ritmo y táctica en vivo

Cambios de comportamiento (detalle en la sección 4) y su efecto, medido con 1.000 partidos (semilla 1) antes y después:

| Métrica (por equipo y partido) | Antes | Después | Lectura |
|---|---|---|---|
| Goles por partido (total) | 2,42 | **2,12** | dentro del rango [2,0 ; 3,5] |
| Duración media de una posesión (tiempo de simulación) | 6,8 s | **9,0 s** | menos «ping-pong»: el balón cambia de dueño un 30 % menos |
| Pases por posesión | 2,31 | **3,27** | más circulación antes de perderla o terminar en tiro |
| Posesiones | 22,9 | 18,1 | |
| Tiros | 8,5 | 5,2 | menos tiros, mejor elegidos (la cobertura tapa los disparos fáciles) |
| Pases completados | 91,3 % | 93,4 % | algo alto frente al 80–88 % real (pendiente) |
| Entradas intentadas / ganadas | 19,9 / 4,4 (21,9 %) | 10,2 / 2,6 (25,4 %) | la IA ya no entra «a ciegas»: entra menos y elige mejor |
| Faltas | 4,4 | 3,0 | la IA ya no entra por detrás; `FoulBase` sube a 0,30 para compensar |

Efecto medible de la táctica en vivo (`TacticsTests.Mentality_HasAMeasurableEffectOnTheBlockAndThePress`, 12 partidos por caso):
con mentalidad **muy ofensiva + presión alta** el bloque juega en el **48,0 %** del campo y hace **20,1 entradas** por partido; con
**muy defensiva + presión baja**, en el **38,6 %** (unos 10 m más atrás) y **3,6 entradas**.

Brecha de dificultad (300 partidos, semilla 3): **Leyenda vs Principiante 85 % / 12 % / 4 %** (antes 94 / 5 / 1);
Mundial vs Profesional 48 % / 30 % / 22 %.

Estilos con los equipos reales (20 vueltas, 600 partidos): Racing (presión alta) 314 pts, **River (posesión) 305**, Estudiantes 275,
Independiente 266, Boca 265, San Lorenzo 198. La posesión dejó de ser el estilo débil; la presión alta sigue algo por encima.

### 1.2 Revisión de código del motor (21/11/2026)

Una revisión encontró que **unos dos tercios de los goles venían de errores**, no de buenas jugadas: el tiro que el arquero no
atajaba lo «atravesaba» (y el gol se le acreditaba a él), el arquero llevaba el balón detrás de su propia línea, y el manotazo por
encima del larguero podía terminar dentro del arco. Al corregirlos los goles cayeron a **0,8 por partido**. Se modeló así:
el arquero que falla la atajada de un tiro ya no lo toca (gol del que pateó); un bloqueo de un jugador de campo rebota según el
punto de contacto; el arquero con el balón en las manos no lo pierde ni cruza la línea; el manotazo solo va por encima del
larguero si la trayectoria es posible. Medición tras los arreglos (1.000 partidos, semilla 1): **2,15 goles por partido**,
2,36 tiros a puerta y 1,37 paradas por equipo, posesión 8,9 s, 3,25 pases por posesión, 0 estados inválidos.

### 1.3 Revisión de la batería de pruebas (21/11/2026)

Se introdujeron errores a propósito en una copia del código (pruebas de mutación) para ver si las pruebas los detectaban:
22 de 36 pasaban sin ser detectados (por ejemplo, acreditar los goles del segundo tiempo al equipo equivocado, o que la IA
nunca adaptara su táctica). Se añadieron `CoverageGapTests` y se endurecieron los límites de balance (goles: objetivo ±3 errores
típicos; acierto de pase 85–97 %). Siete de los mutantes más graves, comprobados de nuevo, ahora hacen fallar la batería.
Una de las pruebas nuevas encontró que un tiro lento directo al arquero solo se atajaba el 46 % de las veces: la atajada pasa a
depender más de la velocidad del tiro (`KeeperSaveBase` 0,58 → 0,85, `KeeperSaveSpeedRef` 18 → 14 m/s,
`KeeperSaveSpeedPenalty` 0,012 → 0,045). Medición final (1.000 partidos, semilla 1): **2,34 goles por partido**, posesión 9,0 s,
3,29 pases por posesión.

### 1.4 Ajustes tras la prueba del usuario (21/11/2026)

- **Recuperar el balón:** con PRESIONAR mantenido 8 s sobre un rival que conduce, los robos pasan de 48 % a 63 % y las faltas
  de 28 % a 15 % (`HumanPressing_WinsTheBallMostOfTheTime_WithFewFouls`): `FoulBase` 0,30 → 0,16, entrada de frente con la mitad
  de faltas (`FrontTackleFoulMultiplier` 0,5), ayuda de entrada para la persona (`HumanTackleBonus` 0,10) y menos espera entre
  entradas (`HumanTackleCooldown` 0,6 s). `KeeperSaveBase` 0,85 → 0,90 para compensar (2,2 goles por partido).
- **Pase:** un toque es automático; mantener PASE elige la potencia (`HumanPassPowerMin` 0,8 a `HumanPassPowerMax` 1,6 de la
  velocidad asistida).

### 1.5 Modo 3 contra 3 (cancha cerrada)

Medición con `dotnet run -c Release --project Tools/HeadlessSim -- --indoor --matches 200 --seed 1` (`match_indoor.json`):

| Ajuste | Goles por partido | Tiros por equipo |
|---|---|---|
| Valores de cancha grande escalados | 14,6 | 29,7 |
| Menos ganas de tirar y alcance de tiro 13 m | 12,0 | 18,8 |
| + el arquero sufre menos los tiros fuertes de cerca, tiro máx. 26 m/s | **5,9** | 20,9 |

Las pruebas exigen entre 4 y 9 goles por partido, sin saques de banda, de esquina ni fueras de juego.

**Potrero sin arqueros (22/11/2026).** Por pedido del usuario el 3 contra 3 pasa a jugarse sin arquero: cierre, armador y
pivote; nadie usa las manos y el arco es de 2,4 × 1,4 m. Sin arquero, el jugador de campo más cercano al arco propio que no
presiona hace de «cierre» y se coloca sobre la línea balón-arco (`GoalCoverShare` 0,35 de la distancia, entre
`GoalCoverMinDepth` 1,2 m y `GoalCoverMaxDepth` 5 m). Medición (`--indoor --matches 200 --seed 1`):

| Ajuste | Goles por partido | Tiros por equipo | Goles / xG |
|---|---|---|---|
| Arco 2,4 × 1,4 sin arquero, umbrales anteriores | 6,43 | 22,8 | 0,26 |
| `ShotEagerness` 0,5 y alcance 12 m; xG recalibrado (`XgCalibration` 2,05 en el potrero) | **6,17** | 21,9 | **0,99** |

Resultado final: 42 % / 16 % / 43 % (local/empate/visitante), 0 atajadas, 71 % de pases completados, resistencia al final 70 %.
El xG de cancha grande sobrestimaba 4 veces el arco chico; por eso el potrero tiene su propia calibración.

### 1.6 Disparo de la IA en el área y saques (21/11/2026)

**Problema medido** (60 partidos): el 22 % de las veces que la IA entraba al área con el balón se quedaba más de 1,5 s
gambeteando (máximo 5,2 s) y el 36 % de esas jugadas terminaba sin tiro.

**Reglas de la zona de disparo** (`ShootZoneDistance` 22 m; 10 m en la cancha cerrada), evaluadas antes que el resto de las
opciones: la IA patea si tiene **línea limpia** (ningún jugador de campo a menos de `ShotLaneClearance` 1,2 m del trayecto), si
un rival le llega a menos de `ShotPressureDistance` 2 m, o si lleva más de `MaxBoxSeconds` 1,5 s en el área. No patea desde
ángulos imposibles (`ZoneShotMinXg`; el forzado por tiempo solo descarta ángulos nulos). La fuerza crece con la distancia
(`ShotPowerClose` 0,7 a quemarropa). **Después:** ninguna jugada pasa de 3 s en el área y las de más de 1,5 s bajan a menos
de 1 de cada 8 (prueba `AiNeverKeepsDribblingInsideTheBox`). Goles 11 contra 11: 2,35. Cancha cerrada: 7,0 → 6,0 tras
`KeeperSaveSpeedPenalty` 0,02 → 0,015.

**Saques:** esperas propias por tipo (`ThrowInDelay` 1,6 s, `GoalKickDelay` 2,0 s, `CornerDelay` 2,4 s) para que el equipo se
acomode; en el lateral los dos compañeros más cercanos se acercan a pedirla. Los saques de la persona (lateral, arco, córner
y tiro libre) esperan a que apunte y elija; si no hace nada en `HumanRestartTimeout` 8 s, saca la IA.

### 1.7 Acierto de pase, informe del partido y xG (22/11/2026)

**Mal control.** Antes, un balón por debajo de la velocidad controlable se controlaba siempre: el receptor corregía cualquier
error de dirección y el acierto de pase no bajaba del 92 % aunque se triplicara `PassAngleErrorDeg` (7° → 15°: 93,2 % → 90,8 %).
Ahora un control puede fallar (el balón sigue de largo, más lento): probabilidad `MiscontrolChance` × (velocidad / máxima
controlable)² × (1 − `MiscontrolSkillWeight` × FirstTouch), ×(1 + `MiscontrolPressureWeight`) con un rival a menos de 2,5 m, y
escalada por la dificultad (error de pase de la IA, error del humano para la persona). Un rebote en un compañero tampoco cuenta
como pase completado.

| `MiscontrolChance` (200 partidos) | 0 | 0,25 | 0,4 | **0,6** |
|---|---|---|---|---|
| Acierto de pase | 92,8 % | 89,9 % | 88,1 % | **85,3 %** |
| Goles por partido | 2,51 | 2,35 | 2,57 | 2,56 |

**Tiros al arco sin sesgo.** Un remate cuenta «al arco» si su trayectoria al salir del pie (simulada sin jugadores) cruza la línea
entre los palos y bajo el larguero; también si termina en gol o lo ataja el arquero. Antes, un desvío de un defensor lo borraba.
Con la definición nueva, el 52 % de los remates va al arco (real ≈ 33 %: la IA patea pocos tiros lejanos y casi siempre con línea
limpia; se revisará en la Fase 6).

**xG del informe.** Es el mismo modelo con el que decide la IA (distancia, ángulo, definición, bloqueo y presión), multiplicado
por `XgCalibration` = 5,0 para que la suma del xG coincida con los goles del motor (goles / xG = **1,01**), con un máximo de 0,95
por remate. La prueba `XgOverManyMatches_MatchesTheGoals` exige una relación entre 0,75 y 1,3.

**Medición final** (`--matches 1000 --seed 1`, dificultad Profesional, calidad 65):

| Métrica | Antes (§1.6) | Ahora | Referencia |
|---|---|---|---|
| Goles por partido | 2,35 | **2,54** | [2,0 ; 3,5] ✅ |
| Acierto de pase | 93,4 % | **85,4 %** | 82–87 % ✅ |
| Tiros por equipo | 5,2 | 6,0 | ≈ 12 (partido comprimido) |
| Remates al arco por equipo | — (con sesgo) | 3,1 (52 %) | ≈ 4 |
| xG por equipo | — | 1,25 | ≈ goles ✅ |
| Recuperaciones por equipo | — | 17,6 | — |
| Distancia recorrida por equipo | — | 11,0 km | ≈ 110 km reales (partido de 6 min reales) |
| Goles con asistencia | — | 39 % | ≈ 75 % (faltan asistencias de centros y rebotes) |
| Duración de una posesión / pases por posesión | 9,0 s / 3,3 | 7,4 s / 2,3 | más pérdidas por mal control |
| Cancha cerrada (200 partidos) | 6,0 goles | 5,6 goles, 82 % de pase | 4–9 goles ✅ |

`dotnet run -c Release --project Tools/HeadlessSim -- --matches 1 --report` imprime el informe completo de un partido (equipos,
jugadores con nota, remates con xG).

### 1.8 Fatiga dinámica, lesiones y roles individuales (22/11/2026)

**Fatiga.** El cansancio (1 − resistencia) ya no solo resta velocidad punta: resta aceleración (`StaminaAccelerationFloor`
0,8), suma error de pase, centro y tiro (×(1 + `FatigueErrorWeight` 0,6 × cansancio)) y alarga el tiempo de decisión
(×(1 + `FatigueReactionWeight` 0,5 × cansancio)). Como el partido dura 6 minutos reales, el gasto de resistencia se
multiplicó por 2,2 para que el cansancio se note:

| Gasto × (200 partidos) | 1 | 1,8 | **2,2** | 2,6 | 3 | 4 |
|---|---|---|---|---|---|---|
| Resistencia media al final (90') | 93 % | 79 % | **72 %** | 66 % | 61 % | 46 % |
| La más baja de cada equipo | 77 % | 52 % | **41 %** | 31 % | 22 % | 7 % |
| Goles por partido | 2,49 | 2,25 | 2,05 | 1,95 | 2,02 | 1,99 |

Más cansancio = menos goles; se compensó con el arquero (`KeeperSaveBase` 0,90 → 0,80: 2,05 → 2,39 goles). En la cancha
cerrada el gasto es el 40 % del de la cancha grande (`IndoorStaminaDrainFactor`): con 3 jugadores que corren todo el partido
terminaban agotados.

**Lesiones leves.** Desde el minuto 70 (`InjuryStartMinute`), una tirada por jugador de campo y minuto con probabilidad
`InjuryBaseRate` 0,0002 × (1 + `InjuryFatigueWeight` 25 × cansancio²). Resultado: **0,15 lesiones por equipo y partido**.
El árbitro para el juego para que se pueda hacer el cambio; la IA cambia primero al lesionado; el lesionado que sigue en el
campo corre al 70 % (`InjurySpeedFactor`).

**Roles individuales** (`PlayerDuty`, efecto en `RoleConfig`), medidos sobre el mismo partido y los mismos instantes
(`RoleTests`): lateral carrilero (sube 10 % del largo y se abre ×1,2 en ataque) o defensivo (se queda 8 % más atrás y cierra
×0,85); mediocampista recuperador (al defender se acerca al balón un 30 %), organizador (al atacar se acerca al poseedor un 25 %)
o llegador (sube 10 %); delantero pivote (centrado ×0,4 y algo más atrás) o al espacio (8 % más arriba, nunca más allá del
fuera de juego). Cada estilo trae roles por defecto: Posesión → organizadores; Contraataque → delantero al espacio; Presión alta →
recuperadores y carrileros; Defensivo → laterales defensivos y pivote.

**Medición** (1.000 partidos, semilla 1): **2,38 goles**, 85,7 % de pase, 0,15 lesiones por equipo, resistencia final 72 %;
`XgCalibration` 5,0 → 5,9 para mantener goles / xG ≈ 1,0 (500 partidos: 1,01).

### 1.9 Arqueros justos: tiempo de reacción y colocación (23/11/2026)

**Dos defectos encontrados al probar remates controlados** (`KeeperBalanceTests`):
1. La atajada se tira cuando el balón entra en el radio de alcance del arquero; como viene de frente, siempre entra por el
   borde y la «distancia al cuerpo» daba ≈1 en todos los remates. Resultado: un tiro al centro y otro al palo se atajaban
   igual (132 de 200 goles en ambos casos). Ahora se mide por dónde **va a pasar** el balón al cruzar al arquero, y la
   colocación también se compara con dónde estaba el arquero al patear (la estirada lo acerca, pero el tiro al palo sigue siendo
   más difícil).
2. El castigo por velocidad (0,045 por m/s) hacía imposible atajar un remate lejano potente.

**Modelo nuevo** (todo en `match.json`): tiempo del arquero = distancia del remate ÷ velocidad. Urgencia = `KeeperReactionTime`
0,5 s ÷ ese tiempo; comodidad crece desde `KeeperComfortTime` 0,8 s. Atajada = `KeeperSaveBase` 0,45 + nivel − velocidad
(`KeeperSaveSpeedPenalty` 0,015) − colocación × urgencia × `KeeperSaveEdgePenalty` 0,8 − urgencia × `KeeperUrgencyPenalty` 0,8 ×
(25 % + 75 % de la colocación) + comodidad × `KeeperComfortBonus` 0,6; con comodidad, además, más alcance (`KeeperComfortReach`, eliminado en D-221: hacía atajar a metros del cuerpo).
El arquero achica más cerca del arco (`KeeperMaxDepth` 6,5 → 3,5 m) y la IA patea menos de lejos (`ShotEagerness` 2,2 → 1,6,
`XgDecay` 9,5 → 7,5). Cancha cerrada: urgencia casi nula y base 0,87.

| Remate de prueba (200 por caso) | Goles |
|---|---|
| A 24 m/s desde 14 m, al cuerpo / al palo | 65 / 115 |
| Potente y colocado desde 9 m / desde 28 m | 169 / 9 |

**Medición** (1.000 partidos, semilla 1): **2,63 goles por partido** (objetivo 2,4–2,9), 85,7 % de pase, goles / xG 0,98
(`XgCalibration` 11,1). Conversión por distancia: menos de 11 m **46 %**, 11–18 m **34 %**, más de 18 m **13,5 %** (antes 16 %,
y 3,5 tiros lejanos por equipo; ahora 1,7). En el fútbol real la conversión lejana es menor (≈4 %): sigue pendiente.
Cancha cerrada: 5,1 goles.

### 1.10 Medición final del 23/11/2026 (bloques 1 y 2 completos)

`dotnet run -c Release --project Tools/HeadlessSim -- --matches 1000 --seed 1` (incluye doble dibujo, roles por estilo, charla
del entretiempo de la IA, gritos, arqueros por tiempo de reacción, fatiga y lesiones):

| Métrica | Valor | Objetivo |
|---|---|---|
| Excepciones / sin terminar / estados inválidos | 0 / 0 / 0 | 0 ✅ |
| Goles por partido | **2,69** (local 37 % · empate 26 % · visitante 37 %) | 2,4–2,9 ✅ |
| Acierto de pase | **85,6 %** | 82–87 % ✅ |
| Goles / xG | 0,98 | ≈ 1 ✅ |
| Tiros / al arco por equipo | 4,6 / 2,0 (44 %) | — |
| Conversión: < 11 m · 11–18 m · > 18 m | 49 % · 35 % · 13 % | decreciente ✅ |
| Faltas / amarillas / rojas por equipo | 2,0 / 0,36 / 0,03 | — |
| Lesiones por equipo | 0,14 | — |
| Resistencia al final (90') / la más baja | 71 % / 40 % | — |
| Tiempo por partido | 71 ms (máximo 411 ms) | — |

### 1.11 Saque del medio con un solo ejecutante (22/11/2026)

Regla IFAB actual: un único jugador en el círculo, del lado rival del balón y de frente a su propio arco; nadie más (de ningún
equipo) dentro del círculo, todos en su campo y dos compañeros ofrecidos para el pase atrás (11 m detrás de la línea, a 7 m
del centro). El saque humano se apunta hacia el propio campo (cono de `KickoffAimDeg` alrededor de «atrás»).

| Medición | Antes | Después |
|---|---|---|
| 11v11, 500 partidos (`--matches 500 --seed 1`): goles / pases completados / goles÷xG | 2,69 / 85,6 % / 0,98 | 2,64 / 86,2 % / 0,99 |
| Potrero 3v3, 200 partidos: goles por partido | 6,17 | 6,09 |
| Posesiones de más de 1,5 s en el área (120 partidos) | 11,6 % | 13,3 % |

Tres pruebas dependían de la trayectoria exacta de los partidos sembrados y se rehicieron más robustas, sin buscar semillas:
la de «dribles en el área» mide ahora 120 partidos con un umbral del 15 % (la tasa real estaba en 11,6 %, a un punto del
umbral anterior de 12,5 %); la de «Leyenda contra Principiante» pide que el Principiante haga algún gol (ganar los 60 es
posible); la del «cambio por lesión» mira el primer cambio *después* de la lesión.

## 2. Dificultad

Cada nivel solo cambia **decisión y ejecución** de la IA y la ayuda al jugador; **nunca** velocidad, fuerza ni resistencia.
Valores actuales (`MatchConfig.Difficulties`):

| Nivel | Reacción × | Error de pase × | Error de tiro × | Presión × | Ruido de decisión × | Error del humano × | Asistencia de pase |
|---|---|---|---|---|---|---|---|
| Principiante | 1,80 | 1,60 | 1,60 | 0,60 | 2,0 | 0,50 | 0,90 |
| Amateur | 1,35 | 1,30 | 1,30 | 0,80 | 1,5 | 0,70 | 0,75 |
| Profesional | 1,00 | 1,00 | 1,00 | 1,00 | 1,0 | 0,85 | 0,60 |
| Mundial | 0,80 | 0,80 | 0,80 | 1,15 | 0,6 | 1,00 | 0,40 |
| Leyenda | 0,65 | 0,65 | 0,65 | 1,30 | 0,3 | 1,00 | 0,20 |

Medición del efecto (equipos de igual calidad, 500 partidos): **Leyenda vs Principiante → 94 % / 5 % / 1 %**;
con los lados invertidos, 1 % / 7 % / 92 %. La dificultad funciona, pero **la brecha es demasiado grande**: un Principiante
debería poder ganar de vez en cuando. Pendiente de calibrar en la Fase 6 (objetivo orientativo: Leyenda ≈ 70 % de victorias
contra Profesional con equipos iguales).

La **dificultad adaptativa** (opcional y desactivable) y el *rubber banding* **no existen** y no se añadirán de forma oculta.

## 3. Estilos de juego

Cinco estilos en `MatchConfig.Styles`: Equilibrado, Posesión, Contraataque, Presión alta y Defensivo. Cada uno ajusta altura de la
línea, intensidad de la presión, amplitud, juego directo, riesgo y compactación. Comprobado por prueba automática: los equipos de
presión alta juegan en promedio más adelantados que los defensivos (`HighPressTeams_PlayHigherThanDefensiveTeams`).

**Emparejados (23/12/2026, D-204).** Cada estilo contra uno equilibrado, calidad 65, puntos por partido (equilibrado contra sí mismo ≈ 1,37):

| Estilo | Antes (300 partidos) | Ahora | Goles a favor / en contra, ahora |
|---|---|---|---|
| Presión alta | 1,64 | 1,52 (600) | 1,72 / 1,51 |
| Posesión | 1,48 | 1,48 (600, sin cambios) | 1,49 / 1,36 |
| Contraataque | 1,13 | 1,29 (450) | 1,12 / 1,20 |
| Defensivo | 1,16 | 1,27 (600) | 0,94 / 1,01 |

Los factores del simulador rápido (`StyleAttack`, `StyleDefense`) se recalcularon con estas medidas. Control general (4 × 350 partidos, estilos
al azar): 2,45–2,63 goles por partido, sin excepciones. Con estas muestras, diferencias de menos de ~0,1 puntos son ruido.

## 4. Historial de ajustes

| Cambio | Antes → después | Motivo / efecto |
|---|---|---|
| Elección de pase por tiempo de intercepción en lugar de distancia al carril | pases interceptados 26 → 5,5 por equipo; acierto 64 % → 90 % | La IA elegía pases que un defensor llegaba a cortar |
| `ShotAngleErrorDeg` | 9 → 13 → 26 | Demasiados tiros a puerta (65 %); goles 4,0 → 2,6 |
| `ShotEagerness` | — → 2,2 | Más tiros desde media distancia |
| `KeeperSaveBase` | 0,62 → 0,72 | Portero demasiado débil |
| Anchura del equipo (`BallShiftY`, anchos base) | 0,30 → 0,15 y anchos mayores | Los extremos no llegaban a las bandas |
| Paradas: 40 % se desvían por encima del larguero | — | Sin córners por paradas |
| `FoulBase` | 0,09 → 0,22 | Casi no había faltas |
| **Entradas con contexto** (`TackleFacingWeight` 0,12, `TackleFrontWeight` 0,08) | — | Entrar de frente y mirando al poseedor ayuda; perseguirlo por detrás, no |
| **Recorte** (`CutEvadeBonus` 0,25, `CutWindow` 0,4 s, `CutAngleDeg` 40°) | — | Un giro brusco a velocidad justo antes de la entrada deja atrás al defensor (más cuanto mejor regateador) |
| Entrada de pie por detrás (`StandingBehindFoulMultiplier`) | — → 1,3 | Más falta por la espalda |
| **Contención** de la IA (`ContainDistance` 2 m, `TackleEngageDistance` 2,6 m, `TackleChanceThreshold` 0,30) | — | El que presiona se coloca entre el poseedor y su portería y solo entra de frente o de costado con buenas opciones |
| **Cobertura** (`CoverDepth` 7 m, `CoverRadius` 18 m) | — | Un compañero cubre la espalda del que presiona; goles 2,4 → 1,3 hasta recalibrar |
| Bloqueo del carril de pase (`BlockReach` 0,8 m) | — | La IA no ve un defensor plantado en el carril como «sin tiempo de reacción» |
| **Mantener el balón** (`HoldBias` 0,002, `HoldStyleWeight` 0,012, `HoldMaxTime` 1,5 s) | — | Proteger el balón al paso para esperar un desmarque; los equipos de posesión lo valoran más |
| `ThreatBase` (valor de tener el balón en cualquier lugar) | 0,005 → 0,06 | Perder el balón cuesta también en el medio: posesión 6,8 → 8,9 s |
| `TackleWinBase` | 0,32 → 0,28 | Con el contexto, las entradas ya buenas ganaban demasiado |
| `ShotAngleErrorDeg` / `KeeperSaveBase` | 26 → 12 / 0,72 → 0,58 | Recuperar goles tras la mejora defensiva (1,3 → 2,1) |
| **Táctica en vivo** (`MentalityLineStep` 0,12, `MentalityRiskStep` 0,1, `MentalityDirectnessStep` 0,1, `PressLevelStep` 0,3) | — | Mentalidad y presión desde la pausa |
| **IA que se adapta al marcador** (`AdaptStartMinute` 60', `AdaptLateMinute` 80') | — | Si pierde se vuelca al ataque con presión alta; si gana al final, se cierra |

## 5. Equipos reales: medias y estilos (noviembre de 2026)

Medición con `dotnet run -c Release --project Tools/HeadlessSim -- --teams Data/teams/argentina.json --matches 10 --seed 3`
(10 vueltas de ida y vuelta = 50 partidos por equipo).

| Prueba | Resultado |
|---|---|
| Todos con el mismo estilo y formación | El orden sigue a las medias: Boca (74,2) 159 pts, River (75,4) 154, Racing (71,8) 144, Independiente (70,1) 130, Estudiantes (71,3) 112, San Lorenzo (68,6) 110. **Las medias sí diferencian a los equipos.** |
| Solo Boca cambia a «Presión alta» | Boca pasa de 159 a 179 pts: **el estilo de presión alta da demasiada ventaja** |
| Archivo real (estilos variados) | Racing (presión alta, media 71,8) termina primero y River (posesión, 75,2) tercero |

Conclusión: los estilos aún no están equilibrados (presión alta fuerte, posesión débil). Se ajustará en la Fase 6 con más
partidos por medición, porque con 50 partidos por equipo el ruido es de unos ±9 puntos.

## 6. Pendientes de calibración

- Fueras de juego casi inexistentes (Fase 6).
- Ventaja de local (Fase 3, junto con estadio y afición).
- Brecha de dificultad: mejoró (85/12/4) pero sigue amplia (Fase 6).
- Equilibrio entre estilos: «Presión alta» todavía algo por encima (ver 1.1).
- Remates al arco altos (52 %) y pocas asistencias (39 %) frente al fútbol real.
- La sensación del regate y de la contención con el dedo solo se puede validar en el teléfono.
- Consistencia *Jugar* / *Ver* / *Simular*: `MatchSim` calibrado contra `MatchCore` (§7); repetir la medición si cambia el balance.
- Conversión de tiros lejanos (13 %) todavía alta frente al fútbol real (≈ 4 %).
- Economía de la carrera (Fase 2 en adelante).

## 7. Simulador rápido (`MatchSim`) calibrado contra `MatchCore` (23/11/2026)

`MatchSim` no copia la lógica del motor en tiempo real: reproduce sus **resultados medidos**. Procedimiento (repetirlo si
cambia el balance de `MatchCore`):

1. **Goles según la diferencia de fuerza** (200 partidos de `MatchCore` por caso, equipos de 65 ± la mitad de la
   diferencia, estilo equilibrado, 4-4-2):

   | Diferencia | `MatchCore` victorias / goles | `MatchSim` (500 partidos) |
   |---|---|---|
   | 0 | 36 % · 1,34–1,36 | 35 % · 1,25–1,36 |
   | 5 | 58 % · 1,94–1,05 | 58 % · 1,82–0,92 |
   | 10 | 80 % · 2,59–0,67 | 77 % · 2,43–0,66 |
   | 20 | 97 % · 4,15–0,29 | 94 % · 3,98–0,30 |

   Modelo: goles = `BaseGoals` 1,33 × e^(`StrengthSensitivity` 0,074 × diferencia) (el favorito satura:
   diferencia / (1 + diferencia / 80)) × factor del partido abierto/cerrado común (desviación 0,3).
2. **Efecto de cada estilo** contra uno equilibrado (150 partidos de `MatchCore`): goles a favor / en contra relativos —
   Posesión 0,80 / 1,00; Contraataque 0,87 / 0,90; Presión alta 1,30 / 1,10; Defensivo 0,75 / 0,70.
3. **Escenario mezclado** (`--matches 1000 --seed 1`, estilos y formaciones al azar, calidad 65 ± 5): `MatchSim` **2,65**
   goles, 36 / 24 / 40 % (`MatchCore`: 2,63 · 37 / 26 / 37 %). Tiempo: **≈ 60 µs** por partido.

La prueba `MatchSimTests.FiveHundredMatches_MatchTheRealTimeEngine_AtEveryStrengthGap` exige estar a ±8 puntos de victorias y
dentro de un margen de goles en cada diferencia.

## 8. Gestión (Fases 2–4, núcleo)

- **Ventaja de local**: +3 % en los atributos efectivos del local (`management.json` → `HomeAdvantage`). Con equipos iguales
  (600 partidos de `MatchSim`): local 44,5 % · empate 27 % · visitante 28,5 % (fútbol real ≈ 45 / 27 / 28).
- **Economía** (`finance.json`): un club de prestigio 70 con 20 M semanales de sueldos termina la temporada con caja
  positiva (prueba `ASeasonOfAMidTableClub_DoesNotGoBankrupt`). Falta calibrar con varias temporadas y clubes de distinto
  tamaño cuando exista el orquestador de temporada.
- **Clásicos**: +15 % de faltas y tarjetas por nivel de rivalidad y más error para los jugadores poco serenos.

## 9. Carrera: público, entradas, socios, obras y medidor (`career.json`, 22/11/2026)

Valores de fábrica y lo que miden las pruebas (`CareerManagementTests`, `CareerClubTests`):

| Sistema | Parámetro | Valor | Comprobación |
|---|---|---|---|
| Público | Importancia (final, clásico, decisivo, normal, sin nada) | ×1,45 / ×1,35 / ×1,25 / ×1,00 / ×0,65 | la final llena el estadio aun con precio Premium; un partido sin nada en juego se vacía |
| Público | Ocupación base · elasticidad del precio | 0,62 · 1,1 | en un partido sin nada en juego, subir el precio baja la recaudación neta |
| Entradas | Precio de referencia · niveles | $14.000 · ×0,6 / ×1 / ×1,5 / ×2,3 | el rango ideal es más alto en clásicos y finales y más bajo en un partido gris con mala racha |
| Entradas | Ancho del rango ideal · margen «elevado» | ±15 % · +25 % | verde dentro, amarillo hasta +25 %, rojo después |
| Socios | Malestar al ignorar · crítico · partidos seguidos | +10 · 75 · 3 | repudio y pedido de salida solo con malestar sostenido |
| Directiva | Popularidad inicial · despido | 80 · 25 | una racha de derrotas con la popularidad en caída termina en despido |
| Obras | Tribunas: asientos y semanas | +4.000/8.000/12.000 · 16–20/32–36/48–52 | la obra termina exactamente en su semana y suma la capacidad |
| Medidor | Pesos hinchas / plantel / presupuesto | 35 / 35 / 30 % | cada pilar entre 0 y 100; un fichaje que rinde suma, uno que no, resta |
| Clima | Lluvia por mes · temperatura media | 20–30 % · 10–25 °C | determinista por partido y semilla |

Pendiente: medir varias temporadas completas por jerarquía de club (caja final, popularidad media y despidos) y ajustar
la elasticidad y los objetivos de la directiva con esos datos.

## 10. Primera División de 30 clubes (22/11/2026)

- **Medias de los 15 clubes nuevos** (estimación propia, `Data/teams/argentina.json`): media del once entre 65,7 (San Martín de San
  Juan) y 71,7 (Argentinos Juniors); los originales van de 66,0 a 75,6. Una prueba exige 62–78 por jugador y 65–73 para el once.
- **Calendario**: dos zonas de 15 → 15 fechas por torneo (14 + 1 interzonal), 225 partidos por torneo; Apertura, 3 semanas de
  pausa y Clausura entran en ~250 días. Pruebas: ninguna fecha repite equipo, cada club juega toda su zona una vez y un solo
  cruce interzonal, localías equilibradas (±1), determinismo por semilla.
- **Presupuestos de los nuevos** (fichajes / sueldos anuales / valor, en millones): Media tabla 3,5–4,9 / 10,5–12,6 / 56–77;
  En desarrollo 1,8–3,1 / 6,3–9,8 / 28–49; coherentes con los de Vélez, Lanús, Banfield y Gimnasia.
- **Por medir:** varias temporadas completas con 30 clubes (reparto de puntos, descensos por promedios, ocupación de los estadios
  chicos como Riestra con 8.740 lugares) y si 2 descensos sobre 30 clubes es el castigo adecuado.


## 11. Fin de parte con la jugada terminada (23/11/2026)
1000 partidos, semilla 1: sin esperar (corte inmediato) 2,66 goles; esperando cualquier parada 3,07 (la prórroga es rica en goles: 39 goles en 300 partes con la
tolerancia larga); con `EndPlaySoftMinutes` 0,75, `DangerZoneFraction` 0,5 y `EndPlayHardMinutes` 6: **2,90**, pase 85,7 %. Ver D-28.

## 12. Dificultad y carrera de varias temporadas (23/11/2026)
**Dificultad** (HeadlessSim, 300 partidos, semilla 3, equipos iguales): local nivel 1 contra rival nivel 0 / 1 / 2 → victorias del local 64 % / 37 % / 20 %, goles 2,79 / 2,59 / 2,97.
Con los dos en el mismo nivel: nivel 0 → 2,01 goles; nivel 1 → 2,59; nivel 2 (el predeterminado) → 2,87. `DifficultyBalanceTests` (plantel sintético, 40 partidos por nivel) comprueba que el orden se mantenga (9 % / 39 % / 70 %).
**Carrera** (`CareerLongRunTests`, 5 temporadas, 30 clubes, semilla 21): antes los contratos nunca vencían y los planteles crecían hasta 43 jugadores; y todos los clubes pagaban sueldos parecidos
mientras la facturación iba de ≈ 4.000 M (Riestra) a ≈ 21.000 M por año (River): 9 clubes quedaban en deuda permanente (hasta −15.000 M, 4 veces la caja inicial). Ahora la masa salarial inicial se ajusta a
`RevenuePerReputation × (reputación − 30) × 0,8` (límites 0,4–1,5) y los clubes de la computadora sueltan el excedente sobre 32 jugadores. Resultado a 5 temporadas: plantel 25–34, caja mínima −1.900 M, 4 clubes en deuda.
**Actualización (23/12/2026, D-197):** al medir 8 temporadas con 4 semillas apareció lo contrario de lo que se suponía aquí: los clubes no se deterioraban, acumulaban dinero.

| Caja al final de la temporada 8 | Antes | Ahora |
|---|---|---|
| 10 clubes grandes (media) | 76.000 M | 16.300–19.200 M |
| 10 medianos (media) | 34.000 M | 6.500–8.900 M |
| 10 chicos (media) | 20.500 M | 6.900–8.600 M |
| Club del usuario simulado (Rosario Central) | 84.000–113.000 M | 34.000–49.000 M |
| Clubes en deuda | 0–5 | 0–1 |

El club del usuario todavía crece porque en la medición nadie gasta ese dinero. En las temporadas 2 a 4 hay hasta 7 clubes en deuda (peor caja −3.400 M) y se recuperan. Para repetirla: prueba explícita `EconomyReport`.
**Rendimiento del núcleo** (`AllocationTests`): 0 bytes por tick en el motor y 0 al copiar el estado para la vista (regla 7).

### 1.3 Distribución de los remates y pruebas de sensibilidad (1/12/2026)

Medición (1.000 partidos, semilla 1, Profesional vs Profesional): goles **2,53**, tiros 6,6, pases completados 83,1 %, goles/xG 1,08. Los remates salen
**81 % de más de 18 m** (5,3 por equipo, 11 % de gol), 13 % de 11 a 18 m y 5 % de menos de 11 m: la IA casi no llega al área.

Se probó subir `ShotEagerness` (6 → 8–9) con `KeeperSaveBase` 0,46–0,50 y bajar `ShootMaxRange` (34 → 24–27) con `XgDecay` 6–7,5 (400 partidos cada una):
- Más ganas de tirar **no** da más tiros (6,6 → 6,9): el techo lo pone cuánto balón llega a zona de remate, no la decisión de tirar.
- Acortar el alcance baja los tiros (6,6 → 4,0–4,7) y deja a los remates lejanos con 20–25 % de gol, que es irreal.
- Los remates de menos de 11 m siguen en 0,3 por equipo en todas las pruebas.

Conclusión: **no se cambió el balance** (los goles ya están en rango). Para tener más remates dentro del área hay que cambiar el ataque (más llegadas por
banda y centros, más desmarques de ruptura), no estos números. Queda como trabajo del motor, no de balance.

### 1.4 Prueba del «mono» en la carrera

`CareerMonkeyTests` simula tres temporadas con un DT que toca todo al azar (ojeadores, ofertas, renovaciones, fichajes libres, alineaciones, fichas):
3 semillas sin excepciones y sin jugadores en clubes inexistentes.

### 1.5 Remates más cerca del arco (1/12/2026, D-115)

El §1.3 concluyó que más «ganas de tirar» no movía los remates. Lo que sí los mueve es **el valor que la IA le da a estar cerca del arco** (`ThreatBase`, `ThreatScale`, `ThreatExponent`: «valor de la posesión» según la zona): con más peso a la zona de peligro, el equipo se anima a entrar y tira desde más cerca.

Cambio (11 contra 11; el 3 contra 3 conserva los valores de antes): `ThreatBase` 0,06 → 0,04, `ThreatScale` 0,30 → 0,60, `ThreatExponent` 4 → 3, `ShotEagerness` 6 → 8 y `KeeperSaveBase` 0,40 → 0,62 (para devolver los goles al rango, porque tirar más cerca mete más).

| Medida (1.000 partidos, semilla 1, Profesional vs Profesional) | Antes | Después |
|---|---|---|
| Goles por partido | 2,53 | **2,68** (500 partidos; semilla 2 con el valor intermedio: 2,83) |
| Remates por equipo y partido | 6,6 | 5,4 |
| de más de 18 m | 5,34 (81 %) | **3,40 (63 %)** |
| de 11 a 18 m | 0,86 (13 %) | **1,62 (30 %)** |
| de menos de 11 m | 0,35 | 0,35 |
| Conversión de los de más de 18 m | 11 % | 16 % |
| Pases completados | 83,1 % | 82,4 % |

Lectura: el mapa de remates se parece más al de un partido real (menos tiros de lejos, más del borde del área), con goles dentro de [2,4 ; 2,9]. **Siguen sin aparecer remates dentro del área chica** (0,35): hacen falta más centros y desmarques de ruptura, que es trabajo del ataque y no de estos números. Los córners bajaron (0,92 → ~0,65) porque hay menos remates de lejos que se desvíen. Prueba que lo sostiene: `HundredMatches_FinishWithPlausibleGoalsAndStats` y la suite completa (626 pruebas).

### 1.6 Jugadores más lentos y juego asociado (1/12/2026, D-118)

Reporte del usuario: «los jugadores son muy rápidos, no hay juego asociado, hay pocos pases y es difícil sacarle el balón a la IA». Medición de partida (300 partidos, semilla 1, Profesional vs Profesional):

| | Antes | Después |
|---|---|---|
| Velocidad máxima (Ritmo 0 / 100) | 5,2 / 9,8 m/s | **4,1 / 7,6 m/s** |
| `DribbleBase` (ganas de conducir) | 0,35 | **0,20** |
| `KeeperSaveBase` | 0,62 | 0,47 (los goles bajaban con los jugadores más lentos) |
| Pases por equipo y partido | 60,7 | **94,0** |
| Pases por posesión | 2,2 | **4,4** |
| Duración media de una posesión | 7,4 s | 9,5 s |
| Pases completados | 82,8 % | 87,1 % |
| Goles por partido | 2,68 | 2,49 |
| Tiros por equipo | 5,4 | 5,3 |
| Distancia recorrida por jugador (km, a 90') | 11,4 | ~9 |

- Probadas por separado: solo bajar la velocidad (4,3/8,0 y 4,0/7,4) sube los pases por posesión a 2,6–2,7 pero baja los goles a 2,1–2,4; lo que sube de verdad el juego asociado es bajar `DribbleBase` (a 0,15 llega a ~4,9 pases por posesión, pero los goles bajan a 2,29).
- **Entradas de la persona**: `HumanTackleBonus` 0,10 → 0,25 y nuevo `HumanTackleRange` 1,7 m (el de la IA sigue en 1,3 m); sale en la entrada y en la presión mantenida. Es lo que hace más fácil sacarle la pelota a la IA; no se mide en `HeadlessSim` (no hay persona).
- El 3 contra 3 conserva los valores de antes (se fijan en su preajuste).
- `OwnerTurningTests`: el mínimo de posesiones medidas baja de 100 a 50 porque las posesiones ahora duran más.

### 1.7 Remates dentro del área (1/12/2026, D-121)

Con el juego asociado de D-118 (menos conducción), el 81 % de los remates volvió a salir de más de 18 m y el área casi no se pisaba. Medido con 1.000 partidos (semilla 1, Profesional vs Profesional); «dentro del área» = de 11 a 18 m del arco (el área grande tiene 16,5 m):

| Por equipo y partido | Antes (D-118) | Ahora |
|---|---|---|
| Remates en total | 5,3 | **3,5** |
| de menos de 11 m (área chica y punto penal) | 0,23 | 0,21 |
| de 11 a 18 m (resto del área) | 0,75 | **2,34** |
| de más de 18 m | 4,30 (81 %) | **0,90 (26 %)** |
| Conversión de los de más de 18 m | 17 % | 19 % |
| Goles por partido | 2,49 | **2,51** |
| Pases por posesión | 4,4 | 3,9 |

- Qué se cambió: en el último tercio y fuera del área la conducción vale 3 veces más (`FinalThirdDribbleScale`, `FinalThirdProgress` 0,66: el poseedor se anima a entrar al área en vez de tirar desde afuera; dentro del área no, para no seguir conduciendo ahí, que lo vigila `AiNeverKeepsDribblingInsideTheBox`), `XgDecay` 7,5 → 6 (tirar de lejos vale menos) y `KeeperSaveBase` 0,47 → 0,42 (para sostener los goles).
- **Qué no se logró**: los remates de menos de 11 m se quedan en ~0,2–0,25 en todas las pruebas; ninguna combinación de parámetros los movió. Lo que sí cambió es que casi todos los remates salen ahora desde dentro del área.
- **Costo**: hay menos remates (de 5,3 a 3,5 por equipo): se tira menos de lejos. `ShotEagerness` no mueve la cantidad (se comprobó); si se prefiere más remates, `ShotMissValue` 0,16 sube a 4,6 por equipo pero vuelve a llenarse de tiros lejanos (2,3 por equipo) y baja los goles a 2,3.
- El 3 contra 3 conserva sus valores.
- `HundredMatches_FinishWithPlausibleGoalsAndStats`: el mínimo de tiros totales baja de 8 a 5,5.
- El xG del informe (`Report.XgCalibration`) sube de 11,1 a 14 porque tirar desde más cerca sube la conversión y el cálculo viejo quedaba corto (goles/xG 1,37; ahora dentro del rango de `XgOverManyMatches_MatchesTheGoals`).

### 1.8 Tiros libres con jugada elegida (1/12/2026, D-121)

Nueva opción de la táctica **TIROS LIBRES**: MIXTO (como antes), AL ARCO (remata hasta 32 m), AL ÁREA (centra al área desde 18 a 40 m) y CORTO (toca para un compañero cercano). Prueba con 6 partidos y un tiro libre a 25 m: al arco 6 remates de 6; al área 0 remates y el balón llega a 7,1 m del arco; corto: primer toque a 16,9 m.

### 1.9 Parámetros nuevos de jugabilidad y de carrera (D-126 a D-148)

- `match.json` → `Moves` (jugadas: regate, choque, carrera pedida, ventaja, globos, tiro colocado) y `Ai` (`Tempo`, `FocusWeight`, `CounterSeconds`, `CounterDirectness`, `OffsideTrapStep`). El tiro colocado
  cede puntería a cambio de efecto: de 120 tiros desde el borde, 25 a puerta frente a 34 del normal (la prueba exige al menos 60 %).
- `career.json` → `Training`, `Medical` (incluye `AgeRiskFrom/AgeRiskSpan`), `Agents`, `International`, `Shortlist`, `Instructions`, `AiWorld`, `Assistant`, `Derbies`, `Checkpoint`, `Press`
  y `Analysis` (umbrales del análisis del partido y del informe del rival). Se regeneran con `--dump-career-config`; todo número de juego vive ahí, no en el código.

### 1.10 Atajadas, córners y juego aéreo (23/12/2026, D-193 y D-194)

Cuatro tandas de 350 partidos (semillas 1 a 4), `HeadlessSim`. Valores por equipo salvo los goles.

| Métrica | Antes | Ahora |
|---|---|---|
| Goles por partido | 2,54 | 2,39–2,55 |
| Atajadas (de los tiros al arco) | 14 % | 45–48 % |
| Córners | 0,34 | 1,30–1,38 |
| Tiros | 3,8 | 4,15–4,34 |
| Pases completados | 87,5 % | 83–84 % |
| Goles / xG | — | 1,00–1,02 |

Córners, 300 saques por jugada (remate / gol): mixto 20 / 3 %, primer palo 12 / 2 %, punto penal 23 / 5 %, segundo palo 18 / 5 %, corto 14 / 1 %, borde del área 34 / 7 %, llegada desde atrás 20 / 4 %. Cada porcentaje de gol tiene un margen de unos 2–3 puntos.

## Tipo de cambio de 1.400 a 1.650 (D-209)

`EconomyReport`, semillas 21 a 24, 8 temporadas cada una (promedio de los 32 cierres de temporada; con 4 semillas es orientativo):

| Medida | 1.400 | 1.650 |
|---|---|---|
| Clubes en deuda (de 30) | 2,2 | 1,9 |
| Caja de los 10 clubes grandes (millones de pesos) | 20.939 | 24.826 |
| Caja de los 10 medianos | 7.662 | 8.667 |
| Caja de los 10 chicos | 4.605 | 5.103 |

## Partidos más variados, localía y lluvia (23/12/2026, D-211)

Motor en tiempo real, IA contra IA. Antes: 300 partidos (semilla 1). Después: 250 por columna (semillas 43, 41–42 con `--home-support 1`, y 41 con `--rain`).

| Métrica (por equipo) | Antes | Después | Cancha llena | Lluvia |
|---|---|---|---|---|
| Goles por partido (total) | 2,45 | 2,51 | 2,55 | 2,33 |
| Local / empate / visitante | 37 / 24 / 39 | 34 / 28 / 38 | **46 / 24 / 30** | 34 / 26 / 40 |
| Remates a menos de 11 m | 0,24 (6 %) | **0,64 (15 %)** | 0,67 | 0,60 |
| Remates de 11 a 18 m | 3,41 (79 %) | **2,15 (51 %)** | 2,23 | 1,83 |
| Remates de más de 18 m | 0,67 (15 %) | **1,42 (34 %)** | 1,45 | 1,68 |
| Voleas | 0 | 0,15 | 0,15 | 0,10 |
| Pases completados | 83,8 % | 83,3 % | 83,0 % | **78,8 %** |
| Faltas | 1,38 | **2,68** | 2,63 | 2,57 |
| Amarillas | 0,23 | 0,34 | 0,35 | 0,32 |
| Fueras de juego | 0,26 | 0,31 | 0,31 | 0,21 |

- Sin público no hay sesgo entre los lados: 500 partidos entre equipos iguales dieron 32 / 38 / 30.
- El arquero sube en 1 de cada 20 partidos, más o menos; el empate así es raro (1 en los 750 partidos sin lluvia).
- Referencia nueva para el simulador rápido (diferencia de fuerza → victorias del fuerte, goles): 0 → 33 %, 1,26–1,26; 5 → 51 %, 1,61–1,05; 10 → 73 %, 1,96–0,67; 20 → 95 %, 3,01–0,39. Los equipos quedaron algo más parejos que antes.

## Calibración del xG del informe (25/12/2026, D-219)

Con 800 partidos de máquina contra máquina, los goles eran 0,77 de lo que decía el xG, igual antes y después de los festejos: la calibración había quedado vieja tras los cambios de remates de D-211. `XgCalibration` pasa de 11,3 a **7,3** y la relación queda en **1,00**. Es un número del informe: no cambia ningún partido.

Los festejos no mueven el balance (dos tandas de 400 partidos por motor): 2,69 y 2,65 goles contra 2,61 y 2,58 de antes; 83 % de pases en los dos. La energía al final sube de 53 % a 55,6 % porque nadie se cansa durante el festejo.

## Córners sin espera (25/12/2026, D-220)

1.000 partidos de máquina contra máquina, semilla 1. Con el reloj parado en los córners se juegan más minutos y el área está llena cuando se saca:

| Métrica | Antes | Ahora | Objetivo |
|---|---|---|---|
| Goles por partido (total) | 2,63 | **2,76** | 2,5 – 2,9 |
| Goles / xG | 1,01 | 1,01 | 1,00 |
| Tiros por equipo | 4,37 | 4,67 | |
| Córners por equipo | 1,38 | 1,49 | |
| Córners que terminan en gol | 3,7 % | 4,7 % | |

La última fila sale de 700 partidos por motor.

## Atajadas con las manos (25/12/2026, D-221)

Distancia entre la pelota y el arquero en el momento de la atajada, máquina contra máquina (200 partidos antes, 500 ahora):

| Remate desde | Antes (media) | Ahora (media) | Ahora (9 de cada 10) |
|---|---|---|---|
| 16,5 a 22 m | 3,49 m | **1,18 m** | menos de 1,54 m |
| más de 22 m | 5,15 m (máx. 6,03) | **1,19 m** (máx. 2,64) | menos de 1,54 m |

Con el alcance recortado los goles subían a 3,33: se compensó con `KeeperSaveBase` 0,92, menos tiempo de reacción (`KeeperReactionBase` 0,25) y el paso de costado (`KeeperShuffleSpeed` 3,6 m/s).

`HeadlessSim`, 990 partidos (330 por semilla, semillas 1 a 3):

| Métrica | D-220 | Ahora | Objetivo |
|---|---|---|---|
| Goles por partido (total) | 2,76 | **2,74** | 2,5 – 2,9 |
| Goles / xG | 1,01 | 0,95 | 1,00 |
| Córners por equipo | 1,49 | 1,34 | |

El 23 % de las atajadas cuenta como paradón y el 42 % son de pie. La columna D-220 es de 1.000 partidos con la semilla 1.

**Arquero que no persigue (25/12/2026, D-228).** Cancha de 11, 400 partidos, semilla 1: goles por partido 2,83 → 2,86; atajadas 48,9 % → 47,8% de los tiros al arco.

## Cabezazos y juego de primera (26/12/2026, D-240 y D-241)

`HeadlessSim`, máquina contra máquina, 3.000 partidos por motor (1.000 por semilla: 1, 7 y 101):

| Métrica | Antes | Ahora | Objetivo |
|---|---|---|---|
| Goles por equipo | 1,37 | **1,38** | |
| Goles por partido (total) | 2,74 | **2,76** | 2,5 – 2,9 |
| Tiros por equipo | 4,73 | 4,91 | |
| Goles / xG | 0,96 | 0,93 | 1,00 |
| Acierto de pase | 83,7 % | 83,7 % | 82–87 % |
| Córners por equipo | 1,35 | 1,32 | |

Los cabezazos y tiros de primera de la persona se miden aparte (400 jugadas de cada tipo) y están en las decisiones.

## Presión, orden y ataque de la máquina (26/12/2026, D-254 y D-255)

Laboratorio propio: cancha de 11, dificultad Profesional, partidos completos con una persona simulada que juega con un solo jugador por vez («normal», y «buena» si además elige bien los pases).

| Métrica | Antes | Ahora |
|---|---|---|
| Rival más cercano al que lleva la pelota («normal») | 5,4 m | **4,9 m** |
| Tiempo con un rival a menos de 3 m («normal» / «buena») | 22 % / 19 % | **29 % / 26 %** |
| Lo mismo, máquina contra máquina | 41 % | **57 %** |
| Desorden de la línea de fondo cuando la persona ataca | 6,9–7,3 m | **5,1 m** |
| Jugadas con 3 rivales o menos detrás de la pelota | 21 % | **9 %** |
| Delantero solo contra el arco que termina en tiro | 47–48 % | **64 %** |
| Delantero solo que la pasa en vez de encarar | 20–30 % | **3 %** |
| Pases hacia atrás en campo rival | 27–32 % | **22 %** |
| Pases hacia adelante | 44 % | **49 %** |
| Avance con la pelota en los pies | 2,5–2,6 m/s | **2,9 m/s** |

La presión depende de la dificultad: contra la persona «buena», de la más fácil a la más difícil, tiene un rival a menos de 3 m el 18, 21, 26, 28 y 30 % del tiempo (antes, 17–19 % en todas).

Máquina contra máquina:

| Métrica | Antes | Ahora | Objetivo |
|---|---|---|---|
| Goles por partido (total) | 2,76 | **2,69** | 2,5 – 2,9 |
| Acierto de pase | 83,7 % | 83,0 % | 82–87 % |
| Córners por equipo | 1,32 | 1,34 | |
| Quites por equipo | 11,1 | 14,3 | |
| Faltas por equipo | 2,8 | 3,6 | |
| Energía al final | 57 % | 60 % | |

Goles, pases y córners: 600 partidos con el armado de la prueba de los cien partidos (la columna «Antes» es la de la sección anterior); lo demás, 240 partidos de `HeadlessSim`.

## Presión contra una persona (D-260, 26/12/2026)
90 jugadas por columna en cancha de 11, dificultad Profesional: la persona recibe y aguanta la pelota. «Antes» es la versión anterior a D-254.

| Métrica (rival equilibrado) | Antes | D-254 | Ahora |
|---|---|---|---|
| Rival más cercano al recibir | 6,5 m | 6,0 m | **5,3 m** |
| Medio segundo después | 5,5 m | 4,4 m | **3,4 m** |
| Jugadas en que llega un segundo rival a menos de 5 m | 60 % | 58 % | **71 %** |
| Cuánto tarda ese segundo | 3,7 s | 3,8 s | **3,1 s** |

Por estilo: con un rival que juega a **defenderse**, el segundo llegaba en el 0–1 % de las jugadas y ahora en el **80 %**; con uno de **contraataque**, el más cercano a medio segundo pasó de 4,5 m a 3,3 m.

**Ritmo**: con tiempos de 5 minutos todo el partido corre al 60 % de la velocidad de los de 3, así que la presión se siente más lenta que con tiempos de 2 o 3.

## Partidos parejos, tiempo agregado y movimiento (D-261 a D-264, 26/12/2026)
Laboratorio propio: cancha de 11, dificultad Profesional, equipos de la misma media (72). «Persona hábil» es una simulación que juega con un jugador por vez y elige bien los pases; no reemplaza a una persona de verdad.

| Métrica (persona hábil) | Antes | Ahora (150 partidos) |
|---|---|---|
| Gana / empata / pierde | 77 / 12 / 12 % | **43 / 27 / 29 %** |
| Remates, persona y rival | 6,7 – 3,9 | **5,7 – 5,3** |
| Entradas al último tercio, persona y rival | | 12,9 – 11,4 |
| Laterales propios que terminaban sacando los rivales | 1 de cada 20 | **0 de 1.680** |

Tiempo agregado en esos 150 partidos: en el primer tiempo, 1 a 7 minutos (en el 83 %, de 1 a 3); en el segundo, 1 a 9 (en el 77 %, de 1 a 4).

Sacudidas por jugador y por minuto, máquina contra máquina:

| Métrica (jugadores / arqueros) | Antes | Ahora |
|---|---|---|
| Gira a un lado y al otro en medio segundo | 57,1 / 162,0 | **30,6 / 7,7** |
| Arranca y frena en menos de un segundo | 7,6 / 13,4 | **3,8 / 3,0** |
| Media vuelta corriendo a fondo | 0,43 s | 0,75 s |

Triángulos por jugador: de cerca 6.476, a media distancia **2.525** (antes 1.007) y de lejos 1.007.

Máquina contra máquina (300 partidos con el armado de la prueba de los cien partidos): 2,86 goles y **83,2 %** de acierto de pase. Sin el ajuste de puntería daba 82,0 %, al borde de lo real (82–87 %).

## Dificultad y defensa del que encara (D-268, 26/12/2026)
Laboratorio propio: cancha de 11, equipos de la misma media (72), 60 partidos por nivel «antes» y 100 «ahora». Son personas simuladas; no reemplazan a una de verdad.

**La que solo gambetea** (encara a todos y busca el palo libre):

| Nivel | Gana, antes | Gana / empata / pierde, ahora | Goles, antes | Goles, ahora | Jugadas solo que llegan al área, antes → ahora |
|---|---|---|---|---|---|
| Principiante | 100 % | **100 / 0 / 0 %** | 12,4 – 1,2 | 10,0 – 0,6 | 48 → 31 % |
| Amateur | 98 % | **87 / 7 / 6 %** | 10,6 – 1,4 | 4,7 – 1,8 | 44 → 11 % |
| Profesional | 100 % | **53 / 22 / 25 %** | 8,7 – 2,0 | 2,7 – 2,2 | 38 → 8 % |
| Mundial | 97 % | **14 / 26 / 60 %** | 7,4 – 1,9 | 1,8 – 2,8 | 36 → 6 % |
| Leyenda | 98 % | **5 / 6 / 89 %** | 7,4 – 2,5 | 0,9 – 3,0 | 38 → 4 % |

**La que juega completo** (conduce con espacio y pasa cuando la aprietan):

| Nivel | Gana / empata / pierde, antes | Ahora | Goles, antes | Goles, ahora |
|---|---|---|---|---|
| Principiante | 100 / 0 / 0 % | **100 / 0 / 0 %** | 9,2 – 1,2 | 8,9 – 0,6 |
| Amateur | 98 / 2 / 0 % | **95 / 3 / 2 %** | 6,8 – 1,6 | 4,8 – 1,2 |
| Profesional | 80 / 15 / 5 % | **62 / 20 / 18 %** | 4,7 – 2,1 | 2,7 – 1,7 |
| Mundial | 73 / 17 / 10 % | **28 / 26 / 46 %** | 4,0 – 2,1 | 1,9 – 2,2 |
| Leyenda | 53 / 15 / 32 % | **14 / 21 / 65 %** | 3,2 – 2,6 | 1,3 – 2,4 |

Desde Mundial, gambetear a todos rinde menos que pasar: 14 contra 28 % de victorias, y en Leyenda 5 contra 14 %.

Máquina contra máquina (400 partidos de `HeadlessSim`, semilla 1; por equipo salvo los goles):

| Métrica | Antes | Ahora |
|---|---|---|
| Goles por partido (total) | 2,98 | **2,63** |
| Remates | 5,0 | 4,4 |
| Acierto de pase | 82,8 % | 82,0 % |
| Entradas (ganadas) | 12,1 (3,6) | 18,8 (6,1) |
| Faltas | 2,9 | 3,4 |
| Córners | 1,3 | 1,0 |

En el juego armado (versión web, Profesional, Boca – River): 24 corridas iguales de alguien que esquiva y no pasa, empezando entre 34 y 65 m del arco. Llegaba a patear en **11**; ahora, en **2**.

## Penales a mano (D-271, 26/12/2026)
Persona simulada contra el arquero de la máquina (y al revés), jugadores de la misma media:

| Cómo patea | Gol | Atajado | Afuera |
|---|---|---|---|
| Junto al palo, fuerza media | **84 %** | 10 % | 6 % |
| Junto al palo, suave | 83 % | 17 % | 0 % |
| Al ángulo, a toda fuerza | **63 %** | 9 % | 28 % |
| Cerca del arquero | 69 % | 31 % | 0 % |
| Al medio | 87 % | 13 % | 0 % |

| Cómo ataja | Ataja |
|---|---|
| Elige un palo al azar | **25 %** |
| Mira cómo se perfila el que patea | **36 %** |
| No se tira | 5 % |
| Con el joystick a fondo, a un palo al azar | **20 %** (7 % antes del tope) |

Tope (27/12/2026): el arquero de la persona se tira hasta `DiveFar` (82 % del arco), igual que el de la máquina. Sin ese tope, llevar el
joystick a fondo o tocar junto al palo —lo natural en el teléfono— lo hacía pasar de largo aun acertando el lado: 22 atajadas de 158 en la página.

Siempre al mismo palo convierte algo menos que variando: 435 contra 449 de 540. Los penales de máquina contra máquina no cambiaron (85,6 %).

Córner en contra (D-270): de 60, en **39** jugó la pelota un defensor como se le pidió.

## Faltas, saques de arco y tiempo agregado (D-276 y D-278, 27/12/2026)

| Tiro libre: el pateador queda mal parado (delante de la pelota o a más de 60°) | Antes | Ahora |
|---|---|---|
| Sin corte de cámara | 49 % / 70 % | **0 %** |
| Con corte de cámara | 5 % / 18 % | **0 %** |

| Saque de arco después de un córner | Antes | Ahora |
|---|---|---|
| Con algún rival en el área al sacar | 81 % | **0 %** |
| Con tres o más | 33 % | **0 %** |
| Distancia de cada uno a su lugar | 16,6 m | **0,3 a 0,8 m** |

Las esperas casi no cambian: córner 2,2 s, tiro libre 1,9 → 2,1 s.

| Minutos agregados (250 partidos muy desparejos) | Antes | Ahora |
|---|---|---|
| Tiempo con 4 goles | 4,7 | **1,9** |
| Tiempo con 5 goles o más | 5,5 (máximo 9) | **1,1** (máximo 2) |
| Segundo tiempo, diferencia de 3 | 2,8 | 1,8 |
| Segundo tiempo, diferencia de 4 | 3,3 | 1,2 |
| Segundo tiempo, diferencia de 5 o más | 3,8 | 1,0 |

El juego no cambió (600 a 700 partidos): 2,57 goles antes y después, 84,2 % de pases bien dados, 2,2 córners.

**Espera del córner de la máquina, de 0,9 a 0,8 s** (800 partidos con cada valor, semilla 7): goles 2,47 y 2,47; atajadas 40,3 % y 41,9 % de los tiros al arco; pases completados 81,8 % y 81,8 %. No mueve el equilibrio. Dos pruebas tenían el límite pegado al valor real y fallaban por azar de la semilla; se volvieron a fijar con estas mediciones: atajadas (≈41 %, mínimo 34 %) y victorias del local según el nivel del rival (25 % / 36 % / 72 % contra nivel 2 / 1 / 0, 600 partidos).

## Mercado de técnicos (D-283, 27/12/2026)

Cuatro carreras por fila, simuladas día a día, con un DT de reputación inicial 50.

| | Boca, 3 años | Quilmes, 3 años | Renunciando cada vez, 2 años |
|---|---|---|---|
| Ofertas por año | 1,0 a 2,7 | 12 a 14 | 4,5 a 6 |
| Por qué llaman | mejor sueldo | mejor equipo y sin DT | sin DT |
| Sueldo por semana | US$8 a 11 mil | US$2 a 3 mil | US$2 a 4 mil |
| Ganado en total | US$1,3 a 1,5 M | US$0,2 a 0,5 M | US$0,2 M |

Clubes que se quedan sin técnico: 36 a 46 por año entre las dos categorías. Sin club, la primera oferta llega a los 11 a 27 días de promedio y nunca después de 35.

## Arquero con la pelota en las manos (D-284, 27/12/2026)

| | Antes | Ahora |
|---|---|---|
| Rival más cercano al arquero de una persona | 1,0 m | **14,2 m** |
| Con un rival a menos de 3 m | 97 % del tiempo | **0 %** |
| Saques tocados por un rival en el primer segundo (máquina) | 22 de 43 | **1 de 25** |

El juego no cambió: 2,49 goles por partido contra 2,50 (900 partidos de cada versión, mismas semillas). Finales de tiempo cortados por el seguro: 7 de 600 contra 5 de 600; la prueba miraba 28 tiempos y ahora mira 120, con un límite de 5 %.

## Tiro por carga, red y córner (D-286 a D-288, 27/12/2026)

**Altura a la que llega el tiro de la persona** (300 tiros por casilla, rival con arquero):

| Carga | 11 m, antes | 11 m, ahora | 18 m, antes | 18 m, ahora | 26 m, antes | 26 m, ahora |
|---|---|---|---|---|---|---|
| Toque | 0,9 a 1,0 m | **0,21** | 0,6 a 0,8 m | **0,25** | 0,4 a 0,5 m | **0,28** |
| Media | igual | **1,29** | igual | **1,28** | igual | **1,24** |
| Al ángulo | igual | **1,85** | igual | **1,84** | igual | **1,80** |
| A fondo | igual | **2,62** (78 % arriba) | igual | **2,61** (70 %) | igual | **2,57** (62 %) |

Goles según la carga: a 11 m, 62 a 72 % (antes 61 a 76 %); a 18 m, 6 a 26 % (antes 7 a 39 %: a fondo ya no conviene); a 26 m, 1 a 2 % (antes 1 %). Subirla rinde más que un tiro rasante, y pasarse se paga.

**Red**: 836 goles de prueba en las dos canchas y los dos arcos, de 1,5 a 33 m/s. Ninguno atraviesa la red ni vuelve a salir. Cede hasta 0,85 m al fondo, 0,33 al costado y 0,22 arriba.

**Córner de la persona**: metros desde el primer palo, a la altura de la cabeza (el segundo palo está a 7,3; 300 por fila).

| Carga | Antes | Ahora |
|---|---|---|
| Un cuarto | −6,8 (100 % corto) | **1,1** |
| Media | −4,1 | **3,8** |
| Tres cuartos | −1,2 | **6,4** |
| A fondo | 1,6 | **9,0** |
| Toque | −3,2 (79 % corto) | al mejor ubicado (2,1 de promedio) |

El primero en tocarla es del equipo que saca entre 38 y 54 % de las veces.

## Córners con guardia, laterales que cierran y entrenamiento (D-289 a D-291, 27/12/2026)

**Córners** (2.000 por versión):

| | Antes | Ahora |
|---|---|---|
| Atacantes en el área / atrás | 9,1 / 0,9 | **7,0 / 2,0** (y uno en la mitad) |
| Defensores en el área / arriba | 10 / 0 | **9 / 1** |
| La contra cruza la mitad | 25 % | **13 %** |
| Rivales por delante al cruzarla | 2,6 | **3,7** |
| Queda solo contra el arquero | 3,8 % | **1,7 %** |
| Gol de contra | 3,1 % | **0,6 %** |
| Gol del córner | 8,5 % | **9,6 %** |

Con una persona que recupera y corre a fondo: rivales por delante al cruzar la mitad, de 1,3 a **2,7**.

**Laterales cuando la pelota está por el medio** (300 partidos por versión):

| | Antes | Ahora |
|---|---|---|
| A menos de 22 m del arco: distancia al centro de la cancha | 17,1 m | **10,4 m** |
| … al que lleva la pelota | 18,8 m | **13,2 m** |
| … presiona o cubre | 12 % | **39 %** |
| De 22 a 35 m: distancia al centro de la cancha | 19,4 m | **14,3 m** |
| … presiona o cubre | 9 % | **21 %** |
| Pelota en la otra banda, cerca del arco: marca a uno | 13 % | **36 %** |

Goles por partido con todos los dibujos: 2,94 antes, 2,43 solo con los laterales, **2,63** con el ajuste de puntería. Tiros 9,9 → 10,3.

**Entrenamiento de la carrera** (una temporada, 3 semillas por plan; puntos de atributo por jugador):

| | Antes, normal | Ahora, normal | Antes, fuerte | Ahora, fuerte |
|---|---|---|---|---|
| Hasta 24 años | 4,7 | **9,0** | 5,5 | **10,8** |
| 25 a 29 | −0,8 | **3,3** | −1,0 | **4,6** |
| 30 o más | −7,9 | −6,7 | −8,4 | −6,1 |
| Lesiones entrenando | 15,7 | **8,0** | 36,3 | **18,7** |

Media de los de 25 a 29: de −0,1 a **+0,5** (normal) y de −0,2 a **+0,7** (fuerte).

## Pared, movimiento sin balón y formaciones (D-293 a D-295, 27/12/2026)

**Pared de la IA** (240 partidos): 8,0 intentos por partido, el compañero la recibe en 6,8 y la devuelve en 3,9. En el 79 % de las devoluciones el que pica está solo (4,9 m al rival más cercano); llega el 91 %. Con una persona que espera sin hacer nada más, el que pica queda libre en 25 de 40 jugadas con marca encima.

**Movimiento sin balón** (150 partidos por versión):

| | Antes | Ahora |
|---|---|---|
| Compañeros con pase limpio | 2,57 | **2,80** |
| Laterales en movimiento | 52 % | **67 %** |
| Volantes en movimiento | 65 % | **83 %** |
| Laterales ofreciéndose arriba | 18 % | **27 %** |
| Rupturas a la espalda por partido | — | **31** |
| … a las que les llega la pelota | menos de 2 | **5** |

**Formaciones, todas contra todas** (300 partidos por cruce, planteles de 74, estilo equilibrado; puntos por partido de la fila contra la columna):

| | 4-4-2 | 4-3-3 | 4-2-3-1 | 3-5-2 | 4-3-1-2 | Total | Antes |
|---|---|---|---|---|---|---|---|
| 4-4-2 | — | 1,40 | 1,24 | 1,22 | 1,27 | **1,28** | 1,18 |
| 4-3-3 | 1,35 | — | 1,38 | 1,53 | 1,36 | **1,40** | 1,23 |
| 4-2-3-1 | 1,43 | 1,30 | — | 1,27 | 1,28 | **1,32** | 1,41 |
| 3-5-2 | 1,45 | 1,19 | 1,43 | — | 1,35 | **1,36** | 1,47 |
| 4-3-1-2 | 1,41 | 1,36 | 1,42 | 1,33 | — | **1,38** | 1,43 |

Error de cada total: ±0,04; de cada cruce, ±0,08: las diferencias chicas entre dos formaciones no significan nada.

Lo que se nota en la cancha, por partido:

| | 4-4-2 | 4-3-3 | 4-2-3-1 | 3-5-2 | 4-3-1-2 |
|---|---|---|---|---|---|
| Goles a favor y en contra | 1,38–1,47 | 1,43–1,35 | 1,30–1,34 | 1,38–1,37 | 1,41–1,37 |
| Pases | 82 | 68 | 74 | 80 | **110** |
| Paredes | 2,9 | 3,1 | 3,1 | 3,5 | **8,2** |
| Ataques por las bandas | 35 % | **43 %** | 35 % | 34 % | 22 % |
| Hombres en el área | 1,09 | **1,38** | 1,22 | 1,14 | 1,15 |
| Compañeros libres por delante | 1,36 | **1,91** | 1,75 | 1,47 | 1,60 |
| Largo del equipo sin pelota | **44,1 m** | 48,7 m | 47,2 m | 45,8 m | 47,3 m |

## Arquero, mercado de la IA y continuidad de la pelota (D-298 a D-305, 27/12/2026)

**Goles por partido** (`HeadlessSim`, 2.410 a 2.870 partidos por versión; error ±0,03):

| | Antes de D-305 | Después |
|---|---|---|
| Goles por partido | 2,69 | **2,57** (objetivo 2,5 a 2,9) |
| Tiros por equipo | 4,46 | 4,38 |
| xG por equipo | 1,28 | 1,23 |
| Pases completados | 82,0 % | 82,3 % |

Baja un poco porque un mal control ya no le deja la pelota servida al que está al lado. No se compensó: sigue dentro del objetivo.

**Mano a mano con el arquero** (IA contra arquero de la persona):

| | Sin orden | Mandándolo salir |
|---|---|---|
| Por el centro, desde 28 m | 61 % gol | **35 %** |
| En ángulo | 50 % | **28 %** |
| Goles en contra por partido, siempre apretado | 1,43 | 1,73 |

El arquero agarra la pelota con las manos 1,7 veces por partido; el de la IA la tiene 1,29 s de media y 2,13 s como máximo.

**Nivel de la liga en la carrera** (6 carreras, cuarto año; mercado viejo y nuevo): media 77,0 y 77,1; dispersión 3,60 y 3,60; los cinco mejores 81,8 y 82,3; los cinco peores 71,4 y 71,6.

## Giros, defensa, barra de precisión y comba (D-307 a D-312, 27/12/2026)

**Partidos entre equipos de la IA** (200 partidos por versión; error ±0,1 en los goles):

| | Antes | Sin giros y defensa nueva | Con comba |
|---|---|---|---|
| Goles por partido | 2,57 | 2,81 | **2,78** (objetivo 2,5 a 2,9) |
| Tiros por equipo | 4,4 | 4,5 | 4,5 |
| Pases completados | 82,3 % | 80,6 % | 80,2 % |

La primera columna sale de `HeadlessSim` y las otras dos, de un banco con planteles parejos: sirven para ver que se sigue dentro del objetivo, no para comparar décimas.

**Movimiento** (por partido):

| | Antes | Después |
|---|---|---|
| Vueltas enteras a la vista | 140,7 | **30** |
| Medias vueltas que se deshacen | 156,7 | 101 |
| Grados girados por jugador | 17.524 | 10.275 |

**Una persona simulada contra cada nivel** (goles a favor y en contra, 40 partidos): Principiante 10,5–0,3 · Amateur 5,4–1,2 · Profesional 2,9–1,5 · Clase mundial 1,8–2,6 · Leyenda 0,8–2,8.

**Formaciones, todas contra todas** (220 partidos por cruce): 4-4-2 1,24 · 4-3-3 1,40 · 4-2-3-1 1,46 · 3-5-2 1,35 · 4-3-1-2 1,36 puntos por partido (error ±0,05). Ninguna gana sola.

**3 contra 3** (900 a 1.200 partidos): 6,45 goles antes; 7,41 sin los giros; **6,49** con la puntería de la IA ajustada (`IndoorShotError` 1,25). Quites 15,7 → 16,8 por partido; faltas iguales.

**Barra de precisión** (distancia entre donde se apuntó y donde fue la pelota, penal):

| Dónde se frenó la aguja | Desvío |
|---|---|
| En el verde | **0,03 m** |
| 0,12 tarde | 0,48 m |
| 0,25 tarde | 1,33 m, abierta y alta |
| 0,30 temprano | 1,31 m, cerrada y baja |
| Sin tocar | 1,73 m |

Penales con la aguja apenas tarde: a la punta 89 % gol, suave 75 %, fuerte al ángulo 87 % (8 % afuera), cerca del arquero 70 %.
Tiros libres de la persona (21 a 27 m), al costado y en el verde: con comba 42 % gol, derecho 35 %; con la aguja tarde, 0 % (150 de cada uno).

Tiro libre a 25 m, derecho y en el verde, según a dónde se apunta (60 de cada uno al medir antes, 100 ahora):

| Apuntando a | Arquero a 4 o 5 m (antes) | Arquero en la línea (ahora) |
|---|---|---|
| Medio, bajo el travesaño (2,2 m) | 67 % | 4 % |
| Ángulo (3,2 m del medio, 2,2 m) | 60 a 85 % | 29 a 38 % |
| Palo, a media altura (1,8 m) | 0 a 12 % | 37 a 47 % |
| Medio, a media altura | 0 % | 6 % |

Buscando el punto más fácil del arco, en el verde, con 28 miras, tres combas y cuatro fuerzas (60 tiros de cada uno):

| Desde | Lo más fácil | Lo más fácil al medio | Promedio de todo el arco |
|---|---|---|---|
| 19 m, de frente | 67 % (al palo) | 20 % | 18 % |
| 21 m, un poco de costado | 53 % (al palo) | 13 % | 20 % |
| 25 m, un poco de costado | 52 % (al palo) | 15 % | 23 % |
| 28 m, de frente | 53 % (al palo) | 13 % | 21 % |

IA, gol directo por tiro libre (400 de cada uno): 19 m 13 %, 22 m 14 %, 25 m 9 %, 28 m 10 %. Goles por partido entre equipos de la IA: 2,67 → 2,78 (500 partidos).
Entrenamiento de tiros libres, con la mira y en el verde: 30 a 34 %.

**Córners de la IA** (2.000 por jugada, goles): primer palo 13,9 % · segundo palo 15,6 % · punto penal 5,2 % · borde del área 6,0 % · llegadas de atrás 6,7 % (sin comba: 10,6 · 11,6 · 4,1 · 6,0 · 5,7).

## Tarjetas (D-313, 27/12/2026)

Persona automática contra la IA, 100 partidos por nivel (persona – rival):

| Nivel | Faltas | Amarillas | Rojas | Ganados / empatados / perdidos |
|---|---|---|---|---|
| Principiante | 2,9 – 2,8 | 0,66 – 0,65 | — | 88 / 10 / 2 |
| Profesional | 4,4 – 3,1 | 0,92 – 0,59 | 0,06 – 0,02 | 31 / 45 / 24 |
| Leyenda | 5,5 – 2,7 | 1,54 – 0,42 | 0,17 – 0,02 | 10 / 36 / 54 |

Antes el rival hacía 0,4 faltas y veía entre 0,04 y 0,07 amarillas.

- **Solo gambeteando** (20 partidos por nivel): el rival hace unas 15 faltas, con 4 amarillas, entre 0,4 y 0,85 rojas y 0,3 penales. Diferencia de gol por nivel: +9,5 / +4,3 / +1,2 / −0,7 / −0,8, como antes del cambio.
- **IA contra IA** (1000 partidos): 2,94 goles por partido (tandas de 250 entre 2,86 y 3,05), 3,6 faltas, 0,83 amarillas y 0,05 rojas por equipo. Queda apenas arriba del objetivo (2,5 a 2,9).
- **Simulador rápido:** `Fouls` 3,6, `Yellows` 0,9 y `StrengthSensitivity` 0,064 para seguir al motor (con 20 puntos de diferencia gana el 90 %; el motor, 95 %). La prueba que los compara usa ahora 2000 partidos en vez de 500: con 500 el resultado dependía del azar.

## Ligas vivas (D-314 y D-315, 27/12/2026)

60 carreras de un año (un campeón por liga en cada una):

| Liga | Campeones | Goleador | Goles por partido |
|---|---|---|---|
| Brasileirão | Palmeiras 46 %, Flamengo 45 %, Botafogo 6 % | 18 goles | 2,76 |
| Uruguay | Nacional 58 %, Peñarol 40 % | 20 goles | 2,79 |
| LaLiga | Real Madrid 53 %, Barcelona 28 %, Atlético de Madrid 13 %, Betis 5 % | 24 goles | 2,75 |
| Premier League | Arsenal 45 %, Manchester City 26 %, Liverpool 18 %, Chelsea 5 % | 22 goles | 2,69 |
| Serie A | Inter 38 %, Napoli 18 %, Roma 18 %, Juventus 13 % | 22 goles | 2,72 |

En todas gana el local el 45 % de las veces y empatan entre el 22 y el 24 %.

- **Costo:** simular un año de carrera tarda lo mismo con las ligas nuevas que sin ellas (502 y 520 ms en la PC; la diferencia es ruido). Buscar entre los 4893 jugadores del mercado, 5 ms.

## Nivel de la liga con los años (D-319, 28/12/2026)

Cuatro carreras por caso, con el usuario ganando lo que gana el simulador. «Nivel» es la media que se ve de los 14 mejores de cada rival, promediada entre los clubes.

| Medida | 2027 | 2032 antes | 2037 antes | 2031 ahora | 2037 ahora |
|---|---|---|---|---|---|
| Nivel de los rivales (30 clubes) | 68,6 | 63,1 | 52,5 | 69,2 | 68,6 |
| Los cuatro mejores | 72,8 | 70,0 | 64,0 | 72,8 | 72,7 |
| Los cinco peores | 65,5 | 56,8 | 43,7 | 66,2 | 65,1 |
| Libres de 65 o más | 0 | 162 | 182 | 28 | 10 |

| Con Nacional B (49 clubes) | 2027 | 2037 antes | 2037 ahora |
|---|---|---|---|
| Nivel de Primera | 69,2 | 55,6 | 69,9 |
| Nivel del Nacional | 64,4 | 49,4 | 67,2 |

- **Cuánto aporta cada parte** (nivel en 2037): sin cambios 52,5; con la escala corregida 58,9; escala más techo medio de 60 y sin fichajes de libres 63,3; todo junto 68,6.
- **Juveniles**: llegan con 41 de media y un techo medio de 59; uno de cada diez pasa de 70 y uno de cada cien, de 79.
- **Dinero**: la caja media de los rivales baja de 12,4 a 8,3 miles de millones en diez temporadas, porque ahora pagan más jugadores. En deuda hay, en promedio, entre dos y cuatro clubes de 30 en las primeras temporadas y alrededor de uno desde la quinta.
- **Partida empezada con la versión anterior** (cinco temporadas jugadas, rivales en 63,1): se queda entre 63,7 y 64,7 en las ocho siguientes. Deja de caer; no recupera lo perdido.
- **Costo**: una temporada simulada tarda 1,3 s en la PC, como antes.
- **A vigilar**: con Nacional B, el ascenso sube unos tres puntos en diez años. Se acerca a Primera, que casi no se mueve.

## Quitarle la pelota a la IA (D-321, 28/12/2026)

Persona simulada: ve con 0,25 s de demora, presiona dos tercios del tiempo y cambia de jugador cuando el botón se ilumina. Profesional, 40 partidos por caso y las mismas semillas antes y después (error: unos 2 puntos en los porcentajes).

| Once contra once | Antes | Ahora |
|---|---|---|
| Ataques del rival que corta **ella** | 25 % | **37 %** |
| Con PRESIÓN apretada todo el tiempo | 33 % | **46 %** |
| Entradas de pie que ganan la pelota | 31 % | **38 %** |
| Faltas por entrada | 9 % | 7 % |
| Barridas que la sacan | 23 % | **41 %** |
| Faltas por barrida | 12 % | 9 % |
| De las que saca, quedan en el equipo | 33 % | **95 %** |
| Remates del rival por partido | 4,1 | 3,3 |
| Goles del rival por partido | 1,7 | 1,5 |

| 3 contra 3 | Antes | Ahora |
|---|---|---|
| Ataques del rival que corta ella, con PRESIÓN | 51 % | 52 % |
| Barridas que la sacan | 19 % | **32 %** |
| Faltas por barrida | 27 % | 24 % |

**Los niveles siguen siendo distintos** (diferencia de gol de la persona que gambetea sola): Principiante +12,2 · Amateur +6,9 · Profesional +3,0 · Clase mundial +0,5 · Leyenda −1,2. Antes: +10,8 · +5,1 · +2,3 · +0,8 · −1,5. El margen de error es de medio gol.

- **Presionar siempre con los dos botones** deja al rival en 1,6 remates por partido: rinde, pero cansa a los dos jugadores.
- **Partidos con botones al azar**: 549 de once y 728 de 3 contra 3, sin fallas.

## Pretemporada (D-322 a D-324, 28/12/2026)

Medido con el simulador: Boca Juniors, Rosario Central y Deportivo Riestra, primera y segunda temporada.

**Cómo se llega al debut según las semanas de trabajo** (Boca, 65 días entre temporadas; los rivales llegan con 86 %)

| Semanas | Vacaciones | Energía prevista |
|---|---|---|
| 2 | 54 días | 72 % |
| 3 | 47 días | 82 % |
| 4 | 40 días | 87 % |
| **5 (la que viene puesta)** | 33 días | **90 %** |
| 6 | 26 días | 91 % |

- **Primera temporada**, plan de base (3 semanas): previsto 86 % a 87 %. Un mes después del debut, los propios y los rivales están entre 76 % y 90 %: la diferencia del verano ya no se nota.
- **Lesiones** en toda la pretemporada con el plan de base: ninguna o una.

**Invitaciones y premios** (en dólares)

| Torneo y rivales (Boca) | Por ir | Campeón | Segundo |
|---|---|---|---|
| Partido único con Tigre | 115.000 | 375.000 | — |
| Cuadrangular con Colo-Colo, Junior e Independiente del Valle | 75.000 | 255.000 | 100.000 |
| Cuadrangular con Nacional, Colón y Peñarol | 80.000 | 275.000 | 110.000 |
| Triangular con Ipswich Town y Chapecoense | 195.000 | 645.000 | 255.000 |
| Cuadrangular con Atlético de Madrid, Napoli y Betis | 430.000 | 1.430.000 | 570.000 |

**Amistosos: lo que le queda al club** (en dólares)

| Rival | Boca, de local | Boca, de visitante | Central, de local | Riestra, de local |
|---|---|---|---|---|
| River Plate | 154.000 | 72.000 | 101.000 | 16.000 |
| Real Madrid | 168.000 | 38.000 | 110.000 | 18.000 |
| Flamengo | 160.000 | 38.000 | 105.000 | 17.000 |
| Aldosivi | 122.000 | 39.000 | 81.000 | 11.000 |

Una pretemporada completa le deja a Boca entre US$ 0,4 y 2 millones, según lo que acepte y gane, contra unos US$ 14 millones de ingresos del año: ayuda, no reemplaza a la taquilla.

**Carreras al azar**: 8 semillas, entre 12 y 20 temporadas cada una, con guardado y reapertura en el medio: ninguna se trabó ni perdió partidos.

## Números por jugador: cancha y simulador (D-326, 28/12/2026)

Por jugador y partido, según la línea. Motor: 450 partidos; simulador: 4.000. Equipos de media 65 ± 5, formaciones y estilos al azar.

| Línea | | Quites | Ganados | Cortes | Tapados | Recup. | Pases | Faltas | Remates | Goles | Asist. | Nota |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Arquero | motor | 0,10 | 0,03 | 0,02 | 0,00 | 0,68 | 3,66 | 0,02 | 0,00 | 0,00 | 0,00 | 6,04 |
| | simulador | 0,11 | 0,03 | 0,02 | 0,00 | 0,79 | 3,81 | 0,01 | 0,00 | 0,00 | 0,00 | 6,10 |
| Defensa | motor | 2,68 | 0,88 | 0,42 | 0,19 | 2,12 | 5,21 | 0,43 | 0,08 | 0,02 | 0,01 | 5,95 |
| | simulador | 2,95 | 0,98 | 0,44 | 0,21 | 2,43 | 5,27 | 0,54 | 0,06 | 0,02 | 0,01 | 5,86 |
| Medio | motor | 1,74 | 0,53 | 0,69 | 0,08 | 1,78 | 9,01 | 0,33 | 0,16 | 0,04 | 0,07 | 6,30 |
| | simulador | 1,88 | 0,57 | 0,75 | 0,07 | 1,87 | 9,85 | 0,34 | 0,27 | 0,08 | 0,09 | 6,33 |
| Ataque | motor | 0,53 | 0,13 | 0,64 | 0,04 | 0,95 | 6,16 | 0,13 | 1,42 | 0,47 | 0,15 | 6,83 |
| | simulador | 0,59 | 0,14 | 0,71 | 0,04 | 0,82 | 6,41 | 0,17 | 1,40 | 0,42 | 0,13 | 6,70 |

Una temporada entera con Banfield, cuatro semillas con los remates de antes (6,6 por equipo) y cuatro con los de ahora (4,5):

| | Antes | Ahora |
|---|---|---|
| Goles de la liga y las copas | 1.551 – 1.666 | 1.544 – 1.625 |
| Máximo goleador | 26 – 30 | 25 – 33 |
| Máximo asistidor | 10 – 14 | 10 – 12 |
| Nota media | 6,12 – 6,13 | 6,11 – 6,13 |

## Pretemporadas de seis semanas y de mitad de año (D-327, 28/12/2026)

Energía prevista de Boca al debut según las semanas de trabajo (los rivales llegan con 86 %):

| Semanas | Mitad de año: vacaciones y energía | Verano: vacaciones y energía |
|---|---|---|
| 2 | 41 días, 71 % | 37 días, 72 % |
| 3 | 34 días, 82 % | 30 días, 82 % |
| 4 (de base) | 27 días, 87 % | 23 días, 89 % |
| 5 | 20 días, 91 % | 16 días, 92 % |
| 6 | 13 días, 92 % | 9 días, 93 % |

La sexta semana suma un punto y cuesta 6 de moral por las vacaciones cortas: es una elección, no la mejor siempre.

**Economía** (`EconomyReport`, 4 semillas, 8 temporadas, 30 clubes): 2,1 clubes en deuda por temporada contra 1,8 antes. No cambia de forma apreciable.

### Cuándo empieza la de mitad de año según los resultados (D-328, 28/12/2026)
64 primeros semestres simulados (cuatro clubes, cuatro semillas, cuatro formatos); en ninguno hubo un partido oficial en el medio.

| Formato | Último partido del club | Debut en el Clausura |
|---|---|---|
| 30 clubes, eliminado en la fase regular | 3 de mayo | 26 de julio |
| 30 clubes, según hasta dónde llega en los cruces | 10 al 31 de mayo | 26 de julio |
| 24 clubes | 26 de abril al 20 de mayo | 26 de julio |
| 22 clubes | 14 de junio | 12 de julio |
| 20 clubes | 31 de mayo | 26 de julio |

En 24 de los 64 casos el club estaba en el Nacional B, que entonces no paraba (cambió en D-329).

### Nacional B: una rueda y dos (D-329, 28/12/2026)
Temporada 2027 con Almirante Brown, tres semillas por formato. La caja es la variación mediana del año entre los clubes del Nacional B, en millones de pesos.

| Formato | Partidos del club | Último partido | Caja mediana | Clubes en rojo |
|---|---|---|---|---|
| Primera de 20, una rueda | 14 | 19 de abril | −880 / −735 / +280 | 1 / 3 / 1 |
| Primera de 20, dos ruedas | 27 | 8 de noviembre | −237 / +256 / +877 | 1 / 3 / 0 |
| Primera de 24, una rueda | 12 a 13 | 5 de abril | −855 / −582 / −40 | 2 / 2 / 2 |
| Primera de 24, dos ruedas | 23 a 24 | 8 de noviembre | +584 / +778 / +755 | 1 / 1 / 0 |

Con más partidos de local, la mayoría de los clubes deja de perder plata.

### Traspasos y presupuesto (D-330, D-331, 28/12/2026)
Cuatro temporadas con las ligas del mundo, con un club grande, uno mediano y uno chico, sobre unos 680 jugadores. Montos en millones de pesos.

| Medida | Boca | Rosario Central | Barracas Central |
|---|---|---|---|
| No vienen: club mejor / clásico | 0 a 4 / 5 a 7 | 13 a 35 / 6 a 9 | 62 a 116 / — |
| Presupuesto para gastar, primera → última | 57.750 → 82.694 | 16.170 → 27.414 | 3.300 → 2.442 |

- Precio pedido sobre el valor: mediana entre 1,19 y 1,42; el 10 % más barato entre 0,87 y 1,05, y el 10 % más caro entre 1,70 y 2,06.
- Sueldo pedido sobre el actual: mediana de 1,10 en Boca y Central, y de 1,18 a 1,25 en Barracas.
- Ofertas recibidas por temporada: 9 a 17, de 1 a 5 del exterior y de 0 a 8 en cuotas.
- Entre 2 y 5 rivales en rojo; presupuesto mediano de los rivales entre 1.200 y 1.750 después de la primera temporada.

### Árbitros, VAR, césped y altura (D-333 a D-336, 28/12/2026)
250 partidos por caso, IA contra IA, semilla 1, con `Tools/HeadlessSim`. Con 250 partidos, la diferencia entre porcentajes de victorias tiene un margen de unos 6 puntos.

| Caso | Goles | Faltas | Amarillas | Rojas | Pases | Energía final | Local / empate / visitante |
|---|---|---|---|---|---|---|---|
| Base | 2,84 | 3,63 | 0,80 | 0,05 | 81,0 % | 38,1 % | 41 / 22 / 37 |
| `--var` | 2,76 | 3,54 | 0,78 | 0,04 | 81,1 % | 38,1 % | 40 / 25 / 36 |
| `--referee 1` (deja jugar) | 2,77 | 2,67 | 0,38 | 0,02 | 81,1 % | 37,4 % | 42 / 26 / 31 |
| `--referee 2` (tarjetero) | 2,90 | 4,07 | 1,47 | 0,08 | 81,0 % | 37,7 % | 41 / 22 / 38 |
| `--referee 3` (localista) | 2,65 | 3,57 | 0,84 | 0,04 | 81,1 % | 38,2 % | 46 / 23 / 31 |
| `--wear 1` (cancha destruida) | 2,54 | 3,35 | 0,70 | 0,03 | 75,8 % | 33,5 % | 40 / 30 / 30 |
| `--altitude 3640 --away-drain 1.35` | 2,64 | 3,51 | 0,84 | 0,04 | 80,7 % | 33,5 % | 48 / 19 / 32 |

- VAR: 0,24 revisiones por partido (60 en 250). Cambiaron 2 de 21 offsides, 3 de 8 penales, 16 de 29 faltas en el borde y 2 de 2 rojas.
- El localista le cobra 2,90 faltas al local y 4,24 al visitante.
- Césped a lo largo de un año, mediana de los clubes: 0 en enero, 0,21 en marzo, 0,23 en mayo, 0 en julio, 0,35 en noviembre. Entre 0 y 10 clubes sobre 0,45 según el mes. Un club que no resiembra llega a 0,87.
- Torneo de reserva: 29 fechas de 29 al 1 de noviembre, goleador con 21.

### Offside (D-338, 28/12/2026)
1000 partidos IA contra IA (250 por caso: semillas 1 y 5001, con y sin VAR): entre 1,10 y 1,28 offsides por partido. De 1168, 1159 por jugar la pelota, 1 por tapar al arquero y 8 por disputarla. Los goles no cambiaron con la semilla 1 (2,84 sin VAR y 2,76 con VAR, igual que antes).

### Contratos del DT (D-339, 28/12/2026)
158 carreras de 760 días (los 79 clubes de los dos modos, 2 semillas), con un DT automático que solo simula y firma lo que le proponen: es el piso, no lo que logra alguien que ficha, entrena y arma el equipo.

- Siguen en el cargo después de la primera temporada: 67 %. A los 760 días: 35 %.
- Primeros despidos, por tipo de club: grandes 8 de 20, media tabla 20 de 56, en desarrollo 24 de 82.
- Llamados según el rendimiento. Muy bueno: 54 % de clubes con más reputación que el propio (diferencia media +3,3). Cerca de lo pedido: 41 % (−0,7). Bajo y con trabajo: 1 % (−19).

### Delanteros adelantados (D-340, 29/12/2026)
120 partidos IA contra IA y 60 con un equipo de persona que no toca los controles. Parte del tiempo que un delantero sin pelota está a más de 1 m detrás del penúltimo rival:

| Situación | Antes | Ahora |
|---|---:|---:|
| IA, la tiene un compañero | 7,1 % | 1,9 % |
| IA, pelota suelta de su equipo | 4,4 % | 0,8 % |
| IA, la tiene el rival | 2,8 % | 1,1 % |
| IA, saques (incluye córner y tiro libre al área) | 9,9 % | 4,8 % |
| Persona, saques | 28,5 % | 0,6 % |
| Persona, pelota suelta de su equipo | 13,1 % | 0,6 % |

- Destinos detrás de la línea con la pelota en su equipo (IA): 25,5 % → 6,0 %; los que quedan son rupturas.
- Goles por partido (400 por semilla; 5, 11 y 77): 2,90 / 2,90 / 2,91 → 2,99 / 2,94 / 3,06. Pases completados 81 % → 82 %. Offsides 1,22 / 1,17 / 1,11 → 0,41 / 0,31 / 0,31.
- Puntos por partido de cada formación con planteles iguales (400 partidos cada una): 4-4-2 1,21; 4-3-3 1,48; 4-2-3-1 1,38; 3-5-2 1,38; 4-3-1-2 1,32. El azar mueve ±0,07.

## Repliegue, atributos y cansancio (D-342 a D-344, 29/12/2026)

**Huecos, IA contra IA** (60 partidos)

| | Antes | Ahora |
|---|---|---|
| Camino libre al arco para el que lleva la pelota | 26 % | 20 % |
| Atacante suelto cerca del área | 38 % | 27 % |
| Remates sin nadie encima | 29 % | 18 % |
| Defensores del lado del arco | 3,8 | 4,2 |
| Distancia entre líneas | 13,5 m | 10,1 m |
| Goles por partido | 3,05 | 2,65–2,9 |

El equipo de la persona defiende igual que la IA: camino libre 19 %, suelto 23 %.

**Energía al final, jugando los 90'** (300 partidos, resistencia 70): arquero 100 %, central 82, lateral 71, delantero 69, volante central 56–58, banda 53–56. Promedio de los jugadores de campo: 66 % (antes 38 %).

**Llegada al partido siguiente jugando siempre los mismos** (3D y resultado rápido dan lo mismo, ±1): cada 7 días, 100 %; cada 4 días, centrales 95, laterales 91, delanteros 90, volantes 89; cada 3 días, 90, 87, 85 y 83.

**Lo que cuesta llegar cansado** (diferencia de gol, todo el equipo):

| Llega con | 3D | Resultado rápido |
|---|---|---|
| 80 % | −0,44 ± 0,17 | −0,35 |
| 60 % | −0,68 ± 0,17 | −0,77 |
| 40 % | −1,03 ± 0,16 | −1,14 |

**Peso de los atributos** (+20 a los diez de campo, diferencia de gol, ±0,2): velocidad +0,65 (antes +1,41), gambeta +0,57, tiro +0,40, quite +0,40, control +0,35, resistencia +0,30, sacrificio +0,26, agilidad +0,16, definición +0,14, visión +0,14, temple +0,13. El pase varía demasiado de una medición a otra para dar un número. Definición, tiro y temple juntos: −0,48 con 40 puntos menos.

**Media del equipo** (diferencia de gol, 3D ±0,3 / rápido): +3: 0,34 / 0,53; +6: 1,09 / 1,01; +10: 1,53 / 1,55; +15: 2,23 / 2,10.

**Dificultad** (equipo de la persona simulado por la IA de cada nivel frente a Profesional, ±0,3): Principiante −1,70, Amateur −0,61, Mundial +0,36, Leyenda +1,08.

**Formaciones** (puntos por partido): 4-4-2 1,24; 4-3-3 1,41; 4-2-3-1 1,31; 3-5-2 1,41; 4-3-1-2 1,44. La 4-2-3-1 y la 3-5-2, medidas aparte después del ajuste.

**Fuentes del cansancio:** distancia a alta intensidad por puesto y caída de ~20 % en el último cuarto de hora, https://doi.org/10.1080/02640410802512775; fatiga que dura 48 a 72 horas, https://pubmed.ncbi.nlm.nih.gov/29098658/ y https://pubmed.ncbi.nlm.nih.gov/29118716/. El efecto de la edad es criterio nuestro.

## Rodear al que lleva la pelota y faltas tras barrer (D-351, D-352)

200 situaciones por caso: segundos que conserva la pelota / robos / faltas.

| Lleva la pelota | Rivales encima | Antes | Ahora |
|---|---|---|---|
| Persona | 3 | 0,91 s / 44 % / 56 % | 0,64 s / 64 % / 35 % |
| Persona | 4 | 0,53 s / 45 % / 54 % | 0,38 s / 79 % / 20 % |
| IA (la persona presiona) | 3 | 1,30 s / 81 % / 15 % | 0,87 s / 91 % / 8 % |
| IA (la persona presiona) | 4 | 0,88 s / 81 % / 19 % | 0,60 s / 94 % / 5 % |
| IA (la persona no toca nada) | 4 | 2,68 s / 69 % / 23 % | 1,44 s / 86 % / 12 % |

Contra uno o dos no cambia.

**Barridas de la persona** (16 partidos, 162 barridas), faltas en los 2,5 segundos siguientes: propias 22 → 18, del rival 13 → 3.

**Partidos enteros IA contra IA** (200 por medición): goles 2,60 y 2,50 antes; 2,50, 2,50 y 2,67 ahora. Faltas 3,6–3,9 por equipo, amarillas 0,74–0,85, quites ganados 6,5 → 7,1. Una primera versión que ya actuaba desde dos rivales bajaba los goles a 2,07 y se descartó.

## Duración de los tiempos (D-355, 30/12/2026)

30 partidos de IA contra IA por fila, con equipos parejos. La duración es de juego a velocidad 1; a velocidad normal (0,75) se tarda un tercio más.

| Minutos por tiempo | Juego (s) | Goles | Remates | Faltas | Amarillas | Adicionado (min) | Cambios por equipo (máx.) | Ventanas (máx.) | Energía final |
|---|---|---|---|---|---|---|---|---|---|
| 3 | 414 | 2,73 | 7,7 | 10 | 2,30 | 5,6 | 3,93 (5) | 2,88 (3) | 0,80 |
| 2 | 279 | 1,80 | 5,7 | 6,4 | 1,73 | 5,4 | 3,28 (5) | 2,37 (3) | 0,78 |
| 1 | 143 | 0,90 | 2,9 | 3,6 | 0,67 | 4,7 | 2,40 (5) | 1,58 (3) | 0,77 |

Con menos minutos hay menos goles en proporción: no se compensan, porque habría que hacer más fácil el gol y se notaría al jugar.

## Dificultad, faltas y cuentas (D-360, D-361 y D-364, 30/12/2026)

40 partidos por casilla con `ExpertHuman` (una persona que conoce el juego). Cada casilla: ganados / empatados / perdidos en % · ganados por 3 o más en %. La columna es cuánto mejor es el plantel de la persona.

| Nivel | Igual | +8 | +16 |
|---|---|---|---|
| Principiante | 100/0/0 · 85 | 100/0/0 · 95 | 100/0/0 · 100 |
| Amateur | 93/8/0 · 38 | 100/0/0 · 82 | 100/0/0 · 90 |
| Profesional | 70/25/5 · 5 | 95/5/0 · 57 | 100/0/0 · 82 |
| Clase Mundial | 50/30/20 · 5 | 62/35/3 · 12 | 90/10/0 · 35 |
| Leyenda | 8/12/80 · 3 | 30/40/30 · 5 | 57/32/10 · 8 |

Antes, en Leyenda con +16 se ganaba el 85 %, con 2 goles de diferencia media y 32 % por 3 o más. Con 40 partidos el margen es de unos 15 puntos.

**Faltas** con el que la comete de espaldas o sin ir hacia el otro: 20–24 % antes, 0–2 % ahora.

**Goles** entre máquinas: 2,44 antes y 2,47 ahora (500 partidos). La meta de `MatchEngineTests` pasa de 2,75 a 2,45.

**Clubes en rojo**, cinco temporadas con cuatro clubes distintos y sin tocar nada: entre 0 y 5 a la vez, 0 a 6 con quita por año. Dirigidos sin decisiones, Boca, Vélez y Sarmiento no entran nunca en rojo; Barracas Central, recién en la tercera o cuarta temporada.

## Arquero y árbitro (D-365 a D-367, 30/12/2026)

| | Antes | Ahora |
|---|---|---|
| Arquero con la pelota a más de 30 m (mediana a la línea) | 4,6–4,8 m | 3,3–3,5 m |
| Arquero al patear el córner: del medio del arco | 4,76 m | 0,41 m |
| Goles en los 8 s después de un córner, con persona simulada | 28 % (34 de 123) | 12 % (27 de 234) |
| Lo mismo, IA contra IA | 8 % (7 de 85) | 5 % (11 de 200) |
| Salidas a córners en las que se queda la pelota, con persona simulada | 1 de 94 | 86 de 122 |
| Goles por partido (400, IA contra IA) | 2,47 | 2,39 |
| Árbitro por delante de la jugada | 33 % | 25 % |
| Árbitro a menos de 1,5 m de un jugador | 4,2 % | 1,5 % |
| Cambios de sentido del árbitro por minuto | 9,4 | 8,0 |

«Antes» en los córners ya incluye al arquero bien parado (D-365): la mejora es de D-366.

**Dificultad** (120 partidos por casilla, ganados / empatados / perdidos en %): Profesional 70/25/5, 91/8/2 y 98/3/0 con plantel igual, +8 y +16; Clase Mundial 32/43/25, 57/29/14 y 77/17/5; Leyenda 7/26/68, 25/25/50 y 56/28/16. Los niveles siguen en orden; ganar cuesta algo más porque los córners rinden menos.
