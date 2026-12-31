using System;
using System.Linq;
using Football.Core.Career;
using Football.Core.Common;
using Football.Core.Competitions;
using Football.Core.Domain;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Copas continentales: sorteo, fixture, fases, guardado y su lugar en la temporada.</summary>
    public class ContinentalCupTests
    {
        private static ContinentalCup NewCup(ulong seed = 1, ContinentalKind kind = ContinentalKind.Libertadores)
        {
            ContinentalConfig cfg = new ContinentalConfig();
            var teams = cfg.Clubs.Where(c => c.Cup == (int)kind).Take(26)
                .Select(c => new ContinentalTeam { Name = c.Name, Country = c.Country, Strength = c.Strength }).ToList();
            for (int i = 0; i < 6; i++)
            {
                teams.Add(new ContinentalTeam { Name = "Argentino " + i, Country = "Argentina", Strength = 62f + i, ClubId = i + 1 });
            }

            return new ContinentalCup(kind, 2027, teams, new DateTime(2027, 1, 25), cfg.Rules, new SeededRandom(seed));
        }

        private static void PlayAll(ContinentalCup cup, ulong seed)
        {
            var rng = new SeededRandom(seed);
            int guard = 0;
            while (!cup.Finished && guard++ < 50)
            {
                foreach (ContinentalMatch m in cup.Matches.Where(m => !m.Played).ToList())
                {
                    cup.Simulate(m, rng);
                }

                cup.Advance();
            }
        }

        [Test]
        public void TheDefaultData_HasTwentySixForeignClubsPerCup()
        {
            ContinentalConfig cfg = new ContinentalConfig();
            Assert.That(cfg.Clubs.Count(c => c.Cup == 0), Is.EqualTo(26));
            Assert.That(cfg.Clubs.Count(c => c.Cup == 1), Is.EqualTo(26));
            Assert.That(cfg.Clubs.Select(c => c.Name).Distinct().Count(), Is.EqualTo(52), "ningún club repetido");
        }

        [Test]
        public void TheDraw_MakesEightGroupsOfFour_WithOneTeamPerPotAndNoSharedCountry()
        {
            for (ulong seed = 1; seed <= 40; seed++)
            {
                ContinentalCup cup = NewCup(seed);
                Assert.That(cup.Groups, Has.Count.EqualTo(8));
                Assert.That(cup.Groups.SelectMany(g => g).Distinct().Count(), Is.EqualTo(32), "todos sorteados, ninguno repetido");
                int[] pot = Enumerable.Range(0, 32).OrderByDescending(i => cup.Teams[i].Strength).ThenBy(i => i).ToArray();
                foreach (var group in cup.Groups)
                {
                    Assert.That(group, Has.Count.EqualTo(4));
                    Assert.That(group.Select(t => cup.Teams[t].Country).Distinct().Count(), Is.EqualTo(4), "sin dos clubes del mismo país en un grupo");
                    Assert.That(group.Select(t => Array.IndexOf(pot, t) / 8).Distinct().Count(), Is.EqualTo(4), "uno de cada bombo");
                }
            }
        }

        [Test]
        public void TheGroupStage_HasSixMatchdays_EveryPairPlaysHomeAndAway()
        {
            ContinentalCup cup = NewCup(3);
            var groupMatches = cup.Matches.Where(m => m.Stage == ContinentalStage.Group).ToList();
            Assert.That(groupMatches, Has.Count.EqualTo(96));
            for (int team = 0; team < 32; team++)
            {
                var mine = groupMatches.Where(m => m.Home == team || m.Away == team).ToList();
                Assert.That(mine, Has.Count.EqualTo(6));
                Assert.That(mine.Count(m => m.Home == team), Is.EqualTo(3));
                Assert.That(mine.Select(m => m.Leg).Distinct().Count(), Is.EqualTo(6), "una por fecha");
            }

            Assert.That(groupMatches.GroupBy(m => m.Date).Count(), Is.EqualTo(6), "seis fechas");
            Assert.That(groupMatches.All(m => m.Date.DayOfWeek == DayOfWeek.Wednesday), Is.True);
        }

        [Test]
        public void ACupPlayedToTheEnd_HasAChampion_AndTheRightNumberOfMatches()
        {
            for (ulong seed = 1; seed <= 30; seed++)
            {
                ContinentalCup cup = NewCup(seed, seed % 2 == 0 ? ContinentalKind.Libertadores : ContinentalKind.Sudamericana);
                PlayAll(cup, seed + 100);
                Assert.That(cup.Finished, Is.True);
                Assert.That(cup.Champion, Is.InRange(0, 31));
                Assert.That(cup.Matches, Has.Count.EqualTo(96 + 16 + 8 + 4 + 1));
                Assert.That(cup.Matches.Count(m => m.Stage == ContinentalStage.Final), Is.EqualTo(1));
                ContinentalMatch final = cup.Matches.Last();
                Assert.That(cup.Winner(final), Is.EqualTo(cup.Champion));
                Assert.That(final.Date, Is.EqualTo(new DateTime(2027, 1, 25).AddDays(cup.Matches.Count > 0 ? new ContinentalRules().FinalDay : 0)));
                // Cada eliminatoria tiene un ganador y los de la ronda siguiente salen de ellos.
                foreach (ContinentalStage stage in new[] { ContinentalStage.RoundOf16, ContinentalStage.Quarter, ContinentalStage.Semi })
                {
                    var returns = cup.Matches.Where(m => m.Stage == stage && m.Leg == 2).ToList();
                    Assert.That(returns, Has.Count.EqualTo(stage == ContinentalStage.RoundOf16 ? 8 : stage == ContinentalStage.Quarter ? 4 : 2));
                    foreach (ContinentalMatch m in returns)
                    {
                        int winner = cup.Winner(m);
                        Assert.That(winner == m.Home || winner == m.Away, Is.True);
                    }
                }

                // Un empate global se define por penales: nunca queda igualado.
                foreach (ContinentalMatch m in cup.Matches.Where(m => m.Stage != ContinentalStage.Group && m.Played && (m.Stage == ContinentalStage.Final || m.Leg == 2)))
                {
                    ContinentalMatch first = m.Stage == ContinentalStage.Final ? null : cup.Matches.Find(x => x.Stage == m.Stage && x.Tie == m.Tie && x.Leg == 1);
                    int home = m.HomeGoals + (first != null ? first.AwayGoals : 0), away = m.AwayGoals + (first != null ? first.HomeGoals : 0);
                    if (home == away)
                    {
                        Assert.That(m.HomePenalties, Is.Not.EqualTo(m.AwayPenalties));
                    }
                }
            }
        }

        [Test]
        public void TheStrongerTeams_WinMoreOften()
        {
            int strongWins = 0, total = 0;
            for (ulong seed = 1; seed <= 60; seed++)
            {
                ContinentalCup cup = NewCup(seed);
                PlayAll(cup, seed + 7);
                int[] byStrength = Enumerable.Range(0, 32).OrderByDescending(i => cup.Teams[i].Strength).ToArray();
                strongWins += Array.IndexOf(byStrength, cup.Champion) < 8 ? 1 : 0;
                total++;
            }

            Assert.That(strongWins / (double)total, Is.GreaterThan(0.4), "el campeón sale de los 8 más fuertes con más frecuencia que el azar (25 %)");
        }

        [Test]
        public void ACupMidwayCanBeSavedAndRestored()
        {
            ContinentalCup cup = NewCup(5);
            var rng = new SeededRandom(9);
            foreach (ContinentalMatch m in cup.Matches.Take(30))
            {
                cup.Simulate(m, rng);
            }

            ContinentalCup back = ContinentalCup.Decode(cup.Encode(), new ContinentalRules());
            Assert.That(back, Is.Not.Null);
            Assert.That(back.Encode(), Is.EqualTo(cup.Encode()));
            Assert.That(ContinentalCup.Decode("basura", new ContinentalRules()), Is.Null);
        }

        private static CareerSession NewCareer() =>
            CareerSession.NewGame(CareerSessionTests.Argentina(), "Rosario Central", 2027, 9, CareerSessionTests.Patient(), false, null, 30);

        [Test]
        public void ANewCareer_HasBothCups_WithThirtyTwoTeams_AndTheArgentineQualifiersInside()
        {
            CareerSession s = NewCareer();
            Assert.That(s.ContinentalCups, Has.Count.EqualTo(2));
            foreach (ContinentalCup cup in s.ContinentalCups)
            {
                Assert.That(cup.Teams, Has.Count.EqualTo(32));
                ContinentalSlots slots = s.Continental(2027);
                var inCup = cup.Teams.Where(t => t.ClubId >= 0).Select(t => t.ClubId).OrderBy(i => i).ToList();
                Assert.That(inCup, Is.EqualTo((cup.Kind == ContinentalKind.Libertadores ? slots.Libertadores : slots.Sudamericana).OrderBy(i => i).ToList()));
            }
        }

        [Test]
        public void ASeason_PlaysBothCupsToTheEnd_AnnouncesTheChampions_AndStartsNewOnesNextYear()
        {
            CareerSession s = NewCareer();
            int guard = 0;
            DayOutcome outcome;
            do
            {
                s.Data.Manager.Popularity = 100f;
                outcome = s.AdvanceToNextMatch();
                if (outcome == DayOutcome.UserMatchToday)
                {
                    s.SimulateUserMatch();
                }
            }
            while (outcome != DayOutcome.SeasonFinished && guard++ < 900);

            Assert.That(outcome, Is.EqualTo(DayOutcome.SeasonFinished));
            string[] keys = s.Inbox.Items.Select(n => n.Key).ToArray();
            Assert.That(keys.Count(k => k == "news.cont_champion" || k == "news.user_cont_champion"), Is.EqualTo(2), "un campeón por copa");
            Assert.That(s.Data.Season, Is.EqualTo(2028));
            Assert.That(s.ContinentalCups, Has.Count.EqualTo(2));
            Assert.That(s.ContinentalCups.All(c => c.Season == 2028 && !c.Finished), Is.True, "copas nuevas con los clasificados del año");
        }

        [Test]
        public void SecondSeasonCalendar_ListsBothCupsForQualifiersEvenAfterReload()
        {
            CareerSession s = NewCareer();
            for (int i = 0; i < 900 && s.Data.Season == 2027; i++)
            {
                s.Data.Manager.Popularity = 100f;
                if (s.AdvanceToNextMatch() == DayOutcome.UserMatchToday) s.SimulateUserMatch();
            }

            Assert.That(s.Data.Season, Is.EqualTo(2028));
            s.SyncData();
            using var buffer = new System.IO.MemoryStream();
            CareerFile.Write(buffer, s.Data);
            buffer.Position = 0;
            s = new CareerSession(CareerFile.Read(buffer), CareerSessionTests.Patient());
            int originalCount = s.Data.Fixtures.Count;
            foreach (var cup in s.ContinentalCups)
            {
                // Mirar el mismo sorteo desde un club argentino de cada copa.
                s.Data.UserClubId = cup.Teams.First(t => t.ClubId > 0).ClubId;
                var all = s.CalendarFixtures(2028);
                var games = all.Where(s.IsContinental).ToList();
                Assert.That(all.Select(f => f.Date), Is.Ordered);
                Assert.That(games, Has.Count.EqualTo(6));
                Assert.That(games.Select(f => f.Id), Is.Unique);
                Assert.That(games.All(f => !f.IsPlayed), Is.True);
                Assert.That(games.Select(f => f.Date), Is.EqualTo(s.UserCupMatches(cup).Select(m => m.Date)));
                foreach (Fixture game in games)
                {
                    Assert.That(s.ContinentalTitle(game), Is.EqualTo(CareerSession.ContinentalName(cup.Kind) + "|group|" + game.Round));
                    Assert.That(s.Data.Club(game.HomeClubId).Name, Is.Not.Empty);
                    Assert.That(s.Data.Club(game.AwayClubId).Name, Is.Not.Empty);
                }
                Assert.That(s.CalendarFixtures(2027).Any(s.IsContinental), Is.False);
            }

            s.Data.UserClubId = s.Data.Clubs.First(c => s.Continental(2028).CupOf(c.Id) == 0).Id;
            Assert.That(s.CalendarFixtures(2028).Any(s.IsContinental), Is.False);
            Assert.That(s.Data.Fixtures.Count, Is.EqualTo(originalCount));
        }

        [Test]
        public void TheCups_SurviveASaveAndALoad()
        {
            CareerSession s = NewCareer();
            for (int i = 0; i < 105; i++)
            {
                if (s.AdvanceDay() == DayOutcome.UserMatchToday)
                {
                    s.SimulateUserMatch();
                }
            }

            Assert.That(s.ContinentalCups.SelectMany(c => c.Matches).Any(m => m.Played), Is.True, "ya se jugaron fechas de grupos");
            s.SyncData();
            var buffer = new System.IO.MemoryStream();
            CareerFile.Write(buffer, s.Data);
            buffer.Position = 0;
            var resumed = new CareerSession(CareerFile.Read(buffer), CareerSessionTests.Patient());
            Assert.That(resumed.ContinentalCups.Select(c => c.Encode()).ToList(), Is.EqualTo(s.ContinentalCups.Select(c => c.Encode()).ToList()));
        }

        private static CareerSession CareerInTheLibertadores()
        {
            CareerSession probe = NewCareer();
            int club = probe.Continental(2027).Libertadores.First(id => id != probe.Data.UserClubId);
            string name = probe.Data.Club(club).Name;
            return CareerSession.NewGame(CareerSessionTests.Argentina(), name, 2027, 9, CareerSessionTests.Patient(), false, null, 30);
        }

        [Test]
        public void TheUsersContinentalMatch_IsPendingOnItsDay_AndCanBePlayedWithAForeignOpponent()
        {
            CareerSession s = CareerInTheLibertadores();
            ContinentalCup cup = s.ContinentalCups.First(c => c.Kind == ContinentalKind.Libertadores);
            Assert.That(cup.TeamOfClub(s.Data.UserClubId), Is.GreaterThanOrEqualTo(0));
            int guard = 0;
            DayOutcome outcome;
            do
            {
                outcome = s.AdvanceToNextMatch();
                if (outcome == DayOutcome.UserMatchToday && !s.PendingIsContinental)
                {
                    s.SimulateUserMatch();
                    outcome = DayOutcome.Continue;
                }
            }
            while (outcome != DayOutcome.UserMatchToday && guard++ < 200);

            Assert.That(s.PendingIsContinental, Is.True, "llegó la primera fecha de la Libertadores");
            Fixture f = s.PendingUserFixture;
            Assert.That(f.Id, Is.LessThan(0));
            Assert.That(s.IsContinental(f), Is.True);
            Assert.That(f.HomeClubId < 0 || f.AwayClubId < 0, Is.True, "el rival es extranjero y tiene un club virtual con nombre");
            int foreignId = f.HomeClubId < 0 ? f.HomeClubId : f.AwayClubId;
            Assert.That(s.Data.Club(foreignId).Name, Is.Not.Empty);
            s.PrepareUserMatch(out var home, out var away);
            Assert.That(home.Players.Length, Is.EqualTo(11));
            Assert.That(away.Players.Length, Is.EqualTo(11));
            var foreignSide = f.HomeClubId < 0 ? home : away;
            Assert.That(foreignSide.Players.All(p => p.Id < 0), Is.True, "identificadores negativos: no chocan con jugadores reales");
            Assert.That(foreignSide.Bench, Is.Not.Null.And.Not.Empty);

            long cash = s.Data.Finances[s.Data.UserClubId].Cash;
            Football.Core.Domain.MatchReport report = s.SimulateUserMatch();
            Assert.That(report, Is.Not.Null);
            Assert.That(s.PendingUserFixture, Is.Null);
            ContinentalMatch played = cup.Matches.First(m => m.Played && (m.Home == cup.TeamOfClub(s.Data.UserClubId) || m.Away == cup.TeamOfClub(s.Data.UserClubId)));
            Fixture row = s.CalendarFixtures(s.Data.Season).Single(x => x.Id == f.Id);
            Assert.That(row.HomeGoals, Is.EqualTo(report.HomeGoals));
            Assert.That(row.AwayGoals, Is.EqualTo(report.AwayGoals));
            Assert.That(s.ContinentalTitle(row), Does.Contain("Libertadores"));
            Assert.That(played.HomeGoals, Is.EqualTo(report.HomeGoals));
            Assert.That(played.AwayGoals, Is.EqualTo(report.AwayGoals));
            Assert.That(s.Data.Finances[s.Data.UserClubId].Cash, Is.GreaterThan(cash), "premio por empezar la fase de grupos");
            Assert.That(s.Inbox.Items.Any(n => n.Key == "news.cont.group"), Is.True);
        }

        [Test]
        public void ASeasonWithTheUserInTheCup_ClosesBothCups_WithNoPendingMatchLeft()
        {
            CareerSession s = CareerInTheLibertadores();
            int guard = 0, continentalMatches = 0;
            DayOutcome outcome;
            do
            {
                s.Data.Manager.Popularity = 100f;
                outcome = s.AdvanceToNextMatch();
                if (outcome == DayOutcome.UserMatchToday)
                {
                    continentalMatches += s.PendingIsContinental ? 1 : 0;
                    s.SimulateUserMatch();
                }
            }
            while (outcome != DayOutcome.SeasonFinished && guard++ < 1500);

            Assert.That(outcome, Is.EqualTo(DayOutcome.SeasonFinished));
            Assert.That(continentalMatches, Is.GreaterThanOrEqualTo(6), "al menos los seis partidos de grupos son del usuario");
            Assert.That(s.Inbox.Items.Count(n => n.Key == "news.cont_champion" || n.Key == "news.user_cont_champion"), Is.EqualTo(2));
        }

        [Test]
        public void ASeriesDecidedOnAggregate_NeedsExtraTimeOnlyWhenTheAggregateIsLevel()
        {
            ContinentalCup cup = NewCup(2);
            PlayGroupsOnly(cup);
            cup.Advance();
            ContinentalMatch first = cup.Matches.First(m => m.Stage == ContinentalStage.RoundOf16 && m.Leg == 1 && m.Tie == 0);
            ContinentalMatch second = cup.Matches.First(m => m.Stage == ContinentalStage.RoundOf16 && m.Leg == 2 && m.Tie == 0);
            cup.Record(first, 2, 0); // la ida la gana el local 2 a 0: el local de la vuelta (visitante de la ida) arranca abajo por 2
            Assert.That(cup.HomeLead(second), Is.EqualTo(-2));
            Assert.That(ContinentalCup.IsDecider(first), Is.False);
            Assert.That(ContinentalCup.IsDecider(second), Is.True);
            Assert.That(cup.TieStillOpen(second, 2, 0), Is.True, "gana 2 a 0 de local y el global queda 2 a 2");
            Assert.That(cup.TieStillOpen(second, 1, 0), Is.False);
            Assert.That(cup.TieStillOpen(second, 0, 0), Is.False);
        }

        private static void PlayGroupsOnly(ContinentalCup cup)
        {
            var rng = new SeededRandom(3);
            foreach (ContinentalMatch m in cup.Matches.Where(m => !m.Played).ToList())
            {
                cup.Simulate(m, rng);
            }
        }

        [Test]
        public void TheEngine_UsesTheAggregateLead_ToDecideWhetherTheTieIsLevel()
        {
            Football.Core.MatchCore.MatchEngine e = Football.Core.Tests.MatchCore.MatchEngineTests.NewEngine(1);
            e.TestBeginOpenPlay();
            e.TestForceFinished(); // 0 a 0
            Assert.That(e.EndedTied, Is.True);
            e.AggregateLead = 1;
            Assert.That(e.EndedTied, Is.False, "0 a 0 con una ventaja de 1 de la ida: no queda igualado");
            e.AggregateLead = 0;
            Assert.That(e.EndedTied, Is.True);
        }
    }
}
