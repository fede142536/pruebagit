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
        /// <summary>Un club grande quiere llevárselo por su buena temporada.</summary>
        Poached
    }

    /// <summary>Oferta de trabajo de un club.</summary>
    public sealed class JobOffer
    {
        /// <summary>Club que ofrece.</summary>
        public int ClubId;
        /// <summary>Motivo.</summary>
        public JobOfferReason Reason;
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

        private void SyncJobs() => Data.Ops.Blobs[JobOffersKey] = string.Join(";", _jobOffers.Select(o => o.ClubId.ToString(Inv) + "|" + ((int)o.Reason).ToString(Inv)));

        private void RestoreJobs()
        {
            _jobOffers.Clear();
            foreach (string[] f in Records(JobOffersKey, 2))
            {
                int club = int.Parse(f[0], Inv);
                if (Data.Club(club) != null && Enum.IsDefined(typeof(JobOfferReason), int.Parse(f[1], Inv)))
                {
                    _jobOffers.Add(new JobOffer { ClubId = club, Reason = (JobOfferReason)int.Parse(f[1], Inv) });
                }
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
            _jobOffers.Clear();
            if (!m.Sacked && !Data.TournamentOnly && m.Popularity >= jc.OfferPopularity)
            {
                float own = Data.Finances[Data.UserClubId].Reputation;
                AddJobOffers(Club => Data.Finances[Club.Id].Reputation > own && Data.Finances[Club.Id].Reputation <= m.Reputation + jc.PoachReach, JobOfferReason.Poached);
                if (_jobOffers.Count > 0)
                {
                    _inbox.Post("news.job_offers", Num(_jobOffers.Count));
                }
            }

            SyncJobs();
        }

        private void AddJobOffers(Func<Club, bool> eligible, JobOfferReason reason)
        {
            foreach (Club c in Data.Clubs.Where(c => c.Id != Data.UserClubId && eligible(c)).OrderByDescending(c => Data.Finances[c.Id].Reputation).ThenBy(c => c.Id).Take(_cfg.Career.Jobs.MaxOffers))
            {
                _jobOffers.Add(new JobOffer { ClubId = c.Id, Reason = reason });
            }
        }

        /// <summary>Tras un despido: la reputación del DT baja y los clubes a su alcance le ofrecen trabajo (si no hay ninguno, la carrera termina).</summary>
        private void OnSacked()
        {
            JobConfig jc = _cfg.Career.Jobs;
            ManagerProfile m = Data.Manager;
            m.Reputation = Math.Max(1f, m.Reputation - jc.ReputationOnSack);
            _jobOffers.Clear();
            if (!Data.TournamentOnly)
            {
                AddJobOffers(c => Data.Finances[c.Id].Reputation <= m.Reputation + jc.SackedReach, JobOfferReason.Sacked);
            }

            SyncJobs();
        }

        /// <summary>Rechaza todas las ofertas (se cierran).</summary>
        public void DeclineJobOffers()
        {
            _jobOffers.Clear();
            SyncJobs();
        }

        /// <summary>
        /// Acepta una oferta: el DT pasa a dirigir a ese club (sin despido, con la popularidad de un recién llegado). Se reinician lo que es del DT y no del club: socios,
        /// sponsor, tácticas, historial de fichajes, entrenamiento y negociaciones.
        /// </summary>
        /// <param name="clubId">Club que ofreció.</param>
        /// <returns>Falso si no había tal oferta.</returns>
        public bool AcceptJob(int clubId)
        {
            JobOffer offer = _jobOffers.Find(o => o.ClubId == clubId);
            if (offer == null)
            {
                return false;
            }

            CareerConfig cc = _cfg.Career;
            string previous = Data.Club(Data.UserClubId).Name;
            int oldClub = Data.UserClubId;
            foreach (int id in Data.Listings.Keys.Where(id => Data.Players.TryGetValue(id, out Player lp) && lp.ClubId == oldClub).ToList())
            {
                Data.Listings.Remove(id); // los transferibles eran decisiones del DT en el club anterior
            }

            foreach (int id in _shortlist.Keys.Where(id => Data.Players.TryGetValue(id, out Player sp) && sp.ClubId == clubId).ToList())
            {
                _shortlist.Remove(id); // los seguidos que ya son del club nuevo dejan de ser objetivos
            }

            Data.UserClubId = clubId;
            Data.Manager.Sacked = false;
            Data.Manager.Popularity = cc.Jobs.NewJobPopularity;
            Data.Supporters = new SupporterState { Relation = cc.Supporters.StartingRelation };
            Data.Tactics = new UserTactics { Formation = cc.Formation };
            Data.Ops.Respect = Data.Ops.Trust = Data.Ops.Management = cc.OpsScoreStart;
            Data.Ops.Contract = null;
            Data.Ops.DeclinedSeason = 0;
            Data.Ops.PendingEventId = string.Empty;
            Data.Ops.PendingPlayer1 = Data.Ops.PendingPlayer2 = 0;
            Data.Ops.SeasonRedCards = 0;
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
            _loads.Clear();
            _rushed.Clear();
            _mentors.Clear();
            _preContracts.Clear();
            foreach (string stale in new[] { "h2h", "analysis", "press", "derbywarn", InvestKey })
            {
                Data.Ops.Blobs.Remove(stale); // historial y análisis del club anterior no valen para el nuevo
            }

            TakeRecap(); // el resumen del club anterior ya no se presenta (queda en el historial)
            _lastAnalysis = null;
            SyncAgents();
            SyncMedical();
            SyncMentors();
            _jobOffers.Clear();
            _inbox.SetClub(clubId);
            Data.Ops.Blobs[BoardWarnKey] = "0";
            _inbox.Post("news.job_accepted", Data.Club(clubId).Name, previous);
            SyncTraining();
            SyncJobs();
            return true;
        }
    }
}
