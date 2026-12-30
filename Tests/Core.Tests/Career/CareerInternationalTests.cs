using System;
using System.Linq;
using Football.Core.Career;
using Football.Core.Domain;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Fechas FIFA: convocatorias, bajas y regreso.</summary>
    public class CareerInternationalTests
    {
        [Test]
        public void OnTheFirstDayOfAWindow_TheBestLocalPlayersOfEachClubAreCalledUp()
        {
            CareerSession s = CareerSessionTests.NewCareer(91);
            s.Data.Today = new DateTime(2027, 3, 20);
            Assert.That(s.IsWindowStart, Is.True);
            s.TestInternationalDay();
            int max = s.Config.Career.International.MaxPerClub;
            int called = 0;
            foreach (Club club in s.Data.Clubs)
            {
                var list = s.CalledUp(club.Id);
                Assert.That(list.Count, Is.LessThanOrEqualTo(max), club.Name);
                called += list.Count;
                foreach (Player p in list)
                {
                    Assert.That(p.Nationality == "ARG" || s.Config.Career.International.OtherNations.Contains(p.Nationality), Is.True, p.Nationality);
                    Assert.That(s.Data.Conditions[p.Id].Available, Is.False, "convocado: no juega con su club");
                }
            }

            Assert.That(called, Is.GreaterThan(10));
            s.TestInternationalDay();
            Assert.That(s.Data.Clubs.Sum(c => s.CalledUp(c.Id).Count), Is.EqualTo(called), "no se convoca dos veces en la misma fecha");
        }

        [Test]
        public void TheSquads_AreTheBestOfTheLeagueWhoActuallyPlay_NotTheSubstitutes()
        {
            CareerSession s = CareerSessionTests.NewCareer(95);
            InternationalConfig ic = s.Config.Career.International;
            s.Data.Manager.Popularity = 100f;
            while (s.Data.Today < new DateTime(2027, 3, 19))
            {
                DayOutcome o = s.AdvanceDay();
                if (o == DayOutcome.UserMatchToday) { s.SimulateUserMatch(); }
                else if (o == DayOutcome.EventPending) { s.Events.Resolve(0); }
            }

            s.Data.Today = new DateTime(2027, 3, 20);
            int Matches(int club) => s.Data.Fixtures.Count(f => f.IsPlayed && (f.HomeClubId == club || f.AwayClubId == club));
            float Share(Player p) => s.Data.Conditions[p.Id].SeasonMinutes / (90f * Matches(p.ClubId.Value));
            float Level(Player p) => PlayerRatings.Overall(p.Attributes, p.Position);
            s.TestInternationalDay();
            Player[] called = s.Data.Clubs.SelectMany(c => s.CalledUp(c.Id)).ToArray();
            Player[] local = called.Where(p => p.Nationality == "ARG").ToArray();
            Assert.That(local.Length, Is.EqualTo(ic.SquadByLine.Sum()), "una lista de verdad, no tres por club");
            for (int line = 0; line < ic.SquadByLine.Length; line++)
            {
                Assert.That(local.Count(p => (int)PlayerRatings.LineOf(p.Position) == line), Is.EqualTo(ic.SquadByLine[line]), "línea " + line);
            }

            Assert.That(called.All(p => Share(p) >= ic.RegularShare), Is.True, "todos juegan en su club");
            float league = s.Data.Players.Values.Where(p => p.ClubId > 0 && p.Nationality == "ARG" && Matches(p.ClubId.Value) > 0 && Share(p) >= ic.RegularShare).Average(Level);
            Assert.That(local.Average(Level), Is.GreaterThan(league + 3f), "y son mejores que el titular promedio");
            Assert.That(called.GroupBy(p => p.ClubId).Max(g => g.Count()), Is.LessThanOrEqualTo(ic.MaxPerClub));
            TestContext.WriteLine(string.Join("\n", called.Select(p => p.Nationality + " " + p.Position + " " + p.LastName + " " + Level(p).ToString("0") + " " + Share(p).ToString("0.00") + " " + s.Data.Club(p.ClubId.Value).Name)));
        }

        [Test]
        public void AfterTheWindow_PlayersComeBackTired_AndSometimesInjured()
        {
            CareerSession s = CareerSessionTests.NewCareer(92);
            s.Config.Career.International.ReturnInjuryChance = 1f;
            s.Data.Today = new DateTime(2027, 3, 20);
            s.TestInternationalDay();
            var mine = s.CalledUp(s.Data.UserClubId);
            Assert.That(mine, Is.Not.Empty);
            foreach (Player p in mine)
            {
                s.Data.Conditions[p.Id].Fitness = 1f;
            }

            for (int i = 1; i <= s.Config.Career.International.WindowDays; i++)
            {
                s.Data.Today = new DateTime(2027, 3, 20).AddDays(i);
                s.TestInternationalDay();
            }

            foreach (Player p in mine)
            {
                PlayerCondition c = s.Data.Conditions[p.Id];
                Assert.That(c.AwayDays, Is.EqualTo(0));
                Assert.That(c.Fitness, Is.LessThanOrEqualTo(s.Config.Career.International.ReturnFitness + 1e-5f));
                Assert.That(c.InjuryDays, Is.GreaterThan(0), "con probabilidad 1 vuelven lesionados");
            }

            Assert.That(s.Inbox.Items.Any(n => n.Key == "news.callup"), Is.True);
            Assert.That(s.Inbox.Items.Any(n => n.Key == "news.callup_injury"), Is.True);
        }

        [Test]
        public void TheCallupsSurviveSavingAndLoading()
        {
            CareerSession s = CareerSessionTests.NewCareer(93);
            s.Data.Today = new DateTime(2027, 6, 3);
            s.TestInternationalDay();
            var away = s.Data.Conditions.Values.Where(c => c.AwayDays > 0).ToDictionary(c => c.PlayerId, c => c.AwayDays);
            Assert.That(away, Is.Not.Empty);
            s.TestSavePending();
            foreach (PlayerCondition c in s.Data.Conditions.Values)
            {
                c.AwayDays = 0;
            }

            s.TestLoadPending();
            var restored = s.Data.Conditions.Values.Where(c => c.AwayDays > 0).ToDictionary(c => c.PlayerId, c => c.AwayDays);
            Assert.That(restored, Is.EquivalentTo(away));
        }

        [Test]
        public void ACalledUpPlayer_IsLeftOutOfTheMatchSquad()
        {
            CareerSession s = CareerSessionTests.NewCareer(94);
            s.Data.Today = new DateTime(2027, 3, 20);
            s.TestInternationalDay();
            var away = s.CalledUp(s.Data.UserClubId);
            Assert.That(away, Is.Not.Empty);
            var lineup = s.UserLineup();
            foreach (Player p in away)
            {
                Assert.That(lineup.Starters.Concat(lineup.Bench).Select(x => x.Id), Does.Not.Contain(p.Id));
            }
        }
    }
}
