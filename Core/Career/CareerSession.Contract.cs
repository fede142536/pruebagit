using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.Management;

namespace Football.Core.Career
{
    /// <summary>Lo que un club le exige al DT para seguir en el cargo.</summary>
    public sealed class ClubDemand
    {
        /// <summary>De qué se trata: puesto en la tabla, ascender o no descender.</summary>
        public ObjectiveCategory Category;
        /// <summary>Puesto máximo en la tabla (solo para <see cref="ObjectiveCategory.NationalSuccess"/>).</summary>
        public int Place;

        /// <summary>Forma de guardarla.</summary>
        public string ToText() => ((int)Category).ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + Place.ToString(System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>Lee una exigencia guardada.</summary>
        /// <param name="text">Texto de <see cref="ToText"/>.</param>
        public static ClubDemand FromText(string text)
        {
            string[] f = text.Split(':');
            return new ClubDemand
            {
                Category = (ObjectiveCategory)int.Parse(f[0], System.Globalization.CultureInfo.InvariantCulture), Place = int.Parse(f[1], System.Globalization.CultureInfo.InvariantCulture)
            };
        }

        /// <summary>Dice lo mismo que otra.</summary>
        /// <param name="other">Otra exigencia.</param>
        public bool Same(ClubDemand other) => other != null && other.Category == Category && other.Place == Place;
    }

    /// <summary>Cómo viene el equipo que dirige el usuario respecto de lo que le exigen.</summary>
    public enum PerformanceLevel
    {
        /// <summary>Por debajo: solo llaman clubes más chicos.</summary>
        Below,
        /// <summary>Lo esperado: llaman clubes de su nivel.</summary>
        Expected,
        /// <summary>Por encima: llaman clubes más grandes.</summary>
        Above
    }

    /// <summary>Qué se le pide al club que mejore de su propuesta.</summary>
    public enum ContractAsk
    {
        /// <summary>Más sueldo.</summary>
        Pay,
        /// <summary>Más tiempo de contrato.</summary>
        Time,
        /// <summary>Menos exigencia.</summary>
        Demand
    }

    // El contrato del DT (D-339): cuánto dura (meses o años), qué exige el club según su categoría y qué pasa si no se cumple, y la renovación, que el DT acepta o no.
    // Se guarda con el resto del mercado de técnicos (SyncCoachMarket).
    public sealed partial class CareerSession
    {
        private const string ProposalKey = "dtproposal";
        private const int ContractFields = 8, FirstContractFields = 4;
        private const int June = 6, December = 12;
        private const float DaysPerMonth = 30.44f;
        private JobOffer _proposal;
        private float _lastPerformance; // cómo le iba en el último club

        /// <summary>Contrato que su propio club le ofrece y espera respuesta: el de comienzo de carrera o una renovación (null si no hay).</summary>
        public JobOffer Proposal => _proposal;

        /// <summary>Lo que el club exige esta temporada.</summary>
        public ClubDemand DemandNow => _contract.SeasonDemand != null && _contract.DemandSeason == Data.Season ? _contract.SeasonDemand : _contract.Demand;

        /// <summary>Meses entre hoy y una fecha, redondeados.</summary>
        /// <param name="end">Fecha.</param>
        public int MonthsUntil(DateTime end) => Math.Max(0, (int)Math.Round((end - Data.Today).TotalDays / DaysPerMonth));

        private static DateTime YearEnd(int year) => new DateTime(year, December, 31);

        private int DivisionOf(int clubId) => HasDivisions ? Data.Club(clubId).Division : 1;

        private List<BoardObjective> ObjectivesOf(int clubId)
        {
            int division = DivisionOf(clubId);
            return BoardExpectations.Generate(TierOf(clubId), Data.Clubs.Count(c => DivisionOf(c.Id) == division), _cfg.Career.Board, division);
        }

