using System.Linq;
using Football.Core.Career;
using Football.Core.Domain;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Varias temporadas seguidas con los 30 clubes: los equipos y las finanzas no deben degenerar.</summary>
    public class CareerLongRunTests
    {
        private const int Seasons = 5;
        private const long FloorCash = -5_000_000_000;   // ~1,5 veces la caja inicial del club más rico: más abajo sería una quiebra descontrolada
        private const int MaxClubsInDebt = 8;            // de 30
        private const float MaxLevelDrift = 1.5f;        // media de los 14 mejores de cada rival: la liga no se debilita ni se infla con los años
        private const float MaxCashGrowth = 2f;          // caja media de la computadora frente a la primera temporada: el dinero no se acumula sin sentido

        /// <summary>Un DT que renueva a los que vencen (lo que hace una persona); si no, el plantel se vacía en pocas temporadas.</summary>
        private static void RenewTheExpiring(CareerSession s)
        {
            foreach (Player p in s.ExpiringContracts())
            {
                s.Renew(p.Id, s.MaxRenewalYears(p));
            }
        }

        /// <summary>Media de los mejores jugadores de cada club de la computadora, en promedio.</summary>
        private static double RivalsLevel(CareerSession s) => s.Data.Clubs.Where(c => c.Id != s.Data.UserClubId)
            .Average(c => s.Squad(c.Id).Select(p => PlayerRatings.Overall(p.Attributes, p.Position)).OrderByDescending(x => x).Take(s.Config.Career.AiWorld.LevelSample).Average());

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
                    s.Data.Manager.Popularity = 100; // la prueba mide plantillas y finanzas: el despido no debe cortar la temporada
                }
            }
            while (outcome != DayOutcome.SeasonFinished && guard++ < 300);
            Assert.That(outcome, Is.EqualTo(DayOutcome.SeasonFinished));
        }

        [Test]
        public void FiveSeasons_KeepEverySquadPlayableAndTheFinancesBounded()
        {
            CareerSession s = CareerSessionTests.NewCareer(21, true);
            int cap = new CareerConfig().MaxAiSquadSize;
            double firstAverage = 0, firstLevel = RivalsLevel(s);
            for (int season = 1; season <= Seasons; season++)
            {
                RenewTheExpiring(s);
                PlaySeason(s);
                long[] cash = s.Data.Clubs.Select(c => s.Data.Finances[c.Id].Cash).ToArray();
                TestContext.Out.WriteLine($"temporada {season}: caja min/mediana/max {cash.Min():N0}/{cash.OrderBy(x => x).ElementAt(15):N0}/{cash.Max():N0}, " +
                                          $"clubes en deuda {cash.Count(x => x < 0)}, jugadores {s.Data.Players.Count}");
                double average = s.Data.Clubs.Where(c => c.Id != s.Data.UserClubId).Average(c => (double)s.Data.Finances[c.Id].Cash);
                firstAverage = season == 1 ? average : firstAverage;
                Assert.That(average / firstAverage, Is.InRange(1f / MaxCashGrowth, MaxCashGrowth), "temporada " + season + ": la caja media ni se funde ni se infla");
                double level = RivalsLevel(s);
                TestContext.Out.WriteLine($"  nivel de los rivales {level:0.0} (al empezar {firstLevel:0.0})");
                Assert.That(level, Is.EqualTo(firstLevel).Within(MaxLevelDrift), "temporada " + season + ": nivel de los rivales");
                // El usuario es quien repone a sus arqueros (antes la cantera se los reponía sola).
                while (s.FullRoster(s.Data.UserClubId).Count(p => p.Position == Position.Goalkeeper) < 2)
                {
                    Player keeper = s.Data.Players.Values.Where(p => p.Position == Position.Goalkeeper && s.IsFreeAgent(p)).OrderByDescending(p => p.Attributes[AttributeId.Reflexes]).First();
                    s.Data.Finances[s.Data.UserClubId].WeeklyWageBudget = long.MaxValue / 4;
                    Assert.That(s.SignFreeAgent(keeper.Id, 1), Is.EqualTo(ContractOutcome.Accepted));
                }

                foreach (Club club in s.Data.Clubs)
                {
                    var squad = s.Squad(club.Id);
                    // El club del usuario ya no recibe a los canteranos en primera: llegan a la reserva y los sube él.
                    Assert.That(club.Id == s.Data.UserClubId ? s.FullRoster(club.Id).Count : squad.Count, Is.InRange(18, club.Id == s.Data.UserClubId ? 60 : cap + 2), club.Name + " temporada " + season + ": tamaño del plantel");
                    Assert.That(squad.Count, Is.GreaterThanOrEqualTo(14), club.Name + " temporada " + season + ": primera jugable");
                    Assert.That((club.Id == s.Data.UserClubId ? s.FullRoster(club.Id) : squad).Count(p => p.Position == Position.Goalkeeper), Is.GreaterThanOrEqualTo(2), club.Name + ": arqueros");
                }

                Assert.That(cash.Min(), Is.GreaterThan(FloorCash), "temporada " + season + ": ningún club se funde sin control");
                Assert.That(cash.Count(x => x < 0), Is.LessThanOrEqualTo(MaxClubsInDebt), "temporada " + season + ": clubes en deuda");
            }
        }

        [Explicit("Informe de medición para BALANCE.md: no comprueba nada")]
        [TestCase(21)]
        [TestCase(22)]
        [TestCase(23)]
        [TestCase(24)]
        public void EconomyReport(int seed)
        {
            const int seasons = 8, clubsPerTier = 10;
            CareerSession s = CareerSessionTests.NewCareer(seed);
            int[][] tiers = s.Data.Clubs.Select(c => c.Id).OrderByDescending(id => s.Data.Finances[id].Reputation).Select((id, i) => (id, i)).GroupBy(x => x.i / clubsPerTier).Select(g => g.Select(x => x.id).ToArray()).ToArray();
            for (int season = 1; season <= seasons; season++)
            {
                RenewTheExpiring(s);
                System.DateTime from = s.Data.Today;
                PlaySeason(s);
                long[] cash = s.Data.Clubs.Select(c => s.Data.Finances[c.Id].Cash).ToArray();
                TestContext.Out.WriteLine($"E {seed} t{season} clubes en deuda {cash.Count(x => x < 0)}, caja mínima {cash.Min() / 1e6:0} M ({s.Data.Clubs.OrderBy(c => s.Data.Finances[c.Id].Cash).First().Name}), club del usuario {s.Data.Finances[s.Data.UserClubId].Cash / 1e6:0} M");
                for (int t = 0; t < tiers.Length; t++)
                {
                    var byCategory = tiers[t].SelectMany(id => s.Data.Finances[id].Ledger).Where(e => e.Date > from).GroupBy(e => e.Category).OrderBy(g => g.Key)
                        .Select(g => $"{g.Key} {g.Sum(e => e.Amount) / 1e6 / clubsPerTier:0}");
                    TestContext.Out.WriteLine($"E {seed} t{season}   grupo {t}: rep {tiers[t].Average(id => s.Data.Finances[id].Reputation):0}, caja {tiers[t].Average(id => s.Data.Finances[id].Cash) / 1e6:0} M; " + string.Join(", ", byCategory));
                }
            }
        }

        [Test]
        public void TheWageBillMatchesTheSizeOfTheClub()
        {
            CareerSession s = CareerSessionTests.NewCareer(21, true);
            CareerConfig cc = new CareerConfig();
            foreach (Club club in s.Data.Clubs)
            {
                ClubFinances fin = s.Data.Finances[club.Id];
                double expected = (double)cc.RevenuePerReputation * System.Math.Max(1, fin.Reputation - cc.RevenueFloorReputation);
                double annualWages = s.WeeklyWages(club.Id) * 52.0;
                Assert.That(annualWages / expected, Is.InRange(0.3, 1.1), club.Name + ": la masa salarial debe seguir lo que factura el club");
            }
        }
    }
}
