using System.Linq;
using Football.Core.Career;
using Football.Core.Data;
using Football.Core.Domain;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Equipos agregados desde un Excel: la carrera con una liga de tamaño distinto al de fábrica debe poder jugarse completa.</summary>
    public class CareerExtraTeamsTests
    {
        private static TeamDefinition Extra(string name, int rating)
        {
            string[] pos = { "POR", "POR", "DFC", "DFC", "DFC", "DFC", "LI", "LD", "MCD", "MC", "MC", "MCO", "MI", "MD", "EI", "ED", "DC", "DC", "DC", "DFC", "MC", "LD" };
            return new TeamDefinition
            {
                Name = name, ShortName = name.Substring(0, 3).ToUpperInvariant(), Formation = "4-4-2",
                Home = new KitDefinition { Shirt = "#CC0000", Secondary = "#FFFFFF" }, Away = new KitDefinition { Shirt = "#FFFFFF", Secondary = "#CC0000" },
                Players = pos.Select((p, i) => new PlayerDefinition { Name = name + " " + i, Number = i + 1, Position = p, Rating = rating, Nationality = "BRA", Age = 20 + i % 12 }).ToArray()
            };
        }

        private static TeamDatabase With(TeamDatabase db, params TeamDefinition[] extra) => new TeamDatabase
        {
            Source = db.Source, Rivalries = db.Rivalries, FreeAgents = db.FreeAgents, Teams = db.Teams.Concat(extra).ToArray()
        };

        private static void PlaySeason(CareerSession s)
        {
            DayOutcome outcome;
            int guard = 0;
            do
            {
                outcome = s.AdvanceToNextMatch();
                if (outcome == DayOutcome.UserMatchToday)
                {
                    s.SimulateUserMatch();
                    s.Data.Manager.Popularity = 100;
                }
            }
            while (outcome != DayOutcome.SeasonFinished && guard++ < 400);
            Assert.That(outcome, Is.EqualTo(DayOutcome.SeasonFinished));
        }

        [TestCase(1)]
        [TestCase(2)]
        public void TheClassicLeague_WithExtraClubs_PlaysAFullSeason(int extra)
        {
            TeamDatabase db = With(CareerSessionTests.Argentina(), Enumerable.Range(0, extra).Select(i => Extra("Club Extra " + i, 70)).ToArray());
            CareerSession s = CareerSession.NewGame(db, "Rosario Central", 2027, 31, CareerSessionTests.Patient());
            Assert.That(s.Data.Clubs.Count(c => c.Division <= 2), Is.EqualTo(30 + extra));
            PlaySeason(s);
        }

        [TestCase(1)]
        [TestCase(2)]
        public void TheVintageLeague_WithExtraClubs_PlaysAFullSeason(int extra)
        {
            TeamDatabase db = With(CareerSessionTests.Vintage(), Enumerable.Range(0, extra).Select(i => Extra("Club Extra " + i, 66)).ToArray());
            CareerSession s = CareerSession.NewGame(db, "Rosario Central", 2027, 32, CareerSessionTests.Patient(), false, null, 30);
            Assert.That(s.Data.Clubs.Count(c => c.Division <= 2), Is.EqualTo(49 + extra));
            PlaySeason(s);
        }

        [Test]
        public void AClubFromAnotherLeague_DoesNotPlayTheArgentineLeague_ButIsARealCupRival()
        {
            TeamDefinition flamengo = Extra("Flamengo", 78);
            flamengo.League = "Brasil";
            flamengo.Cup = "Libertadores";
            TeamDatabase db = With(CareerSessionTests.Argentina(), flamengo);
            CareerSession s = CareerSession.NewGame(db, "Rosario Central", 2027, 33, CareerSessionTests.Patient());
            Assert.That(s.Data.Clubs.Count(c => c.Division <= 2), Is.EqualTo(30), "la liga argentina no incluye clubes de otras ligas");
            Assert.That(s.Data.Clubs.Any(c => c.Name == "Flamengo"), Is.False);
            Assert.That(CareerSession.PoolFor(db, true).Teams.Any(t => t.Name == "Flamengo"), Is.False);
            Assert.That(CareerSession.PoolFor(db, false).Teams.Any(t => t.Name == "Flamengo"), Is.False);
            PlaySeason(s);
        }

        [Test]
        public void ARealForeignClub_IsInItsCup_AndPlaysWithItsOwnPlayers()
        {
            TeamDefinition flamengo = Extra("Flamengo", 78);
            flamengo.League = "Brasil";
            flamengo.Cup = "Libertadores";
            TeamDatabase db = With(CareerSessionTests.Argentina(), flamengo);
            CareerSession s = CareerSession.NewGame(db, "Boca Juniors", 2027, 34, CareerSessionTests.Patient());
            Assert.That(s.ContinentalCups, Is.Not.Empty, "hay copas en 2027");
            Assert.That(s.ContinentalCups.Any(cup => cup.Teams.Any(t => t.Name == "Flamengo")), Is.True, "Flamengo está en la Libertadores");
            Assert.That(s.ContinentalCups.SelectMany(cup => cup.Teams).Count(t => t.Name == "Flamengo"), Is.EqualTo(1), "sin repetirse con el genérico de la configuración");

            // El partido se arma con los jugadores del Excel, no con los de relleno.
            var cupOf = s.ContinentalCups.First(cup => cup.Teams.Any(t => t.Name == "Flamengo"));
            int index = cupOf.Teams.FindIndex(t => t.Name == "Flamengo");
            var method = typeof(CareerSession).GetMethod("ForeignSetup", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var setup = (Football.Core.Domain.MatchTeamSetup)method.Invoke(s, new object[] { cupOf, index });
            var realNames = flamengo.Players.Select(Football.Core.MatchCore.TeamBuilder.DisplayName).ToList();
            Assert.That(setup.Players.All(p => realNames.Contains(p.Name)), Is.True);
            Assert.That(setup.Bench.All(p => realNames.Contains(p.Name)), Is.True);
            Assert.That(setup.Players.Select(p => p.Id).Concat(setup.Bench.Select(p => p.Id)).Distinct().Count(), Is.EqualTo(setup.Players.Length + setup.Bench.Length), "identificadores únicos");
            Assert.That(setup.Players.All(p => p.Id < 0), Is.True);
        }
    }
}
