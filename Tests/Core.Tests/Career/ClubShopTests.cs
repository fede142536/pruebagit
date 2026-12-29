using System.IO;
using System.Linq;
using Football.Core.Career;
using Football.Core.Domain;
using Football.Core.Management;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>La tienda del club (D-353). Pedido: «el merchandising que figura en el presupuesto no veo la opción de crear algo que lo maneje».</summary>
    public sealed class ClubShopTests
    {
        private static CareerSession New()
        {
            CareerSession s = CareerSession.NewGame(CareerSessionTests.Argentina(), "Banfield", 2027, 5, new CareerConfigs(), false, null, 30);
            s.Data.Finances[s.Data.UserClubId].Cash = 100_000_000_000;
            return s;
        }

        private static void Pass(CareerSession s, int days)
        {
            System.DateTime end = s.Data.Today.AddDays(days);
            for (int i = 0; i < 3 * days && s.Data.Today < end; i++)
            {
                DayOutcome outcome = s.AdvanceDay();
                if (outcome == DayOutcome.UserMatchToday)
                {
                    s.SimulateUserMatch();
                }
                else if (outcome == DayOutcome.EventPending)
                {
                    s.ResolveEvent(0);
                }
            }
        }

        private static long Sold(CareerSession s) => s.Data.Finances[s.Data.UserClubId].Ledger.Where(e => e.Category == FinanceCategory.Merchandise).Sum(e => e.Amount);

        private static CareerSession Reload(CareerSession s)
        {
            s.SyncData();
            using (var buffer = new MemoryStream())
            {
                CareerFile.Write(buffer, s.Data);
                buffer.Position = 0;
                return new CareerSession(CareerFile.Read(buffer), new CareerConfigs());
            }
        }

        [Test]
        public void WithoutAShop_NothingIsSold_AndOnceItOpens_MoneyComesInEveryMonth()
        {
            CareerSession s = New();
            Pass(s, 35);
            Assert.That(Sold(s), Is.Zero);
            Assert.That(s.ContractWork(RemodelCategory.Shop, 1), Is.EqualTo(RemodelResult.Ok));
            Assert.That(s.WorksInProgress().Single().Kind, Is.EqualTo((int)RemodelCategory.Shop), "se ve en VER OBRAS");
            Pass(s, 7 * (s.WorkInfo(RemodelCategory.Shop, 1).MaxWeeks + 1));
            Assert.That(s.UserStadium.ShopLevel, Is.EqualTo(1));
            Pass(s, 35);
            Assert.That(Sold(s), Is.GreaterThanOrEqualTo(s.ShopSales(1)));
        }

        [Test]
        public void EachLevel_SellsMore_AndPaysItself_InUnderThreeYears()
        {
            CareerSession s = New();
            for (int level = 1; level <= 3; level++)
            {
                long more = s.ShopSales(level) - s.ShopSales(level - 1);
                Assert.That(more, Is.Positive);
                Assert.That(s.WorkInfo(RemodelCategory.Shop, level).Cost / more, Is.InRange(6, 60), $"meses que tarda en pagarse el nivel {level}");
            }
        }

        [Test]
        public void TheShop_AndItsWork_SurviveSaving()
        {
            CareerSession s = New();
            s.UserStadium.ShopLevel = 1;
            s.ContractWork(RemodelCategory.Shop, 2);
            Pass(s, 8);
            CareerSession back = Reload(s);
            Assert.That(back.UserStadium.ShopLevel, Is.EqualTo(1));
            Assert.That(back.UserStadium.ActiveWork(RemodelCategory.Shop).RemainingWeeks, Is.EqualTo(s.UserStadium.ActiveWork(RemodelCategory.Shop).RemainingWeeks));
        }

        [Test]
        public void ACareerFromBefore_KeepsTheShopThatCameWithTheServices_AndEarnsTheSame()
        {
            CareerSession s = New();
            s.UserStadium.ServicesLevel = 2;
            s.SyncData();
            s.Data.Ops.Blobs.Remove("shop.levels");
            CareerSession back = new CareerSession(s.Data, new CareerConfigs());
            Assert.That(back.UserStadium.ShopLevel, Is.EqualTo(2));
            Assert.That(back.CurrentShopSales, Is.EqualTo(back.Data.Finances[back.Data.UserClubId].Reputation * 4_000_000L));
        }

        [Test]
        public void TodaysServices_DoNotOpenAShopOnTheirOwn()
        {
            CareerSession s = New();
            Pass(s, 8);
            s.UserStadium.ServicesLevel = 3;
            Assert.That(Reload(s).UserStadium.ShopLevel, Is.Zero);
        }
    }
}
