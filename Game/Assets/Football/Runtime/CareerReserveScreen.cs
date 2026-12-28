using Football.Core.Common;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Career;
using Football.Core.Competitions;
using Football.Core.Domain;
using Football.Core.MatchCore;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Reserva y juveniles: tres pestañas, los chicos de la reserva (que se pueden subir a primera con contrato profesional) y los jóvenes de primera
    /// (que, si ya debutaron y no superan la edad máxima, se pueden bajar a la reserva para seguir ganando rodaje) y el torneo de reserva (tabla, goleadores y resultados, D-337). La reserva juega sola; acá se ve
    /// quién juega, su moral, su media y su potencial aproximado (lo estima el entrenador de juveniles). Sin lógica de juego: la resuelve <see cref="CareerSession"/>.
    /// </summary>
    public sealed class CareerReserveScreen : CareerPage
    {
        private const int Rows = 11;
        private const float GridLeft = 80f;
        private static readonly float[] Widths = { 270f, 64f, 54f, 92f, 74f, 64f, 54f, 54f, 74f, 64f, 84f, 70f };
        private static readonly float[] Centres = BuildCentres();
        private const int SortModes = 6;

        private static float[] BuildCentres()
        {
            var centres = new float[Widths.Length];
            float x = GridLeft;
            for (int i = 0; i < Widths.Length; i++)
            {
                centres[i] = x + Widths[i] / 2f;
                x += Widths[i];
            }

            return centres;
        }

        private readonly TextGrid _grid;
        private const int LeagueTab = 2, Scorers = 8, Results = 4;
        private const float LeagueRight = 1545f;
        private static readonly float[] LeagueWidths = { 70f, 430f, 80f, 80f, 80f, 80f, 90f, 100f }, LeagueCentres = { 115f, 365f, 620f, 700f, 780f, 860f, 945f, 1040f };
        private readonly TextGrid _league;
        private readonly GameObject _leagueGroup;
        private readonly Text _round, _scorersNone, _resultsNone;
        private readonly Text[] _scorer = new Text[Scorers], _scorerGoals = new Text[Scorers], _resultLine = new Text[Results], _resultScore = new Text[Results];
        private readonly UiButton[] _tab = new UiButton[3];
        private readonly UiButton _back, _pagePrev, _pageNext, _move, _sort;
        private readonly Text _page, _name, _info, _result, _hint, _title;
        private List<Player> _players = new List<Player>();
        private int _tabIndex, _offset, _selected = -1, _sortMode;

        /// <summary>Crea la pantalla (oculta).</summary>
        public CareerReserveScreen(Transform root, ICareerHost host) : base(root, "Reserva", host)
        {
            Transform p = Panel;
            UiTheme.Frame(p, "Fondo", new Vector2(960f, 565f), new Vector2(1840f, 810f));
            _title = UiTheme.Heading(p, "Titulo", new Vector2(330f, 926f), new Vector2(500f, 50f), Locale.Get("reserve.title"), 36, UiTheme.Accent);
            _tab[0] = UiKit.Button(p, "PestanaReserva", new Vector2(705f, 926f), new Vector2(226f, 56f), Locale.Get("reserve.tab0"), 24, UiTheme.Button);
            _tab[1] = UiKit.Button(p, "PestanaPrimera", new Vector2(940f, 926f), new Vector2(226f, 56f), Locale.Get("reserve.tab1"), 24, UiTheme.Button);
            _tab[2] = UiKit.Button(p, "PestanaTorneo", new Vector2(1175f, 926f), new Vector2(226f, 56f), Locale.Get("reserve.tab2"), 24, UiTheme.Button);
            _grid = new TextGrid(p, "Juveniles", new Vector2(GridLeft, 860f), 52f, Centres, Widths, Rows + 1, 19);
            _sort = UiKit.Button(p, "Orden", new Vector2(1575f, 926f), new Vector2(500f, 56f), string.Empty, 25, UiTheme.Button);
            _pagePrev = UiKit.Button(p, "PaginaAnterior", new Vector2(420f, 120f), new Vector2(110f, 56f), "<", 30, UiTheme.Button);
            _pageNext = UiKit.Button(p, "PaginaSiguiente", new Vector2(800f, 120f), new Vector2(110f, 56f), ">", 30, UiTheme.Button);
            _page = UiKit.Label(p, "Pagina", new Vector2(610f, 120f), new Vector2(240f, 56f), string.Empty, 25, UiTheme.TextDim);
            _back = UiKit.Button(p, "Volver", new Vector2(1550f, 120f), new Vector2(300f, 64f), Locale.Get("career.back"), 28, UiTheme.AccentDark);

            UiArt.Shape(UiKit.Panel(p, "Detalle", new Vector2(1545f, 530f), new Vector2(640f, 700f), new Color(0f, 0f, 0f, 0.28f)), UiArt.Chamfer);
            _name = UiKit.Label(p, "Jugador", new Vector2(1545f, 840f), new Vector2(600f, 50f), string.Empty, 32, UiTheme.Text);
            _info = UiKit.Label(p, "Info", new Vector2(1545f, 715f), new Vector2(600f, 200f), string.Empty, 25, UiTheme.TextDim);
            _info.horizontalOverflow = HorizontalWrapMode.Wrap;
            _move = UiKit.Button(p, "Mover", new Vector2(1545f, 540f), new Vector2(560f, 72f), string.Empty, 26, UiTheme.AccentDark);
            _result = UiKit.Label(p, "Resultado", new Vector2(1545f, 440f), new Vector2(600f, 100f), string.Empty, 24, UiTheme.Accent);
            _result.horizontalOverflow = HorizontalWrapMode.Wrap;
            _hint = UiKit.Label(p, "Ayuda", new Vector2(1545f, 270f), new Vector2(600f, 180f), string.Empty, 22, UiTheme.TextDim);
            _hint.horizontalOverflow = HorizontalWrapMode.Wrap;

            // Torneo de reserva: la tabla a la izquierda y, a la derecha, los goleadores y los últimos resultados.
            _league = new TextGrid(p, "TablaReserva", new Vector2(GridLeft, 860f), 52f, LeagueCentres, LeagueWidths, Rows + 1, 25);
            _leagueGroup = CreateGroup(p, "Torneo").gameObject;
            Transform g = _leagueGroup.transform;
            _round = UiKit.Label(g, "Fecha", new Vector2(LeagueRight, 926f), new Vector2(480f, 50f), string.Empty, 28, UiTheme.Text);
            UiTheme.Heading(g, "Goleadores", new Vector2(LeagueRight, 850f), new Vector2(600f, 44f), Locale.Get("reserve.scorers"), 32, UiTheme.Gold);
            _scorersNone = UiKit.Label(g, "SinGoleadores", new Vector2(LeagueRight, 720f), new Vector2(560f, 80f), Locale.Get("reserve.scorers.none"), 26, UiTheme.TextDim);
            for (int i = 0; i < Scorers; i++)
            {
                float y = 802f - i * 40f;
                _scorer[i] = UiKit.Label(g, "Goleador" + i, new Vector2(LeagueRight - 40f, y), new Vector2(520f, 38f), string.Empty, 26, UiTheme.Body, TextAnchor.MiddleLeft);
                _scorerGoals[i] = UiKit.Label(g, "Goles" + i, new Vector2(LeagueRight + 265f, y), new Vector2(70f, 38f), string.Empty, 28, UiTheme.Gold, TextAnchor.MiddleRight);
            }

            UiTheme.Heading(g, "Resultados", new Vector2(LeagueRight, 440f), new Vector2(600f, 44f), Locale.Get("reserve.results"), 32, UiTheme.Accent);
            _resultsNone = UiKit.Label(g, "SinResultados", new Vector2(LeagueRight, 340f), new Vector2(560f, 80f), Locale.Get("reserve.results.none"), 26, UiTheme.TextDim);
            for (int i = 0; i < Results; i++)
            {
                float y = 388f - i * 46f;
                _resultLine[i] = UiKit.Label(g, "Partido" + i, new Vector2(LeagueRight - 50f, y), new Vector2(500f, 42f), string.Empty, 26, UiTheme.Body, TextAnchor.MiddleLeft);
                _resultScore[i] = UiKit.Label(g, "Marcador" + i, new Vector2(LeagueRight + 250f, y), new Vector2(100f, 42f), string.Empty, 28, UiTheme.Text, TextAnchor.MiddleRight);
            }
        }

        private void RefreshLeague()
        {
            List<Standing> table = Session.ReserveTable();
            if (_offset < 0)
            {
                _offset = Mathf.Max(0, table.FindIndex(x => x.ClubId == Data.UserClubId)) / Rows * Rows; // se abre en la página del club
            }

            int played = Session.ReserveRoundPlayed;
            _league.Clear();
            _league.SetRow(0, "#", Locale.Get("career.col.club"), Locale.Get("career.col.played"), Locale.Get("career.col.won"), Locale.Get("career.col.drawn"), Locale.Get("career.col.lost"),
                Locale.Get("career.col.gd"), Locale.Get("career.col.points"));
            for (int k = 0; k < Rows && _offset + k < table.Count; k++)
            {
                Standing s = table[_offset + k];
                _league.SetRow(k + 1, CareerText.Num(_offset + k + 1), CareerText.Fit(Data.Club(s.ClubId).Name, 26), CareerText.Num(s.Played), CareerText.Num(s.Won), CareerText.Num(s.Drawn), CareerText.Num(s.Lost),
                    s.GoalDifference == 0 ? "0" : CareerText.Delta(s.GoalDifference), CareerText.Num(s.Points));
                _league.Highlight(k + 1, s.ClubId == Data.UserClubId);
            }

            Pager(table.Count);
            _title.text = Locale.Get("reserve.league");
            _round.text = played == 0 ? Locale.Get("reserve.league.soon") : CareerText.Format("reserve.league.round", played, Session.ReserveRounds);
            List<ReserveScorer> scorers = Session.ReserveScorers(Scorers);
            _scorersNone.gameObject.SetActive(scorers.Count == 0);
            for (int i = 0; i < Scorers; i++)
            {
                bool used = i < scorers.Count;
                _scorer[i].text = used ? CareerText.Fit(Name(scorers[i].Player), 20) + "  ·  " + CareerText.Fit(Data.Club(scorers[i].ClubId).Name, 14) : string.Empty;
                _scorerGoals[i].text = used ? CareerText.Num(scorers[i].Goals) : string.Empty;
                _scorer[i].color = used && scorers[i].ClubId == Data.UserClubId ? UiTheme.Accent : UiTheme.Body;
            }

            List<Fixture> mine = Session.ReserveFixtures.Where(f => f.IsPlayed && (f.HomeClubId == Data.UserClubId || f.AwayClubId == Data.UserClubId)).OrderByDescending(f => f.Round).Take(Results).ToList();
            _resultsNone.gameObject.SetActive(mine.Count == 0);
            for (int i = 0; i < Results; i++)
            {
                bool used = i < mine.Count;
                _resultLine[i].text = _resultScore[i].text = string.Empty;
                if (used)
                {
                    Fixture f = mine[i];
                    bool home = f.HomeClubId == Data.UserClubId;
                    int own = (home ? f.HomeGoals : f.AwayGoals).Value, other = (home ? f.AwayGoals : f.HomeGoals).Value;
                    _resultLine[i].text = CareerText.Format(home ? "reserve.versus.home" : "reserve.versus.away", f.Round, CareerText.Fit(Data.Club(home ? f.AwayClubId : f.HomeClubId).Name, 22));
                    _resultScore[i].text = own + " - " + other;
                    _resultScore[i].color = own > other ? UiTheme.PriorityLow : own == other ? UiTheme.Amber : UiTheme.Danger;
                }
            }
        }

        private void Pager(int count)
        {
            int pages = Mathf.Max(1, (count + Rows - 1) / Rows);
            _page.text = pages > 1 ? CareerText.Format("career.page", _offset / Rows + 1, pages) : string.Empty;
            _pagePrev.SetVisible(pages > 1);
            _pageNext.SetVisible(pages > 1);
        }

        /// <inheritdoc />
        public override void SetVisible(bool visible)
        {
            if (visible)
            {
                _offset = _tabIndex == LeagueTab ? -1 : 0;
                _selected = -1;
                _result.text = string.Empty;
            }

            base.SetVisible(visible);
        }

        private static string Name(Player p) => (p.FirstName + " " + p.LastName).Trim();

        private float SortKey(Player p)
        {
            CardStats reserve = Session.ReserveStatsOf(p.Id), first = Session.FirstTeamStatsOf(p.Id);
            switch (_sortMode)
            {
                case 1: return Session.VisibleRating(p);
                case 2: return reserve != null ? reserve.AverageRating : 0f;
                case 3: return (reserve?.Matches ?? 0) + (first?.Matches ?? 0);
                case 4: return Data.Conditions[p.Id].SeasonMinutes;
                case 5: return -p.AgeOn(Data.Today);
                default: return Session.VisiblePotential(p);
            }
        }

        private void Load()
        {
            int limit = Session.MaxReserveAge;
            _players = (_tabIndex == 0 ? Session.ReserveSquad(Data.UserClubId) : Session.Squad(Data.UserClubId).Where(p => p.AgeOn(Data.Today) <= limit).ToList())
                .OrderByDescending(SortKey).ThenBy(p => p.Id).ToList();
        }

        private static string Rating(CardStats s) => s == null || s.Rated == 0 ? "-" : s.AverageRating.ToString("0.0", NumberText.Format);

        /// <inheritdoc />
        public override void Refresh()
        {
            if (Session == null)
            {
                return;
            }

            bool league = _tabIndex == LeagueTab;
            _leagueGroup.SetActive(league);
            _sort.SetVisible(!league);
            _name.gameObject.SetActive(!league);
            _info.gameObject.SetActive(!league);
            _result.gameObject.SetActive(!league);
            _hint.gameObject.SetActive(!league);
            for (int i = 0; i < _tab.Length; i++)
            {
                _tab[i].Background.color = i == _tabIndex ? UiTheme.Selected : UiTheme.Button;
            }

            if (league)
            {
                _grid.Clear();
                _move.SetVisible(false);
                RefreshLeague();
                return;
            }

            _league.Clear();
            Load();
            _selected = _selected >= _players.Count ? -1 : _selected;
            _sort.Label.text = Locale.Get("reserve.sort") + ": " + Locale.Get("reserve.sort" + _sortMode);
            _title.text = CareerText.Format("reserve.count", Session.ReserveSquad(Data.UserClubId).Count, Session.MaxReserveSize);
            _grid.Clear();
            _grid.SetRow(0, Locale.Get("career.col.name"), Locale.Get("career.col.pos"), Locale.Get("career.col.age"), Locale.Get("career.col.rating"),
                Locale.Get("reserve.col.potential"), Locale.Get("reserve.col.r_matches"), Locale.Get("reserve.col.r_goals"), Locale.Get("reserve.col.r_assists"),
                Locale.Get("reserve.col.r_rating"), Locale.Get("reserve.col.f_matches"), Locale.Get("reserve.col.f_minutes"), Locale.Get("reserve.col.morale"));
            for (int k = 0; k < Rows && _offset + k < _players.Count; k++)
            {
                Player pl = _players[_offset + k];
                PlayerCondition c = Data.Conditions[pl.Id];
                CardStats r = Session.ReserveStatsOf(pl.Id), f = Session.FirstTeamStatsOf(pl.Id);
                int row = k + 1;
                _grid.SetRow(row, CareerText.Fit(Name(pl), 17) + (c.Debuted ? string.Empty : "*"), PlayerLabels.Code(pl.Position), CareerText.Num(pl.AgeOn(Data.Today)),
                    CareerText.Num(Session.VisibleRating(pl)) + " " + CareerText.Delta(Session.RatingChange(pl)), "~" + CareerText.Num(Session.VisiblePotential(pl)), CareerText.Num(r?.Matches ?? 0), CareerText.Num(r?.Goals ?? 0),
                    CareerText.Num(r?.Assists ?? 0), Rating(r), CareerText.Num(f?.Matches ?? 0), CareerText.Num((int)c.SeasonMinutes), CareerText.Num((int)c.Morale));
                _grid.SetColor(row, 11, c.Morale >= 60f ? StatusColors.Good : c.Morale >= 40f ? StatusColors.Fair : StatusColors.Bad);
                if (Session.AsksForPlace(pl) != ReserveCase.None)
                {
                    _grid.SetColor(row, 0, UiTheme.Gold); // pide un lugar en primera
                }

                _grid.Highlight(row, _offset + k == _selected);
            }

            Pager(_players.Count);
            _hint.text = Locale.Get("reserve.hint" + _tabIndex);
            RefreshDetail();
        }

        private void RefreshDetail()
        {
            bool has = _selected >= 0 && _selected < _players.Count;
            _move.SetVisible(has);
            if (!has)
            {
                _name.text = Locale.Get("reserve.pick");
                _info.text = string.Empty;
                return;
            }

            Player pl = _players[_selected];
            PlayerCondition c = Data.Conditions[pl.Id];
            _name.text = Name(pl);
            CardStats r = Session.ReserveStatsOf(pl.Id), f = Session.FirstTeamStatsOf(pl.Id);
            _info.text = CareerText.Format("reserve.info", pl.AgeOn(Data.Today), PlayerLabels.Code(pl.Position), Session.VisibleRating(pl), Session.VisiblePotential(pl),
                CareerText.Money(pl.Contract?.WeeklyWage ?? 0), CareerText.Num((int)c.SeasonMinutes), CareerText.Num((int)c.Morale))
                + "\n" + CareerText.Format("reserve.stats", r?.Matches ?? 0, r?.Goals ?? 0, r?.Assists ?? 0, Rating(r), f?.Matches ?? 0, CareerText.Num((int)c.SeasonMinutes), f?.Goals ?? 0);
            ReserveCase asks = Session.AsksForPlace(pl);
            if (asks != ReserveCase.None && _result.text.Length == 0)
            {
                _result.text = Locale.Get("reserve.asks." + (int)asks);
            }

            SquadMove can = _tabIndex == 0 ? Session.CanPromote(pl.Id) : Session.CanDemote(pl.Id);
            _move.Label.text = Locale.Get(_tabIndex == 0 ? "reserve.promote" : "reserve.demote");
            _move.Background.color = can == SquadMove.Done ? UiTheme.AccentDark : UiTheme.Button;
            if (can != SquadMove.Done && _result.text.Length == 0)
            {
                _result.text = Locale.Get("reserve.move." + can.ToString().ToLowerInvariant());
            }
        }

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            if (_back.Contains(p)) { Host.Open(Host.TakeBack(CareerSection.Squad)); return; }
            if (_tabIndex != LeagueTab && _sort.Contains(p)) { _sortMode = (_sortMode + 1) % SortModes; _offset = 0; _selected = -1; Refresh(); return; }
            for (int i = 0; i < _tab.Length; i++)
            {
                if (_tab[i].Contains(p)) { _tabIndex = i; _offset = i == LeagueTab ? -1 : 0; _selected = -1; _result.text = string.Empty; Refresh(); return; }
            }

            int count = _tabIndex == LeagueTab ? Session.ReserveTable().Count : _players.Count;
            if (_pagePrev.Contains(p) && _offset >= Rows) { _offset -= Rows; _selected = -1; }
            else if (_pageNext.Contains(p) && _offset + Rows < count) { _offset += Rows; _selected = -1; }
            else if (_move.Root.activeSelf && _move.Contains(p) && _selected >= 0 && _selected < _players.Count)
            {
                int id = _players[_selected].Id;
                SquadMove r = _tabIndex == 0 ? Session.Promote(id) : Session.Demote(id);
                string text = Locale.Get(r == SquadMove.Done ? (_tabIndex == 0 ? "reserve.done_up" : "reserve.done_down") : "reserve.move." + r.ToString().ToLowerInvariant());
                if (r == SquadMove.Done)
                {
                    _selected = -1;
                }

                _result.text = text;
                Host.SetStatus(text);
            }
            else if (_tabIndex != LeagueTab)
            {
                int row = _grid.RowAt(p) - 1;
                if (row >= 0 && _offset + row < _players.Count)
                {
                    _selected = _offset + row;
                    _result.text = string.Empty;
                }
            }

            Refresh();
        }
    }
}
