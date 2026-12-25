using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Football.Core.MatchCore;
using Football.Core.Domain;

namespace Football.Game
{
    /// <summary>
    /// Dibuja el partido con figuras simples generadas por código (el arte definitivo se enchufará después sin tocar la
    /// lógica). Convierte las coordenadas del motor a Unity: X→X, Y→Z, Z (altura)→Y. Cámara de transmisión lateral alta.
    /// </summary>
    public sealed partial class MatchView
    {
        private readonly List<Mesh> _meshes = new List<Mesh>();
        private MatchOfficials _officials;     // árbitro, asistentes y directores técnicos
        private const float LineWidth = 0.22f; // más ancha que la real (0,12 m) para que se vea de lejos sin antialiasing
        private const float LineHeight = 0.035f; // capas separadas lo suficiente para que no parpadeen de lejos
        private const float StripeHeight = 0.02f;
        private const int CircleSegments = 40;
        private const int StripeCount = 14;
        private const float GrassMargin = 2.5f;
        private const float ApronOverlap = 0.05f; // lo justo para que no quede una rendija entre la pista y el césped
        private static readonly Color TrackColor = new Color(0.07f, 0.3f, 0.78f);   // pista azul vivo
        private const float BallVisualSize = 0.3f;
        private static float CameraHeight => ViewTuning.Current.Camera.Height;
        private static float CameraDistance => ViewTuning.Current.Camera.Distance;
        private static float CameraFollowX => ViewTuning.Current.Camera.FollowX;
        private static float CameraFollowZ => ViewTuning.Current.Camera.FollowZ; // sigue casi del todo a lo ancho: así se ven las dos líneas laterales
        private static float CameraEdgeMargin => ViewTuning.Current.Camera.EdgeMargin; // distancia al fondo donde la cámara deja de avanzar (cancha grande)
        private const float FullPitchWidth = 68f;
        private const float MinCameraScale = 0.45f;
        private const float WallHeight = 1.1f;
        private static float CameraFollowSpeed => ViewTuning.Current.Camera.FollowSpeed;
        private static float CameraFov => ViewTuning.Current.Camera.Fov;
        private const float ArrowHeight = 2.7f;
        private const float ArrowBob = 0.12f;
        private const float ReferenceTopSpeed = 9f;
        private const float BoardDistance = 4f;
        private const float BoardHeight = 0.9f;
        private const float GoalDepth = 1.6f;

        /// <summary>Tonos de piel (jugadores, hinchas y DT).</summary>
        public static readonly Color[] SkinTones =
        {
            new Color(0.96f, 0.80f, 0.69f), new Color(0.87f, 0.67f, 0.51f), new Color(0.76f, 0.57f, 0.42f),
            new Color(0.55f, 0.38f, 0.26f), new Color(0.36f, 0.24f, 0.17f)
        };

        /// <summary>Colores de pelo.</summary>
        public static readonly Color[] HairColors =
        {
            new Color(0.07f, 0.06f, 0.05f), new Color(0.2f, 0.12f, 0.07f), new Color(0.35f, 0.22f, 0.12f),
            new Color(0.78f, 0.63f, 0.32f), new Color(0.5f, 0.24f, 0.1f)
        };

        private readonly GameObject _root;
        private readonly Pitch _pitch;
        private const float NameHeight = 2.15f;

        private readonly PlayerModel[] _players;
        private readonly BodyLanguage _language;
        private readonly Vector3[] _heads;
        private readonly bool[] _visible;
        private readonly int _perTeam;
        private readonly float _cameraScale;
        private Camera _camera;
        private Transform _ball;
        private Transform _ballShadow;
        private Transform _controlArrow;
        private Transform _controlRing;
        private Transform _targetRing;
        private Transform _switchRing;
        private Transform _aimShaft, _aimHead;
        private Renderer _aimShaftRenderer, _aimHeadRenderer;
        private readonly Material[] _aimMaterials = new Material[3];
        private bool _setPieceView;
        private int _cutsSeen;
        private bool _cornerView;
        private float _cornerEnd, _cornerSide;
        private float _setPieceX, _setPieceY;
        private const float AimBaseLength = 3f;
        private const float AimChargeLength = 9f;
        private const float AimWidth = 0.35f;
        private static float SetPieceLookAhead => ViewTuning.Current.Camera.SetPieceLookAhead;
        private static float SetPieceZoom => ViewTuning.Current.Camera.SetPieceZoom;
        private TrailRenderer _trail;
        private readonly Transform[] _netBack = new Transform[2];
        private readonly Vector3[] _netRest = new Vector3[2];
        private readonly float[] _netBulge = new float[2];
        private readonly float[] _netVelocity = new float[2];
        private float _shake;
        private float _introTime = float.MaxValue, _introDuration;
        private int _focusPlayer = -1;

        private const float NetBulgeDepth = 0.7f;
        private const float NetSpring = 18f;
        private const float NetDamping = 4f;
        private const float ShakeDecay = 6f;
        private const float ShakeFrequency = 37f;
        private const float IntroHeight = 70f;
        private static float FocusZoom => ViewTuning.Current.Camera.FocusZoom;
        private Confetti _confetti;
        private readonly KitColors _homeKit, _awayKit;
        private readonly StadiumLook _look;
        private Rain _rain;
        private readonly string _hostName;      // nombre corto del club local (banderones y carteles del estadio)
        private readonly string _hostClub;      // nombre completo (telón y banderas pintadas)
        private readonly KitColors[] _hostKits;   // camiseta titular y suplente del dueño de casa: los colores de todo el público
        private readonly int[] _shirtNumbers;
        private readonly string[] _shirtNames;
        private const float LodHysteresis = 2f;
        private GrassBurst _grass;
        /// <summary>Cantidad de peinados distintos.</summary>
        public const int HairStyles = 10;
        private const float HoldBallHeight = 0.5f;
        private const float HoldThrowMaxSpeed = 0.6f;  // el que saca de banda solo levanta el balón cuando ya está quieto
        private float _zoom = 1f;
        private float _lookAheadX;
        private float _lookAheadZ;
        private float _ballSpeed, _ballVelocityX, _ballVelocityY;
        private bool _ballLoose;
        private readonly float _tickRate;

        private const float RingPulseSpeed = 5f;
        private const float RingPulseAmount = 0.12f;
        private const float RingSpinDegrees = 60f;
        private const float TrailMinSpeed = 14f;      // m/s: solo los balones rápidos dejan estela
        private const float TrailSeconds = 0.18f;
        private static float ZoomOut => ViewTuning.Current.Camera.ZoomOut;           // balón largo o en el medio: se ve más campo
        private static float ZoomIn => ViewTuning.Current.Camera.ZoomIn;            // en el último tercio: más cerca para definir
        private static float ZoomLongBallSpeed => ViewTuning.Current.Camera.ZoomLongBallSpeed;
        private static float ZoomSpeed => ViewTuning.Current.Camera.ZoomSpeed;
        private static float LookAheadSeconds => ViewTuning.Current.Camera.LookAheadSeconds;   // la cámara se adelanta hacia donde corre el poseedor
        private static float LookAheadMax => ViewTuning.Current.Camera.LookAheadMax;

        private float _cameraX;
        private float _cameraZ;
        private float _clock;
        private Vector3 _lastBall;

        /// <summary>Errores ocurridos al construir la escena (vacío si todo fue bien).</summary>
        public string BuildErrors { get; private set; } = string.Empty;

        /// <summary>Crea toda la escena del partido.</summary>
        /// <param name="pitch">Geometría del campo.</param>
        /// <param name="homeKit">Equipación del local.</param>
        /// <param name="awayKit">Equipación del visitante.</param>
        /// <param name="playersPerTeam">Jugadores por equipo (11, o 3 en la cancha cerrada).</param>
        /// <param name="tickRate">Pasos por segundo del motor (para medir la velocidad del balón entre instantáneas).</param>
        /// <param name="look">Público (ocupación), anillos de tribuna y obras del estadio; sin indicar, estadio lleno.</param>
        /// <param name="shirtNumbers">Dorsales por jugador (opcional).</param>
        /// <param name="shirtNames">Nombres por jugador, en el mismo orden que los dorsales (opcional): en la espalda va el apellido.</param>
        /// <param name="hostName">Nombre del dueño de casa (carteles).</param>
        /// <param name="homeKeeper">El primer equipo tiene arquero (en el 3 contra 3 no: nadie viste de arquero).</param>
        /// <param name="awayKeeper">El segundo equipo tiene arquero.</param>
        /// <param name="hostClub">Nombre completo del dueño de casa (telón y banderas); sin indicar, <paramref name="hostName"/>.</param>
        /// <param name="hostKits">Camisetas titular y suplente del dueño de casa (el público solo lleva esos colores); sin indicar, la que viste en el partido.</param>
        /// <param name="hostIsSecondTeam">El dueño de casa es el segundo equipo (el usuario juega de visitante en el modo carrera): la tribuna y los carteles llevan sus colores.</param>
        public MatchView(Pitch pitch, KitColors homeKit, KitColors awayKit, int playersPerTeam, int tickRate, StadiumLook? look = null, int[] shirtNumbers = null,
            bool hostIsSecondTeam = false, KitColors[] hostKits = null, string[] shirtNames = null, string hostName = null, bool homeKeeper = true, bool awayKeeper = true, string hostClub = null)
        {
            _hostName = hostName ?? string.Empty;
            _hostClub = hostClub ?? _hostName;
            _homeKeeper = homeKeeper;
            _awayKeeper = awayKeeper;
            _hostKits = hostKits != null && hostKits.Length > 0 ? hostKits : null;
            _hostIsSecondTeam = hostIsSecondTeam;
            _look = look ?? StadiumLook.Full;
            _shirtNumbers = shirtNumbers;
            _shirtNames = shirtNames;
            _pitch = pitch;
            _tickRate = tickRate;
            _homeKit = homeKit;
            _awayKit = awayKit;
            KitColors host = hostIsSecondTeam ? awayKit : homeKit, guest = hostIsSecondTeam ? homeKit : awayKit;
            _ledColors = new[] { host.Shirt, new Color(0.95f, 0.95f, 0.95f), guest.Shirt, new Color(0.1f, 0.6f, 0.95f), host.Secondary };
            _perTeam = playersPerTeam;
            _players = new PlayerModel[2 * playersPerTeam];
            _language = new BodyLanguage(_players.Length, playersPerTeam);
            _heads = new Vector3[_players.Length];
            _visible = new bool[_players.Length];
            // En una cancha más chica la cámara se acerca en proporción (con un mínimo para ver todo el ancho).
            _cameraScale = Mathf.Clamp(pitch.Width / FullPitchWidth, MinCameraScale, 1f);
            _root = new GameObject("MatchView");
            Safe("cámara", () => _camera = CreateCamera());
            Safe("campo", BuildPitch);
            Safe("porterías", BuildGoals);
            Safe("estadio", BuildStadium);
            Safe("agrupado", FlushStatic);
            Safe("jugadores", () => BuildPlayers(homeKit, awayKit));
            Safe("arbitros", () => _officials = _pitch.Config.Walls ? null : new MatchOfficials(_root.transform, _meshes, _pitch.HalfLength, _pitch.HalfWidth, homeKit, awayKit, UpdateDetail));
            Safe("balón", BuildBall);
            Safe("indicadores", BuildIndicators);
            Safe("terrones", () => _grass = new GrassBurst(_root.transform));
            Safe("lluvia", () =>
            {
                if (_look.Weather == MatchWeather.Rain)
                {
                    _rain = new Rain(_root.transform, _meshes);
                }
            });
            Safe("papelitos", () => _confetti = new Confetti(_root.transform, pitch.HalfLength, pitch.HalfWidth,
                new[] { homeKit.Shirt, awayKit.Shirt, Color.white }, _meshes));
            Safe("humo", BuildCrowdEffects);
        }

        private void Safe(string step, System.Action action)
        {
            try
            {
                action();
            }
            catch (System.Exception e)
            {
                BuildErrors += step + ": " + e.GetType().Name + " - " + e.Message + "\n";
                Debug.LogException(e);
            }
        }

        private Camera CreateCamera()
        {
            // La cámara de los menús se apaga mientras dure el partido (la escena de plantilla ya se apagó al arrancar).
            if (GameRoot.MenuCamera != null)
            {
                GameRoot.MenuCamera.enabled = false;
            }

            var go = new GameObject("CamaraPartido");
            go.transform.SetParent(_root.transform, false);
            go.tag = "MainCamera";
            var cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            StadiumTuning sky = ViewTuning.Current.Stadium;
            cam.backgroundColor = _look.Weather == MatchWeather.Night ? sky.SkyNight : _look.Weather == MatchWeather.Rain ? sky.SkyRain
                : _look.Weather == MatchWeather.Cloudy ? sky.SkyCloudy : sky.SkySunny; // el cielo según el clima (se ve sobre las tribunas)
            cam.fieldOfView = CameraFov;
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 300f;
            cam.allowHDR = false;
            cam.allowMSAA = true; // el suavizado se activa o no desde Ajustes (GraphicsQuality)
            cam.targetDisplay = 0;
            return cam; // el AudioListener único está en la cámara de los menús
        }

        // Piezas fijas (carteles, gradas, paredes, arcos): se juntan en una malla por color al terminar de construir.
        private Dictionary<Color, MeshMerge> _static = new Dictionary<Color, MeshMerge>();

        /// <summary>Anota una pieza que nunca se mueve; se dibuja junto con las demás del mismo color.</summary>
        private void StaticShape(string name, Mesh mesh, Color color, Vector3 position, Vector3 scale) =>
            StaticShape(name, mesh, color, position, scale, Quaternion.identity);

        private void StaticShape(string name, Mesh mesh, Color color, Vector3 position, Vector3 scale, Quaternion rotation)
        {
            if (_look.Weather == MatchWeather.Night && !IsLightSource(name))
            {
                color = NightColor(color, IsBanner(name) ? NightBanners : NightStands);
            }

            if (!_static.TryGetValue(color, out MeshMerge batch))
            {
                batch = new MeshMerge();
                _static[color] = batch;
            }

            batch.Add(mesh, position, rotation, scale, color);
        }

        /// <summary>Crea un objeto por color con todas las piezas fijas: de unas 40 llamadas de dibujo a menos de 10.</summary>
        private void FlushStatic() => FlushStatic(_root.transform);

