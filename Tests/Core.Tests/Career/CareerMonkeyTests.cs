using System;
using System.Linq;
using Football.Core.Career;
using Football.Core.Common;
using Football.Core.Domain;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>
    /// «Mono»: un DT que toca todo al azar (ofertas, ojeadores, renovaciones, alineaciones, fichas) durante varias temporadas.
    /// No comprueba el balance sino que nada se rompa: ninguna excepción y los datos siguen siendo coherentes.
    /// </summary>
    public class CareerMonkeyTests
    {
        private const int Seasons = 3, ActionsPerStop = 4, MaxMatchStops = 400;

        private static void Poke(CareerSession s, SeededRandom rng)
        {
            Player[] all = s.Data.Players.Values.ToArray();
            for (int i = 0; i < ActionsPerStop; i++)
            {
                Player p = all[rng.NextInt(0, all.Length)];
                switch (rng.NextInt(0, 7))
                {
                    case 0: s.SendScout(p.Id); break;
                    case 1: s.CheckOffer(p.Id, 1 + rng.NextInt(0, 5_000_000)); break;
                    case 2:
                        s.MakeOffer(p.Id, 1 + rng.NextInt(0, 5_000_000), out _, rng.Chance(0.5f), 0.1f * rng.NextInt(0, 4));
                        s.NegotiateTerms(p.Id, 1 + rng.NextInt(0, 90_000_000), 1 + rng.NextInt(0, 4), PlayingTimePromise.Regular);
                        break;
                    case 3: s.Card(p.Id); break;
                    case 4:
                        if (s.IsFreeAgent(p))
                        {
                            s.SignFreeAgent(p.Id, 1 + rng.NextInt(0, 4));
                        }

                        break;
                    case 5: s.ClearUserLineup(); break;
                    default:
                        var squad = s.Squad(s.Data.UserClubId).Select(x => x.Id).OrderBy(_ => rng.NextInt(0, 1000000)).ToList();
                        if (squad.Count >= 18)
                        {
                            s.SetUserLineup(squad.Take(11).ToList(), squad.Skip(11).Take(7).ToList());
                        }

                        break;
                }
            }
        }

        [TestCase(31)]
        [TestCase(32)]
        [TestCase(33)]
        public void ARandomManager_CannotBreakTheCareer(int seed)
        {
            CareerSession s = CareerSessionTests.NewCareer(seed, true);
            var rng = new SeededRandom((ulong)seed);
            for (int season = 1; season <= Seasons; season++)
            {
                foreach (Player p in s.ExpiringContracts().ToList())
                {
                    if (rng.NextInt(0, 2) == 0)
                    {
                        s.Renew(p.Id, s.MaxRenewalYears(p));
                    }
                }

                DayOutcome outcome;
                int guard = 0;
                do
                {
                    Poke(s, rng);
                    outcome = s.AdvanceToNextMatch();
                    if (outcome == DayOutcome.UserMatchToday)
                    {
                        s.SimulateUserMatch();
                        s.Data.Manager.Popularity = 100;
                    }
                }
                while (outcome != DayOutcome.SeasonFinished && guard++ < MaxMatchStops);

                Assert.That(outcome, Is.EqualTo(DayOutcome.SeasonFinished), "temporada " + season);
                foreach (var club in s.Data.Clubs)
                {
                    Assert.That(s.Data.Finances[club.Id].Cash, Is.GreaterThan(long.MinValue / 2), club.Name);
                }

                Assert.That(s.Data.Players.Values.All(p => !p.ClubId.HasValue || s.Data.Clubs.Any(c => c.Id == p.ClubId.Value)), Is.True, "ningún jugador queda en un club que no existe");
            }
        }
    }
}
