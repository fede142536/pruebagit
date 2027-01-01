using UnityEngine;
using UnityEngine.Rendering;
using Football.Core.MatchCore;

namespace Football.Game
{
    /// <summary>
    /// La entrada de los equipos: la manga, la salida con humo y papelitos, el recibimiento de la popular, la formación línea por línea, el sorteo, la arenga y la corrida a los
    /// puestos, en cuatro versiones que se turnan. El guion (tomas, tiempos, lugares y cámara) es de <see cref="EntranceScript"/>; acá se lo lleva a los jugadores, los árbitros, la gente y los efectos. Es solo visual:
    /// el motor espera, y un toque la corta.
    /// </summary>
    public sealed partial class MatchView
    {
        private const int IntroGroupSize = 3;              // grupo de presentación cuando la formación no sirve (cancha cerrada); si no, línea por línea
        private const int NoGesture = -1, CrossGesture = -2, MeasuringUp = 4; // la última: mirar de reojo al de la otra fila
        private const float ActRate = 4.5f, CrossMetres = 2.6f, GreetFrom = 0.4f, GreetEvery = 0.45f, FaceAway = 90f, HalfTurn = 180f, ActFull = 0.999f;
        private const float LineGestureFrom = 0.12f, LineGestureTail = 0.25f, TifoLead = 1f, HandsMeet = 0.35f, CheerRise = 0.45f, CheerHold = 0.5f;
        private const float HuddleTeamLag = 0.37f, RunSpread = 0.35f, RefereeKickoff = 5f, CoinDiameter = 0.055f, CoinThickness = 0.01f, CoinSpin = 1500f;
        private const float MangaOpening = InflatableTunnel.HalfWidth + 0.35f, MangaClearance = InflatableTunnel.Height + 0.3f, WalkOffInside = 1f, PaperClear = 1.7f;
        private const float PaperTop = 8f, PaperStandTop = 11f;
        private const float GreetTurnHost = 0f, GreetTurnGuest = 62f, PhotoAfterFlash = 0.5f;
        private static readonly float[] TeamPhotoFlashes = { 1f, 1.65f };
        private static readonly int[] HostGestures = { EntrancePoses.BadgeSalute, 1, CrossGesture, NoGesture, 2, 4, 0, NoGesture, 1, 3, 0 };
        private static readonly int[] GuestGestures = { NoGesture, 4, CrossGesture, NoGesture, NoGesture, 4, NoGesture, 3, NoGesture, 4, NoGesture };
        private static readonly int[] LineGestures = { EntrancePoses.BadgeSalute, 0, 4, EntrancePoses.BadgeSalute, 3 };

        private readonly int[] _tiCaptain = new int[2];
        private readonly float[] _tiHalf = new float[2];
        private EntranceScript _script;
        private PaperRain _papers;
        private Transform _coin;
        private int[][] _tiLines;   // por equipo: cuántos jugadores tiene cada línea que se presenta (arquero, defensores, mediocampistas, delanteros)
        private float[] _tiKickX, _tiKickY;
        private bool _teamIntro, _shotCut;
        private float _teamIntroTime, _shotInto, _lineInto;
        private int _tiHost;
        private EntranceShot _shot;

        private static EntranceTuning Entrance => ViewTuning.Current.Entrance;

        /// <summary>Terminó la entrada (ya están en sus posiciones de saque).</summary>
        public bool TeamIntroDone { get; private set; }

        /// <summary>Hay una entrada en curso.</summary>
        public bool TeamIntroRunning => _teamIntro;

        /// <summary>Toma que se está viendo.</summary>
        public EntranceShot EntranceShotNow => _shot;

        /// <summary>Se ve el estadio que recibe a los equipos: ahí va el cartel del partido.</summary>
        public bool IntroWalkOut => _teamIntro && (_shot == EntranceShot.Stadium || _shot == EntranceShot.Stand || _shot == EntranceShot.Sky || _shot == EntranceShot.Popular);

        /// <summary>Es la toma en la que pisan la cancha: ahí explota la gente.</summary>
        public bool EntranceWelcome => _teamIntro && _shot == _script.Welcome;

        /// <summary>Se está presentando una línea del equipo frente a la cámara.</summary>
        public bool IntroPresenting => _teamIntro && _shot == EntranceShot.Lines;

