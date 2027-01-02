using System;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using Football.Core.Common;
using Football.Core.Competitions;
using Football.Core.Data;
using Football.Core.MatchCore;
using Football.Core.Domain;

namespace Football.Game
{
    /// <summary>
    /// Ejecuta un partido: avanza el motor con paso fijo, interpola entre instantáneas para dibujar, lee los controles
    /// táctiles, muestra el marcador, los avisos de las jugadas y el menú de pausa.
    /// </summary>
    public sealed partial class MatchScreen
    {
        private const int MaxStepsPerFrame = 8;
        private const float MaxFrameTime = 0.1f;
        private const float BannerSeconds = 2.4f;
        private const float EndDelaySeconds = 2.5f;
        private const float WalkOffDelaySeconds = 1.5f;   // tiempo desde el pitazo final hasta que empiezan a irse
        private bool _walkOffStarted;
        private ChampionCard _championCard;
        private EndingCard _endingCard;

        /// <summary>
        /// Título que gana el usuario con un resultado (goles propios, del rival y penales de cada uno), o null si no da ninguno. Lo pone la carrera; en los demás modos es null y el
        /// partido termina con el saludo de siempre.
        /// </summary>
        public Func<int, int, int, int, string> TitleWith { get; set; }
        private const ulong BenchmarkSeed = 12345UL;
        private const float CameraButtonWidth = 300f, CameraButtonHeight = 58f, CameraButtonGap = 18f;
        private const string BenchmarkReportFile = "benchmark_report.txt";
        private const float SecondsPerMinute = 60f;
        private const float BenchmarkHalfSeconds = 45f;   // alcanza para medir y para que la calidad automática se acomode

        private readonly Transform _parent;
        private readonly PointerInput _pointers;
        private readonly GameSettings _settings;
        private readonly Canvas _canvas;
        private readonly TouchControls _controls;
        private readonly DebugPanel _debug;
        private readonly Text _homeName, _awayName, _score, _clock, _banner, _hint, _warning, _addedLabel;
        private readonly Image _addedPanel;
        private int _shownAdded = -1;
        private int _rivalPlan; // lo último que se anunció del rival: con todo (1), cuidando (−1) o jugando normal (0)
        private static readonly string[] AddedTexts = { string.Empty, "+1", "+2", "+3", "+4", "+5", "+6", "+7", "+8", "+9", "+10" };
        private readonly GameObject[] _pauseBase;
        private bool _stallShown;
        private readonly GameObject _pausePanel;
        private readonly UiButton _resume, _quit, _quick, _quickBack, _reviewButton, _pauseCamera, _leaveSave, _leaveQuit, _leaveStay;
        private const float LeaveVeil = 0.82f;
        private readonly GameObject _leavePanel;   // salir del partido: dejarlo pendiente o abandonarlo
        private readonly Text _leaveNote, _pauseNote;
        private readonly CameraPanel _cameraPanel;
        private bool _cameraFromPause;
        private readonly MatchReview _review;
        private string[] _reviewLabels;
        private readonly UiButton[] _mentalityOptions = new UiButton[5], _pressingOptions = new UiButton[3]; // selectores segmentados de la pausa
        private static string[] MentalityShort => _mentalityShort ?? (_mentalityShort = Locale.Many("mx.mentshort", 5));
        private static string[] _mentalityShort;
        private readonly GameObject _quickPanel;
        private readonly SettingsList _quickList;
        private readonly NameTags _nameTags;

        private MatchEngine _engine;
        private MatchSnapshot _previous = new MatchSnapshot();
        private MatchSnapshot _current = new MatchSnapshot();
        private MatchView _view;
        private TeamDefinition _homeTeam;
        private TeamDefinition _awayTeam;
        private bool _benchmark;
        private bool _knockout; // eliminatoria: un empate a los 90 minutos va a la prórroga
        private bool _careerUserIsHome = true; // la persona es el equipo 0 del motor; en la carrera quién es local decide quién patea primero la tanda
        private Text _shootoutText;
        private const float ShootoutY = 1030f; // a la altura del marcador: en el medio tapaba la cara del que festeja
        private int _shootoutShownKicks = -1;
        private readonly System.Text.StringBuilder _shootoutBuilder = new System.Text.StringBuilder(64);

        /// <summary>Pateadores de la persona en la tanda de penales, en orden (null = por calidad).</summary>
        public int[] ShootoutOrder;

        /// <summary>Ventaja de la persona de la ida en una serie a doble partido (el global decide si hay prórroga y penales).</summary>
        public int AggregateLead;
        private bool _spectator; // vista táctica: la IA juega por los dos equipos, sin controles ni medición
        private bool _paused;
        private float _accumulator;
        private const float BannerPopSeconds = 0.55f, BannerPopSize = 0.55f, BannerPopTurns = 7f;
        private float _bannerTimer, _bannerPop;
        private readonly Image _goalBrush; // pincelada con el color del equipo detrás del grito de gol
        private const float CoachSeconds = 3.5f;
        private float _coachTimer;
        private Image _coachBox;
        private Text _coachText;
        private float _endTimer;
        private int _eventsSeen;
        private int _shownHome = -1, _shownAway = -1, _shownSecond = -1;
        private bool _shownHasBall = true;
        private readonly PossessionSide _side = new PossessionSide(0, ViewTuning.Current.Controls.LooseBallGraceSeconds);
        private float _benchmarkStart;
        private int _frameCounter;
        private float _speed = 1f;
        private const float HintHeight = 905f;
        private float _hintTimer;
        private UiButton _cameraButton;   // cambia de cámara en pleno partido (también en la vista táctica)
        private static readonly string[] ClockTexts = BuildClockTexts();
        private const float StallSeconds = 3f;
        private const int StackLinesShown = 4;
        private int _errorsShown;
        private long _lastTick = -1;
        private float _stalledSeconds;

        /// <summary>El partido terminó y pasó la pausa final.</summary>
        public bool Finished { get; private set; }

        // ------------------------------------------------------------------ partido a medias
        private const float KeepSeconds = 20f;   // cada cuánto se guarda, en la próxima pelota parada: lo más que se pierde si el sistema mata el juego sin avisar
        private MatchTape _tape;                 // toda orden al motor pasa por acá, para poder repetir el partido
        private MatchBookmark _bookmark;         // null en lo que no se retoma (entrenamiento, prueba de rendimiento, galería)
        private float _unsaved;
        private bool _endSaved;

        /// <summary>El partido en curso, si es de los que se pueden seguir después (null en el entrenamiento, la prueba de rendimiento y la galería).</summary>
        public MatchBookmark Bookmark => _bookmark;

        /// <summary>Al pedir la salida (<see cref="QuitRequested"/>) eligió dejar el partido pendiente.</summary>
        public bool LeftPending { get; private set; }

        /// <summary>Guarda por dónde va el partido, para poder retomarlo si el sistema cierra el juego.</summary>
        public void SaveProgress()
        {
            if (_bookmark == null || _engine == null || _view == null || _tape.Ticks == 0)
            {
                return;
            }

            _unsaved = 0f;
            _bookmark.Mark(_engine, _tape);
            MatchResume.Save(_bookmark);
        }

        private void KeepProgress(float deltaTime)
        {
            _unsaved += deltaTime;
            if (_engine.IsFinished ? !_endSaved : _unsaved >= KeepSeconds && _engine.Phase == MatchPhase.SetPiece)
            {
                _endSaved = _engine.IsFinished;
                SaveProgress();
            }
        }

        /// <summary>Sigue un partido a medias: lo arma igual, repite lo jugado y queda en pausa en ese instante.</summary>
        /// <param name="match">Partido a medias.</param>
        /// <param name="team">Club de la persona.</param>
        /// <param name="rival">Rival.</param>
        /// <param name="speedFactor">Velocidad del juego en la carrera; null = la de los ajustes generales.</param>
        /// <returns>Verdadero si se pudo; si no, el motivo queda en <see cref="LastError"/>.</returns>
        public bool Continue(MatchBookmark match, TeamDefinition team, TeamDefinition rival, float? speedFactor = null)
        {
            try
            {
                _spectator = match.Spectate;
                _knockout = match.Knockout;
                _careerUserIsHome = match.UserIsHome;
                ShootoutOrder = match.ShootoutOrder;
                AggregateLead = match.AggregateLead;
                var look = new StadiumLook { Attendance = match.Attendance, Name = match.Stadium, Tiers = match.Tiers, StandsWork = match.StandsWork, Weather = match.Weather, Conditions = match.Conditions, Capacity = match.Capacity, Built = match.Built, WorkSides = match.WorkSides, Paint = match.Paint };
                look.Recall(match.UserIsHome ? team : rival);
                BeginUnsafe(team, rival, null, null, MatchResume.ReadKit(match.Kits[0]), MatchResume.ReadKit(match.Kits[1]), match.Difficulty, match.HalfMinutes, false,
                    match.Mode == BookmarkMode.Indoor, match.Teams[0], match.Teams[1], look, !match.UserIsHome, null, match, speedFactor);
                LastError = null;
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Football: no se pudo retomar el partido (" + e.Message + ")");
                LastError = e.Message;
                End();
                _engine = null;
                return false;
            }
        }

        /// <summary>El jugador pidió volver al menú.</summary>
        public bool QuitRequested { get; private set; }

        /// <summary>El motor ya dio el pitazo final (aunque falte la salida de los jugadores).</summary>
        public bool MatchOver => _engine != null && _engine.IsFinished;

        /// <summary>Crea la pantalla (los objetos de interfaz se construyen una sola vez).</summary>
        /// <param name="audio">Sonido del juego.</param>
        public MatchScreen(Transform parent, PointerInput pointers, GameSettings settings, GameAudio audio)
        {
            _audio = audio;
            for (int i = 0; i < _history.Length; i++)
            {
                _history[i] = new MatchSnapshot(); // búfer de la repetición, creado una sola vez
            }

            _parent = parent;
            _pointers = pointers;
            _settings = settings;
            _canvas = UiKit.CreateCanvas("PartidoUI", parent, 10);
            _weatherTint = UiKit.Panel(_canvas.transform, "Clima", new Vector2(UiKit.Reference.x * 0.5f, UiKit.Reference.y * 0.5f), UiKit.FullScreenSize, Color.clear);
            _weatherTint.raycastTarget = false; // primero entre los hijos: queda debajo del marcador y los botones
            _cutShade = UiKit.Panel(_canvas.transform, "Corte", new Vector2(UiKit.Reference.x * 0.5f, UiKit.Reference.y * 0.5f), UiKit.FullScreenSize, Color.black);
            _cutShade.raycastTarget = false; // tapa el campo un instante en un corte de escena, nunca los botones
            _cutShade.gameObject.SetActive(false);
            // El marcador y los avisos van en un lienzo anidado: al cambiar el reloj no se reconstruye el resto de la interfaz.
            RectTransform area = UiKit.CreateArea(_canvas);
            area.gameObject.AddComponent<Canvas>();
            Transform c = area;

            // Marcador compacto arriba a la izquierda, estilo transmisión de TV: deja libre la vista del campo.
            RectTransform board = ScoreboardRoot(_canvas.transform);
            _scoreboard = board;
            board.gameObject.AddComponent<Canvas>(); // lienzo propio: el reloj cambia seguido y no debe reconstruir el resto
            Color dark = new Color(0.059f, 0.063f, 0.086f, 0.88f);
            UiArt.Ribbon(board, "Fondo", new Vector2(ScoreboardWidth * 0.5f, ScoreboardHeight * 0.5f), new Vector2(ScoreboardWidth + 24f, ScoreboardHeight), dark);
            UiArt.Ribbon(board, "FondoGoles", new Vector2(240f, ScoreboardHeight * 0.5f), new Vector2(134f, ScoreboardHeight), UiTheme.AccentDark); // los goles, resaltados
            UiArt.Ribbon(board, "FondoReloj", new Vector2(ScoreboardWidth - 54f, ScoreboardHeight * 0.5f), new Vector2(132f, ScoreboardHeight), UiTheme.Gold);
            // Marcador compacto: escudo, sigla, goles, sigla, escudo y reloj.
            _homeCrest = new ClubCrest(board, new Vector2(30f, ScoreboardHeight * 0.5f), ScoreboardHeight - 8f);
            _homeName = UiKit.Label(board, "Local", new Vector2(115f, ScoreboardHeight * 0.5f), new Vector2(110f, 50f), string.Empty, 30, Color.white);
            _score = UiKit.Label(board, "Goles", new Vector2(240f, ScoreboardHeight * 0.5f), new Vector2(120f, 50f), "0 - 0", 34, Color.white);
            _awayName = UiKit.Label(board, "Visitante", new Vector2(365f, ScoreboardHeight * 0.5f), new Vector2(110f, 50f), string.Empty, 30, Color.white);
            _awayCrest = new ClubCrest(board, new Vector2(450f, ScoreboardHeight * 0.5f), ScoreboardHeight - 8f);
            _clock = UiKit.Label(board, "Reloj", new Vector2(ScoreboardWidth - 54f, ScoreboardHeight * 0.5f), new Vector2(120f, 50f), "00:00", 30, UiTheme.OnAccent);
            _addedPanel = UiArt.Ribbon(board, "FondoAgregado", new Vector2(ScoreboardWidth + 44f, ScoreboardHeight * 0.5f), new Vector2(84f, ScoreboardHeight), new Color(0.05f, 0.06f, 0.09f, 0.9f));
            _addedLabel = UiKit.Label(board, "Agregado", new Vector2(ScoreboardWidth + 44f, ScoreboardHeight * 0.5f), new Vector2(68f, 50f), string.Empty, 28, new Color(1f, 0.85f, 0.2f));
            _addedPanel.gameObject.SetActive(false);
            _cards = new CardBadges(board, 115f, 365f);
            _tiePanel = UiArt.Ribbon(board, "Serie", new Vector2(531f, -28f), new Vector2(208f, 48f), UiTheme.Card);
            _tieLabel = UiKit.Label(_tiePanel.transform, "Global", new Vector2(104f, 24f), new Vector2(186f, 44f), string.Empty, 27, UiTheme.Gold);
            _tiePanel.gameObject.SetActive(false);
            _goalBrush = UiKit.Panel(c, "PinceladaGol", new Vector2(1010f, BannerY), new Vector2(1250f, 230f), Color.white); // el trazo es más macizo a la izquierda: se corre para centrar el texto en él
            _goalBrush.sprite = UiArt.Brush;
            _goalBrush.gameObject.SetActive(false);
            _banner = UiKit.Label(c, "Aviso", new Vector2(960f, BannerY), new Vector2(1200f, 190f), string.Empty, BannerFont, Color.white);
            _cameraButton = UiKit.Button(c, "Camara", Vector2.zero, new Vector2(CameraButtonWidth, CameraButtonHeight), string.Empty, 24, new Color(0f, 0f, 0f, 0.6f));
            _cameraButton.SetVisible(false);
            BuildShoutCross(c);
            _hint = UiKit.Label(c, "Ayuda", new Vector2(960f, HintHeight), new Vector2(1500f, 90f), string.Empty, 30, new Color(1f, 1f, 1f, 0.95f));
            _warning = UiKit.Label(c, "Error", new Vector2(960f, 640f), new Vector2(1700f, 300f), string.Empty, 28, new Color(1f, 0.35f, 0.3f));
            _takerChip = UiKit.Button(c, "Pateador", new Vector2(960f, HintHeight - TakerChipDrop), new Vector2(TakerChipWidth, TakerChipHeight), string.Empty, 30, UiTheme.AccentDark);
            _takerChip.SetVisible(false);
            _coachBox = UiKit.Panel(c, "DTCuadro", new Vector2(360f, 850f), new Vector2(620f, 64f), new Color(0.059f, 0.063f, 0.086f, 0.82f));
            _coachBox.raycastTarget = false;
            _coachText = UiKit.Label(c, "DTTexto", new Vector2(360f, 850f), new Vector2(590f, 60f), string.Empty, 22, Color.white);
            _coachBox.gameObject.SetActive(false);
            _coachText.gameObject.SetActive(false);
            _shootoutText = UiKit.Label(c, "Penales", new Vector2(960f, ShootoutY), new Vector2(700f, 70f), string.Empty, 42, Color.white);
            Readable(_hint);
            Readable(_banner);
            Readable(_warning);
            Readable(_shootoutText);

            _practiceHud = new PracticeHud(c);
            _precision = new PrecisionMeter(c);
            _plate = new LowerThird(_canvas.transform);
            BuildLineupCard(c);
            _presentation = new TacticalPresentation(c);
            _introLineup = new IntroLineup(c);
            _matchupCard = new MatchupCard(c);
            _championCard = new ChampionCard(c);
            _endingCard = new EndingCard(c);
            _changeCard = new ChangeCard(c);
            _varPanel = new VarPanel(c);
            _controls = new TouchControls(_canvas);
            _debug = new DebugPanel(c);
            _debug.Extra = AppendLoadStatus;

            // Contenedor de la pausa del tamaño del área de diseño (sus botones se ubican en esas coordenadas) con un
            // fondo oscuro más grande que cubre cualquier proporción de pantalla.
            Image pauseRoot = UiKit.Panel(c, "Pausa", UiKit.Reference * 0.5f, UiKit.Reference, Color.clear);
            UiKit.Panel(pauseRoot.transform, "Oscurecer", UiKit.Reference * 0.5f, UiKit.FullScreenSize, new Color(0f, 0f, 0f, 0.7f));
            Image dim = pauseRoot;
            _pausePanel = dim.gameObject;
            // Pausa (diseño «Noche + verde cancha»): acciones a la izquierda, táctica con selectores segmentados a la derecha, charla al centro.
            Text pauseTitle = UiKit.Label(dim.transform, "Titulo", new Vector2(330f, 920f), new Vector2(520f, 120f), Locale.Get("mx.pause"), 80, UiTheme.Text, TextAnchor.MiddleLeft);
            _resume = UiKit.Button(dim.transform, "Reanudar", new Vector2(330f, 770f), new Vector2(520f, 100f), Locale.Get("mx.resume"), 44, UiTheme.Accent);
            _resume.Label.color = UiTheme.OnAccent;
            _pauseCamera = UiKit.Button(dim.transform, "CamaraPausa", new Vector2(330f, 650f), new Vector2(520f, 92f), Locale.Get("mx.camera_open"), 30, UiTheme.Button);
            _pauseCamera.Label.color = UiTheme.AccentStrong;
            _quick = UiKit.Button(dim.transform, "AjustesRapidos", new Vector2(330f, 530f), new Vector2(520f, 92f), Locale.Get("mx.quick_open"), 30, UiTheme.Button);
            _quick.Label.color = UiTheme.AccentStrong;
            // Ajustes rápidos: solo lo que se puede cambiar en vivo (audio, controles, calidad); las reglas, no. La cámara tiene su propio panel.
            Image quick = UiKit.Panel(dim.transform, "PanelAjustes", UiKit.Reference * 0.5f, UiKit.Reference, new Color(0.055f, 0.059f, 0.078f, 0.97f));
            _quickPanel = quick.gameObject;
            UiKit.Label(quick.transform, "Titulo", new Vector2(960f, 1000f), new Vector2(1200f, 70f), Locale.Get("mx.quick_title"), 46, UiTheme.Text);
            UiKit.Label(quick.transform, "Nota", new Vector2(960f, 945f), new Vector2(1500f, 40f),
                Locale.Get("mx.quick_note"), 24, UiTheme.TextDim);
            _quickList = new SettingsList(quick.transform, new Vector2(520f, 870f), new Vector2(820f, 62f), 72f, 11, 880f, 2);
            _quickBack = UiKit.Button(quick.transform, "Volver", new Vector2(1700f, 70f), new Vector2(300f, 80f), Locale.Get("mx.back"), 34, UiTheme.Accent);
            _quickBack.Label.color = UiTheme.OnAccent;
            _quickPanel.SetActive(false);
            _reviewButton = UiKit.Button(dim.transform, "Revision", new Vector2(330f, 410f), new Vector2(520f, 92f), Locale.Get("mx.review"), 30, UiTheme.Button);
            _reviewButton.Label.color = UiTheme.AccentStrong;
            _quit = UiKit.Button(dim.transform, "Salir", new Vector2(330f, 290f), new Vector2(520f, 92f), Locale.Get("mx.quit"), 30, UiTheme.Button);
            _quit.Label.color = UiTheme.Danger;
            _pauseNote = UiKit.Label(dim.transform, "NotaPausa", new Vector2(960f, 110f), new Vector2(1760f, 50f), string.Empty, 30, UiTheme.AccentStrong);
            Vector2 centre = UiKit.Reference * 0.5f;
            Image leave = UiKit.Panel(dim.transform, "PanelSalir", centre, UiKit.Reference, Color.clear);
            _leavePanel = leave.gameObject;
            UiKit.Panel(leave.transform, "Velo", centre, UiKit.FullScreenSize, new Color(0f, 0f, 0f, LeaveVeil));
            UiTheme.Frame(leave.transform, "Caja", centre, new Vector2(1240f, 520f)).color = UiTheme.Card;
            UiKit.Label(leave.transform, "Titulo", centre + new Vector2(0f, 180f), new Vector2(1140f, 60f), Locale.Get("mx.leave.title"), 42, UiTheme.Text).fontStyle = FontStyle.Bold;
            _leaveNote = UiKit.Label(leave.transform, "Nota", centre + new Vector2(0f, 95f), new Vector2(1140f, 90f), string.Empty, 27, UiTheme.Body);
            _leaveSave = UiKit.Button(leave.transform, "Guardar", centre + new Vector2(280f, -30f), new Vector2(520f, 110f), Locale.Get("mx.leave.save"), 36, UiTheme.Accent);
            _leaveSave.Label.color = UiTheme.OnAccent;
            _leaveQuit = UiKit.Button(leave.transform, "Abandonar", centre + new Vector2(-280f, -30f), new Vector2(520f, 110f), Locale.Get("mx.leave.quit"), 32, UiTheme.Button);
            _leaveQuit.Label.color = UiTheme.Danger;
            _leaveStay = UiKit.Button(leave.transform, "Quedarse", centre + new Vector2(0f, -170f), new Vector2(520f, 86f), Locale.Get("resume.go"), 30, UiTheme.Button);
            _leavePanel.SetActive(false);
            Image tacticBack = UiKit.Panel(dim.transform, "FondoTactica", new Vector2(1560f, 560f), new Vector2(700f, 740f), UiTheme.Panel);
            Text tacticTitle = UiKit.Label(dim.transform, "TituloTactica", new Vector2(1560f, 880f), new Vector2(620f, 50f), Locale.Get("mx.tactic"), 34, UiTheme.AccentStrong, TextAnchor.MiddleLeft);
            Text mentalityLabel = UiKit.Label(dim.transform, "EtiquetaMentalidad", new Vector2(1560f, 805f), new Vector2(620f, 36f), Locale.Get("mx.mentality"), 22, UiTheme.TextDim, TextAnchor.MiddleLeft);
            for (int i = 0; i < _mentalityOptions.Length; i++)
            {
                _mentalityOptions[i] = UiKit.Button(dim.transform, "Mentalidad" + i, new Vector2(1560f + (i - 2) * 124f, 745f), new Vector2(122f, 70f), MentalityShort[i], 20, UiTheme.Button);
            }

            Text pressingLabel = UiKit.Label(dim.transform, "EtiquetaPresion", new Vector2(1560f, 665f), new Vector2(620f, 36f), Locale.Get("mx.pressing"), 22, UiTheme.TextDim, TextAnchor.MiddleLeft);
            for (int i = 0; i < _pressingOptions.Length; i++)
            {
                _pressingOptions[i] = UiKit.Button(dim.transform, "Presion" + i, new Vector2(1560f + (i - 1) * 205f, 605f), new Vector2(203f, 70f), TeamCatalog.PressLabels[i], 22, UiTheme.Button);
            }

            _squadButton = UiKit.Button(dim.transform, "Plantel", new Vector2(1560f, 400f), new Vector2(620f, 84f), Locale.Get("mx.squad"), 28, UiTheme.Button);
            _squadButton.Label.color = UiTheme.AccentStrong;
            // Gritos desde el banco: el botón muestra el siguiente grito; tocarlo lo da (y avanza al siguiente).
            _shoutButton = UiKit.Button(dim.transform, "Grito", new Vector2(1560f, 300f), new Vector2(620f, 76f), string.Empty, 24, UiTheme.Button);
            // Charla del entretiempo (solo en el descanso).
            _talkTitle = UiKit.Label(dim.transform, "TituloCharla", new Vector2(900f, 770f), new Vector2(560f, 70f), Locale.Get("mx.halftime_talk"), 34, Color.white);
            for (int i = 0; i < _talkButtons.Length; i++)
            {
                _talkButtons[i] = UiKit.Button(dim.transform, "Charla" + i, new Vector2(900f, 660f - i * 104f), new Vector2(480f, 90f),
                    TalkLabels[i], 30, UiTheme.Button);
            }
            _comparison = new CoachReport.Comparison(dim.transform, true);
            _reportButton = UiKit.Button(dim.transform, "InformeDT", new Vector2(900f, 300f), new Vector2(480f, 92f), Locale.Get("dt.open"), 32, UiTheme.Selected);
            _reportButton.Label.color = UiTheme.PriorityLow;
            _tacticsPanel = new TacticsPanel(dim.transform); // va al final: se dibuja encima del resto de la pausa
            _card = new PlayerCardPanel(parent);
            Text tacticHelp = UiKit.Label(dim.transform, "AyudaTactica", new Vector2(1560f, 505f), new Vector2(620f, 140f),
                Locale.Get("match.tactic_help"), 24, new Color(1f, 1f, 1f, 0.8f));
            // Elementos de la pantalla base de la pausa: se ocultan al abrir un submenú para que nada quede detrás de sus listas.
            // (La guía de controles ya no está aquí: vive en Ajustes → Controles.)
            var pauseBase = new System.Collections.Generic.List<GameObject>
            {
                pauseTitle.gameObject, _resume.Root, _pauseCamera.Root, _quick.Root, _reviewButton.Root, _quit.Root, tacticTitle.gameObject, tacticBack.gameObject, mentalityLabel.gameObject, pressingLabel.gameObject,
                _squadButton.Root, tacticHelp.gameObject, _shoutButton.Root
            };
            foreach (UiButton b in _mentalityOptions) { pauseBase.Add(b.Root); }
            foreach (UiButton b in _pressingOptions) { pauseBase.Add(b.Root); }
            _pauseBase = pauseBase.ToArray();
            _cameraPanel = new CameraPanel(c); // fuera de la pausa: no oscurece la cancha
            _review = new MatchReview(c); // va después de la pausa: se dibuja encima y la reemplaza mientras está abierta
            _pausePanel.SetActive(false);
            _canvas.gameObject.SetActive(false);
            _nameTags = new NameTags(parent);
            _radar = new Radar(parent);
            _playerHud = new PlayerHud(parent);
        }

