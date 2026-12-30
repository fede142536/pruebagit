using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Domain;
using Football.Core.Management;

namespace Football.Core.Career
{
    // Clubes con vida propia: durante la ventana de pases los clubes de la computadora se compran jugadores entre sí (con su presupuesto de fichajes), y cada mes echan al
    // técnico si el equipo viene mal. No cambia el formato de partida: los traspasos reutilizan Transfer() y los técnicos son el personal ya guardado.
    public sealed partial class CareerSession
    {
        private AiWorldConfig World => _cfg.Career.AiWorld;

        // Lo que un club mira de su plantel para comprar y vender: los jugadores de mejor a peor y su nivel.
        private sealed class SquadStanding
        {
            public List<Player> Ranked;
            public float[] Ratings;
            public float Level;

            // Cuántos de la misma línea están por encima de una media.
            public int Better(PitchLine line, float rating)
            {
                int n = 0;
                for (int i = 0; i < Ratings.Length && Ratings[i] > rating; i++)
                {
                    n += PlayerRatings.LineOf(Ranked[i].Position) == line ? 1 : 0;
                }

                return n;
            }
        }

        private SquadStanding StandingOf(IEnumerable<Player> squad)
        {
            List<(Player Player, float Rating)> rated = squad.Select(p => (Player: p, Rating: PlayerRatings.Overall(p.Attributes, p.Position)))
                .OrderByDescending(x => x.Rating).ThenBy(x => x.Player.Id).ToList();
            return new SquadStanding
            {
                Ranked = rated.Select(x => x.Player).ToList(), Ratings = rated.Select(x => x.Rating).ToArray(),
                Level = rated.Count == 0 ? 0f : rated.Take(World.LevelSample).Average(x => x.Rating)
            };
        }

        /// <summary>Cada lunes con la ventana abierta: unos pocos clubes de la computadora fichan a jugadores de otros clubes de la computadora.</summary>
        private void AiTransfersWeek()
        {
            if (!TransferWindowOpen)
            {
                return;
            }

            int deals = 0;
            List<Club> buyers = Data.Clubs.Where(c => c.Id != Data.UserClubId && Data.Finances[c.Id].TransferBudget > 0 && !IsBannedFromSigning(c.Id)).OrderBy(c => c.Id).ToList();
            if (buyers.Count == 0)
            {
                return;
            }

            Dictionary<int, SquadStanding> squads = Data.Players.Values.Where(p => p.ClubId > 0 && p.ClubId != Data.UserClubId && !IsInReserve(p.Id))
                .GroupBy(p => p.ClubId.Value).ToDictionary(g => g.Key, StandingOf);
            HashSet<int> settling = SettlingPlayers();
            for (int attempt = 0; attempt < World.AttemptsPerWeek && deals < World.DealsPerWeek; attempt++)
            {
                Club buyer = buyers[_dayRng.NextInt(0, buyers.Count)];
                if (TryAiDeal(buyer, squads, settling, out int sellerId))
                {
                    squads[buyer.Id] = StandingOf(Squad(buyer.Id));
                    squads[sellerId] = StandingOf(Squad(sellerId));
                    deals++;
                }
            }
        }

