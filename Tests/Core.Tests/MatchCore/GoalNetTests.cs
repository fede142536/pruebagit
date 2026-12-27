using System;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>
    /// La red del arco (D-287): cede con la pelota y la frena. Una pelota que entró no atraviesa los hilos ni vuelve a la cancha, y una que se va
    /// tampoco cruza la red desde afuera.
    /// </summary>
    public class GoalNetTests
    {
        private const float Slack = 0.001f;

        private static MatchEngine Goal(float speed, float y, float z, float sideways, float up, bool indoor = false, float end = 1f)
        {
            MatchEngine e = indoor ? IndoorTests.NewIndoor(7) : MatchEngineTests.NewEngine(7);
            e.TestBeginOpenPlay();
            float away = MathF.Min(e.Pitch.HalfWidth - 1f, 25f);
            foreach (MatchPlayer p in e.Players)
            {
                e.TestPlace(p, new Vec2(-end * 5f, away * (p.Index % 2 == 0 ? 1f : -1f)));
            }

            e.TestPlaceBall(new Vec3(end * (e.Pitch.HalfLength - 0.3f), y, z), new Vec3(end * speed, sideways, up), e.Teams[end * e.Teams[0].AttackDirection > 0f ? 0 : 1].Players[1]);
            for (int i = 0; i < 30 && e.Phase == MatchPhase.Playing; i++)
            {
                e.Tick();
            }

            return e;
        }

        [Test]
        public void ABallThatGoesIn_NeverCrossesTheNet_AndNeverComesBackOut()
        {
            var worst = new Vec3(0f, 0f, 0f);
            int goals = 0;
            foreach (bool indoor in new[] { false, true })
            foreach (float end in new[] { 1f, -1f })
            foreach (float speed in new[] { 1.5f, 6f, 14f, 24f, 33f })
            foreach (float across in new[] { -0.85f, 0f, 0.85f })
            foreach (float height in new[] { 0f, 0.45f, 0.85f })
            foreach (float sideways in new[] { -7f, 0f, 7f })
            foreach (float up in new[] { 0f, 4f })
            {
                MatchEngine e = Goal(speed, 0f, 0f, 0f, 0f, indoor, end); // la geometría del campo
                float wide = e.Pitch.GoalHalfWidth, top = e.Pitch.GoalHeight, r = e.Config.Ball.Radius, stretch = e.Config.Net.MaxStretch, back = e.Config.Pitch.GoalDepth;
                e = Goal(speed, across * wide, height * top, sideways, up, indoor, end);
                if (e.Phase != MatchPhase.GoalPause)
                {
                    continue; // dio en el palo o se fue
                }

                goals++;
                float last = 0f;
                for (int i = 0; i < 150 && e.Phase == MatchPhase.GoalPause && e.BallInNet; i++)
                {
                    e.Tick();
                    if (!e.BallInNet)
                    {
                        break; // lo fue a buscar el goleador
                    }

                    float depth = end * e.Ball.Pos.X - e.Pitch.HalfLength;
                    string at = $"{(indoor ? "cerrada" : "grande")} {end} v{speed} y{across} z{height} lado{sideways} sube{up}: paso {i} {depth:F2} {e.Ball.Pos.Y:F2} {e.Ball.Pos.Z:F2}";
                    Assert.That(depth, Is.GreaterThan(-Slack), "de adentro no sale: " + at);
                    Assert.That(depth, Is.LessThanOrEqualTo(back - r + stretch + Slack), "el fondo la para: " + at);
                    Assert.That(MathF.Abs(e.Ball.Pos.Y), Is.LessThanOrEqualTo(wide - r + stretch + Slack), "el costado la para: " + at);
                    Assert.That(e.Ball.Pos.Z, Is.LessThanOrEqualTo(top - 2f * r + stretch + Slack), "el techo la para: " + at);
                    worst = new Vec3(MathF.Max(worst.X, depth - back + r), MathF.Max(worst.Y, MathF.Abs(e.Ball.Pos.Y) - wide + r), MathF.Max(worst.Z, e.Ball.Pos.Z - top + 2f * r));
                    last = depth;
                }

                if (e.BallInNet && speed > 5f)
                {
                    Assert.That(last, Is.LessThanOrEqualTo(back - r + 0.12f), "la red vuelve a su lugar y la pelota queda apoyada adentro");
                    Assert.That(e.Ball.Vel.HorizontalLength, Is.LessThan(1f), "y ya casi no se mueve");
                }
            }

            TestContext.Out.WriteLine($"goles {goals}; la red cedió hasta {worst.X:F2} m al fondo, {worst.Y:F2} al costado y {worst.Z:F2} arriba");
            Assert.That(goals, Is.GreaterThan(400));
            Assert.That(worst.X, Is.GreaterThan(0.4f), "un pelotazo la estira de verdad");
        }

        [Test]
        public void TheHarderTheShot_TheMoreTheNetGives()
        {
            float Give(float speed)
            {
                MatchEngine e = Goal(speed, 0f, 1f, 0f, 1f);
                Assert.That(e.Phase, Is.EqualTo(MatchPhase.GoalPause));
                float most = 0f;
                for (int i = 0; i < 40; i++)
                {
                    e.Tick();
                    most = MathF.Max(most, e.Ball.Pos.X - e.Pitch.HalfLength - e.Config.Pitch.GoalDepth + e.Config.Ball.Radius);
                }

                return most;
            }

            float soft = Give(9f), firm = Give(18f), hard = Give(30f);
            TestContext.Out.WriteLine($"9 m/s: {soft:F2} m · 18 m/s: {firm:F2} m · 30 m/s: {hard:F2} m");
            Assert.That(soft, Is.GreaterThan(0.08f));
            Assert.That(firm, Is.GreaterThan(soft + 0.1f));
            Assert.That(hard, Is.GreaterThan(firm));
        }

        [Test]
        public void AShotThatGoesWide_DoesNotGoThroughTheSideNet()
        {
            MatchEngine e = MatchEngineTests.NewEngine(7);
            NetConfig net = e.Config.Net;
            float r = e.Config.Ball.Radius, step = 1f / e.Config.TickRate;
            var ball = new BallState { Pos = new Vec3(e.Pitch.HalfLength + 0.1f, e.Pitch.GoalHalfWidth + 0.5f, 0.8f), Vel = new Vec3(12f, -16f, 0f) };
            for (int i = 0; i < 90; i++)
            {
                Vec3 before = ball.Pos;
                BallPhysics.Step(ball, step, e.Config.Ball, e.Pitch);
                NetPhysics.HoldOutside(ball, before, step, net, r, e.Pitch);
                float depth = ball.Pos.X - e.Pitch.HalfLength;
                bool behind = depth > 0f && depth < e.Config.Pitch.GoalDepth && ball.Pos.Z < e.Pitch.GoalHeight;
                Assert.That(!behind || ball.Pos.Y >= e.Pitch.GoalHalfWidth + r - net.MaxStretch - Slack, Is.True, $"paso {i}: {ball.Pos.X:F2} {ball.Pos.Y:F2}");
            }

            Assert.That(ball.Pos.X - e.Pitch.HalfLength >= e.Config.Pitch.GoalDepth || ball.Pos.Y >= e.Pitch.GoalHalfWidth, Is.True, "queda del lado de afuera");
        }

        [Test]
        public void ABallThatFallsOnTheRoof_StaysAbove()
        {
            MatchEngine e = MatchEngineTests.NewEngine(7);
            float r = e.Config.Ball.Radius, step = 1f / e.Config.TickRate, top = e.Pitch.GoalHeight;
            var ball = new BallState { Pos = new Vec3(e.Pitch.HalfLength + 0.7f, 1f, 4f), Vel = new Vec3(0.4f, 0f, -6f) };
            for (int i = 0; i < 90 && ball.Pos.X < e.Pitch.HalfLength + e.Config.Pitch.GoalDepth; i++)
            {
                Vec3 before = ball.Pos;
                BallPhysics.Step(ball, step, e.Config.Ball, e.Pitch);
                NetPhysics.HoldOutside(ball, before, step, e.Config.Net, r, e.Pitch);
                Assert.That(ball.Pos.Z, Is.GreaterThanOrEqualTo(top - e.Config.Net.MaxStretch - Slack), $"paso {i}: {ball.Pos.Z:F2}");
            }

            Assert.That(ball.Pos.Z, Is.EqualTo(top).Within(0.35f), "descansa sobre la red");
        }
    }
}
