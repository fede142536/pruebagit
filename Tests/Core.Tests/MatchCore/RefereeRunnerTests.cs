using System;
using Football.Core.Common;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>El árbitro sigue la jugada con un recorrido reconocible y no se pone encima de nadie (D-367).</summary>
    public sealed class RefereeRunnerTests
    {
        private const float Dt = 1f / 60f, HalfL = 52.5f, HalfW = 34f;

        private static readonly RefereeRunConfig Config = new RefereeRunConfig();

        private static MatchSnapshot Scene(MatchPhase phase, RestartKind restart = RestartKind.KickOff, float play = 1f) =>
            new MatchSnapshot { Phase = phase, Restart = restart, PlayDirection = play };

        private static RefereeRunner Runner() => new RefereeRunner(Config, HalfL, HalfW);

        [Test]
        public void InPlay_StaysBehindTheBall_OnTheDiagonal_WithoutGettingOnTop()
        {
            MatchSnapshot s = Scene(MatchPhase.Playing);
            foreach (float x in new[] { -30f, -10f, 0f, 10f, 30f })
            {
                RefereeRunner r = Runner();
                r.Step(s, new Vec2(x, 0f), Dt);
                Assert.That(r.Position.X, Is.LessThan(x), $"por detrás de la jugada con la pelota en {x}");
                Assert.That(Vec2.Distance(r.Position, new Vec2(x, 0f)), Is.InRange(Config.NearBall - 0.1f, Config.FarBall + 0.1f));
            }

            RefereeRunner left = Runner(), right = Runner();
            left.Step(s, new Vec2(-40f, 0f), Dt);
            right.Step(s, new Vec2(45f, 0f), Dt);
            Assert.That(left.Position.Y, Is.GreaterThan(3f), "en una mitad va por un lado");
            Assert.That(right.Position.Y, Is.LessThan(-3f), "y en la otra por el otro: del lado contrario al asistente");
        }

        [Test]
        public void SmallTouches_DoNotMakeHimMove()
        {
            MatchSnapshot s = Scene(MatchPhase.Playing);
            RefereeRunner r = Runner();
            r.Step(s, new Vec2(5f, 10f), Dt);
            Vec2 at = r.Position;
            for (int i = 0; i < 600; i++)
            {
                r.Step(s, new Vec2(5f + 1.5f * MathF.Sin(i * 0.05f), 10f + 1.5f * MathF.Cos(i * 0.07f)), Dt);
            }

            Assert.That(Vec2.Distance(at, r.Position), Is.LessThan(0.3f), "la pelota se mueve un metro: él sigue parado mirando");
        }

        [Test]
        public void BallCrossingTheMiddle_DoesNotSendHimToTheOtherSide()
        {
            MatchSnapshot s = Scene(MatchPhase.Playing);
            RefereeRunner r = Runner();
            r.Step(s, new Vec2(-1f, 0.5f), Dt);
            Vec2 before = r.Spot(s, new Vec2(-1f, 0.5f)), after = r.Spot(s, new Vec2(1f, 0.6f));
            Assert.That(Vec2.Distance(before, after), Is.LessThan(4f), "antes saltaba al otro lado de la pelota");
        }

        [Test]
        public void SetPieces_HaveTheirOwnSpot([Values(-1f, 1f)] float end)
        {
            RefereeRunner r = Runner();
            Vec2 corner = r.Spot(Scene(MatchPhase.SetPiece, RestartKind.Corner, end), new Vec2(end * HalfL, HalfW));
            Assert.That(HalfL - end * corner.X, Is.EqualTo(Config.CornerDepth).Within(0.01f), "en el borde del área");
            Assert.That(MathF.Abs(corner.Y), Is.EqualTo(Config.CornerAside).Within(0.01f));

            Vec2 goalKick = r.Spot(Scene(MatchPhase.SetPiece, RestartKind.GoalKick, -end), new Vec2(end * 47f, 3f));
            Assert.That(MathF.Abs(goalKick.X), Is.LessThan(12f), "espera la caída cerca del medio");

            Vec2 throwIn = r.Spot(Scene(MatchPhase.SetPiece, RestartKind.ThrowIn, end), new Vec2(10f, HalfW));
            Assert.That(HalfW - throwIn.Y, Is.EqualTo(Config.ThrowInside).Within(0.01f), "adentro de la cancha");

            Vec2 ball = new Vec2(end * 30f, 5f), free = r.Spot(Scene(MatchPhase.SetPiece, RestartKind.FreeKick, end), ball);
            Assert.That(end * free.X, Is.GreaterThan(end * ball.X + 4f), "a la altura de la barrera");
            Assert.That(MathF.Abs(free.Y - ball.Y), Is.GreaterThan(5f), "abierto: no tapa el tiro");
        }

        [Test]
        public void KeepsDistanceWithThePlayers_AndRunsNoFasterThanHeCan()
        {
            MatchSnapshot s = Scene(MatchPhase.SetPiece, RestartKind.Corner);
            s.Count = MatchSnapshot.PlayerCount;
            for (int i = 0; i < s.Count; i++)
            {
                s.PlayerX[i] = 100f;
            }

            RefereeRunner r = Runner();
            Vec2 ball = new Vec2(HalfL, HalfW), spot = r.Spot(s, ball);
            s.PlayerX[7] = spot.X + 0.5f;
            s.PlayerY[7] = spot.Y;
            r.Step(s, ball, Dt);
            Assert.That(Vec2.Distance(r.Position, new Vec2(s.PlayerX[7], s.PlayerY[7])), Is.GreaterThanOrEqualTo(Config.Clearance - 0.1f), "hay uno en su lugar: se para al lado");

            s.PlayerX[7] = 100f;
            s.Phase = MatchPhase.Playing;
            Vec2 last = r.Position;
            for (int i = 0; i < 900; i++)
            {
                r.Step(s, new Vec2(-40f, 0f), Dt);
                Assert.That(Vec2.Distance(last, r.Position), Is.LessThanOrEqualTo((Config.Sprint + 0.1f) * Dt));
                last = r.Position;
            }

            Assert.That(Vec2.Distance(r.Position, r.Spot(s, new Vec2(-40f, 0f))), Is.LessThanOrEqualTo(Config.StartFrom), "llega y se queda");
            Assert.That(r.Speed, Is.LessThan(0.1f));
        }
    }
}
