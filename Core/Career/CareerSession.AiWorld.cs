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

        /// <summary>Cada lunes con la ventana abierta: unos pocos clubes de la computadora fichan a jugadores de otros clubes de la computadora.</summary>
        private void AiTransfersWeek()
        {
            if (!TransferWindowOpen)
            {
                return;
            }

            int deals = 0;
            List<Club> buyers = Data.Clubs.Where(c => c.Id != Data.UserClubId && Data.Finances[c.Id].TransferBudget > 0).OrderBy(c => c.Id).ToList();
            for (int attempt = 0; attempt < World.AttemptsPerWeek && deals < World.DealsPerWeek && buyers.Count > 0; attempt++)
            {
                Club buyer = buyers[_dayRng.NextInt(0, buyers.Count)];
                if (TryAiDeal(buyer))
                {
                    deals++;
                }
            }
        }

        private bool TryAiDeal(Club buyer)
        {
            CareerConfig cc = _cfg.Career;
            List<Player> squad = Squad(buyer.Id);
            if (squad.Count >= cc.MaxAiSquadSize || squad.Count == 0)
            {
                return false;
            }

            float level = (float)squad.Select(p => (double)PlayerRatings.Overall(p.Attributes, p.Position)).OrderByDescending(x => x).Take(World.LevelSample).Average();
            long budget = Data.Finances[buyer.Id].TransferBudget;
            List<Player> candidates = Data.Players.Values
                .Where(p => p.ClubId.HasValue && p.ClubId != Data.UserClubId && p.ClubId != buyer.Id && p.Contract != null && !_preContracts.ContainsKey(p.Id) && !IsInReserve(p.Id) && LoanOf(p.Id) == null
                            && p.AgeOn(Data.Today) <= World.MaxAge && Data.Conditions[p.Id].InjuryDays <= 0)
                .Where(p => PlayerRatings.Overall(p.Attributes, p.Position) >= level - World.BelowLevel && PlayerRatings.Overall(p.Attributes, p.Position) <= level + World.AboveLevel)
                .Where(p => _market.Value(p, Data.Today) * (double)World.FeeMax <= budget)
                .OrderByDescending(p => PlayerRatings.Overall(p.Attributes, p.Position)).ThenBy(p => p.Id).Take(World.Shortlist).ToList();
            while (candidates.Count > 0)
            {
                Player target = candidates[_dayRng.NextInt(0, candidates.Count)];
                candidates.Remove(target);
                int sellerId = target.ClubId.Value;
                List<Player> sellerSquad = Squad(sellerId);
                bool lastKeeper = target.Position == Position.Goalkeeper && sellerSquad.Count(x => x.Position == Position.Goalkeeper) <= cc.MinAiGoalkeepers;
                if (sellerSquad.Count <= cc.MinAiSquadSize || lastKeeper || WouldBreakForeignQuota(target, buyer.Id))
                {
                    continue;
                }

                float factor = World.FeeMin + (World.FeeMax - World.FeeMin) * (float)_dayRng.NextDouble();
                long fee = (long)(_market.Value(target, Data.Today) * (double)factor);
                if (fee > budget)
                {
                    continue;
                }

                CompleteAiDeal(target, buyer, sellerId, fee);
                return true;
            }

            return false;
        }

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

        /// <summary>El primer lunes de cada mes: los técnicos de la computadora con una racha muy mala pueden ser despedidos y reemplazados.</summary>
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

                ReplaceAiManager(club, manager);
                sacked++;
            }
        }

        /// <summary>
        /// Al cerrar la temporada, cada club de la computadora acomoda sus cuentas: lleva los sueldos hacia una parte de lo que ingresó (los que tienen
        /// mucha caja pagan más; los que están en deuda renegocian y bajan) y separa de la caja el presupuesto de fichajes del año.
        /// </summary>
        private void BalanceAiBudgets()
        {
            CareerConfig cc = _cfg.Career;
            foreach (Club club in Data.Clubs.Where(c => c.Id != Data.UserClubId))
            {
                ClubFinances f = Data.Finances[club.Id];
                double income = f.CurrentIncome(Data.Today.AddYears(-1)) * (1.0 - _finance.OperatingShare(f)), wages = WeeklyWages(club.Id) * (double)WeeksPerYear;
                if (income <= 0 || wages <= 0)
                {
                    continue;
                }

                float share = f.Cash < 0 ? cc.AiDebtWageShare : f.Cash > income ? cc.AiRichWageShare : cc.AiWageShare;
                double scale = Math.Min(cc.AiMaxWageRise, Math.Max(f.Cash < 0 ? cc.AiMaxWageCut : 1.0, income * share / wages));
                foreach (Player p in FullRoster(club.Id).Where(p => p.Contract != null))
                {
                    p.Contract.WeeklyWage = (long)(p.Contract.WeeklyWage * scale);
                }

                f.TransferBudget = Math.Max(0L, (long)(f.Cash * (double)cc.TransferBudgetShare));
                club.TransferBudget = f.TransferBudget;
                f.WeeklyWageBudget = Math.Max(f.WeeklyWageBudget, (long)(WeeklyWages(club.Id) * (double)cc.WageBudgetMargin));
            }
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

        private void ReplaceAiManager(Club club, StaffMember old)
        {
            StaffMember next = Data.Staff.Where(s => !s.ClubId.HasValue && s.Role == StaffRole.Manager).OrderByDescending(s => s.Ability).ThenBy(s => s.Id).FirstOrDefault();
            old.ClubId = null;
            if (next == null)
            {
                int id = Math.Max(Data.Staff.Count == 0 ? 1 : Data.Staff.Max(s => s.Id) + 1, _history.NextStaffId);
                _history.NextStaffId = id + 1;
                int ability = Math.Max(1, Math.Min(20, old.Ability + _dayRng.NextInt(-World.NewAbilitySpread, World.NewAbilitySpread + 1)));
                next = new StaffMember
                {
                    Id = id, Role = StaffRole.Manager, Ability = ability, WeeklyWage = ability * _cfg.Career.StaffWagePerAbility, Name = StaffNames[(id * 5) % StaffNames.Length]
                };
                Data.Staff.Add(next);
            }

            next.ClubId = club.Id;
            EnsureIdentities();
            AssignIdentities(new[] { club.Id }, null); // el DT nuevo arma el equipo según el plantel que encuentra
            _inbox.Post("news.ai_sacked", club.Name, old.Name, next.Name);
        }

        internal void TestAiTransfersWeek() => AiTransfersWeek();

        internal void TestAiManagersMonth() => AiManagersMonth();
    }
}
