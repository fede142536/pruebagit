using Football.Core.Career;
using Football.Core.Common;
using NUnit.Framework;

namespace Football.Core.Tests
{
    /// <summary>Los números que lee el jugador siguen el idioma de la interfaz.</summary>
    [NonParallelizable]
    public class NumberTextTests
    {
        [TearDown]
        public void Restore() => NumberText.UseLanguage("en");

        [TestCase("es", "US$4,5 M", "$25.000 M", "$8.000")]
        [TestCase("en", "US$4.5 M", "$25,000 M", "$8,000")]
        public void Money_UsesTheSeparatorsOfTheLanguage(string language, string dollars, string pesos, string price)
        {
            NumberText.UseLanguage(language);
            Assert.That(CareerMoney.Compact(4_500_000_000, CareerMoney.Dollars, 1000), Is.EqualTo(dollars));
            Assert.That(CareerMoney.Compact(25_000_000_000, CareerMoney.Pesos, 1000), Is.EqualTo(pesos));
            Assert.That(CareerMoney.Price(8000, CareerMoney.Pesos, 1000), Is.EqualTo(price));
        }
    }
}
