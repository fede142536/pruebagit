using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using Football.Core.Career;
using Football.Core.Competitions;
using Football.Core.Data;
using Football.Core.Domain;
using Football.Core.Management;
using Football.Core.Persistence;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Las ligas de otros países dentro de una carrera (D-314): se ponen al día, se guardan, dan cupos a las copas y sienten los pases.</summary>
    public class WorldLeaguesCareerTests
    {
        private static TeamDefinition[] _teams;

        internal static TeamDefinition[] AllTeams()
        {
            if (_teams == null)
            {
                string dir = AppContext.BaseDirectory;
                while (!File.Exists(Path.Combine(dir, "Data", "teams", "continental.json")))
                {
                    dir = Path.GetDirectoryName(dir);
                }

                _teams = Directory.GetFiles(Path.Combine(dir, "Data", "teams"), "*.json").Where(f => !f.Contains("research")).OrderBy(f => f).SelectMany(f =>
                    JsonSerializer.Deserialize<TeamDatabase>(File.ReadAllText(f), new JsonSerializerOptions { IncludeFields = true }).Teams).ToArray();
            }

            return _teams;
        }

        internal static CareerSession New(Action<CareerConfigs> tune, int seed = 7, string club = "Boca Juniors")
        {
            var configs = new CareerConfigs();
            tune(configs);
            CareerSession s = CareerSession.NewGame(CareerSessionTests.Argentina(), club, 2027, seed, configs);
            s.SetMarketTeams(AllTeams());
            return s;
        }

        private static CareerSession New(int season = 2027, bool tournament = false)
        {
            CareerSession s = CareerSession.NewGame(CareerSessionTests.Argentina(), "Boca Juniors", season, 7, new CareerConfigs(), tournament);
            s.SetMarketTeams(AllTeams());
            return s;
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

        private static WorldLeague League(CareerSession s, string id) => s.WorldLeagues.Single(l => l.Rules.Id == id);

        private static void PlayUntil(CareerSession s, Func<bool> done)
        {
            for (int guard = 0; guard < 900 && !done(); guard++)
            {
                s.Data.Manager.Sacked = false;
                DayOutcome o = s.AdvanceDay();
                if (o == DayOutcome.UserMatchToday)
                {
                    s.SimulateUserMatch();
                }
                else if (o == DayOutcome.EventPending)
                {
                    s.Events.Resolve(0);
                }
            }

            Assert.That(done(), Is.True, "no se llegó");
        }

        [Test]
        public void ANewCareer_HasItsLeagues_WithTheClubsOfTheFile()
        {
            CareerSession s = New();
            WorldLeague brazil = League(s, "bra"), uruguay = League(s, "uru");
            Assert.That(brazil.Clubs, Does.Contain("Flamengo").And.Contain("Palmeiras").And.Not.Contain("Fortaleza"), "Fortaleza está para las copas y el mercado, pero jugó en segunda");
            Assert.That(uruguay.Clubs, Does.Contain("Peñarol").And.Contain("Nacional"));
            Assert.That(brazil.Season, Is.EqualTo(2027));
            Assert.That(brazil.Played, Is.Zero, "el Brasileirão empieza a fin de enero");
            Assert.That(s.WorldTitles("bra"), Is.Empty);
        }

        [Test]
        public void TheTournamentMode_HasNoLeagues() => Assert.That(New(2027, true).WorldLeagues, Is.Empty);

        [Test]
        public void TheLeagues_AdvanceWithTheCalendar_AndSurviveSavingAndLoading()
        {
            CareerSession s = New();
            PlayUntil(s, () => s.Data.Today >= new DateTime(2027, 4, 20));
            WorldLeague brazil = League(s, "bra");
            Assert.That(brazil.Played, Is.EqualTo(brazil.Matches.Count(m => m.Date <= s.Data.Today)).And.GreaterThan(50));
            CareerSession back = Reload(s);
            Assert.That(back.WorldLeagues.Select(l => l.Encode()), Is.EqualTo(s.WorldLeagues.Select(l => l.Encode())));
        }

        [Test]
        public void ACareerStartedBeforeTheLeagues_FindsThemUpToDate()
        {
            CareerSession s = New();
            PlayUntil(s, () => s.Data.Today >= new DateTime(2027, 5, 10));
            s.SyncData();
            foreach (string key in s.Data.Ops.Blobs.Keys.Where(k => k.StartsWith("world.")).ToList())
            {
                s.Data.Ops.Blobs.Remove(key);
            }

            var old = new CareerSession(s.Data, s.Config);
            old.SetMarketTeams(AllTeams());
            WorldLeague brazil = League(old, "bra");
            Assert.That(brazil.Played, Is.EqualTo(brazil.Matches.Count(m => m.Date <= old.Data.Today)).And.GreaterThan(50));
            Assert.That(old.Inbox.Items.Count(n => n.Key == "news.world_champion"), Is.EqualTo(s.Inbox.Items.Count(n => n.Key == "news.world_champion")), "ponerse al día no llena el buzón");
        }

        [Test]
        public void AtTheEndOfTheYear_TheChampionIsNews_AndTheTableDecidesWhoPlaysTheCups()
        {
            CareerSession s = New();
            PlayUntil(s, () => s.Data.Season == 2028);
            WorldTitle title = s.WorldTitles("bra").Single();
            Assert.That(title.Season, Is.EqualTo(2027));
            Assert.That(title.Goals, Is.GreaterThan(5));
            Assert.That(s.Inbox.Items.Any(n => n.Key == "news.world_champion" && n.Args[0] == title.Champion), Is.True);

            WorldLeague last = League(s, "bra");
            Assert.That(last.Finished && last.Season == 2027, Is.True, "la edición terminada sigue a la vista hasta que empieza la otra");
            List<string> table = last.Table().Select(r => last.Clubs[r.ClubId]).ToList();
            Assert.That(table[0], Is.EqualTo(title.Champion));
            ContinentalCup libertadores = s.ContinentalCups.Single(c => c.Kind == ContinentalKind.Libertadores), sudamericana = s.ContinentalCups.Single(c => c.Kind == ContinentalKind.Sudamericana);
            int lib = last.Rules.LibertadoresSpots, sud = last.Rules.SudamericanaSpots;
            Assert.That(libertadores.Teams.Where(t => t.Country == "Brasil").Select(t => t.Name), Is.EquivalentTo(table.Take(lib)));
            Assert.That(sudamericana.Teams.Where(t => t.Country == "Brasil").Select(t => t.Name), Is.EquivalentTo(table.Skip(lib).Take(sud)));

            var market = s.MarketClubs(new MarketLeague(MarketLeagueKind.Libertadores)).Where(c => c.Country == "Brasil").Select(c => c.Name);
            Assert.That(market, Is.EquivalentTo(table.Take(lib)), "el mercado filtra con los mismos clasificados");
            CareerSession back = Reload(s);
            Assert.That(back.MarketClubs(new MarketLeague(MarketLeagueKind.Libertadores)).Where(c => c.Country == "Brasil").Select(c => c.Name), Is.EquivalentTo(table.Take(lib)));
            Assert.That(back.WorldTitles("bra").Single().Champion, Is.EqualTo(title.Champion));

            PlayUntil(s, () => League(s, "bra").Season == 2028);
            Assert.That(League(s, "bra").Matches.Count, Is.EqualTo(last.Matches.Count));
        }

        [Test]
        public void SellingItsBestPlayers_CostsAClubPoints()
        {
            // El mismo campeonato, con y sin los cinco mejores de un club: sin ellos suma menos.
            float whole = 0f, sold = 0f;
            foreach (bool sell in new[] { false, true })
            {
                for (int seed = 1; seed <= 6; seed++)
                {
                    CareerSession s = CareerSession.NewGame(CareerSessionTests.Argentina(), "Boca Juniors", 2027, seed, new CareerConfigs());
                    s.SetMarketTeams(AllTeams());
                    int club = s.WorldClub("Flamengo").Id;
                    if (sell)
                    {
                        foreach (Player p in s.Search(new MarketQuery { ClubId = club }).Take(5))
                        {
                            s.TestLeaves(p);
                        }
                    }

                    WorldLeague l = League(s, "bra");
                    s.TestFinishWorld();
                    float points = l.Table().Single(r => l.Clubs[r.ClubId] == "Flamengo").Points;
                    whole += sell ? 0f : points;
                    sold += sell ? points : 0f;
                }
            }

            TestContext.WriteLine($"puntos con el plantel entero {whole / 6f:0.0} · sin los cinco mejores {sold / 6f:0.0}");
            Assert.That(sold, Is.LessThan(whole));
        }

        [Test]
        public void TheLeagues_CostAlmostNothing()
        {
            CareerSession s = New();
            var watch = Stopwatch.StartNew();
            s.TestFinishWorld();
            watch.Stop();
            TestContext.WriteLine($"todas las ligas de punta a punta: {watch.Elapsed.TotalMilliseconds:0} ms");
            Assert.That(watch.Elapsed.TotalMilliseconds, Is.LessThan(1500));
            s.SyncData();
            Assert.That(s.Data.Ops.Blobs["world.leagues"].Length, Is.LessThan(60_000));
        }
    }
}
