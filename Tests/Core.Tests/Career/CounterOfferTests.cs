using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Football.Core.Career;
using Football.Core.Domain;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Contraofertas: pedir más por un jugador, hasta dónde llega cada club y cuándo se levanta de la mesa.</summary>
    [TestFixture]
    public class CounterOfferTests
    {
        private static readonly CareerConfig C = new CareerConfigs().Career;

        private static CareerSession NewSession()
        {
            CareerSession s = CareerSession.NewGame(CareerSessionTests.Argentina(), "Rosario Central", 2027, 5, new CareerConfigs(), false, null, 30);
            s.Data.Today = new DateTime(s.Data.Today.Year, C.TransferWindowMonths[0], 10);
            foreach (Club c in s.Data.Clubs)
            {
                s.Data.Finances[c.Id].TransferBudget = 500_000_000_000;
            }

            return s;
        }

        private static PendingOffer Add(CareerSession s, int player, int buyer, DealKind kind = DealKind.Sale, float share = 0.5f, PlayerStance stance = PlayerStance.Open)
        {
            Player p = s.Squad(s.Data.UserClubId).OrderBy(x => x.Id).ElementAt(player);
            long fee = s.Market.Value(p, s.Data.Today) / 10_000 * 10_000;
            var o = new PendingOffer
            {
                Received = s.Data.Today, Kind = kind, Stance = stance, WageShare = kind == DealKind.Sale ? 1f : share, PurchaseFee = kind == DealKind.LoanObligation ? fee : 0, MinMinutes = 900f,
                Offer = new TransferOffer { PlayerId = p.Id, BuyerClubId = s.Data.Clubs.Where(c => c.Id != s.Data.UserClubId).ElementAt(buyer).Id, SellerClubId = s.Data.UserClubId, Fee = kind == DealKind.Sale ? fee : 0 }
            };
            ((List<PendingOffer>)s.Offers).Add(o);
            return o;
        }

        private static CareerSession Saved(CareerSession s, Action<CareerData> change = null)
        {
            var file = new MemoryStream();
            s.SyncData();
            CareerFile.Write(file, s.Data);
            CareerData data = CareerFile.Read(new MemoryStream(file.ToArray()));
            change?.Invoke(data);
            return new CareerSession(data, new CareerConfigs());
        }

        [Test]
        public void AskingALittleMore_UsuallyWorks_AndTheSaleWaitsForTheSignature()
        {
            CareerSession s = NewSession();
            int accepted = 0, tried = 0;
            for (int player = 0; player < 6; player++)
            {
                for (int buyer = 0; buyer < 10; buyer++)
                {
                    PendingOffer o = Add(s, player, buyer);
                    long before = CareerSession.AmountOf(o), ask = s.NextAsk(o, before, 1);
                    Assert.That(s.MoodFor(o, ask), Is.EqualTo(CounterMood.Reasonable));
                    CounterAnswer r = s.Counter(o, ask);
                    tried++;
                    accepted += r == CounterAnswer.Accepted ? 1 : 0;
                    Assert.That(r, Is.Not.EqualTo(CounterAnswer.WalkedAway), "por pedir un poco nadie se va");
                    Assert.That(CareerSession.AmountOf(o), Is.InRange(before, ask), "nunca baja ni paga de más");
                    Assert.That(s.Data.Players[o.Offer.PlayerId].ClubId, Is.EqualTo(s.Data.UserClubId), "nadie se va sin la firma");
                }
            }

            Assert.That((float)accepted / tried, Is.GreaterThan(0.5f));
        }

        [Test]
        public void AskingTooMuch_BringsThemUpStepByStep_UntilTheirLastWord()
        {
            CareerSession s = NewSession();
            int walked = 0, last = 0;
            for (int buyer = 0; buyer < 25; buyer++)
            {
                PendingOffer o = Add(s, buyer % 5, buyer);
                long first = CareerSession.AmountOf(o), seen = first;
                for (int round = 0; round < 10 && s.CanCounter(o); round++)
                {
                    CounterAnswer r = s.Counter(o, first * 3 / 2);
                    long now = CareerSession.AmountOf(o);
                    Assert.That(now, Is.GreaterThanOrEqualTo(seen));
                    seen = now;
                    walked += r == CounterAnswer.WalkedAway ? 1 : 0;
                    last += r == CounterAnswer.LastWord ? 1 : 0;
                }

                Assert.That(o.Rounds, Is.LessThanOrEqualTo(C.CounterRounds), "no se negocia para siempre");
                Assert.That(seen, Is.LessThanOrEqualTo(first * (1f + C.CounterRoomMax.Max()) + 10_000), "nadie pasa su límite");
                Assert.That(s.Counter(o, seen * 2), Is.EqualTo(s.Offers.Contains(o) ? CounterAnswer.Refused : CounterAnswer.Expired), "después de la última palabra no hay más");
            }

            Assert.That(last, Is.GreaterThan(5));
            Assert.That(walked, Is.GreaterThan(0), "a veces se van");
        }

        [Test]
        public void ACrazyAsk_MayEndTheTalks_AndUpsetsTheOneWhoWantedToLeave()
        {
            CareerSession s = NewSession();
            for (int buyer = 0; buyer < 25; buyer++)
            {
                PendingOffer o = Add(s, 0, buyer, stance: PlayerStance.WantsOut);
                PlayerCondition c = s.Data.Conditions[o.Offer.PlayerId];
                c.Morale = 60f;
                long ask = CareerSession.AmountOf(o) * 4;
                Assert.That(s.MoodFor(o, ask), Is.EqualTo(CounterMood.Risky), "se avisa antes");
                if (s.Counter(o, ask) == CounterAnswer.WalkedAway)
                {
                    Assert.That(s.Offers, Has.No.Member(o));
                    Assert.That(c.Morale, Is.LessThan(60f));
                    return;
                }
            }

            Assert.Fail("ningún club se levantó de la mesa");
        }

        [Test]
        public void TheAnswer_DoesNotChangeByLoadingAgain_AndTheTalksAreSaved()
        {
            CareerSession s = NewSession();
            PendingOffer o = Add(s, 1, 3);
            s.Counter(o, CareerSession.AmountOf(o) * 7 / 5);
            CareerSession again = Saved(s);
            if (!s.Offers.Contains(o))
            {
                Assert.That(again.Offers, Is.Empty);
                return;
            }

            PendingOffer read = again.Offers.Single(x => x.Offer.PlayerId == o.Offer.PlayerId);
            Assert.That((read.Offer.Fee, read.FirstAmount, read.Rounds, read.Final), Is.EqualTo((o.Offer.Fee, o.FirstAmount, o.Rounds, o.Final)));
            long ask = CareerSession.AmountOf(o) * 6 / 5;
            Assert.That(again.Counter(read, ask), Is.EqualTo(s.Counter(o, ask)));
            Assert.That(CareerSession.AmountOf(read), Is.EqualTo(CareerSession.AmountOf(o)));
        }

        [Test]
        public void OffersSavedBeforeThis_AreStillThere()
        {
            CareerSession s = NewSession();
            PendingOffer o = Add(s, 1, 3);
            CareerSession again = Saved(s, d => d.Ops.Blobs["offers"] = string.Join("|", d.Ops.Blobs["offers"].Split('|').Take(14)));
            PendingOffer read = again.Offers.Single();
            Assert.That((read.Offer.PlayerId, read.Offer.Fee, read.Rounds, read.Final), Is.EqualTo((o.Offer.PlayerId, o.Offer.Fee, 0, false)));
            Assert.That(again.CanCounter(read), Is.True);
        }

        [Test]
        public void ALoan_CanAskForMoreOfTheWage_UpToAll()
        {
            CareerSession s = NewSession();
            PendingOffer o = Add(s, 2, 4, DealKind.Loan, 0.5f);
            Assert.That(CareerSession.AmountOf(o), Is.EqualTo(50));
            Assert.That(s.NextAsk(o, 0, 1), Is.EqualTo(60));
            Assert.That(s.NextAsk(o, 100, 1), Is.EqualTo(100));
            s.Counter(o, 100);
            Assert.That(o.WageShare, Is.InRange(0.5f, 1f));
            PendingOffer full = Add(s, 3, 4, DealKind.Loan, 1f);
            Assert.That(s.CanCounter(full), Is.False, "ya paga todo");
            PendingOffer buy = Add(s, 4, 5, DealKind.LoanObligation);
            long fee = buy.PurchaseFee;
            s.Counter(buy, s.NextAsk(buy, 0, 1));
            Assert.That(buy.PurchaseFee, Is.GreaterThan(fee));
        }

        [Test]
        public void TheClubNeverPromisesWhatItDoesNotHave()
        {
            CareerSession s = NewSession();
            PendingOffer o = Add(s, 1, 6);
            long fee = o.Offer.Fee;
            s.Data.Finances[o.Offer.BuyerClubId].TransferBudget = fee + 10_000;
            s.Counter(o, fee * 6 / 5);
            Assert.That(o.Offer.Fee, Is.LessThanOrEqualTo(fee + 10_000));
        }

        [Test]
        public void AnOfferOnTheTable_CanAlwaysBeSigned()
        {
            int seen = 0;
            for (int seed = 1; seed <= 4; seed++)
            {
                CareerSession s = CareerSession.NewGame(CareerSessionTests.Argentina(), "Boca Juniors", 2026, seed, new CareerConfigs(), false, null, 20); // muchos extranjeros: el comprador necesita cupo
                foreach (Player p in s.Squad(s.Data.UserClubId).ToList())
                {
                    s.Data.Listings[p.Id] = new TransferListing { PlayerId = p.Id, ForSale = true };
                }

                for (int day = 0; day < 75; day++)
                {
                    if (s.AdvanceDay() == DayOutcome.UserMatchToday)
                    {
                        s.SimulateUserMatch();
                    }

                    foreach (PendingOffer o in s.Offers.Where(o => o.Kind == DealKind.Sale))
                    {
                        seen++;
                        Assert.That(s.Data.Finances[o.Offer.BuyerClubId].TransferBudget, Is.GreaterThanOrEqualTo(o.Offer.Fee), "semilla " + seed + ", día " + day + ": la oferta sigue en la mesa y el club ya no puede pagarla");
                        Assert.That(s.WouldBreakForeignQuota(s.Data.Players[o.Offer.PlayerId], o.Offer.BuyerClubId), Is.False, "semilla " + seed + ", día " + day + ": la oferta sigue en la mesa y el club ya no tiene cupo");
                    }
                }
            }

            Assert.That(seen, Is.GreaterThan(100));
        }

        [Test]
        public void AnOfferTheBuyerCannotKeep_IsWithdrawnTheNextDay_WithItsReason()
        {
            CareerSession s = NewSession();
            PendingOffer poor = Add(s, 2, 4), full = Add(s, 3, 5), fine = Add(s, 4, 6);
            s.Data.Finances[poor.Offer.BuyerClubId].TransferBudget = poor.Offer.Fee - 1;
            Player wanted = s.Data.Players[full.Offer.PlayerId];
            foreach (Player p in s.Squad(full.Offer.BuyerClubId).Append(wanted))
            {
                p.Nationality = "Uruguay";
            }

            s.AdvanceDay();
            Assert.That(s.Offers, Has.No.Member(poor).And.No.Member(full).And.Member(fine));
            Assert.That(s.Inbox.Chronological.Select(n => n.Key), Has.Member("news.offer_fell_budget").And.Member("news.offer_fell_quota"));
        }

        [Test]
        public void AskingAClubThatRanOutOfMoney_FindsNoOffer()
        {
            CareerSession s = NewSession();
            PendingOffer o = Add(s, 2, 4);
            long fee = o.Offer.Fee;
            s.Data.Finances[o.Offer.BuyerClubId].TransferBudget = fee - 1;
            Assert.That(s.Counter(o, fee * 11 / 10), Is.EqualTo(CounterAnswer.Expired), "no puede decir que la oferta queda como estaba y después no firmarla");
            Assert.That(s.Offers, Has.No.Member(o));
        }

        [Test]
        public void TheReview_PutsTheOfferInContext()
        {
            CareerSession s = NewSession();
            PendingOffer o = Add(s, 1, 6);
            o.Offer.Fee = o.Offer.Fee * 3 / 2;
            OfferReview r = s.Review(o);
            Assert.That(r.OverValue, Is.EqualTo(0.5f).Within(0.05f));
            Assert.That(r.SquadRank, Is.InRange(1, s.Squad(s.Data.UserClubId).Count()));
            Assert.That(r.PositionRank, Is.InRange(1, r.SquadRank));
            Assert.That(r.Wage, Is.GreaterThan(0));
            Assert.That(r.ContractYears, Is.GreaterThan(0));
        }
    }
}
