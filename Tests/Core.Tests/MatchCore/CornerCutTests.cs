using System;
using System.Linq;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>El córner no hace esperar (D-220): el que patea y el área aparecen acomodados y el reloj del partido no corre hasta que se saca.</summary>
    public class CornerCutTests
    {
        private static MatchEngine Corner(ulong seed, bool human, Action<MatchEngine> before = null, int team = 0)
        {
            MatchEngine e = MatchEngineTests.NewEngine(seed);
            e.SetHuman(0, human);
            e.TestBeginOpenPlay();
            before?.Invoke(e);
            e.TestStartSetPiece(RestartKind.Corner, team, new Vec2(e.Teams[team].AttackDirection * e.Pitch.HalfLength, e.Pitch.HalfWidth));
            return e;
        }

        private static int TicksUntil(MatchEngine e, Func<bool> done, int limit)
        {
            int n = 0;
            while (!done() && n < limit)
            {
                e.Tick();
                n++;
            }

            return n;
        }

        [Test]
        public void ThePerson_CanTakeTheCornerRightAway_WithTheBoxAlreadyFull()
        {
            for (ulong seed = 1; seed <= 12; seed++)
            {
                MatchEngine e = Corner(seed, true);
                int waited = TicksUntil(e, () => e.AwaitingHumanRestart, 60 * 12);
                Assert.That(waited / 60f, Is.LessThanOrEqualTo(e.Config.Rules.CornerInputGrace + 0.1f), "la pelota ya está quieta: se saca enseguida");
                float dir = e.Teams[0].AttackDirection;
                int inBox = e.Teams[0].Players.Count(p => p != e.Taker && dir * p.Pos.X > e.Pitch.HalfLength - 22f && Math.Abs(p.Pos.Y) < 24f);
                Assert.That(inBox, Is.GreaterThanOrEqualTo(5), "los compañeros ya están en el área");
                Assert.That(e.Players.Where(p => p.Team == 1).Min(p => Vec2.Distance(p.Pos, e.CurrentRestart.Position)), Is.GreaterThan(e.Config.Rules.SetPieceDistance - 0.5f), "los rivales, a distancia reglamentaria");
            }
        }

        [Test]
        public void ABallThatRollsOut_StillFinishesItsWay_BeforeTheCut()
        {
            MatchEngine e = Corner(3, true, x => x.TestPlaceBall(new Vec3(x.Teams[0].AttackDirection * 53f, 12f, 0.2f), new Vec3(x.Teams[0].AttackDirection * 9f, 0f, 0f), x.Players[14]));
            Assert.That(e.CutCount, Is.EqualTo(0), "primero se ve salir la pelota");
            int waited = TicksUntil(e, () => e.AwaitingHumanRestart, 60 * 12);
            Assert.That(e.CutCount, Is.EqualTo(1));
            Assert.That(waited / 60f, Is.LessThanOrEqualTo(e.Config.Rules.BallOutLinger + e.Config.Rules.CornerInputGrace + 0.1f), "y nada más que eso");
        }

        [Test]
        public void TheClock_DoesNotRun_WhileTheCornerWaits()
        {
            MatchEngine e = Corner(5, true);
            float minute = e.Minute;
            TicksUntil(e, () => e.Phase == MatchPhase.Playing, 60 * 7); // la persona piensa 7 segundos (casi dos minutos de partido)
            Assert.That(e.Phase, Is.EqualTo(MatchPhase.SetPiece));
            Assert.That(e.Minute, Is.EqualTo(minute), "pensar el córner no cuesta minutos");
            e.SetInput(0, new MatchInput { Cross = true, CrossPower = 0.6f });
            TicksUntil(e, () => e.Phase == MatchPhase.Playing, 60);
            Assert.That(e.Phase, Is.EqualTo(MatchPhase.Playing));
            e.Tick();
            Assert.That(e.Minute, Is.GreaterThan(minute), "con el centro el reloj vuelve a correr");
        }

        [Test]
        public void APressFromBeforeTheCut_DoesNotTakeTheCorner()
        {
            MatchEngine e = Corner(6, true);
            for (int i = 0; i < 6; i++)
            {
                e.SetInput(0, new MatchInput { Shoot = true, ShootPower = 0.5f }); // venía apretando TIRO de la jugada anterior
                e.Tick();
            }

            for (int i = 0; i < 60; i++)
            {
                e.Tick();
            }

            Assert.That(e.AwaitingHumanRestart, Is.True, "nadie patea sin que se lo pidan");
        }

        [Test]
        public void TheMachine_TakesItsCornerSoon_ButTheDefenceSeesItComing()
        {
            for (ulong seed = 1; seed <= 12; seed++)
            {
                MatchEngine e = Corner(seed, true, null, 1);
                float seconds = TicksUntil(e, () => e.Phase == MatchPhase.Playing, 60 * 12) / 60f;
                Assert.That(seconds, Is.InRange(0.8f, 3f));
            }
        }

        [Test]
        public void SomeoneInjuredOrSentOff_IsNotDraggedIntoTheBox()
        {
            MatchPlayer off = null;
            Vec2 where = default;
            MatchEngine e = Corner(8, true, x =>
            {
                off = x.Teams[0].Players[9];
                off.SentOff = true;
                where = off.Pos;
            });
            TicksUntil(e, () => e.AwaitingHumanRestart, 60);
            Assert.That(off.Pos.X, Is.EqualTo(where.X));
            Assert.That(off.Pos.Y, Is.EqualTo(where.Y));
        }

        [Test]
        public void ManMarkers_StandNextToTheirRivals_AfterTheCut()
        {
            MatchEngine e = Corner(9, true, x => x.SetSetPieces(1, CornerRoutine.Mixed, SetPieceMarking.ManToMan));
            TicksUntil(e, () => e.AwaitingHumanRestart, 60);
            float dir = e.Teams[0].AttackDirection;
            MatchPlayer[] headers = e.Teams[0].Players.Where(p => p != e.Taker && dir * p.Pos.X > e.Pitch.HalfLength - 16f).ToArray();
            Assert.That(headers, Has.Length.GreaterThanOrEqualTo(4));
            foreach (MatchPlayer rival in headers)
            {
                Assert.That(e.Teams[1].Players.Where(p => !p.IsKeeper).Min(p => Vec2.Distance(p.Pos, rival.Pos)), Is.LessThan(3f), "cada uno al lado del suyo");
            }
        }

        [Test]
        public void TheSnapshot_TellsTheViewThatTheSceneWasCut()
        {
            MatchEngine e = Corner(4, true);
            var before = new MatchSnapshot();
            before.CopyFrom(e);
            TicksUntil(e, () => e.AwaitingHumanRestart, 60);
            var after = new MatchSnapshot();
            after.CopyFrom(e);
            Assert.That(after.CutCount, Is.EqualTo(before.CutCount + 1));
        }
    }
}