        /// <summary>Empieza un partido nuevo.</summary>
        /// <param name="home">Equipo del jugador.</param>
        /// <param name="away">Rival.</param>
        /// <param name="homeSquad">Convocatoria del jugador (null = automática).</param>
        /// <param name="awaySquad">Convocatoria del rival (null = automática).</param>
        /// <param name="homeKit">Camiseta del jugador.</param>
        /// <param name="awayKit">Camiseta del rival.</param>
        /// <param name="difficulty">Índice de dificultad.</param>
        /// <param name="halfMinutes">Duración de cada parte en minutos reales.</param>
        /// <param name="benchmark">Partido IA contra IA con semilla fija para medir el rendimiento.</param>
        /// <param name="indoor">3 contra 3 en cancha cerrada (potrero sin arqueros: los tres mejores de campo).</param>
        /// <returns>Verdadero si el partido arrancó; si no, el motivo queda en <see cref="LastError"/>.</returns>
        public bool Begin(TeamDefinition home, TeamDefinition away, SquadSelection homeSquad, SquadSelection awaySquad,
            KitColors homeKit, KitColors awayKit, int difficulty, int halfMinutes, bool benchmark, bool indoor = false)
        {
            try
            {
                TitleWith = null;
                if (indoor)
                {
                    // Por seguridad: en la cancha cerrada solo valen alineaciones de tres.
                    if (homeSquad == null || homeSquad.Formation.Slots.Length != Formations.Indoor3.Slots.Length)
                    {
                        homeSquad = SquadSelection.Auto(home, Formations.Indoor3, 0);
                    }

                    if (awaySquad == null || awaySquad.Formation.Slots.Length != Formations.Indoor3.Slots.Length)
                    {
                        awaySquad = SquadSelection.Auto(away, Formations.Indoor3, 0);
                    }
                }

                _spectator = false;
                _knockout = false;
                AggregateLead = 0;
                BeginUnsafe(home, away, homeSquad, awaySquad, homeKit, awayKit, difficulty, halfMinutes, benchmark, indoor,
                    bookmark: benchmark ? null : new MatchBookmark { Mode = indoor ? BookmarkMode.Indoor : BookmarkMode.Friendly });
                LastError = null;
                return true;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                LastError = e.GetType().Name + ": " + e.Message;
                End();
                _engine = null;
                return false;
            }
        }

        private PracticeDrill? _drill; // ejercicio en curso; null = partido
        private PracticeOptions _practiceOptions;
        private readonly PracticeHud _practiceHud;
        private readonly PrecisionMeter _precision;

        /// <summary>Resultado del último ejercicio terminado, o null. Se entrega una sola vez.</summary>
        public string TakePracticeResult()
        {
            string result = _practiceHud.Result;
            _practiceHud.Reset();
            return result;
        }

        /// <summary>Lo que se juega es un entrenamiento, no un partido.</summary>
        public bool IsPractice => _drill.HasValue;

        /// <summary>Empieza un ejercicio del modo Entrenamiento en la cancha cerrada.</summary>
        /// <param name="team">Equipo de la persona.</param>
        /// <param name="rival">Equipo que pone el arquero y la barrera.</param>
        /// <param name="kit">Camiseta propia.</param>
        /// <param name="rivalKit">Camiseta rival.</param>
        /// <param name="difficulty">Índice de dificultad.</param>
        /// <param name="drill">Ejercicio.</param>
        /// <param name="options">Pateador, lugar y desafío.</param>
        /// <returns>Verdadero si arrancó; si no, el motivo queda en <see cref="LastError"/>.</returns>
        public bool BeginPractice(TeamDefinition team, TeamDefinition rival, KitColors kit, KitColors rivalKit, int difficulty, PracticeDrill drill, PracticeOptions options)
        {
            try
            {
                TitleWith = null;
                _spectator = false;
                _knockout = false;
                _practiceOptions = options;
                BeginUnsafe(team, rival, SquadSelection.Auto(team, drill == PracticeDrill.SavePenalties ? Formations.IndoorKeeper : Formations.Indoor3, 0), SquadSelection.Auto(rival, Formations.IndoorKeeper, 0),
                    kit, rivalKit, difficulty, 0, false, true, drill: drill);
                LastError = null;
                return true;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                LastError = e.GetType().Name + ": " + e.Message;
                End();
                _engine = null;
                return false;
            }
        }

        /// <summary>Motivo por el que no arrancó el último partido, o null.</summary>
        public string LastError { get; private set; }

        /// <summary>
        /// Empieza un partido del modo carrera con los equipos que armó el núcleo (forma, moral y físico ya aplicados). El
        /// usuario es el lado 0.
        /// </summary>
        /// <param name="userTeam">Club del usuario (nombre y camisetas).</param>
        /// <param name="rivalTeam">Rival.</param>
        /// <param name="user">Equipo del usuario para el motor.</param>
        /// <param name="rival">Equipo rival para el motor.</param>
        /// <param name="userKit">Camiseta del usuario.</param>
        /// <param name="rivalKit">Camiseta del rival.</param>
        /// <param name="difficulty">Índice de dificultad.</param>
        /// <param name="halfMinutes">Minutos reales por parte.</param>
        /// <param name="stadium">Público, tribunas y obras del estadio del partido.</param>
        /// <returns>Verdadero si arrancó; si no, el motivo queda en <see cref="LastError"/>.</returns>
        /// <param name="userIsHome">El usuario juega de local; si es visitante, el estadio, la tribuna, el marcador y la hinchada son los del rival.</param>
        /// <param name="spectate">La IA juega por los dos y la persona mira.</param>
        /// <param name="knockout">Eliminatoria.</param>
        /// <param name="bookmark">A qué partido de la carrera corresponde, para poder retomarlo.</param>
        /// <param name="speedFactor">Velocidad del juego en la carrera; null = la de los ajustes generales.</param>
        public bool BeginCareer(TeamDefinition userTeam, TeamDefinition rivalTeam, MatchTeamSetup user, MatchTeamSetup rival,
            KitColors userKit, KitColors rivalKit, int difficulty, int halfMinutes, StadiumLook stadium, bool userIsHome = true, bool spectate = false, bool knockout = false,
            MatchBookmark bookmark = null, float? speedFactor = null)
        {
            try
            {
                _spectator = spectate;
                _knockout = knockout;
                _careerUserIsHome = userIsHome;
                BeginUnsafe(userTeam, rivalTeam, null, null, userKit, rivalKit, difficulty, halfMinutes, false, false, user, rival, stadium, !userIsHome, null, bookmark, speedFactor);
                LastError = null;
                return true;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                LastError = e.GetType().Name + ": " + e.Message;
                End();
                _engine = null;
                return false;
            }
        }

        /// <summary>
        /// Abre un partido de vista táctica (la IA juega por los dos equipos) con un estadio dado, para revisar cómo se ven el estadio, el público y los jugadores desde la
        /// galería de calidad.
        /// </summary>
        /// <param name="home">Local.</param>
        /// <param name="away">Visitante.</param>
        /// <param name="homeSquad">Alineación local.</param>
        /// <param name="awaySquad">Alineación visitante.</param>
        /// <param name="homeKit">Camiseta local.</param>
        /// <param name="awayKit">Camiseta visitante.</param>
        /// <param name="difficulty">Dificultad.</param>
        /// <param name="halfMinutes">Minutos reales por parte.</param>
        /// <param name="stadium">Estadio a revisar.</param>
        /// <returns>Verdadero si arrancó; si no, el motivo queda en <see cref="LastError"/>.</returns>
        public bool BeginGallery(TeamDefinition home, TeamDefinition away, SquadSelection homeSquad, SquadSelection awaySquad,
            KitColors homeKit, KitColors awayKit, int difficulty, int halfMinutes, StadiumLook stadium)
        {
            try
            {
                TitleWith = null;
                _spectator = true;
                _knockout = false;
                BeginUnsafe(home, away, homeSquad, awaySquad, homeKit, awayKit, difficulty, halfMinutes, false, false, null, null, stadium, false);
                LastError = null;
                return true;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                LastError = e.GetType().Name + ": " + e.Message;
                End();
                _engine = null;
                return false;
            }
        }

        /// <summary>Informe completo del partido que terminó (para el modo carrera); null si no hay partido.</summary>
        public MatchReport BuildReport() => _engine?.BuildReport();

        /// <summary>El partido es la prueba de rendimiento.</summary>
        public bool IsBenchmark => _benchmark;

        /// <summary>Medidas de la cancha del partido (null si no hay partido).</summary>
        public PitchConfig PitchSize => _engine?.Config.Pitch;

