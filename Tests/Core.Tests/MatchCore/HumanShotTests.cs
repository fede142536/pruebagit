using System;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>
    /// Tiro de la persona (D-286): la altura la elige la carga del botón. Un toque sale rasante, a media carga va a media altura, casi a fondo va al
    /// ángulo y a fondo se arriesga a irse por arriba. Antes la altura era al azar y, de lejos, casi siempre baja.
    /// </summary>
    public class HumanShotTests
    {
        private const int Shots = 60;

        /// <summary>Altura media con la que el tiro llega al arco, y cuántos de cada cien se van por arriba.</summary>
        private static float Height(float power, float distance, out float over, bool freeKick = false, bool volley = false)
        {
            float sum = 0f, high = 0f;
            int n = 0;
            for (ulong seed = 1; seed <= Shots; seed++)
            {
                MatchEngine e = MatchEngineTests.NewEngine(seed);
                e.SetHuman(0, true);
                e.TestBeginOpenPlay();
                float dir = e.Teams[0].AttackDirection;
                MatchPlayer me = e.Teams[0].Players[9];
                for (int i = 0; i < 11; i++)
                {
                    e.TestPlace(e.Teams[1].Players[i], new Vec2(-dir * 20f, i * 5f - 28f));
                    e.TestPlace(e.Teams[0].Players[i], new Vec2(-dir * 10f, i * 5f - 28f));
                }

                var from = new Vec2(dir * (e.Pitch.HalfLength - distance), 1f);
                e.TestPlace(me, from);
                me.Heading = dir > 0f ? 0f : MathF.PI;
                if (freeKick)
                {
                    e.TestStartSetPiece(RestartKind.FreeKick, 0, from);
                    for (int i = 0; i < 900 && !e.AwaitingHumanRestart; i++)
                    {
                        e.Tick();
                    }
                }
                else if (volley)
                {
                    e.Teams[0].Controlled = me;
                    e.TestPlaceBall(new Vec3(from.X, from.Y + 1f, 0.9f), new Vec3(0f, -4f, 0.5f), e.Teams[0].Players[8]);
                }
                else
                {
                    e.TestGiveBall(me);
                    e.Teams[0].Controlled = me;
                    e.Tick();
                }

                int before = e.Teams[0].Stats.Shots;
                e.SetInput(0, new MatchInput { Shoot = true, ShootPower = power });
                for (int i = 0; i < 90 && e.Teams[0].Stats.Shots == before; i++)
                {
                    e.Tick();
                    e.SetInput(0, default);
                }

                if (e.Teams[0].Stats.Shots == before)
                {
                    continue;
                }

                var ball = new BallState { Pos = e.Ball.Pos, Vel = e.Ball.Vel, Spin = e.Ball.Spin };
                for (int i = 0; i < 300 && MathF.Abs(ball.Pos.X) < e.Pitch.HalfLength - 0.25f; i++)
                {
                    BallPhysics.Step(ball, 1f / 60f, e.Config.Ball, e.Pitch);
                }

                n++;
                sum += ball.Pos.Z;
                high += ball.Pos.Z > e.Pitch.GoalHeight ? 1f : 0f;
            }

            Assert.That(n, Is.GreaterThan(Shots / 2), "salió a tirar");
            over = 100f * high / n;
            return sum / n;
        }

        [TestCase(11f)]
        [TestCase(18f)]
        [TestCase(26f)]
        public void TheLongerTheButtonIsHeld_TheHigherTheShot(float distance)
        {
            float tap = Height(0.35f, distance, out _), mid = Height(0.6f, distance, out _), top = Height(0.85f, distance, out float risky), full = Height(1f, distance, out float over);
            TestContext.Out.WriteLine($"{distance} m: toque {tap:F2} · media carga {mid:F2} · al ángulo {top:F2} ({risky:F0} % arriba) · a fondo {full:F2} ({over:F0} % arriba)");
            Assert.That(tap, Is.LessThan(0.45f), "un toque sale rasante");
            Assert.That(mid, Is.InRange(0.8f, 1.5f), "a media carga va a media altura");
            Assert.That(top, Is.InRange(1.8f, 2.3f), "casi a fondo va al ángulo");
            Assert.That(risky, Is.LessThan(30f), "y la mayoría entra");
            Assert.That(over, Is.GreaterThan(50f), "a fondo, la mayoría se va por arriba");
        }

        [Test]
        public void AFreeKick_AlsoGoesAsHighAsTheCharge()
        {
            Assert.That(Height(0.8f, 23f, out _, true), Is.GreaterThan(Height(0.4f, 23f, out _, true) + 1f));
        }

        [Test]
        public void AVolley_AlsoGoesAsHighAsTheCharge()
        {
            Assert.That(Height(0.8f, 12f, out _, false, true), Is.GreaterThan(Height(0.4f, 12f, out _, false, true) + 0.8f));
        }

        [Test]
        public void ShotLoft_CountsTheAirDrag()
        {
            var c = new BallConfig();
            var pitch = new Pitch(new PitchConfig());
            foreach (float distance in new[] { 8f, 16f, 25f })
            foreach (float speed in new[] { 24f, 31f })
            foreach (float height in new[] { 0.3f, 1.2f, 2.2f })
            {
                var ball = new BallState();
                Ballistics.Launch(ball, new Vec2(1f, 0f), speed, Ballistics.ShotLoft(distance, height, speed, c), 0f);
                Vec3 before = ball.Pos;
                while (ball.Pos.X < distance)
                {
                    before = ball.Pos;
                    BallPhysics.Step(ball, 1f / 60f, c, pitch);
                }

                float part = (distance - before.X) / (ball.Pos.X - before.X);
                Assert.That(MathUtil.Lerp(before.Z, ball.Pos.Z, part), Is.EqualTo(height).Within(0.1f), $"{distance} m a {speed} m/s");
            }
        }
    }
}