        private void FlushStatic(Transform parent)
        {
            foreach (KeyValuePair<Color, MeshMerge> batch in _static)
            {
                Mesh mesh = batch.Value.Build();
                _meshes.Add(mesh);
                _staticTriangles += (int)(mesh.GetIndexCount(0) / 3);
                var go = new GameObject("Fijo");
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = Materials.Get(batch.Key);
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            _static.Clear();
        }

        private Transform Shape(string name, Mesh mesh, Color color, Vector3 position, Vector3 scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Materials.Get(color);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go.transform;
        }

        private static Vector3 ToUnity(float x, float y, float height) => new Vector3(x, height, y);

        private static float ToEngineX(Vector3 unity) => unity.x;

        private static float ToEngineY(Vector3 unity) => unity.z;

        // ---- Campo y estadio ---------------------------------------------------------------------------------------

        private const float RainDarken = 0.78f, CloudDarken = 0.93f;
        private const float NightGrass = 0.62f, NightStands = 0.5f, NightBanners = 0.85f, NightCrowdLight = 0.6f, NightCrowdAmbient = 0.2f;
        private static readonly Vector3 NightTone = new Vector3(0.9f, 1f, 1.25f);   // de noche todo vira al azul (rojo y verde un poco más bajos que el azul)

        /// <summary>Oscurece un color con el tinte azulado de la noche (no toca el alfa).</summary>
        private static Color NightColor(Color color, float level) =>
            new Color(Mathf.Min(1f, color.r * level * NightTone.x), Mathf.Min(1f, color.g * level * NightTone.y), Mathf.Min(1f, color.b * level * NightTone.z), 1f);

        /// <summary>Las lámparas y las luces del techo no se oscurecen de noche: son la fuente de luz.</summary>
        private static bool IsLightSource(string name) => name == "Lampara" || name == "LuzTecho" || name == "PantallaTexto";

        /// <summary>Los banderones, trapos y cintas se oscurecen menos de noche: los iluminan los focos.</summary>
        private static bool IsBanner(string name) => name == "Telon" || name == "Trapo" || name == "Cinta" || name == "Bandera";

        /// <summary>Césped según el clima: mojado y más oscuro con lluvia (las franjas casi no se distinguen), algo apagado con el cielo nublado.</summary>
        private Color WetTint(Color color)
        {
            switch (_look.Weather)
            {
                case MatchWeather.Rain:
                    Color wet = color * RainDarken;
                    wet.a = 1f;
                    return wet;
                case MatchWeather.Cloudy:
                    Color dull = color * CloudDarken;
                    dull.a = 1f;
                    return dull;
                case MatchWeather.Night:
                    return NightColor(color, NightGrass);
                default:
                    return color;
            }
        }

        /// <summary>
        /// Césped con vida: una sola malla con la textura procedural de <see cref="PitchTexture"/> (franjas de corte suaves, manchones de sol y sombra, veta del
        /// pasto y zonas gastadas frente a los arcos, en los puntos penales y en el medio). Una malla y un material: barato para el A13. La cancha cerrada
        /// de 3 contra 3 es de piso liso y usa el verde base. Si la textura falla, queda ese verde liso.
        /// </summary>
        private void BuildGrass(float halfL, float halfW)
        {
            PitchTuning t = ViewTuning.Current.Pitch;
            float y = StripeHeight * 0.5f;
            if (_pitch.Config.Walls)
            {
                // Cancha cerrada: césped sintético con la textura de la jaula (se repite cada pocos metros); sin textura, el verde liso de siempre.
                if (!AddTiledFloor("Cesped", CourtGrassResource, -halfL - GrassMargin, -halfW - GrassMargin, halfL + GrassMargin, halfW + GrassMargin, y, CourtGrassMeters))
                {
                    var flat = new MeshBuilder();
                    flat.Quad(-halfL - GrassMargin, -halfW - GrassMargin, halfL + GrassMargin, halfW + GrassMargin, y);
                    AddMesh("Cesped", flat, WetTint(t.Base));
                }

                return;
            }

            Texture2D texture = null;
            try
            {
                texture = PitchTexture.Get(t, new PitchTexture.Layout
                {
                    HalfLength = halfL, HalfWidth = halfW, Margin = GrassMargin, GoalHalfWidth = _pitch.GoalHalfWidth, PenaltySpotDistance = _pitch.Config.PenaltySpotDistance
                });
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("No se pudo generar la textura del césped (" + e.Message + "); queda el verde liso.");
            }

            Material grass = texture != null ? Materials.GetTextured(texture, WetTint(Color.white)) : null;
            if (grass == null)
            {
                var flat = new MeshBuilder();
                flat.Quad(-halfL - GrassMargin, -halfW - GrassMargin, halfL + GrassMargin, halfW + GrassMargin, y);
                AddMesh("Cesped", flat, WetTint(t.Base));
                return;
            }

            float x0 = -halfL - GrassMargin, x1 = halfL + GrassMargin, z0 = -halfW - GrassMargin, z1 = halfW + GrassMargin;
            var mesh = new Mesh();
            mesh.SetVertices(new List<Vector3> { new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0) });
            mesh.SetUVs(0, new List<Vector2> { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) });
            mesh.SetTriangles(new List<int> { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.RecalculateBounds();
            _meshes.Add(mesh);
            var go = new GameObject("Cesped");
            go.transform.SetParent(_root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = grass;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private void BuildPitch()
        {
            float halfL = _pitch.HalfLength;
            float halfW = _pitch.HalfWidth;

            // Pista perimetral azul vivo alrededor del césped (como en los estadios de TV) y una franja de césped hasta las
            // líneas: el límite del campo se lee al instante aunque la cámara esté lejos.
            var apron = new MeshBuilder();
            // Es un marco, no un piso entero: debajo del césped quedaban a milímetros y a veces se veía la pista en lugar del pasto.
            float outX = halfL + 12f, outZ = halfW + 10f, inX = halfL + GrassMargin - ApronOverlap, inZ = halfW + GrassMargin - ApronOverlap;
            apron.Quad(-outX, inZ, outX, outZ, 0f);
            apron.Quad(-outX, -outZ, outX, -inZ, 0f);
            apron.Quad(-outX, -inZ, -inX, inZ, 0f);
            apron.Quad(inX, -inZ, outX, inZ, 0f);
            AddMesh("Pista", apron, _look.Weather == MatchWeather.Night ? NightColor(TrackColor, NightGrass) : TrackColor);

            BuildGrass(halfL, halfW);

            var lines = new MeshBuilder();
            Rectangle(lines, -halfL, -halfW, halfL, halfW);
            lines.Stroke(new Vector2(0f, -halfW), new Vector2(0f, halfW), LineWidth, LineHeight);
            Circle(lines, Vector2.zero, _pitch.Config.CenterCircleRadius);
            for (int end = -1; end <= 1; end += 2)
            {
                float goalLine = end * halfL;
                float areaX = end * (halfL - _pitch.Config.PenaltyAreaDepth);
                float boxX = end * (halfL - _pitch.Config.GoalAreaDepth);
                Rectangle(lines, Mathf.Min(goalLine, areaX), -_pitch.Config.PenaltyAreaHalfWidth,
                    Mathf.Max(goalLine, areaX), _pitch.Config.PenaltyAreaHalfWidth);
                if (_pitch.Config.GoalAreaDepth > 0f)
                {
                    float boxY = _pitch.Config.GoalAreaHalfWidth;
                    Rectangle(lines, Mathf.Min(goalLine, boxX), -boxY, Mathf.Max(goalLine, boxX), boxY);
                }
                float spotX = end * (halfL - _pitch.Config.PenaltySpotDistance);
                lines.Quad(spotX - 0.15f, -0.15f, spotX + 0.15f, 0.15f, LineHeight);
            }

            lines.Quad(-0.15f, -0.15f, 0.15f, 0.15f, LineHeight);
            AddMesh("Lineas", lines, new Color(0.95f, 0.97f, 0.95f));
        }

        private void BuildStadium()
        {
            if (_pitch.Config.Walls)
            {
                BuildWalls();
            }

            bool walls = _pitch.Config.Walls;
            float boardDistance = walls ? 0f : BoardDistance;
            float halfL = _pitch.HalfLength + boardDistance;
            float halfW = _pitch.HalfWidth + boardDistance;
            if (!walls)
            {
                BuildLedBoards(halfL, halfW); // en la cancha cerrada las paredes hacen de carteles
            }

            // Gradas escalonadas detrás de los carteles: cada anillo son escalones que suben (cemento en tonos por anillo), con pasillos oscuros,
            // un muro al fondo y, en los estadios de dos anillos o más, techo sobre los últimos escalones.
            Color[] tiers = { new Color(0.36f, 0.37f, 0.41f), new Color(0.3f, 0.32f, 0.38f), new Color(0.41f, 0.41f, 0.44f), new Color(0.33f, 0.34f, 0.4f) };
            for (int i = 0; i < tiers.Length && CrowdAtlas.Available; i++)
            {
                tiers[i] = Color.Lerp(Color.black, tiers[i], Fans.StepShade); // entre tanta gente al cemento le llega poca luz
            }

            int built = Mathf.Clamp(_look.Tiers, 1, tiers.Length);
            BuildStands(halfL, halfW, built, tiers);
            BuildFloodlights(halfL, halfW, StandFront + built * StepsPerTier * StepDepth + TowerGap);

            if (!walls)
            {
                BuildBigScreens(halfL, built);
                BuildCrowd(halfL, halfW, built);
                BuildBenchesAndPhotographers(_pitch.HalfLength, _pitch.HalfWidth);
                BuildNearStand(halfL, halfW, built, tiers);
                if (_look.StandsWork)
                {
                    BuildScaffolding(halfL, halfW, built);
                }
            }
        }

        private const float ScreenWidth = 13f, ScreenHeight = 5.4f, ScreenThickness = 0.5f, ScreenFrame = 0.5f, ScreenLift = 0.8f, ScreenBehind = 0.5f;
        private const int ScreenCrestWidth = 13, ScreenCrestHeight = 15;
        private const float ScreenCrestShare = 0.6f, ScreenFaceGap = 0.05f, ScreenPlateCell = 0.14f, ScreenPlateDrop = 0.15f;
        private const float ScreenPulseSpeed = 0.6f, ScreenFlashSpeed = 9f;
        private static readonly Color ScreenDark = new Color(0.05f, 0.09f, 0.2f), ScreenBright = new Color(0.1f, 0.34f, 0.62f), ScreenFrameColor = new Color(0.07f, 0.07f, 0.09f);
        private Material _screenMaterial;
        private float _screenClock;

        /// <summary>
        /// Una pantalla gigante sobre cada cabecera, detrás del techo (o del muro si no hay techo): marco y patas fijos y la imagen en un material propio
        /// cuyo color late despacio y destella en blanco cuando hay un gol (<see cref="BeginCelebration"/>).
        /// </summary>
        private void BuildBigScreens(float halfL, int built)
        {
            int steps = built * StepsPerTier;
            float back = StandFront + steps * StepDepth + WallThickness + ScreenBehind;
            float bottom = StepTop(steps - 1) + (built >= RoofMinTiers ? RoofClearance : WallExtraHeight) + ScreenLift;
            var image = new MeshMerge();
            KitColors kit = _hostKits != null ? _hostKits[0] : (_hostIsSecondTeam ? _awayKit : _homeKit);
            string clubName = BannerArt.Normalize(_hostName);
            var crestArt = new BannerArt(ScreenCrestWidth, ScreenCrestHeight, Color.black);
            crestArt.Shield(0, 0, ScreenCrestWidth, ScreenCrestHeight, kit);
            ShapeSink textSink = FixedSink("PantallaTexto");
            BannerArt crest = crestArt, plate = StandDecor.NamePlate(kit, clubName);
            for (int end = -1; end <= 1; end += 2)
            {
                float x = end * (halfL + back);
                float y = bottom + ScreenHeight * 0.5f;
                image.Add(MeshKit.Box, new Vector3(x - end * ScreenThickness * 0.5f, y, 0f), Quaternion.identity, new Vector3(ScreenThickness * 0.5f, ScreenHeight, ScreenWidth), Color.white);
                StaticShape("MarcoPantalla", MeshKit.Box, ScreenFrameColor, new Vector3(x + end * ScreenThickness * 0.25f, y, 0f), new Vector3(ScreenThickness, ScreenHeight + 2f * ScreenFrame, ScreenWidth + 2f * ScreenFrame));
                for (int leg = -1; leg <= 1; leg += 2)
                {
                    StaticShape("PataPantalla", MeshKit.Box, ScreenFrameColor, new Vector3(x + end * ScreenThickness * 0.25f, bottom * 0.5f, leg * ScreenWidth * 0.4f), new Vector3(ScreenThickness, bottom, ScreenFrame));
                }

                // Escudo del club sobre la imagen y, debajo, un cartel con su nombre.
                float face = x - end * (ScreenThickness * 0.5f + ScreenFaceGap);
                StandDecor.OnWall(textSink, crest, ScreenHeight * ScreenCrestShare / crest.Height, new Vector3(face, y, 0f), false, -end);
                StandDecor.OnWall(textSink, plate, ScreenPlateCell, new Vector3(face, bottom - ScreenFrame - ScreenPlateDrop - plate.Height * ScreenPlateCell * 0.5f, 0f), false, -end);
            }

            Mesh mesh = image.Build();
            _meshes.Add(mesh);
            var go = new GameObject("Pantallas");
            go.transform.SetParent(_root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            _screenMaterial = new Material(Materials.Get(Color.white)); // material propio: su color se anima
            _screenMaterial.color = ScreenDark;
            renderer.sharedMaterial = _screenMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private void UpdateBigScreens(float deltaTime)
        {
            if (_screenMaterial == null)
            {
                return;
            }

            _screenClock += deltaTime;
            Color color = Color.Lerp(ScreenDark, ScreenBright, 0.5f + 0.5f * Mathf.Sin(_screenClock * ScreenPulseSpeed));
            if (_cheerTimer > 0f)
            {
                color = Color.Lerp(color, Color.white, Mathf.Abs(Mathf.Sin(_cheerTimer * ScreenFlashSpeed)));
            }

            _screenMaterial.color = color;
        }

        private const int StepsPerTier = 5;
        private const float StepDepth = 1.1f;          // profundidad de cada escalón
        private const float StepRise = 0.55f;          // cuánto sube cada escalón
        private const float StandFront = 0.75f;        // distancia entre los carteles y el primer escalón
        private const float EndBoardGap = 0.35f;       // carteles de las cabeceras: entre la línea de fondo y el primer escalón (con 1 m quedaban dentro de él)
        private const float StandBaseHeight = 0.9f;
        private const float AisleSpacing = 18f, AisleWidth = 1.4f;   // pasillos (vomitorios) que cortan las filas de público
        private const int RoofSteps = 3;               // el techo cubre los últimos escalones
        private const float RoofClearance = 3.4f, RoofThickness = 0.25f, RoofOverhang = 1.4f, RoofColumnSpacing = 18f;
        private const int RoofMinTiers = StadiumLook.RoofMinTiers;
        private const float RoofLampSize = 0.45f, RoofLampSpacing = 5f;
        private const float WallExtraHeight = 2.5f, WallThickness = 0.5f;
        // Cuánto sobresale cada tribuna recta del largo/ancho del campo. Con las esquinas curvas, las rectas llegan hasta donde empieza la curva.
        private bool CurvedStands => ViewTuning.Current.Stadium.CurvedStands && (_pitch == null || !_pitch.Config.Walls); // la cancha cerrada (paredes) cierra sus esquinas con tribunas rectas que se solapan
        private static float CornerInset => ViewTuning.Current.Stadium.CornerInset;
        private float LateralExtra => CurvedStands ? 2f * CornerInset : 30f;
        private float EndExtra => CurvedStands ? 2f * CornerInset : 20f;
        private const float TowerHeight = 34f, TowerPole = 0.7f, TowerOutX = 2f, TowerOutZ = 2f, TowerGap = 3f;  // las torres quedan detrás de las gradas
        private static readonly Color WallColor = new Color(0.16f, 0.17f, 0.2f), AisleColor = new Color(0.07f, 0.07f, 0.09f);
        private static readonly Color RoofColor = new Color(0.82f, 0.83f, 0.86f), ColumnColor = new Color(0.55f, 0.56f, 0.6f);
        private static readonly Color LampFrame = new Color(0.1f, 0.1f, 0.12f), LampLight = new Color(0.97f, 0.96f, 0.84f);

        /// <summary>Distancia (m) desde los carteles al centro del escalón <paramref name="k"/>.</summary>
        private static float StepOffset(int k) => StandFront + (k + 0.5f) * StepDepth;

        /// <summary>Altura (m) de la parte de arriba del escalón <paramref name="k"/>.</summary>
        private static float StepTop(int k) => StandBaseHeight + (k + 1) * StepRise;

        /// <summary>Verdadero si la posición <paramref name="along"/> (desde el centro de una fila de largo <paramref name="length"/>) cae sobre un pasillo.</summary>
        private static bool OnAisle(float along, float length)
        {
            float d = Mathf.Repeat(along + length * 0.5f, AisleSpacing);
            return d < AisleWidth * 0.5f || d > AisleSpacing - AisleWidth * 0.5f;
        }

        /// <summary>Gradas con escalones en el lateral de enfrente y las dos cabeceras.</summary>
        private void BuildStands(float halfL, float halfW, int built, Color[] tiers)
        {
            int steps = built * StepsPerTier;
            float lateralLen = 2f * halfL + LateralExtra, endLen = 2f * halfW + EndExtra;
            float crowdLateral = 2f * halfL + CrowdLateralExtra, crowdEnd = 2f * halfW + CrowdEndExtra;
            for (int k = 0; k < steps; k++)
            {
                float off = StepOffset(k), top = StepTop(k);
                Color c = tiers[k / StepsPerTier];
                if (k % 2 == 1)
                {
                    c = Color.Lerp(c, Color.white, 0.07f); // franjas: se distinguen los escalones
                }

                StaticShape("Escalon", MeshKit.Box, c, new Vector3(0f, top * 0.5f, halfW + off), new Vector3(lateralLen, top, StepDepth));
                StaticShape("Escalon", MeshKit.Box, c, new Vector3(-halfL - off, top * 0.5f, 0f), new Vector3(StepDepth, top, endLen));
                StaticShape("Escalon", MeshKit.Box, c, new Vector3(halfL + off, top * 0.5f, 0f), new Vector3(StepDepth, top, endLen));
                BuildSeatRow(k, off, top, halfL, halfW, crowdLateral, crowdEnd);
                for (float a = -crowdLateral * 0.5f + AisleSpacing; a < crowdLateral * 0.5f - AisleWidth; a += AisleSpacing)
                {
                    StaticShape("Pasillo", MeshKit.Box, AisleColor, new Vector3(a, top + 0.02f, halfW + off), new Vector3(AisleWidth, 0.04f, StepDepth));
                }

                for (float a = -crowdEnd * 0.5f + AisleSpacing; a < crowdEnd * 0.5f - AisleWidth; a += AisleSpacing)
                {
                    StaticShape("Pasillo", MeshKit.Box, AisleColor, new Vector3(-halfL - off, top + 0.02f, a), new Vector3(StepDepth, 0.04f, AisleWidth));
                    StaticShape("Pasillo", MeshKit.Box, AisleColor, new Vector3(halfL + off, top + 0.02f, a), new Vector3(StepDepth, 0.04f, AisleWidth));
                }
            }

            float wallOff = StandFront + steps * StepDepth + WallThickness * 0.5f;
            float wallHeight = StepTop(steps - 1) + WallExtraHeight;
            StaticShape("Muro", MeshKit.Box, WallColor, new Vector3(0f, wallHeight * 0.5f, halfW + wallOff), new Vector3(lateralLen, wallHeight, WallThickness));
            StaticShape("Muro", MeshKit.Box, WallColor, new Vector3(-halfL - wallOff, wallHeight * 0.5f, 0f), new Vector3(WallThickness, wallHeight, endLen));
            StaticShape("Muro", MeshKit.Box, WallColor, new Vector3(halfL + wallOff, wallHeight * 0.5f, 0f), new Vector3(WallThickness, wallHeight, endLen));

            BuildTierBands(halfL, halfW, built, lateralLen, endLen);
            if (GraphicsQuality.Level >= HighQualityLevel)
            {
                BuildFacadeRibs(halfL, halfW, wallOff, wallHeight, lateralLen, endLen);
            }

            // Salidas de los pasillos en el muro del fondo (huecos oscuros) y vallas delante de la primera fila.
            float wallInner = StandFront + steps * StepDepth - VomitoryGap;
            float vomitoryY = StepTop(steps - 1) + VomitoryHeight * 0.5f;
            for (float a = -crowdLateral * 0.5f + AisleSpacing; a < crowdLateral * 0.5f - AisleWidth; a += AisleSpacing)
            {
                StaticShape("Salida", MeshKit.Box, VomitoryColor, new Vector3(a, vomitoryY, halfW + wallInner), new Vector3(VomitoryWidth, VomitoryHeight, 0.1f));
            }

            for (float a = -crowdEnd * 0.5f + AisleSpacing; a < crowdEnd * 0.5f - AisleWidth; a += AisleSpacing)
            {
                StaticShape("Salida", MeshKit.Box, VomitoryColor, new Vector3(-halfL - wallInner, vomitoryY, a), new Vector3(0.1f, VomitoryHeight, VomitoryWidth));
                StaticShape("Salida", MeshKit.Box, VomitoryColor, new Vector3(halfL + wallInner, vomitoryY, a), new Vector3(0.1f, VomitoryHeight, VomitoryWidth));
            }

            BuildRailings(halfL, halfW, lateralLen, endLen);

            if (built >= RoofMinTiers)
            {
                BuildRoofs(halfL, halfW, steps, lateralLen, endLen);
            }

            if (CurvedStands && !_pitch.Config.Walls)
            {
                BuildCornerShapes(halfL, halfW, built, tiers, 1); // las esquinas del fondo; las de este lado van con la tribuna cercana
            }
        }

        private const float SeatThickness = 0.07f, SeatDepthShare = 0.55f, SeatBackShift = 0.18f, SeatTone = 0.78f;
        private const float RoofFasciaHeight = 0.8f, RoofFasciaThickness = 0.3f, RafterSpacing = 6f, RafterThickness = 0.22f, RafterDrop = 0.45f;
        private const float RibSpacing = 7f, RibWidth = 0.9f, RibDepth = 1.4f, RibHeightShare = 0.92f;
        private const int HighQualityLevel = 2;

        /// <summary>Color de los asientos de un sector: los del club local, alternados por sector y por piso (como las tribunas sectorizadas de las maquetas), algo apagados.</summary>
        private Color SeatColor(int tier, int sector)
        {
            KitColors kit = _hostKits != null ? _hostKits[0] : (_hostIsSecondTeam ? _awayKit : _homeKit);
            Color color = (sector + tier) % 2 == 0 ? kit.Shirt : kit.Secondary;
            return new Color(color.r * SeatTone, color.g * SeatTone, color.b * SeatTone, 1f);
        }

        /// <summary>
        /// Asientos de un escalón: una franja de color por sector entre pasillos, más angosta que el escalón (queda el hueco del apoyapiés). Con la tribuna vacía
        /// o entre el público se ven sectores de colores del club en vez de cemento gris liso.
        /// </summary>
        private void BuildSeatRow(int k, float off, float top, float halfL, float halfW, float crowdLateral, float crowdEnd)
        {
            int tier = k / StepsPerTier;
            float depth = StepDepth * SeatDepthShare, shift = StepDepth * SeatBackShift, y = top + SeatThickness * 0.5f;
            int sector = 0;
            for (float a = -crowdLateral * 0.5f; a < crowdLateral * 0.5f - AisleWidth; a += AisleSpacing, sector++)
            {
                float width = Mathf.Min(AisleSpacing, crowdLateral * 0.5f - a) - AisleWidth;
                if (width > 0f)
                {
                    StaticShape("Asiento", MeshKit.Box, SeatColor(tier, sector), new Vector3(a + AisleWidth * 0.5f + width * 0.5f, y, halfW + off + shift), new Vector3(width, SeatThickness, depth));
                }
            }

            sector = 0;
            for (float a = -crowdEnd * 0.5f; a < crowdEnd * 0.5f - AisleWidth; a += AisleSpacing, sector++)
            {
                float width = Mathf.Min(AisleSpacing, crowdEnd * 0.5f - a) - AisleWidth;
                if (width > 0f)
                {
                    Color color = SeatColor(tier, sector + 1);
                    StaticShape("Asiento", MeshKit.Box, color, new Vector3(-halfL - off - shift, y, a + AisleWidth * 0.5f + width * 0.5f), new Vector3(depth, SeatThickness, width));
                    StaticShape("Asiento", MeshKit.Box, color, new Vector3(halfL + off + shift, y, a + AisleWidth * 0.5f + width * 0.5f), new Vector3(depth, SeatThickness, width));
                }
            }
        }

        /// <summary>
        /// Detalle de las cubiertas: una faja con los colores del club en el borde del techo y, en calidad ALTA, cabios (vigas) por debajo. Rompe el techo liso
        /// y le da estructura, como en las maquetas.
        /// </summary>
        private void BuildRoofDetail(float halfL, float halfW, float frontOff, float backOff, float y, float lateralLen, float endLen)
        {
            KitColors kit = _hostKits != null ? _hostKits[0] : (_hostIsSecondTeam ? _awayKit : _homeKit);
            float fy = y - RoofFasciaHeight * 0.5f + RoofThickness * 0.5f;
            StaticShape("Faja", MeshKit.Box, kit.Shirt, new Vector3(0f, fy, halfW + frontOff), new Vector3(lateralLen, RoofFasciaHeight, RoofFasciaThickness));
            StaticShape("Faja", MeshKit.Box, kit.Shirt, new Vector3(-halfL - frontOff, fy, 0f), new Vector3(RoofFasciaThickness, RoofFasciaHeight, endLen));
            StaticShape("Faja", MeshKit.Box, kit.Shirt, new Vector3(halfL + frontOff, fy, 0f), new Vector3(RoofFasciaThickness, RoofFasciaHeight, endLen));
            if (GraphicsQuality.Level < HighQualityLevel)
            {
                return;
            }

            float depth = backOff - frontOff, mid = (frontOff + backOff) * 0.5f, ry = y - RoofThickness * 0.5f - RafterDrop * 0.5f;
            for (float a = -lateralLen * 0.5f + RafterSpacing; a < lateralLen * 0.5f; a += RafterSpacing)
            {
                StaticShape("Cabio", MeshKit.Box, ColumnColor, new Vector3(a, ry, halfW + mid), new Vector3(RafterThickness, RafterDrop, depth));
            }

            for (float a = -endLen * 0.5f + RafterSpacing; a < endLen * 0.5f; a += RafterSpacing)
            {
                StaticShape("Cabio", MeshKit.Box, ColumnColor, new Vector3(-halfL - mid, ry, a), new Vector3(depth, RafterDrop, RafterThickness));
                StaticShape("Cabio", MeshKit.Box, ColumnColor, new Vector3(halfL + mid, ry, a), new Vector3(depth, RafterDrop, RafterThickness));
            }
        }

        /// <summary>Nervaduras verticales en la cara exterior del muro del fondo (calidad ALTA): la fachada deja de ser una pared lisa, como en los estadios de las maquetas.</summary>
        private void BuildFacadeRibs(float halfL, float halfW, float wallOff, float wallHeight, float lateralLen, float endLen)
        {
            float outside = wallOff + WallThickness * 0.5f + RibDepth * 0.5f, height = wallHeight * RibHeightShare;
            for (float a = -lateralLen * 0.5f + RibSpacing; a < lateralLen * 0.5f; a += RibSpacing)
            {
                StaticShape("Nervadura", MeshKit.Box, ColumnColor, new Vector3(a, height * 0.5f, halfW + outside), new Vector3(RibWidth, height, RibDepth));
            }

            for (float a = -endLen * 0.5f + RibSpacing; a < endLen * 0.5f; a += RibSpacing)
            {
                StaticShape("Nervadura", MeshKit.Box, ColumnColor, new Vector3(-halfL - outside, height * 0.5f, a), new Vector3(RibDepth, height, RibWidth));
                StaticShape("Nervadura", MeshKit.Box, ColumnColor, new Vector3(halfL + outside, height * 0.5f, a), new Vector3(RibDepth, height, RibWidth));
            }
        }

        // ---- Esquinas curvas de las tribunas ------------------------------------------------------------------------------

        private const float CurveOverlap = 1.06f, CornerSeed = 100000f, MinCurveRadius = 0.6f;
        private static float CurveSegment => Mathf.Max(0.8f, ViewTuning.Current.Stadium.CurveSegment);

        /// <summary>
        /// Recorre un cuarto de circunferencia de una esquina en piezas rectas. El centro está en la punta de las tribunas rectas y el radio es el desplazamiento
        /// de la fila respecto del campo menos <see cref="CornerInset"/>, así la curva empalma justo con las rectas. Para cada pieza entrega su centro, el giro
        /// (grados) que alinea una caja con la tangente, su largo (cuerda), su número y la cantidad total. Las filas que no llegan a curvar (radio chico) no dan piezas.
        /// </summary>
        private static void ForCorner(Vector3 center, int sx, int sz, float offset, float maxSegment, System.Action<Vector3, float, float, int, int> visit)
        {
            float radius = offset - CornerInset;
            if (radius < MinCurveRadius)
            {
                return;
            }

            float quarter = Mathf.PI * 0.5f;
            int n = Mathf.Max(2, Mathf.CeilToInt(quarter * radius / maxSegment));
            float step = quarter / n, chord = 2f * radius * Mathf.Sin(step * 0.5f);
            for (int i = 0; i < n; i++)
            {
                float phi = (i + 0.5f) * step;
                float c = Mathf.Cos(phi), sn = Mathf.Sin(phi);
                Vector3 pos = center + new Vector3(sx * c * radius, 0f, sz * sn * radius);
                float yaw = Mathf.Atan2(-sz * c, -sx * sn) * Mathf.Rad2Deg;
                visit(pos, yaw, chord, i, n);
            }
        }

        /// <summary>
        /// Centro de la curva de una esquina. Las de este lado (<paramref name="sz"/> = -1) se corren <see cref="NearStandGap"/> hacia afuera porque la tribuna
        /// cercana está separada del campo por los bancos y el túnel; las cabeceras se alargan lo mismo de ese lado (<see cref="BuildNearEndExtensions"/>).
        /// </summary>
        /// <summary>
        /// Largo de una pieza recta de la curva con profundidad <paramref name="depth"/>: la cuerda se mide en el radio central, así que el borde de afuera
        /// (más largo) dejaría ranuras triangulares entre piezas. Se alarga en la proporción (R + D/2) / R, más el solape habitual.
        /// </summary>
        private static float DeepChord(float chord, float offset, float depth)
        {
            float radius = Mathf.Max(MinCurveRadius, offset - CornerInset);
            return chord * CurveOverlap * (radius + depth * 0.5f) / radius;
        }

        private static Vector3 CornerCenter(float halfL, float halfW, int sx, int sz) =>
            new Vector3(sx * (halfL + CornerInset), 0f, sz * (halfW + CornerInset) - (sz < 0 ? NearStandGap : 0f));

        /// <summary>
        /// Esquinas de las tribunas (escalones, asientos, muro, fajas, barandas y cubierta) a un lado del campo: cierran el estadio en una sola vuelta, como las
        /// maquetas. Con <paramref name="sz"/> = 1 son las del fondo (las que ve la cámara); con -1, las de este lado, que van con la tribuna cercana.
        /// </summary>
        private void BuildCornerShapes(float halfL, float halfW, int built, Color[] tiers, int sz)
        {
            int steps = built * StepsPerTier;
            float segment = CurveSegment;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                Vector3 c0 = CornerCenter(halfL, halfW, sx, sz);
                FillCornerCore(c0, sx, sz, steps, tiers);
                for (int k = 0; k < steps; k++)
                {
                    float r = StepOffset(k), top = StepTop(k);
                    Color c = tiers[k / StepsPerTier];
                    if (k % 2 == 1)
                    {
                        c = Color.Lerp(c, Color.white, 0.07f);
                    }

                    int tier = k / StepsPerTier;
                    float arcLength = Mathf.PI * 0.5f * Mathf.Max(0f, r - CornerInset);
                    int sectors = Mathf.Max(1, Mathf.RoundToInt(arcLength / AisleSpacing));
                    ForCorner(c0, sx, sz, r, segment, (pos, yaw, len, i, n) =>
                    {
                        Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
                        StaticShape("Escalon", MeshKit.Box, c, new Vector3(pos.x, top * 0.5f, pos.z), new Vector3(DeepChord(len, r, StepDepth), top, StepDepth), rot);
                        int sector = i * sectors / n;
                        bool aisle = i > 0 && sector != (i - 1) * sectors / n;
                        Vector3 seatPos = new Vector3(pos.x, top + (aisle ? 0.02f : SeatThickness * 0.5f), pos.z);
                        if (aisle)
                        {
                            StaticShape("Pasillo", MeshKit.Box, AisleColor, seatPos, new Vector3(AisleWidth, 0.04f, StepDepth), rot);
                        }
                        else
                        {
                            StaticShape("Asiento", MeshKit.Box, SeatColor(tier, sector + 1), seatPos, new Vector3(len * CurveOverlap, SeatThickness, StepDepth * SeatDepthShare), rot);
                        }
                    });
                }

                // Muro del fondo, faja de cada piso y baranda.
                float wallOff = StandFront + steps * StepDepth + WallThickness * 0.5f;
                float wallHeight = StepTop(steps - 1) + WallExtraHeight;
                ForCorner(c0, sx, sz, wallOff, segment, (pos, yaw, len, i, n) =>
                    StaticShape("Muro", MeshKit.Box, WallColor, new Vector3(pos.x, wallHeight * 0.5f, pos.z), new Vector3(len * CurveOverlap, wallHeight, WallThickness), Quaternion.Euler(0f, yaw, 0f)));
                KitColors kit = _hostKits != null ? _hostKits[0] : (_hostIsSecondTeam ? _awayKit : _homeKit);
                for (int t = 0; t < built; t++)
                {
                    int k = t * StepsPerTier;
                    Color color = t % 2 == 0 ? kit.Shirt : kit.Secondary;
                    float off = StepOffset(k) - StepDepth * 0.5f - TierBandThickness * 0.5f, y = StepTop(k) - TierBandHeight * 0.5f - 0.02f;
                    ForCorner(c0, sx, sz, off, segment, (pos, yaw, len, i, n) =>
                        StaticShape("Faja", MeshKit.Box, color, new Vector3(pos.x, y, pos.z), new Vector3(len * CurveOverlap, TierBandHeight, TierBandThickness), Quaternion.Euler(0f, yaw, 0f)));
                }

                ForCorner(c0, sx, sz, RailOffset, segment, (pos, yaw, len, i, n) =>
                {
                    Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
                    StaticShape("Valla", MeshKit.Box, RailColor, new Vector3(pos.x, RailHeight, pos.z), new Vector3(len * CurveOverlap, RailThickness, RailThickness), rot);
                    StaticShape("Valla", MeshKit.Box, RailColor, new Vector3(pos.x, RailHeight - PostHeight * 0.5f, pos.z), new Vector3(RailThickness, PostHeight, RailThickness), rot);
                });
                if (GraphicsQuality.Level >= HighQualityLevel)
                {
                    float outside = wallOff + WallThickness * 0.5f + RibDepth * 0.5f, ribHeight = wallHeight * RibHeightShare;
                    ForCorner(c0, sx, sz, outside, RibSpacing, (pos, yaw, len, i, n) =>
                        StaticShape("Nervadura", MeshKit.Box, ColumnColor, new Vector3(pos.x, ribHeight * 0.5f, pos.z), new Vector3(RibWidth, ribHeight, RibDepth), Quaternion.Euler(0f, yaw, 0f)));
                }

                if (built >= RoofMinTiers)
                {
                    BuildCornerRoof(c0, sx, sz, steps, kit, segment);
                }
            }
        }

        /// <summary>
        /// Rincón interior de una esquina: las primeras filas tienen un radio demasiado chico para curvar (<see cref="MinCurveRadius"/>) y no se arman;
        /// un bloque macizo a la altura de la última de ellas tapa ese cuarto de círculo (si no, se ve un hueco hasta el suelo).
        /// </summary>
        private void FillCornerCore(Vector3 c0, int sx, int sz, int steps, Color[] tiers)
        {
            int last = -1;
            while (last + 1 < steps && StepOffset(last + 1) - CornerInset < MinCurveRadius)
            {
                last++;
            }

            if (last < 0)
            {
                return;
            }

            float size = StepOffset(last) + StepDepth * 0.5f - CornerInset + StepDepth * 0.5f; // llega hasta el borde interior de la primera fila curva
            float top = StepTop(last);
            StaticShape("Escalon", MeshKit.Box, tiers[last / StepsPerTier], new Vector3(c0.x + sx * size * 0.5f, top * 0.5f, c0.z + sz * size * 0.5f), new Vector3(size, top, size));
        }

        /// <summary>Cubierta de una esquina: techo, faja con el color del club, columnas, luces y, en calidad ALTA, cabios.</summary>
        private void BuildCornerRoof(Vector3 c0, int sx, int sz, int steps, KitColors kit, float segment)
        {
            float frontOff = StandFront + (steps - RoofSteps) * StepDepth - RoofOverhang;
            float backOff = StandFront + steps * StepDepth + WallThickness;
            float depth = backOff - frontOff, centerOff = (frontOff + backOff) * 0.5f;
            float y = StepTop(steps - 1) + RoofClearance;
            ForCorner(c0, sx, sz, centerOff, segment, (pos, yaw, len, i, n) =>
                StaticShape("Techo", MeshKit.Box, RoofColor, new Vector3(pos.x, y, pos.z), new Vector3(DeepChord(len, centerOff, depth), RoofThickness, depth), Quaternion.Euler(0f, yaw, 0f)));
            float fy = y - RoofFasciaHeight * 0.5f + RoofThickness * 0.5f;
            ForCorner(c0, sx, sz, frontOff, segment, (pos, yaw, len, i, n) =>
                StaticShape("Faja", MeshKit.Box, kit.Shirt, new Vector3(pos.x, fy, pos.z), new Vector3(len * CurveOverlap, RoofFasciaHeight, RoofFasciaThickness), Quaternion.Euler(0f, yaw, 0f)));
            float lampY = y - RoofThickness * 0.5f - RoofLampSize * 0.5f;
            ForCorner(c0, sx, sz, frontOff, RoofLampSpacing, (pos, yaw, len, i, n) =>
                StaticShape("LuzTecho", MeshKit.Box, LampLight, new Vector3(pos.x, lampY, pos.z), new Vector3(RoofLampSize, RoofLampSize, RoofLampSize)));
            ForCorner(c0, sx, sz, frontOff + 0.4f, RoofColumnSpacing, (pos, yaw, len, i, n) =>
                StaticShape("Columna", MeshKit.Box, ColumnColor, new Vector3(pos.x, y * 0.5f, pos.z), new Vector3(0.35f, y, 0.35f)));
            if (GraphicsQuality.Level >= HighQualityLevel)
            {
                float ry = y - RoofThickness * 0.5f - RafterDrop * 0.5f;
                ForCorner(c0, sx, sz, centerOff, RafterSpacing, (pos, yaw, len, i, n) =>
                    StaticShape("Cabio", MeshKit.Box, ColumnColor, new Vector3(pos.x, ry, pos.z), new Vector3(RafterThickness, RafterDrop, depth), Quaternion.Euler(0f, yaw, 0f)));
            }
        }

        /// <summary>Público de las dos esquinas de un lado del campo: filas en arco sobre cada escalón (la cabecera de la izquierda y la de la derecha dan su estilo).</summary>
        private void BuildCornerCrowd(float halfL, float halfW, int tiers, int sz, Transform parent, Color[] homeEnd, Color[] awayEnd, float spacing)
        {
            int steps = tiers * StepsPerTier;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                var block = new CrowdBlock(tiers);
                Vector3 c0 = CornerCenter(halfL, halfW, sx, sz);
                int seed = (int)CornerSeed + (sx + 2) * 1000 + (sz + 2) * 100;
                Color[] palette = sx < 0 ? homeEnd : awayEnd;
                for (int k = 0; k < steps; k++)
                {
                    for (int file = 0; file < FilesPerStep; file++)
                    {
                        CrowdArc(block, k / StepsPerTier, c0, sx, sz, StepOffset(k) + FileOffset(file), StepTop(k), spacing, palette, sx < 0 ? FanMix.Popular : FanMix.End, ref seed, _look.Attendance);
                    }
                }

                FinishCrowd(block, parent, sx < 0 ? CrowdEnd.Left : CrowdEnd.Right, (sx < 0 ? 1f : 2f) * CrowdSections * CrowdSectionLag, Vector3.forward);
            }
        }

        /// <summary>Una fila de público en arco (la versión curva de <see cref="CrowdRow"/>).</summary>
        private void CrowdArc(CrowdBlock block, int band, Vector3 c0, int sx, int sz, float radius, float top, float spacing, Color[] palette, FanMix mix, ref int seed, float fill)
        {
            bool merged = Materials.PlayerShaderAvailable;
            int detail = CrowdDetailLevel;
            radius -= CornerInset;
            if (radius < MinCurveRadius)
            {
                return;
            }

            float arc = Mathf.PI * 0.5f * radius;
            int count = (int)(arc / spacing);
            for (int k = 0; k < count; k++)
            {
                seed++;
                if (((uint)seed * SeatHash >> 8) / SeatHashRange >= fill)
                {
                    continue; // lugar vacío
                }

                float along = (k + 0.5f) * arc / count;
                if (OnAisle(along - arc * 0.5f, arc))
                {
                    continue; // pasillo
                }

                float phi = (k + 0.5f) / count * Mathf.PI * 0.5f;
                float c = Mathf.Cos(phi), sn = Mathf.Sin(phi);
                Vector3 p = c0 + new Vector3(sx * c * radius, top, sz * sn * radius);
                float yaw = Mathf.Atan2(-sz * c, -sx * sn) * Mathf.Rad2Deg;
                if (_fans != null)
                {
                    PlaceFan(block, (k + 0.5f) / count, p, mix, seed);
                    continue;
                }

                Color shirt = palette[(seed * 13) % palette.Length];
                Color skin = SkinTones[(seed * 3) % SkinTones.Length];
                if (merged)
                {
                    _crowdFans++;
                    MeshMerge merge = block.Cell(band, Mathf.Clamp((int)((k + 0.5f) / count * CrowdSections), 0, CrowdSections - 1));
                    FanShapes.Fan((part, cc, size, rotation, color) => merge.Add(FanMeshes.Get(part), cc, rotation, size, color, part == FanPart.Arm), p, seed, shirt, skin, detail, yaw);
                }
                else
                {
                    StaticShape("Hincha", MeshKit.Box, shirt, p + new Vector3(0f, 0.38f, 0f), new Vector3(0.45f, 0.62f, 0.32f));
                }
            }
        }

        private const float TierBandHeight = 0.5f, TierBandThickness = 0.1f;

        /// <summary>Fajas con los colores del club en el frente de cada piso de la tribuna (como las fajas amarillas y azules de las tribunas de La Bombonera).</summary>
        private void BuildTierBands(float halfL, float halfW, int built, float lateralLen, float endLen)
        {
            KitColors kit = _hostKits != null ? _hostKits[0] : (_hostIsSecondTeam ? _awayKit : _homeKit);
            for (int t = 0; t < built; t++)
            {
                int k = t * StepsPerTier;
                Color color = t % 2 == 0 ? kit.Shirt : kit.Secondary;
                float off = StepOffset(k) - StepDepth * 0.5f - TierBandThickness * 0.5f, y = StepTop(k) - TierBandHeight * 0.5f - 0.02f;
                StaticShape("Faja", MeshKit.Box, color, new Vector3(0f, y, halfW + off), new Vector3(lateralLen, TierBandHeight, TierBandThickness));
                StaticShape("Faja", MeshKit.Box, color, new Vector3(-halfL - off, y, 0f), new Vector3(TierBandThickness, TierBandHeight, endLen));
                StaticShape("Faja", MeshKit.Box, color, new Vector3(halfL + off, y, 0f), new Vector3(TierBandThickness, TierBandHeight, endLen));
            }
        }

        private const float VomitoryWidth = 2.4f, VomitoryHeight = 2.2f, VomitoryGap = 0f;
        private const float FenceHeight = 3.3f, FenceMiddle = 2.6f;
        private const float RailHeight = 1.9f, RailThickness = 0.06f, RailOffset = 0.35f, PostSpacing = 4f, PostHeight = 0.6f;
        private static readonly Color VomitoryColor = new Color(0.03f, 0.03f, 0.04f), RailColor = new Color(0.62f, 0.64f, 0.68f);

        /// <summary>Vallas metálicas (baranda y postes) entre los carteles y la primera fila, en el lateral de enfrente y las dos cabeceras.</summary>
        private void BuildRailings(float halfL, float halfW, float lateralLen, float endLen)
        {
            if (CurvedStands)
            {
                // Con esquinas curvas las vallas rectas se encuentran en la esquina del campo y no se pasan (antes se cruzaban en X sobre la otra tribuna).
                lateralLen = 2f * halfL + 2f * RailOffset;
                endLen = 2f * halfW + 2f * RailOffset;
            }

            StaticShape("Valla", MeshKit.Box, RailColor, new Vector3(0f, RailHeight, halfW + RailOffset), new Vector3(lateralLen, RailThickness, RailThickness));
            StaticShape("Valla", MeshKit.Box, RailColor, new Vector3(-halfL - RailOffset, RailHeight, 0f), new Vector3(RailThickness, RailThickness, endLen));
            StaticShape("Valla", MeshKit.Box, RailColor, new Vector3(halfL + RailOffset, RailHeight, 0f), new Vector3(RailThickness, RailThickness, endLen));
            float postY = RailHeight - PostHeight * 0.5f;
            for (float a = -lateralLen * 0.5f; a <= lateralLen * 0.5f + 0.01f; a += PostSpacing)
            {
                StaticShape("Valla", MeshKit.Box, RailColor, new Vector3(a, postY, halfW + RailOffset), new Vector3(RailThickness, PostHeight, RailThickness));
            }

            // Alambrado alto en las cabeceras (como el de las populares): postes hasta FenceHeight y dos barandas más.
            foreach (float y in new[] { FenceMiddle, FenceHeight })
            {
                StaticShape("Valla", MeshKit.Box, RailColor, new Vector3(-halfL - RailOffset, y, 0f), new Vector3(RailThickness, RailThickness, endLen));
                StaticShape("Valla", MeshKit.Box, RailColor, new Vector3(halfL + RailOffset, y, 0f), new Vector3(RailThickness, RailThickness, endLen));
            }

            for (float a = -endLen * 0.5f; a <= endLen * 0.5f + 0.01f; a += PostSpacing)
            {
                StaticShape("Valla", MeshKit.Box, RailColor, new Vector3(-halfL - RailOffset, FenceHeight * 0.5f, a), new Vector3(RailThickness, FenceHeight, RailThickness));
                StaticShape("Valla", MeshKit.Box, RailColor, new Vector3(halfL + RailOffset, FenceHeight * 0.5f, a), new Vector3(RailThickness, FenceHeight, RailThickness));
            }
        }

        private const float CameraStandClearance = 0.5f;   // a baja altura, la cámara se queda al menos esto delante del primer escalón de la tribuna cercana
        private const float NearStandGap = 5f;   // los bancos y el túnel quedan delante de la tribuna cercana
        private Transform _nearStand;

        /// <summary>
        /// Tribuna del lateral de la cámara de transmisión (detrás de los bancos y del túnel) con su público. Solo se ve durante las presentaciones y la introducción de TV,
        /// cuando la cámara mira hacia ese lateral; en el partido se oculta para que no tape la cámara de juego.
        /// </summary>
        private void BuildNearStand(float halfL, float halfW, int built, Color[] tiers)
        {
            _nearStand = new GameObject("TribunaCercana").transform;
            _nearStand.SetParent(_root.transform, false);
            Dictionary<Color, MeshMerge> outer = _static;
            _static = new Dictionary<Color, MeshMerge>();
            int steps = built * StepsPerTier;
            float lateralLen = 2f * halfL + LateralExtra;
            for (int k = 0; k < steps; k++)
            {
                float off = NearStandGap + StepOffset(k), top = StepTop(k);
                Color c = tiers[k / StepsPerTier];
                if (k % 2 == 1)
                {
                    c = Color.Lerp(c, Color.white, 0.07f);
                }

                StaticShape("Escalon", MeshKit.Box, c, new Vector3(0f, top * 0.5f, -(halfW + off)), new Vector3(lateralLen, top, StepDepth));
            }

            float wallOff = NearStandGap + StandFront + steps * StepDepth + WallThickness * 0.5f;
            float wallHeight = StepTop(steps - 1) + WallExtraHeight;
            try
            {
                StaticShape("Muro", MeshKit.Box, WallColor, new Vector3(0f, wallHeight * 0.5f, -(halfW + wallOff)), new Vector3(lateralLen, wallHeight, WallThickness));
                if (CurvedStands)
                {
                    BuildNearEndExtensions(halfL, halfW, steps, tiers, wallHeight);
                    BuildCornerShapes(halfL, halfW, built, tiers, -1);
                }

                FlushStatic(_nearStand);
            }
            finally
            {
                _static = outer; // si algo falla, el resto del estadio (ya anotado en outer) se sigue dibujando
            }

            float spacing = SeatSpacing;
            KitColors host = _hostIsSecondTeam ? _awayKit : _homeKit;
            KitColors first = _hostKits != null ? _hostKits[0] : host, second = _hostKits != null && _hostKits.Length > 1 ? _hostKits[1] : first;
            Color[] mixed = { first.Shirt, first.Shirt, first.Shirt, second.Shirt, second.Shirt, first.Secondary, second.Secondary, first.Shirt };
            CrowdBlock crowd = new CrowdBlock(built);
            int seed = NearStandSeed;
            float crowdLength = 2f * halfL + CrowdLateralExtra;
            for (int k = 0; k < steps; k++)
            {
                CrowdRow(crowd, k / StepsPerTier, new Vector3(0f, StepTop(k), -(halfW + NearStandGap + StepOffset(k))), crowdLength, true, spacing, mixed, FanMix.Side, ref seed, _look.Attendance);
            }

            FinishCrowd(crowd, _nearStand, CrowdEnd.Lateral, 3f * CrowdSections * CrowdSectionLag, Vector3.right);
            if (CurvedStands)
            {
                Color[] homeCorner = { first.Shirt, first.Shirt, first.Shirt, first.Shirt, first.Shirt, second.Shirt, first.Secondary, first.Shirt };
                Color[] awayCorner = { first.Shirt, second.Shirt, second.Shirt, first.Shirt, second.Shirt, second.Shirt, second.Secondary, first.Shirt };
                BuildCornerCrowd(halfL, halfW, built, -1, _nearStand, homeCorner, awayCorner, spacing);
            }

            _nearStand.gameObject.SetActive(false);
        }

        /// <summary>
        /// Con esquinas curvas, alarga las cabeceras <see cref="NearStandGap"/> de este lado (escalones y muro) hasta donde empieza la curva de la tribuna cercana.
        /// Va con la tribuna cercana: solo se ve cuando ella se ve.
        /// </summary>
        private void BuildNearEndExtensions(float halfL, float halfW, int steps, Color[] tiers, float wallHeight)
        {
            float z = -(halfW + CornerInset + NearStandGap * 0.5f);
            float wallOff = StandFront + steps * StepDepth + WallThickness * 0.5f;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int k = 0; k < steps; k++)
                {
                    float top = StepTop(k);
                    Color c = tiers[k / StepsPerTier];
                    if (k % 2 == 1)
                    {
                        c = Color.Lerp(c, Color.white, 0.07f);
                    }

                    StaticShape("Escalon", MeshKit.Box, c, new Vector3(sx * (halfL + StepOffset(k)), top * 0.5f, z), new Vector3(StepDepth, top, NearStandGap * CurveOverlap));
                }

                StaticShape("Muro", MeshKit.Box, WallColor, new Vector3(sx * (halfL + wallOff), wallHeight * 0.5f, z), new Vector3(WallThickness, wallHeight, NearStandGap * CurveOverlap));
            }
        }

        private const int NearStandSeed = 100000;

        /// <summary>Techo sobre los últimos escalones del lateral y las cabeceras, con columnas en los pasillos.</summary>
        private void BuildRoofs(float halfL, float halfW, int steps, float lateralLen, float endLen)
        {
            float frontOff = StandFront + (steps - RoofSteps) * StepDepth - RoofOverhang;      // borde de adelante del techo
            float backOff = StandFront + steps * StepDepth + WallThickness;
            float depth = backOff - frontOff, centerOff = (frontOff + backOff) * 0.5f;
            float y = StepTop(steps - 1) + RoofClearance;
            StaticShape("Techo", MeshKit.Box, RoofColor, new Vector3(0f, y, halfW + centerOff), new Vector3(lateralLen, RoofThickness, depth));
            StaticShape("Techo", MeshKit.Box, RoofColor, new Vector3(-halfL - centerOff, y, 0f), new Vector3(depth, RoofThickness, endLen));
            StaticShape("Techo", MeshKit.Box, RoofColor, new Vector3(halfL + centerOff, y, 0f), new Vector3(depth, RoofThickness, endLen));
            BuildRoofDetail(halfL, halfW, frontOff, backOff, y, lateralLen, endLen);
            float lampY = y - RoofThickness * 0.5f - RoofLampSize * 0.5f;
            for (float a = -lateralLen * 0.5f + RoofLampSpacing * 0.5f; a < lateralLen * 0.5f; a += RoofLampSpacing)
            {
                StaticShape("LuzTecho", MeshKit.Box, LampLight, new Vector3(a, lampY, halfW + frontOff), new Vector3(RoofLampSize, RoofLampSize, RoofLampSize));
            }

            for (float a = -endLen * 0.5f + RoofLampSpacing * 0.5f; a < endLen * 0.5f; a += RoofLampSpacing)
            {
                StaticShape("LuzTecho", MeshKit.Box, LampLight, new Vector3(-halfL - frontOff, lampY, a), new Vector3(RoofLampSize, RoofLampSize, RoofLampSize));
                StaticShape("LuzTecho", MeshKit.Box, LampLight, new Vector3(halfL + frontOff, lampY, a), new Vector3(RoofLampSize, RoofLampSize, RoofLampSize));
            }

            for (float a = -lateralLen * 0.5f + RoofColumnSpacing; a < lateralLen * 0.5f - 1f; a += RoofColumnSpacing)
            {
                StaticShape("Columna", MeshKit.Box, ColumnColor, new Vector3(a, y * 0.5f, halfW + frontOff + 0.4f), new Vector3(0.35f, y, 0.35f));
            }

            for (float a = -endLen * 0.5f + RoofColumnSpacing; a < endLen * 0.5f - 1f; a += RoofColumnSpacing)
            {
                StaticShape("Columna", MeshKit.Box, ColumnColor, new Vector3(-halfL - frontOff - 0.4f, y * 0.5f, a), new Vector3(0.35f, y, 0.35f));
                StaticShape("Columna", MeshKit.Box, ColumnColor, new Vector3(halfL + frontOff + 0.4f, y * 0.5f, a), new Vector3(0.35f, y, 0.35f));
            }
        }

        /// <summary>Cuatro torres de reflectores en las esquinas (postes y paneles de luz apuntando al centro del campo).</summary>
        private void BuildFloodlights(float halfL, float halfW, float standDepth)
        {
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    var foot = new Vector3(sx * (halfL + standDepth + TowerOutX), 0f, sz * (halfW + standDepth + TowerOutZ));
                    StaticShape("Torre", MeshKit.Box, ColumnColor, foot + new Vector3(0f, TowerHeight * 0.5f, 0f), new Vector3(TowerPole, TowerHeight, TowerPole));
                    Vector3 toCenter = new Vector3(-foot.x, 0f, -foot.z);
                    Quaternion face = Quaternion.LookRotation(toCenter.normalized, Vector3.up);
                    Vector3 head = foot + new Vector3(0f, TowerHeight + 1.2f, 0f);
                    StaticShape("Reflector", MeshKit.Box, LampFrame, head, new Vector3(6.4f, 3.4f, 0.5f), face);
                    AddGlow(head + face * new Vector3(0f, 0f, GlowForward), face);
                    for (int row = 0; row < 3; row++)
                    {
                        for (int col = 0; col < 5; col++)
                        {
                            Vector3 local = new Vector3((col - 2) * 1.2f, (row - 1) * 1.0f, 0.3f);
                            StaticShape("Lampara", MeshKit.Box, LampLight, head + face * local, new Vector3(0.85f, 0.7f, 0.12f), face);
                        }
                    }
                }
            }
        }

