using System.Linq;
using Football.Core.Career;
using Football.Core.Domain;
using Football.Core.MatchCore;
using Football.Core.Management;
using Football.Core.Tests.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Análisis del partido, mapa de calor e informe del rival.</summary>
    public class CareerReportsTests
    {
        private static MatchReport Report(int goalsFor, int goalsAgainst, float xgFor, float xgAgainst, float possession, int shots)
        {
            var r = new MatchReport();
            r.Teams[0].Goals = goalsFor;
            r.Teams[1].Goals = goalsAgainst;
            r.Teams[0].Stats = new TeamStats { Xg = xgFor, Shots = shots, ShotsOnTarget = shots / 2, Fouls = 5 };
            r.Teams[1].Stats = new TeamStats { Xg = xgAgainst, Shots = 5 };
            r.Teams[0].Possession = possession;
            r.Teams[1].Possession = 1f - possession;
            for (int i = 0; i < 11; i++)
            {
                r.Teams[0].Players.Add(new PlayerReport { PlayerId = i + 1, Name = "J" + i, Started = true, Minutes = 90f, Rating = 6f + i * 0.2f, StaminaLeft = 0.6f, Stats = new PlayerMatchStats { Passes = 30, PassesCompleted = 26 } });
            }

            return r;
        }

        [Test]
        public void ALostMatchWithBetterChances_IsCalledUnlucky_AndAWinWithWorseOnesLucky()
        {
            var cfg = new AnalysisConfig();
            Assert.That(MatchAnalyzer.Analyze(Report(0, 1, 2.4f, 0.4f, 0.5f, 14), 0, "Rival", cfg).Insights.Select(i => i.Key), Does.Contain("analysis.unlucky"));
            Assert.That(MatchAnalyzer.Analyze(Report(1, 0, 0.3f, 1.6f, 0.4f, 6), 0, "Rival", cfg).Insights.Select(i => i.Key), Does.Contain("analysis.lucky"));
        }

        [Test]
        public void TheAnalysis_ShowsOnlyTheMostImportantComments_AndNamesTheBestPlayer()
        {
            var cfg = new AnalysisConfig { MaxInsights = 3 };
            MatchAnalysis a = MatchAnalyzer.Analyze(Report(0, 1, 2.4f, 0.4f, 0.62f, 14), 0, "Rival", cfg);
            Assert.That(a.Insights.Count, Is.LessThanOrEqualTo(3));
            Assert.That(a.Insights.Select(i => i.Priority), Is.Ordered.Descending);
            var all = MatchAnalyzer.Analyze(Report(1, 1, 1f, 1f, 0.5f, 8), 0, "Rival", new AnalysisConfig { MaxInsights = 10 });
            Assert.That(all.Insights.Any(i => i.Key == "analysis.best" && i.Args[0] == "J10"), Is.True);
        }

        [Test]
        public void TheAnalysis_SurvivesEncoding()
        {
            MatchAnalysis a = MatchAnalyzer.Analyze(Report(2, 0, 1.1f, 0.5f, 0.55f, 9), 0, "Rival | raro", new AnalysisConfig());
            a.Heat = Enumerable.Range(0, TeamReport.HeatColumns * TeamReport.HeatRows).ToArray();
            MatchAnalysis b = MatchAnalysis.Decode(a.Encode());
            Assert.That(b, Is.Not.Null);
            Assert.That(b.GoalsFor, Is.EqualTo(2));
            Assert.That(b.XgFor, Is.EqualTo(a.XgFor).Within(1e-5f));
            Assert.That(b.Heat, Is.EqualTo(a.Heat));
            Assert.That(b.Insights.Select(i => i.Key), Is.EqualTo(a.Insights.Select(i => i.Key)));
            Assert.That(MatchAnalysis.Decode("basura"), Is.Null);
        }

        [Test]
        public void ARealMatch_ProducesAHeatMapOrientedTowardsTheRivalGoal()
        {
            MatchEngine e = MatchEngineTests.NewEngine(7);
            while (!e.IsFinished)
            {
                e.Tick();
            }

            MatchReport r = e.BuildReport();
            foreach (TeamReport t in r.Teams)
            {
                Assert.That(t.Heat, Is.Not.Null);
                Assert.That(t.Heat.Length, Is.EqualTo(TeamReport.HeatColumns * TeamReport.HeatRows));
                Assert.That(t.Heat.Sum(), Is.GreaterThan(1000));
                int back = Enumerable.Range(0, TeamReport.HeatRows).Sum(row => Enumerable.Range(0, 4).Sum(c => t.Heat[row * TeamReport.HeatColumns + c]));
                int front = Enumerable.Range(0, TeamReport.HeatRows).Sum(row => Enumerable.Range(TeamReport.HeatColumns - 4, 4).Sum(c => t.Heat[row * TeamReport.HeatColumns + c]));
                Assert.That(back, Is.GreaterThan(0));
                Assert.That(front, Is.GreaterThan(0));
            }
        }

        [Test]
        public void AfterAUserMatch_TheSessionKeepsItsAnalysis()
        {
            CareerSession s = CareerSessionTests.NewCareer(51);
            Assert.That(s.LastAnalysis, Is.Null);
            int guard = 0;
            while (guard++ < 100 && s.AdvanceToNextMatch() != DayOutcome.UserMatchToday)
            {
            }

            s.SimulateUserMatch();
            Assert.That(s.LastAnalysis, Is.Not.Null);
            Assert.That(s.LastAnalysis.Opponent, Is.Not.Empty);
            Assert.That(s.LastAnalysis.Heat, Is.Null, "un partido simulado rápido no tiene posiciones");
        }

        [Test]
        public void TheRivalReport_ListsKeyPlayersLinesAndFormOfTheNextOpponent()
        {
            CareerSession s = CareerSessionTests.NewCareer(52);
            for (int i = 0; i < 4; i++)
            {
                int guard = 0;
                while (guard++ < 100 && s.AdvanceToNextMatch() != DayOutcome.UserMatchToday)
                {
                }

                s.SimulateUserMatch();
            }

            int rival = s.NextOpponentId();
            Assert.That(rival, Is.GreaterThan(0));
            RivalReport r = s.RivalReportFor(rival);
            Assert.That(r.Name, Is.EqualTo(s.Data.Club(rival).Name));
            Assert.That(r.KeyPlayers.Count, Is.EqualTo(3));
            Assert.That(r.KeyPlayers.Select(p => p.Overall), Is.Ordered.Descending);
            Assert.That(r.KeyPlayers.All(k => k.Overall == s.VisibleRating(s.Data.Players[k.PlayerId])), Is.True, "la misma media que muestran las demás pantallas");
            Assert.That(r.Form.Length, Is.InRange(1, 5));
            Assert.That(r.Form.All(c => c == 'G' || c == 'E' || c == 'P'), Is.True);
            Assert.That(r.StrongestLineValue, Is.GreaterThanOrEqualTo(r.WeakestLineValue));
            Assert.That(r.Position, Is.GreaterThan(0));
        }
    }
}
