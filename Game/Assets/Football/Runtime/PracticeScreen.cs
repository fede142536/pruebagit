using System.Collections.Generic;
using Football.Core.Data;
using Football.Core.Domain;
using Football.Core.MatchCore;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Entrenamiento: elegir el ejercicio, quién patea y desde dónde, y si se practica libre o se juega el desafío. Se juega con tu equipo de los amistosos contra el arquero
    /// del rival elegido.
    /// </summary>
    public sealed class PracticeScreen : MenuScreenBase
    {
        private static readonly PracticeDrill[] Drills =
        {
            PracticeDrill.Tutorial, PracticeDrill.Free, PracticeDrill.FreeKicks, PracticeDrill.Penalties, PracticeDrill.SavePenalties,
            PracticeDrill.OneOnOne, PracticeDrill.Defend, PracticeDrill.WallPass, PracticeDrill.CurveShot
        };

        private static readonly string[] Keys = { "practice.tutorial", "practice.free", "practice.freekicks", "practice.penalties", "practice.saves", "practice.oneonone", "practice.defend", "practice.wall", "practice.curve" };
        private static readonly TileIconKind[] Icons = { TileIconKind.Tap, TileIconKind.Ball, TileIconKind.Whistle, TileIconKind.Goal, TileIconKind.Glove, TileIconKind.Person, TileIconKind.Arrows, TileIconKind.Arrows, TileIconKind.Goal };
        private const int Columns = 5, Sides = 4, Ranges = 3;
        private const float TileWidth = 346f, TileHeight = 280f, TileGap = 20f, GridTop = 885f;
        private const float OptionsY = 235f, OptionWidth = 560f, OptionStep = 580f;

        private readonly TileGrid _grid;
        private readonly List<TileSpec> _tiles = new List<TileSpec>();
        private readonly UiButton _back, _taker, _side, _range, _start, _challenge;
        private readonly Text _result;
        private readonly PracticeOptions _options = new PracticeOptions();
        private string[] _takers = new string[0];

        /// <summary>Se pidió volver al menú principal.</summary>
        public bool BackRequested { get; private set; }

        /// <summary>Ejercicio que se pidió empezar en este fotograma, o null.</summary>
        public PracticeDrill? Choice { get; private set; }

        /// <summary>Opciones elegidas para el ejercicio.</summary>
        public PracticeOptions Options => _options;

        /// <summary>Crea la pantalla (oculta).</summary>
        /// <param name="parent">Objeto padre.</param>
        /// <param name="pointers">Entrada.</param>
        public PracticeScreen(Transform parent, PointerInput pointers) : base(parent, pointers, "EntrenamientoUI")
        {
            Title(Locale.Get("menu.practice"), Locale.Get("practice.subtitle"));
            float width = Columns * TileWidth + (Columns - 1) * TileGap;
            _grid = new TileGrid(Root, "Ejercicios", Drills.Length, Columns, new Vector2(960f - width * 0.5f, GridTop), new Vector2(TileWidth, TileHeight), TileGap);
            var size = new Vector2(OptionWidth, 66f);
            _taker = UiKit.Button(Root, "Pateador", new Vector2(960f - OptionStep, OptionsY), size, string.Empty, 24, UiTheme.Button);
            _side = UiKit.Button(Root, "Lado", new Vector2(960f, OptionsY), size, string.Empty, 24, UiTheme.Button);
            _range = UiKit.Button(Root, "Distancia", new Vector2(960f + OptionStep, OptionsY), size, string.Empty, 24, UiTheme.Button);
            _result = UiKit.Label(Root, "Resultado", new Vector2(960f, 172f), new Vector2(1700f, 44f), string.Empty, 28, UiTheme.Gold);
            _back = UiKit.Button(Root, "Atras", new Vector2(220f, 70f), new Vector2(300f, 84f), Locale.Get("common.back"), 32, UiTheme.Button);
            _challenge = UiKit.Button(Root, "Desafio", new Vector2(1010f, 90f), new Vector2(560f, 100f), string.Empty, 32, UiTheme.AccentDark);
            _start = UiKit.Button(Root, "Empezar", new Vector2(1598f, 90f), new Vector2(480f, 100f), string.Empty, 38, UiTheme.AccentDark);
        }

        /// <summary>Muestra la pantalla para el equipo elegido en los amistosos.</summary>
        /// <param name="team">Equipo de la persona (de ahí salen los pateadores).</param>
        /// <param name="result">Resultado del ejercicio que acaba de terminar, o null.</param>
        public void Show(TeamDefinition team, string result)
        {
            BackRequested = false;
            Choice = null;
            _result.text = result ?? string.Empty;
            SquadSelection squad = SquadSelection.Auto(team, Formations.Indoor3, 0);
            _takers = new string[squad.Starters.Count];
            for (int i = 0; i < _takers.Length; i++)
            {
                _takers[i] = PlayerLabels.Surname(TeamBuilder.DisplayName(team.Players[squad.Starters[i]])).ToUpperInvariant();
            }

            int selected = Mathf.Max(0, _grid.Selected);
            _tiles.Clear();
            for (int i = 0; i < Drills.Length; i++)
            {
                _tiles.Add(new TileSpec
                {
                    Title = Locale.Get(Keys[i]), Subtitle = Locale.Get(Keys[i] + ".desc"), Badge = BadgeOf(Drills[i]), Icon = Icons[i], Enabled = true, Tint = UiTheme.MosaicColor(i)
                });
            }

            _grid.SetTiles(_tiles);
            _grid.Select(selected);
            base.Show();
            Refresh();
        }

        private static string BadgeOf(PracticeDrill drill)
        {
            if (drill == PracticeDrill.Tutorial)
            {
                return Locale.Get(PracticeRecords.TutorialDone ? "practice.badge_done" : "practice.badge_start");
            }

            PracticeChallenge c = PracticeRecords.ChallengeOf(drill);
            int best = PracticeRecords.Best(drill);
            if (c == null)
            {
                return Locale.Get("menu.play");
            }

            if (best < 0)
            {
                return Locale.Get("practice.badge_new");
            }

            string medal = PracticeRecords.MedalName(c.MedalFor(best));
            return string.Format(Locale.Get("practice.badge_record"), best, c.Attempts) + (medal.Length > 0 ? " · " + medal : string.Empty);
        }

        private PracticeDrill Selected => Drills[Mathf.Clamp(_grid.Selected, 0, Drills.Length - 1)];

        private void Refresh()
        {
            PracticeDrill drill = Selected;
            PracticeChallenge c = PracticeRecords.ChallengeOf(drill);
            bool kicks = drill == PracticeDrill.FreeKicks;
            if (_options.Taker >= _takers.Length)
            {
                _options.Taker = -1;
            }

            _taker.SetVisible(kicks || drill == PracticeDrill.Penalties || drill == PracticeDrill.OneOnOne);
            _side.SetVisible(kicks);
            _range.SetVisible(kicks);
            _taker.Label.text = string.Format(Locale.Get("practice.taker"), _options.Taker < 0 ? Locale.Get("practice.taker_all") : _takers[_options.Taker]);
            _side.Label.text = string.Format(Locale.Get("practice.side"), Locale.Get("practice.side." + (int)_options.Side));
            _range.Label.text = string.Format(Locale.Get("practice.range"), Locale.Get("practice.range." + (int)_options.Range));
            _start.Label.text = Locale.Get(drill == PracticeDrill.Tutorial ? "practice.start_tutorial" : "practice.start");
            _challenge.SetVisible(c != null);
            if (c != null)
            {
                _challenge.Label.text = string.Format(Locale.Get("practice.start_challenge"), c.Attempts);
            }
        }

        private void Start(bool challenge)
        {
            _options.Challenge = challenge;
            Choice = Selected;
        }

        /// <summary>Procesa los toques del fotograma.</summary>
        public void Update()
        {
            BackRequested = BackKey;
            Choice = null;
            int n = Taps(out Vector2[] taps);
            for (int t = 0; t < n; t++)
            {
                Vector2 tap = taps[t];
                int hit = _grid.Hit(tap);
                if (hit >= 0)
                {
                    _grid.Select(hit);
                }
                else if (_back.Contains(tap))
                {
                    BackRequested = true;
                }
                else if (_start.Contains(tap))
                {
                    Start(false);
                }
                else if (_challenge.Contains(tap))
                {
                    Start(true);
                }
                else if (_taker.Contains(tap))
                {
                    _options.Taker = _options.Taker + 1 >= _takers.Length ? -1 : _options.Taker + 1;
                }
                else if (_side.Contains(tap))
                {
                    _options.Side = (PracticeSide)(((int)_options.Side + 1) % Sides);
                }
                else if (_range.Contains(tap))
                {
                    _options.Range = (PracticeRange)(((int)_options.Range + 1) % Ranges);
                }
                else
                {
                    continue;
                }

                Refresh();
            }
        }
    }
}