        /// <summary>
        /// Cada lunes, los clubes de la computadora fichan a unos pocos jugadores libres que les sirven: el libre firma con el mejor de los clubes en los que entraría en la
        /// rotación. Con el plantel o el presupuesto de sueldos completo, el club solo lo toma si deja ir a uno peor de la misma línea. Son pocos por semana, para que el
        /// usuario también tenga tiempo de llegar.
        /// </summary>
        private void AiFreeSigningsWeek()
        {
            List<Player> free = Data.TournamentOnly || World.FreeSigningsPerWeek <= 0 ? new List<Player>()
                : FreeAgentsByRating().Where(p => p.AgeOn(Data.Today) <= World.MaxAge).Take(World.FreeShortlist).ToList();
            if (free.Count == 0)
            {
                return;
            }

            Dictionary<int, SquadStanding> squads = Data.Players.Values.Where(p => p.ClubId > 0 && p.ClubId != Data.UserClubId && !IsInReserve(p.Id))
                .GroupBy(p => p.ClubId.Value).ToDictionary(g => g.Key, StandingOf);
            HashSet<int> settling = SettlingPlayers();
            var room = new Dictionary<int, double>(); // cuánto sueldo semanal más puede sumar cada club (se calcula solo si hace falta)
            int signed = 0;
            foreach (Player p in free)
            {
                float rating = PlayerRatings.Overall(p.Attributes, p.Position);
                PitchLine line = PlayerRatings.LineOf(p.Position);
                foreach (KeyValuePair<int, SquadStanding> club in squads.OrderByDescending(c => c.Value.Level).ThenBy(c => c.Key))
                {
                    if (rating < club.Value.Level - World.FreeBelowLevel || club.Value.Better(line, rating) >= World.StartersPerLine[(int)line] + World.FreeBackups[(int)line]
                        || WouldBreakForeignQuota(p, club.Key) || IsForeign(p) && WaitsForAForeigner(club.Key))
                    {
                        continue;
                    }

                    if (!room.TryGetValue(club.Key, out double left))
                    {
                        room[club.Key] = left = WageRoom(club.Key);
                    }

                    long wage = AiFreeWage(p);
                    Player leaving = club.Value.Ranked.Count < World.FreeSquadMax && wage <= left ? null : LeastUseful(club.Value, line, settling);
                    if (leaving != null ? rating < Projection(leaving) + World.SwapGain || wage > left + leaving.Contract.WeeklyWage : wage > left || club.Value.Ranked.Count >= World.FreeSquadMax)
                    {
                        continue;
                    }

                    if (leaving != null)
                    {
                        Release(leaving);
                    }

                    SignForAiClub(p, club.Key);
                    squads[club.Key] = StandingOf(Squad(club.Key));
                    room.Remove(club.Key);
                    signed++;
                    if (IsOnShortlist(p.Id))
                    {
                        _inbox.Post("news.target_sold", FullName(p), Data.Club(club.Key).Name);
                        RemoveFromShortlist(p.Id);
                    }

                    break;
                }

                if (signed >= World.FreeSigningsPerWeek)
                {
                    return;
                }
            }
        }

        // Un club que le ofertó al usuario por un extranjero le guarda el lugar mientras la oferta sigue en la mesa.
        private bool WaitsForAForeigner(int clubId) => _offers.Any(o => o.Offer.BuyerClubId == clubId && Data.Players.TryGetValue(o.Offer.PlayerId, out Player p) && IsForeign(p));

        // Los que llegaron a su club hace poco: ni se venden ni se dejan ir.
        private HashSet<int> SettlingPlayers() =>
            new HashSet<int>(_transferLog.Where(t => t.BuyerClubId != 0 && (Data.Today - t.Date).TotalDays < World.SettleDays).Select(t => t.PlayerId));

        // El que menos aporta de una línea, contando lo que puede llegar a ser; null si no hay ninguno que el club pueda dejar ir.
        private Player LeastUseful(SquadStanding squad, PitchLine line, HashSet<int> settling) =>
            squad.Ranked.Where(p => PlayerRatings.LineOf(p.Position) == line && p.Contract != null && !settling.Contains(p.Id) && AgreedDealOf(p.Id) == null && LoanOf(p.Id) == null && !_preContracts.ContainsKey(p.Id))
                .OrderBy(Projection).ThenBy(p => p.Id).FirstOrDefault();

        // Lo que vale un jugador para el plantel: su media o, si todavía crece, el punto medio entre su media y su techo.
        private float Projection(Player p)
        {
            float rating = PlayerRatings.Overall(p.Attributes, p.Position);
            return p.AgeOn(Data.Today) > _cfg.Career.DevMaxAge ? rating : Math.Max(rating, (rating + p.Potential) * 0.5f);
        }

        // Como el usuario, un club solo suma un sueldo si entra en su presupuesto; además tiene que poder pagarlo con lo que ingresa y no estar en deuda.
        private double WageRoom(int clubId)
        {
            ClubFinances f = Data.Finances[clubId];
            if (f.Cash <= 0)
            {
                return 0.0;
            }

            // En el primer año de la partida todavía no hay un año de ingresos para comparar: vale solo el presupuesto.
            bool fullYear = f.Ledger.Count > 0 && f.Ledger[0].Date <= Data.Today.AddYears(-1);
            double limit = fullYear ? Math.Min(f.WeeklyWageBudget, IncomeForWages(f) * _cfg.Career.AiWageShare / WeeksPerYear) : f.WeeklyWageBudget;
            return Math.Max(0.0, limit - WeeklyWages(clubId));
        }

