using System;
using UnityEngine;

namespace Football.Game
{
    /// <summary>Ajustes y últimas elecciones del jugador, guardados en el dispositivo.</summary>
    public sealed class GameSettings
    {
        /// <summary>Cuántas órdenes distintas hay (la «ninguna» incluida).</summary>
        public const int ShoutKinds = 6;

        private const string LeftKey = "football.left";
        private const string DebugKey = "football.debug";
        private const string FpsKey = "football.fps";
        private const string AutoQualityKey = "football.autoquality";
        private const string RealHeadsKey = "football.realheads";
        private const string FullscreenKey = "football.fullscreen";
        private const string ScreenButtonsKey = "football.screenbuttons";
        private const string LoadStepKey = "football.loadstep";
        private const string LoadFloorKey = "football.loadfloor";
        private const string HomeKey = "football.home";
        private const string OpponentKey = "football.opponent";
        private const string HomeKitKey = "football.homekit";
        private const string AwayKitKey = "football.awaykit";
        private const string DifficultyKey = "football.difficulty";
        private const string WeatherKey = "football.weather";
        /// <summary>Mayor valor de <see cref="Weather"/>: 0 al azar y después cada clima (soleado, nublado, lluvia, noche).</summary>
        public const int WeatherOptions = 4;
        private const string IntroKey = "football.teamintro";
        private const string LengthKey = "football.length";
        private const string NamesKey = "football.names";
        private const string SpeedKey = "football.speed";
        private const string ThroughKey = "football.through";
        private const string CrossKey = "football.cross";
        private const string MovesKey = "football.showmoves";
        private const string BigButtonsKey = "football.bigbuttons";
        private const string QualityKey = "football.quality";
        private const string MasterKey = "football.vol.master";
        private const string StadiumKey = "football.vol.stadium";
        private const string EffectsKey = "football.vol.effects";
        private const string MusicKey = "football.vol.music";
        private const string MenuSongsKey = "football.menusongs";
        private const string ResolutionKey = "football.resolution";
        private const string FixedJoystickKey = "football.fixedjoystick";
        private const string OpacityKey = "football.opacity";
        private const string AssistKey = "football.assist";
        private const string CameraKey = "football.camera", CameraDistanceKey = "football.camera.distance";
        private const string DeadZoneKey = "football.deadzone";
        private const string VibrationKey = "football.vibration";
        private const string ShoutKeyPrefix = "football.shout.";
        private static readonly int[] DefaultShouts = { 1, 3, 4, 5 };

        /// <summary>Velocidades del juego: fracción del tiempo real que avanza la simulación.</summary>
        public static readonly float[] Speeds = { 0.6f, 0.75f, 1f };

        /// <summary>Nombres de las velocidades.</summary>
        public static string[] SpeedLabels => _SpeedLabels ?? (_SpeedLabels = Locale.Many("lbl.speed", 3));
        private static string[] _SpeedLabels;

        /// <summary>Controles invertidos para zurdos.</summary>
        public bool LeftHanded;
        /// <summary>Mostrar el panel de depuración.</summary>
        public bool ShowDebug;
        /// <summary>FPS objetivo (30 o 60).</summary>
        public int TargetFps = 30;
        /// <summary>Pantalla completa (solo en el ordenador; en el celular no hace nada). F11 también la alterna.</summary>
        public bool Fullscreen;
        /// <summary>Mostrar los botones táctiles en pantalla durante el partido (en el celular, siempre; en el ordenador, apagados por defecto: se juega con el teclado).</summary>
        public bool ScreenButtons = true;
        /// <summary>Calidad automática: el juego baja la carga gráfica si el dispositivo no sostiene los FPS objetivo (y la sube de a poco si sobra).</summary>
        public bool AutoQuality = true;

