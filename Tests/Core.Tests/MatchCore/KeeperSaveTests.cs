using System;
using Football.Core.Common;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>La atajada ocurre en las manos del arquero, cuando la pelota llega, y se cuenta como lo que fue (D-221).</summary>
    public sealed class KeeperSaveTests
    {
        private struct Outcome
        {
            public bool Saved, Goal, Great, Caught;
            public float Gap, Lead, FirstDive;   // distancia pelota–arquero al tocarla (m), segundos entre lanzarse y tocarla, segundo en que se lanzó
            public MatchEngine Engine;
            public MatchPlayer Keeper;
        }

        /// <summary>Remate sin nadie en el medio que cruza la línea a <paramref name="y"/> m del centro y <paramref name="z"/> m de alto.</summary>
        private static Outcome Shoot(ulong seed, float distance, float y, float z, float speed)
        {
            MatchEngine e = MatchEngineTests.NewEngine(seed);
            e.TestBeginOpenPlay();
            for (int i = 0; i < e.Players.Length; i++)
            {
                e.TestPlace(e.Players[i], new Vec2(-30f, -30f + 2.8f * i));
            }

            float goalX = e.Pitch.HalfLength;
            MatchPlayer keeper = e.Teams[1].Players[0], shooter = e.Teams[0].Players[9];
            e.TestPlace(keeper, new Vec2(goalX - 1.5f, 0f));
            e.TestPlace(shooter, new Vec2(goalX - distance, 0f));
            float time = distance / speed;
            e.TestKick(shooter, new Vec3(speed, y / time, z / time + 0.5f * e.Config.Ball.Gravity * time), true);
            var o = new Outcome { Engine = e, Keeper = keeper, FirstDive = -1f };
            for (int i = 0; i < 180 && e.Phase == MatchPhase.Playing; i++)
            {
                e.Tick();
                if (o.FirstDive < 0f && (keeper.Action == PlayerAction.Dive || keeper.Action == PlayerAction.Save))
                {
                    o.FirstDive = i / 60f;
                }

                if (e.Teams[1].Stats.Saves > 0)
                {
                    MatchEvent save = default;
                    for (int k = 0; k < e.Events.Count; k++)
                    {
                        if (e.Events[k].Type == MatchEventType.Save)
                        {
                            save = e.Events[k];
                        }
                    }

                    o.Saved = true;
                    o.Great = save.Great;
                    o.Caught = e.Owner == keeper;
                    o.Gap = Vec2.Distance(new Vec2(save.X, save.Y), keeper.Pos);
                    o.Lead = i / 60f - o.FirstDive;
                    return o;
                }
            }

            o.Goal = e.Teams[0].Stats.Goals > 0;
            return o;
        }

        [Test]
        public void SavesHappenAtTheKeepersHands_FromAnyDistance()
        {
            foreach (float distance in new[] { 11f, 17f, 24f, 32f })
            {
                int saves = 0;
                float worst = 0f;
                for (ulong seed = 0; seed < 60; seed++)
                {
                    Outcome o = Shoot(seed, distance, -3.3f + 6.6f * (seed % 12) / 11f, 0.3f + 0.35f * (seed % 5), 24f);
                    if (o.Saved)
                    {
                        saves++;
                        worst = MathF.Max(worst, o.Gap);
                    }
                }

                TestContext.Out.WriteLine($"desde {distance} m: {saves}/60 atajadas, la pelota más lejos del cuerpo al tocarla: {worst:F2} m");
                Assert.That(saves, Is.GreaterThan(5));
                Assert.That(worst, Is.LessThan(2.1f), "un cuerpo estirado: antes, desde lejos, la tocaba a 5 o 6 m");
            }
        }

        [Test]
        public void KeeperWaitsForALongShot_AndDivesWhenItArrives()
        {
            int saves = 0;
            for (ulong seed = 0; seed < 40; seed++)
            {
                Outcome o = Shoot(seed, 30f, 3.2f, 1f, 26f);
                if (!o.Saved)
                {
                    continue;
                }

                saves++;
                Assert.That(o.Lead, Is.LessThan(o.Engine.Config.Saves.LaunchSeconds + 0.06f), "no se tira un segundo antes de que llegue la pelota");
            }

            Assert.That(saves, Is.GreaterThan(20));
        }

        [Test]
        public void OnlyDifficultSavesAreGreat()
        {
            int easy = 0, easyGreat = 0, hard = 0, hardGreat = 0;
            for (ulong seed = 0; seed < 150; seed++)
            {
                Outcome far = Shoot(seed, 28f, 0.6f, 1f, 24f), close = Shoot(seed, 10f, 2.6f, 0.8f, 26f);
                easy += far.Saved ? 1 : 0;
                easyGreat += far.Saved && far.Great ? 1 : 0;
                hard += close.Saved ? 1 : 0;
                hardGreat += close.Saved && close.Great ? 1 : 0;
            }

            TestContext.Out.WriteLine($"de lejos al cuerpo: {easy} atajadas, {easyGreat} paradones; de cerca al palo: {hard} atajadas, {hardGreat} paradones");
            Assert.That(easy, Is.GreaterThan(100));
            Assert.That(easyGreat, Is.Zero, "atajar un remate lejano al cuerpo no es un paradón");
            Assert.That(hard, Is.GreaterThan(3));
            Assert.That(hardGreat, Is.EqualTo(hard));
        }

        [Test]
        public void AfterCatchingInADive_HeGetsUpBeforePlayingOn()
        {
            for (ulong seed = 0; seed < 60; seed++)
            {
                Outcome o = Shoot(seed, 24f, 3.6f, 0.5f, 18f);
                if (!o.Caught || o.Keeper.DiveStanding)
                {
                    continue;
                }

                MatchEngine e = o.Engine;
                float getUp = e.Config.Saves.GetUpSeconds;
                for (int i = 0; i < (int)(getUp * 60f); i++)
                {
                    e.Tick();
                    Assert.That(e.Owner, Is.SameAs(o.Keeper), "la tiene bien agarrada");
                    if (i > 20)
                    {
                        Assert.That(o.Keeper.Speed, Is.Zero, "en el piso no se desliza");
                        Assert.That(e.Ball.Pos.Z, Is.LessThan(0.7f), "la pelota está abajo con él, no flotando a la altura del pecho");
                    }
                }

                for (int i = 0; i < 60 && e.Owner == o.Keeper; i++)
                {
                    e.Tick();
                }

                Assert.That(o.Keeper.RecoverTimer, Is.LessThanOrEqualTo(0f));
                return;
            }

            Assert.Fail("ninguna estirada terminó con la pelota agarrada");
        }

        [Test]
        public void LowBallToTheBody_IsHeldOnTheGroundBeforePlayingOn()
        {
            for (ulong seed = 0; seed < 40; seed++)
            {
                Outcome o = Shoot(seed, 26f, 0.2f, 0.15f, 20f);
                if (!o.Caught)
                {
                    continue;
                }

                MatchEngine e = o.Engine;
                var snapshot = new MatchSnapshot();
                snapshot.CopyFrom(e);
                Assert.That(snapshot.Kneeling[o.Keeper.Index], Is.True, "baja y al cuerpo: la ataja arrodillado");
                for (int i = 0; i < (int)(e.Config.Saves.KneelSeconds * 60f) - 2; i++)
                {
                    e.Tick();
                    Assert.That(e.Owner, Is.SameAs(o.Keeper), "no la juega sin haberse levantado");
                    Assert.That(o.Keeper.Speed, Is.Zero);
                    Assert.That(e.Ball.Pos.Z, Is.LessThan(0.7f));
                }

                return;
            }

            Assert.Fail("ninguna pelota baja al cuerpo quedó agarrada");
        }

        [Test]
        public void BeatenKeeper_IsNotInTheWayOfTheBall()
        {
            int goals = 0;
            for (ulong seed = 0; seed < 400 && goals < 5; seed++)
            {
                Outcome o = Shoot(seed, 18f, 0.3f, 0.5f, 28f);
                if (!o.Goal)
                {
                    continue;
                }

                goals++;
                Assert.That(MathF.Abs(o.Keeper.Pos.Y - 0.3f), Is.GreaterThan(0.45f), "la pelota no lo atraviesa: se venció para el otro lado");
            }

            Assert.That(goals, Is.GreaterThan(0));
        }
    }
}
