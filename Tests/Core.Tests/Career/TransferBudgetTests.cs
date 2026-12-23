using System.Linq;
using Football.Core.Career;
using Football.Core.Data;
using Football.Core.Domain;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>El presupuesto de fichajes del archivo (en dólares) alcanza a las escalas de valor del juego (en pesos).</summary>
    public class TransferBudgetTests
    {
        [Test]
        public void ABigClub_CanAffordTheAskingPriceOfAStarFromAnotherClub()
        {
            CareerSession s = CareerSession.NewGame(CareerSessionTests.Argentina(), "Boca Juniors", 2027, 9, new CareerConfigs(), false, null, 30);
            long budget = s.Data.Finances[s.Data.UserClubId].TransferBudget;
            Assert.That(budget, Is.EqualTo(35_000_000L * new CareerConfigs().Career.PesosPerDollar), "el archivo trae dólares: se pasan a pesos");

            Player star = s.Data.Players.Values.Where(p => p.ClubId.HasValue && p.ClubId != s.Data.UserClubId)
                .OrderByDescending(p => s.Market.Value(p, s.Data.Today)).First();
            long value = s.Market.Value(star, s.Data.Today);
            Assert.That(budget, Is.GreaterThan(value), "el presupuesto cubre al jugador más caro del juego");
            Assert.That(s.Data.Finances[s.Data.UserClubId].Cash, Is.GreaterThanOrEqualTo(budget), "la caja nunca es menos que el presupuesto de fichajes");
        }

        [Test]
        public void TheClubValue_IsInPesos_AndOldSavesAreConvertedOnlyOnce()
        {
            var configs = new CareerConfigs();
            CareerSession s = CareerSession.NewGame(CareerSessionTests.Argentina(), "Boca Juniors", 2027, 9, configs, false, null, 30);
            const long dollars = 336_000_000L;
            long pesos = dollars * configs.Career.PesosPerDollar;
            ClubInfo info = s.Data.ClubInfos[s.Data.UserClubId];
            Assert.That(info.ClubValue, Is.EqualTo(pesos));
            Assert.That(s.FormatMoney(info.ClubValue), Is.EqualTo(CareerMoney.Compact(dollars, CareerMoney.Dollars, 1L)), "en pantalla se ve lo mismo que en el archivo");
            Assert.That(s.Data.ClubInfos.Values.All(c => c.ClubValue >= configs.Career.MinClubValuePesos), Is.True, "ningún valor en pesos se confunde con dólares");

            info.ClubValue = dollars; // como lo guardaban las partidas anteriores
            var reopened = new CareerSession(s.Data, configs);
            Assert.That(info.ClubValue, Is.EqualTo(pesos));
            _ = new CareerSession(reopened.Data, configs);
            Assert.That(info.ClubValue, Is.EqualTo(pesos), "no se convierte dos veces");
        }

        [Test]
        public void TheUser_CannotSpendOnTransfersMoreThanTheCashOfTheClub()
        {
            CareerSession s = CareerSessionTests.NewCareer(77);
            ClubFinances f = s.Data.Finances[s.Data.UserClubId];
            Player target = s.Data.Players.Values.First(p => p.ClubId.HasValue && p.ClubId != s.Data.UserClubId && s.CheckOffer(p.Id, 1_000_000) == OfferBlock.None);
            const long fee = 1_000_000_000;
            f.TransferBudget = fee * 10;
            f.Cash = fee * 10;
            Assert.That(s.CheckOffer(target.Id, fee), Is.EqualTo(OfferBlock.None));
            f.Cash = fee / 2;
            Assert.That(s.CheckOffer(target.Id, fee), Is.EqualTo(OfferBlock.OverBudget), "hay presupuesto, pero no plata");
            Assert.That(s.SpendableOnTransfers(s.Data.UserClubId), Is.EqualTo(f.Cash));
            f.Cash = -fee;
            Assert.That(s.SpendableOnTransfers(s.Data.UserClubId), Is.Zero, "en deuda no se ficha");
        }
    }
}
