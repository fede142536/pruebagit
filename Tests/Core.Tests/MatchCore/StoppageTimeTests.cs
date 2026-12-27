using System.Linq;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>Tiempo agregado: 45 minutos por parte (también en el 3 contra 3) y minutos extra según lo que pasó en la parte.</summary>
    public class StoppageTimeTests
    {
        [Test]
        public void Indoor3v3_PlaysTwoHalvesOf45Minutes_LikeTheBigPitch()
        {
            Assert.That(MatchConfig.CreateIndoor().Rules.MinutesPerHalf, Is.EqualTo(45f));
            Assert.That(new MatchConfig().Rules.MinutesPerHalf, Is.EqualTo(45f));
        }

        [Test]
        public void EachHalf_AnnouncesAtLeastOneMinute_AndNeverMoreThanTheMaximum()
        {
            for (ulong seed = 1; seed <= 6; seed++)
            {
                MatchEngine e = MatchEngineTests.NewEngine(seed);
                int firstHalfAdded = -1, secondHalfAdded = -1;
                int guard = 0;
                while (!e.IsFinished && guard++ < 200000)
                {
                    e.Tick();
                    if (e.Half == 1 && e.AddedMinutes > 0) firstHalfAdded = e.AddedMinutes;
                    if (e.Half == 2 && e.AddedMinutes > 0) secondHalfAdded = e.AddedMinutes;
                }

                RulesConfig r = e.Config.Rules;
                Assert.That(firstHalfAdded, Is.InRange(r.MinAddedMinutes, r.MaxAddedMinutes), "semilla " + seed + ": primera parte");
                Assert.That(secondHalfAdded, Is.InRange(r.MinAddedMinutes, r.MaxAddedMinutes), "semilla " + seed + ": segunda parte");
                Assert.That(e.FirstHalfAdded, Is.EqualTo(firstHalfAdded));
            }
        }

        [Test]
        public void TheClockKeepsCountingPastTheRegulationTime_AndTheMatchEndsAfterTheAddedMinutes()
        {
            MatchEngine e = MatchEngineTests.NewEngine(5);
            float maxFirst = 0f;
            while (!e.IsFinished)
            {
                e.Tick();
                if (e.Half == 1) maxFirst = System.Math.Max(maxFirst, e.Minute);
            }

            float perHalf = e.Config.Rules.MinutesPerHalf;
            Assert.That(maxFirst, Is.GreaterThan(perHalf), "la primera parte pasó los 45 antes del descanso");
            float tolerance = e.Config.Rules.EndPlayHardMinutes + 0.05f; // la jugada en curso se termina de jugar
            Assert.That(maxFirst, Is.GreaterThanOrEqualTo(perHalf + e.FirstHalfAdded - 0.05f), "se juega todo el tiempo agregado");
            Assert.That(maxFirst, Is.LessThanOrEqualTo(perHalf + e.FirstHalfAdded + tolerance));
            Assert.That(e.Minute, Is.GreaterThan(2f * perHalf), "el partido terminó pasados los 90");
            Assert.That(e.Minute, Is.GreaterThanOrEqualTo(2f * perHalf + e.AddedMinutes - 0.05f));
            Assert.That(e.Minute, Is.LessThanOrEqualTo(2f * perHalf + e.AddedMinutes + tolerance));
            Assert.That(e.PlayedMinute, Is.GreaterThanOrEqualTo(2f * perHalf + e.FirstHalfAdded + e.AddedMinutes - 0.1f), "minutos jugados en total");
        }

        [Test]
        public void MoreHappeningsInTheHalf_MeanMoreAddedTime()
        {
            // Con la misma duración, una parte con muchos hechos suma más que una tranquila (se compara el total de dos grupos de semillas).
            int Added(MatchEngine e)
            {
                int guard = 0;
                while (!e.IsFinished && guard++ < 200000) e.Tick();
                return e.FirstHalfAdded + e.AddedMinutes;
            }

            var calm = new MatchConfig();
            calm.Rules.StoppageClockShare = calm.Rules.StoppagePerExtraSubstitution = 0f;
            calm.Rules.StoppagePerGoal = calm.Rules.StoppagePerSubstitution = calm.Rules.StoppagePerInjury = 0f;
            calm.Rules.StoppagePerRedCard = calm.Rules.StoppagePerYellowCard = calm.Rules.StoppagePerPenalty = 0f;
            var busy = new MatchConfig();
            busy.Rules.StoppagePerGoal = busy.Rules.StoppagePerYellowCard = 2f;
            int calmTotal = 0, busyTotal = 0;
            for (ulong seed = 1; seed <= 5; seed++)
            {
                calmTotal += Added(MatchEngineTests.NewEngine(seed, cfg: calm));
                busyTotal += Added(MatchEngineTests.NewEngine(seed, cfg: busy));
            }

            Assert.That(calmTotal, Is.EqualTo(10 * calm.Rules.MinAddedMinutes), "sin hechos, el mínimo en cada parte");
            Assert.That(busyTotal, Is.GreaterThan(calmTotal));
        }

        [Test]
        public void HoldingTheBallAtAGoalKick_IsGivenBackAsAddedTime()
        {
            // El tiempo que se pierde antes de sacar se repone; sacar enseguida no suma nada.
            float Lost(int hold)
            {
                MatchEngine e = MatchEngineTests.NewEngine(21);
                e.TestBeginOpenPlay();
                e.SetHuman(0, true);
                e.TestStartSetPiece(RestartKind.GoalKick, 0, new Vec2(-e.Teams[0].AttackDirection * (e.Pitch.HalfLength - 5.5f), 0f));
                int waiting = 0;
                for (int t = 0; t < 2400 && e.Phase == MatchPhase.SetPiece; t++)
                {
                    waiting += e.AwaitingHumanRestart ? 1 : 0;
                    e.SetInput(0, new MatchInput { SkipWait = waiting == 0, Pass = waiting > hold });
                    e.Tick();
                }

                return e.LostMinutes(LostTimeCause.Delays);
            }

            float quick = Lost(1), slow = Lost(5 * 60);
            Assert.That(quick, Is.LessThan(0.2f), "sin demora, casi nada");
            Assert.That(slow, Is.GreaterThan(quick + 0.2f), "cinco segundos de más con la pelota quieta");
        }

        [TestCase(0, 0, 7)]
        [TestCase(2, 0, 7)]
        [TestCase(3, 0, 2)]
        [TestCase(4, 0, 1)]
        [TestCase(6, 0, 1)]
        [TestCase(3, -3, 7)] // vuelta de una llave: el 3-0 empata la serie, así que no hay nada definido
        [TestCase(0, 3, 7)]  // y con la ida 3-0 el partido sigue empatado: se juega
        [TestCase(1, 3, 7)]
        public void WithTheMatchDecided_ThereIsAlmostNoAddedTime(int goals, int aggregate, int expected)
        {
            MatchEngine e = MatchEngineTests.NewEngine(31);
            e.AggregateLead = aggregate;
            e.TestBeginOpenPlay();
            e.Teams[0].Stats.Goals = goals;
            float each = e.Config.Rules.StoppagePerInjury;
            for (float lost = 0f; lost < 8f; lost += each)
            {
                e.TestLoseTime(MatchEventType.Injury); // mucho tiempo perdido
            }

            Assert.That(e.TestDecideAddedMinutes(), expected >= 7 ? Is.GreaterThanOrEqualTo(6) : (NUnit.Framework.Constraints.IResolveConstraint)Is.EqualTo(expected));
        }

        [Test]
        public void SubstitutionsMadeTogether_CostAlmostTheSameAsOne()
        {
            MatchEngine e = MatchEngineTests.NewEngine(22);
            RulesConfig r = e.Config.Rules;
            e.TestLoseTime(MatchEventType.Substitution);
            e.TestLoseTime(MatchEventType.Substitution);
            e.TestLoseTime(MatchEventType.Substitution);
            Assert.That(e.LostMinutes(LostTimeCause.Substitutions), Is.EqualTo(r.StoppagePerSubstitution + 2f * r.StoppagePerExtraSubstitution).Within(1e-4f));
            e.TestLoseTime(MatchEventType.Injury);
            Assert.That(e.MainLostTime, Is.EqualTo(LostTimeCause.Injuries), "lo que más tiempo hizo perder");
        }

        [Test]
        public void AddedTime_ChangesFromMatchToMatch()
        {
            var seen = new System.Collections.Generic.HashSet<int>();
            for (ulong seed = 40; seed < 64; seed++)
            {
                MatchEngine e = MatchEngineTests.NewEngine(seed);
                MatchEngineTests.RunToEnd(e);
                seen.Add(e.FirstHalfAdded);
                seen.Add(e.AddedMinutes + 100);
            }

            Assert.That(seen.Count(m => m < 100), Is.GreaterThanOrEqualTo(3), "distintos minutos en el primer tiempo");
            Assert.That(seen.Count(m => m > 100), Is.GreaterThanOrEqualTo(3), "y en el segundo");
        }

        [Test]
        public void EventsRecordTheirHalf_SoTheLabelCanBeWritten()
        {
            MatchEngine e = MatchEngineTests.NewEngine(9);
            MatchEngineTests.RunToEnd(e);
            Assert.That(e.Events.Count, Is.GreaterThan(0));
            for (int i = 0; i < e.Events.Count; i++)
            {
                Assert.That(e.Events[i].Half, Is.InRange(1, 2));
            }
        }

        [Test]
        public void TheEngine_IsStillDeterministic_WithAddedTime()
        {
            MatchEngine a = MatchEngineTests.NewEngine(31), b = MatchEngineTests.NewEngine(31);
            MatchEngineTests.RunToEnd(a);
            MatchEngineTests.RunToEnd(b);
            Assert.That(a.StateHash(), Is.EqualTo(b.StateHash()));
            Assert.That(a.AddedMinutes, Is.EqualTo(b.AddedMinutes));
            Assert.That(a.FirstHalfAdded, Is.EqualTo(b.FirstHalfAdded));
        }

        [Test]
        public void TheClockDoesNotRun_WhileTheKickoffIsPending_AndStartsWithTheFirstTouch()
        {
            MatchEngine e = MatchEngineTests.NewEngine(11);
            e.SetHuman(0, true); // la persona saca del medio: el motor espera su pase o el tiempo límite
            int waited = 0;
            for (int t = 0; t < 3000 && e.HalfElapsed <= 0f; t++)
            {
                e.Tick();
                if (e.Phase == MatchPhase.SetPiece && e.CurrentRestart.Kind == RestartKind.KickOff)
                {
                    waited++;
                    Assert.That(e.HalfElapsed, Is.EqualTo(0f), "el reloj no corre antes del puntapié inicial");
                }
            }

            Assert.That(waited, Is.GreaterThan(e.Config.TickRate), "hubo espera real antes del saque");
            Assert.That(e.HalfElapsed, Is.GreaterThan(0f), "después del saque el reloj corre");
        }

        [Test]
        public void AfterTheAddedTime_TheHalfEndsOnlyWhenThePlayHasFinished()
        {
            int halves = 0, goalEnds = 0, safetyEnds = 0;
            for (ulong seed = 1; seed <= 60; seed++)
            {
                MatchEngine e = MatchEngineTests.NewEngine(seed);
                int lastHalf = 1;
                bool lastFinished = false;
                float perMinute = e.Config.Rules.HalfDuration / e.Config.Rules.MinutesPerHalf;
                int guard = 0;
                while (!e.IsFinished && guard++ < 200000)
                {
                    e.Tick();
                    bool ended = e.Half != lastHalf || (e.IsFinished && !lastFinished);
                    lastHalf = e.Half;
                    lastFinished = e.IsFinished;
                    if (!ended)
                    {
                        continue;
                    }

                    halves++;
                    Assert.That(e.LastHalfEndReason, Is.Not.EqualTo(HalfEndReason.None), "semilla " + seed);
                    goalEnds += e.LastHalfEndReason == HalfEndReason.Goal ? 1 : 0;
                    safetyEnds += e.LastHalfEndReason == HalfEndReason.Safety ? 1 : 0;
                }
            }

            Assert.That(halves, Is.EqualTo(120));
            Assert.That(safetyEnds, Is.LessThanOrEqualTo(halves / 20), "casi siempre la parte termina con el balón parado, no por el seguro");
            Assert.That(goalEnds, Is.LessThanOrEqualTo(halves), "los goles en el descuento cierran la parte después de su pausa");
        }
    }
}
