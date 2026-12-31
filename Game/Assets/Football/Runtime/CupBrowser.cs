using System.Collections.Generic;
using System.Linq;
using Football.Core.Career;
using Football.Core.Competitions;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>Resultados de todas las llaves de la temporada, aunque no participe el club del usuario.</summary>
    internal sealed class CupBrowser
    {
        private const int Rows = 12;
        private readonly GameObject _root;
        private readonly UiButton _close, _prev, _next;
        private readonly UiButton[] _tabs = new UiButton[3];
        private readonly Text _title, _number;
        private readonly TextGrid _games;
        private readonly List<Page> _pages = new List<Page>();
        private int _page;

        private sealed class Page
        {
            internal string Name;
            internal bool Fixtures;
            internal readonly List<string[]> Lines = new List<string[]>();
        }

        internal CupBrowser(Transform parent)
        {
            _root = UiKit.Panel(parent, "Copas", UiKit.Reference * 0.5f, UiKit.Reference, UiTheme.Card).gameObject;
            Transform t = _root.transform;
            string[] tabs = { Locale.Get("cups.local"), CareerSession.ContinentalName(ContinentalKind.Libertadores), CareerSession.ContinentalName(ContinentalKind.Sudamericana) };
            for (int i = 0; i < tabs.Length; i++)
                _tabs[i] = UiKit.Button(t, "Copa" + i, new Vector2(305 + i * 500, 922), new Vector2(482, 84), tabs[i], 32, UiTheme.Button);
            _close = UiKit.Button(t, "Cerrar", new Vector2(1730, 922), new Vector2(288, 84), Locale.Get("career.back"), 30, UiTheme.AccentDark);
            _prev = UiKit.Button(t, "Anterior", new Vector2(152, 806), new Vector2(176, 82), "<", 40, UiTheme.Button);
            _next = UiKit.Button(t, "Siguiente", new Vector2(1768, 806), new Vector2(176, 82), ">", 40, UiTheme.Button);
            _title = UiKit.Label(t, "Ronda", new Vector2(960, 808), new Vector2(1400, 72), "", 36, UiTheme.Gold);
            _number = UiKit.Label(t, "Pagina", new Vector2(960, 105), new Vector2(1750, 54), "", 26, UiTheme.AccentStrong);
            _games = new TextGrid(t, "Cruces", new Vector2(86, 719), 49, new[] { 212f, 635f, 1065f, 1510f }, new[] { 226f, 590f, 224f, 620f }, Rows + 1, 29);
        }

        internal bool Visible => _root.activeSelf;
        internal void Hide() => _root.SetActive(false);

        internal void Open(CareerSession session, int mode = 0)
        {
            _root.SetActive(true);
            _pages.Clear();
            for (int i = 0; i < _tabs.Length; i++) _tabs[i].Background.color = i == mode ? UiTheme.Selected : UiTheme.Button;
            var data = session.Data;
            _page = 0;
            if (mode == 0)
            {
                int rounds = session.CupRounds(data.Season);
                for (int round = 1; round <= rounds; round++)
                {
                    var ties = session.CupFixtures(data.Season, round);
                    _page = _pages.Count;
                    for (int i = 0; i < ties.Count; i++)
                    {
                        if (i % Rows == 0) _pages.Add(new Page { Name = CareerText.CupStage(ties.Count, round), Fixtures = true });
                        var f = ties[i];
                        _pages.Last().Lines.Add(new[] { CareerText.ShortDate(f.Date), data.Club(f.HomeClubId).Name,
                            f.IsPlayed ? CareerText.Score(f) : "vs", data.Club(f.AwayClubId).Name });
                    }
                }
            }
            else
            {
                var kind = mode == 1 ? ContinentalKind.Libertadores : ContinentalKind.Sudamericana;
                ContinentalCup cup = session.ContinentalCups.FirstOrDefault(c => c.Kind == kind);
                if (cup != null) AddCup(cup, data.UserClubId);
            }
            _page = Mathf.Clamp(_page, 0, Mathf.Max(0, _pages.Count - 1));
            Draw();
        }

        private void AddCup(ContinentalCup cup, int club)
        {
            for (int g = 0; g < cup.Groups.Count; g++)
            {
                var page = new Page { Name = string.Format(Locale.Get("cups.group"), (char)('A' + g)) };
                if (cup.Groups[g].Contains(cup.TeamOfClub(club))) _page = _pages.Count;
                page.Lines.Add(new[] { "#", Locale.Get("career.col.club"), Locale.Get("career.col.points"), Locale.Get("cups.record") });
                int rank = 0;
                foreach (Standing row in cup.GroupTable(g))
                    page.Lines.Add(new[] { (++rank).ToString(), cup.Teams[row.ClubId].Name, row.Points.ToString(),
                        row.Played + "    " + row.Won + "    " + row.Drawn + "    " + row.Lost + "    " + row.GoalDifference });
                _pages.Add(page);
                var games = cup.Matches.Where(m => m.Stage == ContinentalStage.Group && m.Tie == g).OrderBy(m => m.Date);
                AddGames(cup, games, page.Name + " · " + Locale.Get("cups.games"));
            }
            foreach (var stage in cup.Matches.Where(m => m.Stage != ContinentalStage.Group).GroupBy(m => m.Stage))
            {
                _page = _pages.Count;
                foreach (var leg in stage.GroupBy(m => m.Leg).OrderBy(l => l.Key))
                {
                    string name = CareerText.CupStage(leg.Count(), leg.Key);
                    if (stage.Key != ContinentalStage.Final) name += " · " + Locale.Get(leg.Key == 1 ? "cups.first" : "cups.second");
                    if (leg.Any(m => m.Played)) _page = _pages.Count;
                    AddGames(cup, leg.OrderBy(m => m.Tie), name);
                }
            }
            if (cup.Finished && _pages.Count > 0) _pages.Last().Name += "  ·  " + Locale.Get("cups.champion") + " " + cup.Teams[cup.Champion].Name;
        }

        private void AddGames(ContinentalCup cup, IEnumerable<ContinentalMatch> games, string title)
        {
            var page = new Page { Name = title, Fixtures = true };
            foreach (var m in games)
            {
                if (page.Lines.Count == Rows) { _pages.Add(page); page = new Page { Name = title, Fixtures = true }; }
                string result = m.Played ? m.HomeGoals + " - " + m.AwayGoals : "vs";
                if (m.Played && m.HomePenalties + m.AwayPenalties > 0) result += " (" + m.HomePenalties + "-" + m.AwayPenalties + ")";
                page.Lines.Add(new[] { CareerText.ShortDate(m.Date), cup.Teams[m.Home].Name, result, cup.Teams[m.Away].Name });
            }
            if (page.Lines.Count > 0) _pages.Add(page);
        }

        private void Draw()
        {
            _games.Clear();
            _prev.SetUsable(_page > 0);
            _next.SetUsable(_page + 1 < _pages.Count);
            _title.text = _pages.Count == 0 ? Locale.Get("cup.none") : _pages[_page].Name;
            _number.text = _pages.Count == 0 ? "" : CareerText.Format("career.page", _page + 1, _pages.Count);
            if (_pages.Count == 0) return;
            Page page = _pages[_page];
            int first = page.Fixtures ? 1 : 0;
            if (page.Fixtures)
                _games.SetRow(0, Locale.Get("cups.date"), Locale.Get("cups.home"), Locale.Get("cups.result"), Locale.Get("cups.away"));
            var lines = page.Lines;
            for (int i = 0; i < lines.Count; i++)
            {
                _games.SetRow(i + first, lines[i]);
                _games.SetColor(i + first, 2, UiTheme.Gold);
            }
        }

        internal void Tap(Vector2 p, CareerSession session)
        {
            if (_close.Contains(p)) { Hide(); return; }
            for (int i = 0; i < _tabs.Length; i++)
                if (_tabs[i].Contains(p)) { Open(session, i); return; }
            if (_prev.Contains(p)) _page--;
            else if (_next.Contains(p)) _page++;
            Draw();
        }
    }
}