        private static void ApplyDemand(List<BoardObjective> list, ClubDemand demand)
        {
            BoardObjective o = list.Find(x => x.Category == demand.Category);
            if (o == null || (demand.Category == ObjectiveCategory.NationalSuccess && demand.Place <= 0))
            {
                return; // sin contrato (torneo) o de otra división: vale la de un club de esa jerarquía
            }

            if (demand.Category == ObjectiveCategory.NationalSuccess)
            {
                o.Target = demand.Place;
            }

            BoardExpectations.Require(list, o);
        }

        /// <summary>Lo que un club de esa jerarquía y división le exige a cualquier DT.</summary>
        /// <param name="clubId">Club.</param>
        public ClubDemand BaseDemand(int clubId)
        {
            BoardObjective o = ObjectivesOf(clubId).First(x => x.Required);
            return new ClubDemand { Category = o.Category, Place = o.Category == ObjectiveCategory.NationalSuccess ? (int)o.Target : 0 };
        }

        // Parte del campeonato que ya jugó el club (0 a 1).
        private float SeasonShare(int clubId)
        {
            List<Fixture> league = SeasonFixtures().Where(f => IsLeague(f) && Involves(f, clubId)).ToList();
            return league.Count == 0 ? 0f : league.Count(f => f.IsPlayed) / (float)league.Count;
        }

        /// <summary>
        /// La exigencia para quien llega con la temporada empezada: si toma a un equipo que viene por debajo de lo que el club pide, se le exige un puesto intermedio
        /// (más cerca del actual cuanto menos queda por jugar).
        /// </summary>
        private ClubDemand EasedDemand(int clubId, ClubDemand demand)
        {
            float share = SeasonShare(clubId);
            int place = LeaguePlace(clubId);
            if (share < MarketCfg.EaseFrom || place <= 0)
            {
                return demand;
            }

            int clubs = Data.Clubs.Count(c => DivisionOf(c.Id) == DivisionOf(clubId));
            if (demand.Category == ObjectiveCategory.Survival)
            {
                // Con el promedio en zona de descenso no se le puede cobrar lo que hicieron otros: que no termine peor de lo que lo agarró.
                bool safe = AveragesOrder(BuildAverages(), Data.Season).IndexOf(clubId) < clubs - _cfg.Career.RelegatedClubs;
                return safe ? demand : new ClubDemand { Category = ObjectiveCategory.NationalSuccess, Place = place };
            }

            int wanted = demand.Category == ObjectiveCategory.Promotion ? _cfg.Career.PromotedClubs : demand.Place;
            return place <= wanted ? demand
                : new ClubDemand { Category = ObjectiveCategory.NationalSuccess, Place = Math.Min(clubs, wanted + (int)Math.Ceiling((place - wanted) * share)) };
        }

        /// <summary>Lo que exigiría un club desde la temporada que viene: con el año empezado, lo que se afloja vale solo hasta que termina.</summary>
        /// <param name="clubId">Club.</param>
        /// <param name="demand">Lo que exige ahora.</param>
        public ClubDemand LaterDemand(int clubId, ClubDemand demand)
        {
            ClubDemand full = BaseDemand(clubId);
            return IsSofter(demand, full) && SeasonShare(clubId) >= MarketCfg.EaseFrom ? full : demand;
        }

        private static bool IsSofter(ClubDemand demand, ClubDemand full) =>
            demand.Category == ObjectiveCategory.NationalSuccess && (full.Category != demand.Category || demand.Place > full.Place);

        /// <summary>Los objetivos que un club le pondría al DT con esa exigencia: primero la excluyente y después los demás, que solo mueven la popularidad.</summary>
        /// <param name="clubId">Club.</param>
        /// <param name="demand">Lo que exige.</param>
        public List<BoardObjective> ObjectivesWith(int clubId, ClubDemand demand)
        {
            List<BoardObjective> list = ObjectivesOf(clubId);
            ApplyDemand(list, demand);
            return list;
        }

