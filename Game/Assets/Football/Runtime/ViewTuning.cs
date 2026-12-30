using System;
using UnityEngine;

namespace Football.Game
{
    /// <summary>Ajustes de la cámara del partido (se leen de <c>Resources/view_tuning.json</c>).</summary>
    [Serializable]
    public sealed class CameraTuning
    {
        /// <summary>Altura de la cámara de transmisión (m).</summary>
        public float Height = 11.5f;
        /// <summary>Distancia horizontal de la cámara al centro del campo (m).</summary>
        public float Distance = 29f;
        /// <summary>Campo de visión vertical (grados).</summary>
        public float Fov = 40f;
        /// <summary>Cuánto sigue al balón a lo largo (0 nada, 1 del todo).</summary>
        public float FollowX = 0.8f;
        /// <summary>Cuánto sigue al balón a lo ancho (alto: se ven las dos líneas laterales).</summary>
        public float FollowZ = 0.85f;
        /// <summary>Rapidez con la que la cámara alcanza su objetivo (1/s).</summary>
        public float FollowSpeed = 3f;
        /// <summary>Distancia al fondo donde la cámara deja de avanzar (m, cancha grande).</summary>
        public float EdgeMargin = 18.5f;
        /// <summary>Césped que se ve siempre más allá de la línea de banda de este lado (m).</summary>
        public float TouchlineMargin = 3.5f;
        /// <summary>Césped que se ve siempre más allá de la línea de fondo con la pelota cerca (m).</summary>
        public float CornerMargin = 2.5f;
        /// <summary>Cuánto por delante de la pelota, hacia el fondo, tiene que verse (m).</summary>
        public float BallMargin = 9f;
        /// <summary>Ese margen se mide un poco más cerca de la cámara que la pelota (m), donde está el córner de este lado.</summary>
        public float CornerRowLead = 10f;
        /// <summary>Alejamiento con el balón largo o en el medio (× distancia).</summary>
        public float ZoomOut = 1.15f;
        /// <summary>Acercamiento en el último tercio (× distancia).</summary>
        public float ZoomIn = 0.88f;
        /// <summary>Velocidad del balón a partir de la cual se considera balón largo (m/s).</summary>
        public float ZoomLongBallSpeed = 15f;
        /// <summary>Rapidez del cambio de zoom (1/s).</summary>
        public float ZoomSpeed = 1.5f;
        /// <summary>Segundos que la cámara se adelanta hacia donde corre el poseedor.</summary>
        public float LookAheadSeconds = 0.7f;
        /// <summary>Adelanto máximo (m).</summary>
        public float LookAheadMax = 6f;
        /// <summary>Zoom en los saques (× distancia).</summary>
        public float SetPieceZoom = 1.25f;
        /// <summary>Adelanto de la cámara en los saques (m).</summary>
        public float SetPieceLookAhead = 12f;
        /// <summary>Zoom al enfocar a un jugador (festejo).</summary>
        public float FocusZoom = 0.55f;
        /// <summary>Rapidez del paso suave de un modo de cámara a otro (1/s).</summary>
        public float TransitionSpeed = 4f;
        /// <summary>Córner del fondo: la cámara se centra a esta distancia de la línea de fondo (m), así el área queda en el medio del cuadro.</summary>
        public float CornerViewDepth = 8f;
        /// <summary>Lo mismo en un córner de este lado (m): menos, para que los botones no tapen al que patea.</summary>
        public float CornerViewNearDepth = 3f;
        /// <summary>Córner en el arco del lado sin botones: metros hacia adentro, con el que patea del lado de enfrente.</summary>
        public float CornerViewClearDepth = 14f;
        /// <summary>Lo mismo, con el que patea del lado de la cámara.</summary>
        public float CornerViewClearNearDepth = 9f;
        /// <summary>Remate en viaje, con el arco del lado de los botones: a cuántos metros del fondo mira la cámara, para que no tapen al arquero.</summary>
        public float ShotViewDepth = 7f;
        /// <summary>Lo mismo, con el arco del lado libre de botones.</summary>
        public float ShotViewClearDepth = 16f;
        /// <summary>Rapidez con la que la cámara se corre hacia el arco (1/s).</summary>
        public float ShotViewSpeed = 5.5f;
        /// <summary>Velocidad de la pelota (m/s) desde la que un envío al arco cuenta como remate para la cámara.</summary>
        public float ShotViewMinSpeed = 13f;
        /// <summary>…si le faltan menos de estos segundos para llegar al fondo.</summary>
        public float ShotViewSeconds = 1.8f;
        /// <summary>…y pasa a menos de estos metros por afuera de un palo.</summary>
        public float ShotViewWide = 3f;
        /// <summary>Segundos que la cámara se queda mirando el arco después.</summary>
        public float ShotViewHold = 1.1f;
        /// <summary>Centro al área: metros al arco de la caída hasta los que la cámara encuadra el área en vez de seguir a la pelota.</summary>
        public float CrossViewRange = 24f;
        /// <summary>Centro al área: cuánto se aleja la cámara.</summary>
        public float CrossViewZoom = 1.2f;
        /// <summary>Centro al área: cuánto mira hacia la caída y no hacia la pelota (0 a 1), a lo ancho.</summary>
        public float CrossViewDrop = 0.75f;
        /// <summary>Centro al área: segundos que se queda ahí después del cabezazo.</summary>
        public float CrossViewHold = 0.7f;
        /// <summary>Córner del fondo: cuánto se corre la cámara hacia ese lado (fracción de media cancha a lo ancho).</summary>
        public float CornerViewSide = 0.3f;
        /// <summary>Córner de este lado: césped que se ve por delante del que patea (m).</summary>
        public float CornerViewNear = 5f;
        /// <summary>Córner: zoom (× distancia) para que entren el que patea y el área.</summary>
        public float CornerViewZoom = 1.2f;
        /// <summary>Tiro libre al área: qué parte de lo que está corrida la pelota hacia una banda se corre la cámara.</summary>
        public float FreeKickViewSide = 0.45f;
        /// <summary>Tiro libre al área: cuánto se aleja la cámara para que entren la pelota y los que esperan adentro.</summary>
        public float FreeKickViewZoom = 1.3f;
        /// <summary>Fundido desde negro después de un corte de escena, como el del córner (s).</summary>
        public float CutFadeSeconds = 0.3f;
        /// <summary>Táctica panorámica: altura (m).</summary>
        public float TacticalHeight = 40f;
        /// <summary>Táctica panorámica: distancia horizontal (m).</summary>
        public float TacticalDistance = 20f;
        /// <summary>Lateral baja: altura (m).</summary>
        public float LowHeight = 5.5f;
        /// <summary>Lateral baja: distancia horizontal al balón (m).</summary>
        public float LowDistance = 17f;
        /// <summary>Profesional: altura detrás del jugador controlado (m).</summary>
        public float ProHeight = 4.2f;
        /// <summary>Profesional: distancia detrás del jugador controlado (m).</summary>
        public float ProBehind = 8.5f;
        /// <summary>Profesional: cuánto por delante del jugador mira (m).</summary>
        public float ProLookAhead = 9f;
        /// <summary>Profesional: rapidez con la que la cámara gira detrás del jugador (1/s).</summary>
        public float ProTurnSpeed = 2.2f;
        /// <summary>Repetición: altura de la cámara a ras del césped detrás del arco (m).</summary>
        public float GoalCamHeight = 0.35f;
        /// <summary>Repetición: distancia de esa cámara por detrás de la línea de gol (m).</summary>
        public float GoalCamBehind = 3.2f;
        /// <summary>Penal con una persona: metros detrás de la pelota.</summary>
        public float PenaltyBehind = 10f;
        /// <summary>Altura de esa cámara (m).</summary>
        public float PenaltyHeight = 2.4f;
        /// <summary>Cuánto se corre hacia el lado contrario a la carrera (m), para que el que patea no tape el arco.</summary>
        public float PenaltyAside = 0.9f;
        /// <summary>Altura a la que mira en el arco (m).</summary>
        public float PenaltyLook = 0f;
        /// <summary>Campo de visión (grados): más cerrado que en el juego, para que el arco se vea grande.</summary>
        public float PenaltyFov = 26f;
        /// <summary>Segundos que se queda después de resuelto, si la jugada sigue (rebote).</summary>
        public float PenaltyHold = 0.7f;
        /// <summary>Tamaño de la mira sin cargar (m).</summary>
        public float PenaltyReticle = 0.62f;
        /// <summary>Lo que crece la mira a toda fuerza (m): el tiro sale con más error.</summary>
        public float PenaltyReticleGrow = 0.7f;
        /// <summary>Tamaño de la mira al atajar (m): lo que cubre la estirada.</summary>
        public float PenaltySaveReticle = 1.5f;
        /// <summary>Tiro libre cerca del área: metros detrás de la pelota, sobre la línea al medio del arco.</summary>
        public float FreeKickBehind = 16.5f;
        /// <summary>Altura de esa cámara (m): por encima de la barrera.</summary>
        public float FreeKickHeight = 3.4f;
        /// <summary>Cuánto se corre hacia el lado contrario a la carrera (m).</summary>
        public float FreeKickAside = 1.3f;
        /// <summary>Altura a la que mira en el arco (m).</summary>
        public float FreeKickLook = -0.6f;
        /// <summary>Campo de visión (grados).</summary>
        public float FreeKickFov = 19f;
        /// <summary>Puntos con los que se dibuja el recorrido del tiro libre.</summary>
        public int FreeKickDots = 16;
        /// <summary>Tamaño de esos puntos a un metro de la cámara (m): crecen con la distancia para verse parejos.</summary>
        public float FreeKickDotSize = 0.005f;
        /// <summary>Cuánto más grande se dibuja la mira en el tiro libre: el arco está más lejos.</summary>
        public float FreeKickReticle = 1.5f;
        /// <summary>A cuántos metros de la pelota se dibuja: antes de la barrera, para que no la tape.</summary>
        public float FreeKickReticleAt = 7f;
    }

    /// <summary>Barra de precisión de los penales y los tiros libres (D-309).</summary>
    [Serializable]
    public sealed class PrecisionTuning
    {
        /// <summary>Cuánto adelanta la aguja (s): lo que tarda el toque en llegar al juego, para que frene donde se la ve.</summary>
        public float LeadSeconds = 0.05f;
    }

    /// <summary>La red de los arcos: cómo se dibuja y cómo se mueve (D-287). Lo que cede con la pelota lo decide el partido (<c>NetConfig</c>).</summary>
    [Serializable]
    public sealed class NetTuning
    {
        /// <summary>Lado de cada cuadro (m).</summary>
        public float Cell = 0.24f;
        /// <summary>Grosor del hilo (m).</summary>
        public float Thread = 0.035f;
        /// <summary>Grosor de la soga que une los paños (m).</summary>
        public float Border = 0.06f;
        /// <summary>A esta distancia de los palos y del travesaño la red ya se mueve libre (m).</summary>
        public float EdgeWidth = 0.3f;
        /// <summary>Radio de la punta que forma la pelota (m).</summary>
        public float TipRadius = 0.16f;
        /// <summary>Qué tan ancho es el bulto: a esta distancia de la punta se mueve la mitad (m).</summary>
        public float Spread = 0.75f;
        /// <summary>Fuerza con la que vuelve (1/s²).</summary>
        public float Spring = 150f;
        /// <summary>Freno del vaivén (1/s).</summary>
        public float Damping = 5f;
        /// <summary>Diferencia (m) con la que la pelota que vuelve sigue sosteniendo la red.</summary>
        public float Slack = 0.02f;
        /// <summary>Onda que sale del golpe: altura, como parte de lo que se estiró.</summary>
        public float WaveShare = 0.22f;
        /// <summary>Velocidad de la onda (rad/s).</summary>
        public float WaveSpeed = 22f;
        /// <summary>Largo de la onda (rad/m).</summary>
        public float WaveLength = 3.2f;
        /// <summary>Qué tan rápido se apaga (1/s).</summary>
        public float WaveDecay = 2.6f;
        /// <summary>Altura del temblor si la pelota da en un palo (m).</summary>
        public float TremblePush = 0.05f;
        /// <summary>Por debajo de esto se considera quieta (m).</summary>
        public float Still = 0.004f;
        /// <summary>Hasta dónde puede hundirla una pelota desde afuera (m).</summary>
        public float OutsideReach = 0.75f;
    }