        /// <summary>Cabezas importadas de MakeHuman en los jugadores cercanos (más detalle, más triángulos). Apagado de fábrica: el celular de gama baja no las necesita.</summary>
        public bool RealHeads;
        /// <summary>Escalón de carga aprendido en el partido anterior (con qué carga empezar).</summary>
        public int LoadStep;
        /// <summary>Piso aprendido: escalón por debajo del cual la prueba de subir ya fracasó.</summary>
        public int LoadFloor;
        /// <summary>Equipo del jugador (índice en <see cref="TeamCatalog.FriendlyTeams"/>).</summary>
        public int HomeTeam;
        /// <summary>Equipo rival.</summary>
        public int Opponent = 1;
        /// <summary>Camiseta del jugador: 0 titular, 1 alternativa.</summary>
        public int HomeKit;
        /// <summary>Camiseta del rival: 0 titular, 1 alternativa.</summary>
        public int AwayKit = 1;
        /// <summary>Dificultad elegida (0..4).</summary>
        public int Difficulty = 2;
        /// <summary>Muestra la introducción de TV (salida del túnel y foto de los equipos) antes del partido.</summary>
        public bool TeamIntro = true;
        /// <summary>Clima de los amistosos: 0 al azar, 1 despejado, 2 nublado, 3 lluvia.</summary>
        public int Weather;
        /// <summary>Duración elegida (índice en <see cref="TeamCatalog.HalfMinutes"/>).</summary>
        public int Length = 1;
        /// <summary>Qué nombres se muestran sobre los jugadores.</summary>
        public NameMode Names = NameMode.Controlled; // en el teléfono, 22 textos con sombra son caros: por defecto solo el jugador controlado y el que lleva el balón (se puede cambiar en Ajustes)
        /// <summary>Velocidad del juego (índice en <see cref="Speeds"/>).</summary>
        public int Speed = 1;
        /// <summary>Mostrar el botón de pase filtrado.</summary>
        public bool ShowThrough;
        /// <summary>Mostrar el botón de centro.</summary>
        public bool ShowCross;
        /// <summary>Mostrar los botones táctiles de jugadas (regate, pared, cuerpo, pedir, contener y choque).</summary>
        public bool ShowMoves = true;
        /// <summary>Botones grandes.</summary>
        public bool BigButtons;
        /// <summary>Perfil gráfico: 0 bajo, 1 medio, 2 alto (ver <see cref="GraphicsQuality"/>).</summary>
        public int Quality = 1;

        /// <summary>Volumen general (0..4 = 0 %, 25 %, 50 %, 75 %, 100 %).</summary>
        public int MasterVolume = 4;
        /// <summary>Volumen del ambiente de estadio (hinchada).</summary>
        public int StadiumVolume = 3;
        /// <summary>Volumen de la música de los menús.</summary>
        public int MusicVolume = 3;
        /// <summary>Canciones de los menús encendidas (máscara de bits, ver <see cref="MenuMusic"/>).</summary>
        public int MenuSongs = MenuMusic.All;
        /// <summary>Volumen de los efectos (balón, silbato, red, palo).</summary>
        public int EffectsVolume = 4;
        /// <summary>Escala de resolución: 0 la del perfil gráfico, 1 75 %, 2 100 %.</summary>
        public int Resolution;
        /// <summary>Joystick fijo (siempre en el mismo lugar) en lugar de flotante.</summary>
        public bool FixedJoystick;
        /// <summary>Opacidad de los botones táctiles: 0 40 %, 1 55 %, 2 75 %.</summary>
        public int ButtonOpacity = 1;
        /// <summary>Asistencia de pase: 0 según la dificultad, 1 baja, 2 media, 3 alta.</summary>
        public int PassAssist;
        /// <summary>Cámara: 0 transmisión de TV, 1 táctica panorámica, 2 lateral baja, 3 profesional (detrás del controlado).</summary>
        public int CameraMode;
        /// <summary>Distancia de la cámara (índice en <see cref="CameraDistances"/>).</summary>
        public int CameraDistance = DefaultCameraDistance;
        /// <summary>Distancias que se pueden elegir, en porcentaje de la original.</summary>
        public static readonly int[] CameraDistances = { 80, 90, 100, 110, 120, 130, 140, 150, 160, 170 };
        private const int DefaultCameraDistance = 3;
        /// <summary>Multiplicador de distancia elegido.</summary>
        public float CameraDistanceFactor => CameraDistances[Mathf.Clamp(CameraDistance, 0, CameraDistances.Length - 1)] / 100f;
        /// <summary>Texto de una distancia.</summary>
        /// <param name="index">Índice en <see cref="CameraDistances"/>.</param>
        public static string CameraDistanceLabel(int index) => CameraDistances[index] + "%";
        /// <summary>Zona muerta del joystick: índice de <c>ViewTuning.Controls.DeadZones</c> (0 sensible, 1 normal, 2 firme).</summary>
        public int DeadZone = 1;
        /// <summary>Nombres de las zonas muertas.</summary>
        public static string[] DeadZoneLabels => _DeadZoneLabels ?? (_DeadZoneLabels = Locale.Many("lbl.deadzone", 3));
        private static string[] _DeadZoneLabels;

