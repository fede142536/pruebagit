using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Domain;
using Football.Core.Management;
using Football.Core.MatchCore;

namespace Football.Core.Career
{
    /// <summary>Qué le pasa a un club que vive con la caja en rojo (vive en <c>career.json</c>). Los plazos son semanas seguidas en rojo.</summary>
    [Serializable]
    public sealed class DebtConfig
    {
        /// <summary>Semana en la que se atrasan los sueldos, llega la inhibición para fichar, se descuentan puntos, los acreedores fuerzan una venta y la directiva echa al técnico.</summary>
        public int WagesWeek = 3, BanWeek = 5, PointsWeek = 8, SaleWeek = 11, SackWeek = 18;
        /// <summary>Puntos de cada descuento, cada cuántas semanas se repite y tope por temporada.</summary>
        public int Points = 3, PointsEvery = 6, MaxPoints = 9;
        /// <summary>Cada cuántas semanas se repite la venta forzada, y parte del valor que se cobra: se malvende.</summary>
        public int SaleEvery = 4;
        /// <summary>Parte del valor del jugador que deja una venta forzada.</summary>
        public float SaleShare = 0.6f;
        /// <summary>Con una deuda de más de estos meses de sueldos, cada semana cuenta doble.</summary>
        public float DeepMonths = 3f;
        /// <summary>Popularidad que se pierde al entrar en rojo y cada semana que se sigue así.</summary>
        public float FirstPopularity = 4f, WeeklyPopularity = 1.5f;
        /// <summary>Ánimo que pierde cada jugador por semana con los sueldos atrasados.</summary>
        public float UnpaidMorale = 3f;
        /// <summary>Semanas que se borran del contador por cada semana con la caja al día.</summary>
        public int Recovery = 2;
        /// <summary>Semana en la que un club de la computadora acuerda con sus acreedores (concurso) y arranca de cero, sin plata para fichar.</summary>
        public int SettleWeek = 16;
        /// <summary>Prestigio que pierde el técnico al que echan por las cuentas.</summary>
        public float SackReputation = 12f;
    }

    /// <summary>Hasta dónde llegó un club con sus deudas, de menos a más grave.</summary>
    public enum DebtStage
    {
        /// <summary>Al día.</summary>
        None,
        /// <summary>En rojo: la directiva avisó.</summary>
        Warned,
        /// <summary>Se atrasaron los sueldos.</summary>
        UnpaidWages,
        /// <summary>Inhibido: no puede sumar jugadores.</summary>
        Banned,
        /// <summary>Con descuento de puntos.</summary>
        Points,
        /// <summary>Los acreedores venden jugadores.</summary>
        ForcedSales,
        /// <summary>La directiva echa al técnico.</summary>
        Sacked
    }

    // Consecuencias de administrar mal un club (D-364): mientras la caja siga en rojo, cada semana acerca a la próxima. Se guarda en OperationsState.Blobs.
    public sealed partial class CareerSession
    {
        private const string DebtsKey = "debts", PenaltiesKey = "point_penalties";
        private const char Row = ';', Cell = '|';
        private Dictionary<int, (int Weeks, int Fines, int LastSale)> _debts;
        private List<(int Competition, int Club, int Points)> _penalties;

        private DebtConfig DebtCfg => _cfg.Career.Debt;

        private Dictionary<int, (int Weeks, int Fines, int LastSale)> Debts => _debts ??= Rows(DebtsKey).ToDictionary(r => r[0], r => (r[1], r[2], r[3]));

        private List<(int Competition, int Club, int Points)> Penalties => _penalties ??= Rows(PenaltiesKey).Select(r => (r[0], r[1], r[2])).ToList();

        private IEnumerable<int[]> Rows(string key) => !Data.Ops.Blobs.TryGetValue(key, out string text) || text.Length == 0 ? Enumerable.Empty<int[]>()
            : text.Split(Row).Select(r => r.Split(Cell).Select(x => int.Parse(x, Inv)).ToArray());

