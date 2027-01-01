using System;
using System.Linq;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>Barra de precisión (D-309), tiros libres con mira (D-310) y comba con el interior y el exterior del pie (D-311).</summary>
    public class DeadBallTests
    {
        private static MatchEngine Kick(ulong seed, RestartKind kind, Vec2 fromGoal, bool indirect = false, bool human = true)
        {
            MatchEngine e = MatchEngineTests.NewEngine(seed);
            e.SetHuman(0, human);
            e.TestBeginOpenPlay();
            float dir = e.Teams[0].AttackDirection;
            e.TestStartSetPiece(kind, 0, kind == RestartKind.Penalty ? e.Pitch.PenaltySpot(dir) : new Vec2(dir * (e.Pitch.HalfLength - fromGoal.X), fromGoal.Y), indirect);
            return e;
        }

        private static void Until(MatchEngine e, Func<bool> done, float seconds, Func<MatchInput> input = null)
        {
            for (int i = 0; i < 60 * seconds && !done(); i++)
            {
                if (input != null)
                {
                    e.SetInput(0, input());
                }

                e.Tick();
            }
        }

        private static MatchInput Aim(MatchEngine e, float y, float z, float power, int curve = 0)
        {
            e.TakeAim(1f, 1f, out float far, out float top);
            float low = e.Config.Penalty.AimLow;
            return new MatchInput { HasAim = true, AimSide = y / far, AimHeight = (z - low) / (top - low), Shoot = true, ShootPower = power, Curve = curve };
        }

        /// <summary>Patea con esa mira y frena la aguja a esa distancia del verde (null = no la toca).</summary>
        private static void Take(MatchEngine e, MatchInput shot, float? off)
        {
            Until(e, () => e.AwaitingHumanRestart, 15f);
            Assert.That(e.AwaitingHumanRestart, Is.True);
            e.SetInput(0, shot);
            Until(e, () => e.Phase == MatchPhase.Playing, 5f, () => off.HasValue ? PenaltyTests.StopAt(e, off.Value) : default);
            Assert.That(e.Phase, Is.EqualTo(MatchPhase.Playing));
        }

        /// <summary>Punto del plano del arco al que va la pelota, sin nadie en el medio.</summary>
        private static Vec3 Arrival(MatchEngine e)
        {
            Assert.That(BallPhysics.CrossesPlane(e.Ball, e.Config.Ball, e.Teams[0].AttackDirection * e.Pitch.HalfLength, 0.01f, out Vec3 at), Is.True);
            return at;
        }

        // ------------------------------------------------------------------ barra

        [Test]
        public void InTheGreen_TheBallGoesWhereItWasAimed_AndTheFurtherTheWorse()
        {
            float Miss(float? off, out float side, out float up)
            {
                float total = 0f;
                side = up = 0f;
                const int n = 60;
                for (ulong seed = 1; seed <= n; seed++)
                {
                    MatchEngine e = Kick(seed, RestartKind.Penalty, default);
                    float y = seed % 2 == 0 ? 2.6f : -2.6f;
                    Take(e, Aim(e, y, 1.4f, 0.6f), off);
                    Vec3 at = Arrival(e);
                    total += MathF.Sqrt((at.Y - y) * (at.Y - y) + (at.Z - 1.4f) * (at.Z - 1.4f)) / n;
                    side += (at.Y - y) * MathF.Sign(y) / n;
                    up += (at.Z - 1.4f) / n;
                }

                TestContext.Out.WriteLine($"aguja {(off.HasValue ? off.Value.ToString("+0.00;-0.00;0") : "sin tocar")}: a {total:0.00} m de la mira (afuera {side:+0.00;-0.00}, arriba {up:+0.00;-0.00})");
                return total;
            }

            float green = Miss(0f, out _, out _), near = Miss(0.12f, out _, out _), late = Miss(0.25f, out float lateSide, out float lateUp), early = Miss(-0.3f, out float earlySide, out float earlyUp), never = Miss(null, out _, out _);
            Assert.That(green, Is.LessThan(0.2f));
            Assert.That(near, Is.InRange(green + 0.15f, late));
            Assert.That(late, Is.GreaterThan(0.8f));
            Assert.That(lateSide, Is.GreaterThan(0.4f), "tarde se abre");
            Assert.That(lateUp, Is.GreaterThan(0.2f), "y se levanta");
            Assert.That(earlySide, Is.LessThan(-0.4f), "temprano se cierra");
            Assert.That(earlyUp, Is.LessThan(0f), "y sale mordida");
            Assert.That(early, Is.GreaterThan(0.8f));
            Assert.That(never, Is.GreaterThan(0.5f), "sin tocar es como llegar tarde");
        }

        [Test]
        public void TheAim_ReachesThePosts_TheBar_AndOutside()
        {
            MatchEngine e = Kick(1, RestartKind.Penalty, default);
            e.TakeAim(1f, 1f, out float y, out float z);
            Assert.That(y, Is.GreaterThan(e.Pitch.GoalHalfWidth + 0.5f));
            Assert.That(z, Is.GreaterThan(e.Pitch.GoalHeight + 0.4f));

            int post = 0, outside = 0;
            for (ulong seed = 1; seed <= 30; seed++)
            {
                MatchEngine toPost = Kick(seed, RestartKind.Penalty, default);
                Take(toPost, Aim(toPost, toPost.Pitch.GoalHalfWidth, 0.9f, 0.5f), 0f);
                Until(toPost, () => false, 1.2f);
                post += Math.Min(1, toPost.Events.CountOf(MatchEventType.Woodwork));

                MatchEngine wide = Kick(seed, RestartKind.Penalty, default);
                Take(wide, Aim(wide, wide.Pitch.GoalHalfWidth + 0.8f, 0.9f, 0.5f), 0f);
                Until(wide, () => false, 2f);
                outside += wide.Teams[0].Stats.Goals == 0 && wide.Teams[1].Stats.Saves == 0 ? 1 : 0;
            }

            TestContext.Out.WriteLine($"apuntando al palo pega {post} de 30; afuera, afuera {outside}");
            Assert.That(post, Is.GreaterThan(12));
            Assert.That(outside, Is.EqualTo(30));
        }

        [Test]
        public void TheGreen_IsWiderForAGoodTaker_AndNarrowerAtFullPower()
        {
            float Half(int skill, float power)
            {
                MatchEngine e = Kick(7, RestartKind.Penalty, default);
                Until(e, () => e.AwaitingHumanRestart, 15f);
                e.Taker.Attr[AttributeId.Finishing] = e.Taker.Attr[AttributeId.Composure] = skill;
                e.SetInput(0, Aim(e, 2f, 1f, power));
                Until(e, () => e.Precision.Visible, 2f);
                return e.Precision.Half;
            }

            Assert.That(Half(90, 0.5f), Is.GreaterThan(Half(40, 0.5f) * 1.2f));
            Assert.That(Half(90, 1f), Is.LessThan(Half(90, 0.4f) * 0.85f));
        }

        [Test]
        public void ATapBeforeTheNeedleMoves_IsNotCounted()
        {
            MatchEngine e = Kick(3, RestartKind.Penalty, default);
            Until(e, () => e.AwaitingHumanRestart, 15f);
            MatchInput shot = Aim(e, 2f, 1f, 0.5f);
            shot.Strike = true; // el mismo dedo que soltó TIRO
            e.SetInput(0, shot);
            Until(e, () => e.Precision.Visible && e.Precision.Needle > 0.05f, 3f);
            Assert.That(e.Precision.Struck, Is.False);
            e.SetInput(0, new MatchInput { Strike = true });
            e.Tick();
            Assert.That(e.Precision.Struck, Is.True);
            float at = e.Precision.Needle;
            e.Tick();
            Assert.That(e.Precision.Needle, Is.EqualTo(at), "queda donde se frenó");
        }

        // ------------------------------------------------------------------ tiro libre

        [TestCase(22f, 0f, true)]
        [TestCase(26f, 9f, true)]
        [TestCase(30f, -4f, true)]
        [TestCase(40f, 0f, false)]
        [TestCase(12f, 28f, false)]
        public void AFreeKickNearTheBox_IsTakenLikeAPenalty(float fromGoal, float side, bool aimed)
        {
            MatchEngine e = Kick(5, RestartKind.FreeKick, new Vec2(fromGoal, side));
            Until(e, () => e.AwaitingHumanRestart, 15f);
            Assert.That(e.AwaitingHumanRestart, Is.True);
            Assert.That(e.FreeKickToTake(0), Is.EqualTo(aimed));
            Assert.That(e.FreeKickScene, Is.EqualTo(aimed));
            if (aimed)
            {
                Assert.That(Vec2.Distance(e.Taker.Pos, e.CurrentRestart.Position), Is.EqualTo(e.Config.Penalty.RunUp).Within(0.6f), "atrás, para tomar carrera");
                float minute = e.Minute;
                Until(e, () => e.Phase != MatchPhase.SetPiece, 8f);
                Assert.That(e.Phase, Is.EqualTo(MatchPhase.SetPiece), "espera a la persona");
                Assert.That(e.Minute, Is.EqualTo(minute));
            }
        }

        [Test]
        public void TheRivalsAndTheIndirectOnes_AreTakenAsAlways()
        {
            MatchEngine indirect = Kick(5, RestartKind.FreeKick, new Vec2(22f, 0f), true);
            Until(indirect, () => indirect.AwaitingHumanRestart, 15f);
            Assert.That(indirect.FreeKickToTake(0), Is.False);

            MatchEngine ai = Kick(5, RestartKind.FreeKick, new Vec2(22f, 0f), false, false);
            bool scene = false;
            Until(ai, () => ai.Phase == MatchPhase.Playing, 20f, () => { scene |= ai.FreeKickScene; return default; });
            Assert.That(scene, Is.False);
            Assert.That(ai.Phase, Is.EqualTo(MatchPhase.Playing));
        }

        [Test]
        public void TheWallStaysAtTheLegalDistanceAndJumpsAfterTheStrike()
        {
            MatchEngine e = Kick(19, RestartKind.FreeKick, new Vec2(21f, 1f));
            Vec2 spot = e.CurrentRestart.Position;
            Until(e, () => e.AwaitingHumanRestart, 15f);
            float minute = e.Minute;
            var snapshot = new MatchSnapshot();
            snapshot.CopyFrom(e);
            Assert.That(snapshot.WallJump, Is.All.Zero);
            Assert.That(e.Minute, Is.EqualTo(0f).Within(0.001f));

            Take(e, Aim(e, 0f, 1.8f, 0.62f), 0f);
            Assert.That(e.Minute, Is.EqualTo(minute).Within(0.08f));
            Assert.That(e.Teams[1].Players.Where(p => !p.IsKeeper).All(p =>
                Vec2.Distance(p.Pos, spot) >= e.Config.Rules.SetPieceDistance - 0.1f), Is.True);
            float lift = 0f;
            Until(e, () => lift > 0.20f, 0.8f, () =>
            {
                snapshot.CopyFrom(e);
                lift = snapshot.WallJump.Max();
                return default;
            });
            Assert.That(lift, Is.GreaterThan(0.20f));
        }

        [Test]
        public void AnAimedFreeKick_GoesOverTheWall_AndIsAGoalSometimes()
        {
            int Goals(float off, int curve, int n, out int blocked)
            {
                int goals = 0;
                blocked = 0;
                for (ulong seed = 1; seed <= (ulong)n; seed++)
                {
                    float side = (seed % 3 - 1f) * 7f;
                    MatchEngine e = Kick(seed, RestartKind.FreeKick, new Vec2(21f + seed % 4 * 2f, side));
                    Until(e, () => e.AwaitingHumanRestart, 15f);
                    float corner = seed % 2 == 0 ? 2.9f : -2.9f;
                    Take(e, Aim(e, corner, 1.9f, 0.62f, curve == 0 ? 0 : corner * e.Teams[0].AttackDirection > 0f ? -1 : 1), off);
                    Until(e, () => e.Teams[0].Stats.Goals > 0, 2.5f);
                    goals += e.Teams[0].Stats.Goals;
                }

                return goals;
            }

            int good = Goals(0f, 1, 150, out _), straight = Goals(0f, 0, 150, out _), bad = Goals(0.2f, 1, 150, out _);
            TestContext.Out.WriteLine($"en el verde con comba {good / 1.5f:0}%, en el verde derecho {straight / 1.5f:0}%, tarde {bad / 1.5f:0}%");
            Assert.That(good / 1.5f, Is.InRange(18f, 50f));
            Assert.That(bad, Is.LessThan(good / 2));
        }

        [TestCase(21f, 0f)]
        [TestCase(25f, 6f)]
        [TestCase(28f, -8f)]
        public void FacingAFreeKick_TheKeeperWaitsOnHisLine(float fromGoal, float side)
        {
            MatchEngine e = Kick(7, RestartKind.FreeKick, new Vec2(fromGoal, side));
            Until(e, () => e.AwaitingHumanRestart, 15f);
            float line = e.Teams[0].AttackDirection * e.Pitch.HalfLength;

            Assert.That(Math.Abs(line - e.Teams[1].Players[0].Pos.X), Is.LessThan(1.5f));

            Take(e, Aim(e, 3f, 2f, 0.6f), 0f);
            Until(e, () => false, 0.3f);
            Assert.That(Math.Abs(line - e.Teams[1].Players[0].Pos.X), Is.LessThan(1.5f), "tampoco sale mientras viene la pelota");
        }

        [TestCase(0.2f)]
        [TestCase(0.35f)]
        [TestCase(0.6f)]
        public void NoSpotOfTheGoal_IsASureFreeKick(float power)
        {
            float middle = FreeKickGoals(0f, 2.2f, power), corner = FreeKickGoals(3.2f, 2.2f, power), other = FreeKickGoals(-3.2f, 2.2f, power);
            TestContext.Out.WriteLine($"fuerza {power}: medio {middle:P0}, un ángulo {corner:P0}, el otro {other:P0}");

            Assert.That(middle, Is.LessThan(0.25f), "por arriba y al medio la saca");
            Assert.That(corner, Is.InRange(0.2f, 0.6f), "al ángulo vale la pena");
            Assert.That(other, Is.InRange(0.2f, 0.6f));
            Assert.That(MathF.Min(corner, other), Is.GreaterThan(middle));
        }

        /// <summary>Parte de los tiros libres pegados en el verde, derechos y a ese lugar del arco, que terminan en gol directo.</summary>
        private static float FreeKickGoals(float y, float z, float power)
        {
            const int kicks = 60;
            int goals = 0;
            for (ulong seed = 1; seed <= kicks; seed++)
            {
                MatchEngine e = Kick(seed, RestartKind.FreeKick, new Vec2(25f, 6f));
                Take(e, Aim(e, y, z, power), 0f);
                Until(e, () => e.Phase != MatchPhase.Playing || e.Owner != null, 2f);
                goals += e.Teams[0].Stats.Goals;
            }

            return goals / (float)kicks;
        }

        [Test]
        public void FromTheFreeKickScene_APassStillFindsAMate()
        {
            int found = 0;
            for (ulong seed = 1; seed <= 20; seed++)
            {
                MatchEngine e = Kick(seed, RestartKind.FreeKick, new Vec2(28f, 6f));
                Until(e, () => e.AwaitingHumanRestart, 15f);
                int passer = e.Taker.Index;
                e.SetInput(0, new MatchInput { Pass = true, Move = new Vec2(-0.6f * e.Teams[0].AttackDirection, 0.6f) });
                Until(e, () => e.Phase == MatchPhase.Playing, 5f, () => default);
                Until(e, () => e.Owner != null && e.Owner.Index != passer, 4f);
                found += e.Owner != null && e.Owner.Team == 0 ? 1 : 0;
            }

            TestContext.Out.WriteLine($"{found} de 20");
            Assert.That(found, Is.GreaterThanOrEqualTo(15));
        }

        [Test]
        public void ThePreview_IsTheFlightOfAWellHitShot()
        {
            MatchEngine e = Kick(9, RestartKind.FreeKick, new Vec2(24f, -5f));
            Until(e, () => e.AwaitingHumanRestart, 15f);
            MatchInput shot = Aim(e, 2.8f, 1.8f, 0.6f, e.FootOf(e.Taker));
            var path = new Vec3[12];
            Assert.That(e.PreviewFreeKick(shot, path), Is.EqualTo(12));
            Take(e, shot, 0f);
            float worst = 0f;
            for (int i = 0; i < path.Length; i++)
            {
                Assert.That(BallPhysics.CrossesPlane(e.Ball, e.Config.Ball, path[i].X, 0.01f, out Vec3 at), Is.True);
                worst = MathF.Max(worst, Vec2.Distance(at.Horizontal, path[i].Horizontal) + MathF.Abs(at.Z - path[i].Z));
            }

            Assert.That(worst, Is.LessThan(0.5f));
        }

        [TestCase(RestartKind.Penalty)]
        [TestCase(RestartKind.FreeKick)]
        public void RunUp_CuesTheKickingFoot_AndMarksTheTickTheBallLeaves(RestartKind kind)
        {
            MatchEngine e = Kick(12, kind, new Vec2(26f, 4f));
            Until(e, () => e.AwaitingHumanRestart, 15f);
            MatchPlayer taker = e.Taker;
            int foot = e.FootOf(taker);
            int surface = kind == RestartKind.FreeKick ? -1 : 0;
            e.SetInput(0, Aim(e, 1.2f, 1.2f, 0.58f, surface * foot));

            Until(e, () => taker.KickMotion.Foot != 0, 5f);
            KickPresentation wind = taker.KickMotion;
            Assert.That(e.Phase, Is.EqualTo(MatchPhase.SetPiece));
            Assert.That(wind.ContactTick, Is.GreaterThan(e.TickCount));
            Assert.That(wind.Foot, Is.EqualTo(foot));
            Assert.That(wind.Surface, Is.EqualTo(surface));
            Assert.That(wind.Restart, Is.EqualTo(kind));
            Assert.That(e.Ball.Vel.Horizontal.LengthSquared, Is.EqualTo(0f));

            Until(e, () => e.Phase == MatchPhase.Playing, 1f);
            Assert.That(taker.KickMotion.ContactTick, Is.EqualTo(e.TickCount));
            Assert.That(taker.KickMotion.ContactTick, Is.EqualTo(wind.ContactTick).Within(1));
            Assert.That(taker.KickMotion.Ball, Is.EqualTo(wind.Ball));
            Assert.That(e.Ball.Vel.Horizontal.LengthSquared, Is.GreaterThan(1f));
        }

        // ------------------------------------------------------------------ comba

        [Test]
        public void TheCurve_BendsToTheAskedSide_AndArrivesAtTheSamePlace()
        {
            float Bow(int curve, out Vec3 at)
            {
                MatchEngine e = Kick(11, RestartKind.FreeKick, new Vec2(26f, 0f));
                e.Teams[0].Difficulty.PlayerErrorScale = 0f;
                Take(e, Aim(e, 0f, 1.6f, 0.6f, curve), 0f);
                at = Arrival(e);
                float dir = e.Teams[0].AttackDirection;
                Assert.That(BallPhysics.CrossesPlane(e.Ball, e.Config.Ball, dir * (e.Pitch.HalfLength - 13f), 0.01f, out Vec3 half), Is.True);
                return half.Y * dir; // hacia la izquierda del que patea
            }

            float left = Bow(1, out Vec3 a), right = Bow(-1, out Vec3 b), straight = Bow(0, out Vec3 c);
            TestContext.Out.WriteLine($"a mitad de camino: doblando a la izquierda {left:0.00}, derecho {straight:0.00}, a la derecha {right:0.00} m");
            Assert.That(left, Is.LessThan(-0.6f), "sale abierta hacia la derecha y vuelve");
            Assert.That(right, Is.GreaterThan(0.5f));
            Assert.That(MathF.Abs(straight), Is.LessThan(0.15f));
            foreach (Vec3 at in new[] { a, b, c })
            {
                Assert.That(at.Y, Is.EqualTo(0f).Within(0.12f));
                Assert.That(at.Z, Is.EqualTo(1.6f).Within(0.12f));
            }
        }

        [TestCase(ShotEffect.Natural, 1)]
        [TestCase(ShotEffect.Dip, -1)]
        [TestCase(ShotEffect.Float, 1)]
        [TestCase(ShotEffect.Knuckle, 0)]
        public void DottedGuideUsesTheBallPhysicsFromTheActualKick(ShotEffect effect, int curve)
        {
            MatchEngine e = Kick(12, RestartKind.FreeKick, new Vec2(23f, 2f));
            e.Teams[0].Difficulty.PlayerErrorScale = 0f;
            e.Config.Ai.ShotLoftErrorDeg = 0f;
            Until(e, () => e.AwaitingHumanRestart, 15f);
            MatchInput input = Aim(e, 0.85f, 1.65f, 0.67f, curve);
            input.CurveStrength = 0.84f;
            input.Effect = effect;
            var dots = new Vec3[12];
            Assert.That(e.PreviewFreeKick(input, dots), Is.EqualTo(dots.Length));

            Take(e, input, 0f);
            Vec3 start = e.Ball.Pos;
            float dt = e.Config.FixedDeltaTime();
            for (int i = 0; i < dots.Length; i++)
            {
                Assert.That(BallPhysics.CrossesPlane(e.Ball, e.Config.Ball, dots[i].X, dt, out Vec3 cross), Is.True);
                Assert.That(Vec3.Distance(cross, dots[i]), Is.LessThan(0.005f), "la guía respeta el giro y el arrastre");
                Assert.That(dots[i].X, Is.Not.EqualTo(start.X));
            }
        }

        [Test]
        public void TheOutsideOfTheFoot_BendsLess()
        {
            MatchEngine e = Kick(12, RestartKind.FreeKick, new Vec2(26f, 0f));
            Until(e, () => e.AwaitingHumanRestart, 15f);
            int inside = e.FootOf(e.Taker);
            Assert.That(e.WithTheInside(e.Taker, inside), Is.True);
            Assert.That(e.WithTheInside(e.Taker, -inside), Is.False);
            var path = new Vec3[10];
            float dir = e.Teams[0].AttackDirection;
            e.PreviewFreeKick(Aim(e, 0f, 1.5f, 0.6f, inside), path);
            float with = MathF.Abs(path[4].Y);
            e.PreviewFreeKick(Aim(e, 0f, 1.5f, 0.6f, -inside), path);
            Assert.That(MathF.Abs(path[4].Y), Is.InRange(0.4f * with, 0.9f * with));
            _ = dir;
        }

        [Test]
        public void AShotInOpenPlay_Curves_AndStillGoesToTheGoal()
        {
            foreach (int curve in new[] { 1, -1 })
            {
                MatchEngine e = MatchEngineTests.NewEngine(21);
                e.SetHuman(0, true);
                e.TestBeginOpenPlay();
                e.Teams[0].Difficulty.PlayerErrorScale = 0f;
                float dir = e.Teams[0].AttackDirection;
                MatchPlayer p = e.Teams[0].Players[9];
                foreach (MatchPlayer other in e.Players)
                {
                    if (other != p)
                    {
                        e.TestPlace(other, new Vec2(-dir * 30f, (other.Index - 11) * 2f));
                    }
                }

                e.TestPlace(p, new Vec2(dir * (e.Pitch.HalfLength - 22f), 4f));
                p.Heading = dir > 0f ? 0f : MathF.PI;
                e.TestGiveBall(p);
                e.Teams[0].Controlled = p;
                e.SetInput(0, new MatchInput { Shoot = true, ShootPower = 0.6f, Curve = curve });
                Until(e, () => e.Owner == null, 1f);
                Assert.That(e.Owner, Is.Null);
                Assert.That(MathF.Sign(e.Ball.Spin), Is.EqualTo(curve));
                Assert.That(p.KickMotion.Surface, Is.EqualTo(curve * e.FootOf(p)));
                Vec3 at = Arrival(e);
                Assert.That(MathF.Abs(at.Y), Is.LessThan(e.Pitch.GoalHalfWidth + 0.5f));
            }
        }

        [TestCase(RestartKind.Corner)]
        [TestCase(RestartKind.GoalKick)]
        public void CornersAndGoalKicks_CanBeCurvedToBothSides(RestartKind kind)
        {
            foreach (int curve in new[] { 1, -1 })
            {
                MatchEngine e = MatchEngineTests.NewEngine(31);
                e.SetHuman(0, true);
                e.TestBeginOpenPlay();
                float dir = e.Teams[0].AttackDirection;
                e.TestStartSetPiece(kind, 0, kind == RestartKind.Corner ? new Vec2(dir * e.Pitch.HalfLength, e.Pitch.HalfWidth) : new Vec2(-dir * (e.Pitch.HalfLength - 5.5f), 4f));
                Until(e, () => e.AwaitingHumanRestart, 20f);
                Assert.That(e.AwaitingHumanRestart, Is.True);
                e.SetInput(0, new MatchInput { Cross = true, CrossPower = 0.7f, Curve = curve });
                Until(e, () => e.Phase == MatchPhase.Playing, 4f, () => default);
                Assert.That(MathF.Sign(e.Ball.Spin), Is.EqualTo(curve));
                Assert.That(MathF.Abs(e.Ball.Spin), Is.GreaterThan(12f));
            }
        }

        [Test]
        public void TheAi_UsesBothSidesOfTheFoot()
        {
            int inside = 0, outside = 0, shots = 0, curvedShots = 0;
            for (ulong seed = 1; seed <= 12; seed++)
            {
                MatchEngine e = MatchEngineTests.NewEngine(seed);
                MatchPlayer last = null;
                while (e.Phase != MatchPhase.Finished)
                {
                    int before = e.Teams[0].Stats.Shots + e.Teams[1].Stats.Shots;
                    e.Tick();
                    MatchPlayer kicker = e.LastKicker;
                    if (e.Teams[0].Stats.Shots + e.Teams[1].Stats.Shots > before && kicker != null)
                    {
                        shots++;
                        curvedShots += kicker.KickMotion.Surface != 0 ? 1 : 0;
                    }

                    if (kicker != null && kicker != last)
                    {
                        inside += kicker.KickMotion.Surface > 0 ? 1 : 0;
                        outside += kicker.KickMotion.Surface < 0 ? 1 : 0;
                    }

                    last = kicker;
                }
            }

            TestContext.Out.WriteLine($"en 12 partidos: con el interior {inside}, con el exterior {outside}; tiros con comba {curvedShots} de {shots}");
            Assert.That(inside, Is.GreaterThan(12));
            Assert.That(outside, Is.GreaterThan(0));
            Assert.That(curvedShots, Is.InRange(shots / 12, shots / 2));
        }
    }
}
