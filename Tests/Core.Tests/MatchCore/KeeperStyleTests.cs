using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>Variedad de arqueros: colocación (líbero o de línea) y juego con los pies (distribución).</summary>
    public class KeeperStyleTests
    {
        private static MatchEngine WithKeeper(int goalkeeperPositioning)
        {
            MatchEngine e = MatchEngineTests.NewEngine(11);
            e.TestBeginOpenPlay();
            e.Teams[1].Players[0].Attr[AttributeId.GoalkeeperPositioning] = goalkeeperPositioning;
            return e;
        }

        [Test]
        public void KeeperWithGoodPositioning_StandsFurtherFromTheGoalLineThanOneWhoStaysOnIt()
        {
            float Depth(int positioning)
            {
                MatchEngine e = WithKeeper(positioning);
                MatchPlayer keeper = e.Teams[1].Players[0];
                Vec2 goal = e.Pitch.GoalCenter(e.Teams[1].DefendedEnd);
                e.TestPlaceBall(new Vec3(0f, 0f, 0f), Vec3.Zero, null);
                return Vec2.Distance(e.TestKeeperAnchor(keeper), goal);
            }

            Assert.That(Depth(95), Is.GreaterThan(Depth(10) + 0.5f), "el líbero sale más del arco");
        }

        [Test]
        public void KeeperWithGoodPositioning_ComesOutToCloseDownFromFurtherAway()
        {
            bool Rushes(int positioning)
            {
                MatchEngine e = WithKeeper(positioning);
                Vec2 goal = e.Pitch.GoalCenter(e.Teams[1].DefendedEnd);
                for (int i = 1; i < e.Teams[1].Players.Length; i++)
                {
                    e.TestPlace(e.Teams[1].Players[i], new Vec2(0f, 30f)); // ningún defensor entre el rival y el arco
                }

                float sign = goal.X > 0f ? 1f : -1f;
                MatchPlayer striker = e.Teams[0].Players[9];
                e.TestPlace(striker, new Vec2(goal.X - sign * 16f, 0f));
                e.TestGiveBall(striker);
                return e.TestOneOnOne(1);
            }

            Assert.That(Rushes(95), Is.True, "a 16 m un arquero líbero sale");
            Assert.That(Rushes(10), Is.False, "a 16 m uno de línea se queda");
        }

        [Test]
        public void KeeperPlaysWithTheFeetByDistribution_FieldPlayersByPassing()
        {
            MatchEngine e = MatchEngineTests.NewEngine(3);
            MatchPlayer keeper = e.Teams[0].Players[0];
            MatchPlayer mid = e.Teams[0].Players[5];
            keeper.Attr[AttributeId.Passing] = 5;
            keeper.Attr[AttributeId.Distribution] = 90;
            mid.Attr[AttributeId.Passing] = 80;
            mid.Attr[AttributeId.Distribution] = 5;
            Assert.That(MatchEngine.TestPassingSkill(keeper), Is.GreaterThan(0.8f));
            Assert.That(MatchEngine.TestPassingSkill(mid), Is.GreaterThan(0.75f));
        }
    }
}