        private void SaveDebts()
        {
            Data.Ops.Blobs[DebtsKey] = string.Join(Row.ToString(), Debts.OrderBy(d => d.Key).Select(d => string.Join(Cell.ToString(), Num(d.Key), Num(d.Value.Weeks), Num(d.Value.Fines), Num(d.Value.LastSale))));
            Data.Ops.Blobs[PenaltiesKey] = string.Join(Row.ToString(), Penalties.Select(p => string.Join(Cell.ToString(), Num(p.Competition), Num(p.Club), Num(p.Points))));
        }

        /// <summary>Semanas que un club lleva en rojo.</summary>
        /// <param name="clubId">Club.</param>
        public int DebtWeeks(int clubId) => Debts.TryGetValue(clubId, out (int Weeks, int Fines, int LastSale) d) ? d.Weeks : 0;

        /// <summary>Hasta dónde llegaron las consecuencias de un club que sigue en rojo.</summary>
        /// <param name="clubId">Club.</param>
        public DebtStage DebtOf(int clubId)
        {
            if (Data.TournamentOnly || !Data.Finances.TryGetValue(clubId, out ClubFinances f) || f.Cash >= 0)
            {
                return DebtStage.None;
            }

            int weeks = DebtWeeks(clubId);
            DebtConfig c = DebtCfg;
            return weeks <= 0 ? DebtStage.None : weeks < c.WagesWeek ? DebtStage.Warned : weeks < c.BanWeek ? DebtStage.UnpaidWages : weeks < c.PointsWeek ? DebtStage.Banned
                : weeks < c.SaleWeek ? DebtStage.Points : weeks < c.SackWeek ? DebtStage.ForcedSales : DebtStage.Sacked;
        }

        /// <summary>Semanas que faltan para la próxima consecuencia del club del usuario.</summary>
        public int WeeksToNextDebtStage()
        {
            int weeks = DebtWeeks(Data.UserClubId);
            DebtConfig c = DebtCfg;
            foreach (int week in new[] { c.WagesWeek, c.BanWeek, c.PointsWeek, c.SaleWeek, c.SackWeek })
            {
                if (weeks < week)
                {
                    return week - weeks;
                }
            }

            return 0;
        }

        /// <summary>El club está inhibido por sus deudas: no puede sumar jugadores hasta ponerse al día.</summary>
        /// <param name="clubId">Club.</param>
        public bool IsBannedFromSigning(int clubId) => DebtOf(clubId) >= DebtStage.Banned;

        /// <summary>Puntos que le descontaron a un club en la temporada en curso.</summary>
        /// <param name="clubId">Club.</param>
        public int PointsDeducted(int clubId) => Penalties.Where(p => p.Club == clubId && p.Competition / 10 == Data.Season).Sum(p => p.Points);

        /// <summary>A algún club le descontaron puntos esta temporada.</summary>
        public bool HasDeductions => Penalties.Any(p => p.Competition / 10 == Data.Season);

        // Los descuentos entran en la tabla del torneo, en la anual y en los promedios, que salen todas de los mismos partidos.
        private void ApplyPenalties(Football.Core.Competitions.LeagueTable table, List<Fixture> all)
        {
            if (Penalties.Count == 0)
            {
                return;
            }

            var competitions = new HashSet<int>(all.Select(f => f.CompetitionId));
            foreach ((int competition, int club, int points) in Penalties)
            {
                if (competitions.Contains(competition))
                {
                    table.Deduct(club, points);
                }
            }
        }

