using System;
using System.Collections.Generic;
using System.Globalization;
using Football.Core.Career;
using Football.Core.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Calendario del club del usuario: todos sus partidos de una temporada en orden de fecha (Apertura, Copa Argentina y Clausura), los jugados con
    /// su resultado (verde ganó, amarillo empató, rojo perdió) y los que faltan. Se cambia de temporada con las flechas; las temporadas viejas
    /// quedan guardadas, así que se puede ver todo lo jugado.
    /// </summary>
    public sealed class CareerCalendarScreen : CareerPage
    {
        private const int Rows = 13;
        private static readonly float[] Centres = { 175f, 520f, 1010f, 1245f, 1480f, 1740f };
        private static readonly float[] Widths = { 150f, 490f, 330f, 150f, 330f, 100f };

        private readonly TextGrid _grid;
        private readonly UiButton _seasonPrev, _seasonNext, _pagePrev, _pageNext, _back;
        private readonly Text _season, _page, _title;
        private List<int> _seasons = new List<int>();
        private int _seasonIndex;
        private int _offset;

        // Panel de simulación (abre con SIMULAR): hasta una fecha, una cantidad de partidos, el fin de temporada o varias temporadas.
        private const int DateStepDays = 7;
        private readonly GameObject _sim;
        private readonly UiButton _simOpen, _simStart, _simClose, _simLess, _simMore;
        private readonly UiButton[] _simModes = new UiButton[4];
        private readonly Text _simAmount, _simTarget, _simResult;
        private SimulationGoal _goal = SimulationGoal.UntilDate;
        private readonly int[] _amounts = { 30, 5, 1, 1 }; // días / partidos / (sin cantidad) / temporadas

        /// <summary>Crea la pantalla (oculta).</summary>
        public CareerCalendarScreen(Transform root, ICareerHost host) : base(root, "Calendario", host)
        {
            Transform p = Panel;
            UiTheme.Frame(p, "Fondo", new Vector2(960f, 565f), new Vector2(1840f, 810f));
            _title = UiTheme.Heading(p, "Titulo", new Vector2(330f, 932f), new Vector2(500f, 50f), Locale.Get("calendar.title"), 36, UiTheme.Accent);
            _seasonPrev = UiKit.Button(p, "TemporadaAnterior", new Vector2(1300f, 932f), new Vector2(90f, 54f), "<", 30, UiTheme.Button);
            _season = UiKit.Label(p, "Temporada", new Vector2(1480f, 932f), new Vector2(260f, 54f), string.Empty, 28, UiTheme.Text);
            _seasonNext = UiKit.Button(p, "TemporadaSiguiente", new Vector2(1660f, 932f), new Vector2(90f, 54f), ">", 30, UiTheme.Button);
            _grid = new TextGrid(p, "Partidos", new Vector2(100f, 872f), 52f, Centres, Widths, Rows + 1, 24);
            _pagePrev = UiKit.Button(p, "PaginaAnterior", new Vector2(900f, 120f), new Vector2(110f, 56f), "<", 30, UiTheme.Button);
            _pageNext = UiKit.Button(p, "PaginaSiguiente", new Vector2(1280f, 120f), new Vector2(110f, 56f), ">", 30, UiTheme.Button);
            _page = UiKit.Label(p, "Pagina", new Vector2(1090f, 120f), new Vector2(240f, 56f), string.Empty, 25, UiTheme.TextDim);
            _back = UiKit.Button(p, "Volver", new Vector2(250f, 120f), new Vector2(240f, 64f), Locale.Get("career.back"), 28, UiTheme.AccentDark);
            _simOpen = UiKit.Button(p, "Simular", new Vector2(560f, 120f), new Vector2(240f, 64f), Locale.Get("sim.open"), 28, UiTheme.Accent);

            _sim = new GameObject("Simulacion", typeof(RectTransform));
            _sim.transform.SetParent(p, false);
            var simRect = (RectTransform)_sim.transform;
            simRect.anchorMin = Vector2.zero;
            simRect.anchorMax = Vector2.zero;
            simRect.pivot = Vector2.zero;
            simRect.anchoredPosition = Vector2.zero;
            simRect.sizeDelta = new Vector2(1920f, 1080f);
            Transform s = _sim.transform;
            UiKit.Panel(s, "Velo", new Vector2(960f, 540f), new Vector2(1920f, 1080f), new Color(0f, 0f, 0f, 0.7f));
            UiTheme.Frame(s, "Tarjeta", new Vector2(960f, 540f), new Vector2(1200f, 700f));
            UiKit.Label(s, "Titulo", new Vector2(960f, 840f), new Vector2(1100f, 56f), Locale.Get("sim.title"), 36, UiTheme.Accent);
            string[] modeKeys = { "sim.mode.date", "sim.mode.matches", "sim.mode.season", "sim.mode.seasons" };
            for (int i = 0; i < _simModes.Length; i++)
            {
                _simModes[i] = UiKit.Button(s, "Modo" + i, new Vector2(960f + (i - 1.5f) * 280f, 750f), new Vector2(265f, 70f), Locale.Get(modeKeys[i]), 24, UiTheme.Button);
            }

            _simLess = UiKit.Button(s, "Menos", new Vector2(700f, 640f), new Vector2(110f, 70f), "-", 40, UiTheme.Button);
            _simAmount = UiKit.Label(s, "Cantidad", new Vector2(960f, 640f), new Vector2(380f, 70f), string.Empty, 34, UiTheme.Text);
            _simMore = UiKit.Button(s, "Mas", new Vector2(1220f, 640f), new Vector2(110f, 70f), "+", 40, UiTheme.Button);
            _simTarget = UiKit.Label(s, "Destino", new Vector2(960f, 540f), new Vector2(1080f, 80f), string.Empty, 24, UiTheme.TextDim);
            _simResult = UiKit.Label(s, "Resultado", new Vector2(960f, 410f), new Vector2(1080f, 150f), string.Empty, 26, UiTheme.Text);
            _simStart = UiKit.Button(s, "Empezar", new Vector2(760f, 250f), new Vector2(330f, 72f), Locale.Get("sim.start"), 30, UiTheme.Accent);
            _simClose = UiKit.Button(s, "Cerrar", new Vector2(1160f, 250f), new Vector2(330f, 72f), Locale.Get("sim.cancel"), 30, UiTheme.AccentDark);
            _sim.SetActive(false);
        }

        /// <summary>Hay un panel abierto encima del calendario.</summary>
        public bool ModalOpen => _sim.activeSelf;

        /// <summary>Cierra el panel de simulación si está abierto; devuelve verdadero si cerró algo.</summary>
        public bool CloseModal()
        {
            if (!_sim.activeSelf)
            {
                return false;
            }

            _sim.SetActive(false);
            return true;
        }

        private void OpenSimulation()
        {
            _simResult.text = string.Empty;
            _simClose.Label.text = Locale.Get("sim.cancel");
            _sim.SetActive(true);
            RefreshSimulation();
        }

        private void RefreshSimulation()
        {
            for (int i = 0; i < _simModes.Length; i++)
            {
                _simModes[i].Background.color = i == (int)_goal ? UiTheme.Accent : UiTheme.Button;
            }

            int amount = _amounts[(int)_goal];
            bool hasAmount = _goal != SimulationGoal.EndOfSeason;
            _simLess.SetVisible(hasAmount);
            _simMore.SetVisible(hasAmount);
            _simAmount.gameObject.SetActive(hasAmount);
            switch (_goal)
            {
                case SimulationGoal.UntilDate:
                    _simAmount.text = CareerText.Format("sim.amount.days", amount);
                    _simTarget.text = CareerText.Format("sim.target.date", TargetDate().ToString("dd/MM/yyyy", CultureInfo.InvariantCulture));
                    break;
                case SimulationGoal.Matches:
                    _simAmount.text = CareerText.Format("sim.amount.matches", amount);
                    _simTarget.text = Locale.Get("sim.target.matches");
                    break;
                case SimulationGoal.EndOfSeason:
                    _simTarget.text = Locale.Get("sim.target.season");
                    break;
                default:
                    _simAmount.text = CareerText.Format("sim.amount.seasons", amount);
                    _simTarget.text = Locale.Get("sim.target.seasons");
                    break;
            }
        }

        private DateTime TargetDate() => Data.Today.AddDays(_amounts[(int)SimulationGoal.UntilDate]);

        private void ChangeAmount(int direction)
        {
            int i = (int)_goal;
            switch (_goal)
            {
                case SimulationGoal.UntilDate:
                    _amounts[i] = Mathf.Clamp(_amounts[i] + direction * DateStepDays, DateStepDays, 730);
                    break;
                case SimulationGoal.Matches:
                    int step = (direction > 0 ? _amounts[i] : _amounts[i] - 1) >= 10 ? 5 : 1; // de 1 en 1 hasta 10 y de 5 en 5 después
                    _amounts[i] = Mathf.Clamp(_amounts[i] + direction * step, 1, 200);
                    break;
                default:
                    _amounts[i] = Mathf.Clamp(_amounts[i] + direction, 1, 10);
                    break;
            }
        }

        private void RunSimulation()
        {
            SimulationSummary r = Session.Simulate(_goal, _amounts[(int)_goal], TargetDate(), true);
            _simResult.text = CareerText.Format("sim.result", r.Days, r.Matches, r.Wins, r.Draws, r.Losses, r.SeasonsFinished)
                + "\n" + Locale.Get("sim.stop." + r.Stop.ToString().ToLowerInvariant())
                + (r.EventsAutoResolved > 0 ? "\n" + CareerText.Format("sim.events_auto", r.EventsAutoResolved) : string.Empty);
            _simClose.Label.text = Locale.Get("sim.close");
            _season.text = CareerText.Format("calendar.season", Season);
            _seasons = Session.SeasonsWithFixtures();
            _seasonIndex = Mathf.Max(0, _seasons.IndexOf(Data.Season));
            _offset = FirstUnplayedOffset();
            RefreshSimulation();
            Refresh();
            if (r.Stop == SimulationStop.Sacked)
            {
                _sim.SetActive(false);
                Host.SetStatus(Locale.Get("career.sacked"));
                Host.Request(CareerAction.Sacked);
                return;
            }

            if (r.SeasonsFinished > 0)
            {
                Host.SetStatus(Locale.Get("career.season_over"));
            }

            Host.Request(CareerAction.AutoSave);
            if (r.Stop == SimulationStop.SponsorChoice)
            {
                _sim.SetActive(false);
                Host.Open(CareerSection.Sponsor);
            }
            else if (r.Stop == SimulationStop.Contract)
            {
                _sim.SetActive(false);
                Host.OpenCoachContract(0, CareerSection.Calendar);
            }
            else if (r.Stop == SimulationStop.Event)
            {
                _sim.SetActive(false);
                Host.CheckPopups(); // el evento que frenó la simulación
            }
        }

        /// <inheritdoc />
        public override void SetVisible(bool visible)
        {
            if (visible)
            {
                _seasons = Session.SeasonsWithFixtures();
                _seasonIndex = Mathf.Max(0, _seasons.IndexOf(Data.Season)); // empieza en la temporada en curso
                _offset = FirstUnplayedOffset();
            }

            base.SetVisible(visible);
        }

        private int Season => _seasons.Count == 0 ? Data.Season : _seasons[Mathf.Clamp(_seasonIndex, 0, _seasons.Count - 1)];

        /// <summary>Página donde está el próximo partido por jugar, para que se vea lo que viene.</summary>
        private int FirstUnplayedOffset()
        {
            List<Fixture> mine = Session.CalendarFixtures(Season);
            int next = mine.FindIndex(f => !f.IsPlayed);
            return next < 0 ? 0 : next / Rows * Rows;
        }

        /// <inheritdoc />
        public override void Refresh()
        {
            if (Session == null)
            {
                return;
            }

            CareerData d = Data;
            List<Fixture> mine = Session.CalendarFixtures(Season);
            _season.text = CareerText.Format("calendar.season", Season);
            _seasonPrev.SetVisible(_seasonIndex < _seasons.Count - 1);
            _seasonNext.SetVisible(_seasonIndex > 0);
            _grid.Clear();
            _grid.SetRow(0, Locale.Get("calendar.col.date"), Locale.Get("calendar.col.competition"), Locale.Get("calendar.col.home"),
                Locale.Get("calendar.col.score"), Locale.Get("calendar.col.away"), string.Empty);
            int next = mine.FindIndex(f => !f.IsPlayed);
            for (int k = 0; k < Rows && _offset + k < mine.Count; k++)
            {
                Fixture f = mine[_offset + k];
                int row = k + 1;
                string competition = Session.IsContinental(f) ? CareerText.ContinentalRound(Session, f, true)
                    : CareerSession.IsPreSeason(f) ? CareerText.PreSeasonRound(Session, f) : Session.CompetitionName(f) + "  ·  " + (CareerSession.IsCup(f)
                    ? CareerText.CupStage(Session.TiesInRound(f), f.Round)
                    : CareerText.Format("career.matchday", f.Round));
                _grid.SetRow(row, f.Date.ToString("dd/MM/yy", CultureInfo.InvariantCulture), competition, CareerText.Fit(d.Club(f.HomeClubId).Name, 24), CareerText.Score(f),
                    CareerText.Fit(d.Club(f.AwayClubId).Name, 24), Letter(f));
                bool userHome = f.HomeClubId == d.UserClubId;
                _grid.SetColor(row, userHome ? 2 : 4, UiTheme.Accent);
                _grid.SetColor(row, 5, ResultColor(f));
                if (Session.IsContinental(f) || CareerSession.IsCup(f) || CareerSession.IsPreSeason(f))
                {
                    _grid.SetColor(row, 1, UiTheme.Gold);
                }

                _grid.Highlight(row, _offset + k == next);
            }

            int pages = Mathf.Max(1, (mine.Count + Rows - 1) / Rows);
            _page.text = pages > 1 ? CareerText.Format("career.page", _offset / Rows + 1, pages) : string.Empty;
            _pagePrev.SetVisible(pages > 1);
            _pageNext.SetVisible(pages > 1);
        }

        private string Letter(Fixture f)
        {
            if (!f.IsPlayed)
            {
                return string.Empty;
            }

            int mine = f.HomeClubId == Data.UserClubId ? f.HomeGoals.Value : f.AwayGoals.Value;
            int theirs = f.HomeClubId == Data.UserClubId ? f.AwayGoals.Value : f.HomeGoals.Value;
            if (mine == theirs && CareerSession.IsCup(f))
            {
                return Locale.Get(Session.CupWinner(f) == Data.UserClubId ? "calendar.win" : "calendar.loss"); // la copa se define por penales
            }

            if (mine == theirs && f.HomePenalties.HasValue && (CareerSession.IsPreSeason(f) || Session.IsContinental(f)))
            {
                return Locale.Get(f.HomePenalties > f.AwayPenalties == (f.HomeClubId == Data.UserClubId) ? "calendar.win" : "calendar.loss"); // los torneos de verano, también
            }

            return Locale.Get(mine > theirs ? "calendar.win" : mine == theirs ? "calendar.draw" : "calendar.loss");
        }

        private Color ResultColor(Fixture f)
        {
            string l = Letter(f);
            return l == Locale.Get("calendar.win") ? StatusColors.Good : l == Locale.Get("calendar.draw") ? StatusColors.Fair : StatusColors.Bad;
        }

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            if (_sim.activeSelf)
            {
                TapSimulation(p);
                return;
            }

            if (_simOpen.Contains(p))
            {
                OpenSimulation();
                return;
            }

            if (_back.Contains(p))
            {
                Host.Open(Host.TakeBack(CareerSection.Hub));
                return;
            }

            if (_seasonPrev.Root.activeSelf && _seasonPrev.Contains(p))
            {
                _seasonIndex = Mathf.Min(_seasons.Count - 1, _seasonIndex + 1);
                _offset = FirstUnplayedOffset();
            }
            else if (_seasonNext.Root.activeSelf && _seasonNext.Contains(p))
            {
                _seasonIndex = Mathf.Max(0, _seasonIndex - 1);
                _offset = FirstUnplayedOffset();
            }
            else if (_pagePrev.Root.activeSelf && _pagePrev.Contains(p))
            {
                _offset = Mathf.Max(0, _offset - Rows);
            }
            else if (_pageNext.Root.activeSelf && _pageNext.Contains(p) && _offset + Rows < Session.CalendarFixtures(Season).Count)
            {
                _offset += Rows;
            }

            Refresh();
        }

        private void TapSimulation(Vector2 p)
        {
            if (_simClose.Contains(p))
            {
                _sim.SetActive(false);
                return;
            }

            if (_simStart.Contains(p))
            {
                RunSimulation();
                return;
            }

            for (int i = 0; i < _simModes.Length; i++)
            {
                if (_simModes[i].Contains(p))
                {
                    _goal = (SimulationGoal)i;
                    _simResult.text = string.Empty;
                }
            }

            if (_simLess.Root.activeSelf && _simLess.Contains(p))
            {
                ChangeAmount(-1);
            }
            else if (_simMore.Root.activeSelf && _simMore.Contains(p))
            {
                ChangeAmount(1);
            }

            RefreshSimulation();
        }
    }
}
