using System;
using System.IO;
using System.Linq;
using Football.Core.Career;
using Football.Core.Data;
using Football.Core.Domain;
using Football.Core.Persistence;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    public sealed class CareerManagementOptionsTests
    {
        private static TeamDatabase Teams()
        {
            TeamDatabase database = CareerSessionTests.Argentina();
            database.Teams = WorldLeaguesCareerTests.AllTeams().GroupBy(t => t.Name).Select(g => g.First()).ToArray();
            return database;
        }

        [Test]
        public void UnemployedStart_CanAcceptAndManageAnOfferInTheSelectedCountry()
        {
            var career = CareerSession.NewGame(Teams(), null, 2027, 7, CareerSessionTests.Patient(),
                manager: new ManagerProfile { Reputation = 50 }, country: "España");
            Assert.That(career.HasClub, Is.False);
            Assert.That(career.JobOffers, Is.Not.Empty);
            Assert.That(career.JobOffers.All(o => career.Data.Club(o.ClubId).Country == "España"), Is.True);
            Assert.That(career.AcceptJob(career.JobOffers[0].ClubId), Is.True);
            Assert.That(career.UserLineup().Starters.Count, Is.EqualTo(11));
        }

        [Test]
        public void SigningAnInternationalOffer_KeepsTheManagerAndArchivesThePreviousLeague()
        {
            TeamDatabase database = Teams();
            CareerConfigs config = CareerSessionTests.Patient();
            config.Career.Jobs.Market.AppliedChance = 1f;
            var career = CareerSession.NewGame(database, null, 2027, 9, config,
                manager: new ManagerProfile { FirstName = "Federico", Reputation = 100 }, initialOffers: false);
            var club = career.JobInterestClubs().First(c => c.Id < 0 && c.Country == "España");
            Assert.That(career.ExpressJobInterest(club.Id), Is.True);
            for (int i = 0; i < 25 && career.OfferOf(club.Id) == null; i++) career.AdvanceDay();
            Assert.That(career.OfferOf(club.Id), Is.Not.Null);
            CareerSession moved = career.MoveToInternationalJob(database, club.Id);
            Assert.That(moved, Is.Not.Null);
            Assert.That(moved.Data.Today, Is.EqualTo(career.Data.Today));
            Assert.That(moved.Data.Club(moved.Data.UserClubId).Name, Is.EqualTo(club.Name));
            Assert.That(moved.Data.Manager.FirstName, Is.EqualTo("Federico"));
            Assert.That(moved.Data.Ops.Blobs.ContainsKey("dtleague:" + career.CareerCountry), Is.True);
            moved.SyncData();
            using var file = new MemoryStream();
            CareerFile.Write(file, moved.Data);
            file.Position = 0;
            var restored = new CareerSession(CareerFile.Read(file), config);
            restored.SetMarketTeams(database.Teams);
            Assert.That(restored.CareerCountry, Is.EqualTo(club.Country));
            Assert.That(restored.UserLineup().Starters.Count, Is.EqualTo(11));
        }

        [Test]
        public void Lineups_KeepIndependentSelectionsInTheSameSave()
        {
            CareerSession career = CareerSession.NewGame(CareerSessionTests.Argentina(), "Boca Juniors", 2027, 5, CareerSessionTests.Patient());
            UserPlan plan = career.BasePlan;
            var original = career.LineupOf(plan);
            int[] first = original.Starters.Select(p => p.Id).ToArray();
            int[] bench = original.Bench.Select(p => p.Id).ToArray();
            int[] second = first.ToArray();
            (second[1], second[2]) = (second[2], second[1]);

            career.SaveLineupSlot(0, plan, first, bench);
            career.SaveLineupSlot(1, plan, second, bench.Reverse().ToArray());
            Assert.That(career.ApplyLineupSlot(0, plan), Is.True);
            Assert.That(career.LineupOf(plan).Starters.Select(p => p.Id), Is.EqualTo(first));
            Assert.That(career.ApplyLineupSlot(1, plan), Is.True);
            Assert.That(career.LineupOf(plan).Starters.Select(p => p.Id), Is.EqualTo(second));
            Assert.That(career.LineupOf(plan).Bench.Select(p => p.Id), Is.EqualTo(bench.Reverse()));
        }

        [Test]
        public void MarketFilters_IntersectNationalityAndAvailability()
        {
            CareerSession career = CareerSession.NewGame(Teams(), "Boca Juniors", 2027, 7, CareerSessionTests.Patient());
            foreach (bool sale in new[] { true, false })
            {
                var results = career.Search(new MarketQuery { Nationality = "ARG", TransferableOnly = sale, LoanableOnly = !sale });
                Assert.That(results, Is.Not.Empty);
                Assert.That(results.All(p => p.Nationality == "ARG" && p.ClubId != career.Data.UserClubId && p.ClubId.HasValue), Is.True);
                Assert.That(results.All(p => sale ? career.MarketListingOf(p).ForSale : career.MarketListingOf(p).ForLoan), Is.True);
            }
        }
    }
}
