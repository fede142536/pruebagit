using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>El rival de la persona sale a jugar y reacciona a cómo viene el partido (D-262).</summary>
    public class RivalTests
    {
        private static MatchEngine Match(bool human, float theirPush, float ownPush, int humanGoals = 0, int difficulty = 2)
        {
            MatchEngine e = MatchEngineTests.NewEngine(7, awayDifficulty: difficulty);
            e.TestBeginOpenPlay();
            e.SetHuman(0, human);
            e.Teams[0].Stats.Goals = humanGoals;
            for (int i = 0; i < e.Config.TickRate * (e.Config.Ai.AdaptInterval + 1f); i++)
            {
                e.TestRivalPush(0, theirPush);
                e.TestRivalPush(1, ownPush);
                e.Tick();
                if (e.Phase != MatchPhase.Playing)
                {
                    e.TestBeginOpenPlay();
                }
            }

            return e;
        }

        [Test]
        public void ADominatedRival_GoesAllOut()
        {
            MatchEngine e = Match(true, 25f, 3f);
            Assert.That(e.RivalDrive, Is.GreaterThan(0.4f));
            Assert.That(e.Teams[1].Mentality, Is.EqualTo(Mentality.VeryAttacking));
        }

        [Test]
        public void AnEvenMatch_TheRivalComesOutToPlay()
        {
            MatchEngine e = Match(true, 8f, 8f);
            Assert.That(e.RivalDrive, Is.EqualTo(0f).Within(0.01f));
            Assert.That(e.Teams[1].Mentality, Is.EqualTo(Mentality.Attacking), "no espera atrás");
        }

        [Test]
        public void ARivalThatDominates_EasesOff()
        {
            MatchEngine e = Match(true, 3f, 25f);
            Assert.That(e.RivalDrive, Is.LessThan(-0.4f));
            Assert.That(e.Teams[1].Mentality, Is.EqualTo(Mentality.Balanced));
        }

        [Test]
        public void GoalsOfThePerson_MakeTheRivalReact_LessOnEasyDifficulties()
        {
            Assert.That(Match(true, 8f, 8f, humanGoals: 2).RivalDrive, Is.GreaterThan(0.4f));
            Assert.That(Match(true, 8f, 8f, humanGoals: 2, difficulty: 0).RivalDrive, Is.InRange(0.01f, 0.3f), "en principiante apenas reacciona");
        }

        [Test]
        public void WithoutAPerson_NothingChanges()
        {
            MatchEngine e = Match(false, 25f, 3f);
            Assert.That(e.RivalDrive, Is.Zero, "los partidos entre dos equipos de la máquina no se tocan");
            Assert.That(e.Teams[1].Mentality, Is.EqualTo(Mentality.Balanced));
        }
    }
}