        private const float GlowForward = 0.8f;

        /// <summary>Resplandor de un reflector: un cuadrado con la textura del brillo, de cara al centro de la cancha, más fuerte con mal clima o de noche.</summary>
        private void AddGlow(Vector3 center, Quaternion face)
        {
            StadiumTuning st = ViewTuning.Current.Stadium;
            float amount = _look.Weather == MatchWeather.Night ? st.GlowNight : _look.Weather == MatchWeather.Rain ? st.GlowRain
                : _look.Weather == MatchWeather.Cloudy ? st.GlowCloudy : st.GlowSunny;
            Material material = Materials.GetGlow();
            if (material == null || amount <= 0f)
            {
                return;
            }

            float h = st.GlowSize * 0.5f;
            Vector3 right = face * Vector3.right * h, up = face * Vector3.up * h;
            var mesh = new Mesh();
            mesh.SetVertices(new List<Vector3> { center - right - up, center - right + up, center + right + up, center + right - up });
            mesh.SetUVs(0, new List<Vector2> { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) });
            mesh.SetColors(new List<Color> { new Color(1f, 1f, 1f, amount), new Color(1f, 1f, 1f, amount), new Color(1f, 1f, 1f, amount), new Color(1f, 1f, 1f, amount) });
            mesh.SetTriangles(new List<int> { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.RecalculateBounds();
            _meshes.Add(mesh);
            var go = new GameObject("ResplandorFoco");
            go.transform.SetParent(_root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private const float ScaffoldPoleSpacing = 4f;
        private const float ScaffoldLevelHeight = 2.2f;
        private static readonly Color ScaffoldColor = new Color(0.85f, 0.62f, 0.12f);

        /// <summary>
        /// Ampliación de tribunas en obra: andamios (postes y travesaños amarillos) donde va el anillo nuevo, detrás de la
        /// tribuna de enfrente. La misma obra se ve en la vista isométrica de la pantalla del estadio.
        /// </summary>
        private void BuildScaffolding(float halfL, float halfW, int builtTiers)
        {
            int next = builtTiers * StepsPerTier;                       // el anillo nuevo va detrás del último
            float z = halfW + StepOffset(next + StepsPerTier / 2);
            float height = StepTop(next + StepsPerTier - 1);
            float length = 2f * halfL + LateralExtra;
            float scaffoldDepth = StepsPerTier * StepDepth;
            int poles = (int)(length / ScaffoldPoleSpacing);
            for (int k = 0; k <= poles; k++)
            {
                float x = -length * 0.5f + k * ScaffoldPoleSpacing;
                StaticShape("Andamio", MeshKit.Box, ScaffoldColor, new Vector3(x, height * 0.5f, z - scaffoldDepth * 0.4f), new Vector3(0.15f, height, 0.15f));
                StaticShape("Andamio", MeshKit.Box, ScaffoldColor, new Vector3(x, height * 0.5f, z + scaffoldDepth * 0.4f), new Vector3(0.15f, height, 0.15f));
            }

            for (float y = ScaffoldLevelHeight; y < height; y += ScaffoldLevelHeight)
            {
                StaticShape("Andamio", MeshKit.Box, ScaffoldColor, new Vector3(0f, y, z - scaffoldDepth * 0.4f), new Vector3(length, 0.12f, 0.12f));
                StaticShape("Andamio", MeshKit.Box, ScaffoldColor, new Vector3(0f, y, z + scaffoldDepth * 0.4f), new Vector3(length, 0.12f, 0.12f));
            }
        }

        // ---- Carteles LED ---------------------------------------------------------------------------------------------

        private const int LedSegments = 8;
        private const float GoalGapMargin = 2.5f;
        private const float LedCycleSeconds = 5f;
        private Material _ledMaterial;
        private float _ledClock;
        private Color[] _ledColors;
        private readonly bool _hostIsSecondTeam;

        /// <summary>
        /// Carteles LED alrededor del campo (laterales y detrás de los arcos): una sola malla con un material propio cuyo color
        /// va cambiando (como las pantallas publicitarias). Se cambia el color del material, no un MaterialPropertyBlock (D-15).
        /// </summary>
        private void BuildLedBoards(float halfL, float halfW)
        {
            var merge = new MeshMerge();
            Color frame = new Color(0.08f, 0.08f, 0.1f);
            for (int i = 0; i < LedSegments; i++)
            {
                float x0 = -halfL + i * (2f * halfL / LedSegments);
                float length = 2f * halfL / LedSegments; // tramos pegados: una sola cinta continua
                for (int side = -1; side <= 1; side += 2)
                {
                    if (side < 0 && Mathf.Abs(x0 + length * 0.5f) < TunnelHalfWidth + length * 0.5f)
                    {
                        continue; // hueco de los carteles frente al túnel: por ahí salen los jugadores
                    }

                    merge.Add(MeshKit.Box, new Vector3(x0 + length * 0.5f, BoardHeight * 0.5f, side * halfW), Quaternion.identity,
                        new Vector3(length, BoardHeight, 0.15f), Color.white);
                }
            }

            // Detrás de cada arco, también continuos de banda a banda (solo se abre el hueco de la red).
            float gap = _pitch.GoalHalfWidth + GoalGapMargin;
            for (int end = -1; end <= 1; end += 2)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float z = side * (gap + halfW) * 0.5f;
                    merge.Add(MeshKit.Box, new Vector3(end * (halfL + EndBoardGap), BoardHeight * 0.5f, z), Quaternion.identity,
                        new Vector3(0.15f, BoardHeight, halfW - gap), Color.white);
                }
            }

            Mesh mesh = merge.Build();
            _meshes.Add(mesh);
            var go = new GameObject("CartelesLED");
            go.transform.SetParent(_root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            _ledMaterial = new Material(Materials.Get(Color.white)); // material propio: su color se anima
            renderer.sharedMaterial = _ledMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            StaticShape("MarcoLED", MeshKit.Box, frame, new Vector3(0f, 0.04f, halfW + 0.1f), new Vector3(2f * halfL, 0.08f, 0.05f));
        }

        private void UpdateLedBoards(float deltaTime)
        {
            if (_ledMaterial == null || _ledColors == null)
            {
                return;
            }

            _ledClock += deltaTime;
            if (CelebrationBoards(out Color party))
            {
                _ledMaterial.color = party;
                return;
            }

            float position = _ledClock / LedCycleSeconds;
            int index = (int)position;
            float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((position - index) * 4f - 3f)); // fundido al final de cada aviso
            Color from = _ledColors[index % _ledColors.Length];
            Color to = _ledColors[(index + 1) % _ledColors.Length];
            _ledMaterial.color = Color.Lerp(from, to, blend);
        }

        // ---- Público ----------------------------------------------------------------------------------------------------

        private const float CheerHeight = 0.35f;
        private const float CheerFrequency = 11f;
        private float CrowdLateralExtra => LateralExtra - 4f;   // el público queda 2 m adentro de cada punta de la tribuna
        private float CrowdEndExtra => EndExtra - 4f;
        private Transform _crowd;
        private float _cheerTimer;
        // Separación entre hinchas por perfil gráfico (bajo, medio, alto). Antes el perfil bajo dejaba 2,4 m entre hinchas y las tribunas parecían vacías; ahora todos los perfiles
        // llenan la tribuna (el perfil cambia el detalle de cada figura, no cuánta gente hay) y, si el dispositivo no da más, el regulador de carga es quien adelgaza.
        private static readonly float[] CrowdSpacing = { 1.0f, 0.85f, 0.8f };

        /// <summary>Lugar que ocupa cada hincha a lo largo de la fila (m): con las figuras de la foto van hombro con hombro, como en una tribuna llena de verdad.</summary>
        private float SeatSpacing => (_fans != null ? FanSpacing : CrowdSpacing)[Mathf.Clamp(GraphicsQuality.Level, 0, CrowdSpacing.Length - 1)];

        /// <summary>
        /// Público en las gradas: una fila de figuras simples (torso y cabeza) sobre cada escalón, agrupadas en una malla por tribuna.
        /// Todos son del local: la cabecera de la izquierda es la «popular» (casi todos con la camiseta titular), la de la derecha lleva más la suplente
        /// y el lateral es mezclado. La densidad depende del perfil gráfico y la ocupación (<see cref="StadiumLook.Attendance"/>): cada lugar se
        /// llena o no según un hash fijo. Los pasillos quedan libres.
        /// </summary>
        private void BuildCrowd(float halfL, float halfW, int tiers)
        {
            _crowd = new GameObject("Publico").transform;
            _crowd.SetParent(_root.transform, false);
            _gpuBounce = Materials.CrowdShaderAvailable;
            _crowdDetail = CrowdDetailLevel;
            Shader.SetGlobalVector(CrowdPitchId, new Vector4(_pitch.HalfLength, _pitch.HalfWidth, BoardDistance + StepOffset(0) - StepDepth, 0f));
            Shader.SetGlobalVector(CrowdId, Vector4.zero);
            bool night = _look.Weather == MatchWeather.Night;
            Materials.SetCrowdLight(night ? NightCrowdLight : Materials.DefaultCrowdGain, night ? NightCrowdAmbient : Materials.DefaultCrowdAmbient);
            float spacing = SeatSpacing;
            // Todo el público es del local, con las camisetas titular y suplente de su club (más los detalles de cada una).
            KitColors host = _hostIsSecondTeam ? _awayKit : _homeKit;
            KitColors first = _hostKits != null ? _hostKits[0] : host, second = _hostKits != null && _hostKits.Length > 1 ? _hostKits[1] : first;
            DressFans(first, second);
            Color[] mixed =
            {
                first.Shirt, first.Shirt, first.Shirt, second.Shirt, second.Shirt, first.Secondary, second.Secondary, first.Shirt
            };
            Color[] homeEnd = { first.Shirt, first.Shirt, first.Shirt, first.Shirt, first.Shirt, second.Shirt, first.Secondary, first.Shirt };
            Color[] awayEnd = { first.Shirt, second.Shirt, second.Shirt, first.Shirt, second.Shirt, second.Shirt, second.Secondary, first.Shirt };
            var lateral = new CrowdBlock(tiers);
            var left = new CrowdBlock(tiers);
            var right = new CrowdBlock(tiers);
            int seed = 0;
            int steps = tiers * StepsPerTier;
            float lateralLen = 2f * halfL + CrowdLateralExtra, endLen = 2f * halfW + CrowdEndExtra;
            for (int k = 0; k < steps; k++)
            {
                float off = StepOffset(k), top = StepTop(k);
                int band = k / StepsPerTier;
                CrowdRow(lateral, band, new Vector3(0f, top, halfW + off), lateralLen, true, spacing, mixed, FanMix.Side, ref seed, _look.Attendance);
                for (int file = 0; file < FilesPerStep; file++)
                {
                    float deep = off + FileOffset(file);
                    CrowdRow(left, band, new Vector3(-halfL - deep, top, 0f), endLen, false, spacing, homeEnd, FanMix.Popular, ref seed, _look.Attendance);
                    CrowdRow(right, band, new Vector3(halfL + deep, top, 0f), endLen, false, spacing, awayEnd, FanMix.End, ref seed, _look.Attendance);
                }
            }

            FinishCrowd(lateral, _crowd, CrowdEnd.Lateral, 0f, Vector3.right);
            FinishCrowd(left, _crowd, CrowdEnd.Left, CrowdSections * CrowdSectionLag, Vector3.forward);
            FinishCrowd(right, _crowd, CrowdEnd.Right, 2f * CrowdSections * CrowdSectionLag, Vector3.forward);
            if (CurvedStands)
            {
                BuildCornerCrowd(halfL, halfW, tiers, 1, _crowd, homeEnd, awayEnd, spacing);
            }

            if (GraphicsQuality.Level >= 1)
            {
                BuildFlagsAndBanners(halfL, halfW, tiers, first, second);
            }
        }

        private const float FlagPoleHeight = 2.6f;
        private const int FlagSeed = 7000;

        /// <summary>
        /// Banderas con palo en los pasillos de las tribunas. Los palos son piezas fijas agrupadas por color; el paño de cada bandera va aparte (una malla por
        /// tribuna y sentido) y flamea con el movimiento de <see cref="UpdateCrowd"/>. Después arma el arte de la hinchada (<see cref="BuildHinchadaArt"/>).
        /// </summary>
        private void BuildFlagsAndBanners(float halfL, float halfW, int tiers, KitColors home, KitColors away)
        {
            int steps = tiers * StepsPerTier;
            if (HangCloths(halfL, halfW, steps, home, away))
            {
                return;
            }

            float endLen = 2f * halfW + CrowdEndExtra, lateralLen = 2f * halfL + CrowdLateralExtra;
            ShapeSink fixedSink = FixedSink("Bandera");
            int seed = FlagSeed;

            // [tribuna, sentido]: 0 lateral, 1 cabecera izquierda, 2 derecha; sentido − y +.
            var cloth = new MeshMerge[3, 2];
            for (int i = 0; i < 3; i++)
            {
                cloth[i, 0] = new MeshMerge();
                cloth[i, 1] = new MeshMerge();
            }

            foreach (int row in new[] { steps - 2, steps / 2 })
            {
                float off = StepOffset(row), top = StepTop(row);
                for (float a = -endLen * 0.5f + AisleSpacing; a < endLen * 0.5f - AisleWidth; a += AisleSpacing)
                {
                    AddFlag(fixedSink, cloth, 1, (seed & 1) == 0, new Vector3(-halfL - off, top, a), home, seed++, false);
                    if (((int)(a / AisleSpacing) & 1) == 0)
                    {
                        AddFlag(fixedSink, cloth, 2, (seed & 1) == 0, new Vector3(halfL + off, top, a), away, seed++, false);
                    }
                }

                for (float a = -lateralLen * 0.5f + AisleSpacing; a < lateralLen * 0.5f - AisleWidth; a += AisleSpacing * 2f)
                {
                    AddFlag(fixedSink, cloth, 0, (seed & 1) == 0, new Vector3(a, top, halfW + off), home, seed++, true);
                }
            }

            for (int i = 0; i < 3; i++)
            {
                for (int d = 0; d < 2; d++)
                {
                    int before = _crowd.childCount;
                    FinishCrowd(cloth[i, d], _crowd);
                    if (_crowd.childCount > before)
                    {
                        _flagParts.Add(_crowd.GetChild(_crowd.childCount - 1));
                        _flagEnds.Add((CrowdEnd)i);
                        _flagAxes.Add((i == 0 ? Vector3.right : Vector3.forward) * (d == 0 ? -1f : 1f));
                        _flagPhases.Add(i * 1.7f + d * 0.9f);
                    }
                }
            }

            BuildHinchadaArt(halfL, halfW, steps, home, away);
        }

        private ShapeSink FixedSink(string name) => (part, c, size, rotation, color) => StaticShape(name, FanMeshes.Get(part), color, c, size, rotation);

        private static void AddFlag(ShapeSink fixedSink, MeshMerge[,] cloth, int stand, bool plus, Vector3 foot, KitColors colors, int seed, bool alongX)
        {
            MeshMerge target = cloth[stand, plus ? 1 : 0];
            FanShapes.Flag(fixedSink, (part, c, size, rotation, color) => target.Add(FanMeshes.Get(part), c, rotation, size, color),
                foot, FlagPoleHeight, colors.Shirt, colors.Secondary, seed, alongX, plus ? 1f : -1f);
        }

        // ---- Arte de la hinchada: telón, banderones de ídolos, trapos y cintas ----------------------------------------------

        private const float TifoSlopeShare = 0.55f, TifoBottomShare = 0.08f, TifoLift = 1.45f, TifoMinCell = 0.22f, TifoMaxCell = 0.65f, TifoWidthShare = 0.55f;
        private const float IdolCellShare = 0.55f, IdolTopShare = 0.96f, IdolGap = 2.5f, IdolMaxSlopeShare = 0.55f, IdolLift = 1.5f;
        private const float TrapoCell = 0.16f, TrapoBottomOverHeads = 0.6f, TrapoWallGap = 0.05f, TrapoWidthShare = 0.4f;
        private const float StreamerWidth = 0.9f, StreamerLift = 1.15f, StreamerShift = 8f, StreamerTopShare = 0.97f, StreamerBottomShare = 0.1f, StreamerStripeShare = 0.36f, StreamerStripeLift = 0.03f;
        private const int HomeStreamers = 7, SideStreamers = 5, AwayStreamers = 3;
        private const int ArtSeed = 9100;

        /// <summary>
        /// Lo que la hinchada lleva a la cancha, como en las fotos de las tribunas argentinas: un telón gigante con el diseño de la camiseta y el nombre del
        /// club sobre la cuesta de la cabecera popular, flanqueado por banderones con el busto de un ídolo (genérico); trapos con el escudo y una frase colgados
        /// de los muros del fondo; y cintas diagonales en los colores del club. Todo son cajas fijas (el telón y las cintas flotan sobre las cabezas de los hinchas).
        /// </summary>
        private void BuildHinchadaArt(float halfL, float halfW, int steps, KitColors home, KitColors away)
        {
            float slope = steps * Mathf.Sqrt(StepDepth * StepDepth + StepRise * StepRise);
            float endLen = 2f * halfW + CrowdEndExtra, lateralLen = 2f * halfL + CrowdLateralExtra;
            string name = BannerArt.Normalize(_hostName);
            int seed = ArtSeed;

            // Telón con el diseño de la camiseta en la cabecera izquierda (la popular), y un banderón de ídolo a cada lado.
            StandPlane left = PlaneOf(CrowdEnd.Left, halfL, halfW);
            BannerArt tifo = StandDecor.Tifo(home, name);
            float cell = Mathf.Clamp(slope * TifoSlopeShare / tifo.Height, TifoMinCell, TifoMaxCell);
            cell = Mathf.Min(cell, endLen * TifoWidthShare / tifo.Width);
            float tifoBottom = slope * TifoBottomShare;
            StandDecor.OnSlope(FixedSink("Telon"), left, tifo, cell, 0f, tifoBottom + tifo.Height * cell, TifoLift);
            for (int side = -1; side <= 1; side += 2)
            {
                uint h = FanShapes.Mix(seed++);
                BannerArt idol = StandDecor.Idol(home, SkinTones[(int)(h % (uint)SkinTones.Length)], HairColors[(int)((h >> 8) % (uint)HairColors.Length)], BannerArt.Normalize(Locale.Get("crowd.idol")));
                float idolCell = Mathf.Min(cell * IdolCellShare * 2f, slope * IdolMaxSlopeShare / idol.Height);
                float u = side * (tifo.Width * cell * 0.5f + idol.Width * idolCell * 0.5f + IdolGap);
                if (Mathf.Abs(u) + idol.Width * idolCell * 0.5f < endLen * 0.5f)
                {
                    StandDecor.OnSlope(FixedSink("Telon"), left, idol, idolCell, u, slope * IdolTopShare, IdolLift);
                }
            }

            // Trapos con el escudo y una frase, colgados de los muros del fondo.
            float wallInner = StandFront + steps * StepDepth - TrapoWallGap;
            float trapoY = StepTop(steps - 1) + TrapoBottomOverHeads + StandDecor.TrapoHeightCells * TrapoCell * 0.5f;
            PlaceTrapos(2, endLen, new Vector3(-(halfL + wallInner), trapoY, 0f), false, 1f, home, ref seed);
            PlaceTrapos(1, endLen, new Vector3(halfL + wallInner, trapoY, 0f), false, -1f, away, ref seed);
            PlaceTrapos(2, lateralLen, new Vector3(0f, trapoY, halfW + wallInner), true, 1f, home, ref seed);

            // Cintas diagonales que bajan por la cuesta, alternando los colores del club.
            PlaceStreamers(PlaneOf(CrowdEnd.Left, halfL, halfW), HomeStreamers, endLen, slope, home);
            PlaceStreamers(PlaneOf(CrowdEnd.Right, halfL, halfW), AwayStreamers, endLen, slope, away);
            PlaceStreamers(PlaneOf(CrowdEnd.Lateral, halfL, halfW), SideStreamers, lateralLen, slope, home);
        }

        private void PlaceTrapos(int count, float length, Vector3 wallCenter, bool alongX, float direction, KitColors kit, ref int seed)
        {
            ShapeSink sink = FixedSink("Trapo");
            for (int i = 0; i < count; i++)
            {
                uint h = FanShapes.Mix(seed++);
                BannerArt trapo = StandDecor.Trapo(kit, BannerArt.Normalize(Locale.Get("crowd.banner." + (int)(h % StandDecor.PhraseCount))));
                float cell = Mathf.Min(TrapoCell, length * TrapoWidthShare / trapo.Width);
                float along = (i - (count - 1) * 0.5f) * length * 0.42f * direction;
                StandDecor.OnWall(sink, trapo, cell, wallCenter + (alongX ? new Vector3(along, 0f, 0f) : new Vector3(0f, 0f, along)), alongX, direction);
            }
        }

        private void PlaceStreamers(StandPlane plane, int count, float length, float slope, KitColors kit)
        {
            ShapeSink sink = FixedSink("Cinta");
            float spacing = length * 0.8f / count;
            for (int i = 0; i < count; i++)
            {
                float u0 = (i - (count - 1) * 0.5f) * spacing;
                float u1 = Mathf.Clamp(u0 + StreamerShift, -length * 0.5f + 2f, length * 0.5f - 2f);
                StandDecor.Streamer(sink, plane, u0, slope * StreamerTopShare, u1, slope * StreamerBottomShare, StreamerLift, StreamerWidth, i % 2 == 0 ? kit.Shirt : kit.Secondary);
                StandDecor.Streamer(sink, plane, u0, slope * StreamerTopShare, u1, slope * StreamerBottomShare, StreamerLift + StreamerStripeLift,
                    StreamerWidth * StreamerStripeShare, i % 2 == 0 ? kit.Secondary : kit.Shirt); // la franja del otro color: lisa y de cerca parecía una tabla
            }
        }

        /// <summary>Plano inclinado de una tribuna (su cuesta de escalones), para apoyar el arte de la hinchada con la misma inclinación.</summary>
        private static StandPlane PlaneOf(CrowdEnd stand, float halfL, float halfW)
        {
            float length = Mathf.Sqrt(StepDepth * StepDepth + StepRise * StepRise);
            float up = StepRise / length, run = StepDepth / length;
            switch (stand)
            {
                case CrowdEnd.Left:
                    return new StandPlane { Origin = new Vector3(-halfL - StepOffset(0), StepTop(0), 0f), Side = Vector3.forward, Tangent = new Vector3(-run, up, 0f), Normal = new Vector3(up, run, 0f) };
                case CrowdEnd.Right:
                    return new StandPlane { Origin = new Vector3(halfL + StepOffset(0), StepTop(0), 0f), Side = new Vector3(0f, 0f, -1f), Tangent = new Vector3(run, up, 0f), Normal = new Vector3(-up, run, 0f) };
                default:
                    return new StandPlane { Origin = new Vector3(0f, StepTop(0), halfW + StepOffset(0)), Side = Vector3.right, Tangent = new Vector3(0f, up, run), Normal = new Vector3(0f, run, -up) };
            }
        }

        /// <summary>
        /// Lateral de abajo (el de la cámara): bancos de suplentes techados a los dos lados de la mitad de la cancha, con
        /// suplentes sentados con la camiseta de su equipo, y fotógrafos agachados junto a cada línea de fondo.
        /// </summary>
        private void BuildBenchesAndPhotographers(float halfL, float halfW)
        {
            // Bancos y túnel van en su propio grupo: con la cámara detrás de ellos se ocultan, para que sus techos no tapen la banda.
            _benches = new GameObject("BancosYTunel").transform;
            _benches.SetParent(_root.transform, false);
            Dictionary<Color, MeshMerge> outer = _static;
            _static = new Dictionary<Color, MeshMerge>();
            try
            {
                BuildBenches(halfW);
                FlushStatic(_benches);
            }
            finally
            {
                _static = outer;
            }

            if (!Materials.PlayerShaderAvailable)
            {
                BuildPhotographers(halfL, halfW);
                return;
            }

            Bystanders.Photographers(-1, halfL + PhotographerGap, halfW, _root.transform, _meshes);
            Bystanders.Photographers(1, halfL + PhotographerGap, halfW, _root.transform, _meshes);
        }

        private Transform _benches;
        private Bystanders _bystanders;

        private void BuildBenches(float halfW)
        {
            float z = -(halfW + BoardDistance + 1.6f);
            Color roof = new Color(0.08f, 0.16f, 0.4f), back = new Color(0.12f, 0.13f, 0.16f), seat = new Color(0.75f, 0.75f, 0.78f);
            bool people = Materials.PlayerShaderAvailable;
            _bystanders = people ? new Bystanders() : null;
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * BenchOffset;
                StaticShape("Banco", MeshKit.Box, back, new Vector3(x, 1f, z - 0.9f), new Vector3(BenchLength, 2f, 0.2f));
                StaticShape("Banco", MeshKit.Box, roof, new Vector3(x, 2.05f, z - 0.2f), new Vector3(BenchLength + 0.4f, 0.12f, 1.8f));
                StaticShape("Banco", MeshKit.Box, back, new Vector3(x - side * BenchLength * 0.5f, 1f, z - 0.2f), new Vector3(0.15f, 2f, 1.6f));
                StaticShape("Banco", MeshKit.Box, seat, new Vector3(x, people ? BenchSeat : 0.45f, z - 0.55f), new Vector3(BenchLength - 0.4f, 0.12f, 0.5f));
                if (people)
                {
                    _bystanders.Seat(side < 0 ? 0 : 1, _benches, _meshes, new Vector3(x, 0f, z - 0.3f), side < 0 ? _homeKit : _awayKit, ByQuality(Fans.CloseFans) > 0);
                    continue;
                }

                Color shirt = side < 0 ? _homeKit.Shirt : _awayKit.Shirt;
                for (int k = 0; k < BenchPlayers; k++)
                {
                    float px = x - BenchLength * 0.4f + k * (BenchLength * 0.8f / (BenchPlayers - 1));
                    StaticShape("Suplente", MeshKit.Capsule, shirt, new Vector3(px, 0.85f, z - 0.55f), new Vector3(0.42f, 0.62f, 0.32f));
                    StaticShape("Suplente", MeshKit.Sphere, SkinTones[(k * 3 + side + 4) % SkinTones.Length], new Vector3(px, 1.3f, z - 0.5f),
                        new Vector3(0.22f, 0.26f, 0.24f));
                }
            }

            // Túnel de vestuarios: en el centro de la banda, entre los dos bancos (un hueco oscuro con techo).
            StaticShape("Tunel", MeshKit.Box, new Color(0.02f, 0.02f, 0.03f), new Vector3(0f, 1.25f, z - 1.2f), new Vector3(TunnelHalfWidth * 2f, 2.5f, 0.4f));
            StaticShape("Tunel", MeshKit.Box, roof, new Vector3(0f, 2.7f, z - 0.5f), new Vector3(TunnelHalfWidth * 2f + 0.6f, 0.25f, 1.8f));
            StaticShape("Tunel", MeshKit.Box, back, new Vector3(-TunnelHalfWidth - 0.2f, 1.3f, z - 0.5f), new Vector3(0.25f, 2.6f, 1.8f));
            StaticShape("Tunel", MeshKit.Box, back, new Vector3(TunnelHalfWidth + 0.2f, 1.3f, z - 0.5f), new Vector3(0.25f, 2.6f, 1.8f));
        }

