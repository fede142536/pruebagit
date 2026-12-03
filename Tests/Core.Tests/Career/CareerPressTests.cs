using System;
using System.Linq;
using Football.Core.Career;
using Football.Core.Domain;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Prensa y rumores en el buzón.</summary>
    public class CareerPressTests
    {
        private static void Results(CareerSession s, params (int mine, int theirs)[] results)
        {
            s.Data.Fixtures.Clear();
            int other = s.Data.Clubs.First(c => c.Id != s.Data.UserClubId).Id;
            int id = 1;
            DateTime day = new DateTime(s.Data.Season, 2, 1);
            foreach (var r in results)
            {
                s.Data.Fixtures.Add(new Fixture { Id = id++, HomeClubId = s.Data.UserClubId, AwayClubId = other, Date = day = day.AddDays(5), HomeGoals = r.mine, AwayGoals = r.theirs, CompetitionId = 1 });
            }
        }

        [Test]
        public void AWinningStreak_IsPraised_OnceUntilTheCooldownPasses()
        {
            CareerSession s = CareerSessionTests.NewCareer(171);
            Results(s, (2, 0), (1, 0), (3, 1), (2, 1));
            float pop = s.Data.Manager.Popularity = 50f;
            s.TestPressWeek();
            Assert.That(s.Inbox.Items.Count(n => n.Key == "news.press_streak_win"), Is.EqualTo(1));
            Assert.That(s.Data.Manager.Popularity, Is.GreaterThan(pop));
            s.Data.Today = s.Data.Today.AddDays(7);
            s.TestPressWeek();
            Assert.That(s.Inbox.Items.Count(n => n.Key == "news.press_streak_win"), Is.EqualTo(1), "no se repite la semana siguiente");
            s.Data.Today = s.Data.Today.AddDays(7 * s.Config.Career.Press.CooldownWeeks);
            s.TestPressWeek();
            Assert.That(s.Inbox.Items.Count(n => n.Key == "news.press_streak_win"), Is.EqualTo(2), "pasado el enfriamiento, sí");
        }

        [Test]
        public void ALosingStreak_IsCriticised_AndCostsPopularity()
        {
            CareerSession s = CareerSessionTests.NewCareer(172);
            Results(s, (0, 1), (0, 2), (1, 3));
            float pop = s.Data.Manager.Popularity = 50f;
            s.TestPressWeek();
            Assert.That(s.Inbox.Items.Any(n => n.Key == "news.press_streak_loss"), Is.True);
            Assert.That(s.Data.Manager.Popularity, Is.LessThan(pop));
        }

        [Test]
        public void AnUnhappyStar_TalksToThePress()
        {
            CareerSession s = CareerSessionTests.NewCareer(173);
            Player star = s.Squad(s.Data.UserClubId).OrderByDescending(p => PlayerRatings.Overall(p.Attributes, p.Position)).First();
            s.Data.Conditions[star.Id].Morale = 5f;
            s.TestPressWeek();
            Assert.That(s.Inbox.Items.Any(n => n.Key == "news.press_leak" && n.Args[0].Contains(star.LastName)), Is.True);
            Assert.That(s.Data.Conditions[star.Id].Morale, Is.LessThan(5f + 0.01f));
        }

        [Test]
        public void NeverMoreThanTheWeeklyLimit_AndRumorsEventuallyAppear()
        {
            CareerSession s = CareerSessionTests.NewCareer(174);
            int rumors = 0;
            for (int w = 0; w < 60; w++)
            {
                int before = s.Inbox.Items.Count;
                s.Data.Today = s.Data.Today.AddDays(7);
                s.TestPressWeek();
                Assert.That(s.Inbox.Items.Count - before, Is.LessThanOrEqualTo(s.Config.Career.Press.MaxPerWeek));
            }

            rumors = s.Inbox.Items.Count(n => n.Key == "news.press_rumor_in");
            Assert.That(rumors, Is.GreaterThan(2), "con 35 % por semana salen rumores en 60 semanas");
        }

        [Test]
        public void ARumourLinksTheShortlistedTarget()
        {
            CareerSession s = CareerSessionTests.NewCareer(175);
            s.Config.Career.Press.RumorChance = 1f;
            Player target = s.Data.Players.Values.First(p => p.ClubId.HasValue && p.ClubId != s.Data.UserClubId);
            s.AddToShortlist(target.Id, 1);
            for (int w = 0; w < 4 && !s.Inbox.Items.Any(n => n.Key == "news.press_link"); w++)
            {
                s.Data.Today = s.Data.Today.AddDays(7);
                s.TestPressWeek();
            }

            Assert.That(s.Inbox.Items.Any(n => n.Key == "news.press_link"), Is.True);
        }
    }
}
