using System;
using Football.Core.Common;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>PRESIÓN, 2ª MARCA y lo que se les dice a los botones de defensa (pedido: «muchas veces la presión no funciona ni la segunda marca»).</summary>
    public sealed class HumanDefenceTests
    {
        /// <summary>Un rival conduce desde el medio con su IA; el jugador de la persona lo corre desde <paramref name="from"/> y los demás están lejos.</summary>
        private static MatchEngine Duel(ulong seed, Vec2 from, out MatchPlayer mine, out MatchPlayer carrier)
        {
            MatchEngine e = MatchEngineTests.NewEngine(seed);
            e.TestBeginOpenPlay();
            for (int i = 0; i < 22; i++)
            {
                e.TestPlace(e.Players[i], new Vec2(i < 11 ? -30f : 30f, -30f + 6f * (i % 11)));
            }

            e.TestPlace(e.Teams[0].Players[0], new Vec2(-51f, 0f));
            carrier = e.Teams[1].Players[6];
            mine = e.Teams[0].Players[6];
            e.TestPlace(carrier, Vec2.Zero);
            e.TestPlace(mine, from);
            e.TestGiveBall(carrier);
            e.SetHuman(0, true);
            return e;
        }

        [Test]
        public void Press_ThePersonsPlayerWinsItHimself_AndSprintIsNotNeeded([Values(false, true)] bool sprint)
        {
            const int n = 240;
            int mine = 0, won = 0, fouls = 0;
            for (ulong seed = 0; seed < n; seed++)
            {
                MatchEngine e = Duel(5000 + seed, new Vec2(-6f, 2f), out _, out _);
                for (int t = 0; t < 480 && e.Phase == MatchPhase.Playing && (e.Owner == null || e.Owner.Team == 1); t++)
                {
                    e.SetInput(0, new MatchInput { Press = true, Sprint = sprint });
                    e.Tick();
                }

                bool got = e.Phase == MatchPhase.Playing && e.Owner != null && e.Owner.Team == 0;
                won += got ? 1 : 0;
                mine += got && e.Owner == e.Teams[0].Controlled ? 1 : 0;
                fouls += e.Events.CountOf(MatchEventType.Foul, 0);
            }

            // Antes: 65 % de robos, pero solo 24 % del jugador que maneja la persona.
            Assert.That(won * 100 / n, Is.GreaterThan(60), $"robos {won} de {n}");
            Assert.That(mine * 100 / n, Is.GreaterThan(45), $"los roba el que presiona: {mine} de {n}");
            Assert.That(fouls * 100 / n, Is.LessThan(22), $"faltas {fouls} de {n}");
        }

        [Test]
        public void Second_TheOneWhoWentOut_IsNotSwappedForOneBarelyCloser()
        {
            MatchEngine e = Duel(9, new Vec2(-5f, 0f), out _, out MatchPlayer carrier);
            MatchPlayer first = e.Teams[0].Players[7], other = e.Teams[0].Players[8];
            e.TestPlace(first, new Vec2(-10f, 8f));
            e.TestPlace(other, new Vec2(-10f, -9f));
            e.SetInput(0, new MatchInput { SecondPress = true });
            e.Tick();
            Assert.That(e.Teams[0].SecondPresser, Is.SameAs(first));
            e.TestPlace(other, carrier.Pos + new Vec2(-9f, -5f));
            e.TestPlace(first, carrier.Pos + new Vec2(-9f, 7f));
            e.SetInput(0, new MatchInput { SecondPress = true });
            e.Tick();
            Assert.That(e.Teams[0].SecondPresser, Is.SameAs(first), "dos que se turnan no llega ninguno");
            Assert.That(e.DefenceOf(0).SecondIndex, Is.EqualTo(first.Index));
        }

        [Test]
        public void TheButtons_KnowWhenToTackle_WhenItIsAFoul_AndWhenToSwitch()
        {
            MatchEngine e = Duel(3, new Vec2(-1.1f, 0f), out MatchPlayer mine, out MatchPlayer carrier);
            carrier.Heading = MathF.PI; // va hacia el arco de la persona
            e.Tick();
            DefenceState front = e.DefenceOf(0);
            Assert.That(front.Active && front.CanTackle && front.CanSlide && !front.Behind && !front.BetterSwitch, Is.True, "de frente y al alcance");

            e.TestPlace(mine, carrier.Pos + new Vec2(1.5f, 0f));
            DefenceState back = e.DefenceOf(0);
            Assert.That(back.Behind && !back.CanTackle && !back.CanSlide, Is.True, "por la espalda es falta");

            e.TestPlace(mine, carrier.Pos + new Vec2(20f, 20f));
            e.TestPlace(e.Teams[0].Players[4], carrier.Pos + new Vec2(-6f, 0f));
            Assert.That(e.DefenceOf(0).BetterSwitch, Is.True, "hay otro mucho más cerca: CAMBIAR");

            e.TestGiveBall(mine);
            Assert.That(e.DefenceOf(0).Active, Is.False, "con la pelota propia no hay nada que quitar");
        }
    }
}