        // Fija la exigencia del contrato y, si hace falta, una más floja para lo que queda de esta temporada.
        private void SetDemand(ClubDemand demand)
        {
            ClubDemand now = IsSofter(demand, BaseDemand(Data.UserClubId)) ? demand : EasedDemand(Data.UserClubId, demand);
            _contract.Demand = LaterDemand(Data.UserClubId, demand);
            _contract.SeasonDemand = now.Same(_contract.Demand) ? null : now;
            _contract.DemandSeason = Data.Season;
        }

        /// <summary>Hasta cuándo ofrecería contrato un club: a prueba si el DT le queda chico, de un año si está a su altura y largo si le sobra cartel.</summary>
        private DateTime ProposedEnd(int clubId)
        {
            CoachMarketConfig mc = MarketCfg;
            float gap = Prestige - Data.Finances[clubId].Reputation;
            return ContractCut(mc.ContractMonths[gap < mc.ContractGap[0] ? 0 : gap < mc.ContractGap[1] ? 1 : 2]);
        }

        // El fin de junio o de diciembre más cercano a dentro de tantos meses, sin bajar del mínimo.
        private DateTime ContractCut(int months)
        {
            DateTime wanted = Data.Today.AddMonths(months), first = Data.Today.AddMonths(MarketCfg.MinContractMonths);
            return Enumerable.Range(Data.Today.Year, months / 12 + 3).SelectMany(y => new[] { new DateTime(y, June, 30), YearEnd(y) })
                .Where(d => d >= first).OrderBy(d => Math.Abs((d - wanted).TotalDays)).First();
        }

        // Carrera nueva: el club elegido hace su propuesta, nunca por menos de una temporada. Ya rige mientras se la mira (si no se contesta, vale así).
        private void OpenTheCareer()
        {
            int club = Data.UserClubId;
            var offer = new JobOffer { ClubId = club, Reason = JobOfferReason.Opening, WeeklyWage = WageAt(club), Demand = BaseDemand(club), Expires = Data.Today.AddDays(MarketCfg.RenewalGraceDays) };
            DateTime end = ProposedEnd(club), year = ContractCut(MarketCfg.ContractMonths[1]);
            offer.End = end > year ? end : year;
            SignContract(offer.WeeklyWage, offer.End, offer.Demand);
            _proposal = offer;
        }

        // ------------------------------------------------------------------ rendimiento

        /// <summary>Cuánto por encima (hasta 1) o por debajo (hasta −1) de lo exigido viene el equipo que dirige: su puesto y los últimos partidos. Sin club, cómo le iba en el último.</summary>
        public float Performance
        {
            get
            {
                if (!HasClub)
                {
                    return _lastPerformance;
                }

                int place = Data.TournamentOnly ? 0 : LeaguePlace(Data.UserClubId);
                CoachMarketConfig mc = MarketCfg;
                if (place <= 0)
                {
                    return Data.Manager.Sacked ? mc.StrugglingPerformance : 0f; // con la temporada nueva recién armada todavía no hay tabla
                }

                ClubDemand demand = DemandNow;
                int clubs = Data.Clubs.Count(c => DivisionOf(c.Id) == DivisionOf(Data.UserClubId));
                int wanted = demand.Category == ObjectiveCategory.Promotion ? _cfg.Career.PromotedClubs
                    : demand.Category == ObjectiveCategory.Survival ? clubs - _cfg.Career.RelegatedClubs - (int)mc.PerformancePlaces : demand.Place;
                float byPlace = MathUtil.Clamp((wanted - place) / mc.PerformancePlaces, -1f, 1f);
                float byForm = MathUtil.Clamp(((float)RecentPointsPerGame(Data.UserClubId, out _) - mc.PerformancePoints[0]) / mc.PerformancePoints[1], -1f, 1f);
                float value = byPlace * mc.PerformancePlaceWeight + byForm * (1f - mc.PerformancePlaceWeight);
                return Data.Manager.Sacked ? Math.Min(value, mc.StrugglingPerformance) : value; // al que echaron le fue mal, por poco que le haya faltado
            }
        }

