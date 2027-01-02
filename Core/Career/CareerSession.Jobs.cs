using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Domain;
using Football.Core.Management;

namespace Football.Core.Career
{
    /// <summary>Por qué un club ofrece trabajo al DT.</summary>
    public enum JobOfferReason
    {
        /// <summary>El DT quedó sin club tras un despido.</summary>
        Sacked,
        /// <summary>Un club más grande quiere llevárselo.</summary>
        Poached,
        /// <summary>Un club que se quedó sin técnico lo llama.</summary>
        Vacancy,
        /// <summary>Un club más chico (o parecido) lo tienta con un sueldo mejor.</summary>
        BetterPay,
        /// <summary>Al DT no le va bien donde está y un club más chico le ofrece empezar de nuevo.</summary>
        FreshStart,
        /// <summary>Su propio club le propone renovar.</summary>
        Renewal,
        /// <summary>El contrato con el que empieza la carrera.</summary>
        Opening
    }

    /// <summary>Oferta de trabajo de un club.</summary>
    public sealed class JobOffer
    {
        /// <summary>Club que ofrece.</summary>
        public int ClubId;
        /// <summary>Motivo.</summary>
        public JobOfferReason Reason;
        /// <summary>Sueldo semanal que ofrece (pesos).</summary>
        public long WeeklyWage;
        /// <summary>Hasta cuándo sería el contrato.</summary>
        public DateTime End;
        /// <summary>Lo que el club exige para seguir en el cargo.</summary>
        public ClubDemand Demand = new ClubDemand();
        /// <summary>Hasta cuándo espera la respuesta (sin valor = sin plazo).</summary>
        public DateTime Expires;
        /// <summary>El usuario ya pidió una mejora: no se puede volver a pedir.</summary>
        public bool Asked;
    }

    // Carrera del DT: advertencias de la directiva, reputación que sube o baja cada temporada y ofertas de trabajo de otros clubes (también tras un despido).
    // Las ofertas se guardan como texto en OperationsState.Blobs ("joboffers") y la advertencia en "boardwarn".
    public sealed partial class CareerSession
    {
        private const string JobOffersKey = "joboffers", BoardWarnKey = "boardwarn";
        private readonly List<JobOffer> _jobOffers = new List<JobOffer>();

        /// <summary>Ofertas de trabajo vigentes.</summary>
        public IReadOnlyList<JobOffer> JobOffers => _jobOffers;

        private int TitlesWonThisSeason() => CompetitionHistory().Count(r => r.Season == Data.Season && r.UserChampion);

        // Campos de una oferta guardada: los de ahora y los de antes de que tuvieran sueldo y plazo.
        private const int JobFields = 7, SalaryJobFields = 6, FirstJobFields = 2;

        private void SyncJobs() => Data.Ops.Blobs[JobOffersKey] = string.Join(";", _jobOffers.Select(OfferText));

        private static string OfferText(JobOffer o) => string.Join("|", o.ClubId.ToString(Inv), ((int)o.Reason).ToString(Inv),
            o.WeeklyWage.ToString(Inv), o.End.Ticks.ToString(Inv), o.Expires.Ticks.ToString(Inv), o.Asked ? Yes : No, o.Demand.ToText());

        private void RestoreJobs()
        {
            _jobOffers.Clear();
            _jobOffers.AddRange(ReadOffers(JobOffersKey));
        }

        // Las ofertas guardadas antes de D-339 traían las temporadas de contrato y no decían qué exigía el club.
        private IEnumerable<JobOffer> ReadOffers(string key)
        {
            foreach (string[] f in Records(key, JobFields, SalaryJobFields, FirstJobFields))
            {
                int club = int.Parse(f[0], Inv);
                if (Data.Club(club) == null || !Enum.IsDefined(typeof(JobOfferReason), int.Parse(f[1], Inv)))
                {
                    continue;
                }

                var offer = new JobOffer { ClubId = club, Reason = (JobOfferReason)int.Parse(f[1], Inv), WeeklyWage = f.Length > FirstJobFields ? long.Parse(f[2], Inv) : WageAt(club) };
                offer.Demand = f.Length == JobFields ? ClubDemand.FromText(f[6]) : BaseDemand(club);
                offer.End = f.Length == JobFields ? new DateTime(long.Parse(f[3], Inv)) : YearEnd(Data.Season + (f.Length > FirstJobFields ? int.Parse(f[3], Inv) - 1 : 0));
                if (f.Length > FirstJobFields)
                {
                    offer.Expires = new DateTime(long.Parse(f[4], Inv));
                    offer.Asked = f[5] == Yes;
                }

                yield return offer;
            }
        }

