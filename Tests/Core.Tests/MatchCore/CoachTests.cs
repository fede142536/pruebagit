using System;
using System.Linq;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>Director técnico en vivo: doble dibujo, gritos, charla del entretiempo y pelota parada.</summary>
    public sealed class CoachTests
    {
        [Test]
        public void DefensiveFormation_IsUsedOnlyWithoutTheBall()
        {
            MatchEngine e = MatchEngineTests.NewEngine(1); // local en 4-4-2
            MatchPlayer winger = e.Teams[0].Players.First(p => p.Role == Position.LeftMidfielder);
            Vec2 attackBefore = e.TestAnchor(winger, true);
            Vec2 defendBefore = e.TestAnchor(winger, false);
            Assert.That(e.SetDefensiveFormation(0, Formations.F352), Is.True);
            Assert.That(e.TestAnchor(winger, true), Is.EqualTo(attackBefore), "con balón no cambia");
            Assert.That(Vec2.Distance(e.TestAnchor(winger, false), defendBefore), Is.GreaterThan(1f), "sin balón usa el otro dibujo");
            Assert.That(e.SetDefensiveFormation(0, Formations.Indoor3), Is.False, "debe tener los mismos puestos");
        }

        [Test]
        public void TheIdeaOfPlay_CanBeChangedDuringTheMatch_AndTheMentalityStillAddsToIt()
        {
            MatchEngine e = MatchEngineTests.NewEngine(1);
            TeamState t = e.Teams[0];
            e.SetTactics(0, Mentality.VeryAttacking, PressLevel.Normal);
            TeamStyle style = e.Config.Styles.First(s => s.Name == "Defensive").Clone();
            style.Tempo = 0.9f;
            style.OffsideTrap = true;
            e.SetStyle(0, style);
            Assert.That(t.Style.Name, Is.EqualTo("Defensive"));
            Assert.That(t.Style.OffsideTrap, Is.True);
            Assert.That(t.Style.StrikerDuty, Is.EqualTo(PlayerDuty.TargetMan));
            Assert.That(t.BaseStyle.LineHeight, Is.EqualTo(style.LineHeight));
            float high = t.Style.LineHeight;
            e.SetTactics(0, Mentality.Balanced, PressLevel.Normal);
            Assert.That(high, Is.GreaterThan(t.Style.LineHeight), "la mentalidad se suma al estilo nuevo");
            style.Tempo = 0f;
            Assert.That(t.BaseStyle.Tempo, Is.EqualTo(0.9f), "se copia: cambiar el original no toca el partido");
        }

        [TestCase(TouchlineShout.ShortPassing)]
        [TestCase(TouchlineShout.WasteTime)]
        [TestCase(TouchlineShout.FindStriker)]
        [TestCase(TouchlineShout.CounterPress)]
        [TestCase(TouchlineShout.TakeOn)]
        public void Shout_ChangesTheStyle_AndWearsOff(TouchlineShout shout)
        {
            MatchEngine e = MatchEngineTests.NewEngine(2);
            TeamState t = e.Teams[0];
            float directness = t.Style.Directness, press = t.Style.PressIntensity, risk = t.Style.Risk;
            e.Shout(0, shout);
            bool changed = t.Style.Directness != directness || t.Style.PressIntensity != press || t.Style.Risk != risk;
            Assert.That(changed, Is.True);
            if (shout == TouchlineShout.FindStriker)
            {
                Assert.That(t.Style.Directness, Is.GreaterThan(directness));
            }

            if (shout == TouchlineShout.ShortPassing)
            {
                Assert.That(t.Style.Directness, Is.LessThan(directness));
            }

            int ticks = (int)((e.Config.Coach.ShoutSeconds + 2f) * e.Config.TickRate);
            for (int i = 0; i < ticks && !e.IsFinished; i++)
            {
                e.Tick();
            }

            Assert.That(t.Shout, Is.EqualTo(TouchlineShout.None));
            Assert.That(t.Style.Directness, Is.EqualTo(directness).Within(1e-5), "pasado su tiempo, el estilo vuelve");
        }

        [Test]
        public void WasteTime_SlowsDownOwnRestarts()
        {
            float normal = RestartWait(TouchlineShout.None), slow = RestartWait(TouchlineShout.WasteTime);
            // Ahora el ejecutante camina hasta la línea (0,6 m) y se da vuelta antes de sacar: el retraso del DT pesa menos sobre el total, pero se nota.
            Assert.That(slow, Is.GreaterThan(normal + 20f), $"normal {normal} pasos, perdiendo tiempo {slow}");
        }

        private static float RestartWait(TouchlineShout shout)
        {
            MatchEngine e = MatchEngineTests.NewEngine(3);
            e.TestBeginOpenPlay();
            e.Shout(0, shout);
            e.TestStartSetPiece(RestartKind.ThrowIn, 0, new Vec2(0f, e.Pitch.HalfWidth));
            int ticks = 0;
            while (e.Phase == MatchPhase.SetPiece && ticks < 2000)
            {
                e.Tick();
                ticks++;
            }

            return ticks;
        }

        [TestCase(TeamTalk.Calm, 1, TalkReaction.Positive)]
        [TestCase(TeamTalk.Calm, -1, TalkReaction.Negative)]
        [TestCase(TeamTalk.Passionate, -2, TalkReaction.Positive)]
        [TestCase(TeamTalk.Passionate, 2, TalkReaction.Neutral)]
        [TestCase(TeamTalk.Demanding, 0, TalkReaction.Positive)]
        [TestCase(TeamTalk.Demanding, -3, TalkReaction.Negative)]
        public void TeamTalk_ReactionDependsOnTheScore(TeamTalk talk, int difference, TalkReaction expected)
        {
            MatchEngine e = MatchEngineTests.NewEngine(4);
            e.SetHuman(0, true);
            Assert.That(e.GiveTeamTalk(0, talk, out _), Is.False, "solo en el entretiempo");
            e.Teams[0].Stats.Goals = Math.Max(0, difference);
            e.Teams[1].Stats.Goals = Math.Max(0, -difference);
            e.TestEndHalf();
            Assert.That(e.GiveTeamTalk(0, talk, out TalkReaction reaction), Is.True);
            Assert.That(reaction, Is.EqualTo(expected));
            Assert.That(e.GiveTeamTalk(0, talk, out _), Is.False, "una sola vez");
            MatchPlayer p = e.Teams[0].Players[5];
            if (expected == TalkReaction.Positive)
            {
                Assert.That(e.TestTalkError(p), Is.LessThan(1f), "más concentrados: menos error");
            }
            else if (expected == TalkReaction.Negative)
            {
                Assert.That(e.TestTalkError(p), Is.GreaterThan(1f), "nerviosos: más error");
            }
        }

        [Test]
        public void AiTeam_GivesItsOwnTalkAtHalfTime()
        {
            MatchEngine e = MatchEngineTests.NewEngine(5);
            e.Teams[1].Stats.Goals = 0;
            e.Teams[0].Stats.Goals = 2; // el visitante (IA) pierde: charla apasionada, efecto positivo
            e.TestEndHalf();
            Assert.That(e.Teams[1].TalkGiven, Is.True);
            Assert.That(e.Teams[1].TalkBoost, Is.GreaterThan(0f));
        }

        /// <summary>Lugar medio de los atacantes (sin el sacador ni el arquero) tras preparar un córner.</summary>
        [Test]
        public void SkipWait_PutsTheCornerTakerOnTheBallRightAway()
        {
            MatchEngine slow = CornerSetUp(CornerRoutine.Mixed, SetPieceMarking.Zonal, out _);
            MatchEngine fast = CornerSetUp(CornerRoutine.Mixed, SetPieceMarking.Zonal, out _);
            fast.Teams[0].Input = new MatchInput { SkipWait = true };
            int Ticks(MatchEngine e)
            {
                int n = 0;
                while (e.Phase == MatchPhase.SetPiece && n < 60 * 30)
                {
                    e.Tick();
                    n++;
                }

                return n;
            }

            int waited = Ticks(slow), skipped = Ticks(fast);
            Assert.That(skipped, Is.LessThan(waited), "tocar la pantalla acorta la espera");
            Assert.That(skipped, Is.LessThan(30), "casi de inmediato");
        }

        /// <summary>El toque de la persona llega al motor por SetInput: antes se perdía ahí y solo andaba en la prueba de arriba.</summary>
        [Test]
        public void SkipWait_ReachesTheEngineThroughTheInput()
        {
            int Ticks(bool tap)
            {
                MatchEngine e = CornerSetUp(CornerRoutine.Mixed, SetPieceMarking.Zonal, out _);
                e.SetHuman(1, true); // saca el rival: la persona solo espera
                int n = 0;
                for (; e.Phase == MatchPhase.SetPiece && n < 60 * 30; n++)
                {
                    e.SetInput(1, new MatchInput { SkipWait = tap && n == 0 });
                    e.Tick();
                }

                return n;
            }

            Assert.That(Ticks(true), Is.LessThan(Ticks(false)));
        }

        private static MatchEngine CornerSetUp(CornerRoutine routine, SetPieceMarking marking, out float postSide)
        {
            MatchEngine e = MatchEngineTests.NewEngine(6);
            e.TestBeginOpenPlay();
            e.SetSetPieces(0, routine, SetPieceMarking.Zonal);
            e.SetSetPieces(1, CornerRoutine.Mixed, marking);
            float dir = e.Teams[0].AttackDirection;
            postSide = 1f;
            e.TestStartSetPiece(RestartKind.Corner, 0, new Vec2(dir * e.Pitch.HalfLength, e.Pitch.HalfWidth));
            for (int i = 0; i < 10; i++)
            {
                e.Tick(); // aparecen acomodados; todavía falta para que patee
            }

            Assert.That(e.Phase, Is.EqualTo(MatchPhase.SetPiece), "todavía no se sacó");

            return e;
        }

        [Test]
        public void NearPostRoutine_LoadsTheNearPost()
        {
            double Mean(CornerRoutine routine)
            {
                MatchEngine e = CornerSetUp(routine, SetPieceMarking.Zonal, out float side);
                var attackers = e.Teams[0].Players.Skip(2).Where(p => p != e.Taker).ToArray();
                return attackers.Average(p => p.Target.Y * side);
            }

            Assert.That(Mean(CornerRoutine.NearPost), Is.GreaterThan(Mean(CornerRoutine.FarPost) + 2.0), "cargados hacia el primer palo");
        }

        [Test]
        public void FarPostRoutine_LoadsTheFarPost()
        {
            double Mean(CornerRoutine routine)
            {
                MatchEngine e = CornerSetUp(routine, SetPieceMarking.Zonal, out float side);
                var attackers = e.Teams[0].Players.Skip(2).Where(p => p != e.Taker).ToArray();
                return attackers.Average(p => p.Target.Y * side);
            }

            Assert.That(Mean(CornerRoutine.FarPost), Is.LessThan(Mean(CornerRoutine.NearPost) - 2.0), "los atacantes se juntan en el lado opuesto al del córner");
            Assert.That(Mean(CornerRoutine.FarPost), Is.LessThan(0.0), "al palo lejano");
        }

        [TestCase(SetPieceMarking.Zonal)]
        [TestCase(SetPieceMarking.ManToMan)]
        public void Corner_DefendersCoverBothPostsInsideTheGoalLine(SetPieceMarking marking)
        {
            MatchEngine e = CornerSetUp(CornerRoutine.Mixed, marking, out _);
            float dir = e.Teams[0].AttackDirection;
            MatchPlayer[] posts = e.Teams[1].Players.Where(p => !p.IsKeeper && dir * p.Target.X > e.Pitch.HalfLength - 1.5f).OrderByDescending(p => p.Target.Y).ToArray();
            Assert.That(posts, Has.Length.EqualTo(2), "uno en cada palo");
            MatchPlayer near = posts[0], far = posts[1];
            Assert.That(dir * near.Target.X, Is.GreaterThan(e.Pitch.HalfLength - 1.5f), "en la línea de gol");
            Assert.That(dir * far.Target.X, Is.GreaterThan(e.Pitch.HalfLength - 1.5f), "en la línea de gol");
            Assert.That(near.Target.Y, Is.GreaterThan(0f), "el primero, en el palo del lado del córner");
            Assert.That(far.Target.Y, Is.LessThan(0f), "el segundo, en el palo opuesto");
            Assert.That(System.Math.Abs(near.Target.Y), Is.LessThan(e.Pitch.GoalHalfWidth + 0.1f), "dentro del arco");
        }

        [Test]
        public void ThrowIn_DefendersMarkTheReceivers()
        {
            MatchEngine e = MatchEngineTests.NewEngine(4);
            e.TestBeginOpenPlay();
            Vec2 spot = new Vec2(10f, e.Pitch.HalfWidth);
            e.TestStartSetPiece(RestartKind.ThrowIn, 0, spot);
            for (int i = 0; i < 90 && e.Phase == MatchPhase.SetPiece; i++)
            {
                e.Tick();
            }

            var supports = e.Teams[0].Players.Where(p => !p.IsKeeper && p != e.Taker && Vec2.Distance(p.Target, spot) < 12f).OrderBy(p => Vec2.Distance(p.Target, spot)).ToArray();
            Assert.That(supports.Length, Is.GreaterThanOrEqualTo(2), "dos compañeros se ofrecen");
            foreach (MatchPlayer support in supports.Take(2))
            {
                float marker = e.Teams[1].Players.Where(p => !p.IsKeeper).Min(p => Vec2.Distance(p.Target, support.Target));
                Assert.That(marker, Is.LessThan(3f), "un rival marca de cerca al que se ofrece");
            }

            float nearest = e.Teams[1].Players.Where(p => !p.IsKeeper).Min(p => Vec2.Distance(p.Target, spot));
            Assert.That(nearest, Is.GreaterThanOrEqualTo(e.Config.Tuning.ThrowInDefendDistance - 0.1f), "nunca a menos de 2 m del lateral");
        }

        [Test]
        public void AiCorners_VaryTheRoutine_ButAHumanCoachChoiceIsRespected()
        {
            MatchEngine e = MatchEngineTests.NewEngine(8);
            var seen = new System.Collections.Generic.HashSet<CornerRoutine>();
            for (int i = 0; i < 80; i++)
            {
                seen.Add(e.TestPickCorner(1));
            }

            Assert.That(seen, Is.SupersetOf(new[] { CornerRoutine.NearPost, CornerRoutine.FarPost, CornerRoutine.PenaltySpot, CornerRoutine.Short }), "la IA alterna las cuatro jugadas");
            Assert.That(seen, Does.Not.Contain(CornerRoutine.Mixed));

            e.SetSetPieces(1, CornerRoutine.FarPost, SetPieceMarking.Zonal);
            for (int i = 0; i < 20; i++)
            {
                Assert.That(e.TestPickCorner(1), Is.EqualTo(CornerRoutine.FarPost), "si el DT eligió una jugada, no se sortea");
            }
        }

        [Test]
        public void ThrowIn_AStrongThrowerInTheFinalThirdThrowsLong()
        {
            MatchEngine e = MatchEngineTests.NewEngine(2);
            MatchPlayer thrower = e.Teams[0].Players[5];
            float dir = e.Teams[0].AttackDirection;
            var attackThird = new Vec2(dir * (e.Pitch.HalfLength - 12f), e.Pitch.HalfWidth);
            var ownThird = new Vec2(-dir * (e.Pitch.HalfLength - 12f), e.Pitch.HalfWidth);

            thrower.Attr[AttributeId.Strength] = 90;
            e.TestThrowLimits(thrower, attackThird, out float longDistance, out float longSpeed);
            e.TestThrowLimits(thrower, ownThird, out float ownDistance, out float ownSpeed);
            thrower.Attr[AttributeId.Strength] = 20;
            e.TestThrowLimits(thrower, attackThird, out float weakDistance, out _);

            Assert.That(longDistance, Is.GreaterThan(ownDistance), "largo en el último tercio");
            Assert.That(longSpeed, Is.GreaterThan(ownSpeed));
            Assert.That(weakDistance, Is.EqualTo(ownDistance), "un lanzador débil no lo hace");
        }

        private static MatchEngine FreeKickAt(float distanceToGoal, bool indirect, int ticks = 120)
        {
            MatchEngine e = MatchEngineTests.NewEngine(5);
            e.TestBeginOpenPlay();
            float dir = e.Teams[0].AttackDirection;
            e.TestStartSetPiece(RestartKind.FreeKick, 0, new Vec2(dir * (e.Pitch.HalfLength - distanceToGoal), 3f), indirect);
            for (int i = 0; i < ticks && e.Phase == MatchPhase.SetPiece; i++)
            {
                e.Tick();
            }

            return e;
        }

        [Test]
        public void DirectFreeKickNearGoal_ThePassiveTeamBuildsAWallOnTheBallToGoalLine()
        {
            const float distance = 20f;
            MatchEngine e = FreeKickAt(distance, false);
            Vec2 ball = new Vec2(e.Teams[0].AttackDirection * (e.Pitch.HalfLength - distance), 3f);
            Vec2 goal = e.Pitch.GoalCenter(e.Teams[0].AttackDirection);
            Vec2 line = (goal - ball).Normalized;
            var wall = e.Teams[1].Players.Where(p => !p.IsKeeper
                && Vec2.Distance(p.Target, ball) < e.Config.Rules.SetPieceDistance + 2f).ToArray();
            Assert.That(wall.Length, Is.GreaterThanOrEqualTo(3), "al menos tres jugadores forman la barrera");
            foreach (MatchPlayer p in wall)
            {
                Vec2 rel = p.Target - ball;
                float along = rel.X * line.X + rel.Y * line.Y;
                float across = System.Math.Abs(rel.X * -line.Y + rel.Y * line.X);
                Assert.That(along, Is.GreaterThan(e.Config.Rules.SetPieceDistance - 1f), "a la distancia reglamentaria");
                Assert.That(across, Is.LessThan(3f), "sobre la línea balón-arco");
            }
        }

        [Test]
        public void FreeKickFarFromGoalOrIndirect_HasNoWall()
        {
            foreach ((float distance, bool indirect) in new[] { (40f, false), (20f, true) })
            {
                MatchEngine e = FreeKickAt(distance, indirect);
                Vec2 ball = new Vec2(e.Teams[0].AttackDirection * (e.Pitch.HalfLength - distance), 3f);
                Vec2 goal = e.Pitch.GoalCenter(e.Teams[0].AttackDirection);
                Vec2 line = (goal - ball).Normalized;
                int inLine = e.Teams[1].Players.Count(p => !p.IsKeeper
                    && Vec2.Distance(p.Target, ball) < e.Config.Rules.SetPieceDistance + 2f
                    && System.Math.Abs((p.Target - ball).X * -line.Y + (p.Target - ball).Y * line.X) < 1.5f);
                Assert.That(inLine, Is.LessThan(3), $"sin barrera a {distance} m (indirecto: {indirect})");
            }
        }

        private static (int shots, float closest, float firstTouchReach) FreeKickFrom25m(FreeKickRoutine routine, ulong seed)
        {
            MatchEngine e = MatchEngineTests.NewEngine(seed);
            e.TestBeginOpenPlay();
            e.SetSetPieces(0, CornerRoutine.Mixed, SetPieceMarking.Zonal, routine);
            float dir = e.Teams[0].AttackDirection;
            Vec2 spot = new Vec2(dir * (e.Pitch.HalfLength - 25f), 4f);
            e.TestStartSetPiece(RestartKind.FreeKick, 0, spot);
            Vec2 goal = e.Pitch.GoalCenter(dir);
            float closest = float.MaxValue, reach = 0f;
            for (int i = 0; i < 900 && !(e.Phase == MatchPhase.Playing && i > 600); i++)
            {
                e.Tick();
                if (e.Phase == MatchPhase.Playing)
                {
                    closest = System.Math.Min(closest, Vec2.Distance(e.Ball.Pos.Horizontal, goal));
                    if (i < 400)
                    {
                        reach = System.Math.Max(reach, Vec2.Distance(e.Ball.Pos.Horizontal, spot));
                    }
                }
            }

            return (e.Teams[0].Stats.Shots, closest, reach);
        }

        [Test]
        public void FreeKickRoutines_ChangeWhatTheTeamDoesWithTheBall()
        {
            int shootShots = 0, crossShots = 0;
            float shortReach = 0f, crossClosest = 0f;
            const int seeds = 6;
            for (ulong seed = 1; seed <= seeds; seed++)
            {
                shootShots += FreeKickFrom25m(FreeKickRoutine.Shoot, seed).shots;
                (int shots, float closest, float _) cross = FreeKickFrom25m(FreeKickRoutine.Cross, seed);
                crossShots += cross.shots;
                crossClosest += cross.closest;
                shortReach += FreeKickFrom25m(FreeKickRoutine.Short, seed).firstTouchReach;
            }

            TestContext.Out.WriteLine($"tiros libres desde 25 m ({seeds} partidos): al arco {shootShots} remates; al área {crossShots} remates y el balón llega a {crossClosest / seeds:0.0} m del arco; corta, primer toque a {shortReach / seeds:0.0} m");
            Assert.That(shootShots, Is.GreaterThanOrEqualTo(seeds - 1), "al arco: casi todos los tiros libres terminan en remate");
            Assert.That(crossShots, Is.LessThan(shootShots), "al área: se centra en vez de rematar");
            Assert.That(crossClosest / seeds, Is.LessThan(20f), "el centro llega al área");
            Assert.That(shortReach / seeds, Is.LessThan(22f), "jugada corta: el balón no viaja a lo lejos con el primer toque");
        }

        [Test]
        public void ManMarking_PutsDefendersNextToTheirRivals()
        {
            double Gap(SetPieceMarking marking)
            {
                MatchEngine e = CornerSetUp(CornerRoutine.Mixed, marking, out _);
                float dir = e.Teams[0].AttackDirection;
                return e.Teams[0].Players.Where(p => p != e.Taker && dir * p.Pos.X > e.Pitch.HalfLength - 16f)
                    .Average(rival => e.Teams[1].Players.Where(p => !p.IsKeeper).Min(p => Vec2.Distance(p.Target, rival.Pos)));
            }

            Assert.That(Gap(SetPieceMarking.ManToMan), Is.LessThan(Gap(SetPieceMarking.Zonal) * 0.6), "pegados a su marca");
        }

        [Test]
        public void ShortCorner_IsPlayedShort()
        {
            MatchEngine e = CornerSetUp(CornerRoutine.Short, SetPieceMarking.Zonal, out _);
            Vec2 cornerSpot = e.CurrentRestart.Position;
            int guard = 0;
            while (e.Phase == MatchPhase.SetPiece && guard++ < 2000)
            {
                e.Tick();
            }

            for (int i = 0; i < 240 && e.Owner == null; i++)
            {
                e.Tick();
            }

            Assert.That(e.Owner, Is.Not.Null);
            Assert.That(e.Owner.Team, Is.EqualTo(0));
            Assert.That(Vec2.Distance(e.Owner.Pos, cornerSpot), Is.LessThan(20f), "la recibe un compañero cerca del banderín (un centro al área viaja más de 30 m)");
        }
    }
}
