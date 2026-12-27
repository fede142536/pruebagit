using Football.Core.Common;
using NUnit.Framework;

namespace Football.Core.Tests.Common
{
    /// <summary>El regulador baja la carga gráfica cuando el dispositivo va lento de forma sostenida y la sube de a poco, sin oscilar ni reaccionar a un tirón aislado.</summary>
    public class PerformanceGovernorTests
    {
        private const float Frame30 = 1f / 30f, Slow = 0.05f;

        private static PerformanceGovernor Started(int step = 0, float target = 30f)
        {
            var g = new PerformanceGovernor { TargetFps = target };
            g.Reset(step);
            return g;
        }

        private static int Run(PerformanceGovernor g, float seconds, float frame)
        {
            int changes = 0;
            for (float t = 0f; t < seconds; t += frame)
            {
                if (g.Frame(frame))
                {
                    changes++;
                }
            }

            return changes;
        }

        private static PerformanceGovernor Warm(int step = 0, float target = 30f)
        {
            PerformanceGovernor g = Started(step, target);
            Run(g, 6.1f, 1f / target);
            return g;
        }

        [Test]
        public void SlowStart_IsIgnoredDuringWarmup()
        {
            PerformanceGovernor g = Started();
            Assert.That(Run(g, 5.5f, Slow), Is.EqualTo(0));
            Assert.That(g.Step, Is.EqualTo(0));
        }

        [Test]
        public void SustainedSlowness_LowersOneStepOnlyAfterTheDelay()
        {
            PerformanceGovernor g = Warm();
            Assert.That(Run(g, 2.5f, Slow), Is.EqualTo(0), "todavía no pasaron los segundos de lentitud");
            Assert.That(g.Step, Is.EqualTo(0));
            Assert.That(Run(g, 2f, Slow), Is.EqualTo(1), "el promedio suavizado tarda en cruzar el umbral: baja una sola vez");
            Assert.That(g.Step, Is.EqualTo(1));
        }

        [Test]
        public void KeepsLowering_ButNeverBeyondTheLastStep()
        {
            var config = new GovernorConfig();
            PerformanceGovernor g = Warm();
            Run(g, 60f, Slow);
            Assert.That(g.Step, Is.EqualTo(config.MaxStep));
        }

        [Test]
        public void AtTheTarget_ItNeverLowers_AndNeverRaisesAtFullQuality()
        {
            PerformanceGovernor g = Warm();
            Assert.That(Run(g, 120f, Frame30), Is.EqualTo(0));
            Assert.That(g.Step, Is.EqualTo(0));
        }

        [Test]
        public void IsolatedHitches_AreIgnored()
        {
            PerformanceGovernor g = Warm();
            for (int block = 0; block < 20; block++)
            {
                Run(g, 3f, Frame30);
                Assert.That(g.Frame(0.6f), Is.False, "un tirón de medio segundo no cuenta");
            }

            Assert.That(g.Step, Is.EqualTo(0));
        }

        [Test]
        public void OnTarget_RaisesOneStepAfterTheProbeDelay()
        {
            PerformanceGovernor g = Warm(2);
            Assert.That(Run(g, 38f, Frame30), Is.EqualTo(0), "todavía no pasaron los segundos de prueba");
            Assert.That(Run(g, 3f, Frame30), Is.EqualTo(1));
            Assert.That(g.Step, Is.EqualTo(1));
        }

        [Test]
        public void FailedUpgrade_LocksTheFloorAndIsNotRetried()
        {
            PerformanceGovernor g = Warm(2);
            Run(g, 41f, Frame30);
            Assert.That(g.Step, Is.EqualTo(1), "subió a prueba");
            Run(g, 4f, Slow);
            Assert.That(g.Step, Is.EqualTo(2), "la prueba fracasó: vuelve al escalón anterior");
            Assert.That(g.Floor, Is.EqualTo(2));
            Run(g, 300f, Frame30);
            Assert.That(g.Step, Is.EqualTo(2), "no vuelve a intentarlo");
        }

