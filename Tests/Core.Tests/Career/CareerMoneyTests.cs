using Football.Core.Career;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>La moneda de la carrera: formato de dólares y pesos, cotización y elección guardada con la partida.</summary>
    public class CareerMoneyTests
    {
        [TestCase(2_500_000_000L, "US$2.5 M")]
        [TestCase(250_000_000L, "US$250 K")]
        [TestCase(-250_000_000L, "-US$250 K")]
        [TestCase(1_240_000L, "US$1.2 K")]
        [TestCase(8_000L, "US$8")]
        public void Dollars_AreShownCompactly(long pesos, string expected)
        {
            Assert.That(CareerMoney.Compact(pesos, CareerMoney.Dollars, 1000L), Is.EqualTo(expected));
        }

        [Test]
        public void Pesos_KeepTheOldFormat()
        {
            Assert.That(CareerMoney.Compact(25_000_000L, CareerMoney.Pesos, 1000L), Is.EqualTo("$25 M"));
            Assert.That(CareerMoney.Price(8_000L, CareerMoney.Pesos, 1000L), Is.EqualTo("$8,000"));
        }

        [Test]
        public void TicketPrice_InDollarsKeepsTheCents()
        {
            Assert.That(CareerMoney.Price(12_500L, CareerMoney.Dollars, 1000L), Is.EqualTo("US$12.5"));
            Assert.That(CareerMoney.Price(8_000L, CareerMoney.Dollars, 1000L), Is.EqualTo("US$8"));
        }

        [Test]
        public void ANewCareer_StartsInDollars_AndTheChoiceIsSavedWithTheGame()
        {
            CareerSession s = CareerSessionTests.NewCareer(5);
            Assert.That(s.Currency, Is.EqualTo(CareerMoney.Dollars), "de fábrica son dólares");
            Assert.That(s.FormatMoney(2_500_000L * new CareerConfigs().Career.PesosPerDollar), Is.EqualTo("US$2.5 M"));

            s.Currency = "ars";
            Assert.That(s.Currency, Is.EqualTo(CareerMoney.Pesos));
            Assert.That(s.FormatMoney(25_000_000L), Is.EqualTo("$25 M"));

            string text = s.Data.Ops.Serialize();
            var restored = OperationsState.Parse(text);
            Assert.That(restored.Blobs["currency"], Is.EqualTo("ARS"), "la moneda viaja en el guardado");
            s.Currency = "euro";
            Assert.That(s.Currency, Is.EqualTo(CareerMoney.Dollars), "una moneda desconocida cae en la de fábrica");
        }
    }
}
