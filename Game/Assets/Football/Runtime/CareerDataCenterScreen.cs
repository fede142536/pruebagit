using Football.Core.Common;
using System.Collections.Generic;
using Football.Core.Career;
using Football.Core.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>Centro de datos: a la izquierda el resumen de la temporada del club y a la derecha la tabla de sus jugadores, ordenable por nota, goles, asistencias o partidos.</summary>
    public sealed class CareerDataCenterScreen : CareerPage
    {
        private const int Rows = 11;
        private static readonly float[] Centres = { 1090f, 1360f, 1460f, 1560f, 1670f, 1780f };
        private static readonly float[] Widths = { 330f, 90f, 90f, 90f, 100f, 100f };
        private static readonly DataSort[] Sorts = { DataSort.Rating, DataSort.Goals, DataSort.Assists, DataSort.Matches };

        private readonly TextGrid _grid;
        private readonly UiButton _prev, _next, _back, _sort;
        private readonly Text _summary, _page;
        private List<PlayerSeasonRow> _rows = new List<PlayerSeasonRow>();
        private int _offset, _sortIndex;

        /// <summary>Crea la pantalla (oculta).</summary>
        /// <param name="root">Área de diseño del contenedor.</param>
        /// <param name="host">Contenedor.</param>
        public CareerDataCenterScreen(Transform root, ICareerHost host) : base(root, "CentroDeDatos", host)
        {
            Transform p = Panel;
            UiTheme.Frame(p, "Fondo", new Vector2(960f, 565f), new Vector2(1840f, 810f));
            UiTheme.Heading(p, "Titulo", new Vector2(480f, 932f), new Vector2(700f, 50f), Locale.Get("data.title"), 34, UiTheme.Accent);
            _summary = UiKit.Label(p, "Resumen", new Vector2(420f, 520f), new Vector2(660f, 700f), string.Empty, 25, UiTheme.Text, TextAnchor.UpperLeft);
            _sort = UiKit.Button(p, "Orden", new Vector2(1560f, 932f), new Vector2(520f, 56f), string.Empty, 25, UiTheme.Button);
            _grid = new TextGrid(p, "Jugadores", new Vector2(930f, 868f), 58f, Centres, Widths, Rows + 1, 21);
            _prev = UiKit.Button(p, "Anterior", new Vector2(1250f, 120f), new Vector2(110f, 56f), "<", 30, UiTheme.Button);
            _next = UiKit.Button(p, "Siguiente", new Vector2(1630f, 120f), new Vector2(110f, 56f), ">", 30, UiTheme.Button);
            _page = UiKit.Label(p, "Pagina", new Vector2(1440f, 120f), new Vector2(240f, 56f), string.Empty, 25, UiTheme.TextDim);
            _back = UiKit.Button(p, "Volver", new Vector2(250f, 120f), new Vector2(240f, 64f), Locale.Get("career.back"), 28, UiTheme.AccentDark);
        }

        /// <inheritdoc />
        public override void SetVisible(bool visible)
        {
            if (visible)
            {
                _offset = 0;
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

            TeamSeasonSummary t = Session.SeasonSummary();
            _summary.text = CareerText.Format("data.summary", t.Played, t.Won, t.Drawn, t.Lost, t.GoalsFor, t.GoalsAgainst, t.GoalDifference, t.Points, t.PointsPerGame.ToString("0.00"),
                t.HomePoints, t.HomePlayed, t.AwayPoints, t.AwayPlayed, t.CleanSheets, t.FailedToScore, t.WinStreak, t.UnbeatenStreak,
                t.BestWin.Length > 0 ? t.BestWin : "—", t.WorstLoss.Length > 0 ? t.WorstLoss : "—", t.Form.Length > 0 ? t.Form : "—");
            _sort.Label.text = Locale.Get("data.sort") + ": " + Locale.Get("data.sort." + _sortIndex);
            _rows = Session.SquadSeasonStats(Sorts[_sortIndex]);
            _grid.Clear();
            _grid.SetRow(0, Locale.Get("agents.col.player"), Locale.Get("medical.col.pos"), Locale.Get("data.col.matches"), Locale.Get("data.col.goals"), Locale.Get("data.col.assists"),
                Locale.Get("data.col.rating"));
            for (int k = 0; k < Rows && _offset + k < _rows.Count; k++)
            {
                PlayerSeasonRow r = _rows[_offset + k];
                Player p = Data.Players[r.PlayerId];
                _grid.SetRow(k + 1, CareerText.Fit((p.FirstName.Length > 0 ? p.FirstName.Substring(0, 1) + ". " : string.Empty) + p.LastName, 20), Locale.Get("pos." + p.Position),
                    r.Matches.ToString(), r.Goals.ToString(), r.Assists.ToString(), r.Rating > 0f ? r.Rating.ToString("0.0", NumberText.Format) : "—");
            }

            int pages = Mathf.Max(1, (_rows.Count + Rows - 1) / Rows);
            _page.text = CareerText.Format("career.page", _offset / Rows + 1, pages);
            _prev.SetVisible(pages > 1);
            _next.SetVisible(pages > 1);
        }

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            if (_back.Contains(p))
            {
                Host.Open(Host.TakeBack(CareerSection.Menu));
                return;
            }

            if (_sort.Contains(p)) { _sortIndex = (_sortIndex + 1) % Sorts.Length; _offset = 0; }
            else if (_prev.Root.activeSelf && _prev.Contains(p)) { _offset = Mathf.Max(0, _offset - Rows); }
            else if (_next.Root.activeSelf && _next.Contains(p) && _offset + Rows < _rows.Count) { _offset += Rows; }
            Refresh();
        }
    }
}
