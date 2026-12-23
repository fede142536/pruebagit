using System.Linq;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>Voleas, localía, finales con el arquero arriba y cancha mojada (D-211).</summary>
    public class MatchVarietyTests
    {
        private static MatchEngine Engine(ulong seed, float homeSupport = 0f, MatchConfig cfg = null)
        {
            cfg = cfg ?? new MatchConfig();
            var rng = new SeededRandom(seed);
            IRandom teams = rng.Fork("teams");
            MatchTeamSetup home = RosterFactory.CreateTeam(teams, "H", 65f, Formations.F442, cfg.Styles[0]);
            MatchTeamSetup away = RosterFactory.CreateTeam(teams, "A", 65f, Formations.F442, cfg.Styles[0]);
            home.HomeSupport = homeSupport;
            return new MatchEngine(cfg, rng.Fork("engine"), home, away);
        }

        private static void Clear(MatchEngine e, params MatchPlayer[] keep)
        {
            foreach (MatchPlayer p in e.Players.Where(p => !keep.Contains(p)))
            {
                e.TestPlace(p, new Vec2(p.Team == 0 ? -40f : 45f, 30f));
            }
        }

        /// <summary>Balón que cae a la altura de la rodilla delante de un delantero, frente al arco.</summary>
        private static MatchEngine FallingBall(bool human, bool shoot, out MatchPlayer striker, float z = 1f)
        {
            var cfg = new MatchConfig();
            cfg.Finishing.VolleyChance = 5f; // siempre la intenta
            MatchEngine e = Engine(3, 0f, cfg);
            e.SetHuman(0, human);
            e.TestBeginOpenPlay();
            striker = e.Teams[0].Players[10];
            Clear(e, striker, e.Teams[1].Players[0]);
            e.TestPlace(e.Teams[1].Players[0], new Vec2(51f, 0f));
            e.TestPlace(striker, new Vec2(40f, 0f));
            e.TestPlaceBall(new Vec3(40.3f, 0f, z), new Vec3(0f, 0f, -1f), e.Teams[1].Players[2]);
            if (human)
            {
                e.Teams[0].Controlled = striker;
                e.SetInput(0, new MatchInput { Shoot = shoot });
            }

            e.Tick();
            return e;
        }

        [Test]
        public void Ai_VolleysABallThatDropsInFrontOfGoal()
        {
            MatchEngine e = FallingBall(false, false, out MatchPlayer striker);
            Assert.That(striker.Stats.Shots, Is.EqualTo(1));
            Assert.That(e.BuildReport().Shots.Single().Volley, Is.True);
            Assert.That(e.Ball.Vel.X, Is.GreaterThan(12f));
        }

        [Test]
        public void Human_OnlyVolleysWhenAskedTo()
        {
            FallingBall(true, false, out MatchPlayer quiet);
            Assert.That(quiet.Stats.Shots, Is.Zero, "nadie patea sin que se lo pidan");
            FallingBall(true, true, out MatchPlayer asked);
            Assert.That(asked.Stats.Shots, Is.EqualTo(1));
        }

        [Test]
        public void Volley_NeedsTheRightHeight()
        {
            FallingBall(false, false, out MatchPlayer low, 0.1f);
            FallingBall(false, false, out MatchPlayer high, 2.2f);
            Assert.That(low.Stats.Shots, Is.Zero, "a ras del piso se controla");
            Assert.That(high.Stats.Shots, Is.Zero, "por arriba se cabecea o pasa");
        }

        [Test]
        public void Ai_ShootsFromCloseMidAndLongRange()
        {
            int close = 0, mid = 0, far = 0;
            for (ulong s = 1; s <= 40; s++)
            {
                MatchEngine e = Engine(s);
                MatchEngineTests.RunToEnd(e);
                foreach (ShotRecord shot in e.BuildReport().Shots)
                {
                    if (shot.Distance < 11f) close++;
                    else if (shot.Distance < 18f) mid++;
                    else far++;
                }
            }

            float all = close + mid + far;
            Assert.That(close / all, Is.GreaterThan(0.08f), "llegan al fondo y definen de cerca");
            Assert.That(far / all, Is.GreaterThan(0.18f), "prueban de media distancia");
            Assert.That(mid / all, Is.LessThan(0.68f), "ya no sale casi todo del mismo lugar");
        }

        [Test]
        public void Crowd_HelpsTheHomeSide_AndDerbiesMore()
        {
            MatchEngine full = Engine(1, 1f), empty = Engine(1);
            MatchPlayer home = full.Teams[0].Players[9], away = full.Teams[1].Players[9];
            Assert.That(full.TestCrowdError(home), Is.LessThan(1f));
            Assert.That(full.TestCrowdError(away), Is.GreaterThan(1f));
            Assert.That(empty.TestCrowdError(empty.Teams[0].Players[9]), Is.EqualTo(1f), "sin público no hay localía");
            Assert.That(empty.TestCrowdError(empty.Teams[1].Players[9]), Is.EqualTo(1f));
            float usual = full.TestCrowdError(away);
            full.Teams[0].Rivalry = full.Teams[1].Rivalry = (RivalryLevel)3;
            Assert.That(full.TestCrowdError(away), Is.GreaterThan(usual), "en un clásico pesa más");
        }

        private static MatchEngine LateCorner(int homeGoals, int awayGoals, float minute, bool human = false, Mentality mentality = Mentality.Balanced)
        {
            MatchEngine e = Engine(7);
            e.SetHuman(0, human);
            if (human)
            {
                e.SetTactics(0, mentality, PressLevel.Normal);
            }

            e.TestBeginOpenPlay();
            e.TestSetClock(2, minute);
            e.Teams[0].Stats.Goals = homeGoals;
            e.Teams[1].Stats.Goals = awayGoals;
            float dir = e.Teams[0].AttackDirection;
            e.TestStartSetPiece(RestartKind.Corner, 0, new Vec2(dir * 52f, 33f));
            return e;
        }

        [Test]
        public void Keeper_GoesUpOnlyWhenLosingByOneAtTheDeath()
        {
            Assert.That(LateCorner(0, 1, 89f).KeeperIsUp(0), Is.True);
            Assert.That(LateCorner(0, 1, 70f).KeeperIsUp(0), Is.False, "falta mucho");
            Assert.That(LateCorner(1, 1, 89f).KeeperIsUp(0), Is.False, "empatando se queda");
            Assert.That(LateCorner(0, 3, 89f).KeeperIsUp(0), Is.False, "ya está perdido");
        }

        [Test]
        public void HumanKeeper_GoesUpOnlyWithAllOutAttack()
        {
            Assert.That(LateCorner(0, 1, 89f, true).KeeperIsUp(0), Is.False);
            Assert.That(LateCorner(0, 1, 89f, true, Mentality.VeryAttacking).KeeperIsUp(0), Is.True);
        }

        [Test]
        public void KeeperUp_ReachesTheBox_AndRunsBackWhenTheBallIsLost()
        {
            MatchEngine e = LateCorner(0, 1, 88f);
            MatchPlayer keeper = e.Teams[0].Players[0];
            float dir = e.Teams[0].AttackDirection;
            e.TestPlace(keeper, new Vec2(-dir * 20f, 0f)); // ya esperaba adelantado
            float reached = float.MinValue;
            for (int i = 0; i < 60 * 12 && e.Phase == MatchPhase.SetPiece; i++)
            {
                e.Tick();
                reached = System.Math.Max(reached, dir * keeper.Pos.X);
            }

            Assert.That(reached, Is.GreaterThan(35f), "llegó al área rival");
            e.TestGiveBall(e.Teams[1].Players[3]);
            e.TestPlace(e.Teams[1].Players[3], new Vec2(0f, 20f));
            for (int i = 0; i < 60; i++)
            {
                e.Tick();
            }

            Assert.That(e.KeeperIsUp(0), Is.False);
            Assert.That(dir * keeper.Pos.X, Is.LessThan(reached), "vuelve corriendo");
        }

        [Test]
        public void LosingSide_RestartsQuickly_AndLeaderTakesItsTime()
        {
            MatchEngine late = LateCorner(0, 1, 88f);
            Assert.That(late.TestTimeWasteFactor(0), Is.LessThan(1f));
            Assert.That(late.TestTimeWasteFactor(1), Is.GreaterThan(1f));
            MatchEngine early = LateCorner(0, 1, 50f);
            Assert.That(early.TestTimeWasteFactor(0), Is.EqualTo(1f));
            Assert.That(early.TestTimeWasteFactor(1), Is.EqualTo(1f));
        }

        [TestCase(20f, true)]
        [TestCase(-51f, false)]
        public void Ai_ShootsFromAfar_OnlyAtAnEmptyNet(float keeperX, bool shoots)
        {
            MatchEngine e = Engine(5);
            e.TestBeginOpenPlay();
            MatchPlayer carrier = e.Teams[1].Players[9];
            Clear(e, carrier);
            e.TestPlace(e.Teams[0].Players[0], new Vec2(keeperX, 5f));
            e.TestPlace(carrier, new Vec2(-5f, 0f)); // a 47 m del arco
            e.TestGiveBall(carrier);
            for (int i = 0; i < 15; i++)
            {
                e.Tick();
            }

            Assert.That(carrier.Stats.Shots > 0, Is.EqualTo(shoots));
        }

        [Test]
        public void Rain_ChangesTheGame()
        {
            var dry = new MatchConfig();
            var wet = new MatchConfig();
            wet.ApplyWeather(MatchWeather.Rain);
            Assert.That(wet.Ball.BounceFriction, Is.InRange(dry.Ball.BounceFriction, 1f), "el pique patina");
            Assert.That(wet.Ball.Restitution, Is.LessThan(dry.Ball.Restitution));
            Assert.That(wet.Player.KeeperCatchMaxSpeed, Is.LessThan(dry.Player.KeeperCatchMaxSpeed), "al arquero se le escapa");
            Assert.That(wet.Player.TurnRate, Is.LessThan(dry.Player.TurnRate));
            Assert.That(wet.Rules.SlideDeceleration, Is.LessThan(dry.Rules.SlideDeceleration));
            Assert.That(wet.Player.StaminaDrainSprint, Is.GreaterThan(dry.Player.StaminaDrainSprint));
            Assert.That(wet.Finishing.LongShotChance, Is.GreaterThan(dry.Finishing.LongShotChance));
        }
    }
}