        /// <summary>Etiquetas de volumen.</summary>
        public static readonly string[] VolumeLabels = { "0 %", "25 %", "50 %", "75 %", "100 %" };
        /// <summary>Etiquetas de escala de resolución.</summary>
        public static string[] ResolutionLabels => _resolutionLabels ?? (_resolutionLabels = new[] { Locale.Get("lbl.res0"), "75 %", "100 %" });
        private static string[] _resolutionLabels;
        /// <summary>Etiquetas de opacidad.</summary>
        public static readonly string[] OpacityLabels = { "40 %", "55 %", "75 %" };
        /// <summary>Opacidad de cada nivel.</summary>
        public static readonly float[] Opacities = { 0.4f, 0.55f, 0.75f };
        /// <summary>Etiquetas de la asistencia de pase.</summary>
        public static string[] AssistLabels => _AssistLabels ?? (_AssistLabels = Locale.Many("lbl.assist", 4));
        private static string[] _AssistLabels;
        /// <summary>Valor de la asistencia de cada nivel (el 0 usa la dificultad).</summary>
        public static readonly float[] AssistValues = { -1f, 0.2f, 0.55f, 0.9f };
        /// <summary>Etiquetas de los tipos de cámara.</summary>
        public static readonly string[] CameraLabelKeys = { "camera.broadcast", "camera.tactical", "camera.low", "camera.pro" };

        /// <summary>Nombre de un tipo de cámara en el idioma del teléfono.</summary>
        /// <param name="mode">Tipo de cámara.</param>
        public static string CameraLabel(int mode) => Locale.Get(CameraLabelKeys[mode]);

        /// <summary>Volumen de 0 a 1 de un nivel.</summary>
        public static float Volume(int level) => Mathf.Clamp01(level / 4f);

        /// <summary>Nombres de los perfiles gráficos.</summary>
        /// <summary>Perfiles gráficos que se ofrecen: bajo, medio y alto; en ordenador también «PC».</summary>
        public static string[] QualityLabels => _QualityLabels ?? (_QualityLabels = Locale.Many("lbl.quality", Application.isMobilePlatform ? 3 : 4));
        private static string[] _QualityLabels;
        /// <summary>Vibración en goles y palos (solo teléfono).</summary>
        public bool Vibration = true;

        /// <summary>
        /// Las cuatro órdenes del director técnico que se dan en pleno partido con la cruceta del mando (arriba, abajo, izquierda, derecha) o las teclas 3 a 6:
        /// cada una es un valor de <c>TouchlineShout</c> (0 = ninguna).
        /// </summary>
        public readonly int[] ShoutSlots = { DefaultShouts[0], DefaultShouts[1], DefaultShouts[2], DefaultShouts[3] };

        /// <summary>Fracción del tiempo real que avanza la simulación.</summary>
        public float SpeedFactor => Speeds[Mathf.Clamp(Speed, 0, Speeds.Length - 1)];

