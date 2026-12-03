using System.Linq;
using Football.Core.Career;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using Football.Core.Tests.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Cuerpo médico: estado físico al salir a la cancha, carga de partidos, riesgo de lesión y recuperación apurada.</summary>
    public class CareerMedicalTests
    {
        private static MatchEngine Engine(ulong seed, float fitness, float unfitInjuryWeight)
        {
            var cfg = new MatchConfig();
            cfg.Player.UnfitInjuryWeight = unfitInjuryWeight;
            var rng = new SeededRandom(seed);
            IRandom teams = rng.Fork("teams");
            MatchTeamSetup home = RosterFactory.CreateTeam(teams, "H", 65f, Formations.F442, cfg.Styles[0]);
            MatchTeamSetup away = RosterFactory.CreateTeam(teams, "A", 65f, Formations.F433, cfg.Styles[0]);
            foreach (PlayerMatchView v in home.Players.Concat(home.Bench ?? new PlayerMatchView[0]))
            {
                v.Fitness = fitness;
            }

            return new MatchEngine(cfg, rng.Fork("engine"), home, away);
        }

        [Test]
        public void APlayerWhoHasNotRecovered_StartsWithLessStamina()
        {
            MatchEngine fit = Engine(1, 1f, 3f), tired = Engine(1, 0.4f, 3f);
            MatchPlayer a = fit.Players[5], b = tired.Players[5];
            Assert.That(a.Stamina, Is.EqualTo(1f));
            Assert.That(b.Stamina, Is.LessThan(a.Stamina));
            Assert.That(b.StartFitness, Is.EqualTo(0.4f).Within(1e-5f));
            Assert.That(tired.Players[16].Stamina, Is.EqualTo(1f), "el rival, que salió descansado, empieza lleno");
        }

        [Test]
        public void UnfitPlayers_GetInjuredMoreOften()
        {
            int Injuries(float weight)
            {
                int total = 0;
                for (ulong seed = 1; seed <= 12; seed++)
                {
                    MatchEngine e = Engine(seed, 0.3f, weight);
                    MatchEngineTests.RunToEnd(e);
                    total += e.Teams[0].Stats.Injuries;
                }

                return total;
            }

            Assert.That(Injuries(6f), Is.GreaterThan(Injuries(0f)));
        }

        [Test]
        public void TheRiskGrowsWithFatigueAndLoad_AndTheReportListsTheInjuredFirst()
        {
            CareerSession s = CareerSessionTests.NewCareer(61);
            var roster = s.FullRoster(s.Data.UserClubId);
            Player rested = roster[0], tired = roster[1], hurt = roster[2];
            s.Data.Conditions[rested.Id].Fitness = 1f;
            s.Data.Conditions[tired.Id].Fitness = 0.4f;
            s.Data.Conditions[hurt.Id].InjuryDays = 10;
            Assert.That(s.InjuryRiskOf(tired), Is.GreaterThan(s.InjuryRiskOf(rested)));
            var report = s.MedicalReport();
            Assert.That(report[0].PlayerId, Is.EqualTo(hurt.Id), "los lesionados primero");
            Assert.That(report.Count, Is.EqualTo(roster.Count));
            Assert.That(report.First(r => r.PlayerId == tired.Id).Level, Is.GreaterThanOrEqualTo(report.First(r => r.PlayerId == rested.Id).Level));
        }

        [Test]
        public void RushingARecovery_CutsTheDaysInHalf_OnceOnly_AndTheFirstMatchCanRelapse()
        {
            CareerSession s = CareerSessionTests.NewCareer(62);
            Player p = s.FullRoster(s.Data.UserClubId)[3];
            PlayerCondition cond = s.Data.Conditions[p.Id];
            Assert.That(s.RushRecovery(p.Id), Is.EqualTo(RushResult.NotInjured));
            cond.InjuryDays = 2;
            Assert.That(s.RushRecovery(p.Id), Is.EqualTo(RushResult.TooLate));
            cond.InjuryDays = 20;
            Assert.That(s.RushRecovery(p.Id), Is.EqualTo(RushResult.Done));
            Assert.That(cond.InjuryDays, Is.EqualTo(10));
            cond.InjuryDays = 12;
            Assert.That(s.RushRecovery(p.Id), Is.EqualTo(RushResult.AlreadyRushed));
            Assert.That(s.MedicalReport().First(r => r.PlayerId == p.Id).Rushed, Is.True);
            Assert.That(s.RushRecovery(-5), Is.EqualTo(RushResult.NotYours));
        }

        [Test]
        public void RushedPlayers_RelapseSometimesAfterPlaying()
        {
            int relapses = 0, trials = 40;
            for (int i = 0; i < trials; i++)
            {
                CareerSession s = CareerSessionTests.NewCareer(100 + i);
                s.Config.Career.Medical.RelapseChance = 0.5f;
                Player p = s.FullRoster(s.Data.UserClubId)[3];
                s.Data.Conditions[p.Id].InjuryDays = 8;
                s.RushRecovery(p.Id);
                s.Data.Conditions[p.Id].InjuryDays = 0;
                var report = new MatchReport();
                report.Teams[0].Players.Add(new PlayerReport { PlayerId = p.Id, Minutes = 90f });
                report.Teams[1].Players.Add(new PlayerReport { PlayerId = -1, Minutes = 90f });
                var fixture = new Fixture { Id = 900 + i, HomeClubId = s.Data.UserClubId, AwayClubId = s.Data.Clubs.First(c => c.Id != s.Data.UserClubId).Id };
                s.TestCheckRelapses(fixture, report);
                if (s.Data.Conditions[p.Id].InjuryDays > 0)
                {
                    relapses++;
                }

                Assert.That(s.MedicalReport().First(r => r.PlayerId == p.Id).Rushed, Is.False, "la ventana se cierra al jugar");
            }

            Assert.That(relapses, Is.InRange(5, 35));
        }
    }
}
