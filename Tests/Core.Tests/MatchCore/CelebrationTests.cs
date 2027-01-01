using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Common;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>Festejos de gol: cuál toca según el momento del partido y cómo se mueven los que participan.</summary>
    public class CelebrationTests
    {
        private static readonly CelebrationConfig C = new CelebrationConfig();

        private static GoalCelebration Choose(int margin, float progress, uint order = 0, int goal = 1) => GoalCelebration.Choose(C, margin, progress, order, goal);

        [Test]
        public void TheMomentDecidesHowMuchItIsCelebrated()
        {
            Assert.That(Choose(-1, 0.9f).Style, Is.EqualTo(CelebrationStyle.Hurry), "perdiendo sobre el final, a buscar el balón");
            Assert.That(Choose(-1, 0.2f).Style, Is.Not.EqualTo(CelebrationStyle.Hurry), "el descuento temprano se festeja");
            Assert.That(Choose(C.QuietMargin, 0.9f).Style, Is.EqualTo(CelebrationStyle.Quiet));
            GoalCelebration late = Choose(1, 0.95f), opener = Choose(1, 0.1f), second = Choose(2, 0.5f);
            Assert.That(late.Intensity, Is.EqualTo(1f));
            Assert.That(opener.Intensity, Is.LessThan(late.Intensity).And.GreaterThan(second.Intensity));
            Assert.That(late.Mates, Is.GreaterThan(second.Mates));
            Assert.That(late.Seconds, Is.EqualTo(C.LongSeconds).And.GreaterThan(opener.Seconds));
            Assert.That(opener.Seconds, Is.GreaterThan(second.Seconds));
        }

        private static readonly CelebrationStyle[] Rotating =
        {
            CelebrationStyle.Corner, CelebrationStyle.KneeSlide, CelebrationStyle.HandToEar, CelebrationStyle.Badge, CelebrationStyle.Leap, CelebrationStyle.Cradle, CelebrationStyle.Dive, CelebrationStyle.Applaud, CelebrationStyle.FistJump
        };

        [Test]
        public void InAMatch_NoCelebrationRepeatsUntilAllHaveBeenSeen()
        {
            for (ulong seed = 0; seed < 200; seed++)
            {
                uint order = GoalCelebration.OrderOf(seed);
                int cycle = Rotating.Length;
                CelebrationStyle[] goals = Enumerable.Range(1, 2 * cycle).Select(g => Choose(1, 0.3f, order, g).Style).ToArray();
                Assert.That(goals.Take(cycle), Is.EquivalentTo(Rotating), "todos los festejos: semilla " + seed);
                Assert.That(goals.Skip(cycle), Is.EqualTo(goals.Take(cycle)), "y vuelve a empezar");
            }
        }

        [Test]
        public void EachMatchStartsWithADifferentCelebration()
        {
            var first = Enumerable.Range(0, 100 * Rotating.Length).GroupBy(s => Choose(1, 0.3f, GoalCelebration.OrderOf((ulong)s)).Style).ToDictionary(g => g.Key, g => g.Count());
            Assert.That(first.Keys, Is.EquivalentTo(Rotating));
            Assert.That(first.Values.Min(), Is.GreaterThan(60), "ninguno es una rareza: " + string.Join(" ", first));
            Assert.That(MatchEngineTests.NewEngine(5).CelebrationOrder, Is.EqualTo(MatchEngineTests.NewEngine(5).CelebrationOrder).And.Not.EqualTo(MatchEngineTests.NewEngine(6).CelebrationOrder), "sale de la semilla del partido");
        }

        /// <summary>Gol en la cancha cerrada, con los demás en el medio.</summary>
        private static MatchEngine IndoorGoal(Action<MatchEngine> before = null)
        {
            MatchEngine e = IndoorTests.NewIndoor(3);
            before?.Invoke(e);
            e.TestBeginOpenPlay();
            float end = e.Teams[0].AttackDirection;
            foreach (MatchPlayer p in e.Players)
            {
                e.TestPlace(p, new Vec2(-end * 2f, p.Index));
            }

            MatchPlayer scorer = e.Teams[0].Players[1];
            e.TestPlace(scorer, new Vec2(end * (e.Pitch.HalfLength - 6f), 0f));
            e.TestKick(scorer, new Vec3(end * 20f, 0f, 0.5f), true);
            for (int i = 0; i < 120 && e.Phase != MatchPhase.GoalPause; i++)
            {
                e.Tick();
            }

            Assert.That(e.Phase, Is.EqualTo(MatchPhase.GoalPause));
            return e;
        }

        [Test]
        public void BetweenWalls_TheScorerRunsTowardsHisTeamMates()
        {
            MatchEngine e = IndoorGoal();
            float end = e.Teams[0].AttackDirection, from = e.Celebrator.Pos.X * end;
            Run(e, 3f, () => Assert.That(Math.Abs(e.Celebrator.Pos.Y), Is.LessThan(e.Pitch.HalfWidth - 1f), "no termina contra la pared"));
            Assert.That(e.Celebrator.Pos.X * end, Is.LessThan(from - 3f), "corre hacia el medio");
        }

        [Test]
        public void BetweenWalls_TheBallIsAlsoTakenFromTheNet()
        {
            MatchEngine e = IndoorGoal(m =>
            {
                m.Teams[1].Stats.Goals = 2;
                m.Config.Celebration.HurryFrom = 0f;
            });
            Assert.That(e.Celebration.Style, Is.EqualTo(CelebrationStyle.Hurry));
            bool carried = false;
            Run(e, e.Celebration.Seconds - 0.1f, () => carried |= e.Celebrator.Action == PlayerAction.CarryBall);
            Assert.That(carried, Is.True);
        }

        /// <summary>Gol del 9 local con el equipo cerca; devuelve el motor recién entrado en la pausa.</summary>
        private static MatchEngine Goal(CelebrationStyle wanted, Action<MatchEngine> before = null, float x = 40f)
        {
            for (ulong seed = 1; seed < 60; seed++)
            {
                MatchEngine e = MatchEngineTests.NewEngine(seed);
                e.TestBeginOpenPlay();
                for (int i = 0; i < 22; i++)
                {
                    e.TestPlace(e.Players[i], new Vec2(20f + 1.5f * (i % 11), i < 11 ? -14f + i : 16f + i % 11));
                    e.Players[i].DecisionTimer = e.Players[i].OwnerTimer = 1000f;
                }

                before?.Invoke(e);
                MatchPlayer shooter = e.Teams[0].Players[1 + (int)(seed % 10)]; // cada partido empieza por otro festejo
                e.TestPlace(shooter, new Vec2(x, 1f));
                e.TestPlace(e.Teams[1].Players[0], new Vec2(48f, 12f));
                e.TestKick(shooter, new Vec3(30f, -2f, 0.5f), true);
                for (int i = 0; i < 120 && e.Phase == MatchPhase.Playing; i++)
                {
                    e.Tick();
                }

                if (e.Phase == MatchPhase.GoalPause && e.Celebration.Style == wanted)
                {
                    Assert.That(e.Celebrator, Is.SameAs(shooter));
                    return e;
                }
            }

            throw new AssertionException("ningún gol con el festejo " + wanted);
        }

        private static void Run(MatchEngine e, float seconds, Action each = null)
        {
            for (int i = 0; i < seconds * e.Config.TickRate && e.Phase == MatchPhase.GoalPause; i++)
            {
                e.Tick();
                each?.Invoke();
            }
        }

        [Test]
        public void ThoseWhoStayFar_CelebrateToo_TwoOfThemInAHug()
        {
            MatchEngine e = Goal(CelebrationStyle.HandToEar);
            MatchPlayer a = e.CelebrationFriend(0), b = e.CelebrationFriend(1), keeper = e.Teams[e.Celebrator.Team].Players[0];
            Assert.That(a, Is.Not.Null);
            Assert.That(new[] { a.Team, b.Team }, Is.All.EqualTo(e.Celebrator.Team));
            Assert.That(new[] { a, b }, Has.None.EqualTo(e.Celebrator).And.None.EqualTo(keeper));
            bool keeperCheered = false;
            float hugged = 0f;
            Run(e, e.Celebration.Seconds - 0.1f, () =>
            {
                keeperCheered |= keeper.Action == PlayerAction.ArmsUp;
                hugged += a.Action == PlayerAction.Hug && b.Action == PlayerAction.Hug && Vec2.Distance(a.Pos, b.Pos) < C.RingDistance ? 1f / e.Config.TickRate : 0f;
            });
            Assert.That(keeperCheered, Is.True, "el arquero lo grita desde su área");
            Assert.That(hugged, Is.GreaterThan(3f), "el abrazo dura lo suficiente para mostrarlo");
        }

        [Test]
        public void TheTwoFriends_StopAndFaceEachOther_BeforeTheHug()
        {
            MatchEngine e = Goal(CelebrationStyle.HandToEar);
            MatchPlayer a = e.CelebrationFriend(0), b = e.CelebrationFriend(1);
            bool started = false;
            Run(e, e.Celebration.Seconds - 0.1f, () =>
            {
                if (started || a.Action != PlayerAction.Hug)
                {
                    return;
                }

                started = true;
                Vec2 between = (b.Pos - a.Pos).Normalized;
                Assert.That(Math.Max(a.Speed, b.Speed), Is.LessThanOrEqualTo(C.StandSpeed), "no se abrazan corriendo");
                Assert.That(Vec2.Dot(Vec2.FromAngle(a.Heading), between), Is.GreaterThan(0.7f), "de frente");
                Assert.That(Vec2.Dot(Vec2.FromAngle(b.Heading), between), Is.LessThan(-0.7f), "de frente");
            });
            Assert.That(started, Is.True);
        }

        [Test]
        public void OnceBesideHim_NobodySprintsAgain([Values(CelebrationStyle.Corner, CelebrationStyle.Badge, CelebrationStyle.HandToEar)] CelebrationStyle style)
        {
            MatchEngine e = Goal(style);
            HashSet<MatchPlayer> arrived = new HashSet<MatchPlayer>(), placed = new HashSet<MatchPlayer>();
            float fastest = 0f, farthest = 0f;
            Run(e, e.Celebration.Seconds - 0.2f, () =>
            {
                if (e.Celebrator.Action != PlayerAction.Hug)
                {
                    placed.UnionWith(arrived.Where(p => Vec2.Distance(p.Pos, p.Target) < e.Config.Player.StopRadius)); // el que todavía llega caminando no cuenta
                    farthest = placed.Select(p => Vec2.Distance(p.Pos, p.Target)).Append(0f).Max();
                }

                foreach (MatchPlayer p in e.Teams[0].Players.Where(p => p != e.Celebrator && e.Celebrator.Speed < 0.5f && Vec2.Distance(p.Pos, e.Celebrator.Pos) < 3f))
                {
                    if (p.Speed < 1f)
                    {
                        arrived.Add(p);
                    }
                    else if (arrived.Contains(p))
                    {
                        fastest = Math.Max(fastest, p.Speed);
                    }
                }
            });
            Assert.That(arrived, Is.Not.Empty);
            Assert.That(fastest, Is.LessThan(4.5f), "para dos pasos no salen en un pique");
            Assert.That(farthest, Is.LessThan(0.5f), "esperan en su lugar: no se van caminando de costado");
        }

        [Test]
        public void TheHug_ClosesAllAroundTheScorer()
        {
            MatchEngine e = Goal(CelebrationStyle.HandToEar);
            Run(e, e.Celebration.Seconds - 0.2f);
            MatchPlayer scorer = e.Celebrator;
            Assert.That(scorer.Action, Is.EqualTo(PlayerAction.Hug));
            MatchPlayer[] inner = e.Teams[0].Players.Where(p => p != scorer).OrderBy(p => Vec2.Distance(p.Pos, scorer.Pos)).Take(C.HugMates).ToArray();
            float[] angles = inner.Select(p => (p.Pos - scorer.Pos).Angle).OrderBy(x => x).ToArray();
            for (int i = 0; i < angles.Length; i++)
            {
                float gap = i + 1 < angles.Length ? angles[i + 1] - angles[i] : angles[0] + 2f * MathF.PI - angles[i];
                Assert.That(gap * 180f / MathF.PI, Is.InRange(70f, 110f), "repartidos: ninguno encima de otro ni un lado vacío");
            }

            Assert.That(inner.Select(p => Vec2.Dot(Vec2.FromAngle(p.Heading), (scorer.Pos - p.Pos).Normalized)), Is.All.GreaterThan(0.7f), "todos mirando al goleador");
        }

        [Test]
        public void BetweenWalls_TheTwoMatesHugHimFromTheFront()
        {
            MatchEngine e = IndoorGoal();
            Run(e, e.Celebration.Seconds - 0.2f);
            MatchPlayer scorer = e.Celebrator;
            Assert.That(scorer.Action, Is.EqualTo(PlayerAction.Hug));
            Vec2 ahead = Vec2.FromAngle(scorer.Heading);
            MatchPlayer[] mates = e.Teams[scorer.Team].Players.Where(p => p != scorer && p.Action == PlayerAction.Hug).ToArray();
            Assert.That(mates.Length, Is.EqualTo(2));
            Assert.That(mates.Select(p => Vec2.Dot((p.Pos - scorer.Pos).Normalized, ahead)), Is.All.GreaterThan(0.4f), "uno a cada lado de su pecho, no por la espalda");
            Assert.That(Vec2.Distance(mates[0].Pos, mates[1].Pos), Is.GreaterThan(0.6f));
        }

        [TestCase(CelebrationStyle.Corner, PlayerAction.Celebrate)]
        [TestCase(CelebrationStyle.KneeSlide, PlayerAction.KneeSlide)]
        [TestCase(CelebrationStyle.HandToEar, PlayerAction.HandToEar)]
        [TestCase(CelebrationStyle.Badge, PlayerAction.BadgeKiss)]
        [TestCase(CelebrationStyle.Leap, PlayerAction.Leap)]
        [TestCase(CelebrationStyle.Cradle, PlayerAction.Cradle)]
        [TestCase(CelebrationStyle.Dive, PlayerAction.BellySlide)]
        [TestCase(CelebrationStyle.Applaud, PlayerAction.ApplaudStand)]
        [TestCase(CelebrationStyle.FistJump, PlayerAction.FistJump)]
        public void TheScorerRunsPosesAndEndsInAHug(CelebrationStyle style, PlayerAction pose)
        {
            MatchEngine e = Goal(style);
            MatchPlayer scorer = e.Celebrator;
            var order = new List<PlayerAction>();
            float hugging = 0f, closest = float.MaxValue;
            int most = 0;
            Run(e, e.Celebration.Seconds - 0.1f, () =>
            {
                if (order.Count == 0 || order[order.Count - 1] != scorer.Action) order.Add(scorer.Action);
                if (scorer.Action != PlayerAction.Hug) return;
                hugging += 1f / e.Config.TickRate;
                most = Math.Max(most, e.Teams[0].Players.Count(p => p != scorer && Vec2.Distance(p.Pos, scorer.Pos) < 2.2f));
                closest = Math.Min(closest, e.Teams[0].Players.Where(p => p != scorer).Min(p => Vec2.Distance(p.Pos, scorer.Pos)));
            });
            Assert.That(order, Is.EqualTo(new[] { PlayerAction.CelebrateRun, pose, PlayerAction.Hug }), string.Join(" ", order));
            Assert.That(hugging, Is.GreaterThan(1.5f), "el abrazo se tiene que ver");
            Assert.That(most, Is.EqualTo(e.Celebration.Mates), "llegan todos los que salieron a festejar");
            Assert.That(closest, Is.LessThan(0.8f), "abrazados, no parados alrededor");
        }

        [TestCase(CelebrationStyle.Corner, PlayerAction.Celebrate)]
        [TestCase(CelebrationStyle.HandToEar, PlayerAction.HandToEar)]
        [TestCase(CelebrationStyle.Badge, PlayerAction.BadgeKiss)]
        [TestCase(CelebrationStyle.Leap, PlayerAction.Leap)]
        [TestCase(CelebrationStyle.Cradle, PlayerAction.Cradle)]
        [TestCase(CelebrationStyle.Dive, PlayerAction.BellySlide)]
        [TestCase(CelebrationStyle.Applaud, PlayerAction.ApplaudStand)]
        [TestCase(CelebrationStyle.FistJump, PlayerAction.FistJump)]
        public void TheGesture_ComesSoon_AndIsHeldLongEnoughToBeSeen(CelebrationStyle style, PlayerAction pose)
        {
            MatchEngine e = Goal(style);
            float from = -1f, held = 0f, hug = -1f, alone = AloneSeconds(style);
            Run(e, e.Celebration.Seconds - 0.1f, () =>
            {
                if (e.Celebrator.Action == pose)
                {
                    from = from < 0f ? e.CelebrationClock : from;
                    held += 1f / e.Config.TickRate;
                }
                else if (e.Celebrator.Action == PlayerAction.Hug && hug < 0f)
                {
                    hug = e.CelebrationClock;
                }
            });
            Assert.That(from, Is.InRange(0.5f, 3f), "llega y hace su gesto enseguida");
            Assert.That(held, Is.GreaterThanOrEqualTo(alone - 0.05f), "el gesto dura lo que tiene que durar: no lo comen el frenado ni el abrazo");
            Assert.That(hug, Is.InRange(from + alone - 0.05f, e.Celebration.Seconds - 1.8f), "y queda tiempo para la hinchada y el abrazo");
        }

        private static float AloneSeconds(CelebrationStyle style) => style switch
        {
            CelebrationStyle.Corner => C.DanceSeconds, CelebrationStyle.Leap => C.LeapSeconds, CelebrationStyle.Cradle => C.CradleSeconds, CelebrationStyle.Dive => C.DiveSeconds, _ => C.PoseSeconds
        };

        [Test]
        public void TheLeap_TurnsHisBackToTheStand_AndLandsFacingIt()
        {
            MatchEngine e = Goal(CelebrationStyle.Leap);
            MatchPlayer scorer = e.Celebrator;
            float posing = 0f, away = 1f, landed = -1f;
            Run(e, e.Celebration.Seconds - 0.1f, () =>
            {
                if (scorer.Action != PlayerAction.Leap) return;
                posing += 1f / e.Config.TickRate;
                float towards = Vec2.Dot(Vec2.FromAngle(scorer.Heading), e.CelebrationFacing);
                if (posing < C.LeapAt) away = Math.Min(away, towards);
                else if (posing > C.LeapAt + 0.5f) landed = Math.Max(landed, towards);
            });
            Assert.That(away, Is.LessThan(-0.95f), "antes de saltar les muestra el dorsal");
            Assert.That(landed, Is.GreaterThan(0.98f), "y cae de cara a la gente");
        }

        [Test]
        public void TheCradle_IsRockedByTheWholeRow_FacingTheStand()
        {
            MatchEngine e = Goal(CelebrationStyle.Cradle);
            MatchPlayer scorer = e.Celebrator;
            int most = 0;
            Run(e, e.Celebration.Seconds - 0.1f, () =>
            {
                if (scorer.Action != PlayerAction.Cradle) return;
                MatchPlayer[] row = e.Teams[0].Players.Where(p => p.Action == PlayerAction.Cradle).ToArray();
                most = Math.Max(most, row.Length);
                foreach (MatchPlayer p in row.Where(p => p != scorer))
                {
                    Assert.That(Math.Abs(Vec2.Dot(p.Pos - scorer.Pos, e.CelebrationFacing)), Is.LessThan(0.6f), "en la misma línea: nadie lo tapa");
                }
            });
            Assert.That(most, Is.GreaterThanOrEqualTo(3), "el goleador y al menos dos compañeros");
        }

        [Test]
        public void TheDive_SlidesALongWay_AndStaysInsideThePitch()
        {
            MatchEngine e = Goal(CelebrationStyle.Dive);
            MatchPlayer scorer = e.Celebrator;
            Vec2? from = null;
            float far = 0f;
            Run(e, e.Celebration.Seconds - 0.1f, () =>
            {
                if (scorer.Action != PlayerAction.BellySlide) return;
                from ??= scorer.Pos;
                far = Math.Max(far, Vec2.Distance(from.Value, scorer.Pos));
                Assert.That(Math.Abs(scorer.Pos.X), Is.LessThanOrEqualTo(e.Pitch.HalfLength + 0.01f));
                Assert.That(Math.Abs(scorer.Pos.Y), Is.LessThanOrEqualTo(e.Pitch.HalfWidth + 0.01f));
            });
            Assert.That(far, Is.GreaterThan(1.2f), "resbala, no se cae");
        }

        [Test]
        public void WhileTheScorerRuns_NobodyRunsOnTopOfHim()
        {
            MatchEngine e = Goal(CelebrationStyle.HandToEar);
            float glued = 0f;
            Run(e, e.Celebration.Seconds - 0.1f, () =>
            {
                bool running = e.Celebrator.Action == PlayerAction.CelebrateRun && e.CelebrationClock > 1.5f;
                if (running && e.Teams[0].Players.Any(p => p != e.Celebrator && Vec2.Distance(p.Pos, e.Celebrator.Pos) < 1f)) glued += 1f / e.Config.TickRate;
            });
            Assert.That(glued, Is.LessThan(0.3f), "los compañeros lo siguen de atrás: no lo tapan");
        }

        [Test]
        public void TheBeatenKeeperAndDefendersAreDejected_AndNobodyIsLeftFrozen()
        {
            MatchEngine e = Goal(CelebrationStyle.Badge);
            Run(e, 1.5f);
            Assert.That(e.Teams[1].Players[0].Action, Is.EqualTo(PlayerAction.Dejected));
            Assert.That(e.Teams[1].Players.Count(p => p.Action == PlayerAction.Dejected), Is.InRange(3, 1 + e.Config.Celebration.DejectedRivals));
            Run(e, 20f);
            Assert.That(e.Phase, Is.EqualTo(MatchPhase.SetPiece), "sigue el saque del medio");
            Assert.That(e.Ball.Pos.Horizontal.Length, Is.LessThan(0.5f));
            Assert.That(e.Players.Any(p => p.Celebrating), Is.False);
        }

        [Test]
        public void LosingLate_TheScorerCarriesTheBallToTheCentre()
        {
            MatchEngine e = Goal(CelebrationStyle.Hurry, m =>
            {
                m.Teams[1].Stats.Goals = 2;
                m.Config.Celebration.HurryFrom = 0f;
            }, 46f);
            bool carried = false;
            float nearest = float.MaxValue;
            Run(e, e.Celebration.Seconds - 0.1f, () =>
            {
                if (e.Celebrator.Action != PlayerAction.CarryBall) return;
                carried = true;
                Assert.That(Vec2.Distance(e.Ball.Pos.Horizontal, e.Celebrator.Pos), Is.LessThan(0.5f), "el balón va en sus manos");
                nearest = Math.Min(nearest, e.Celebrator.Pos.Length);
            });
            Assert.That(carried, Is.True);
            Assert.That(nearest, Is.LessThan(42f), "sale corriendo hacia el medio");
            Assert.That(e.Celebration.Seconds, Is.LessThan(C.NormalSeconds));
        }

        [Test]
        public void SkippingTheCelebration_GoesOnRightAway()
        {
            MatchEngine e = Goal(CelebrationStyle.Corner);
            Run(e, 0.5f);
            e.SkipCelebration();
            Run(e, e.Config.Celebration.SkipSeconds + 0.1f);
            Assert.That(e.Phase, Is.EqualTo(MatchPhase.SetPiece));
        }

        [Test]
        public void TheCelebrationNeverChangesTheMatch()
        {
            // El mismo partido con festejos bien distintos: ni el azar, ni la energía, ni el reloj dependen de ellos.
            string Play(Action<CelebrationConfig> change, ulong seed)
            {
                var cfg = new MatchConfig();
                change(cfg.Celebration);
                MatchEngine e = MatchEngineTests.NewEngine(seed, cfg: cfg);
                MatchEngineTests.RunToEnd(e);
                return string.Join("|", Enumerable.Range(0, e.Events.Count).Select(i => e.Events[i]).Select(x => x.Type + ":" + x.PlayerIndex + ":" + x.Minute.ToString("F2"))) + "|" + e.Players.Sum(p => p.Stamina).ToString("F3");
            }

            int goals = 0;
            for (ulong seed = 1; seed <= 4; seed++)
            {
                string normal = Play(c => { c.ShortSeconds = 6f; }, seed);
                string calm = Play(c => { c.ShortSeconds = c.NormalSeconds = 6f; c.LongSeconds = 12f; c.MinMates = 0; c.MaxMates = 1; c.RunMeters = 3f; c.DejectedRivals = 0; }, seed);
                goals += normal.Split('|').Count(x => x.StartsWith("Goal:"));
                Assert.That(calm, Is.EqualTo(normal), "semilla " + seed);
            }

            Assert.That(goals, Is.GreaterThan(2), "si no hay goles, la prueba no prueba nada");
        }
    }
}