        private void BuildPhotographers(float halfL, float halfW)
        {
            Color vest = new Color(0.95f, 0.75f, 0.1f), camera = new Color(0.05f, 0.05f, 0.06f);
            for (int end = -1; end <= 1; end += 2)
            {
                for (int k = 0; k < PhotographersPerEnd; k++)
                {
                    float pz = -halfW * (0.25f + 0.2f * k);
                    float px = end * (halfL + PhotographerGap);
                    StaticShape("Fotografo", MeshKit.Capsule, vest, new Vector3(px, 0.45f, pz), new Vector3(0.45f, 0.7f, 0.4f));
                    StaticShape("Fotografo", MeshKit.Sphere, SkinTones[(k + 2) % SkinTones.Length], new Vector3(px, 0.95f, pz), new Vector3(0.22f, 0.25f, 0.22f));
                    StaticShape("Camara", MeshKit.Box, camera, new Vector3(px - end * 0.3f, 0.95f, pz), new Vector3(0.3f, 0.18f, 0.18f));
                    StaticShape("Teleobjetivo", MeshKit.Cylinder, camera, new Vector3(px - end * 0.55f, 0.95f, pz), new Vector3(0.12f, 0.35f, 0.12f),
                        Quaternion.Euler(0f, 0f, 90f));
                }
            }
        }

        private const float BenchOffset = 9f;
        private const float BenchLength = 6f;
        private const int BenchPlayers = 5;
        private const int PhotographersPerEnd = 3;
        private const float PhotographerGap = 2.6f, BenchSeat = 0.36f;

        private const uint SeatHash = 2654435761u;
        private const float SeatHashRange = 16777216f; // 2^24: los 24 bits altos del hash

        private void CrowdRow(CrowdBlock block, int band, Vector3 center, float length, bool alongX, float spacing, Color[] palette, FanMix mix, ref int seed, float fill)
        {
            bool merged = Materials.PlayerShaderAvailable;
            // El detalle cuesta triángulos: baja = cajas; media = torso con hombros, cabeza y pelo; alta = también cabeza con mentón y brazos en alto.
            int detail = CrowdDetailLevel;
            float yaw = alongX ? 0f : 90f;
            int count = (int)(length / spacing);
            for (int k = 0; k < count; k++)
            {
                seed++;
                if (((uint)seed * SeatHash >> 8) / SeatHashRange >= fill)
                {
                    continue; // lugar vacío
                }

                float along = -length * 0.5f + (k + 0.5f) * spacing + ((seed * 7) % 5 - 2) * 0.08f;
                if (OnAisle(along, length))
                {
                    continue; // pasillo
                }

                Vector3 p = alongX ? new Vector3(along, 0f, 0f) : new Vector3(0f, 0f, along);
                if (_fans != null)
                {
                    PlaceFan(block, along / length + 0.5f, center + p, mix, seed);
                    continue;
                }

                Color shirt = palette[(seed * 13) % palette.Length];
                Color skin = SkinTones[(seed * 3) % SkinTones.Length];
                if (merged)
                {
                    _crowdFans++;
                    MeshMerge merge = block.Cell(band, Mathf.Clamp((int)((along + length * 0.5f) / length * CrowdSections), 0, CrowdSections - 1));
                    FanShapes.Fan((part, c, size, rotation, color) => merge.Add(FanMeshes.Get(part), c, rotation, size, color, part == FanPart.Arm), center + p, seed, shirt, skin, detail, yaw);
                }
                else
                {
                    StaticShape("Hincha", MeshKit.Box, shirt, center + p + new Vector3(0f, 0.38f, 0f), new Vector3(0.45f, 0.62f, 0.32f));
                }
            }
        }

        private const int CrowdSections = 6;                        // cada tribuna se parte en tramos (a lo largo) y pisos que se mueven con desfase (la «ola»)
        private const float CrowdSectionLag = 0.55f, CrowdBandLag = 0.35f;
        private const float CrowdIdleHeight = 0.02f, CrowdAgitatedHeight = 0.1f, CrowdIdleFrequency = 1.7f, CrowdAgitatedFrequency = 3.4f, CrowdSway = 0.05f, CrowdCheerWave = 0.4f;
        private const float CrowdMomentumShare = 0.85f, CrowdAgitationDistance = 32f, CrowdAgitationRate = 0.7f, CrowdSideShare = 0.7f;
        private const float FlagFlutter = 0.16f, FlagFlutterFrequency = 2.6f;

        /// <summary>Tribunas con comportamiento propio: el lateral y las dos cabeceras (la hinchada se agita más cuando la pelota está cerca de su arco).</summary>
        private enum CrowdEnd
        {
            Lateral = 0,
            Left = 1,
            Right = 2
        }

        /// <summary>Mallas de una tribuna, una por tramo y piso, para mover cada una con su propio desfase.</summary>
        private sealed class CrowdBlock
        {
            private readonly MeshMerge[] _cells;

            /// <summary>Hinchas dibujados con su foto, por tramo a lo largo de la tribuna.</summary>
            public readonly FanSheet[] Sheets = new FanSheet[FanSections];

            public CrowdBlock(int bands)
            {
                Bands = bands;
                _cells = new MeshMerge[bands * CrowdSections];
                for (int i = 0; i < _cells.Length; i++)
                {
                    _cells[i] = new MeshMerge();
                }
            }

            public int Bands { get; }

            public MeshMerge Cell(int band, int section) => _cells[Mathf.Clamp(band, 0, Bands - 1) * CrowdSections + section];
        }

        private readonly List<Transform> _crowdParts = new List<Transform>();
        private readonly List<float> _crowdPhases = new List<float>();
        private readonly List<CrowdEnd> _crowdEnds = new List<CrowdEnd>();
        private readonly List<Vector3> _crowdAxes = new List<Vector3>();
        private readonly List<Transform> _flagParts = new List<Transform>();
        private readonly List<float> _flagPhases = new List<float>();
        private readonly List<CrowdEnd> _flagEnds = new List<CrowdEnd>();
        private readonly List<Vector3> _flagAxes = new List<Vector3>();
        private readonly float[] _agitation = new float[3];
        private float _crowdClock;
        private int _crowdFans, _crowdTriangles, _staticTriangles;
        private bool _gpuBounce;                                                  // el shader del público rebota cada figura; los tramos solo dan la ola lenta
        private static readonly int CrowdId = Shader.PropertyToID("_FootballCrowd"), CrowdPitchId = Shader.PropertyToID("_FootballCrowdPitch");
        private const float GpuBounceShare = 0.35f;                               // con el rebote en la GPU, los tramos se mueven solo esta parte