        /// <summary>El rendimiento en tres escalones: es lo que se muestra y lo que decide si llaman clubes más grandes o más chicos.</summary>
        public PerformanceLevel PerformanceLevel => Performance <= MarketCfg.StrugglingPerformance ? PerformanceLevel.Below
            : Performance > MarketCfg.ShiningPerformance ? PerformanceLevel.Above : PerformanceLevel.Expected;

        // Cuántos puntos de reputación por encima del cartel del DT pueden tener los clubes que lo llaman: el rendimiento los acerca o los aleja.
        private float CallReach => MarketCfg.Reach + Performance * MarketCfg.PerformanceReach;

        // ------------------------------------------------------------------ si no se cumple

        // El objetivo excluyente no se cumplió.
        private static bool DemandFailed(IEnumerable<BoardObjective> objectives, BoardSnapshot s) => objectives.Any(o => o.Required && BoardExpectations.Progress(o, s) < 1f);

        /// <summary>La exigencia por la que lo echaron; null si sigue en el cargo o si fue por perder el apoyo de la directiva o de los socios.</summary>
        public ClubDemand SackedOver()
        {
            NewsItem why = !Data.Manager.Sacked ? null : _inbox.Chronological.LastOrDefault(n => n.Key == "news.manager_sacked" || IsDemandSack(n.Key));
            return why == null || !IsDemandSack(why.Key) ? null
                : new ClubDemand { Category = (ObjectiveCategory)int.Parse(why.Key.Substring(why.Key.LastIndexOf('_') + 1), Inv), Place = int.Parse(why.Args[1], Inv) };
        }

        private static bool IsDemandSack(string key) => key.StartsWith("news.dt_failed_", StringComparison.Ordinal) || key.StartsWith("news.dt_not_renewed_", StringComparison.Ordinal);

        /// <summary>Cierre de temporada sin cumplir lo que decía el contrato: despido, salvo que haya ganado un título ese año.</summary>
        private void AnswerForTheDemand()
        {
            if (Data.TournamentOnly || Data.Manager.Sacked || _cfg.Career.Board.FireThreshold <= 0f)
            {
                return;
            }

            if (TitlesWonThisSeason() > 0)
            {
                _inbox.Post("news.dt_spared", Data.Club(Data.UserClubId).Name);
                return;
            }

            FireForTheDemand(_contract.End <= YearEnd(Data.Season));
        }

        private void FireForTheDemand(bool expired)
        {
            Data.Manager.Sacked = true;
            PostDemand(expired ? "news.dt_not_renewed_" : "news.dt_failed_", DemandNow);
            OnSacked(expired ? MarketCfg.ReputationOnNotRenewed : _cfg.Career.Jobs.ReputationOnSack);
        }

        // Cada tipo de exigencia tiene su texto: «…_0» (puesto), «…_5» (ascenso) y «…_6» (permanencia).
        private void PostDemand(string key, ClubDemand demand) => _inbox.Post(key + (int)demand.Category, Data.Club(Data.UserClubId).Name, Num(demand.Place));

        /// <summary>El club cambió de división: la directiva exige lo que corresponde a la nueva.</summary>
        private void AdaptDemandToDivision(int before)
        {
            foreach (JobOffer o in _jobOffers)
            {
                o.Demand = BaseDemand(o.ClubId); // el que ofrece también pudo ascender o descender
            }

            if (!HasClub || Data.Manager.Sacked || UserDivision == before)
            {
                return;
            }

            _contract.Demand = BaseDemand(Data.UserClubId);
            _contract.SeasonDemand = null;
            if (_proposal != null)
            {
                _proposal.Demand = _contract.Demand;
            }

            PostDemand("news.dt_demand_", _contract.Demand);
        }

        // ------------------------------------------------------------------ renovación