        /// <summary>Equipo (índice del motor) de la línea que se presenta.</summary>
        public int IntroGroupTeam { get; private set; }

        /// <summary>Primer jugador de la línea (posición dentro del equipo, 0 = arquero).</summary>
        public int IntroGroupFirst { get; private set; }

        /// <summary>Cuántos jugadores tiene la línea.</summary>
        public int IntroGroupLength { get; private set; }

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

        /// <summary>Boca del túnel de vestuarios al irse de la cancha (engine X, Y): apenas adentro de la manga, donde ya no se los ve.</summary>
        private Vector2 TunnelMouth => new Vector2(0f, EntranceScript.MouthOf(Entrance, _pitch.HalfWidth) - WalkOffInside);

        /// <summary>Hace el pozo de la escalera del local.</summary>
        private void BuildPit() => _pit?.Build(HostKit.Shirt, (name, color, at, size) => StaticShape(name, MeshKit.Box, color, at, size));

        // El local de este estadio sale por su propio túnel (null = por la manga, como todos).
        private PlayerPit _pit;

        /// <summary>El jugador es del dueño de casa.</summary>
        private bool IsHost(int player) => player / _perTeam == (_hostIsSecondTeam ? 1 : 0);

        /// <summary>Prepara los papelitos y la moneda (apagados).</summary>
        private void BuildEntrance()
        {
            if (_pitch.Config.Walls)
            {
                return;
            }

            KitColors club = HostKit;
            if (!_europeanCrowd) _papers = new PaperRain(_root.transform, new[] { club.Shirt, club.Secondary, Color.white }, ByQuality(Entrance.Papers), Entrance.PaperSize, PaperClear, _meshes);
            _coin = Shape("Moneda", MeshKit.Sphere, new Color(0.96f, 0.85f, 0.45f), Vector3.zero, new Vector3(CoinDiameter, CoinThickness, CoinDiameter));
            _coin.gameObject.SetActive(false);
        }

        private KitColors HostKit => _hostKits != null ? _hostKits[0] : (_hostIsSecondTeam ? _awayKit : _homeKit);

