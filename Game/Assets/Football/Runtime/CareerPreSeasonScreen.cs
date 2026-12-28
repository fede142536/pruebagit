using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Career;
using Football.Core.Domain;
using Football.Core.Management;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Pretemporada (D-322 a D-324). Arriba, la línea de tiempo: vacaciones, el trabajo de cada semana y los partidos hasta el debut. Abajo, tres vistas: el plan (cuántas
    /// vacaciones, qué se trabaja y cómo se llega al debut comparado con los rivales), las invitaciones a torneos de verano (rivales, premio y fechas) y los amistosos
    /// contra cualquier club, con lo que dejarían antes de arreglarlos.
    /// </summary>
    public sealed class CareerPreSeasonScreen : CareerPage
    {
        private enum View { Plan, Cups, Friendlies }

        private const int Views = 3, MaxWeeks = 6, CupRows = 4, MaxRivals = 3, MatchRows = 7, MaxMarks = 8;
        private const float Left = 90f, Right = 1830f, TabY = 930f, StripY = 800f, StripHeight = 92f, MarkY = 712f, BodyTop = 636f;
        private const float WeekRow = 82f, CupRow = 140f, MatchRow = 74f, DaysPerWeek = 7f;
        private static readonly string[] ViewKeys = { "pre.view.plan", "pre.view.cups", "pre.view.friendlies" };
        private static readonly TrainingFocus[] Focuses =
        {
            TrainingFocus.Physical, TrainingFocus.Balanced, TrainingFocus.Technical, TrainingFocus.Attacking, TrainingFocus.Defending, TrainingFocus.Recovery
        };

        private readonly CareerMarketFilters.OpenPicker _pick;
        private readonly UiButton[] _views = new UiButton[Views];
        private readonly Transform[] _groups = new Transform[Views];
        private readonly Transform _strip;
        private readonly UiButton _back;
        private readonly Text _summary, _closed;

        // Línea de tiempo.
        private readonly Image _holidayBox, _today, _past;
        private readonly Text _holidayText, _todayText, _openerText;
        private readonly Image[] _weekBox = new Image[MaxWeeks], _markLine = new Image[MaxMarks];
        private readonly Text[] _weekBoxText = new Text[MaxWeeks], _markText = new Text[MaxMarks];
        private readonly ClubCrest[] _mark = new ClubCrest[MaxMarks];

        // Plan.
        private readonly UiButton _lessWeeks, _moreWeeks, _confirm;
        private readonly Text _weeksValue, _weeksText, _mineValue, _rivalsValue, _nowValue, _advice;
        private readonly UiBar _mine, _rivals, _now;
        private readonly Text[] _weekName = new Text[MaxWeeks], _weekEffect = new Text[MaxWeeks];
        private readonly UiButton[] _weekFocus = new UiButton[MaxWeeks];

        // Torneos.
        private readonly Image[] _cupCard = new Image[CupRows];
        private readonly Text[] _cupName = new Text[CupRows], _cupDates = new Text[CupRows], _cupMoney = new Text[CupRows], _cupState = new Text[CupRows];
        private readonly ClubCrest[,] _cupCrest = new ClubCrest[CupRows, MaxRivals];
        private readonly Text[,] _cupRival = new Text[CupRows, MaxRivals];
        private readonly StarRating[,] _cupLevel = new StarRating[CupRows, MaxRivals];
        private readonly Transform[,] _cupLevelGroup = new Transform[CupRows, MaxRivals];
        private readonly UiButton[] _join = new UiButton[CupRows], _decline = new UiButton[CupRows];
        private readonly Text _noCups;
        private readonly List<PreSeasonCup> _cups = new List<PreSeasonCup>();

        // Amistosos.
        private readonly Transform _arrangeGroup;
        private readonly UiButton _league, _club, _dayLess, _dayMore, _atHome, _away, _arrange;
        private readonly ClubCrest _rivalCrest;
        private readonly StarRating _rivalStars;
        private readonly Text _day, _quote, _income, _noMatches;
        private readonly Text[] _matchText = new Text[MatchRows], _matchNote = new Text[MatchRows];
        private readonly ClubCrest[] _matchCrest = new ClubCrest[MatchRows];
        private readonly UiButton[] _cancel = new UiButton[MatchRows];
        private List<PreSeasonMatch> _matches = new List<PreSeasonMatch>();
        private List<DateTime> _days = new List<DateTime>();
        private MarketLeague _pickedLeague = new MarketLeague(MarketLeagueKind.FirstDivision);
        private int _rival, _owner;
        private DateTime _opener;
        private DateTime _date;
        private bool _home = true;
        private View _view;

        /// <summary>Crea la pantalla (oculta).</summary>
        /// <param name="root">Área de diseño del contenedor.</param>
        /// <param name="host">Contenedor.</param>
        /// <param name="pick">Cuadro para elegir de una lista (el mismo del mercado).</param>
        public CareerPreSeasonScreen(Transform root, ICareerHost host, CareerMarketFilters.OpenPicker pick) : base(root, "Pretemporada", host)
        {
            _pick = pick;
            Transform p = Panel;
            UiTheme.Frame(p, "Fondo", new Vector2(960f, 520f), new Vector2(1850f, 918f));
            for (int i = 0; i < Views; i++)
            {
                _views[i] = UiKit.Button(p, "Vista" + i, new Vector2(215f + i * 262f, TabY), new Vector2(250f, 62f), string.Empty, 27, UiTheme.Button);
            }

            _summary = UiKit.Label(p, "Resumen", new Vector2(1259f, TabY), new Vector2(790f, 62f), string.Empty, 27, UiTheme.Text);
            _back = UiKit.Button(p, "Volver", new Vector2(1745f, TabY), new Vector2(180f, 62f), Locale.Get("career.back"), 27, UiTheme.AccentDark);
            _closed = UiKit.Label(p, "Cerrada", new Vector2(960f, 760f), new Vector2(1500f, 130f), Locale.Get("pre.closed"), 30, UiTheme.TextDim);

            _strip = CreateGroup(p, "LineaDeTiempo");
            _holidayBox = UiKit.Panel(_strip, "Vacaciones", Vector2.zero, Vector2.one, new Color(0.34f, 0.27f, 0.12f));
            _holidayText = UiKit.Label(_strip, "VacacionesTexto", Vector2.zero, Vector2.one, string.Empty, 26, UiTheme.Gold);
            for (int w = 0; w < MaxWeeks; w++)
            {
                _weekBox[w] = UiKit.Panel(_strip, "Semana" + w, Vector2.zero, Vector2.one, UiTheme.Button);
                _weekBoxText[w] = UiKit.Label(_strip, "SemanaTexto" + w, Vector2.zero, Vector2.one, string.Empty, 25, UiTheme.Text);
            }

            _openerText = UiKit.Label(_strip, "Debut", new Vector2(Right - 97f, MarkY + 14f), new Vector2(190f, 66f), string.Empty, 25, UiTheme.AccentText, TextAnchor.MiddleRight);
            for (int m = 0; m < MaxMarks; m++)
            {
                _markLine[m] = UiKit.Panel(_strip, "Marca" + m, Vector2.zero, new Vector2(4f, 26f), UiTheme.Gold);
                _mark[m] = new ClubCrest(_strip, Vector2.zero, 54f);
                _markText[m] = UiKit.Label(_strip, "MarcaDia" + m, Vector2.zero, new Vector2(80f, 40f), string.Empty, 23, UiTheme.Gold, TextAnchor.MiddleLeft);
            }

            _past = UiKit.Panel(_strip, "Pasado", Vector2.zero, Vector2.one, new Color(0f, 0f, 0f, 0.38f)); // los días que ya pasaron, apagados
            _holidayText.transform.SetAsLastSibling(); // los textos, encima de lo apagado: se leen enteros
            foreach (Text week in _weekBoxText)
            {
                week.transform.SetAsLastSibling();
            }

            _today = UiKit.Panel(_strip, "Hoy", Vector2.zero, new Vector2(6f, 26f), UiTheme.Text);
            _todayText = UiKit.Label(_strip, "HoyTexto", Vector2.zero, new Vector2(120f, 34f), Locale.Get("pre.today"), 22, UiTheme.Text);

            Transform plan = _groups[0] = CreateGroup(p, "Plan");
            Title(plan, "TituloVacaciones", 490f, "pre.holiday_title");
            _lessWeeks = UiKit.Button(plan, "MenosSemanas", new Vector2(140f, 556f), new Vector2(100f, 76f), "-", 40, UiTheme.Button);
            _weeksValue = UiKit.Label(plan, "Semanas", new Vector2(390f, 556f), new Vector2(370f, 70f), string.Empty, 31, UiTheme.Text);
            _moreWeeks = UiKit.Button(plan, "MasSemanas", new Vector2(640f, 556f), new Vector2(100f, 76f), "+", 40, UiTheme.Button);
            _weeksText = UiKit.Label(plan, "SemanasTexto", new Vector2(490f, 462f), new Vector2(800f, 88f), string.Empty, 25, UiTheme.TextDim, TextAnchor.UpperLeft);
            Title(plan, "TituloFisico", 490f, "pre.fitness_title", 388f);
            _now = Bar(plan, "Hoy", 336f, "pre.fitness.now", out _nowValue);
            _mine = Bar(plan, "Debut", 288f, "pre.fitness.opener", out _mineValue);
            _rivals = Bar(plan, "Rivales", 240f, "pre.fitness.rivals", out _rivalsValue);
            _advice = UiKit.Label(plan, "Consejo", new Vector2(490f, 172f), new Vector2(800f, 74f), string.Empty, 25, UiTheme.Text, TextAnchor.UpperLeft);
            _confirm = UiKit.Button(plan, "Confirmar", new Vector2(490f, 104f), new Vector2(800f, 62f), Locale.Get("pre.confirm"), 28, UiTheme.AccentDark);
            Title(plan, "TituloSemanas", 1395f, "pre.weeks_title");
            for (int w = 0; w < MaxWeeks; w++)
            {
                float y = 558f - w * WeekRow;
                _weekName[w] = UiKit.Label(plan, "SemanaNombre" + w, new Vector2(1130f, y), new Vector2(270f, 70f), string.Empty, 25, UiTheme.Text, TextAnchor.MiddleLeft);
                _weekFocus[w] = UiKit.Button(plan, "SemanaTrabajo" + w, new Vector2(1385f, y), new Vector2(270f, 68f), string.Empty, 27, UiTheme.Button);
                _weekEffect[w] = UiKit.Label(plan, "SemanaEfecto" + w, new Vector2(1682f, y), new Vector2(300f, 70f), string.Empty, 23, UiTheme.TextDim, TextAnchor.MiddleLeft);
            }

            Transform cups = _groups[1] = CreateGroup(p, "Torneos");
            for (int i = 0; i < CupRows; i++)
            {
                float y = CupY(i);
                _cupCard[i] = UiKit.Panel(cups, "Torneo" + i, new Vector2(960f, y), new Vector2(Right - Left, CupRow - 10f), UiTheme.Button);
                _cupName[i] = UiKit.Label(cups, "TorneoNombre" + i, new Vector2(335f, y + 37f), new Vector2(460f, 46f), string.Empty, 31, UiTheme.Gold, TextAnchor.MiddleLeft);
                _cupDates[i] = UiKit.Label(cups, "TorneoFechas" + i, new Vector2(335f, y - 23f), new Vector2(460f, 72f), string.Empty, 24, UiTheme.TextDim, TextAnchor.MiddleLeft);
                for (int r = 0; r < MaxRivals; r++)
                {
                    float x = RivalX + r * RivalStep;
                    _cupCrest[i, r] = new ClubCrest(cups, new Vector2(x, y + 28f), 62f);
                    _cupRival[i, r] = UiKit.Label(cups, "TorneoRival" + i + "_" + r, new Vector2(x, y - 21f), new Vector2(172f, 34f), string.Empty, 23, UiTheme.Text);
                    _cupLevelGroup[i, r] = CreateGroup(cups, "TorneoNivel" + i + "_" + r);
                    _cupLevel[i, r] = new StarRating(_cupLevelGroup[i, r], new Vector2(x, y - 49f));
                }

                _cupMoney[i] = UiKit.Label(cups, "TorneoPremio" + i, new Vector2(1292f, y), new Vector2(330f, 116f), string.Empty, 25, UiTheme.Text, TextAnchor.MiddleLeft);
                _join[i] = UiKit.Button(cups, "Aceptar" + i, new Vector2(1555f, y), new Vector2(180f, 88f), Locale.Get("pre.join"), 27, UiTheme.AccentDark);
                _decline[i] = UiKit.Button(cups, "Rechazar" + i, new Vector2(1738f, y), new Vector2(170f, 88f), Locale.Get("pre.decline"), 26, UiTheme.Button);
                _cupState[i] = UiKit.Label(cups, "TorneoEstado" + i, new Vector2(1645f, y), new Vector2(350f, 116f), string.Empty, 25, UiTheme.AccentText);
            }

            _noCups = UiKit.Label(cups, "SinTorneos", new Vector2(960f, 420f), new Vector2(1400f, 120f), Locale.Get("pre.no_cups"), 30, UiTheme.TextDim);

            Transform friendlies = _groups[2] = CreateGroup(p, "Amistosos");
            _arrangeGroup = CreateGroup(friendlies, "Arreglar");
            Transform a = _arrangeGroup;
            Title(a, "TituloArreglar", 490f, "pre.arrange_title");
            _league = UiKit.Button(a, "Liga", new Vector2(395f, 560f), new Vector2(610f, 68f), string.Empty, 26, UiTheme.Button);
            _club = UiKit.Button(a, "Rival", new Vector2(395f, 482f), new Vector2(610f, 68f), string.Empty, 30, UiTheme.Button);
            _rivalCrest = new ClubCrest(a, new Vector2(800f, 545f), 100f);
            _rivalStars = new StarRating(a, new Vector2(800f, 468f));
            _atHome = UiKit.Button(a, "Local", new Vector2(238f, 400f), new Vector2(296f, 68f), Locale.Get("pre.at_home"), 26, UiTheme.Button);
            _away = UiKit.Button(a, "Visitante", new Vector2(552f, 400f), new Vector2(296f, 68f), Locale.Get("pre.away"), 26, UiTheme.Button);
            _dayLess = UiKit.Button(a, "DiaAntes", new Vector2(140f, 318f), new Vector2(100f, 68f), "<", 32, UiTheme.Button);
            _day = UiKit.Label(a, "Dia", new Vector2(395f, 318f), new Vector2(390f, 68f), string.Empty, 30, UiTheme.Text);
            _dayMore = UiKit.Button(a, "DiaDespues", new Vector2(650f, 318f), new Vector2(100f, 68f), ">", 32, UiTheme.Button);
            _quote = UiKit.Label(a, "Publico", new Vector2(490f, 244f), new Vector2(800f, 64f), string.Empty, 25, UiTheme.TextDim, TextAnchor.MiddleLeft);
            _income = UiKit.Label(a, "Ingreso", new Vector2(490f, 184f), new Vector2(800f, 52f), string.Empty, 31, UiTheme.Gold, TextAnchor.MiddleLeft);
            _arrange = UiKit.Button(a, "ArreglarAmistoso", new Vector2(490f, 108f), new Vector2(800f, 72f), string.Empty, 29, UiTheme.AccentDark);
            Title(friendlies, "TituloPartidos", 1395f, "pre.matches_title");
            _noMatches = UiKit.Label(friendlies, "SinPartidos", new Vector2(1395f, 400f), new Vector2(800f, 90f), Locale.Get("pre.no_matches"), 27, UiTheme.TextDim);
            for (int i = 0; i < MatchRows; i++)
            {
                float y = 562f - i * MatchRow;
                _matchCrest[i] = new ClubCrest(friendlies, new Vector2(1000f, y), 58f);
                _matchText[i] = UiKit.Label(friendlies, "Partido" + i, new Vector2(1235f, y), new Vector2(390f, MatchRow - 6f), string.Empty, 27, UiTheme.Text, TextAnchor.MiddleLeft);
                _matchNote[i] = UiKit.Label(friendlies, "PartidoNota" + i, new Vector2(1540f, y), new Vector2(210f, MatchRow - 6f), string.Empty, 24, UiTheme.TextDim, TextAnchor.MiddleLeft);
                _cancel[i] = UiKit.Button(friendlies, "Cancelar" + i, new Vector2(1745f, y), new Vector2(170f, 58f), Locale.Get("pre.cancel"), 23, UiTheme.Button);
            }
        }

        private const float RivalX = 660f, RivalStep = 178f;

        private static float CupY(int row) => 574f - row * CupRow;

        private static void Title(Transform p, string name, float x, string key, float y = BodyTop - 12f) =>
            UiKit.Label(p, name, new Vector2(x, y), new Vector2(800f, 40f), Locale.Get(key), 28, UiTheme.Gold, TextAnchor.MiddleLeft);

        private static UiBar Bar(Transform p, string name, float y, string key, out Text value)
        {
            UiKit.Label(p, name + "Titulo", new Vector2(240f, y), new Vector2(300f, 40f), Locale.Get(key), 26, UiTheme.Text, TextAnchor.MiddleLeft);
            value = UiKit.Label(p, name + "Valor", new Vector2(840f, y), new Vector2(100f, 40f), string.Empty, 29, UiTheme.Text, TextAnchor.MiddleRight);
            return new UiBar(p, name + "Barra", new Vector2(590f, y), new Vector2(380f, 24f));
        }

        /// <summary>Elige la vista: 0 el plan, 1 los torneos, 2 los amistosos.</summary>
        /// <param name="view">Vista.</param>
        public void ShowView(int view)
        {
            _view = (View)Mathf.Clamp(view, 0, Views - 1);
            _opener = Session.PreSeason?.Opener ?? default;
        }

        /// <inheritdoc />
        public override void Refresh()
        {
            if (Session == null)
            {
                return;
            }

            if (_opener != (Session.PreSeason?.Opener ?? default))
            {
                ShowView((int)View.Plan); // cada pretemporada empieza por el plan
            }

            bool active = Session.PreSeasonActive;
            int offers = Session.PreSeasonOffers().Count;
            for (int i = 0; i < Views; i++)
            {
                _views[i].Label.text = Locale.Get(ViewKeys[i]) + (i == (int)View.Cups && offers > 0 ? "  (" + CareerText.Num(offers) + ")" : string.Empty);
                Mark(_views[i], i == (int)_view);
                _groups[i].gameObject.SetActive(i == (int)_view && (active || i != (int)View.Plan));
            }

            _strip.gameObject.SetActive(active);
            _closed.gameObject.SetActive(!active);
            _summary.text = active ? Summary() : string.Empty;
            if (active)
            {
                RefreshStrip();
                RefreshPlan();
            }

            RefreshCups();
            RefreshFriendlies(active);
        }

        private static void Mark(UiButton button, bool on)
        {
            button.Background.color = on ? UiTheme.Selected : UiTheme.Button;
            button.Label.color = on ? UiTheme.AccentStrong : UiTheme.TextDim;
        }

        private string Summary()
        {
            PreSeasonPlan plan = Session.PreSeason;
            int opener = Mathf.Max(0, (int)(plan.Opener - Data.Today).TotalDays);
            return Session.OnHoliday ? CareerText.Format("pre.summary_holiday", CareerText.ShortDate(plan.Return), opener) : CareerText.Format("pre.summary_work", opener);
        }

        // ------------------------------------------------------------------ línea de tiempo

        private float X(DateTime day)
        {
            PreSeasonPlan plan = Session.PreSeason;
            return Mathf.Lerp(Left, Right, (float)((day - plan.HolidayStart).TotalDays / (plan.Opener - plan.HolidayStart).TotalDays));
        }

        private static void Box(Image box, Text text, float from, float to)
        {
            const float gap = 4f, margin = 10f;
            box.rectTransform.anchoredPosition = text.rectTransform.anchoredPosition = new Vector2((from + to) * 0.5f, StripY);
            box.rectTransform.sizeDelta = new Vector2(Mathf.Max(1f, to - from - gap), StripHeight);
            text.rectTransform.sizeDelta = new Vector2(Mathf.Max(1f, to - from - gap - margin), StripHeight);
        }

        private void RefreshStrip()
        {
            PreSeasonPlan plan = Session.PreSeason;
            Box(_holidayBox, _holidayText, X(plan.HolidayStart), X(plan.Return));
            _holidayText.text = CareerText.Format("pre.strip_holiday", plan.HolidayDays);
            for (int w = 0; w < MaxWeeks; w++)
            {
                bool on = w < plan.Weeks.Count;
                _weekBox[w].gameObject.SetActive(on);
                _weekBoxText[w].gameObject.SetActive(on);
                if (on)
                {
                    DateTime start = Session.WeekStart(w);
                    Box(_weekBox[w], _weekBoxText[w], X(start), X(start.AddDays(DaysPerWeek)));
                    _weekBox[w].color = FocusColor(plan.Weeks[w]);
                    _weekBoxText[w].text = CareerText.ShortDate(start) + "\n" + Locale.Get("pre.focus." + (int)plan.Weeks[w]);
                }
            }

            _openerText.text = CareerText.Format("pre.strip_opener", CareerText.ShortDate(plan.Opener));
            float today = X(Data.Today);
            _past.rectTransform.anchoredPosition = new Vector2((Left + today) * 0.5f, StripY);
            _past.rectTransform.sizeDelta = new Vector2(Mathf.Max(0f, today - Left), StripHeight);
            _today.rectTransform.anchoredPosition = new Vector2(Mathf.Clamp(today, Left + 3f, Right), StripY + StripHeight * 0.5f + 4f);
            _todayText.rectTransform.anchoredPosition = new Vector2(Mathf.Clamp(today, Left + 24f, Right - 60f), StripY + StripHeight * 0.5f + 28f);
            _matches = Session.UserPreSeasonMatches();
            for (int m = 0; m < MaxMarks; m++)
            {
                bool on = m < _matches.Count;
                _markLine[m].gameObject.SetActive(on);
                _markText[m].gameObject.SetActive(on);
                _mark[m].SetVisible(on);
                if (on)
                {
                    PreSeasonMatch match = _matches[m];
                    float x = X(match.Date) + (X(match.Date.AddDays(1)) - X(match.Date)) * 0.5f;
                    _markLine[m].rectTransform.anchoredPosition = new Vector2(x, StripY - StripHeight * 0.5f - 10f);
                    _mark[m].Root.anchoredPosition = new Vector2(x, MarkY);
                    _mark[m].Set(TeamOf(Data.Club(RivalOf(match))));
                    _markText[m].rectTransform.anchoredPosition = new Vector2(x + 72f, MarkY);
                    _markText[m].text = CareerText.ShortDate(match.Date);
                }
            }
        }

        private int RivalOf(PreSeasonMatch m) => m.HomeClubId == Data.UserClubId ? m.AwayClubId : m.HomeClubId;

        private static Color FocusColor(TrainingFocus focus)
        {
            switch (focus)
            {
                case TrainingFocus.Physical: return new Color(0.52f, 0.20f, 0.16f);
                case TrainingFocus.Balanced: return new Color(0.13f, 0.30f, 0.52f);
                case TrainingFocus.Recovery: return new Color(0.11f, 0.38f, 0.28f);
                default: return new Color(0.30f, 0.21f, 0.50f);
            }
        }

        // ------------------------------------------------------------------ plan

        private void RefreshPlan()
        {
            PreSeasonPlan plan = Session.PreSeason;
            PreSeasonConfig cfg = Session.PreSeasonSettings;
            int weeks = plan.Weeks.Count;
            _lessWeeks.SetUsable(Session.CanPrepare(weeks - 1));
            _moreWeeks.SetUsable(Session.CanPrepare(weeks + 1));
            _weeksValue.text = CareerText.Format("pre.weeks_value", weeks);
            string holiday = CareerText.Format("pre.holiday_days", plan.HolidayDays, CareerText.ShortDate(plan.Return));
            _weeksText.text = holiday + " " + Locale.Get(!Session.OnHoliday ? "pre.holiday_over" : plan.HolidayDays < cfg.ShortHolidayDays ? "pre.holiday_short"
                : plan.HolidayDays >= cfg.LongHolidayDays ? "pre.holiday_long" : "pre.holiday_even");

            float now = Session.SquadEnergy(), mine = Session.OpenerForecast(), rivals = Session.RivalEnergyOn(plan.Opener);
            Fill(_now, _nowValue, now, UiTheme.TextDim);
            Fill(_mine, _mineValue, mine, mine >= rivals - cfg.EvenEnergy ? UiTheme.Accent : UiTheme.Danger);
            Fill(_rivals, _rivalsValue, rivals, UiTheme.Amber);
            _advice.text = Locale.Get(mine > rivals + cfg.EvenEnergy ? "pre.advice_better" : mine >= rivals - cfg.EvenEnergy ? "pre.advice_even" : "pre.advice_worse");
            _confirm.SetVisible(!plan.Confirmed);
            for (int w = 0; w < MaxWeeks; w++)
            {
                bool on = w < weeks;
                _weekFocus[w].SetVisible(on);
                _weekName[w].gameObject.SetActive(on);
                _weekEffect[w].gameObject.SetActive(on);
                if (!on)
                {
                    continue;
                }

                DateTime start = Session.WeekStart(w);
                bool open = Session.CanChangeWeek(w), current = open && start <= Data.Today;
                _weekName[w].text = CareerText.Format("pre.week", w + 1) + "\n" + (current ? Locale.Get("pre.week_now")
                    : CareerText.Format("pre.week_days", CareerText.ShortDate(start), CareerText.ShortDate(start.AddDays(DaysPerWeek - 1))));
                _weekName[w].color = open ? UiTheme.Text : UiTheme.TextMuted;
                _weekFocus[w].Label.text = Locale.Get("pre.focus." + (int)plan.Weeks[w]);
                _weekFocus[w].Label.color = open ? UiTheme.Text : UiTheme.TextMuted;
                _weekFocus[w].Background.color = open ? FocusColor(plan.Weeks[w]) : UiTheme.Button;
                _weekEffect[w].text = open ? Locale.Get("pre.focus_effect." + (int)plan.Weeks[w]) : Locale.Get("pre.week_done");
            }
        }

        private static void Fill(UiBar bar, Text value, float share, Color color)
        {
            bar.Set(share, color);
            value.text = CareerText.Percent(share);
        }

        private void PickFocus(int week)
        {
            if (!Session.CanChangeWeek(week))
            {
                Host.SetStatus(Locale.Get("pre.week_done"));
                return;
            }

            TrainingFocus now = Session.PreSeason.Weeks[week];
            _pick(CareerText.Format("pre.pick_focus", week + 1), Focuses.Select(f => Locale.Get("pre.focus." + (int)f)).ToArray(), Array.IndexOf(Focuses, now), i =>
            {
                Session.SetWeekFocus(week, Focuses[i]);
                Changed(null);
            });
        }

        // Todo cambio se guarda en el momento, como en el resto de la carrera.
        private void Changed(string status)
        {
            if (status != null)
            {
                Host.SetStatus(status);
            }

            Refresh();
            Host.Request(CareerAction.AutoSave);
        }

        // ------------------------------------------------------------------ torneos

        private void RefreshCups()
        {
            _cups.Clear();
            _cups.AddRange(Session.JoinedPreSeasonCups());
            _cups.AddRange(Session.PreSeasonOffers());
            _noCups.gameObject.SetActive(_cups.Count == 0 && Session.PreSeasonActive);
            for (int i = 0; i < CupRows; i++)
            {
                bool on = i < _cups.Count;
                _cupCard[i].gameObject.SetActive(on);
                PreSeasonCup cup = on ? _cups[i] : null;
                bool offered = on && cup.State == PreSeasonCupState.Offered;
                _join[i].SetVisible(offered);
                _decline[i].SetVisible(offered);
                _cupName[i].text = on ? Locale.Get(cup.NameKey) : string.Empty;
                _cupDates[i].text = on ? Dates(cup) : string.Empty;
                _cupMoney[i].text = on ? Prizes(cup) : string.Empty;
                _cupState[i].text = on && !offered ? StateOf(cup) : string.Empty;
                _cupState[i].color = on && cup.ChampionClubId == Data.UserClubId ? UiTheme.Gold : UiTheme.AccentText;
                for (int r = 0; r < MaxRivals; r++)
                {
                    bool rival = on && r + 1 < cup.ClubIds.Count;
                    if (rival)
                    {
                        float shift = (MaxRivals - (cup.ClubIds.Count - 1)) * RivalStep * 0.5f, x = RivalX + r * RivalStep + shift; // con menos rivales, centrados en su columna
                        _cupCrest[i, r].Root.anchoredPosition = new Vector2(x, CupY(i) + 28f);
                        _cupRival[i, r].rectTransform.anchoredPosition = new Vector2(x, CupY(i) - 21f);
                        ((RectTransform)_cupLevelGroup[i, r]).anchoredPosition = new Vector2(shift, 0f);
                    }

                    _cupCrest[i, r].SetVisible(rival);
                    _cupLevelGroup[i, r].gameObject.SetActive(rival);
                    Club club = rival ? Data.Club(cup.ClubIds[r + 1]) : null;
                    _cupRival[i, r].text = rival ? ClubLabel(club, 15) : string.Empty;
                    if (rival)
                    {
                        _cupCrest[i, r].Set(TeamOf(club));
                        _cupLevel[i, r].Set(RatingOf(club));
                    }
                }

                if (offered)
                {
                    bool free = Session.CanJoin(cup) == PreSeasonAnswer.Done;
                    _join[i].Background.color = free ? UiTheme.AccentDark : UiTheme.Button;
                    _join[i].Label.color = free ? UiTheme.Text : UiTheme.TextMuted;
                }
            }
        }

        private string Dates(PreSeasonCup cup)
        {
            string days = string.Join(" · ", cup.MatchDays(Session.PreSeasonSettings).Select(CareerText.ShortDate));
            string how = Locale.Get("pre.format." + (int)cup.Format) + (cup.Abroad ? "  ·  " + Locale.Get("pre.abroad") : string.Empty);
            string second = cup.State == PreSeasonCupState.Offered
                ? CareerText.Format("pre.offer_dates", days, InboxText.DaysLeft(Mathf.Max(0, (int)(cup.Deadline - Data.Today).TotalDays))) : days;
            return how + "\n" + second;
        }

        private static string Prizes(PreSeasonCup cup) => CareerText.Format("pre.prize_champion", CareerText.Money(cup.Prize))
            + (cup.SecondPrize > 0 ? "\n" + CareerText.Format("pre.prize_second", CareerText.Money(cup.SecondPrize)) : string.Empty)
            + "\n" + CareerText.Format("pre.prize_fee", CareerText.Money(cup.Fee));

        private string StateOf(PreSeasonCup cup)
        {
            if (cup.State != PreSeasonCupState.Finished)
            {
                PreSeasonMatch next = Session.UserPreSeasonMatches().Find(m => m.CupId == cup.Id && !m.Played);
                return next == null ? Locale.Get("pre.joined") : CareerText.Format("pre.joined_next", CareerText.ShortDate(next.Date), ClubLabel(Data.Club(RivalOf(next)), 18));
            }

            return cup.ChampionClubId == Data.UserClubId ? Locale.Get("pre.won")
                : cup.RunnerUpClubId == Data.UserClubId ? CareerText.Format("pre.second", ClubLabel(Data.Club(cup.ChampionClubId), 18))
                : CareerText.Format("pre.lost", ClubLabel(Data.Club(cup.ChampionClubId), 18));
        }

        private void Join(PreSeasonCup cup)
        {
            PreSeasonAnswer answer = Session.JoinCup(cup.Id);
            if (answer == PreSeasonAnswer.Done)
            {
                Changed(CareerText.Format("pre.joined_status", Locale.Get(cup.NameKey), CareerText.Money(cup.Fee)));
                return;
            }

            Host.SetStatus(Locale.Get("pre.no_join." + answer.ToString().ToLowerInvariant()));
        }

        // ------------------------------------------------------------------ amistosos

        private void RefreshFriendlies(bool active)
        {
            _arrangeGroup.gameObject.SetActive(active);
            _matches = Session.UserPreSeasonMatches();
            _noMatches.gameObject.SetActive(_matches.Count == 0);
            for (int i = 0; i < MatchRows; i++)
            {
                bool on = i < _matches.Count;
                _matchCrest[i].SetVisible(on);
                _matchText[i].text = _matchNote[i].text = string.Empty;
                _cancel[i].SetVisible(on && Session.CanCancel(_matches[i]));
                if (on)
                {
                    RefreshMatch(i, _matches[i]);
                }
            }

            if (!active)
            {
                return;
            }

            if (_rival == 0 || _owner != Data.UserClubId || Data.Club(_rival) == null)
            {
                _owner = Data.UserClubId;
                _pickedLeague = new MarketLeague(MarketLeagueKind.FirstDivision);
                _rival = BestKnown(Session.MarketClubs(_pickedLeague));
            }

            _days = Session.FriendlyDays();
            _date = _days.Count == 0 ? default : _days.OrderBy(d => Math.Abs((d - _date).TotalDays)).First();
            _league.Label.text = CareerMarketFilters.LeagueName(_pickedLeague);
            Club rival = Data.Club(_rival);
            _club.Label.text = rival.Name;
            _rivalCrest.Set(TeamOf(rival));
            _rivalStars.Set(RatingOf(rival));
            Mark(_atHome, _home);
            Mark(_away, !_home);
            bool any = _days.Count > 0;
            _day.text = any ? Locale.Get("day." + (int)_date.DayOfWeek) + " " + CareerText.ShortDate(_date) : Locale.Get("pre.no_day");
            _dayLess.SetUsable(any && _days[0] < _date);
            _dayMore.SetUsable(any && _days[_days.Count - 1] > _date);
            FriendlyQuote quote = Session.QuoteFriendly(_rival, _home);
            _quote.text = CareerText.Format(_home ? "pre.quote_home" : "pre.quote_away", CareerText.Count(quote.Spectators), CareerText.Money(quote.Gate), CareerText.Money(quote.VisitorFee));
            _income.text = CareerText.Format("pre.income", CareerText.Money(quote.Income));
            int left = Session.PreSeasonSettings.MaxFriendlies - _matches.Count(m => m.CupId == 0);
            _arrange.Label.text = left <= 0 ? Locale.Get("pre.no_join.full") : any ? CareerText.Format("pre.arrange", left) : Locale.Get("pre.no_day");
            _arrange.Background.color = any ? UiTheme.AccentDark : UiTheme.Button;
            _arrange.Label.color = any ? UiTheme.Text : UiTheme.TextMuted;
        }

        // El rival que se ofrece primero: el de más prestigio de la liga, que es el que más gente lleva.
        private int BestKnown(List<Club> clubs) => clubs.Count == 0 ? 0 : clubs.OrderByDescending(c => Session.ReputationOf(c.Id)).ThenBy(c => c.Id).First().Id;

        private void RefreshMatch(int i, PreSeasonMatch m)
        {
            Club rival = Data.Club(RivalOf(m));
            bool home = m.HomeClubId == Data.UserClubId;
            _matchCrest[i].Set(TeamOf(rival));
            PreSeasonCup cup = Session.PreSeasonCupOf(m);
            string where = cup != null ? Locale.Get(cup.NameKey) : Locale.Get(home ? "pre.friendly_home" : "pre.friendly_away");
            _matchText[i].text = CareerText.ShortDate(m.Date) + "  " + ClubLabel(rival, 18) + "\n" + where;
            if (!m.Played)
            {
                _matchNote[i].text = cup != null ? string.Empty : CareerText.Money(m.Income);
                _matchNote[i].color = UiTheme.Gold;
                return;
            }

            int mine = home ? m.HomeGoals : m.AwayGoals, theirs = home ? m.AwayGoals : m.HomeGoals;
            string score = CareerText.Num(mine) + " - " + CareerText.Num(theirs);
            if (m.HomePenalties + m.AwayPenalties > 0)
            {
                score += " (" + CareerText.Num(home ? m.HomePenalties : m.AwayPenalties) + "-" + CareerText.Num(home ? m.AwayPenalties : m.HomePenalties) + ")";
            }

            _matchNote[i].text = score + (cup == null ? "\n" + CareerText.Money(m.Income) : string.Empty);
            _matchNote[i].color = m.WinnerId == Data.UserClubId ? StatusColors.Good : m.WinnerId == 0 ? StatusColors.Fair : StatusColors.Bad;
        }

        private void PickLeague()
        {
            List<MarketLeague> leagues = Session.MarketLeagues();
            _pick(Locale.Get("market.pick_league"), leagues.Select(CareerMarketFilters.LeagueName).ToArray(), leagues.IndexOf(_pickedLeague), i =>
            {
                _pickedLeague = leagues[i];
                List<Club> clubs = Session.MarketClubs(_pickedLeague);
                if (clubs.All(c => c.Id != _rival))
                {
                    _rival = BestKnown(clubs);
                }

                Refresh();
            });
        }

        private void PickClub()
        {
            List<Club> clubs = Session.MarketClubs(_pickedLeague);
            _pick(Locale.Get("pre.pick_rival"), clubs.Select(c => c.Name).ToArray(), clubs.FindIndex(c => c.Id == _rival), i =>
            {
                _rival = clubs[i].Id;
                Refresh();
            });
        }

        private void Arrange()
        {
            PreSeasonAnswer answer = _days.Count == 0 ? PreSeasonAnswer.Busy : Session.ArrangeFriendly(_rival, _home, _date);
            if (answer == PreSeasonAnswer.Done)
            {
                Changed(CareerText.Format("pre.arranged", Data.Club(_rival).Name, CareerText.ShortDate(_date)));
                return;
            }

            Host.SetStatus(Locale.Get("pre.no_join." + answer.ToString().ToLowerInvariant()));
        }

        // ------------------------------------------------------------------ toques

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            if (_back.Contains(p))
            {
                Host.Open(Host.TakeBack(CareerSection.Menu));
                return;
            }

            for (int i = 0; i < Views; i++)
            {
                if (_views[i].Contains(p))
                {
                    _view = (View)i;
                    Refresh();
                    return;
                }
            }

            switch (_view)
            {
                case View.Plan:
                    if (Session.PreSeasonActive)
                    {
                        TapPlan(p);
                    }

                    break;
                case View.Cups: TapCups(p); break;
                default: TapFriendlies(p); break;
            }
        }

        private void TapPlan(Vector2 p)
        {
            int weeks = Session.PreSeason.Weeks.Count;
            if (Hit(_lessWeeks, p) || Hit(_moreWeeks, p))
            {
                Session.SetPreparationWeeks(weeks + (Hit(_moreWeeks, p) ? 1 : -1));
                Changed(null);
                return;
            }

            if (Hit(_confirm, p))
            {
                Session.ConfirmPreSeason();
                Changed(Locale.Get("pre.confirmed"));
                return;
            }

            for (int w = 0; w < weeks && w < MaxWeeks; w++)
            {
                if (_weekFocus[w].Contains(p))
                {
                    PickFocus(w);
                    return;
                }
            }
        }

        private void TapCups(Vector2 p)
        {
            for (int i = 0; i < CupRows && i < _cups.Count; i++)
            {
                if (Hit(_join[i], p))
                {
                    Join(_cups[i]);
                    return;
                }

                if (Hit(_decline[i], p))
                {
                    Session.DeclineCup(_cups[i].Id);
                    Changed(CareerText.Format("pre.declined", Locale.Get(_cups[i].NameKey)));
                    return;
                }
            }
        }

        private void TapFriendlies(Vector2 p)
        {
            for (int i = 0; i < MatchRows && i < _matches.Count; i++)
            {
                if (Hit(_cancel[i], p))
                {
                    string rival = Data.Club(RivalOf(_matches[i])).Name;
                    Session.CancelFriendly(_matches[i].Id);
                    Changed(CareerText.Format("pre.cancelled", rival));
                    return;
                }
            }

            if (!Session.PreSeasonActive)
            {
                return;
            }

            if (_league.Contains(p))
            {
                PickLeague();
            }
            else if (_club.Contains(p))
            {
                PickClub();
            }
            else if (_atHome.Contains(p) || _away.Contains(p))
            {
                _home = _atHome.Contains(p);
                Refresh();
            }
            else if (Hit(_dayLess, p) || Hit(_dayMore, p))
            {
                int at = _days.IndexOf(_date) + (Hit(_dayMore, p) ? 1 : -1);
                _date = _days[Mathf.Clamp(at, 0, _days.Count - 1)];
                Refresh();
            }
            else if (_arrange.Contains(p))
            {
                Arrange();
            }
        }

        private static bool Hit(UiButton button, Vector2 p) => button.Root.activeSelf && button.Contains(p);
    }
}
