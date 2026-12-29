using System;
using Football.Core.Common;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>
    /// Rodear al que lleva la pelota y lo que se cobra después de barrer (D-351 y D-352). Pedido: «4 jugadores no le pueden sacar la pelota a la IA o a mí» y
    /// «muchas veces barro y cobran falta para mí».
    /// </summary>
    public sealed class CrowdTests
    {
        /// <summary>El que lleva la pelota está en el medio con <paramref name="around"/> rivales a poco más de dos metros; los demás, lejos.</summary>
        private static MatchEngine Ring(ulong seed, int around, int carrierTeam, out MatchPlayer carrier)
        {
            MatchEngine e = MatchEngineTests.NewEngine(seed);
            e.TestBeginOpenPlay();
            for (int i = 0; i < 22; i++)
            {
                e.TestPlace(e.Players[i], new Vec2(i < 11 ? -30f : 30f, -30f + 6f * (i % 11)));
            }

            e.TestPlace(e.Teams[0].Players[0], new Vec2(-51f, 0f));
            e.TestPlace(e.Teams[1].Players[0], new Vec2(51f, 0f));
            carrier = e.Teams[carrierTeam].Players[6];
            e.TestPlace(carrier, Vec2.Zero);
            for (int k = 0; k < around; k++)
            {
                e.TestPlace(e.Teams[1 - carrierTeam].Players[4 + k], Vec2.FromAngle(2f * MathF.PI * k / around + carrierTeam * MathF.PI) * 2.2f);
            }

            e.TestGiveBall(carrier);
            e.SetHuman(0, true);
            return e;
        }

        private static (float Seconds, int Lost, int Fouls) Surrounded(int around, int carrierTeam)
        {
            const int n = 150, most = 600;
            float ticks = 0f;
            int lost = 0, fouls = 0;
            for (ulong seed = 0; seed < n; seed++)
            {
                MatchEngine e = Ring(100 + seed, around, carrierTeam, out _);
                int t = 0;
                for (; t < most && e.Phase == MatchPhase.Playing && (e.Owner == null || e.Owner.Team == carrierTeam); t++)
                {
                    // Con la pelota, la persona gira en el lugar; sin ella, aprieta PRESIÓN.
                    e.SetInput(0, carrierTeam == 0 ? new MatchInput { Move = new Vec2(MathF.Cos(t * 0.03f), MathF.Sin(t * 0.03f)) } : new MatchInput { Press = true });
                    e.Tick();
                }

                ticks += t;
                lost += e.Phase == MatchPhase.Playing && e.Owner != null && e.Owner.Team != carrierTeam ? 1 : 0;
                fouls += e.Events.CountOf(MatchEventType.Foul, 1 - carrierTeam) > 0 ? 1 : 0;
            }

            return (ticks / n / 60f, lost * 100 / n, fouls * 100 / n);
        }

        [Test]
        public void FourAroundTheBall_TakeIt_WhoeverHasIt([Values(0, 1)] int carrierTeam)
        {
            (float seconds, int lost, int fouls) = Surrounded(4, carrierTeam);
            // Antes: 0,53 s y 45 % de robos (54 % de faltas) a la persona; 0,88 s y 81 % a la IA.
            Assert.That(seconds, Is.LessThan(0.75f), "segundos con la pelota");
            Assert.That(lost, Is.GreaterThan(70), $"robos {lost} %, faltas {fouls} %");
            Assert.That(fouls, Is.LessThan(30));
            Assert.That(seconds, Is.LessThan(Surrounded(1, carrierTeam).Seconds), "entre varios sale antes que contra uno");
        }

        [Test]
        public void AFoul_AlwaysGoesToTheOtherTeam_AndIsTakenByIt([Values(0, 1)] int fouler)
        {
            int stopped = 0;
            foreach (FoulKind kind in new[] { FoulKind.Standing, FoulKind.StandingBehind, FoulKind.Slide, FoulKind.SlideBehind, FoulKind.Charge })
            {
                MatchEngine e = Ring(7, 4, 1 - fouler, out MatchPlayer victim);
                e.TestCommitFoul(e.Teams[fouler].Players[4], victim, kind);
                Assert.That(e.Events.CountOf(MatchEventType.Foul, fouler), Is.EqualTo(1));
                Assert.That(e.Events.CountOf(MatchEventType.Foul, 1 - fouler), Is.EqualTo(0));
                for (int t = 0; t < 300 && e.Phase == MatchPhase.Playing; t++)
                {
                    e.Tick(); // con ventaja, la falta se cobra más tarde o no se cobra
                }

                if (e.Phase == MatchPhase.SetPiece && e.Events.CountOf(MatchEventType.Foul, 1 - fouler) == 0)
                {
                    stopped++;
                    Assert.That(e.CurrentRestart.Team, Is.EqualTo(1 - fouler), kind.ToString());
                }
            }

            Assert.That(stopped, Is.GreaterThan(0));
        }

        /// <summary>Barrer bien y que enseguida el rival le hiciera falta al que recibía la pelota se veía como «barro y cobran falta para mí».</summary>
        [Test]
        public void AfterACleanSlide_TheRivalSeldomFouls()
        {
            (int clean, int fouls) = Slides(true);
            (int cleanBefore, int foulsBefore) = Slides(false);
            Assert.That(clean, Is.GreaterThan(150));
            Assert.That(cleanBefore, Is.GreaterThan(150));
            Assert.That(fouls * cleanBefore, Is.LessThan(foulsBefore * clean * 0.6f), $"{fouls} de {clean}; sin la pausa, {foulsBefore} de {cleanBefore}");
        }

        /// <summary>La persona barre al que viene de frente: cuántas veces se la saca y, en esas, cuántas faltas hace el rival en los dos segundos y medio que siguen.</summary>
        private static (int Clean, int Theirs) Slides(bool scramble)
        {
            int clean = 0, theirs = 0;
            for (ulong seed = 0; seed < 500; seed++)
            {
                MatchEngine e = Ring(3000 + seed, 1, 1, out MatchPlayer carrier);
                MatchPlayer mine = e.Teams[0].Players[4];
                e.Config.Duel.ScrambleSeconds = scramble ? e.Config.Duel.ScrambleSeconds : 0f;
                e.TestPlace(mine, new Vec2(-3f, 2.2f));
                e.TestPlace(e.Teams[0].Players[7], new Vec2(-9f, 0f));
                e.Teams[0].Controlled = mine;
                carrier.Heading = carrier.Course = MathF.PI;
                carrier.Speed = 6f;
                e.SetInput(0, new MatchInput { Slide = true, Move = new Vec2(4.5f, -2.2f).Normalized });
                for (int t = 0; t < 150 && e.Phase == MatchPhase.Playing; t++)
                {
                    e.Tick();
                }

                if (mine.Stats.TacklesWon > 0)
                {
                    clean++;
                    theirs += e.Events.CountOf(MatchEventType.Foul, 1);
                }
            }

            return (clean, theirs);
        }
    }
}
