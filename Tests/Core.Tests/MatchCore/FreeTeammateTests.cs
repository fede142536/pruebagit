using System.Linq;
using System.Threading.Tasks;
using Football.Core.Common;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>La IA prefiere pasarle al compañero que está solo.</summary>
    public class FreeTeammateTests
    {
        private static (float rivalDistance, int passes) Measure(float weight)
        {
            const int matches = 60; // con 12 el ruido (±0,17 m) era casi tan grande como el efecto (0,3 m)
            var sums = new float[matches];
            var counts = new int[matches];
            Parallel.For(0, matches, seed =>
            {
                float sum = 0f;
                int passes = 0;
                MatchConfig cfg = new MatchConfig();
                cfg.Ai.FreeTeammateWeight = weight;
                MatchEngine e = MatchEngineTests.NewEngine(301UL + (ulong)seed, cfg: cfg);
                bool wasInFlight = false;
                for (int t = 0; t < 60 * 360; t++)
                {
                    e.Tick();
                    bool flying = e.TestPassInFlight && e.TestPassTarget != null;
                    if (flying && !wasInFlight)
                    {
                        MatchPlayer target = e.TestPassTarget;
                        sum += e.TestNearestOpponentDistance(target.Pos, target.Team);
                        passes++;
                    }

                    wasInFlight = flying;
                }

                sums[seed] = sum;
                counts[seed] = passes;
            });

            return (sums.Sum() / counts.Sum(), counts.Sum());
        }

        [Test]
        public void Ai_PassesToTeammatesWithMoreSpace_ThanWithoutThePreference()
        {
            (float without, int n0) = Measure(0f);
            (float with, int n1) = Measure(new MatchConfig().Ai.FreeTeammateWeight);
            TestContext.Out.WriteLine($"rival más cercano al receptor: sin preferencia {without:F2} m ({n0} pases), con {with:F2} m ({n1} pases)");
            Assert.That(with, Is.GreaterThan(without + 0.1f));
        }
    }
}
