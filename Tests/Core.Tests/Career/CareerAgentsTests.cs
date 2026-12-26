using System;
using System.Linq;
using Football.Core.Career;
using Football.Core.Domain;
using Football.Core.Management;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Representantes, precontratos y día de cierre de la ventana de pases.</summary>
    public class CareerAgentsTests
    {
        [Test]
        public void EveryPlayerHasAFixedAgent_WithTheConfiguredMix()
        {
            var cfg = new AgentConfig();
            var kinds = Enumerable.Range(1, 2000).Select(i => Agents.KindOf(i, cfg)).ToList();
            Assert.That(kinds, Is.EqualTo(Enumerable.Range(1, 2000).Select(i => Agents.KindOf(i, cfg)).ToList()));
            double greedy = kinds.Count(k => k == AgentKind.Greedy) / 2000.0, loyal = kinds.Count(k => k == AgentKind.Loyal) / 2000.0;
            Assert.That(greedy, Is.EqualTo(0.30).Within(0.05));
            Assert.That(loyal, Is.EqualTo(0.25).Within(0.05));
        }

        [Test]
        public void GreedyAgentsCostMoreThanLoyalOnes()
        {
            var cfg = new AgentConfig();
            Assert.That(Agents.FeeCommission(AgentKind.Greedy, 1_000_000, cfg), Is.GreaterThan(Agents.FeeCommission(AgentKind.Fair, 1_000_000, cfg)));
            Assert.That(Agents.FeeCommission(AgentKind.Fair, 1_000_000, cfg), Is.GreaterThan(Agents.FeeCommission(AgentKind.Loyal, 1_000_000, cfg)));
            Assert.That(Agents.ContractCost(AgentKind.Greedy, 10_000, cfg), Is.GreaterThan(Agents.ContractCost(AgentKind.Fair, 10_000, cfg)));
        }

        [Test]
        public void SigningAFreeAgent_PaysTheAgent_AndFailsWithoutCash()
        {
            CareerSession s = CareerSessionTests.NewCareer(81);
            Player free = s.Data.Players.Values.Where(p => s.IsFreeAgent(p) && !s.WouldBreakForeignQuota(p, s.Data.UserClubId)).OrderByDescending(p => p.Id).First();
            ClubFinances fin = s.Data.Finances[s.Data.UserClubId];
            long cash = fin.Cash;
            long cost = s.AgentCostOnContract(free, s.FreeAgentWage(free));
            fin.Cash = Math.Max(0, cost - 1);
            ContractOutcome broke = s.SignFreeAgent(free.Id, 1);
            Assert.That(broke, Is.EqualTo(ContractOutcome.NoBudget));

            fin.Cash = cash;
            fin.Record(s.Data.Today, FinanceCategory.Gate, 0);
            Assert.That(s.SignFreeAgent(free.Id, 1), Is.EqualTo(ContractOutcome.Accepted));
            Assert.That(fin.Cash, Is.EqualTo(cash - cost));
            Assert.That(s.Inbox.Items.Any(n => n.Key == "news.agent_paid"), Is.True);
        }

        [Test]
        public void ABuyOfferIncludesTheAgentCommissionInTheBudgetCheck()
        {
            CareerSession s = CareerSessionTests.NewCareer(82);
            s.Data.Today = new DateTime(s.Data.Today.Year, 1, 10); // ventana abierta
            Player target = s.Data.Players.Values.First(p => p.ClubId.HasValue && p.ClubId != s.Data.UserClubId && !s.WouldBreakForeignQuota(p, s.Data.UserClubId));
            s.Data.Finances[s.Data.UserClubId].TransferBudget = 1_000_000;
            long fee = 1_000_000 - s.AgentCommissionOnFee(target, 1_000_000) / 2;
            Assert.That(s.CheckOffer(target.Id, fee), Is.EqualTo(OfferBlock.OverBudget), "con la comisión no le alcanza");
            Assert.That(s.CheckOffer(target.Id, 900_000 - s.AgentCommissionOnFee(target, 900_000)), Is.EqualTo(OfferBlock.None));
        }

        [Test]
        public void APreContract_BringsThePlayerFreeAtTheEndOfTheSeason()
        {
            CareerSession s = CareerSessionTests.NewCareer(83);
            s.Config.Career.Agents.PreContractDays = 700;
            Player target = s.Data.Players.Values.Where(p => p.ClubId.HasValue && p.ClubId != s.Data.UserClubId && !s.WouldBreakForeignQuota(p, s.Data.UserClubId))
                .OrderBy(p => p.Id).First();
            target.Contract.ExpiresOn = new DateTime(s.Data.Season, 12, 31);
            s.Data.Finances[s.Data.UserClubId].Cash = 5_000_000_000;
            s.Data.Finances[s.Data.UserClubId].WeeklyWageBudget = 5_000_000_000;
            Assert.That(s.PreContractTargets().Any(p => p.Id == target.Id), Is.True);
            Assert.That(s.PreContractTargets().Select(s.VisibleRating), Is.Ordered.Descending, "ordenados por la media que se ve");
            Assert.That(s.SignPreContract(target.Id), Is.EqualTo(PreContractResult.Done));
            Assert.That(s.SignPreContract(target.Id), Is.EqualTo(PreContractResult.AlreadySigned));
            Assert.That(s.PreContracts.Count, Is.EqualTo(1));

            int guard = 0;
            DayOutcome outcome;
            do
            {
                s.Data.Manager.Popularity = 80; // que la directiva no lo despida antes de fin de año: aquí interesa el precontrato
                outcome = s.AdvanceToNextMatch();
                if (outcome == DayOutcome.UserMatchToday)
                {
                    s.SimulateUserMatch();
                }
            }
            while (outcome != DayOutcome.SeasonFinished && guard++ < 300);

            Assert.That(target.ClubId, Is.EqualTo(s.Data.UserClubId), "llegó libre al club del usuario");
            Assert.That(s.PreContracts, Is.Empty);
            Assert.That(s.Inbox.Items.Any(n => n.Key == "news.precontract_joined"), Is.True);
        }

        [Test]
        public void APlayerWhoAnnouncedHisRetirement_DoesNotSignAPreContract()
        {
            CareerSession s = CareerSessionTests.NewCareer(83);
            s.Config.Career.Agents.PreContractDays = 700;
            Player target = s.Data.Players.Values.Where(p => p.ClubId.HasValue && p.ClubId != s.Data.UserClubId && !s.WouldBreakForeignQuota(p, s.Data.UserClubId))
                .OrderBy(p => p.Id).First();
            target.Contract.ExpiresOn = new DateTime(s.Data.Season, 12, 31);
            s.Data.Finances[s.Data.UserClubId].Cash = 5_000_000_000;
            s.Data.Finances[s.Data.UserClubId].WeeklyWageBudget = 5_000_000_000;
            s.Data.Conditions[target.Id].RetiringAtEnd = true;
            long cash = s.Data.Finances[s.Data.UserClubId].Cash;
            Assert.That(s.SignPreContract(target.Id), Is.EqualTo(PreContractResult.NotAvailable));
            Assert.That(s.Data.Finances[s.Data.UserClubId].Cash, Is.EqualTo(cash), "no se paga comisión");
        }

        [Test]
        public void PreContracts_AreLimited_AndOnlyForPlayersWhoseContractIsAboutToEnd()
        {
            CareerSession s = CareerSessionTests.NewCareer(84);
            s.Config.Career.Agents.PreContractDays = 100;
            Player far = s.Data.Players.Values.First(p => p.ClubId.HasValue && p.ClubId != s.Data.UserClubId);
            far.Contract.ExpiresOn = s.Data.Today.AddDays(900);
            Assert.That(s.SignPreContract(far.Id), Is.EqualTo(PreContractResult.NotExpiring));
            Assert.That(s.SignPreContract(-3), Is.EqualTo(PreContractResult.NotAvailable));
        }

        [Test]
        public void TheLastDaysOfAWindowAreDeadlineDays()
        {
            CareerSession s = CareerSessionTests.NewCareer(85);
            s.Data.Today = new DateTime(2027, 2, 10);
            Assert.That(s.IsDeadlineDay, Is.False);
            s.Data.Today = new DateTime(2027, 2, 27);
            Assert.That(s.IsDeadlineDay, Is.True);
            s.Data.Today = new DateTime(2027, 4, 27);
            Assert.That(s.IsDeadlineDay, Is.False, "con la ventana cerrada no hay día de cierre");
        }
    }
}
