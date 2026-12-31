using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Football.Core.Career;
using Football.Core.Competitions;
using Football.Core.Data;
using Football.Core.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Las demás ligas: la otra división argentina (el Nacional B, y la Primera si la persona juega en el ascenso, D-370) y las de otros países, que se juegan solas
    /// mientras corre la carrera (D-314). Arriba se elige la liga y qué mirar: la tabla, los goleadores, los partidos fecha por fecha o los campeones. Tocar un club
    /// lleva a sus jugadores en el mercado.
    /// </summary>
    public sealed class CareerWorldLeaguesScreen : CareerPage
    {
        private enum View { Table, Scorers, Rounds, Champions }

        private const int MaxLeagues = 7, Views = 4, ScorerRows = 10, RoundRows = 16, ChampionRows = 10, NameLength = 26;
        private const float LeagueY = 938f, LeagueStep = 226f, ViewY = 872f, ViewStep = 190f;
        private const float BoardTop = 832f, BoardBottom = 108f, HintY = 86f, ListTop = 790f, ListRow = 66f, HalfWidth = 890f, LeftX = 60f, RightX = 970f;
        private const float RoundTop = 722f, RoundRow = 64f, RoundSpace = 640f, HomeX = 560f, AwayX = 1360f, ScoreX = 960f, TeamWidth = 560f, CrestGap = 120f, CrestSize = 50f, DateX = 200f;
        private static readonly Vector2 LeagueSize = new Vector2(216f, 58f), ViewSize = new Vector2(180f, 54f);
        private static readonly string[] ViewKeys = { "world.tab.table", "world.tab.scorers", "world.tab.rounds", "world.tab.champions" };

        private readonly UiButton[] _leagues = new UiButton[MaxLeagues], _views = new UiButton[Views];
        private CupBrowser _cups;
        private readonly UiButton _openCups;
        private readonly UiButton _back, _previous, _next;
        private readonly Text _info, _hint, _round, _empty;
        private readonly Transform _scorersGroup, _roundsGroup, _championsGroup;
        private readonly TextGrid[] _scorers = new TextGrid[2];
        private readonly TextGrid _champions;
        private readonly Text[] _home = new Text[RoundRows], _away = new Text[RoundRows], _score = new Text[RoundRows], _date = new Text[RoundRows];
        private readonly ClubCrest[] _homeCrest = new ClubCrest[RoundRows], _awayCrest = new ClubCrest[RoundRows];
        private readonly Dictionary<int, StandingsBoard> _boards = new Dictionary<int, StandingsBoard>(); // una por cantidad de clubes
        private readonly List<int> _divisions = new List<int>(2); // divisiones argentinas que van antes de las ligas de otros países
        private readonly List<string> _tableClubs = new List<string>();
        private StandingsBoard _board;
        private int _league, _shownRound, _rounds;
        private View _view;

        /// <summary>Crea la pantalla (oculta).</summary>
        /// <param name="root">Área de diseño del contenedor.</param>
        /// <param name="host">Contenedor.</param>
        public CareerWorldLeaguesScreen(Transform root, ICareerHost host) : base(root, "LigasDelMundo", host)
        {
            Transform p = Panel;
            UiTheme.Frame(p, "Fondo", new Vector2(960f, 520f), new Vector2(1850f, 918f));
            for (int i = 0; i < MaxLeagues; i++)
            {
                _leagues[i] = UiKit.Button(p, "Liga" + i, new Vector2(160f + i * LeagueStep, LeagueY), LeagueSize, string.Empty, 27, UiTheme.Button);
            }

            for (int i = 0; i < Views; i++)
            {
                _views[i] = UiKit.Button(p, "Vista" + i, new Vector2(142f + i * ViewStep, ViewY), ViewSize, Locale.Get(ViewKeys[i]), 24, UiTheme.Button);
            }

            _openCups = UiKit.Button(p, "Copas", new Vector2(967f, ViewY), new Vector2(198f, 56f), Locale.Get("cups.open"), 26, UiTheme.Selected);
            _back = UiKit.Button(p, "Volver", new Vector2(1760f, LeagueY), new Vector2(210f, 58f), Locale.Get("career.back"), 27, UiTheme.AccentDark);
            _info = UiKit.Label(p, "Estado", new Vector2(1475f, ViewY), new Vector2(770f, 50f), string.Empty, 27, UiTheme.Text, TextAnchor.MiddleRight);
            _hint = UiKit.Label(p, "Ayuda", new Vector2(960f, HintY), new Vector2(1800f, 36f), string.Empty, 23, UiTheme.TextDim);
            _empty = UiKit.Label(p, "Vacio", new Vector2(960f, 470f), new Vector2(1400f, 120f), string.Empty, 30, UiTheme.TextDim);

            _scorersGroup = CreateGroup(p, "Goleadores");
            _scorers[0] = ScorerGrid(_scorersGroup, "Goleador", LeftX);
            _scorers[1] = ScorerGrid(_scorersGroup, "GoleadorB", RightX);

            _roundsGroup = CreateGroup(p, "Fechas");
            _previous = UiKit.Button(_roundsGroup, "FechaAnterior", new Vector2(640f, ListTop), new Vector2(120f, 64f), "<", 32, UiTheme.Button);
            _round = UiTheme.Heading(_roundsGroup, "Fecha", new Vector2(960f, ListTop), new Vector2(480f, 60f), string.Empty, 36, UiTheme.Gold);
            _next = UiKit.Button(_roundsGroup, "FechaSiguiente", new Vector2(1280f, ListTop), new Vector2(120f, 64f), ">", 32, UiTheme.Button);
            for (int i = 0; i < RoundRows; i++)
            {
                float y = RoundTop - i * RoundRow;
                _date[i] = UiKit.Label(_roundsGroup, "Dia" + i, new Vector2(DateX, y), new Vector2(200f, RoundRow), string.Empty, 26, UiTheme.TextDim);
                _home[i] = UiKit.Label(_roundsGroup, "Local" + i, new Vector2(HomeX, y), new Vector2(TeamWidth, RoundRow), string.Empty, 31, UiTheme.Text, TextAnchor.MiddleRight);
                _homeCrest[i] = new ClubCrest(_roundsGroup, new Vector2(ScoreX - CrestGap + 40f, y), CrestSize);
                _score[i] = UiKit.Label(_roundsGroup, "Resultado" + i, new Vector2(ScoreX, y), new Vector2(110f, RoundRow), string.Empty, 33, UiTheme.Gold);
                _awayCrest[i] = new ClubCrest(_roundsGroup, new Vector2(ScoreX + CrestGap - 40f, y), CrestSize);
                _away[i] = UiKit.Label(_roundsGroup, "Visitante" + i, new Vector2(AwayX, y), new Vector2(TeamWidth, RoundRow), string.Empty, 31, UiTheme.Text, TextAnchor.MiddleLeft);
            }

            _championsGroup = CreateGroup(p, "Campeones");
            _champions = new TextGrid(_championsGroup, "Campeon", new Vector2(LeftX, ListTop), ListRow, new[] { 170f, 550f, 1050f, 1475f, 1765f }, new[] { 220f, 520f, 460f, 370f, 190f }, ChampionRows + 1, 28);
        }

        private static TextGrid ScorerGrid(Transform p, string name, float left) => new TextGrid(p, name, new Vector2(left, ListTop), ListRow,
            new[] { left + 35f, left + 265f, left + 625f, left + 830f }, new[] { 70f, 390f, 330f, 120f }, ScorerRows + 1, 26);

        /// <inheritdoc />
        public override void SetVisible(bool visible)
        {
            if (visible)
            {
                _shownRound = 0; // siempre arranca por la fecha en juego
            }

            _cups?.Hide();
            base.SetVisible(visible);
        }

        // Las solapas de arriba: primero las divisiones argentinas y después las ligas de otros países.
        private int Count => _divisions.Count + Session.WorldLeagues.Count;

        private int Division => _league < _divisions.Count ? _divisions[_league] : 0; // 0 = liga de otro país

        private WorldLeague League => Session.WorldLeagues[_league - _divisions.Count];

        private void ListDivisions()
        {
            _divisions.Clear();
            if (!Session.HasDivisions)
            {
                return;
            }

            if (Session.UserDivision == 2)
            {
                _divisions.Add(1); // desde el ascenso, la Primera no se ve en ningún otro lado
            }

            _divisions.Add(2);
        }

        private static string DivisionName(int division) => Locale.Get("world.division." + division);

        /// <inheritdoc />
        public override void Refresh()
        {
            if (Session == null)
            {
                return;
            }

            ListDivisions();
            int count = Count;
            _league = Mathf.Clamp(_league, 0, Mathf.Max(0, count - 1));
            for (int i = 0; i < MaxLeagues; i++)
            {
                _leagues[i].SetVisible(i < count);
                if (i < count)
                {
                    _leagues[i].Label.text = i < _divisions.Count ? DivisionName(_divisions[i]) : TeamCatalog.CountryLabel(Session.WorldLeagues[i - _divisions.Count].Rules.Country);
                    _leagues[i].Background.color = i == _league ? UiTheme.Selected : UiTheme.Button;
                }
            }

            for (int i = 0; i < Views; i++)
            {
                _views[i].SetVisible(count > 0);
                _views[i].Background.color = i == (int)_view ? UiTheme.Selected : UiTheme.Button;
            }

            _board?.SetVisible(false);
            _scorersGroup.gameObject.SetActive(count > 0 && _view == View.Scorers);
            _roundsGroup.gameObject.SetActive(count > 0 && _view == View.Rounds);
            _championsGroup.gameObject.SetActive(count > 0 && _view == View.Champions);
            _empty.text = count == 0 ? Locale.Get("world.none") : string.Empty;
            _info.text = _hint.text = string.Empty;
            if (count == 0)
            {
                return;
            }

            _info.text = Division > 0 ? StateOf(Division) : StateOf(League);
            switch (_view)
            {
                case View.Table: FillTable(); break;
                case View.Scorers: FillScorers(); break;
                case View.Rounds: FillRound(); break;
                default: FillChampions(); break;
            }
        }

        // «2027» si la liga se juega dentro del año, «2027/28» si cruza dos.
        private static string SeasonName(WorldLeague league, int season) => league.End.Year == league.Start.Year
            ? CareerText.Num(season) : CareerText.Num(season) + "/" + ((season + 1) % 100).ToString("00", CultureInfo.InvariantCulture);

        private static string StateOf(WorldLeague league)
        {
            string season = SeasonName(league, league.Season);
            if (league.Finished)
            {
                return CareerText.Format("world.finished", league.Rules.Name, season, league.Clubs[league.Table()[0].ClubId]);
            }

            return league.Played == 0 ? CareerText.Format("world.starts", league.Rules.Name, season, CareerText.Date(league.Start))
                : CareerText.Format("world.round_of", league.Rules.Name, season, league.CurrentRound, league.Rounds);
        }

        private string StateOf(int division)
        {
            int current = CurrentRound(Session.DivisionFixtures(division), out int rounds);
            return CareerText.Format("world.round_of", DivisionName(division), CareerText.Num(Data.Season), current, rounds);
        }

        // La primera fecha con partidos sin jugar; terminadas todas, la última.
        private static int CurrentRound(List<Fixture> fixtures, out int rounds)
        {
            rounds = fixtures.Count == 0 ? 0 : fixtures[fixtures.Count - 1].Round;
            Fixture next = fixtures.Find(f => !f.IsPlayed);
            return next?.Round ?? rounds;
        }

        private TeamDefinition TeamNamed(string name)
        {
            Club club = Session.WorldClub(name);
            return club == null ? ForeignKits.TeamFor(name, name) : TeamOf(club);
        }

        private void ShowBoard(int clubs)
        {
            if (!_boards.TryGetValue(clubs, out _board))
            {
                _board = new StandingsBoard(Panel, clubs, false, BoardTop, BoardBottom);
                _boards[clubs] = _board;
            }

            _board.SetVisible(true);
            _board.Begin("#", Locale.Get("career.col.club"), Locale.Get("career.col.points"), Locale.Get("career.col.played"), Locale.Get("career.col.won"), Locale.Get("career.col.drawn"),
                Locale.Get("career.col.lost"), Locale.Get("career.col.gf"), Locale.Get("career.col.ga"), Locale.Get("career.col.gd"));
            _tableClubs.Clear();
        }

        // Con dos zonas, cada una va en su mitad con sus propios puestos (la que tiene un club más, a la izquierda).
        private void FillDivisionTable()
        {
            List<List<Standing>> zones = Session.DivisionZones(Division);
            bool split = zones.Count > 1;
            List<Standing> table = zones.OrderByDescending(z => z.Count).SelectMany(z => z).ToList();
            int half = split ? zones.Max(z => z.Count) : table.Count;
            ShowBoard(table.Count);
            if (split)
            {
                int bigger = zones[1].Count > zones[0].Count ? 1 : 0;
                _board.NameHalves(Locale.Get("standings.zone." + bigger), Locale.Get("standings.zone." + (1 - bigger)));
            }

            HashSet<int> relegated = Division == 1 ? Session.RelegationCandidates() : null;
            var found = new SortedSet<TableZone>();
            for (int i = 0; i < table.Count; i++)
            {
                Standing s = table[i];
                Club club = Data.Club(s.ClubId);
                TableZone kind = Session.DivisionZoneOf(Division, i % half, s.ClubId, relegated);
                if (kind != TableZone.None)
                {
                    found.Add(kind);
                }

                CareerStandingsScreen.ZoneText(kind, out Color zone);
                _tableClubs.Add(club.Name);
                SetRow(i, TeamOf(club), zone, i % half + 1, s, ClubLabel(club, StandingsBoard.NameLength));
            }

            _hint.text = string.Concat(found.Select(z => Named(z))) + Locale.Get("world.tap_club");
        }

        private void SetRow(int row, TeamDefinition team, Color zone, int place, Standing s, string name) =>
            _board.SetClub(row, team, false, zone, CareerText.Num(place), name, CareerText.Num(s.Points), CareerText.Num(s.Played), CareerText.Num(s.Won), CareerText.Num(s.Drawn),
                CareerText.Num(s.Lost), CareerText.Num(s.GoalsFor), CareerText.Num(s.GoalsAgainst), s.GoalDifference == 0 ? "0" : CareerText.Delta(s.GoalDifference));

        private void FillTable()
        {
            if (Division > 0)
            {
                FillDivisionTable();
                return;
            }

            WorldLeague league = League;
            IReadOnlyList<Standing> table = league.Table();
            ShowBoard(table.Count);
            for (int i = 0; i < table.Count; i++)
            {
                Standing s = table[i];
                TeamDefinition team = TeamNamed(league.Clubs[s.ClubId]);
                _tableClubs.Add(league.Clubs[s.ClubId]);
                CareerStandingsScreen.ZoneText(ZoneOf(league, i), out Color zone);
                SetRow(i, team, zone, i + 1, s, team.Name.Length <= StandingsBoard.NameLength ? team.Name : team.CardName);
            }

            _hint.text = Legend(league) + Locale.Get("world.tap_club");
        }

        private static TableZone ZoneOf(WorldLeague league, int index) => index == 0 ? TableZone.Champion
            : index < league.Rules.LibertadoresSpots ? TableZone.Libertadores
            : index < league.Rules.LibertadoresSpots + league.Rules.SudamericanaSpots ? TableZone.Sudamericana : TableZone.None;

        private static string Legend(WorldLeague league)
        {
            bool cups = league.Rules.LibertadoresSpots > 0; // las ligas europeas no reparten cupos de las copas de la carrera
            return cups ? Named(TableZone.Champion) + Named(TableZone.Libertadores) + Named(TableZone.Sudamericana)
                : Named(TableZone.Champion, Locale.Get("world.zone.champion"));
        }

        private static string Named(TableZone zone, string own = null)
        {
            string name = CareerStandingsScreen.ZoneText(zone, out Color color);
            return "<color=#" + ColorUtility.ToHtmlStringRGB(color) + ">" + (own ?? name) + "</color>     ";
        }

        private void FillScorers()
        {
            var best = new List<(string Name, string Club, int Goals)>();
            if (Division > 0)
            {
                foreach (LeaderRow l in Session.TopScorers(ScorerRows * _scorers.Length, Division))
                {
                    best.Add((l.Name, TeamOf(Data.Club(l.ClubId)).CardName, l.Value));
                }
            }
            else
            {
                WorldLeague league = League;
                foreach (WorldScorer s in league.TopScorers(ScorerRows * _scorers.Length))
                {
                    best.Add((s.Name, TeamNamed(league.Clubs[s.Club]).CardName, s.Goals));
                }
            }

            _empty.text = best.Count == 0 ? Locale.Get("world.no_goals") : string.Empty;
            for (int g = 0; g < _scorers.Length; g++)
            {
                _scorers[g].Clear();
                if (best.Count <= g * ScorerRows)
                {
                    continue;
                }

                _scorers[g].SetRow(0, "#", Locale.Get("standings.player"), Locale.Get("career.col.club"), Locale.Get("standings.goals"));
                for (int r = 0; r < ScorerRows && g * ScorerRows + r < best.Count; r++)
                {
                    (string name, string club, int goals) = best[g * ScorerRows + r];
                    _scorers[g].SetRow(r + 1, CareerText.Num(g * ScorerRows + r + 1), CareerText.Fit(name, NameLength), club, CareerText.Num(goals));
                    _scorers[g].SetColor(r + 1, 3, UiTheme.Gold);
                }
            }
        }

        private void FillRound()
        {
            int division = Division, rounds, current;
            WorldLeague league = division > 0 ? null : League;
            List<Fixture> season = division > 0 ? Session.DivisionFixtures(division) : null;
            if (league != null)
            {
                rounds = league.Rounds;
                current = league.CurrentRound;
            }
            else
            {
                current = CurrentRound(season, out rounds);
            }

            _rounds = rounds;
            _shownRound = _shownRound < 1 ? current : Mathf.Min(_shownRound, rounds);
            _round.text = CareerText.Format("world.round", _shownRound);
            _previous.SetUsable(_shownRound > 1);
            _next.SetUsable(_shownRound < rounds);
            List<Fixture> matches = league != null ? league.MatchesOfRound(_shownRound) : season.FindAll(f => f.Round == _shownRound);
            float step = Mathf.Min(RoundRow, RoundSpace / Mathf.Max(1, matches.Count)); // el Nacional grande juega hasta quince partidos por fecha
            for (int i = 0; i < RoundRows; i++)
            {
                bool used = i < matches.Count;
                _homeCrest[i].SetVisible(used);
                _awayCrest[i].SetVisible(used);
                _date[i].text = _home[i].text = _away[i].text = _score[i].text = string.Empty;
                if (!used)
                {
                    continue;
                }

                Fixture m = matches[i];
                PlaceRow(i, RoundTop - i * step, step / RoundRow);
                TeamDefinition home = league != null ? TeamNamed(league.Clubs[m.HomeClubId]) : TeamOf(Data.Club(m.HomeClubId));
                TeamDefinition away = league != null ? TeamNamed(league.Clubs[m.AwayClubId]) : TeamOf(Data.Club(m.AwayClubId));
                _homeCrest[i].Set(home);
                _awayCrest[i].Set(away);
                _home[i].text = home.Name;
                _away[i].text = away.Name;
                _date[i].text = CareerText.Date(m.Date);
                bool played = m.HomeGoals.HasValue && m.AwayGoals.HasValue;
                int homeGoals = m.HomeGoals.GetValueOrDefault(), awayGoals = m.AwayGoals.GetValueOrDefault();
                _score[i].text = played ? CareerText.Num(homeGoals) + " - " + CareerText.Num(awayGoals) : "-";
                _score[i].color = played ? UiTheme.Gold : UiTheme.TextDim;
                _home[i].color = homeGoals < awayGoals ? UiTheme.TextDim : UiTheme.Text; // el que ganó se lee de un vistazo
                _away[i].color = awayGoals < homeGoals ? UiTheme.TextDim : UiTheme.Text;
            }
        }

        private void PlaceRow(int i, float y, float scale)
        {
            foreach (RectTransform rect in new[] { _date[i].rectTransform, _home[i].rectTransform, _score[i].rectTransform, _away[i].rectTransform, _homeCrest[i].Root, _awayCrest[i].Root })
            {
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, y);
            }

            _homeCrest[i].Root.localScale = _awayCrest[i].Root.localScale = new Vector3(scale, scale, 1f);
        }

        private void FillDivisionChampions()
        {
            int division = Division;
            List<DivisionChampion> champions = Session.DivisionChampions(division);
            _empty.text = champions.Count == 0 ? Locale.Get("world.no_division_titles") : string.Empty;
            _champions.Clear();
            if (champions.Count == 0)
            {
                return;
            }

            _champions.SetRow(0, Locale.Get("world.col.season"), Locale.Get("world.col.first." + division), Locale.Get("world.col.second." + division), string.Empty, string.Empty);
            for (int i = 0; i < champions.Count && i < ChampionRows; i++)
            {
                DivisionChampion c = champions[i];
                _champions.SetRow(i + 1, CareerText.Num(c.Season), NameOfClub(c.First), NameOfClub(c.Second), string.Empty, string.Empty);
                _champions.SetColor(i + 1, 1, UiTheme.Gold);
            }
        }

        private string NameOfClub(int id) => id == 0 ? "-" : TeamOf(Data.Club(id)).CardName;

        private void FillChampions()
        {
            if (Division > 0)
            {
                FillDivisionChampions();
                return;
            }

            WorldLeague league = League;
            List<WorldTitle> titles = Session.WorldTitles(league.Rules.Id);
            _empty.text = titles.Count == 0 ? CareerText.Format("world.no_titles", CareerText.Date(league.End)) : string.Empty;
            _champions.Clear();
            if (titles.Count == 0)
            {
                return;
            }

            _champions.SetRow(0, Locale.Get("world.col.season"), Locale.Get("world.col.champion"), Locale.Get("world.col.scorer"), Locale.Get("career.col.club"), Locale.Get("standings.goals"));
            for (int i = 0; i < titles.Count && i < ChampionRows; i++)
            {
                WorldTitle t = titles[i];
                _champions.SetRow(i + 1, SeasonName(league, t.Season), t.Champion, CareerText.Fit(t.Scorer, NameLength), t.ScorerClub.Length == 0 ? string.Empty : TeamNamed(t.ScorerClub).CardName,
                    t.Goals > 0 ? CareerText.Num(t.Goals) : string.Empty);
                _champions.SetColor(i + 1, 1, UiTheme.Gold);
            }
        }

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            if (_cups != null && _cups.Visible) { _cups.Tap(p, Session); return; }
            if (_openCups.Contains(p))
            {
                if (_cups == null) _cups = new CupBrowser(Panel);
                _cups.Open(Session);
                return;
            }
            if (_back.Contains(p))
            {
                Host.Open(Host.TakeBack(CareerSection.Menu));
                return;
            }

            for (int i = 0; i < Count && i < MaxLeagues; i++)
            {
                if (_leagues[i].Contains(p))
                {
                    _league = i;
                    _shownRound = 0;
                    Refresh();
                    return;
                }
            }

            if (Count == 0)
            {
                return;
            }

            for (int i = 0; i < Views; i++)
            {
                if (_views[i].Contains(p))
                {
                    _view = (View)i;
                    _shownRound = 0;
                    Refresh();
                    return;
                }
            }

            if (_view == View.Rounds && (_shownRound > 1 && _previous.Contains(p) || _shownRound < _rounds && _next.Contains(p)))
            {
                _shownRound += _next.Contains(p) ? 1 : -1;
                Refresh();
            }
            else if (_view == View.Table && _board != null)
            {
                int place = _board.ClubAt(p);
                string name = place >= 0 && place < _tableClubs.Count ? _tableClubs[place] : null;
                Club club = name == null ? null : Division > 0 ? Data.Clubs.Find(c => c.Name == name) : Session.WorldClub(name);
                if (club != null && club.Id != Data.UserClubId)
                {
                    Host.OpenMarketClub(club.Id, CareerSection.WorldLeagues);
                }
            }
        }
    }
}
