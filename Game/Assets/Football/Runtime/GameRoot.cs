using Football.Core.Career;
using Football.Core.Data;
using Football.Core.MatchCore;
using Football.Core.Domain;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Raíz del juego: recorrido entre pantallas (menú principal → equipos → alineación → ajustes → partido → resultado)
    /// y ajustes del dispositivo.
    /// </summary>
    public sealed class GameRoot : MonoBehaviour
    {
        private enum State { MainMenu, Teams, Lineup, KitEditor, MatchSetup, Settings, Controls, Rosters, Match, Result, Career, Gallery, Practice }

        private readonly PointerInput _pointers = new PointerInput();
        private GameSettings _settings;
        private FriendlySetup _friendly;
        private MainMenuScreen _mainMenu;
        private TeamSelectScreen _teams;
        private LineupScreen _lineup;
        private KitEditorScreen _kitEditor;
        private MatchSetupScreen _matchSetup;
        private SettingsScreen _settingsScreen;
        private ControlsScreen _controlsScreen;
        private RostersScreen _rostersScreen;
        private GalleryScreen _gallery;
        private PracticeScreen _practice;
        private MatchScreen _match;
        private ResultScreen _result;
        private State _state;
        private LoadingScreen _loading;
        private ResumePrompt _resume; // al abrir el juego: quedó un partido a medias
        private bool _lastWasBenchmark;
        private bool _indoor;
        private GameAudio _audio;
        private readonly TitleStage _title = new TitleStage();
        private CareerController _career;
        private bool _galleryMatch; // el partido en curso es una vista del estadio abierta desde la galería de calidad
        private bool _careerMatch; // el partido en curso (y su resultado) es del modo carrera o del torneo

        /// <summary>Cámara única del juego fuera del partido (menús); el partido la apaga mientras usa la suya.</summary>
        public static Camera MenuCamera { get; private set; }

        private void Awake()
        {
            _settings = GameSettings.Load();
            _friendly = new FriendlySetup(_settings);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = _settings.TargetFps;
            // Horizontal hacia cualquiera de los dos lados (el teléfono puede girarse), nunca vertical.
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.AutoRotation;
            PrepareScene();
            SettingsCatalog.Apply(_settings);

            _mainMenu = new MainMenuScreen(transform, _pointers);
            _teams = new TeamSelectScreen(transform, _pointers, _friendly);
            _lineup = new LineupScreen(transform, _pointers, _friendly);
            _kitEditor = new KitEditorScreen(transform, _pointers);
            _matchSetup = new MatchSetupScreen(transform, _pointers, _settings, _friendly);
            _settingsScreen = new SettingsScreen(transform, _pointers, _settings);
            _controlsScreen = new ControlsScreen(transform, _pointers);
            _rostersScreen = new RostersScreen(transform, _pointers);
            _gallery = new GalleryScreen(transform, _pointers);
            _practice = new PracticeScreen(transform, _pointers);
            _audio = new GameAudio(gameObject, _settings);
            _match = new MatchScreen(transform, _pointers, _settings, _audio);
            _result = new ResultScreen(transform, _pointers);
            _career = new CareerController(new CareerScreen(transform, _pointers, _settings));
            _loading = new LoadingScreen(transform);
            _resume = new ResumePrompt(transform, _pointers);
            Go(State.MainMenu);
            MatchResume.Load();
            if (MatchResume.Latest != null)
            {
                _resume.Show(MatchResume.Latest);
            }
        }

        /// <summary>
        /// Apaga lo que trae la escena de plantilla (cámara con su AudioListener, sombras de las luces) y crea una cámara propia
        /// que dibuja los menús con un color liso. Se hace una sola vez al arrancar.
        /// </summary>
        private void PrepareScene()
        {
            Camera[] existing = Camera.allCameras;
            for (int i = 0; i < existing.Length; i++)
            {
                existing[i].gameObject.SetActive(false);
            }

            try
            {
                Light[] lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
                for (int i = 0; lights != null && i < lights.Length; i++)
                {
                    lights[i].shadows = LightShadows.None; // materiales sin iluminación: las sombras solo costarían GPU
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Football: no se pudieron apagar las sombras de la escena (" + e.Message + ")");
            }

            var go = new GameObject("CamaraMenu");
            go.transform.SetParent(transform, false);
            go.tag = "MainCamera";
            MenuCamera = go.AddComponent<Camera>();
            MenuCamera.clearFlags = CameraClearFlags.SolidColor;
            MenuCamera.backgroundColor = new Color(0.02f, 0.03f, 0.05f);
            MenuCamera.cullingMask = 0; // los menús son interfaz superpuesta: la cámara solo limpia la pantalla
            MenuCamera.allowHDR = false;
            MenuCamera.allowMSAA = false;
            MenuCamera.targetDisplay = 0; // siempre la pantalla 1: evita el aviso «Display 2: No cameras rendering»
            go.AddComponent<AudioListener>();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused && _state == State.Match)
            {
                _match.PauseIfPlaying(); // al volver, el partido espera en pausa
                _match.SaveProgress(); // y si el sistema cierra el juego, se retoma desde acá
            }
            else if (paused && _state == State.Career)
            {
                _career.AutoSave(); // el sistema puede cerrar la aplicación en segundo plano sin avisar
            }
        }

        // En la computadora se puede cerrar la ventana en pleno partido.
        private void OnApplicationQuit()
        {
            if (_state == State.Match)
            {
                _match.SaveProgress();
            }
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused && _state == State.Match)
            {
                _match.PauseIfPlaying();
            }
        }

        private void Go(State next)
        {
            // La pantalla solo se mantiene encendida durante el partido.
            Screen.sleepTimeout = next == State.Match ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
            if (next == State.Match)
            {
                _title.Stop(); // el partido usa la cámara y la CPU
            }
            _mainMenu.Hide();
            _teams.Hide();
            _lineup.Hide();
            _kitEditor.Hide();
            _matchSetup.Hide();
            _settingsScreen.Hide();
            _controlsScreen.Hide();
            _rostersScreen.Hide();
            _gallery.Hide();
            _practice.Hide();
            _result.Hide();
            if (next != State.Career)
            {
                _career.Hide();
            }

            if (next != State.Match)
            {
                _match.End();
            }

            _state = next;
            _audio?.SetMenuMusic(next != State.Match);
            switch (next)
            {
                case State.MainMenu: _mainMenu.Show(); break;
                case State.Teams: _teams.Show(); break;
                case State.MatchSetup: _matchSetup.Show(); break;
                case State.Settings: _settingsScreen.Show(); break;
                case State.Controls: _controlsScreen.Show(); break;
                case State.Rosters: _rostersScreen.Show(); break;
                case State.Gallery: _gallery.Show(); break;
                case State.Practice: _practice.Show(_friendly.Definition(0), _match.TakePracticeResult()); break;
            }
        }

        private void EditLineup(int side)
        {
            Go(State.Lineup);
            _lineup.Show(side);
        }

        private void StartMatch(bool benchmark)
        {
            _lastWasBenchmark = benchmark;
            _careerMatch = false; // un amistoso nunca devuelve su resultado a la carrera
            if (benchmark)
            {
                _indoor = false; // la prueba de rendimiento es siempre 11 contra 11
                _friendly.Indoor = false;
            }

            KitColors homeKit = _friendly.MatchKitOf(0), awayKit = _friendly.MatchKitOf(1);
            Go(State.Match);
            if (_match.Begin(_friendly.Definition(0), _friendly.Definition(1), _friendly.Squad(0), _friendly.Squad(1),
                    homeKit, awayKit, _settings.Difficulty, TeamCatalog.HalfMinutes[_settings.Length], benchmark, _indoor && !benchmark))
            {
                _mainMenu.SetError(null);
                return;
            }

            // Si el partido no puede arrancar se vuelve al menú mostrando el motivo.
            Go(State.MainMenu);
            _mainMenu.SetError(string.Format(Locale.Get("gr.startfail"), _match.LastError));
        }

        /// <summary>Entrenamiento: tu equipo de los amistosos contra el arquero del rival elegido, en la cancha cerrada.</summary>
        /// <param name="drill">Ejercicio.</param>
        /// <param name="options">Pateador, lugar y desafío.</param>
        private void StartPractice(PracticeDrill drill, PracticeOptions options)
        {
            _lastWasBenchmark = false;
            _careerMatch = false;
            Go(State.Match);
            if (_match.BeginPractice(_friendly.Definition(0), _friendly.Definition(1), _friendly.MatchKitOf(0), _friendly.MatchKitOf(1), _settings.Difficulty, drill, options))
            {
                _mainMenu.SetError(null);
                return;
            }

            Go(State.MainMenu);
            _mainMenu.SetError(string.Format(Locale.Get("gr.startfail"), _match.LastError));
        }

        /// <summary>Abre desde la galería de calidad un partido de vista táctica (la IA juega sola) con el estadio armado ahí, para revisar tribunas, público y jugadores.</summary>
        /// <param name="stadium">Anillos, ocupación, obra y clima.</param>
        private void StartGalleryMatch(StadiumLook stadium)
        {
            _lastWasBenchmark = false;
            _careerMatch = false;
            _galleryMatch = true;
            _indoor = false;
            _friendly.Indoor = false;
            Go(State.Match);
            if (_match.BeginGallery(_friendly.Definition(0), _friendly.Definition(1), _friendly.Squad(0), _friendly.Squad(1), _friendly.KitOf(0), _friendly.KitOf(1),
                    _settings.Difficulty, TeamCatalog.HalfMinutes[0], stadium))
            {
                return;
            }

            _galleryMatch = false;
            Go(State.Gallery);
        }

        /// <summary>Partido del día del modo carrera o del torneo, en 3D, con los equipos que armó el núcleo.</summary>
        /// <param name="spectate">Vista táctica: la IA juega por los dos equipos y la persona solo mira.</param>
        private void StartCareerMatch(bool spectate = false)
        {
            if (_career.HasHalfPlayedMatch)
            {
                ContinueMatch(_career.HalfPlayedMatch, true); // ya se había empezado: sigue donde quedó
                return;
            }

            _career.PrepareMatch(out MatchTeamSetup user, out MatchTeamSetup rival, out TeamDefinition userTeam, out TeamDefinition rivalTeam);
            // Las dos camisetas (la propia y la del rival) las elige la persona en la pantalla previa al partido; por defecto, la titular de cada uno y, si se confunden, la combinación que se distingue.
            KitColors userKit = KitColors.From(_career.KitChoice == 1 ? userTeam.Away : userTeam.Home);
            KitColors rivalKit = KitColors.From(_career.RivalKitChoice == 1 ? rivalTeam.Away : rivalTeam.Home);
            _career.AutoSave(); // el partido a medias vale para la partida tal como está ahora

            _careerMatch = true;
            Go(State.Match);
            _match.ShootoutOrder = _career.ShootoutOrder;
            _match.AggregateLead = _career.AggregateLead;
            _match.TitleWith = _career.TitleWith;
            CareerMatchOptions options = _settings.MatchOptionsOf(_career.Session); // los de esta carrera, que se pueden cambiar cuando se quiera (D-244)
            if (_match.BeginCareer(userTeam, rivalTeam, user, rival, userKit, rivalKit, options.Difficulty, TeamCatalog.HalfMinutes[options.Length],
                    _career.MatchStadium(), _career.UserIsHome, spectate, _career.MatchIsKnockout, _career.Bookmark(), GameSettings.FactorOf(options.Speed)))
            {
                _match.ShowTie(TieScore.For(_career.Session));
                return;
            }

            _careerMatch = false;
            Go(State.Career);
            _career.Resume();
        }

        /// <summary>Sigue un partido a medias.</summary>
        /// <param name="match">Partido.</param>
        /// <param name="open">La partida de la carrera ya está abierta.</param>
        private void ContinueMatch(MatchBookmark match, bool open)
        {
            bool career = match.Mode == BookmarkMode.Career || match.Mode == BookmarkMode.Tournament;
            TeamDefinition team, rival;
            bool ready = true;
            if (career)
            {
                team = rival = null;
                ready = open || _career.Reopen(match);
                if (ready)
                {
                    _career.PrepareMatch(out _, out _, out team, out rival); // deja la partida lista para recibir el resultado; los equipos salen de lo guardado
                }
            }
            else
            {
                team = System.Array.Find(TeamCatalog.AllTeams, t => t.Name == match.Clubs[0]);
                rival = System.Array.Find(TeamCatalog.AllTeams, t => t.Name == match.Clubs[1]);
                ready = team != null && rival != null;
                _indoor = match.Mode == BookmarkMode.Indoor;
                _friendly.Indoor = _indoor;
            }

            _lastWasBenchmark = false;
            _careerMatch = career && ready;
            if (ready)
            {
                Go(State.Match);
                _match.TitleWith = career ? _career.TitleWith : (System.Func<int, int, int, int, string>)null;
                float? speed = null;
                if (career)
                {
                    // La dificultad y los minutos son los del comienzo (lo jugado se repite igual); la velocidad es la de ahora.
                    CareerMatchOptions options = _settings.MatchOptionsOf(_career.Session);
                    speed = GameSettings.FactorOf(options.Speed);
                }

                if (_match.Continue(match, team, rival, speed))
                {
                    if (career) _match.ShowTie(TieScore.For(_career.Session));
                    _mainMenu.SetError(null);
                    return;
                }
            }

            // El partido ya se jugó en su partida o el archivo está dañado: se juega de nuevo desde el principio.
            _careerMatch = false;
            MatchResume.Clear(match);
            Go(State.MainMenu);
            _mainMenu.SetError(Locale.Get(!ready ? "resume.gone" : career ? "resume.failed_career" : "resume.failed"));
        }

        private bool _startingFriendly; // el aviso salió al querer empezar otro amistoso

        private void AnswerResume()
        {
            ResumeChoice choice = _resume.Update();
            if (choice == ResumeChoice.None)
            {
                return;
            }

            _resume.Hide();
            MatchBookmark match = _resume.Match;
            bool starting = _startingFriendly;
            _startingFriendly = false;
            if (choice == ResumeChoice.Resume)
            {
                _loading.Run(() => ContinueMatch(match, false));
            }
            else if (starting)
            {
                MatchResume.Clear(match);
                Go(State.Teams); // descartado: arma el amistoso nuevo
            }
        }

        private Texture2D _cursorTexture;

        // Cursor del mando: una flecha blanca con borde oscuro, dibujada encima de todo solo mientras el mando maneja los menús.
        private void OnGUI()
        {
            if (!_pointers.CursorVisible)
            {
                return;
            }

            if (_cursorTexture == null)
            {
                _cursorTexture = BuildCursorTexture();
            }

            Vector2 p = _pointers.CursorPosition;
            GUI.depth = -1000;
            GUI.DrawTexture(new Rect(p.x - CursorTip, Screen.height - p.y - CursorTip, CursorSize, CursorSize), _cursorTexture);
        }

        private const int CursorSize = 40, CursorTip = 4;

        private static Texture2D BuildCursorTexture()
        {
            var texture = new Texture2D(CursorSize, CursorSize, TextureFormat.RGBA32, false);
            var pixels = new Color32[CursorSize * CursorSize];
            for (int y = 0; y < CursorSize; y++)
            {
                for (int x = 0; x < CursorSize; x++)
                {
                    // Flecha: triángulo con la punta arriba a la izquierda (y de la textura crece hacia arriba, así que se invierte).
                    int row = CursorSize - 1 - y - CursorTip; // fila desde la punta
                    int column = x - CursorTip;
                    int half = CursorSize - CursorTip - 2;
                    bool inside = row >= 0 && row < half && column >= 0 && column <= row * 2 / 3;
                    bool edge = inside && (column == 0 || column >= row * 2 / 3 - 1 || row >= half - 2);
                    pixels[y * CursorSize + x] = !inside ? new Color32(0, 0, 0, 0) : edge ? new Color32(20, 20, 20, 255) : new Color32(255, 255, 255, 255);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            texture.filterMode = FilterMode.Point;
            return texture;
        }

        /// <summary>Con todo ya posado, la placa recibe el movimiento de la ropa del cuadro.</summary>
        private void LateUpdate() => ClothSway.Push();

        private void Update()
        {
            _pointers.GamepadCursorEnabled = _state != State.Match || _match.WantsCursor;
            _pointers.Update();
            if (_pointers.Keyboard.FullscreenDown)
            {
                _settings.Fullscreen = !_settings.Fullscreen; // F11: pantalla completa o ventana (solo en el ordenador)
                _settings.Save();
                SettingsCatalog.ApplyWindow(_settings);
            }
            _audio.Tick(Time.unscaledDeltaTime);
            _loading.Update();
            if (_loading.Busy)
            {
                return; // el partido empieza apenas se haya visto el aviso
            }

            if (_state != State.Match)
            {
                if (_match.IsIdle)
                {
                    _title.Start(TeamCatalog.CareerIndex(_settings.HomeTeam));
                }

                _title.Update(Time.unscaledDeltaTime);
                if (_title.ClubsChanged)
                {
                    _mainMenu.ShowClubs(_title.Clubs);
                }
            }

            if (_resume.Visible)
            {
                AnswerResume();
                return;
            }

            switch (_state)
            {
                case State.MainMenu:
                    _mainMenu.Update();
                    if (_pointers.Keyboard.PauseDown)
                    {
                        if (_mainMenu.ConfirmQuit())
                        {
                            Application.Quit(); // atrás dos veces seguidas en el menú principal
                        }
                    }
                    else if (_mainMenu.Choice == MainMenuChoice.Friendly || _mainMenu.Choice == MainMenuChoice.Indoor)
                    {
                        _indoor = _mainMenu.Choice == MainMenuChoice.Indoor;
                        _friendly.Indoor = _indoor;
                        if (MatchResume.Friendly != null)
                        {
                            _mainMenu.Show(); // olvida el toque: el menú queda atrás del aviso
                            _startingFriendly = true;
                            _resume.Show(MatchResume.Friendly, true); // hay uno a medias: seguirlo o descartarlo antes de armar otro
                        }
                        else
                        {
                            Go(State.Teams);
                        }
                    }
                    else if (_mainMenu.Choice == MainMenuChoice.Settings)
                    {
                        Go(State.Settings);
                    }
                    else if (_mainMenu.Choice == MainMenuChoice.Career || _mainMenu.Choice == MainMenuChoice.Tournament)
                    {
                        Go(State.Career);
                        _career.Open(_mainMenu.Choice == MainMenuChoice.Tournament, TeamCatalog.CareerIndex(_settings.HomeTeam));
                    }
                    else if (_mainMenu.Choice == MainMenuChoice.Benchmark)
                    {
                        _loading.Run(() => StartMatch(true));
                    }
                    else if (_mainMenu.Choice == MainMenuChoice.Practice)
                    {
                        Go(State.Practice);
                    }
                    else if (_mainMenu.Choice == MainMenuChoice.Gallery)
                    {
                        Go(State.Gallery);
                    }

                    break;

                case State.Teams:
                    _teams.Update();
                    switch (_teams.Action)
                    {
                        case TeamSelectAction.Back: Go(State.MainMenu); break;
                        case TeamSelectAction.Continue: Go(State.MatchSetup); break;
                        case TeamSelectAction.EditHomeLineup: EditLineup(0); break;
                        case TeamSelectAction.EditAwayLineup: EditLineup(1); break;
                        case TeamSelectAction.EditKit: Go(State.KitEditor); _kitEditor.Show(_friendly.Definition(_teams.Side)); break;
                    }

                    break;

                case State.Lineup:
                    _lineup.Update();
                    if (_lineup.Done)
                    {
                        Go(State.Teams);
                    }

                    break;

                case State.KitEditor:
                    _kitEditor.Update();
                    if (_kitEditor.Done)
                    {
                        Go(State.Teams);
                    }

                    break;

                case State.MatchSetup:
                    _matchSetup.Update();
                    if (_matchSetup.Action == MatchSetupAction.Back)
                    {
                        Go(State.Teams);
                    }
                    else if (_matchSetup.Action == MatchSetupAction.Play)
                    {
                        _loading.Run(() => StartMatch(false));
                    }

                    break;

                case State.Settings:
                    _settingsScreen.Update();
                    if (_settingsScreen.BackRequested)
                    {
                        Go(State.MainMenu);
                    }
                    else if (_settingsScreen.KeysRequested)
                    {
                        Go(State.Controls);
                    }
                    else if (_settingsScreen.RostersRequested)
                    {
                        Go(State.Rosters);
                    }

                    break;

                case State.Rosters:
                    _rostersScreen.Update();
                    if (_rostersScreen.BackRequested)
                    {
                        Go(State.Settings);
                    }

                    break;

                case State.Controls:
                    _controlsScreen.Update();
                    if (_controlsScreen.BackRequested)
                    {
                        Go(State.Settings);
                    }

                    break;

                case State.Career:
                    _career.Update();
                    if (_career.ExitRequested)
                    {
                        Go(State.MainMenu);
                    }
                    else if (_career.PlayRequested)
                    {
                        _loading.Run(() => StartCareerMatch());
                    }
                    else if (_career.WatchRequested)
                    {
                        _loading.Run(() => StartCareerMatch(true));
                    }

                    break;

                case State.Practice:
                    _practice.Update();
                    if (_practice.BackRequested)
                    {
                        Go(State.MainMenu);
                    }
                    else if (_practice.Choice.HasValue)
                    {
                        _loading.Run(() => StartPractice(_practice.Choice.Value, _practice.Options));
                    }

                    break;

                case State.Gallery:
                    _gallery.Update(Time.unscaledDeltaTime);
                    if (_gallery.Action == GalleryAction.Back)
                    {
                        Go(State.MainMenu);
                    }
                    else if (_gallery.Action == GalleryAction.ViewStadium)
                    {
                        _loading.Run(() => StartGalleryMatch(_gallery.StadiumPreview));
                    }

                    break;

                case State.Match:
                    _match.Update(Time.unscaledDeltaTime);
                    if (!_careerMatch && _match.Bookmark != null && (_match.Finished || (_match.QuitRequested && !_match.LeftPending)))
                    {
                        MatchResume.Clear(_match.Bookmark); // terminó o se abandonó (el de la carrera se descarta al guardar el resultado)
                    }

                    if (_galleryMatch && (_match.QuitRequested || _match.Finished))
                    {
                        _galleryMatch = false;
                        Go(State.Gallery); // de la vista del estadio se vuelve a la galería, sin pantalla de resultado
                    }
                    else if (_match.QuitRequested && _match.IsPractice)
                    {
                        Go(State.Practice); // del entrenamiento se vuelve a elegir ejercicio
                    }
                    else if (_match.QuitRequested)
                    {
                        if (_careerMatch)
                        {
                            _careerMatch = false;
                            if (_match.MatchOver)
                            {
                                _career.CompleteMatch(_match.BuildReport()); // el pitazo final ya sonó: vale lo que se jugó
                            }
                            else if (_match.LeftPending)
                            {
                                _career.LeaveMatchPending();
                            }
                            else
                            {
                                _career.AbandonMatch();
                            }

                            Go(State.Career);
                            _career.Resume();
                        }
                        else
                        {
                            Go(State.MainMenu);
                        }
                    }
                    else if (_match.Finished)
                    {
                        string line = _match.BuildResultLine();
                        string summary = _match.BuildSummary();
                        MatchReport report = _match.BuildReport();
                        if (_careerMatch)
                        {
                            _career.CompleteMatch(report);
                            string shootout = _career.ShootoutText();
                            if (shootout.Length > 0)
                            {
                                summary = shootout + "\n\n" + summary; // la tanda de penales va arriba del resumen
                            }
                        }

                        Go(State.Result);
                        _result.Show(line, summary, _careerMatch, _match.IsBenchmark ? null : report, _match.PitchSize);
                    }

                    break;

                case State.Result:
                    _result.Update();
                    if (_pointers.Keyboard.PauseDown && _careerMatch)
                    {
                        _careerMatch = false;
                        Go(State.Career);
                        _career.Resume();
                    }
                    else if (_pointers.Keyboard.PauseDown)
                    {
                        Go(State.MainMenu);
                    }
                    else if (_result.AgainRequested)
                    {
                        _loading.Run(() => StartMatch(_lastWasBenchmark));
                    }
                    else if (_result.MenuRequested && _careerMatch)
                    {
                        _careerMatch = false;
                        Go(State.Career);
                        _career.Resume();
                    }
                    else if (_result.MenuRequested)
                    {
                        Go(State.MainMenu);
                    }

                    break;
            }
        }
    }

    /// <summary>Arranque automático: crea el juego al cargar cualquier escena, sin tener que montar nada a mano.</summary>
    public static class Bootstrap
    {
        // Se recuerda el juego creado en lugar de buscarlo en la escena: la búsqueda de Unity (FindFirstObjectByType)
        // falló con NullReferenceException al arrancar en el editor del usuario.
        private static GameObject _instance;

        /// <summary>Olvida la instancia al entrar en modo de juego (por si el editor no recarga los scripts entre partidas).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            if (_instance != null)
            {
                return;
            }

            _instance = new GameObject("FootballGame");
            Object.DontDestroyOnLoad(_instance);
            _instance.AddComponent<GameRoot>();
        }
    }
}