        /// <summary>Pone la manga inflable con los colores del local, junto a los bancos.</summary>
        private void BuildTunnel()
        {
            KitColors club = HostKit;
            Color second = club.Secondary;
            float close = Mathf.Abs(second.r - club.Shirt.r) + Mathf.Abs(second.g - club.Shirt.g) + Mathf.Abs(second.b - club.Shirt.b);
            if (close < 0.3f)
            {
                second = club.Shirt.grayscale > 0.6f ? club.Shorts : Color.white; // camiseta lisa: igual hacen falta dos colores
            }

            Mesh mesh = InflatableTunnel.Build(Entrance.TunnelLength, club.Shirt, second, second);
            _meshes.Add(mesh);
            var go = new GameObject("Manga");
            go.transform.SetParent(_benches, false);
            go.transform.localPosition = new Vector3(0f, 0f, EntranceScript.MouthOf(Entrance, _pitch.HalfWidth));
            var renderer = go.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = mesh;
            renderer.sharedMaterials = new[] { Materials.GetPlayer(Color.white) };
            renderer.bones = new[] { go.transform };
            renderer.rootBone = go.transform;
            renderer.localBounds = mesh.bounds;
            renderer.updateWhenOffscreen = false;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        /// <summary>Escalón de la tribuna de este lado: donde pasa la manga se abre, y por encima de ella sigue.</summary>
        private void NearStep(Color color, float top, float z, float length)
        {
            float back = EntranceScript.MouthOf(Entrance, _pitch.HalfWidth) - Entrance.TunnelLength;
            if (!Materials.PlayerShaderAvailable || z + StepDepth * 0.5f < back)
            {
                StaticShape("Escalon", MeshKit.Box, color, new Vector3(0f, top * 0.5f, z), new Vector3(length, top, StepDepth));
                return;
            }

            float wing = length * 0.5f - MangaOpening;
            for (int side = -1; side <= 1; side += 2)
            {
                StaticShape("Escalon", MeshKit.Box, color, new Vector3(side * (MangaOpening + wing * 0.5f), top * 0.5f, z), new Vector3(wing, top, StepDepth));
            }

            if (top > MangaClearance)
            {
                StaticShape("Escalon", MeshKit.Box, color, new Vector3(0f, (top + MangaClearance) * 0.5f, z), new Vector3(MangaOpening * 2f, top - MangaClearance, StepDepth));
            }
        }

        /// <summary>
        /// Empieza la entrada de los equipos.
        /// </summary>
        /// <param name="kickoff">Posiciones de saque (donde terminan los jugadores).</param>
        /// <param name="hostIsSecondTeam">El dueño de casa es el segundo equipo del motor.</param>
        /// <param name="homeFormation">Formación del primer equipo del motor (para presentarlo por líneas).</param>
        /// <param name="awayFormation">Formación del segundo equipo del motor.</param>
        /// <param name="homeCaptain">Capitán del primer equipo (posición dentro del equipo).</param>
        /// <param name="awayCaptain">Capitán del segundo equipo.</param>
        /// <param name="variant">Versión de la entrada (0 a <see cref="EntranceScript.Variants"/> − 1).</param>
        public void BeginTeamIntro(MatchSnapshot kickoff, bool hostIsSecondTeam, string homeFormation, string awayFormation, int homeCaptain, int awayCaptain, int variant, bool specialWelcome = false)
        {
            ShowMarks(false);
            _photographers?.gameObject.SetActive(false);
            _tiLines = new[] { IntroLinesFor(homeFormation, _perTeam), IntroLinesFor(awayFormation, _perTeam) };
            _tiCaptain[0] = Mathf.Clamp(homeCaptain, 0, _perTeam - 1);
            _tiCaptain[1] = Mathf.Clamp(awayCaptain, 0, _perTeam - 1);
            _tiHost = hostIsSecondTeam ? 1 : 0;
            int n = _players.Length;
            _tiKickX = new float[n];
            _tiKickY = new float[n];
            _tiHalf[0] = _tiHalf[1] = 0f;
            for (int i = 0; i < n; i++)
            {
                _tiKickX[i] = kickoff.PlayerX[i];
                _tiKickY[i] = kickoff.PlayerY[i];
                _tiHalf[i / _perTeam] += kickoff.PlayerX[i];
            }

            _tiHalf[0] = _tiHalf[0] <= 0f ? -1f : 1f;
            _tiHalf[1] = -_tiHalf[0];
            _bocaWelcome = specialWelcome && _crowd != null && _hostClub == "Boca Juniors";
            if (_bocaWelcome && _umbrellas == null) BuildBocaWelcome();
            _script = new EntranceScript(Entrance, _bocaWelcome ? EntranceScript.BocaWelcome : variant, _perTeam, _tiLines[0].Length + _tiLines[1].Length, _pitch.HalfLength, _pitch.HalfWidth, _pit);
            _partyEnd = -1f; // la popular del local es la cabecera izquierda
            _teamIntro = true;
            TeamIntroDone = false;
            _teamIntroTime = 0f;
            _shot = _script.First;
            _shotCut = true;
            _camReady = false;
            OpenShot();
        }

        /// <summary>Corta la entrada (la persona la saltó o terminó): los jugadores quedan donde dice el motor.</summary>
        public void EndTeamIntro()
        {
            ShowMarks(true);
            _photographers?.gameObject.SetActive(true);
            ShowCloseFans(false, 0f);
            ShowBocaWelcome(false);
            _teamIntro = false;
            TeamIntroDone = false;
            _papers?.Stop();
            _effects?.Stop();
            _officials?.EndEntrance();
            if (_coin != null)
            {
                _coin.gameObject.SetActive(false);
            }

            foreach (PlayerModel model in _players)
            {
                if (model != null)
                {
                    model.ActWeight = 0f;
                    model.ActUpper = false;
                    model.Attention = false;
                    model.Cut();
                }
            }

            _camReady = false; // la transmisión retoma desde su toma
        }

        /// <summary>Avanza el guion un cuadro: qué toma toca, si hubo corte y qué línea se presenta.</summary>
        private void AdvanceEntrance(float deltaTime)
        {
            if (!_teamIntro)
            {
                return;
            }

            float before = _teamIntroTime;
            _teamIntroTime += deltaTime;
            TeamIntroDone = _teamIntroTime >= _script.Seconds;
            EntranceShot shot = _script.At(_teamIntroTime, out _shotInto);
            _shotCut = shot != _shot || before <= 0f;
            if (shot != _shot)
            {
                _shot = shot;
                OpenShot();
            }

            float unfold = _script.StandFrom - TifoLead;
            if (!_europeanCrowd && before < unfold && _teamIntroTime >= unfold)
            {
                _tifo = 0f; // la popular baja el telón justo cuando la enfocan
                _tifoStay = 0f;
                _tifoOut = true;
            }

            if (_shot == EntranceShot.Lines)
            {
                ChooseLine();
            }
            else if (_shot == EntranceShot.Photo)
            {
                _shotCut |= _shotInto >= Entrance.PhotoSeconds && _shotInto - deltaTime < Entrance.PhotoSeconds; // del local al visitante
            }

            _papers?.Update(deltaTime, _camPosition);
        }

        /// <summary>Lo que cambia con cada corte: la gente de cerca, el humo, los papelitos y el sacudón.</summary>
        private void OpenShot()
        {
            EntranceTuning t = Entrance;
            ShowCloseFans(_shot == EntranceShot.Stand, t.StandAlong);
            ShowBocaWelcome(_bocaWelcome && (_shot == EntranceShot.Stadium || _shot == EntranceShot.Burst || _shot == EntranceShot.Popular));
            KitColors club = HostKit;
            float mouth = _script.Mouth, exit = _pit?.Exit ?? 0f;
            if (!_europeanCrowd && _shot == _script.Welcome)
            {
                float seconds = _script.From(EntranceShot.Lines) - _script.From(_shot);
                _effects?.BeginEntrance(club.Shirt, club.Secondary, seconds, t.SmokeStrength, new Vector3(exit - t.SmokeSide, 0f, mouth - t.SmokeBack), new Vector3(exit + t.SmokeSide, 0f, mouth - t.SmokeBack));
                _papers?.Place(new Vector3(exit, 0f, mouth + t.OutDistance * 0.5f), new Vector3(t.SmokeSide * 1.5f, PaperTop, t.OutDistance));
                _shake = Mathf.Max(_shake, _shot == EntranceShot.Drone ? 0f : t.Roar);
            }

            switch (_shot)
            {
                case EntranceShot.Stand:
                case EntranceShot.Popular:
                    _papers?.Place(new Vector3(-(_pitch.HalfLength + BoardDistance), 0f, 0f), new Vector3(BoardDistance * 2f, PaperStandTop, _pitch.HalfWidth * 0.5f));
                    break;
                case EntranceShot.Sky:
                    _papers?.Place(new Vector3(0f, 0f, mouth + t.OutDistanceTo), new Vector3(t.SmokeSide * 3f, PaperTop, t.OutDistanceTo));
                    break;
                case EntranceShot.Lines:
                    _papers?.Stop();
                    _effects?.Stop();
                    break;
            }
        }

        /// <summary>Línea que se presenta ahora: primero el local y después el visitante, como en el marcador.</summary>
        private void ChooseLine()
        {
            int guest = 1 - _tiHost, hosts = _tiLines[_tiHost].Length, count = hosts + _tiLines[guest].Length, g = Mathf.Min(count - 1, (int)(_shotInto / _script.LineSeconds));
            _lineInto = _shotInto - g * _script.LineSeconds;
            int team = g < hosts ? _tiHost : guest, line = team == _tiHost ? g : g - hosts, first = 0;
            for (int j = 0; j < line; j++)
            {
                first += _tiLines[team][j];
            }

            _shotCut |= team != IntroGroupTeam && line == 0;
            IntroGroupTeam = team;
            IntroGroupFirst = first;
            IntroGroupLength = _tiLines[team][line];
        }

        /// <summary>Ruido de la gente durante la entrada (0 a 1): apagado dentro de la manga, a pleno en la salida.</summary>
        private float EntranceCheer => !_teamIntro ? 0f : EntranceScript.Inside(_shot) ? 0f : _script.Before(_shot, EntranceShot.Lines) ? Entrance.Welcome : _shot == EntranceShot.Huddle || _shot == EntranceShot.Photo ? Entrance.Welcome * 0.7f : Entrance.Settled;

        /// <summary>Sube y baja el grito de la hinchada con la entrada.</summary>
        private void CheerEntrance(float deltaTime)
        {
            UpdateBocaWelcome();
            float cheer = EntranceCheer * (_europeanCrowd ? 0.42f : 1f);
            _cheerLevel = Mathf.MoveTowards(_cheerLevel, cheer, deltaTime / (cheer > _cheerLevel ? CheerRise : CheerSettleSeconds));
            _surge = Mathf.MoveTowards(_surge, !_europeanCrowd && (_shot == EntranceShot.Stand || _shot == EntranceShot.Popular) ? Entrance.Surge : 0f, deltaTime / CheerSettleSeconds);
            if (cheer >= Entrance.Welcome)
            {
                _cheerTimer = Mathf.Max(_cheerTimer, CheerHold);
            }
        }

        /// <summary>Lugar, rumbo y gesto de un jugador en este instante.</summary>
        private void EntrancePose(int i, PlayerModel model, float deltaTime, out float x, out float y, out float heading, out float speed)
        {
            EntranceTuning t = Entrance;
            int team = i / _perTeam, k = i % _perTeam, captain = _tiCaptain[team], rank = k == captain ? 0 : k < captain ? k + 1 : k;
            bool host = team == _tiHost;
            float side = host ? 1f : -1f, clock = _clock + k * 1.73f + team * 0.9f, wanted = 0f;
            Vector2 at;
            heading = FaceAway;
            speed = 0f;
            model.Attention = false;
            switch (_shot)
            {
                case EntranceShot.Captains when rank == 0:
                    at = _script.Queue(side, rank, _script.Advance(_teamIntroTime), out heading, out _);
                    speed = _script.Advance(_teamIntroTime) > 0f ? t.WalkSpeed : 0f;
                    model.ActPose = EntrancePoses.Waiting(_pit != null ? 1 : MeasuringUp, clock, -side); // con túnel propio no tiene al otro al lado
                    model.ActUpper = speed > 0f;
                    wanted = 1f;
                    break;
                case EntranceShot.Burst when host:
                    at = _script.Sprint(rank, _shotInto, out heading);
                    speed = t.BurstSpeed;
                    break;
                case EntranceShot.Popular when host:
                    at = _script.FacingPopular(k, out heading);
                    model.ActPose = ChampionPoses.Cheer((k * 3 + 1) % ChampionPoses.Cheers, _clock, k * 5 % 11 * 0.012f);
                    model.ActUpper = false;
                    wanted = 1f;
                    break;
                case EntranceShot.Greet:
                    at = host ? _script.Slot(side, k) : _script.Greeting(rank, _shotInto);
                    heading = host ? FaceAway : 0f;
                    speed = host ? 0f : t.GreetSpeed;
                    float off = host ? _script.NearestGreeting(at.x, _shotInto) : _script.NearestSlot(at.x), hand = Mathf.SmoothStep(0f, 1f, 1.6f * (1f - Mathf.Abs(off) / t.GreetReach));
                    model.ActPose = EntrancePoses.PassingHand(host ? new Vector2(off * 0.5f, t.GreetGap * 0.5f) : new Vector2(t.GreetGap * 0.5f, off * 0.5f), hand, host ? GreetTurnHost - 20f : GreetTurnGuest, clock);
                    model.ActUpper = true;
                    wanted = 1f;
                    break;
                case EntranceShot.Photo:
                    if (_script.PhotoSide(_shotInto) != side)
                    {
                        at = _script.Slot(side, k);
                        model.Attention = true;
                        break;
                    }

                    at = _script.InPhoto(side, k, out bool standing, out int index, out int count);
                    float done = Mathf.SmoothStep(0f, 1f, (Mathf.Repeat(_shotInto, t.PhotoSeconds) - TeamPhotoFlashes[1] - PhotoAfterFlash) / 0.35f);
                    model.ActPose = standing ? ChampionPoses.Shoulders(t.PhotoGap, index < count - 1, index > 0, done) : ChampionPoses.Kneel(index + 1, done);
                    model.ActUpper = false;
                    wanted = 1f;
                    break;
                case EntranceShot.Stadium:
                case EntranceShot.Faces:
                case EntranceShot.Backs:
                case EntranceShot.Out:
                case EntranceShot.Stand:
                case EntranceShot.Drone:
                case EntranceShot.Walk:
                case EntranceShot.Captains:
                case EntranceShot.Boots:
                    float advance = _script.Advance(_teamIntroTime);
                    at = _script.Queue(side, rank, advance, out heading, out float outside);
                    if (advance <= 0f)
                    {
                        model.ActPose = EntrancePoses.Waiting((k * 5 + team * 2) % EntrancePoses.Waits, clock, -side);
                        model.ActUpper = false;
                        wanted = 1f;
                        break;
                    }

                    speed = t.WalkSpeed;
                    wanted = WalkingGesture(model, rank, host, outside, clock, speed);
                    break;
                case EntranceShot.Sky:
                    at = _script.Join(side, rank, k, _shotInto, out heading, out speed);
                    heading = speed > 0f ? heading : FaceAway;
                    break;
                case EntranceShot.Lines:
                    at = _script.Slot(side, k);
                    model.Attention = true; // firmes, brazos caídos
                    int place = k - IntroGroupFirst;
                    if (team == IntroGroupTeam && place >= 0 && place < IntroGroupLength && (k + team) % 2 == 0 && _lineInto > LineGestureFrom && _lineInto < _script.LineSeconds - LineGestureTail)
                    {
                        int salute = LineGestures[(k / 2 + team) % LineGestures.Length];
                        model.ActPose = EntrancePoses.Greeting(salute, salute == EntrancePoses.BadgeSalute ? _lineInto - LineGestureFrom : clock);
                        model.ActUpper = true;
                        wanted = 1f;
                    }

                    break;
                case EntranceShot.Toss when rank == 0:
                    at = _script.Captain(side);
                    heading = host ? HalfTurn : 0f;
                    float held = Mathf.SmoothStep(0f, 1f, _shotInto / HandsMeet) * (1f - Mathf.SmoothStep(0f, 1f, (_shotInto - t.ShakeSeconds) / HandsMeet));
                    model.ActPose = EntrancePoses.Handshake(_shotInto, t.TossGap * 0.5f, held, Mathf.SmoothStep(0f, 1f, (_shotInto - t.ShakeSeconds) / HandsMeet), side);
                    model.ActUpper = false;
                    wanted = 1f;
                    break;
                case EntranceShot.Toss:
                case EntranceShot.Huddle:
                case EntranceShot.Burst:
                case EntranceShot.Popular:
                    at = _script.Ring(_tiHalf[team], k, out heading);
                    model.ActPose = EntrancePoses.Huddle(_clock + team * HuddleTeamLag, k, _script.RingGap);
                    model.ActUpper = false;
                    wanted = 1f;
                    break;
                default:
                    Vector2 ring = _script.Ring(_tiHalf[team], k, out _), spot = new Vector2(_tiKickX[i], _tiKickY[i]);
                    float total = t.RunSeconds - RunSpread * (1f + i * 37 % 11 * 0.1f);
                    at = EntranceScript.Travel(ring, spot, total - _shotInto, total, t.RunSpeed, out heading, out speed);
                    heading = speed > 0f ? heading : Mathf.Atan2(-spot.y, -spot.x) * Mathf.Rad2Deg;
                    break;
            }

            x = at.x;
            y = at.y;
            if (_shotCut)
            {
                model.Cut();
                model.ActWeight = wanted;
            }
            else
            {
                model.ActWeight = Mathf.MoveTowards(model.ActWeight, wanted, ActRate * deltaTime);
            }
        }

        /// <summary>Acción que se anima debajo del gesto: los que salen a la carrera van con los brazos abiertos, salvo alguno que corre concentrado.</summary>
        private PlayerAction EntranceAction(int i) =>
            _shot == EntranceShot.Burst && i / _perTeam == _tiHost && i % _perTeam % 3 != 1 ? PlayerAction.CelebrateRun : PlayerAction.Idle;

        /// <summary>Destello de los fotógrafos en la foto de cada equipo (0 a 1).</summary>
        private float TeamPhotoFlash
        {
            get
            {
                float flash = 0f, into = Mathf.Repeat(_shotInto, Entrance.PhotoSeconds);
                for (int i = 0; _teamIntro && _shot == EntranceShot.Photo && i < TeamPhotoFlashes.Length; i++)
                {
                    float since = into - TeamPhotoFlashes[i];
                    flash = since < 0f ? flash : Mathf.Max(flash, 1f - since / FlashFade);
                }

                return flash;
            }
        }

        /// <summary>Lo que hace al pisar la cancha: el local saluda a su gente; el visitante, apenas; y uno de cada lado se persigna. Devuelve cuánto pesa el gesto.</summary>
        private static float WalkingGesture(PlayerModel model, int rank, bool host, float outside, float clock, float speed)
        {
            int[] gestures = host ? HostGestures : GuestGestures;
            int gesture = gestures[rank % gestures.Length];
            if (gesture == NoGesture || outside < (gesture == CrossGesture ? 0f : GreetFrom + rank % 3 * GreetEvery))
            {
                return 0f;
            }

            if (gesture == CrossGesture)
            {
                if (outside > CrossMetres)
                {
                    return 0f;
                }

                model.ActPose = EntrancePoses.CrossSelf(outside / CrossMetres);
            }
            else
            {
                float since = (outside - GreetFrom - rank % 3 * GreetEvery) / Mathf.Max(0.1f, speed);
                float duration = 2.4f + 0.25f * (rank % 4);
                model.ActPose = EntrancePoses.Greeting(gesture, gesture == EntrancePoses.BadgeSalute ? since : clock);
                model.ActUpper = true;
                return Mathf.SmoothStep(0f, 1f, since / 0.35f) * Mathf.SmoothStep(0f, 1f, (duration - since) / 0.65f);
            }

            model.ActUpper = true;
            return 1f;
        }

        /// <summary>Los tres árbitros al frente de la fila, formados, en el sorteo y yendo a sus puestos; los técnicos, en su área.</summary>
        private void EntranceOfficials(float deltaTime)
        {
            if (_officials == null)
            {
                return;
            }

            EntranceTuning t = Entrance;
            _officials.EntranceManagers(!EntranceScript.Inside(_shot), deltaTime);
            for (int o = 0; o < MatchOfficials.Trio; o++)
            {
                float advance = _script.Advance(_teamIntroTime), heading = FaceAway, speed = 0f, weight = 0f;
                FigurePose act = default;
                bool upper = true;
                Vector2 at;
                switch (_shot)
                {
                    case EntranceShot.Sky:
                        at = EntranceScript.Travel(_script.OfficialFile(o, _script.Advance(_script.From(EntranceShot.Sky))), _script.OfficialSlot(o), t.SkySeconds - _shotInto, t.SkySeconds,
                            t.JoinSpeed, out heading, out speed);
                        heading = speed > 0f ? heading : FaceAway;
                        break;
                    case EntranceShot.Lines:
                    case EntranceShot.Greet:
                    case EntranceShot.Photo:
                        at = _script.OfficialSlot(o);
                        break;
                    case EntranceShot.Toss:
                    case EntranceShot.Huddle:
                    case EntranceShot.Burst:
                    case EntranceShot.Popular:
                        at = _script.OfficialToss(o);
                        heading = -FaceAway;
                        break;
                    case EntranceShot.Kickoff:
                        Vector2 post = o == 0 ? new Vector2(0f, RefereeKickoff) : _officials.AssistantPost(o - 1);
                        at = EntranceScript.Travel(_script.OfficialToss(o), post, t.RunSeconds - RunSpread - _shotInto, t.RunSeconds - RunSpread, t.RunSpeed, out heading, out speed);
                        heading = speed > 0f ? heading : Mathf.Atan2(-post.y, -post.x) * Mathf.Rad2Deg;
                        break;
                    default:
                        at = _script.OfficialFile(o, advance);
                        speed = advance > 0f ? t.WalkSpeed : 0f;
                        break;
                }

                if (o == 0 && _script.Before(_shot, EntranceShot.Toss))
                {
                    act = EntrancePoses.HoldingBall();
                    weight = 1f;
                }
                else if (o == 0 && _shot == EntranceShot.Toss)
                {
                    act = EntrancePoses.Coin((_shotInto - t.ShakeSeconds) / t.CoinSeconds);
                    weight = 1f;
                    upper = false;
                }

                _officials.Entrance(o, at, heading, speed, act, weight, upper, _shot == EntranceShot.Lines, _shotCut, deltaTime);
            }

            PlaceCoin(t);
        }

        /// <summary>La moneda del sorteo ya cayó: se sabe quién saca.</summary>
        public bool TossDecided => _teamIntro && _shot == EntranceShot.Toss && _shotInto >= Entrance.ShakeSeconds + Entrance.CoinSeconds;

        /// <summary>La moneda del sorteo, girando en el aire.</summary>
        private void PlaceCoin(EntranceTuning t)
        {
            float u = (_shotInto - t.ShakeSeconds) / t.CoinSeconds;
            bool flying = _shot == EntranceShot.Toss && u > 0f && u < 1f;
            if (_coin.gameObject.activeSelf != flying)
            {
                _coin.gameObject.SetActive(flying);
            }

            if (flying)
            {
                Vector2 referee = _script.OfficialToss(0);
                Vector3 hand = EntrancePoses.CoinHand;
                _coin.localPosition = new Vector3(referee.x - hand.x, hand.y + t.CoinRise * 4f * u * (1f - u), referee.y - hand.z); // de frente a la cámara: mira hacia −Z
                _coin.localRotation = Quaternion.Euler(u * CoinSpin, 0f, 0f);
            }
        }

        /// <summary>El árbitro lleva la pelota en las manos hasta el sorteo.</summary>
        private bool BallInRefereeHands => _teamIntro && _script.Before(_shot, EntranceShot.Toss) && _officials != null;

        /// <summary>Tamaño de la pelota: en el partido se dibuja agrandada para seguirla de lejos; en las tomas de cerca de la entrada, el reglamentario.</summary>
        private float BallSize => _teamIntro && _shot != EntranceShot.Kickoff ? Entrance.BallSize : BallVisualSize;

        /// <summary>Cámara de la entrada según la toma.</summary>
        private void EntranceCamera(float deltaTime, float scale, CameraTuning c, out Vector3 position, out Vector3 lookAt)
        {
            EntranceTuning t = Entrance;
            float hand = t.Handheld;
            if (_shot == EntranceShot.Lines)
            {
                // Línea por línea (arquero, defensores, mediocampistas, delanteros): se desliza dentro de cada equipo y corta entre uno y otro.
                float centre = _script.SlotX(IntroGroupTeam == _tiHost ? 1f : -1f, IntroGroupFirst + (IntroGroupLength - 1) * 0.5f);
                position = new Vector3(centre, t.LineHeight, _script.Row + t.LineDistance * Mathf.Max(1f, IntroGroupLength / (float)IntroGroupSize)); // una línea de cuatro o cinco necesita más distancia que un trío
                lookAt = new Vector3(centre, t.LineLook, _script.Row);
                float blend = _shotCut || !_camReady ? 1f : 1f - Mathf.Exp(-t.LineResponse * deltaTime);
                position = Vector3.Lerp(_camPosition, position, blend);
                lookAt = Vector3.Lerp(_camLook, lookAt, blend);
                hand = 0f;
            }
            else if (_shot == EntranceShot.Kickoff)
            {
                CameraPose(scale, c, out position, out lookAt, deltaTime);
                position += t.KickoffFrom * (1f - Mathf.SmoothStep(0f, 1f, _shotInto / t.RunSeconds));
                hand = 0f;
            }
            else
            {
                _script.Camera(_shot, _shotInto, _script.Advance(_teamIntroTime), _tiHalf[_tiHost], out position, out lookAt);
            }

            _camPosition = position;
            _camLook = lookAt;
            _camReady = true;
            if (hand > 0f)
            {
                // Cámara al hombro: un vaivén apenas perceptible, nunca quieto del todo.
                position += new Vector3(Mathf.Sin(_clock * 1.9f) + 0.5f * Mathf.Sin(_clock * 4.3f), Mathf.Sin(_clock * 2.6f + 1f) + 0.4f * Mathf.Sin(_clock * 5.9f), 0f) * hand;
            }
        }
    }
}