        /// <summary>Cada lunes: se cuentan las semanas en rojo de cada club y llegan las consecuencias.</summary>
        private void DebtWeek()
        {
            if (Data.TournamentOnly)
            {
                return;
            }

            foreach (Club club in Data.Clubs.OrderBy(c => c.Id).ToList())
            {
                ClubFinances f = Data.Finances[club.Id];
                bool user = club.Id == Data.UserClubId;
                (int weeks, int fines, int lastSale) = Debts.TryGetValue(club.Id, out (int, int, int) known) ? known : (0, 0, 0);
                if (f.Cash >= 0)
                {
                    if (weeks > 0)
                    {
                        PayOff(user, weeks, fines, lastSale, club.Id);
                    }

                    continue;
                }

                int before = weeks;
                weeks += -f.Cash > WeeklyWages(club.Id) * (double)(DebtCfg.DeepMonths * WeeksPerMonth) ? 2 : 1;
                Debts[club.Id] = (weeks, fines, lastSale);
                int due = weeks < DebtCfg.PointsWeek ? 0 : 1 + (weeks - DebtCfg.PointsWeek) / DebtCfg.PointsEvery;
                if (due > fines && Fine(club, user))
                {
                    Debts[club.Id] = (weeks, fines + 1, lastSale);
                }

                if (user)
                {
                    UserDebtWeek(before, weeks);
                }
                else if (weeks >= DebtCfg.BanWeek)
                {
                    AiCutsCosts(club, before < DebtCfg.BanWeek);
                    if (weeks >= DebtCfg.SettleWeek)
                    {
                        f.Cash = f.TransferBudget = club.TransferBudget = 0;
                        Debts.Remove(club.Id);
                    }
                }
            }

            SaveDebts();
        }

        // Un club de la computadora inhibido hace lo que haría un dirigente: baja sueldos y vende hasta salir del rojo.
        private void AiCutsCosts(Club club, bool first)
        {
            ClubFinances f = Data.Finances[club.Id];
            if (first && f.Ledger.Count > 0 && f.Ledger[0].Date <= Data.Today.AddYears(-1))
            {
                BalanceAiBudget(club);
            }

            SellInARush(club.Id);
        }

        private void PayOff(bool user, int weeks, int fines, int lastSale, int clubId)
        {
            if (user && weeks >= DebtCfg.BanWeek && weeks - DebtCfg.Recovery < DebtCfg.BanWeek)
            {
                _inbox.Post("news.debt_cleared");
            }

            weeks -= DebtCfg.Recovery;
            if (weeks <= 0)
            {
                Debts.Remove(clubId);
            }
            else
            {
                Debts[clubId] = (weeks, fines, lastSale); // pagar una semana y volver al rojo no borra los antecedentes
            }
        }

        // Descuenta puntos en el torneo de liga que está jugando; si está entre torneos, espera al próximo.
        private bool Fine(Club club, bool user)
        {
            Fixture next = SeasonFixtures().Where(f => !f.IsPlayed && IsLeague(f) && Involves(f, club.Id)).OrderBy(f => f.Date).FirstOrDefault();
            if (next == null || PointsDeducted(club.Id) + DebtCfg.Points > DebtCfg.MaxPoints)
            {
                return false;
            }

            Penalties.Add((next.CompetitionId, club.Id, DebtCfg.Points));
            _inbox.Post(user ? "news.debt_points" : "news.debt_points_other", user ? Num(DebtCfg.Points) : club.Name, Num(DebtCfg.Points));
            return true;
        }

