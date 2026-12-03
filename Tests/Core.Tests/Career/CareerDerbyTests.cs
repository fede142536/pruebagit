using System;
using System.Linq;
using Football.Core.Career;
using Football.Core.Domain;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Rivalidades y clásicos en la carrera.</summary>
    public class CareerDerbyTests
    {
        private static (CareerSession s, Fixture f, int rival) Setup(int seed, RivalryLevel level)
        {
            CareerSession s = CareerSessionTests.NewCareer(seed);
            int rival = s.Data.Clubs.First(c => c.Id != s.Data.UserClubId).Id;
            s.Data.Rivalries.Clear();
            if (level != RivalryLevel.None)
            {
                s.Data.Rivalries.Add(new ClubRivalry { ClubA = s.Data.UserClubId, ClubB = rival, Level = level, Name = "El Súper" });
            }

            var f = new Fixture { Id = 99999, HomeClubId = s.Data.UserClubId, AwayClubId = rival, Date = s.Data.Today.AddDays(3), CompetitionId = 1 };
            return (s, f, rival);
        }

        private static MatchReport Report(CareerSession s, int mine, int theirs)
        {
            var r = new MatchReport();
            r.Teams[0].Goals = mine;
            r.Teams[1].Goals = theirs;
            foreach (Player p in s.Squad(s.Data.UserClubId).Take(11))
            {
                r.Teams[0].Players.Add(new PlayerReport { PlayerId = p.Id, Minutes = 90f });
            }

            return r;
        }

        [Test]
        public void ADerbyWin_RaisesMoraleAndPopularity_AndIsAnnounced()
        {
            var (s, f, rival) = Setup(151, RivalryLevel.Classic);
            Player p = s.Squad(s.Data.UserClubId).First();
            s.Data.Conditions[p.Id].Morale = 50f;
            float pop = s.Data.Manager.Popularity = 50f;
            s.TestAfterRivalMatch(f, Report(s, 2, 0), 0);
            Assert.That(s.Data.Conditions[p.Id].Morale, Is.EqualTo(50f + s.Config.Career.Derbies.MoraleWin[2]).Within(1e-4f));
            Assert.That(s.Data.Manager.Popularity, Is.GreaterThan(pop));
            Assert.That(s.Inbox.Items.Any(n => n.Key == "news.derby_won"), Is.True);
        }

        [Test]
        public void ADerbyLoss_HurtsMoreThanTheSameLossInAnOrdinaryMatch()
        {
            var (s, f, rival) = Setup(152, RivalryLevel.Derby);
            Player p = s.Squad(s.Data.UserClubId).First();
            s.Data.Conditions[p.Id].Morale = 50f;
            s.TestAfterRivalMatch(f, Report(s, 0, 1), 0);
            Assert.That(s.Data.Conditions[p.Id].Morale, Is.LessThan(50f));
            Assert.That(s.Inbox.Items.Any(n => n.Key == "news.derby_lost"), Is.True);

            var (s2, f2, _) = Setup(152, RivalryLevel.None);
            Player q = s2.Squad(s2.Data.UserClubId).First();
            s2.Data.Conditions[q.Id].Morale = 50f;
            s2.TestAfterRivalMatch(f2, Report(s2, 0, 1), 0);
            Assert.That(s2.Data.Conditions[q.Id].Morale, Is.EqualTo(50f), "un partido común no mueve el ánimo por este camino");
            Assert.That(s2.Inbox.Items.Any(n => n.Key.StartsWith("news.derby")), Is.False);
        }

        [Test]
        public void TheHeadToHeadIsKeptForEveryOpponent()
        {
            var (s, f, rival) = Setup(153, RivalryLevel.None);
            s.TestAfterRivalMatch(f, Report(s, 3, 1), 0);
            s.TestAfterRivalMatch(f, Report(s, 1, 1), 0);
            s.TestAfterRivalMatch(f, Report(s, 0, 2), 0);
            HeadToHead h = s.HeadToHeadWith(rival);
            Assert.That((h.Won, h.Drawn, h.Lost, h.GoalsFor, h.GoalsAgainst), Is.EqualTo((1, 1, 1, 4, 4)));
            Assert.That(s.HeadToHeadWith(rival + 1000).Played, Is.EqualTo(0));
        }

        [Test]
        public void TheWeekBeforeTheClassic_TheInboxWarnsOnlyOnce()
        {
            var (s, f, rival) = Setup(154, RivalryLevel.Classic);
            s.Data.Fixtures.RemoveAll(x => !x.IsPlayed);
            s.Data.Fixtures.Add(f);
            s.TestDerbyWeekNotice();
            s.TestDerbyWeekNotice();
            Assert.That(s.Inbox.Items.Count(n => n.Key == "news.derby_week"), Is.EqualTo(1));
            Assert.That(s.AssistantAdvice().Any(t => t.Key == "assistant.derby"), Is.True);
        }

        [Test]
        public void UserRivalriesListsTheHottestFirst()
        {
            var (s, _, rival) = Setup(155, RivalryLevel.Rivalry);
            int other = s.Data.Clubs.First(c => c.Id != s.Data.UserClubId && c.Id != rival).Id;
            s.Data.Rivalries.Add(new ClubRivalry { ClubA = s.Data.UserClubId, ClubB = other, Level = RivalryLevel.Classic, Name = "Clásico" });
            var list = s.UserRivalries();
            Assert.That(list[0].OpponentId, Is.EqualTo(other));
            Assert.That(list.Count, Is.EqualTo(2));
        }
    }
}
