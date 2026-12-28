using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Football.Core.Career;
using Football.Core.Data;
using Football.Core.Domain;
using Football.Core.Management;
using Football.Core.MatchCore;
using Football.Core.Persistence;
using Microsoft.Data.Sqlite;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Fichar en clubes de la Libertadores, la Sudamericana y el Nacional B aunque no jueguen las ligas de la partida (D-258), y buscar por liga y club (D-259).</summary>
    public class OutsideMarketTests
    {
        private static TeamDefinition[] _teams;

        private static TeamDefinition[] AllTeams()
        {
            if (_teams == null)
            {
                string dir = AppContext.BaseDirectory;
                while (!File.Exists(Path.Combine(dir, "Data", "teams", "continental.json")))
                {
                    dir = Path.GetDirectoryName(dir);
                }

                _teams = new[] { "argentina.json", "continental.json" }.SelectMany(f =>
                    JsonSerializer.Deserialize<TeamDatabase>(File.ReadAllText(Path.Combine(dir, "Data", "teams", f)), new JsonSerializerOptions { IncludeFields = true }).Teams).ToArray();
            }

            return _teams;
        }

        private static CareerSession New(int season = 2026)
        {
            var configs = new CareerConfigs();
            configs.Career.MaxForeignersPerClub = 12; // Boca arranca con el cupo lleno: acá se prueba el pase, no el cupo
            CareerSession s = CareerSession.NewGame(CareerSessionTests.Argentina(), "Boca Juniors", season, 7, configs);
            s.SetMarketTeams(AllTeams());
            Enrich(s);
            return s;
        }

        private static void Enrich(CareerSession s)
        {
            ClubFinances f = s.Data.Finances[s.Data.UserClubId];
            f.TransferBudget = f.Cash = 900_000_000_000;
            f.WeeklyWageBudget = long.MaxValue / 4;
        }

        private static CareerSession Reload(CareerSession s)
        {
            s.SyncData();
            using var file = new MemoryStream();
            CareerFile.Write(file, s.Data);
            file.Position = 0;
            var loaded = new CareerSession(CareerFile.Read(file), s.Config);
            loaded.SetMarketTeams(AllTeams());
            return loaded;
        }

        private static MarketLeague League(MarketLeagueKind kind, string country = null) => new MarketLeague(kind, country);

        private static List<Player> PlayersOf(CareerSession s, string club) =>
            s.Search(new MarketQuery { ClubId = s.MarketClubs(default).Single(c => c.Name == club).Id });

        [Test]
        public void TheRegularsOfOutsideClubs_AreNotTeenagers()
        {
            CareerSession s = New();
            var known = new HashSet<string>(AllTeams().SelectMany(t => t.Players).Where(p => p.Age > 0).Select(p => p.Name)); // con la edad real en el archivo puede haber una figura de 20
            foreach (IGrouping<int, Player> squad in s.Search(new MarketQuery { League = League(MarketLeagueKind.Libertadores) }).Where(p => p.ClubId < 0).GroupBy(p => p.ClubId.Value))
            {
                Player[] best = squad.OrderByDescending(p => RosterFactory.DisplayRating(p.Attributes, p.Position)).Take(3)
                    .Where(p => !known.Contains((p.FirstName + " " + p.LastName).Trim())).ToArray();
                Assert.That(best.All(p => p.AgeOn(s.Data.Today) >= s.Config.Career.Outside.RegularAge - 1), Is.True, s.Data.Club(squad.Key).Name);
            }
        }

        private static void FinishSeason(CareerSession s)
        {
            DayOutcome outcome;
            do
            {
                outcome = s.AdvanceToNextMatch();
                if (outcome == DayOutcome.UserMatchToday)
                {
                    s.SimulateUserMatch();
                }
            }
            while (outcome != DayOutcome.SeasonFinished);
        }

        private static long Price(Player p) => p.Contract.ReleaseClause;

        [Test]
        public void TheLeagues_HaveTheClubsTheyShould()
        {
            CareerSession s = New();
            Assert.That(s.MarketLeagues().Take(5).Select(l => l.Kind), Is.EqualTo(new[]
                { MarketLeagueKind.All, MarketLeagueKind.FirstDivision, MarketLeagueKind.SecondDivision, MarketLeagueKind.Libertadores, MarketLeagueKind.Sudamericana }));
            Assert.That(s.MarketLeagues().Where(l => l.Kind == MarketLeagueKind.Country).Select(l => l.Country), Does.Contain("Brasil").And.Contain("Uruguay"));
            Assert.That(s.MarketClubs(League(MarketLeagueKind.FirstDivision)), Has.Count.EqualTo(29), "los de Primera sin el propio");
            Assert.That(s.MarketClubs(League(MarketLeagueKind.SecondDivision)), Has.Count.EqualTo(19), "el Nacional B, aunque la partida sea solo de Primera");
            Assert.That(s.MarketClubs(League(MarketLeagueKind.Libertadores)).Select(c => c.Name), Does.Contain("Flamengo").And.Contain("Peñarol"));
            Assert.That(s.MarketClubs(League(MarketLeagueKind.Sudamericana)).Select(c => c.Name), Does.Contain("Cruzeiro").And.Not.Contain("Flamengo"));
            Assert.That(s.MarketClubs(League(MarketLeagueKind.Country, "Brasil")).All(c => c.Country == "Brasil"), Is.True);
            Assert.That(s.MarketClubs(default).Select(c => c.Id), Is.Unique);
        }

        [Test]
        public void Vintage_HasItsOwnNacional_AndTheForeignClubs()
        {
            CareerSession s = CareerSession.NewGame(CareerSessionTests.Vintage(), "Boca Juniors", 2026, 7, new CareerConfigs(), false, null, CareerSession.VintageFirstDivision);
            s.SetMarketTeams(AllTeams());
            Assert.That(s.MarketClubs(League(MarketLeagueKind.SecondDivision)).All(c => c.Id > 0), Is.True, "los del Nacional B ya juegan en la partida");
            Assert.That(s.MarketClubs(League(MarketLeagueKind.Libertadores)).Count(c => c.Id < 0), Is.EqualTo(26));
        }

        [Test]
        public void Search_FiltersByLeagueClubPositionAgeAndRating()
        {
            CareerSession s = New();
            var q = new MarketQuery { League = League(MarketLeagueKind.Libertadores), Position = Position.Striker, MinAge = 20, MaxAge = 27, MinRating = 65, MaxRating = 85 };
            List<Player> found = s.Search(q);
            Assert.That(found, Is.Not.Empty);
            foreach (Player p in found)
            {
                Assert.That(p.Position, Is.EqualTo(Position.Striker));
                Assert.That(p.AgeOn(s.Data.Today), Is.InRange(20, 27));
                Assert.That(s.VisibleRating(p), Is.InRange(65, 85));
                Assert.That(s.MarketClubs(q.League).Any(c => c.Id == p.ClubId), Is.True);
            }

            Assert.That(PlayersOf(s, "Flamengo").Select(p => p.ClubId).Distinct().Count(), Is.EqualTo(1));
            Assert.That(PlayersOf(s, "Flamengo"), Has.Count.GreaterThan(15));
            Assert.That(s.Search(new MarketQuery { FreeAgentsOnly = true }).All(p => !p.ClubId.HasValue), Is.True);
            Assert.That(s.Search(new MarketQuery { League = League(MarketLeagueKind.FirstDivision) }).All(p => p.ClubId > 0), Is.True, "en una liga no se mezclan los libres");
        }

        [Test]
        public void TheSquads_AreTheSameEveryTime_AndMatchTheFile()
        {
            CareerSession a = New(), b = New();
            Assert.That(PlayersOf(a, "Peñarol").Select(p => p.Id), Is.EquivalentTo(PlayersOf(b, "Peñarol").Select(p => p.Id)));
            List<Player> all = a.Search(new MarketQuery());
            Assert.That(all.Select(p => p.Id), Is.Unique);
            Assert.That(all.Count(p => p.ClubId < 0), Is.GreaterThan(1500));
            Assert.That(all.Where(p => p.ClubId < 0).Max(p => p.Id), Is.LessThan(int.MaxValue / 37), "la media que se ve no desborda");
            TeamDefinition file = AllTeams().Single(t => t.Name == "Flamengo");
            foreach (Player p in PlayersOf(a, "Flamengo"))
            {
                PlayerDefinition d = file.Players.First(x => x.Name.Trim() == (p.FirstName + " " + p.LastName).Trim());
                Assert.That(RosterFactory.DisplayRating(p.Attributes, p.Position), Is.EqualTo(d.Rating).Within(1.5f), d.Name);
                Assert.That(p.Nationality, Is.EqualTo(d.Nationality), d.Name);
            }

            Assert.That(a.Data.Players.Values.Any(p => p.ClubId < 0), Is.False, "mirar no agranda la partida");
        }

        [Test]
        public void SigningAForeignPlayer_MovesHimForGood()
        {
            CareerSession s = New();
            Player target = PlayersOf(s, "Peñarol").First(p => p.Nationality == "URU" && p.AgeOn(s.Data.Today) < 30);
            string name = target.FirstName + " " + target.LastName;
            long cash = s.Data.Finances[s.Data.UserClubId].Cash;
            Assert.That(s.CheckOffer(target.Id, Price(target)), Is.EqualTo(OfferBlock.None));
            Assert.That(s.Data.Players.ContainsKey(target.Id), Is.False, "consultar no lo trae");
            Assert.That(s.BuyByClause(target.Id), Is.True);
            Assert.That(s.TransferWindowOpen, Is.True);
            Player mine = s.Data.Players[target.Id];
            Assert.That(mine.ClubId, Is.EqualTo(s.Data.UserClubId));
            Assert.That(mine.ShirtNumber, Is.InRange(1, 99));
            Assert.That(s.Data.Finances[s.Data.UserClubId].Cash, Is.LessThan(cash));
            Assert.That(s.ForeignCount(s.Data.UserClubId), Is.GreaterThan(0), "ocupa cupo de extranjero");
            Assert.That(PlayersOf(s, "Peñarol").Any(p => p.FirstName + " " + p.LastName == name), Is.False);

            CareerSession again = Reload(s);
            Assert.That(again.Data.Players[target.Id].ClubId, Is.EqualTo(again.Data.UserClubId));
            Assert.That(PlayersOf(again, "Peñarol").Any(p => p.Id == target.Id), Is.False, "al cargar tampoco vuelve");
        }

        [Test]
        public void ASecondDivisionPlayer_CanBeSigned_AndIsNotForeign()
        {
            CareerSession s = New();
            Club club = s.MarketClubs(League(MarketLeagueKind.SecondDivision)).First(c => c.Id < 0);
            Player target = s.Search(new MarketQuery { ClubId = club.Id }).First(p => p.Nationality == "ARG");
            int before = s.ForeignCount(s.Data.UserClubId);
            Assert.That(s.MakeOffer(target.Id, s.MarketValueOf(target) * 3, out _), Is.EqualTo(OfferResponse.Accepted));
            Assert.That(s.SignAgreed(target.Id), Is.True);
            Assert.That(s.Data.Players[target.Id].ClubId, Is.EqualTo(s.Data.UserClubId));
            Assert.That(s.ForeignCount(s.Data.UserClubId), Is.EqualTo(before));
            Assert.That(s.Data.Club(club.Id).Name, Is.EqualTo(club.Name), "el club que vendió se puede nombrar");
        }

        [Test]
        public void OutOfTheWindow_TheDealWaits_AndSurvivesTheSave()
        {
            CareerSession s = New();
            s.Config.Career.TransferWindowMonths = new[] { 7 };
            Player target = PlayersOf(s, "Olimpia").First();
            Assert.That(s.BuyByClause(target.Id), Is.True);
            Assert.That(s.AgreedDealOf(target.Id), Is.Not.Null);
            Assert.That(s.Data.Players[target.Id].ClubId, Is.LessThan(0));
            CareerSession again = Reload(s);
            Assert.That(again.AgreedDealOf(target.Id), Is.Not.Null);
            Assert.That(again.Data.Club(again.Data.Players[target.Id].ClubId.Value).Name, Is.EqualTo("Olimpia"));
        }

        [Test]
        public void TheClubNameSurvives_EvenWithoutTheTeamsFile()
        {
            CareerSession s = New();
            Player target = PlayersOf(s, "Olimpia").First();
            Assert.That(s.AddToShortlist(target.Id), Is.True);
            s.SyncData();
            using var file = new MemoryStream();
            CareerFile.Write(file, s.Data);
            file.Position = 0;
            var bare = new CareerSession(CareerFile.Read(file), s.Config);
            Assert.That(bare.IsOnShortlist(target.Id), Is.True);
            Assert.That(bare.Data.Club(bare.Data.Players[target.Id].ClubId.Value).Name, Is.EqualTo("Olimpia"));
        }

        [Test]
        public void TheDatabase_AcceptsPlayersOfOutsideClubs()
        {
            CareerSession s = New();
            Player target = PlayersOf(s, "Olimpia").First();
            s.SendScout(target.Id);
            s.SyncData();
            using var connection = new SqliteConnection("Data Source=:memory:");
            connection.Open();
            SqliteConnectionSetup.Apply(connection);
            Migrator.Default.MigrateToLatest(connection);
            var repo = new SqlCareerRepository(connection);
            repo.Save(s.Data);
            CareerData loaded = repo.Load();
            Assert.That(loaded.Clubs, Has.Count.EqualTo(30), "los de afuera no se suman a la liga");
            Assert.That(loaded.Players[target.Id].ClubId, Is.EqualTo(target.ClubId));
        }

        [Test]
        public void YouthIds_KeepTheirOwnNumbers()
        {
            CareerSession s = New();
            s.BuyByClause(PlayersOf(s, "Olimpia").First().Id);
            CareerSession again = Reload(s);
            int highest = again.Data.Players.Keys.Where(id => !OutsideMarket.Owns(id)).Max();
            Assert.That(again.TestNextPlayerId, Is.GreaterThan(highest).And.LessThan(OutsideMarket.FirstPlayerId));
        }

        [Test]
        public void ALoanedPlayer_ComesFromAbroad_AndGoesBack()
        {
            CareerSession s = New();
            Player target = PlayersOf(s, "Peñarol").OrderBy(p => PlayerRatings.Overall(p.Attributes, p.Position)).First();
            Assert.That(s.RequestLoan(target.Id, 1f, false), Is.EqualTo(DealOutcome.Done));
            Assert.That(s.Data.Players[target.Id].ClubId, Is.EqualTo(s.Data.UserClubId));
            Assert.That(PlayersOf(s, "Peñarol").Any(p => p.Id == target.Id), Is.False);
            CareerSession again = Reload(s);
            FinishSeason(again);
            Assert.That(again.Data.Loans, Is.Empty);
            Assert.That(again.Data.Players.TryGetValue(target.Id, out Player p2) && p2.ClubId > 0, Is.False);
            Assert.That(PlayersOf(again, "Peñarol").Any(p => p.Id == target.Id), Is.True, "volvió a su club");
        }

        [Test]
        public void TheYearsPass_ForThoseWhoStay()
        {
            CareerSession s = New();
            TeamDefinition file = AllTeams().Single(t => t.Name == "Flamengo");
            List<Player> before = PlayersOf(s, "Flamengo");
            bool Young(Player p) => p.AgeOn(s.Data.Today) < 25 && p.BirthDate.Month > 1 && p.BirthDate.Month < 11; // la temporada cierra en noviembre: ya cumplió años
            Player followed = before.First(Young), forgotten = before.First(p => p.Id != followed.Id && Young(p));
            s.AddToShortlist(followed.Id);
            s.SendScout(forgotten.Id);
            s.RemoveFromShortlist(forgotten.Id);
            int age = followed.AgeOn(s.Data.Today);
            s.TestDropScout(forgotten.Id);
            FinishSeason(s);
            Assert.That(s.Data.Players.ContainsKey(forgotten.Id), Is.False, "el que ya no interesa sale de la partida");
            Assert.That(s.Data.Players[followed.Id].AgeOn(s.Data.Today), Is.EqualTo(age + 1));
            Assert.That(s.IsOnShortlist(followed.Id), Is.True);
            Assert.That(s.Data.Players[followed.Id].Contract.ExpiresOn, Is.GreaterThanOrEqualTo(s.Data.Today));
            Assert.That(PlayersOf(s, "Flamengo"), Has.Count.EqualTo(file.Players.Length));
        }

        [Test]
        public void InTwentyYears_TheSquadsAreStillWhole_AndPlausible()
        {
            CareerSession s = New();
            var outside = new OutsideMarket(AllTeams().Where(t => t.IsForeign), s.Config.Career, 2026, new DateTime(2026, 1, 18), new Dictionary<string, int>(), (d, id, club, today) =>
            {
                var p = new Player { Id = id, ClubId = club, LastName = d.Name, BirthDate = today.AddYears(-d.Age), Position = TeamBuilder.ParsePosition(d.Position), Contract = new Contract() };
                RosterFactory.FillAttributesExact(PlayerCards.RandomFor(d.Name), d.Rating, p.Position, p.Attributes);
                return p;
            });
            foreach (int season in new[] { 2031, 2046 })
            {
                var ratings = new List<float>();
                foreach (OutsideClub c in outside.Clubs)
                {
                    IReadOnlyList<Player> squad = outside.SquadOf(c, season);
                    Assert.That(squad, Has.Count.EqualTo(c.Team.Players.Length), c.Team.Name);
                    Assert.That(squad.Select(p => p.Id), Is.Unique);
                    Assert.That(squad.All(p => p.AgeOn(new DateTime(season, 6, 1)) < 41), Is.True, c.Team.Name);
                    ratings.AddRange(squad.Select(p => RosterFactory.DisplayRating(p.Attributes, p.Position)));
                }

                float file = (float)AllTeams().Where(t => t.IsForeign).SelectMany(t => t.Players).Average(p => p.Rating);
                Assert.That(ratings.Average(), Is.EqualTo(file).Within(4f), "el nivel de las copas no se cae ni se dispara (" + season + ")");
            }
        }

        [Test]
        public void TheCupRival_NoLongerHasThePlayerWeBought()
        {
            CareerSession s = New();
            TeamDefinition team = AllTeams().Single(t => t.Name == "Flamengo");
            Player star = PlayersOf(s, "Flamengo").First();
            string name = (star.FirstName + " " + star.LastName).Trim();
            Assert.That(s.TestTeamToday(team).Players.Any(p => p.Name == name), Is.True);
            Assert.That(s.BuyByClause(star.Id), Is.True);
            Assert.That(s.TestTeamToday(team).Players.Any(p => p.Name == name), Is.False);
        }

        [Test]
        public void ComputerClubs_DoNotTakePlayersFromOutside()
        {
            CareerSession s = New();
            foreach (Player p in s.Search(new MarketQuery { League = League(MarketLeagueKind.Libertadores) }).Take(20).ToList())
            {
                s.AddToShortlist(p.Id);
            }

            for (int i = 0; i < 60; i++)
            {
                s.TestAiTransfersWeek();
            }

            Assert.That(s.Shortlist.All(e => s.Data.Players[e.PlayerId].ClubId < 0), Is.True);
        }
    }
}