        private void FinishCrowd(MeshMerge merge, Transform parent)
        {
            if (!Materials.PlayerShaderAvailable || merge.IsEmpty)
            {
                return;
            }

            Mesh mesh = merge.Build();
            _meshes.Add(mesh);
            _crowdTriangles += (int)(mesh.GetIndexCount(0) / 3);
            var go = new GameObject("Hinchas");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Materials.GetCrowd(Color.white); // colores por vértice, sin sombra proyectada
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        /// <summary>Crea una malla por tramo y piso de la tribuna; cada una recuerda su desfase, su tribuna y su eje de balanceo para la ola.</summary>
        private void FinishCrowd(CrowdBlock block, Transform parent, CrowdEnd end, float basePhase, Vector3 swayAxis)
        {
            if (_fans != null)
            {
                FinishFans(block, parent);
                return;
            }

            for (int band = 0; band < block.Bands; band++)
            {
                for (int section = 0; section < CrowdSections; section++)
                {
                    int before = parent.childCount;
                    FinishCrowd(block.Cell(band, section), parent);
                    if (parent.childCount > before)
                    {
                        _crowdParts.Add(parent.GetChild(parent.childCount - 1));
                        _crowdPhases.Add(basePhase + section * CrowdSectionLag + band * CrowdBandLag);
                        _crowdEnds.Add(end);
                        _crowdAxes.Add(swayAxis);
                    }
                }
            }
        }

        /// <summary>Nivel de detalle de cada hincha según el perfil gráfico: 0 cajas, 1 torso con hombros, cabeza simple y pelo, 2 cabeza con mentón y brazos en alto (solo en el perfil PC: con 10 mil figuras pasa del millón de triángulos y una GPU integrada no lo sostiene).</summary>
        private static int CrowdDetailLevel => GraphicsQuality.Level >= GraphicsQuality.PcLevel ? 2 : GraphicsQuality.Level >= 1 ? 1 : 0;

        /// <summary>Figuras del público armadas (sin contar las que la carga oculta).</summary>
        public int CrowdFans => _crowdFans;

        /// <summary>Triángulos del público y de las banderas (todo lo armado, estén visibles o no).</summary>
        public int CrowdTriangles => _crowdTriangles;

        /// <summary>Triángulos de las piezas fijas del estadio (tribunas, techo, torres, trapos…).</summary>
        public int StaticTriangles => _staticTriangles;

        /// <summary>Nivel de detalle con que se armó el público (0 cajas, 1 media, 2 alta).</summary>
        public int CrowdDetail => _crowdDetail;

        /// <summary>El público usa el shader con rebote en la GPU (si no, solo se mueve por tramos).</summary>
        public bool CrowdBounceOnGpu => _gpuBounce;

        /// <summary>Hay tribunas con gente.</summary>
        private bool HasCrowd => _fans != null || _crowdParts.Count > 0;

        /// <summary>Porcentaje del público que se está dibujando (100 con la carga completa).</summary>
        public int CrowdVisiblePercent => _crowdParts.Count == 0 || _fans != null ? 100 : Mathf.RoundToInt(100f * _crowdVisible / _crowdParts.Count);

        private int _crowdDetail, _crowdVisible;

        /// <summary>
        /// Adelgaza el público según el escalón de carga que decide el regulador: sin cambios en los primeros escalones y, desde <see cref="GraphicsQuality.ThinCrowdStep"/>,
        /// solo se dibuja la mitad de los tramos de tribuna (y sin los paños de las banderas). Es el último recurso: el público lleno es parte del aspecto del partido y la ocupación de la carrera se ve en él. Es reversible y no arma nada de nuevo.
        /// </summary>
        /// <param name="step">Escalón de carga (0 = todo).</param>
        public void ApplyLoad(int step)
        {
            // Decisión del usuario (las tribunas vacías en pleno partido se veían mal): el público nunca se adelgaza. El regulador de carga baja otras cosas antes; si aun así no alcanza, se acepta la caída de cuadros.
            const int keepEvery = 1;
            _crowdVisible = 0;
            for (int i = 0; i < _crowdParts.Count; i++)
            {
                bool on = keepEvery == 1 || i % keepEvery == 0;
                _crowdParts[i].gameObject.SetActive(on);
                if (on)
                {
                    _crowdVisible++;
                }
            }

            const bool flags = true;
            for (int i = 0; i < _flagParts.Count; i++)
            {
                _flagParts[i].gameObject.SetActive(flags);
            }
        }

        /// <summary>
        /// Mueve la hinchada: cada tramo sube y baja con su desfase (la ola) y se balancea; cuanto más cerca de su arco está la pelota, más se agita esa cabecera
        /// (y, menos, el lateral). Tras un gol salta con más fuerza. Los paños de las banderas flamean. No reserva memoria por cuadro.
        /// </summary>
        /// <param name="deltaTime">Tiempo del cuadro (s).</param>
        /// <param name="ballX">Posición de la pelota a lo largo de la cancha (m).</param>
        private void UpdateCrowd(float deltaTime, float ballX, float hostBalance)
        {
            if (_crowd == null)
            {
                return;
            }

            _cheerTimer = Mathf.Max(0f, _cheerTimer - deltaTime);
            _crowdClock += deltaTime;
            float halfL = _pitch.HalfLength;
            float nearLeft = Mathf.Clamp01(1f - (ballX + halfL) / CrowdAgitationDistance);
            float nearRight = Mathf.Clamp01(1f - (halfL - ballX) / CrowdAgitationDistance);
            nearLeft = nearLeft * nearLeft * (3f - 2f * nearLeft);
            nearRight = nearRight * nearRight * (3f - 2f * nearRight);
            // Momento del partido: la hinchada del equipo que viene empujando se agita aunque la pelota no esté cerca de su arco (el local es la cabecera izquierda).
            nearLeft = Mathf.Max(nearLeft, Mathf.Clamp01(hostBalance) * CrowdMomentumShare);
            nearRight = Mathf.Max(nearRight, Mathf.Clamp01(-hostBalance) * CrowdMomentumShare);
            float step = CrowdAgitationRate * deltaTime;
            if (_hushTimer > 0f)
            {
                nearLeft = nearRight = 0f; // gol visitante: la hinchada se queda muda
                step = HushRate * deltaTime;
            }

            _agitation[(int)CrowdEnd.Left] = Mathf.MoveTowards(_agitation[(int)CrowdEnd.Left], nearLeft, step);
            _agitation[(int)CrowdEnd.Right] = Mathf.MoveTowards(_agitation[(int)CrowdEnd.Right], nearRight, step);
            _agitation[(int)CrowdEnd.Lateral] = Mathf.MoveTowards(_agitation[(int)CrowdEnd.Lateral], Mathf.Max(nearLeft, nearRight) * CrowdSideShare, step);
            bool cheering = _cheerTimer > 0f;
            UpdateFans(deltaTime);
            if (_gpuBounce || _fans != null)
            {
                Shader.SetGlobalVector(CrowdId, new Vector4(_agitation[(int)CrowdEnd.Left], _agitation[(int)CrowdEnd.Right], _agitation[(int)CrowdEnd.Lateral], _cheerLevel));
            }

            float cpuShare = _gpuBounce ? GpuBounceShare : 1f;
            for (int i = 0; i < _crowdParts.Count && _fans == null; i++)
            {
                float agitation = _agitation[(int)_crowdEnds[i]];
                float phase = _crowdPhases[i];
                float height = Mathf.Lerp(CrowdIdleHeight, CrowdAgitatedHeight, agitation);
                float frequency = Mathf.Lerp(CrowdIdleFrequency, CrowdAgitatedFrequency, agitation);
                float bounce = (0.5f + 0.5f * Mathf.Sin(_crowdClock * frequency - phase)) * height * cpuShare;
                float jump = cheering && !_gpuBounce ? Mathf.Abs(Mathf.Sin(_cheerTimer * CheerFrequency - phase * CrowdCheerWave)) * CheerHeight : 0f;
                float sway = Mathf.Sin(_crowdClock * frequency * 0.5f - phase) * CrowdSway * agitation;
                _crowdParts[i].localPosition = new Vector3(0f, bounce + jump, 0f) + _crowdAxes[i] * sway;
            }

            for (int i = 0; i < _flagParts.Count; i++)
            {
                float agitation = _agitation[(int)_flagEnds[i]];
                float wave = 0.5f + 0.5f * Mathf.Sin(_crowdClock * FlagFlutterFrequency * (1f + agitation) - _flagPhases[i]);
                _flagParts[i].localPosition = _flagAxes[i] * (FlagFlutter * wave);
            }
        }

        /// <summary>Cancha cerrada: tableros en el borde del campo (en el fondo, a los lados de la portería).</summary>
        private void BuildWalls()
        {
            float halfL = _pitch.HalfLength;
            float halfW = _pitch.HalfWidth;
            const float thickness = 0.2f;
            Color wall = new Color(0.85f, 0.87f, 0.9f);
            Color trim = new Color(0.1f, 0.25f, 0.7f);
            for (int side = -1; side <= 1; side += 2)
            {
                float z = side * (halfW + thickness * 0.5f);
                StaticShape("Pared", MeshKit.Box, wall, new Vector3(0f, WallHeight * 0.5f, z), new Vector3(2f * halfL + 2f * thickness, WallHeight, thickness));
                StaticShape("Franja", MeshKit.Box, trim, new Vector3(0f, WallHeight + 0.03f, z), new Vector3(2f * halfL + 2f * thickness, 0.06f, thickness + 0.02f));
            }

            float sideLength = halfW - _pitch.GoalHalfWidth;
            for (int end = -1; end <= 1; end += 2)
            {
                float x = end * (halfL + thickness * 0.5f);
                for (int side = -1; side <= 1; side += 2)
                {
                    float z = side * (_pitch.GoalHalfWidth + sideLength * 0.5f);
                    StaticShape("Pared", MeshKit.Box, wall, new Vector3(x, WallHeight * 0.5f, z), new Vector3(thickness, WallHeight, sideLength));
                    StaticShape("Franja", MeshKit.Box, trim, new Vector3(x, WallHeight + 0.03f, z), new Vector3(thickness + 0.02f, 0.06f, sideLength));
                }
            }

            BuildCourtSurround(halfL, halfW, thickness);
        }

        // ---- Jaula de la cancha cerrada: zócalo de baldosas y alambrado con postes y barandas (inspirada en el modelo «Mini Stadium» de sparshgupta, CC BY) ----

        private const string CourtGrassResource = "MiniStadium/court_grass", CourtTileResource = "MiniStadium/court_tile";
        private const float CourtGrassMeters = 4f, CourtTileMeters = 1.5f, CourtApronWidth = 2.4f, ApronHeight = 0.02f;
        private const float CageHeight = 4.6f, CagePostSpacing = 2.5f, CagePost = 0.14f, CageRail = 0.07f;
        private static readonly Color CageSteel = new Color(0.55f, 0.58f, 0.62f);

        /// <summary>
        /// Suelo con una textura que se repite cada <paramref name="meters"/> metros (una malla y un material). Devuelve falso, sin dibujar nada, si la textura
        /// no está en Resources (la capa de arte es intercambiable: el juego sigue sin ella).
        /// </summary>
        private bool AddTiledFloor(string name, string resource, float x0, float z0, float x1, float z1, float y, float meters)
        {
            Texture2D texture = Resources.Load<Texture2D>(resource);
            if (texture == null)
            {
                return false;
            }

            Material material = Materials.GetTextured(texture, WetTint(Color.white));
            if (material == null)
            {
                return false;
            }

            var mesh = new Mesh();
            mesh.SetVertices(new List<Vector3> { new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0) });
            mesh.SetUVs(0, new List<Vector2> { new Vector2(x0, z0) / meters, new Vector2(x0, z1) / meters, new Vector2(x1, z1) / meters, new Vector2(x1, z0) / meters });
            mesh.SetTriangles(new List<int> { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.RecalculateBounds();
            _meshes.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return true;
        }

        /// <summary>Zócalo de baldosas alrededor de las paredes y alambrado de postes y barandas por encima de ellas.</summary>
        private void BuildCourtSurround(float halfL, float halfW, float thickness)
        {
            float outerL = halfL + thickness, outerW = halfW + thickness;
            // Zócalo: cuatro bandas (el largo completo arriba y abajo, y los costados entre ellas).
            float far = CourtApronWidth;
            AddTiledFloor("Zocalo", CourtTileResource, -outerL - far, outerW, outerL + far, outerW + far, ApronHeight, CourtTileMeters);
            AddTiledFloor("Zocalo", CourtTileResource, -outerL - far, -outerW - far, outerL + far, -outerW, ApronHeight, CourtTileMeters);
            AddTiledFloor("Zocalo", CourtTileResource, outerL, -outerW, outerL + far, outerW, ApronHeight, CourtTileMeters);
            AddTiledFloor("Zocalo", CourtTileResource, -outerL - far, -outerW, -outerL, outerW, ApronHeight, CourtTileMeters);

            // Alambrado: un poste cada CagePostSpacing m sobre el borde de las paredes, una baranda arriba y dos intermedias.
            float railBottom = WallHeight, railTop = CageHeight;
            float[] railHeights = { railBottom + (railTop - railBottom) * 0.33f, railBottom + (railTop - railBottom) * 0.66f, railTop };
            // El lateral de la cámara (z negativo) va abierto, como en una transmisión: sus barrotes quedaban delante de los jugadores.
            float farSide = halfW + thickness * 0.5f;
            FenceRun(new Vector3(-outerL, 0f, farSide), new Vector3(outerL, 0f, farSide), railHeights);

            for (int end = -1; end <= 1; end += 2)
            {
                float x = end * (halfL + thickness * 0.5f);
                FenceRun(new Vector3(x, 0f, -outerW), new Vector3(x, 0f, outerW), railHeights);
            }
        }

        private void FenceRun(Vector3 from, Vector3 to, float[] railHeights)
        {
            Vector3 along = to - from;
            float length = along.magnitude;
            int posts = Mathf.Max(2, Mathf.RoundToInt(length / CagePostSpacing) + 1);
            for (int i = 0; i < posts; i++)
            {
                Vector3 at = Vector3.Lerp(from, to, i / (posts - 1f));
                StaticShape("Poste", MeshKit.Box, CageSteel, new Vector3(at.x, CageHeight * 0.5f, at.z), new Vector3(CagePost, CageHeight, CagePost));
            }

            Vector3 middle = (from + to) * 0.5f;
            bool alongX = Mathf.Abs(along.x) > Mathf.Abs(along.z);
            foreach (float h in railHeights)
            {
                StaticShape("Baranda", MeshKit.Box, CageSteel, new Vector3(middle.x, h, middle.z),
                    alongX ? new Vector3(length, CageRail, CageRail) : new Vector3(CageRail, CageRail, length));
            }
        }

        private static void Rectangle(MeshBuilder b, float x0, float y0, float x1, float y1)
        {
            b.Stroke(new Vector2(x0, y0), new Vector2(x1, y0), LineWidth, LineHeight);
            b.Stroke(new Vector2(x1, y0), new Vector2(x1, y1), LineWidth, LineHeight);
            b.Stroke(new Vector2(x1, y1), new Vector2(x0, y1), LineWidth, LineHeight);
            b.Stroke(new Vector2(x0, y1), new Vector2(x0, y0), LineWidth, LineHeight);
        }

        private static void Circle(MeshBuilder b, Vector2 center, float radius)
        {
            Vector2 previous = center + new Vector2(radius, 0f);
            for (int i = 1; i <= CircleSegments; i++)
            {
                float a = i * Mathf.PI * 2f / CircleSegments;
                Vector2 next = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                b.Stroke(previous, next, LineWidth, LineHeight);
                previous = next;
            }
        }

        private void AddMesh(string name, MeshBuilder builder, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            Mesh mesh = builder.ToMesh();
            _meshes.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Materials.Get(color);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private void BuildGoals()
        {
            const float post = 0.12f;
            float halfGoal = _pitch.GoalHalfWidth;
            float height = _pitch.GoalHeight;
            Color white = Color.white;
            Color net = new Color(0.75f, 0.78f, 0.8f);
            for (int end = -1; end <= 1; end += 2)
            {
                float x = end * _pitch.HalfLength;
                float back = x + end * GoalDepth;
                // Postes y travesaño cilíndricos (con brillo por la luz de borde del material).
                StaticShape("Poste", MeshKit.Cylinder, white, new Vector3(x, height * 0.5f, -halfGoal), new Vector3(post, height, post));
                StaticShape("Poste", MeshKit.Cylinder, white, new Vector3(x, height * 0.5f, halfGoal), new Vector3(post, height, post));
                StaticShape("Larguero", MeshKit.Cylinder, white, new Vector3(x, height, 0f), new Vector3(post, halfGoal * 2f + post, post),
                    Quaternion.Euler(90f, 0f, 0f));
                // Armazón de la red y, entre los caños, la malla de hilos: de cerca se ve la tribuna a través.
                StaticShape("Red", MeshKit.Box, net, new Vector3(back, height * 0.5f, -halfGoal), new Vector3(0.05f, height, 0.05f));
                StaticShape("Red", MeshKit.Box, net, new Vector3(back, height * 0.5f, halfGoal), new Vector3(0.05f, height, 0.05f));
                StaticShape("Red", MeshKit.Box, net, new Vector3(back, height, 0f), new Vector3(0.05f, 0.05f, halfGoal * 2f));
                StaticShape("Red", MeshKit.Box, net, new Vector3((x + back) * 0.5f, height, -halfGoal), new Vector3(GoalDepth, 0.04f, 0.04f));
                StaticShape("Red", MeshKit.Box, net, new Vector3((x + back) * 0.5f, height, halfGoal), new Vector3(GoalDepth, 0.04f, 0.04f));
                var middle = new Vector3((x + back) * 0.5f, height * 0.5f, 0f);
                for (int side = -1; side <= 1; side += 2)
                {
                    StaticShape("Red", NetMesh(GoalDepth, height), net, middle + new Vector3(0f, 0f, side * halfGoal), Vector3.one, Quaternion.Euler(0f, 90f, 0f));
                }

                StaticShape("Red", NetMesh(halfGoal * 2f, GoalDepth), net, new Vector3(middle.x, height, 0f), Vector3.one, Quaternion.Euler(0f, 0f, 90f));
                Transform backNet = Shape("Red", NetMesh(halfGoal * 2f, height), net, new Vector3(back, height * 0.5f, 0f), Vector3.one);
                int k = end < 0 ? 0 : 1;
                _netBack[k] = backNet;
                _netRest[k] = backNet.localPosition;
            }
        }

        private const float NetCell = 0.24f, NetThread = 0.035f;

        /// <summary>Malla de la red: hilos cruzados en el plano YZ, de los dos lados, centrada en el origen.</summary>
        private Mesh NetMesh(float width, float height)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            void Thread(float z0, float y0, float z1, float y1)
            {
                for (int face = -1; face <= 1; face += 2)
                {
                    int first = vertices.Count;
                    vertices.Add(new Vector3(0f, y0, z0));
                    vertices.Add(new Vector3(0f, y1, z0));
                    vertices.Add(new Vector3(0f, y1, z1));
                    vertices.Add(new Vector3(0f, y0, z1));
                    for (int k = 0; k < 4; k++)
                    {
                        normals.Add(new Vector3(face, 0f, 0f));
                    }

                    int a = face < 0 ? 1 : 3, c = face < 0 ? 3 : 1;
                    triangles.Add(first);
                    triangles.Add(first + a);
                    triangles.Add(first + 2);
                    triangles.Add(first);
                    triangles.Add(first + 2);
                    triangles.Add(first + c);
                }
            }

            const float half = NetThread * 0.5f;
            int columns = Mathf.Max(1, Mathf.RoundToInt(width / NetCell)), rows = Mathf.Max(1, Mathf.RoundToInt(height / NetCell));
            for (int i = 0; i <= columns; i++)
            {
                float z = ((float)i / columns - 0.5f) * width;
                Thread(z - half, -height * 0.5f, z + half, height * 0.5f);
            }

            for (int i = 0; i <= rows; i++)
            {
                float y = ((float)i / rows - 0.5f) * height;
                Thread(-width * 0.5f, y - half, width * 0.5f, y + half);
            }

            var mesh = new Mesh { name = "Red" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            _meshes.Add(mesh);
            return mesh;
        }

        // ---- Jugadores, balón e indicadores -----------------------------------------------------------------------------

        private const int LargePitchTeamSize = 7;          // desde este tamaño de equipo (11 contra 11) se agrandan los jugadores
        private const float LargePitchPlayerScale = 1.22f;
        private const float TeamMarkScale = 1.05f;
        private const float TeamMarkHeight = 0.03f;
        private static readonly Color HomeMarkColor = new Color(0.1f, 0.85f, 0.95f);
        private static readonly Color AwayMarkColor = new Color(0.95f, 0.3f, 0.2f);
        private const float KeeperBuild = 1.05f;
        private const float MinBuild = 0.94f;
        private const float BuildRange = 0.1f;
        private const int BuildStep = 7;
        private const int BuildSteps = 11;
        private const float DirtFullMinute = 90f;
        private const float MaxDirt = 0.85f;

        private readonly bool _homeKeeper, _awayKeeper;

        private bool WearsGloves(int index) => index % _perTeam == 0 && (index < _perTeam ? _homeKeeper : _awayKeeper);

        private void BuildPlayers(KitColors homeKit, KitColors awayKit)
        {
            Materials.SetDirt(0f); // partido nuevo, ropa limpia
            Materials.SetSweat(0f);
            PlayerNames.Reset();
            _teamMarks = new GameObject[_players.Length];
            for (int i = 0; i < _players.Length; i++)
            {
                bool home = i < _perTeam;
                bool keeper = WearsGloves(i);
                KitColors kit = home ? homeKit : awayKit;
                if (keeper)
                {
                    // Los porteros visten distinto que los jugadores de campo de ambos equipos.
                    Color gk = home ? new Color(0.55f, 0.85f, 0.15f) : new Color(0.95f, 0.55f, 0.1f);
                    kit = new KitColors { Shirt = gk, Secondary = gk, Shorts = new Color(0.1f, 0.1f, 0.1f), Socks = gk, Pattern = KitPattern.Solid };
                }

                var look = new PlayerLook
                {
                    Shirt = kit.Shirt,
                    Secondary = kit.Secondary,
                    Pattern = kit.Pattern,
                    Shorts = kit.Shorts,
                    Socks = kit.Socks,
                    Skin = SkinTones[(i * 7 + 3) % SkinTones.Length],
                    Hair = HairColors[(i * 5 + 1) % HairColors.Length],
                    Boots = BootColors[(i * BootStep + 2) % BootColors.Length],
                    // Aspecto determinista: cada jugador tiene siempre el mismo peinado y barba.
                    HairStyle = (i * 13 + 5) % HairStyles,
                    FacialHair = FacialHairFor(i),
                    FaceVariant = (i * FaceStep + 1) % FaceAtlas.Looks,
                    Number = _shirtNumbers != null && i < _shirtNumbers.Length ? _shirtNumbers[i] : 0,
                    NameSlot = _shirtNames != null && i < _shirtNames.Length ? PlayerNames.Register(_shirtNames[i]) : 0,
                    Crest = (int)kit.Pattern % PlayerAtlasData.CrestCount,
                    Keeper = keeper,
                    Gloves = home ? new Color(0.95f, 0.9f, 0.2f) : new Color(0.25f, 0.8f, 0.95f)
                };
                // Contextura: los arqueros, algo más altos; el resto varía un poco (determinista, sin azar).
                float build = keeper ? KeeperBuild : MinBuild + (i * BuildStep % BuildSteps) * BuildRange / (BuildSteps - 1);
                // En la cancha grande los jugadores se ven chicos: se agrandan un poco y cada uno lleva una marca de su equipo en el piso
                // (celeste el tuyo, rojo el rival), para distinguirlos aunque las camisetas se parezcan.
                if (_perTeam >= LargePitchTeamSize)
                {
                    build *= LargePitchPlayerScale;
                }

                _players[i] = new PlayerModel(_root.transform, "Jugador" + i, look, i * 0.7f, build, _meshes);
                Transform mark = Shape("MarcaEquipo", MeshKit.Disc, home ? HomeMarkColor : AwayMarkColor, Vector3.zero, new Vector3(TeamMarkScale, 1f, TeamMarkScale));
                mark.SetParent(_players[i].Root, false);
                mark.localPosition = new Vector3(0f, TeamMarkHeight, 0f);
                _teamMarks[i] = mark.gameObject;
            }

            PlayerNames.Publish(); // los apellidos de la espalda, ya anotados, a la textura global
        }

        private const int BootStep = 5; // paso primo con la cantidad de colores: cada jugador su botín, repartidos parejo
        /// <summary>Colores de botín que se reparten entre los jugadores (también los usa la galería de calidad).</summary>
        public static readonly Color[] BootColors =
        {
            new Color(0.08f, 0.08f, 0.08f), new Color(0.93f, 0.93f, 0.93f), new Color(0.95f, 0.45f, 0.08f), new Color(0.1f, 0.3f, 0.8f),
            new Color(0.95f, 0.85f, 0.15f), new Color(0.85f, 0.12f, 0.15f), new Color(0.55f, 0.58f, 0.62f)
        };
        private const int FaceStep = 5; // paso primo con el número de rostros (12): jugadores seguidos no repiten rostro
        private const uint FacialHairHash = 2654435761u;
        private const float EyeHeight = 1.65f;      // altura de los ojos para mirar el balón arriba o abajo
        private const float MinLookDistance = 0.5f;
        private const int FacialHairBuckets = 10, BeardBuckets = 2, GoateeBuckets = 2; // de cada 10: 2 con barba y 2 con candado

        /// <summary>Barba o candado de un jugador, elegido por hash (siempre el mismo para el mismo lugar).</summary>
        private static int FacialHairFor(int index)
        {
            int bucket = (int)(((uint)(index + 1) * FacialHairHash >> 16) % FacialHairBuckets);
            return bucket < BeardBuckets ? 1 : bucket < BeardBuckets + GoateeBuckets ? 2 : 0;
        }

        /// <summary>LOD de dos niveles: pasada <see cref="PlayerModel.FarDistance"/> desde la cámara activa (con 2 m de histéresis) el jugador se dibuja con la malla simplificada.</summary>
        private void UpdateDetail(PlayerModel model, Vector3 position)
        {
            if (_camera == null)
            {
                return;
            }

            float far = PlayerModel.FarDistance * (GraphicsQuality.Level >= GraphicsQuality.PcLevel ? GraphicsQuality.PcDetailScale : 1f);
            float limit = model.IsFar ? far - LodHysteresis : far;
            model.SetFar((position - _camera.transform.position).sqrMagnitude > limit * limit);
        }

        private void BuildBall()
        {
            _ball = Shape("Balon", MeshKit.Sphere, Color.white, Vector3.zero, new Vector3(BallVisualSize, BallVisualSize, BallVisualSize));
            // Unos parches oscuros para que se vea girar.
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f;
                var patch = Shape("Parche", MeshKit.Sphere, new Color(0.1f, 0.1f, 0.12f), Vector3.zero, new Vector3(0.35f, 0.35f, 0.35f));
                patch.SetParent(_ball, false);
                patch.localPosition = new Vector3(Mathf.Cos(a) * 0.36f, (i % 2 == 0 ? 0.15f : -0.15f), Mathf.Sin(a) * 0.36f);
            }

            _ballShadow = Shape("SombraBalon", MeshKit.Disc, new Color(0.03f, 0.14f, 0.05f), Vector3.zero, new Vector3(0.5f, 1f, 0.5f));

            // Estela blanca sutil cuando el balón va muy rápido (tiros y pases fuertes).
            _trail = _ball.gameObject.AddComponent<TrailRenderer>();
            _trail.time = TrailSeconds;
            _trail.startWidth = BallVisualSize * 0.8f;
            _trail.endWidth = 0f;
            _trail.sharedMaterial = Materials.Get(new Color(0.95f, 0.95f, 0.95f));
            _trail.shadowCastingMode = ShadowCastingMode.Off;
            _trail.receiveShadows = false;
            _trail.emitting = false;
        }

        private void BuildIndicators()
        {
            _controlArrow = Shape("FlechaControl", MeshKit.Arrow, new Color(1f, 0.85f, 0.05f), Vector3.zero, new Vector3(0.55f, 0.6f, 0.55f));
            _controlRing = Shape("AroControl", MeshKit.Disc, new Color(1f, 0.85f, 0.05f), Vector3.zero, new Vector3(1.6f, 1f, 1.6f));
            _targetRing = Shape("AroDestino", MeshKit.Disc, Color.white, Vector3.zero, new Vector3(1.4f, 1f, 1.4f));
            // Aro tenue: el jugador que tomarías al pulsar CAMBIAR.
            _switchRing = Shape("AroCambio", MeshKit.Disc, new Color(0.55f, 0.5f, 0.2f), Vector3.zero, new Vector3(1.3f, 1f, 1.3f));

            // Flecha de apuntado en el césped para los saques (verde → amarillo → rojo según la carga).
            _aimMaterials[0] = Materials.Get(new Color(0.3f, 0.9f, 0.35f));
            _aimMaterials[1] = Materials.Get(new Color(1f, 0.85f, 0.2f));
            _aimMaterials[2] = Materials.Get(new Color(0.95f, 0.3f, 0.2f));
            _aimShaft = Shape("FlechaSaque", MeshKit.Box, Color.white, Vector3.zero, Vector3.one);
            _aimHead = Shape("PuntaSaque", MeshKit.Box, Color.white, Vector3.zero, Vector3.one);
            _aimShaftRenderer = _aimShaft.GetComponent<Renderer>();
            _aimHeadRenderer = _aimHead.GetComponent<Renderer>();
            _aimShaft.gameObject.SetActive(false);
            _aimHead.gameObject.SetActive(false);
        }

        // ---- Dibujo por fotograma ---------------------------------------------------------------------------------

        /// <summary>Dibuja el estado interpolado entre dos instantáneas.</summary>
        /// <param name="previous">Instantánea anterior.</param>
        /// <param name="current">Instantánea actual.</param>
        /// <param name="alpha">Fracción entre ambas (0..1).</param>
        /// <param name="controlled">Índice del jugador controlado, o -1.</param>
        /// <param name="passTarget">Índice del receptor previsto del pase, o -1.</param>
        /// <param name="deltaTime">Tiempo del fotograma.</param>
        /// <param name="switchTarget">Jugador que tomarías con CAMBIAR, o -1.</param>
        // ------------------------------------------------------------------ introducción de TV

        private const float IntroRowInset = 10f;          // las filas de la foto quedan a esta distancia de la banda de los bancos
        private const float IntroRowGap = 1.35f;          // separación entre jugadores de la fila
        private const float IntroTeamCenterX = 9f;        // el local, a un lado del centro; el visitante, al otro
        private const float IntroAerialSeconds = 2f;      // plano aéreo antes de que salga el primero
        private const float IntroHostDelay = 0f;          // los dos equipos salen juntos, de a pares (como en las transmisiones); con un valor mayor el local sale después
        private const float IntroTunnelSeconds = 3.4f;     // la toma de la boca del túnel dura esto, a partir de que sale el trío arbitral
        private const float IntroTunnelSide = 1.5f, IntroTunnelHeight = 2.6f, IntroTunnelDistance = 7f, IntroTunnelLook = 1.3f; // por encima de las cabezas: los jugadores pasan por debajo, no a través de la cámara
        private const float IntroOfficialsLead = 1.2f;   // el trío arbitral sale este tiempo antes que el primer jugador
        private const float IntroGap = 0.28f;             // entre un jugador y el siguiente al salir del túnel
        private const float IntroWalkSpeed = 3.1f;        // m/s al salir del túnel (trote suave)
        private const int IntroGroupSize = 3;              // grupo de presentación cuando la formación no sirve (cancha cerrada); si no, línea por línea
        private const float IntroGroupSeconds = 2.4f;      // cada grupo se queda este tiempo frente a la cámara
        private const float IntroGroupTail = 0.7f;         // y al final la cámara se abre un momento para ver al equipo completo
        private const float IntroGroupDistance = 6.6f, IntroGroupHeight = 1.5f, IntroGroupLook = 1.2f;
        private const float IntroRunSpeed = 4.4f;         // m/s hacia su posición de saque
        private const float IntroRunJitter = 0.7f;        // no arrancan todos a la vez
        private const float IntroEndPause = 0.4f;
        private const float IntroPhotoDistance = 14f;     // la cámara de la foto, a esta distancia de la fila
        private const float IntroPhotoHeight = 1.9f;
        private const float IntroWideHeight = 7f, IntroWideDistance = 25f; // la toma general abarca las dos filas
        private const float IntroCameraResponse = 2.6f;
        private bool _teamIntro;
        private float _teamIntroTime;
        private float[] _tiSlotX, _tiSlotY, _tiStart, _tiArrive, _tiKickX, _tiKickY, _tiRunStart, _tiRunSeconds;
        private float _tiPhotoFirst, _tiPhotoSecond, _tiRunBegin, _tiEnd;
        private int _tiFirstTeam, _tiSecondTeam;

        /// <summary>Terminó la introducción (ya están en sus posiciones de saque).</summary>
        public bool TeamIntroDone { get; private set; }

        /// <summary>Equipo (índice del motor) que se está presentando ahora en la placa de TV, o -1; cambia a lo largo de la secuencia.</summary>
        public int IntroTeamShown { get; private set; } = -1;

        /// <summary>Hay una introducción en curso.</summary>
        public bool TeamIntroRunning => _teamIntro;

        /// <summary>La introducción está en la salida del túnel (plano aéreo y toma general): ahí va el cartel del partido; después, las alineaciones.</summary>
        public bool IntroWalkOut { get; private set; }

        private int[][] _tiLines;   // por equipo: cuántos jugadores tiene cada línea que se presenta (arquero, defensores, mediocampistas, delanteros)

        /// <summary>
        /// Líneas de la formación a presentar, en el orden de los puestos: «4-4-2» da 1, 4, 4, 2 (el arquero va solo). Si el nombre no sirve (cancha cerrada, o la
        /// suma no da los jugadores del equipo) se presenta de a tres.
        /// </summary>
        /// <param name="formation">Nombre de la formación.</param>
        /// <param name="players">Jugadores del equipo.</param>
        public static int[] IntroLinesFor(string formation, int players)
        {
            var lines = new System.Collections.Generic.List<int>();
            int total = 0;
            if (!string.IsNullOrEmpty(formation))
            {
                foreach (string part in formation.Split('-'))
                {
                    if (!int.TryParse(part, out int count) || count <= 0)
                    {
                        total = -1;
                        break;
                    }

                    lines.Add(count);
                    total += count;
                }
            }

            if (total == players - 1)
            {
                lines.Insert(0, 1);
                return lines.ToArray();
            }

            var fallback = new System.Collections.Generic.List<int>();
            for (int left = players; left > 0; left -= IntroGroupSize)
            {
                fallback.Add(Mathf.Min(IntroGroupSize, left));
            }

            return fallback.ToArray();
        }

        private float PresentSeconds(int team) => _tiLines[team].Length * IntroGroupSeconds + IntroGroupTail;

        /// <summary>Se está presentando un grupo de jugadores de a tres frente a la cámara.</summary>
        public bool IntroPresenting { get; private set; }

        /// <summary>Equipo (índice del motor) del grupo que se presenta.</summary>
        public int IntroGroupTeam { get; private set; }

        /// <summary>Primer jugador del grupo (posición dentro del equipo, 0 = arquero).</summary>
        public int IntroGroupFirst { get; private set; }

        /// <summary>Cuántos jugadores tiene el grupo (hasta tres).</summary>
        public int IntroGroupLength { get; private set; }

        /// <summary>
        /// Lugar de un jugador en el dibujo de la formación, entre 0 y 1: <paramref name="lateral"/> de lado a lado y <paramref name="depth"/> del arco propio (0) al ataque (1),
        /// calculado con las posiciones de saque. Solo vale una vez empezada la introducción.
        /// </summary>
        /// <param name="team">Equipo del motor.</param>
        /// <param name="k">Posición dentro del equipo.</param>
        /// <param name="lateral">Posición lateral.</param>
        /// <param name="depth">Profundidad.</param>
        public bool IntroSlot(int team, int k, out float lateral, out float depth)
        {
            lateral = 0.5f;
            depth = 0f;
            if (_tiKickX == null || k < 0 || k >= _perTeam)
            {
                return false;
            }

            float mean = 0f, min = float.MaxValue, max = float.MinValue;
            for (int j = 0; j < _perTeam; j++)
            {
                float x = _tiKickX[team * _perTeam + j];
                mean += x;
                min = Mathf.Min(min, Mathf.Abs(x));
                max = Mathf.Max(max, Mathf.Abs(x));
            }

            float attack = mean <= 0f ? 1f : -1f;                       // hacia dónde ataca (el equipo que está en la mitad negativa ataca hacia +x)
            int i = team * _perTeam + k;
            float own = _tiKickX[i] * attack;                            // creciente hacia el ataque
            float lo = -max, hi = -min;                                  // los jugadores están todos del lado propio
            depth = hi > lo ? Mathf.Clamp01((own - lo) / (hi - lo)) : 0.5f;
            lateral = Mathf.Clamp01(0.5f + _tiKickY[i] * attack / (2f * _pitch.HalfWidth * 0.8f));
            return true;
        }

        /// <summary>
        /// Empieza la introducción de TV: el visitante y después el local salen del túnel en fila y se ubican en dos filas frente a la cámara, cada equipo
        /// posa para la foto y por último todos corren a su posición de saque. Es solo visual: el motor espera.
        /// </summary>
        /// <param name="kickoff">Posiciones de saque (donde terminan los jugadores).</param>
        /// <param name="hostIsSecondTeam">El dueño de casa es el segundo equipo del motor.</param>
        /// <param name="homeFormation">Formación del primer equipo del motor (para presentarlo por líneas).</param>
        /// <param name="awayFormation">Formación del segundo equipo del motor.</param>
        public void BeginTeamIntro(MatchSnapshot kickoff, bool hostIsSecondTeam, string homeFormation = null, string awayFormation = null)
        {
            ShowMarks(false);
            _tiLines = new[] { IntroLinesFor(homeFormation, _perTeam), IntroLinesFor(awayFormation, _perTeam) };
            int n = _players.Length;
            _tiSlotX = new float[n]; _tiSlotY = new float[n]; _tiStart = new float[n]; _tiArrive = new float[n];
            _tiKickX = new float[n]; _tiKickY = new float[n]; _tiRunStart = new float[n]; _tiRunSeconds = new float[n];
            int host = hostIsSecondTeam ? 1 : 0;
            _tiFirstTeam = 1 - host;   // sale primero el visitante
            _tiSecondTeam = host;
            float rowY = -(_pitch.HalfWidth - IntroRowInset);
            Vector2 mouth = TunnelMouth;
            float lastArrive = 0f;
            for (int i = 0; i < n; i++)
            {
                int team = i < _perTeam ? 0 : 1;
                int k = i % _perTeam;
                bool isHost = team == host;
                float centerX = (isHost ? 1f : -1f) * IntroTeamCenterX;
                _tiSlotX[i] = centerX + (k - (_perTeam - 1) * 0.5f) * IntroRowGap;
                _tiSlotY[i] = rowY;
                float teamStart = IntroAerialSeconds + (isHost ? IntroHostDelay : 0f);
                _tiStart[i] = teamStart + k * IntroGap;
                float dx = _tiSlotX[i] - mouth.x, dy = _tiSlotY[i] - mouth.y;
                _tiArrive[i] = _tiStart[i] + Mathf.Sqrt(dx * dx + dy * dy) / IntroWalkSpeed;
                lastArrive = Mathf.Max(lastArrive, _tiArrive[i]);
                _tiKickX[i] = kickoff.PlayerX[i];
                _tiKickY[i] = kickoff.PlayerY[i];
            }

            _tiPhotoFirst = lastArrive + 0.4f;
            _tiPhotoSecond = _tiPhotoFirst + PresentSeconds(_tiFirstTeam);
            _tiRunBegin = _tiPhotoSecond + PresentSeconds(_tiSecondTeam);
            float end = _tiRunBegin;
            for (int i = 0; i < n; i++)
            {
                float jitter = ((i * 37) % 11) / 10f;
                _tiRunStart[i] = _tiRunBegin + IntroRunJitter * jitter;
                float dx = _tiKickX[i] - _tiSlotX[i], dy = _tiKickY[i] - _tiSlotY[i];
                _tiRunSeconds[i] = Mathf.Sqrt(dx * dx + dy * dy) / IntroRunSpeed;
                end = Mathf.Max(end, _tiRunStart[i] + _tiRunSeconds[i]);
            }

            _tiEnd = end + IntroEndPause;
            _teamIntro = true;
            TeamIntroDone = false;
            IntroTeamShown = -1;
            _teamIntroTime = 0f;
            _camReady = false;
        }

        /// <summary>Corta la introducción (la persona la saltó o terminó): los jugadores quedan donde dice el motor.</summary>
        public void EndTeamIntro()
        {
            ShowMarks(true);
            _teamIntro = false;
            TeamIntroDone = false;
            IntroTeamShown = -1;
            IntroPresenting = false;
            IntroWalkOut = false;
            _camReady = false; // la transmisión retoma desde su toma
        }

        private bool IntroPose(int i, out float x, out float y, out float heading, out float speed)
        {
            float t = _teamIntroTime;
            Vector2 mouth = TunnelMouth;
            x = mouth.x; y = mouth.y; heading = 0f; speed = 0f;
            if (t < _tiStart[i])
            {
                return false; // todavía en el túnel
            }

            float faceCamera = 90f; // hacia +Y del motor: la cámara está del lado del campo, mirando al túnel
            if (t < _tiArrive[i])
            {
                float u = Mathf.Clamp01((t - _tiStart[i]) / Mathf.Max(_tiArrive[i] - _tiStart[i], 1e-3f));
                float jitter = (((i * 13) % 5) - 2) * TunnelHalfWidth * 0.2f;
                x = Mathf.Lerp(mouth.x + jitter, _tiSlotX[i], u);
                y = Mathf.Lerp(mouth.y, _tiSlotY[i], u);
                heading = Mathf.Atan2(_tiSlotY[i] - mouth.y, _tiSlotX[i] - mouth.x - jitter) * Mathf.Rad2Deg;
                speed = IntroWalkSpeed;
                return true;
            }

            if (t < _tiRunStart[i])
            {
                x = _tiSlotX[i]; y = _tiSlotY[i]; heading = faceCamera; speed = 0f; // posan mirando a cámara
                return true;
            }

            float run = (t - _tiRunStart[i]) / Mathf.Max(_tiRunSeconds[i], 1e-3f);
            if (run >= 1f)
            {
                x = _tiKickX[i]; y = _tiKickY[i];
                heading = Mathf.Atan2(0f - _tiKickY[i], 0f - _tiKickX[i]) * Mathf.Rad2Deg;
                return true;
            }

            float e = run * run * (3f - 2f * run);
            x = Mathf.Lerp(_tiSlotX[i], _tiKickX[i], e);
            y = Mathf.Lerp(_tiSlotY[i], _tiKickY[i], e);
            heading = Mathf.Atan2(_tiKickY[i] - _tiSlotY[i], _tiKickX[i] - _tiSlotX[i]) * Mathf.Rad2Deg;
            speed = IntroRunSpeed;
            return true;
        }

        /// <summary>Cámara de la introducción según el momento: aérea, general sobre las filas, foto de cada equipo y vuelta a la transmisión.</summary>
        private void IntroCamera(float deltaTime, out Vector3 position, out Vector3 lookAt)
        {
            float t = _teamIntroTime;
            float rowY = -(_pitch.HalfWidth - IntroRowInset);
            float s = _cameraScale;
            Vector3 targetPos, targetLook;
            IntroTeamShown = -1;
            IntroPresenting = false;
            IntroWalkOut = t < _tiPhotoFirst;
            if (t < IntroAerialSeconds)
            {
                targetPos = new Vector3(0f, IntroHeight * 0.55f * s, -IntroHeight * 0.45f * s);
                targetLook = new Vector3(0f, 0f, -_pitch.HalfWidth * 0.5f);
            }
            else if (t < IntroAerialSeconds + IntroTunnelSeconds)
            {
                // Toma de la boca del túnel: cerca y apenas por encima de las cabezas, mientras salen el trío arbitral y los primeros pares.
                Vector2 mouth = TunnelMouth;
                targetPos = new Vector3(mouth.x + IntroTunnelSide, IntroTunnelHeight, mouth.y + IntroTunnelDistance * s);
                targetLook = new Vector3(mouth.x, IntroTunnelLook, mouth.y);
            }
            else if (t < _tiPhotoFirst)
            {
                targetPos = new Vector3(0f, IntroWideHeight * s, rowY + IntroWideDistance * s);
                targetLook = new Vector3(0f, 1.1f, rowY - 1f);
            }
            else if (t < _tiRunBegin)
            {
                // Presentación: la cámara va línea por línea (arquero, defensores, mediocampistas, delanteros; cada una un rato), y al final se abre un momento para ver al equipo completo.
                bool first = t < _tiPhotoSecond;
                int team = first ? _tiFirstTeam : _tiSecondTeam;
                float u = t - (first ? _tiPhotoFirst : _tiPhotoSecond);
                int[] lines = _tiLines[team];
                int g = Mathf.Min(lines.Length - 1, (int)(u / IntroGroupSeconds));
                bool tail = u >= lines.Length * IntroGroupSeconds;
                int firstK = 0;
                for (int j = 0; j < g; j++)
                {
                    firstK += lines[j];
                }

                int length = lines[g];
                float centre = TeamCenterX(team) + (firstK + (length - 1) * 0.5f - (_perTeam - 1) * 0.5f) * IntroRowGap;
                if (tail)
                {
                    centre = TeamCenterX(team);
                    targetPos = new Vector3(centre, IntroPhotoHeight, rowY + IntroPhotoDistance * s);
                    targetLook = new Vector3(centre, 1.2f, rowY);
                }
                else
                {
                    targetPos = new Vector3(centre, IntroGroupHeight, rowY + IntroGroupDistance * s * Mathf.Max(1f, length / (float)IntroGroupSize)); // una línea de cuatro o cinco necesita más distancia que un trío
                    targetLook = new Vector3(centre, IntroGroupLook, rowY);
                }

                IntroTeamShown = team;
                IntroPresenting = !tail;
                IntroGroupTeam = team;
                IntroGroupFirst = firstK;
                IntroGroupLength = length;
            }
            else
            {
                CameraTuning c = ViewTuning.Current.Camera;
                targetPos = new Vector3(0f, c.Height * s, -c.Distance * s);
                targetLook = new Vector3(0f, 0f, 2f);
            }

            float blend = 1f - Mathf.Exp(-IntroCameraResponse * deltaTime);
            _camPosition = _camReady ? Vector3.Lerp(_camPosition, targetPos, blend) : targetPos;
            _camLook = _camReady ? Vector3.Lerp(_camLook, targetLook, blend) : targetLook;
            _camReady = true;
            position = _camPosition;
            lookAt = _camLook;
        }

        private float TeamCenterX(int team)
        {
            bool isHost = team == (_tiSecondTeam);
            return (isHost ? 1f : -1f) * IntroTeamCenterX;
        }

        // ------------------------------------------------------------------ salida al vestuario

        private const float WalkInsetFromLine = 4f;       // los dos equipos se saludan a esta distancia de la banda de los bancos
        private const float GreetRowGap = 0.9f;           // separación entre jugadores de la fila del saludo
        private const float GreetHalfGap = 2f;            // mitad de la distancia entre las dos filas
        private const float GreetEndSeconds = 9f;         // el saludo termina a los 9 s y empiezan a irse
        private const float TunnelHalfWidth = 2.2f;
        private bool _walkOff;
        private float _walkOffTime;
        private float[] _woStartX, _woStartY, _woGreetX, _woGreetY, _woArrive, _woLeave, _woSpeed, _woFace;
        private bool[] _woGone;

        /// <summary>Todos los jugadores ya entraron al túnel.</summary>
        public bool WalkOffDone { get; private set; }

        /// <summary>Boca del túnel de vestuarios (engine X, Y): en el medio de la banda de los bancos, detrás de los carteles.</summary>
        private Vector2 TunnelMouth => new Vector2(0f, -(_pitch.HalfWidth + BoardDistance + 1.3f));

        /// <summary>
        /// Empieza la salida del campo al terminar el partido: cada jugador deja de correr y camina hacia la banda de los bancos, los dos equipos se
        /// saludan enfrentados en dos filas y después van entrando al túnel de a uno (no todos a la vez, y con ritmos distintos). Es solo visual:
        /// el motor ya terminó el partido.
        /// </summary>
        /// <param name="final">Posiciones al final del partido.</param>
        public void BeginWalkOff(MatchSnapshot final)
        {
            int n = _players.Length;
            _woStartX = new float[n]; _woStartY = new float[n]; _woGreetX = new float[n]; _woGreetY = new float[n];
            _woArrive = new float[n]; _woLeave = new float[n]; _woSpeed = new float[n]; _woFace = new float[n];
            _woGone = new bool[n];
            float rowY = -(_pitch.HalfWidth - WalkInsetFromLine);
            for (int i = 0; i < n; i++)
            {
                bool home = i < _perTeam;
                int k = i % _perTeam;
                _woStartX[i] = final.PlayerX[i];
                _woStartY[i] = final.PlayerY[i];
                // Dos filas enfrentadas junto a la banda, cada jugador frente a su par (el arquero también): el del local mira al visitante.
                _woGreetX[i] = (home ? -1f : 1f) * GreetHalfGap;
                _woGreetY[i] = rowY + (k - (_perTeam - 1) * 0.5f) * GreetRowGap * (_perTeam > 5 ? 1f : 2.5f);
                _woFace[i] = home ? 0f : 180f; // grados: hacia +X (local) o hacia −X (visitante)
                float distance = Mathf.Sqrt((_woGreetX[i] - _woStartX[i]) * (_woGreetX[i] - _woStartX[i]) + (_woGreetY[i] - _woStartY[i]) * (_woGreetY[i] - _woStartY[i]));
                float jitter = ((i * 37) % 11) / 10f;                       // 0..1 fijo por jugador
                float toGreet = 2.6f + 0.6f * jitter;                        // m/s: pasan del trote a la caminata
                _woArrive[i] = 0.8f + 0.12f * k + distance / toGreet;
                _woLeave[i] = GreetEndSeconds + (home ? 0f : 1.5f) + 0.55f * k + 1.2f * jitter; // se van escalonados, primero el local
                _woSpeed[i] = 1.9f + 0.7f * (1f - jitter) + (k == 0 ? -0.3f : 0f);              // los arqueros, un poco más lentos
            }

            _walkOff = true;
            WalkOffDone = false;
            _walkOffTime = 0f;
        }

        /// <summary>Corta la salida (por ejemplo al volver al menú).</summary>
        public void EndWalkOff()
        {
            _walkOff = false;
            WalkOffDone = false;
        }

        /// <summary>Posición, rumbo y velocidad de un jugador durante la salida; devuelve falso cuando ya entró al túnel.</summary>
        private bool WalkOffPose(int i, out float x, out float y, out float heading, out float speed)
        {
            float t = _walkOffTime;
            Vector2 tunnel = TunnelMouth;
            x = _woStartX[i]; y = _woStartY[i]; heading = 0f; speed = 0f;
            if (t < _woArrive[i])
            {
                float u = Mathf.Clamp01(t / _woArrive[i]);
                float ease = u * u * (3f - 2f * u); // arranca frenando la carrera y llega caminando
                x = Mathf.Lerp(_woStartX[i], _woGreetX[i], ease);
                y = Mathf.Lerp(_woStartY[i], _woGreetY[i], ease);
                heading = Mathf.Atan2(_woGreetY[i] - _woStartY[i], _woGreetX[i] - _woStartX[i]) * Mathf.Rad2Deg;
                speed = Mathf.Lerp(3.2f, 1.4f, u);
                return true;
            }

            if (t < _woLeave[i])
            {
                x = _woGreetX[i]; y = _woGreetY[i]; heading = _woFace[i]; speed = 0f; // saludo
                return true;
            }

            float gx = _woGreetX[i], gy = _woGreetY[i];
            float dx = tunnel.x - gx, dy = tunnel.y - gy;
            float length = Mathf.Sqrt(dx * dx + dy * dy);
            float travelled = (t - _woLeave[i]) * _woSpeed[i];
            if (travelled >= length)
            {
                return false;
            }

            float w = travelled / length;
            // Se acercan a la boca del túnel por el centro de la fila (sin cruzar el banco): un leve desvío lateral por jugador.
            x = Mathf.Lerp(gx, tunnel.x + (((i * 13) % 5) - 2) * TunnelHalfWidth * 0.2f, w);
            y = Mathf.Lerp(gy, tunnel.y, w);
            heading = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
            speed = _woSpeed[i];
            return true;
        }

        public void Render(MatchSnapshot previous, MatchSnapshot current, float alpha, int controlled, int passTarget, float deltaTime,
            int switchTarget = -1)
        {
            _clock += deltaTime;
            if (current.CutCount != _cutsSeen)
            {
                _cutsSeen = current.CutCount; // corte de escena (córner): cámara y árbitros aparecen en su lugar
                SnapCamera();
                _officials?.CutTo();
            }

            if (previous.CutCount != current.CutCount)
            {
                alpha = 1f; // no se dibuja a nadie cruzando la cancha entre una toma y la otra
            }

            UpdateCornerView(current);

            if (_walkOff)
            {
                _walkOffTime += deltaTime;
            }

            if (_teamIntro)
            {
                _teamIntroTime += deltaTime;
                if (_teamIntroTime >= _tiEnd)
                {
                    TeamIntroDone = true;
                }
            }

            _confetti?.Update(deltaTime);
            _grass?.Update(deltaTime);
            _rain?.Update(deltaTime, new Vector2(Mathf.Lerp(previous.BallX, current.BallX, alpha), Mathf.Lerp(previous.BallY, current.BallY, alpha)),
                _camera != null ? _camera.transform.position : Vector3.zero);
            UpdateLedBoards(deltaTime);
            WatchMatch(current);
            UpdateCrowd(deltaTime, Mathf.Lerp(previous.BallX, current.BallX, alpha), (_hostIsSecondTeam ? -1f : 1f) * Mathf.Lerp(previous.MomentumBalance, current.MomentumBalance, alpha));
            UpdateCelebration(deltaTime);
            UpdateBigScreens(deltaTime);
            AnimateNets(deltaTime);
            float bx = Mathf.Lerp(previous.BallX, current.BallX, alpha);
            float by = Mathf.Lerp(previous.BallY, current.BallY, alpha);
            float bz = Mathf.Lerp(previous.BallZ, current.BallZ, alpha);

            // La ropa se va ensuciando a lo largo del partido.
            Materials.SetDirt(current.Minute / DirtFullMinute * MaxDirt);
            Materials.SetSweat(current.Minute / DirtFullMinute);
            _poseFrame++;
            _language.Update(current, deltaTime);
            for (int i = 0; i < _players.Length; i++)
            {
                PlayerModel model = _players[i];
                if (model == null)
                {
                    continue;
                }

                bool visible = !current.SentOff[i];
                model.SetVisible(visible);
                _visible[i] = visible;
                if (!visible)
                {
                    continue;
                }

                float x = Mathf.Lerp(previous.PlayerX[i], current.PlayerX[i], alpha);
                float y = Mathf.Lerp(previous.PlayerY[i], current.PlayerY[i], alpha);
                float heading = Mathf.LerpAngle(previous.PlayerHeading[i] * Mathf.Rad2Deg, current.PlayerHeading[i] * Mathf.Rad2Deg, alpha);
                float speed = Mathf.Lerp(previous.PlayerSpeed[i], current.PlayerSpeed[i], alpha);
                PlayerAction walkAction = current.PlayerAction[i];
                if (_teamIntro)
                {
                    if (!IntroPose(i, out x, out y, out heading, out speed))
                    {
                        model.SetVisible(false);
                        _visible[i] = false;
                        continue;
                    }

                    walkAction = PlayerAction.Idle;
                }

                if (_walkOff)
                {
                    if (_woGone[i] || !WalkOffPose(i, out x, out y, out heading, out speed))
                    {
                        _woGone[i] = true;
                        model.SetVisible(false);
                        _visible[i] = false;
                        continue;
                    }

                    walkAction = PlayerAction.Idle;
                }

                // Fuera de cuadro solo se lo coloca y se lo anima una de cada cuatro veces (22 jugadores con 20 huesos cada uno son lo más caro del fotograma en el teléfono).
                if (!_teamIntro && !_walkOff && !model.OnCamera && ((_poseFrame + i) & OffscreenPoseMask) != 0)
                {
                    Vector3 spot = ToUnity(x, y, 0f);
                    model.MoveOnly(spot);
                    _heads[i] = ToUnity(x, y, NameHeight);
                    continue;
                }

                // Presentación de los equipos: mientras posan frente a la cámara, firmes (brazos caídos, como los árbitros formados).
                model.Attention = _teamIntro && _teamIntroTime >= _tiArrive[i] && _teamIntroTime < _tiRunStart[i];

                // Ángulo hacia el balón relativo a la orientación (positivo = a la izquierda en el plano del motor).
                float toBall = Mathf.Atan2(by - y, bx - x) * Mathf.Rad2Deg;
                float relative = Mathf.DeltaAngle(heading, toBall);
                PlayerAction action = walkAction;
                bool knees = action == PlayerAction.KneeSlide; // el que se desliza de rodillas también levanta césped
                if ((action == PlayerAction.Slide || knees) && previous.PlayerAction[i] != action && _grass != null)
                {
                    float rad = heading * Mathf.Deg2Rad;
                    _grass.Emit(ToUnity(x, y, 0.05f), new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad)));
                }

                bool diveRight = false;
                bool saving = action == PlayerAction.Dive || action == PlayerAction.Save;
                if (saving)
                {
                    // De frente a la cancha y de costado hacia donde lo manda el motor: no gira en el aire.
                    diveRight = Mathf.DeltaAngle(heading, current.DiveSide[i] * 90f) < 0f;
                    relative = 0f;
                }

                model.MoveHeading = null;
                model.Posture = Posture.None;
                model.Guarding = false;
                if (!_teamIntro && !_walkOff && !saving)
                {
                    // El cuerpo hacia la pelota y los pies hacia donde va: retrocede, se corre de costado y se perfila (el arquero, mientras viaja el remate).
                    speed = _language.Pace(i, previous, current, speed, _tickRate, deltaTime);
                    model.MoveHeading = heading;
                    heading = _language.Face(i, current, heading, speed, toBall, deltaTime);
                    relative = Mathf.DeltaAngle(heading, toBall);
                    model.Posture = _language.PostureOf(i);
                    model.Guarding = _language.Guards(i, current, speed);
                    model.Tired = BodyLanguage.TiredAt(current);
                }

                model.DiveIn = current.DiveIn[i];
                model.Kneeling = current.Kneeling[i];
                // En el lateral, el que saca camina al balón con los brazos normales y solo cuando llega a la línea y se queda quieto levanta el balón.
                bool holdingThrow = current.Phase == MatchPhase.SetPiece && current.TakerIndex == i && current.Restart == RestartKind.ThrowIn && speed < HoldThrowMaxSpeed;
                bool holdingBall = current.OwnerIndex == i && WearsGloves(i) && current.BallZ > HoldBallHeight;
                float ballDistance = Mathf.Max(MinLookDistance, Mathf.Sqrt((bx - x) * (bx - x) + (by - y) * (by - y)));
                float lookPitch = Mathf.Atan2(bz - EyeHeight, ballDistance) * Mathf.Rad2Deg;
                if (i == _partyScorer)
                {
                    _partyHugging = action == PlayerAction.Hug;
                    _partyPosing = action != PlayerAction.CelebrateRun;
                }

                EmbraceFriend(i, model, action, deltaTime);

                UpdateDetail(model, ToUnity(x, y, 0f));
                LivingTuning living = ViewTuning.Current.Living;
                model.OnBall = current.OwnerIndex == i && !holdingBall;
                model.Alert = ballDistance < (model.Alert ? living.KeeperRelaxDistance : living.KeeperAlertDistance);
                model.Injured = current.Injured[i];
                model.Pose(ToUnity(x, y, 0f), heading, speed, ReferenceTopSpeed, action, -relative, diveRight, deltaTime,
                    current.DiveHeight[i], holdingThrow, holdingBall, lookPitch);
                if (BlocksTheShot(i, ToUnity(x, y, 0f)))
                {
                    model.SetVisible(false);
                }

                if (WearsGloves(i))
                {
                    ReachForBall(i, model, previous, current, saving, new Vector3(bx, bz, by), deltaTime);
                }

                _heads[i] = ToUnity(x, y, NameHeight);
            }

            if (_teamIntro)
            {
                // Los árbitros encabezan la salida: salen un instante antes que los jugadores y esperan frente a la cámara.
                float rowY = -(_pitch.HalfWidth - IntroRowInset);
                _officials?.IntroUpdate(_teamIntroTime, IntroAerialSeconds - IntroOfficialsLead, TunnelMouth, new Vector2(0f, rowY), _tiRunBegin, Vector2.zero, deltaTime);
            }
            else
            {
                _officials?.Update(previous, current, alpha, deltaTime, !_walkOff);
            }

            if (_walkOff && !WalkOffDone)
            {
                bool all = true;
                for (int i = 0; i < _woGone.Length && all; i++)
                {
                    all = _woGone[i] || _players[i] == null || !_visible[i]; // el expulsado ya no está en la cancha
                }

                WalkOffDone = all;
            }

            if (_ball != null)
            {
                Vector3 ballPosition = ToUnity(bx, by, bz + BallVisualSize * 0.5f);
                if (_inHands > 0f && _ballInHands >= 0)
                {
                    ballPosition = Vector3.Lerp(ballPosition, _handsAt, _inHands); // agarrada en la estirada: va con las manos, no por su cuenta
                    bz = Mathf.Max(0f, ballPosition.y - BallVisualSize * 0.5f);
                    bx = ballPosition.x;
                    by = ballPosition.z;
                }

                RollBall(ballPosition);
                _ball.localPosition = ballPosition;
                float shadow = 0.5f * Mathf.Clamp(1f - bz * 0.08f, 0.3f, 1f);
                _ballShadow.localScale = new Vector3(shadow, 1f, shadow);
                _ballShadow.localPosition = ToUnity(bx, by, 0.03f);
            }

            if (_controlArrow != null)
            {
                if (CelebrationCloseUp)
                {
                    controlled = passTarget = switchTarget = -1; // en los planos del festejo no hay flechas ni aros
                }

                PlaceIndicator(_controlArrow, previous, current, alpha, controlled, ArrowHeight + Mathf.Sin(_clock * 5f) * ArrowBob);
                PlaceIndicator(_controlRing, previous, current, alpha, controlled, 0.035f);
                PlaceIndicator(_targetRing, previous, current, alpha, passTarget, 0.04f);
                PlaceIndicator(_switchRing, previous, current, alpha, switchTarget != controlled ? switchTarget : -1, 0.03f);
                // El aro del jugador controlado late y gira despacio para encontrarlo de un vistazo.
                float pulse = 1.6f * (1f + RingPulseAmount * Mathf.Sin(_clock * RingPulseSpeed));
                _controlRing.localScale = new Vector3(pulse, 1f, pulse);
                _controlRing.localRotation = Quaternion.Euler(0f, _clock * RingSpinDegrees, 0f);
            }

            if (_trail != null)
            {
                float vx = (current.BallX - previous.BallX) * _tickRate;
                float vy = (current.BallY - previous.BallY) * _tickRate;
                _ballSpeed = Mathf.Sqrt(vx * vx + vy * vy);
                _ballVelocityX = vx;
                _ballVelocityY = vy;
                _ballLoose = current.OwnerIndex < 0 && current.Phase == MatchPhase.Playing;
                _trail.emitting = _ballSpeed > TrailMinSpeed;
            }

            if (_camera != null)
            {
                _cameraTarget = controlled >= 0 && controlled < _players.Length && _visible[controlled] ? controlled : -1;
                if (_cameraTarget >= 0)
                {
                    _cameraTargetHeading = Mathf.LerpAngle(previous.PlayerHeading[controlled] * Mathf.Rad2Deg,
                        current.PlayerHeading[controlled] * Mathf.Rad2Deg, alpha);
                    _cameraTargetSpeed = current.PlayerSpeed[controlled];
                }

                UpdateLookAhead(current, deltaTime);
                _cameraBallX = bx;
                _cameraBallY = by;
                UpdateCamera(bx, by, deltaTime);
            }
        }