        /// <summary>Lee los ajustes guardados.</summary>
        public static GameSettings Load()
        {
            int teams = TeamCatalog.FriendlyTeams.Length;
            var s = new GameSettings
            {
                LeftHanded = PlayerPrefs.GetInt(LeftKey, 0) == 1,
                ShowDebug = PlayerPrefs.GetInt(DebugKey, 0) == 1,
                TargetFps = PlayerPrefs.GetInt(FpsKey, 30),
                AutoQuality = PlayerPrefs.GetInt(AutoQualityKey, 1) == 1,
                RealHeads = PlayerPrefs.GetInt(RealHeadsKey, 0) == 1,
                Fullscreen = PlayerPrefs.GetInt(FullscreenKey, 0) == 1,
                ScreenButtons = PlayerPrefs.GetInt(ScreenButtonsKey, Application.isMobilePlatform ? 1 : 0) == 1,
                LoadStep = Mathf.Max(0, PlayerPrefs.GetInt(LoadStepKey, 0)),
                LoadFloor = Mathf.Max(0, PlayerPrefs.GetInt(LoadFloorKey, 0)),
                HomeTeam = Mathf.Clamp(PlayerPrefs.GetInt(HomeKey, 0), 0, teams - 1),
                Opponent = Mathf.Clamp(PlayerPrefs.GetInt(OpponentKey, 1), 0, teams - 1),
                HomeKit = Mathf.Clamp(PlayerPrefs.GetInt(HomeKitKey, 0), 0, 1),
                AwayKit = Mathf.Clamp(PlayerPrefs.GetInt(AwayKitKey, 1), 0, 1),
                Difficulty = Mathf.Clamp(PlayerPrefs.GetInt(DifficultyKey, 2), 0, TeamCatalog.DifficultyLabels.Length - 1),
                Weather = Mathf.Clamp(PlayerPrefs.GetInt(WeatherKey, 0), 0, WeatherOptions),
                TeamIntro = PlayerPrefs.GetInt(IntroKey, 1) == 1,
                Length = Mathf.Clamp(PlayerPrefs.GetInt(LengthKey, 1), 0, TeamCatalog.HalfMinutes.Length - 1),
                Names = (NameMode)Mathf.Clamp(PlayerPrefs.GetInt(NamesKey, (int)NameMode.Controlled), 0, 2),
                Speed = Mathf.Clamp(PlayerPrefs.GetInt(SpeedKey, 1), 0, Speeds.Length - 1),
                ShowThrough = PlayerPrefs.GetInt(ThroughKey, 0) == 1,
                ShowMoves = PlayerPrefs.GetInt(MovesKey, 1) == 1,
                ShowCross = PlayerPrefs.GetInt(CrossKey, 0) == 1,
                BigButtons = PlayerPrefs.GetInt(BigButtonsKey, 0) == 1,
                Quality = Mathf.Clamp(PlayerPrefs.GetInt(QualityKey, DefaultQuality()), 0, QualityLabels.Length - 1),
                MasterVolume = Mathf.Clamp(PlayerPrefs.GetInt(MasterKey, 4), 0, 4),
                StadiumVolume = Mathf.Clamp(PlayerPrefs.GetInt(StadiumKey, 3), 0, 4),
                MusicVolume = Mathf.Clamp(PlayerPrefs.GetInt(MusicKey, 3), 0, 4),
                MenuSongs = PlayerPrefs.GetInt(MenuSongsKey, MenuMusic.All) & MenuMusic.All,
                EffectsVolume = Mathf.Clamp(PlayerPrefs.GetInt(EffectsKey, 4), 0, 4),
                Resolution = Mathf.Clamp(PlayerPrefs.GetInt(ResolutionKey, 0), 0, 2),
                FixedJoystick = PlayerPrefs.GetInt(FixedJoystickKey, 0) == 1,
                ButtonOpacity = Mathf.Clamp(PlayerPrefs.GetInt(OpacityKey, 1), 0, 2),
                PassAssist = Mathf.Clamp(PlayerPrefs.GetInt(AssistKey, 0), 0, 3),
                CameraMode = Mathf.Clamp(PlayerPrefs.GetInt(CameraKey, 0), 0, CameraLabelKeys.Length - 1),
                CameraDistance = Mathf.Clamp(PlayerPrefs.GetInt(CameraDistanceKey, DefaultCameraDistance), 0, CameraDistances.Length - 1),
                DeadZone = Mathf.Clamp(PlayerPrefs.GetInt(DeadZoneKey, 1), 0, DeadZoneLabels.Length - 1),
                Vibration = PlayerPrefs.GetInt(VibrationKey, 1) == 1
            };

            for (int i = 0; i < s.ShoutSlots.Length; i++)
            {
                s.ShoutSlots[i] = Mathf.Clamp(PlayerPrefs.GetInt(ShoutKeyPrefix + i, DefaultShouts[i]), 0, ShoutKinds - 1);
            }

            if (s.Opponent == s.HomeTeam)
            {
                s.Opponent = (s.HomeTeam + 1) % teams;
            }

            return s;
        }