        /// <summary>La directiva advierte al DT si la popularidad cayó bajo el umbral (una sola vez hasta que se recupere).</summary>
        private void CheckBoardWarning()
        {
            JobConfig jc = _cfg.Career.Jobs;
            bool warned = Data.Ops.Blobs.TryGetValue(BoardWarnKey, out string v) && v == "1";
            float popularity = Data.Manager.Popularity;
            if (!warned && popularity < jc.WarnPopularity && !Data.Manager.Sacked)
            {
                Data.Ops.Blobs[BoardWarnKey] = "1";
                _inbox.Post("news.board_warning", Num((long)Math.Round(popularity)));
            }
            else if (warned && popularity >= jc.WarnPopularity + jc.WarnRecovery)
            {
                Data.Ops.Blobs[BoardWarnKey] = "0";
            }
        }

        /// <summary>
        /// Cierre de temporada del DT: la reputación sube con los objetivos cumplidos y los títulos y baja con los incumplidos; si la popularidad es alta, otros clubes
        /// con más reputación ofrecen trabajo.
        /// </summary>
        /// <param name="met">Objetivos cumplidos.</param>
        /// <param name="total">Objetivos de la temporada.</param>
        /// <param name="titles">Títulos de la temporada.</param>
        private void ReviewManagerCareer(int met, int total, int titles)
        {
            JobConfig jc = _cfg.Career.Jobs;
            ManagerProfile m = Data.Manager;
            m.Reputation = Common.MathUtil.Clamp(m.Reputation + met * jc.ReputationPerObjective - (total - met) * jc.ReputationPerMiss + titles * jc.ReputationPerTitle, 1f, 100f);
            if (!m.Sacked && !Data.TournamentOnly && m.Popularity >= jc.OfferPopularity)
            {
                float own = Data.Finances[Data.UserClubId].Reputation;
                int before = _jobOffers.Count; // las que ya tenía de clubes sin técnico siguen en pie
                AddJobOffers(Club => Data.Finances[Club.Id].Reputation > own && Data.Finances[Club.Id].Reputation <= m.Reputation + jc.PoachReach + Performance * MarketCfg.PerformanceReach, JobOfferReason.Poached);
                if (_jobOffers.Count > before)
                {
                    _inbox.Post("news.job_offers", Num(_jobOffers.Count - before));
                }
            }

            SyncJobs();
        }

        private void AddJobOffers(Func<Club, bool> eligible, JobOfferReason reason)
        {
            CoachMarketConfig mc = MarketCfg;
            int room = _cfg.Career.Jobs.MaxOffers - _jobOffers.Count;
            foreach (Club c in Data.Clubs.Where(c => c.Division != CupGuestDivision && c.Id != Data.UserClubId && _jobOffers.All(o => o.ClubId != c.Id) && eligible(c))
                .OrderByDescending(c => Data.Finances[c.Id].Reputation).ThenBy(c => c.Id).Take(Math.Max(0, room)).ToList())
            {
                long wage = WageAt(c.Id);
                _jobOffers.Add(new JobOffer
                {
                    ClubId = c.Id, Reason = reason, WeeklyWage = reason == JobOfferReason.Poached ? Math.Max(wage, _contract.WeeklyWage) : wage,
                    End = ProposedEnd(c.Id), Demand = SeasonShare(c.Id) < 1f ? EasedDemand(c.Id, BaseDemand(c.Id)) : BaseDemand(c.Id), Expires = Data.Today.AddDays(mc.SeasonOfferDays)
                });
            }
        }

        /// <summary>Tras un despido: la reputación del DT baja y los clubes a su alcance le ofrecen trabajo.</summary>
        /// <param name="reputationCost">Reputación que pierde (menos si solo se le venció el contrato).</param>
        private void OnSacked(float reputationCost)
        {
            JobConfig jc = _cfg.Career.Jobs;
            ManagerProfile m = Data.Manager;
            m.Reputation = Math.Max(1f, m.Reputation - reputationCost);
            DropProposal();
            _jobOffers.Clear();
            if (!Data.TournamentOnly)
            {
                AddJobOffers(c => Data.Finances[c.Id].Reputation <= Prestige + jc.SackedReach, JobOfferReason.Sacked);
                PaySeverance();
            }

            SyncJobs();
        }

        /// <summary>El club que lo echa le paga una parte de lo que quedaba de contrato.</summary>
        private void PaySeverance()
        {
            double weeks = Math.Max(0.0, (_contract.End - Data.Today).TotalDays / DaysPerWeek);
            long amount = (long)(weeks * _contract.WeeklyWage * MarketCfg.SeveranceShare);
            if (amount > 0)
            {
                _contract.Earned += amount;
                _inbox.Post("news.dt_severance", FormatMoney(amount));
            }
        }