    /// <summary>Ajustes de los controles táctiles (se leen de <c>Resources/view_tuning.json</c>).</summary>
    [Serializable]
    public sealed class ControlsTuning
    {
        /// <summary>Radio del joystick (unidades de la interfaz).</summary>
        public float JoystickRadius = 130f;
        /// <summary>Zonas muertas que ofrece Ajustes (fracción del radio); el ajuste elige una.</summary>
        public float[] DeadZones = { 0.06f, 0.12f, 0.2f };
        /// <summary>Segundos para cargar el tiro al máximo: hay tiempo de elegir la altura (D-286).</summary>
        public float ShootChargeSeconds = 1.2f;
        /// <summary>Segundos para llevar el córner o el tiro libre al área del primer palo al segundo (D-288).</summary>
        public float CrossAimSeconds = 1.1f;
        /// <summary>Segundos para cargar el pase al máximo.</summary>
        public float PassChargeSeconds = 0.7f;
        /// <summary>Un toque de pase más corto que esto es un pase automático (s).</summary>
        public float PassTapSeconds = 0.2f;
        /// <summary>Potencia mínima del tiro (fracción).</summary>
        public float ShootMinPower = 0.35f;
        /// <summary>Escala de los botones grandes.</summary>
        public float BigScale = 1.15f;
        /// <summary>Distancia del joystick fijo a los bordes (unidades).</summary>
        public float FixedJoystickMargin = 250f;
        /// <summary>Margen del botón de pausa (unidades).</summary>
        public float PauseMargin = 75f;
        /// <summary>Distancia del centro de cada botón al borde del costado: esquina (ESPRINT), costado (PASE), diagonal (FILTRADO) y arriba (TIRO).</summary>
        public float[] ButtonFromSide = { 200f, 505f, 440f, 215f };
        /// <summary>Distancia del centro de cada botón al borde de abajo, en el mismo orden.</summary>
        public float[] ButtonFromBottom = { 170f, 135f, 370f, 430f };
        /// <summary>Diámetro del botón de la esquina.</summary>
        public float MainButtonSize = 240f;
        /// <summary>Diámetro de los otros tres.</summary>
        public float ButtonSize = 184f;
        /// <summary>Cuánto se pasa la zona de toque del borde de cada botón (menos de la mitad de la separación entre botones).</summary>
        public float TouchMargin = 16f;
        /// <summary>Al cambiar entre ataque y defensa, segundos en que se ignora un toque nuevo: iba para el botón que estaba antes.</summary>
        public float SwapGuardSeconds = 0.2f;
        /// <summary>Segundos que siguen los botones de ataque después de que un rival desvía el balón sin quedárselo.</summary>
        public float LooseBallGraceSeconds = 0.5f;
    }

    /// <summary>La fiesta de los clásicos: papelitos, humo de colores, banderas y trapos.</summary>
    [Serializable]
    public sealed class DerbyTuning
    {
        /// <summary>Papelitos que ya están tirados en el césped, según la calidad gráfica.</summary>
        public int[] Litter = { 500, 1300, 1800, 2600 };
        /// <summary>Lado de un papelito tirado (m).</summary>
        public float LitterSize = 0.26f;
        /// <summary>Papelitos que caen al empezar cada tiempo y tras un gol del local, según la calidad gráfica.</summary>
        public int[] Papers = { 90, 300, 420, 700 };
        /// <summary>Lado de los que caen (m), segundos que llueven y desde qué altura (m).</summary>
        public float PaperSize = 0.3f, PaperSeconds = 16f, PaperHigh = 16f;
        /// <summary>A menos de esta distancia de la cámara no se dibujan: taparían la jugada (m).</summary>
        public float PaperClear = 9f;
        /// <summary>Columnas de humo en las tribunas, según la calidad gráfica.</summary>
        public int[] Plumes = { 3, 6, 8, 11 };
        /// <summary>Segundos que dura cada tanda de humo, segundos de descanso, intensidad (0 a 1) y tamaño respecto del humo de un gol.</summary>
        public float SmokeSeconds = 18f, SmokeRest = 3f, SmokeStrength = 1f, SmokeScale = 3f;
        /// <summary>Separación entre banderas y entre trapos respecto de un partido común (menor = más), y metros por cada trapo grande del muro.</summary>
        public float FlagGap = 0.5f, RagGap = 0.45f, WallRagEvery = 13f;
    }

    /// <summary>Festejos de gol: cámaras, hinchada y efectos (se leen de <c>Resources/view_tuning.json</c>).</summary>
    [Serializable]
    public sealed class CelebrationTuning
    {
        /// <summary>Segundos que sigue la cámara de juego después del gol, antes del primer corte.</summary>
        public float BroadcastSeconds = 0.9f;
        /// <summary>Goleador de cerca: distancia de la cámara (m).</summary>
        public float ScorerDistance = 6.2f;
        /// <summary>Goleador de cerca: altura de la cámara (m).</summary>
        public float ScorerHeight = 2.15f;
        /// <summary>Goleador de cerca: altura del punto al que mira (m).</summary>
        public float ScorerLookHeight = 1.3f;
        /// <summary>Cuánto se adelanta la cámara hacia la banda donde festeja, desde el eje largo de la cancha (grados).</summary>
        public float ScorerAngle = 64f;
        /// <summary>Lo mismo cuando se festeja hacia el medio (cancha cerrada y tanda de penales).</summary>
        public float InwardAngle = 24f;
        /// <summary>Rapidez con que la cámara cercana sigue al goleador (1/s).</summary>
        public float FollowSpeed = 10f;
        /// <summary>Abrazo: distancia de la cámara (m).</summary>
        public float HugDistance = 5.4f;
        /// <summary>Abrazo: altura de la cámara (m).</summary>
        public float HugHeight = 2.3f;
        /// <summary>Abrazo: altura del punto al que mira (m).</summary>
        public float HugLookHeight = 1.2f;
        /// <summary>Abrazo: grados por segundo que gira la cámara alrededor.</summary>
        public float HugOrbitDegrees = -9f;
        /// <summary>Segundo del festejo en que ese giro pasa por el ángulo del goleador.</summary>
        public float HugOrbitFrom = 4f;
        /// <summary>Gesto del goleador: distancia, altura de la cámara y altura a la que mira (m).</summary>
        public float GestureDistance = 4.3f, GestureHeight = 0.75f, GestureLookHeight = 1.3f;
        /// <summary>La cuna, con los compañeros en fila, y la palomita: distancia de la cámara, y altura a la que mira en la palomita (m).</summary>
        public float CradleDistance = 5.8f, DiveDistance = 5f, DiveLookHeight = 0.75f;
        /// <summary>Gesto del goleador: cuánto se aparta la cámara de su frente (grados) y cuánto vuelve por segundo.</summary>
        public float GestureAngle = 32f, GestureOrbit = 7f;
        /// <summary>Gesto del goleador: a menos de esto de la cámara no se dibuja a los demás, para que no lo tapen (m).</summary>
        public float GestureClear = 2.3f;
        /// <summary>Los cortes empiezan cuando el goleador terminó su gesto o, a más tardar, en esta parte del festejo.</summary>
        public float CutsAtShare = 0.62f;
        /// <summary>Hasta cuánto se pueden apurar los planos para que entre uno más (1 = nada).</summary>
        public float CutSqueeze = 0.72f;
        /// <summary>Abrazo final: segundos que se le guardan.</summary>
        public float HugSeconds = 1.3f;
        /// <summary>Banco: cuánto dura el plano (s).</summary>
        public float BenchSeconds = 1.6f;
        /// <summary>Banco: distancia, altura de la cámara y altura a la que mira (m).</summary>
        public float BenchDistance = 4.4f, BenchHeight = 1.7f, BenchLookHeight = 1.25f;
        /// <summary>Banco: cuánto se corre la cámara hacia el medio de la cancha (m) y a qué velocidad pasa por delante (m/s).</summary>
        public float BenchAside = 1.4f, BenchDrift = 0.5f;
        /// <summary>Otros compañeros: cuánto dura el plano (s).</summary>
        public float MatesSeconds = 1.2f;
        /// <summary>Otros compañeros: distancia, altura de la cámara y altura a la que mira (m).</summary>
        public float MatesDistance = 4.2f, MatesHeight = 1.5f, MatesLookHeight = 1.25f;
        /// <summary>Otros compañeros: ángulo de la cámara (grados) y cuánto gira por segundo.</summary>
        public float MatesAngle = 24f, MatesOrbit = 9f;
        /// <summary>Corte a la hinchada: cuánto dura (s).</summary>
        public float CrowdSeconds = 1.3f;
        /// <summary>Corte a la hinchada: metros desde la línea de fondo hacia adentro de la cancha.</summary>
        public float CrowdDistance = 4.5f;
        /// <summary>Corte a la hinchada: altura de la cámara (m).</summary>
        public float CrowdHeight = 2.7f;
        /// <summary>Corte a la hinchada: metros detrás de la línea de fondo a los que mira.</summary>
        public float CrowdDepth = 7f;
        /// <summary>Corte a la hinchada: altura a la que mira (m).</summary>
        public float CrowdLookHeight = 4.6f;
        /// <summary>Corte a la hinchada: acercamiento (m/s).</summary>
        public float CrowdPush = 0.9f;
        /// <summary>Temblor de la cámara con el grito de un gol del local (m).</summary>
        public float Shake = 0.12f;
        /// <summary>Cuánto baja por segundo el grito de la hinchada (0–1 por segundo).</summary>
        public float CheerDecay = 0.07f;
        /// <summary>Nivel en que la hinchada sigue saltando hasta que se saca del medio.</summary>
        public float CheerFloor = 0.45f;
        /// <summary>Avalancha: segundos que tarda en bajar la tribuna.</summary>
        public float SurgeSeconds = 1.1f;
        /// <summary>Avalancha: segundos hasta que empieza a volver a su lugar.</summary>
        public float SurgeHold = 4.2f;
        /// <summary>Avalancha: segundos que tarda en volver.</summary>
        public float SurgeReturn = 2.4f;
        /// <summary>Avalancha de las otras tribunas, comparada con la de la cabecera donde se festeja.</summary>
        public float SurgeOther = 0.35f;
        /// <summary>Destellos por segundo de los carteles LED con los colores del que convirtió.</summary>
        public float LedFlash = 2.5f;
        /// <summary>Segundos de humo, bengalas y destellos.</summary>
        public float EffectSeconds = 8f;
        /// <summary>Columnas de humo según la calidad gráfica (baja, media, alta, PC).</summary>
        public int[] SmokePlumes = { 1, 3, 4, 6 };
        /// <summary>Bengalas según la calidad gráfica.</summary>
        public int[] Flares = { 3, 6, 8, 12 };
        /// <summary>Destellos de cámaras a la vez según la calidad gráfica.</summary>
        public int[] CameraFlashes = { 4, 8, 12, 18 };
    }

