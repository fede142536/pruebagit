using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>Instrucciones tácticas finas: ritmo, lado de ataque, contraataque, trampa del offside y pérdida de tiempo.</summary>
    public class InstructionsTests
    {
        private static void Set(MatchEngine e, int team, System.Action<TeamStyle> change)
        {
            change(e.Teams[team].BaseStyle);
            change(e.Teams[team].Style);
        }

        [Test]
        public void Tempo_ChangesTheDecisionIntervalInTheRightDirection()
        {
            MatchEngine e = MatchEngineTests.NewEngine(1);
            Set(e, 0, s => s.Tempo = 1f);
            Set(e, 1, s => s.Tempo = 0f);
            Assert.That(e.TestTempoScale(0), Is.LessThan(1f));
            Assert.That(e.TestTempoScale(1), Is.GreaterThan(1f));
        }

        [Test]
        public void HighTempo_PlaysMorePassesThanLowTempo()
        {
            int fast = 0, slow = 0;
            for (ulong seed = 1; seed <= 6; seed++)
            {
                MatchEngine a = MatchEngineTests.NewEngine(seed);
                Set(a, 0, s => s.Tempo = 1f);
                Set(a, 1, s => s.Tempo = 1f);
                MatchEngineTests.RunToEnd(a);
                fast += a.Teams[0].Stats.Passes + a.Teams[1].Stats.Passes;
                MatchEngine b = MatchEngineTests.NewEngine(seed);
                Set(b, 0, s => s.Tempo = 0f);
                Set(b, 1, s => s.Tempo = 0f);
                MatchEngineTests.RunToEnd(b);
                slow += b.Teams[0].Stats.Passes + b.Teams[1].Stats.Passes;
            }

            Assert.That(fast, Is.GreaterThan(slow), $"ritmo alto {fast} pases contra bajo {slow}");
        }

        [Test]
        public void AttackFocus_FavoursPassesToTheChosenSide()
        {
            MatchEngine e = MatchEngineTests.NewEngine(2);
            Vec2 left = new Vec2(10f, 20f), right = new Vec2(10f, -20f);
            // El equipo 0 ataca hacia +X: su derecha es −Y.
            Assert.That(e.TestRightSide(0, right), Is.GreaterThan(0f));
            Assert.That(e.TestRightSide(0, left), Is.LessThan(0f));
            // El equipo 1 ataca hacia −X: lo contrario.
            Assert.That(e.TestRightSide(1, right), Is.LessThan(0f));
        }

        [Test]
        public void CounterAttack_AddsDirectnessOnlyWhileTheTimerRuns()
        {
            int armed = 0;
            for (ulong seed = 1; seed <= 3; seed++)
            {
                MatchEngine e = MatchEngineTests.NewEngine(seed);
                Set(e, 0, s => s.CounterAttack = true);
                float baseline = e.Teams[0].Style.Directness;
                Assert.That(e.TestEffectiveDirectness(0), Is.EqualTo(baseline).Within(1e-5f));
                int guard = 0;
                while (!e.IsFinished && guard++ < 100000)
                {
                    e.Tick();
                    if (e.Teams[0].CounterTimer > 0f)
                    {
                        armed++;
                        Assert.That(e.TestEffectiveDirectness(0), Is.GreaterThan(baseline));
                        Assert.That(e.Teams[1].CounterTimer, Is.LessThanOrEqualTo(0f), "el rival no tiene la instrucción");
                        break;
                    }
                }
            }

            Assert.That(armed, Is.GreaterThan(0), "al recuperar el balón se activa el contraataque");
        }

        [Test]
        public void OffsideTrap_RaisesTheDefensiveLine()
        {
            MatchEngine e = MatchEngineTests.NewEngine(5);
            e.TestBeginOpenPlay();
            e.TestGiveBall(e.Teams[0].Players[9]);
            e.TestPlace(e.Teams[0].Players[9], new Vec2(5f, 0f)); // el balón no limita la línea del equipo 1
            float without = e.TestDefensiveLineDepth(1);
            Set(e, 1, s => s.OffsideTrap = true);
            float with = e.TestDefensiveLineDepth(1);
            Assert.That(float.IsNaN(without), Is.False);
            Assert.That(with, Is.GreaterThan(without + 1f), "la trampa sube la línea");
            Assert.That(with - without, Is.LessThanOrEqualTo(e.Config.Ai.OffsideTrapStep + 1e-4f));
        }

        [Test]
        public void TimeWasting_OnlyDelaysRestartsWhileWinning()
        {
            MatchEngine e = MatchEngineTests.NewEngine(7);
            Set(e, 0, s => s.TimeWasting = 1f);
            Assert.That(e.TestTimeWasteFactor(0), Is.EqualTo(1f), "empatando no pierde tiempo");
            e.Teams[0].Stats.Goals = 1;
            Assert.That(e.TestTimeWasteFactor(0), Is.EqualTo(e.Config.Coach.WasteTimeDelayFactor).Within(1e-5f));
            Assert.That(e.TestTimeWasteFactor(1), Is.EqualTo(1f), "el rival no la tiene");
            Set(e, 0, s => s.TimeWasting = 0.5f);
            Assert.That(e.TestTimeWasteFactor(0), Is.EqualTo(1f + (e.Config.Coach.WasteTimeDelayFactor - 1f) * 0.5f).Within(1e-5f));
        }
    }
}
