using Football.Core.Domain;
using Football.Core.MatchCore;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>Acción pedida en los ajustes del partido.</summary>
    public enum MatchSetupAction
    {
        /// <summary>Ninguna.</summary>
        None,
        /// <summary>Volver a la elección de equipos.</summary>
        Back,
        /// <summary>Empezar el partido.</summary>
        Play
    }

    /// <summary>Ajustes del partido amistoso: dificultad, duración y nombres sobre los jugadores.</summary>
    public sealed class MatchSetupScreen : MenuScreenBase
    {
        private readonly GameSettings _settings;
        private readonly FriendlySetup _setup;
        private readonly Text _match;
        private readonly UiButton[] _difficulties;
        private readonly UiButton[] _lengths;
        private readonly UiButton _names, _speed, _back, _play;
        private readonly UiButton[] _weather;
        private readonly Text _difficultyNote, _minutes;

        /// <summary>Acción pedida en este fotograma.</summary>
        public MatchSetupAction Action { get; private set; }

        /// <summary>Crea la pantalla.</summary>
        public MatchSetupScreen(Transform parent, PointerInput pointers, GameSettings settings, FriendlySetup setup) : base(parent, pointers, "AjustesPartidoUI")
        {
            _settings = settings;
            _setup = setup;
            Title(Locale.Get("setup.title"));
            _match = UiKit.Label(Root, "Partido", new Vector2(960f, 880f), new Vector2(1700f, 70f), string.Empty, 46, UiTheme.Text);

            UiKit.Label(Root, "Dificultad", new Vector2(960f, 812f), new Vector2(800f, 50f), Locale.Get("setup.difficulty"), 32, UiTheme.Accent);
            _difficulties = new UiButton[TeamCatalog.DifficultyLabels.Length];
            for (int i = 0; i < _difficulties.Length; i++)
            {
                _difficulties[i] = UiKit.Button(Root, "Dif" + i, new Vector2(360f + i * 300f, 742f), new Vector2(280f, 84f),
                    TeamCatalog.DifficultyLabels[i].ToUpperInvariant(), 28, UiTheme.Button);
            }

            _difficultyNote = UiKit.Label(Root, "QueCambia", new Vector2(960f, 678f), new Vector2(1480f, 36f), string.Empty, 26, UiTheme.Text);
            _minutes = UiKit.Label(Root, "Duracion", new Vector2(960f, 614f), new Vector2(800f, 50f), Locale.Get("setup.minutes"), 32, UiTheme.Accent);
            _lengths = new UiButton[TeamCatalog.HalfMinutes.Length];
            for (int i = 0; i < _lengths.Length; i++)
            {
                _lengths[i] = UiKit.Button(Root, "Dur" + i, new Vector2(760f + i * 200f, 546f), new Vector2(170f, 84f),
                    TeamCatalog.HalfMinutes[i].ToString(), 36, UiTheme.Button);
            }

            UiKit.Label(Root, "Nombres", new Vector2(640f, 461f), new Vector2(600f, 50f), Locale.Get("setup.names"), 32, UiTheme.Accent);
            _names = UiKit.Button(Root, "ModoNombres", new Vector2(640f, 390f), new Vector2(600f, 84f), string.Empty, 30, UiTheme.Button);
            UiKit.Label(Root, "Velocidad", new Vector2(1280f, 461f), new Vector2(600f, 50f), Locale.Get("setup.speed"), 32, UiTheme.Accent);
            _speed = UiKit.Button(Root, "ModoVelocidad", new Vector2(1280f, 390f), new Vector2(600f, 84f), string.Empty, 30, UiTheme.Button);

            UiKit.Label(Root, "Clima", new Vector2(960f, 306f), new Vector2(800f, 50f), Locale.Get("setup.weather"), 32, UiTheme.Accent);
            _weather = new UiButton[GameSettings.WeatherOptions + 1];
            for (int i = 0; i < _weather.Length; i++)
            {
                _weather[i] = UiKit.Button(Root, "Clima" + i, new Vector2(960f + (i - _weather.Length / 2) * 300f, 235f), new Vector2(280f, 84f),
                    Locale.Get(i == 0 ? "weather.random" : "weather." + (i - 1)).ToUpperInvariant(), 28, UiTheme.Button);
            }

            _back = UiKit.Button(Root, "Atras", new Vector2(220f, 60f), new Vector2(300f, 84f), Locale.Get("common.back"), 36, UiTheme.Button);
            _play = UiKit.Button(Root, "Jugar", new Vector2(1660f, 80f), new Vector2(440f, 120f), Locale.Get("setup.play"), 56, UiTheme.AccentDark);
        }

        /// <inheritdoc />
        public override void Show()
        {
            Action = MatchSetupAction.None;
            base.Show();
            Refresh();
        }

        private void Refresh()
        {
            _match.text = _setup.Definition(0).Name + "   vs   " + _setup.Definition(1).Name;
            for (int i = 0; i < _difficulties.Length; i++)
            {
                _difficulties[i].Background.color = i == _settings.Difficulty ? UiTheme.Selected : UiTheme.Button;
            }

            _difficultyNote.text = DifficultyNote(_settings.Difficulty);
            for (int i = 0; i < _lengths.Length; i++)
            {
                _lengths[i].Background.color = i == _settings.Length ? UiTheme.Selected : UiTheme.Button;
            }

            _minutes.text = string.Format(Locale.Get("setup.minutes.real"), TeamCatalog.RealMinutes(_settings.Length, GameSettings.Speeds[_settings.Speed]));
            for (int i = 0; i < _weather.Length; i++)
            {
                _weather[i].Background.color = i == _settings.Weather ? UiTheme.Selected : UiTheme.Button;
            }

            _names.Label.text = NameModeLabel(_settings.Names);
            _speed.Label.text = GameSettings.SpeedLabels[_settings.Speed];
        }

        /// <summary>Qué cambia en el rival con cada nivel de dificultad, en un renglón.</summary>
        /// <param name="level">Nivel (0 = Principiante).</param>
        public static string DifficultyNote(int level) => Locale.Get("setup.difficulty.note." + level);

        /// <summary>Texto de cada modo de nombres.</summary>
        public static string NameModeLabel(NameMode mode) =>
            Locale.Get(mode == NameMode.All ? "lbl.names.all" : (mode == NameMode.Controlled ? "lbl.names.controlled" : "lbl.names.none"));

        /// <summary>Procesa los toques del fotograma.</summary>
        public void Update()
        {
            Action = MatchSetupAction.None;
            if (BackKey)
            {
                Action = MatchSetupAction.Back;
                return;
            }

            int n = Taps(out Vector2[] taps);
            for (int t = 0; t < n; t++)
            {
                Vector2 p = taps[t];
                for (int i = 0; i < _difficulties.Length; i++)
                {
                    if (_difficulties[i].Contains(p))
                    {
                        _settings.Difficulty = i;
                    }
                }

                for (int i = 0; i < _lengths.Length; i++)
                {
                    if (_lengths[i].Contains(p))
                    {
                        _settings.Length = i;
                    }
                }

                for (int i = 0; i < _weather.Length; i++)
                {
                    if (_weather[i].Contains(p))
                    {
                        _settings.Weather = i;
                    }
                }

                if (_names.Contains(p))
                {
                    _settings.Names = (NameMode)(((int)_settings.Names + 1) % 3);
                }
                else if (_speed.Contains(p))
                {
                    _settings.Speed = (_settings.Speed + 1) % GameSettings.Speeds.Length;
                }
                else if (_back.Contains(p))
                {
                    Action = MatchSetupAction.Back;
                }
                else if (_play.Contains(p))
                {
                    Action = MatchSetupAction.Play;
                }

                _settings.Save();
                Refresh();
            }
        }
    }

    /// <summary>
    /// Ajustes completos del menú principal, por secciones (gráficos, audio, controles, reglas y cámara), con acceso a las
    /// teclas del ordenador. Durante el partido, la pausa ofrece solo los ajustes que se pueden cambiar en vivo.
    /// </summary>
    public sealed class SettingsScreen : MenuScreenBase
    {

        private readonly GameSettings _settings;
        private readonly UiButton[] _tabs = new UiButton[SettingsCatalog.CategoryLabels.Length];
        private readonly SettingsList _list;
        private readonly UiButton _keys, _rosters, _back;
        private readonly GameObject _guidePanel;
        private readonly Text _guide, _guideMore;
        private readonly UiButton _guideButton;
        private SettingCategory _category;

        /// <summary>Se pidió volver al menú principal.</summary>
        public bool BackRequested { get; private set; }

        /// <summary>Se pidió abrir la configuración de teclas.</summary>
        public bool KeysRequested { get; private set; }

        /// <summary>Se pidió abrir los planteles en Excel.</summary>
        public bool RostersRequested { get; private set; }

        /// <summary>Crea la pantalla.</summary>
        public SettingsScreen(Transform parent, PointerInput pointers, GameSettings settings) : base(parent, pointers, "AjustesUI")
        {
            _settings = settings;
            Title(Locale.Get("settings.title"));
            for (int i = 0; i < _tabs.Length; i++)
            {
                _tabs[i] = UiKit.Button(Root, "Seccion" + i, new Vector2(240f + i * 360f, 900f), new Vector2(344f, 64f),
                    SettingsCatalog.CategoryLabels[i], 28, UiTheme.Button);
            }

            _list = new SettingsList(Root, new Vector2(490f, 800f), new Vector2(880f, 60f), 68f, 10, 940f, 2); // dos columnas: el audio tiene una fila por canción
            // Guía de controles: solo en la pestaña de controles, sobre un panel opaco para que se lea bien.
            Image panel = UiArt.Shape(UiKit.Panel(Root, "Guia", new Vector2(960f, 495f), new Vector2(1720f, 700f), UiTheme.Card), UiArt.Chamfer);
            _guidePanel = panel.gameObject;
            UiKit.Label(panel.transform, "TituloGuia", new Vector2(860f, 655f), new Vector2(800f, 50f), Locale.Get("settings.guide"), 34, Color.white);
            _guide = UiKit.Label(panel.transform, "Texto", new Vector2(450f, 310f), new Vector2(820f, 600f), string.Empty, 30, UiTheme.Text, TextAnchor.UpperLeft);
            _guideMore = UiKit.Label(panel.transform, "TextoResto", new Vector2(1310f, 310f), new Vector2(780f, 600f), string.Empty, 30, UiTheme.Text, TextAnchor.UpperLeft);
            _guidePanel.SetActive(false);
            _keys = UiKit.Button(Root, "Teclas", new Vector2(1130f, 60f), new Vector2(460f, 84f), Locale.Get("settings.keys"), 26, UiTheme.Button);
            _rosters = UiKit.Button(Root, "Planteles", new Vector2(1610f, 60f), new Vector2(460f, 84f), Locale.Get("settings.rosters"), 26, UiTheme.Button);
            // La guía tapa los ajustes, a dos columnas para que se lea en el teléfono: se abre con su botón y cualquier toque la cierra (antes quedaba siempre encima y los toques
            // cambiaban a ciegas los ajustes de debajo).
            _guideButton = UiKit.Button(Root, "BotonGuia", new Vector2(700f, 60f), new Vector2(360f, 84f), Locale.Get("settings.guide"), 26, UiTheme.Button);
            _back = UiKit.Button(Root, "Atras", new Vector2(220f, 60f), new Vector2(300f, 84f), Locale.Get("common.back"), 36, UiTheme.Button);
        }

        /// <inheritdoc />
        public override void Show()
        {
            BackRequested = false;
            KeysRequested = false;
            RostersRequested = false;
            base.Show();
            SelectCategory(_category);
        }

        private void SelectCategory(SettingCategory category)
        {
            _category = category;
            for (int i = 0; i < _tabs.Length; i++)
            {
                _tabs[i].Background.color = i == (int)category ? UiTheme.Selected : UiTheme.Button;
            }

            _list.Show(_settings, category, false);
            _guidePanel.SetActive(false);
            _guideButton.SetVisible(category == SettingCategory.Controls);
        }

        /// <summary>Procesa los toques del fotograma.</summary>
        public void Update()
        {
            int n = Taps(out Vector2[] taps);
            if (_guidePanel.activeSelf)
            {
                if (BackKey || n > 0)
                {
                    _guidePanel.SetActive(false); // atrás o cualquier toque cierra la guía, sin tocar lo que hay debajo
                }

                return;
            }

            BackRequested = BackKey;
            for (int t = 0; t < n; t++)
            {
                Vector2 p = taps[t];
                if (_guideButton.Root.activeSelf && _guideButton.Contains(p))
                {
                    string[] columns = ControlsHelp.Columns(); // con las teclas asignadas ahora
                    _guide.text = columns[0];
                    _guideMore.text = columns[1];
                    _guidePanel.SetActive(true);
                    return;
                }

                for (int i = 0; i < _tabs.Length; i++)
                {
                    if (_tabs[i].Contains(p))
                    {
                        SelectCategory((SettingCategory)i);
                    }
                }

                if (_list.Tap(p, _settings))
                {
                    SettingsCatalog.Apply(_settings);
                }
                else if (_keys.Contains(p))
                {
                    KeysRequested = true;
                }
                else if (_rosters.Contains(p))
                {
                    RostersRequested = true;
                }
                else if (_back.Contains(p))
                {
                    BackRequested = true;
                }
            }
        }
    }

    /// <summary>Pantalla de resultado al terminar el partido.</summary>
    public sealed class ResultScreen : MenuScreenBase
    {
        private readonly Text _score;
        private const float StatsLineSpacing = 1.25f;
        private readonly GameObject _wide, _narrow;
        private readonly Text _wideBody, _narrowBody;
        private readonly ShotMapView _map;
        private readonly UiButton _again;
        private readonly UiButton _menu;

        /// <summary>Se pidió la revancha.</summary>
        public bool AgainRequested { get; private set; }

        /// <summary>Se pidió volver al menú principal.</summary>
        public bool MenuRequested { get; private set; }

        /// <summary>Crea la pantalla.</summary>
        public ResultScreen(Transform parent, PointerInput pointers) : base(parent, pointers, "ResultadoUI")
        {
            Title(Locale.Get("result.title"));
            _score = UiKit.Label(Root, "Marcador", new Vector2(960f, 840f), new Vector2(1700f, 110f), string.Empty, 68, UiTheme.Text);
            _wide = StatsPanel("EstadisticasAncho", new Vector2(960f, 480f), new Vector2(1300f, 520f), 34, out _wideBody); // sin mapa: prueba de rendimiento
            _narrow = StatsPanel("Estadisticas", new Vector2(500f, 480f), new Vector2(780f, 520f), 42, out _narrowBody);
            _narrowBody.lineSpacing = StatsLineSpacing;
            _map = new ShotMapView(Root, new Vector2(1370f, 505f), new Vector2(740f, 430f));
            _again = UiKit.Button(Root, "Otra", new Vector2(640f, 110f), new Vector2(520f, 110f), Locale.Get("result.rematch"), 44, UiTheme.AccentDark);
            _menu = UiKit.Button(Root, "Menu", new Vector2(1280f, 110f), new Vector2(520f, 110f), MenuLabel, 44, UiTheme.Button);
        }

        private GameObject StatsPanel(string name, Vector2 center, Vector2 size, int fontSize, out Text body)
        {
            Image holder = UiKit.Panel(Root, name + "Grupo", UiKit.Reference * 0.5f, UiKit.Reference, Color.clear);
            Image panel = UiTheme.Frame(holder.transform, name, center, size);
            body = UiKit.Label(panel.transform, "Texto", size * 0.5f, size - new Vector2(60f, 20f), string.Empty, fontSize, UiTheme.Text);
            return holder.gameObject;
        }

        /// <summary>Muestra el resultado.</summary>
        public void Show(string result, string summary)
        {
            Show(result, summary, false, null, null);
        }

        /// <summary>Muestra el resultado; en el modo carrera no hay revancha y el botón vuelve a la carrera.</summary>
        /// <param name="result">Marcador.</param>
        /// <param name="summary">Estadísticas.</param>
        /// <param name="career">Partido del modo carrera o del torneo.</param>
        /// <param name="report">Informe para el mapa de tiros, o null si no se muestra (el texto ocupa todo el ancho).</param>
        /// <param name="pitch">Medidas de la cancha del partido.</param>
        public void Show(string result, string summary, bool career, MatchReport report, PitchConfig pitch)
        {
            AgainRequested = false;
            MenuRequested = false;
            _score.text = result;
            _wide.SetActive(report == null);
            _narrow.SetActive(report != null);
            _wideBody.text = _narrowBody.text = summary;
            _map.Show(report, pitch);
            _again.SetVisible(!career);
            _menu.Label.text = career ? Locale.Get("career.continue_button") : MenuLabel;
            Show();
        }

        private static string MenuLabel => Locale.Get("result.menu");

        /// <summary>Procesa los toques del fotograma.</summary>
        public void Update()
        {
            int n = Taps(out Vector2[] taps);
            for (int t = 0; t < n; t++)
            {
                if (_again.Contains(taps[t]))
                {
                    AgainRequested = true;
                }
                else if (_menu.Contains(taps[t]))
                {
                    MenuRequested = true;
                }
            }
        }
    }
}