    /// <summary>Los abrazos de los festejos (se lee de <c>Resources/view_tuning.json</c>): dónde apoya cada mano y a quién agarra cada brazo. Medidas del cuerpo de un jugador, en metros.</summary>
    [Serializable]
    public sealed class HugTuning
    {
        /// <summary>Superficie del cuerpo, desde el eje del tronco: la espalda y el pecho a la altura de los omóplatos, y el alto de los hombros.</summary>
        public float BackDepth = 0.105f, ChestDepth = 0.125f, ShoulderTop = 1.56f;
        /// <summary>Medio grosor de la mano: la muñeca queda a esto de la ropa.</summary>
        public float HandThickness = 0.032f;
        /// <summary>Altura de la mano que pasa por encima del hombro y de la que pasa por debajo del brazo.</summary>
        public float OverHeight = 1.45f, UnderHeight = 1.19f;
        /// <summary>De frente, qué parte de la distancia al costado del hombro conserva la mano y hasta dónde.</summary>
        public float SameSide = 0.45f, HandAside = 0.1f;
        /// <summary>De costado, cuánto pasa la mano al otro lado de la columna.</summary>
        public float FarSide = 0.05f;
        /// <summary>Si el brazo no llega, la mano descansa en el hombro: a esta distancia del cuello y a esta parte de la profundidad.</summary>
        public float ShoulderAside = 0.14f, TopDepth = 0.35f;
        /// <summary>El brazo pasa como mínimo a esto del cuello; el de abajo, a esto del medio (por afuera de las costillas), y va por abajo solo si el hombro ya está a esto del medio. Desde qué distancia al medio cuenta el lado en que está el hombro.</summary>
        public float NeckAside = 0.105f, RibsAside = 0.2f, RibsFrom = 0.16f, LaneFrom = 0.035f;
        /// <summary>A partir de qué ángulo (coseno) se abraza desde atrás.</summary>
        public float BehindFrom = 0.45f;
        /// <summary>Hasta qué parte de su largo se estira el brazo, y cuánto se estira el de arriba si le sobra.</summary>
        public float Stretch = 0.97f, Relaxed = 0.8f;
        /// <summary>Si sobra brazo, cuánto más sigue la mano por la espalda como mucho: de costado, hacia el otro hombro; de frente, hacia abajo. Y con qué fuerza manda bajar cuando están de frente.</summary>
        public float SlideAcross = 0.16f, SlideFall = 0.2f, SlideDown = 1.6f;
        /// <summary>Hacia dónde apunta el codo: cuánto cae el de abajo y cuánto se abre el de arriba.</summary>
        public float UnderDrop = 0.35f, OverAside = 1.4f;
        /// <summary>Lado a lado, cuánto va el codo de arriba por detrás de la espalda.</summary>
        public float OverBack = 0.9f;
        /// <summary>Qué parte del giro de la mano pone el antebrazo y cuánto gira la muñeca como mucho (grados).</summary>
        public float ForearmShare = 0.55f, WristTwist = 70f;
        /// <summary>Segundos que tarda un brazo en cerrarse o soltarse.</summary>
        public float ArmSeconds = 0.22f;
        /// <summary>A qué distancia del goleador queda cada uno y cuánto se arrima como mucho.</summary>
        public float HuddleGap = 0.42f, StepMax = 0.24f;
        /// <summary>Hasta qué distancia se agarra a alguien.</summary>
        public float HoldDistance = 1.05f;
        /// <summary>Hacia dónde busca cada brazo (adelante y al costado) y cuánto cuesta que el otro esté para otro lado.</summary>
        public float LookAhead = 0.82f, LookAside = 0.57f, AngleCost = 1.2f;
        /// <summary>Hasta cuánto más lejos conviene agarrar a otro con el segundo brazo (m) y cuánta ventaja tiene el que ya estaba agarrado.</summary>
        public float ShareCost = 0.2f, Loyalty = 0.88f;
    }

    /// <summary>El oscurecido de contacto bajo los pies (se lee de <c>Resources/view_tuning.json</c>). En metros del cuerpo de un jugador.</summary>
    [Serializable]
    public sealed class ShadeTuning
    {
        /// <summary>Cuánto oscurece en el centro (0 a 1).</summary>
        public float Strength = 0.5f;
        /// <summary>Ancho de la mancha con los pies juntos y cuánto crece con la persona en el piso.</summary>
        public float Size = 0.74f, LowSize = 0.6f;
        /// <summary>Fuerza de la sombra proyectada con sol, nublado, lluvia y de noche (los focos llegan de los cuatro lados).</summary>
        public float Sunny = 1f, Cloudy = 0.5f, Rain = 0.4f, Night = 0.65f;
        /// <summary>Altura del pie a la que ya no oscurece el piso, y altura de la cadera desde la que cuenta como agachada.</summary>
        public float Lift = 0.24f, LowHips = 0.72f;
        /// <summary>Altura a la que se dibuja, para no pelearse con el césped, y cuánto va hacia la punta de los pies.</summary>
        public float Height = 0.022f, Ahead = 0.05f;
    }