        /// <summary>
        /// Perfil gráfico de la primera vez: medio en el celular y en una PC con placa de video propia; bajo en una PC con gráficos integrados de Intel (por ejemplo, una HD Graphics 4000),
        /// donde la calidad media quizá no sostenga los FPS. Se puede cambiar en Ajustes.
        /// </summary>
        public static int DefaultQuality()
        {
            if (Application.isMobilePlatform)
            {
                return 1;
            }

            string gpu = SystemInfo.graphicsDeviceName ?? string.Empty;
            bool integratedIntel = gpu.IndexOf("Intel", StringComparison.OrdinalIgnoreCase) >= 0 && gpu.IndexOf("Arc", StringComparison.OrdinalIgnoreCase) < 0;
            return integratedIntel ? 1 : GraphicsQuality.PcLevel; // con placa de video propia, el perfil PC; con la integrada de Intel, medio (la calidad automática baja sola si no alcanza)
        }

        /// <summary>Guarda los ajustes.</summary>
        public void Save()
        {
            PlayerPrefs.SetInt(LeftKey, LeftHanded ? 1 : 0);
            PlayerPrefs.SetInt(DebugKey, ShowDebug ? 1 : 0);
            PlayerPrefs.SetInt(FpsKey, TargetFps);
            PlayerPrefs.SetInt(AutoQualityKey, AutoQuality ? 1 : 0);
            PlayerPrefs.SetInt(RealHeadsKey, RealHeads ? 1 : 0);
            PlayerPrefs.SetInt(FullscreenKey, Fullscreen ? 1 : 0);
            PlayerPrefs.SetInt(ScreenButtonsKey, ScreenButtons ? 1 : 0);
            PlayerPrefs.SetInt(LoadStepKey, LoadStep);
            PlayerPrefs.SetInt(LoadFloorKey, LoadFloor);
            PlayerPrefs.SetInt(HomeKey, HomeTeam);
            PlayerPrefs.SetInt(OpponentKey, Opponent);
            PlayerPrefs.SetInt(HomeKitKey, HomeKit);
            PlayerPrefs.SetInt(AwayKitKey, AwayKit);
            PlayerPrefs.SetInt(DifficultyKey, Difficulty);
            PlayerPrefs.SetInt(WeatherKey, Weather);
            PlayerPrefs.SetInt(IntroKey, TeamIntro ? 1 : 0);
            PlayerPrefs.SetInt(LengthKey, Length);
            PlayerPrefs.SetInt(NamesKey, (int)Names);
            PlayerPrefs.SetInt(SpeedKey, Speed);
            PlayerPrefs.SetInt(ThroughKey, ShowThrough ? 1 : 0);
            PlayerPrefs.SetInt(MovesKey, ShowMoves ? 1 : 0);
            PlayerPrefs.SetInt(CrossKey, ShowCross ? 1 : 0);
            PlayerPrefs.SetInt(BigButtonsKey, BigButtons ? 1 : 0);
            PlayerPrefs.SetInt(QualityKey, Quality);
            PlayerPrefs.SetInt(MasterKey, MasterVolume);
            PlayerPrefs.SetInt(StadiumKey, StadiumVolume);
            PlayerPrefs.SetInt(MusicKey, MusicVolume);
            PlayerPrefs.SetInt(MenuSongsKey, MenuSongs);
            PlayerPrefs.SetInt(EffectsKey, EffectsVolume);
            PlayerPrefs.SetInt(ResolutionKey, Resolution);
            PlayerPrefs.SetInt(FixedJoystickKey, FixedJoystick ? 1 : 0);
            PlayerPrefs.SetInt(OpacityKey, ButtonOpacity);
            PlayerPrefs.SetInt(AssistKey, PassAssist);
            PlayerPrefs.SetInt(CameraKey, CameraMode);
            PlayerPrefs.SetInt(CameraDistanceKey, CameraDistance);
            PlayerPrefs.SetInt(DeadZoneKey, DeadZone);
            PlayerPrefs.SetInt(VibrationKey, Vibration ? 1 : 0);
            for (int i = 0; i < ShoutSlots.Length; i++)
            {
                PlayerPrefs.SetInt(ShoutKeyPrefix + i, ShoutSlots[i]);
            }

            PlayerPrefs.Save();
        }
    }
}
