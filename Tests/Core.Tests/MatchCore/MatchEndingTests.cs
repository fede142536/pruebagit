using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>Cómo se cuenta el final de un partido: quién ganó, qué tuvo de especial y con qué ánimo quedó cada uno.</summary>
    public class MatchEndingTests
    {
        /// <summary>Un partido terminado con estos goles, dichos como «equipo, parte, minuto».</summary>
        private static MatchEnding End(bool knockout, RivalryLevel rivalry, int lead, params (int team, int half, float minute)[] goals)
        {
            MatchEngine e = SubstitutionTests.NewMatch(1);
            e.AggregateLead = lead;
            foreach ((int team, int half, float minute) in goals)
            {
                e.Teams[team].Stats.Goals++;
                e.Events.Add(new MatchEvent { Type = MatchEventType.Goal, Team = team, PlayerIndex = -1, Half = half, Minute = minute });
            }

            e.TestForceFinished();
            return MatchEnding.Read(e, knockout, rivalry);
        }

        private static MatchEnding End(params (int team, int half, float minute)[] goals) => End(false, RivalryLevel.None, 0, goals);

        private static void Check(MatchEnding end, int winner, EndingReason reason, EndingMood first, EndingMood second)
        {
            Assert.That((end.Winner, end.Reason, end.MoodOf(0), end.MoodOf(1)), Is.EqualTo((winner, reason, first, second)));
        }

        [Test]
        public void AnOrdinaryResult_IsAnOrdinaryEnding()
        {
            Check(End((0, 1, 20f), (0, 2, 60f)), 0, EndingReason.None, EndingMood.Win, EndingMood.Defeat);
            Check(End((1, 1, 20f)), 1, EndingReason.None, EndingMood.Defeat, EndingMood.Win);
            Check(End(), -1, EndingReason.None, EndingMood.Draw, EndingMood.Draw);
            Check(End((0, 1, 5f), (1, 2, 50f)), -1, EndingReason.None, EndingMood.Draw, EndingMood.Draw);
        }

        [Test]
        public void TheGoalThatDecides_CountsOnlyIfItComesAtTheDeath()
        {
            Check(End((0, 1, 5f), (1, 2, 50f), (0, 2, 92f)), 0, EndingReason.LastMinute, EndingMood.Epic, EndingMood.Bitter);
            Check(End((0, 2, 86f)), 0, EndingReason.LastMinute, EndingMood.Epic, EndingMood.Bitter);
            Check(End((0, 2, 84f)), 0, EndingReason.None, EndingMood.Win, EndingMood.Defeat);
            Check(End((0, 1, 5f), (0, 2, 91f)), 0, EndingReason.None, EndingMood.Win, EndingMood.Defeat); // ya ganaba: el segundo no lo decidió
            Check(End((0, 1, 5f), (0, 1, 9f), (1, 2, 93f)), 0, EndingReason.None, EndingMood.Win, EndingMood.Defeat); // el descuento tampoco
            Check(End((1, 1, 46f)), 1, EndingReason.None, EndingMood.Defeat, EndingMood.Win); // el agregado del primer tiempo no es el final
        }

        [Test]
        public void ALateEqualiser_IsAReliefForOneAndAPainForTheOther()
        {
            Check(End((1, 1, 30f), (0, 2, 94f)), -1, EndingReason.LastMinute, EndingMood.Relief, EndingMood.Defeat);
            Check(End((0, 1, 30f), (1, 2, 89f)), -1, EndingReason.LastMinute, EndingMood.Defeat, EndingMood.Relief);
        }

        [Test]
        public void ComebacksClassicsAndRouts_HaveTheirOwnEnding()
        {
            Check(End((1, 1, 5f), (1, 1, 12f), (0, 1, 30f), (0, 2, 55f), (0, 2, 70f)), 0, EndingReason.Comeback, EndingMood.Epic, EndingMood.Bitter);
            Check(End(false, RivalryLevel.Classic, 0, (1, 1, 30f)), 1, EndingReason.Classic, EndingMood.Bitter, EndingMood.Epic);
            Check(End(false, RivalryLevel.Rivalry, 0, (1, 1, 30f)), 1, EndingReason.None, EndingMood.Defeat, EndingMood.Win);
            Check(End(false, RivalryLevel.Classic, 0), -1, EndingReason.None, EndingMood.Draw, EndingMood.Draw);
            Check(End((0, 1, 5f), (0, 1, 12f), (0, 1, 30f), (0, 2, 55f)), 0, EndingReason.Rout, EndingMood.Win, EndingMood.Bitter);
        }

        [Test]
        public void InAKnockout_TheOneWhoGoesThroughWins()
        {
            Check(End(true, RivalryLevel.None, 0, (0, 1, 30f)), 0, EndingReason.Knockout, EndingMood.Epic, EndingMood.Bitter);
            Check(End(true, RivalryLevel.None, 2, (1, 1, 30f)), 0, EndingReason.Knockout, EndingMood.Epic, EndingMood.Bitter); // perdió la vuelta y pasó igual
            Check(End(true, RivalryLevel.None, -1, (0, 1, 30f), (0, 4, 119f)), 0, EndingReason.LastMinute, EndingMood.Epic, EndingMood.Bitter); // en la prórroga
            Check(End(false, RivalryLevel.None, 2, (1, 1, 30f)), 1, EndingReason.None, EndingMood.Defeat, EndingMood.Win); // sin eliminatoria, el global no cuenta
        }

        [Test]
        public void AShootout_IsDecidedByThePenalties()
        {
            MatchEngine e = SubstitutionTests.NewMatch(4);
            e.TestForceFinished();
            Assert.That(e.BeginShootout(null, null), Is.True);
            for (int i = 0; i < 200000 && !e.IsFinished; i++)
            {
                e.Tick();
            }

            MatchEnding end = MatchEnding.Read(e, true, RivalryLevel.Classic);
            Assert.That(end.Winner, Is.EqualTo(e.ShootoutGoals(0) > e.ShootoutGoals(1) ? 0 : 1));
            Assert.That(end.Reason, Is.EqualTo(EndingReason.Shootout));
            Assert.That((end.MoodOf(end.Winner), end.MoodOf(1 - end.Winner)), Is.EqualTo((EndingMood.Epic, EndingMood.Bitter)));
        }

        [Test]
        public void ReadingTheEnding_DoesNotTouchTheMatch()
        {
            MatchEngine e = SubstitutionTests.NewMatch(9);
            for (int i = 0; i < 3000; i++)
            {
                e.Tick();
            }

            ulong before = e.StateHash();
            MatchEnding.Read(e, true, RivalryLevel.Classic);
            Assert.That(e.StateHash(), Is.EqualTo(before));
        }
    }
}