        /// <summary>Cada día: propone renovar cuando se acerca el final y, cuando vence, decide si sigue, si se va o si no le renuevan.</summary>
        private void ContractDay()
        {
            if (_proposal != null && _proposal.Expires <= Data.Today)
            {
                SignProposal(); // el que no contesta sigue, con lo que propuso el club: nadie se queda sin club por no haber visto un aviso
                return;
            }

            if (!HasClub || Data.Manager.Sacked || _proposal != null)
            {
                return;
            }

            bool closed = _contract.End.Month == December && Data.Season > _contract.End.Year; // la temporada con la que vence ya se cerró, y se evaluó ahí
            bool over = Data.Today >= _contract.End && (closed || _contract.End.Month != December);
            if (over && _contract.Leaving)
            {
                string club = Data.Club(Data.UserClubId).Name;
                LeaveClub();
                _inbox.Post("news.dt_contract_over", club);
            }
            else if (over && _contract.End.Month == June && _cfg.Career.Board.FireThreshold > 0f && DemandFailed(Objectives(), BoardSnapshot()) && LeaguePlace(Data.UserClubId) > 0 && TitlesWonThisSeason() == 0)
            {
                FireForTheDemand(true); // el de diciembre ya se evaluó al cerrar la temporada
            }
            else if (!_contract.Leaving && (over || closed || (Data.Today >= _contract.End.AddDays(-MarketCfg.RenewalNoticeDays) && !DemandFailed(Objectives(), BoardSnapshot()))))
            {
                ProposeRenewal();
            }
        }

        private void ProposeRenewal()
        {
            CoachMarketConfig mc = MarketCfg;
            int club = Data.UserClubId;
            long wage = _contract.WeeklyWage;
            if (Data.Manager.Popularity >= mc.RenewalPopularity)
            {
                wage = Math.Max(wage, Math.Min(MaxWageAt(club), RoundWage(Math.Max(wage * (1.0 + mc.RenewalRaise), WageAt(club)))));
            }

            DateTime from = _contract.End > Data.Today ? _contract.End : Data.Today;
            int months = mc.ContractMonths[Performance >= 0f && Data.Manager.Popularity >= mc.RenewalPopularity ? 2 : 1];
            DateTime end = from.AddMonths(months);
            _proposal = new JobOffer
            {
                ClubId = club, Reason = JobOfferReason.Renewal, WeeklyWage = wage, End = end.Month >= 4 && end.Month <= 9 ? new DateTime(end.Year, June, 30) : YearEnd(end.Month < 4 ? end.Year - 1 : end.Year),
                Demand = RaisedDemand(), Expires = from.AddDays(mc.RenewalGraceDays)
            };
            _inbox.Post("news.dt_renewal", Data.Club(club).Name, FormatWage(wage));
            SyncCoachMarket();
        }

        /// <summary>Lo que exige la renovación: si el equipo rindió más que lo pedido, la directiva sube la vara la mitad de esa diferencia.</summary>
        private ClubDemand RaisedDemand()
        {
            ClubDemand old = _contract.Demand;
            int place = LeaguePlace(Data.UserClubId), tier = (int)TierOf(Data.UserClubId);
            int wanted = old.Category == ObjectiveCategory.NationalSuccess ? old.Place : BoardExpectations.PlaceFor((ClubTier)tier, Data.Clubs.Count(c => DivisionOf(c.Id) == UserDivision), _cfg.Career.Board, DivisionOf(Data.UserClubId));
            if (place <= 0 || place >= wanted || old.Category == ObjectiveCategory.Promotion)
            {
                return old;
            }

            int raised = Math.Max(MarketCfg.RaiseFloor[tier], wanted - Math.Max(1, (wanted - place) / 2));
            return raised >= wanted && old.Category == ObjectiveCategory.NationalSuccess ? old : new ClubDemand { Category = ObjectiveCategory.NationalSuccess, Place = Math.Min(raised, wanted) };
        }

