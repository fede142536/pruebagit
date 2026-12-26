using System.IO;
using Football.Core.Career;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Dificultad, duración y velocidad de los partidos de una carrera ya empezada: se cambian cuando se quiera y viajan en el guardado.</summary>
    public class CareerMatchOptionsTests
    {
        [Test]
        public void ACareerThatNeverTouchedThem_UsesTheGeneralOnes()
        {
            Assert.That(CareerSessionTests.NewCareer(5).MatchOptions, Is.Null);
        }

        [Test]
        public void TheyCanChangeAfterTheCareerStarted_AndAreSavedWithTheGame()
        {
            CareerSession s = CareerSessionTests.NewCareer(5);
            s.AdvanceDay();
            s.MatchOptions = new CareerMatchOptions(2, 1, 1).WithDifficulty(4).WithLength(2).WithSpeed(0);

            var file = new MemoryStream();
            CareerFile.Write(file, s.Data);
            file.Position = 0;
            var back = new CareerSession(CareerFile.Read(file), new CareerConfigs());

            Assert.That(back.MatchOptions, Is.EqualTo(new CareerMatchOptions(4, 2, 0)));
            back.MatchOptions = null;
            Assert.That(back.MatchOptions, Is.Null, "vuelven a valer las generales");
        }

        [TestCase("")]
        [TestCase("3")]
        [TestCase("3 1")]
        [TestCase("3 1 x")]
        [TestCase("3 -1 1")]
        [TestCase("3 1 1 1")]
        public void WhatCannotBeRead_FallsBackToTheGeneralOnes(string saved)
        {
            CareerSession s = CareerSessionTests.NewCareer(5);
            s.Data.Ops.Blobs["match"] = saved;
            Assert.That(s.MatchOptions, Is.Null);
        }
    }
}