        private void UserDebtWeek(int before, int weeks)
        {
            DebtConfig c = DebtCfg;
            bool Reached(int week) => before < week && weeks >= week;
            Data.Manager.Popularity = Math.Max(0f, Data.Manager.Popularity - (before == 0 ? c.FirstPopularity : c.WeeklyPopularity));
            if (before == 0)
            {
                _inbox.Post("news.debt_warning", FormatMoney(-Data.Finances[Data.UserClubId].Cash), Num(c.BanWeek), Num(c.PointsWeek));
            }

            if (weeks >= c.WagesWeek)
            {
                foreach (Player p in Squad(Data.UserClubId))
                {
                    Moral(p.Id, -c.UnpaidMorale);
                }
            }

            if (Reached(c.WagesWeek))
            {
                _inbox.Post("news.debt_wages");
            }

            if (Reached(c.BanWeek))
            {
                _inbox.Post("news.debt_ban");
            }

            if (weeks >= c.SaleWeek && TransferWindowOpen)
            {
                SellInARush(Data.UserClubId);
            }

            if (weeks >= c.SackWeek && !Data.Manager.Sacked)
            {
                Data.Manager.Sacked = true;
                _inbox.Post("news.debt_sacked", Data.Club(Data.UserClubId).Name);
                _inbox.Post("news.manager_sacked", Data.Club(Data.UserClubId).Name);
                OnSacked(c.SackReputation);
                return;
            }

            CheckBoardWarning();
            CheckSack();
        }

        private void SellInARush(int clubId)
        {
            (int weeks, int fines, int lastSale) = Debts[clubId];
            if (TransferWindowOpen && (lastSale == 0 || weeks - lastSale >= DebtCfg.SaleEvery) && ForceSale(clubId))
            {
                Debts[clubId] = (weeks, fines, weeks);
            }
        }

        // Los acreedores eligen: el jugador más caro que alguien pueda pagar, malvendido. Nunca deja el plantel sin gente ni sin arqueros.
        private bool ForceSale(int clubId)
        {
            bool user = clubId == Data.UserClubId;
            List<Player> squad = Squad(clubId);
            if (squad.Count <= (user ? _cfg.Career.Release.MinSquad : _cfg.Career.MinAiSquadSize))
            {
                return false;
            }

            bool fewKeepers = squad.Count(p => p.Position == Position.Goalkeeper) <= _cfg.Career.MinAiGoalkeepers;
            foreach (Player p in squad.Where(p => p.Contract != null && AgreedDealOf(p.Id) == null && LoanOf(p.Id) == null && !_preContracts.ContainsKey(p.Id) && !(fewKeepers && p.Position == Position.Goalkeeper))
                .OrderByDescending(p => _market.Value(p, Data.Today)).ThenBy(p => p.Id).Take(World.Shortlist))
            {
                long fee = Rounded(_market.Value(p, Data.Today) * (double)DebtCfg.SaleShare);
                List<Club> buyers = Data.Clubs.Where(c => c.Id != Data.UserClubId && c.Id != clubId && !IsBannedFromSigning(c.Id) && FreeBudget(c.Id) >= fee && Squad(c.Id).Count < _cfg.Career.MaxAiSquadSize
                    && !WouldBreakForeignQuota(p, c.Id)).Concat(AbroadBuyers(p)).OrderBy(c => c.Id).ToList();
                if (buyers.Count == 0)
                {
                    continue;
                }

                Club buyer = buyers[_dayRng.NextInt(0, buyers.Count)];
                _offers.RemoveAll(o => o.Offer.PlayerId == p.Id);
                Transfer(new TransferOffer { PlayerId = p.Id, BuyerClubId = buyer.Id, SellerClubId = clubId, Fee = fee });
                p.Contract.ExpiresOn = ContractEnd(World.ContractYears);
                if (user)
                {
                    _inbox.Post("news.debt_sale", FullName(p), buyer.Name, FormatMoney(fee));
                }
                else if (PlayerRatings.Overall(p.Attributes, p.Position) >= World.NewsMinOverall)
                {
                    _inbox.Post("news.ai_deal", FullName(p), Data.Club(clubId).Name, buyer.Name, FormatMoney(fee));
                }

                return true;
            }

            return false;
        }

        // El que llega a un club endeudado hereda la caja, pero no los plazos del anterior.
        private void ForgiveDebts(int clubId)
        {
            if (Debts.Remove(clubId))
            {
                SaveDebts();
            }
        }

        internal void TestDebtWeek() => DebtWeek();
    }
}
