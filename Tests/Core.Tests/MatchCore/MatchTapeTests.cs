using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Football.Core.Common;
using Football.Core.Data;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>Partido a medias: grabado y repetido, tiene que quedar en el mismo instante y seguir igual.</summary>
    public sealed class MatchTapeTests
    {
        private const int FramesPerTick = 2;   // la pantalla va más lento que el motor

        private static MatchBookmark NewMatch(ulong seed, bool knockout = false)
        {
            var cfg = new MatchConfig();
            IRandom teams = new SeededRandom(seed).Fork("teams");
            var b = new MatchBookmark { Seed = seed, Knockout = knockout, Weather = MatchWeather.Rain, Stadium = "Potrero", Attendance = 0.8f, Tiers = 2, ShootoutOrder = null };
            b.Teams[0] = RosterFactory.CreateTeam(teams, "Boca", 70f, Formations.F442, cfg.Styles[0]);
            b.Teams[1] = RosterFactory.CreateTeam(teams, "River", 66f, Formations.F433, cfg.Styles[1]);
            for (int t = 0; t < 2; t++)
            {
                MatchTeamSetup reserves = RosterFactory.CreateTeam(teams, "Banco", 60f, Formations.F442, cfg.Styles[0]);
                for (int i = 0; i < reserves.Players.Length; i++)
                {
                    reserves.Players[i].Id += 5000 * (t + 1);
                }

                b.Teams[t].Bench = reserves.Players;
            }

            return b;
        }

        private static System.Collections.Generic.IEnumerable<string> Buttons() => typeof(MatchInput).GetFields().Where(f => f.FieldType == typeof(bool)).Select(f => f.Name);

        [TestCaseSource(nameof(Buttons))]
        public void EveryButton_GoesThroughTheTape_WithoutPressingAnother(string button)
        {
            object pressed = new MatchInput();
            typeof(MatchInput).GetField(button).SetValue(pressed, true);
            MatchInput back = MatchTape.RoundTrip((MatchInput)pressed);
            foreach (string name in Buttons())
            {
                Assert.That(typeof(MatchInput).GetField(name).GetValue(back), Is.EqualTo(name == button), name);
            }
        }

        [Test]
        public void KickEffectAndGestureStrength_RoundTrip()
        {
            MatchInput order = MatchTape.RoundTrip(new MatchInput
            {
                Shoot = true, Curve = -1, CurveStrength = 0.63f, Effect = ShotEffect.Float, ShootPower = 0.67f
            });
            Assert.That(order.Shoot, Is.True);
            Assert.That(order.Curve, Is.EqualTo(-1));
            Assert.That(order.CurveStrength, Is.EqualTo(0.63f).Within(1f / 255f));
            Assert.That(order.Effect, Is.EqualTo(ShotEffect.Float));
        }

        // Tiempos cortitos: casi nunca hay goles y el partido llega a los penales, sin depender de encontrar una semilla que empate.
        private const float ShortHalf = 12f;

        private static MatchEngine Build(MatchBookmark b, bool shortHalves = false)
        {
            var cfg = new MatchConfig();
            cfg.Rules.HalfDuration = shortHalves ? ShortHalf : b.HalfSeconds;
            cfg.ApplyWeather(b.Weather);
            var e = new MatchEngine(cfg, new SeededRandom(b.Seed).Fork("engine"), b.Teams[0], b.Teams[1]) { ExtraTimeAllowed = b.Knockout, ManualHalfTime = true };
            e.SetHuman(0, true);
            return e;
        }

        // Una persona que toca de todo: joystick, botones y órdenes del DT. Lo decide un azar propio, así que se puede repetir.
        private static void Play(MatchEngine e, MatchTape tape, IRandom hand, ref Vec2 move, int ticks)
        {
            for (int n = 0; n < ticks && !(e.IsFinished && !e.EndedTied); n++)
            {
                if (e.AwaitingSecondHalf)
                {
                    tape.GiveTeamTalk((TeamTalk)hand.NextInt(0, 3), out _);
                    tape.RequestSubstitution(e.Teams[0].Players[hand.NextInt(1, 11)], hand.NextInt(0, e.Teams[0].Bench.Length));
                    tape.StartSecondHalf();
                }

                if (e.IsFinished)
                {
                    if (!tape.BeginShootout(new[] { e.Teams[0].Players[9].PlayerId }, 1))
                    {
                        return;
                    }
                }

                if (n % FramesPerTick == 0)
                {
                    if (hand.NextFloat() < 0.05f)
                    {
                        move = Vec2.FromAngle(hand.NextFloat() * 6.2831f) * hand.NextFloat();
                    }

                    tape.SetInput(new MatchInput
                    {
                        Move = move, Sprint = hand.NextFloat() < 0.3f, Press = hand.NextFloat() < 0.3f, Contain = hand.NextFloat() < 0.05f, Shield = hand.NextFloat() < 0.05f,
                        Pass = hand.NextFloat() < 0.03f, Through = hand.NextFloat() < 0.01f, Cross = hand.NextFloat() < 0.01f, Shoot = hand.NextFloat() < 0.02f,
                        ShootPower = hand.NextFloat(), PassPower = hand.NextFloat(), CrossPower = hand.NextFloat(), Tackle = hand.NextFloat() < 0.01f, Slide = hand.NextFloat() < 0.01f,
                        Switch = hand.NextFloat() < 0.01f, Skill = hand.NextFloat() < 0.01f, OneTwo = hand.NextFloat() < 0.01f, Call = hand.NextFloat() < 0.01f,
                        SkipWait = hand.NextFloat() < 0.01f, TacticStep = hand.NextFloat() < 0.001f ? -1 : 0, Finesse = hand.NextFloat() < 0.1f, Lob = hand.NextFloat() < 0.1f,
                        ShootHeld = hand.NextFloat() < 0.05f, PassHeld = hand.NextFloat() < 0.05f, Drop = hand.NextFloat() < 0.05f, Rush = hand.NextFloat() < 0.1f
                    });
                }

                if (hand.NextFloat() < 0.002f)
                {
                    TeamState own = e.Teams[0];
                    switch (hand.NextInt(0, 14))
                    {
                        case 0: tape.Shout((TouchlineShout)hand.NextInt(0, 6)); break;
                        case 1: tape.SetTactics((Mentality)hand.NextInt(-2, 3), (PressLevel)hand.NextInt(-1, 2)); break;
                        case 2: tape.SwapPositions(own.Players[hand.NextInt(1, 11)], own.Players[hand.NextInt(1, 11)]); break;
                        case 3: tape.RequestSubstitution(own.Players[hand.NextInt(1, 11)], hand.NextInt(0, own.Bench.Length)); break;
                        case 4: tape.SetManMark(own.Players[hand.NextInt(1, 11)], hand.NextInt(0, 2) == 0 ? null : e.Teams[1].Players[hand.NextInt(1, 11)]); break;
                        case 5: tape.SetFormation(Formations.All[hand.NextInt(0, Formations.All.Length)]); break;
                        case 6: tape.SetDefensiveFormation(hand.NextInt(0, 2) == 0 ? null : Formations.F352); break;
                        case 9: tape.SetPace(0.5f + hand.NextFloat()); break;
                        case 7: tape.SetSetPieces((CornerRoutine)hand.NextInt(0, 3), SetPieceMarking.Zonal, (FreeKickRoutine)hand.NextInt(0, 2)); break;
                        case 8: tape.SetTakers((TakerDuty)hand.NextInt(0, 3), hand.NextInt(0, 3) == 0 ? null : new[] { own.Players[hand.NextInt(1, 11)].PlayerId, own.Players[hand.NextInt(1, 11)].PlayerId }); break;
                        case 10:
                            TeamStyle style = e.Config.Styles[hand.NextInt(0, e.Config.Styles.Length)].Clone();
                            style.Tempo = hand.NextFloat();
                            style.OffsideTrap = hand.NextInt(0, 2) == 0;
                            style.TimeWasting = hand.NextFloat();
                            tape.SetStyle(style);
                            break;
                        case 11: tape.CancelSubstitutions(); break;
                        case 12: tape.CancelSubstitution(own.Players[hand.NextInt(1, 11)]); break;
                        default: tape.SetPassAssist(hand.NextFloat()); break;
                    }
                }

                if (e.CanChangeTaker(0) && hand.NextFloat() < 0.02f)
                {
                    tape.NextTaker();
                }

                if (e.Phase == MatchPhase.GoalPause && hand.NextFloat() < 0.02f)
                {
                    tape.SkipCelebration();
                }

                tape.Tick();
            }
        }

        [TestCase(11UL, 2500)]
        [TestCase(12UL, 12000)]
        [TestCase(13UL, 21000)]
        [TestCase(14UL, 24900)]
        [TestCase(50UL, 29000, true)]        // alargue
        [TestCase(15UL, 300, true, true)]    // en plena tanda de penales: a los tantos cuadros de haber empezado
        public void Resumed_IsTheSameMatch_AndGoesOnTheSame(ulong seed, int played, bool extraTime = false, bool shootout = false)
        {
            MatchBookmark b = NewMatch(seed, true);
            MatchEngine original = Build(b, shootout);
            var tape = new MatchTape(original);
            var hand = new SeededRandom(seed + 100);
            Vec2 move = Vec2.Zero;
            for (int n = 0; shootout && !original.ShootoutActive && n < 10000; n++)
            {
                Play(original, tape, hand, ref move, FramesPerTick);
            }

            Play(original, tape, hand, ref move, played);
            b.Mark(original, tape);
            Assert.That(b.Minute > 90, Is.EqualTo(extraTime || seed == 14), "el corte cae donde se quería");
            Assert.That(original.ShootoutActive, Is.EqualTo(shootout));

            MatchBookmark read = MatchBookmark.FromBytes(b.ToBytes());
            Assert.That(read, Is.Not.Null);
            MatchEngine again = Build(read, shootout);
            MatchTape resumed = MatchTape.Replay(again, read.Tape, read.Ticks, read.Hash);
            Assert.That(resumed, Is.Not.Null, "la repetición quedó en otro lado");
            Assert.That(resumed.ToArray(), Is.EqualTo(tape.ToArray()), "sigue grabando desde donde estaba");
            Assert.That(again.Events.Count, Is.EqualTo(original.Events.Count));

            // Lo que falta, con la misma mano en los dos: tienen que terminar igual.
            var left = new SeededRandom(seed + 200);
            var right = new SeededRandom(seed + 200);
            Vec2 moveAgain = move;
            Play(original, tape, left, ref move, 6000);
            Play(again, resumed, right, ref moveAgain, 6000);
            Assert.That(again.StateHash(), Is.EqualTo(original.StateHash()));
            TestContext.Out.WriteLine($"minuto {read.Minute}, {read.Goals[0]}-{read.Goals[1]}, cinta {read.Tape.Length} bytes, archivo {b.ToBytes().Length}");
        }

        [Test]
        public void ADamagedOrForeignTape_IsRejected()
        {
            MatchBookmark b = NewMatch(21);
            MatchEngine e = Build(b);
            var tape = new MatchTape(e);
            var hand = new SeededRandom(5);
            Vec2 move = Vec2.Zero;
            Play(e, tape, hand, ref move, 3000);
            b.Mark(e, tape);
            Assert.That(MatchTape.Replay(Build(b), b.Tape, b.Ticks, b.Hash + 1), Is.Null, "otro estado");
            Assert.That(MatchTape.Replay(Build(b), b.Tape.Take(b.Tape.Length - 1).ToArray(), b.Ticks, b.Hash), Is.Null, "cortada");
            for (int i = 0; i < 40; i++)
            {
                var broken = (byte[])b.Tape.Clone();
                broken[hand.NextInt(0, broken.Length)] ^= 0xFF;
                Assert.DoesNotThrow(() => MatchTape.Replay(Build(b), broken, b.Ticks, b.Hash));
            }

            byte[] file = b.ToBytes();
            Assert.That(MatchBookmark.FromBytes(file.Take(file.Length / 2).ToArray()), Is.Null);
            Assert.That(MatchBookmark.FromBytes(new byte[0]), Is.Null);
            Assert.That(MatchBookmark.FromBytes(null), Is.Null);
        }

        [Test]
        public void Bookmark_KeepsEverything()
        {
            MatchBookmark b = NewMatch(3);
            b.Mode = BookmarkMode.Career;
            b.Slot = 2;
            b.FixtureId = -1007;
            b.Date = new DateTime(2026, 5, 3).Ticks;
            b.AggregateLead = -1;
            b.ShootoutOrder = new[] { 9, 7 };
            b.UserIsHome = false;
            b.Kits[1] = "1|FF0000";
            b.Clubs[0] = "Boca Juniors";
            b.Teams[0].Duties = new PlayerDuty[11];
            b.Teams[0].Rivalry = RivalryLevel.Classic;
            b.Teams[0].HomeSupport = 0.7f;
            b.Teams[1].Players[0].Attributes.Elite = 9;
            b.Conditions = new MatchConditions { Referee = "Marcos Billordo", Style = RefereeStyle.Strict, FoulScale = 1.2f, CardScale = 1.6f, HomeBias = 0.1f, Var = true, PitchWear = 0.4f, Altitude = 3640f };
            b.Teams[1].StaminaDrain = 1.3f;
            MatchBookmark r = MatchBookmark.FromBytes(b.ToBytes());
            Assert.That(Fields(r.Conditions), Is.EqualTo(Fields(b.Conditions)));
            Assert.That(r.Teams[1].StaminaDrain, Is.EqualTo(1.3f));
            Assert.That(r.Teams[1].Players[0].Attributes.Elite, Is.EqualTo(9), "la figura sigue con su media al retomar");
            Assert.That(r.ToBytes(), Is.EqualTo(b.ToBytes()));
            Assert.That(r.IsFor(false, 2, -1007, new DateTime(2026, 5, 3)), Is.True);
            Assert.That(r.IsFor(false, 1, -1007, new DateTime(2026, 5, 3)), Is.False, "otra ranura");
            Assert.That(r.IsFor(true, 2, -1007, new DateTime(2026, 5, 3)), Is.False, "el torneo es otra partida");
            Assert.That(r.IsFor(false, 2, -1007, new DateTime(2026, 5, 4)), Is.False, "otro día");
            Assert.That(r.Teams[0].Formation, Is.SameAs(Formations.F442));
            Assert.That(r.Teams[1].Players[4].Attributes[AttributeId.Pace], Is.EqualTo(b.Teams[1].Players[4].Attributes[AttributeId.Pace]));
        }

        /// <summary>Si a TeamStyle, MatchTeamSetup o PlayerMatchView se les suma un dato, hay que guardarlo también en MatchBookmark (y subir su versión).</summary>
        [TestCase(typeof(TeamStyle), 15)]
        [TestCase(typeof(MatchTeamSetup), 15)]
        [TestCase(typeof(MatchConditions), 8)]
        [TestCase(typeof(PlayerMatchView), 8)]
        public void EveryFieldOfTheTeams_IsKnownToTheBookmark(Type type, int known) =>
            Assert.That(type.GetFields(BindingFlags.Public | BindingFlags.Instance).Length, Is.EqualTo(known));

        /// <summary>Lo mismo con la foto del partido (MatchEngine.Picture): un dato nuevo se guarda ahí y se sube su versión.</summary>
        [TestCase(typeof(TeamStats), 21)]
        [TestCase(typeof(PlayerMatchStats), 19)]
        [TestCase(typeof(ShotRecord), 13)]
        [TestCase(typeof(MatchEvent), 8)]
        public void EveryFieldOfTheStatistics_IsKnownToThePicture(Type type, int known) =>
            Assert.That(type.GetFields(BindingFlags.Public | BindingFlags.Instance).Length, Is.EqualTo(known));

        // El mismo partido en otra versión del juego: cambia algo del motor y la repetición deja de dar lo mismo.
        private static MatchEngine BuildUpdated(MatchBookmark b, ulong seed)
        {
            var cfg = new MatchConfig();
            cfg.Rules.HalfDuration = b.HalfSeconds;
            cfg.ApplyWeather(b.Weather);
            cfg.Player.ControlRadius += 0.15f;
            var e = new MatchEngine(cfg, new SeededRandom(seed).Fork("engine"), b.Teams[0], b.Teams[1]) { ExtraTimeAllowed = b.Knockout, ManualHalfTime = true };
            e.SetHuman(0, true);
            return e;
        }

        private static string Line(MatchReport r) => string.Join("\n", r.Teams.Select(t => t.Name + " " + Fields(t.Stats) + string.Join(",", t.Heat) + "|" + string.Join(",", t.AttackZones)
            + "\n" + string.Join("\n", t.Players.Select(p => $"{p.PlayerId} {p.Name} {p.Role} {p.Started} {p.Minutes:0.000} {p.StaminaLeft:0.000} {p.Rating:0.00} {Fields(p.Stats)}")))
            .Concat(r.Shots.Select(s => Fields(s))));

        private static string Fields(object o) => string.Join(" ", o.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance).Select(f => f.Name + "=" + f.GetValue(o)));

        [TestCase(11UL, 2500)]
        [TestCase(12UL, 12000)]
        [TestCase(13UL, 21000)]
        [TestCase(14UL, 24900)]
        [TestCase(50UL, 29000)]     // alargue
        [TestCase(125UL, 32500)]    // en plena tanda de penales
        public void AfterAnUpdate_TheMatchGoesOnFromTheSameMinuteAndScore(ulong seed, int played)
        {
            MatchBookmark b = NewMatch(seed, true);
            MatchEngine original = Build(b);
            var tape = new MatchTape(original);
            var hand = new SeededRandom(seed + 100);
            Vec2 move = Vec2.Zero;
            Play(original, tape, hand, ref move, played);
            b.Mark(original, tape);

            MatchBookmark read = MatchBookmark.FromBytes(b.ToBytes());
            Assert.That(MatchTape.Replay(BuildUpdated(read, read.Seed), read.Tape, read.Ticks, read.Hash), Is.Null, "con otro motor sale otro partido");
            MatchTape go = read.Resume(s => BuildUpdated(read, s), out MatchEngine again, out bool exact);
            Assert.That(go, Is.Not.Null);
            Assert.That(exact, Is.False);
            Assert.That(again.Half, Is.EqualTo(original.Half));
            Assert.That(again.Minute, Is.EqualTo(original.Minute));
            Assert.That(again.AddedMinutes, Is.EqualTo(original.AddedMinutes));
            Assert.That(again.AwaitingSecondHalf, Is.EqualTo(original.AwaitingSecondHalf));
            Assert.That(again.Events.Count, Is.EqualTo(original.Events.Count));
            if (!original.ShootoutActive)
            {
                Assert.That(Line(again.BuildReport()), Is.EqualTo(Line(original.BuildReport())), "jugadores, cambios, tarjetas y estadísticas");
            }

            for (int t = 0; t < 2; t++)
            {
                Assert.That(again.SubstitutionsLeft(t), Is.EqualTo(original.SubstitutionsLeft(t)));
                Assert.That(again.Teams[t].Players.Select(p => (p.PlayerId, p.Spot, p.Yellows, p.SentOff, p.Injured, p.Role)), Is.EqualTo(
                    original.Teams[t].Players.Select(p => (p.PlayerId, p.Spot, p.Yellows, p.SentOff, p.Injured, p.Role))));
                Assert.That(Fields(again.Teams[t].Style), Is.EqualTo(Fields(original.Teams[t].Style)));
                Assert.That(again.Teams[t].AttackDirection, Is.EqualTo(original.ShootoutActive ? again.Teams[t].AttackDirection : original.Teams[t].AttackDirection));
            }

            // Sigue, se vuelve a guardar y ahora la cinta nueva da el instante exacto.
            Play(again, go, hand, ref move, 3000);
            read.Mark(again, go);
            MatchBookmark later = MatchBookmark.FromBytes(read.ToBytes());
            Assert.That(later.Resume(s => BuildUpdated(later, s), out MatchEngine third, out bool same), Is.Not.Null);
            Assert.That(same, Is.True);
            Assert.That(third.StateHash(), Is.EqualTo(again.StateHash()));
            Play(again, go, hand, ref move, 40000);
            Assert.That(again.IsFinished, Is.True, "se puede terminar");
            Assert.DoesNotThrow(() => again.BuildReport());
        }

        /// <summary>
        /// Partidos a medias guardados de verdad por versiones anteriores: siempre se tienen que poder seguir. Con cada cambio del formato se suma una muestra.
        /// </summary>
        [TestCase("partido-v1.curso")]
        [TestCase("partido-v2.curso")]
        [TestCase("partido-v3.curso")]
        [TestCase("partido-v4.curso")]
        [TestCase("partido-v5.curso")]
        [TestCase("partido-v6.curso")]
        [TestCase("partido-v7.curso")]
        [TestCase("partido-v8.curso")]
        public void ASavedMatchFromAnOlderVersion_CanAlwaysBeResumed(string file)
        {
            MatchBookmark b = MatchBookmark.FromBytes(File.ReadAllBytes(TeamBuilderTests.RepoFile("Tests", "Core.Tests", "Samples", file)));
            Assert.That(b, Is.Not.Null);
            int[] goals = (int[])b.Goals.Clone();
            int at = b.Minute;
            MatchTape tape = b.Resume(s => BuildUpdated(b, s), out MatchEngine e, out _);
            Assert.That(tape, Is.Not.Null);
            Assert.That((int)e.Minute, Is.EqualTo(at));
            Assert.That(new[] { e.Teams[0].Stats.Goals, e.Teams[1].Stats.Goals }, Is.EqualTo(goals));
            Assert.That(e.Teams[0].Players.Average(x => x.Stamina), Is.LessThan(0.9f), "el equipo llega cansado, no fresco");
            Vec2 move = Vec2.Zero;
            Play(e, tape, new SeededRandom(4), ref move, 40000);
            Assert.That(e.IsFinished, Is.True);
            Assert.DoesNotThrow(() => e.BuildReport());
        }

        [Test, Explicit("Solo para guardar una muestra al cambiar el formato")]
        public void WriteSample()
        {
            MatchBookmark b = NewMatch(12, true);
            b.HalfSeconds = 120f;
            b.Paint = new StandPaint { Wall = "Second", Seats = "#C9202B", Upkeep = 0.7f, Standing = 1 << (int)StandSide.Left };
            MatchEngine e = Build(b);
            var tape = new MatchTape(e);
            Vec2 move = Vec2.Zero;
            Play(e, tape, new SeededRandom(112), ref move, 14000);
            b.Mark(e, tape);
            b.Capacity = 31000;
            b.Built.Add(new[] { 1, 0, 2, 0 }, 11300);
            string folder = Path.Combine(TestContext.CurrentContext.WorkDirectory, "muestra.curso");
            File.WriteAllBytes(folder, b.ToBytes());
            TestContext.Out.WriteLine($"{folder}: minuto {b.Minute}, {b.Goals[0]}-{b.Goals[1]}, cambios {e.Teams[0].SubstitutionsUsed}, cansancio {e.Teams[0].Players.Average(p => p.Stamina):0.00}, foto {b.ToBytes().Length}");
        }

        /// <summary>La duración elegida es la del motor: más corta no es más rápida, y el partido a medias la conserva (D-355).</summary>
        [Test]
        public void TheLengthOfTheHalf_IsKept_AndOldBookmarksKeepTheirOwn()
        {
            MatchBookmark b = MatchBookmark.FromBytes(File.ReadAllBytes(TeamBuilderTests.RepoFile("Tests", "Core.Tests", "Samples", "partido-v7.curso")));
            Assert.That(b.HalfSeconds, Is.EqualTo(MatchBookmark.OldHalfSeconds));
            Assert.That(b.Paint.Upkeep, Is.EqualTo(1f));
            b = MatchBookmark.FromBytes(File.ReadAllBytes(TeamBuilderTests.RepoFile("Tests", "Core.Tests", "Samples", "partido-v8.curso")));
            Assert.That(b.HalfSeconds, Is.EqualTo(120f));
            Assert.That(b.Paint.Seats, Is.EqualTo("#C9202B"));
            Assert.That(b.Paint.Standing, Is.EqualTo(1 << (int)StandSide.Left));
            float[] ticks = new float[2];
            for (int i = 0; i < 2; i++)
            {
                MatchBookmark fresh = NewMatch(12);
                fresh.HalfSeconds = i == 0 ? 120f : 180f;
                MatchEngine e = Build(fresh);
                e.SetHuman(0, false);
                while (!e.AwaitingSecondHalf && ticks[i] < 60000)
                {
                    e.Tick();
                    ticks[i]++;
                }
            }

            Assert.That(ticks[0] / ticks[1], Is.InRange(0.55f, 0.85f), "con dos minutos por tiempo se juega menos rato, al mismo ritmo");
        }

        /// <summary>Una orden que vaya directo al motor no queda en la cinta y el partido no se podría retomar.</summary>
        [TestCase("MatchScreen.cs")]
        [TestCase("TacticsPanel.cs")]
        public void TheScreens_GiveEveryOrderThroughTheTape(string file)
        {
            string path = TeamBuilderTests.RepoFile("Game", "Assets", "Football", "Runtime", file);
            MatchCollection direct = Regex.Matches(File.ReadAllText(path),
                @"_engine\.(Tick|SetInput|SkipCelebration|BeginShootout|Shout|StartSecondHalf|SetTactics|GiveTeamTalk|SetSetPieces|SwapPositions|RequestSubstitution|CancelPendingSubstitutions|CancelSubstitution|SetManMark|SetFormation|SetDefensiveFormation|SetDuty)\(|HumanPassAssist =");
            Assert.That(direct.Select(m => m.Value), Is.Empty);
        }
    }
}
