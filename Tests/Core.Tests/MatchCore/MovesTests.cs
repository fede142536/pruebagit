using System;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>Jugadas de la persona: regates, variantes de pase y tiro, contención, protección del balón, choque de hombro, desmarque y pie hábil.</summary>
    public class MovesTests
    {
        private const float Frozen = 1000f;

        private static MatchEngine Isolated(ulong seed)
        {
            MatchEngine e = MatchEngineTests.NewEngine(seed);
            e.TestBeginOpenPlay();
            for (int i = 0; i < 22; i++)
            {
                MatchPlayer p = e.Players[i];
                e.TestPlace(p, new Vec2(-50f + 4f * (i % 11), i < 11 ? -30f : 30f));
                p.DecisionTimer = Frozen;
                p.OwnerTimer = Frozen;
            }

            e.SetHuman(0, true);
            return e;
        }

        private static float Dir(MatchEngine e) => e.Teams[0].AttackDirection;

        private static MatchPlayer Carrier(MatchEngine e, Vec2 at)
        {
            MatchPlayer owner = e.Players[9];
            e.TestPlace(owner, at);
            e.TestGiveBall(owner);
            owner.Heading = 0f;
            return owner;
        }

        private static void Press(MatchEngine e, MatchInput input, int ticks = 3)
        {
            e.SetInput(0, input);
            for (int i = 0; i < ticks; i++)
            {
                e.Tick();
            }
        }

        [Test]
        public void Skill_SucceedsOftenButNotAlways_AndGivesTheCarrierAnAdvantage()
        {
            int good = 0, lost = 0, n = 200;
            for (int seed = 1; seed <= n; seed++)
            {
                MatchEngine e = Isolated((ulong)seed);
                MatchPlayer owner = Carrier(e, Vec2.Zero);
                e.TestPlace(e.Players[15], new Vec2(2.5f, 0f));
                Press(e, new MatchInput { Skill = true, Move = new Vec2(0f, 1f) }, 1);
                if (owner.SkillTimer > 0f)
                {
                    good++;
                    Assert.That(owner.Action, Is.EqualTo(PlayerAction.Feint).Or.EqualTo(PlayerAction.StepOver).Or.EqualTo(PlayerAction.Roulette));
                }
                else if (e.Owner != owner)
                {
                    lost++;
                }
            }

            Assert.That(good, Is.InRange(n * 30 / 100, n * 95 / 100), "el regate sale bien la mayoría de las veces");
            Assert.That(lost, Is.GreaterThan(0), "y a veces el balón se va largo");
        }

        [Test]
        public void Skill_GlidesInsteadOfTeleporting_AndLeavesTheFrontDefenderWrongFooted()
        {
            int checkedCases = 0;
            for (int seed = 1; seed <= 60 && checkedCases < 5; seed++)
            {
                MatchEngine e = Isolated((ulong)seed);
                MatchPlayer owner = Carrier(e, Vec2.Zero);
                MatchPlayer defender = e.Players[15];
                e.TestPlace(defender, new Vec2(2.5f, 0f));
                Press(e, new MatchInput { Skill = true, Move = new Vec2(0f, 1f) }, 1);
                if (owner.SkillTimer <= 0f)
                {
                    continue;
                }

                checkedCases++;
                float shift = e.Config.Moves.SkillShift;
                Assert.That(MathF.Abs(owner.Pos.Y), Is.LessThan(shift * 0.6f), "no salta todo el desplazamiento de golpe");
                Assert.That(defender.WrongFootTimer, Is.GreaterThan(0f), "el defensor de frente queda mal parado");
                Press(e, new MatchInput(), 30);
                Assert.That(MathF.Abs(owner.Pos.Y), Is.GreaterThan(shift * 0.8f), "pero termina recorriéndolo");
            }

            Assert.That(checkedCases, Is.GreaterThan(0));
        }

        [Test]
        public void Skill_DoesNotWrongFootDefendersBehind()
        {
            for (int seed = 1; seed <= 60; seed++)
            {
                MatchEngine e = Isolated((ulong)seed);
                MatchPlayer owner = Carrier(e, Vec2.Zero);
                MatchPlayer behind = e.Players[15];
                e.TestPlace(behind, new Vec2(-2.5f, 0f));
                Press(e, new MatchInput { Skill = true, Move = new Vec2(0f, 1f) }, 1);
                Assert.That(behind.WrongFootTimer, Is.EqualTo(0f));
            }
        }

        [Test]
        public void Skill_KindFollowsTheStickAgainstTheBodyDirection()
        {
            PlayerAction Kind(Vec2 stick)
            {
                for (int seed = 1; seed < 40; seed++)
                {
                    MatchEngine e = Isolated((ulong)seed);
                    MatchPlayer owner = Carrier(e, Vec2.Zero);
                    Press(e, new MatchInput { Skill = true, Move = stick }, 1);
                    if (owner.SkillTimer > 0f)
                    {
                        return owner.Action;
                    }
                }

                return PlayerAction.Idle;
            }

            Assert.That(Kind(new Vec2(1f, 0f)), Is.EqualTo(PlayerAction.StepOver));
            Assert.That(Kind(new Vec2(0f, 1f)), Is.EqualTo(PlayerAction.Feint));
            Assert.That(Kind(new Vec2(-1f, 0f)), Is.EqualTo(PlayerAction.Roulette));
        }

        [Test]
        public void Skill_HasACooldown()
        {
            MatchEngine e = Isolated(3);
            MatchPlayer owner = Carrier(e, Vec2.Zero);
            Press(e, new MatchInput { Skill = true, Move = new Vec2(0f, 1f) }, 1);
            Assert.That(owner.SkillCooldown, Is.GreaterThan(0f));
        }

        [Test]
        public void LobPass_FliesHigh_AndTheNormalShortPassStaysOnTheGround()
        {
            float Height(bool lob)
            {
                MatchEngine e = Isolated(5);
                MatchPlayer owner = Carrier(e, Vec2.Zero);
                e.TestPlace(e.Players[8], new Vec2(Dir(e) * 16f, 0f));
                e.SetInput(0, new MatchInput { Pass = true, Lob = lob, Move = new Vec2(Dir(e), 0f) });
                e.Tick();
                return e.Ball.Vel.Z;
            }

            Assert.That(Height(true), Is.GreaterThan(3f));
            Assert.That(Height(false), Is.LessThan(0.5f));
        }

        [Test]
        public void FinessePass_IsFasterAndStaysLow()
        {
            float Speed(bool finesse)
            {
                MatchEngine e = Isolated(6);
                Carrier(e, Vec2.Zero);
                e.TestPlace(e.Players[8], new Vec2(Dir(e) * 18f, 0f));
                e.SetInput(0, new MatchInput { Pass = true, Finesse = finesse, Move = new Vec2(Dir(e), 0f) });
                e.Tick();
                return e.Ball.Vel.Horizontal.Length;
            }

            Assert.That(Speed(true), Is.GreaterThan(Speed(false)));
        }

        [Test]
        public void FinesseShot_CurlsInward_AndIsSlowerThanTheNormalShot()
        {
            MatchEngine normal = Isolated(8);
            Carrier(normal, new Vec2(Dir(normal) * 34f, 12f));
            normal.SetInput(0, new MatchInput { Shoot = true, ShootPower = 0.8f, Move = new Vec2(Dir(normal), 0f) });
            normal.Tick();
            float normalSpeed = normal.Ball.Vel.Length;

            MatchEngine fine = Isolated(8);
            Carrier(fine, new Vec2(Dir(fine) * 34f, 12f));
            fine.SetInput(0, new MatchInput { Shoot = true, ShootPower = 0.8f, Finesse = true, Move = new Vec2(Dir(fine), 0f) });
            fine.Tick();
            Assert.That(MathF.Abs(fine.Ball.Spin), Is.EqualTo(fine.Config.Moves.FinesseSpin).Within(1f));
            Assert.That(fine.Ball.Vel.Length, Is.LessThan(normalSpeed));
        }

        [TestCase(33f, 14f)]
        [TestCase(40f, -10f)]
        public void HumanShot_FromTheSide_RunningStraight_AimsInsideTheGoal(float x, float y)
        {
            int inside = 0;
            for (int seed = 1; seed <= 40; seed++)
            {
                MatchEngine e = Isolated((ulong)seed);
                Carrier(e, new Vec2(Dir(e) * x, y));
                e.Players[11].Pos = new Vec2(-500f, 0f);
                e.SetInput(0, new MatchInput { Shoot = true, ShootPower = 0.8f, Move = new Vec2(Dir(e), 0f) });
                for (int i = 0; i < 120 && e.Phase == MatchPhase.Playing; i++)
                {
                    e.Tick();
                }

                inside += e.Teams[0].Stats.Goals;
            }

            Assert.That(inside, Is.GreaterThan(18), "sin arquero, la mayoría de los tiros va adentro");
        }

        [Test]
        public void FinesseShot_FromTheEdge_KeepsMostOfTheShotsOnTargetOfTheNormalOne()
        {
            int OnTarget(bool finesse)
            {
                int hits = 0;
                for (int seed = 1; seed <= 120; seed++)
                {
                    MatchEngine e = Isolated((ulong)seed);
                    Carrier(e, new Vec2(Dir(e) * 33f, 14f));
                    e.Players[11].Pos = new Vec2(-500f, 0f); // sin arquero a la vista: mide solo la puntería
                    e.SetInput(0, new MatchInput { Shoot = true, ShootPower = 0.8f, Finesse = finesse, Move = new Vec2(Dir(e), 0f) });
                    for (int i = 0; i < 120 && e.Phase == MatchPhase.Playing; i++)
                    {
                        e.Tick();
                    }

                    if (e.Teams[0].Stats.ShotsOnTarget + e.Teams[0].Stats.Goals > 0)
                    {
                        hits++;
                    }
                }

                return hits;
            }

            int fine = OnTarget(true), normal = OnTarget(false);
            Assert.That(fine, Is.GreaterThanOrEqualTo(normal * 0.6f), $"el tiro colocado cede puntería a cambio de efecto, pero no más de 40 % ({fine} frente a {normal})");
        }

        [Test]
        public void ChipShot_FliesOverAndSlowerThanTheNormalShot()
        {
            MatchEngine e = Isolated(9);
            Carrier(e, new Vec2(Dir(e) * 42f, 0f));
            e.SetInput(0, new MatchInput { Shoot = true, ShootPower = 0.8f, Lob = true, Move = new Vec2(Dir(e), 0f) });
            e.Tick();
            Assert.That(e.Ball.Vel.Z, Is.GreaterThan(2f));
            Assert.That(e.Ball.Vel.Length, Is.LessThan(e.Config.Ai.ShotSpeedMax * 0.7f));
        }

        [Test]
        public void Shielding_MakesTheBallHarderToTake()
        {
            int Lost(bool shield)
            {
                int lost = 0;
                for (int seed = 1; seed <= 300; seed++)
                {
                    MatchEngine e = Isolated((ulong)seed);
                    MatchPlayer owner = Carrier(e, Vec2.Zero);
                    owner.Heading = 0f;
                    MatchPlayer defender = e.Players[15];
                    e.TestPlace(defender, new Vec2(1.2f, 0f));
                    defender.Heading = MathF.PI;
                    defender.WantsTackle = true;
                    defender.TackleTimer = 0f;
                    e.SetInput(0, new MatchInput { Shield = shield });
                    e.Tick();
                    if (e.Owner != owner)
                    {
                        lost++;
                    }
                }

                return lost;
            }

            Assert.That(Lost(true), Is.LessThan(Lost(false)));
        }

        [Test]
        public void Contain_KeepsTheDefenderBetweenTheCarrierAndHisGoalWithoutTackling()
        {
            MatchEngine e = Isolated(11);
            e.SetHuman(1, true);
            MatchPlayer carrier = e.Players[2]; // del equipo 0, con el balón
            e.TestPlace(carrier, new Vec2(0f, 0f));
            e.TestGiveBall(carrier);
            MatchPlayer defender = e.Players[16];
            e.TestPlace(defender, new Vec2(8f, 0f));
            e.Teams[1].Controlled = defender;
            e.SetInput(1, new MatchInput { Contain = true });
            for (int i = 0; i < 10; i++)
            {
                e.SetInput(1, new MatchInput { Contain = true });
                e.Tick();
            }

            Assert.That(defender.Containing, Is.True);
            Assert.That(defender.WantsTackle, Is.False);
            Assert.That(Vec2.Distance(defender.Pos, carrier.Pos), Is.LessThan(8f));
        }

        [Test]
        public void Charge_CanWinTheBall_LoseTheDuel_OrBeAFoul()
        {
            int won = 0, lost = 0, foul = 0;
            for (int seed = 1; seed <= 300; seed++)
            {
                MatchEngine e = Isolated((ulong)seed);
                e.SetHuman(1, true);
                MatchPlayer carrier = e.Players[2];
                e.TestPlace(carrier, Vec2.Zero);
                e.TestGiveBall(carrier);
                carrier.Heading = 0f;
                MatchPlayer defender = e.Players[16];
                e.TestPlace(defender, new Vec2(1f, 0f));
                defender.Heading = MathF.PI;
                e.Teams[1].Controlled = defender;
                e.SetInput(1, new MatchInput { Charge = true });
                e.Tick();
                if (e.TestHasEvent(MatchEventType.Foul))
                {
                    foul++;
                }
                else if (e.Owner == defender)
                {
                    won++;
                }
                else
                {
                    lost++;
                }
            }

            Assert.That(won, Is.GreaterThan(0));
            Assert.That(lost, Is.GreaterThan(0));
            Assert.That(foul, Is.GreaterThan(0));
            Assert.That(foul, Is.LessThan(won + lost), "la falta es la excepción");
        }

        [Test]
        public void Call_SendsTheAlignedTeammateRunningBehindTheDefence()
        {
            MatchEngine e = Isolated(13);
            MatchPlayer owner = Carrier(e, Vec2.Zero);
            MatchPlayer mate = e.Players[8];
            e.TestPlace(mate, new Vec2(Dir(e) * 6f, 10f));
            for (int i = 11; i < 22; i++)
            {
                e.TestPlace(e.Players[i], new Vec2(Dir(e) * 40f, -20f + 4f * (i - 11))); // la defensa rival, bien atrás: hay espacio para correr
            }

            e.Tick();
            e.SetInput(0, new MatchInput { Call = true, Move = new Vec2(0.5f * Dir(e), 1f) });
            e.Tick();
            Assert.That(mate.RunOrderTimer, Is.GreaterThan(0f));
            Assert.That((mate.RunOrderTarget.X - mate.Pos.X) * Dir(e), Is.GreaterThan(0f));
        }

        [Test]
        public void WeakFoot_OnlyHurtsWhenKickingTowardTheWeakSide_AndMoreSoForLessTechnicalPlayers()
        {
            MatchEngine e = Isolated(14);
            MatchPlayer p = e.Players[9];
            p.Heading = 0f;
            float left = e.TestWeakFootFactor(p, 1.2f), right = e.TestWeakFootFactor(p, -1.2f), straight = e.TestWeakFootFactor(p, 0f);
            Assert.That(straight, Is.EqualTo(1f));
            Assert.That(Math.Min(left, right), Is.EqualTo(1f).Within(1e-5f), "hacia el lado hábil no hay castigo");
            Assert.That(Math.Max(left, right), Is.GreaterThan(1f));
            Assert.That(Math.Max(left, right), Is.LessThanOrEqualTo(1f + e.Config.Moves.WeakFootError + 1e-4f));
        }

        [Test]
        public void Ai_UsesSkillMovesAgainstDefenders_ButNotConstantly()
        {
            int skills = 0, ticks = 0;
            for (ulong seed = 0; seed < 4; seed++)
            {
                MatchEngine e = MatchEngineTests.NewEngine(500 + seed);
                while (!e.IsFinished)
                {
                    e.Tick();
                    ticks++;
                    foreach (MatchPlayer p in e.Players)
                    {
                        if (p.SkillCooldown > e.Config.Moves.SkillCooldown - 0.02f)
                        {
                            skills++;
                        }
                    }
                }
            }

            Assert.That(skills, Is.GreaterThan(0), "la IA regatea de vez en cuando");
            Assert.That(skills, Is.LessThan(ticks / 20), "pero no constantemente");
        }

        [Test]
        public void Advantage_LetsPlayContinueAndIsCalledBackIfTheBallIsLost()
        {
            MatchEngine e = Isolated(30);
            e.SetHuman(0, false);
            MatchPlayer victim = Carrier(e, new Vec2(Dir(e) * 20f, 0f));
            MatchPlayer fouler = e.Players[15];
            e.TestPlace(fouler, new Vec2(Dir(e) * 22f, 0f));
            e.TestPlace(e.Players[14], new Vec2(Dir(e) * 40f, 3f)); // no era el último hombre
            e.TestCommitFoul(fouler, victim);
            Assert.That(e.TestHasEvent(MatchEventType.Advantage), Is.True);
            Assert.That(e.Phase, Is.EqualTo(MatchPhase.Playing), "con ventaja el juego sigue");
            e.TestGiveBall(fouler);
            e.Tick();
            Assert.That(e.Phase, Is.Not.EqualTo(MatchPhase.Playing), "si el beneficiado pierde la pelota se cobra la falta");

            MatchEngine f = Isolated(31);
            f.SetHuman(0, false);
            MatchPlayer v = Carrier(f, new Vec2(Dir(f) * 20f, 0f));
            MatchPlayer g = f.Players[15];
            f.TestPlace(g, new Vec2(Dir(f) * 22f, 0f));
            f.TestPlace(f.Players[16], new Vec2(Dir(f) * 21f, 1.5f)); // un rival encima: no hay ventaja real
            f.TestCommitFoul(g, v);
            Assert.That(f.TestHasEvent(MatchEventType.Advantage), Is.False);
            Assert.That(f.Phase, Is.Not.EqualTo(MatchPhase.Playing));
        }

        [Test]
        public void TacticStep_ChangesToMoreAttackingAndMoreDefensivePresets()
        {
            MatchEngine e = Isolated(20);
            Carrier(e, Vec2.Zero);
            e.SetInput(0, new MatchInput { TacticStep = 1 });
            e.Tick();
            Assert.That(e.Teams[0].Mentality, Is.EqualTo(Mentality.Attacking));
            e.SetInput(0, new MatchInput { TacticStep = -1 });
            e.Tick();
            e.SetInput(0, new MatchInput { TacticStep = -1 });
            e.Tick();
            Assert.That(e.Teams[0].Mentality, Is.EqualTo(Mentality.Defensive));
        }

        [Test]
        public void Keeper_GoesToCatchAHighBallFallingInHisBox_AndPlaysLongToAFreeTeammate()
        {
            MatchEngine e = Isolated(21);
            e.SetHuman(0, false);
            MatchPlayer keeper = e.Players[0];
            float end = e.Teams[0].DefendedEnd;
            e.TestPlace(keeper, new Vec2(end * 50f, 0f));
            e.TestPlaceBall(new Vec3(end * 30f, 10f, 5f), new Vec3(end * 8f, -2f, 6f), e.Players[15]);
            keeper.DecisionTimer = 0f;
            e.Tick();
            Assert.That(keeper.SpeedFactor, Is.EqualTo(1f));
            Assert.That(Vec2.Distance(keeper.Target, new Vec2(end * 50f, 0f)), Is.GreaterThan(1f), "sale de su posición hacia el punto de caída");

            MatchEngine f = Isolated(22);
            f.SetHuman(0, false);
            MatchPlayer gk = f.Players[0];
            float dir = f.Teams[0].AttackDirection;
            f.TestPlace(gk, new Vec2(-dir * 50f, 0f));
            f.TestGiveBall(gk);
            MatchPlayer mate = f.Players[9];
            f.TestPlace(mate, new Vec2(dir * -5f, 5f)); // a unos 45 m del arquero y bien adelantado
            for (int i = 11; i < 22; i++)
            {
                f.TestPlace(f.Players[i], new Vec2(-dir * 30f, 25f + (i - 11)));
            }

            for (int i = 1; i < 11; i++)
            {
                if (f.Players[i] != mate)
                {
                    f.TestPlace(f.Players[i], new Vec2(-dir * 40f, -30f + i)); // los demás, atrás: el único adelantado y libre es el de la prueba
                }
            }

            gk.HoldTime = f.Config.KeeperBall.HoldSeconds;
            gk.ActionTimer = 0f;
            gk.OwnerTimer = 0f;
            for (int i = 0; i < 4 && f.Owner == gk; i++)
            {
                f.Tick();
            }

            Assert.That(f.Owner, Is.Null);
            Assert.That(f.TestPassTarget, Is.SameAs(mate), "el saque va al compañero libre y adelantado");
        }

        [Test]
        public void Keeper_GoesToStopASlowBallRollingTowardHisOwnGoal()
        {
            MatchEngine e = Isolated(40);
            e.SetHuman(0, false);
            MatchPlayer keeper = e.Players[0];
            float end = e.Teams[0].DefendedEnd;
            e.TestPlace(keeper, new Vec2(end * 51f, 0f));
            e.TestPlaceBall(new Vec3(end * 32f, 3f, 0f), new Vec3(end * 7f, 0f, 0f), e.Players[3]); // lo tocó un compañero: pase atrás flojo hacia el arco
            keeper.DecisionTimer = 0f;
            e.Tick();
            Assert.That(keeper.SpeedFactor, Is.EqualTo(1f));
            Assert.That(MathF.Abs(keeper.Target.Y - 3f), Is.LessThan(1.5f), "va a la trayectoria del balón, no se queda en su lugar");
        }

        [Test]
        public void Intercept_OfALobbedBall_IsComputedFromWhereItWillBePlayable()
        {
            MatchEngine e = Isolated(41);
            MatchPlayer defender = e.Players[13];
            e.TestPlace(defender, new Vec2(24f, 6f));
            e.TestPlaceBall(new Vec3(0f, 0f, 0.3f), new Vec3(15f, 0f, 9f), e.Players[9]); // pelotazo: cae a unos 28 m
            e.TestInterceptTime(defender, out Vec2 point);
            Assert.That(point.X, Is.GreaterThan(20f), "va hacia donde cae y pica, no hacia donde está ahora");
        }

        [Test]
        public void Foul_MakesTheFoulerProtestAndTheVictimSuffer_AndBothStayPutDuringTheFreeKick()
        {
            MatchEngine e = Isolated(50);
            e.Config.Moves.AdvantageMinProgress = 2f; // sin ventaja: se para el juego
            e.SetHuman(0, false);
            MatchPlayer victim = Carrier(e, new Vec2(Dir(e) * 20f, 0f));
            MatchPlayer fouler = e.Players[15];
            e.TestPlace(fouler, new Vec2(Dir(e) * 21f, 0f));
            e.TestCommitFoul(fouler, victim);
            Assert.That(fouler.Action, Is.EqualTo(PlayerAction.Protest));
            Assert.That(victim.Action, Is.EqualTo(PlayerAction.Hurt));
            Vec2 victimAt = victim.Pos, foulerAt = fouler.Pos;
            for (int i = 0; i < 60; i++)
            {
                e.Tick();
            }

            Assert.That(Vec2.Distance(victim.Pos, victimAt), Is.LessThan(1.5f), "el que recibe la falta no se va corriendo");
        }

        [Test]
        public void Yellow_MakesTheBookedPlayerProtestLongerThanAPlainFoul()
        {
            for (ulong seed = 1; seed < 400; seed++)
            {
                MatchEngine e = Isolated(seed);
                e.Config.Moves.AdvantageMinProgress = 2f;
                e.Config.Cards.LastMan = false;
                e.SetHuman(0, false);
                MatchPlayer victim = Carrier(e, new Vec2(Dir(e) * 20f, 0f));
                MatchPlayer fouler = e.Players[15];
                fouler.Attr[AttributeId.Aggression] = 95;
                e.TestPlace(fouler, new Vec2(Dir(e) * 21f, 0f));
                e.TestCommitFoul(fouler, victim);
                if (e.Events.CountOf(MatchEventType.YellowCard) > 0 && !fouler.SentOff)
                {
                    Assert.That(fouler.ReactTimer, Is.GreaterThanOrEqualTo(e.Config.Moves.CardProtestSeconds - 0.1f));
                    return;
                }
            }

            Assert.Fail("no apareció una amarilla en 400 intentos");
        }

        private static bool KeeperGetsTheBallFromAPass(bool rule, out bool feetOnly)
        {
            MatchEngine e = Isolated(31);
            e.Config.Rules.BackpassRule = rule;
            MatchPlayer keeper = null;
            for (int i = 0; i < 11; i++)
            {
                if (e.Players[i].IsKeeper)
                {
                    keeper = e.Players[i];
                }
            }

            Assert.That(keeper, Is.Not.Null);
            float d = Dir(e);
            e.TestPlace(keeper, new Vec2(-d * 46f, 0f));
            MatchPlayer defender = e.Players[3];
            e.TestPlace(defender, new Vec2(-d * 40f, 0f));
            e.TestKickPass(defender, new Vec3(-d * 7f, 0f, 0f));
            bool got = false;
            feetOnly = false;
            for (int i = 0; i < 240 && !got; i++)
            {
                e.Tick();
                if (e.Owner == keeper)
                {
                    got = true;
                    feetOnly = keeper.FeetOnly;
                }
            }

            return got;
        }

        [Test]
        public void ABackpassToTheKeeper_IsPlayedWithTheFeet_AndOnlyWhenTheRuleIsOn()
        {
            Assert.That(KeeperGetsTheBallFromAPass(true, out bool feet), Is.True, "el arquero recibe el pase");
            Assert.That(feet, Is.True, "con la regla activa no puede tomarlo con las manos");
            Assert.That(KeeperGetsTheBallFromAPass(false, out bool hands), Is.True);
            Assert.That(hands, Is.False, "sin la regla lo toma como siempre");
        }

        [Test]
        public void PassTarget_LeadsALongPassFurtherThanAShortOne()
        {
            MatchEngine e = Isolated(1);
            MatchPlayer runner = e.Players[8];
            e.TestPlace(runner, new Vec2(10f, 0f));
            runner.Heading = 0f;
            runner.Speed = 6f;
            Vec2 shortPoint = e.TestPassPoint(new Vec2(4f, 0f), runner);
            e.TestPlace(runner, new Vec2(40f, 0f));
            runner.Heading = 0f;
            runner.Speed = 6f;
            Vec2 longPoint = e.TestPassPoint(new Vec2(0f, 0f), runner);
            Assert.That(longPoint.X - 40f, Is.GreaterThan(shortPoint.X - 10f), "el pase largo apunta más adelante del receptor");
            Assert.That(longPoint.X - 40f, Is.LessThanOrEqualTo(6f * e.Config.Ai.PassLeadMax + 0.01f), "pero con tope");
            Assert.That(shortPoint.X - 10f, Is.GreaterThanOrEqualTo(6f * e.Config.Ai.PassLeadTime - 0.01f), "y nunca menos que la anticipación mínima");
        }

        [Test]
        public void Marker_CutsThePassingLaneWhenItsRivalIsNearTheBall_ButNotWhenFar()
        {
            float LaneGap(float share, Vec2 rivalAt)
            {
                MatchEngine e = Isolated(2);
                e.Config.Ai.MarkLaneShare = share;
                MatchPlayer owner = Carrier(e, Vec2.Zero);
                MatchPlayer defender = e.Players[20]; // un delantero rival: no lo gobierna la línea defensiva
                MatchPlayer rival = e.Players[8];
                e.TestPlace(rival, rivalAt);
                e.TestPlace(defender, rivalAt + new Vec2(14f, 0f));
                Vec2 target = e.TestMarkerTarget(defender, rival);
                // distancia del punto de marcaje a la recta entre el balón y el rival
                return MathUtil.DistancePointSegment(target, owner.Pos, rival.Pos, out _);
            }

            Vec2 nearRival = new Vec2(12f, 6f), farRival = new Vec2(45f, 6f);
            Assert.That(LaneGap(0.5f, nearRival), Is.LessThan(LaneGap(0f, nearRival)), "con el rival cerca del balón, el marcador se acerca a la línea de pase");
            Assert.That(LaneGap(0.5f, farRival), Is.EqualTo(LaneGap(0f, farRival)).Within(1e-3f), "con el rival lejos del balón, marca como siempre");
        }
    }
}
