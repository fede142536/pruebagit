using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Career;
using Football.Core.Domain;
using Football.Core.Management;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Clubes de la computadora con vida propia: traspasos entre ellos y cambios de técnico.</summary>
    public class CareerAiWorldTests
    {
        private static CareerSession OpenWindow(int seed)
        {
            CareerSession s = CareerSessionTests.NewCareer(seed);
            s.Data.Today = new DateTime(s.Data.Today.Year, s.Config.Career.TransferWindowMonths[0], 10);
            Assert.That(s.TransferWindowOpen, Is.True);
            return s;
        }

        [Test]
        public void DuringTheWindow_AiClubsTradePlayers_WithoutBreakingSquadsOrTouchingTheUser()
        {
            CareerSession s = OpenWindow(121);
            s.Config.Career.AiWorld.DealsPerWeek = 5;
            var before = s.Data.Players.Values.ToDictionary(p => p.Id, p => p.ClubId);
            var userSquad = s.Squad(s.Data.UserClubId).Select(p => p.Id).OrderBy(x => x).ToList();
            var foreignBefore = s.Data.Clubs.ToDictionary(c => c.Id, c => s.Squad(c.Id).Count(s.IsForeign));
            var sizeBefore = s.Data.Clubs.ToDictionary(c => c.Id, c => s.Squad(c.Id).Count);
            var keepersBefore = s.Data.Clubs.ToDictionary(c => c.Id, c => s.Squad(c.Id).Count(p => p.Position == Position.Goalkeeper));
            long cashBefore = s.Data.Finances.Values.Sum(f => f.TransferBudget);
            for (int week = 0; week < 6; week++)
            {
                s.TestAiTransfersWeek();
            }

            var moved = s.Data.Players.Values.Where(p => before[p.Id] != p.ClubId).ToList();
            Assert.That(moved.Count, Is.GreaterThan(3), "hubo traspasos entre clubes de la computadora");
            Assert.That(moved.All(p => p.ClubId != s.Data.UserClubId && before[p.Id] != s.Data.UserClubId), Is.True, "no toca al usuario");
            Assert.That(s.Squad(s.Data.UserClubId).Select(p => p.Id).OrderBy(x => x), Is.EqualTo(userSquad));
            foreach (Club c in s.Data.Clubs.Where(c => c.Id != s.Data.UserClubId))
            {
                Assert.That(s.Squad(c.Id).Count, Is.GreaterThanOrEqualTo(Math.Min(sizeBefore[c.Id], s.Config.Career.MinAiSquadSize)).And.LessThanOrEqualTo(Math.Max(sizeBefore[c.Id], s.Config.Career.MaxAiSquadSize)), c.Name);
                Assert.That(s.Squad(c.Id).Count(p => p.Position == Position.Goalkeeper), Is.GreaterThanOrEqualTo(Math.Min(keepersBefore[c.Id], s.Config.Career.MinAiGoalkeepers)), c.Name);
                Assert.That(s.Squad(c.Id).Count(s.IsForeign), Is.LessThanOrEqualTo(Math.Max(foreignBefore[c.Id], s.Config.Career.MaxForeignersPerClub)), c.Name);
            }

            long cashAfter = s.Data.Finances.Values.Sum(f => f.TransferBudget);
            Assert.That(cashAfter, Is.EqualTo(cashBefore).Within(1), "la plata cambia de manos, no se crea");
        }

        [Test]
        public void AiClubsSellWithCriteria_NoStarterGoesToAMuchWorseClub_AndNobodyIsResoldAtOnce()
        {
            CareerSession s = OpenWindow(131);
            AiWorldConfig w = s.Config.Career.AiWorld;
            w.AttemptsPerWeek = 40;
            float Rating(Player p) => PlayerRatings.Overall(p.Attributes, p.Position);
            float Level(IEnumerable<Player> squad) => squad.Select(Rating).OrderByDescending(x => x).Take(w.LevelSample).Average();
            int deals = 0, starters = 0;
            var sold = new HashSet<int>();
            for (int day = 0; day < 40; day++)
            {
                Dictionary<int, List<Player>> squads = s.Data.Clubs.ToDictionary(c => c.Id, c => s.Squad(c.Id));
                int seen = s.TransferLog.Count;
                w.DealsPerWeek = 1; // de a uno, para comparar con los planteles de justo antes
                s.TestAiTransfersWeek();
                foreach (TransferLogEntry t in s.TransferLog.Skip(seen))
                {
                    Player p = s.Data.Players[t.PlayerId];
                    List<Player> from = squads[t.SellerClubId], to = squads[t.BuyerClubId];
                    int rank = from.OrderByDescending(Rating).ThenBy(x => x.Id).ToList().IndexOf(p);
                    string who = $"{t.Player} ({Rating(p):0}, n.º {rank + 1}): {t.Seller} {Level(from):0.0} → {t.Buyer} {Level(to):0.0}, {t.Fee}";
                    Assert.That(sold.Add(p.Id), Is.True, "nadie se vende dos veces en el mismo mercado: " + who);
                    PitchLine line = PlayerRatings.LineOf(p.Position);
                    Assert.That(to.Count(x => PlayerRatings.LineOf(x.Position) == line && Rating(x) > Rating(p)), Is.LessThan(w.StartersPerLine[(int)line]), "el que compra gana un titular: " + who);
                    if (rank < w.StarterRank)
                    {
                        starters++;
                        Assert.That(Level(to), Is.GreaterThanOrEqualTo(Level(from) - w.StarterStepDown), who);
                        Assert.That(t.Fee, Is.GreaterThanOrEqualTo((long)(s.MarketValueOf(p) * (double)(w.FeeMin * (rank < w.StarRank ? w.StarFee : w.StarterFee))) - 1), "un titular se vende caro: " + who);
                    }

                    deals++;
                }
            }

            Assert.That(deals, Is.GreaterThan(10), "el mercado sigue vivo");
            Assert.That(starters, Is.GreaterThan(0));
            s.Data.Today = s.Data.Today.AddDays(w.SettleDays + 1); // un año después ya se los puede volver a vender
            Assert.That(s.TransferWindowOpen, Is.True);
            int before = s.TransferLog.Count;
            for (int week = 0; week < 60; week++)
            {
                s.TestAiTransfersWeek();
            }

            Assert.That(s.TransferLog.Skip(before).Any(t => sold.Contains(t.PlayerId)), Is.True, "pasado el año, un jugador comprado vuelve al mercado");
        }

        [Test]
        public void WithTheWindowClosed_NothingMoves()
        {
            CareerSession s = CareerSessionTests.NewCareer(122);
            s.Data.Today = new DateTime(s.Data.Today.Year, 4, 15);
            Assert.That(s.TransferWindowOpen, Is.False);
            var before = s.Data.Players.Values.ToDictionary(p => p.Id, p => p.ClubId);
            for (int i = 0; i < 4; i++)
            {
                s.TestAiTransfersWeek();
            }

            Assert.That(s.Data.Players.Values.All(p => before[p.Id] == p.ClubId), Is.True);
        }

        [Test]
        public void ADealForAShortlistedTarget_WarnsTheUser_AndDropsHim()
        {
            CareerSession s = OpenWindow(123);
            s.Config.Career.AiWorld.DealsPerWeek = 10;
            s.Config.Career.AiWorld.AttemptsPerWeek = 40;
            foreach (Player p in s.Data.Players.Values.Where(p => p.ClubId.HasValue && p.ClubId != s.Data.UserClubId).Take(60))
            {
                s.AddToShortlist(p.Id);
            }

            int listed = s.Shortlist.Count;
            for (int w = 0; w < 5; w++)
            {
                s.TestAiTransfersWeek();
            }

            Assert.That(s.Inbox.Items.Any(n => n.Key == "news.target_sold"), Is.True);
            int sold = s.Inbox.Items.Count(n => n.Key == "news.target_sold");
            Assert.That(s.Shortlist, Is.Not.Empty);
            Assert.That(s.Shortlist.Count, Is.EqualTo(listed - sold), "cada jugador vendido salió de la lista de ojeo");
        }

        private static float Rating(Player p) => PlayerRatings.Overall(p.Attributes, p.Position);

        // Deja libres a los mejores jugadores de campo de la computadora, uno por club, como los que hoy se quedan sin contrato.
        private static List<Player> FreeOnePerClub(CareerSession s, int count)
        {
            List<Player> free = s.Data.Clubs.Where(c => c.Id != s.Data.UserClubId).OrderBy(c => c.Id).Take(count)
                .Select(c => s.Squad(c.Id).Where(p => p.Position != Position.Goalkeeper && p.AgeOn(s.Data.Today) < 30).OrderByDescending(Rating).First()).ToList();
            foreach (Player p in free)
            {
                p.ClubId = null;
                p.Contract = null;
            }

            return free;
        }

        [Test]
        public void GoodFreeAgents_FindAClub_AFewEachWeek_WithinTheRules()
        {
            CareerSession s = CareerSessionTests.NewCareer(141);
            s.Data.Today = new DateTime(s.Data.Today.Year, 4, 15);
            Assert.That(s.TransferWindowOpen, Is.False, "un jugador libre firma en cualquier momento del año, como con el usuario");
            AiWorldConfig w = s.Config.Career.AiWorld;
            List<Player> free = FreeOnePerClub(s, 12);
            Dictionary<int, int> size = s.Data.Clubs.ToDictionary(c => c.Id, c => s.Squad(c.Id).Count), foreigners = s.Data.Clubs.ToDictionary(c => c.Id, c => s.Squad(c.Id).Count(s.IsForeign));
            s.TestAiFreeSigningsWeek();
            Assert.That(free.Count(p => p.ClubId.HasValue), Is.InRange(1, w.FreeSigningsPerWeek), "de a pocos, para que el usuario llegue a ficharlos");
            for (int week = 0; week < 12; week++)
            {
                s.Data.Today = s.Data.Today.AddDays(7);
                s.TestAiFreeSigningsWeek();
            }

            Assert.That(free.Count(p => p.ClubId.HasValue), Is.GreaterThanOrEqualTo(10), "los buenos no se quedan sin club");
            Assert.That(free.All(p => p.ClubId != s.Data.UserClubId), Is.True);
            foreach (Club c in s.Data.Clubs.Where(c => c.Id != s.Data.UserClubId))
            {
                Assert.That(s.Squad(c.Id).Count, Is.LessThanOrEqualTo(Math.Max(size[c.Id], w.FreeSquadMax)), c.Name);
                Assert.That(s.Squad(c.Id).Count(s.IsForeign), Is.LessThanOrEqualTo(Math.Max(foreigners[c.Id], s.Config.Career.MaxForeignersPerClub)), c.Name);
            }
        }

        [Test]
        public void AnAverageFreeAgent_IsNotForAClubWhereHeWouldNotPlay()
        {
            CareerSession s = CareerSessionTests.NewCareer(142);
            Player p = FreeOnePerClub(s, 1)[0];
            float worst = s.Data.Players.Values.Where(x => x.ClubId > 0).Min(Rating);
            foreach (AttributeId id in AttributeSet.All)
            {
                p.Attributes[id] = Math.Max(AttributeScale.Min, (int)worst - 5);
            }

            s.TestAiFreeSigningsWeek();
            Assert.That(p.ClubId, Is.Null);
        }

        [Test]
        public void AShortlistedFreeAgentWhoSignsElsewhere_WarnsTheUser()
        {
            CareerSession s = CareerSessionTests.NewCareer(143);
            Player p = FreeOnePerClub(s, 1)[0];
            s.AddToShortlist(p.Id);
            s.TestAiFreeSigningsWeek();
            Assert.That(p.ClubId, Is.Not.Null);
            Assert.That(s.IsOnShortlist(p.Id), Is.False);
            Assert.That(s.Inbox.Items.Any(n => n.Key == "news.target_sold"), Is.True);
        }

        [Test]
        public void AClubShortOfPlayers_SignsTheGoodFreeAgent_BeforeAWeakYoungster_ButTrustsAGoodOne()
        {
            CareerSession s = CareerSessionTests.NewCareer(144);
            int club = s.Data.Clubs.Where(c => c.Id != s.Data.UserClubId).OrderByDescending(c => s.Data.Finances[c.Id].Reputation).First().Id;
            List<Player> squad = s.Squad(club).OrderByDescending(Rating).ToList();
            List<Player> forwards = squad.Where(p => PlayerRatings.LineOf(p.Position) == PitchLine.Attack).ToList();
            // Se va un delantero y el club queda en 21, con la delantera como la línea más corta.
            Player leaver = forwards[0];
            foreach (Player p in squad.Where(p => p != leaver && PlayerRatings.LineOf(p.Position) != PitchLine.Goalkeeper).Reverse())
            {
                if (s.Squad(club).Count <= s.Config.Career.MinAiSquadSize)
                {
                    break;
                }

                p.ClubId = s.Data.Clubs.First(c => c.Id != club && c.Id != s.Data.UserClubId).Id;
            }

            foreach (Player p in s.Squad(club).Where(p => PlayerRatings.LineOf(p.Position) == PitchLine.Attack && p != leaver))
            {
                p.Position = Position.CentralMidfielder; // la delantera queda vacía
            }

            leaver.ClubId = null;
            leaver.Contract = null;
            Player kid = s.ReserveSquad(club)[0];
            kid.Position = Position.Striker;
            kid.BirthDate = s.Data.Today.AddYears(-18);
            foreach (AttributeId id in AttributeSet.All)
            {
                kid.Attributes[id] = 40;
            }

            s.TestRefillAiSquads();
            Assert.That(leaver.ClubId, Is.EqualTo(club), "con un buen delantero libre no se completa el plantel con un chico que no está listo");
            Assert.That(s.IsInReserve(kid.Id), Is.True);

            leaver.ClubId = null;
            leaver.Contract = null;
            foreach (AttributeId id in AttributeSet.All)
            {
                kid.Attributes[id] = Math.Min(AttributeScale.Max, leaver.Attributes[id]);
            }

            kid.Position = leaver.Position;
            s.TestRefillAiSquads();
            Assert.That(s.IsInReserve(kid.Id), Is.False, "si el de la casa está a la altura, sube él");
            Assert.That(leaver.ClubId, Is.Not.EqualTo(club));
        }

        [Test]
        public void AClubWithTooManyPlayers_LetsTheOnesWithoutFutureGoFirst()
        {
            CareerSession s = CareerSessionTests.NewCareer(145);
            int club = s.Data.Clubs.First(c => c.Id != s.Data.UserClubId).Id;
            List<Player> kids = s.ReserveSquad(club).ToList();
            Player promise = kids[0], filler = kids[1];
            foreach (Player p in new[] { promise, filler })
            {
                p.Position = Position.CentralMidfielder;
                p.BirthDate = s.Data.Today.AddYears(-18);
                foreach (AttributeId id in AttributeSet.All)
                {
                    p.Attributes[id] = p == promise ? 45 : 50;
                }

                p.Potential = p == promise ? 88 : 52;
            }

            s.Config.Career.MaxAiSquadSize = s.FullRoster(club).Count - 5;
            s.TestReleaseSurplusPlayers();
            Assert.That(filler.ClubId, Is.Null);
            Assert.That(promise.ClubId, Is.EqualTo(club), "la promesa se queda aunque hoy sea el de menor media");
        }

        [Test]
        public void AManagerOnATerribleRun_IsSacked_AndTheClubLooksForAnotherForSomeDays()
        {
            CareerSession s = CareerSessionTests.NewCareer(124);
            s.Config.Career.AiWorld.SackChance = 1f;
            Club club = s.Data.Clubs.First(c => c.Id != s.Data.UserClubId);
            Club other = s.Data.Clubs.First(c => c.Id != s.Data.UserClubId && c.Id != club.Id);
            StaffMember old = s.Data.Staff.First(x => x.ClubId == club.Id && x.Role == StaffRole.Manager);
            int id = s.Data.Fixtures.Count == 0 ? 1 : s.Data.Fixtures.Max(f => f.Id) + 1;
            for (int i = 0; i < 6; i++)
            {
                s.Data.Fixtures.Add(new Fixture { Id = id++, HomeClubId = club.Id, AwayClubId = other.Id, Date = s.Data.Today.AddDays(-30 + i), HomeGoals = 0, AwayGoals = 2, CompetitionId = 1 });
            }

            s.TestAiManagersMonth();
            Assert.That(old.ClubId, Is.Null, "el técnico anterior queda libre");
            CoachVacancy vacancy = s.VacancyOf(club.Id);
            Assert.That(vacancy, Is.Not.Null, "el club queda sin técnico");
            Assert.That(vacancy.Previous, Is.EqualTo(old.Name));
            Assert.That(s.Inbox.Items.Any(n => n.Key == "news.dt_vacant"), Is.True);
            vacancy.Until = s.Data.Today;
            s.TestCoachMarketDay();
            StaffMember now = s.Data.Staff.First(x => x.ClubId == club.Id && x.Role == StaffRole.Manager);
            Assert.That(now.Id, Is.Not.EqualTo(old.Id));
            Assert.That(s.VacancyOf(club.Id), Is.Null);
            Assert.That(s.Inbox.Items.Any(n => n.Key == "news.dt_hired"), Is.True);
        }

        [Test]
        public void AGoodRun_KeepsTheManager()
        {
            CareerSession s = CareerSessionTests.NewCareer(125);
            s.Config.Career.AiWorld.SackChance = 1f;
            foreach (Club c in s.Data.Clubs.Where(c => c.Id != s.Data.UserClubId && s.VacancyOf(c.Id) == null))
            {
                Assert.That(s.Data.Staff.Count(x => x.ClubId == c.Id && x.Role == StaffRole.Manager), Is.EqualTo(1));
            }

            var before = s.Data.Staff.Where(x => x.Role == StaffRole.Manager).ToDictionary(x => x.Id, x => x.ClubId);
            s.TestAiManagersMonth(); // sin partidos jugados no hay racha que juzgar
            Assert.That(s.Data.Staff.Where(x => x.Role == StaffRole.Manager).All(x => before[x.Id] == x.ClubId), Is.True);
        }
    }
}
