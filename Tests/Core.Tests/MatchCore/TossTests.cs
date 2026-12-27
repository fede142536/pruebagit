using System;
using System.Linq;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>Sorteo del saque y del arco, cambio de lado en cada parte y descanso del entretiempo.</summary>
    public sealed class TossTests
    {
        private static MatchEngine Match(ulong seed, bool toss = true)
        {
            var cfg = new MatchConfig();
            IRandom teams = new SeededRandom(5).Fork("teams");
            var e = new MatchEngine(cfg, new SeededRandom(seed).Fork("engine"), RosterFactory.CreateTeam(teams, "Boca", 70f, Formations.F442, cfg.Styles[0]),
                RosterFactory.CreateTeam(teams, "River", 66f, Formations.F433, cfg.Styles[1])) { ManualHalfTime = true };
            if (toss)
            {
                e.Toss();
            }

            return e;
        }

        [Test]
        public void TheToss_VariesTheKickoffAndTheEnds_Independently()
        {
            var results = Enumerable.Range(1, 200).Select(k => Match((ulong)k)).Select(e => (e.FirstKickoff, e.FirstDirection)).ToList();
            foreach (var pair in new[] { (0, 1f), (0, -1f), (1, 1f), (1, -1f) })
            {
                Assert.That(results.Count(r => r == pair), Is.InRange(30, 70), "las cuatro combinaciones salen parejas");
            }
        }

        [Test]
        public void TheSameSeed_GivesTheSameToss() =>
            Assert.That(Enumerable.Range(1, 20).All(k => Match((ulong)k).FirstKickoff == Match((ulong)k).FirstKickoff && Match((ulong)k).FirstDirection == Match((ulong)k).FirstDirection), Is.True);

        [Test]
        public void WithoutAToss_TheFirstTeamKicksOffTowardsPositiveX()
        {
            MatchEngine e = Match(1, false);
            Assert.That(e.FirstKickoff, Is.EqualTo(0));
            Assert.That(e.Teams[0].AttackDirection, Is.EqualTo(1f));
        }

        [Test]
        public void EachTeamStartsInItsOwnHalf_AndTheyChangeEndsAndKickoffAtHalfTime([Range(1, 8)] int seed)
        {
            MatchEngine e = Match((ulong)seed);
            void InTheirHalf()
            {
                foreach (MatchPlayer p in e.Players.Where(p => !p.SentOff)) // el expulsado ya no está en la cancha
                {
                    Assert.That(p.Pos.X * e.Teams[p.Team].AttackDirection, Is.LessThan(1f), "cada uno en su campo");
                }
            }

            InTheirHalf();
            int first = Kicker(e);
            float direction = e.Teams[0].AttackDirection;
            Assert.That(first, Is.EqualTo(e.FirstKickoff));
            while (!e.AwaitingSecondHalf)
            {
                e.Tick();
            }

            Assert.That(e.Teams[0].AttackDirection, Is.EqualTo(-direction));
            e.StartSecondHalf();
            InTheirHalf();
            Assert.That(Kicker(e), Is.EqualTo(1 - first), "en el segundo tiempo saca el otro");
        }

        // El que está en el punto del medio es el que saca.
        private static int Kicker(MatchEngine e) => e.Players.OrderBy(p => p.Pos.Length).First().Team;

        [Test]
        public void AtHalfTime_EveryoneRecoversPartOfWhatTheySpent_ButNotAllOfIt()
        {
            MatchEngine e = Match(3);
            float[] before = null;
            while (!e.AwaitingSecondHalf)
            {
                before = e.Players.Select(p => p.Stamina).ToArray();
                e.Tick();
            }

            for (int i = 0; i < before.Length; i++)
            {
                MatchPlayer p = e.Players[i];
                float full = p.StartStamina(e.Config.Player);
                Assert.That(p.Stamina, Is.EqualTo(before[i] + e.Config.Player.HalfTimeRecovery * (full - before[i])).Within(0.002f));
                Assert.That(p.Stamina, p.IsKeeper ? Is.LessThanOrEqualTo(full) : Is.LessThan(full));
            }
        }

        [Test]
        public void AResumedMatch_KeepsItsEndsAndKickoff([Values(1, 2, 3, 4, 5, 6)] int seed)
        {
            MatchEngine e = Match((ulong)seed), other = Match(99);
            for (int i = 0; i < 1500; i++)
            {
                e.Tick();
            }

            Assert.That(other.RestorePicture(e.TakePicture()), Is.True);
            Assert.That(other.FirstKickoff, Is.EqualTo(e.FirstKickoff));
            Assert.That(other.FirstDirection, Is.EqualTo(e.FirstDirection));
            Assert.That(other.Teams[0].AttackDirection, Is.EqualTo(e.Teams[0].AttackDirection));
        }
    }
}
