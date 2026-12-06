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
            CareerSession s = CareerSession.NewGame(db, "Rosario Central", 2027, 31, new CareerConfigs());
            Assert.That(s.Data.Clubs.Count, Is.EqualTo(30 + extra));
            PlaySeason(s);
        }

        [TestCase(1)]
        [TestCase(2)]
        public void TheVintageLeague_WithExtraClubs_PlaysAFullSeason(int extra)
        {
            TeamDatabase db = With(CareerSessionTests.Vintage(), Enumerable.Range(0, extra).Select(i => Extra("Club Extra " + i, 66)).ToArray());
            CareerSession s = CareerSession.NewGame(db, "Rosario Central", 2027, 32, new CareerConfigs(), false, null, 30);
            Assert.That(s.Data.Clubs.Count, Is.EqualTo(49 + extra));
            PlaySeason(s);
        }
    }
}
