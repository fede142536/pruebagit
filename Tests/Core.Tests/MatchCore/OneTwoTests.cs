using System.Linq;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>Pared, marca personal y jugadas de córner ensayadas (D-194).</summary>
    public sealed class OneTwoTests
    {
        private static MatchEngine Open(ulong seed)
        {
            MatchEngine e = MatchEngineTests.NewEngine(seed);
            e.TestBeginOpenPlay();
            for (int i = 0; i < e.Players.Length; i++)
            {
                e.TestPlace(e.Players[i], new Vec2(e.Players[i].Team == 0 ? -40f : 45f * e.Teams[0].AttackDirection, -30f + 2.7f * i));
            }

            return e;
        }

        private static MatchEngine HumanWithMate(ulong seed, out MatchPlayer me, out MatchPlayer mate)
        {
            MatchEngine e = Open(seed);
            float dir = e.Teams[0].AttackDirection;
            e.SetHuman(0, true);
            me = e.Teams[0].Players[8];
            mate = e.Teams[0].Players[9];
            e.TestPlace(me, new Vec2(0f, 0f));
            e.TestPlace(mate, new Vec2(dir * 8f, 6f));
            e.TestGiveBall(me);
            return e;
        }

        private static MatchEngine StartOneTwo(ulong seed, out MatchPlayer me, out MatchPlayer mate)
        {
            MatchEngine e = HumanWithMate(seed, out me, out mate);
            e.SetInput(0, new MatchInput { OneTwo = true, Move = new Vec2(e.Teams[0].AttackDirection * 0.8f, 0.6f) });
            e.Tick();
            Assert.That(e.OneTwoRunner, Is.SameAs(me), "la pared arrancó");
            Assert.That(e.OneTwoPartner, Is.SameAs(mate));
            e.SetInput(0, new MatchInput());
            return e;
        }

        private static void Run(MatchEngine e, float seconds, System.Func<bool> until = null)
        {
            for (int i = 0; i < 60 * seconds && (until == null || !until()); i++)
            {
                e.Tick();
            }
        }

        [Test]
        public void HumanOneTwo_WithNobodyWhereItIsAimed_FindsTheBestPlacedTeammate()
        {
            int received = 0;
            for (ulong seed = 1; seed <= 20; seed++)
            {
                MatchEngine e = HumanWithMate(seed, out MatchPlayer me, out MatchPlayer mate);
                float dir = e.Teams[0].AttackDirection;
                MatchPlayer marked = e.Teams[0].Players[7];
                e.TestPlace(mate, new Vec2(-dir * 4f, 18f)); // más lejos que una pared común, y de costado
                e.TestPlace(marked, new Vec2(-dir * 4f, -9f));
                e.TestPlace(e.Teams[1].Players[7], new Vec2(-dir * 4.5f, -7.5f)); // tapado
                me.Heading = new Vec2(dir, 0f).Angle;
                e.SetInput(0, new MatchInput { OneTwo = true });
                e.Tick();
                Assert.That(e.OneTwoPartner, Is.SameAs(mate), "sin joystick y sin nadie adelante no se queda sin hacer nada, semilla " + seed);
                e.SetInput(0, new MatchInput());
                Run(e, 2.5f, () => e.Owner == mate);
                received += e.Owner == mate ? 1 : 0;
            }

            Assert.That(received, Is.GreaterThanOrEqualTo(15), "y casi siempre le llega");
        }

        [Test]
        public void HumanOneTwo_ThePersonTakesTheReceiver_AndDecidesWhenToGiveItBack()
        {
            int received = 0, completed = 0;
            for (ulong seed = 1; seed <= 20; seed++)
            {
                MatchEngine e = StartOneTwo(seed, out MatchPlayer me, out MatchPlayer mate);
                float dir = e.Teams[0].AttackDirection, start = dir * me.Pos.X;
                Assert.That(e.Teams[0].Controlled, Is.SameAs(mate), "con el toque, la persona pasa al que recibe");
                Run(e, 2f, () => e.Owner == mate);
                if (e.Owner != mate)
                {
                    continue;
                }

                received++;
                Run(e, 2f);
                Assert.That(e.Owner, Is.SameAs(mate), "sin tocar nada, la pelota no se devuelve sola");
                Assert.That(dir * me.Pos.X, Is.GreaterThan(start + 10f), "el que tocó salió corriendo por su cuenta");
                Assert.That(e.OneTwoRunnerFree, Is.True, "sin rivales cerca, está solo");
                e.SetInput(0, new MatchInput { Pass = true }); // sin apuntar: el pase va al que picó
                e.Tick();
                e.SetInput(0, new MatchInput());
                e.Tick(); // el control cambia en el paso siguiente al toque
                Assert.That(e.Teams[0].Controlled, Is.SameAs(me), "devuelta la pared, la persona vuelve al que corre");
                Run(e, 4f, () => e.Owner == me);
                completed += e.Owner == me ? 1 : 0;
            }

            Assert.That(received, Is.GreaterThanOrEqualTo(18));
            Assert.That(completed, Is.GreaterThanOrEqualTo(received - 2), "la devolución le llega");
        }

        [Test]
        public void HumanOneTwo_CanBeGivenBackFirstTime()
        {
            int first = 0;
            for (ulong seed = 1; seed <= 20; seed++)
            {
                MatchEngine e = StartOneTwo(seed, out MatchPlayer me, out MatchPlayer mate);
                e.SetInput(0, new MatchInput { Pass = true }); // pide el pase con la pelota todavía en viaje
                bool stopped = false;
                Run(e, 4f, () =>
                {
                    stopped |= e.Owner == mate;
                    return e.Owner == me;
                });
                first += e.Owner == me && !stopped ? 1 : 0;
            }

            Assert.That(first, Is.GreaterThanOrEqualTo(14), "la pared de primera sale");
        }

        [Test]
        public void TheRunner_GetsAwayFromHisMarker_WhileThePersonWaits()
        {
            int free = 0;
            const int n = 40;
            for (ulong seed = 1; seed <= n; seed++)
            {
                MatchEngine e = HumanWithMate(seed, out MatchPlayer me, out _);
                e.Config.Rules.FoulBase = 0f; // acá se mide al que pica, no si a la persona le hacen falta mientras aguanta
                float dir = e.Teams[0].AttackDirection;
                e.TestPlace(e.Teams[1].Players[3], new Vec2(dir * 3f, -1.5f)); // tiene un rival encima
                e.TestPlace(e.Teams[1].Players[4], new Vec2(dir * 14f, -6f));
                e.SetInput(0, new MatchInput { OneTwo = true, Move = new Vec2(dir * 0.8f, 0.6f) });
                e.Tick();
                e.SetInput(0, new MatchInput { Shield = true });
                bool alone = false;
                Run(e, 5f, () => alone |= e.OneTwoRunnerFree);
                free += alone ? 1 : 0;
            }

            Assert.That(free, Is.GreaterThanOrEqualTo(n / 2), "esperando, la mayoría de las veces termina quedando solo aunque arranque marcado");
        }

        [Test]
        public void ThePassButton_StillObeysTheStick_WhenItPointsElsewhere()
        {
            MatchEngine e = StartOneTwo(2, out MatchPlayer me, out MatchPlayer mate);
            float dir = e.Teams[0].AttackDirection;
            MatchPlayer other = e.Teams[0].Players[5];
            Run(e, 2f, () => e.Owner == mate);
            Run(e, 1f);
            e.TestPlace(other, mate.Pos + new Vec2(-dir * 10f, 0f));
            Assert.That(e.PreviewPassTarget(0, new Vec2(-dir, 0f), false), Is.SameAs(other), "apuntando para atrás, el pase va atrás");
            Assert.That(e.PreviewPassTarget(0, Vec2.Zero, false), Is.SameAs(me), "sin apuntar, al que picó");
        }

        [Test]
        public void OneTwo_IsCancelled_WhenARivalWinsTheBall_AndTheHumanGetsNormalControlBack()
        {
            MatchEngine e = HumanWithMate(3, out _, out _);
            e.SetInput(0, new MatchInput { OneTwo = true, Move = new Vec2(e.Teams[0].AttackDirection * 0.8f, 0.6f) });
            e.Tick();
            Assert.That(e.OneTwoRunner, Is.Not.Null);
            e.TestGiveBall(e.Teams[1].Players[5]);
            e.SetInput(0, new MatchInput());
            e.Tick();
            Assert.That(e.OneTwoRunner, Is.Null);
            Assert.That(e.OneTwoPartner, Is.Null);
        }

        [Test]
        public void AiPlaysOneTwos_InOrdinaryMatches()
        {
            int started = 0;
            MatchPlayer last = null;
            for (ulong seed = 1; seed <= 4; seed++)
            {
                MatchEngine e = MatchEngineTests.NewEngine(seed);
                for (int i = 0; i < 60 * 60 * 15 && !e.IsFinished; i++)
                {
                    e.Tick();
                    started += e.OneTwoRunner != null && e.OneTwoRunner != last ? 1 : 0;
                    last = e.OneTwoRunner;
                }
            }

            Assert.That(started, Is.GreaterThan(8), "la IA también arma paredes");
        }

        [Test]
        public void TheAiPartner_WaitsForTheRunnerToBeAlone_AndGivesItBack()
        {
            int held = 0, returned = 0, alone = 0;
            float freedom = 0f;
            for (ulong seed = 1; seed <= 24; seed++)
            {
                MatchEngine e = MatchEngineTests.NewEngine(seed);
                MatchPlayer runner = null, partner = null;
                bool owned = false;
                for (int i = 0; i < 60 * 60 * 15 && !e.IsFinished; i++)
                {
                    e.Tick();
                    if (e.OneTwoRunner != null && e.OneTwoPartner != null)
                    {
                        (runner, partner, owned) = (e.OneTwoRunner, e.OneTwoPartner, owned && runner == e.OneTwoRunner || e.Owner == e.OneTwoPartner);
                        continue;
                    }

                    if (runner != null)
                    {
                        held += owned ? 1 : 0;
                        if (e.OneTwoRunner == runner && e.LastToucher == partner)
                        {
                            float space = e.TestNearestOpponentDistance(runner.Pos, runner.Team);
                            returned++;
                            freedom += space;
                            alone += space >= e.Config.Moves.OneTwoFreeDistance ? 1 : 0;
                        }

                        runner = null;
                        owned = false;
                    }
                }
            }

            TestContext.WriteLine($"paredes con la pelota en el que recibe {held}, devueltas {returned}, con el otro solo {alone}, aire medio {freedom / returned:0.0} m");
            Assert.That(returned, Is.GreaterThan(held / 3));
            Assert.That(alone, Is.GreaterThan(returned / 2), "la mayoría se devuelve cuando el que picó está solo");
        }

        private const ulong MarkMatches = 24;

        /// <summary>Distancia media entre el marcador y el rival mientras el rival tiene el balón en otra parte.</summary>
        private static float MeanDistance(bool manMark)
        {
            float sum = 0f;
            int n = 0;
            for (ulong seed = 1; seed <= MarkMatches; seed++)
            {
                MatchEngine e = MatchEngineTests.NewEngine(seed);
                MatchPlayer marker = e.Teams[0].Players[2], star = e.Teams[1].Players[9];
                if (manMark)
                {
                    Assert.That(e.SetManMark(marker, star), Is.True);
                }

                for (int i = 0; i < 60 * 120; i++)
                {
                    e.Tick();
                    if (e.Phase == MatchPhase.Playing && e.Owner != null && e.Owner.Team == 1 && e.Owner != star)
                    {
                        sum += Vec2.Distance(marker.Pos, star.Pos);
                        n++;
                    }
                }
            }

            return sum / n;
        }

        [Test]
        public void ManMark_KeepsTheMarkerMuchCloserToHisRival()
        {
            // Medido con 480 partidos: 6,0 m contra 13,1 m (0,46). Con 24 partidos la razón va de 0,42 a 0,56 (desde D-290 la zona
            // también queda algo más cerca); con tres, como estaba antes, llegaba a 0,79 por azar.
            float zone = MeanDistance(false), man = MeanDistance(true);
            Assert.That(man, Is.LessThan(zone * 0.62f), $"personal {man:0.0} m contra zona {zone:0.0} m");
        }

        [Test]
        public void ManMark_RejectsInvalidPairs_AndKeepsOneMarkerPerRival()
        {
            MatchEngine e = MatchEngineTests.NewEngine(1);
            MatchPlayer a = e.Teams[0].Players[4], b = e.Teams[0].Players[5], star = e.Teams[1].Players[9];
            Assert.That(e.SetManMark(e.Teams[0].Players[0], star), Is.False, "un arquero no marca");
            Assert.That(e.SetManMark(a, e.Teams[1].Players[0]), Is.False, "al arquero no se lo marca");
            Assert.That(e.SetManMark(a, b), Is.False, "a un compañero tampoco");
            Assert.That(e.SetManMark(a, star), Is.True);
            Assert.That(e.SetManMark(b, star), Is.True);
            Assert.That(a.ManMark, Is.Null, "el nuevo marcador reemplaza al anterior");
            Assert.That(b.ManMark, Is.SameAs(star));
            Assert.That(e.SetManMark(b, null), Is.True);
            Assert.That(b.ManMark, Is.Null);
        }

        private static MatchEngine Corner(CornerRoutine routine, ulong seed)
        {
            MatchEngine e = MatchEngineTests.NewEngine(seed);
            e.TestBeginOpenPlay();
            e.SetSetPieces(0, routine, SetPieceMarking.Zonal);
            e.TestStartSetPiece(RestartKind.Corner, 0, new Vec2(e.Teams[0].AttackDirection * e.Pitch.HalfLength, e.Pitch.HalfWidth));
            for (int i = 0; i < 60 * 20 && e.Phase == MatchPhase.SetPiece; i++)
            {
                e.Tick();
            }

            Assert.That(e.Phase, Is.EqualTo(MatchPhase.Playing), "se sacó el córner");
            return e;
        }

        [TestCase(CornerRoutine.NearPost)]
        [TestCase(CornerRoutine.FarPost)]
        [TestCase(CornerRoutine.PenaltySpot)]
        [TestCase(CornerRoutine.EdgeOfBox)]
        [TestCase(CornerRoutine.LateRuns)]
        public void EveryCornerRoutine_EndsInAShotSometimes_ButIsNoCheatCode(CornerRoutine routine)
        {
            const int n = 400; // con 120 el resultado dependía de las semillas (D-276)
            int shots = 0, goals = 0;
            for (ulong seed = 1; seed <= n; seed++)
            {
                MatchEngine e = Corner(routine, seed);
                int before = e.Teams[0].Stats.Shots, scored = e.Teams[0].Stats.Goals;
                for (int i = 0; i < 60 * 6 && e.Phase == MatchPhase.Playing; i++)
                {
                    e.Tick();
                }

                shots += e.Teams[0].Stats.Shots > before ? 1 : 0;
                goals += e.Teams[0].Stats.Goals - scored;
            }

            TestContext.Out.WriteLine($"{routine}: remates {shots}/{n}, goles {goals}");
            Assert.That(shots, Is.InRange(n * 6 / 100, n * 50 / 100), "entre 6 % y 50 % termina en remate (antes de D-194: 1 a 3 %)");
            Assert.That(goals, Is.LessThanOrEqualTo(n * 21 / 100), "ninguna jugada es un gol seguro (medido en 3.000: del 4 % al 16 % según la jugada)");
        }

        [Test]
        public void AHumanDefender_BringsTheCrossDown_AndHeadsItAwayOnlyWhenAsked()
        {
            MatchEngine Defend(bool clear)
            {
                MatchEngine e = Open(5);
                float dir = e.Teams[1].AttackDirection;
                var spot = new Vec2(dir * (e.Pitch.HalfLength - 9f), 0f);
                e.SetHuman(0, true);
                e.TestPlace(e.Teams[0].Players[0], new Vec2(dir * (e.Pitch.HalfLength - 1f), 0f));
                e.TestPlace(e.Teams[0].Players[3], spot);
                e.TestCross(e.Teams[1].Players[7], new Vec3(spot.X, 0f, 2.5f), new Vec3(0f, 0f, -2f));
                e.SetInput(0, new MatchInput { Clear = clear });
                for (int i = 0; i < 20 && e.LastToucher.Team == 1; i++)
                {
                    e.Tick();
                }

                return e;
            }

            MatchEngine down = Defend(false);
            Assert.That(down.Owner, Is.SameAs(down.Teams[0].Players[3]), "sin botón, la controla");
            MatchEngine away = Defend(true);
            Assert.That(away.Owner, Is.Null, "con DESPEJE, la rechaza");
            Assert.That(away.LastToucher, Is.SameAs(away.Teams[0].Players[3]));
        }

        /// <summary>Centro que baja sobre dos rivales pegados: ¿quién lo cabecea?</summary>
        private static MatchEngine Duel(ulong seed, float attackerDistance, float defenderDistance)
        {
            MatchEngine e = Open(seed);
            float dir = e.Teams[0].AttackDirection;
            var spot = new Vec2(dir * (e.Pitch.HalfLength - 9f), 0f);
            e.TestPlace(e.Teams[1].Players[0], new Vec2(dir * (e.Pitch.HalfLength - 1f), 0f));
            e.TestPlace(e.Teams[0].Players[9], spot + new Vec2(0f, attackerDistance));
            e.TestPlace(e.Teams[1].Players[3], spot + new Vec2(0f, -defenderDistance));
            e.TestCross(e.Teams[0].Players[7], new Vec3(spot.X, spot.Y, 2.5f), new Vec3(0f, 0f, -2f));
            for (int i = 0; i < 20 && e.LastToucher == e.Teams[0].Players[7]; i++)
            {
                e.Tick();
            }

            return e;
        }

        [Test]
        public void AerialDuel_IsWonByBothSides_AndTheAttackerHeadsAtGoal()
        {
            int attacker = 0, defender = 0;
            for (ulong seed = 1; seed <= 100; seed++)
            {
                MatchEngine e = Duel(seed, 0.6f, 0.6f);
                if (e.LastToucher == e.Teams[0].Players[9])
                {
                    attacker++;
                    Assert.That(e.Teams[0].Stats.Shots, Is.EqualTo(1), "el cabezazo cuenta como remate");
                    Assert.That(e.LastToucher.Action, Is.EqualTo(PlayerAction.Header));
                }
                else if (e.LastToucher == e.Teams[1].Players[3])
                {
                    defender++;
                    Assert.That(e.Teams[0].Stats.Shots, Is.Zero);
                }
            }

            Assert.That(attacker, Is.GreaterThan(15), "a veces gana el atacante");
            Assert.That(defender, Is.GreaterThan(attacker / 2), "y a menudo el defensor");
            Assert.That(attacker + defender, Is.GreaterThan(90), "alguien lo cabecea");
        }

        [Test]
        public void AerialDuel_AHumanTeamHeadsOnlyWhenShootIsPressed()
        {
            int Headers(bool press)
            {
                int n = 0;
                for (ulong seed = 1; seed <= 30; seed++)
                {
                    MatchEngine e = Open(seed);
                    float dir = e.Teams[0].AttackDirection;
                    var spot = new Vec2(dir * (e.Pitch.HalfLength - 9f), 0f);
                    e.SetHuman(0, true);
                    e.TestPlace(e.Teams[0].Players[9], spot);
                    e.TestPlace(e.Teams[1].Players[0], new Vec2(dir * (e.Pitch.HalfLength - 1f), 0f));
                    e.TestCross(e.Teams[0].Players[7], new Vec3(spot.X, 0f, 2.5f), new Vec3(0f, 0f, -2f));
                    e.SetInput(0, new MatchInput { Shoot = press, ShootPower = 0.5f });
                    for (int i = 0; i < 20; i++)
                    {
                        e.Tick();
                    }

                    n += e.Teams[0].Stats.Shots;
                }

                return n;
            }

            Assert.That(Headers(false), Is.Zero, "sin pedirlo, la baja");
            Assert.That(Headers(true), Is.GreaterThan(25), "con TIRO, cabecea");
        }

        [Test]
        public void LateRunsCorner_AttackersWaitOutsideAndEnterWithTheCross()
        {
            MatchEngine e = Corner(CornerRoutine.LateRuns, 4);
            float dir = e.Teams[0].AttackDirection;
            MatchPlayer[] runners = e.Teams[0].Players.Where(p => p.RunOrderTimer > 0f).ToArray();
            float Depth() => runners.Average(p => dir * p.Pos.X);
            float waiting = Depth();
            Assert.That(waiting, Is.LessThan(e.Pitch.HalfLength - 14f), "esperan lejos del arco");
            for (int i = 0; i < 70; i++)
            {
                e.Tick();
            }

            Assert.That(Depth(), Is.GreaterThan(waiting + 1.5f), "entran corriendo");
        }
    }
}
