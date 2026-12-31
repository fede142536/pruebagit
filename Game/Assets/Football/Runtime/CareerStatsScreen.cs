using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Career;
using Football.Core.Common;
using Football.Core.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Estadísticas de los jugadores (D-325): solapas GENERAL, ATAQUE, DEFENSA y ARQUEROS, con una tabla que se ordena tocando el título de cada columna, para el
    /// plantel o toda la liga y para cualquier temporada guardada; EQUIPO resume la campaña del club y dice quién es el primero en cada cosa. Tocar un jugador abre
    /// su hoja: todos sus números, lo que hace por partido, en qué puesto está y sus temporadas anteriores.
    /// </summary>
    public sealed class CareerStatsScreen : CareerPage
    {
        private enum View { General, Attack, Defence, Keepers, Team }

        private const int Views = 5, Rows = 12, Columns = 9, FirstStat = 4, NameLength = 24, SheetPanels = 3, SheetRows = 10, HistoryRows = 4, LeaderRows = 9;
        private const string CrestGap = "       ";
        private const float TabY = 935f, TabStep = 178f, Top = 862f, RowHeight = 60f, StatsFrom = 650f, StatsTo = 1865f, CrestX = 150f, FootY = 92f;
        private const float SheetTop = 838f, SheetRow = 45f, PanelWidth = 590f, PanelStep = 612f, PanelLeft = 60f, HistoryTop = 292f, HistoryRow = 40f;
        private const float LeaderX = 1000f, LeaderTop = 800f, LeaderRow = 70f;

        private static readonly string[] TabKeys = { "stats.tab.general", "stats.tab.attack", "stats.tab.defence", "stats.tab.keepers", "stats.tab.team" };
        private static readonly PlayerStat[][] Stats =
        {
            new[] { PlayerStat.Matches, PlayerStat.Starts, PlayerStat.Minutes, PlayerStat.Goals, PlayerStat.Assists, PlayerStat.Contributions, PlayerStat.Yellows, PlayerStat.Reds, PlayerStat.Rating },
            new[] { PlayerStat.Matches, PlayerStat.Goals, PlayerStat.Assists, PlayerStat.Shots, PlayerStat.ShotsOnTarget, PlayerStat.Conversion, PlayerStat.ExpectedGoals, PlayerStat.Passes, PlayerStat.PassAccuracy },
            new[] { PlayerStat.Matches, PlayerStat.Recoveries, PlayerStat.Interceptions, PlayerStat.TacklesWon, PlayerStat.TackleSuccess, PlayerStat.Blocks, PlayerStat.Fouls, PlayerStat.Yellows, PlayerStat.CleanSheets },
            new[] { PlayerStat.Matches, PlayerStat.Minutes, PlayerStat.Saves, PlayerStat.SaveRate, PlayerStat.Conceded, PlayerStat.ConcededPerMatch, PlayerStat.CleanSheets, PlayerStat.PassAccuracy, PlayerStat.Rating }
        };

        // Con qué se abre ordenada cada solapa.
        private static readonly PlayerStat[] FirstSort = { PlayerStat.Rating, PlayerStat.Goals, PlayerStat.Recoveries, PlayerStat.Saves };
        private static readonly PlayerStat[][] Sheet =
        {
            new[] { PlayerStat.Matches, PlayerStat.Starts, PlayerStat.Minutes, PlayerStat.Rating, PlayerStat.Contributions, PlayerStat.Fouls, PlayerStat.Yellows, PlayerStat.Reds },
            new[] { PlayerStat.Goals, PlayerStat.Assists, PlayerStat.Shots, PlayerStat.ShotsOnTarget, PlayerStat.ShotAccuracy, PlayerStat.Conversion, PlayerStat.ExpectedGoals, PlayerStat.MinutesPerGoal, PlayerStat.Passes, PlayerStat.PassAccuracy },
            new[] { PlayerStat.Recoveries, PlayerStat.Interceptions, PlayerStat.TacklesWon, PlayerStat.Tackles, PlayerStat.TackleSuccess, PlayerStat.Blocks, PlayerStat.CleanSheets }
        };
        private static readonly PlayerStat[] KeeperSheet = { PlayerStat.Saves, PlayerStat.SaveRate, PlayerStat.Conceded, PlayerStat.ConcededPerMatch, PlayerStat.CleanSheets, PlayerStat.Recoveries, PlayerStat.Interceptions };
        private static readonly PlayerStat[] TeamLeaders =
        {
            PlayerStat.Goals, PlayerStat.Assists, PlayerStat.Rating, PlayerStat.Minutes, PlayerStat.PassAccuracy, PlayerStat.Recoveries, PlayerStat.TacklesWon, PlayerStat.Interceptions, PlayerStat.Saves
        };

        private readonly UiButton[] _tabs = new UiButton[Views];
        private readonly UiButton _back, _older, _newer, _scope, _prev, _next, _sheetBack, _sheetCard, _sheetPrev, _sheetNext;
        private readonly Text _season, _page, _hint, _empty, _summary, _sheetName, _sheetInfo, _sheetEmpty;
        private readonly Transform _tableGroup, _teamGroup, _sheetGroup, _barGroup;
        private readonly TextGrid _grid, _leaders, _history;
        private readonly TextGrid[] _panels = new TextGrid[SheetPanels];
        private readonly Text[] _panelTitles = new Text[SheetPanels];
        private readonly ClubCrest[] _crests = new ClubCrest[Rows];
        private readonly ClubCrest _sheetCrest;
        private readonly PlayerStat[] _sort = (PlayerStat[])FirstSort.Clone();
        private List<PlayerStatsRow> _all = new List<PlayerStatsRow>(), _rows = new List<PlayerStatsRow>();
        private View _view;
        private bool _league;
        private int _shown, _offset, _player;

        /// <summary>Crea la pantalla (oculta).</summary>
        /// <param name="root">Área de diseño del contenedor.</param>
        /// <param name="host">Contenedor.</param>
        public CareerStatsScreen(Transform root, ICareerHost host) : base(root, "Estadisticas", host)
        {
            Transform p = Panel;
            UiTheme.Frame(p, "Fondo", new Vector2(960f, 520f), new Vector2(1850f, 918f));
            _barGroup = CreateGroup(p, "Barra");
            for (int i = 0; i < Views; i++)
            {
                _tabs[i] = UiKit.Button(_barGroup, "Vista" + i, new Vector2(142f + i * TabStep, TabY), new Vector2(170f, 56f), Locale.Get(TabKeys[i]), 25, UiTheme.Button);
            }

            _older = UiKit.Button(_barGroup, "TemporadaAnterior", new Vector2(1000f, TabY), new Vector2(70f, 56f), "<", 30, UiTheme.Button);
            _season = UiTheme.Heading(_barGroup, "Temporada", new Vector2(1102f, TabY), new Vector2(130f, 56f), string.Empty, 32, UiTheme.Gold);
            _season.alignment = TextAnchor.MiddleCenter;
            _newer = UiKit.Button(_barGroup, "TemporadaSiguiente", new Vector2(1204f, TabY), new Vector2(70f, 56f), ">", 30, UiTheme.Button);
            _scope = UiKit.Button(_barGroup, "Alcance", new Vector2(1446f, TabY), new Vector2(380f, 56f), string.Empty, 25, UiTheme.Button);
            _back = UiKit.Button(_barGroup, "Volver", new Vector2(1760f, TabY), new Vector2(210f, 56f), Locale.Get("career.back"), 27, UiTheme.AccentDark);

            _tableGroup = CreateGroup(p, "Tabla");
            var centres = new float[FirstStat - 1 + Columns];
            var widths = new float[centres.Length];
            (centres[0], widths[0]) = (90f, 60f);
            (centres[1], widths[1]) = (375f, 390f);
            (centres[2], widths[2]) = (610f, 80f);
            float step = (StatsTo - StatsFrom) / Columns;
            for (int c = 0; c < Columns; c++)
            {
                (centres[FirstStat - 1 + c], widths[FirstStat - 1 + c]) = (StatsFrom + step * (c + 0.5f), step);
            }

            _grid = new TextGrid(_tableGroup, "Fila", new Vector2(PanelLeft, Top), RowHeight, centres, widths, Rows + 1, 26);
            _grid.SortAll = (column, descending) =>
            {
                _manualColumn = column;
                _manualDescending = descending;
                if (column >= FirstStat - 1 && column - (FirstStat - 1) < Stats[(int)_view].Length)
                    _sort[(int)_view] = Stats[(int)_view][column - (FirstStat - 1)];
                _offset = 0;
                Refresh();
            };
            for (int i = 0; i < Rows; i++)
            {
                _crests[i] = new ClubCrest(_tableGroup, new Vector2(CrestX, _grid.RowY(i + 1)), RowHeight - 14f);
            }

            _prev = UiKit.Button(_tableGroup, "Anterior", new Vector2(1500f, FootY), new Vector2(100f, 54f), "<", 30, UiTheme.Button);
            _page = UiKit.Label(_tableGroup, "Pagina", new Vector2(1655f, FootY), new Vector2(200f, 50f), string.Empty, 26, UiTheme.TextDim);
            _next = UiKit.Button(_tableGroup, "Siguiente", new Vector2(1810f, FootY), new Vector2(100f, 54f), ">", 30, UiTheme.Button);
            _hint = UiKit.Label(p, "Ayuda", new Vector2(750f, FootY), new Vector2(1370f, 54f), string.Empty, 24, UiTheme.TextDim, TextAnchor.MiddleLeft);
            _empty = UiKit.Label(p, "Vacio", new Vector2(960f, 500f), new Vector2(1400f, 120f), string.Empty, 28, UiTheme.TextDim);

            _teamGroup = CreateGroup(p, "Equipo");
            UiTheme.Heading(_teamGroup, "TituloEquipo", new Vector2(460f, 866f), new Vector2(780f, 50f), Locale.Get("stats.team.season"), 32, UiTheme.Accent);
            _summary = UiKit.Label(_teamGroup, "Resumen", new Vector2(480f, 480f), new Vector2(800f, 690f), string.Empty, 28, UiTheme.Text, TextAnchor.UpperLeft);
            _summary.lineSpacing = 1.25f;
            UiTheme.Heading(_teamGroup, "TituloLideres", new Vector2(1425f, 866f), new Vector2(850f, 50f), Locale.Get("stats.team.leaders"), 32, UiTheme.Accent);
            _leaders = new TextGrid(_teamGroup, "Lider", new Vector2(LeaderX, LeaderTop), LeaderRow, new[] { LeaderX + 175f, LeaderX + 540f, LeaderX + 790f }, new[] { 350f, 380f, 130f }, LeaderRows, 28);

            _sheetGroup = CreateGroup(p, "Hoja");
            _sheetCrest = new ClubCrest(_sheetGroup, new Vector2(105f, TabY), 64f);
            _sheetName = UiTheme.Heading(_sheetGroup, "NombreJugador", new Vector2(460f, TabY + 14f), new Vector2(620f, 48f), string.Empty, 38, UiTheme.Text);
            _sheetInfo = UiKit.Label(_sheetGroup, "Datos", new Vector2(460f, TabY - 24f), new Vector2(620f, 32f), string.Empty, 24, UiTheme.TextDim, TextAnchor.MiddleLeft);
            _sheetPrev = UiKit.Button(_sheetGroup, "JugadorAnterior", new Vector2(850f, TabY), new Vector2(90f, 56f), "<", 30, UiTheme.Button);
            _sheetNext = UiKit.Button(_sheetGroup, "JugadorSiguiente", new Vector2(950f, TabY), new Vector2(90f, 56f), ">", 30, UiTheme.Button);
            _sheetCard = UiKit.Button(_sheetGroup, "Ficha", new Vector2(1330f, TabY), new Vector2(250f, 56f), Locale.Get("career.player_card"), 25, UiTheme.Button);
            _sheetBack = UiKit.Button(_sheetGroup, "VolverTabla", new Vector2(1660f, TabY), new Vector2(380f, 56f), Locale.Get("stats.sheet.back"), 25, UiTheme.AccentDark);
            for (int i = 0; i < SheetPanels; i++)
            {
                float left = PanelLeft + i * PanelStep;
                _panelTitles[i] = UiTheme.Heading(_sheetGroup, "TituloPanel" + i, new Vector2(left + PanelWidth * 0.5f, SheetTop + 40f), new Vector2(PanelWidth, 44f), string.Empty, 30, UiTheme.Accent);
                _panels[i] = new TextGrid(_sheetGroup, "Dato" + i + "_", new Vector2(left, SheetTop), SheetRow, new[] { left + 140f, left + 325f, left + 430f, left + 535f }, new[] { 280f, 100f, 110f, 110f }, SheetRows + 1, 23);
            }

            UiTheme.Heading(_sheetGroup, "TituloHistoria", new Vector2(PanelLeft + 400f, HistoryTop + 38f), new Vector2(800f, 42f), Locale.Get("stats.sheet.history"), 30, UiTheme.Accent);
            _history = new TextGrid(_sheetGroup, "Historia", new Vector2(PanelLeft, HistoryTop), HistoryRow, HistoryCentres(), HistoryWidths(), HistoryRows + 1, 22);
            _sheetEmpty = UiKit.Label(_sheetGroup, "SinHistoria", new Vector2(PanelLeft + 600f, HistoryTop - 50f), new Vector2(1200f, 40f), Locale.Get("stats.sheet.no_history"), 25, UiTheme.TextDim, TextAnchor.MiddleLeft);
        }

        private static readonly PlayerStat[] HistoryStats = { PlayerStat.Matches, PlayerStat.Minutes, PlayerStat.Goals, PlayerStat.Assists, PlayerStat.TacklesWon, PlayerStat.Recoveries, PlayerStat.Rating };

        private static float[] HistoryCentres() => new[] { PanelLeft + 70f, PanelLeft + 380f }.Concat(HistoryStats.Select((s, i) => PanelLeft + 700f + i * 160f)).ToArray();

        private static float[] HistoryWidths() => new[] { 140f, 460f }.Concat(HistoryStats.Select(s => 160f)).ToArray();

        /// <inheritdoc />
        public override void SetVisible(bool visible)
        {
            if (visible && !Visible && Session != null)
            {
                _shown = Session.StatSeasonToShow();
                _offset = 0;
                _player = 0;
            }

            base.SetVisible(visible);
        }

        /// <summary>Cierra la hoja del jugador, si está abierta.</summary>
        /// <returns>Verdadero si había una abierta.</returns>
        public bool CloseModal()
        {
            if (_player == 0)
            {
                return false;
            }

            _player = 0;
            Refresh();
            return true;
        }

        /// <summary>Un número como se lee en la tabla: con % los porcentajes, con decimales las notas y promedios, y una raya si no hay dato.</summary>
        /// <param name="row">Jugador.</param>
        /// <param name="stat">Estadística.</param>
        public static string Show(PlayerStatsRow row, PlayerStat stat)
        {
            float? value = row.Value(stat);
            return value == null ? "—" : PlayerStatTable.IsPercent(stat) ? Mathf.RoundToInt(value.Value).ToString("0", NumberText.Format) + "%"
                : value.Value.ToString(stat == PlayerStat.Rating || stat == PlayerStat.ExpectedGoals ? "0.0" : stat == PlayerStat.ConcededPerMatch ? "0.00" : "#,0", NumberText.Format);
        }

        private static string Header(PlayerStat stat) => Locale.Get("stats.col." + stat);

        private static string FullName(PlayerStatsRow r, int max)
        {
            string full = (r.FirstName + " " + r.LastName).Trim();
            return full.Length <= max || r.FirstName.Length == 0 ? CareerText.Fit(full, max) : CareerText.Fit(r.FirstName.Substring(0, 1) + ". " + r.LastName, max);
        }

        private bool Belongs(PlayerStatsRow r) => _view == View.General || _view == View.Team || (r.Position == Position.Goalkeeper) == (_view == View.Keepers);

        /// <inheritdoc />
        public override void Refresh()
        {
            if (Session == null)
            {
                return;
            }

            List<int> seasons = Session.StatSeasons();
            _shown = seasons.Contains(_shown) ? _shown : Data.Season;
            int at = seasons.IndexOf(_shown);
            bool current = _shown == Data.Season, league = _league && current && _view != View.Team;
            _all = Session.PlayerStatistics(league, _shown);
            bool sheet = _player != 0 && _all.Exists(r => r.PlayerId == _player);
            _barGroup.gameObject.SetActive(!sheet);
            _sheetGroup.gameObject.SetActive(sheet);
            _teamGroup.gameObject.SetActive(!sheet && _view == View.Team);
            _tableGroup.gameObject.SetActive(!sheet && _view != View.Team && _all.Count > 0);
            _empty.text = !sheet && _view != View.Team && _all.Count == 0 ? Locale.Get("stats.none") : string.Empty;
            _hint.text = string.Empty;
            for (int i = 0; i < Views; i++)
            {
                _tabs[i].Background.color = i == (int)_view ? UiTheme.Selected : UiTheme.Button;
            }

            _season.text = CareerText.Num(_shown);
            _older.SetUsable(at < seasons.Count - 1);
            _newer.SetUsable(at > 0);
            _scope.SetVisible(current && _view != View.Team); // de los demás clubes solo se guarda la temporada que se juega
            _scope.Label.text = Locale.Get(_league ? "stats.scope.league" : "stats.scope.squad");
            if (sheet)
            {
                FillSheet();
            }
            else if (_view == View.Team)
            {
                FillTeam();
            }
            else if (_all.Count > 0)
            {
                FillTable();
            }
        }

        private int _manualColumn = -1;
        private bool _manualDescending;

        private void FillTable()
        {
            PlayerStat sort = _sort[(int)_view];
            PlayerStat[] stats = Stats[(int)_view];
            float share = Session.StatRankingShare;
            bool league = _league && _shown == Data.Season;
            _rows = PlayerStatTable.Sort(_all.Where(Belongs), sort, share);
            if (_manualColumn == 0 && _manualDescending) _rows.Reverse();
            else if (_manualColumn == 1 || _manualColumn == 2)
            {
                string Label(PlayerStatsRow row) => _manualColumn == 1 ? FullName(row, int.MaxValue) : Locale.Get("pos." + row.Position);
                _rows = (_manualDescending ? _rows.OrderByDescending(Label) : _rows.OrderBy(Label)).ToList();
            }
            else if (_manualColumn >= FirstStat - 1)
            {
                var withValue = _rows.OrderBy(row => !row.Value(sort).HasValue);
                _rows = (_manualDescending ? withValue.ThenByDescending(row => row.Value(sort)) : withValue.ThenBy(row => row.Value(sort))).ToList();
            }
            _offset = Mathf.Clamp(_offset, 0, Mathf.Max(0, (_rows.Count - 1) / Rows * Rows));
            _grid.Clear();
            _grid.SetRow(0, new[] { "#", Locale.Get("agents.col.player"), Locale.Get("career.col.pos") }.Concat(stats.Select(Header)).ToArray());
            int sorted = FirstStat - 1 + Array.IndexOf(stats, sort);
            _grid.SetColor(0, sorted, UiTheme.Gold);
            for (int i = 0; i < Rows; i++)
            {
                bool has = _offset + i < _rows.Count;
                PlayerStatsRow r = has ? _rows[_offset + i] : null;
                Club club = has && league ? Data.Club(r.ClubId) : null; // en el plantel son todos del mismo club: el escudo no dice nada
                _crests[i].SetVisible(club != null);
                if (!has)
                {
                    continue;
                }

                if (club != null)
                {
                    _crests[i].Set(TeamOf(club));
                }

                _grid.SetRow(i + 1, new[] { CareerText.Num(_offset + i + 1), (league ? CrestGap : string.Empty) + FullName(r, NameLength), Locale.Get("pos." + r.Position) }.Concat(stats.Select(s => Show(r, s))).ToArray());
                _grid.Highlight(i + 1, league && r.ClubId == Data.UserClubId);
                for (int c = 0; c < stats.Length; c++)
                {
                    bool best = stats[c] != PlayerStat.Matches && PlayerStatTable.RankOf(_rows, r, stats[c], share) == 1;
                    _grid.SetColor(i + 1, FirstStat - 1 + c, best ? UiTheme.Gold : stats[c] == sort ? UiTheme.AccentStrong : UiTheme.Text);
                }
            }

            int pages = Mathf.Max(1, (_rows.Count + Rows - 1) / Rows);
            _page.text = pages > 1 ? CareerText.Format("career.page", _offset / Rows + 1, pages) : string.Empty;
            _prev.SetVisible(pages > 1);
            _next.SetVisible(pages > 1);
            int uncounted = _rows.Count == 0 ? 0 : _rows.Max(r => r.Uncounted);
            _hint.text = uncounted > 0 ? CareerText.Format("stats.partial", uncounted) : CareerText.Format("stats.hint", Locale.Get("stats.name." + sort));
        }

        private void FillTeam()
        {
            TeamSeasonSummary t = Session.SeasonSummary(_shown);
            string Or(string text) => text.Length > 0 ? text : "—";
            _summary.text = CareerText.Format("stats.summary", t.Played, t.Won, t.Drawn, t.Lost, t.GoalsFor, t.GoalsAgainst, t.GoalDifference, t.Points, t.PointsPerGame.ToString("0.00", NumberText.Format),
                t.HomePoints, t.HomePlayed, t.AwayPoints, t.AwayPlayed, t.CleanSheets, t.FailedToScore, t.WinStreak, t.UnbeatenStreak, Or(t.BestWin), Or(t.WorstLoss), Or(t.Form));
            _leaders.Clear();
            for (int i = 0; i < TeamLeaders.Length; i++)
            {
                PlayerStat stat = TeamLeaders[i];
                PlayerStatsRow best = PlayerStatTable.Sort(_all, stat, Session.StatRankingShare).FirstOrDefault();
                bool any = best != null && best.Value(stat) > 0f;
                _leaders.SetRow(i, Locale.Get("stats.name." + stat), any ? FullName(best, NameLength) : "—", any ? Show(best, stat) : string.Empty);
                _leaders.SetColor(i, 0, UiTheme.TextDim);
                _leaders.SetColor(i, 1, UiTheme.Text);
                _leaders.SetColor(i, 2, UiTheme.Gold);
            }
        }

        private void FillSheet()
        {
            PlayerStatsRow row = _all.Find(r => r.PlayerId == _player);
            bool keeper = row.Position == Position.Goalkeeper;
            Club club = Data.Club(row.ClubId);
            _sheetCrest.SetVisible(club != null);
            if (club != null)
            {
                _sheetCrest.Set(TeamOf(club));
            }

            _sheetName.text = FullName(row, NameLength).ToUpperInvariant();
            _sheetInfo.text = Locale.Get("pos.name." + row.Position) + (club == null ? string.Empty : "  ·  " + ClubLabel(club, NameLength)) + "  ·  " + CareerText.Num(_shown);
            _sheetCard.SetVisible(Data.Players.ContainsKey(row.PlayerId));
            string[] titles = { "stats.tab.general", "stats.tab.attack", keeper ? "stats.sheet.goal" : "stats.tab.defence" };

            // Con quién se compara: los de su clase (los arqueros con los arqueros) del plantel o de la liga, según lo que se estaba mirando.
            List<PlayerStatsRow> peers = _all.Where(r => (r.Position == Position.Goalkeeper) == keeper).ToList();
            for (int i = 0; i < SheetPanels; i++)
            {
                PlayerStat[] stats = i == 2 && keeper ? KeeperSheet : Sheet[i];
                _panelTitles[i].text = Locale.Get(titles[i]);
                _panels[i].Clear();
                _panels[i].SetRow(0, string.Empty, Locale.Get("stats.sheet.total"), Locale.Get("stats.sheet.per_match"), Locale.Get("stats.sheet.rank"));
                for (int k = 0; k < stats.Length; k++)
                {
                    int rank = PlayerStatTable.RankOf(peers, row, stats[k], Session.StatRankingShare);
                    _panels[i].SetRow(k + 1, Locale.Get("stats.name." + stats[k]), Show(row, stats[k]), PerMatch(row, stats[k]), rank > 0 ? CareerText.Format("stats.rank", rank) : string.Empty);
                    _panels[i].SetColor(k + 1, 0, UiTheme.TextDim);
                    _panels[i].SetColor(k + 1, 1, UiTheme.Text);
                    _panels[i].SetColor(k + 1, 2, UiTheme.TextDim);
                    _panels[i].SetColor(k + 1, 3, rank == 1 ? UiTheme.Gold : UiTheme.AccentText);
                }
            }

            List<PlayerStatsRow> past = Session.PastStatsOf(row.PlayerId).Where(r => r.Season != _shown).Take(HistoryRows).ToList();
            _sheetEmpty.gameObject.SetActive(past.Count == 0);
            _history.Clear();
            if (past.Count > 0)
            {
                _history.SetRow(0, new[] { Locale.Get("stats.season"), Locale.Get("career.col.club") }.Concat(HistoryStats.Select(Header)).ToArray());
                for (int i = 0; i < past.Count; i++)
                {
                    Club was = Data.Club(past[i].ClubId);
                    _history.SetRow(i + 1, new[] { CareerText.Num(past[i].Season), was == null ? "—" : ClubLabel(was, NameLength) }.Concat(HistoryStats.Select(s => Show(past[i], s))).ToArray());
                }
            }

            _hint.text = row.Uncounted > 0 ? CareerText.Format("stats.partial", row.Uncounted) : CareerText.Format(_league && _shown == Data.Season ? "stats.sheet.rank_league" : "stats.sheet.rank_squad", peers.Count);
        }

        // Lo que hace cada 90 minutos (solo las cuentas: los porcentajes y promedios ya son por partido, y no se mezclan partidos de los que no hay minutos).
        private static string PerMatch(PlayerStatsRow row, PlayerStat stat)
        {
            const float Match = 90f, Enough = 90f;
            bool count = !PlayerStatTable.IsPercent(stat) && stat != PlayerStat.Matches && stat != PlayerStat.Starts && stat != PlayerStat.Minutes && stat != PlayerStat.Rating
                         && stat != PlayerStat.MinutesPerGoal && stat != PlayerStat.ConcededPerMatch && stat != PlayerStat.CleanSheets;
            return !count || row.Actions == null || row.Uncounted > 0 || row.Actions.Minutes < Enough || !(row.Value(stat) is float value) ? string.Empty
                : (value * Match / row.Actions.Minutes).ToString("0.0", NumberText.Format);
        }

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            if (_sheetGroup.gameObject.activeSelf)
            {
                TapSheet(p);
                return;
            }

            if (_back.Contains(p))
            {
                Host.Open(Host.TakeBack(CareerSection.Menu));
                return;
            }

            for (int i = 0; i < Views; i++)
            {
                if (_tabs[i].Contains(p))
                {
                    _view = (View)i;
                    _manualColumn = -1;
                    _grid.ResetSort();
                    _offset = 0;
                    Refresh();
                    return;
                }
            }

            List<int> seasons = Session.StatSeasons();
            int at = seasons.IndexOf(_shown);
            if (_older.Root.activeSelf && _older.Contains(p)) { _shown = seasons[at + 1]; _offset = 0; }
            else if (_newer.Root.activeSelf && _newer.Contains(p)) { _shown = seasons[at - 1]; _offset = 0; }
            else if (_scope.Root.activeSelf && _scope.Contains(p)) { _league = !_league; _offset = 0; }
            else if (_tableGroup.gameObject.activeSelf)
            {
                TapTable(p);
            }

            Refresh();
        }

        private void TapTable(Vector2 p)
        {
            if (_prev.Root.activeSelf && _prev.Contains(p)) { _offset = Mathf.Max(0, _offset - Rows); return; }
            if (_next.Root.activeSelf && _next.Contains(p)) { _offset = _offset + Rows < _rows.Count ? _offset + Rows : _offset; return; }
            int row = _grid.RowAt(p), column = _grid.ColumnAt(p) - (FirstStat - 1);
            if (row == 0 && column >= 0)
            {
                _sort[(int)_view] = Stats[(int)_view][column];
                _offset = 0;
            }
            else if (row > 0 && _offset + row - 1 < _rows.Count)
            {
                _player = _rows[_offset + row - 1].PlayerId;
            }
        }

        private void TapSheet(Vector2 p)
        {
            if (_sheetBack.Contains(p))
            {
                CloseModal();
                return;
            }

            if (_sheetCard.Root.activeSelf && _sheetCard.Contains(p))
            {
                Host.ShowPlayerCard(_player);
                return;
            }

            int step = _sheetPrev.Contains(p) ? -1 : _sheetNext.Contains(p) ? 1 : 0;
            int at = _rows.FindIndex(r => r.PlayerId == _player);
            if (step != 0 && at >= 0)
            {
                _player = _rows[(at + step + _rows.Count) % _rows.Count].PlayerId; // en el orden de la tabla, y da la vuelta
                Refresh();
            }
        }
    }
}
