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
        /// <summary>Córner del fondo: cuánto se corre la cámara hacia ese lado (fracción de media cancha a lo ancho).</summary>
        public float CornerViewSide = 0.3f;
        /// <summary>Córner de este lado: césped que se ve por delante del que patea (m).</summary>
        public float CornerViewNear = 5f;
        /// <summary>Córner: zoom (× distancia) para que entren el que patea y el área.</summary>
        public float CornerViewZoom = 1.2f;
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
    }

    /// <summary>Ajustes de los controles táctiles (se leen de <c>Resources/view_tuning.json</c>).</summary>
    [Serializable]
    public sealed class ControlsTuning
    {
        /// <summary>Radio del joystick (unidades de la interfaz).</summary>
        public float JoystickRadius = 130f;
        /// <summary>Zonas muertas que ofrece Ajustes (fracción del radio); el ajuste elige una.</summary>
        public float[] DeadZones = { 0.06f, 0.12f, 0.2f };
        /// <summary>Segundos para cargar el tiro al máximo.</summary>
        public float ShootChargeSeconds = 0.8f;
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
        /// <summary>Botón principal (PASE o PRESIÓN): distancia de su centro a los dos bordes de la esquina.</summary>
        public float MainButtonOffset = 135f;
        /// <summary>Diámetro del botón principal.</summary>
        public float MainButtonSize = 190f;
        /// <summary>Primer anillo de botones: radio desde la esquina.</summary>
        public float InnerRingRadius = 395f;
        /// <summary>Diámetro de los botones del primer anillo.</summary>
        public float InnerButtonSize = 150f;
        /// <summary>Ángulos de los botones del primer anillo, desde el borde de abajo (grados).</summary>
        public float[] InnerRingAngles = { 15f, 45f, 75f };
        /// <summary>Segundo anillo de botones: radio desde la esquina.</summary>
        public float OuterRingRadius = 590f;
        /// <summary>Diámetro de los botones del segundo anillo.</summary>
        public float OuterButtonSize = 126f;
        /// <summary>Ángulos de los botones del segundo anillo, desde el borde de abajo (grados).</summary>
        public float[] OuterRingAngles = { 9.5f, 27f, 44.5f, 62f, 79.5f };
        /// <summary>Cuánto se pasa la zona de toque del borde de cada botón (menos de la mitad de la separación entre botones).</summary>
        public float TouchMargin = 16f;
        /// <summary>Al cambiar entre ataque y defensa, segundos en que se ignora un toque nuevo: iba para el botón que estaba antes.</summary>
        public float SwapGuardSeconds = 0.2f;
        /// <summary>Segundos que siguen los botones de ataque después de que un rival desvía el balón sin quedárselo.</summary>
        public float LooseBallGraceSeconds = 0.5f;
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
        /// <summary>Corte a la hinchada: empieza cuando el goleador terminó su gesto o, a más tardar, en esta parte del festejo.</summary>
        public float CrowdAtShare = 0.68f;
        /// <summary>Corte a la hinchada: cuánto dura (s).</summary>
        public float CrowdSeconds = 1.4f;
        /// <summary>Corte a la hinchada: a lo sumo esta parte de lo que queda del festejo; el resto es del abrazo.</summary>
        public float CrowdShareOfRest = 0.45f;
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
        /// <summary>Separación del marcador respecto de la esquina superior izquierda (unidades).</summary>
        public float ScoreboardMargin = 20f;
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
        /// <summary>Separación entre los trapos de la baranda (m).</summary>
        public float RagSpacing = 9.4f;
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

    /// <summary>Vida de los jugadores sobre la animación: mirada, equilibrio y respiración (se leen de <c>Resources/view_tuning.json</c>).</summary>
    [Serializable]
    public sealed class LivingTuning
    {
        /// <summary>Grados que se echa hacia adelante (o hacia atrás al frenar) por cada m/s² de aceleración.</summary>
        public float LeanPerAcceleration = 1.6f;
        /// <summary>Inclinación máxima hacia adelante al arrancar (grados).</summary>
        public float MaxPushLean = 9f;
        /// <summary>Inclinación máxima hacia atrás al frenar (grados).</summary>
        public float MaxBrakeLean = 8f;
        /// <summary>Parte de la inclinación de la curva que se ve (fracción).</summary>
        public float TurnLeanShare = 0.75f;
        /// <summary>Rapidez con que entra y sale de esas inclinaciones (1/s).</summary>
        public float LeanRate = 6f;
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
        /// <summary>Interfaz del partido.</summary>
        public HudTuning Hud = new HudTuning();
        /// <summary>Césped.</summary>
        public PitchTuning Pitch = new PitchTuning();
        /// <summary>Estadio (cielo y reflectores).</summary>
        public StadiumTuning Stadium = new StadiumTuning();
        /// <summary>Festejos de gol.</summary>
        public CelebrationTuning Celebration = new CelebrationTuning();
        /// <summary>Vida de los jugadores sobre la animación.</summary>
        public LivingTuning Living = new LivingTuning();
        /// <summary>Movimiento propio de la ropa.</summary>
        public ClothTuning Cloth = new ClothTuning();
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