        private void BeginUnsafe(TeamDefinition homeTeam, TeamDefinition awayTeam, SquadSelection homeSquad, SquadSelection awaySquad,
            KitColors homeKit, KitColors awayKit, int difficulty, int halfMinutes, bool benchmark, bool indoor,
            MatchTeamSetup prebuiltHome = null, MatchTeamSetup prebuiltAway = null, StadiumLook? stadium = null, bool hostIsSecondTeam = false, PracticeDrill? drill = null,
            MatchBookmark bookmark = null, float? speedFactor = null)
        {
            _drill = drill;
            bool resuming = bookmark != null && bookmark.Teams[0] != null; // uno recién empezado todavía no los tiene (los anota Describe)
            LeftPending = false;
            _controls.IgnoreHeldButtons(); // el ✕ con el que se tocó JUGAR no salta la presentación ni saca del medio al soltarlo
            _hostIsSecondTeam = hostIsSecondTeam;
            _homeTeam = homeTeam;
            _awayTeam = awayTeam;
            homeKit = ChestCrests.Wear(homeKit, homeTeam);
            awayKit = ChestCrests.Wear(awayKit, awayTeam);
            _benchmark = benchmark;
            if (benchmark)
            {
                _spectator = false;
            }

            AllocProbe.Enabled = benchmark;
            AllocProbe.Reset();
            Finished = false;
            QuitRequested = false;
            _paused = false;
            _pausePanel.SetActive(false);
            _banner.enabled = true;
            _canvas.gameObject.SetActive(true);

            MatchConfig config = BalanceConfig.Create(indoor);
            if (IsPractice)
            {
                config.ApplyPractice();
            }

            // Los minutos elegidos son lo que dura cada tiempo; el juego va siempre a la misma velocidad (D-355). Antes la parte duraba siempre lo mismo y se la
            // reproducía más rápido o más lento, así que con menos minutos se jugaba acelerado. El cansancio y el reloj ya se miden en minutos de partido.
            if (benchmark)
            {
                config.Rules.HalfDuration = BenchmarkHalfSeconds;
                _speed = 1f;
            }
            else if (IsPractice)
            {
                _speed = _settings.SpeedFactor; // sin reloj que comprimir: la velocidad natural
            }
            else
            {
                config.Rules.HalfDuration = resuming ? bookmark.HalfSeconds : halfMinutes * SecondsPerMinute;
                _speed = speedFactor ?? _settings.SpeedFactor;
            }

            ulong seed = benchmark ? BenchmarkSeed : resuming ? bookmark.Seed : (ulong)DateTime.Now.Ticks;
            var rng = new SeededRandom(seed);
            IRandom teams = rng.Fork("teams");
            MatchTeamSetup home = prebuiltHome ?? TeamBuilder.Build(homeTeam, config, teams.Fork("home"), homeSquad);
            MatchTeamSetup away = prebuiltAway ?? TeamBuilder.Build(awayTeam, config, teams.Fork("away"), awaySquad);
            StadiumLook look = stadium ?? StadiumLook.Full;
            if (!benchmark && !indoor)
            {
                look.Belong(hostIsSecondTeam ? awayTeam : homeTeam);
                look.Derby = TeamCatalog.IsClassic(homeTeam.Name, awayTeam.Name);
            }

            _stadiumName = look.Name;
            if (!stadium.HasValue && !benchmark)
            {
                look.Weather = PickWeather(rng.Fork("weather")); // los amistosos usan el clima elegido (o al azar); la carrera, el del pronóstico
            }

            bool official = !benchmark && !drill.HasValue && !indoor;
            if (official && look.Conditions == null)
            {
                look.Conditions = new MatchConditions { Var = true }; // amistoso: un árbitro al azar y con VAR
                IRandom whistle = rng.Fork("referee");
                config.Referees.Appoint(look.Conditions, config.Referees.Pick(whistle, null));
            }

            MatchConditions conditions = official ? look.Conditions : new MatchConditions();
            conditions.Var &= resuming || _settings.Var;
            _refereeLine = string.IsNullOrEmpty(conditions.Referee) ? string.Empty
                : CareerText.Format("mx.referee", conditions.Referee.ToUpperInvariant(), Locale.Get("referee.style." + (int)conditions.Style));
            config.ApplyConditions(conditions); // césped gastado y altura
            config.ApplyWeather(look.Weather); // cancha mojada: patina la pelota, se escapa al arquero, se resbala y cansa más
            _rainy = look.Weather == MatchWeather.Rain;
            if (!benchmark && !IsPractice && prebuiltHome == null && prebuiltAway == null)
            {
                (hostIsSecondTeam ? away : home).HomeSupport = look.Attendance; // en la carrera, la localía ya viene calculada
            }

            MatchEngine Create(ulong engineSeed)
            {
                var engine = new MatchEngine(config, new SeededRandom(engineSeed).Fork("engine"), home, away, difficulty, difficulty)
                {
                    ExtraTimeAllowed = _knockout && !benchmark && (bookmark == null || (!bookmark.DirectPenalties && !Football.Core.Career.CareerSession.IsPreSeason(bookmark.FixtureId))), // los torneos de verano van directo a los penales
                    AggregateLead = AggregateLead,
                    Conditions = conditions,
                    ManualHalfTime = !benchmark // en el descanso el partido espera a que salgas del menú (el benchmark sigue solo)
                };
                engine.SetHuman(0, !benchmark && !_spectator);
                if (!benchmark && !drill.HasValue)
                {
                    engine.Toss(); // quién saca y hacia qué arco ataca cada uno: con la misma semilla, siempre igual (un partido retomado no lo vuelve a sortear)
                }

                return engine;
            }

            _identityShown = resuming;
            _rainShown = resuming;
            bool sameInstant = true;
            if (resuming)
            {
                _tape = bookmark.Resume(Create, out _engine, out sameInstant) ?? throw new InvalidOperationException("El partido guardado está dañado.");
            }
            else
            {
                _engine = Create(seed);
            }

            if (IsPractice)
            {
                _engine.BeginPractice(drill.Value, _practiceOptions);
            }

            _unsaved = 0f;
            _endSaved = false;
            _bookmark = bookmark;
            if (resuming)
            {
                if (_engine.Phase == MatchPhase.GoalPause)
                {
                    _tape.SkipCelebration(); // el festejo ya se vio: se saca del medio
                }
            }
            else
            {
                _tape = new MatchTape(_engine, bookmark != null);
                Describe(bookmark, seed, home, away, homeKit, awayKit, difficulty, halfMinutes, look, hostIsSecondTeam);
            }

            _tape.SetPace(_speed); // los seis segundos del arquero son de reloj, con cualquier duración y velocidad
            _view?.Destroy();
            var numbers = new int[home.Players.Length + away.Players.Length];
            var names = new string[numbers.Length];
            for (int n = 0; n < numbers.Length; n++)
            {
                numbers[n] = _engine.Players[n].Number; // los que están en la cancha: en un partido retomado puede haber cambios hechos
                names[n] = _engine.Players[n].Name;
            }

            ResetChanges();

            _view = new MatchView(_engine.Pitch, homeKit, awayKit, _engine.PlayersPerTeam, _engine.Config.TickRate, look, numbers, hostIsSecondTeam, HostKits(hostIsSecondTeam ? awayTeam : homeTeam), names, ShortName(hostIsSecondTeam ? awayTeam : homeTeam),
                _engine.Teams[0].HasKeeper, _engine.Teams[1].HasKeeper, (hostIsSecondTeam ? awayTeam : homeTeam)?.Name, _engine.Config.RefereeRun,
                ShortName(hostIsSecondTeam ? homeTeam : awayTeam), TeamCatalog.IsEuropean(hostIsSecondTeam ? awayTeam : homeTeam));
            _view.ButtonsOnLeft = _settings.LeftHanded;
            _view.SetPenaltyGoal(_engine.Config);
            _view.SetPartyTimes(_engine.Config.Celebration);
            _controls.PickGoal = _view.PickGoal;
            _nameTags.Setup(_engine);
            _cards.Clear();
            _cardShown = false;
            _nameTags.Hide(); // durante la presentación y las repeticiones no hay nombres flotando; reaparecen al jugar
            _radar.Setup(_engine, _engine.PlayersPerTeam == RadarTeamSize); // en 3 contra 3 no hace falta
            _radar.Hide(); // vuelve al jugar: la presentación va limpia
            _playerHud.SetVisible(!benchmark && !_spectator);
            _previous.CopyFrom(_engine);
            _current.CopyFrom(_engine);
            _accumulator = 0f;
            _foulText = null;
            _advantageFoulUntil = 0f;
            _eventsSeen = _engine.Events.Count; // en un partido retomado, lo que ya pasó no se anuncia de nuevo
            _errorsShown = 0;
            _stalledSeconds = 0f;
            _lastTick = -1;
            _historyHead = _historyCount = 0;
            _cutsShown = 0;
            _cutFade = 0f;
            _cutShade.gameObject.SetActive(false);
            _replaying = false;
            _celebrationTimer = 0f;
            _varShown = _varSaid = false;
            _varPanel.Hide();
            _homeKit = homeKit;
            _awayKit = awayKit;
            _plate.Hide();
            _matchupCard.Hide();
            _introLineup.Hide();
            _weatherTint.color = look.Weather == MatchWeather.Rain ? RainTint : look.Weather == MatchWeather.Cloudy ? CloudyTint : look.Weather == MatchWeather.Night ? NightTint : Color.clear;
            _homeSetup = home;
            _awaySetup = away;
            bool presentation = !benchmark && !resuming && _engine.PlayersPerTeam == FullTeam;
            _introTimer = benchmark || presentation || resuming ? 0f : IntroSeconds;
            if (presentation)
            {
                // 11 contra 11: presentación táctica de TV (local y visitante) y después la bajada de cámara.
                _presentation.Begin(_engine, _view, home, away, homeTeam, awayTeam, homeKit, awayKit, hostIsSecondTeam);
            }
            else if (IsPractice)
            {
                _introTimer = 0f; // se empieza a practicar enseguida
            }
            else if (!benchmark && !resuming)
            {
                FillLineupCard();
                _view.PlayIntro(IntroSeconds);
            }

            _lineupCard.SetActive(!benchmark && !presentation && !IsPractice && !resuming);
            _lastBallSpeed = 0f;
            AudioListener.pause = false;
            _audio.StartCrowd(CrowdOf(hostIsSecondTeam ? awayTeam : homeTeam)); // la tribuna es del dueño de casa: La 12 solo si es Boca, y cada continente con lo suyo
            _bannerTimer = 0f;
            _goalBrush.gameObject.SetActive(false);
            _shootoutShownKicks = -1; // la tanda del partido anterior no se queda en pantalla
            _shootoutText.text = string.Empty;
            _coachTimer = 0f;
            _coachBox.gameObject.SetActive(false);
            _coachText.gameObject.SetActive(false);
            _endTimer = 0f;
            _walkOffStarted = false;
            _view.EndInterval();
            _view.EndWalkOff();
            ShowTie(default);
            _report?.Hide();
            _shownHome = _shownAway = _shownSecond = -1;
            _shownAdded = -1;
            _rivalPlan = 0;
            _banner.text = string.Empty;
            // El marcador pone primero al dueño de casa: con el usuario de visitante (modo carrera) el rival va a la izquierda.
            _homeName.text = ShortName(hostIsSecondTeam ? awayTeam : homeTeam);
            _awayName.text = ShortName(hostIsSecondTeam ? homeTeam : awayTeam);
            if (IsPractice)
            {
                _homeName.text = Locale.Get(drill == PracticeDrill.SavePenalties ? "practice.saves.count" : drill == PracticeDrill.WallPass ? "practice.wall.count" : "practice.goals"); // el marcador cuenta goles e intentos
                _awayName.text = Locale.Get("practice.attempts");
                _clock.text = string.Empty;
            }

            _homeCrest.Set(hostIsSecondTeam ? awayTeam : homeTeam);
            _awayCrest.Set(hostIsSecondTeam ? homeTeam : awayTeam);
            _warning.text = _view.BuildErrors.Length > 0
                ? "Algo no se pudo dibujar (manda una captura de esto):\n" + _view.BuildErrors
                : string.Empty;
            _practiceHud.Reset();
            _precision.Hide();
            // Sin texto permanente durante el juego: la guía de controles está en la pausa.
            _hintTimer = 0f;
            _hint.rectTransform.anchoredPosition = new Vector2(_hint.rectTransform.anchoredPosition.x, HintHeight);
            _hint.text = string.Empty;
            _benchmarkShown = -1;
            _hint.gameObject.SetActive(true);

            _settings.Steady = false;
            ApplyLiveSettings();
            ApplyControlsVisibility(); // con la presentación en marcha: sin marcador ni botones encima
            _side.Reset(true);
            _controls.SetContext(new PadContext { HasBall = true, OwnHalf = true, HasKeeper = true });
            _shownHasBall = true;
            _debug.SetVisible(_settings.ShowDebug || benchmark);
            _debug.Reset();
            StartLoadControl();
            _benchmarkStart = Time.realtimeSinceStartup;
            _frameCounter = 0;
            Application.targetFrameRate = _settings.TargetFps;
            RefreshPauseLabels();
            UpdateHud(); // el marcador y el reloj parten de 0 - 0 y 00:00: durante la presentación no se actualizan y se veía el resultado del partido anterior
            if (resuming && !_engine.IsFinished)
            {
                _view.Render(_previous, _current, 1f, -1, -1, 0f);
                SetPaused(true); // se sigue cuando la persona esté lista
                if (!sameInstant)
                {
                    _pauseNote.text = Locale.Get("resume.updated"); // el juego cambió desde que se guardó: mismo minuto y resultado, con la pelota parada
                }
            }
        }

        // Anota en el partido a medias todo lo que hace falta para armarlo otra vez igual.
        private void Describe(MatchBookmark bookmark, ulong seed, MatchTeamSetup home, MatchTeamSetup away, KitColors homeKit, KitColors awayKit, int difficulty, int halfMinutes,
            StadiumLook look, bool hostIsSecondTeam)
        {
            if (bookmark == null)
            {
                return;
            }

            bookmark.Seed = seed;
            bookmark.Spectate = _spectator;
            bookmark.Knockout = _knockout;
            bookmark.UserIsHome = !hostIsSecondTeam;
            bookmark.AggregateLead = AggregateLead;
            bookmark.ShootoutOrder = ShootoutOrder;
            bookmark.Difficulty = difficulty;
            bookmark.HalfMinutes = halfMinutes;
            bookmark.HalfSeconds = halfMinutes * SecondsPerMinute;
            bookmark.Weather = look.Weather;
            bookmark.Conditions = look.Conditions ?? new MatchConditions();
            bookmark.Attendance = look.Attendance;
            bookmark.Stadium = look.Name;
            bookmark.Tiers = look.Tiers;
            bookmark.StandsWork = look.StandsWork;
            bookmark.Capacity = look.Capacity;
            bookmark.Built = look.Built ?? new Football.Core.Data.StandBuild();
            bookmark.WorkSides = look.WorkSides;
            bookmark.Paint = look.Paint ?? new Football.Core.Data.StandPaint();
            bookmark.Teams[0] = home;
            bookmark.Teams[1] = away;
            bookmark.Clubs[0] = _homeTeam.Name;
            bookmark.Clubs[1] = _awayTeam.Name;
            bookmark.Kits[0] = MatchResume.Describe(homeKit);
            bookmark.Kits[1] = MatchResume.Describe(awayKit);
        }

        /// <summary>Resumen de lo ocurrido, para la pantalla final.</summary>
        public string BuildSummary()
        {
            if (_engine == null)
            {
                return string.Empty;
            }

            TeamStats a = _engine.Teams[0].Stats, b = _engine.Teams[1].Stats;
            float possession = a.PossessionTicks + b.PossessionTicks > 0 ? 100f * a.PossessionTicks / (a.PossessionTicks + b.PossessionTicks) : 50f;
            var sb = new StringBuilder();
            if (_benchmark)
            {
                return BuildBenchmarkReport(sb); // sin las estadísticas del partido: que las medidas entren en una captura
            }

            sb.AppendFormat(Locale.Get("stat.shots"), a.Shots, b.Shots).Append('\n');
            sb.AppendFormat(Locale.Get("stat.possession"), possession, 100f - possession).Append('\n');
            sb.AppendFormat(Locale.Get("stat.passes"), a.PassesCompleted, a.Passes, b.PassesCompleted, b.Passes).Append('\n');
            sb.AppendFormat(Locale.Get("stat.fouls"), a.Fouls, b.Fouls).Append('\n');
            sb.AppendFormat(Locale.Get("stat.corners"), a.Corners, b.Corners).Append('\n');
            sb.AppendFormat(Locale.Get("stat.offsides"), a.Offsides, b.Offsides).Append('\n');
            sb.AppendFormat(Locale.Get("stat.cards"), a.Yellows, a.Reds, b.Yellows, b.Reds);
            return sb.ToString();
        }

        private string BuildBenchmarkReport(StringBuilder sb)
        {
            sb.Append("PRUEBA DE RENDIMIENTO (IA contra IA, semilla fija)\n");
            sb.Append("FPS medios: ").Append(AverageFps().ToString("F1")).Append('\n');
            sb.Append("Fotograma medio / p99: ").Append(_debug.AverageFrameMs.ToString("F1")).Append(" / ").Append(_debug.P99FrameMs.ToString("F1")).Append(" ms\n");
            _debug.AppendWork(sb);
            sb.Append("Recolecciones de basura (gen0): ").Append(_debug.GcCollections).Append('\n');
            sb.Append("Asignaciones: ").Append(_debug.AllocKbPerSecond.ToString("F1")).Append(" KB/s (objetivo: 0)\n");
            AppendLoadStatus(sb);
            sb.Append(AllocProbe.Report());
            sb.Append("Ajustes: calidad ").Append(GameSettings.QualityLabels[_settings.Quality]).Append(", resolución ")
                .Append(GameSettings.ResolutionLabels[_settings.Resolution]).Append(", límite ").Append(_settings.TargetFps).Append(" FPS")
                .Append(!_settings.AutoFps ? "\n" : _governor.FellBack ? " (automático: no sostuvo 60)\n" : " (automático)\n");
            sb.Append("Dispositivo: ").Append(SystemInfo.deviceModel).Append(", ").Append(SystemInfo.systemMemorySize).Append(" MB RAM, ")
                .Append(SystemInfo.graphicsDeviceName);
            SaveBenchmarkReport(sb.ToString());
            return sb.ToString();
        }

        /// <summary>Texto del marcador final, como "Tu Equipo 2 - 1 Rival".</summary>
        public string BuildResultLine()
        {
            return _homeTeam.Name + "  " + _engine.Teams[0].Stats.Goals + " - " + _engine.Teams[1].Stats.Goals + "  " + _awayTeam.Name;
        }

        private float AverageFps()
        {
            float seconds = Time.realtimeSinceStartup - _benchmarkStart;
            return seconds > 0f ? _frameCounter / seconds : 0f;
        }

        /// <summary>No hay escena de partido creada (se puede mostrar el fondo vivo de los menús).</summary>
        public bool IsIdle => _view == null;

        /// <summary>Oculta la interfaz y libera la escena del partido.</summary>
        public void End()
        {
            if (_settings.AutoFps && _settings.FastMisses > 0 && _settings.TargetFps == GameSettings.FastFps && _governor.Clock > FastProofSeconds)
            {
                _settings.FastMisses = 0; // sostuvo 60: lo de la otra vez fue pasajero
                _settings.Save();
            }

            _settings.Steady = false;
            _canvas.gameObject.SetActive(false);
            _nameTags.Hide();
            _radar.Hide();
            _audio.StopCrowd();
            AudioListener.pause = false;
            _replaying = false;
            _view?.SetReplayAngle(-1, 0f);
            _celebrationTimer = 0f;
            _introTimer = 0f;
            _presentation.Stop();
            _card.Hide();
            _plate.Hide();
            _introLineup.Hide();
            _matchupCard.Hide();
            _championCard.Hide();
            _endingCard.Hide();
            _changeCard.Hide();
            _varPanel.Hide();
            _lineupCard.SetActive(false);
            _playerHud.SetVisible(false);
            _view?.Destroy();
            _view = null;
        }

        /// <summary>Avanza un fotograma.</summary>
        public void Update(float deltaTime)
        {
            if (_engine == null)
            {
                return;
            }

            // Si algo falla durante el partido, en lugar de quedarse congelado sin explicación se muestra el error en
            // pantalla (para poder mandar una captura) y se sigue intentando en el siguiente fotograma.
            try
            {
                UpdateUnsafe(deltaTime);
                WatchProgress(deltaTime);
            }
            catch (Exception e)
            {
                if (_errorsShown == 0)
                {
                    Debug.LogException(e);
                }

                _errorsShown++;
                _warning.text = "ERROR EN EL PARTIDO (manda una captura de esto)\n" + e.GetType().Name + ": " + e.Message + "\n"
                                + FirstStackLines(e.StackTrace, StackLinesShown) + "\nMinuto " + _engine.Minute.ToString("F1")
                                + " · fase " + _engine.Phase + " · veces " + _errorsShown;
            }
        }

        /// <summary>
        /// Avisa si el motor deja de avanzar en juego activo (el partido "se tildó"). Solo cuenta cuando el motor debería
        /// avanzar: en juego, sin pausa, sin presentación, repetición ni festejo, y fuera de saques y goles. En cuanto los
        /// pasos vuelven, el aviso desaparece; nunca se muestra durante la pausa.
        /// </summary>
        private void WatchProgress(float deltaTime)
        {
            bool advanced = _engine.TickCount != _lastTick;
            _lastTick = _engine.TickCount;
            bool activePlay = !_paused && !_engine.IsFinished && _introTimer <= 0f && !_presentation.Running && !_replaying && _celebrationTimer <= 0f
                              && _engine.Phase == MatchPhase.Playing;
            if (advanced || !activePlay)
            {
                _stalledSeconds = 0f;
                if (_stallShown)
                {
                    // El aviso se retira apenas deja de cumplirse la condición (el motor avanzó o el juego pasó a un gol, saque o pausa);
                    // antes se quedaba pegado en pantalla durante partidos que seguían perfectamente.
                    _stallShown = false;
                    if (_warning.text.StartsWith("EL PARTIDO DEJÓ", StringComparison.Ordinal))
                    {
                        _warning.text = string.Empty;
                    }
                }

                return;
            }

            _stalledSeconds += deltaTime;
            if (_stalledSeconds >= StallSeconds && !_stallShown)
            {
                _stallShown = true;
                _warning.text = "EL PARTIDO DEJÓ DE AVANZAR (manda una captura de esto)\nMinuto " + _engine.Minute.ToString("F1")
                                + " · fase " + _engine.Phase + " · saque " + _engine.CurrentRestart.Kind
                                + " · paso de tiempo " + deltaTime.ToString("F3") + " s · acumulado " + _accumulator.ToString("F3");
            }
        }

        private static string FirstStackLines(string stack, int count)
        {
            if (string.IsNullOrEmpty(stack))
            {
                return string.Empty;
            }

            string[] lines = stack.Split('\n');
            return string.Join("\n", lines, 0, Math.Min(count, lines.Length));
        }

