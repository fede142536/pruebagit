using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Football.Core.Career;
using Football.Core.Common;
using Football.Core.Competitions;
using Football.Core.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Tabla de posiciones a pantalla completa: <b>todos los clubes a la vez</b>, sin páginas, con puntos, partidos, ganados, empatados, perdidos, goles a favor y en contra y
    /// diferencia. Una franja de color marca la <b>zona</b> de cada puesto (campeón, Libertadores, Sudamericana, ascenso o descenso) y arriba se dice qué es cada color.
    /// Las solapas cambian entre el torneo en juego, la anual, los promedios y los máximos goleadores y asistidores. Se abre desde la Central.
    /// </summary>
    public sealed class CareerStandingsScreen : CareerPage
    {
        private const int Tabs = 4, AveragesTab = 2, LeadersTab = 3, Leaders = 10;
        private const float TabY = 935f, TabStep = 200f;
        private const float LeaderWidth = 890f, LeaderRowHeight = 67f, LeaderTop = 812f;
        private static readonly Vector2 TabSize = new Vector2(190f, 54f);
        private static readonly Color Blue = new Color(0.36f, 0.62f, 1f), Green = new Color(0.45f, 0.86f, 0.55f);

        private readonly UiButton[] _tabs = new UiButton[Tabs];
        private CupBrowser _cups;
        private readonly UiButton _openCups;
        private readonly UiButton _back;
        private readonly Text _legend, _noGoals;
        private readonly Transform _leaders;
        private readonly TextGrid _scorers, _assisters;
        private readonly Dictionary<int, StandingsBoard> _boards = new Dictionary<int, StandingsBoard>(); // una por cantidad de clubes y tipo de tabla
        private readonly List<TableZone> _zones = new List<TableZone>();
        private StandingsBoard _shown;
        private HashSet<int> _relegated;
        private int _tab;

        /// <summary>Crea la pantalla (oculta).</summary>
        /// <param name="root">Área de diseño del contenedor.</param>
        /// <param name="host">Contenedor.</param>
        public CareerStandingsScreen(Transform root, ICareerHost host) : base(root, "Posiciones", host)
        {
            Transform p = Panel;
            UiTheme.Frame(p, "FondoTabla", new Vector2(960f, 520f), new Vector2(1850f, 908f));
            string[] keys = { "career.table.tournament", "career.table.annual", "career.table.averages", "standings.leaders" };
            for (int i = 0; i < Tabs; i++)
            {
                _tabs[i] = UiKit.Button(p, "Modo" + i, TabPlace(i), TabSize, Locale.Get(keys[i]), 25, UiTheme.Button);
            }

            _legend = UiKit.Label(p, "Zonas", new Vector2(1350f, TabY), new Vector2(540f, 50f), string.Empty, 23, UiTheme.TextDim);
            _openCups = UiKit.Button(p, "Copas", new Vector2(967f, TabY), new Vector2(198f, 56f), Locale.Get("cups.open"), 26, UiTheme.Selected);
            _back = UiKit.Button(p, "Volver", new Vector2(1760f, TabY), new Vector2(210f, 54f), Locale.Get("career.back"), 27, UiTheme.AccentDark);

            _leaders = CreateGroup(p, "Lideres");
            _scorers = LeaderPanel(_leaders, 500f, "standings.scorers");
            _assisters = LeaderPanel(_leaders, 1420f, "standings.assisters");
            _noGoals = UiKit.Label(_leaders, "SinGoles", new Vector2(960f, 480f), new Vector2(900f, 60f), Locale.Get("standings.leaders_none"), 28, UiTheme.TextDim);
        }

        private static Vector2 TabPlace(int slot) => new Vector2(150f + slot * TabStep, TabY);

        private static TextGrid LeaderPanel(Transform p, float centerX, string titleKey)
        {
            UiKit.Label(p, "Titulo" + titleKey, new Vector2(centerX, LeaderTop + 56f), new Vector2(LeaderWidth, 48f), Locale.Get(titleKey), 28, UiTheme.Gold);
            float left = centerX - LeaderWidth * 0.5f;
            return new TextGrid(p, "Lider" + titleKey, new Vector2(left, LeaderTop), LeaderRowHeight,
                new[] { left + 35f, left + 265f, left + 635f, left + 835f }, new[] { 70f, 390f, 350f, 110f }, Leaders + 1, 24);
        }

        /// <summary>Nombre de la zona y su color.</summary>
        /// <param name="zone">Zona.</param>
        /// <param name="color">Color con el que se marca (transparente si no hay zona).</param>
        public static string ZoneText(TableZone zone, out Color color)
        {
            switch (zone)
            {
                case TableZone.Champion: color = UiTheme.Gold; return Locale.Get("zone.champion");
                case TableZone.Libertadores: color = Blue; return Locale.Get("zone.libertadores");
                case TableZone.Sudamericana: color = Green; return Locale.Get("zone.sudamericana");
                case TableZone.Promotion: color = UiTheme.Accent; return Locale.Get("zone.promotion");
                case TableZone.Reducido: color = Blue; return Locale.Get("zone.reducido");
                case TableZone.Playoffs: color = Green; return Locale.Get("zone.playoffs");
                case TableZone.Relegation: color = UiTheme.Danger; return Locale.Get("zone.relegation");
                default: color = Color.clear; return string.Empty;
            }
        }

        /// <inheritdoc />
        public override void SetVisible(bool visible)
        {
            _cups?.Hide();
            base.SetVisible(visible);
        }

        /// <inheritdoc />
        public override void Refresh()
        {
            if (Session == null)
            {
                return;
            }

            _tab = Data.TournamentOnly && _tab != LeadersTab ? 0 : _tab;
            for (int i = 0; i < Tabs; i++)
            {
                _tabs[i].Background.color = i == _tab ? UiTheme.Selected : UiTheme.Button;
                _tabs[i].SetVisible(i == 0 || i == LeadersTab || !Data.TournamentOnly);
            }

            _tabs[LeadersTab].Place(TabPlace(Data.TournamentOnly ? 1 : LeadersTab), TabSize); // en el modo Torneo no hay anual ni promedios: las solapas quedan juntas
            bool leaders = _tab == LeadersTab;
            _leaders.gameObject.SetActive(leaders);
            _shown?.SetVisible(false);
            _zones.Clear();
            _relegated = leaders ? null : Session.RelegationCandidates();
            if (leaders)
            {
                List<LeaderRow> scorers = Session.TopScorers(Leaders);
                _noGoals.gameObject.SetActive(scorers.Count == 0);
                FillLeaders(_scorers, scorers, "standings.goals");
                FillLeaders(_assisters, Session.TopAssisters(Leaders), "standings.assists");
            }
            else if (_tab == AveragesTab)
            {
                FillAverages();
            }
            else
            {
                FillTable(_tab == 0 ? Session.TournamentZones() : new List<List<Standing>> { Session.AnnualTable() });
            }

            _legend.text = Legend() + (Session.HasDeductions ? "     " + Locale.Get("standings.deducted") : string.Empty);
        }

        // Con dos zonas, cada una va en su mitad de la pantalla con sus propios puestos (la que tiene un club más, a la izquierda).
        private void FillTable(List<List<Standing>> zones)
        {
            bool split = zones.Count > 1;
            List<Standing> table = zones.OrderByDescending(z => z.Count).SelectMany(z => z).ToList();
            int half = split ? zones.Max(z => z.Count) : table.Count;
            StandingsBoard board = Show(table.Count, false);
            board.Begin("#", Locale.Get("career.col.club"), Locale.Get("career.col.points"), Locale.Get("career.col.played"), Locale.Get("career.col.won"), Locale.Get("career.col.drawn"),
                Locale.Get("career.col.lost"), Locale.Get("career.col.gf"), Locale.Get("career.col.ga"), Locale.Get("career.col.gd"));
            if (split)
            {
                int bigger = zones[1].Count > zones[0].Count ? 1 : 0;
                board.NameHalves(Locale.Get("standings.zone." + bigger), Locale.Get("standings.zone." + (1 - bigger)));
            }

            for (int i = 0; i < table.Count; i++)
            {
                int place = i % half;
                Standing s = table[i];
                Club club = Data.Club(s.ClubId);
                board.SetClub(i, TeamOf(club), s.ClubId == Data.UserClubId, ZoneColor(place, s.ClubId), CareerText.Num(place + 1), ClubLabel(club, StandingsBoard.NameLength),
                    CareerText.Num(s.Points) + (s.Deducted > 0 ? "*" : string.Empty), CareerText.Num(s.Played), CareerText.Num(s.Won), CareerText.Num(s.Drawn), CareerText.Num(s.Lost), CareerText.Num(s.GoalsFor),
                    CareerText.Num(s.GoalsAgainst), s.GoalDifference == 0 ? "0" : CareerText.Delta(s.GoalDifference));
            }
        }

        private void FillAverages()
        {
            List<AverageRow> rows = Session.AveragesTable();
            StandingsBoard board = Show(rows.Count, true);
            board.Begin("#", Locale.Get("career.col.club"), Locale.Get("career.col.points"), Locale.Get("career.col.played"), Locale.Get("career.col.average"));
            for (int i = 0; i < rows.Count; i++)
            {
                AverageRow r = rows[i];
                Club club = Data.Club(r.ClubId);
                board.SetClub(i, TeamOf(club), r.ClubId == Data.UserClubId, ZoneColor(i, r.ClubId), CareerText.Num(i + 1), ClubLabel(club, StandingsBoard.NameLength),
                    CareerText.Num(r.Points), CareerText.Num(r.Played), r.Average.ToString("0.000", NumberText.Format));
            }
        }

        private StandingsBoard Show(int clubs, bool averages)
        {
            int key = averages ? -clubs : clubs;
            if (!_boards.TryGetValue(key, out _shown))
            {
                _shown = new StandingsBoard(Panel, clubs, averages);
                _boards[key] = _shown;
            }

            _shown.SetVisible(true);
            return _shown;
        }

        private Color ZoneColor(int index, int clubId)
        {
            TableZone zone = Session.ZoneOf(_tab, index, clubId, _relegated);
            if (zone != TableZone.None && !_zones.Contains(zone))
            {
                _zones.Add(zone);
            }

            ZoneText(zone, out Color color);
            return color;
        }

        // Las zonas que hay en la tabla, cada una escrita con su color.
        private string Legend()
        {
            var text = new StringBuilder();
            _zones.Sort();
            foreach (TableZone zone in _zones)
            {
                string name = ZoneText(zone, out Color color);
                text.Append(text.Length > 0 ? "     " : string.Empty).Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(color)).Append('>').Append(name).Append("</color>");
            }

            return text.ToString();
        }

        private void FillLeaders(TextGrid grid, List<LeaderRow> leaders, string valueKey)
        {
            grid.Clear();
            grid.SetRow(0, "#", Locale.Get("standings.player"), Locale.Get("career.col.club"), Locale.Get(valueKey));
            for (int i = 0; i < leaders.Count; i++)
            {
                LeaderRow l = leaders[i];
                grid.SetRow(i + 1, CareerText.Num(i + 1), CareerText.Fit(l.Name, 28), ClubLabel(Data.Club(l.ClubId), StandingsBoard.NameLength), CareerText.Num(l.Value));
                grid.SetColor(i + 1, 3, UiTheme.Gold);
                grid.Highlight(i + 1, l.ClubId == Data.UserClubId);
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
                Host.Open(Host.TakeBack(CareerSection.Hub));
                return;
            }

            for (int i = 0; i < Tabs; i++)
            {
                if (_tabs[i].Contains(p))
                {
                    _tab = i;
                    Refresh();
                    return;
                }
            }
        }
    }
}
