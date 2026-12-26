using System.Collections.Generic;
using System.Linq;
using Football.Core.Career;
using Football.Core.Competitions;
using Football.Core.Domain;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Saber en el pitazo final si el resultado da un título, con las mismas reglas que después usa la partida.</summary>
    public class CareerTitlesTests
    {
        private static MatchReport Result(CareerSession s, int mine, int rival)
        {
            bool home = s.PendingUserFixture.HomeClubId == s.Data.UserClubId;
            var r = new MatchReport();
            r.Teams[home ? 0 : 1].Goals = mine;
            r.Teams[home ? 1 : 0].Goals = rival;
            r.Teams[0].Stats = new TeamStats();
            r.Teams[1].Stats = new TeamStats();
            return r;
        }

        private sealed class Celebration
        {
            public string Title;
            public int CompetitionId, Left;
        }

        /// <summary>Juega una temporada ganando siempre y anota cada título que se festejaría en la cancha.</summary>
        private static List<Celebration> WinEverything(CareerSession s)
        {
            var titles = new List<Celebration>();
            DayOutcome outcome;
            int guard = 0;
            do
            {
                s.Data.Manager.Popularity = 100f;
                outcome = s.AdvanceToNextMatch();
                if (outcome == DayOutcome.UserMatchToday)
                {
                    Fixture f = s.PendingUserFixture;
                    string title = s.TitleWith(3, 0);
                    if (title != null)
                    {
                        titles.Add(new Celebration { Title = title, CompetitionId = f.CompetitionId, Left = s.Data.Fixtures.Count(x => x.CompetitionId == f.CompetitionId && !x.IsPlayed) - 1 });
                    }

                    s.CompleteUserMatch(Result(s, 3, 0));
                }
            }
            while (outcome != DayOutcome.SeasonFinished && guard++ < 800);
            Assert.That(outcome, Is.EqualTo(DayOutcome.SeasonFinished));
            return titles;
        }

        [Test]
        public void WinningEveryMatch_CelebratesEachTitleOnce_AndTheyAreTheOnesTheHistoryRecords()
        {
            CareerSession s = CareerSession.NewGame(CareerSessionTests.Argentina(), "Boca Juniors", 2027, 9, new CareerConfigs(), false, null, 30);
            List<Celebration> titles = WinEverything(s);
            Assert.That(titles.Select(t => t.Title), Is.Unique, "cada título se festeja una sola vez");
            Assert.That(titles.Select(t => t.Title), Is.SupersetOf(new[] { "Apertura 2027", "Clausura 2027", "Copa Argentina 2027" }));
            string[] won = s.CompetitionHistory().Where(h => h.Season == 2027 && h.UserChampion && h.Kind != TournamentKind.AperturaPlayoff && h.Kind != TournamentKind.ClausuraPlayoff).Select(h => h.Name).ToArray();
            string[] cups = titles.Select(t => t.Title).Where(t => t == "Copa Libertadores" || t == "Copa Sudamericana").ToArray();
            Assert.That(titles.Select(t => t.Title).Except(cups), Is.EquivalentTo(won), "los mismos campeonatos que anota la partida");
            Assert.That(cups, Has.Length.EqualTo(1), "Boca juega una copa continental en 2027 y ganó todos los partidos");
            Assert.That(s.Inbox.Chronological.Count(n => n.Key == "news.user_cont_champion"), Is.EqualTo(1));
        }

        [Test]
        public void ALeagueWithoutPlayoffs_IsCelebratedWhenNobodyCanCatchUp_AndNotAgain()
        {
            CareerSession s = CareerSession.NewGame(CareerSessionTests.Argentina(), "Boca Juniors", 2027, 5, new CareerConfigs(), tournamentOnly: true);
            List<Celebration> titles = WinEverything(s);
            Assert.That(titles, Has.Count.EqualTo(1), "se festeja en el partido en que se asegura, no en cada fecha que sigue");
            Assert.That(titles[0].Left, Is.GreaterThan(0), "ganando siempre se asegura antes de la última fecha");
            Assert.That(s.ChampionId(), Is.EqualTo(s.Data.UserClubId));
        }

        [Test]
        public void AFinal_GivesTheTitleOnlyToTheWinner_AndPenaltiesCount()
        {
            CareerSession s = CareerSession.NewGame(CareerSessionTests.Argentina(), "Boca Juniors", 2027, 9, new CareerConfigs(), false, null, 30);
            bool final = false;
            int guard = 0;
            while (!final && guard++ < 800)
            {
                s.Data.Manager.Popularity = 100f;
                if (s.AdvanceToNextMatch() != DayOutcome.UserMatchToday)
                {
                    continue;
                }

                final = s.TitleWith(1, 0) != null;
                if (!final)
                {
                    Assert.That(s.TitleWith(1, 1, 4, 3), Is.Null, "ganar por penales una ronda anterior no da un título");
                    s.CompleteUserMatch(Result(s, 3, 0));
                }
            }

            Assert.That(final, Is.True);
            Assert.That(s.TitleWith(0, 1), Is.Null);
            Assert.That(s.TitleWith(1, 1), Is.Null, "empate sin tanda: todavía no hay campeón");
            Assert.That(s.TitleWith(1, 1, 3, 4), Is.Null);
            Assert.That(s.TitleWith(1, 1, 4, 3), Is.EqualTo(s.TitleWith(1, 0)));
            Assert.That(s.PendingUserFixture.IsPlayed, Is.False, "preguntar no juega el partido");
        }

        [Test]
        public void ATitleSecuredByOtherResults_IsCelebratedWhenTheNextMatchEnds_EvenLosingIt()
        {
            CareerSession s = CareerSession.NewGame(CareerSessionTests.Argentina(), "Boca Juniors", 2027, 5, new CareerConfigs(), tournamentOnly: true);
            Assert.That(s.TitleWith(5, 0), Is.Null, "sin partido hoy no hay título");
            int me = s.Data.UserClubId;
            string name = s.CurrentTournament().Name;
            List<Fixture> all = s.Data.Fixtures.OrderBy(f => f.Date).ToList();
            List<Fixture> mine = all.Where(f => f.HomeClubId == me || f.AwayClubId == me).ToList();
            Fixture today = mine[mine.Count - 2]; // faltan esta fecha y una más
            foreach (Fixture f in all.Where(f => f.Date < today.Date))
            {
                f.HomeGoals = f.AwayGoals = 0;
            }

            while (s.PendingUserFixture == null)
            {
                Assert.That(s.AdvanceToNextMatch(), Is.EqualTo(DayOutcome.UserMatchToday));
            }

            Assert.That(s.PendingUserFixture.Id, Is.EqualTo(today.Id));
            foreach (Fixture f in all.Where(f => f.IsPlayed))
            {
                f.HomeGoals = f.AwayGoals = 0; // todos empataron todo…
            }

            Assert.That(s.TitleWith(9, 0), Is.Null, "con una fecha por jugar y todos parejos, ganar no alcanza");
            Win(me, mine.Where(f => f.IsPlayed).Take(4)); // …menos Boca, que ganó cuatro: 8 puntos de ventaja sobre el que solo empató
            Assert.That(s.TitleWith(0, 1), Is.Null, "ya estaba asegurado antes de esta fecha: no se festeja dos veces");

            Fixture other = all.First(f => f.IsPlayed && f.Date < today.Date && !mine.Contains(f) && f.HomeClubId != today.HomeClubId && f.HomeClubId != today.AwayClubId);
            Win(other.HomeClubId, new[] { other }); // el segundo quedó a 6 con dos fechas por jugar: dependía de lo que hiciera hoy, y empató
            Assert.That(s.TitleWith(0, 1), Is.EqualTo(name), "perdió, pero ya no lo alcanzan");
        }

        private static void Win(int club, IEnumerable<Fixture> matches)
        {
            foreach (Fixture f in matches)
            {
                f.HomeGoals = f.HomeClubId == club ? 1 : 0;
                f.AwayGoals = 1 - f.HomeGoals;
            }
        }
    }
}
