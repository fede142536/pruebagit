using System.Linq;
using Football.Core.Career;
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
            Assert.That(budget, Is.EqualTo(35_000_000L * new CareerConfigs().Career.PesosPerUsd), "el archivo trae dólares: se pasan a pesos");

            Player star = s.Data.Players.Values.Where(p => p.ClubId.HasValue && p.ClubId != s.Data.UserClubId)
                .OrderByDescending(p => s.Market.Value(p, s.Data.Today)).First();
            long value = s.Market.Value(star, s.Data.Today);
            Assert.That(budget, Is.GreaterThan(value), "el presupuesto cubre al jugador más caro del juego");
            Assert.That(s.Data.Finances[s.Data.UserClubId].Cash, Is.GreaterThanOrEqualTo(budget), "la caja nunca es menos que el presupuesto de fichajes");
        }
    }
}
