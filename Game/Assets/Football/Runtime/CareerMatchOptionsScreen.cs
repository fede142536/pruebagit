using Football.Core.Career;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Ajustes de los partidos de una carrera ya empezada: arriba, la dificultad, los minutos por tiempo y la velocidad, que son de esta carrera y se guardan con ella; abajo,
    /// los nombres sobre los jugadores y la introducción, que valen para todo el juego. Se abre desde la oficina y desde la pantalla previa al partido.
    /// </summary>
    public sealed class CareerMatchOptionsScreen : CareerPage
    {
        private const float ButtonHeight = 84f;
        private const int NameModes = 3;
        private readonly UiButton[] _difficulty, _length, _speed;
        private readonly UiButton _names, _intro, _back;
        private readonly Text _halfPlayed, _difficultyNote, _minutes;
        private bool _changed;

        /// <summary>Crea la pantalla (oculta).</summary>
        public CareerMatchOptionsScreen(Transform root, ICareerHost host) : base(root, "AjustesDePartidos", host)
        {
            Transform p = Panel;
            UiTheme.Frame(p, "Fondo", new Vector2(960f, 570f), new Vector2(1560f, 800f));
            UiTheme.Heading(p, "Titulo", new Vector2(910f, 922f), new Vector2(1300f, 60f), Locale.Get("career.menu.matchoptions").ToUpperInvariant(), 44, UiTheme.Accent);
            UiKit.Label(p, "Nota", new Vector2(960f, 868f), new Vector2(1420f, 40f), Locale.Get("career.matchoptions.note"), 24, UiTheme.TextDim, TextAnchor.MiddleLeft);

            Caption(p, "Dificultad", new Vector2(960f, 814f), "setup.difficulty");
            _difficulty = Row(p, "Dificultad", new Vector2(960f, 748f), 284f, 268f, TeamCatalog.DifficultyLabels.Length, i => TeamCatalog.DifficultyLabels[i].ToUpperInvariant(), 28);
            _difficultyNote = UiKit.Label(p, "QueCambia", new Vector2(960f, 686f), new Vector2(1420f, 34f), string.Empty, 26, UiTheme.Text);
            _minutes = Caption(p, "Minutos", new Vector2(590f, 622f), "setup.minutes");
            _length = Row(p, "Minutos", new Vector2(590f, 551f), 200f, 184f, TeamCatalog.HalfMinutes.Length, i => CareerText.Num(TeamCatalog.HalfMinutes[i]), 36);
            Caption(p, "Velocidad", new Vector2(1310f, 622f), "setup.speed");
            _speed = Row(p, "Velocidad", new Vector2(1310f, 551f), 236f, 220f, GameSettings.Speeds.Length, i => GameSettings.SpeedLabels[i], 28);

            _halfPlayed = UiKit.Label(p, "AMedias", new Vector2(960f, 472f), new Vector2(1420f, 60f), Locale.Get("career.matchoptions.half_played"), 24, UiTheme.Amber);
            _halfPlayed.horizontalOverflow = HorizontalWrapMode.Wrap;

            UiKit.Label(p, "General", new Vector2(960f, 405f), new Vector2(1420f, 40f), Locale.Get("career.matchoptions.general"), 24, UiTheme.TextDim, TextAnchor.MiddleLeft);
            _names = UiKit.Button(p, "Nombres", new Vector2(596f, 330f), new Vector2(692f, ButtonHeight), string.Empty, 24, UiTheme.Button);
            _intro = UiKit.Button(p, "Introduccion", new Vector2(1324f, 330f), new Vector2(692f, ButtonHeight), string.Empty, 24, UiTheme.Button);
            _back = UiKit.Button(p, "Volver", new Vector2(360f, 215f), new Vector2(240f, 64f), Locale.Get("career.back"), 28, UiTheme.AccentDark);
        }

        /// <summary>Lo elegido en un renglón, para el botón de la pantalla previa al partido.</summary>
        /// <param name="options">Opciones de la carrera.</param>
        public static string Summary(CareerMatchOptions options) => CareerText.Format("career.prematch.options", TeamCatalog.DifficultyLabels[options.Difficulty].ToUpperInvariant(),
            CareerText.Num(TeamCatalog.HalfMinutes[options.Length]), GameSettings.SpeedLabels[options.Speed]);

        /// <inheritdoc />
        public override void SetVisible(bool visible)
        {
            if (!visible && _changed)
            {
                _changed = false;
                Host.Request(CareerAction.AutoSave); // al salir, por donde sea, lo elegido ya queda guardado
            }

            base.SetVisible(visible);
        }

        /// <inheritdoc />
        public override void Refresh()
        {
            if (Session == null)
            {
                return;
            }

            CareerMatchOptions o = Host.Settings.MatchOptionsOf(Session);
            Mark(_difficulty, o.Difficulty);
            _difficultyNote.text = MatchSetupScreen.DifficultyNote(o.Difficulty);
            Mark(_length, o.Length);
            _minutes.text = CareerText.Format("setup.minutes.real", TeamCatalog.RealMinutes(o.Length, GameSettings.Speeds[o.Speed]));
            Mark(_speed, o.Speed);
            _names.Label.text = Locale.Get("set.names") + ": " + MatchSetupScreen.NameModeLabel(Host.Settings.Names);
            _intro.Label.text = Locale.Get("settings.intro") + ": " + Locale.Get(Host.Settings.TeamIntro ? "lbl.yes" : "lbl.no");
            _halfPlayed.gameObject.SetActive(Host.HalfPlayed());
        }

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            if (_back.Contains(p))
            {
                Host.Open(Host.TakeBack(CareerSection.Menu));
                return;
            }

            GameSettings settings = Host.Settings;
            CareerMatchOptions o = settings.MatchOptionsOf(Session);
            int hit;
            if ((hit = Hit(_difficulty, p)) >= 0)
            {
                Choose(o.WithDifficulty(hit));
            }
            else if ((hit = Hit(_length, p)) >= 0)
            {
                Choose(o.WithLength(hit));
            }
            else if ((hit = Hit(_speed, p)) >= 0)
            {
                Choose(o.WithSpeed(hit));
            }
            else if (_names.Contains(p))
            {
                settings.Names = (NameMode)(((int)settings.Names + 1) % NameModes);
                settings.Save();
            }
            else if (_intro.Contains(p))
            {
                settings.TeamIntro = !settings.TeamIntro;
                settings.Save();
            }

            Refresh();
        }

        private void Choose(CareerMatchOptions options)
        {
            Session.MatchOptions = options;
            _changed = true;
        }

        private static Text Caption(Transform p, string name, Vector2 at, string key) =>
            UiKit.Label(p, name + "Titulo", at, new Vector2(700f, 44f), Locale.Get(key), 28, UiTheme.Accent);

        // Una fila de botones centrada, uno por opción.
        private static UiButton[] Row(Transform p, string name, Vector2 centre, float step, float width, int count, System.Func<int, string> label, int size)
        {
            var row = new UiButton[count];
            for (int i = 0; i < count; i++)
            {
                row[i] = UiKit.Button(p, name + i, new Vector2(centre.x + (i - (count - 1) * 0.5f) * step, centre.y), new Vector2(width, ButtonHeight), label(i), size, UiTheme.Button);
            }

            return row;
        }

        private static void Mark(UiButton[] row, int chosen)
        {
            for (int i = 0; i < row.Length; i++)
            {
                row[i].Background.color = i == chosen ? UiTheme.Selected : UiTheme.Button;
            }
        }

        private static int Hit(UiButton[] row, Vector2 p)
        {
            for (int i = 0; i < row.Length; i++)
            {
                if (row[i].Contains(p))
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