    /// <summary>Entrada de los equipos a la cancha (se lee de <c>Resources/view_tuning.json</c>): el guion lo arma <see cref="EntranceScript"/>.</summary>
    [Serializable]
    public sealed class EntranceTuning
    {
        /// <summary>Duración de cada toma (s): caras en la manga, espaldas en la manga, salida, popular, vista desde lo alto.</summary>
        public float FacesSeconds = 2.7f, BacksSeconds = 2.3f, OutSeconds = 4.6f, StandSeconds = 3.2f, SkySeconds = 2.9f;
        /// <summary>Duración (s): cada línea presentada (y lo más que pueden durar todas juntas), el sorteo, la arenga y la corrida a los puestos.</summary>
        public float LineSeconds = 1.4f, LinesMost = 11.5f, TossSeconds = 3.4f, HuddleSeconds = 3.4f, RunSeconds = 3f;
        /// <summary>Boca de la manga: metros afuera de la línea de banda. Largo de la manga (m).</summary>
        public float MouthOutside = 3.3f, TunnelLength = 16f;
        /// <summary>Las dos filas: distancia al medio, del primero a la boca, entre uno y otro, y cuánto se desparejan (m).</summary>
        public float FileOffset = 0.86f, FileFirst = 2.5f, FileGap = 0.95f, FileUneven = 0.035f;
        /// <summary>Árbitros al frente: distancia a la boca, separación a los lados y cuánto más atrás van los asistentes (m).</summary>
        public float OfficialFirst = 0.75f, OfficialGap = 0.8f, OfficialBehind = 0.45f;
        /// <summary>Paso con el que salen (m/s) y cuánto antes del corte a la cancha se ponen en marcha (s).</summary>
        public float WalkSpeed = 1.7f, WalkLead = 0.7f;
        /// <summary>Formados: metros hacia adentro de la banda, centro de cada equipo, entre jugadores, y lugar de los asistentes.</summary>
        public float RowInset = 10f, TeamCenter = 9f, RowGap = 1.35f, OfficialRowGap = 1.1f, OfficialRowBack = 0.35f;
        /// <summary>Velocidad máxima para llegar a formarse y para correr al puesto (m/s).</summary>
        public float JoinSpeed = 1.9f, RunSpeed = 5f;
        /// <summary>Presentación: distancia a un trío, altura de la cámara, altura a la que mira y respuesta (1/s).</summary>
        public float LineDistance = 6.6f, LineHeight = 1.5f, LineLook = 1.2f, LineResponse = 7f;
        /// <summary>Caras: profundidad en la manga al empezar y al terminar, altura, cuánto mira hacia abajo y hacia adentro, y vaivén (m).</summary>
        public float FacesFrom = 9.4f, FacesTo = 1.2f, FacesHeight = 1.66f, FacesDip = 0.16f, FacesAhead = 3f, FacesSway = 0.06f;
        /// <summary>Espaldas: metros detrás del último al empezar y al terminar, altura y altura a la que mira.</summary>
        public float BacksBehind = 3.4f, BacksBehindTo = 2.5f, BacksHeight = 1.95f, BacksLook = 1.5f;
        /// <summary>Salida: posición de la cámara respecto de la boca, al empezar y al terminar (m).</summary>
        public float OutSide = 2.7f, OutSideTo = 3.4f, OutHeight = 0.55f, OutHeightTo = 1.5f, OutDistance = 5.4f, OutDistanceTo = 9.4f;
        /// <summary>Salida: hacia dónde mira al empezar y al terminar (m).</summary>
        public float OutLook = 1.65f, OutLookTo = 1.75f, OutLookSide = 0.3f, OutLookAhead = 1.4f;
        /// <summary>Popular: posición de la cámara respecto de la línea de fondo, al empezar y al terminar (m).</summary>
        public float StandDistance = 4.2f, StandDistanceTo = 19f, StandHeight = 2.9f, StandHeightTo = 7f, StandAlong = 5f;
        /// <summary>Popular: profundidad y alturas a las que mira (m).</summary>
        public float StandDepth = 7f, StandLook = 4.4f, StandLookTo = 6.4f;
        /// <summary>Desde lo alto: posición de la cámara respecto de la boca, al empezar y al terminar (m).</summary>
        public Vector3 SkyFrom = new Vector3(13f, 7.5f, 21f), SkyTo = new Vector3(-7f, 12.5f, 34f);
        /// <summary>Desde lo alto: altura a la que mira y metros delante de la boca (m).</summary>
        public float SkyLook = 1.2f, SkyAhead = 4f;
        /// <summary>Sorteo: entre capitanes, lugar del árbitro y de los asistentes (m).</summary>
        public float TossGap = 1.08f, TossReferee = 0.85f, TossOfficialGap = 1.25f, TossOfficialBack = 0.35f;
        /// <summary>Sorteo: ángulo de la cámara al empezar y al terminar (grados), distancia, altura y altura a la que mira (m).</summary>
        public float TossAngle = -24f, TossAngleTo = 6f, TossDistance = 4.4f, TossDistanceTo = 3.5f, TossHeight = 1.5f, TossLook = 1.22f;
        /// <summary>Sorteo: cuánto dura el apretón de manos y segundos de la moneda en el aire; altura a la que sube (m).</summary>
        public float ShakeSeconds = 1.7f, CoinSeconds = 1.1f, CoinRise = 0.95f;
        /// <summary>Ronda: lugar en su mitad (parte del medio largo y metros a lo ancho) y radio (m).</summary>
        public float HuddleAlong = 0.3f, HuddleAcross = -4f, HuddleRadius = 0.98f;
        /// <summary>Ronda desde afuera: cuánto dura (s), ángulo y giro (grados), distancia, altura y altura a la que mira (m).</summary>
        public float HuddleOrbitSeconds = 1.7f, HuddleAngle = -30f, HuddleOrbit = 16f, HuddleDistance = 4.3f, HuddleHeight = 1.15f, HuddleLook = 1.15f;
        /// <summary>Ronda desde el medio: ángulo y giro (grados), cuánto se corre la cámara, altura, y hacia dónde mira (m).</summary>
        public float InsideAngle = 90f, InsideSpin = 14f, InsideOff = 0.25f, InsideHeight = 0.14f, InsideLean = 0.4f, InsideLook = 1.5f;
        /// <summary>Corrida a los puestos: de dónde baja la cámara respecto de la de juego (m).</summary>
        public Vector3 KickoffFrom = new Vector3(0f, 9f, -5f);
        /// <summary>Temblor de cámara al hombro (m) y sacudón con el grito de la salida (m).</summary>
        public float Handheld = 0.022f, Roar = 0.09f;
        /// <summary>Grito de la hinchada mientras los recibe (0–1) y mientras se forman.</summary>
        public float Welcome = 1f, Settled = 0.42f;
        /// <summary>Avalancha de la popular en el recibimiento (0–1).</summary>
        public float Surge = 0.55f;
        /// <summary>Humo: metros a cada lado de la boca y hacia atrás, y fuerza (0–1).</summary>
        public float SmokeSide = 5.2f, SmokeBack = 1.6f, SmokeStrength = 0.85f;
        /// <summary>Papelitos que caen a la vez según la calidad gráfica, y su tamaño (m).</summary>
        public int[] Papers = { 90, 300, 420, 700 };
        /// <summary>Tamaño de los papelitos (m).</summary>
        public float PaperSize = 0.12f;
        /// <summary>Volumen de la hinchada dentro de la manga (0–1).</summary>
        public float TunnelVolume = 0.32f;
        /// <summary>Parte de la distancia normal hasta la que un jugador se dibuja con todo el detalle.</summary>
        public float DetailShare = 0.5f;
        /// <summary>Diámetro de la pelota en las tomas de cerca (m): el reglamentario.</summary>
        public float BallSize = 0.22f;
        /// <summary>Tomas de las otras versiones, duración (s): desde el aire (y cuánto antes del corte asoman las filas), de costado, saludo entre equipos, a la carrera, frente a la popular, capitanes, botines y foto de cada equipo.</summary>
        public float DroneSeconds = 4.6f, DroneWalkLead = 1.9f, WalkSeconds = 3.6f, GreetSeconds = 4.4f, BurstSeconds = 4.2f, PopularSeconds = 4.4f, CaptainsSeconds = 2.8f, BootsSeconds = 3.6f, PhotoSeconds = 2.6f;
        /// <summary>Desde el aire: posición de la cámara respecto de la boca, al empezar y al terminar; altura y metros delante de la boca a los que mira (m).</summary>
        public Vector3 DroneFrom = new Vector3(30f, 31f, 62f), DroneTo = new Vector3(4.6f, 2.2f, 10.5f);
        /// <summary>Desde el aire: altura a la que mira al empezar y al terminar, y metros delante de la boca a los que empieza (m).</summary>
        public float DroneLookFrom = 9f, DroneLook = 1.35f, DroneAhead = 6f;
        /// <summary>De costado: distancia a las filas, altura, metros por delante del primero al empezar y al terminar, altura a la que mira y cuánto más atrás del primero.</summary>
        public float WalkSide = 5.4f, WalkHeight = 1.35f, WalkAhead = 1.4f, WalkAheadTo = -0.6f, WalkLook = 1.25f, WalkBack = 1.7f;
        /// <summary>Saludo: por dónde va el primero al empezar, paso (m/s), distancia entre las dos filas, desparejo y hasta dónde estiran la mano (m).</summary>
        public float GreetFrom = 8.6f, GreetSpeed = 0.9f, GreetGap = 0.92f, GreetUneven = 0.05f, GreetReach = 0.62f;
        /// <summary>Saludo: cámara por delante del primero, altura, corrida hacia la cancha, altura a la que mira y cuánto más atrás (m).</summary>
        public float GreetDistance = 3.1f, GreetHeight = 1.6f, GreetSide = 0.75f, GreetLook = 1.25f, GreetBehind = 2.5f;
        /// <summary>A la carrera: velocidad (m/s), metros del primero a la boca, entre uno y otro, separación al medio y cuánto se abren hacia la popular (1/m).</summary>
        public float BurstSpeed = 5.6f, BurstFirst = 1.6f, BurstGap = 1.45f, BurstLane = 0.45f, BurstBend = 0.022f;
        /// <summary>A la carrera: posición de la cámara respecto de la boca al empezar y al terminar, y cuánto los sigue con la mirada (m).</summary>
        public float BurstSide = 2.4f, BurstSideTo = 3.8f, BurstHeight = 0.6f, BurstHeightTo = 1.5f, BurstDistance = 5.6f, BurstDistanceTo = 10.5f, BurstLook = 2.6f;
        /// <summary>Frente a la popular: distancia a la línea de fondo, entre jugadores y cuánto se adelanta uno de cada dos (m).</summary>
        public float PopularFrom = 5.5f, PopularGap = 1.3f, PopularStagger = 0.35f;
        /// <summary>Frente a la popular: cámara detrás de los jugadores al empezar y al terminar, corrida a un lado, altura y altura a la que mira (m).</summary>
        public float PopularBehind = 4.6f, PopularBehindTo = 9.5f, PopularAlong = 3f, PopularHeight = 1.3f, PopularHeightTo = 2.6f, PopularLook = 2.6f, PopularLookTo = 5f;
        /// <summary>Capitanes: distancia de la cámara, altura, cuánto se desliza y hasta dónde mira a cada lado (m).</summary>
        public float CaptainsDistance = 1.5f, CaptainsHeight = 1.62f, CaptainsSlide = 0.35f, CaptainsLook = 0.7f;
        /// <summary>Botines: cámara a un lado, altura, distancia a la boca al empezar y al terminar, y altura a la que mira (m).</summary>
        public float BootsSide = 1.75f, BootsHeight = 0.2f, BootsDistance = 1.9f, BootsDistanceTo = 4.6f, BootsLook = 0.3f, BootsLookTo = 1.1f;
        /// <summary>Foto: entre los parados, entre los agachados, metros delante de la formación y de una hilera a la otra.</summary>
        public float PhotoGap = 0.56f, PhotoFrontGap = 0.74f, PhotoAhead = 2.4f, PhotoFront = 0.8f;
        /// <summary>Foto: distancia de la cámara al empezar y al terminar, altura y altura a la que mira (m).</summary>
        public float PhotoDistance = 4f, PhotoDistanceTo = 3.4f, PhotoHeight = 1.35f, PhotoLook = 0.98f;
        /// <summary>Segundos que se ve la ayuda para saltar la entrada.</summary>
        public float HintSeconds = 4f;
    }

    /// <summary>Fiesta de campeón en la cancha (se lee de <c>Resources/view_tuning.json</c>): el guion lo arma <see cref="ChampionScript"/>.</summary>
    [Serializable]
    public sealed class ChampionTuning
    {
        /// <summary>Lo que dura cada toma (s): el abrazo, la copa en el atril, la entrega, el DT con la copa, la vuelta olímpica de costado y de frente, la popular y la foto.</summary>
        public float EmbraceSeconds = 3.4f, CupSeconds = 2.9f, LiftSeconds = 4.8f, CoachSeconds = 3f, LapSeconds = 4.4f, LapFrontSeconds = 3f, StandSeconds = 3.8f, PhotoSeconds = 5f;
        /// <summary>El abrazo: desde dónde vienen corriendo (m), a qué velocidad (m/s) y radios de los que quedan adentro y afuera de la montonera (m).</summary>
        public float EmbraceFrom = 8.5f, EmbraceSpeed = 5.6f, EmbraceInner = 0.44f, EmbraceOuter = 1.02f, EmbraceUneven = 0.55f;
        /// <summary>El abrazo: cuántos quedan adentro y la cámara que lo rodea (m y grados).</summary>
        public int EmbraceInside = 4;
        /// <summary>Cámara del abrazo: distancia, altura, altura a la que mira, ángulo al empezar y al terminar.</summary>
        public float EmbraceDistance = 7.6f, EmbraceDistanceTo = 5.2f, EmbraceHeight = 1.15f, EmbraceLook = 1.2f, EmbraceAngle = -26f, EmbraceAngleTo = 14f;
        /// <summary>Podio: a qué distancia del medio (m), alto y fondo de cada escalón y medio ancho.</summary>
        public float PodiumAcross = 5f, StepHeight = 0.32f, StepDepth = 1.05f, PodiumHalf = 5.3f;
        /// <summary>Arco del podio: medio ancho, alto de la viga y tamaño del cartel (m).</summary>
        public float ArchHalf = 5.9f, ArchHeight = 4.75f, SignWidth = 6.4f, SignHeight = 1.15f;
        /// <summary>Separación entre los del podio (m) y cuántos van en el escalón de adelante, además del capitán.</summary>
        public float RowGap = 0.92f;
        /// <summary>Cuántos van adelante, además del capitán (parejo a los dos lados).</summary>
        public int FrontRow = 4;
        /// <summary>Atril de la copa: distancia por delante del podio, alto y a cuánto se para el capitán (m); paso al que llega (m/s) y cuándo la agarra y la alza al pecho (s).</summary>
        public float StandAhead = 2.7f, StandHeight = 0.92f, StandReach = 0.44f, CaptainWalk = 1.25f, GrabAt = 1.35f, GrabSeconds = 0.8f;
        /// <summary>Cámara de la copa en el atril: costado, distancia, altura al empezar y al terminar y altura a la que mira (m).</summary>
        public float CupSide = 1.1f, CupDistance = 3.3f, CupDistanceTo = 2.6f, CupHeight = 1.15f, CupLook = 1.38f;
        /// <summary>Cuándo se levanta la copa (s) y lo que tarda en subir.</summary>
        public float LiftAt = 1.45f, LiftRise = 0.32f;
        /// <summary>Cámara de la entrega: distancia, altura y altura a la que mira, antes y después de levantarla (m).</summary>
        public float LiftDistance = 7.4f, LiftDistanceTo = 10.8f, LiftHeight = 1.7f, LiftHeightTo = 2.3f, LiftLook = 1.75f, LiftLookTo = 2.15f;
        /// <summary>El DT con la copa: radio de la ronda, distancia del podio, y cámara (m y grados).</summary>
        public float CoachRadius = 1.5f, CoachAhead = 5.2f, CoachDistance = 5.6f, CoachHeight = 0.62f, CoachLook = 1.68f, CoachAngle = -20f, CoachAngleTo = 16f;
        /// <summary>Vuelta olímpica: distancia a la línea, desde dónde arranca (m), velocidad (m/s) y separación de los corredores (m).</summary>
        public float LapInset = 2.6f, LapFrom = 15f, LapSpeed = 4.1f, LapGap = 0.95f, LapSpread = 0.95f;
        /// <summary>Cámara de la vuelta de costado (m).</summary>
        public float LapDistance = 9.5f, LapHeight = 1.5f, LapLook = 1.75f, LapBack = 4.2f, LapAhead = 1.4f;
        /// <summary>Cámara de la vuelta de frente (m).</summary>
        public float FrontAhead = 5f, FrontSide = 1.7f, FrontHeight = 0.8f, FrontLook = 1.55f;
        /// <summary>De cara a la popular: distancia a la línea de fondo, a lo largo, separación y cámara (m).</summary>
        public float StandBefore = 1.2f, StandAlong = 13f, StandGap = 0.82f, StandDistance = 9.5f, StandDistanceTo = 7.6f, StandCameraHeight = 1.75f, StandLook = 2.9f;
        /// <summary>Foto: cámara (m).</summary>
        public float PhotoDistance = 9.6f, PhotoDistanceTo = 8.2f, PhotoHeight = 1.7f, PhotoLook = 1.62f;
        /// <summary>Temblor de la cámara al hombro y sacudón al levantar la copa (m).</summary>
        public float Handheld = 0.02f, Roar = 0.12f;
        /// <summary>Grito de la gente si el campeón es el local (0 a 1): de fondo y en la entrega y la popular; y avalancha.</summary>
        public float Cheer = 0.85f, Surge = 0.7f;
        /// <summary>Humo a los lados del podio: distancia al centro (m) e intensidad (0 a 1).</summary>
        public float SmokeSide = 7.2f, SmokeStrength = 0.9f;
        /// <summary>Papelitos que salen de los cañones, por calidad gráfica, y su tamaño (m).</summary>
        public int[] Papers = { 120, 360, 540, 800 };
        /// <summary>Tamaño de cada papelito (m) y lo que tarda el estallido de los cañones en llegar arriba (s).</summary>
        public float PaperSize = 0.13f, PaperBurst = 0.9f;
        /// <summary>Papelitos ya caídos en el césped, por calidad gráfica.</summary>
        public int[] Litter = { 60, 140, 220, 320 };
        /// <summary>Alto de la copa (m).</summary>
        public float CupSize = 0.66f;
        /// <summary>Segundos del comienzo en los que un toque no la corta: el último de la jugada no se come la fiesta.</summary>
        public float TapGrace = 1.2f;
        /// <summary>Segundos que se lee la ayuda para saltarla, y lo que tarda en entrar el cartel después de levantar la copa.</summary>
        public float HintSeconds = 3.2f, HintHeight = 90f, CardAfter = 1.1f;
        /// <summary>Cuánto más cerca que en juego pasan a la figura simple.</summary>
        public float DetailShare = 0.55f;
    }

