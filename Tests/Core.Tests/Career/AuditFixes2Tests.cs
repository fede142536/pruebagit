using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Football.Core.Career;
using Football.Core.Domain;
using Football.Core.Management;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>
    /// Segunda revisión de la carrera (D-320): el club que se deja casi vacío se completa enseguida, en un torneo suelto nadie echa a nadie, el récord de goles de la temporada
    /// sobrevive a cerrar el juego y la prensa no nombra al club de quien no tiene club.
    /// </summary>
    public sealed class AuditFixes2Tests
    {
        private static CareerSession Reload(CareerSession s)
        {
            var buffer = new MemoryStream();
            s.SyncData();
            CareerFile.Write(buffer, s.Data);
            buffer.Position = 0;
            return new CareerSession(CareerFile.Read(buffer), new CareerConfigs());
        }

        private static void Strip(CareerSession s, int clubId, int keep)
        {
            foreach (Player p in s.FullRoster(clubId).OrderBy(p => p.Position == Position.Goalkeeper).ThenBy(p => p.Id).Skip(keep).ToList())
            {
                p.ClubId = null;
                p.Contract = null;
                s.Data.Conditions[p.Id].InReserve = false;
            }
        }

        private static int Keepers(CareerSession s, int clubId) => s.Squad(clubId).Count(p => p.Position == Position.Goalkeeper);

        private static DayOutcome Advance(CareerSession s)
        {
            DayOutcome o = s.AdvanceDay();
            if (o == DayOutcome.UserMatchToday)
            {
                s.SimulateUserMatch();
            }
            else if (o == DayOutcome.EventPending)
            {
                s.ResolveEvent(0);
            }

            return o;
        }

        [Test]
        public void TheClubYouLeaveAlmostEmpty_IsFilledRightAway_AndTheSeasonEnds()
        {
            CareerSession s = CareerSessionTests.NewCareer(31);
            int club = s.Data.UserClubId;
            for (int d = 0; d < 40; d++)
            {
                Advance(s);
            }

            Strip(s, club, 5);
            Assert.That(s.Resign(), Is.True);
            Assert.That(s.Squad(club).Count, Is.GreaterThanOrEqualTo(s.Config.Career.MinAiSquadSize));
            Assert.That(Keepers(s, club), Is.GreaterThanOrEqualTo(s.Config.Career.MinAiGoalkeepers));

            int season = s.Data.Season;
            for (int d = 0; d < 420 && s.Data.Season == season; d++)
            {
                Advance(s);
            }

            Assert.That(s.Data.Season, Is.EqualTo(season + 1), "la temporada termina");
        }

        [Test]
        public void ACareerWithAnEmptyRival_SavedBefore_PlaysTheMatchesThatWereMissing()
        {
            CareerSession s = CareerSessionTests.NewCareer(32);
            int rival = s.Data.Clubs.First(c => c.Id != s.Data.UserClubId).Id;
            for (int d = 0; d < 60; d++)
            {
                Advance(s);
            }

            Fixture played = s.Data.Fixtures.First(f => f.IsPlayed && f.HomeClubId == rival && f.AwayClubId != s.Data.UserClubId);
            played.HomeGoals = played.AwayGoals = null; // el día que falló quedó sin jugar
            Strip(s, rival, 3);
            for (int d = 0; d < 20; d++)
            {
                Assert.That(() => Advance(s), Throws.Nothing);
            }

            Assert.That(played.IsPlayed, Is.True, "el partido que faltaba se juega");
            Assert.That(s.Squad(rival).Count, Is.GreaterThanOrEqualTo(s.Config.Career.MinAiSquadSize));
        }

        [Test]
        public void ARivalWithoutGoalkeepers_GetsThemTheNextMonday()
        {
            CareerSession s = CareerSessionTests.NewCareer(33);
            int rival = s.Data.Clubs.First(c => c.Id != s.Data.UserClubId).Id;
            foreach (Player k in s.FullRoster(rival).Where(p => p.Position == Position.Goalkeeper))
            {
                k.ClubId = null;
                k.Contract = null;
            }

            for (int d = 0; d < 8; d++)
            {
                Advance(s);
            }

            Assert.That(Keepers(s, rival), Is.GreaterThanOrEqualTo(s.Config.Career.MinAiGoalkeepers));
        }

        [Test]
        public void InALooseTournament_NobodyIsSacked_AndASackedOneGoesOn()
        {
            CareerSession s = CareerSession.NewGame(CareerSessionTests.Argentina(), "Boca Juniors", 2027, 6, new CareerConfigs(), tournamentOnly: true);
            s.Data.Manager.Popularity = 0f;
            for (int d = 0; d < 60; d++)
            {
                s.Data.Manager.Popularity = 0f;
                Assert.That(Advance(s), Is.Not.EqualTo(DayOutcome.ManagerSacked));
            }

            Assert.That(s.Data.Manager.Sacked, Is.False);
            Assert.That(s.Inbox.Items.Any(n => n.Key == "news.manager_sacked"), Is.False);

            s.Data.Manager.Sacked = true; // guardado por una versión anterior
            CareerSession again = Reload(s);
            Assert.That(again.Data.Manager.Sacked, Is.False);
            Assert.That(again.AdvanceDay(), Is.Not.EqualTo(DayOutcome.ManagerSacked));
        }

        [Test]
        public void TheSeasonGoalsRecord_KeepsCounting_AfterClosingTheGame()
        {
            CareerSession s = CareerSessionTests.NewCareer(34);
            for (int d = 0; d < 130; d++)
            {
                Advance(s);
                if (d % 30 == 29)
                {
                    s = Reload(s);
                }
            }

            int most = s.Data.SeasonStats.Values.Max(x => x.Goals);
            Assert.That(most, Is.GreaterThan(3));
            Assert.That(s.History.Record(LivingHistory.SeasonGoals).Value, Is.EqualTo(most));

            // Una marca que quedó corta por el error se corrige al abrir la partida.
            s.SyncData();
            s.Data.Records.RemoveAll(r => r.Key == LivingHistory.SeasonGoals);
            s.Data.Records.Add(new RecordEntry { Key = LivingHistory.SeasonGoals, Value = 1, HolderId = s.Data.Players.Keys.First(), Season = s.Data.Season });
            var buffer = new MemoryStream();
            CareerFile.Write(buffer, s.Data);
            buffer.Position = 0;
            CareerSession fixedOne = new CareerSession(CareerFile.Read(buffer), new CareerConfigs());
            Assert.That(fixedOne.History.Record(LivingHistory.SeasonGoals).Value, Is.EqualTo(most));
        }

        [Test]
        public void ARumourAboutAFreeAgent_DoesNotNameAClub()
        {
            CareerSession s = CareerSessionTests.NewCareer(175);
            s.Config.Career.Press.RumorChance = 1f;
            Player target = s.Data.Players.Values.First(p => s.IsFreeAgent(p));
            s.AddToShortlist(target.Id, 1);
            for (int w = 0; w < 4 && !s.Inbox.Items.Any(n => n.Key.StartsWith("news.press_link", StringComparison.Ordinal)); w++)
            {
                s.Data.Today = s.Data.Today.AddDays(7);
                s.TestPressWeek();
            }

            NewsItem item = s.Inbox.Items.First(n => n.Key.StartsWith("news.press_link", StringComparison.Ordinal));
            Assert.That(item.Key, Is.EqualTo("news.press_link_free"));
            Assert.That(item.Args.All(a => a.Length > 0), Is.True);
        }
    }
}