        private void UpdateUnsafe(float deltaTime)
        {
            AllocProbe.Begin(deltaTime);
            PlaceScoreboard();
            UpdateCameraButton();
            UpdateShoutCross();

            if (_engine.Owner != null)
            {
                _pointers.PadAttacking = _engine.Owner.Team == 0; // con la pelota rige el perfil de ataque del mando; si la tiene el rival, el de defensa (suelta: se mantiene)
            }

            MatchInput input = _controls.Read(_pointers, Time.realtimeSinceStartup);
            if (!_paused && _view.IntervalRunning)
            {
                PlayInterval(deltaTime, input);
                return;
            }
            UpdateTakerChip(input.Switch);
            int order = _pointers.Keyboard.ShoutSlot > 0 ? _pointers.Keyboard.ShoutSlot : _controls.OrderSlot;
            if (order > 0 && !IsPractice && !_paused && !_engine.IsFinished)
            {
                GiveLiveShout(order - 1); // orden del DT sin pausar: cruceta del mando, teclas 3 a 6 o botón DT
            }

            AllocProbe.Mark(AllocProbe.Part.Controls);
            if (_controls.PauseDown || _pointers.Keyboard.PauseDown)
            {
                if (_paused && _leavePanel.activeSelf)
                {
                    _leavePanel.SetActive(false);
                }
                else if (_paused && _cameraPanel.Visible)
                {
                    CloseCameraPanel();
                }
                else if (_paused && _review.Active)
                {
                    CloseReview(); // atrás desde la revisión vuelve a la pausa
                }
                else if (_paused && InReport)
                {
                    _report.Hide();
                    SetPauseBaseVisible(true);
                }
                else if (_paused && _tacticsPanel.Visible)
                {
                    _tacticsPanel.Hide(); // atrás dentro de un submenú de la pausa vuelve a la pausa, no reanuda
                    RefreshPauseLabels();
                    SetPauseBaseVisible(true);
                }
                else if (_paused && _quickPanel.activeSelf)
                {
                    _quickPanel.SetActive(false);
                    SetPauseBaseVisible(true);
                }
                else
                {
                    SetPaused(!_paused);
                }
            }

            if (_paused)
            {
                if (_cameraPanel.Visible)
                {
                    UpdateCameraPanel();
                }
                else if (_review.Active)
                {
                    _review.Update(_pointers, Time.unscaledDeltaTime);
                    if (_review.ExitRequested)
                    {
                        CloseReview();
                    }
                }
                else
                {
                    HandlePauseInput();
                }

                return;
            }

            _frameCounter++;
            _plate.Update(deltaTime);
            if (_presentation.Running)
            {
                // Presentación táctica: el partido espera; SALTAR (o PASE) la termina y sigue la bajada de cámara.
                if (input.Pass || !_presentation.Update(deltaTime, FirstTap()))
                {
                    _presentation.Stop();
                    ApplyControlsVisibility();
                    if (_settings.TeamIntro && !_benchmark)
                    {
                        // La entrada de los equipos: la manga, el recibimiento, las formaciones, el sorteo y la arenga (un toque la salta).
                        _view.BeginTeamIntro(_current, _hostIsSecondTeam, _engine.Teams[0].Formation.Name, _engine.Teams[1].Formation.Name, CaptainOf(_homeSetup), CaptainOf(_awaySetup),
                            SceneRotation.Next(SceneRotation.Entrance, EntranceScript.Variants), HasBocaWelcome());
                        ApplyControlsVisibility();
                        _hint.text = Locale.Get("intro.skip");
                        _hintTimer = ViewTuning.Current.Entrance.HintSeconds;
                        _entranceShot = null;
                        _tossShown = false;
                        _entranceLine = -1;
                    }
                    else
                    {
                        _introTimer = AfterPresentationSeconds;
                        _view.PlayIntro(AfterPresentationSeconds);
                    }
                }

                IntroAmbience(deltaTime);
                _view.Render(_previous, _current, 1f, -1, -1, deltaTime);
                return;
            }

            if (!_view.TeamIntroRunning)
            {
                // Pase lo que pase con la presentación (saltada, cortada, un gol enseguida), sus carteles nunca quedan de fondo.
                if (_introLineup.Visible)
                {
                    _introLineup.Hide();
                }

                if (_matchupCard.Visible)
                {
                    _matchupCard.Hide();
                }

                if (_introTimer <= 0f && _lineupCard.activeSelf)
                {
                    _lineupCard.SetActive(false);
                }
            }

            if (_view.TeamIntroRunning)
            {
                if (TappedThisFrame() || input.Pass || input.Shoot || _view.TeamIntroDone)
                {
                    _view.EndTeamIntro();
                    ApplyControlsVisibility();
                    _audio.Muffle = 1f;
                    _hint.text = string.Empty;
                    _hintTimer = 0f;
                    _plate.Hide();
                    _introTimer = 0f;
                    _lineupCard.SetActive(false);
                    _introLineup.Hide();
                    _matchupCard.Hide();
                    _championCard.Hide();
                }
                else
                {
                    if (_view.IntroPresenting)
                    {
                        // Presentación por líneas (arquero, defensores, mediocampistas, delanteros): las alineaciones reemplazan a la placa mientras los jugadores están en cámara.
                        _plate.Hide();
                        _matchupCard.Hide();
                        int t = _view.IntroGroupTeam;
                        _introLineup.Show(_view, t, _view.IntroGroupFirst, _view.IntroGroupLength, t == 0 ? _homeSetup : _awaySetup, t == 0 ? _homeTeam : _awayTeam,
                            t == 0 ? _homeKit : _awayKit, _engine.Teams[t].Formation.Name);
                    }
                    else if (_view.IntroWalkOut)
                    {
                        _introLineup.Hide();
                        _plate.Hide();
                        _matchupCard.Show(_hostIsSecondTeam ? _awayTeam : _homeTeam, _hostIsSecondTeam ? _homeTeam : _awayTeam,
                            (_hostIsSecondTeam ? _awayKit : _homeKit).Shirt, (_hostIsSecondTeam ? _homeKit : _awayKit).Shirt, _stadiumName, _refereeLine);
                    }
                    else
                    {
                        _introLineup.Hide();
                        _matchupCard.Hide();
                    }

                    EntranceSound();
                    _championCard.Update(false, _view.PhotoFlash, deltaTime); // el destello de los fotógrafos
                    UpdateHint(deltaTime, input);
                    IntroAmbience(deltaTime);
                    _view.Render(_previous, _current, 1f, -1, -1, deltaTime);
                    return;
                }
            }

            if (_introTimer > 0f)
            {
                // Presentación: plano aéreo y alineaciones; el partido espera (toca para saltar).
                _introTimer -= deltaTime;
                if (_introTimer <= 0f || input.Pass || input.Shoot || TappedThisFrame())
                {
                    _introTimer = 0f;
                    _lineupCard.SetActive(false);
                    _view.SkipIntro();
                }

                IntroAmbience(deltaTime);
                _view.Render(_previous, _current, 1f, -1, -1, deltaTime);
                return;
            }

            if (_view.ChampionsRunning)
            {
                PlayChampions(deltaTime, input);
                return;
            }

            if (_view.EndingRunning)
            {
                PlayEnding(deltaTime, input);
                return;
            }

            if (_replaying)
            {
                PlayReplay(deltaTime, input);
                return;
            }

            if (_celebrationTimer > 0f)
            {
                _celebrationTimer -= deltaTime;
                _view.GestureFacing = new Vector3(_engine.CelebrationFacing.X, 0f, _engine.CelebrationFacing.Y);
                _celebrationAge += deltaTime;
                if (_celebrationTimer <= 0f || _celebrationAge > CelebrationTapGrace && TappedThisFrame()) // el toque del remate no se come el festejo
                {
                    _celebrationTimer = 0f;
                    _view.Focus(-1);
                    _view.EndCelebration();
                    _tape.SkipCelebration(); // al volver de la repetición se saca del medio enseguida
                    if (_replayAfterCelebration)
                    {
                        StartReplay();
                    }

                    if (!_replaying && !_engine.ShootoutDecided)
                    {
                        _playerHud.SetVisible(!Automatic);
                        ApplyControlsVisibility();
                    }
                }
            }

            if (_view.ChangeRunning || BeginChange())
            {
                _playerHud.Clear();
                PlayChange(deltaTime, input);
                return;
            }

            int steps = Step(deltaTime, input);
            KeepProgress(deltaTime);
            AllocProbe.Mark(AllocProbe.Part.Engine);
            HandleEvents();
            if (_view.IntervalRunning)
            {
                PlayInterval(deltaTime, input);
                return;
            }
            UpdateVar(deltaTime);
            UpdateCutFade(deltaTime);
            UpdateHud();
            _audio.CrowdWhistling = AsksForTime ? ViewTuning.Current.Ending.HurryLevel : 0f;
            _audio.CrowdApplause = 0f;
            _audio.UpdateCrowd(Mathf.Abs(_engine.Ball.Pos.X) / _engine.Pitch.HalfLength, deltaTime);
            AllocProbe.Mark(AllocProbe.Part.EventsAndHud);

            float alpha = Mathf.Clamp01(_accumulator * _engine.Config.TickRate);
            int controlled = _engine.Teams[0].Controlled != null ? _engine.Teams[0].Controlled.Index : -1;
            int target = -1;
            bool waiting = controlled >= 0 && _engine.OneTwoPartner != null && _engine.OneTwoPartner.Index == controlled; // tiene que devolver una pared
            _view.SetOneTwoRunner(waiting && !Automatic ? _engine.OneTwoRunner.Index : -1, waiting && _engine.OneTwoRunnerFree);
            if (controlled >= 0 && _engine.Owner != null && _engine.Owner.Index == controlled && (waiting || _controls.Stick.sqrMagnitude > 0.01f))
            {
                MatchPlayer preview = _engine.PreviewPassTarget(0, new Vec2(_controls.Stick.x, _controls.Stick.y), false);
                target = preview != null ? preview.Index : -1;
            }

            _controls.KickLine = _view.KickLine;
            if (!Automatic && (!_view.PenaltyView || (_engine.FreeKickToTake(0) && _controls.Passing)) && _engine.TryGetRestartAim(0, out Vec2 aimFrom, out Vec2 aimDir))
            {
                float aimCharge = Mathf.Max(_controls.PassCharge, Mathf.Max(_controls.CrossCharge, _controls.ShootCharge));
                AimCross();
                _view.SetAim(true, aimFrom.X, aimFrom.Y, aimDir.X, aimDir.Y, aimCharge, ZoneOf(aimCharge));
            }
            else
            {
                _controls.AimingCross = _crossSpotShown = false;
                _view.SetCrossSpot(false, 0f, 0f);
                _view.SetAim(false, 0f, 0f, 0f, 0f, 0f);
            }

            PenaltyRole turn = Automatic ? PenaltyRole.None : PenaltyTurn;
            bool freeKick = turn == PenaltyRole.FreeKick && !_controls.Passing;
            _view.SetPenaltyAim((turn == PenaltyRole.Take || turn == PenaltyRole.Save || freeKick) && !_replaying && _celebrationTimer <= 0f, turn == PenaltyRole.Save, _controls.AimSide, _controls.AimHeight, _controls.ShootCharge);
            ShowKickPath(freeKick && !_replaying);
            UpdatePrecision(turn, deltaTime);
            MatchPlayer next = Automatic ? null : _engine.PreviewSwitchTarget(0);
            DefenceState defence = Automatic ? default : _engine.DefenceOf(0);
            if (!Automatic)
            {
                _controls.SetDefence(defence);
            }

            _view.SetSecondMarker(defence.Active ? defence.SecondIndex : -1);
            AllocProbe.Mark(AllocProbe.Part.Previews);
            _view.Render(_previous, _current, alpha, controlled, target, deltaTime, next != null ? next.Index : -1);
            AllocProbe.Mark(AllocProbe.Part.ViewRender);
            MatchPlayer holder = _engine.Owner ?? _engine.LastToucher;
            bool cleanScreen = _celebrationTimer > 0f || _replaying; // festejo o repetición; el fotograma en que empieza la repetición también cuenta
            bool penaltyView = _view.PenaltyView || _view.RefereeScene; // detrás del que patea: ni mapa ni nombres, solo el arco
            if (penaltyView)
            {
                _radar.Hide();
            }
            else if (!cleanScreen)
            {
                _radar.Update(_current, _view, controlled, !Automatic && holder != null && holder.Team == 0);
            }

            AllocProbe.Mark(AllocProbe.Part.Radar);
            if (_view.RefereeScene != _cardShown)
            {
                _cardShown = _view.RefereeScene;
                _banner.text = string.Empty;
                ApplyControlsVisibility();
            }

            if (!Automatic && !cleanScreen && penaltyView != _hudAway)
            {
                _hudAway = penaltyView;
                _playerHud.SetVisible(!penaltyView);
            }

            if (!Automatic && !cleanScreen && !penaltyView && !_paused) // el entretiempo abre la pausa en este mismo fotograma
            {
                float charge = Mathf.Max(_controls.ShootCharge, Mathf.Max(_controls.PassCharge, _controls.CrossCharge));
                float stamina = controlled >= 0 ? _engine.Players[controlled].Stamina : 1f;
                float limit = _controls.ShootCharge > 0f && !_crossSpotShown ? TouchControls.ShotCharge(_engine.Config.Tuning.HumanShotTopPower) : 0f;
                ChargeZone zone = ZoneOf(charge);
                _controls.ChargeTint = PlayerHud.ColorOf(zone, charge);
                _playerHud.Update(_view, controlled, charge, zone, limit, stamina);
            }

            AllocProbe.Mark(AllocProbe.Part.PlayerHud);
            if (cleanScreen || penaltyView)
            {
                _nameTags.Hide();
            }
            else
            {
                _nameTags.Show();
                _nameTags.Update(_view, _settings.Names, controlled, _engine.Owner != null ? _engine.Owner.Index : -1, _engine.Teams[0].Players.Length);
            }

            AllocProbe.Mark(AllocProbe.Part.NameTags);
            UpdateHint(deltaTime, input);
            if (_benchmark)
            {
                ShowBenchmarkProgress();
            }

            if (_debug.Visible)
            {
                _debug.Frame(deltaTime, steps); // la medición solo corre si el panel está a la vista (benchmark o ajuste de depuración)
            }

            if (!_paused && LoadControl && _governor.Frame(deltaTime))
            {
                OnLoadStepChanged();
            }

            AllocProbe.Mark(AllocProbe.Part.Rest);

            if (_engine.IsFinished && !_benchmark && _knockout && _engine.EndedTied && !_engine.ShootoutActive && _celebrationTimer <= 0f)
            {
                // Eliminatoria empatada tras la prórroga: la tanda de penales se juega en la cancha (primero patea el local de la carrera).
                _tape.BeginShootout(ShootoutOrder, _careerUserIsHome ? 0 : 1);
            }

            UpdateShootoutHud();
            if (_engine.IsFinished && _celebrationTimer <= 0f)
            {
                _endTimer += deltaTime;
                if (_benchmark)
                {
                    Finished = _endTimer >= EndDelaySeconds;
                }
                else
                {
                    // Los jugadores se saludan y se van gradualmente al túnel; con un toque se salta y aparece el resumen.
                    if (!_walkOffStarted && _endTimer >= WalkOffDelaySeconds)
                    {
                        _walkOffStarted = true;
                        if (!BeginChampions() && !BeginEnding())
                        {
                            _view.BeginWalkOff(_current);
                        }
                    }

                    if (_walkOffStarted && !_view.Closing && (_view.WalkOffDone ? _endTimer >= WalkOffDelaySeconds + EndDelaySeconds * 0f : TappedThisFrame()))
                    {
                        Finished = true;
                    }
                }
            }
        }

        /// <summary>Si el resultado hizo campeón al usuario, empieza la fiesta en la cancha en lugar de la salida al vestuario.</summary>
        /// <returns>Verdadero si hay título y la cancha se presta.</returns>
        private bool BeginChampions()
        {
            string title = _view.HoldsCeremony ? TitleWith?.Invoke(_engine.Teams[0].Stats.Goals, _engine.Teams[1].Stats.Goals, _engine.ShootoutGoals(0), _engine.ShootoutGoals(1)) : null;
            if (title == null)
            {
                return false;
            }

            _view.SetAim(false, 0f, 0f, 0f, 0f, 0f);
            _view.BeginChampions(_current, 0, CaptainOf(_homeSetup), Locale.Get("champion.word"), title);
            _championCard.Set(_homeTeam, _homeKit, title);
            _cupHeard = false;
            ClearForClosing("champion.skip", ViewTuning.Current.Champion.HintSeconds);
            _hint.rectTransform.anchoredPosition = new Vector2(_hint.rectTransform.anchoredPosition.x, ViewTuning.Current.Champion.HintHeight); // abajo: arriba está el cartel del arco
            _audio.Champions(TitleAtHome);
            return true;
        }

        /// <summary>Saca de la pantalla todo lo del juego para la escena de cierre y muestra cómo saltarla.</summary>
        /// <param name="hint">Clave del texto de ayuda.</param>
        /// <param name="seconds">Cuánto se lee.</param>
        private void ClearForClosing(string hint, float seconds)
        {
            _nameTags.Hide();
            _radar.Hide();
            _playerHud.SetVisible(false);
            _plate.Hide();
            _bannerTimer = 0f;
            _banner.text = _shootoutText.text = string.Empty;
            _goalBrush.gameObject.SetActive(false);
            ApplyControlsVisibility();
            _hint.text = Locale.Get(hint);
            _hintTimer = seconds;
        }

        /// <summary>El local gana por uno en el agregado: la gente chifla pidiendo la hora.</summary>
        private bool AsksForTime
        {
            get
            {
                int host = _hostIsSecondTeam ? 1 : 0;
                return !IsPractice && !_benchmark && _view.HasStands && _engine.Half >= 2 && _engine.InStoppageTime && _engine.Teams[host].Stats.Goals - _engine.Teams[1 - host].Stats.Goals == 1;
            }
        }

        /// <summary>El final del partido según cómo terminó: abrazos, bronca, saludo a la popular… Reemplaza a la salida al vestuario.</summary>
        /// <returns>Verdadero si se va a ver.</returns>
        private bool BeginEnding()
        {
            if (IsPractice || !_view.HoldsEnding)
            {
                return false;
            }

            // La rivalidad de un amistoso o un torneo sale del archivo de equipos; acá solo cambia lo que se ve (en el partido no se la contó).
            RivalryLevel rivalry = _homeSetup.Rivalry, known = TeamCatalog.Database.RivalryBetween(_homeTeam.Name, _awayTeam.Name);
            MatchEnding ending = MatchEnding.Read(_engine, _knockout, known > rivalry ? known : rivalry);
            EndingMood host = ending.MoodOf(_hostIsSecondTeam ? 1 : 0), own = ending.MoodOf(0);
            EndingTuning t = ViewTuning.Current.Ending;
            _view.SetAim(false, 0f, 0f, 0f, 0f, 0f);
            _view.BeginEnding(_current, ending, CaptainOf(_homeSetup), CaptainOf(_awaySetup), SceneRotation.Next(SceneRotation.Ending, EndingScript.Variants));
            TeamDefinition first = _hostIsSecondTeam ? _awayTeam : _homeTeam, second = _hostIsSecondTeam ? _homeTeam : _awayTeam;
            _endingCard.Set(first, _hostIsSecondTeam ? _awayKit : _homeKit, second, _hostIsSecondTeam ? _homeKit : _awayKit, EndingScore(), EndingCard.Phrase(ending, _homeTeam.Name, _awayTeam.Name),
                own == EndingMood.Epic || own == EndingMood.Win || own == EndingMood.Relief);
            ClearForClosing("ending.skip", t.HintSeconds);
            _audio.FullTime(host == EndingMood.Epic ? t.CheerEpic : host == EndingMood.Win ? t.CheerWin : host == EndingMood.Relief ? t.CheerRelief : 0f, host == EndingMood.Bitter || host == EndingMood.Defeat);
            _angryFans = host == EndingMood.Bitter;
            return true;
        }

        private bool _angryFans;
        private MatchSnapshot _intervalSnapshot;
        private bool _intervalMenu;

        private void BeginInterval(bool menu, MatchSnapshot snapshot)
        {
            if (_benchmark) return;
            _intervalMenu = menu;
            _intervalSnapshot = snapshot;
            _view.SetAim(false, 0f, 0f, 0f, 0f, 0f);
            _view.BeginInterval(snapshot);
            ClearForClosing("ending.skip", 4f);
        }

        private void PlayInterval(float dt, MatchInput input)
        {
            bool skip = _view.IntervalTime > 0.55f && (TappedThisFrame() || input.Pass || input.Shoot || _pointers.Keyboard.PauseDown);
            if (skip || _view.IntervalTime >= 4f)
            {
                _view.EndInterval();
                _hint.text = string.Empty;
                _banner.text = string.Empty;
                _playerHud.SetVisible(!Automatic);
                ApplyControlsVisibility();
                if (_intervalMenu) SetPaused(true);
                else _controls.IgnoreHeldButtons();
                return;
            }
            _audio.UpdateCrowd(IntroCrowdCloseness, dt);
            _view.Render(_intervalSnapshot, _intervalSnapshot, 1f, -1, -1, dt);
        }

        /// <summary>El resultado con el dueño de casa primero, y los penales entre paréntesis si los hubo.</summary>
        private string EndingScore()
        {
            int host = _hostIsSecondTeam ? 1 : 0, guest = 1 - host;
            string score = _engine.Teams[host].Stats.Goals + " - " + _engine.Teams[guest].Stats.Goals;
            return _engine.ShootoutDecided ? score + " (" + _engine.ShootoutGoals(host) + "-" + _engine.ShootoutGoals(guest) + ")" : score;
        }

        /// <summary>Un cuadro del final del partido: termina solo con la última toma, o antes si se lo salta.</summary>
        private void PlayEnding(float deltaTime, MatchInput input)
        {
            EndingTuning t = ViewTuning.Current.Ending;
            if (_view.EndingDone || _view.EndingTime > t.TapGrace && (TappedThisFrame() || input.Pass || input.Shoot)) // el último toque de la jugada no se lo come
            {
                Finished = true;
                return;
            }

            _endingCard.Update(_view.EndingTime > t.CardAfter, deltaTime);
            UpdateHint(deltaTime, input);
            _audio.CrowdWhistling = _angryFans && _view.EndingTime < t.WhistleSeconds ? t.WhistleLevel : 0f;
            _audio.CrowdApplause = _view.CrowdApplauds ? t.ApplauseLevel : 0f;
            _audio.UpdateCrowd(IntroCrowdCloseness, deltaTime);
            _view.Render(_previous, _current, 1f, -1, -1, deltaTime);
        }

        private bool _cupHeard;

        /// <summary>El usuario es el dueño de casa: la gente festeja con él.</summary>
        private bool TitleAtHome => !_hostIsSecondTeam;