    /// <summary>La toma de la tarjeta y la salida del expulsado (se lee de <c>Resources/view_tuning.json</c>).</summary>
    [Serializable]
    public sealed class CardTuning
    {
        /// <summary>Lo que se ve de la falta antes del corte y lo que dura la toma (s): entran en la espera del saque (<c>CardConfig.ShowSeconds</c>).</summary>
        public float Wait = 0.6f, Seconds = 2.5f;
        /// <summary>Del árbitro al jugador; cámara: distancia, corrimiento hacia el árbitro, altura y adónde mira (m); cuánto se acerca (0 a 1).</summary>
        public float Gap = 1.7f, Distance = 5f, Aside = 0.9f, Height = 1.75f, Look = 1.5f, Push = 0.12f;
        /// <summary>Lo que la cámara puede salir de la cancha, y a cuánto de la línea de visión alguien tapa (m).</summary>
        public float Outside = 2f, Clear = 0.75f;
        /// <summary>El expulsado: velocidad (m/s), cuánto se corre hacia el medio, hasta dónde sale y cuánto camina por afuera (m).</summary>
        public float LeaveSpeed = 2.3f, LeaveAlong = 8f, LeaveOutside = 2.4f, LeaveMore = 25f;
        /// <summary>Tarjetas en el marcador: tamaño y separación (px).</summary>
        public float BadgeWidth = 19f, BadgeHeight = 27f, BadgeGap = 5f;
    }

    /// <summary>La toma del VAR (se lee de <c>Resources/view_tuning.json</c>).</summary>
    [Serializable]
    public sealed class VarTuning
    {
        /// <summary>Cámara: distancia al árbitro, altura y adónde mira (m); cuánto se acerca por segundo (0 a 1).</summary>
        public float Distance = 4.4f, Height = 1.7f, Look = 1.42f, PushRate = 0.03f;
        /// <summary>A cuánto de la línea de visión alguien tapa y cuánto se queda adentro de la cancha (m); preferencia por el lado del medio.</summary>
        public float Clear = 0.8f, Inside = 6f, Behind = 0.01f;
        /// <summary>Lo que dura el gesto de la pantalla antes de escuchar el auricular (s).</summary>
        public float ScreenSeconds = 1.2f;
        /// <summary>Segundos antes de que un toque la saltee.</summary>
        public float TapGrace = 0.3f;
    }

    /// <summary>Los cambios durante el partido (se lee de <c>Resources/view_tuning.json</c>): el guion lo arma <see cref="ChangeScript"/>.</summary>
    [Serializable]
    public sealed class ChangeTuning
    {
        /// <summary>La toma del cartel y lo que suma cada cambio más (s); el choque de manos y lo que se ve al que entra corriendo (s).</summary>
        public float BoardSeconds = 1.7f, BoardEach = 0.8f, ShakeSeconds = 0.6f, LeaveSeconds = 1.25f, PairDelay = 0.4f;
        /// <summary>Lugares (m): el cuarto árbitro a lo largo desde el medio, del lado de su banco, y detrás de la línea; el que entra, al lado, y la separación entre uno y otro.</summary>
        public float Along = 2.2f, OfficialBack = 0.75f, LaneFrom = 1.15f, LaneGap = 1.3f, WaitBack = 0.45f, WallInset = 1.4f;
        /// <summary>El que sale: desde dónde se lo ve llegar (m), a qué velocidad (m/s) y cuánto se tuerce (grados); la distancia del choque de manos y cómo se va.</summary>
        public float WalkDistance = 4.4f, WalkSpeed = 2.7f, WalkTurn = 24f, Apart = 0.86f, LeaveSpeed = 1.5f, LeaveTurn = 38f;
        /// <summary>El que entra: velocidad (m/s), arranque (m/s²) y hacia dónde corre (grados).</summary>
        public float RunSpeed = 5.4f, RunPush = 5f, RunTurn = 22f;
        /// <summary>Cómo sostiene el cartel el cuarto árbitro (medidas de una persona de tamaño real, m).</summary>
        public float HoldWide = 0.3f, HoldHeight = 1.74f, HoldAhead = 0.26f, BoardLift = 0.13f, BoardAhead = 0.04f;
        /// <summary>Cámara del cartel (m); con varios cambios se abre un poco por cada uno.</summary>
        public float BoardDistance = 4.6f, BoardDistanceTo = 3.9f, BoardHeight = 1.45f, BoardLook = 1.5f, BoardAside = 0.9f, BoardShare = 0.55f, WidePerPair = 0.1f;
        /// <summary>Cámara del cruce (m), desde adentro de la cancha.</summary>
        public float CrossDistance = 5.6f, CrossAside = 3.6f, CrossAsideTo = 3f, CrossHeight = 1.4f, CrossLook = 1.05f, CrossLookAside = 0.5f, IndoorCamera = 0.72f, Handheld = 0.012f;
        /// <summary>Segundos antes de que un toque lo saltee y que dura la ayuda; cuánto aplaude la gente al que sale (0 a 1).</summary>
        public float TapGrace = 0.35f, HintSeconds = 2f, ApplauseLevel = 0.6f;
    }

