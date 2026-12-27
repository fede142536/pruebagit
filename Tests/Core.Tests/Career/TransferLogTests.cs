using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Football.Core.Career;
using Football.Core.Domain;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Historial del mercado: qué queda anotado, en qué ventana, qué suma y cómo sobrevive a guardar y a las partidas viejas (D-292).</summary>
    public class TransferLogTests
    {
        private static CareerSession InJanuary()
        {
            CareerSession s = CareerSession.NewGame(CareerSessionTests.Argentina(), "Rosario Central", 2027, 5, new CareerConfigs(), false, null, 30);
            s.Data.Today = new DateTime(2027, 1, 10);
            return s;
        }

        private static CareerSession Reload(CareerSession s)
        {
            s.SyncData();
            using var file = new MemoryStream();
            CareerFile.Write(file, s.Data);
            file.Position = 0;
            return new CareerSession(CareerFile.Read(file), new CareerConfigs());
        }

        private static Player Mine(CareerSession s) => s.Squad(s.Data.UserClubId).Where(p => p.Position != Position.Goalkeeper).OrderBy(p => p.Id).First();

        private static PendingOffer Offer(CareerSession s, Player p, DealKind kind, long fee)
        {
            int buyer = s.Data.Clubs.First(c => c.Id != s.Data.UserClubId).Id;
            s.Data.Finances[buyer].TransferBudget = Math.Max(s.Data.Finances[buyer].TransferBudget, fee * 3);
            var o = new PendingOffer
            {
                Received = s.Data.Today, Kind = kind, WageShare = 0.5f, Stance = PlayerStance.Open,
                Offer = new TransferOffer { PlayerId = p.Id, BuyerClubId = buyer, SellerClubId = s.Data.UserClubId, Fee = kind == DealKind.Sale ? fee : 0 }
            };
            ((List<PendingOffer>)s.Offers).Add(o);
            return o;
        }

        [Test]
        public void ASale_IsWrittenDown_WithTheDataOfThatDay_AndSurvivesSaving()
        {
            CareerSession s = InJanuary();
            Player p = Mine(s);
            int rating = s.VisibleRating(p), age = p.AgeOn(s.Data.Today);
            PendingOffer o = Offer(s, p, DealKind.Sale, 3_000_000);
            Assert.That(s.Accept(o, 0, 0f), Is.EqualTo(DealOutcome.Done));
            s = Reload(s);
            TransferLogEntry e = s.TransferLog.Single();
            Assert.That(e.Kind, Is.EqualTo(TransferLogKind.Sale));
            Assert.That(e.Mine, Is.EqualTo(-1), "se fue del club del usuario");
            Assert.That(e.Player, Is.EqualTo((p.FirstName + " " + p.LastName).Trim()));
            Assert.That((e.Rating, e.Age, e.Position), Is.EqualTo((rating, age, (Position?)p.Position)));
            Assert.That(e.Seller, Is.EqualTo("Rosario Central"));
            Assert.That(e.Buyer, Is.EqualTo(s.Data.Club(o.Offer.BuyerClubId).Name));
            Assert.That(e.Fee, Is.EqualTo(3_000_000));
        }

        [Test]
        public void TheBalance_AddsWhatCameInAndWhatWentOut_AndFindsTheMostExpensive()
        {
            CareerSession s = InJanuary();
            Player sold = Mine(s);
            s.Accept(Offer(s, sold, DealKind.Sale, 3_000_000), 0, 0f);
            Player lent = Mine(s);
            s.Accept(Offer(s, lent, DealKind.Loan, 0), 0, 0f);
            Player bought = s.Data.Players.Values.Where(x => x.ClubId > 0 && x.ClubId != s.Data.UserClubId && x.Contract != null && !s.IsForeign(x) && !s.IsInReserve(x.Id)
                && !s.IsRetiringThisSeason(x.Id)).OrderBy(x => x.Contract.ReleaseClause).ThenBy(x => x.Id).First();
            ClubFinances f = s.Data.Finances[s.Data.UserClubId];
            f.TransferBudget = f.Cash = 2_000_000_000;
            f.WeeklyWageBudget = long.MaxValue / 4;
            long clause = bought.Contract.ReleaseClause;
            Assert.That(s.PayReleaseClause(bought.Id), Is.True);

            TransferPeriod summer = s.PeriodOf(s.Data.Today);
            TransferBalance b = s.BalanceOf(summer);
            Assert.That((b.Arrivals, b.Departures), Is.EqualTo((1, 2)));
            Assert.That((b.Income, b.Spent, b.Net), Is.EqualTo((3_000_000L, clause, 3_000_000L - clause)));
            Assert.That(s.RecordDealOf(summer, true).PlayerId, Is.EqualTo(clause > 3_000_000 ? bought.Id : sold.Id));
            Assert.That(s.TransfersOf(summer, true).Single(e => e.PlayerId == lent.Id).Kind, Is.EqualTo(TransferLogKind.Loan));
        }

        [TestCase("2027-01-01", 2027, 1)]
        [TestCase("2027-02-28", 2027, 1)]
        [TestCase("2027-03-20", 2027, 1, TestName = "Marzo cuenta para el verano que cerró")]
        [TestCase("2027-06-10", 2027, 7, TestName = "Junio cuenta para el invierno que viene")]
        [TestCase("2027-08-31", 2027, 7)]
        [TestCase("2027-09-15", 2027, 7)]
        [TestCase("2027-12-20", 2028, 1, TestName = "Fin de año cuenta para el verano siguiente")]
        public void EveryDay_BelongsToTheNearestWindow(string day, int year, int month)
        {
            TransferPeriod p = InJanuary().PeriodOf(DateTime.Parse(day, System.Globalization.CultureInfo.InvariantCulture));
            Assert.That((p.Year, p.Month, p.IsWinter), Is.EqualTo((year, month, month == 7)));
        }

        [Test]
        public void ThePlayersReleasedByTheUser_AreWrittenDown()
        {
            CareerSession s = InJanuary();
            s.Data.Finances[s.Data.UserClubId].Cash = 2_000_000_000;
            Player p = s.Squad(s.Data.UserClubId).OrderBy(x => PlayerRatings.Overall(x.Attributes, x.Position)).First(x => x.Position != Position.Goalkeeper);
            Assert.That(s.ReleasePlayer(p.Id), Is.EqualTo(ReleaseCheck.Allowed));
            TransferLogEntry e = s.TransferLog.Single();
            Assert.That((e.Kind, e.Mine, e.Buyer), Is.EqualTo((TransferLogKind.Released, -1, string.Empty)));
        }

        [Test]
        public void AnOldSave_RebuildsTheHistoryFromItsNews()
        {
            CareerSession s = InJanuary();
            Player p = Mine(s);
            s.Accept(Offer(s, p, DealKind.Sale, 3_000_000), 0, 0f);
            s.Inbox.Post("news.ai_deal", "Juan Prueba", "Boca Juniors", "Racing Club", "US$1,2 M");
            s.SyncData();
            s.Data.Ops.Blobs.Remove("transferlog"); // como si la partida fuera de antes del historial
            using var file = new MemoryStream();
            CareerFile.Write(file, s.Data);
            file.Position = 0;
            var old = new CareerSession(CareerFile.Read(file), new CareerConfigs());

            Assert.That(old.TransferLog.Count, Is.EqualTo(2));
            TransferLogEntry mine = old.TransferLog.Single(e => e.Mine != 0), other = old.TransferLog.Single(e => e.Mine == 0);
            Assert.That((mine.PlayerId, mine.Fee, mine.Mine, mine.Seller), Is.EqualTo((p.Id, 3_000_000L, -1, "Rosario Central")));
            Assert.That((other.Player, other.Seller, other.Buyer, other.Fee), Is.EqualTo(("Juan Prueba", "Boca Juniors", "Racing Club", TransferLogEntry.UnknownFee)));
        }

        [Test]
        public void TheOldMarketsOfTheOthers_AreForgotten_ButNeverMine()
        {
            CareerSession s = InJanuary();
            var log = (List<TransferLogEntry>)s.TransferLog;
            for (int year = 1997; year < 2027; year++)
            {
                log.Add(new TransferLogEntry { Date = new DateTime(year, 1, 15), Player = "Mío", Mine = 1, Fee = 1 });
                log.Add(new TransferLogEntry { Date = new DateTime(year, 1, 20), Player = "Ajeno", Fee = 1 });
            }

            s = Reload(s);
            int keep = new CareerConfigs().Career.TransferLog.KeepPeriods;
            Assert.That(s.TransferLog.Count(e => e.Mine == 1), Is.EqualTo(30));
            Assert.That(s.TransferLog.Count(e => e.Mine == 0), Is.InRange(keep - 1, keep));
        }

        [Test]
        public void AWholeSeason_FillsTheMarketsWithDealsOfEveryClub_WithoutHeavySaves()
        {
            CareerSession s = CareerSession.NewGame(CareerSessionTests.Argentina(), "Rosario Central", 2027, 5, new CareerConfigs(), false, null, 30);
            for (int guard = 0; guard < 500 && s.Data.Season == 2027; guard++)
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
            }

            s.SyncData();
            string saved = s.Data.Ops.Blobs["transferlog"];
            TestContext.WriteLine($"{s.TransferLog.Count} movimientos, {saved.Length / 1024f:0.0} KB: " + string.Join(", ", s.TransferPeriods().Select(p => $"{p.Month}/{p.Year}={s.TransfersOf(p, false).Count}"))
                + " | " + string.Join(", ", s.TransferLog.GroupBy(e => e.Kind).Select(g => $"{g.Key} {g.Count()}")));
            Assert.That(s.TransfersOf(new TransferPeriod(2027, 7), false).Count(e => e.Kind == TransferLogKind.Sale), Is.GreaterThan(5), "los clubes de la computadora también compran");
            Assert.That(s.TransferLog.All(e => e.Player.Length > 0 && (e.Seller.Length > 0 || e.Buyer.Length > 0)), Is.True);
            Assert.That(saved.Length, Is.LessThan(60_000));
        }
    }
}
