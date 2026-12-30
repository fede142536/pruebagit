using System.IO;
using System.Linq;
using Football.Core.Career;
using Football.Core.Domain;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Consecuencias de administrar mal el club (D-364).</summary>
    public sealed class CareerDebtTests
    {
        private static CareerSession InTheRed(long cash, string club = "Boca Juniors")
        {
            CareerSession s = CareerSession.NewGame(CareerSessionTests.Argentina(), club, 2027, 5, new CareerConfigs());
            s.Data.Finances[s.Data.UserClubId].Cash = cash;
            return s;
        }

        private static string[] News(CareerSession s) => s.Inbox.Items.Select(n => n.Key).ToArray();

        [Test]
        public void EachWeekInTheRed_BringsTheNextConsequence()
        {
            CareerSession s = InTheRed(-1);
            var c = new DebtConfig();
            int me = s.Data.UserClubId, squad = s.Squad(me).Count;
            float popularity = s.Data.Manager.Popularity;
            s.TestDebtWeek();
            Assert.That(News(s), Does.Contain("news.debt_warning"));
            Assert.That(s.Data.Manager.Popularity, Is.LessThan(popularity));
            Assert.That(s.IsBannedFromSigning(me), Is.False, "la primera semana solo hay un aviso");
            float morale = s.Squad(me).Average(p => s.Data.Conditions[p.Id].Morale);
            while (s.DebtWeeks(me) < c.WagesWeek)
            {
                s.TestDebtWeek();
            }

            Assert.That(s.Squad(me).Average(p => s.Data.Conditions[p.Id].Morale), Is.LessThan(morale - 1f), "sueldos atrasados");
            while (s.DebtWeeks(me) < c.BanWeek)
            {
                s.TestDebtWeek();
            }

            Player target = s.Data.Players.Values.First(p => p.ClubId > 0 && p.ClubId != me && s.CheckOffer(p.Id, 1) != OfferBlock.NotForSale && s.CheckOffer(p.Id, 1) != OfferBlock.AlreadyAgreed);
            Assert.That(s.CheckOffer(target.Id, 1), Is.EqualTo(OfferBlock.Banned));
            Assert.That(News(s), Does.Contain("news.debt_ban"));
            while (s.DebtWeeks(me) < c.PointsWeek)
            {
                s.TestDebtWeek();
            }

            Assert.That(s.PointsDeducted(me), Is.EqualTo(c.Points));
            Assert.That(s.TournamentTable().Find(r => r.ClubId == me).Points, Is.EqualTo(-c.Points), "la quita está en la tabla");
            Assert.That(s.AnnualTable().Last().ClubId, Is.EqualTo(me), "y en la anual, que decide un descenso");
            Assert.That(s.HasDeductions, Is.True);
            s.Data.Manager.Popularity = 100f; // que no lo echen antes por la popularidad
            Player star = s.Squad(me).OrderByDescending(p => s.MarketValueOf(p)).First();
            for (int i = 0; i < c.SackWeek && !s.Data.Manager.Sacked; i++)
            {
                s.Data.Finances[me].Cash = -1;
                s.TestDebtWeek();
            }

            Assert.That(s.Data.Manager.Sacked, Is.True);
            Assert.That(News(s), Does.Contain("news.debt_sacked"));
            Assert.That(s.PointsDeducted(me), Is.LessThanOrEqualTo(c.MaxPoints));
            if (s.TransferWindowOpen)
            {
                Assert.That(News(s), Does.Contain("news.debt_sale"));
                Assert.That(s.Squad(me).Count, Is.LessThan(squad));
                Assert.That(star, Is.Not.Null);
            }
        }

        [Test]
        public void PayingTheDebt_LiftsTheBan_ButThePointsStayLost_AndItSurvivesSaving()
        {
            CareerSession s = InTheRed(-1);
            int me = s.Data.UserClubId;
            var c = new DebtConfig();
            while (s.DebtWeeks(me) < c.PointsWeek)
            {
                s.TestDebtWeek();
            }

            s.SyncData();
            var buffer = new MemoryStream();
            CareerFile.Write(buffer, s.Data);
            buffer.Position = 0;
            var loaded = new CareerSession(CareerFile.Read(buffer), new CareerConfigs());
            Assert.That(loaded.DebtOf(me), Is.EqualTo(DebtStage.Points));
            Assert.That(loaded.TournamentTable().Find(r => r.ClubId == me).Deducted, Is.EqualTo(c.Points));
            loaded.Data.Finances[me].Cash = 1_000_000;
            Assert.That(loaded.IsBannedFromSigning(me), Is.False, "con la caja en positivo se puede fichar enseguida");
            loaded.TestDebtWeek();
            loaded.TestDebtWeek();
            Assert.That(News(loaded), Does.Contain("news.debt_cleared"));
            Assert.That(loaded.PointsDeducted(me), Is.EqualTo(c.Points));
            Assert.That(loaded.DebtWeeks(me), Is.GreaterThan(0), "los antecedentes tardan en borrarse");
        }

        [Test]
        public void AHugeDebt_GoesTwiceAsFast()
        {
            CareerSession small = InTheRed(-1), huge = InTheRed(-900_000_000_000);
            small.TestDebtWeek();
            huge.TestDebtWeek();
            Assert.That(huge.DebtWeeks(huge.Data.UserClubId), Is.EqualTo(2 * small.DebtWeeks(small.Data.UserClubId)));
        }

        [Test]
        public void OtherClubs_LosePointsToo_AndTheRunningSaveLearnsTheNewDerbies()
        {
            CareerSession s = InTheRed(1_000_000_000);
            Club other = s.Data.Clubs.First(c => c.Id != s.Data.UserClubId);
            for (int i = 0; i < 8; i++)
            {
                s.Data.Finances[other.Id].Cash = -1;
                s.TestDebtWeek();
            }

            Assert.That(s.PointsDeducted(other.Id), Is.EqualTo(3));
            Assert.That(s.IsBannedFromSigning(other.Id), Is.True);

            int a = s.Data.Clubs.Find(c => c.Name == "Huracán").Id, b = s.Data.Clubs.Find(c => c.Name == "San Lorenzo").Id;
            s.Data.Rivalries.Clear();
            s.LearnRivalries(CareerSessionTests.Argentina().Rivalries);
            Assert.That(s.RivalryBetween(b, a), Is.EqualTo(RivalryLevel.Classic));
            int count = s.Data.Rivalries.Count;
            s.LearnRivalries(CareerSessionTests.Argentina().Rivalries);
            Assert.That(s.Data.Rivalries.Count, Is.EqualTo(count), "no se repiten");
        }
    }
}
