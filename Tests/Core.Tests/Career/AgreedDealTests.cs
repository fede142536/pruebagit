using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Football.Core.Career;
using Football.Core.Domain;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>
    /// Los jugadores solo cambian de club en enero-febrero y julio-agosto; el resto del año se puede negociar y el pase queda acordado hasta que abra el libro (D-256).
    /// </summary>
    public class AgreedDealTests
    {
        private static readonly DateTime June = new DateTime(2027, 6, 28), FirstOfJuly = new DateTime(2027, 7, 1);

        private static byte[] _june;

        private static CareerSession InJune()
        {
            if (_june == null) // medio año jugado una sola vez: cada prueba abre su copia
            {
                CareerSession first = CareerSession.NewGame(CareerSessionTests.Argentina(), "Rosario Central", 2027, 5, new CareerConfigs(), false, null, 30);
                JumpTo(first, June);
                _june = Save(first);
            }

            CareerSession s = Open(_june);
            ClubFinances f = s.Data.Finances[s.Data.UserClubId];
            f.TransferBudget = f.Cash = 2_000_000_000;
            f.WeeklyWageBudget = long.MaxValue / 4;
            return s;
        }

        private static byte[] Save(CareerSession s)
        {
            s.SyncData();
            using var file = new MemoryStream();
            CareerFile.Write(file, s.Data);
            return file.ToArray();
        }

        private static CareerSession Open(byte[] save) => new CareerSession(CareerFile.Read(new MemoryStream(save)), new CareerConfigs());

        // Adelanta el calendario (con los partidos, para que no quede ninguno atrasado).
        private static void JumpTo(CareerSession s, DateTime day)
        {
            for (int guard = 0; s.Data.Today < day && guard < 800; guard++)
            {
                Step(s);
            }

            Assert.That(s.Data.Today.Date, Is.EqualTo(day.Date));
        }

        private static void Step(CareerSession s)
        {
            DayOutcome outcome = s.AdvanceDay();
            if (outcome == DayOutcome.UserMatchToday)
            {
                s.SimulateUserMatch();
            }
            else if (outcome == DayOutcome.EventPending)
            {
                s.Events.AutoResolve();
            }
            else if (outcome == DayOutcome.ManagerSacked)
            {
                s.Data.Manager.Sacked = false; // aquí se prueban los pases, no el cargo: sigue en el club
            }
        }

        private static Player Mine(CareerSession s, int skip = 0) =>
            s.Squad(s.Data.UserClubId).Where(p => p.Position != Position.Goalkeeper && !s.IsForeign(p) && s.LoanOf(p.Id) == null && s.AgreedDealOf(p.Id) == null && !s.IsRetiringThisSeason(p.Id))
                .OrderBy(p => p.Id).Skip(skip).First();

        private static Player Theirs(CareerSession s) => s.Data.Players.Values.Where(p => p.ClubId.HasValue && p.ClubId != s.Data.UserClubId && p.Contract != null && !s.IsForeign(p)
            && !s.IsInReserve(p.Id) && s.LoanOf(p.Id) == null && !s.IsRetiringThisSeason(p.Id) && s.AgreedDealOf(p.Id) == null).OrderBy(p => p.Contract.ReleaseClause).ThenBy(p => p.Id).First();

        private static PendingOffer Offer(CareerSession s, Player p, long fee, DealKind kind = DealKind.Sale)
        {
            int buyer = s.Data.Clubs.First(c => c.Id != s.Data.UserClubId).Id;
            s.Data.Finances[buyer].TransferBudget = Math.Max(s.Data.Finances[buyer].TransferBudget, fee * 3);
            var o = new PendingOffer
            {
                Received = s.Data.Today, Kind = kind, WageShare = 0.5f, Listed = true,
                Offer = new TransferOffer { PlayerId = p.Id, BuyerClubId = buyer, SellerClubId = s.Data.UserClubId, Fee = kind == DealKind.Sale ? fee : 0 }
            };
            ((List<PendingOffer>)s.Offers).Add(o);
            return o;
        }

        [Test]
        public void TheWindow_IsJanuaryFebruary_AndJulyAugust()
        {
            CareerSession s = CareerSessionTests.NewCareer(90);
            var open = new List<int>();
            for (int month = 1; month <= 12; month++)
            {
                s.Data.Today = new DateTime(2027, month, 15);
                if (s.TransferWindowOpen)
                {
                    open.Add(month);
                }
            }

            Assert.That(open, Is.EqualTo(new[] { 1, 2, 7, 8 }));
            s.Data.Today = new DateTime(2027, 4, 15);
            Assert.That(s.NextTransferDate, Is.EqualTo(new DateTime(2027, 7, 1)));
            Assert.That(s.TransferWindowEnd, Is.EqualTo(new DateTime(2027, 8, 31)));
            s.Data.Today = new DateTime(2027, 11, 3);
            Assert.That(s.NextTransferDate, Is.EqualTo(new DateTime(2028, 1, 1)));
            s.Data.Today = new DateTime(2027, 2, 10);
            Assert.That(s.NextTransferDate, Is.EqualTo(new DateTime(2027, 2, 10)), "con el libro abierto, hoy");
            Assert.That(s.TransferWindowEnd, Is.EqualTo(new DateTime(2027, 2, 28)));
        }

        [Test]
        public void ASaleAcceptedInJune_StaysUntilTheFirstOfJuly()
        {
            CareerSession s = InJune();
            Player p = Mine(s);
            int club = s.Data.UserClubId;
            long cash = s.Data.Finances[club].Cash;
            PendingOffer o = Offer(s, p, 3_000_000);
            Assert.That(s.Accept(o, 2, 1.5f), Is.EqualTo(DealOutcome.Agreed));
            Assert.That(p.ClubId, Is.EqualTo(club), "sigue jugando para nosotros");
            Assert.That(s.Data.Finances[club].Cash, Is.EqualTo(cash), "todavía no pagaron");
            Assert.That(s.BuybackOf(p.Id), Is.Null, "la recompra empieza cuando se va");
            Assert.That(s.AgreedDealOf(p.Id), Is.Not.Null);
            Assert.That(s.Offers.Any(x => x.Offer.PlayerId == p.Id), Is.False);
            Assert.That(s.Inbox.Items.Any(n => n.Key == "news.deal_agreed_out"), Is.True);
            JumpTo(s, June.AddDays(2));
            Assert.That(p.ClubId, Is.EqualTo(club), "30 de junio: todavía está");
            JumpTo(s, FirstOfJuly);
            Assert.That(p.ClubId, Is.EqualTo(o.Offer.BuyerClubId), "1 de julio: se fue");
            Assert.That(s.AgreedDeals, Is.Empty);
            Assert.That(s.BuybackOf(p.Id).Fee, Is.EqualTo(4_500_000));
        }

        [Test]
        public void AClausePaidInJune_BringsThePlayerInJuly_WithTheMoneyReservedMeanwhile()
        {
            CareerSession s = InJune();
            Player p = Theirs(s);
            int club = s.Data.UserClubId;
            long clause = p.Contract.ReleaseClause, free = s.SpendableOnTransfers(club), cash = s.Data.Finances[club].Cash;
            Assert.That(s.BuyByClause(p.Id), Is.True);
            Assert.That(p.ClubId, Is.Not.EqualTo(club), "no llega fuera de fecha");
            Assert.That(s.Data.Finances[club].Cash, Is.EqualTo(cash));
            Assert.That(free - s.SpendableOnTransfers(club), Is.EqualTo(s.CommittedOnTransfers(club)).And.GreaterThanOrEqualTo(clause), "esa plata ya no se puede gastar en otro");
            Assert.That(s.CheckOffer(p.Id, clause), Is.EqualTo(OfferBlock.AlreadyAgreed));
            Assert.That(s.BuyByClause(p.Id), Is.False, "no se compra dos veces");
            Assert.That(s.RequestLoan(p.Id, 1f, false), Is.EqualTo(DealOutcome.Expired));
            JumpTo(s, FirstOfJuly);
            Assert.That(p.ClubId, Is.EqualTo(club));
            Assert.That(s.CommittedOnTransfers(club), Is.Zero);
            Assert.That(p.ShirtNumber, Is.GreaterThan(0));
        }

        [Test]
        public void ANegotiatedBid_IsAgreedInJune()
        {
            CareerSession s = InJune();
            Player p = Theirs(s);
            long fee = Math.Max(p.Contract.ReleaseClause, s.Market.Value(p, s.Data.Today) * 4);
            Assert.That(s.CheckOffer(p.Id, fee), Is.EqualTo(OfferBlock.None), "se puede negociar todo el año");
            Assert.That(s.MakeOffer(p.Id, fee, out _), Is.EqualTo(OfferResponse.Accepted));
            Assert.That(s.SignAgreed(p.Id), Is.True);
            Assert.That(s.AgreedDealOf(p.Id).Offer.Fee, Is.EqualTo(fee));
            Assert.That(p.ClubId, Is.Not.EqualTo(s.Data.UserClubId));
        }

        [Test]
        public void LoansWaitToo_InAndOut()
        {
            CareerSession s = InJune();
            Player leaves = Mine(s), arrives = null;
            PendingOffer o = Offer(s, leaves, 0, DealKind.Loan);
            Assert.That(s.Accept(o), Is.EqualTo(DealOutcome.Agreed));
            foreach (Player p in s.Data.Players.Values.Where(p => p.ClubId.HasValue && p.ClubId != s.Data.UserClubId && !s.IsForeign(p)).OrderBy(p => PlayerRatings.Overall(p.Attributes, p.Position)).ToList())
            {
                if (s.RequestLoan(p.Id, 0.6f, false) == DealOutcome.Agreed)
                {
                    arrives = p;
                    break;
                }
            }

            Assert.That(arrives, Is.Not.Null);
            Assert.That(s.Data.Loans.Count(l => l.PlayerId == leaves.Id || l.PlayerId == arrives.Id), Is.Zero);
            JumpTo(s, FirstOfJuly);
            Assert.That(leaves.ClubId, Is.EqualTo(o.Offer.BuyerClubId));
            Assert.That(arrives.ClubId, Is.EqualTo(s.Data.UserClubId));
            Assert.That(s.LoanOf(leaves.Id), Is.Not.Null);
            Assert.That(s.LoanOf(arrives.Id), Is.Not.Null);
        }

        [Test]
        public void AYoungsterWhoAskedToLeave_WaitsForTheWindow_AndTheClubIsPaidThen()
        {
            CareerSession s = InJune();
            JumpTo(s, new DateTime(2027, 9, 1));
            foreach (ClubFinances f in s.Data.Finances.Values)
            {
                f.Cash = 50_000_000_000L;
            }

            s.Recruiting.LeaveRequestChance = s.Recruiting.LeaveChanceMax = 1f;
            for (int i = 0; i < 60 && s.LeaveRequests.Count == 0; i++)
            {
                JumpTo(s, s.Data.Today.AddDays(1));
            }

            Player p = s.Data.Players[s.LeaveRequests[0].PlayerId];
            long cash = s.Data.Finances[s.Data.UserClubId].Cash;
            Assert.That(s.LetYouthGo(p.Id), Is.EqualTo(RecruitResult.Done));
            AgreedDeal d = s.AgreedDealOf(p.Id);
            Assert.That(d.Kind, Is.EqualTo(DealKind.Youth));
            Assert.That(d.Offer.Fee, Is.GreaterThan(0));
            Assert.That(p.ClubId, Is.EqualTo(s.Data.UserClubId), "sigue en la reserva hasta que abra el libro");
            Assert.That(s.Data.Finances[s.Data.UserClubId].Cash, Is.EqualTo(cash));
            for (int guard = 0; !s.TransferWindowOpen && guard < 160; guard++)
            {
                Step(s);
            }

            Assert.That(p.ClubId, Is.EqualTo(d.Offer.BuyerClubId));
            Assert.That(s.IsInReserve(p.Id), Is.True, "a la reserva del otro club");
            Assert.That(s.Inbox.Items.Any(n => n.Key == "news.leave_transfer"), Is.True);
        }

        [Test]
        public void ASoldPlayer_CannotBeListedReleasedNorRenewed()
        {
            CareerSession s = InJune();
            Player p = Mine(s);
            s.Accept(Offer(s, p, 3_000_000));
            Assert.That(s.SetListing(p.Id, true, false), Is.False);
            Assert.That(s.ReleaseTermsFor(p.Id).Check, Is.EqualTo(ReleaseCheck.AlreadySold));
            Assert.That(s.Renew(p.Id, 4), Is.EqualTo(ContractOutcome.NotAvailable));
            Assert.That(s.SendRenewalOffer(p.Id, p.Contract.WeeklyWage * 2, 4, PlayingTimePromise.Star), Is.EqualTo(ContractOutcome.NotAvailable));
        }

        [Test]
        public void OffersArriveOutsideTheWindow_AndExpireAfterAWhile()
        {
            CareerSession s = InJune();
            JumpTo(s, new DateTime(2027, 9, 6));
            ((List<PendingOffer>)s.Offers).Clear();
            foreach (Player p in s.Squad(s.Data.UserClubId).Where(p => s.AgreedDealOf(p.Id) == null))
            {
                s.SetListing(p.Id, true, false);
            }

            PendingOffer first = null;
            for (int i = 0; i < 40 && first == null; i++)
            {
                JumpTo(s, s.Data.Today.AddDays(1));
                first = s.Offers.FirstOrDefault();
            }

            Assert.That(first, Is.Not.Null, "también hay ofertas en septiembre y octubre");
            Assert.That(s.TransferWindowOpen, Is.False);
            Assert.That(s.OfferDaysLeft(first), Is.InRange(1, s.Config.Career.OfferValidDays));
            Assert.That(s.Matters().First(m => m.Kind == MatterKind.Offer).DaysLeft, Is.GreaterThanOrEqualTo(0));
            JumpTo(s, first.Received.AddDays(s.Config.Career.OfferValidDays + 7));
            Assert.That(s.Offers.Contains(first), Is.False, "el club se cansó de esperar");
        }

        [Test]
        public void ADealAgreedInTheEndOfTheYear_SurvivesTheContract_AndIsDoneInJanuary()
        {
            CareerSession s = InJune();
            JumpTo(s, new DateTime(2027, 11, 10));
            Player p = Mine(s);
            p.Contract.ExpiresOn = new DateTime(2027, 12, 31);
            PendingOffer o = Offer(s, p, 3_000_000);
            Assert.That(s.Accept(o), Is.EqualTo(DealOutcome.Agreed));
            Assert.That(s.ExpiringContracts().Any(x => x.Id == p.Id), Is.False, "ya no hay nada que renovar");
            for (int guard = 0; !s.TransferWindowOpen && guard < 120; guard++)
            {
                Step(s);
            }

            Assert.That(p.ClubId, Is.EqualTo(o.Offer.BuyerClubId));
            Assert.That(p.Contract.ExpiresOn.Year, Is.GreaterThan(2027), "firmó con el club nuevo");
            Assert.That(s.AgreedDeals, Is.Empty);
        }

        [Test]
        public void ADealWithoutTheMoney_FallsThrough_AndNobodyPays()
        {
            CareerSession s = InJune();
            Player p = Theirs(s);
            int seller = p.ClubId.Value;
            Assert.That(s.BuyByClause(p.Id), Is.True);
            s.Data.Finances[s.Data.UserClubId].Cash = 0;
            JumpTo(s, FirstOfJuly);
            Assert.That(p.ClubId, Is.EqualTo(seller));
            Assert.That(s.Inbox.Items.Any(n => n.Key == "news.deal_failed"), Is.True);
            Assert.That(s.AgreedDeals, Is.Empty);
        }

        [Test]
        public void SavingAndLoading_KeepsTheAgreedDeals()
        {
            CareerSession s = InJune();
            Player sold = Mine(s), bought = Theirs(s);
            s.Accept(Offer(s, sold, 3_000_000), 2, 1.5f);
            Assert.That(s.BuyByClause(bought.Id), Is.True);
            CareerSession loaded = Open(Save(s));
            Assert.That(loaded.AgreedDeals, Has.Count.EqualTo(s.AgreedDeals.Count));
            AgreedDeal d = loaded.AgreedDealOf(sold.Id);
            Assert.That(d.Offer.Fee, Is.EqualTo(3_000_000));
            Assert.That(d.BuybackYears, Is.EqualTo(2));
            Assert.That(d.BuybackFactor, Is.EqualTo(1.5f));
            Assert.That(d.Agreed, Is.EqualTo(June));
            JumpTo(loaded, FirstOfJuly);
            Assert.That(loaded.Data.Players[sold.Id].ClubId, Is.EqualTo(d.Offer.BuyerClubId));
            Assert.That(loaded.Data.Players[bought.Id].ClubId, Is.EqualTo(loaded.Data.UserClubId));
        }

        [Test]
        public void InAWholeSeason_NobodyChangesClubOutsideTheWindow()
        {
            CareerSession s = InJune();
            JumpTo(s, new DateTime(2027, 9, 1));
            foreach (Player p in s.Squad(s.Data.UserClubId))
            {
                s.SetListing(p.Id, true, true);
            }

            int club = s.Data.UserClubId, agreed = 0;
            int squad = s.Squad(club).Count;
            var clubs = s.Data.Players.Values.Where(p => p.ClubId.HasValue).ToDictionary(p => p.Id, p => p.ClubId.Value);
            for (int i = 0; i < 60; i++)
            {
                JumpTo(s, s.Data.Today.AddDays(1));
                foreach (PendingOffer o in s.Offers.ToList())
                {
                    agreed += s.Accept(o) == DealOutcome.Agreed ? 1 : 0;
                }
            }

            Assert.That(agreed, Is.GreaterThan(0));
            Assert.That(s.Squad(club).Count, Is.EqualTo(squad), "se acordaron pases, pero nadie se fue");
            int moved = clubs.Count(c => s.Data.Players.TryGetValue(c.Key, out Player p) && p.ClubId.HasValue && p.ClubId != c.Value);
            Assert.That(moved, Is.Zero, "tampoco entre los demás clubes");
        }
    }
}