    /// <summary>El final de los partidos según cómo terminaron (se lee de <c>Resources/view_tuning.json</c>): el guion lo arma <see cref="EndingScript"/>.</summary>
    [Serializable]
    public sealed class EndingTuning
    {
        /// <summary>Lo que dura cada toma (s): el abrazo, el banco, el saludo a la popular, los mismos de frente, la ronda del visitante, el que perdió, la protesta, la tribuna muda, el saludo entre rivales y el agradecimiento a la gente.</summary>
        public float HugSeconds = 4.2f, BenchSeconds = 2.4f, SaluteSeconds = 4.6f, FacesSeconds = 3.4f, RingSeconds = 4.2f, BeatenSeconds = 5f, ProtestSeconds = 4.4f, SilenceSeconds = 2.8f, RespectSeconds = 4f, ThanksSeconds = 4f;
        /// <summary>La fila frente a la popular: distancia a la línea de fondo, a lo largo y separación de los que van de la mano (m).</summary>
        public float StandBefore = 1.3f, StandAlong = 13f, LinkGap = 0.86f;
        /// <summary>Segundos que corren de la mano hasta la popular y a qué velocidad (m/s).</summary>
        public float RunIn = 1.1f, RunSpeed = 3.6f;
        /// <summary>Saludo: cada cuánto levantan los brazos y se inclinan (s).</summary>
        public float SaluteEvery = 1.75f;
        /// <summary>Cámara del saludo, desde atrás (m).</summary>
        public float SaluteDistance = 10.4f, SaluteDistanceTo = 8.2f, SaluteHeight = 1.7f, SaluteLook = 2.05f;
        /// <summary>Cámara de frente a la fila, desde el lado de la tribuna (m).</summary>
        public float FacesDistance = 4.5f, FacesHeight = 1.15f, FacesLook = 1.3f, FacesSlide = 1.7f;
        /// <summary>La media ronda del visitante, abierta hacia la cámara: lugar, separación (m), cuánto se curva (grados), lo que gira la cámara (grados) y su distancia y altura (m).</summary>
        public float RingBefore = 13f, RingAlong = 9f, RingGap = 0.8f, RingArc = 165f, RingAngle = 74f, RingAngleTo = 104f, RingDistance = 4.6f, RingHeight = 1.15f, RingLook = 1.35f;
        /// <summary>El que perdió: lugar en la cancha y cámara (m).</summary>
        public float BeatenBefore = 21f, BeatenAlong = 10f, BeatenDistance = 4.6f, BeatenDistanceTo = 3.7f, BeatenHeight = 0.62f, BeatenHeightTo = 0.95f, BeatenLook = 0.95f, BeatenAside = 1.5f, BeatenLookAside = 0.25f;
        /// <summary>Dónde festeja el visitante que ganó, detrás del que perdió (m).</summary>
        public float PartyBehind = 12f, PartyAside = 3.6f;
        /// <summary>La protesta: dónde está el árbitro, cuánto tarda en llegar el último y a qué velocidad, y la cámara (m).</summary>
        public float ProtestX = 9f, ProtestY = 7f, ProtestLate = 1.3f, ProtestRun = 4.4f, ProtestDistance = 5.2f, ProtestDistanceTo = 4.1f, ProtestHeight = 1.5f, ProtestLook = 1.38f, ProtestAside = -1.5f, ProtestAsideTo = 0.3f;
        /// <summary>La tribuna muda: cámara a la altura de la gente de las primeras filas, que se acerca despacio (m).</summary>
        public float SilenceDistance = 4.4f, SilenceDistanceTo = 3.4f, SilenceHeight = 2.75f, SilenceLook = 2.7f, SilenceSlide = 1.4f;
        /// <summary>El saludo entre rivales: lugar, distancia del apretón de manos (m), cuándo pasa al abrazo y cuánto tarda (s), y la cámara (m).</summary>
        public float RespectX = -6f, RespectY = 6f, PairApart = 0.78f, PairHugAt = 1.5f, PairHugTime = 0.5f, RespectDistance = 5.4f, RespectDistanceTo = 4.3f, RespectHeight = 1.4f, RespectLook = 1.3f, RespectAside = 0.8f;
        /// <summary>El agradecimiento a la gente: distancia a la línea, separación (m), paso (m/s) y cámara (m).</summary>
        public float ThanksBefore = 4.6f, ThanksGap = 1.25f, ThanksWalk = 0.85f, ThanksDistance = 7.4f, ThanksHeight = 1.7f, ThanksLook = 2.2f, ThanksAside = 6.4f, ThanksAsideTo = 4.4f, ThanksLookAside = 1.4f;
        /// <summary>El que se va mientras los otros festejan: a qué paso (m/s).</summary>
        public float LeaveWalk = 1.15f;
        /// <summary>En la cancha cerrada: cuánto se achican las distancias entre jugadores y las de la cámara, y dónde está el que perdió (m).</summary>
        public float IndoorShrink = 0.5f, IndoorCamera = 0.62f, IndoorAhead = 3f;
        /// <summary>Grito de la gente (0 a 1): en un triunfo de los que no se olvidan, en uno común y en un empate sobre la hora; y avalancha frente a la popular.</summary>
        public float CheerEpic = 1f, CheerWin = 0.72f, CheerRelief = 0.8f, Surge = 0.6f;
        /// <summary>Humo en la tribuna en los triunfos que no se olvidan (0 a 1).</summary>
        public float Smoke = 0.9f;
        /// <summary>Segundos de la silbatina cuando el local pierde un partido que duele y qué tan fuerte es (0 a 1); lo que se chifla para pedir la hora ganando por uno en el agregado; y el aplauso.</summary>
        public float WhistleSeconds = 7f, WhistleLevel = 1f, HurryLevel = 0.8f, ApplauseLevel = 0.8f;
        /// <summary>Temblor de la cámara al hombro (m) y cuánto más cerca que en juego pasan a la figura simple.</summary>
        public float Handheld = 0.018f, DetailShare = 0.35f;
        /// <summary>Tomas de las otras versiones, duración (s): el silbato, desde lo alto, la manga, la panzada, desde la tribuna, el DT por el aire, el que quedó solo, los técnicos y el consuelo.</summary>
        public float WhistleShotSeconds = 2.8f, AboveSeconds = 4.6f, TunnelSeconds = 3.8f, SlideSeconds = 5f, ChantSeconds = 4.4f, ThrowSeconds = 5.4f, AloneSeconds = 4.8f, CoachesSeconds = 3.8f, ComfortSeconds = 4.8f;
        /// <summary>El silbato: cuándo reaccionan los jugadores (s) y cámara (m).</summary>
        public float ReactAt = 0.7f, WhistleAside = 1f, WhistleDistance = 3.5f, WhistleDistanceTo = 2.7f, WhistleHeight = 1.35f, WhistleLook = 1.4f;
        /// <summary>Desde lo alto: separación en la ronda (m), giro (grados), y distancia a un lado y altura de la cámara al empezar y al terminar (m).</summary>
        public float AboveGap = 0.78f, AbovePairs = 0.62f, AboveTurn = 40f, AboveAside = 5.5f, AboveAsideTo = 2.6f, AboveHeight = 17f, AboveHeightTo = 6.6f;
        /// <summary>La manga: separación al medio, del primero a la boca y entre parejas (m), paso (m/s) y cámara desde atrás (m).</summary>
        public float TunnelSide = 0.6f, TunnelFirst = 0.9f, TunnelGap = 1.35f, TunnelWalk = 1.25f, TunnelAside = 4.6f, TunnelDistance = 10.4f, TunnelDistanceTo = 8.4f, TunnelHeight = 2.5f, TunnelLook = 1.3f, PitAside = 5.2f, PitHeight = 3.4f;
        /// <summary>La panzada: cuándo se tiran (s), carrera (m/s), freno (m/s²), separación (m), cuándo se levantan (s después de tirarse) y cámara (m).</summary>
        public float SlideAt = 0.9f, SlideRun = 5.4f, SlideBrake = 4.6f, SlideGap = 1.2f, SlideRise = 1.9f, SlideDistance = 2.7f, SlideAside = 4.4f, SlideHeight = 0.5f, SlideHeightTo = 1f, SlideAhead = 4f, SlideLook = 0.7f;
        /// <summary>Desde la tribuna: lugar de los jugadores (m desde la línea) y separación, y cámara detrás de la primera fila (m).</summary>
        public float ChantBefore = -1.2f, ChantGap = 0.95f, ChantBehind = 1.15f, ChantHeight = 2.8f, ChantSlide = 0.8f, ChantLook = 1.7f;
        /// <summary>El DT por el aire: cuántos lo lanzan, dónde (m), cada cuánto (s) y parte de ese tiempo que lo tienen en los brazos.</summary>
        public int Throwers = 8;
        /// <summary>El DT por el aire: lugar (m), óvalo de los que lo lanzan (m), ritmo (s), y alturas en los brazos, al soltarlo y en el aire (m).</summary>
        public float ThrowBefore = 15f, ThrowAlong = 9f, ThrowLong = 1.15f, ThrowWide = 0.8f, ThrowOpen = 110f, ThrowEvery = 1.55f, ThrowHold = 0.36f, ThrowRest = 1.14f, ThrowLift = 0.78f, ThrowRise = 1.1f;
        /// <summary>El DT por el aire: ángulos (grados), distancia, altura de la cámara y altura a la que mira (m).</summary>
        public float ThrowAngle = 62f, ThrowAngleTo = 104f, ThrowDistance = 5.2f, ThrowCamera = 1.75f, ThrowLook = 1.85f;
        /// <summary>El que quedó solo: cámara a un lado y altura, al empezar y al terminar (m).</summary>
        public float AloneAside = 0.9f, AloneAsideTo = 3.4f, AloneHeight = 2.3f, AloneHeightTo = 9.5f;
        /// <summary>Los capitanes y los técnicos: distancia de la cámara al empezar y al terminar, y lugar de los técnicos respecto del medio y de la banda (m).</summary>
        public float CaptainsDistance = 3.6f, CaptainsDistanceTo = 2.8f, CoachesDistance = 3.8f, CoachesDistanceTo = 2.9f, CoachesAlong = 4.5f, CoachesOutside = 0.6f;
        /// <summary>El consuelo: cuándo llega (s), paso (m/s) y cámara (m).</summary>
        public float ComfortAt = 1.3f, ComfortWalk = 1.35f, ComfortDistance = 3.4f, ComfortDistanceTo = 2.5f, ComfortHeight = 1.4f, ComfortLook = 1.35f, ComfortAside = 0.9f;
        /// <summary>Segundos del comienzo en los que un toque no lo corta, los que se lee la ayuda y los que tarda en entrar el cartel.</summary>
        public float TapGrace = 1f, HintSeconds = 3f, CardAfter = 0.9f;
    }

    /// <summary>Aspecto del césped del partido (se lee de <c>Resources/view_tuning.json</c>): textura procedural con franjas, manchones, veta y desgaste.</summary>
    [Serializable]
    public sealed class PitchTuning
    {
        /// <summary>Verde del césped fuera de las líneas.</summary>
        public Color Base = new Color(0.17f, 0.5f, 0.17f);
        /// <summary>Franjas de corte claras (las pares).</summary>
        public Color MowLight = new Color(0.25f, 0.6f, 0.21f);
        /// <summary>Franjas de corte oscuras (las impares).</summary>
        public Color MowDark = new Color(0.16f, 0.47f, 0.15f);
        /// <summary>Cantidad de franjas de corte a lo largo.</summary>
        public int MowBands = 14;
        /// <summary>Borde suave entre franjas (m).</summary>
        public float StripeSoftness = 0.5f;
        /// <summary>Intensidad de los manchones grandes de sol y sombra (0 nada, 0,2 muy marcado).</summary>
        public float PatchStrength = 0.15f;
        /// <summary>Intensidad del moteado mediano.</summary>
        public float MottleStrength = 0.06f;
        /// <summary>Intensidad de la veta fina y el grano del pasto.</summary>
        public float GrainStrength = 0.07f;
        /// <summary>Tierra y césped gastado (áreas, punto penal y círculo central).</summary>
        public Color Worn = new Color(0.4f, 0.38f, 0.19f);
        /// <summary>Cuánto se nota el desgaste (0–1).</summary>
        public float WornStrength = 0.85f;
        /// <summary>Radio de las zonas gastadas en los puntos penales y el círculo central (m).</summary>
        public float WornSpotRadius = 2.6f;
        /// <summary>Profundidad del desgaste frente a cada arco, desde la línea de gol (m).</summary>
        public float WornGoalDepth = 10f;
        /// <summary>Ancho de la textura en píxeles (el alto sale de las proporciones del campo): más es más detalle y más memoria.</summary>
        public int TextureWidth = 1536;

        /// <summary>Ancho máximo de la textura del césped con calidad BAJA (genera 2,3 veces menos píxeles que 1536).</summary>
        public int LowQualityWidth = 1024;
        /// <summary>Filtrado anisotrópico de la textura (mejora el césped visto de costado).</summary>
        public int Aniso = 4;
        /// <summary>Tierra de los manchones de una cancha gastada y su opacidad máxima.</summary>
        public Color Bare = new Color(0.43f, 0.35f, 0.2f);
        public float PatchAlpha = 0.85f;
        /// <summary>Desde qué desgaste (0 a 1) aparecen manchones, cuántos con poco y con todo, y su tamaño (m).</summary>
        public float PatchesFrom = 0.25f, PatchesMin = 14f, PatchesMax = 90f, PatchSize = 1.9f;
        /// <summary>Tono amarillento de todo el césped con el desgaste al máximo (multiplica el color).</summary>
        public Color Tired = new Color(1.16f, 0.95f, 0.8f);
        /// <summary>Semilla del ruido (el mismo campo se ve igual cada partido).</summary>
        public int Seed = 7;
        /// <summary>Cuánto oscurece la sombra de las tribunas el borde del césped (0 nada, 0,4 mucho).</summary>
        public float EdgeShade = 0.2f;
        /// <summary>Hasta dónde llega esa sombra desde el borde de la textura (m).</summary>
        public float EdgeShadeMeters = 11f;
        /// <summary>Cuánto más luz reciben las cuatro zonas bajo los focos (0 nada).</summary>
        public float LightPool = 0.07f;
    }

    /// <summary>Aspecto del estadio fuera del césped (se lee de <c>Resources/view_tuning.json</c>): cielo y brillo de los reflectores.</summary>
    [Serializable]
    public sealed class StadiumTuning
    {
        /// <summary>Estado de la pintura (0–1) desde el que se empieza a ver lavada y cuánto se lava como mucho.</summary>
        public float FadeFrom = 0.75f, MostFade = 0.55f;
        /// <summary>Color del cielo (el fondo de la cámara) con sol.</summary>
        public Color SkySunny = new Color(0.42f, 0.6f, 0.86f);
        /// <summary>Cielo nublado.</summary>
        public Color SkyCloudy = new Color(0.55f, 0.58f, 0.63f);
        /// <summary>Cielo con lluvia.</summary>
        public Color SkyRain = new Color(0.3f, 0.33f, 0.38f);
        /// <summary>Cielo de noche.</summary>
        public Color SkyNight = new Color(0.03f, 0.05f, 0.12f);
        /// <summary>Tribunas con las esquinas curvas (como un estadio de verdad). Falso: tribunas rectas con las esquinas abiertas.</summary>
        public bool CurvedStands = true;
        /// <summary>Cuánto sobresalen las tribunas rectas de las esquinas del campo antes de curvar (m).</summary>
        public float CornerInset = 2f;
        /// <summary>Largo máximo de cada pieza recta con que se arma una curva (m): menos es más suave y más cajas.</summary>
        public float CurveSegment = 2.2f;
        /// <summary>Tamaño del resplandor de cada reflector (m).</summary>
        public float GlowSize = 15f;
        /// <summary>Intensidad del resplandor (0–1) con sol, nublado, lluvia y de noche.</summary>
        public float GlowSunny = 0.15f, GlowCloudy = 0.3f, GlowRain = 0.4f, GlowNight = 0.85f;
    }

