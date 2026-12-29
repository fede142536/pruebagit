using System;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>
    /// Los delanteros no se van solos hacia el arco (D-340): su puesto respeta la línea del fuera de juego siempre, no solo con la pelota en los pies
    /// de un compañero. Vale igual para el equipo de la persona y para el de la IA.
    /// </summary>
    public sealed class OnsideShapeTests
    {
        private const float Line = 14f; // la defensa rival, adelantada

        /// <summary>Qué pasa con la pelota mientras se mira a los delanteros.</summary>
        public enum Moment { MateHasIt, RivalHasIt, LooseAfterMine, LooseAfterTheirs, MyGoalKick, MyFreeKickInOwnHalf, RivalFreeKickFarFromMyGoal }

        [Test]
        public void Forwards_NeverHeadBehindTheDefence([Values] Moment moment, [Values] bool human)
        {
            MatchEngine e = MatchEngineTests.NewEngine(4);
            e.TestBeginOpenPlay();
            e.SetHuman(0, human);
            float dir = e.Teams[0].AttackDirection;
            for (int i = 1; i < 11; i++)
            {
                e.TestPlace(e.Teams[1].Players[i], new Vec2(dir * (i <= 4 ? Line : -5f), -28f + 5.5f * i));
                e.TestPlace(e.Teams[0].Players[i], new Vec2(dir * (i >= 9 ? 5f : -25f), -28f + 5.5f * i));
            }

            MatchPlayer mine = e.Teams[0].Players[6], theirs = e.Teams[1].Players[6];
            Prepare(e, moment, mine, theirs, dir);
            for (int tick = 0; tick < 90; tick++)
            {
                mine.ActionTimer = mine.OwnerTimer = theirs.ActionTimer = theirs.OwnerTimer = 1000f; // el que la tiene se queda con ella
                for (int i = 1; i <= 4; i++)
                {
                    MatchPlayer back = e.Teams[1].Players[i];
                    e.TestPlace(back, new Vec2(dir * Line, back.Pos.Y)); // la línea no retrocede: si el delantero se va, es por su cuenta
                }

                e.Tick();
                for (int i = 9; i < 11; i++)
                {
                    MatchPlayer p = e.Teams[0].Players[i];
                    float limit = MathF.Max(Line, dir * e.Ball.Pos.X) + 0.6f;
                    if (p != e.Teams[0].Chaser && p.RunOrderTimer <= 0f)
                    {
                        Assert.That(dir * p.Target.X, Is.LessThanOrEqualTo(limit), $"{moment}: el {i} va hacia el arco sin motivo");
                    }
                }
            }
        }

        private static void Prepare(MatchEngine e, Moment moment, MatchPlayer mine, MatchPlayer theirs, float dir)
        {
            var middle = new Vec2(-dir * 12f, 0f);
            switch (moment)
            {
                case Moment.MateHasIt:
                    e.TestPlace(mine, middle);
                    e.TestGiveBall(mine);
                    break;
                case Moment.RivalHasIt:
                    e.TestPlace(theirs, middle);
                    e.TestGiveBall(theirs);
                    break;
                case Moment.LooseAfterMine:
                case Moment.LooseAfterTheirs:
                    e.TestPlaceBall(new Vec3(middle.X, middle.Y, 0f), default, moment == Moment.LooseAfterMine ? mine : theirs);
                    break;
                case Moment.MyGoalKick:
                    e.TestStartSetPiece(RestartKind.GoalKick, 0, new Vec2(-dir * 47f, 0f));
                    break;
                case Moment.MyFreeKickInOwnHalf:
                    e.TestStartSetPiece(RestartKind.FreeKick, 0, middle);
                    break;
                default:
                    e.TestStartSetPiece(RestartKind.FreeKick, 1, new Vec2(dir * 5f, 0f));
                    break;
            }
        }

        [Test]
        public void InWholeMatches_ForwardsAreRarelyBehindTheLine_AndOffsideStillHappens()
        {
            const int Matches = 12;
            var behind = new int[Matches];
            var seen = new int[Matches];
            var offsides = new int[Matches];
            System.Threading.Tasks.Parallel.For(0, Matches, m =>
            {
                MatchEngine e = MatchEngineTests.NewEngine((ulong)(m + 1));
                for (int tick = 0; tick < 60000 && e.Phase != MatchPhase.Finished; tick++)
                {
                    e.Tick();
                    for (int i = 0; e.Phase == MatchPhase.Playing && i < e.Players.Length; i++)
                    {
                        MatchPlayer p = e.Players[i];
                        float dir = e.Teams[p.Team].AttackDirection, x = dir * p.Pos.X;
                        if (p.SentOff || p.Role != Position.Striker || e.Owner == p)
                        {
                            continue;
                        }

                        seen[m]++;
                        behind[m] += x > dir * e.Teams[p.Team].OffsideLine + 2f && x > dir * e.Ball.Pos.X && x > 0f ? 1 : 0;
                    }
                }

                offsides[m] = e.Teams[0].Stats.Offsides + e.Teams[1].Stats.Offsides;
            });

            float share = 0f;
            int total = 0, called = 0;
            for (int m = 0; m < Matches; m++)
            {
                share += behind[m];
                total += seen[m];
                called += offsides[m];
            }

            Assert.That(share / total, Is.LessThan(0.012f), "parte del partido que un delantero pasa a más de 2 m detrás de la defensa");
            Assert.That(called, Is.GreaterThan(0), "el offside existe: a veces pican antes de tiempo");
        }
    }
}
