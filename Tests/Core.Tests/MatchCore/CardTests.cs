using System;
using System.Linq;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>Tarjetas en el partido: que salgan para los dos, y qué cambia después (D-313).</summary>
    public class CardTests
    {
        private static MatchEngine Game(ulong seed, int human = -1)
        {
            var c = new MatchConfig();
            var rng = new SeededRandom(seed);
            IRandom teams = rng.Fork("teams");
            var e = new MatchEngine(c, rng.Fork("engine"), RosterFactory.CreateTeam(teams, "A", 70f, Formations.F442, c.Styles[0]), RosterFactory.CreateTeam(teams, "B", 70f, Formations.F442, c.Styles[0]));
            if (human >= 0)
            {
                e.SetHuman(human, true);
            }

            return e;
        }

        /// <summary>Una persona que lleva la pelota hacia el arco y la suelta cada tanto.</summary>
        private static MatchInput Carrying(MatchEngine e, int tick)
        {
            float direction = e.Teams[0].AttackDirection;
            bool mine = e.Owner != null && e.Owner.Team == 0;
            Vec2 to = mine || e.Teams[0].Controlled == null ? new Vec2(direction, 0f) : (e.Ball.Pos.Horizontal - e.Teams[0].Controlled.Pos).Normalized;
            return new MatchInput { Move = to, Pass = mine && tick % 240 == 0, Press = !mine, SkipWait = true };
        }

        [Test]
        public void AgainstAPerson_TheRivalFoulsAndGetsBooked()
        {
            int fouls = 0, yellows = 0;
            const int games = 16;
            for (ulong seed = 1; seed <= games; seed++)
            {
                MatchEngine e = Game(seed, 0);
                for (int tick = 0; !e.IsFinished; tick++)
                {
                    e.SetInput(0, Carrying(e, tick));
                    e.Tick();
                }

                fouls += e.Teams[1].Stats.Fouls;
                yellows += e.Teams[1].Stats.Yellows;
            }

            Assert.That(fouls / (float)games, Is.GreaterThan(1.2f), "faltas del rival por partido");
            Assert.That(yellows / (float)games, Is.GreaterThan(0.3f), "amarillas del rival por partido");
        }

        /// <summary>El 9 local se va solo: no queda ningún defensor de campo entre él y el arco salvo, si se pide, el que le hace la falta.</summary>
        private static MatchEngine Breakaway(float x, float y, out MatchPlayer victim, out MatchPlayer fouler)
        {
            MatchEngine e = Game(5);
            float direction = e.Teams[0].AttackDirection;
            for (int i = 0; i < e.Players.Length; i++)
            {
                e.TestPlace(e.Players[i], new Vec2(-direction * 20f, -30f + 2.5f * i));
            }

            victim = e.Teams[0].Players[9];
            fouler = e.Teams[1].Players[3];
            e.TestPlace(victim, new Vec2(direction * x, y));
            e.TestPlace(fouler, new Vec2(direction * (x + 1f), y));
            e.TestGiveBall(victim);
            return e;
        }

        [Test]
        public void TheLastMan_IsSentOff_AndInTheAreaItIsAPenaltyAndAYellow()
        {
            MatchEngine e = Breakaway(25f, 3f, out MatchPlayer victim, out MatchPlayer fouler);
            e.TestCommitFoul(fouler, victim);
            Assert.That(fouler.SentOff, Is.True, "se iba solo");

            e = Breakaway(42f, 3f, out victim, out fouler);
            e.TestCommitFoul(fouler, victim);
            Assert.That(fouler.SentOff, Is.False);
            Assert.That(fouler.Yellows, Is.EqualTo(1));
            Assert.That(e.CurrentRestart.Kind, Is.EqualTo(RestartKind.Penalty));
        }

        [Test]
        public void WhenADefenderIsSentOff_AForwardPlayerCoversForHim()
        {
            MatchEngine e = Breakaway(25f, 3f, out MatchPlayer victim, out MatchPlayer fouler);
            int spot = fouler.Spot;
            Position role = fouler.Role;
            e.TestCommitFoul(fouler, victim);
            MatchPlayer cover = e.CoverOf(1);
            Assert.That(cover, Is.Not.Null);
            Assert.That(cover.Spot, Is.EqualTo(spot));
            Assert.That(cover.Role, Is.EqualTo(role));
            Assert.That(e.Teams[1].Players.Count(p => !p.SentOff && p.Role == Position.Striker), Is.GreaterThanOrEqualTo(1), "queda un delantero");
        }

        [Test]
        public void AfterACard_TheKickWaitsForTheReferee()
        {
            MatchEngine e = Breakaway(25f, 3f, out MatchPlayer victim, out MatchPlayer fouler);
            e.TestCommitFoul(fouler, victim);
            float seconds = 0f;
            while (e.Phase == MatchPhase.SetPiece && seconds < 30f)
            {
                e.Tick();
                seconds += e.Config.FixedDeltaTime();
            }

            Assert.That(seconds, Is.GreaterThanOrEqualTo(e.Config.Cards.ShowSeconds));
        }

        [Test]
        public void TheIndoorPitch_KeepsItsOwnCards()
        {
            CardConfig c = MatchConfig.CreateIndoor().Cards;
            foreach (FoulKind kind in Enum.GetValues(typeof(FoulKind)))
            {
                var foul = new FoulFacts { Kind = kind, Aggression = 0.5f, LastMan = false, Fouls = 9, StopsAttack = true };
                Assert.That(Rules.DecideCard(0.147f, foul, c), Is.EqualTo(CardResult.Yellow));
                Assert.That(Rules.DecideCard(0.149f, foul, c), Is.EqualTo(CardResult.None));
            }
        }
    }
}
