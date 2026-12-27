using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>En un córner o un tiro libre al área no van los once: quedan jugadores atrás, uno espera el rebote y uno arriba para la contra (D-289).</summary>
    public class BoxShareTests
    {
        private static MatchEngine SetUp(RestartKind kind, ulong seed = 6, Action<MatchEngine> before = null)
        {
            MatchEngine e = MatchEngineTests.NewEngine(seed);
            e.TestBeginOpenPlay();
            before?.Invoke(e);
            float dir = e.Teams[0].AttackDirection;
            Vec2 at = kind == RestartKind.Corner ? new Vec2(dir * e.Pitch.HalfLength, e.Pitch.HalfWidth) : new Vec2(dir * (e.Pitch.HalfLength - 22f), 20f);
            e.TestStartSetPiece(kind, 0, at);
            for (int i = 0; i < 10; i++)
            {
                e.Tick();
            }

            return e;
        }

        /// <summary>Metros que le faltan a cada uno para la línea de fondo que ataca el equipo 0.</summary>
        private static List<float> Depths(MatchEngine e, int team) => e.Teams[team].Players.Where(p => !p.IsKeeper && !p.SentOff && p != e.Taker)
            .Select(p => e.Pitch.HalfLength - e.Teams[0].AttackDirection * p.Target.X).ToList();

        [TestCase(RestartKind.Corner)]
        [TestCase(RestartKind.FreeKick)]
        public void TheAttack_SendsSixOrSoToTheBox_AndKeepsPlayersBack(RestartKind kind)
        {
            for (ulong seed = 1; seed <= 10; seed++)
            {
                List<float> attack = Depths(SetUp(kind, seed), 0);
                Assert.That(attack.Count(d => d < 22f), Is.InRange(5, 7), "van al área los que cabecean y el del rebote");
                Assert.That(attack.Count(d => d > 30f), Is.GreaterThanOrEqualTo(2), "los demás cuidan la contra");
            }
        }

        [Test]
        public void TheDefence_LeavesOnePlayerUp_AndSomeoneBehindHimWatchesHim()
        {
            for (ulong seed = 1; seed <= 10; seed++)
            {
                MatchEngine e = SetUp(RestartKind.Corner, seed);
                float dir = e.Teams[0].AttackDirection;
                MatchPlayer[] up = e.Teams[1].Players.Where(p => !p.IsKeeper && e.Pitch.HalfLength - dir * p.Target.X > 30f).ToArray();
                Assert.That(up, Has.Length.EqualTo(1), "uno solo arriba");
                Assert.That(e.Teams[0].Players.Any(p => !p.IsKeeper && dir * p.Target.X < dir * up[0].Target.X), Is.True, "el último defensor está entre él y el arco");
                Assert.That(Depths(e, 1).Count(d => d < 22f), Is.GreaterThanOrEqualTo(8), "los demás defienden el área");
            }
        }

        [Test]
        public void WithPlayersSentOff_TheBoxIsStillFilled_AndSomebodyStaysBack()
        {
            foreach (int team in new[] { 0, 1 })
            {
                MatchEngine e = SetUp(RestartKind.Corner, 3, x =>
                {
                    foreach (MatchPlayer p in x.Teams[team].Players.Skip(6).Take(3))
                    {
                        p.SentOff = true;
                    }
                });
                Assert.That(Depths(e, 0).Count(d => d < 22f), Is.GreaterThanOrEqualTo(3));
                Assert.That(Depths(e, 0).Count(d => d > 30f), Is.GreaterThanOrEqualTo(1));
                Assert.That(Depths(e, 1).Count(d => d < 22f), Is.GreaterThanOrEqualTo(6));
            }
        }

        [Test]
        public void WhenTheCornerIsWonBack_TheCounterMeetsDefenders()
        {
            var ahead = new List<int>();
            for (ulong seed = 1; seed <= 90; seed++)
            {
                MatchEngine e = SetUp(RestartKind.Corner, seed);
                float dir = e.Teams[0].AttackDirection;
                for (int i = 0; i < 60 * 20; i++)
                {
                    e.Tick();
                    if (e.Phase != MatchPhase.Playing && i > 60 * 12 || e.Phase == MatchPhase.GoalPause)
                    {
                        break;
                    }

                    MatchPlayer owner = e.Owner;
                    if (owner != null && owner.Team == 1 && !owner.IsKeeper && dir * owner.Pos.X < 0f)
                    {
                        ahead.Add(e.Teams[0].Players.Count(p => !p.IsKeeper && !p.SentOff && dir * p.Pos.X < dir * owner.Pos.X + 1f));
                        break;
                    }
                }
            }

            Assert.That(ahead.Count, Is.GreaterThanOrEqualTo(10), "hubo contras para medir");
            Assert.That(ahead.Average(), Is.GreaterThan(2.7), "al cruzar la mitad todavía tiene rivales por delante");
            Assert.That(ahead.Count(n => n == 0), Is.LessThanOrEqualTo(ahead.Count / 8), "solo contra el arquero, la excepción");
        }

        [Test]
        public void TheFullBacks_CloseInWhenTheBallComesThroughTheMiddle_AndOpenOnTheirWing()
        {
            MatchEngine e = MatchEngineTests.NewEngine(4);
            e.TestBeginOpenPlay();
            float dir = e.Teams[0].AttackDirection;
            MatchPlayer left = e.Teams[1].Players.First(p => p.Role == Position.LeftBack), right = e.Teams[1].Players.First(p => p.Role == Position.RightBack);
            float Width(MatchPlayer p, float depth, float y)
            {
                e.TestPlaceBall(new Vec3(dir * (e.Pitch.HalfLength - depth), y, 0.11f), new Vec3(0f, 0f, 0f), e.Teams[0].Players[9]);
                return Math.Abs(e.TestAnchor(p, false).Y);
            }

            foreach (MatchPlayer p in new[] { left, right })
            {
                float side = Math.Sign(e.TestAnchor(p, false).Y);
                Assert.That(Width(p, 24f, 0f), Is.LessThan(15f), "cierra junto a los centrales");
                Assert.That(Width(p, 24f, -side * 20f), Is.LessThan(12f), "y más si la pelota está en la otra banda");
                Assert.That(Width(p, 24f, side * 22f), Is.GreaterThan(16f), "en su banda sale a la marca");
                Assert.That(Width(p, 85f, 0f), Is.GreaterThan(16f), "lejos del arco cuida su banda");
            }
        }
    }
}
