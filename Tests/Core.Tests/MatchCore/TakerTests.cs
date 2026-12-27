using System;
using System.Linq;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>Quién patea (el que eligió el DT) y desde dónde: detrás de la pelota, de frente a ella (D-276, D-277).</summary>
    public class TakerTests
    {
        private static MatchEngine SetPiece(ulong seed, RestartKind kind, float fromGoal, float side, bool human = false)
        {
            MatchEngine e = MatchEngineTests.NewEngine(seed);
            e.TestBeginOpenPlay();
            e.SetHuman(0, human);
            float dir = e.Teams[0].AttackDirection;
            e.TestStartSetPiece(kind, 0, kind == RestartKind.Corner ? new Vec2(dir * e.Pitch.HalfLength, side * e.Pitch.HalfWidth) : new Vec2(dir * (e.Pitch.HalfLength - fromGoal), side));
            return e;
        }

        [TestCase(55f, 10f)]
        [TestCase(70f, -20f)]
        [TestCase(26f, 8f)]
        public void TheFreeKickTaker_StandsBehindTheBall_LookingWhereHeKicks(float fromGoal, float side)
        {
            const int n = 40;
            int wrong = 0;
            for (ulong seed = 1; seed <= n; seed++)
            {
                MatchEngine e = SetPiece(seed, RestartKind.FreeKick, fromGoal, side);
                Vec2 at = e.CurrentRestart.Position, from = default;
                float heading = 0f;
                for (int i = 0; i < 1500 && e.Phase == MatchPhase.SetPiece; i++)
                {
                    from = e.Taker.Pos;
                    heading = e.Taker.Heading;
                    e.Tick();
                }

                Assert.That(e.Phase, Is.EqualTo(MatchPhase.Playing), "se sacó");
                float way = e.Ball.Vel.Horizontal.Angle;
                bool behind = MathF.Abs(MathUtil.AngleDiff((at - from).Angle, way)) < MathF.PI / 3f;
                bool facing = MathF.Abs(MathUtil.AngleDiff(heading, way)) < MathF.PI / 3f;
                wrong += behind && facing ? 0 : 1;
            }

            Assert.That(wrong, Is.LessThanOrEqualTo(n * 8 / 100), "antes, en la mitad de los tiros libres lejanos el pateador quedaba delante de la pelota");
        }

        [Test]
        public void TheKickOffTaker_NeverWalksOverTheBall_AndPassesBackFacingHisTeam([Values(1UL, 2UL, 3UL)] ulong seed, [Values(0, 1)] int team, [Values] bool human)
        {
            MatchEngine e = MatchEngineTests.NewEngine(seed);
            e.SetHuman(0, human);
            for (int half = 0; half < 2; half++)
            {
                e.TestKickoff(team); // el segundo, después de otro saque: no le queda nada anotado del anterior
                float dir = e.Teams[team].AttackDirection;
                MatchPlayer taker = e.Taker;
                bool sent = false;
                for (int i = 0; i < 900 && e.Phase == MatchPhase.SetPiece; i++)
                {
                    Assert.That(taker.Pos.Length, Is.GreaterThan(0.45f), "no camina por encima de la pelota");
                    Assert.That(taker.Pos.X * dir, Is.GreaterThan(-0.1f), "queda del lado del rival, no detrás de la pelota de espaldas a los suyos");
                    e.SetInput(0, new MatchInput { Pass = e.AwaitingHumanRestart && !sent && i > 120 });
                    sent |= e.AwaitingHumanRestart && i > 120;
                    e.Tick();
                }

                Assert.That(e.Phase, Is.EqualTo(MatchPhase.Playing), "se sacó");
                Assert.That(e.Ball.Vel.X * dir, Is.LessThan(0.5f), "la pelota va para atrás o al costado");
                Vec2 way = e.Ball.Vel.Horizontal.Normalized;
                Assert.That(Vec2.Dot(Vec2.FromAngle(taker.Heading), way), Is.GreaterThan(0.5f), "la patea hacia donde mira");
            }
        }

        [Test]
        public void WhilePersonAims_TheTakerWalksAroundTheBall_AndNeverOverIt()
        {
            MatchEngine e = SetPiece(3, RestartKind.FreeKick, 60f, 0f, true);
            e.Config.Rules.HumanRestartTimeout = 60f; // para probar varios lados seguidos
            for (int i = 0; i < 900 && !e.AwaitingHumanRestart; i++)
            {
                e.Tick();
            }

            Vec2 ball = e.CurrentRestart.Position, before = e.Taker.Pos;
            foreach (float aim in new[] { 0.6f, 2.4f, -1.9f, 0f })
            {
                for (int i = 0; i < 150; i++)
                {
                    e.SetInput(0, new MatchInput { Move = Vec2.FromAngle(aim) });
                    e.Tick();
                    Assert.That(Vec2.Distance(e.Taker.Pos, ball), Is.GreaterThan(0.45f), "no pisa la pelota");
                    Assert.That(Vec2.Distance(e.Taker.Pos, before), Is.LessThan(0.12f), "camina, no salta");
                    before = e.Taker.Pos;
                }

                Assert.That(MathF.Abs(MathUtil.AngleDiff((ball - e.Taker.Pos).Angle, aim)), Is.LessThan(0.3f), "quedó detrás de la pelota para ese lado");
                Assert.That(MathF.Abs(MathUtil.AngleDiff(e.Taker.Heading, aim)), Is.LessThan(0.35f), "y mirando para allá");
            }
        }

        [TestCase(RestartKind.Corner, TakerDuty.Corners)]
        [TestCase(RestartKind.FreeKick, TakerDuty.FreeKicks)]
        [TestCase(RestartKind.Penalty, TakerDuty.Penalties)]
        public void TheChosenTaker_Takes_AndIfHeIsNotOnThePitch_TheNextOne(RestartKind kind, TakerDuty duty)
        {
            MatchEngine e = MatchEngineTests.NewEngine(5);
            MatchPlayer first = e.Teams[0].Players[2], second = e.Teams[0].Players[5];
            e.SetTakers(0, duty, new[] { 9999, first.PlayerId, second.PlayerId });
            Assert.That(e.TakerFor(0, duty), Is.SameAs(first), "9999 no está en la cancha");
            e.TestBeginOpenPlay();
            float dir = e.Teams[0].AttackDirection;
            var at = kind == RestartKind.Corner ? new Vec2(dir * e.Pitch.HalfLength, e.Pitch.HalfWidth) : new Vec2(dir * (e.Pitch.HalfLength - (kind == RestartKind.Penalty ? 11f : 24f)), 0f);
            e.TestStartSetPiece(kind, 0, at);
            Assert.That(e.Taker, Is.SameAs(first));
            first.SentOff = true;
            Assert.That(e.TakerFor(0, duty), Is.SameAs(second));
            e.SetTakers(0, duty, null);
            MatchPlayer best = e.TakerFor(0, duty);
            float Quality(MatchPlayer p) => duty == TakerDuty.Corners ? p.Skill(AttributeId.Crossing)
                : duty == TakerDuty.FreeKicks ? p.Skill(AttributeId.Shooting) : p.Skill(AttributeId.Finishing) + p.Skill(AttributeId.Composure);
            Assert.That(e.Teams[0].Players.Skip(1).Where(p => !p.SentOff).All(p => Quality(p) <= Quality(best)), Is.True, "automático: el mejor");
        }

        [Test]
        public void TheOrderOfTakers_StartsWithTheChosenOnes_AndChoosingAnotherDoesNotForgetThem()
        {
            MatchEngine e = MatchEngineTests.NewEngine(5);
            MatchPlayer a = e.Teams[0].Players[2], b = e.Teams[0].Players[5], c = e.Teams[0].Players[8];
            Assert.That(e.TakerOrder(0, TakerDuty.Corners).Count, Is.EqualTo(10), "los de campo");
            Assert.That(e.TakerOrder(0, TakerDuty.Corners)[0], Is.SameAs(e.TakerFor(0, TakerDuty.Corners)));
            e.SetTakers(0, TakerDuty.Corners, new[] { a.PlayerId, 9999, b.PlayerId });
            e.SetTakers(0, TakerDuty.Corners, new[] { c.PlayerId });
            Assert.That(e.Teams[0].Takers[(int)TakerDuty.Corners], Is.EqualTo(new[] { c.PlayerId, a.PlayerId, 9999, b.PlayerId }), "9999 está en el banco: si entra, sigue contando");
            a.SentOff = true;
            var order = e.TakerOrder(0, TakerDuty.Corners);
            Assert.That(order.Take(2), Is.EqualTo(new[] { c, b }));
            Assert.That(order.Count, Is.EqualTo(9), "el expulsado no patea");
            Assert.That(order.Distinct().Count(), Is.EqualTo(9));
        }

        [Test]
        public void AFreeKickFarFromGoal_IsTakenByTheNearest_WhoeverWasChosen()
        {
            MatchEngine e = MatchEngineTests.NewEngine(5);
            e.TestBeginOpenPlay();
            MatchPlayer chosen = e.Teams[0].Players[9];
            e.SetTakers(0, TakerDuty.FreeKicks, new[] { chosen.PlayerId });
            var at = new Vec2(-e.Teams[0].AttackDirection * 30f, 0f);
            e.TestPlace(chosen, new Vec2(e.Teams[0].AttackDirection * 40f, 0f));
            e.TestPlace(e.Teams[0].Players[3], at + new Vec2(1.5f, 0f));
            e.TestStartSetPiece(RestartKind.FreeKick, 0, at);
            Assert.That(e.Taker, Is.SameAs(e.Teams[0].Players[3]));
        }

        [TestCase(RestartKind.Corner)]
        [TestCase(RestartKind.FreeKick)]
        public void ThePerson_CanChangeTheTaker_WhileTheBallWaits(RestartKind kind)
        {
            MatchEngine e = SetPiece(8, kind, 24f, 6f, true);
            Assert.That(e.NextTaker(0), Is.False, "todavía no salió la pelota o no terminó la protesta");
            for (int i = 0; i < 900 && !e.AwaitingHumanRestart; i++)
            {
                e.Tick();
            }

            Assert.That(e.CanChangeTaker(1), Is.False, "el rival no");
            var seen = new System.Collections.Generic.HashSet<MatchPlayer> { e.Taker };
            for (int k = 0; k < 9; k++)
            {
                MatchPlayer old = e.Taker;
                int cuts = e.CutCount;
                Assert.That(e.NextTaker(0), Is.True);
                Assert.That(e.Taker, Is.Not.SameAs(old));
                Assert.That(e.Teams[0].Controlled, Is.SameAs(e.Taker), "la persona maneja al que patea");
                Assert.That(e.CutCount, Is.EqualTo(cuts + 1));
                Assert.That(Vec2.Distance(e.Taker.Pos, e.CurrentRestart.Position), Is.LessThan(e.FreeKickToTake(0) ? 4f : 1.2f), "ya está en la pelota, o donde empieza la carrera si va a patear al arco");
                Assert.That(Vec2.Distance(old.Pos, e.CurrentRestart.Position), Is.GreaterThan(1.2f), "el otro le dejó el lugar");
                seen.Add(e.Taker);
                for (int i = 0; i < 20; i++)
                {
                    e.Tick();
                }
            }

            Assert.That(seen.Count, Is.EqualTo(10), "pasa por los diez de campo");
            TakerDuty duty = kind == RestartKind.Corner ? TakerDuty.Corners : TakerDuty.FreeKicks;
            MatchPlayer last = e.Taker;
            Assert.That(e.TakerFor(0, duty), Is.SameAs(last), "queda para las próximas");
            e.SetInput(0, new MatchInput { Pass = true, PassPower = 0.5f });
            for (int i = 0; i < 400 && e.Phase == MatchPhase.SetPiece; i++)
            {
                e.Tick();
                e.SetInput(0, default);
            }

            Assert.That(e.Phase, Is.EqualTo(MatchPhase.Playing), "y patea");
        }

        [Test]
        public void AtAGoalKick_NobodyFromTheOtherTeamIsLeftInTheArea_AndEveryoneIsInPlace()
        {
            int kicks = 0;
            for (ulong seed = 1; seed <= 25; seed++)
            {
                MatchEngine e = MatchEngineTests.NewEngine(seed);
                e.TestBeginOpenPlay();
                float dir = e.Teams[0].AttackDirection;
                for (int i = 1; i < 11; i++) // después de un córner: todos en el área del que va a sacar
                {
                    e.TestPlace(e.Teams[0].Players[i], new Vec2(dir * (e.Pitch.HalfLength - 4f - i), i - 5f));
                    e.TestPlace(e.Teams[1].Players[i], new Vec2(dir * (e.Pitch.HalfLength - 5f - i), i - 6f));
                }

                e.TestStartSetPiece(RestartKind.GoalKick, 1, new Vec2(dir * (e.Pitch.HalfLength - 5.5f), 3f));
                float seconds = 0f, away = 0f;
                int inside = 0;
                while (e.Phase == MatchPhase.SetPiece && seconds < 15f)
                {
                    inside = e.Teams[0].Players.Count(p => e.Pitch.InPenaltyArea(dir, p.Pos));
                    away = e.Players.Where(p => !p.IsKeeper).Average(p => Vec2.Distance(p.Pos, p.Target));
                    e.Tick();
                    seconds += 1f / e.Config.TickRate;
                }

                kicks++;
                Assert.That(inside, Is.EqualTo(0), "semilla " + seed);
                Assert.That(away, Is.LessThan(4f), "semilla " + seed + ": cada uno en su puesto");
                Assert.That(seconds, Is.LessThan(6f), "sin hacer esperar");
            }

            Assert.That(kicks, Is.EqualTo(25));
        }
    }
}