        // La atajada en pantalla: las manos salen a buscar la pelota un instante antes del contacto, la siguen un poco después y, si la agarró, la pelota va con ellas.
        private const float ReachBefore = 0.22f, ReachRelease = 7f, GrabRate = 14f, LetGoRate = 5f;
        private readonly float[] _reach = new float[2];
        private readonly Vector3[] _reachAt = new Vector3[2];
        private int _ballInHands = -1;
        private float _inHands;
        private Vector3 _handsAt;

        private void ReachForBall(int index, PlayerModel model, MatchSnapshot previous, MatchSnapshot current, bool saving, Vector3 ball, float deltaTime)
        {
            int side = index < _perTeam ? 0 : 1;
            ball.y += BallVisualSize * 0.5f;
            bool standing = current.PlayerAction[index] == PlayerAction.Save && !current.Kneeling[index];
            bool caught = saving && !standing && current.OwnerIndex == index;
            bool gathering = standing && current.OwnerIndex == index;
            if (current.SaverIndex == index)
            {
                _reach[side] = Mathf.SmoothStep(0f, 1f, 1f - current.DiveIn[index] / ReachBefore);
                _reachAt[side] = ball;
            }
            else if (previous.SaverIndex == index)
            {
                _reach[side] = 1f; // la tocó en este paso
                _reachAt[side] = ToUnity(current.OwnerIndex == index ? previous.BallX : current.BallX, current.OwnerIndex == index ? previous.BallY : current.BallY,
                    current.DiveHeight[index] + BallVisualSize * 0.5f);
            }
            else if (gathering)
            {
                _reach[side] = 1f; // agarrada de pie: las manos la acompañan hasta el pecho
                _reachAt[side] = ball;
            }
            else
            {
                _reach[side] = saving ? Mathf.Max(0f, _reach[side] - ReachRelease * deltaTime) : 0f;
            }

            model.ReachFor(_reachAt[side], BallVisualSize * 0.5f, _reach[side]);
            if (caught)
            {
                _inHands = _ballInHands == index ? Mathf.MoveTowards(_inHands, 1f, GrabRate * deltaTime) : 0f;
                _ballInHands = index;
            }
            else if (_ballInHands == index)
            {
                _inHands = current.OwnerIndex == index ? Mathf.MoveTowards(_inHands, 0f, LetGoRate * deltaTime) : 0f;
            }

            if (_ballInHands == index)
            {
                // Tirado, la pelota va con las manos; a medida que se incorpora la trae al pecho y las manos no la sueltan.
                float up = model.Upright;
                _handsAt = Vector3.Lerp(model.HandsCentre, model.ChestHold, up);
                model.ReachFor(_handsAt, BallVisualSize * 0.5f, up * _inHands);
                _handsAt.y = Mathf.Max(_handsAt.y, BallVisualSize * 0.5f);
            }
        }

