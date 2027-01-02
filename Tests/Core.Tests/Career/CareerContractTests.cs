using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Football.Core.Career;
using Football.Core.Domain;
using Football.Core.Management;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>El contrato del DT (D-339): qué exige cada club, cuánto dura, el despido por no cumplir, la renovación y cómo el rendimiento cambia quién llama.</summary>
    public class CareerContractTests
    {
        private static CareerSession Reload(CareerSession s)
        {
            s.SyncData();
            using var file = new MemoryStream();
            CareerFile.Write(file, s.Data);
            file.Position = 0;
            return new CareerSession(CareerFile.Read(file), s.Config);
        }

        private static void Day(CareerSession s)
        {
            if (s.PendingUserFixture != null)
            {
                s.SimulateUserMatch();
            }

            if (s.PendingEvent != null)
            {
                s.Events.AutoResolve();
            }

            s.AdvanceDay();
        }

        private static void Until(CareerSession s, Func<CareerSession, bool> done, bool calm = true)
        {
            for (int i = 0; i < 800 && !done(s); i++)
            {
                if (calm)
                {
                    s.Data.Manager.Popularity = 70f; // que lo único que pueda costar el puesto sea la exigencia
                }

                Day(s);
            }

            Assert.That(done(s), Is.True, "nunca pasó");
        }

        private static ClubDemand Top(int place) => new ClubDemand { Category = ObjectiveCategory.NationalSuccess, Place = place };

        private static int Count(CareerSession s, string key) => s.Inbox.Chronological.Count(n => n.Key == key);

        [Test]
        public void SimulatingDays_StopsWhenTheClubProposesToRenew()
        {
            for (int seed = 1; seed <= 6; seed++) // con varias fechas de partidos: la propuesta también puede llegar un día de partido
            {
                CareerSession s = CareerSessionTests.NewCareer(seed, true);
                s.SignProposal();
                var stop = SimulationStop.Reached;
                for (int i = 0; i < 80 && s.Proposal == null && stop != SimulationStop.Contract; i++)
                {
                    stop = s.Simulate(SimulationGoal.UntilDate, 1, s.Data.Today.AddDays(10), true).Stop;
                }

                Assert.That(stop, Is.EqualTo(SimulationStop.Contract), "semilla " + seed);
                Assert.That(s.Proposal, Is.Not.Null);
                Assert.That(s.Simulate(SimulationGoal.UntilDate, 1, s.Data.Today.AddDays(1), true).Stop, Is.Not.EqualTo(SimulationStop.Contract), "frena una sola vez por propuesta");
            }
        }

        [Test]
        public void EachKindOfClub_HasItsOwnDemand_InEachDivision()
        {
            var c = new BoardConfig();
            BoardObjective Required(ClubTier t, int division)
            {
                List<BoardObjective> list = BoardExpectations.Generate(t, 20, c, division);
                Assert.That(list.Count, Is.EqualTo(5));
                Assert.That(list.Count(o => o.Required), Is.EqualTo(1));
                Assert.That(list[0].Required && list[0].Priority == ObjectivePriority.Critical, Is.True, "la excluyente va primera");
                Assert.That(list.Select(o => o.Category).Distinct().Count(), Is.EqualTo(5));
                return list[0];
            }

            BoardObjective big = Required(ClubTier.Big, 1), mid = Required(ClubTier.Mid, 1);
            Assert.That(big.Category, Is.EqualTo(ObjectiveCategory.NationalSuccess));
            Assert.That(mid.Category, Is.EqualTo(ObjectiveCategory.NationalSuccess));
            Assert.That(big.Target, Is.LessThan(mid.Target), "al grande se le pide más");
            Assert.That(Required(ClubTier.Development, 1).Category, Is.EqualTo(ObjectiveCategory.Survival));
            Assert.That(Required(ClubTier.Big, 2).Category, Is.EqualTo(ObjectiveCategory.Promotion), "un grande en la segunda tiene que subir");
            Assert.That(Required(ClubTier.Mid, 2).Target, Is.LessThan(Required(ClubTier.Development, 2).Target));
        }

        [Test]
        public void ANewCareer_StartsWithAProposal_AndSigningItKeepsItsTerms()
        {
            CareerSession s = CareerSessionTests.NewCareer(701);
            JobOffer p = s.Proposal;
            Assert.That(p, Is.Not.Null);
            Assert.That(p.Reason, Is.EqualTo(JobOfferReason.Opening));
            Assert.That(p.Demand.Same(s.BaseDemand(s.Data.UserClubId)), Is.True);
            Assert.That(p.End.Day, Is.GreaterThanOrEqualTo(30));
            Assert.That(p.End.Month, Is.EqualTo(6).Or.EqualTo(12));
            Assert.That(s.MonthsUntil(p.End), Is.GreaterThanOrEqualTo(11), "por lo menos una temporada");
            Assert.That(s.SignProposal(), Is.True);
            Assert.That(s.Proposal, Is.Null);
            Assert.That(s.MyContract.End, Is.EqualTo(p.End));
            Assert.That(s.DemandNow.Same(p.Demand), Is.True);
            Assert.That(s.SignProposal(), Is.False, "ya no hay nada para firmar");
            Assert.That(s.Objectives()[0].Required, Is.True);
        }

        [Test]
        public void EachThingCanBeAsked_ButOnlyOnce()
        {
            foreach (ContractAsk ask in Enum.GetValues(typeof(ContractAsk)))
            {
                CareerSession s = CareerSessionTests.NewCareer(702);
                s.Config.Career.Jobs.Market.AskChance = s.Config.Career.Jobs.Market.AskChanceMax = 1f;
                s.Config.Career.Jobs.Market.AskChancePerReputation = 0f;
                JobOffer p = s.Proposal;
                p.Demand = Top(5);
                long wage = p.WeeklyWage;
                DateTime end = p.End;
                Assert.That(s.AskForMore(p.ClubId, ask), Is.True);
                Assert.That(p.WeeklyWage > wage, Is.EqualTo(ask == ContractAsk.Pay));
                Assert.That(p.End > end, Is.EqualTo(ask == ContractAsk.Time));
                Assert.That(p.Demand.Place > 5, Is.EqualTo(ask == ContractAsk.Demand));
                Assert.That(s.AskForMore(p.ClubId, ask), Is.False, "una sola vez");
                s.SignProposal();
                Assert.That(s.DemandNow.Place, Is.EqualTo(p.Demand.Place));
            }
        }

        [Test]
        public void NotMeetingTheDemand_CostsTheJob_EvenIfTheBoardIsHappy()
        {
            CareerSession s = CareerSessionTests.NewCareer(703);
            s.SignProposal();
            s.MyContract.End = new DateTime(s.Data.Season + 2, 12, 31);
            int season = s.Data.Season;
            // Nadie termina «entre los 0 primeros»: se pide el primer puesto y, si justo sale campeón, un título lo salvaría.
            Until(s, x =>
            {
                x.MyContract.SeasonDemand = Top(1);
                x.MyContract.DemandSeason = season;
                return x.Data.Season > season || x.Data.Manager.Sacked;
            });
            Assert.That(s.Data.Manager.Sacked, Is.True);
            Assert.That(Count(s, "news.dt_failed_0"), Is.EqualTo(1));
            Assert.That(Count(s, "news.manager_sacked"), Is.Zero, "el motivo se dice una sola vez");
            Assert.That(s.SackedOver().Same(Top(1)), Is.True, "la pantalla puede decir por qué");
            Assert.That(s.PerformanceLevel, Is.EqualTo(PerformanceLevel.Below), "al que echan no le fue «cerca de lo pedido»");
        }

        [Test]
        public void MeetingTheDemand_KeepsTheJob()
        {
            CareerSession s = CareerSessionTests.NewCareer(703);
            s.SignProposal();
            s.MyContract.End = new DateTime(s.Data.Season + 2, 12, 31);
            s.MyContract.Demand = Top(s.Data.Clubs.Count(c => c.Division == s.UserDivision));
            int season = s.Data.Season;
            Until(s, x => x.Data.Season > season);
            Assert.That(s.Data.Manager.Sacked, Is.False);
        }

        [Test]
        public void ATermThatEndsInJune_IsReviewedInJune()
        {
            foreach (bool met in new[] { true, false })
            {
                CareerSession s = CareerSessionTests.NewCareer(704);
                s.SignProposal();
                s.MyContract.End = new DateTime(s.Data.Season, 6, 30);
                s.MyContract.Demand = Top(met ? s.Data.Clubs.Count(c => c.Division == s.UserDivision) : 1);
                Until(s, x => x.Data.Today >= new DateTime(x.Data.Season, 6, 30).AddDays(1) || x.Data.Manager.Sacked);
                Assert.That(s.Data.Manager.Sacked, Is.EqualTo(!met));
                Assert.That(Count(s, "news.dt_not_renewed_0"), Is.EqualTo(met ? 0 : 1));
                Assert.That(s.Proposal != null, Is.EqualTo(met), "si cumple, propone renovar");
            }
        }

        [Test]
        public void TheRenewal_IsTheManagersChoice()
        {
            CareerSession s = CareerSessionTests.NewCareer(705);
            s.SignProposal();
            DateTime end = new DateTime(s.Data.Season, 12, 31);
            s.MyContract.End = end;
            s.MyContract.Demand = Top(s.Data.Clubs.Count(c => c.Division == s.UserDivision));
            Until(s, x => x.Proposal != null);
            Assert.That(s.Proposal.Reason, Is.EqualTo(JobOfferReason.Renewal));
            Assert.That((end - s.Data.Today).TotalDays, Is.InRange(0, 61), "avisa con dos meses");
            Assert.That(s.Proposal.End, Is.GreaterThan(end));
            Assert.That(s.Matters().Any(m => m.Kind == MatterKind.Contract), Is.True);

            CareerSession signs = Reload(s), leaves = Reload(s), forgets = Reload(s);
            DateTime until = s.Proposal.End;
            Assert.That(signs.SignProposal(), Is.True);
            Assert.That(signs.MyContract.End, Is.EqualTo(until));

            float reputation = leaves.Data.Manager.Reputation;
            Assert.That(leaves.DeclineRenewal(), Is.True);
            Assert.That(leaves.HasClub, Is.True, "cumple hasta el último día");
            Until(leaves, x => !x.HasClub || x.Data.Today > end.AddDays(3));
            Assert.That(leaves.HasClub, Is.False);
            Assert.That(Count(leaves, "news.dt_contract_over"), Is.EqualTo(1));
            Assert.That(leaves.Data.Manager.Reputation, Is.GreaterThanOrEqualTo(reputation - 0.01f), "irse al final no cuesta cartel");

            Until(forgets, x => x.Data.Today > end.AddDays(20));
            Assert.That(forgets.HasClub, Is.True, "el que no contesta sigue");
            Assert.That(forgets.MyContract.End, Is.GreaterThan(end));
        }

        [Test]
        public void DoingBetter_BringsBiggerClubs_AndDoingWorseOnlySmallerOnes()
        {
            CareerSession s = CareerSessionTests.NewCareer(706);
            s.SignProposal();
            Until(s, x => x.LeaguePlace(x.Data.UserClubId) > 0 && x.Data.Today.Month >= 5);
            s.Config.Career.Jobs.Market.PerformancePlaceWeight = 1f;
            int place = s.LeaguePlace(s.Data.UserClubId);
            s.MyContract.SeasonDemand = Top(place + 10);
            s.MyContract.DemandSeason = s.Data.Season;
            float good = s.Performance;
            Assert.That(s.PerformanceLevel, Is.EqualTo(PerformanceLevel.Above));
            s.MyContract.SeasonDemand = Top(place);
            Assert.That(s.PerformanceLevel, Is.EqualTo(PerformanceLevel.Expected));
            s.MyContract.SeasonDemand = Top(place - 10);
            Assert.That(s.PerformanceLevel, Is.EqualTo(PerformanceLevel.Below));
            Assert.That(s.Performance, Is.LessThan(good));

            CoachMarketConfig mc = s.Config.Career.Jobs.Market;
            mc.EmployedChance = 1f;
            mc.SettledDays = 0;
            float own = s.Data.Finances[s.Data.UserClubId].Reputation;
            var reasons = new HashSet<JobOfferReason>();
            for (int i = 0; i < 60; i++)
            {
                Day(s);
                s.MyContract.SeasonDemand = Top(1);
                s.Data.Manager.Popularity = 45f;
                s.Data.Manager.Reputation = own;
                foreach (JobOffer o in s.JobOffers.ToList())
                {
                    reasons.Add(o.Reason);
                    Assert.That(s.Data.Finances[o.ClubId].Reputation, Is.LessThan(own), "nadie más grande llama a quien no cumple");
                    s.DeclineJob(o.ClubId);
                }
            }

            Assert.That(reasons, Is.SubsetOf(new[] { JobOfferReason.FreshStart }));
        }

        [Test]
        public void ContractsSavedBeforeTheDemands_StillLoad()
        {
            CareerSession s = CareerSessionTests.NewCareer(707);
            Until(s, x => x.Data.Today.Month >= 6);
            s.SyncData();
            s.Data.Ops.Blobs["dtcontract"] = "350000|" + (s.Data.Season + 1) + "|" + s.Data.Today.AddDays(-90).Ticks + "|1000";
            s.Data.Ops.Blobs["dtlast"] = "0|0";
            s.Data.Ops.Blobs.Remove("dtproposal");
            var old = new CareerSession(s.Data, s.Config);
            Assert.That(old.MyContract.WeeklyWage, Is.EqualTo(350000));
            Assert.That(old.MyContract.End, Is.EqualTo(new DateTime(s.Data.Season + 1, 12, 31)));
            Assert.That(old.MyContract.Demand.Same(old.BaseDemand(old.Data.UserClubId)), Is.True);
            Assert.That(old.Objectives()[0].Required, Is.True);
            int place = old.LeaguePlace(old.Data.UserClubId);
            if (old.DemandNow.Category == ObjectiveCategory.NationalSuccess && place > 0)
            {
                Assert.That(old.DemandNow.Place, Is.GreaterThanOrEqualTo(old.MyContract.Demand.Place), "a mitad de año no se le cambia la vara para peor");
            }
        }

        [Test]
        public void TheContract_IsSavedWithTheCareer()
        {
            CareerSession s = CareerSessionTests.NewCareer(708);
            s.AskForMore(s.Data.UserClubId, ContractAsk.Time);
            CareerSession again = Reload(s);
            Assert.That(again.Proposal.End, Is.EqualTo(s.Proposal.End));
            Assert.That(again.Proposal.Asked, Is.True);
            s.SignProposal();
            s.MyContract.SeasonDemand = Top(9);
            s.MyContract.Leaving = true;
            again = Reload(s);
            Assert.That(again.Proposal, Is.Null);
            Assert.That(again.MyContract.End, Is.EqualTo(s.MyContract.End));
            Assert.That(again.MyContract.Demand.Same(s.MyContract.Demand), Is.True);
            Assert.That(again.DemandNow.Place, Is.EqualTo(9));
            Assert.That(again.MyContract.Leaving, Is.True);
        }

        [Test]
        public void ATournament_HasNoContractToSign()
        {
            CareerSession s = CareerSession.NewGame(CareerSessionTests.Argentina(), "Boca Juniors", 2027, 5, new CareerConfigs(), tournamentOnly: true);
            Assert.That(s.Proposal, Is.Null);
            Assert.That(s.Matters().Any(m => m.Kind == MatterKind.Contract), Is.False);
        }
    }
}
