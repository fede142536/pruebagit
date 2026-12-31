using System.Collections.Generic;
using System.Linq;
using Football.Core.Career;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Historial de las competiciones del club del usuario: Apertura, Copa Argentina y Clausura de cada temporada, con su campeón y cómo terminó el
    /// usuario (campeón, puesto en la tabla, o hasta dónde llegó en la copa). Arriba, la cuenta de títulos.
    /// </summary>
    public sealed class CareerHistoryScreen : CareerPage
    {
        private const int Rows = 13;
        private static readonly float[] Centres = { 420f, 1020f, 1560f };
        private static readonly float[] Widths = { 600f, 520f, 460f };

        private readonly TextGrid _grid;
        private readonly UiButton _pagePrev, _pageNext, _back;
        private readonly Text _titles, _page;
        private int _offset, _count;
        private bool _summary;
        private readonly UiButton _toggle;

        /// <summary>Crea la pantalla (oculta).</summary>
        public CareerHistoryScreen(Transform root, ICareerHost host) : base(root, "Historial", host)
        {
            Transform p = Panel;
            UiTheme.Frame(p, "Fondo", new Vector2(960f, 565f), new Vector2(1840f, 810f));
            UiTheme.Heading(p, "Titulo", new Vector2(475f, 932f), new Vector2(700f, 50f), Locale.Get("history.title"), 34, UiTheme.Accent);
            _titles = UiKit.Label(p, "Titulos", new Vector2(1550f, 932f), new Vector2(500f, 50f), string.Empty, 30, UiTheme.Gold);
            _grid = new TextGrid(p, "Competiciones", new Vector2(100f, 872f), 52f, Centres, Widths, Rows + 1, 26);
            _pagePrev = UiKit.Button(p, "PaginaAnterior", new Vector2(770f, 120f), new Vector2(110f, 56f), "<", 30, UiTheme.Button);
            _pageNext = UiKit.Button(p, "PaginaSiguiente", new Vector2(1150f, 120f), new Vector2(110f, 56f), ">", 30, UiTheme.Button);
            _page = UiKit.Label(p, "Pagina", new Vector2(960f, 120f), new Vector2(240f, 56f), string.Empty, 25, UiTheme.TextDim);
            _toggle = UiKit.Button(p, "Resumen", new Vector2(1580f, 120f), new Vector2(430f, 64f), string.Empty, 26, UiTheme.AccentDark);
            _back = UiKit.Button(p, "Volver", new Vector2(250f, 120f), new Vector2(240f, 64f), Locale.Get("career.back"), 28, UiTheme.AccentDark);
        }

        /// <inheritdoc />
        public override void SetVisible(bool visible)
        {
            if (visible)
            {
                _summary = false;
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

            CareerData d = Data;
            List<CompetitionRecord> history = Session.CompetitionHistory();
            _titles.text = CareerText.Format("history.titles", history.Count(CareerSession.CountsAsTitle));
            _toggle.Label.text = Locale.Get(_summary ? "history.details" : "history.balance");
            _grid.Clear();
            if (_summary)
            {
                var years = history.GroupBy(h => h.Season).ToList();
                _count = years.Count;
                _grid.SetRow(0, Locale.Get("history.year"), Locale.Get("history.record"), Locale.Get("history.goals"));
                for (int k = 0; k < Rows && _offset + k < years.Count; k++)
                {
                    var year = years[_offset + k];
                    var b = Session.SeasonBalance(year.Key);
                    int titles = year.Count(CareerSession.CountsAsTitle);
                    _grid.SetRow(k + 1, CareerText.Format("history.year_titles", year.Key, titles),
                        CareerText.Format("history.wdl", b.wins, b.draws, b.losses),
                        CareerText.Format("history.score", b.scored, b.conceded));
                    _grid.Highlight(k + 1, titles > 0);
                }
            }
            else
            {
                _count = history.Count;
                ShowCompetitions(history, d);
            }

            int pages = Mathf.Max(1, (_count + Rows - 1) / Rows);
            _page.text = pages > 1 ? CareerText.Format("career.page", _offset / Rows + 1, pages) : string.Empty;
            _pagePrev.SetVisible(_offset > 0);
            _pageNext.SetVisible(_offset + Rows < _count);
        }

        private void ShowCompetitions(List<CompetitionRecord> history, CareerData d)
        {
            _grid.SetRow(0, Locale.Get("history.col.competition"), Locale.Get("history.col.champion"), Locale.Get("history.col.result"));
            for (int k = 0; k < Rows && _offset + k < history.Count; k++)
            {
                CompetitionRecord r = history[_offset + k];
                int row = k + 1;
                string champion = r.Finished ? d.Club(r.ChampionClubId).Name : Locale.Get("history.in_progress");
                if (r.Kind == TournamentKind.Promotion && r.Finished)
                {
                    champion = CareerText.Format("history.promotion_winner", champion);
                }
                _grid.SetRow(row, r.Name, champion, ResultText(r));
                _grid.SetColor(row, 0, r.Kind == TournamentKind.Cup ? UiTheme.Gold : UiTheme.Text);
                _grid.SetColor(row, 2, r.UserChampion ? UiTheme.Gold : r.Finished ? UiTheme.Text : UiTheme.TextDim);
                _grid.Highlight(row, r.UserChampion);
            }
        }

        /// <summary>Cómo terminó el usuario una competición, en palabras.</summary>
        public static string ResultText(CompetitionRecord r)
        {
            if (r.Kind == TournamentKind.Promotion && !r.Finished)
            {
                return Locale.Get("history.in_progress");
            }

            if (r.Kind == TournamentKind.Promotion)
            {
                return Locale.Get(r.UserChampion ? "history.promotion_won" : "history.promotion_lost");
            }

            if (r.UserChampion)
            {
                return Locale.Get("history.champion");
            }

            if (r.Kind == TournamentKind.Cup)
            {
                if (r.UserLastCupRound == 0)
                {
                    return Locale.Get("history.not_played");
                }

                if (!r.UserEliminated)
                {
                    return Locale.Get(r.Finished ? "history.not_played" : "history.cup_alive");
                }

                return r.UserLastCupRoundSize == 1 && r.UserLastCupRound > 1
                    ? Locale.Get("history.cup_runner_up")
                    : CareerText.Format("history.cup_out", CareerText.CupStage(r.UserLastCupRoundSize, r.UserLastCupRound));
            }

            return r.UserPosition > 0 ? CareerText.Format("history.position", r.UserPosition) : Locale.Get("history.not_played");
        }

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            if (_back.Contains(p))
            {
                Host.Open(Host.TakeBack(CareerSection.Hub));
                return;
            }

            if (_toggle.Contains(p))
            {
                _summary = !_summary;
                _offset = 0;
            }
            else if (_pagePrev.Root.activeSelf && _pagePrev.Contains(p))
            {
                _offset = Mathf.Max(0, _offset - Rows);
            }
            else if (_pageNext.Root.activeSelf && _pageNext.Contains(p) && _offset + Rows < _count)
            {
                _offset += Rows;
            }

            Refresh();
        }
    }
}
