using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Football.Core.Career;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using Football.Core.MatchSim;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Estadísticas de los jugadores en la temporada (D-325): qué se cuenta, cómo se guarda y cómo se ordena.</summary>
    public class PlayerStatisticsTests
    {
        private static CareerSession Reload(CareerSession s)
        {
            s.SyncData();
            using var file = new MemoryStream();
            CareerFile.Write(file, s.Data);
            file.Position = 0;
            return new CareerSession(CareerFile.Read(file), s.Config);
        }

        private static CareerSession After(int seed, int matches)
        {
            CareerSession s = CareerSessionTests.NewCareer(seed);
            for (int i = 0; i < matches; i++)
            {
                s.AdvanceToNextMatch();
                s.SimulateUserMatch();
            }

            return s;
        }

        private static float Total(IEnumerable<PlayerStatsRow> rows, PlayerStat stat) => rows.Sum(r => r.Value(stat) ?? 0f);

        private static PlayerStatsRow Row(int id, int matches, int goals, int shots, float rating = 6f, int conceded = 0) => new PlayerStatsRow
        {
            PlayerId = id, Matches = matches, Goals = goals, RatingSum = rating * matches, Rated = matches,
            Actions = new SeasonActions { Matches = matches, Minutes = 90f * matches, Shots = shots, ShotsOnTarget = Math.Min(goals + 1, shots), Conceded = conceded }
        };

        [Test]
        public void TheSeasonAddsUpWhatEveryoneDid()
        {
            CareerSession s = After(31, 5);
            List<PlayerStatsRow> squad = s.PlayerStatistics(false, s.Data.Season), league = s.PlayerStatistics(true, s.Data.Season);
            Assert.That(squad.Select(r => r.ClubId).Distinct(), Is.EqualTo(new[] { s.Data.UserClubId }));
            Assert.That(league.Select(r => r.ClubId).Distinct().Count(), Is.GreaterThan(20), "toda la división");
            Assert.That(league.Select(r => r.PlayerId), Is.SupersetOf(squad.Select(r => r.PlayerId)));
            Assert.That(league.All(r => r.Uncounted == 0), Is.True);

            Fixture[] mine = s.Data.Fixtures.Where(f => f.IsPlayed && (f.HomeClubId == s.Data.UserClubId || f.AwayClubId == s.Data.UserClubId)).ToArray();
            int against = mine.Sum(f => f.HomeClubId == s.Data.UserClubId ? f.AwayGoals.Value : f.HomeGoals.Value);
            Assert.That(Total(squad, PlayerStat.Goals), Is.EqualTo(mine.Sum(f => f.HomeClubId == s.Data.UserClubId ? f.HomeGoals.Value : f.AwayGoals.Value)));
            Assert.That(Total(squad, PlayerStat.Conceded), Is.EqualTo(against), "los goles recibidos son de los arqueros");
            Assert.That(squad.Where(r => r.Position != Position.Goalkeeper).All(r => r.Value(PlayerStat.Conceded) == 0f), Is.True);
            Assert.That(Total(squad, PlayerStat.Starts), Is.EqualTo(11 * mine.Length));
            Assert.That(Total(squad, PlayerStat.Minutes), Is.InRange(900f * mine.Length, 995f * mine.Length));
            foreach (PlayerStat stat in new[] { PlayerStat.Shots, PlayerStat.Passes, PlayerStat.Recoveries, PlayerStat.Interceptions, PlayerStat.Tackles, PlayerStat.TacklesWon, PlayerStat.Fouls })
            {
                Assert.That(Total(squad, stat), Is.GreaterThan(0f), stat.ToString());
            }

            foreach (PlayerStatsRow r in league)
            {
                Assert.That(r.Actions.TacklesWon, Is.LessThanOrEqualTo(r.Actions.Tackles));
                Assert.That(r.Actions.ShotsOnTarget, Is.LessThanOrEqualTo(r.Actions.Shots));
                Assert.That(r.Actions.CleanSheets, Is.LessThanOrEqualTo(r.Matches));
                foreach (PlayerStat stat in Enum.GetValues(typeof(PlayerStat)).Cast<PlayerStat>().Where(PlayerStatTable.IsPercent))
                {
                    Assert.That(r.Value(stat) ?? 0f, Is.InRange(0f, 100f), stat.ToString());
                }
            }
        }

        [Test]
        public void TheyAreSavedWithTheCareer()
        {
            CareerSession s = After(32, 3), again = Reload(s);
            List<PlayerStatsRow> before = s.PlayerStatistics(true, s.Data.Season), after = again.PlayerStatistics(true, s.Data.Season);
            Assert.That(after.Count, Is.EqualTo(before.Count).And.GreaterThan(300));
            for (int i = 0; i < before.Count; i++)
            {
                foreach (PlayerStat stat in Enum.GetValues(typeof(PlayerStat)))
                {
                    Assert.That(after[i].Value(stat) ?? -1f, Is.EqualTo(before[i].Value(stat) ?? -1f).Within(0.02f * Math.Max(1f, before[i].Value(stat) ?? 1f)), before[i].LastName + " " + stat);
                }
            }
        }

        [Test]
        public void ACareerFromBefore_KeepsItsGoals_AndStartsCountingTheRest()
        {
            CareerSession s = After(33, 3);
            s.SyncData();
            s.Data.Ops.Blobs.Remove("pstats"); // así llega una partida guardada antes de esto
            s.Data.Ops.Blobs.Remove("pstats_past");
            using var file = new MemoryStream();
            CareerFile.Write(file, s.Data);
            file.Position = 0;
            var old = new CareerSession(CareerFile.Read(file), s.Config);
            List<PlayerStatsRow> rows = old.PlayerStatistics(false, old.Data.Season);
            Assert.That(Total(rows, PlayerStat.Matches), Is.EqualTo(Total(s.PlayerStatistics(false, s.Data.Season), PlayerStat.Matches)));
            Assert.That(rows.All(r => r.Uncounted == r.Matches && r.Value(PlayerStat.Shots) == null && r.Value(PlayerStat.PassAccuracy) == null), Is.True, "sin dato no se inventa un cero");

            old.AdvanceToNextMatch();
            old.SimulateUserMatch();
            PlayerStatsRow regular = old.PlayerStatistics(false, old.Data.Season).OrderByDescending(r => r.Matches).First(r => r.Actions != null);
            Assert.That(regular.Actions.Matches, Is.EqualTo(1));
            Assert.That(regular.Uncounted, Is.EqualTo(regular.Matches - 1));
            Assert.That(regular.Value(PlayerStat.Conversion), Is.Null, "los goles de antes no tienen sus remates: el porcentaje mentiría");
        }

        [Test]
        public void ADamagedText_DoesNotStopTheCareerFromLoading()
        {
            CareerSession s = After(34, 1);
            s.SyncData();
            string text = s.Data.Ops.Blobs["pstats"];
            s.Data.Ops.Blobs["pstats"] = "basura|1,2;" + text + ";999999|1,x,3";
            using var file = new MemoryStream();
            CareerFile.Write(file, s.Data);
            file.Position = 0;
            var again = new CareerSession(CareerFile.Read(file), s.Config);
            Assert.That(Total(again.PlayerStatistics(false, s.Data.Season), PlayerStat.Passes), Is.EqualTo(Total(s.PlayerStatistics(false, s.Data.Season), PlayerStat.Passes)));
        }

        [Test]
        public void WhenTheSeasonEnds_ItStaysToBeSeen_AndTheNewOneStartsFromZero()
        {
            CareerSession s = CareerSessionTests.NewCareer(35, true);
            int season = s.Data.Season;
            List<PlayerStatsRow> last = null;
            for (int day = 0; day < 420 && s.Data.Season == season; day++)
            {
                last = s.PlayerStatistics(false, season);
                switch (s.AdvanceDay())
                {
                    case DayOutcome.UserMatchToday: s.SimulateUserMatch(); break;
                    case DayOutcome.EventPending: s.Events.AutoResolve(); break;
                    case DayOutcome.ManagerSacked: Assert.Fail("despidieron al DT"); break;
                }
            }

            Assert.That(s.Data.Season, Is.EqualTo(season + 1));
            Assert.That(s.PlayerStatistics(false, season + 1), Is.Empty);
            Assert.That(s.StatSeasons(), Is.EqualTo(new[] { season + 1, season }));
            Assert.That(s.StatSeasonToShow(), Is.EqualTo(season), "en la pretemporada se abre la que terminó");
            CareerSession again = Reload(s);
            List<PlayerStatsRow> past = again.PlayerStatistics(false, season);
            Assert.That(past.Count, Is.InRange(18, 45));
            Assert.That(past.All(r => r.LastName.Length > 0 && r.Actions != null), Is.True);
            Assert.That(Total(past, PlayerStat.Goals), Is.GreaterThanOrEqualTo(Total(last, PlayerStat.Goals)));
            Assert.That(Total(past, PlayerStat.Minutes), Is.GreaterThan(11 * 90 * 30));
        }

        [Test]
        public void ThePercentages_AreLedByWhoeverPlayedEnough()
        {
            PlayerStatsRow lucky = Row(1, 1, 1, 1, 9.8f), scorer = Row(2, 20, 18, 60, 7.4f), quiet = Row(3, 22, 2, 40), none = Row(4, 21, 0, 0);
            var rows = new List<PlayerStatsRow> { none, lucky, quiet, scorer };
            Assert.That(PlayerStatTable.Sort(rows, PlayerStat.Conversion, 0.25f).Select(r => r.PlayerId), Is.EqualTo(new[] { 2, 3, 1, 4 }), "uno de uno no es el mejor definidor del año");
            Assert.That(PlayerStatTable.Sort(rows, PlayerStat.Rating, 0.25f)[0].PlayerId, Is.EqualTo(2));
            Assert.That(PlayerStatTable.Sort(rows, PlayerStat.Goals, 0.25f).Select(r => r.PlayerId), Is.EqualTo(new[] { 2, 3, 1, 4 }));
            Assert.That(PlayerStatTable.RankOf(rows, scorer, PlayerStat.Conversion, 0.25f), Is.EqualTo(1));
            Assert.That(PlayerStatTable.RankOf(rows, lucky, PlayerStat.Conversion, 0.25f), Is.EqualTo(0));
            Assert.That(PlayerStatTable.RankOf(rows, none, PlayerStat.Goals, 0.25f), Is.EqualTo(0), "con cero no hay puesto");
            Assert.That(PlayerStatTable.RankOf(new[] { scorer }, scorer, PlayerStat.Goals, 0.25f), Is.EqualTo(0), "el único arquero del plantel no es el mejor de nada");
        }

        [Test]
        public void ForAGoalkeeper_FewerGoalsIsBetter()
        {
            PlayerStatsRow good = Row(1, 20, 0, 0, conceded: 10), bad = Row(2, 20, 0, 0, conceded: 40), clean = Row(3, 1, 0, 0);
            var rows = new List<PlayerStatsRow> { bad, clean, good };
            Assert.That(PlayerStatTable.Sort(rows, PlayerStat.ConcededPerMatch, 0.25f).Select(r => r.PlayerId), Is.EqualTo(new[] { 1, 2, 3 }));
            Assert.That(PlayerStatTable.RankOf(rows, good, PlayerStat.ConcededPerMatch, 0.25f), Is.EqualTo(1));
            Assert.That(PlayerStatTable.RankOf(rows, bad, PlayerStat.ConcededPerMatch, 0.25f), Is.EqualTo(2));
            Assert.That(PlayerStatTable.Sort(rows, PlayerStat.Conceded, 0.25f)[0].PlayerId, Is.EqualTo(2), "la columna de goles recibidos ordena de más a menos");
        }

        [Test]
        public void TheRealTimeMatch_SaysWhoCutEveryPassAndBlockedEveryShot()
        {
            int cuts = 0, blocks = 0;
            for (ulong seed = 1; seed <= 6; seed++)
            {
                var rng = new SeededRandom(seed);
                var e = new MatchEngine(new MatchConfig(), rng.Fork("engine"), RosterFactory.CreateTeam(rng, "A", 66, Formations.F442, new TeamStyle()), RosterFactory.CreateTeam(rng, "B", 66, Formations.F433, new TeamStyle()));
                while (!e.IsFinished)
                {
                    e.Tick();
                }

                MatchReport r = e.BuildReport();
                for (int t = 0; t < 2; t++)
                {
                    int cut = r.Teams[t].Players.Sum(p => p.Stats.Interceptions), blocked = r.Teams[t].Players.Sum(p => p.Stats.Blocks);
                    Assert.That(cut, Is.EqualTo(r.Teams[1 - t].Stats.PassesIntercepted));
                    Assert.That(blocked, Is.EqualTo(r.Shots.Count(s => s.Team == 1 - t && s.Blocked)));
                    cuts += cut;
                    blocks += blocked;
                }
            }

            Assert.That(cuts, Is.GreaterThan(20));
            Assert.That(blocks, Is.GreaterThan(3));
        }

        [Test]
        public void TheQuickMatch_DefendsAsMuchAsTheRealTimeOne()
        {
            const int Matches = 400;
            float tackles = 0f, won = 0f, cuts = 0f, blocks = 0f, back = 0f, front = 0f;
            var root = new SeededRandom(77);
            for (int i = 0; i < Matches; i++)
            {
                IRandom rng = root.Fork("m" + i);
                MatchReport r = QuickMatchSimulator.Play(RosterFactory.CreateTeam(rng, "A", 65, Formations.F442, new TeamStyle()), RosterFactory.CreateTeam(rng, "B", 65, Formations.F433, new TeamStyle()), rng.Fork("sim"),
                    new MatchSimConfig(), new MatchConfig().Report);
                for (int t = 0; t < 2; t++)
                {
                    TeamReport team = r.Teams[t];
                    Assert.That(team.Players.Sum(p => p.Stats.Tackles), Is.EqualTo(team.Stats.Tackles));
                    Assert.That(team.Players.Sum(p => p.Stats.Blocks), Is.EqualTo(r.Shots.Count(s => s.Team == 1 - t && s.Blocked)));
                    tackles += team.Stats.Tackles;
                    won += team.Stats.TacklesWon;
                    cuts += team.Players.Sum(p => p.Stats.Interceptions);
                    blocks += team.Players.Sum(p => p.Stats.Blocks);
                    back += team.Players.Where(p => PlayerRatings.LineOf(p.Role) == PitchLine.Defence).Sum(p => p.Stats.TacklesWon);
                    front += team.Players.Where(p => PlayerRatings.LineOf(p.Role) == PitchLine.Attack).Sum(p => p.Stats.TacklesWon);
                }
            }

            const float Teams = 2f * Matches;
            Assert.That(tackles / Teams, Is.EqualTo(19.6f).Within(1.5f));
            Assert.That(won / tackles, Is.EqualTo(0.32f).Within(0.04f));
            Assert.That(cuts / Teams, Is.EqualTo(6.2f).Within(0.6f));
            Assert.That(blocks / Teams, Is.EqualTo(1.15f).Within(0.25f));
            Assert.That(back, Is.GreaterThan(5f * front), "quitan los defensores");
        }
    }
}
