using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Football.Core.Career;
using Football.Core.Domain;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Pases en dos pasos (primero el club, después el jugador), precio según la importancia y el contrato, cuotas, venta futura y quién se interesa (D-330); y el presupuesto (D-331).</summary>
    public class DealTests
    {
        private const long Plenty = 900_000_000_000;

        private static CareerSession New(string club = "Rosario Central", int seed = 5)
        {
            CareerSession s = CareerSession.NewGame(CareerSessionTests.Argentina(), club, 2027, seed, new CareerConfigs(), false, null, 30);
            s.Data.Today = new DateTime(2027, 1, 10);
            ClubFinances f = s.Data.Finances[s.Data.UserClubId];
            f.TransferBudget = f.Cash = Plenty;
            return s;
        }

        private static CareerSession Abroad(int seed = 5)
        {
            CareerSession s = WorldLeaguesCareerTests.New(_ => { }, seed);
            s.Data.Today = new DateTime(s.Data.Today.Year, 1, 10);
            return s;
        }

        private static void Step(CareerSession s)
        {
            DayOutcome day = s.AdvanceDay();
            s.Data.Manager.Sacked = false;
            if (day == DayOutcome.UserMatchToday)
            {
                s.SimulateUserMatch();
            }
            else if (day == DayOutcome.EventPending)
            {
                s.Events.AutoResolve();
            }
        }

        private static CareerSession Reopen(CareerSession s)
        {
            s.SyncData();
            using var file = new MemoryStream();
            CareerFile.Write(file, s.Data);
            return new CareerSession(CareerFile.Read(new MemoryStream(file.ToArray())), new CareerConfigs());
        }

        private static List<Player> Willing(CareerSession s) => s.Data.Players.Values.Where(p => p.ClubId.HasValue && p.ClubId > 0 && p.ClubId != s.Data.UserClubId && p.Contract != null && !s.IsForeign(p)
            && !s.IsInReserve(p.Id) && s.LoanOf(p.Id) == null && !s.WouldRefuseToCome(p)).OrderBy(p => p.Id).ToList();

        private static void Give(CareerSession s, int years) => Each(s, p => p.Contract.ExpiresOn = s.ContractEnd(years));

        private static void Each(CareerSession s, Action<Player> change)
        {
            foreach (Player p in s.Data.Players.Values.Where(p => p.Contract != null))
            {
                change(p);
            }
        }

        [Test]
        public void TheClubAsksMoreForAStar_LessWhenTheContractIsEnding_AndNeverMoreThanTheClause()
        {
            CareerSession s = New();
            Give(s, 3);
            Player star = Willing(s).First(p => s.SellerViewOf(p).Place == SquadPlace.Star), bench = Willing(s).First(p => s.SellerViewOf(p).Place == SquadPlace.Bench);
            star.Contract.ReleaseClause = bench.Contract.ReleaseClause = 0;
            Assert.That(s.SellerViewOf(star).Factor, Is.GreaterThan(s.SellerViewOf(bench).Factor * 1.3f));
            long before = s.AskingPriceOf(star);
            star.Contract.ExpiresOn = s.ContractEnd(1);
            Assert.That(s.AskingPriceOf(star), Is.LessThan(before * 0.75));
            star.Contract.ReleaseClause = 1_000_000;
            Assert.That(s.AskingPriceOf(star), Is.EqualTo(1_000_000));
        }

        [Test]
        public void TheClassicRival_ChargesMore()
        {
            CareerSession s = New();
            var r = s.Data.Rivalries.First(x => x.Level == RivalryLevel.Classic && (x.ClubA == s.Data.UserClubId || x.ClubB == s.Data.UserClubId));
            int rival = r.ClubA == s.Data.UserClubId ? r.ClubB : r.ClubA;
            Assert.That(s.SellerViewOf(s.Squad(rival)[0]).Rival, Is.True);
            foreach (Player p in s.Squad(rival))
            {
                Assert.That(s.WhyWontCome(p) == WontComeReason.Rival, Is.EqualTo(p.Personality == PersonalityTrait.Loyal || p.Personality == PersonalityTrait.Leader));
            }
        }

        [Test]
        public void TheClubSaysYes_ButThePlayerHasToSignToo()
        {
            CareerSession s = New();
            s.Data.Finances[s.Data.UserClubId].WeeklyWageBudget = Plenty;
            Player p = Willing(s)[0];
            long cash = s.Data.Finances[s.Data.UserClubId].Cash, fee = s.AskingPriceOf(p);
            Assert.That(s.MakeOffer(p.Id, fee, out _), Is.EqualTo(OfferResponse.Accepted));
            Assert.That(p.ClubId, Is.Not.EqualTo(s.Data.UserClubId), "todavía no llegó");
            Assert.That(s.Data.Finances[s.Data.UserClubId].Cash, Is.EqualTo(cash), "ni se pagó");
            s = Reopen(s);
            p = s.PlayerOf(p.Id);
            Assert.That(s.AgreementOf(p.Id).Offer.Fee, Is.EqualTo(fee), "el arreglo sobrevive a guardar");
            RenewalDemand want = s.TermsDemand(p);
            var no = s.NegotiateTerms(p.Id, want.Wage / 3, 1, PlayingTimePromise.Backup);
            Assert.That(no.Outcome, Is.EqualTo(ContractOutcome.Unhappy));
            Assert.That(no.CounterWage, Is.EqualTo(want.Wage));
            Assert.That(s.NegotiateTerms(p.Id, want.Wage, want.Years, want.Role).Outcome, Is.EqualTo(ContractOutcome.Accepted));
            Assert.That(p.ClubId, Is.EqualTo(s.Data.UserClubId));
            Assert.That(p.Contract.WeeklyWage, Is.EqualTo(want.Wage));
            Assert.That(p.Contract.ExpiresOn, Is.EqualTo(s.ContractEnd(want.Years)));
            Assert.That(s.AgreementOf(p.Id), Is.Null);
        }

        [Test]
        public void APlayerTiresOfBadOffers_AndTheWageCapIsRespected()
        {
            CareerSession s = New();
            Player p = Willing(s)[0];
            s.MakeOffer(p.Id, s.AskingPriceOf(p), out _);
            RenewalDemand want = s.TermsDemand(p);
            s.Data.Finances[s.Data.UserClubId].WeeklyWageBudget = 0;
            Assert.That(s.NegotiateTerms(p.Id, want.Wage, want.Years, want.Role).Outcome, Is.EqualTo(ContractOutcome.NoBudget));
            s.Data.Finances[s.Data.UserClubId].WeeklyWageBudget = Plenty;
            ContractOutcome last = ContractOutcome.Accepted;
            for (int i = 0; i < s.DealCfg.TermsRounds; i++)
            {
                last = s.NegotiateTerms(p.Id, 1, 1, PlayingTimePromise.Backup).Outcome;
            }

            Assert.That(last, Is.EqualTo(ContractOutcome.WalkedAway));
            Assert.That(s.WhyWontCome(p), Is.EqualTo(WontComeReason.Tired));
            Assert.That(s.CheckOffer(p.Id, 1), Is.EqualTo(OfferBlock.NotInterested));
        }

        [Test]
        public void InstalmentsCostMore_AndAreChargedWhenTheyAreDue()
        {
            CareerSession s = New();
            ClubFinances f = s.Data.Finances[s.Data.UserClubId];
            Player p = Willing(s)[0];
            int seller = p.ClubId.Value;
            long cash = s.AskingPriceOf(p), total = s.WithInstalments(cash);
            Assert.That(total, Is.GreaterThan(cash));
            Assert.That(s.MakeOffer(p.Id, total, out _, true), Is.EqualTo(OfferResponse.Accepted));
            long agent = s.AgentCommissionOnFee(p, total), before = f.Cash, sellerBefore = s.Data.Finances[seller].Cash;
            Assert.That(s.SignAgreed(p.Id), Is.True);
            long down = s.DueNow(total, s.DealCfg.Instalments);
            Assert.That(before - f.Cash, Is.EqualTo(down + agent));
            Assert.That(s.Data.Finances[seller].Cash - sellerBefore, Is.EqualTo(down));
            Assert.That(s.OwedOnTransfers, Is.EqualTo(total - down));
            Assert.That(s.DealPayments, Has.Count.EqualTo(s.DealCfg.Instalments));
            s = Reopen(s);
            f = s.Data.Finances[s.Data.UserClubId];
            Assert.That(s.OwedOnTransfers, Is.EqualTo(total - down), "la deuda se guarda");
            DealPayment first = s.DealPayments[0];
            for (int guard = 0; s.Data.Today < first.Due && guard < 500; guard++)
            {
                Step(s);
            }

            Assert.That(s.DealPayments.Any(x => x.Due == first.Due), Is.False);
            Assert.That(f.Ledger.Any(e => e.Category == FinanceCategory.Transfers && e.Amount == -first.Amount), Is.True);
            Assert.That(s.Inbox.Items.Any(n => n.Key == "news.instalment_paid"), Is.True);
        }

        [Test]
        public void ThereIsALimitOfDebt()
        {
            CareerSession s = New();
            ClubFinances f = s.Data.Finances[s.Data.UserClubId];
            f.Cash = f.TransferBudget = 1_000_000_000;
            Player p = Willing(s)[0];
            Assert.That(s.CheckOffer(p.Id, 1_200_000_000, s.DealCfg.Instalments), Is.EqualTo(OfferBlock.TooMuchDebt));
            Assert.That(s.CheckOffer(p.Id, 1_200_000_000), Is.EqualTo(OfferBlock.OverBudget));
            Assert.That(s.CheckOffer(p.Id, 600_000_000, s.DealCfg.Instalments), Is.EqualTo(OfferBlock.None));
        }

        [Test]
        public void AShareOfTheNextSale_LowersThePrice_AndIsReallyPaid()
        {
            CareerSession s = New();
            Player p = Willing(s)[0];
            p.Contract.ReleaseClause = 0;
            int seller = p.ClubId.Value;
            long ask = s.AskingPriceOf(p), less = (long)(ask * 0.9);
            Assert.That(s.MakeOffer(p.Id, less, out long counter), Is.EqualTo(OfferResponse.CounterOffer), counter.ToString());
            Assert.That(s.MakeOffer(p.Id, less, out _, false, 0.2f), Is.EqualTo(OfferResponse.Accepted));
            Assert.That(s.SignAgreed(p.Id), Is.True);
            Assert.That(s.SellOnOf(p.Id).ClubId, Is.EqualTo(seller));
            s = Reopen(s);
            p = s.PlayerOf(p.Id);
            const long fee = 100_000_000;
            int buyer = s.Data.Clubs.First(c => c.Id != seller && c.Id != s.Data.UserClubId).Id;
            s.Data.Finances[buyer].TransferBudget = s.Data.Finances[buyer].Cash = Plenty;
            var offer = new PendingOffer { Received = s.Data.Today, Kind = DealKind.Sale, Offer = new TransferOffer { PlayerId = p.Id, BuyerClubId = buyer, SellerClubId = s.Data.UserClubId, Fee = fee } };
            ((List<PendingOffer>)s.Offers).Add(offer);
            long mine = s.Data.Finances[s.Data.UserClubId].Cash, theirs = s.Data.Finances[seller].Cash;
            Assert.That(s.Accept(offer), Is.EqualTo(DealOutcome.Done));
            Assert.That(s.Data.Finances[seller].Cash - theirs, Is.EqualTo(20_000_000).Within(100));
            Assert.That(s.Data.Finances[s.Data.UserClubId].Cash - mine, Is.EqualTo(80_000_000).Within(100));
            Assert.That(s.SellOnOf(p.Id), Is.Null);
        }

        [Test]
        public void SellingWithAShare_BringsLessNow()
        {
            CareerSession s = New();
            Player p = s.Squad(s.Data.UserClubId).First(x => !s.IsForeign(x));
            int buyer = s.Data.Clubs.First(c => c.Id != s.Data.UserClubId).Id;
            s.Data.Finances[buyer].TransferBudget = s.Data.Finances[buyer].Cash = Plenty;
            var offer = new PendingOffer { Received = s.Data.Today, Kind = DealKind.Sale, Offer = new TransferOffer { PlayerId = p.Id, BuyerClubId = buyer, SellerClubId = s.Data.UserClubId, Fee = 100_000_000 } };
            ((List<PendingOffer>)s.Offers).Add(offer);
            long expected = s.FeeWithSellOn(offer, 0.2f), cash = s.Data.Finances[s.Data.UserClubId].Cash;
            Assert.That(expected, Is.LessThan(100_000_000));
            Assert.That(s.Accept(offer, 0, 0f, 0.2f), Is.EqualTo(DealOutcome.Done));
            Assert.That(s.Data.Finances[s.Data.UserClubId].Cash - cash, Is.EqualTo(expected));
            Assert.That(s.SellOnOf(p.Id).ClubId, Is.EqualTo(s.Data.UserClubId));
        }

        [Test]
        public void OffersMakeSense_TheBuyerNeedsThePlayer_AndSomeComeFromAbroad()
        {
            int abroad = 0, home = 0, useful = 0;
            for (int seed = 1; seed <= 3; seed++)
            {
                CareerSession s = Abroad(seed);
                var seen = new HashSet<PendingOffer>();
                for (int day = 0; day < 50; day++)
                {
                    Step(s);
                    foreach (PendingOffer o in s.Offers.Where(o => o.Kind == DealKind.Sale && seen.Add(o)))
                    {
                        Player p = s.PlayerOf(o.Offer.PlayerId);
                        float rating = PlayerRatings.Overall(p.Attributes, p.Position);
                        Assert.That(s.Data.Club(o.Offer.BuyerClubId), Is.Not.Null);
                        if (o.Offer.BuyerClubId < 0)
                        {
                            abroad++;
                            continue;
                        }

                        home++;
                        useful += s.Squad(o.Offer.BuyerClubId).Count(q => PlayerRatings.LineOf(q.Position) == PlayerRatings.LineOf(p.Position) && PlayerRatings.Overall(q.Attributes, q.Position) > rating) < 6 ? 1 : 0;
                    }
                }
            }

            TestContext.WriteLine($"de acá {home} (útiles {useful}), de afuera {abroad}");
            Assert.That(home + abroad, Is.GreaterThan(2));
            Assert.That(abroad, Is.GreaterThan(0));
            Assert.That(useful, Is.EqualTo(home));
        }

        [Test]
        public void SellingAbroad_PaysAndThePlayerLeavesTheCountry()
        {
            CareerSession s = Abroad();
            Player p = s.Squad(s.Data.UserClubId).First(x => !s.IsForeign(x));
            int buyer = s.Data.ForeignClubs.Keys.Where(OutsideMarket.IsOutsideClub).OrderBy(x => x).First();
            var offer = new PendingOffer { Received = s.Data.Today, Kind = DealKind.Sale, Offer = new TransferOffer { PlayerId = p.Id, BuyerClubId = buyer, SellerClubId = s.Data.UserClubId, Fee = 50_000_000, Instalments = 2 } };
            ((List<PendingOffer>)s.Offers).Add(offer);
            long cash = s.Data.Finances[s.Data.UserClubId].Cash;
            Assert.That(CareerSession.CanKeepShare(offer), Is.False);
            Assert.That(s.Accept(offer, 2, 1.5f), Is.EqualTo(DealOutcome.Done));
            Assert.That(s.BuybackOf(p.Id), Is.Null);
            Assert.That(p.ClubId, Is.EqualTo(buyer));
            Assert.That(s.Data.Finances[s.Data.UserClubId].Cash - cash, Is.EqualTo(20_000_000).Within(10));
            Assert.That(s.DueToUs, Is.EqualTo(30_000_000).Within(10));
            s = Reopen(s); // sin los archivos de las ligas: el club se guarda con la partida
            Assert.That(s.PlayerOf(p.Id).ClubId, Is.EqualTo(buyer));
            Assert.That(s.Data.Club(buyer), Is.Not.Null);
        }

        [Test]
        public void TheBudgetExplainsItself()
        {
            CareerSession s = New();
            ClubFinances f = s.Data.Finances[s.Data.UserClubId];
            f.TransferBudget = 500;
            f.Cash = 300;
            BudgetView v = s.Budget();
            Assert.That(v.Limit, Is.EqualTo(BudgetLimit.Cash));
            Assert.That(v.Spendable, Is.EqualTo(300));
            f.Cash = 900;
            v = s.Budget();
            Assert.That(v.Limit, Is.EqualTo(BudgetLimit.Board));
            Assert.That(v.Spendable, Is.EqualTo(500));
            Assert.That(v.SquadWages + v.StaffWages, Is.EqualTo(s.WeeklyWages(s.Data.UserClubId)));
            Assert.That(v.FreeWages, Is.EqualTo(Math.Max(0, v.WageCap - v.SquadWages - v.StaffWages)));
        }

        [Test]
        public void TheBoardGivesMoreMoney_OnceAYear_OnlyIfItTrustsAndThereIsCash()
        {
            CareerSession s = New();
            ClubFinances f = s.Data.Finances[s.Data.UserClubId];
            f.TransferBudget = 1_000_000;
            f.Cash = 0;
            s.Data.Manager.Popularity = 90f;
            Assert.That(s.AskForBudget(out _), Is.EqualTo(BudgetAnswer.NoCash));
            f.Cash = Plenty;
            Assert.That(s.AskForBudget(out long amount), Is.EqualTo(BudgetAnswer.Granted), "sin plata no gastó el pedido del año");
            Assert.That(amount, Is.GreaterThan(0));
            Assert.That(f.TransferBudget, Is.EqualTo(1_000_000 + amount));
            Assert.That(s.AskForBudget(out _), Is.EqualTo(BudgetAnswer.AlreadyAsked));
            Assert.That(Reopen(s).AskedForBudget, Is.True);
            s.Data.Season++;
            s.Data.Manager.Popularity = 20f;
            Assert.That(s.AskForBudget(out _), Is.EqualTo(BudgetAnswer.NoTrust));
        }
    }
}
