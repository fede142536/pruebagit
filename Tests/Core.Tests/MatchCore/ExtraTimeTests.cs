using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>Prórroga del motor en tiempo real: dos tiempos de 15 minutos cuando una eliminatoria termina empatada a los 90.</summary>
    public class ExtraTimeTests
    {
        [Test]
        public void ATiedKnockout_PlaysTwoExtraHalves_AndOnlyThoseThatTieWithoutItDont()
        {
            int tied = 0, decidedInExtra = 0, stillTied = 0;
            for (ulong seed = 1; seed <= 120 && tied < 12; seed++)
            {
                MatchEngine plain = MatchEngineTests.NewEngine(seed);
                MatchEngineTests.RunToEnd(plain);
                if (plain.Teams[0].Stats.Goals != plain.Teams[1].Stats.Goals)
                {
                    continue; // solo interesan los que empatan a los 90
                }

                MatchEngine e = MatchEngineTests.NewEngine(seed);
                e.ExtraTimeAllowed = true;
                MatchEngineTests.RunToEnd(e);
                tied++;
                Assert.That(e.ExtraTimePlayed, Is.True, "seed " + seed);
                Assert.That(e.Events.CountOf(MatchEventType.ExtraTimeStart), Is.EqualTo(1));
                Assert.That(e.Events.CountOf(MatchEventType.ExtraTimeHalf), Is.EqualTo(1));
                Assert.That(e.Events.CountOf(MatchEventType.FullTime), Is.EqualTo(1));
                Assert.That(e.Half, Is.EqualTo(4));
                Assert.That(e.PlayedMinute, Is.EqualTo(120f + e.FirstHalfAdded + e.SecondHalfAdded).Within(3.5f), "90 + 30 minutos, más el tiempo agregado de los dos tiempos reglamentarios");
                Assert.That(e.BuildReport().ExtraTime, Is.True);
                for (int i = 0; i < e.Events.Count; i++)
                {
                    Assert.That(e.Events[i].Half < 3 || e.Events[i].Minute >= 89.9f, Is.True, "los eventos de la prórroga van de 90 a 120");
                }

                if (e.EndedTied)
                {
                    stillTied++;
                }
                else
                {
                    decidedInExtra++;
                }
            }

            Assert.That(tied, Is.GreaterThan(3), "con 120 semillas hay empates a los 90");
            Assert.That(decidedInExtra + stillTied, Is.EqualTo(tied));
        }

        [Test]
        public void WithoutTheFlag_ATiedMatchEndsAfterNinetyMinutes_AsBefore()
        {
            for (ulong seed = 1; seed <= 120; seed++)
            {
                MatchEngine e = MatchEngineTests.NewEngine(seed);
                MatchEngineTests.RunToEnd(e);
                Assert.That(e.ExtraTimePlayed, Is.False);
                Assert.That(e.Half, Is.EqualTo(2));
                if (e.EndedTied)
                {
                    return;
                }
            }

            Assert.Fail("no hubo ningún empate en 120 partidos");
        }

        [Test]
        public void AWonMatch_NeverGoesToExtraTime_EvenWhenAllowed()
        {
            for (ulong seed = 1; seed <= 40; seed++)
            {
                MatchEngine e = MatchEngineTests.NewEngine(seed);
                e.ExtraTimeAllowed = true;
                MatchEngineTests.RunToEnd(e);
                if (e.ExtraTimePlayed)
                {
                    continue;
                }

                Assert.That(e.Teams[0].Stats.Goals, Is.Not.EqualTo(e.Teams[1].Stats.Goals), "si no hubo prórroga, alguien ganó a los 90");
            }
        }
    }
}