        /// <summary>Un cuadro de la fiesta de campeón; termina sola con la foto, o antes si se la salta.</summary>
        private void PlayChampions(float deltaTime, MatchInput input)
        {
            ChampionTuning t = ViewTuning.Current.Champion;
            if (_view.ChampionsDone || _view.ChampionsTime > t.TapGrace && (TappedThisFrame() || input.Pass || input.Shoot)) // el último toque de la jugada no se come la fiesta
            {
                Finished = true;
                return;
            }

            if (!_cupHeard && _view.CupLifted)
            {
                _cupHeard = true;
                _audio.CupLifted(TitleAtHome);
            }

            ChampionShot shot = _view.ChampionShotNow;
            bool card = shot == ChampionShot.Lift ? _view.ChampionShotTime > t.LiftAt + t.CardAfter : shot == ChampionShot.Photo;
            _championCard.Update(card, _view.PhotoFlash, deltaTime);
            UpdateHint(deltaTime, input);
            _audio.UpdateCrowd(IntroCrowdCloseness, deltaTime);
            _view.Render(_previous, _current, 1f, -1, -1, deltaTime);
        }

        /// <summary>Indicación del técnico: un cuadro de diálogo chico y discreto (gritos, charla y cambios de actitud del rival) que se va solo.</summary>
        // Órdenes del DT en vivo: cuatro órdenes preelegidas (Ajustes → Controles) que se dan con la cruceta del mando sin pausar el partido.
        private const float ShoutCrossX = 340f, ShoutCrossY = 150f, ShoutLabelWidth = 250f, ShoutLabelHeight = 34f, ShoutStepX = 135f, ShoutStepY = 52f;
        private GameObject _shoutCross;
        private readonly Text[] _shoutCrossLabels = new Text[4];
        private int _shoutCrossKey = -1;

        private void BuildShoutCross(Transform c)
        {
            _shoutCross = new GameObject("CruceDT", typeof(RectTransform));
            _shoutCross.transform.SetParent(c, false);
            var rect = (RectTransform)_shoutCross.transform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.sizeDelta = UiKit.Reference;
            Transform t = _shoutCross.transform;
            UiKit.Panel(t, "FondoCruce", new Vector2(ShoutCrossX, ShoutCrossY), new Vector2(2f * ShoutStepX + ShoutLabelWidth + 20f, 2f * ShoutStepY + ShoutLabelHeight + 36f), new Color(0f, 0f, 0f, 0.4f)).raycastTarget = false;
            UiKit.Label(t, "TituloCruce", new Vector2(ShoutCrossX, ShoutCrossY + ShoutStepY + 36f), new Vector2(ShoutLabelWidth, 26f), Locale.Get("mx.shout_cross"), 16, new Color(1f, 1f, 1f, 0.7f));
            Vector2[] at = { new Vector2(0f, ShoutStepY), new Vector2(0f, -ShoutStepY), new Vector2(-ShoutStepX, 0f), new Vector2(ShoutStepX, 0f) };
            for (int i = 0; i < _shoutCrossLabels.Length; i++)
            {
                _shoutCrossLabels[i] = UiKit.Label(t, "OrdenDT" + i, new Vector2(ShoutCrossX, ShoutCrossY) + at[i], new Vector2(ShoutLabelWidth, ShoutLabelHeight), string.Empty, 18, Color.white);
                _shoutCrossLabels[i].raycastTarget = false;
            }

            _shoutCross.SetActive(false);
        }

        // La cruceta con las cuatro órdenes se ve solo con mando conectado y en juego; la orden que está dando el DT va resaltada.
        private void UpdateShoutCross()
        {
            bool visible = _pointers.PadConnected && !IsPractice && !_paused && !_replaying && _introTimer <= 0f && !_presentation.Running && !_view.TeamIntroRunning && !_view.Closing && !_benchmark && _engine != null;
            if (_shoutCross.activeSelf != visible)
            {
                _shoutCross.SetActive(visible);
            }

            if (!visible)
            {
                return;
            }

            int active = (int)_engine.Teams[0].Shout;
            int key = active;
            for (int i = 0; i < _shoutCrossLabels.Length; i++)
            {
                key = key * GameSettings.ShoutKinds + _settings.ShoutSlots[i];
            }

            if (key == _shoutCrossKey)
            {
                return;
            }

            _shoutCrossKey = key;
            for (int i = 0; i < _shoutCrossLabels.Length; i++)
            {
                int shout = _settings.ShoutSlots[i];
                _shoutCrossLabels[i].text = shout == 0 ? "—" : ShoutLabels[shout];
                _shoutCrossLabels[i].color = shout != 0 && shout == active ? UiTheme.Gold : Color.white;
            }
        }

        private void GiveLiveShout(int slot)
        {
            var shout = (TouchlineShout)_settings.ShoutSlots[slot];
            if (shout == TouchlineShout.None)
            {
                return;
            }

            if (_engine.Teams[0].Shout == shout)
            {
                _tape.Shout(TouchlineShout.None); // repetir la orden la cancela
                ShowCoach(Locale.Get("mx.shout_off"));
                return;
            }

            _tape.Shout(shout);
            ShowCoach(string.Format(Locale.Get("mx.shoutbanner"), ShoutLabels[(int)shout]));
        }

        // Al empezar se avisa a qué juega el rival (solo si tiene algo que lo distinga).
        private void AnnounceRivalIdentity()
        {
            if (_identityShown || IsPractice || _benchmark || _engine.PlayersPerTeam < _engine.Config.Ai.WingGuardMinPlayers)
            {
                return;
            }

            _identityShown = true;
            TeamState rival = _engine.Teams[1];
            string style = rival.BaseStyle.Name;
            bool known = !string.IsNullOrEmpty(style) && style != _engine.Config.Styles[0].Name;
            if (!known && !rival.SetPieceSpecialist)
            {
                return;
            }

            string plays = known ? Locale.Get("style." + style) : Locale.Get("mx.identity_set_pieces");
            if (known && rival.SetPieceSpecialist)
            {
                plays += " · " + Locale.Get("mx.identity_set_pieces");
            }

            ShowCoach(string.Format(Locale.Get("mx.rival_identity"), _awayTeam.Name.ToUpperInvariant(), plays));
        }

        private void ShowCoach(string text)
        {
            _coachText.text = text;
            _coachBox.gameObject.SetActive(true);
            _coachText.gameObject.SetActive(true);
            _coachTimer = CoachSeconds;
        }

        /// <summary>Marcador de la tanda («PENALES OOX 2 - 1 OXX»); solo se rearma cuando hay un disparo nuevo.</summary>
        private void UpdateShootoutHud()
        {
            if (!_engine.ShootoutActive)
            {
                return;
            }

            ShootoutResult result = _engine.ShootoutResult;
            if (result.Kicks.Count == _shootoutShownKicks)
            {
                return;
            }

            _shootoutShownKicks = result.Kicks.Count;
            _shootoutBuilder.Length = 0;
            _shootoutBuilder.Append(Locale.Get("mx.shootout_label")).Append("   ");
            AppendMarks(0, result);
            _shootoutBuilder.Append("  ").Append(_engine.ShootoutGoals(0)).Append(" - ").Append(_engine.ShootoutGoals(1)).Append("  ");
            AppendMarks(1, result);
            _shootoutText.text = _shootoutBuilder.ToString();
        }

        private void AppendMarks(int team, ShootoutResult result)
        {
            for (int i = 0; i < result.Kicks.Count; i++)
            {
                if (result.Kicks[i].Team == team)
                {
                    _shootoutBuilder.Append(result.Kicks[i].Scored ? 'O' : 'X'); // ASCII: no todas las tipografías de Unity traen los círculos
                }
            }
        }

        private void UpdateHint(float deltaTime, MatchInput input)
        {
            if (_hintTimer <= 0f)
            {
                return;
            }

            _hintTimer -= deltaTime;
            if (_hintTimer <= 0f)
            {
                _hint.text = string.Empty;
            }
        }

        private int _benchmarkShown = -1;

        /// <summary>Cuánto falta de la prueba de rendimiento: sin esto, en un teléfono lento no se sabe si sigue andando.</summary>
        private void ShowBenchmarkProgress()
        {
            float simulated = _engine.TickCount / (float)_engine.Config.TickRate;
            int percent = _engine.IsFinished ? 100 : Mathf.Min(99, (int)(100f * simulated / (2f * BenchmarkHalfSeconds)));
            if (percent != _benchmarkShown)
            {
                _benchmarkShown = percent;
                _hint.text = string.Format(Locale.Get("benchmark.progress"), percent);
            }
        }

        private Image _cutShade;
        private int _cutsShown;
        private float _cutFade;

        /// <summary>Corte de escena (córner): un fundido corto desde negro, como el cambio de cámara de una transmisión.</summary>
        private void UpdateCutFade(float deltaTime)
        {
            if (_engine.CutCount != _cutsShown)
            {
                _cutsShown = _engine.CutCount;
                _cutFade = ViewTuning.Current.Camera.CutFadeSeconds;
                _cutShade.gameObject.SetActive(_cutFade > 0f);
                _bannerTimer = 0f;
                _banner.text = string.Empty; // el cartel anunció el córner mientras salía la pelota: ahora se ve el área despejada
            }
            else if (_cutFade > 0f)
            {
                _cutFade -= deltaTime;
                _cutShade.gameObject.SetActive(_cutFade > 0f);
            }

            if (_cutFade > 0f)
            {
                _cutShade.color = new Color(0f, 0f, 0f, _cutFade / ViewTuning.Current.Camera.CutFadeSeconds);
            }
        }

        private int Step(float deltaTime, MatchInput input)
        {
            bool humanHadBall = _engine.Owner != null && _engine.Owner.Team == 0 && _engine.Teams[0].Controlled == _engine.Owner;
            if (!Automatic)
            {
                if (input.HasAim)
                {
                    input.AimSide *= -_engine.Teams[_engine.CurrentRestart.Team].AttackDirection; // de la pantalla (detrás del que patea) al campo
                }

                input.SkipWait = _engine.Phase == MatchPhase.SetPiece && !_engine.AwaitingHumanRestart && _controls.FreeTap; // un toque en una parte libre de la pantalla salta la espera
                if (_engine.Phase == MatchPhase.Review)
                {
                    input.SkipWait |= _varTime > ViewTuning.Current.Var.TapGrace && TappedThisFrame(); // un toque adelanta la decisión y otro la saca del medio
                }

                if (_view.CardScene)
                {
                    input.SkipWait |= TappedThisFrame(); // en la toma de la tarjeta no hay botones: cualquier toque la saltea
                    if (input.SkipWait || _engine.AwaitingHumanRestart)
                    {
                        _view.EndCardScene();
                    }
                }

                _tape.SetInput(input);
            }

            _accumulator += Mathf.Min(deltaTime, MaxFrameTime) * _speed;
            float tick = 1f / _engine.Config.TickRate;
            int steps = 0;
            while (_accumulator >= tick && steps < MaxStepsPerFrame && !_engine.IsFinished)
            {
                MatchSnapshot swap = _previous;
                _previous = _current;
                _current = swap;
                _tape.Tick();
                _current.CopyFrom(_engine);
                _accumulator -= tick;
                steps++;
                Record();
            }

            if (_engine.IsFinished)
            {
                _accumulator = 0f;
            }

            bool kickAction = input.Pass || input.Through || input.Cross || input.Shoot;
            if (!Automatic && humanHadBall && kickAction && _engine.Owner != _engine.Teams[0].Controlled)
            {
                _debug.RecordLatency(Time.realtimeSinceStartup - _controls.LastActionTime);
            }

            return steps;
        }

        /// <summary>Verdadero si, justo después de la falta, el árbitro dejó seguir (el evento de ventaja sale en el mismo instante, a veces con tarjetas en medio).</summary>
        private bool AdvantageFollows(int foulIndex)
        {
            for (int j = foulIndex + 1; j < _engine.Events.Count && j <= foulIndex + 3; j++)
            {
                MatchEventType type = _engine.Events[j].Type;
                if (type == MatchEventType.Advantage)
                {
                    return true;
                }

                if (type != MatchEventType.YellowCard && type != MatchEventType.RedCard)
                {
                    break;
                }
            }

            return false;
        }

        /// <summary>Un penal de la tanda: si la definió, el ganador lo festeja como el gol más importante.</summary>
        private void ShootoutKickTaken(float reaction)
        {
            if (!_engine.ShootoutDecided || _engine.Celebrator == null)
            {
                _audio.React(reaction, false);
                return;
            }

            int winner = _engine.Celebrator.Team;
            _audio.Goal(winner == (_hostIsSecondTeam ? 1 : 0), _engine.Celebration.Intensity);
            Celebrate(winner, !_benchmark, false);
        }

        /// <summary>Empieza el festejo de un gol (o de la tanda ganada): la hinchada, los efectos y, si corresponde, los planos de la cámara.</summary>
        private void Celebrate(int team, bool cinematic, bool replay)
        {
            _precision.Hide();
            MatchPlayer celebrator = _engine.Celebrator;
            _view.BeginCelebration(_engine.Celebration, celebrator != null ? celebrator.Index : -1, team, cinematic, _engine.CelebrationSide, _engine.CelebrationInward,
                _engine.CelebrationFriend(0) != null ? _engine.CelebrationFriend(0).Index : -1, _engine.CelebrationFriend(1) != null ? _engine.CelebrationFriend(1).Index : -1);
            if (cinematic)
            {
                _celebrationAge = 0f;
                _controls.SetActive(false); // festejo limpio, como en la televisión
                _playerHud.SetVisible(false);
                _radar.Hide();
                _celebrationTimer = Mathf.Max(0.5f, _engine.Celebration.Seconds - CelebrationLead);
                _replayAfterCelebration = replay;
            }
        }

        private string _foulText;       // la falta que se acaba de cobrar, hasta que se anuncia para quién es
        private MatchEvent _advantageFoul; // la que quedó en ventaja: si se cobra después, hay que decir cuál fue
        private float _advantageFoulUntil; // hasta cuándo se puede cobrar (la ventaja dura unos segundos)

        private string FoulText(MatchEvent e) => string.Format(Locale.Get("mx.foul_by"),
            PlayerLabels.Surname(_engine.Players[e.PlayerIndex].Name).ToUpperInvariant()) + " · " +
            string.Format(Locale.Get("dt.ball"), (e.Team == 0 ? _awayTeam : _homeTeam).Name.ToUpperInvariant());

        /// <summary>Dice abajo para quién es la pelota parada que nace de una falta (y cuál fue, si se había dado ventaja).</summary>
        private void AnnounceFoul(MatchEvent e, string key)
        {
            bool late = _foulText == null && Time.time < _advantageFoulUntil && _advantageFoul.Team != e.Team;
            if (_engine.ShootoutActive || _foulText == null && !late)
            {
                return;
            }

            if (late)
            {
                _audio.Whistle();
                _audio.React(ReactMedium, true);
            }

            string to = string.Format(Locale.Get(key), (e.Team == 0 ? _homeTeam : _awayTeam).Name.ToUpperInvariant());
            ShowCoach(late ? string.Format(Locale.Get("mx.advantage_over"), PlayerLabels.Surname(_engine.Players[_advantageFoul.PlayerIndex].Name).ToUpperInvariant(), to) : to);
            _foulText = null;
            _advantageFoulUntil = 0f;
        }