        // Lo que ingresó un club en el último año, descontado el costo de funcionar.
        private double IncomeForWages(ClubFinances f) => f.CurrentIncome(Data.Today.AddYears(-1)) * (1.0 - _finance.OperatingShare(f));

        private bool TryAiDeal(Club buyer, Dictionary<int, SquadStanding> squads, HashSet<int> settling, out int sellerId)
        {
            CareerConfig cc = _cfg.Career;
            sellerId = 0;
            if (!squads.TryGetValue(buyer.Id, out SquadStanding squad) || squad.Ranked.Count >= cc.MaxAiSquadSize)
            {
                return false;
            }

            long budget = Data.Finances[buyer.Id].TransferBudget;
            var candidates = new List<(Player Player, int SellerId, float Rating, float Premium)>();
            foreach (KeyValuePair<int, SquadStanding> club in squads.Where(c => c.Key != buyer.Id && Data.Finances.ContainsKey(c.Key) && c.Value.Ranked.Count > cc.MinAiSquadSize))
            {
                bool shortOfKeepers = club.Value.Ranked.Count(p => p.Position == Position.Goalkeeper) <= cc.MinAiGoalkeepers;
                for (int rank = 0; rank < club.Value.Ranked.Count; rank++)
                {
                    Player p = club.Value.Ranked[rank];
                    float rating = club.Value.Ratings[rank], premium = SellingPremium(rank);
                    if (rating >= squad.Level - World.BelowLevel && rating <= squad.Level + World.AboveLevel && !(shortOfKeepers && p.Position == Position.Goalkeeper)
                        && !settling.Contains(p.Id) && WouldLeaveFor(squad.Level, club.Value.Level, rank) && ImprovesTheEleven(squad, p, rating) && CanBeSoldByAi(p)
                        && _market.Value(p, Data.Today) * (double)(World.FeeMax * premium) <= budget)
                    {
                        candidates.Add((p, club.Key, rating, premium));
                    }
                }
            }

            candidates = candidates.OrderByDescending(c => c.Rating).ThenBy(c => c.Player.Id).Take(World.Shortlist).ToList();
            while (candidates.Count > 0)
            {
                (Player target, int seller, float _, float premium) = candidates[_dayRng.NextInt(0, candidates.Count)];
                candidates.RemoveAll(c => c.Player == target);
                if (WouldBreakForeignQuota(target, buyer.Id))
                {
                    continue;
                }

                float factor = (World.FeeMin + (World.FeeMax - World.FeeMin) * (float)_dayRng.NextDouble()) * premium;
                CompleteAiDeal(target, buyer, seller, (long)(_market.Value(target, Data.Today) * (double)factor));
                sellerId = seller;
                return true;
            }

            return false;
        }

        // El que vende cuida a los suyos: por una figura pide mucho más que por un suplente.
        private float SellingPremium(int rank) => rank < World.StarRank ? World.StarFee : rank < World.StarterRank ? World.StarterFee : 1f;

        // Un titular no se va a un equipo bastante peor que el suyo; un suplente, sí: va a jugar.
        private bool WouldLeaveFor(float buyerLevel, float sellerLevel, int rank) => rank >= World.StarterRank || buyerLevel >= sellerLevel - World.StarterStepDown;

        // Nadie paga por un suplente: el que llega tiene que entrar entre los titulares de su línea.
        private bool ImprovesTheEleven(SquadStanding buyer, Player p, float rating)
        {
            PitchLine line = PlayerRatings.LineOf(p.Position);
            return buyer.Better(line, rating) < World.StartersPerLine[(int)line];
        }

        private bool CanBeSoldByAi(Player p) => p.Contract != null && !_preContracts.ContainsKey(p.Id) && LoanOf(p.Id) == null
            && p.AgeOn(Data.Today) <= World.MaxAge && Data.Conditions[p.Id].InjuryDays <= 0;

        private void CompleteAiDeal(Player p, Club buyer, int sellerId, long fee)
        {
            Transfer(new TransferOffer { PlayerId = p.Id, BuyerClubId = buyer.Id, SellerClubId = sellerId, Fee = fee });
            p.Contract.WeeklyWage = Math.Max(p.Contract.WeeklyWage, (long)(_market.WageDemand(p, PlayingTimePromise.Regular) * (double)_cfg.Career.FreeAgentWageFactor));
            p.Contract.ExpiresOn = ContractEnd(World.ContractYears + p.Id % 2);
            LeaveReserve(p.Id);
            if (IsOnShortlist(p.Id))
            {
                _inbox.Post("news.target_sold", FullName(p), buyer.Name);
                RemoveFromShortlist(p.Id);
            }

            if (PlayerRatings.Overall(p.Attributes, p.Position) >= World.NewsMinOverall)
            {
                _inbox.Post("news.ai_deal", FullName(p), Data.Club(sellerId).Name, buyer.Name, FormatMoney(fee));
            }
        }

