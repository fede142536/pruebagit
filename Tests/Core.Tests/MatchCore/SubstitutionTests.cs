using System.Linq;
using Football.Core.Common;
using Football.Core.Data;
using Football.Core.MatchCore;
using NUnit.Framework;
using Football.Core.Domain;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>Cambios con las reglas oficiales y formaciones en vivo.</summary>
    public class SubstitutionTests
    {
        internal static readonly string[] Positions =
            { "POR", "LI", "DFC", "DFC", "LD", "MC", "MC", "MCO", "EI", "ED", "DC", "POR", "DFC", "MC", "MC", "DC", "ED", "LD", "MCD", "DC" };

        internal static MatchEngine NewMatch(ulong seed = 1)
        {
            var config = new MatchConfig();
            TeamDefinition Team(string name) => new TeamDefinition
            {
                Name = name, Formation = "4-3-3", Style = "Balanced",
                Players = Positions.Select((p, i) => new PlayerDefinition { Name = name + i, Position = p, Rating = 60 + i % 15 }).ToArray()
            };

            TeamDefinition a = Team("A"), b = Team("B");
            MatchTeamSetup home = TeamBuilder.Build(a, config, new SeededRandom(seed), SquadSelection.Auto(a, Formations.F433));
            MatchTeamSetup away = TeamBuilder.Build(b, config, new SeededRandom(seed + 1), SquadSelection.Auto(b, Formations.F433));
            var e = new MatchEngine(config, new SeededRandom(seed + 2), home, away);
            e.SetHuman(0, true); // la IA del equipo 0 no hace cambios por su cuenta
            return e;
        }

        /// <summary>Lleva el partido a un parón: balón fuera por la banda.</summary>
        private static void Stoppage(MatchEngine e)
        {
            e.TestBeginOpenPlay();
            e.TestPlaceBall(new Vec3(0f, 33.5f, 0f), new Vec3(0f, 6f, 0f), e.Teams[1].Players[5]);
            for (int i = 0; i < 10 && e.Phase == MatchPhase.Playing; i++)
            {
                e.Tick();
            }

            Assert.That(e.Phase, Is.EqualTo(MatchPhase.SetPiece));
        }

        [Test]
        public void MinorInjury_WithPendingSub_DoesNotCreateARestart()
        {
            MatchEngine e = NewMatch();
            e.TestBeginOpenPlay();
            e.Config.Player.InjuryStartMinute = 0;
            e.Config.Player.InjuryBaseRate = 1f;
            MatchPlayer outgoing = e.Teams[0].Players[7];
            Assert.That(e.RequestSubstitution(0, outgoing, 2), Is.EqualTo(SubstitutionResult.Accepted));
            e.Tick();
            Assert.That(outgoing.Injured, Is.True);
            Assert.That(e.Phase, Is.EqualTo(MatchPhase.Playing));
            Assert.That(e.Teams[0].Players[7], Is.SameAs(outgoing));
            Stoppage(e);
            Assert.That(e.Teams[0].Players[7], Is.Not.SameAs(outgoing));
        }

        [Test]
        public void Substitution_WaitsForAStoppage_ThenTheNewPlayerComesOnFresh()
        {
            MatchEngine e = NewMatch();
            e.TestBeginOpenPlay();
            MatchPlayer tired = e.Teams[0].Players[7];
            tired.Stamina = 0.3f;
            string benchName = e.Teams[0].Bench[2].Name;
            Assert.That(e.RequestSubstitution(0, tired, 2), Is.EqualTo(SubstitutionResult.Accepted));
            e.Tick();
            Assert.That(e.Teams[0].Players[7], Is.SameAs(tired), "con el juego en marcha, todavía no");

            Stoppage(e);
            MatchPlayer incoming = e.Teams[0].Players[7];
            Assert.That(incoming.Name, Is.EqualTo(benchName));
            Assert.That(incoming.Stamina, Is.EqualTo(1f));
            Assert.That(incoming.Index, Is.EqualTo(tired.Index), "ocupa el mismo lugar");
            Assert.That(incoming.Role, Is.EqualTo(Formations.F433.Slots[7].Role), "juega en el puesto del que sale");
            Assert.That(e.Events.CountOf(MatchEventType.Substitution, 0), Is.EqualTo(1));
            Assert.That(e.SubstitutionsLeft(0), Is.EqualTo(4));
            Assert.That(e.WindowsLeft(0), Is.EqualTo(2));
        }

        [Test]
        public void APlayerSentOff_WithAPendingSubstitution_IsNotReplaced_AndTheBenchPlayerStaysAvailable()
        {
            MatchEngine e = NewMatch();
            e.TestBeginOpenPlay();
            MatchPlayer leaving = e.Teams[0].Players[7];
            Assert.That(e.RequestSubstitution(0, leaving, 2), Is.EqualTo(SubstitutionResult.Accepted));
            e.SendOff(leaving, leaving.Pos);
            Assert.That(e.PendingSubstitutions(0), Is.EqualTo(0), "el cambio pedido por el expulsado se cancela");

            Stoppage(e);
            Assert.That(e.Teams[0].Players[7], Is.SameAs(leaving), "nadie entra por un expulsado");
            Assert.That(e.Teams[0].Players[7].SentOff, Is.True);
            Assert.That(e.Events.CountOf(MatchEventType.Substitution, 0), Is.EqualTo(0));
            Assert.That(e.SubstitutionsLeft(0), Is.EqualTo(5));
            Assert.That(e.RequestSubstitution(0, e.Teams[0].Players[6], 2), Is.EqualTo(SubstitutionResult.Accepted), "el suplente sigue disponible");
        }

        [Test]
        public void TheUsersKeeper_CannotHoldTheBallForever()
        {
            MatchEngine e = NewMatch();
            e.TestBeginOpenPlay();
            TeamState team = e.Teams[0];
            MatchPlayer keeper = team.Players[0];
            e.TestPlace(keeper, new Vec2(team.DefendedEnd * (e.Config.Pitch.Length * 0.5f - 6f), 0f));
            e.TestGiveBall(keeper);
            team.Controlled = keeper;
            int ticks = (int)((e.Config.KeeperBall.HoldSeconds + 1f) * e.Config.TickRate);
            for (int i = 0; i < ticks && e.Owner == keeper; i++)
            {
                e.Tick();
            }

            Assert.That(e.Owner, Is.Not.SameAs(keeper), "pasado el tiempo de retención, el arquero la juega");
        }

        [Test]
        public void ASubstitutedPlayer_CannotComeBack_AndABenchPlayerEntersOnlyOnce()
        {
            MatchEngine e = NewMatch();
            Stoppage(e);
            MatchPlayer out1 = e.Teams[0].Players[6];
            Assert.That(e.RequestSubstitution(0, out1, 0), Is.EqualTo(SubstitutionResult.Accepted));
            Assert.That(e.RequestSubstitution(0, e.Teams[0].Players[5], 0), Is.EqualTo(SubstitutionResult.PlayerUnavailable));
            Assert.That(e.RequestSubstitution(0, out1, 1), Is.EqualTo(SubstitutionResult.InvalidOutgoing), "ya tiene un cambio pedido");
            e.Tick();
            Assert.That(e.RequestSubstitution(0, out1, 1), Is.EqualTo(SubstitutionResult.InvalidOutgoing), "ya no está en el campo");
            Assert.That(e.Teams[0].SubstitutedOut, Does.Contain(out1.Name));
        }

        [Test]
        public void FiveSubstitutions_InThreeWindows_AreTheMaximum()
        {
            MatchEngine e = NewMatch();
            // Ventana 1: dos cambios en el mismo parón.
            Stoppage(e);
            Assert.That(e.RequestSubstitution(0, e.Teams[0].Players[5], 0), Is.EqualTo(SubstitutionResult.Accepted));
            Assert.That(e.RequestSubstitution(0, e.Teams[0].Players[6], 1), Is.EqualTo(SubstitutionResult.Accepted));
            e.Tick();
            Assert.That(e.WindowsLeft(0), Is.EqualTo(2), "varios cambios en un parón gastan una sola ventana");
            // Ventanas 2 y 3.
            Stoppage(e);
            Assert.That(e.RequestSubstitution(0, e.Teams[0].Players[7], 2), Is.EqualTo(SubstitutionResult.Accepted));
            e.Tick();
            Stoppage(e);
            Assert.That(e.RequestSubstitution(0, e.Teams[0].Players[8], 3), Is.EqualTo(SubstitutionResult.Accepted));
            e.Tick();
            Assert.That(e.WindowsLeft(0), Is.EqualTo(0));
            // Sin ventanas, un nuevo parón no permite más cambios aunque quede cupo.
            Stoppage(e);
            Assert.That(e.SubstitutionsLeft(0), Is.EqualTo(1));
            Assert.That(e.RequestSubstitution(0, e.Teams[0].Players[9], 4), Is.EqualTo(SubstitutionResult.NoWindowsLeft));
        }

        [Test]
        public void HalfTimeSubstitutions_DoNotUseAWindow_ButCountTowardsTheFive()
        {
            MatchEngine e = NewMatch();
            while (e.Half == 1)
            {
                e.Tick();
            }

            Assert.That(e.InHalfTimeBreak, Is.True);
            Assert.That(e.RequestSubstitution(0, e.Teams[0].Players[5], 0), Is.EqualTo(SubstitutionResult.Accepted));
            Assert.That(e.RequestSubstitution(0, e.Teams[0].Players[6], 1), Is.EqualTo(SubstitutionResult.Accepted));
            Assert.That(e.RequestSubstitution(0, e.Teams[0].Players[7], 2), Is.EqualTo(SubstitutionResult.Accepted));
            Assert.That(e.WindowsLeft(0), Is.EqualTo(3), "el entretiempo no gasta ventana");
            Assert.That(e.SubstitutionsLeft(0), Is.EqualTo(2));
            Assert.That(e.RequestSubstitution(0, e.Teams[0].Players[8], 3), Is.EqualTo(SubstitutionResult.Accepted));
            Assert.That(e.RequestSubstitution(0, e.Teams[0].Players[9], 4), Is.EqualTo(SubstitutionResult.Accepted));
            Assert.That(e.RequestSubstitution(0, e.Teams[0].Players[10], 5), Is.EqualTo(SubstitutionResult.NoSubstitutionsLeft));
            e.Tick();
            Assert.That(e.WindowsLeft(0), Is.EqualTo(3), "ya hechos, tampoco");
            Assert.That(e.Teams[0].SubstitutionsUsed, Is.EqualTo(5));
        }

        /// <summary>Pedido: «permití ver quién salió en esa ventana para poder cancelar el cambio en caso de error o para cambiarlo por otro».</summary>
        [Test]
        public void WithTheGameStopped_AChangeCanStillBeCancelled_OrGivenToAnother_UntilPlayGoesOn()
        {
            MatchEngine e = NewMatch();
            Stoppage(e);
            TeamState t = e.Teams[0];
            MatchPlayer first = t.Players[5], second = t.Players[6];
            Assert.That(e.RequestSubstitution(0, first, 0), Is.EqualTo(SubstitutionResult.Accepted));
            Assert.That(e.RequestSubstitution(0, second, 1), Is.EqualTo(SubstitutionResult.Accepted));
            Assert.That(t.Players[5], Is.SameAs(first), "se ve quién sale: todavía está");
            Assert.That(e.PendingIncoming(0, second.Index), Is.SameAs(t.Bench[1]));

            Assert.That(e.CancelSubstitution(0, first), Is.True);
            Assert.That(e.CancelSubstitution(0, first), Is.False, "ya no hay nada que anular");
            Assert.That(t.BenchUsed[0], Is.False, "el suplente vuelve a estar disponible");
            Assert.That(e.PendingBench(0, second.Index), Is.EqualTo(1), "el otro cambio sigue en pie");

            e.CancelSubstitution(0, second); // entra otro por el mismo
            Assert.That(e.RequestSubstitution(0, second, 2), Is.EqualTo(SubstitutionResult.Accepted));
            string enters = t.Bench[2].Name;
            e.Tick();
            Assert.That(t.Players[6].Name, Is.EqualTo(enters));
            Assert.That(t.Players[5], Is.SameAs(first));
            Assert.That(t.SubstitutionsUsed, Is.EqualTo(1), "el anulado no se gasta");
            Assert.That(e.WindowsLeft(0), Is.EqualTo(2));
            Assert.That(e.CancelSubstitution(0, t.Players[6]), Is.False, "ya hecho no se deshace");
        }

        [Test]
        public void InTheManualHalfTime_TheChangesAreMadeWhenTheSecondHalfStarts()
        {
            MatchEngine e = NewMatch();
            e.ManualHalfTime = true;
            while (!e.AwaitingSecondHalf)
            {
                e.Tick();
            }

            string enters = e.Teams[0].Bench[3].Name;
            e.RequestSubstitution(0, e.Teams[0].Players[9], 3);
            e.Tick();
            Assert.That(e.PendingSubstitutions(0), Is.EqualTo(1), "en el descanso se puede corregir");
            e.StartSecondHalf();
            Assert.That(e.Teams[0].Players[9].Name, Is.EqualTo(enters));
            Assert.That(e.WindowsLeft(0), Is.EqualTo(3));
        }

        [Test]
        public void AiTeams_SubstituteTiredPlayers_WithinTheRules()
        {
            int teamsThatSubbed = 0;
            for (ulong seed = 0; seed < 10; seed++)
            {
                MatchEngine e = NewMatch(seed + 20);
                e.SetHuman(0, false);
                while (!e.IsFinished)
                {
                    e.Tick();
                }

                for (int t = 0; t < 2; t++)
                {
                    Assert.That(e.Teams[t].SubstitutionsUsed, Is.LessThanOrEqualTo(5));
                    Assert.That(e.Teams[t].WindowsUsed, Is.LessThanOrEqualTo(3));
                    teamsThatSubbed += e.Teams[t].SubstitutionsUsed > 0 ? 1 : 0;
                }
            }

            Assert.That(teamsThatSubbed, Is.GreaterThan(5), "la IA refresca a los cansados en el segundo tiempo");
        }

        [Test]
        public void ChangingFormationLive_UpdatesRolesAndTheAiZones()
        {
            MatchEngine e = NewMatch();
            e.TestBeginOpenPlay();
            Assert.That(e.SetFormation(0, Formations.F4312), Is.True);
            for (int i = 0; i < 11; i++)
            {
                Assert.That(e.Teams[0].Players[i].Role, Is.EqualTo(Formations.F4312.Slots[i].Role));
            }

            Assert.That(e.SetFormation(0, Formations.Indoor3), Is.False, "un dibujo de otra cantidad de jugadores no vale");
        }

        [Test]
        public void SwappingPositions_ExchangesRoles_ButNeverTheKeeper()
        {
            MatchEngine e = NewMatch();
            MatchPlayer winger = e.Teams[0].Players[8];
            MatchPlayer mid = e.Teams[0].Players[6];
            var wingerRole = winger.Role;
            var midRole = mid.Role;
            Assert.That(e.SwapPositions(winger, mid), Is.True);
            Assert.That(winger.Role, Is.EqualTo(midRole));
            Assert.That(mid.Role, Is.EqualTo(wingerRole));
            Assert.That(e.SwapPositions(e.Teams[0].Players[0], mid), Is.False);
        }

        /// <summary>Un cambio pedido no se mueve de jugador al cambiar de puesto: entra por el mismo, en el puesto nuevo (D-354).</summary>
        [Test]
        public void SwappingPositions_WithAChangeAsked_KeepsWhoLeaves_AndTheNewOnePlaysInTheNewPlace()
        {
            MatchEngine e = NewMatch();
            MatchPlayer out_ = e.Teams[0].Players[8], other = e.Teams[0].Players[6];
            string leaves = out_.Name, stays = other.Name, enters = e.Teams[0].Bench[2].Name;
            Assert.That(e.RequestSubstitution(0, out_, 2), Is.EqualTo(SubstitutionResult.Accepted));
            var place = other.Role;
            Assert.That(e.SwapPositions(out_, other), Is.True);
            Stoppage(e);
            for (int i = 0; i < 400 && e.Teams[0].Players.Any(p => p.Name == leaves); i++)
            {
                e.Tick();
            }

            Assert.That(e.Teams[0].Players.Any(p => p.Name == leaves), Is.False, "salió el que se eligió");
            Assert.That(e.Teams[0].Players.Any(p => p.Name == stays), Is.True, "el otro sigue");
            Assert.That(e.Teams[0].Players.Single(p => p.Name == enters).Role, Is.EqualTo(place));
        }

        /// <summary>Contado desde afuera, jugador por jugador: nadie hace más de cinco cambios ni para el juego más de tres veces para hacerlos (D-354).</summary>
        [TestCase(1ul)]
        [TestCase(2ul)]
        [TestCase(3ul)]
        [TestCase(4ul)]
        public void TheAi_NeverPassesTheLimits(ulong seed)
        {
            MatchEngine e = NewMatch(seed);
            RulesConfig rules = e.Config.Rules;
            var names = e.Teams.Select(t => t.Players.Select(p => p.Name).ToArray()).ToArray();
            int[] changes = new int[2], windows = new int[2];
            double[] last = { -10, -10 };
            for (int n = 0; n < 200000 && !e.IsFinished; n++)
            {
                bool pause = e.InHalfTimeBreak;
                e.Tick();
                for (int t = 0; t < 2; t++)
                {
                    int now = 0;
                    for (int i = 0; i < names[t].Length; i++)
                    {
                        if (e.Teams[t].Players[i].Name != names[t][i])
                        {
                            names[t][i] = e.Teams[t].Players[i].Name;
                            now++;
                        }
                    }

                    changes[t] += now;
                    if (now > 0 && !pause && !e.InHalfTimeBreak && n - last[t] > 1)
                    {
                        windows[t]++;
                    }

                    last[t] = now > 0 ? n : last[t];
                }
            }

            for (int t = 0; t < 2; t++)
            {
                Assert.That(changes[t], Is.LessThanOrEqualTo(rules.MaxSubstitutions));
                Assert.That(windows[t], Is.LessThanOrEqualTo(rules.MaxSubstitutionWindows + 1), "la del entretiempo no cuenta");
                Assert.That(e.Teams[t].SubstitutionsUsed, Is.EqualTo(changes[t]), "lo que se muestra es lo que pasó");
                Assert.That(e.Teams[t].WindowsUsed, Is.LessThanOrEqualTo(rules.MaxSubstitutionWindows));
            }
        }
    }
}
