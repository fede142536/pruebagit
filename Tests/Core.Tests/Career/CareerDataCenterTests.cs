using System;
using System.Linq;
using Football.Core.Career;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Centro de datos: resumen de la temporada del club y de sus jugadores.</summary>
    public class CareerDataCenterTests
    {
        private static CareerSession WithResults(int seed, params (int mine, int theirs, bool home)[] results)
        {
            CareerSession s = CareerSessionTests.NewCareer(seed);
            s.Data.Fixtures.Clear();
            int other = s.Data.Clubs.First(c => c.Id != s.Data.UserClubId).Id;
            int id = 1;
            DateTime day = new DateTime(s.Data.Season, 3, 1);
            foreach (var r in results)
            {
                s.Data.Fixtures.Add(new Fixture
                {
                    Id = id++, HomeClubId = r.home ? s.Data.UserClubId : other, AwayClubId = r.home ? other : s.Data.UserClubId, Date = day = day.AddDays(7),
                    HomeGoals = r.home ? r.mine : r.theirs, AwayGoals = r.home ? r.theirs : r.mine, CompetitionId = 1
                });
            }

            return s;
        }

        [Test]
        public void TheSummaryAddsUpTheSeason()
        {
            CareerSession s = WithResults(141, (3, 0, true), (1, 1, false), (0, 2, true), (2, 1, false), (4, 0, true));
            TeamSeasonSummary t = s.SeasonSummary();
            Assert.That((t.Played, t.Won, t.Drawn, t.Lost), Is.EqualTo((5, 3, 1, 1)));
            Assert.That((t.GoalsFor, t.GoalsAgainst, t.GoalDifference), Is.EqualTo((10, 4, 6)));
            Assert.That(t.Points, Is.EqualTo(10));
            Assert.That(t.PointsPerGame, Is.EqualTo(2f).Within(1e-5f));
            Assert.That((t.CleanSheets, t.FailedToScore), Is.EqualTo((2, 1)));
            Assert.That((t.HomePoints, t.AwayPoints, t.HomePlayed, t.AwayPlayed), Is.EqualTo((6, 4, 3, 2)));
            Assert.That(t.BestWin, Is.EqualTo("4-0"));
            Assert.That(t.WorstLoss, Is.EqualTo("0-2"));
            Assert.That(t.Form, Is.EqualTo("GEPGG"));
            Assert.That((t.WinStreak, t.UnbeatenStreak), Is.EqualTo((2, 2)));
        }

        [Test]
        public void WithNoMatches_EverythingIsZero()
        {
            TeamSeasonSummary t = WithResults(142).SeasonSummary();
            Assert.That(t.Played, Is.EqualTo(0));
            Assert.That(t.PointsPerGame, Is.EqualTo(0f));
            Assert.That(t.Form, Is.Empty);
        }

        [Test]
        public void PlayerRows_AreSortedByTheChosenColumn()
        {
            CareerSession s = CareerSessionTests.NewCareer(143);
            var squad = s.Squad(s.Data.UserClubId).Take(3).ToList();
            s.Data.SeasonStats[squad[0].Id] = new CardStats { Matches = 10, Goals = 2, Assists = 9, RatingSum = 60f, Rated = 10 };
            s.Data.SeasonStats[squad[1].Id] = new CardStats { Matches = 5, Goals = 7, Assists = 1, RatingSum = 40f, Rated = 5 };
            s.Data.SeasonStats[squad[2].Id] = new CardStats { Matches = 0, Goals = 0, Assists = 0 };
            Assert.That(s.SquadSeasonStats(DataSort.Goals).Select(r => r.PlayerId), Is.EqualTo(new[] { squad[1].Id, squad[0].Id }));
            Assert.That(s.SquadSeasonStats(DataSort.Assists)[0].PlayerId, Is.EqualTo(squad[0].Id));
            Assert.That(s.SquadSeasonStats(DataSort.Rating)[0].PlayerId, Is.EqualTo(squad[1].Id), "8,0 de media contra 6,0");
            Assert.That(s.SquadSeasonStats(DataSort.Matches)[0].PlayerId, Is.EqualTo(squad[0].Id));
        }
    }
}