    /// <summary>Ajustes de la interfaz del partido (se leen de <c>Resources/view_tuning.json</c>).</summary>
    [Serializable]
    public sealed class HudTuning
    {
        /// <summary>Lo que dura de verdad un partido por cada minuto de juego elegido: cuenta las pausas, los festejos y el adicionado.</summary>
        public float RealTimeFactor = 1.25f;
        /// <summary>Separación del marcador respecto de la esquina superior izquierda (unidades).</summary>
        public float ScoreboardMargin = 20f;
        /// <summary>Barra del tiro: desde qué altura del arco (fracción) deja de decir rasante.</summary>
        public float ShotMidFrom = 0.24f;
        /// <summary>Barra del tiro: desde qué altura del arco (fracción) va al ángulo y se pone amarilla.</summary>
        public float ShotHighFrom = 0.62f;
        /// <summary>Barra del córner: fracción del arco, desde el primer palo, hasta la que se considera primer palo (y lo mismo, del otro lado, el segundo).</summary>
        public float CrossPostShare = 0.27f;
        /// <summary>Barra del córner: más lejos que esto de la línea (m) ya no se habla de palos.</summary>
        public float CrossPostDepth = 14f;
    }

    /// <summary>La hinchada: cuánta gente entra en cada fila, quiénes van a cada tribuna y a qué ritmo cantan (se lee de <c>Resources/view_tuning.json</c>).</summary>
    [Serializable]
    public sealed class CrowdTuning
    {
        /// <summary>Lugar de cada hincha a lo largo de la fila, por calidad BAJA, MEDIA y ALTA (m).</summary>
        public float[] Spacing = { 0.72f, 0.6f, 0.55f };
        /// <summary>Filas de gente por escalón detrás de los arcos, donde se mira parado.</summary>
        public int EndFiles = 2;
        /// <summary>Separación de esas filas (m).</summary>
        public float FileGap = 0.5f;
        /// <summary>Cuánto se corre cada uno de su lugar exacto, a lo largo y a lo ancho (m).</summary>
        public float Scatter = 0.13f;
        /// <summary>Parte de la platea que mira sentada los momentos tranquilos.</summary>
        public float SeatedShare = 0.34f;
        /// <summary>Lo mismo, en la platea y los palcos de un estadio con torre de palcos.</summary>
        public float BoxSeatedShare = 0.9f;
        /// <summary>Parte de chicos.</summary>
        public float ChildShare = 0.05f;
        /// <summary>Popular: parte con la titular, con la suplente y con abrigos del club; el resto va de calle.</summary>
        public Vector3 Popular = new Vector3(0.66f, 0.1f, 0.15f);
        /// <summary>Cabecera de enfrente: lo mismo.</summary>
        public Vector3 End = new Vector3(0.44f, 0.25f, 0.17f);
        /// <summary>Plateas: lo mismo.</summary>
        public Vector3 Side = new Vector3(0.4f, 0.16f, 0.2f);
        /// <summary>Cuánto les cuesta sumarse al canto a los de la popular respecto de los demás (0–1).</summary>
        public float PopularReserve = 0.72f;
        /// <summary>Ritmo de los cantos: golpes por segundo con la tribuna tranquila y encendida.</summary>
        public float BeatCalm = 0.8f, BeatLoud = 1.15f;
        /// <summary>Rapidez con que se quedan mudos con un gol en contra, y con que se les pasa (1/s).</summary>
        public float HushRate = 1.6f, HushRecovery = 0.35f;
        /// <summary>Diferencia de luz entre una persona y otra (0–1).</summary>
        public float ToneSpread = 0.2f;
        /// <summary>Hinchas en tres dimensiones en el plano corto de la tribuna, según el perfil gráfico (BAJA, MEDIA, ALTA y PC).</summary>
        public int[] CloseFans = { 0, 40, 44, 56 };
        /// <summary>Luz que le llega al cemento de los escalones entre la gente (0–1).</summary>
        public float StepShade = 0.42f;
        /// <summary>Viento: rapidez con que ondean las telas con la tribuna tranquila y encendida (1/s).</summary>
        public float WindCalm = 0.55f, WindLoud = 1.25f;
        /// <summary>Telón: segundos que tarda en bajar por la tribuna, y en irse.</summary>
        public float TifoUnfold = 4.5f, TifoFold = 3.5f;
        /// <summary>Telón: segundos de juego que queda a la vista en cada tiempo antes de que la gente lo baje.</summary>
        public float TifoStay = 7f;
        /// <summary>Banderas de palo: separación a lo largo de la popular, de la platea y de la cabecera de enfrente (m).</summary>
        public Vector3 FlagSpacing = new Vector3(8f, 16f, 13f);
        /// <summary>Banderas de palo: largo del mástil, largo de la tela y alto de la tela (m).</summary>
        public Vector3 FlagSize = new Vector3(2.5f, 1.95f, 1.15f);
        /// <summary>Cintas que bajan por la popular, la platea y la cabecera de enfrente.</summary>
        public int[] Ribbons = { 9, 6, 5 };
        /// <summary>Alto de los trapos de la baranda y de los del muro del fondo (m).</summary>
        public float RagOnRail = 0.92f, RagOnWall = 1.45f;
        /// <summary>Espacio que queda, en promedio, entre un trapo de la baranda y el siguiente (m).</summary>
        public float RagGap = 1.3f;
    }

    /// <summary>El porte de los jugadores y de los árbitros en el partido (se leen de <c>Resources/view_tuning.json</c>): ver <see cref="BodyLanguage"/>.</summary>
    [Serializable]
    public sealed class BearingTuning
    {
        /// <summary>El árbitro que se mueve a menos de esta velocidad (m/s) pone el cuerpo hacia la pelota, y deja de hacerlo al pasar la segunda.</summary>
        public float FaceBelow = 3.9f, FaceUntil = 5f;
        /// <summary>Rapidez con que gira el cuerpo (1/s) y tope (grados por segundo).</summary>
        public float FaceRate = 9f, FaceMaxTurn = 420f;
        /// <summary>El que empuja contra otro no corre en el lugar: rapidez con que se nota (1/s) y margen sobre lo que avanza de verdad (fracción).</summary>
        public float PaceRate = 10f, PaceSlack = 1.15f;
        /// <summary>A menos de estos metros del que lleva la pelota, y a menos de esta velocidad (m/s), el rival marca agazapado.</summary>
        public float GuardDistance = 5.5f, GuardSpeed = 4.6f;
        /// <summary>Con la pelota a más de estos metros, el que está quieto descansa.</summary>
        public float BallFar = 26f;
        /// <summary>Segundos quieto hasta el primer gesto, segundos que lo sostiene y pausa hasta el siguiente.</summary>
        public float IdleSeconds = 1.4f, HoldSeconds = 4.5f, PauseSeconds = 4f;
        /// <summary>Parte de los que se apoyan en las rodillas al final del partido, y de los que ordenan o alientan antes de una pelota parada (fracción).</summary>
        public float TiredKnees = 0.55f, OrganiseShare = 0.3f;
        /// <summary>El que pide la pelota: a qué distancia del que la lleva (m), cuánto despejado (m), segundos con el brazo en alto y pausa hasta el siguiente.</summary>
        public float AskNear = 8f, AskFar = 30f, AskFree = 4.5f, AskSeconds = 1.5f, AskPause = 2.2f;
    }

    /// <summary>El andar de los jugadores y los empalmes entre animaciones (se leen de <c>Resources/view_tuning.json</c>): ver <see cref="StrideBlend"/> y <see cref="PoseInertia"/>.</summary>
    [Serializable]
    public sealed class StrideTuning
    {
        /// <summary>Rapidez con que la zancada sigue a la velocidad real y a los cambios de rumbo (1/s).</summary>
        public float PaceRate = 9f;
        /// <summary>Giro del cuerpo y de la cadera hacia el camino: rapidez máxima (grados/s) y con cuánta fuerza arranca y frena ese giro (grados/s²).</summary>
        public float TurnSpeed = 540f, TurnForce = 6500f, HipsSpeed = 750f, HipsForce = 7000f;
        /// <summary>Por debajo de esta velocidad (m/s) está parado: ya no importa hacia dónde iba.</summary>
        public float StillSpeed = 0.35f;
        /// <summary>Con el camino más atrás que esto (grados) corre de espaldas, y vuelve a correr de frente cuando baja de lo segundo; segundos que tarda en cambiar.</summary>
        public float BackwardFrom = 115f, BackwardUntil = 85f, BackwardSeconds = 0.22f;
        /// <summary>Cuánto del giro de la cadera deshace el tronco (fracción) y lo más que se tuerce la cintura (grados).</summary>
        public float TorsoShare = 0.7f, MaxTwist = 55f;
        /// <summary>Zancadas (dos pasos) por segundo, como mínimo y como máximo.</summary>
        public float MinCadence = 0.7f, MaxCadence = 2.3f;
        /// <summary>Cuánto se exagera el pique por cada m/s por encima de la animación más rápida, y el tope (fracción).</summary>
        public float SprintPower = 0.22f, MaxSprintPower = 0.45f;
        /// <summary>Cuánto cambia el largo de la zancada de un jugador a otro (fracción).</summary>
        public float StyleStride = 0.1f;
        /// <summary>Segundos que tarda el arquero en ponerse en guardia o incorporarse.</summary>
        public float GuardSeconds = 0.45f;
        /// <summary>Rapidez con que reemplazan a la pose que había un golpe o un primer toque, una barrida o una estirada, y volver a correr o a esperar (1/s).</summary>
        public float StrikeRate = 26f, GestureRate = 17f, SpliceRate = 13f;
        /// <summary>El que gira parado da pasitos: metros por segundo de paso por cada rad/s de giro, y tope (m/s).</summary>
        public float TurnStep = 0.22f, MaxTurnStep = 1.3f;
        /// <summary>Segundos que tarda en notarse, o en irse, la cojera del golpeado.</summary>
        public float LimpSeconds = 0.6f;
        /// <summary>Un golpe o un primer toque a más de esta velocidad (m/s) vuelve a la carrera después de estos segundos, sin esperar el final del gesto.</summary>
        public float GestureMoveSpeed = 2.2f, GestureMinSeconds = 0.3f;
        /// <summary>Cabezazo: altura (m) a la que llega la frente sin saltar; lo que falte hasta la pelota lo salta, con este tope.</summary>
        public float HeaderStand = 1.68f, HeaderJumpMax = 0.46f;
        /// <summary>Cabezazo: segundos desde que empieza el gesto hasta que despega, y los que está en el aire.</summary>
        public float HeaderTakeOff = 0.02f, HeaderAir = 0.42f;
    }

