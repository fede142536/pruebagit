using System.Linq;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>La IA refuerza la banda por la que más la atacan, y el informe dice por dónde se atacó y desde dónde se remató.</summary>
    public class WingAdaptationTests
    {
        private static void Attacks(MatchEngine e, float left, float centre, float right)
        {
            e.Teams[0].RecentAttack[0] = left;
            e.Teams[0].RecentAttack[1] = centre;
            e.Teams[0].RecentAttack[2] = right;
            e.TestAdaptWing(1);
        }

        [Test]
        public void AttackingAlwaysOnOneWing_MakesTheAiCloseIt_AndMixingItUpUndoesIt()
        {
            MatchEngine e = MatchEngineTests.NewEngine(11);
            e.SetHuman(0, true);
            Attacks(e, 0f, 1f, 5f);
            Assert.That(e.Teams[1].WingGuard, Is.EqualTo(0), "con pocos ataques no saca conclusiones");
            Attacks(e, 4f, 10f, 26f);
            Assert.That(e.Teams[1].WingGuard, Is.EqualTo(1));
            Assert.That(e.Events.CountOf(MatchEventType.WingReinforced, 1), Is.EqualTo(1));
            Attacks(e, 4f, 10f, 26f);
            Assert.That(e.Events.CountOf(MatchEventType.WingReinforced, 1), Is.EqualTo(1), "se avisa una sola vez");
            Attacks(e, 13f, 14f, 13f);
            Assert.That(e.Teams[1].WingGuard, Is.EqualTo(0));
            Attacks(e, 26f, 10f, 4f);
            Assert.That(e.Teams[1].WingGuard, Is.EqualTo(-1));
        }

        [Test]
        public void WithoutAPerson_TheAiDoesNotTouchItsWings()
        {
            MatchEngine e = MatchEngineTests.NewEngine(12);
            Attacks(e, 0f, 0f, 60f);
            Assert.That(e.Teams[1].WingGuard, Is.EqualTo(0));
        }

        [Test]
        public void TheReinforcedSide_IsTheOneBeingAttacked([Values(0, 1)] int defending, [Values(-1, 1)] int guard)
        {
            MatchEngine e = MatchEngineTests.NewEngine(13);
            TeamState team = e.Teams[defending], attacker = e.Teams[1 - defending];
            MatchPlayer middle = team.Players[team.Players.Length - 1];
            float before = e.TestAnchor(middle, false).Y;
            team.WingGuard = guard;
            float moved = e.TestAnchor(middle, false).Y - before;
            float towardsAttackersRight = -moved * attacker.AttackDirection;
            Assert.That(towardsAttackersRight * guard, Is.GreaterThan(1f));
            float attacking = e.TestAnchor(middle, true).Y;
            team.WingGuard = 0;
            Assert.That(e.TestAnchor(middle, true).Y, Is.EqualTo(attacking), "con el balón no cambia nada");
        }

        [Test]
        public void RepeatedCentralAttacks_NarrowDefenceOnlyWhileBallIsCentral()
        {
            MatchEngine e = MatchEngineTests.NewEngine(15);
            e.SetHuman(0, true);
            MatchPlayer p = e.Teams[1].Players.OrderByDescending(x => System.Math.Abs(e.TestAnchor(x, false).Y)).First();
            float start = System.Math.Abs(e.TestAnchor(p, false).Y);
            float withBall = e.TestAnchor(p, true).Y;
            Attacks(e, 0, 60, 0);
            Assert.That(System.Math.Abs(e.TestAnchor(p, false).Y), Is.LessThan(start));
            Assert.That(e.TestAnchor(p, true).Y, Is.EqualTo(withBall));
            e.Ball.Pos.Y = e.Pitch.HalfWidth;
            float wide = e.TestAnchor(p, false).Y;
            Attacks(e, 20, 20, 20);
            Assert.That(e.TestAnchor(p, false).Y, Is.EqualTo(wide));
        }

        [Test]
        public void TheReport_SaysWhereTheAttacksAndShotsCameFrom()
        {
            MatchEngine e = MatchEngineTests.NewEngine(14);
            while (!e.IsFinished)
            {
                e.Tick();
            }

            MatchReport r = e.BuildReport();
            Assert.That(r.Teams.Sum(t => t.AttackZones.Sum()), Is.GreaterThan(500));
            Assert.That(r.Shots, Is.Not.Empty);
            foreach (ShotRecord s in r.Shots)
            {
                Assert.That(s.Located, Is.True);
                Assert.That(s.Along, Is.InRange(0.4f, 1f), "se remata en campo rival");
                Assert.That(s.Side, Is.InRange(-1f, 1f));
                float dx = (1f - s.Along) * 2f * e.Pitch.HalfLength, dy = s.Side * e.Pitch.HalfWidth;
                Assert.That(System.MathF.Sqrt(dx * dx + dy * dy), Is.EqualTo(s.Distance).Within(0.5f), "el lugar coincide con la distancia");
            }
        }
    }
}