        private void HandleEvents()
        {
            for (; _eventsSeen < _engine.Events.Count; _eventsSeen++)
            {
                MatchEvent e = _engine.Events[_eventsSeen];
                string text = null;
                switch (e.Type)
                {
                    case MatchEventType.Goal:
                        if (!Automatic)
                        {
                            Haptics.Pulse(_settings.Vibration);
                        }

                        _audio.Goal(e.Team == (_hostIsSecondTeam ? 1 : 0), _engine.Celebration.Intensity);
                        Celebrate(e.Team, !_benchmark && !IsPractice, true);
                        if (!_benchmark && !IsPractice) // en el entrenamiento no hay festejo ni repetición: sigue el próximo intento
                        {
                            // Festejo con la cámara sobre el goleador y después la repetición (que termina en el gol).
                            _goalHead = _historyHead;
                            MatchPlayer celebrator = _engine.Celebrator ?? _engine.Dejected; // en un gol en contra la cámara va con el que se lo hizo
                            _view.Focus(_engine.Celebrator == null && celebrator != null ? celebrator.Index : -1);
                            ShowPlate(Locale.Get("mx.goal_plate"), new Color(1f, 0.85f, 0.2f), e);
                        }

                        bool ownGoal = e.PlayerIndex >= 0 && _engine.Players[e.PlayerIndex].Team != e.Team;
                        // El detalle (minuto, jugador, equipo) va en la placa; el aviso grande solo celebra.
                        text = ownGoal ? Locale.Get("mx.own_goal") : Locale.Get("mx.goal");
                        break;
                    case MatchEventType.Offside:
                        text = Locale.Get("mx.offside");
                        if (_engine.LastOffside != OffsideReason.Played)
                        {
                            ShowCoach(string.Format(Locale.Get("mx.offside." + (int)_engine.LastOffside), _engine.Players[e.PlayerIndex].Name.ToUpperInvariant())); // sin tocarla no se entiende solo
                        }

                        _audio.Whistle();
                        _audio.React(ReactMild, true);
                        _view.ShowOffside(e.X, e.Y);
                        break;
                    case MatchEventType.Advantage: text = Locale.Get("mx.advantage"); break; // el árbitro deja seguir: sin silbato
                    case MatchEventType.Foul:
                        if (AdvantageFollows(_eventsSeen))
                        {
                            _advantageFoul = e;
                            _advantageFoulUntil = Time.time + _engine.Config.Moves.AdvantageSeconds / Mathf.Max(0.1f, _engine.Pace) + 1f;
                            break; // falta con ventaja: el árbitro no silba y el aviso es el de la ventaja (si la pierde, se silba al cobrarla)
                        }

                        text = FoulText(e); // el tiro libre que sigue lo completa: de quién fue y para quién
                        _foulText = text;
                        _audio.Whistle(); _audio.React(ReactMedium, true);
                        break;
                    case MatchEventType.Shot: _audio.React(ReactMild, false); break;
                    case MatchEventType.KickOff:
                        _audio.Whistle();
                        if (_rainy && !_rainShown && !_benchmark && !IsPractice)
                        {
                            _rainShown = true;
                            ShowCoach(Locale.Get("mx.wet_pitch")); // el dibujo del rival se anuncia en el próximo saque del medio
                        }
                        else
                        {
                            AnnounceRivalIdentity();
                        }

                        break;
                    case MatchEventType.YellowCard: ShowPlate(Locale.Get("mx.yellow"), CardBadges.Yellow, e); _nameTags.MarkCards(_engine); _audio.React(ReactMedium, true); _view.ShowCard(e.PlayerIndex, false); break;
                    case MatchEventType.RedCard: ShowPlate(Locale.Get("mx.red"), CardBadges.Red, e); _audio.React(ReactStrong, true); _view.ShowCard(e.PlayerIndex, true); break;
                    case MatchEventType.Penalty:
                        text = _engine.ShootoutActive ? null : Locale.Get("mx.penalty");
                        if (_foulText == null) _audio.Whistle(); // si hubo falta en el área, ya sonó al cobrarla
                        AnnounceFoul(e, "mx.penalty_for");
                        break;
                    case MatchEventType.Corner: text = Locale.Get("mx.corner"); break;
                    case MatchEventType.ThrowIn: text = Locale.Get("mx.throw_in"); break;
                    case MatchEventType.GoalKick: text = Locale.Get("mx.goal_kick"); break;
                    case MatchEventType.FreeKick:
                        text = _foulText ?? Locale.Get("mx.free_kick"); // el «tiro libre» tapaba en el acto de quién había sido la falta
                        AnnounceFoul(e, "mx.free_kick_for");
                        break;
                    case MatchEventType.HalfTime:
                        text = Locale.Get("mx.half_time");
                        _audio.LongWhistle();
                        BeginInterval(true, _current);

                        break;
                    case MatchEventType.FullTime: text = Locale.Get("mx.full_time"); _audio.FinalWhistle(); break;
                    case MatchEventType.ExtraTimeStart:
                        text = Locale.Get("mx.extra_time");
                        _audio.LongWhistle();
                        BeginInterval(true, _previous);

                        break;
                    case MatchEventType.ExtraTimeHalf:
                        text = Locale.Get("mx.extra_time_half");
                        _audio.LongWhistle();
                        BeginInterval(false, _previous);
                        break;
                    case MatchEventType.ShootoutStart: text = Locale.Get("mx.shootout"); _audio.LongWhistle(); break;
                    case MatchEventType.ShootoutGoal: text = Locale.Get("mx.shootout_goal"); ShootoutKickTaken(ReactStrong); break;
                    case MatchEventType.ShootoutMiss: text = Locale.Get("mx.shootout_miss"); ShootoutKickTaken(ReactMedium); break;
                    case MatchEventType.Save:
                        text = Locale.Get(e.Great ? "mx.save" : "mx.save_easy"); // «paradón» solo si fue difícil
                        _audio.React(e.Great ? ReactStrong : ReactMedium, false);
                        break;
                    case MatchEventType.Woodwork:
                        text = Locale.Get("mx.woodwork");
                        if (!Automatic)
                        {
                            Haptics.Pulse(_settings.Vibration);
                        }

                        _view.Shake(PostShake);
                        _view.TrembleNet(e.X, _engine.Ball.Pos.Z, e.Y);
                        _audio.Post();
                        break;
                    case MatchEventType.Substitution:
                        NoteChange(e);
                        _nameTags.MarkCards(_engine); // el que entra no hereda la amarilla
                        break;
                    case MatchEventType.Injury:
                        // El cambio espera hasta la próxima interrupción natural.
                        _plate.Show(Locale.Get("mx.injury_plate"), new Color(1f, 0.55f, 0.2f), _engine.Players[e.PlayerIndex].Name.ToUpperInvariant()
                            + (e.Team == 0 ? "  ·  " + Locale.Get("mx.injury_help") : string.Empty), e.Team == 0 ? _homeKit.Shirt : _awayKit.Shirt);
                        break;
                    case MatchEventType.KeeperUp:
                        ShowCoach(string.Format(Locale.Get("mx.keeper_up"), (e.Team == 0 ? _homeTeam : _awayTeam).Name.ToUpperInvariant()));
                        _audio.React(ReactStrong, false);
                        break;
                    case MatchEventType.WingReinforced:
                        if (e.Team == 1)
                        {
                            ShowCoach(string.Format(Locale.Get(_engine.Teams[1].WingGuard > 0 ? "mx.rival_wing_right" : "mx.rival_wing_left"), _awayTeam.Name.ToUpperInvariant()));
                        }

                        break;
                    case MatchEventType.TacticsChanged:
                        // Solo se anuncia el cambio del rival (el propio lo elige la persona en la pausa) y sin tapar otro aviso.
                        if (e.Team == 0 && _engine.Teams[0].TacticPreset >= 0)
                        {
                            ShowCoach(Locale.Get("tac.preset." + _engine.Teams[0].TacticPreset)); // táctica rápida elegida con el botón
                        }

                        if (e.Team == 1)
                        {
                            // «A atacar» es ir con todo; que salga a jugar es lo de siempre y no se anuncia.
                            Mentality m = _engine.Teams[1].Mentality;
                            int plan = m >= Mentality.VeryAttacking ? 1 : m < Mentality.Balanced ? -1 : 0;
                            if (plan == _rivalPlan)
                            {
                                break;
                            }

                            _rivalPlan = plan;
                            ShowCoach(string.Format(Locale.Get(plan > 0 ? "mx.rival_attack" : plan < 0 ? "mx.rival_defend" : "mx.rival_balance"),
                                _awayTeam.Name.ToUpperInvariant()));
                        }

                        break;
                }

                if (e.Type == MatchEventType.ThrowIn || e.Type == MatchEventType.GoalKick || e.Type == MatchEventType.Corner || e.Type == MatchEventType.KickOff)
                {
                    _foulText = null; // el VAR la anuló: el próximo tiro libre es otra cosa
                }

                if (text != null)
                {
                    _banner.text = text;
                    _bannerTimer = BannerSeconds;
                    bool goal = e.Type == MatchEventType.Goal;
                    _bannerPop = goal ? 1f : 0f;
                    float bannerY = goal && _celebrationTimer > 0f ? BannerLowY : BannerY; // en el festejo va abajo: arriba taparía la cara del goleador
                    _banner.rectTransform.anchoredPosition = new Vector2(960f, bannerY);
                    _goalBrush.rectTransform.anchoredPosition = new Vector2(1010f, bannerY);
                    _goalBrush.gameObject.SetActive(goal);
                    UiKit.SetFontSize(_banner, goal ? GoalFont : Mathf.RoundToInt(BannerFont * UiArt.NarrowScale));
                    if (goal)
                    {
                        // Un poco más oscuro que la camiseta: el texto blanco se lee también con equipos de colores claros.
                        _goalBrush.color = Color.Lerp(e.Team == 0 ? _homeKit.Shirt : _awayKit.Shirt, Color.black, GoalBrushShade);
                    }
                }
            }

            if (_coachTimer > 0f)
            {
                _coachTimer -= Time.unscaledDeltaTime;
                if (_coachTimer <= 0f)
                {
                    _coachBox.gameObject.SetActive(false);
                    _coachText.gameObject.SetActive(false);
                }
            }

            if (_bannerPop > 0f)
            {
                // El «¡GOOOL!» entra grande, se pasa un poco y se asienta.
                _bannerPop = Mathf.Max(0f, _bannerPop - Time.unscaledDeltaTime / BannerPopSeconds);
                float scale = 1f + BannerPopSize * _bannerPop * Mathf.Cos((1f - _bannerPop) * BannerPopTurns);
                _banner.transform.localScale = _goalBrush.transform.localScale = new Vector3(scale, scale, 1f);
            }

            if (_bannerTimer > 0f)
            {
                _bannerTimer -= Time.unscaledDeltaTime;
                if (_bannerTimer <= 0f)
                {
                    _banner.text = string.Empty;
                    _goalBrush.gameObject.SetActive(false);
                }
            }
        }

        /// <summary>
        /// Ambiente del estadio durante las presentaciones (táctica, introducción de TV y plano aéreo): el partido todavía no corre, pero la hinchada ya suena como cuando el
        /// balón está cerca de un arco. Sin esto el volumen quedaba en cero hasta el pitazo inicial.
        /// </summary>
        private void IntroAmbience(float deltaTime) => _audio.UpdateCrowd(IntroCrowdCloseness, deltaTime);

        private const float IntroCrowdCloseness = 0.8f;

        private void UpdateHud()
        {
            int home = _engine.Teams[_hostIsSecondTeam ? 1 : 0].Stats.Goals;   // el marcador va con el dueño de casa a la izquierda
            int away = _engine.Teams[_hostIsSecondTeam ? 0 : 1].Stats.Goals;
            if (IsPractice)
            {
                home = _engine.PracticeGoals;
                away = _engine.PracticeAttempts;
                _practiceHud.Update(_engine, Time.unscaledDeltaTime);
                if (_practiceHud.Notice != null)
                {
                    ShowCoach(_practiceHud.Notice);
                }

                QuitRequested |= _practiceHud.ExitRequested; // desafío o tutorial terminado: vuelve a la pantalla de Entrenamiento
            }

            if (!IsPractice)
            {
                int host = _hostIsSecondTeam ? 1 : 0;
                _cards.Show(0, _engine.Teams[host].Stats.Yellows, _engine.Teams[host].Stats.Reds);
                _cards.Show(1, _engine.Teams[1 - host].Stats.Yellows, _engine.Teams[1 - host].Stats.Reds);
            }

            if (home != _shownHome || away != _shownAway)
            {
                _shownHome = home;
                _shownAway = away;
                _score.text = home + " - " + away;
                if (_tie.Visible) _tieLabel.text = _tie.Format(home, away);
            }

            // Reloj sin crear textos nuevos: se eligen de una tabla "00".."99" ya preparada.
            int second = Mathf.FloorToInt(_engine.Minute * 60f);
            if (second != _shownSecond && !IsPractice)
            {
                _shownSecond = second;
                _clock.text = ClockText(second);
            }

            // Tiempo agregado: el reloj sigue contando pasada la hora reglamentaria y un cartel anuncia los minutos de más.
            int added = _engine.AddedMinutes;
            if (added != _shownAdded)
            {
                _shownAdded = added;
                _addedLabel.text = AddedTexts[Mathf.Clamp(added, 0, AddedTexts.Length - 1)];
                _addedPanel.gameObject.SetActive(added > 0);
                if (added > 0 && !Automatic)
                {
                    // Los minutos quedan en el marcador (cuadro a la derecha del reloj); acá, una vez, de dónde salen.
                    ShowCoach(string.Format(Locale.Get("mx.added"), added, Locale.Get("mx.added." + (int)_engine.MainLostTime)));
                }
            }

            if (!Automatic)
            {
                bool stopped = _engine.Phase == MatchPhase.SetPiece;
                bool hasBall = _side.Update(_engine.Owner != null ? _engine.Owner.Team : PossessionSide.Nobody,
                    _engine.LastToucher != null ? _engine.LastToucher.Team : PossessionSide.Nobody,
                    stopped ? _engine.CurrentRestart.Team : PossessionSide.Nobody, Time.unscaledDeltaTime);
                bool ownHalf = _engine.Ball.Pos.X * _engine.Teams[0].AttackDirection < 0f;
                bool ownRestart = stopped && _engine.CurrentRestart.Team == 0;
                RestartKind kind = _engine.CurrentRestart.Kind;
                _shownHasBall = hasBall;
                _controls.SetContext(new PadContext
                {
                    HasBall = hasBall, OwnHalf = ownHalf && !ownRestart, // en tus saques, TIRO y CENTRO desde cualquier lado
                    KeeperLocked = _engine.Teams[0].KeeperLock, HasKeeper = _engine.Teams[0].HasKeeper, Header = _engine.HeaderChance(0), HeaderReady = _engine.HeaderReady(0),
                    Clearing = _engine.ClearanceChance(0), InHands = _engine.KeeperSecondsLeft(0) >= 0f, CanRush = _engine.KeeperCanRush(0), Penalty = PenaltyTurn,
                    DeadBall = ownRestart && kind != RestartKind.ThrowIn && kind != RestartKind.KickOff,
                    CornerKick = ownRestart && kind == RestartKind.Corner, LeftFooted = FootOfKicker < 0
                });
                ShowRestartHelp(kind);
            }
        }

        // ---- Pausa -----------------------------------------------------------------------------------------------

        private const int ClockMaxMinutes = 99;

        /// <summary>Todos los textos "mm:ss" preparados al arrancar: el reloj del partido no crea textos nuevos.</summary>
        private const int RadarTeamSize = 11;
        private UiButton _squadButton;
        private UiButton _shoutButton;
        private readonly UiButton[] _talkButtons = new UiButton[3];
        private Text _talkTitle;
        private int _shoutChoice = 1;
        private static string[] ShoutLabels => _shoutLabels ?? (_shoutLabels = Locale.Many("mx.shout", 6));
        private static string[] _shoutLabels;
        private static string[] TalkLabels => _talkLabels ?? (_talkLabels = Locale.Many("mx.talk", 3));
        private static string[] _talkLabels;
        private TacticsPanel _tacticsPanel;
        private readonly UiButton _reportButton;
        private readonly CoachReport.Comparison _comparison;
        private CoachReport _report;
        private bool InReport => _report != null && _report.Visible;
        private PlayerCardPanel _card;
        private readonly HoldDetector _hold = new HoldDetector();
        private const float IntroSeconds = 3.5f;
        private const float AfterPresentationSeconds = 2f;
        private const int FullTeam = 11;
        private TacticalPresentation _presentation;
        private bool _identityShown;
        private bool _rainy, _rainShown;
        private MatchTeamSetup _homeSetup, _awaySetup;
        private const float CelebrationLead = 0.4f;   // el festejo con cámara termina un poco antes de que acabe la pausa del gol
        private const float PostShake = 0.25f;
        private const int LineupRows = 11;
        private LowerThird _plate;
        private GameObject _lineupCard;
        private string _refereeLine;              // quién dirige y cómo, para el mismo cartel
        private string _stadiumName;              // nombre del estadio para el cartel de la salida (vacío en los amistosos)
        private MatchupCard _matchupCard;      // cartel con los dos escudos mientras salen del túnel
        private IntroLineup _introLineup;       // alineaciones de a tres sobre la cámara de la presentación de TV
        private readonly Text[] _lineupHome = new Text[LineupRows];
        private readonly Text[] _lineupAway = new Text[LineupRows];
        private Text _lineupHomeTitle, _lineupAwayTitle;
        private float _introTimer;
        private const float CelebrationTapGrace = 0.8f;
        private float _celebrationTimer, _celebrationAge;
        private int _goalHead;
        private KitColors _homeKit, _awayKit;
        private bool _hostIsSecondTeam;
        private const float ReplaySeconds = 4f;
        private const float GoalBrushShade = 0.25f;
        private const float BannerY = 800f, BannerLowY = 190f;
        private const int BannerFont = 72, GoalFont = 150;
        private bool _replayAfterCelebration;
        private const float ReplaySpeed = 0.5f;
        private const int HistoryLength = 2400; // 40 s a 60 pasos por segundo: alcanza para la repetición del gol (4 s) y para revisar la jugada a mano
        private readonly MatchSnapshot[] _history = new MatchSnapshot[HistoryLength];
        private const string BocaName = "Boca Juniors";
        private const float ReactMild = 0.35f, ReactMedium = 0.55f, ReactStrong = 0.8f;   // intensidad de la reacción de la hinchada
        private readonly GameAudio _audio;
        private int _historyHead, _historyCount;
        private bool _replaying;
        private float _replayCursor;
        private int _replayStart, _replayLength;
        private int _replayPass; // 0 plano de transmisión, 1 a ras del césped detrás del arco
        private int _replayPasses = 2; // en la cancha cerrada solo hay una: detrás del arco queda la pared
        private float _lastBallSpeed;
        private Radar _radar;
        private PlayerHud _playerHud;
        /// <summary>Guarda el paso actual en el búfer de la repetición y hace sonar los golpeos de balón.</summary>
        private void Record()
        {
            _history[_historyHead].CopyFrom(_engine);
            _historyHead = (_historyHead + 1) % _history.Length;
            _historyCount = Math.Min(_historyCount + 1, _history.Length);

            float speed = _engine.Ball.Vel.Length;
            _audio.Kick(speed - _lastBallSpeed);
            _lastBallSpeed = speed;
        }

        /// <summary>Repetición del gol: los últimos segundos en cámara lenta (el partido espera).</summary>
        private bool _restartHelpShown;

        /// <summary>Penal o tiro libre con mira en el que la persona patea o ataja.</summary>
        private PenaltyRole PenaltyTurn => _engine.Precision.Visible && !_engine.Precision.Struck && _engine.CurrentRestart.Team == 0 && _engine.Phase == MatchPhase.SetPiece ? PenaltyRole.Strike
            : _engine.PenaltyToTake(0) && !_engine.PenaltyRunUp ? PenaltyRole.Take : _engine.PenaltyToSave(0) ? PenaltyRole.Save
            : _engine.FreeKickToTake(0) ? PenaltyRole.FreeKick : _engine.PenaltyScene || _engine.FreeKickScene || _drill == PracticeDrill.SavePenalties ? PenaltyRole.Watch : PenaltyRole.None;

        private Vec3[] _kickPath = new Vec3[0];

        /// <summary>Tiro libre con mira: los puntos muestran por dónde iría la pelota con la fuerza y la comba de este momento.</summary>
        private void ShowKickPath(bool show)
        {
            int count = 0;
            if (show)
            {
                if (_kickPath.Length != _view.KickDots)
                {
                    _kickPath = new Vec3[_view.KickDots];
                }

                MatchInput preview = _controls.KickPreview();
                preview.AimSide *= -_engine.Teams[0].AttackDirection;
                count = _engine.PreviewFreeKick(preview, _kickPath);
            }

            _view.SetKickPath(_kickPath, count);
        }

        /// <summary>La barra de precisión mientras el que patea toma carrera, y un momento más para ver cómo salió.</summary>
        private void UpdatePrecision(PenaltyRole turn, float deltaTime)
        {
            PrecisionBar bar = Automatic || _replaying ? default : _engine.Precision;
            float lead = ViewTuning.Current.Precision.LeadSeconds * _speed / Mathf.Max(0.1f, _engine.Config.Precision.RunUpSeconds);
            _precision.Update(bar, turn == PenaltyRole.Strike, lead, _engine.Config.Precision.MissRange, deltaTime);
        }

        // El pie del que le va a pegar: el que saca o, en juego, el que manejas.
        private int FootOfKicker
        {
            get
            {
                MatchPlayer kicker = _engine.Phase == MatchPhase.SetPiece && _engine.CurrentRestart.Team == 0 ? _engine.Taker : _engine.Teams[0].Controlled;
                return kicker != null ? _engine.FootOf(kicker) : 1;
            }
        }

        private bool _crossSpotShown;
        private Vec2 _crossSpot;

        /// <summary>Tu córner o tiro libre al área: mientras se carga (o se apunta con el joystick), el aro del césped marca dónde cae.</summary>
        private void AimCross()
        {
            Restart restart = _engine.CurrentRestart;
            if (restart.Kind == RestartKind.Corner)
            {
                float attack = _engine.Teams[0].AttackDirection;
                _controls.CornerLine = new Vector2(attack * (_engine.Pitch.HalfLength - 9f) - restart.Position.X, -restart.Position.Y).normalized;
            }

            bool any = restart.Kind == RestartKind.Corner || restart.Indirect; // todos los botones son un centro; en el tiro libre directo, solo CENTRO (TIRO va al arco)
            float charge = any ? Mathf.Max(_controls.CrossCharge, Mathf.Max(_controls.PassCharge, _controls.ShootCharge)) : _controls.CrossCharge;
            bool aimed = any && _controls.Stick.sqrMagnitude > 0.01f;
            bool box = _engine.TryGetCrossSpot(0, charge > 0f ? charge : _engine.Config.Rules.SetPieceCrossTap, out _crossSpot);
            _controls.AimingCross = box;
            _crossSpotShown = box && (charge > 0f || aimed);
            _view.SetCrossSpot(_crossSpotShown, _crossSpot.X, _crossSpot.Y);
        }

        /// <summary>Qué va a salir si se suelta el botón ahora: la altura del tiro, el palo del centro o un pase.</summary>
        private ChargeZone ZoneOf(float charge)
        {
            HudTuning t = ViewTuning.Current.Hud;
            if (charge <= 0f)
            {
                return ChargeZone.Pass;
            }

            if (_crossSpotShown)
            {
                float half = _engine.Pitch.GoalHalfWidth, side = _engine.CurrentRestart.Position.Y >= 0f ? 1f : -1f;
                float along = (half - side * _crossSpot.Y) / (2f * half);
                return _engine.Pitch.HalfLength - Mathf.Abs(_crossSpot.X) > t.CrossPostDepth ? ChargeZone.Pass
                    : along < t.CrossPostShare ? ChargeZone.CrossNear : along < 1f - t.CrossPostShare ? ChargeZone.CrossMiddle : ChargeZone.CrossFar;
            }

            if (_controls.ShootCharge <= 0f)
            {
                return ChargeZone.Pass;
            }

            float power = TouchControls.ShotPower(charge), height = _engine.HumanShotHeight(power) / _engine.Pitch.GoalHeight;
            return power > _engine.Config.Tuning.HumanShotTopPower ? ChargeZone.ShotOver
                : height >= t.ShotHighFrom ? ChargeZone.ShotHigh : height >= t.ShotMidFrom ? ChargeZone.ShotMid : ChargeZone.ShotLow;
        }

        private bool _hudAway; // los datos del jugador están guardados mientras se ve un penal

        private const int KeeperHurry = 3; // con estos segundos o menos, la cuenta va en rojo
        private int _keeperSeconds = -1;
        private string[] _keeperHints;

        // Un texto por segundo, preparados de una vez: la cuenta del arquero no crea textos durante el partido.
        private string[] KeeperHints
        {
            get
            {
                if (_keeperHints == null)
                {
                    _keeperHints = new string[Mathf.CeilToInt(_engine.Config.KeeperBall.HoldSeconds) + 1];
                    for (int i = 0; i < _keeperHints.Length; i++)
                    {
                        _keeperHints[i] = string.Format(Locale.Get("mx.help.keeper_hands"), i);
                    }
                }

                return _keeperHints;
            }
        }

