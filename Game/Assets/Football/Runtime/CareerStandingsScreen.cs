using System.Collections.Generic;
using Football.Core.Career;
using Football.Core.Competitions;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Tabla de posiciones a pantalla completa, con el formato de las tablas de TV: puesto, escudo y club, puntos, partidos, goles a favor y en contra, diferencia y
    /// <b>zona</b> (Libertadores, Sudamericana, campeón, ascenso o descenso, según el formato argentino). Al costado, los cinco máximos goleadores y asistidores de la liga.
    /// Se abre desde la Central; la tabla se puede cambiar entre el torneo en juego, la anual y los promedios.
    /// </summary>
    public sealed class CareerStandingsScreen : CareerPage
    {
        private const int Rows = 13, Leaders = 5, Modes = 3;
        private const float RowHeight = 51.5f, TableTop = 862f, CrestSize = 40f, CrestX = 160f;
        private static readonly float[] Centres = { 90f, 370f, 590f, 665f, 740f, 815f, 890f, 1085f };
        private static readonly float[] Widths = { 60f, 340f, 70f, 70f, 70f, 70f, 70f, 350f };
        private static readonly Color Blue = new Color(0.36f, 0.62f, 1f), Green = new Color(0.45f, 0.86f, 0.55f);
        private const float LeaderX = 1590f, LeaderWidth = 580f, LeaderRowHeight = 54f, LeaderHeight = 400f;

        private readonly TextGrid _grid;
        private readonly ClubCrest[] _crests = new ClubCrest[Rows];
        private readonly UiButton[] _modeTabs = new UiButton[Modes];
        private readonly UiButton _prev, _next, _back;
        private readonly Text _range;
        private readonly TextGrid _scorers, _assisters;
        private int _mode, _page = -1;

        /// <summary>Crea la pantalla (oculta).</summary>
        /// <param name="root">Área de diseño del contenedor.</param>
        /// <param name="host">Contenedor.</param>
        public CareerStandingsScreen(Transform root, ICareerHost host) : base(root, "Posiciones", host)
        {
            Transform p = Panel;
            UiTheme.Frame(p, "FondoTabla", new Vector2(660f, 565f), new Vector2(1240f, 810f));
            string[] keys = { "career.table.tournament", "career.table.annual", "career.table.averages" };
            for (int i = 0; i < Modes; i++)
            {
                _modeTabs[i] = UiKit.Button(p, "Modo" + i, new Vector2(150f + i * 200f, 940f), new Vector2(190f, 52f), Locale.Get(keys[i]), 25, UiTheme.Button);
            }

            _grid = new TextGrid(p, "Tabla", new Vector2(60f, TableTop), RowHeight, Centres, Widths, Rows + 1, 22);
            for (int i = 0; i < Rows; i++)
            {
                _crests[i] = new ClubCrest(p, new Vector2(CrestX, _grid.RowY(i + 1)), CrestSize);
            }

            _prev = UiKit.Button(p, "Anterior", new Vector2(520f, 120f), new Vector2(110f, 56f), "<", 30, UiTheme.Button);
            _next = UiKit.Button(p, "Siguiente", new Vector2(900f, 120f), new Vector2(110f, 56f), ">", 30, UiTheme.Button);
            _range = UiKit.Label(p, "Rango", new Vector2(710f, 120f), new Vector2(240f, 56f), string.Empty, 25, UiTheme.TextDim);
            _back = UiKit.Button(p, "Volver", new Vector2(250f, 120f), new Vector2(240f, 64f), Locale.Get("career.back"), 28, UiTheme.AccentDark);

            _scorers = LeaderPanel(p, 760f, "standings.scorers");
            _assisters = LeaderPanel(p, 345f, "standings.assisters");
        }

        private static TextGrid LeaderPanel(Transform p, float centerY, string titleKey)
        {
            UiTheme.Frame(p, "Panel" + titleKey, new Vector2(LeaderX, centerY), new Vector2(LeaderWidth, LeaderHeight));
            UiKit.Label(p, "Titulo" + titleKey, new Vector2(LeaderX, centerY + 170f), new Vector2(LeaderWidth - 40f, 44f), Locale.Get(titleKey), 24, UiTheme.Gold);
            float left = LeaderX - LeaderWidth * 0.5f + 20f;
            return new TextGrid(p, "Lider" + titleKey, new Vector2(left, centerY + 120f), LeaderRowHeight,
                new[] { left + 25f, left + 235f, left + 395f, left + 505f }, new[] { 50f, 340f, 130f, 70f }, Leaders + 1, 20);
        }

        /// <inheritdoc />
        public override void SetVisible(bool visible)
        {
            if (visible)
            {
                _page = -1; // al abrir, la página donde está el club del usuario
            }

            base.SetVisible(visible);
        }

        /// <summary>Nombre de la zona para la columna ZONA y su color.</summary>
        /// <param name="zone">Zona.</param>
        /// <param name="color">Color con el que se escribe.</param>
        public static string ZoneText(TableZone zone, out Color color)
        {
            switch (zone)
            {
                case TableZone.Champion: color = UiTheme.Gold; return Locale.Get("zone.champion");
                case TableZone.Libertadores: color = Blue; return Locale.Get("zone.libertadores");
                case TableZone.Sudamericana: color = Green; return Locale.Get("zone.sudamericana");
                case TableZone.Promotion: color = UiTheme.Accent; return Locale.Get("zone.promotion");
                case TableZone.Relegation: color = UiTheme.Danger; return Locale.Get("zone.relegation");
                default: color = UiTheme.TextMuted; return "—";
            }
        }

        /// <inheritdoc />
        public override void Refresh()
        {
            if (Session == null)
            {
                return;
            }

            CareerData d = Data;
            for (int i = 0; i < Modes; i++)
            {
                _modeTabs[i].Background.color = i == _mode ? UiTheme.Selected : UiTheme.Button;
                _modeTabs[i].SetVisible(i == 0 || !d.TournamentOnly);
            }

            _grid.Clear();
            bool averages = _mode == 2;
            _grid.SetRow(0, "#", Locale.Get("career.col.club"), averages ? string.Empty : Locale.Get("career.col.points"), averages ? string.Empty : Locale.Get("career.col.played"),
                averages ? string.Empty : Locale.Get("career.col.gf"), averages ? string.Empty : Locale.Get("career.col.ga"), averages ? Locale.Get("career.col.average") : Locale.Get("career.col.gd"),
                Locale.Get("standings.zone"));
            List<AverageRow> rows = averages ? Session.AveragesTable() : null;
            List<Standing> table = averages ? null : _mode == 0 ? Session.TournamentTable() : Session.AnnualTable();
            int count = averages ? rows.Count : table.Count;
            int userAt = averages ? rows.FindIndex(r => r.ClubId == d.UserClubId) : table.FindIndex(r => r.ClubId == d.UserClubId);
            int pages = Mathf.Max(1, (count + Rows - 1) / Rows);
            int page = Mathf.Clamp(_page >= 0 ? _page : Mathf.Max(0, userAt) / Rows, 0, pages - 1);
            _page = _page < 0 ? -1 : page;
            int first = page * Rows;
            _prev.SetVisible(pages > 1);
            _next.SetVisible(pages > 1);
            _range.text = pages > 1 ? (first + 1) + "-" + Mathf.Min(count, first + Rows) + " / " + count : string.Empty;
            for (int k = 0; k < Rows; k++)
            {
                int i = first + k, row = k + 1;
                bool shown = i < count;
                if (!shown)
                {
                    _crests[k].SetVisible(false);
                    continue;
                }

                int clubId = averages ? rows[i].ClubId : table[i].ClubId;
                Football.Core.Domain.Club club = d.Club(clubId);
                _crests[k].SetVisible(true);
                _crests[k].Set(TeamOf(club));
                string zone = ZoneText(Session.ZoneOf(_mode, i, clubId), out Color color);
                if (averages)
                {
                    _grid.SetRow(row, CareerText.Num(i + 1), CareerText.Fit(club.Name, 24), string.Empty, string.Empty, string.Empty, string.Empty,
                        rows[i].Average.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture), zone);
                }
                else
                {
                    Standing s = table[i];
                    _grid.SetRow(row, CareerText.Num(i + 1), CareerText.Fit(club.Name, 24), CareerText.Num(s.Points), CareerText.Num(s.Played), CareerText.Num(s.GoalsFor),
                        CareerText.Num(s.GoalsAgainst), s.GoalDifference == 0 ? "0" : CareerText.Delta(s.GoalDifference), zone);
                }

                _grid.SetColor(row, 7, color);
                _grid.Highlight(row, clubId == d.UserClubId);
            }

            FillLeaders(_scorers, Session.TopScorers(Leaders), "standings.goals");
            FillLeaders(_assisters, Session.TopAssisters(Leaders), "standings.assists");
        }

        private void FillLeaders(TextGrid grid, List<LeaderRow> leaders, string valueKey)
        {
            grid.Clear();
            grid.SetRow(0, "#", Locale.Get("standings.player"), Locale.Get("career.col.club"), Locale.Get(valueKey));
            for (int i = 0; i < leaders.Count; i++)
            {
                LeaderRow l = leaders[i];
                grid.SetRow(i + 1, CareerText.Num(i + 1), CareerText.Fit(l.Name, 24), CareerText.Fit(Data.Club(l.ClubId).Name, 12), CareerText.Num(l.Value));
                grid.SetColor(i + 1, 3, UiTheme.Gold);
                grid.Highlight(i + 1, Data.Players.TryGetValue(l.PlayerId, out Football.Core.Domain.Player pl) && pl.ClubId == Data.UserClubId);
            }
        }

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            if (_back.Contains(p))
            {
                Host.Open(Host.TakeBack(CareerSection.Hub));
                return;
            }

            for (int i = 0; i < Modes; i++)
            {
                if (_modeTabs[i].Contains(p))
                {
                    _mode = i;
                    _page = -1;
                    Refresh();
                    return;
                }
            }

            if (_prev.Contains(p) || _next.Contains(p))
            {
                int step = _next.Contains(p) ? 1 : -1;
                int count = _mode == 2 ? Session.AveragesTable().Count : (_mode == 0 ? Session.TournamentTable() : Session.AnnualTable()).Count;
                int pages = Mathf.Max(1, (count + Rows - 1) / Rows);
                int current = _page >= 0 ? _page : 0;
                if (_page < 0)
                {
                    int userAt = _mode == 2 ? Session.AveragesTable().FindIndex(r => r.ClubId == Data.UserClubId)
                        : (_mode == 0 ? Session.TournamentTable() : Session.AnnualTable()).FindIndex(r => r.ClubId == Data.UserClubId);
                    current = Mathf.Max(0, userAt) / Rows;
                }

                _page = Mathf.Clamp(current + step, 0, pages - 1);
                Refresh();
            }
        }
    }
}