        [Test]
        public void SlownessLongAfterAnUpgrade_IsNotAFailedUpgrade()
        {
            PerformanceGovernor g = Warm(2);
            Run(g, 41f, Frame30);
            Assert.That(g.Step, Is.EqualTo(1));
            Run(g, 20f, Frame30);
            Run(g, 4f, Slow);
            Assert.That(g.Step, Is.EqualTo(2));
            Assert.That(g.Floor, Is.EqualTo(0), "pasó más de RelapseSeconds: se puede volver a probar");
        }

        [Test]
        public void TargetFps_ChangesWhatCountsAsSlow()
        {
            PerformanceGovernor at30 = Warm(0, 30f), at60 = Warm(0, 60f);
            Run(at30, 10f, 0.025f);
            Run(at60, 10f, 0.025f);
            Assert.That(at30.Step, Is.EqualTo(0), "40 FPS sobran para un objetivo de 30");
            Assert.That(at60.Step, Is.GreaterThan(0), "40 FPS no alcanzan para un objetivo de 60");
        }

        [Test]
        public void Reset_StartsAtTheGivenStep_AndClampsIt()
        {
            Assert.That(Started(3).Step, Is.EqualTo(3));
            Assert.That(Started(99).Step, Is.EqualTo(new GovernorConfig().MaxStep));
            Assert.That(Started(-4).Step, Is.EqualTo(0));
        }

        private static PerformanceGovernor Automatic(int step = 0)
        {
            PerformanceGovernor g = Started(step, 60f);
            g.FallbackFps = 30f;
            g.FallbackStep = 2;
            Run(g, 6.1f, 1f / 60f);
            return g;
        }

        [Test]
        public void Automatic_StaysFastWhileTheDeviceKeepsUp()
        {
            PerformanceGovernor g = Automatic();
            Assert.That(Run(g, 120f, 1f / 60f), Is.EqualTo(0));
            Assert.That(g.TargetFps, Is.EqualTo(60f));
            Assert.That(g.FellBack, Is.False);
        }

        [Test]
        public void Automatic_GivesUpSomeQualityBeforeTheRate()
        {
            PerformanceGovernor g = Automatic();
            for (float t = 0f; t < 60f && g.Step < 1; t += 0.025f)
            {
                g.Frame(0.025f); // 40 FPS con todo
            }

            Assert.That(g.Step, Is.EqualTo(1));
            Run(g, 30f, 1f / 60f); // con un escalón menos, llega
            Assert.That(g.FellBack, Is.False);
            Assert.That(g.TargetFps, Is.EqualTo(60f));
        }

        [Test]
        public void Automatic_SettlesForTheSteadyRateSoon_AndQualityComesBack()
        {
            PerformanceGovernor g = Automatic();
            float waited = 0f;
            while (!g.FellBack && waited < 60f)
            {
                g.Frame(0.025f);
                waited += 0.025f;
            }

            Assert.That(waited, Is.LessThan(12f), "no puede ir a los saltos medio partido antes de elegir");
            Assert.That(g.TargetFps, Is.EqualTo(30f));
            Assert.That(g.Step, Is.EqualTo(2));
            Run(g, 90f, Frame30);
            Assert.That(g.Step, Is.EqualTo(0), "a 30 le sobra: recupera la calidad");
            Assert.That(g.TargetFps, Is.EqualTo(30f), "no vuelve a probar 60 en el mismo partido");
        }

        [Test]
        public void WithoutAFallbackRate_TheRateNeverChanges()
        {
            PerformanceGovernor g = Warm(0, 60f);
            Run(g, 60f, Slow);
            Assert.That(g.TargetFps, Is.EqualTo(60f));
            Assert.That(g.FellBack, Is.False);
        }

        [Test]
        public void Reset_ForgetsThatItFellBack()
        {
            PerformanceGovernor g = Automatic(2);
            Run(g, 20f, 0.025f);
            Assert.That(g.FellBack, Is.True);
            g.Reset();
            Assert.That(g.FellBack, Is.False);
        }
    }
}