    /// <summary>Movimiento propio de la ropa (se leen de <c>Resources/view_tuning.json</c>): ver <see cref="ClothSway"/>.</summary>
    [Serializable]
    public sealed class ClothTuning
    {
        /// <summary>Rapidez con que el ruedo de la camiseta, las mangas y las piernas del pantalón vuelven a su lugar (rad/s): cuanto más alta, más tiesa la tela.</summary>
        public float HemStiffness = 15f, SleeveStiffness = 21f, LegStiffness = 20f;
        /// <summary>Freno del vaivén (0 = se hamaca sin parar; 1 = vuelve sin pasarse).</summary>
        public float Damping = 0.32f;
        /// <summary>Cuánto la empuja el aire hacia atrás (1/s).</summary>
        public float Drag = 2.6f;
        /// <summary>Lo más lejos que se va cada parte (m).</summary>
        public float HemReach = 0.13f, SleeveReach = 0.07f, LegReach = 0.09f;
        /// <summary>Cuánto se atrasa el ruedo al girar (rad).</summary>
        public float TwistReach = 0.5f;
        /// <summary>Alto de las ondas de la tela, parado y corriendo (m).</summary>
        public float FlutterCalm = 0.003f, FlutterRun = 0.02f;
        /// <summary>Ondas por segundo, parado y corriendo.</summary>
        public float WavesCalm = 0.45f, WavesRun = 5.2f;
        /// <summary>Velocidad con la que la tela flamea del todo (m/s).</summary>
        public float FullSpeed = 7.5f;
    }

    /// <summary>Fuerza de los colores de los clubes en pantalla (se leen de <c>Resources/view_tuning.json</c>): ver <see cref="KitColors"/>.</summary>
    [Serializable]
    public sealed class KitTuning
    {
        /// <summary>Cuánto se acerca cada color a su versión pura (0 = igual que en los datos). El blanco, el negro y los grises no cambian.</summary>
        public float Saturation = 0.45f;
        /// <summary>Cuánto se aclara un color puro (0 = nada).</summary>
        public float Lift = 0.14f;
    }

    /// <summary>Vida de los jugadores sobre la animación: mirada, equilibrio y respiración (se leen de <c>Resources/view_tuning.json</c>).</summary>
    [Serializable]
    public sealed class LivingTuning
    {
        /// <summary>Rapidez con que el cuerpo registra un cambio de velocidad (1/s): más alto, más seco.</summary>
        public float ForceRate = 7f;
        /// <summary>Parte de la inclinación física que se ve al arrancar o frenar, y al doblar (fracción).</summary>
        public float PushLeanShare = 0.55f, TurnLeanShare = 0.6f;
        /// <summary>Inclinación máxima al arrancar, al frenar y en la curva (grados).</summary>
        public float MaxPushLean = 13f, MaxBrakeLean = 12f, MaxTurnLean = 20f;
        /// <summary>Al inclinarse, los pies apoyados no se despegan ni se hunden: metros de diferencia de altura en los que el peso pasa de un pie al otro.</summary>
        public float FootHold = 0.07f;
        /// <summary>Parte de la inclinación al arrancar o frenar que toman las piernas (fracción); el resto, el tronco.</summary>
        public float LeanLegs = 0.35f;
        /// <summary>Resorte del cuerpo (rad/s) y cuánto se amortigua (1 = no se pasa de largo).</summary>
        public float LeanStiffness = 11f, LeanDamping = 0.62f;
        /// <summary>Aceleración (m/s²) con la que el esfuerzo se ve completo.</summary>
        public float FullEffort = 9f;
        /// <summary>Cuánto dobla las piernas al frenar y al doblar a fondo (grados).</summary>
        public float BrakeCrouch = 13f, TurnCrouch = 9f;
        /// <summary>Cuánto dobla el pecho hacia adelante por cada grado que el cuerpo se echa atrás al frenar, y qué parte de la curva endereza el tronco.</summary>
        public float BrakeCurl = 1.2f, TurnStraighten = 0.5f;
        /// <summary>Resorte de los brazos (rad/s), cuánto se abren con el esfuerzo (grados) y cuánto quedan atrás del cuerpo (grados por grado).</summary>
        public float ArmStiffness = 9f, ArmSpread = 20f, ArmLag = 1.1f;
        /// <summary>El que marca de cerca: cuánto se agacha, echa el pecho adelante, abre los brazos y dobla los codos (grados), y segundos que tarda.</summary>
        public float GuardCrouch = 13f, GuardTrunk = 9f, GuardArms = 14f, GuardElbows = 22f, GuardBlend = 0.25f;
        /// <summary>Porte de cada uno: cuánto cambian de un jugador a otro el tronco, los brazos y los codos (grados), y segundos que tarda en volver después de un gesto.</summary>
        public float StyleTrunk = 2.5f, StyleArms = 4.5f, StyleElbows = 9f, FreeBlend = 0.2f;
        /// <summary>Cuánto más rápido y más hondo respira el que está cansado (fracción).</summary>
        public float TiredBreathRate = 0.9f, TiredBreathDepth = 1.6f;
        /// <summary>Segundos que tarda en entrar o salir un gesto de las manos, y cuánto se agacha el que se apoya en las rodillas (grados).</summary>
        public float PostureBlend = 0.35f, KneesBend = 44f;
        /// <summary>Respiraciones por segundo del que está parado.</summary>
        public float BreathsPerSecond = 0.32f;
        /// <summary>Cuánto levanta el pecho al respirar (grados).</summary>
        public float BreathChest = 1.3f;
        /// <summary>Cuánto se abren los brazos al respirar (grados).</summary>
        public float BreathArms = 0.9f;
        /// <summary>Segundos que tarda en empezar o dejar de respirar a la vista.</summary>
        public float StillBlend = 0.6f;
        /// <summary>Vaivenes por segundo del que está formado.</summary>
        public float SwaysPerSecond = 0.14f;
        /// <summary>Cuánto se mece el que está formado (grados).</summary>
        public float SwayDegrees = 0.45f;
        /// <summary>Segundos que tarda en poner los ojos en la pelota al terminar un gesto.</summary>
        public float GazeBlend = 0.25f;
        /// <summary>Rapidez con que la cabeza sigue a la pelota (1/s).</summary>
        public float GazeRate = 7f;
        /// <summary>Giro máximo de la cabeza a cada lado (grados).</summary>
        public float GazeMaxYaw = 72f;
        /// <summary>Lo más que mira hacia arriba (grados).</summary>
        public float GazeMaxUp = 40f;
        /// <summary>Lo más que mira hacia abajo (grados).</summary>
        public float GazeMaxDown = 34f;
        /// <summary>Con la pelota más atrás que esto (grados) no cambia de hombro.</summary>
        public float GazeBehind = 140f;
        /// <summary>Parte del giro que hace el cuello (fracción).</summary>
        public float GazeNeckShare = 0.35f;
        /// <summary>Parte de lo que falta que hace la cabeza (fracción; el resto lo pone la animación).</summary>
        public float GazeHeadShare = 0.85f;
        /// <summary>Miradas a los costados por segundo.</summary>
        public float GlancesPerSecond = 0.17f;
        /// <summary>Cuánto se corren esas miradas (grados).</summary>
        public float GlanceDegrees = 6f;
        /// <summary>Veces por segundo que levanta la cabeza el que lleva la pelota.</summary>
        public float HeadUpsPerSecond = 0.55f;
        /// <summary>El arquero se pone en guardia con la pelota a menos de estos metros…</summary>
        public float KeeperAlertDistance = 36f;
        /// <summary>…y se incorpora cuando se aleja a más de estos.</summary>
        public float KeeperRelaxDistance = 44f;
    }

    /// <summary>
    /// Valores de ajuste de la capa Unity (cámara, controles, interfaz) en datos, no en el código. Si el archivo falta o
    /// está roto, se usan los valores por defecto de estas clases (que coinciden con el archivo entregado).
    /// </summary>
    [Serializable]
    public sealed class ViewTuning
    {
        private const string ResourceName = "view_tuning";
        private static ViewTuning _current;

        /// <summary>Cámara.</summary>
        public CameraTuning Camera = new CameraTuning();
        /// <summary>Controles táctiles.</summary>
        public ControlsTuning Controls = new ControlsTuning();
        /// <summary>Barra de precisión.</summary>
        public PrecisionTuning Precision = new PrecisionTuning();
        /// <summary>La red de los arcos.</summary>
        public NetTuning Net = new NetTuning();
        /// <summary>Interfaz del partido.</summary>
        public HudTuning Hud = new HudTuning();
        /// <summary>Césped.</summary>
        public PitchTuning Pitch = new PitchTuning();
        /// <summary>Estadio (cielo y reflectores).</summary>
        public StadiumTuning Stadium = new StadiumTuning();
        /// <summary>Festejos de gol.</summary>
        public CelebrationTuning Celebration = new CelebrationTuning();
        /// <summary>La fiesta de los clásicos.</summary>
        public DerbyTuning Derby = new DerbyTuning();
        /// <summary>Entrada de los equipos a la cancha.</summary>
        public EntranceTuning Entrance = new EntranceTuning();
        /// <summary>Túnel propio del local, en los estadios que lo tienen.</summary>
        public PitTuning Pit = new PitTuning();
        /// <summary>Fiesta de campeón en la cancha.</summary>
        public ChampionTuning Champion = new ChampionTuning();
        /// <summary>El final de los partidos.</summary>
        public EndingTuning Ending = new EndingTuning();
        /// <summary>Los cambios.</summary>
        public ChangeTuning Change = new ChangeTuning();
        /// <summary>Las tarjetas.</summary>
        public CardTuning Cards = new CardTuning();
        /// <summary>El VAR.</summary>
        public VarTuning Var = new VarTuning();
        /// <summary>El oscurecido bajo los pies.</summary>
        public ShadeTuning Shade = new ShadeTuning();
        /// <summary>Los abrazos.</summary>
        public HugTuning Hug = new HugTuning();
        /// <summary>Vida de los jugadores sobre la animación.</summary>
        public LivingTuning Living = new LivingTuning();
        /// <summary>El porte de los jugadores: hacia dónde ponen el cuerpo y qué hacen con las manos.</summary>
        public BearingTuning Bearing = new BearingTuning();
        /// <summary>El andar de los jugadores.</summary>
        public StrideTuning Stride = new StrideTuning();
        /// <summary>Movimiento propio de la ropa.</summary>
        public ClothTuning Cloth = new ClothTuning();
        /// <summary>Fuerza de los colores de los clubes.</summary>
        public KitTuning Kit = new KitTuning();
        /// <summary>La gente de las tribunas.</summary>
        public CrowdTuning Crowd = new CrowdTuning();

        /// <summary>Ajustes en uso (se cargan la primera vez).</summary>
        public static ViewTuning Current => _current ?? (_current = Load());

        private static ViewTuning Load()
        {
            var tuning = new ViewTuning();
            try
            {
                TextAsset text = Resources.Load<TextAsset>(ResourceName);
                if (text != null)
                {
                    JsonUtility.FromJsonOverwrite(text.text, tuning);
                }
                else
                {
                    Debug.LogWarning("Falta Resources/" + ResourceName + ".json; se usan los valores por defecto.");
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("No se pudo leer " + ResourceName + ".json (" + e.Message + "); se usan los valores por defecto.");
                tuning = new ViewTuning();
            }

            if (tuning.Controls.DeadZones == null || tuning.Controls.DeadZones.Length == 0)
            {
                tuning.Controls.DeadZones = new ControlsTuning().DeadZones;
            }

            return tuning;
        }
    }
}