        /// <summary>Firma lo que propone su club. La exigencia de la renovación rige desde la temporada que viene.</summary>
        /// <returns>Falso si no había propuesta.</returns>
        public bool SignProposal()
        {
            JobOffer p = _proposal;
            if (p == null || !HasClub || Data.Manager.Sacked)
            {
                return false;
            }

            ClubDemand now = DemandNow;
            DateTime since = _contract.Since;
            SignContract(p.WeeklyWage, p.End, p.Demand);
            _contract.Since = since;
            if (p.Reason == JobOfferReason.Renewal)
            {
                bool playing = SeasonShare(Data.UserClubId) > 0f;
                _contract.Demand = p.Demand;
                _contract.SeasonDemand = playing && !now.Same(p.Demand) ? now : null;
                _contract.DemandSeason = Data.Season;
                _inbox.Post("news.dt_renewed", Num(_contract.End.Year), FormatWage(_contract.WeeklyWage));
            }

            SyncCoachMarket();
            return true;
        }

        /// <summary>No acepta renovar: cumple su contrato y, cuando vence, queda libre sin perder reputación (si ya venció, se va hoy).</summary>
        /// <returns>Falso si no había una renovación propuesta.</returns>
        public bool DeclineRenewal()
        {
            if (_proposal == null || _proposal.Reason != JobOfferReason.Renewal || !CanResign)
            {
                return false;
            }

            _proposal = null;
            _contract.Leaving = true;
            if (Data.Today >= _contract.End)
            {
                string club = Data.Club(Data.UserClubId).Name;
                LeaveClub();
                _inbox.Post("news.dt_contract_over", club);
            }

            SyncCoachMarket();
            return true;
        }

        private void DropProposal() => _proposal = null;

        // ------------------------------------------------------------------ pedir una mejora

        /// <summary>La propuesta de un club: la del suyo o la oferta de otro (null si no hay).</summary>
        /// <param name="clubId">Club.</param>
        public JobOffer OfferOf(int clubId) => _proposal != null && _proposal.ClubId == clubId ? _proposal : _jobOffers.Find(o => o.ClubId == clubId);

        /// <summary>Se puede pedir eso: no se pidió nada todavía y tiene sentido (no descender no se puede aflojar).</summary>
        /// <param name="offer">Oferta.</param>
        /// <param name="ask">Qué se pide.</param>
        public bool CanAsk(JobOffer offer, ContractAsk ask) => offer != null && !offer.Asked && (ask != ContractAsk.Demand || offer.Demand.Category != ObjectiveCategory.Survival);

        /// <summary>Pide una mejora (una sola vez por oferta): más sueldo, más tiempo o menos exigencia. Si no acepta, la oferta sigue en pie como estaba.</summary>
        /// <param name="clubId">Club que ofreció.</param>
        /// <param name="ask">Qué se pide.</param>
        /// <returns>Verdadero si mejoró la oferta.</returns>
        public bool AskForMore(int clubId, ContractAsk ask = ContractAsk.Pay)
        {
            JobOffer offer = OfferOf(clubId);
            if (!CanAsk(offer, ask))
            {
                return false;
            }

            CoachMarketConfig mc = MarketCfg;
            offer.Asked = true;
            float chance = MathUtil.Clamp(mc.AskChance + (Prestige - Data.Finances[clubId].Reputation) * mc.AskChancePerReputation, mc.AskChanceMin, mc.AskChanceMax);
            bool accepted = _dayRng.Fork("aumento" + clubId).NextFloat() < chance;
            if (accepted && ask == ContractAsk.Pay)
            {
                offer.WeeklyWage = Math.Max(offer.WeeklyWage + mc.WageRounding, RoundWage(offer.WeeklyWage * (1.0 + mc.AskRaise)));
            }
            else if (accepted && ask == ContractAsk.Time)
            {
                offer.End = offer.End.AddMonths(mc.LongerMonths);
            }
            else if (accepted)
            {
                int clubs = Data.Clubs.Count(c => DivisionOf(c.Id) == DivisionOf(clubId));
                int wanted = offer.Demand.Category == ObjectiveCategory.Promotion ? _cfg.Career.PromotedClubs : offer.Demand.Place;
                offer.Demand = new ClubDemand { Category = ObjectiveCategory.NationalSuccess, Place = Math.Min(clubs, wanted + mc.EaseStep) };
            }

            SyncJobs();
            SyncCoachMarket();
            return accepted;
        }

        internal void TestContractDay() => ContractDay();
    }
}