        /// <summary>Rechaza todas las ofertas (se cierran).</summary>
        public void DeclineJobOffers()
        {
            foreach (int clubId in _jobOffers.Select(o => o.ClubId).ToList())
            {
                DeclineJob(clubId);
            }
        }

        /// <summary>
        /// Acepta una oferta: el DT pasa a dirigir a ese club con el sueldo ofrecido y la popularidad de un recién llegado; el técnico que estaba queda libre. Si dirigía
        /// otro club, lo deja (y ese club sale a buscar técnico). Se reinicia lo que es del DT y no del club: socios, sponsor, tácticas, fichajes y negociaciones.
        /// </summary>
        /// <param name="clubId">Club que ofreció.</param>
        /// <returns>Falso si no había tal oferta.</returns>
        public bool AcceptJob(int clubId)
        {
            JobOffer offer = _jobOffers.Find(o => o.ClubId == clubId);
            if (offer == null || clubId <= 0)
            {
                return false;
            }

            string previous = HasClub ? Data.Club(Data.UserClubId).Name : string.Empty;
            if (HasClub)
            {
                LeaveClub();
            }

            foreach (int id in _shortlist.Keys.Where(id => Data.Players.TryGetValue(id, out Player sp) && sp.ClubId == clubId).ToList())
            {
                _shortlist.Remove(id); // los seguidos que ya son del club nuevo dejan de ser objetivos
            }

            ClearClubState(clubId);
            foreach (StaffMember coach in Data.Staff.Where(s => s.ClubId == clubId && s.Role == StaffRole.Manager))
            {
                coach.ClubId = null;
            }

            _vacancies.RemoveAll(v => v.ClubId == clubId);
            Data.UserClubId = clubId;
            EnsureStaff();
            Data.Manager.Popularity = _cfg.Career.Jobs.NewJobPopularity;
            ForgiveDebts(clubId);
            Data.SeasonStartCash = Data.Finances[clubId].Cash; // la directiva mide la caja desde que llega
            SignContract(offer.WeeklyWage, offer.End, offer.Demand);
            _jobOffers.Clear();
            _inbox.SetClub(clubId);
            BeginPreSeason(); // si todavía no empezó el campeonato, arma la pretemporada del club nuevo
            PendingUserFixture = UserFixtureToday();
            _inbox.Post(previous.Length > 0 ? "news.job_accepted" : "news.job_accepted_free", Data.Club(clubId).Name, previous);
            SyncCoachMarket();
            SyncJobs();
            return true;
        }

        /// <summary>Borra lo que es del DT en un club y no del club: decisiones, negociaciones, tácticas, entrenamiento, sponsor y análisis.</summary>
        private void ClearClubState(int clubId)
        {
            CareerConfig cc = _cfg.Career;
            foreach (int id in Data.Listings.Keys.Where(id => Data.Players.TryGetValue(id, out Player lp) && lp.ClubId == clubId).ToList())
            {
                Data.Listings.Remove(id); // los transferibles eran decisiones del DT
            }

            Data.Supporters = new SupporterState { Relation = cc.Supporters.StartingRelation };
            Data.Tactics = new UserTactics { Formation = cc.Formation };
            Data.Ops.Respect = Data.Ops.Trust = Data.Ops.Management = cc.OpsScoreStart;
            Data.Ops.Contract = null;
            Data.Ops.DeclinedSeason = 0;
            Data.Ops.PendingEventId = string.Empty;
            Data.Ops.PendingPlayer1 = Data.Ops.PendingPlayer2 = 0;
            Data.Ops.SeasonRedCards = 0;
            DropMatchPlan();
            Data.Ops.PenaltyOrder.Clear();
            Data.Ops.FreeKickOrder.Clear();
            Data.Ops.CornerOrder.Clear();
            Data.Signings.Clear();
            Data.ManagementHistory.Clear();
            Data.TicketHistory.Clear();
            Data.Talks.Clear();
            Data.NextPriceOverride = 0;
            _offers.Clear();
            _scoutAssignments.Clear();
            _training = new Management.TrainingPlan();
            ClosePreSeason();
            _loads.Clear();
            _rushed.Clear();
            _mentors.Clear();
            _preContracts.Clear();
            foreach (string stale in new[] { "h2h", "analysis", "press", "derbywarn", InvestKey })
            {
                Data.Ops.Blobs.Remove(stale); // historial y análisis del club anterior no valen para el nuevo
            }

            TakeRecap(); // el resumen del club anterior ya no se presenta (queda en el historial)
            TakeCeremonies(); // tampoco el cartel de un torneo que se jugó con ese club: «terminaste en el puesto 6» hablaría de otro equipo
            _lastAnalysis = null;
            Data.Ops.Blobs[BoardWarnKey] = "0";
            SyncAgents();
            SyncMedical();
            SyncMentors();
            SyncTraining();
        }
    }
}