        /// <summary>Mientras tu saque espera, una línea de ayuda dice cómo sacar; con la pelota en las manos de tu arquero, cuánto le queda para jugarla.</summary>
        private void ShowRestartHelp(RestartKind kind)
        {
            bool save = PenaltyTurn == PenaltyRole.Save, against = kind == RestartKind.Corner && _engine.CurrentRestart.Team != 0;
            int seconds = _replaying ? -1 : Mathf.CeilToInt(_engine.KeeperSecondsLeft(0));
            if (seconds != _keeperSeconds)
            {
                _keeperSeconds = seconds;
                _restartHelpShown = false; // lo pisa la cuenta del arquero: si después hay un saque, se vuelve a escribir
                _hint.text = seconds < 0 ? string.Empty : KeeperHints[Mathf.Min(seconds, KeeperHints.Length - 1)];
                _hint.color = seconds >= 0 && seconds <= KeeperHurry ? UiTheme.Danger : Color.white;
            }

            if (seconds >= 0)
            {
                return;
            }

            bool waiting = (_engine.AwaitingHumanRestart || (_engine.Phase == MatchPhase.SetPiece && (save || (against && _engine.ClearanceChance(0))))) && !_replaying;
            if (waiting == _restartHelpShown)
            {
                return;
            }

            _restartHelpShown = waiting;
            _hint.text = !waiting ? string.Empty
                : save ? Locale.Get("mx.help.save")
                : against ? Locale.Get("mx.help.corner_against")
                : kind == RestartKind.Corner ? Locale.Get("mx.help.corner")
                : _engine.CurrentRestart.Offside ? Locale.Get("mx.help.offside")
                : _engine.FreeKickToTake(0) ? Locale.Get("mx.help.freekick_aim")
                : kind == RestartKind.FreeKick ? Locale.Get("mx.help.freekick")
                : kind == RestartKind.Penalty ? Locale.Get("mx.shootout_help")
                : kind == RestartKind.GoalKick ? Locale.Get("mx.help.goalkick")
                : Locale.Get("mx.help.restart");
        }

        /// <summary>Minuto de un hecho para la placa: «23», «45+2» (tiempo agregado de la primera parte) o «90+1».</summary>
        private string MinuteLabel(MatchEvent e)
        {
            RulesConfig rules = _engine.Config.Rules;
            float regulation = e.Half <= 2 ? rules.MinutesPerHalf * Mathf.Max(1, e.Half) : 2f * rules.MinutesPerHalf + (e.Half - 2) * rules.ExtraTimeHalfMinutes;
            return e.Minute >= regulation
                ? ((int)regulation).ToString() + "+" + ((int)(e.Minute - regulation) + 1)
                : ((int)e.Minute + 1).ToString();
        }

        private void ShowPlate(string tag, Color tagColor, MatchEvent e)
        {
            string player = e.PlayerIndex >= 0 ? _engine.Players[e.PlayerIndex].Name : string.Empty;
            int team = e.PlayerIndex >= 0 ? _engine.Players[e.PlayerIndex].Team : e.Team;
            string teamName = ShortName(team == 0 ? _homeTeam : _awayTeam);
            _plate.Show(tag, tagColor, MinuteLabel(e) + "'   " + player.ToUpperInvariant() + "  ·  " + teamName,
                team == 0 ? _homeKit.Shirt : _awayKit.Shirt);
        }

        /// <summary>Cartel de alineaciones de la presentación: dos columnas con los titulares.</summary>
        private void BuildLineupCard(Transform parent)
        {
            Image card = UiKit.Panel(parent, "Alineaciones", new Vector2(960f, 520f), new Vector2(1100f, 760f), new Color(0.04f, 0.05f, 0.08f, 0.88f));
            _lineupCard = card.gameObject;
            _lineupHomeTitle = UiKit.Label(card.transform, "Local", new Vector2(280f, 700f), new Vector2(500f, 60f), string.Empty, 40, Color.white);
            _lineupAwayTitle = UiKit.Label(card.transform, "Visitante", new Vector2(820f, 700f), new Vector2(500f, 60f), string.Empty, 40, Color.white);
            for (int i = 0; i < LineupRows; i++)
            {
                float y = 620f - i * 54f;
                _lineupHome[i] = UiKit.Label(card.transform, "L" + i, new Vector2(280f, y), new Vector2(500f, 48f), string.Empty, 28, new Color(0.9f, 0.92f, 0.95f));
                _lineupAway[i] = UiKit.Label(card.transform, "V" + i, new Vector2(820f, y), new Vector2(500f, 48f), string.Empty, 28, new Color(0.9f, 0.92f, 0.95f));
            }

            _lineupCard.SetActive(false);
        }

        private void FillLineupCard()
        {
            _lineupHomeTitle.text = _homeTeam.Name.ToUpperInvariant();
            _lineupAwayTitle.text = _awayTeam.Name.ToUpperInvariant();
            int perTeam = _engine.PlayersPerTeam;
            for (int i = 0; i < LineupRows; i++)
            {
                _lineupHome[i].text = i < perTeam ? _engine.Teams[0].Players[i].Number + "  " + _engine.Teams[0].Players[i].Name : string.Empty;
                _lineupAway[i].text = i < perTeam ? _engine.Teams[1].Players[i].Number + "  " + _engine.Teams[1].Players[i].Name : string.Empty;
            }
        }

        private void StartReplay()
        {
            int wanted = (int)(ReplaySeconds * _engine.Config.TickRate);
            _replayLength = Math.Min(wanted, _historyCount);
            if (_replayLength < 2)
            {
                return;
            }

            // La repetición termina en el momento del gol (no en el festejo que vino después).
            int end = _goalHead;
            int sinceGoal = (_historyHead - end + _history.Length) % _history.Length;
            _replayLength = Math.Min(_replayLength, _historyCount - sinceGoal);
            if (_replayLength < 2)
            {
                return;
            }

            _bannerTimer = 0f;
            _banner.text = string.Empty;
            _goalBrush.gameObject.SetActive(false); // si se cortó el festejo con un toque, el «¡GOOOL!» quedaba tapando la repetición
            _replayStart = (end - _replayLength + _history.Length) % _history.Length;
            int cuts = _history[(end - 1 + _history.Length) % _history.Length].CutCount;
            while (_replayLength > 2 && _history[_replayStart].CutCount != cuts)
            {
                _replayStart = (_replayStart + 1) % _history.Length; // gol de córner: empieza con el pateador en la pelota, no en la jugada anterior
                _replayLength--;
            }

            _replayCursor = 0f;
            _replayPass = 0;
            _replayPasses = _engine.Pitch.Config.Walls ? 1 : 2;
            _replaying = true;
            _view.SetReplayAngle(0, _history[(end - 1 + _history.Length) % _history.Length].BallX);
            _hint.text = Locale.Get("mx.replay_hint");
            _nameTags.Hide();
            _controls.SetActive(false); // repetición limpia, como en la televisión: sin botones táctiles
            _playerHud.SetVisible(false);
        }

        private void PlayReplay(float deltaTime, MatchInput input)
        {
            bool skip = input.Pass || input.Shoot || input.Slide || input.Switch || input.Clear || TappedThisFrame();
            _replayCursor += deltaTime * _engine.Config.TickRate * ReplaySpeed;
            int i = (int)_replayCursor;
            if (!skip && i >= _replayLength - 1 && _replayPass + 1 < _replayPasses)
            {
                // Segunda pasada con el otro ángulo: la cámara a ras del césped, detrás del arco.
                _replayPass++;
                _replayCursor = 0f;
                i = 0;
                int end = (_replayStart + _replayLength - 1) % _history.Length;
                _view.SetReplayAngle(_replayPass, _history[end].BallX);
            }

            if (skip || i >= _replayLength - 1)
            {
                _replaying = false;
                _view.SetReplayAngle(-1, 0f);
                _view.SnapCamera(); // vuelve de golpe a la cámara de juego (sin arrastrar la de la repetición)
                _accumulator = 0f;
                _previous.CopyFrom(_engine);
                _current.CopyFrom(_engine);
                _hint.text = string.Empty;
                _playerHud.SetVisible(!Automatic);
                ApplyControlsVisibility(); // vuelven los botones táctiles
                return;
            }

            MatchSnapshot a = _history[(_replayStart + i) % _history.Length];
            MatchSnapshot b = _history[(_replayStart + i + 1) % _history.Length];
            _view.Render(a, b, _replayCursor - i, -1, -1, deltaTime * ReplaySpeed);
            _audio.UpdateCrowd(1f, deltaTime);
        }

        /// <summary>Primer toque de este fotograma en el área de diseño, o null.</summary>
        private void RefreshCameraButton()
        {
            if (_cameraButton != null)
            {
                _cameraButton.Label.text = CareerText.Format("mx.camera_button", GameSettings.CameraLabel(_settings.CameraMode));
            }
        }

        private const float TakerChipWidth = 520f, TakerChipHeight = 66f, TakerChipDrop = 84f; // debajo de la línea de ayuda
        private static readonly Vector2 TakerChipAtPenalty = new Vector2(330f, 760f); // en el penal, a la izquierda: abajo de la ayuda está el arco
        private UiButton _takerChip;
        private MatchPlayer _takerShown;

        /// <summary>Tu tiro libre, córner o penal espera: un cartel dice quién patea y, al tocarlo (o con CAMBIAR), pasa al siguiente.</summary>
        private void UpdateTakerChip(bool switchPressed)
        {
            bool visible = !_paused && !_replaying && !Automatic && _engine.CanChangeTaker(0);
            _takerChip.SetVisible(visible);
            if (!visible)
            {
                _takerShown = null;
                return;
            }

            Vector2? tap = FirstTap();
            if (switchPressed || (tap.HasValue && _takerChip.Contains(tap.Value)))
            {
                _tape.NextTaker();
            }

            if (_takerShown != _engine.Taker)
            {
                _takerShown = _engine.Taker;
                _takerChip.Place(_view.PenaltyView ? TakerChipAtPenalty : new Vector2(960f, HintHeight - TakerChipDrop), new Vector2(TakerChipWidth, TakerChipHeight));
                _takerChip.Label.text = string.Format(Locale.Get("mx.taker"), _takerShown.Number, PlayerLabels.Surname(_takerShown.Name).ToUpperInvariant());
            }
        }

        // Botón de cámara arriba a la derecha: aparece en juego (no en la presentación, la repetición ni la pausa) y abre el panel de cámara.
        private void UpdateCameraButton()
        {
            bool visible = !_paused && !_replaying && _celebrationTimer <= 0f && _introTimer <= 0f && !_presentation.Running && !_view.TeamIntroRunning && !_view.Closing && !_benchmark;
            _cameraButton.SetVisible(visible);
            if (!visible)
            {
                return;
            }

            // Pegado al botón DT, sea cual sea el ancho de la pantalla.
            Vector2 place = _controls.TopBar - UiKit.AreaOffset - new Vector2(CameraButtonGap + CameraButtonWidth * 0.5f, 0f);
            if (place != _cameraButton.Center)
            {
                _cameraButton.Place(place, new Vector2(CameraButtonWidth, CameraButtonHeight));
            }

            Vector2? tap = FirstTap();
            if (tap.HasValue && _cameraButton.Contains(tap.Value))
            {
                OpenCameraPanel(false);
            }
        }

        private Vector2? FirstTap()
        {
            for (int i = 0; i < _pointers.Count; i++)
            {
                if (_pointers.Pointers[i].Phase == PointerPhase.Began)
                {
                    return UiKit.ToArea(_pointers.Pointers[i].Position);
                }
            }

            return null;
        }

        private bool TappedThisFrame()
        {
            for (int i = 0; i < _pointers.Count; i++)
            {
                if (_pointers.Pointers[i].Phase == PointerPhase.Began)
                {
                    return true;
                }
            }

            return false;
        }

        private const float ScoreboardWidth = 600f;
        private ClubCrest _homeCrest, _awayCrest;
        private const float ScoreboardHeight = 58f;
        private static float ScoreboardMargin => ViewTuning.Current.Hud.ScoreboardMargin;

        private RectTransform _scoreboard;
        private readonly CardBadges _cards;
        private readonly Image _tiePanel;
        private readonly Text _tieLabel;
        private TieScore _tie;

        internal void ShowTie(TieScore tie)
        {
            _tie = tie;
            _tiePanel.gameObject.SetActive(tie.Visible);
            if (tie.Visible) _tieLabel.text = tie.Format(_shownHome, _shownAway);
        }
        private bool _cardShown; // los botones están guardados por la toma de una tarjeta
        private Image _weatherTint;
        private static readonly Color CloudyTint = new Color(0.32f, 0.38f, 0.48f, 0.16f), RainTint = new Color(0.1f, 0.16f, 0.26f, 0.34f), NightTint = new Color(0.02f, 0.05f, 0.16f, 0.2f);
        private const float RainChance = 0.2f, CloudChance = 0.25f, NightChance = 0.15f; // clima «al azar» de los amistosos
        private Rect _scoreboardSafeArea;
        private bool _scoreboardWanted;

        /// <summary>Recoloca el marcador dentro de la zona segura si cambió (muesca a la izquierda o a la derecha según el giro).</summary>
        private void PlaceScoreboard()
        {
            if (_scoreboard != null && _scoreboard.gameObject.activeSelf != (_scoreboardWanted && !_tacticsPanel.Visible && !InReport))
            {
                _scoreboard.gameObject.SetActive(!_scoreboard.gameObject.activeSelf); // el plantel ocupa toda la altura: el marcador le taparía el título
            }

            if (_scoreboard == null || Screen.safeArea == _scoreboardSafeArea)
            {
                return;
            }

            _scoreboardSafeArea = Screen.safeArea;
            _scoreboard.anchoredPosition = new Vector2(UiKit.SafeLeft + ScoreboardMargin, -(UiKit.SafeTop + ScoreboardMargin));
        }

