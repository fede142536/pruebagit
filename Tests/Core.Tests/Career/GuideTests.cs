using System;
using System.IO;
using Football.Core.Career;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Guía del primer día.</summary>
    public class GuideTests
    {
        [Test]
        public void ANewCareer_ShowsTheGuideOnce_AndItEndsWhenEveryStepIsDone()
        {
            CareerSession s = CareerSessionTests.NewCareer();
            Assert.That(s.GuideActive, Is.True);
            Assert.That(s.TakeGuideIntro(), Is.True);
            Assert.That(s.TakeGuideIntro(), Is.False, "se presenta una sola vez");
            foreach (GuideStep step in Enum.GetValues(typeof(GuideStep)))
            {
                Assert.That(s.GuideActive, Is.True);
                Assert.That(s.GuideDone(step), Is.False);
                s.CompleteGuideStep(step);
                Assert.That(s.GuideDone(step), Is.True);
            }

            Assert.That(s.GuideActive, Is.False);
            Assert.That(Enum.GetValues(typeof(GuideStep)).Length, Is.EqualTo(CareerSession.GuideSteps));
        }

        [Test]
        public void TheProgressIsSaved_AndAnOldCareerHasNoGuide()
        {
            CareerSession s = CareerSessionTests.NewCareer();
            s.CompleteGuideStep(GuideStep.Training);
            string path = Path.Combine(Path.GetTempPath(), "guia" + Guid.NewGuid().ToString("N") + ".potrero");
            try
            {
                s.SyncData();
                CareerFile.Save(path, s.Data);
                var loaded = new CareerSession(CareerFile.Load(path), new CareerConfigs());
                Assert.That(loaded.GuideDone(GuideStep.Training), Is.True);
                Assert.That(loaded.GuideDone(GuideStep.Lineup), Is.False);
                loaded.Data.Ops.Blobs.Remove("guide");
                Assert.That(loaded.GuideActive, Is.False, "las partidas anteriores a la guía no la muestran");
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public void HidingTheGuide_IsPermanent()
        {
            CareerSession s = CareerSessionTests.NewCareer();
            s.HideGuide();
            Assert.That(s.GuideActive, Is.False);
            Assert.That(s.TakeGuideIntro(), Is.False);
        }
    }
}