        private void RollBall(Vector3 position)
        {
            Vector3 moved = position - _lastBall;
            _lastBall = position;
            moved.y = 0f;
            float distance = moved.magnitude;
            if (distance < 0.001f || distance > 5f)
            {
                return;
            }

            Vector3 axis = Vector3.Cross(Vector3.up, moved / distance);
            float degrees = distance / (BallVisualSize * 0.5f) * Mathf.Rad2Deg;
            _ball.localRotation = Quaternion.AngleAxis(degrees, axis) * _ball.localRotation;
        }

        private static void PlaceIndicator(Transform indicator, MatchSnapshot previous, MatchSnapshot current, float alpha, int player, float height)
        {
            bool show = player >= 0 && !current.SentOff[player];
            if (indicator.gameObject.activeSelf != show)
            {
                indicator.gameObject.SetActive(show);
            }

            if (show)
            {
                float x = Mathf.Lerp(previous.PlayerX[player], current.PlayerX[player], alpha);
                float y = Mathf.Lerp(previous.PlayerY[player], current.PlayerY[player], alpha);
                indicator.localPosition = ToUnity(x, y, height);
            }
        }

        /// <summary>Córner con el que patea ya en la pelota: la cámara encuadra el banderín y el área, ataque quien ataque.</summary>
        private void UpdateCornerView(MatchSnapshot s)
        {
            int taker = s.TakerIndex;
            _cornerView = s.Phase == MatchPhase.SetPiece && s.Restart == RestartKind.Corner && taker >= 0
                && Mathf.Abs(s.PlayerX[taker] - s.BallX) < CornerTakerNear && Mathf.Abs(s.PlayerY[taker] - s.BallY) < CornerTakerNear;
            if (_cornerView)
            {
                _cornerEnd = Mathf.Sign(s.BallX);
                _cornerSide = Mathf.Sign(s.BallY);
            }
        }

        private const float CornerTakerNear = 3f;

        /// <summary>Los botones están a la izquierda (controles para zurdos): la cámara del córner encuadra el área del otro lado.</summary>
        public bool ButtonsOnLeft { get; set; }