        /// <summary>Contenedor del marcador anclado a la esquina superior izquierda de la pantalla real.</summary>
        private static RectTransform ScoreboardRoot(Transform parent)
        {
            var go = new GameObject("Marcador", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(ScoreboardWidth, ScoreboardHeight);
            rect.anchoredPosition = new Vector2(ScoreboardMargin, -ScoreboardMargin);
            return rect;
        }

        /// <summary>Boca Juniors (por nombre): activa los cánticos de su hinchada.</summary>
        private static CrowdStyle CrowdOf(TeamDefinition host) => IsBoca(host) ? CrowdStyle.Boca : TeamCatalog.IsEuropean(host) ? CrowdStyle.Europe : CrowdStyle.SouthAmerica;

        private static bool IsBoca(TeamDefinition team) => team != null && team.Name == BocaName;

        private static string ShortName(TeamDefinition team) => !string.IsNullOrEmpty(team.ShortName)
            ? team.ShortName.ToUpperInvariant()
            : team.Name.Substring(0, Math.Min(3, team.Name.Length)).ToUpperInvariant();

        private static string[] BuildClockTexts()
        {
            var texts = new string[ClockMaxMinutes * 60 + 60];
            for (int i = 0; i < texts.Length; i++)
            {
                texts[i] = (i / 60).ToString("00") + ":" + (i % 60).ToString("00");
            }

            return texts;
        }

        private static string ClockText(int second) => ClockTexts[Mathf.Clamp(second, 0, ClockTexts.Length - 1)];

        /// <summary>Pausa el partido si está en juego (por ejemplo, al salir de la aplicación o con el botón atrás).</summary>
        public void PauseIfPlaying()
        {
            if (_engine != null && !_paused && !_engine.IsFinished)
            {
                SetPaused(true);
            }
        }

        private bool HasBocaWelcome()
        {
            TeamDefinition host = _hostIsSecondTeam ? _awayTeam : _homeTeam;
            TeamDefinition guest = _hostIsSecondTeam ? _homeTeam : _awayTeam;
            if (host?.Name != "Boca Juniors") return false;
            if (guest?.Name == "River Plate") return true;
            if (_bookmark != null && Football.Core.Career.CareerSession.IsPreSeason(_bookmark.FixtureId)) return false;
            return _knockout || TeamCatalog.Database.RivalryBetween(host.Name, guest?.Name) >= RivalryLevel.Derby
                || TitleWith?.Invoke(3, 0, 0, 0) != null || TitleWith?.Invoke(0, 3, 0, 0) != null;
        }

        private EntranceShot? _entranceShot;
        private int _entranceLine = -1;
        private bool _tossShown;

        /// <summary>Sonido de la entrada, a cada corte: la cancha apagada y los tapones en la manga, el estallido al salir y una ovación cuando presentan al local y en la arenga.</summary>
        private void EntranceSound()
        {
            EntranceShot shot = _view.EntranceShotNow;
            if (_entranceShot != shot)
            {
                _entranceShot = shot;
                bool inside = EntranceScript.Inside(shot);
                _audio.Muffle = inside ? ViewTuning.Current.Entrance.TunnelVolume : 1f;
                if (inside || shot == EntranceShot.Boots)
                {
                    _audio.Studs();
                }

                if (_view.EntranceWelcome)
                {
                    _audio.Welcome(1f);
                }
                else if (shot == EntranceShot.Huddle || shot == EntranceShot.Photo)
                {
                    _audio.React(ReactStrong, false);
                }
            }

            if (_view.TossDecided && !_tossShown)
            {
                _tossShown = true;
                int kickoff = _engine.FirstKickoff;
                _plate.Show(Locale.Get("match.toss"), UiTheme.Gold, string.Format(Locale.Get("match.kicks_off"), (kickoff == 0 ? _homeTeam : _awayTeam).Name),
                    (kickoff == 0 ? _homeKit : _awayKit).Shirt);
            }

            if (_view.IntroPresenting && _view.IntroGroupTeam != _entranceLine)
            {
                _entranceLine = _view.IntroGroupTeam;
                if ((_entranceLine == 0) != _hostIsSecondTeam)
                {
                    _audio.React(ReactMedium, false);
                }
            }
        }

        /// <summary>Capitán de un equipo: el jugador de campo con más temple y mejores decisiones (encabeza la fila y va al sorteo).</summary>
        /// <param name="setup">Los once.</param>
        /// <returns>Posición dentro del equipo.</returns>
        private static int CaptainOf(MatchTeamSetup setup)
        {
            int best = 0;
            float most = -1f;
            for (int k = 1; k < setup.Players.Length; k++)
            {
                AttributeSet a = setup.Players[k].Attributes;
                float lead = a[AttributeId.Composure] + a[AttributeId.Decisions];
                if (lead > most)
                {
                    most = lead;
                    best = k;
                }
            }

            return best;
        }

        /// <summary>Contorno oscuro para que un aviso se lea también sobre el público y el césped.</summary>
        private static void Readable(Text label)
        {
            var outline = label.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
            outline.effectDistance = new Vector2(2.5f, -2.5f);
        }

        /// <summary>Camisetas titular y suplente de un club (los colores del público de su estadio).</summary>
        private static KitColors[] HostKits(TeamDefinition team) => new[] { KitColors.From(team.Home), KitColors.From(team.Away) };

        /// <summary>Clima de un amistoso: el elegido en los ajustes del partido o, con «al azar», uno según el sorteo de la semilla.</summary>
        private MatchWeather PickWeather(IRandom rng)
        {
            if (_settings.Weather > 0)
            {
                return (MatchWeather)(_settings.Weather - 1);
            }

            float roll = rng.NextFloat();
            return roll < RainChance ? MatchWeather.Rain : roll < RainChance + CloudChance ? MatchWeather.Cloudy : roll < RainChance + CloudChance + NightChance ? MatchWeather.Night : MatchWeather.Sunny;
        }

        private void SetPaused(bool paused)
        {
            if (!paused)
            {
                _tacticsPanel.Hide();
                _report?.Hide();
                _quickPanel.SetActive(false);
                _cameraPanel.Hide();
                _pauseNote.text = string.Empty;
            }

            _paused = paused;
            _playerHud.Clear(); // detrás del menú no queda la barra de energía
            if (!paused)
            {
                _controls.IgnoreHeldButtons(); // el ✕ que tocó REANUDAR no debe salir como pase al soltarlo
                _card.Hide();
                if (_engine != null && _engine.AwaitingSecondHalf)
                {
                    _tape.StartSecondHalf(); // sale del descanso: los equipos se acomodan para el saque del medio
                    _plate.Show(Locale.Get("match.second_half"), new Color(0.3f, 0.75f, 1f),
                        string.Format(Locale.Get("match.kicks_off"), ShortName(_engine.FirstKickoff == 0 ? _awayTeam : _homeTeam)), Color.white);
                }
            }
            AudioListener.pause = paused;
            if (paused)
            {
                _controls.ReleaseAll();
            }

            _pausePanel.SetActive(paused);
            _banner.enabled = !paused; // «FIN DEL PRIMER TIEMPO» se leía detrás del menú, encima del título de la charla
            _hint.gameObject.SetActive(!paused); // la ayuda se leía detrás del panel de táctica
            SetPauseBaseVisible(true);
            if (paused && _stallShown)
            {
                _stallShown = false;
                _warning.text = string.Empty; // el aviso nunca queda dibujado sobre la pausa
            }

            if (paused || _replaying || _celebrationTimer > 0f)
            {
                _controls.SetActive(false); // al salir de la pausa en plena repetición, los botones siguen ocultos
            }
            else
            {
                ApplyControlsVisibility();
            }

            RefreshPauseLabels();
        }

        /// <summary>Abre el panel de cámara con el partido detenido y la cancha a la vista.</summary>
        /// <param name="fromPause">Se abrió desde la pausa: al cerrarlo se vuelve a ella; si no, se sigue jugando.</param>
        private void OpenCameraPanel(bool fromPause)
        {
            _cameraFromPause = fromPause;
            if (!fromPause)
            {
                SetPaused(true);
                _cameraButton.SetVisible(false);
            }

            _pausePanel.SetActive(false);
            _nameTags.Hide();
            _cameraPanel.Show(_settings);
        }

        private void UpdateCameraPanel()
        {
            bool closing = false;
            for (int i = 0; i < _pointers.Count; i++)
            {
                PointerState p = _pointers.Pointers[i];
                if (p.Phase == PointerPhase.Ended)
                {
                    _settings.Save(); // al soltar, no en cada paso del arrastre
                    continue;
                }

                if (_cameraPanel.Touch(UiKit.ToArea(p.Position), p.Phase == PointerPhase.Began, _settings, out bool done))
                {
                    ApplyCamera();
                }

                closing |= done;
            }

            _view.PreviewCamera(Time.unscaledDeltaTime);
            if (closing)
            {
                CloseCameraPanel();
            }
        }

        private void CloseCameraPanel()
        {
            _settings.Save();
            _cameraPanel.Hide();
            if (!_cameraFromPause)
            {
                SetPaused(false);
                return;
            }

            _pausePanel.SetActive(true);
            SetPauseBaseVisible(true);
            RefreshPauseLabels();
        }

        /// <summary>Lleva a la vista el tipo y la distancia de cámara elegidos (la prueba de rendimiento usa siempre la distancia original, para poder comparar).</summary>
        private void ApplyCamera()
        {
            _view?.SetCameraMode(_settings.CameraMode);
            _view?.SetCameraDistance(_benchmark ? 1f : _settings.CameraDistanceFactor);
            RefreshCameraButton();
        }

        /// <summary>Abre la revisión de la jugada sobre lo guardado en la historia (el partido sigue en pausa).</summary>
        private void OpenReview()
        {
            if (_historyCount < 2)
            {
                return; // todavía no se jugó nada que revisar
            }

            int count = _engine.Players.Length;
            if (_reviewLabels == null || _reviewLabels.Length != count)
            {
                _reviewLabels = new string[count];
            }

            for (int i = 0; i < count; i++)
            {
                MatchPlayer pl = _engine.Players[i];
                _reviewLabels[i] = pl.Number + "  " + pl.Name + "  ·  " + ShortName(pl.Team == 0 ? _homeTeam : _awayTeam);
            }

            _pausePanel.SetActive(false);
            _nameTags.Hide();
            _review.Open(_history, _historyHead, _historyCount, _engine.Config.TickRate, _view, _reviewLabels);
        }

        /// <summary>Cierra la revisión: vuelve la pausa y el campo se dibuja otra vez en el presente.</summary>
        private void CloseReview()
        {
            _review.Close();
            _view.Render(_current, _current, 0f, -1, -1, 0f);
            _pausePanel.SetActive(true);
            SetPauseBaseVisible(true);
            RefreshPauseLabels();
        }

        private bool TalkTapped(Vector2 point, out int talk)
        {
            for (talk = 0; talk < _talkButtons.Length; talk++)
            {
                if (_talkButtons[talk].Root.activeSelf && _talkButtons[talk].Contains(point))
                {
                    return true;
                }
            }

            return false;
        }

        private bool _pauseBaseShown = true;

        private void SetPauseBaseVisible(bool visible)
        {
            bool changed = visible != _pauseBaseShown;
            _pauseBaseShown = visible;
            if (visible && changed)
            {
                RefreshPauseLabels(); // vuelve la pantalla base: la charla reaparece si corresponde
            }

            if (!visible)
            {
                _comparison.Hide();
                _talkTitle.gameObject.SetActive(false);
                for (int i = 0; i < _talkButtons.Length; i++)
                {
                    _talkButtons[i].SetVisible(false);
                }
            }

            for (int i = 0; i < _pauseBase.Length; i++)
            {
                if (_pauseBase[i].activeSelf != visible)
                {
                    _pauseBase[i].SetActive(visible);
                }
            }

            _reportButton.SetVisible(visible && !IsPractice && _engine != null && !_engine.IsFinished && !_engine.ShootoutActive);
            if (IsPractice)
            {
                _squadButton.SetVisible(false); // sin cambios ni órdenes en el entrenamiento
                _shoutButton.SetVisible(false);
            }
        }

        /// <summary>Guarda el informe del benchmark en el almacenamiento de la aplicación (para copiarlo desde el celular).</summary>
        private static void SaveBenchmarkReport(string text)
        {
            try
            {
                string path = System.IO.Path.Combine(Application.persistentDataPath, BenchmarkReportFile);
                System.IO.File.WriteAllText(path, DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "\n" + text);
                Debug.Log("Football: informe del benchmark guardado en " + path);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Football: no se pudo guardar el informe del benchmark (" + e.Message + ")");
            }
        }

        private void ApplyControlsVisibility()
        {
            bool presenting = _presentation.Running || _view != null && (_view.TeamIntroRunning || _view.Closing); // las presentaciones van limpias, como en la televisión
            _scoreboardWanted = !presenting;
            _scoreboard.gameObject.SetActive(!presenting);
            if (Automatic || !_settings.ScreenButtons || presenting || _cardShown)
            {
                _controls.ShowPauseOnly(); // en el ordenador se juega con el teclado: solo queda el botón de pausa (Ajustes → Controles lo vuelve a mostrar todo)
            }
            else
            {
                _controls.SetActive(true);
            }
        }

        /// <summary>Un toque en un selector segmentado de mentalidad o presión lo aplica al instante.</summary>
        private bool TacticOptionTapped(Vector2 point)
        {
            TeamState own = _engine.Teams[0];
            for (int i = 0; i < _mentalityOptions.Length; i++)
            {
                if (_mentalityOptions[i].Contains(point))
                {
                    _tape.SetTactics((Mentality)(i - 2), own.Pressing);
                    return true;
                }
            }

            for (int i = 0; i < _pressingOptions.Length; i++)
            {
                if (_pressingOptions[i].Contains(point))
                {
                    _tape.SetTactics(own.Mentality, (PressLevel)(i - 1));
                    return true;
                }
            }

            return false;
        }

        private void RefreshPauseLabels()
        {
            if (_engine != null)
            {
                TeamState own = _engine.Teams[0];
                for (int i = 0; i < _mentalityOptions.Length; i++)
                {
                    bool on = i == (int)own.Mentality + 2;
                    _mentalityOptions[i].Background.color = on ? UiTheme.Selected : UiTheme.Button;
                    _mentalityOptions[i].Label.color = on ? UiTheme.AccentStrong : UiTheme.TextDim;
                }

                for (int i = 0; i < _pressingOptions.Length; i++)
                {
                    bool on = i == (int)own.Pressing + 1;
                    _pressingOptions[i].Background.color = on ? UiTheme.Selected : UiTheme.Button;
                    _pressingOptions[i].Label.color = on ? UiTheme.AccentStrong : UiTheme.TextDim;
                }

                _shoutButton.Label.text = own.Shout != TouchlineShout.None
                    ? string.Format(Locale.Get("mx.shouting"), ShoutLabels[(int)own.Shout])
                    : string.Format(Locale.Get("mx.shout"), ShoutLabels[_shoutChoice]);
                bool talk = _engine.InHalfTimeBreak && !own.TalkGiven;
                if (_paused && _pauseBaseShown && !talk && !IsPractice && !_engine.ShootoutActive)
                    _comparison.Show(own, _engine.Teams[1]);
                else
                    _comparison.Hide();
                _talkTitle.gameObject.SetActive(talk);
                for (int i = 0; i < _talkButtons.Length; i++)
                {
                    _talkButtons[i].SetVisible(talk);
                }
            }
        }

        private void HandlePauseInput()
        {
            if (_card.Visible)
            {
                // Ficha abierta: cualquier toque la cierra.
                if (FirstTap().HasValue)
                {
                    _card.Hide();
                }

                return;
            }

            if (_tacticsPanel.Visible && _hold.Update(_pointers, Time.unscaledDeltaTime, out Vector2 held))
            {
                PlayerCardInfo info = _tacticsPanel.CardAt(held);
                if (info != null)
                {
                    _card.Show(info);
                    return;
                }
            }

            for (int i = 0; i < _pointers.Count; i++)
            {
                PointerState p = _pointers.Pointers[i];
                if (p.Phase != PointerPhase.Began)
                {
                    continue;
                }

                Vector2 point = UiKit.ToArea(p.Position);
                if (InReport)
                {
                    CoachReport.Action action = _report.Tap(point, _engine, _tape);
                    if (action != CoachReport.Action.Stay)
                    {
                        _report.Hide();
                        if (action == CoachReport.Action.Squad)
                            _tacticsPanel.Show(_engine, _tape, _homeKit.Shirt);
                        else
                            SetPauseBaseVisible(true);
                    }
                    return;
                }

                if (_tacticsPanel.Visible)
                {
                    _tacticsPanel.Tap(point);
                    if (_tacticsPanel.BackRequested)
                    {
                        _tacticsPanel.Hide();
                        RefreshPauseLabels();
                        SetPauseBaseVisible(true); // antes las opciones no volvían hasta el toque siguiente
                    }

                    continue;
                }

                if (_leavePanel.activeSelf)
                {
                    AnswerLeave(point);
                    return;
                }

                bool submenu = _quickPanel.activeSelf || _tacticsPanel.Visible;
                SetPauseBaseVisible(!submenu);
                if (_quickPanel.activeSelf)
                {
                    if (_quickBack.Contains(point))
                    {
                        _quickPanel.SetActive(false);
                        SetPauseBaseVisible(true);
                    }
                    else if (_quickList.Tap(point, _settings))
                    {
                        ApplyLiveSettings();
                    }

                    continue;
                }

                if (_pauseCamera.Contains(point) && _engine != null)
                {
                    OpenCameraPanel(true);
                    return; // el mismo toque no debe seguir en la pausa ya oculta
                }

                if (_quick.Contains(point))
                {
                    _quickPanel.SetActive(true);
                    SetPauseBaseVisible(false);
                    _quickList.Show(_settings, SettingCategory.Graphics, true);
                }
                else if (!IsPractice && _shoutButton.Contains(point) && _engine != null)
                {
                    _tape.Shout((TouchlineShout)_shoutChoice);
                    ShowCoach(string.Format(Locale.Get("mx.shoutbanner"), ShoutLabels[_shoutChoice]));
                    _shoutChoice = _shoutChoice % (ShoutLabels.Length - 1) + 1;
                    RefreshPauseLabels();
                }
                else if (TalkTapped(point, out int talk) && _engine != null)
                {
                    _tape.GiveTeamTalk((TeamTalk)talk, out TalkReaction reaction);
                    ShowCoach(string.Format(Locale.Get("mx.talkbanner"), TalkLabels[talk],
                        Locale.Get(reaction == TalkReaction.Positive ? "mx.talk.pos" : reaction == TalkReaction.Negative ? "mx.talk.neg" : "mx.talk.none")));
                    RefreshPauseLabels();
                }
                else if (_reportButton.Contains(point) && _engine != null)
                {
                    SetPauseBaseVisible(false);
                    // El mapa tiene muchos elementos. Solo se crean si se abre el informe.
                    if (_report == null) _report = new CoachReport(_pausePanel.transform, ShoutLabels);
                    string aggregate = _tie.Visible ? _tie.Format(_shownHome, _shownAway, _hostIsSecondTeam) : null;
                    _report.Show(_engine, aggregate);
                    return;
                }
                else if (!IsPractice && _squadButton.Contains(point) && _engine != null)
                {
                    _tacticsPanel.Show(_engine, _tape, _homeKit.Shirt);
                    SetPauseBaseVisible(false);
                }
                else if (_resume.Contains(point))
                {
                    SetPaused(false);
                }
                else if (_reviewButton.Contains(point) && _engine != null)
                {
                    OpenReview();
                }
                else if (_quit.Contains(point) && _bookmark != null && !_engine.IsFinished)
                {
                    _leaveNote.text = Locale.Get(_bookmark.Mode == BookmarkMode.Career || _bookmark.Mode == BookmarkMode.Tournament ? "mx.leave.note_career" : "mx.leave.note_friendly");
                    _leavePanel.SetActive(true);
                    _leavePanel.transform.SetAsLastSibling();
                    return;
                }
                else if (_quit.Contains(point))
                {
                    Leave(false);
                }
                else if (_engine != null && TacticOptionTapped(point))
                {
                    RefreshPauseLabels();
                }
            }
        }

        // Salir de un partido en juego: antes lo perdía (o lo simulaba) sin preguntar.
        private void AnswerLeave(Vector2 point)
        {
            if (_leaveSave.Contains(point))
            {
                SaveProgress();
                Leave(true);
            }
            else if (_leaveQuit.Contains(point))
            {
                Leave(false);
            }
            else if (_leaveStay.Contains(point))
            {
                _leavePanel.SetActive(false);
            }
        }

        private void Leave(bool pending)
        {
            _leavePanel.SetActive(false);
            SetPaused(false);
            LeftPending = pending;
            QuitRequested = true;
        }

        // ---- Calidad automática ---------------------------------------------------------------------------------------------

        private readonly PerformanceGovernor _governor = new PerformanceGovernor();

        /// <summary>Empieza a regular la carga gráfica con lo que se aprendió en el partido anterior (también en la prueba de rendimiento: mide lo mismo que se juega; sin regular en las vistas de la galería).</summary>
        private void StartLoadControl()
        {
            bool control = _settings.AutoQuality && !_spectator;
            AimRate();
            // El escalón aprendido nunca arranca en el que adelgaza el público (versiones anteriores lo guardaban y dejaban las tribunas a medias).
            int startStep = Mathf.Min(_settings.LoadStep, GraphicsQuality.ThinCrowdStep - 1);
            _governor.Reset(control ? startStep : 0, control ? Mathf.Min(_settings.LoadFloor, GraphicsQuality.ThinCrowdStep - 1) : 0);
            ApplyLoadStep(_governor.Step);
        }

        /// <summary>Aplica un escalón de carga: baja la escala de render, el suavizado, las sombras proyectadas y el público (ver <see cref="GraphicsQuality"/>).</summary>
        private void ApplyLoadStep(int step)
        {
            GraphicsQuality.SetLoad(step);
            Materials.SetPlanarShadows(_settings.Quality > 0 && step < GraphicsQuality.ShadowOffStep);
            _view?.ApplyLoad(step);
        }

        private const int FastLoadStep = 2;          // para sostener 60 se resigna hasta acá (resolución, suavizado y sombra proyectada); más, se nota demasiado
        private const float FastProofSeconds = 120f; // jugado este tiempo a 60, el dispositivo puede

        /// <summary>El regulador trabaja si puede tocar la calidad o si le toca elegir el ritmo.</summary>
        private bool LoadControl => !_spectator && (_settings.AutoQuality || _governor.FallbackFps > 0f && !_governor.FellBack);

        /// <summary>Le dice al regulador qué ritmo buscar y a cuál pasar si no llega.</summary>
        private void AimRate()
        {
            _governor.TargetFps = _settings.TargetFps;
            _governor.FallbackFps = _settings.AutoFps && _settings.TargetFps > GameSettings.SteadyFps ? GameSettings.SteadyFps : 0f;
            _governor.FallbackStep = _settings.AutoQuality ? FastLoadStep : 0;
        }

        /// <summary>El automático no llegó a 60: el resto del partido va a 30 parejos, y a la segunda vez seguida deja de intentarlo.</summary>
        private void SettleForSteady()
        {
            _settings.Steady = true;
            _settings.FastMisses++;
            Application.targetFrameRate = _settings.TargetFps;
            if (_benchmark)
            {
                _debug.Reset(); // la prueba informa el ritmo con el que se queda
                _benchmarkStart = Time.realtimeSinceStartup;
                _frameCounter = 0;
            }
        }

        private void OnLoadStepChanged()
        {
            if (_governor.FellBack && !_settings.Steady)
            {
                SettleForSteady();
            }

            ApplyLoadStep(_governor.Step);
            _settings.LoadStep = Mathf.Min(_governor.Step, GraphicsQuality.ThinCrowdStep - 1);   // el público no se adelgaza de un partido al siguiente
            _settings.LoadFloor = Mathf.Min(_governor.Floor, GraphicsQuality.ThinCrowdStep - 1);
            _settings.Save();
        }

        /// <summary>Líneas del panel de depuración con la calidad, la carga gráfica y el público.</summary>
        private void AppendLoadStatus(StringBuilder b)
        {
            b.Append("Calidad ").Append(GraphicsQuality.Level).Append(_settings.AutoQuality ? "  auto, paso " : "  fija, paso ").Append(GraphicsQuality.LoadStep)
                .Append("  medido ").Append(_governor.AverageMs.ToString("F1")).Append(" ms\n");
            b.Append("Render ").Append(Mathf.RoundToInt(GraphicsQuality.RenderScaleNow * 100f)).Append(" %  MSAA ").Append(GraphicsQuality.SamplesNow)
                .Append("x  sombras ").Append(Materials.PlanarShadowsEnabled ? "sí" : Materials.SoftShadowsEnabled ? Locale.Get("perf.soft_shadows") : "no").Append('\n');
            if (_view != null)
            {
                b.Append("Público ").Append(_view.CrowdFans).Append(" figuras (").Append(_view.CrowdVisiblePercent).Append(" %), ").Append(_view.CrowdTriangles / 1000)
                    .Append(" mil tri, detalle ").Append(_view.CrowdDetail).Append(_view.CrowdBounceOnGpu ? ", rebote GPU" : ", rebote CPU").Append('\n');
                b.Append("Estadio fijo ").Append(_view.StaticTriangles / 1000).Append(" mil tri\n");
            }
        }

        /// <summary>Aplica los ajustes que se pueden cambiar sin salir del partido.</summary>
        private void ApplyLiveSettings()
        {
            SettingsCatalog.Apply(_settings);
            AimRate();
            if (!_settings.AutoQuality && GraphicsQuality.LoadStep != 0)
            {
                _governor.Reset(0, 0);
                ApplyLoadStep(0); // al apagar la calidad automática vuelve el perfil completo
            }

            _controls.Layout(_settings.LeftHanded, _settings.BigButtons);
            if (_view != null)
            {
                _view.ButtonsOnLeft = _settings.LeftHanded;
            }

            for (int i = 0; i < _settings.ShoutSlots.Length; i++)
            {
                _controls.SetOrder(i, _settings.ShoutSlots[i] == 0 ? "—" : ShoutLabels[_settings.ShoutSlots[i]]);
            }

            _controls.SetStyle(GameSettings.Opacities[_settings.ButtonOpacity], _settings.FixedJoystick);
            float[] deadZones = ViewTuning.Current.Controls.DeadZones;
            _controls.SetDeadZone(deadZones[Mathf.Clamp(_settings.DeadZone, 0, deadZones.Length - 1)]);
            _debug.SetVisible(_settings.ShowDebug || _benchmark);
            if (_engine != null)
            {
                _tape.SetPassAssist(GameSettings.AssistValues[_settings.PassAssist]);
            }

            ApplyCamera(); // la vista táctica usa la cámara elegida (antes quedaba fija desde arriba)
        }

        /// <summary>Sin persona al mando (benchmark o vista táctica): no hay controles, apuntado ni indicadores de jugador.</summary>
        private bool Automatic => _benchmark || _spectator;

        /// <summary>El partido necesita un puntero (pausa, vista táctica o final), así que el mando maneja el cursor en vez del jugador.</summary>
        public bool WantsCursor => _paused || Automatic || (_engine != null && _engine.IsFinished);
    }
}