        /// <summary>El primer lunes de cada mes: los técnicos de la computadora con una racha muy mala pueden ser despedidos; el club queda sin técnico unos días.</summary>
        private void AiManagersMonth()
        {
            int sacked = 0;
            foreach (Club club in Data.Clubs.Where(c => c.Id != Data.UserClubId).OrderBy(c => c.Id))
            {
                if (sacked >= World.MaxSacksPerMonth)
                {
                    return;
                }

                StaffMember manager = Data.Staff.FirstOrDefault(s => s.ClubId == club.Id && s.Role == StaffRole.Manager);
                if (manager == null || !(RecentPointsPerGame(club.Id, out int played) <= World.SackMaxPointsPerGame) || played < World.FormMatches)
                {
                    continue;
                }

                if (_dayRng.NextDouble() >= World.SackChance)
                {
                    continue;
                }

                DismissAiManager(club, manager, _dayRng.Fork("despido" + club.Id));
                sacked++;
            }
        }

        /// <summary>
        /// Al cerrar la temporada, cada club de la computadora acomoda sus cuentas: lleva los sueldos hacia una parte de lo que ingresó (los que tienen
        /// mucha caja pagan más; los que están en deuda renegocian y bajan) y separa de la caja el presupuesto de fichajes del año.
        /// </summary>
        private void BalanceAiBudgets()
        {
            foreach (Club club in Data.Clubs.Where(c => c.Id != Data.UserClubId))
            {
                BalanceAiBudget(club);
            }
        }

        private void BalanceAiBudget(Club club)
        {
            CareerConfig cc = _cfg.Career;
            ClubFinances f = Data.Finances[club.Id];
            double income = IncomeForWages(f), wages = WeeklyWages(club.Id) * (double)WeeksPerYear;
            if (income <= 0 || wages <= 0)
            {
                return;
            }

            float share = f.Cash < 0 ? cc.AiDebtWageShare : f.Cash > income ? cc.AiRichWageShare : cc.AiWageShare;
            double scale = Math.Min(cc.AiMaxWageRise, Math.Max(f.Cash < 0 ? cc.AiMaxWageCut : f.Cash > income ? 1.0 : cc.AiWageTrim, income * share / wages));
            foreach (Player p in FullRoster(club.Id).Where(p => p.Contract != null))
            {
                p.Contract.WeeklyWage = (long)(p.Contract.WeeklyWage * scale);
            }

            f.TransferBudget = Math.Max(0L, (long)(f.Cash * (double)cc.TransferBudgetShare));
            club.TransferBudget = f.TransferBudget;
            f.WeeklyWageBudget = Math.Max(f.WeeklyWageBudget, (long)(WeeklyWages(club.Id) * (double)cc.WageBudgetMargin));
        }

        private double RecentPointsPerGame(int clubId, out int played)
        {
            List<Fixture> last = Data.Fixtures.Where(f => f.IsPlayed && Involves(f, clubId)).OrderByDescending(f => f.Date).ThenByDescending(f => f.Id).Take(World.FormMatches).ToList();
            played = last.Count;
            int points = 0;
            foreach (Fixture f in last)
            {
                int mine = f.HomeClubId == clubId ? f.HomeGoals.Value : f.AwayGoals.Value, theirs = f.HomeClubId == clubId ? f.AwayGoals.Value : f.HomeGoals.Value;
                points += mine > theirs ? 3 : mine == theirs ? 1 : 0;
            }

            return played == 0 ? 3.0 : points / (double)played;
        }

        internal void TestAiTransfersWeek() => AiTransfersWeek();

        internal void TestAiFreeSigningsWeek() => AiFreeSigningsWeek();

        internal void TestRefillAiSquads() => RefillAiSquads();

        internal void TestReleaseSurplusPlayers() => ReleaseSurplusPlayers();

        internal void TestAiManagersMonth() => AiManagersMonth();
    }
}