        private void UpdateCamera(float ballX, float ballY, float deltaTime)
        {
            if (_review)
            {
                deltaTime = _reviewRealDelta; // la cámara de la revisión no depende de la velocidad de reproducción
            }

            if (float.IsNaN(ballX) || float.IsNaN(ballY) || float.IsInfinity(ballX) || float.IsInfinity(ballY))
            {
                return; // nunca mover la cámara a una posición inválida
            }

            float follow = _camReady ? 1f - Mathf.Exp(-CameraFollowSpeed * deltaTime) : 1f; // tras un corte no se arrastra desde la toma anterior
            if (_focusPlayer >= 0 && _focusPlayer < _heads.Length && _visible[_focusPlayer])
            {
                // Cinemática de festejo: la cámara se acerca al goleador y lo sigue.
                ballX = ToEngineX(_heads[_focusPlayer]);
                ballY = ToEngineY(_heads[_focusPlayer]);
            }

            float playX = ballX, playY = ballY; // lo que nunca puede quedar fuera de cuadro
            if (_setPieceView)
            {
                // Saque de la persona: la cámara mira entre el balón y hacia donde apunta, un poco más abierta.
                ballX = _setPieceX;
                ballY = _setPieceY;
            }

            bool corner = _cornerView && !_review && _focusPlayer < 0;
            if (_review)
            {
                ReviewFocus(ref ballX, ref ballY);
                playX = ballX;
                playY = ballY;
            }

            CameraTuning c = ViewTuning.Current.Camera;
            bool shot = ShotView(c, ballX, ballY, deltaTime) && !corner && !_review && _replayAngle == NoReplay && _focusPlayer < 0;
            float maxX = Mathf.Max(0f, _pitch.HalfLength - CameraEdgeMargin * _cameraScale);
            bool broadcastLike = _cameraMode != CameraTactical || _replayAngle != NoReplay;
            float aheadX = broadcastLike ? _lookAheadX : 0f; // la panorámica táctica no se adelanta: muestra el bloque entero
            float aheadZ = broadcastLike ? _lookAheadZ : 0f;
            float zoom = _focusPlayer >= 0 ? FocusZoom : corner ? c.CornerViewZoom : _setPieceView ? SetPieceZoom : broadcastLike ? _zoom : 1f;
            bool live = !_review && _replayAngle == NoReplay && _focusPlayer < 0;
            float scale = _cameraScale * zoom * (live ? _userDistance : 1f); // la distancia elegida vale para jugar, no para festejos ni repeticiones
            SideCamera(c, scale, out float height, out float distance);
            float targetX = Mathf.Clamp((ballX + aheadX) * CameraFollowX, -maxX, maxX), targetZ = (ballY + aheadZ) * CameraFollowZ;
            if (corner)
            {
                bool underButtons = _cornerEnd > 0f != ButtonsOnLeft; // el arco del lado de los botones se corre hacia el centro; el otro, hacia el borde
                float depth = underButtons ? (_cornerSide > 0f ? c.CornerViewDepth : c.CornerViewNearDepth) : _cornerSide > 0f ? c.CornerViewClearDepth : c.CornerViewClearNearDepth;
                targetX = _cornerEnd * (_pitch.HalfLength - depth * _cameraScale);
                targetZ = _cornerSide > 0f
                    ? _pitch.HalfWidth * c.CornerViewSide
                    : CameraFraming.NearestFollow(_pitch.HalfWidth + c.CornerViewNear * _cameraScale, height, distance, CameraFov); // de este lado, lo justo para ver entero al que patea
            }

            else if (shot)
            {
                // Remate en viaje: el arco y el arquero entran enteros en cuadro, sin quedar debajo de los botones.
                bool underButtons = _shotEnd > 0f != ButtonsOnLeft;
                float reach = _pitch.HalfLength - (underButtons ? c.ShotViewDepth : c.ShotViewClearDepth) * _cameraScale;
                targetX = _shotEnd * Mathf.Max(_shotEnd * targetX, reach);
                follow = 1f - Mathf.Exp(-c.ShotViewSpeed * deltaTime);
            }

            // Las bandas y los córners siempre a la vista: la cámara deja de bajar antes de perder la línea de este lado y avanza hasta mostrar el fondo.
            targetZ = Mathf.Max(targetZ, CameraFraming.NearestFollow(_pitch.HalfWidth + c.TouchlineMargin * _cameraScale, height, distance, CameraFov));
            float row = Mathf.Max(playY - c.CornerRowLead * _cameraScale, -_pitch.HalfWidth); // algo más acá de la pelota: ahí el cuadro es más angosto
            float ahead = row - (targetZ - distance);
            float endX = Mathf.Sign(playX) * Mathf.Min(Mathf.Abs(playX) + c.BallMargin * _cameraScale, _pitch.HalfLength + c.CornerMargin * _cameraScale);
            targetX = CameraFraming.Include(targetX, endX, CameraFraming.HalfWidthAt(ahead, height, distance, CameraFov, _camera.aspect));
            _cameraX = Mathf.Lerp(_cameraX, targetX, follow);
            _cameraZ = Mathf.Lerp(_cameraZ, targetZ, follow);
            Transform t = _camera.transform;
            Vector3 position, lookAt;
            if (_teamIntro)
            {
                IntroCamera(deltaTime, out position, out lookAt);
            }
            else if (CelebrationPoseCamera(deltaTime, out position, out lookAt))
            {
                _camReady = true; // planos del festejo: el goleador, la hinchada y el abrazo
            }
            else if (!float.IsNaN(_presentationX))
            {
                // Presentación táctica: toma panorámica alta desde el lateral sobre la mitad del equipo que se presenta.
                position = new Vector3(_presentationX, PresentationHeight * _cameraScale, -PresentationDistance * _cameraScale);
                lookAt = new Vector3(_presentationX, 0f, PresentationLookAhead * _cameraScale);
                float blend = 1f - Mathf.Exp(-c.TransitionSpeed * deltaTime);
                _camPosition = _camReady ? Vector3.Lerp(_camPosition, position, blend) : position;
                _camLook = _camReady ? Vector3.Lerp(_camLook, lookAt, blend) : lookAt;
                _camReady = true;
                position = _camPosition;
                lookAt = _camLook;
            }
            else if (_review && _reviewCam == ReviewFree)
            {
                ReviewFreePose(deltaTime, out position, out lookAt);
                _camPosition = position; // la cámara libre no arrastra: la mano manda
                _camLook = lookAt;
                _camReady = true;
            }
            else if (_review && _reviewCam == ReviewGoalCam)
            {
                // Revisión: a ras del césped detrás del arco más cercano al foco (con margen para no saltar de arco en el medio).
                if (ballX > ReviewGoalSwitch)
                {
                    _reviewGoalEnd = 1f;
                }
                else if (ballX < -ReviewGoalSwitch)
                {
                    _reviewGoalEnd = -1f;
                }

                position = new Vector3(_reviewGoalEnd * (_pitch.HalfLength + c.GoalCamBehind), c.GoalCamHeight, 0f);
                lookAt = ToUnity(ballX, ballY, GoalCamLookHeight);
                _camPosition = position;
                _camLook = lookAt;
                _camReady = true;
            }
            else if (_replayAngle == ReplayBehindGoal)
            {
                // Repetición: a ras del césped, detrás del arco donde entró el gol, mirando hacia el balón (corte seco).
                position = new Vector3(_replayGoalEnd * (_pitch.HalfLength + c.GoalCamBehind), c.GoalCamHeight, 0f);
                lookAt = ToUnity(ballX, ballY, GoalCamLookHeight);
                _camPosition = position;
                _camLook = lookAt;
            }
            else
            {
                CameraPose(scale, c, out position, out lookAt, deltaTime);
                if (!_camReady || _replayAngle != NoReplay)
                {
                    _camPosition = position; // primer fotograma o repetición: sin arrastre
                    _camLook = lookAt;
                    _camReady = true;
                }

                float blend = 1f - Mathf.Exp(-c.TransitionSpeed * deltaTime);
                _camPosition = Vector3.Lerp(_camPosition, position, blend);
                _camLook = Vector3.Lerp(_camLook, lookAt, blend);
                position = _camPosition;
                lookAt = _camLook;
            }

            if (_nearStand != null)
            {
                bool wantNear = _teamIntro || _introTime < _introDuration || CelebrationCloseUp; // la tribuna del lateral de la cámara solo se ve mientras la cámara mira hacia ahí
                if (_nearStand.gameObject.activeSelf != wantNear)
                {
                    _nearStand.gameObject.SetActive(wantNear);
                }
            }

            if (_introTime < _introDuration)
            {
                // Presentación: el estadio desde arriba y la cámara baja hasta su sitio de transmisión.
                _introTime += deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_introTime / _introDuration));
                position = Vector3.Lerp(new Vector3(0f, IntroHeight * _cameraScale, -IntroHeight * 0.35f * _cameraScale), position, u);
                lookAt = Vector3.Lerp(Vector3.zero, lookAt, u);
            }

            if (_shake > 0.001f)
            {
                _shake *= Mathf.Exp(-ShakeDecay * deltaTime);
                position += new Vector3(Mathf.Sin(_clock * ShakeFrequency), Mathf.Sin(_clock * ShakeFrequency * 1.3f + 1f), 0f) * _shake;
            }

            if (_benches != null)
            {
                // Se cambia justo cuando la cámara pasa por encima: en ese momento quedan debajo de ella, fuera del cuadro.
                bool wantBenches = _teamIntro || position.z > -(_pitch.HalfWidth + BoardDistance);
                if (_benches.gameObject.activeSelf != wantBenches)
                {
                    _benches.gameObject.SetActive(wantBenches);
                }
            }

            t.localPosition = position;
            t.LookAt(lookAt);
        }

        /// <summary>
        /// Flecha de apuntado de un saque sobre el césped, desde el balón hacia la dirección elegida; su largo y color
        /// muestran la carga. La cámara se abre y mira hacia donde apunta para ver a los compañeros.
        /// </summary>
        /// <param name="show">Mostrar u ocultar.</param>
        /// <param name="x">Balón, X del motor.</param>
        /// <param name="y">Balón, Y del motor.</param>
        /// <param name="dirX">Dirección, X del motor.</param>
        /// <param name="dirY">Dirección, Y del motor.</param>
        /// <param name="charge">Carga de 0 a 1.</param>
        public void SetAim(bool show, float x, float y, float dirX, float dirY, float charge)
        {
            _setPieceView = show;
            if (_aimShaft == null)
            {
                return;
            }

            if (_aimShaft.gameObject.activeSelf != show)
            {
                _aimShaft.gameObject.SetActive(show);
                _aimHead.gameObject.SetActive(show);
            }

            if (!show)
            {
                return;
            }

            float length = AimBaseLength + AimChargeLength * Mathf.Clamp01(charge);
            float yaw = 90f - Mathf.Atan2(dirY, dirX) * Mathf.Rad2Deg;
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            _aimShaft.localRotation = rotation;
            _aimShaft.localScale = new Vector3(AimWidth, 0.02f, length);
            _aimShaft.localPosition = ToUnity(x + dirX * length * 0.5f, y + dirY * length * 0.5f, 0.05f);
            _aimHead.localRotation = rotation * Quaternion.Euler(0f, 45f, 0f);
            _aimHead.localScale = new Vector3(AimWidth * 2.2f, 0.02f, AimWidth * 2.2f);
            _aimHead.localPosition = ToUnity(x + dirX * length, y + dirY * length, 0.05f);
            Material m = _aimMaterials[charge < 0.34f ? 0 : charge < 0.67f ? 1 : 2];
            _aimShaftRenderer.sharedMaterial = m;
            _aimHeadRenderer.sharedMaterial = m;
            _setPieceX = x + dirX * SetPieceLookAhead;
            _setPieceY = y + dirY * SetPieceLookAhead;
        }

        // ───────────── Revisión de jugadas (repetición manual) ─────────────
        /// <summary>Cámara de revisión: transmisión de TV.</summary>
        public const int ReviewTv = 0;
        /// <summary>Cámara de revisión: táctica panorámica.</summary>
        public const int ReviewTactical = 1;
        /// <summary>Cámara de revisión: lateral baja.</summary>
        public const int ReviewSide = 2;
        /// <summary>Cámara de revisión: a ras del césped detrás del arco.</summary>
        public const int ReviewGoalCam = 3;
        /// <summary>Cámara de revisión: libre (órbita alrededor del foco).</summary>
        public const int ReviewFree = 4;
        /// <summary>Foco de la revisión: el balón.</summary>
        public const int ReviewBall = -1;
        /// <summary>Foco de la revisión: un punto fijo del césped (se mueve con el paneo).</summary>
        public const int ReviewPoint = -2;
        private const float ReviewGoalSwitch = 8f;
        private const float ReviewMinPitch = 4f, ReviewMaxPitch = 88f;
        private const float ReviewMinDistance = 2.5f, ReviewMaxDistance = 110f;
        private const float ReviewCenterFollow = 14f;
        private const float ReviewFocusHeight = 1f;
        private const float ReviewGroundClearance = 0.35f;
        private bool _review;
        private int _reviewCam = ReviewTv;
        private int _reviewTarget = ReviewBall;
        private float _reviewYaw = 180f, _reviewPitch = 28f, _reviewDistance = 16f;
        private float _reviewGoalEnd = 1f;
        private Vector3 _reviewCenter, _reviewPoint;
        private float _reviewFocusX, _reviewFocusY; // último foco (X, Y del motor) que siguió la cámara
        private bool _reviewCenterReady;
        private int _reviewSavedMode;
        private float _reviewRealDelta;

        /// <summary>Revisión activa.</summary>
        public bool Reviewing => _review;

        /// <summary>Cámara de revisión elegida (ver las constantes Review…).</summary>
        public int ReviewCamera => _reviewCam;

        /// <summary>Foco de la revisión: <see cref="ReviewBall"/>, <see cref="ReviewPoint"/> o el índice de un jugador.</summary>
        public int ReviewTarget => _reviewTarget;

        /// <summary>Distancia actual de la cámara libre al foco (m).</summary>
        public float ReviewDistance => _reviewDistance;

        /// <summary>Tiempo real del fotograma para la cámara de la revisión: sigue al foco aunque la reproducción esté en pausa o en cámara lenta.</summary>
        /// <param name="seconds">Segundos reales.</param>
        public void SetReviewDelta(float seconds)
        {
            _reviewRealDelta = seconds;
        }

        /// <summary>Entra en la revisión: guarda la cámara de juego y empieza con la de transmisión sobre el balón.</summary>
        public void BeginReview()
        {
            if (!_review)
            {
                _reviewSavedMode = _cameraMode;
            }

            _review = true;
            _reviewCenterReady = false;
            SetReviewCamera(ReviewTv);
            SetReviewTarget(ReviewBall);
        }

        /// <summary>Sale de la revisión y devuelve la cámara que tenía el juego.</summary>
        public void EndReview()
        {
            if (!_review)
            {
                return;
            }

            _review = false;
            _cameraMode = _reviewSavedMode;
            _camReady = false;
        }

        /// <summary>Elige la cámara de la revisión.</summary>
        /// <param name="cam">Una de las constantes Review…</param>
        public void SetReviewCamera(int cam)
        {
            cam = Mathf.Clamp(cam, ReviewTv, ReviewFree);
            if (cam == ReviewFree && _reviewCam != ReviewFree)
            {
                // Al pasar a la libre arranca mirando desde la posición de la cámara de TV, para no desorientar.
                Vector3 look = _camera != null ? _camera.transform.localPosition : Vector3.zero;
                Vector3 offset = look - new Vector3(_reviewFocusX, ReviewFocusHeight, _reviewFocusY);
                if (offset.sqrMagnitude > 1f)
                {
                    _reviewDistance = Mathf.Clamp(offset.magnitude, ReviewMinDistance, ReviewMaxDistance);
                    _reviewPitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(offset.y / offset.magnitude, -1f, 1f)) * Mathf.Rad2Deg, ReviewMinPitch, ReviewMaxPitch);
                    _reviewYaw = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
                }
            }

            _reviewCam = cam;
            _cameraMode = cam == ReviewTactical ? CameraTactical : cam == ReviewSide ? CameraLowSideline : CameraBroadcast;
            _camReady = false;
        }

        /// <summary>Elige el foco de la revisión.</summary>
        /// <param name="target"><see cref="ReviewBall"/>, <see cref="ReviewPoint"/> o el índice de un jugador.</param>
        public void SetReviewTarget(int target)
        {
            if (target == ReviewPoint)
            {
                _reviewPoint = new Vector3(_reviewFocusX, 0f, _reviewFocusY); // el punto queda donde estaba el foco
            }

            _reviewTarget = target >= _players.Length ? ReviewBall : target;
        }

        /// <summary>Gira la cámara libre alrededor del foco.</summary>
        /// <param name="yawDegrees">Giro horizontal.</param>
        /// <param name="pitchDegrees">Giro vertical (positivo sube la cámara).</param>
        public void ReviewOrbit(float yawDegrees, float pitchDegrees)
        {
            _reviewYaw = Mathf.Repeat(_reviewYaw + yawDegrees, 360f);
            _reviewPitch = Mathf.Clamp(_reviewPitch + pitchDegrees, ReviewMinPitch, ReviewMaxPitch);
        }

        /// <summary>Acerca o aleja la cámara libre.</summary>
        /// <param name="factor">Menor que 1 acerca; mayor que 1 aleja.</param>
        public void ReviewZoom(float factor)
        {
            _reviewDistance = Mathf.Clamp(_reviewDistance * factor, ReviewMinDistance, ReviewMaxDistance);
        }

        /// <summary>Mueve el foco por el césped (paneo) y lo deja fijo ahí.</summary>
        /// <param name="right">Metros hacia la derecha de la cámara.</param>
        /// <param name="forward">Metros hacia adelante de la cámara.</param>
        public void ReviewPan(float right, float forward)
        {
            if (_reviewTarget != ReviewPoint)
            {
                SetReviewTarget(ReviewPoint);
            }

            float yaw = _reviewYaw * Mathf.Deg2Rad;
            var f = new Vector3(-Mathf.Sin(yaw), 0f, -Mathf.Cos(yaw));
            Vector3 r = Vector3.Cross(Vector3.up, f);
            Vector3 moved = _reviewPoint + r * right + f * forward;
            _reviewPoint = new Vector3(Mathf.Clamp(moved.x, -_pitch.HalfLength - 10f, _pitch.HalfLength + 10f), 0f, Mathf.Clamp(moved.z, -_pitch.HalfWidth - 10f, _pitch.HalfWidth + 10f));
        }

        /// <summary>Jugador cuya cabeza está más cerca de un punto de la pantalla, o -1 si ninguno está a menos de <paramref name="maxPixels"/>.</summary>
        /// <param name="screen">Píxeles de pantalla.</param>
        /// <param name="maxPixels">Distancia máxima.</param>
        public int PickPlayer(Vector2 screen, float maxPixels)
        {
            int best = -1;
            float bestDistance = maxPixels * maxPixels;
            for (int i = 0; i < _players.Length; i++)
            {
                if (!HeadOnScreen(i, out Vector3 head))
                {
                    continue;
                }

                // El cuerpo entero cuenta: se mide contra la mitad de la altura del jugador (entre cabeza y pies).
                Vector3 foot = _camera.WorldToScreenPoint(new Vector3(_heads[i].x, 0f, _heads[i].z));
                var middle = new Vector2(head.x, (head.y + foot.y) * 0.5f);
                float d = (middle - screen).sqrMagnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = i;
                }
            }

            return best;
        }

        private void ReviewFocus(ref float x, ref float y)
        {
            if (_reviewTarget >= 0 && _reviewTarget < _heads.Length && _visible[_reviewTarget])
            {
                x = ToEngineX(_heads[_reviewTarget]);
                y = ToEngineY(_heads[_reviewTarget]);
            }
            else if (_reviewTarget == ReviewPoint)
            {
                x = _reviewPoint.x;
                y = _reviewPoint.z;
            }

            _reviewFocusX = x;
            _reviewFocusY = y;
        }

        private void ReviewFreePose(float deltaTime, out Vector3 position, out Vector3 lookAt)
        {
            Vector3 focus;
            if (_reviewTarget >= 0 && _reviewTarget < _heads.Length && _visible[_reviewTarget])
            {
                focus = new Vector3(_heads[_reviewTarget].x, ReviewFocusHeight, _heads[_reviewTarget].z);
            }
            else if (_reviewTarget == ReviewPoint)
            {
                focus = new Vector3(_reviewPoint.x, 0.5f, _reviewPoint.z);
            }
            else
            {
                Vector3 b = _ball != null ? _ball.localPosition : Vector3.zero;
                focus = new Vector3(b.x, Mathf.Max(0.3f, b.y), b.z);
            }

            _reviewCenter = _reviewCenterReady ? Vector3.Lerp(_reviewCenter, focus, 1f - Mathf.Exp(-ReviewCenterFollow * deltaTime)) : focus;
            _reviewCenterReady = true;
            float yaw = _reviewYaw * Mathf.Deg2Rad, pitch = _reviewPitch * Mathf.Deg2Rad;
            var direction = new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(yaw) * Mathf.Cos(pitch));
            position = _reviewCenter + direction * _reviewDistance;
            position.y = Mathf.Max(position.y, ReviewGroundClearance);
            lookAt = _reviewCenter;
        }

        private const int CameraBroadcast = 0;
        private const int CameraTactical = 1;
        private const int CameraLowSideline = 2;
        private const int CameraPro = 3;
        private const int NoReplay = -1;
        private const int ReplayBroadcast = 0;
        private const int ReplayBehindGoal = 1;
        private const float ProMinSpeed = 1.2f;
        private const float GoalCamLookHeight = 0.6f;
        private int _cameraMode = CameraBroadcast;
        private int _replayAngle = NoReplay;
        private float _replayGoalEnd = 1f;
        private int _cameraTarget = -1;
        private float _cameraTargetHeading, _cameraTargetSpeed;
        private int _poseFrame;
        private const int OffscreenPoseMask = 3; // animar a los jugadores fuera de cuadro 1 de cada 4 fotogramas
        private float _proYaw = float.NaN;
        private Vector3 _camPosition, _camLook;
        private bool _camReady;

        /// <summary>
        /// Tipo de cámara: 0 transmisión de TV (zoom dinámico y anticipación), 1 táctica panorámica, 2 lateral baja,
        /// 3 profesional (detrás del jugador controlado). El cambio se hace con un paso suave, sin saltos.
        /// </summary>
        /// <param name="mode">Modo.</param>
        public void SetCameraMode(int mode)
        {
            _cameraMode = Mathf.Clamp(mode, CameraBroadcast, CameraPro);
        }

        /// <summary>Ángulo de la repetición: -1 sin repetición, 0 el de la transmisión, 1 a ras del césped detrás del arco.</summary>
        /// <param name="angle">Ángulo.</param>
        /// <param name="goalEnd">Arco donde entró el gol (+1 o -1 en X del motor).</param>
        public void SetReplayAngle(int angle, float goalEnd)
        {
            _replayAngle = angle;
            _replayGoalEnd = goalEnd < 0f ? -1f : 1f;
        }

        /// <summary>La cámara salta de golpe a la posición que le toca (sin arrastre): al terminar una repetición, por ejemplo.</summary>
        public void SnapCamera()
        {
            _camReady = false;
        }

        /// <summary>Pose de la cámara del modo elegido (el paso suave entre modos se aplica después).</summary>
        private void CameraPose(float scale, CameraTuning c, out Vector3 position, out Vector3 lookAt, float deltaTime)
        {
            int mode = _replayAngle != NoReplay ? CameraBroadcast : _cameraMode;
            if (mode == CameraPro && _cameraTarget >= 0 && _focusPlayer < 0 && !_setPieceView && !_cornerView)
            {
                Vector3 player = _heads[_cameraTarget];
                player.y = 0f;
                if (_cameraTargetSpeed > ProMinSpeed || float.IsNaN(_proYaw))
                {
                    float wanted = 90f - _cameraTargetHeading; // del ángulo del motor (X, Y) al giro de Unity
                    _proYaw = float.IsNaN(_proYaw) ? wanted : Mathf.LerpAngle(_proYaw, wanted, 1f - Mathf.Exp(-c.ProTurnSpeed * deltaTime));
                }

                Vector3 forward = Quaternion.Euler(0f, _proYaw, 0f) * Vector3.forward;
                position = player - forward * (c.ProBehind * _userDistance) + Vector3.up * (c.ProHeight * _userDistance);
                lookAt = player + forward * c.ProLookAhead;
                return;
            }

            SideCamera(c, scale, out float height, out float distance);
            // A baja altura (festejos) la cámara se queda delante de los bancos y del túnel: detrás, sus techos tapaban media pantalla. Más arriba pasa por encima.
            float nearLimit = height < NearClearHeight ? -(_pitch.HalfWidth + NearStandGap - CameraStandClearance) : float.MinValue;
            position = new Vector3(_cameraX, height, Mathf.Max(_cameraZ - distance, nearLimit));
            lookAt = new Vector3(_cameraX, 0f, _cameraZ + CameraFraming.LookBeyond);
        }

        private const float NearClearHeight = 4.5f; // metro y medio por encima del techo del túnel
        private float _userDistance = 1f;

        /// <summary>Distancia elegida por la persona (1 = la original): aleja o acerca la cámara de juego.</summary>
        /// <param name="factor">Multiplicador.</param>
        public void SetCameraDistance(float factor)
        {
            _userDistance = Mathf.Max(0.1f, factor);
        }

        /// <summary>Mueve solo la cámara, con el partido detenido, para ver el efecto de un ajuste.</summary>
        /// <param name="deltaTime">Segundos.</param>
        public void PreviewCamera(float deltaTime)
        {
            if (_camera != null)
            {
                UpdateCamera(_cameraBallX, _cameraBallY, deltaTime);
            }
        }

        private float _cameraBallX, _cameraBallY;

        /// <summary>Altura y distancia, ya escaladas, de la cámara lateral del modo actual (en la cámara PRO, las de transmisión, que la reemplaza en saques y festejos).</summary>
        private void SideCamera(CameraTuning c, float scale, out float height, out float distance)
        {
            int mode = _replayAngle != NoReplay ? CameraBroadcast : _cameraMode;
            height = scale * (mode == CameraTactical ? c.TacticalHeight : mode == CameraLowSideline ? c.LowHeight : CameraHeight);
            distance = scale * (mode == CameraTactical ? c.TacticalDistance : mode == CameraLowSideline ? c.LowDistance : CameraDistance);
        }

        /// <summary>Empieza la presentación: plano aéreo del estadio que baja hasta la cámara de transmisión.</summary>
        /// <param name="seconds">Duración.</param>
        public void PlayIntro(float seconds)
        {
            _introDuration = seconds;
            _introTime = 0f;
        }

        /// <summary>Termina la presentación ya (si la persona la salta).</summary>
        public void SkipIntro()
        {
            _introTime = float.MaxValue;
        }

        /// <summary>La cámara sigue de cerca a un jugador (festejo de gol); -1 vuelve al balón.</summary>
        public void Focus(int player)
        {
            _focusPlayer = player;
        }

        /// <summary>Temblor de cámara sutil (balón al palo).</summary>
        /// <param name="amount">Amplitud en metros.</param>
        public void Shake(float amount)
        {
            _shake = Mathf.Max(_shake, amount);
        }

        /// <summary>La red de la portería indicada se infla hacia atrás y vuelve, como al recibir el balón.</summary>
        /// <param name="endSign">Extremo de la portería (+1 o -1 en X del motor).</param>
        public void BulgeNet(float endSign)
        {
            _netBulge[endSign < 0f ? 0 : 1] = 1f;
        }

        private void AnimateNets(float deltaTime)
        {
            for (int k = 0; k < 2; k++)
            {
                if (_netBack[k] == null)
                {
                    continue;
                }

                // Muelle amortiguado: se estira y vuelve con un pequeño rebote.
                _netVelocity[k] += (-NetSpring * _netBulge[k] - NetDamping * _netVelocity[k]) * deltaTime;
                _netBulge[k] += _netVelocity[k] * deltaTime;
                float end = k == 0 ? -1f : 1f;
                _netBack[k].localPosition = _netRest[k] + new Vector3(end * NetBulgeDepth * Mathf.Max(0f, _netBulge[k]), 0f, 0f);
            }
        }

        /// <summary>
        /// Cámara dinámica: se aleja con balones largos o en el medio del campo (para ver opciones de pase), se acerca en el
        /// último tercio (para definir) y se adelanta hacia donde corre el jugador con el balón.
        /// </summary>
        private float _shotEnd, _shotHold;

        /// <summary>Hay un remate en viaje hacia un arco (o acaba de terminar): la cámara de juego se corre para que se vean el arco y el arquero.</summary>
        private bool ShotView(CameraTuning c, float ballX, float ballY, float deltaTime)
        {
            _shotHold -= deltaTime;
            if (_perTeam < LargePitchTeamSize || (_cameraMode != CameraBroadcast && _cameraMode != CameraLowSideline))
            {
                return false;
            }

            float end = Mathf.Sign(_ballVelocityX), away = _pitch.HalfLength - end * ballX;
            float pace = Mathf.Abs(_ballVelocityX);
            if (_ballLoose && _ballSpeed > c.ShotViewMinSpeed && pace > 1f && away > 0f && away / pace < c.ShotViewSeconds
                && Mathf.Abs(ballY + _ballVelocityY * away / pace) < _pitch.GoalHalfWidth + c.ShotViewWide)
            {
                _shotEnd = end;
                _shotHold = c.ShotViewHold;
            }

            return _shotHold > 0f;
        }

        private void UpdateLookAhead(MatchSnapshot s, float deltaTime)
        {
            float targetX = 0f, targetZ = 0f;
            if (s.OwnerIndex >= 0 && s.OwnerIndex < _players.Length)
            {
                float heading = s.PlayerHeading[s.OwnerIndex];
                float run = s.PlayerSpeed[s.OwnerIndex] * LookAheadSeconds;
                targetX = Mathf.Clamp(Mathf.Cos(heading) * run, -LookAheadMax, LookAheadMax);
                targetZ = Mathf.Clamp(Mathf.Sin(heading) * run, -LookAheadMax, LookAheadMax);
            }

            float blend = 1f - Mathf.Exp(-ZoomSpeed * deltaTime);
            _lookAheadX = Mathf.Lerp(_lookAheadX, targetX, blend);
            _lookAheadZ = Mathf.Lerp(_lookAheadZ, targetZ, blend);

            float progress = Mathf.Abs(s.BallX) / Mathf.Max(1f, _pitch.HalfLength); // 0 en el medio, 1 en un arco
            bool longBall = s.OwnerIndex < 0 && _ballSpeed > ZoomLongBallSpeed;
            float zoom = longBall ? ZoomOut : Mathf.Lerp(ZoomOut, ZoomIn, Mathf.Clamp01((progress - 0.35f) / 0.4f));
            _zoom = Mathf.Lerp(_zoom, zoom, blend);
        }

        /// <summary>
        /// Posición en pantalla (píxeles) a los pies de un jugador, para poner su nombre debajo (así no choca con la flecha
        /// del jugador controlado); falso si no está visible.
        /// </summary>
        public bool FeetOnScreen(int player, out Vector3 screen)
        {
            screen = default;
            if (_camera == null || !_visible[player])
            {
                return false;
            }

            Vector3 head = _heads[player];
            screen = _camera.WorldToScreenPoint(new Vector3(head.x, 0f, head.z));
            return screen.z > 0f;
        }

        /// <summary>Posición en pantalla (píxeles) sobre la cabeza de un jugador; falso si no está visible.</summary>
        public bool HeadOnScreen(int player, out Vector3 screen)
        {
            screen = default;
            if (_camera == null || !_visible[player])
            {
                return false;
            }

            screen = _camera.WorldToScreenPoint(_heads[player]);
            return screen.z > 0f;
        }

        private const float PresentationHeight = 30f;
        private const float PresentationDistance = 34f;
        private const float PresentationLookAhead = 4f;
        private const float TacticsBoardHeight = 0.03f;
        private const float TacticsLineWidth = 0.18f;
        private const float TacticsBoardMargin = 3f;
        private static readonly Color TacticsBoardColor = new Color(0.04f, 0.16f, 0.1f);
        private static readonly Color TacticsLineColor = new Color(0.92f, 0.96f, 1f);
        private float _presentationX = float.NaN;
        private GameObject _board;
        private readonly List<Mesh> _boardMeshes = new List<Mesh>();

        /// <summary>Toma panorámica de la presentación táctica centrada en una X del motor (NaN la quita).</summary>
        /// <param name="engineX">Centro de la mitad del equipo que se presenta.</param>
        public void SetPresentationShot(float engineX)
        {
            _presentationX = engineX;
            if (float.IsNaN(engineX))
            {
                _camReady = false; // la transmisión retoma desde su propia toma, sin arrastre
            }
        }

        /// <summary>
        /// Pizarra táctica sobre el césped: un tablero oscuro bajo la mitad del equipo con líneas blancas que unen a los
        /// jugadores de cada línea (defensa, medio, ataque), como en los gráficos de la televisión. Reemplaza la anterior.
        /// </summary>
        /// <param name="minX">Extremo de la pizarra (X del motor).</param>
        /// <param name="maxX">Otro extremo.</param>
        /// <param name="players">Jugadores (X e Y del motor).</param>
        /// <param name="lineOf">Línea de cada jugador (0 arquero, 1 defensa, 2 medio, 3 ataque).</param>
        public void ShowFormationBoard(float minX, float maxX, Vector2[] players, int[] lineOf)
        {
            HideFormationBoard();
            _board = new GameObject("Pizarra");
            _board.transform.SetParent(_root.transform, false);
            var board = new MeshMerge();
            var lines = new MeshMerge();
            float centerX = (minX + maxX) * 0.5f, length = Mathf.Abs(maxX - minX);
            board.Add(MeshKit.Box, ToUnity(centerX, 0f, TacticsBoardHeight), Quaternion.identity,
                new Vector3(length, 0.02f, _pitch.Width - TacticsBoardMargin), TacticsBoardColor);
            for (int line = 1; line <= 3; line++)
            {
                for (int i = 0; i < players.Length; i++)
                {
                    if (lineOf[i] != line)
                    {
                        continue;
                    }

                    // Une a cada jugador con el siguiente de su línea (de un costado al otro).
                    int next = -1;
                    for (int j = 0; j < players.Length; j++)
                    {
                        if (lineOf[j] == line && players[j].y > players[i].y && (next < 0 || players[j].y < players[next].y))
                        {
                            next = j;
                        }
                    }

                    if (next >= 0)
                    {
                        Vector3 a = ToUnity(players[i].x, players[i].y, TacticsBoardHeight * 2f), b = ToUnity(players[next].x, players[next].y, TacticsBoardHeight * 2f);
                        Vector3 d = b - a;
                        lines.Add(MeshKit.Box, (a + b) * 0.5f, Quaternion.LookRotation(d.normalized, Vector3.up), new Vector3(TacticsLineWidth, 0.02f, d.magnitude),
                            TacticsLineColor);
                    }

                    lines.Add(MeshKit.Disc, ToUnity(players[i].x, players[i].y, TacticsBoardHeight * 2.5f), Quaternion.identity, new Vector3(1.6f, 1f, 1.6f), TacticsLineColor);
                }
            }

            AddBoardPart(board, TacticsBoardColor);
            AddBoardPart(lines, TacticsLineColor);
        }

        private void AddBoardPart(MeshMerge merge, Color color)
        {
            if (merge.IsEmpty)
            {
                return;
            }

            Mesh mesh = merge.Build();
            _boardMeshes.Add(mesh);
            var go = new GameObject("PizarraParte");
            go.transform.SetParent(_board.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Materials.Get(color);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        /// <summary>El árbitro le muestra una tarjeta a un jugador (se acerca y levanta el brazo).</summary>
        /// <param name="player">Índice del jugador en el motor.</param>
        /// <param name="red">Roja (si no, amarilla).</param>
        public void ShowCard(int player, bool red)
        {
            if (_officials != null && player >= 0 && player < _heads.Length)
            {
                _officials.ShowCard(new Vector2(ToEngineX(_heads[player]), ToEngineY(_heads[player])), red);
            }
        }

        /// <summary>Quita la pizarra táctica.</summary>
        public void HideFormationBoard()
        {
            if (_board != null)
            {
                Object.Destroy(_board);
                _board = null;
            }

            for (int i = 0; i < _boardMeshes.Count; i++)
            {
                Object.Destroy(_boardMeshes[i]);
            }

            _boardMeshes.Clear();
        }

        /// <summary>Elimina todo lo creado.</summary>
        public void Destroy()
        {
            HideFormationBoard();
            FreeFans();
            Object.Destroy(_root);
            for (int i = 0; i < _meshes.Count; i++)
            {
                Object.Destroy(_meshes[i]); // las mallas creadas por código no se liberan solas con el objeto
            }

            _meshes.Clear();
            if (_ledMaterial != null)
            {
                Object.Destroy(_ledMaterial);
                _ledMaterial = null;
            }

            if (_screenMaterial != null)
            {
                Object.Destroy(_screenMaterial);
                _screenMaterial = null;
            }
            if (GameRoot.MenuCamera != null)
            {
                GameRoot.MenuCamera.enabled = true;
            }
        }

        // ---- Malla procedural del campo ----------------------------------------------------------------------------

        private sealed class MeshBuilder
        {
            private readonly List<Vector3> _vertices = new List<Vector3>();
            private readonly List<int> _triangles = new List<int>();

            public void Quad(float x0, float z0, float x1, float z1, float y)
            {
                int i = _vertices.Count;
                _vertices.Add(new Vector3(x0, y, z0));
                _vertices.Add(new Vector3(x0, y, z1));
                _vertices.Add(new Vector3(x1, y, z1));
                _vertices.Add(new Vector3(x1, y, z0));
                _triangles.Add(i);
                _triangles.Add(i + 1);
                _triangles.Add(i + 2);
                _triangles.Add(i);
                _triangles.Add(i + 2);
                _triangles.Add(i + 3);
            }

            /// <summary>Disco plano (abanico de triángulos, visible desde arriba).</summary>
            public void Disc(Vector2 center, float radius, int segments, float y)
            {
                int i = _vertices.Count;
                _vertices.Add(new Vector3(center.x, y, center.y));
                for (int k = 0; k < segments; k++)
                {
                    float a = k * Mathf.PI * 2f / segments;
                    _vertices.Add(new Vector3(center.x + Mathf.Cos(a) * radius, y, center.y + Mathf.Sin(a) * radius));
                }

                for (int k = 0; k < segments; k++)
                {
                    _triangles.Add(i);
                    _triangles.Add(i + 1 + (k + 1) % segments);
                    _triangles.Add(i + 1 + k);
                }
            }

            public void Stroke(Vector2 a, Vector2 b, float width, float y)
            {
                Vector2 d = (b - a).normalized;
                Vector2 n = new Vector2(-d.y, d.x) * (width * 0.5f);
                Vector2 e = d * (width * 0.5f);
                Vector2 p0 = a - e + n, p1 = a - e - n, p2 = b + e - n, p3 = b + e + n;
                int i = _vertices.Count;
                _vertices.Add(new Vector3(p0.x, y, p0.y));
                _vertices.Add(new Vector3(p1.x, y, p1.y));
                _vertices.Add(new Vector3(p2.x, y, p2.y));
                _vertices.Add(new Vector3(p3.x, y, p3.y));
                // Sentido horario visto desde arriba (la cara visible con el descarte de caras traseras).
                _triangles.Add(i);
                _triangles.Add(i + 3);
                _triangles.Add(i + 2);
                _triangles.Add(i);
                _triangles.Add(i + 2);
                _triangles.Add(i + 1);
            }

            public Mesh ToMesh()
            {
                var mesh = new Mesh();
                mesh.SetVertices(_vertices);
                mesh.SetTriangles(_triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
