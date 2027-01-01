using System;
using Football.Core.Common;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Domain;
using Football.Core.Management;
using Football.Core.MatchCore;

namespace Football.Core.Career
{
    /// <summary>Resultado de subir un juvenil a primera o bajarlo a la reserva.</summary>
    public enum SquadMove
    {
        /// <summary>Hecho.</summary>
        Done,
        /// <summary>No es del plantel del usuario o no existe.</summary>
        NotYours,
        /// <summary>Es menor que la edad mínima para jugar en primera.</summary>
        TooYoung,
        /// <summary>Superó la edad máxima de la reserva.</summary>
        TooOld,
        /// <summary>Todavía no debutó en primera: solo los que ya jugaron pueden bajar.</summary>
        NotDebuted,
        /// <summary>La reserva está completa.</summary>
        ReserveFull,
        /// <summary>Está cedido a otro club.</summary>
        OnLoan,
        /// <summary>Ya está donde se lo quiere mandar.</summary>
        AlreadyThere,
        /// <summary>Sube a primera pero el club ya tiene el cupo de extranjeros.</summary>
        ForeignQuota
    }

    // Equipo de reserva simulado: juveniles que ganan rodaje fuera del primer equipo, suben y bajan, y se desarrollan según minutos, moral y entrenador.
    public sealed partial class CareerSession
    {
        /// <summary>Edad máxima en la reserva.</summary>
        public int MaxReserveAge => _cfg.Career.MaxReserveAge;

        /// <summary>Tamaño máximo de la reserva.</summary>
        public int MaxReserveSize => _cfg.Career.MaxReserveSize;

        /// <summary>Si el jugador está en la reserva de su club.</summary>
        /// <param name="playerId">Jugador.</param>
        public bool IsInReserve(int playerId) => Data.Conditions.TryGetValue(playerId, out PlayerCondition c) && c.InReserve;

        /// <summary>Juveniles de la reserva de un club.</summary>
        /// <param name="clubId">Club.</param>
        public List<Player> ReserveSquad(int clubId) =>
            Data.Players.Values.Where(p => p.ClubId == clubId && IsInReserve(p.Id)).OrderBy(p => p.Id).ToList();

        /// <summary>Todos los jugadores del club, de primera y de la reserva.</summary>
        /// <param name="clubId">Club.</param>
        public List<Player> FullRoster(int clubId) => Data.Players.Values.Where(p => p.ClubId == clubId).OrderBy(p => p.Id).ToList();

        /// <summary>Si ya debutó en primera (solo así puede bajar a la reserva).</summary>
        /// <param name="playerId">Jugador.</param>
        public bool HasDebuted(int playerId) => !Data.Conditions.TryGetValue(playerId, out PlayerCondition c) || c.Debuted;

        /// <summary>Controla si el jugador del usuario puede subir a primera y por qué no.</summary>
        /// <param name="playerId">Jugador.</param>
        public SquadMove CanPromote(int playerId)
        {
            if (!Data.Players.TryGetValue(playerId, out Player p) || p.ClubId != Data.UserClubId || !IsInReserve(playerId))
            {
                return !Data.Players.ContainsKey(playerId) || Data.Players[playerId].ClubId != Data.UserClubId ? SquadMove.NotYours : SquadMove.AlreadyThere;
            }

            if (LoanOf(playerId) != null)
            {
                return SquadMove.NotYours; // cedido: su contrato es del club dueño, no se le puede hacer uno nuevo
            }

            if (p.AgeOn(Data.Today) < _cfg.Career.MinFirstTeamAge)
            {
                return SquadMove.TooYoung;
            }

            return WouldBreakForeignQuota(p, Data.UserClubId) ? SquadMove.ForeignQuota : SquadMove.Done;
        }

        /// <summary>Sube a un juvenil de la reserva a primera con contrato profesional (sueldo de profesional y años nuevos).</summary>
        /// <param name="playerId">Jugador.</param>
        public SquadMove Promote(int playerId)
        {
            SquadMove check = CanPromote(playerId);
            if (check != SquadMove.Done)
            {
                return check;
            }

            Player p = Data.Players[playerId];
            GoProfessional(p);
            Data.Conditions[playerId].InReserve = false;
            FixShirtNumbers(Data, Data.UserClubId);
            return SquadMove.Done;
        }

        private void GoProfessional(Player p)
        {
            CareerConfig cc = _cfg.Career;
            long wage = _market.WageDemand(p, PlayingTimePromise.Youngster);
            DateTime end = ContractEnd(cc.PromotedContractYears);
            p.Contract = new Contract
            {
                WeeklyWage = Math.Max(p.Contract?.WeeklyWage ?? 0, wage), ExpiresOn = p.Contract != null && p.Contract.ExpiresOn > end ? p.Contract.ExpiresOn : end,
                ReleaseClause = (long)(_market.Value(p, Data.Today) * (double)cc.ReleaseClauseFactor), Promise = PlayingTimePromise.Youngster
            };
        }

        /// <summary>Controla si el jugador del usuario puede bajar a la reserva y por qué no.</summary>
        /// <param name="playerId">Jugador.</param>
        public SquadMove CanDemote(int playerId)
        {
            if (!Data.Players.TryGetValue(playerId, out Player p) || p.ClubId != Data.UserClubId)
            {
                return SquadMove.NotYours;
            }

            if (IsInReserve(playerId))
            {
                return SquadMove.AlreadyThere;
            }

            if (LoanOf(playerId) != null)
            {
                return SquadMove.OnLoan;
            }

            if (p.AgeOn(Data.Today) > _cfg.Career.MaxReserveAge)
            {
                return SquadMove.TooOld;
            }

            if (!HasDebuted(playerId))
            {
                return SquadMove.NotDebuted;
            }

            return ReserveSquad(Data.UserClubId).Count >= _cfg.Career.MaxReserveSize ? SquadMove.ReserveFull : SquadMove.Done;
        }

        /// <summary>Baja a un jugador de primera a la reserva para que siga ganando rodaje (solo hasta la edad máxima y si ya debutó).</summary>
        /// <param name="playerId">Jugador.</param>
        public SquadMove Demote(int playerId)
        {
            SquadMove check = CanDemote(playerId);
            if (check != SquadMove.Done)
            {
                return check;
            }

            Data.Conditions[playerId].InReserve = true;
            Data.Listings.Remove(playerId);
            _offers.RemoveAll(o => o.Offer.PlayerId == playerId);
            return SquadMove.Done;
        }

        /// <summary>
        /// Potencial que el usuario cree que tiene un juvenil: exacto no se ve. El error depende del entrenador de juveniles (mejor entrenador, menos error);
        /// en los ajenos, también de cuánto se los ojeó.
        /// </summary>
        /// <param name="p">Jugador.</param>
        public int VisiblePotential(Player p)
        {
            float unit = ((p.Id * 37 + p.Id / 7) % 21 - 10) / 10f; // fijo por jugador
            return (int)Math.Max(1f, Math.Min(AttributeScale.Max, Math.Round(RosterFactory.ShownPotential(p) + unit * PotentialNoiseOf(p))));
        }

        /// <summary>Rango en el que el cuerpo técnico cree que está el potencial: la estimación de <see cref="VisiblePotential"/> más o menos su error (el real siempre cae dentro).</summary>
        /// <param name="p">Jugador.</param>
        /// <returns>Mínimo y máximo estimados.</returns>
        public (int Low, int High) VisiblePotentialRange(Player p)
        {
            int centre = VisiblePotential(p), half = (int)Math.Ceiling(PotentialNoiseOf(p));
            return (Math.Max(1, centre - half), (int)Math.Min(AttributeScale.Max, centre + half));
        }

        private float PotentialNoiseOf(Player p)
        {
            int ability = HasClub ? StaffAbility(StaffRole.YouthCoach) : _cfg.Career.StaffAbilityPivot;
            float noise = _cfg.Career.PotentialNoise * (1.05f - Math.Min(1f, (ability - 1) / 19f));
            if (p.ClubId != Data.UserClubId)
            {
                noise *= 1f + (1f - _scouting.Knowledge(Data.UserClubId, p.Id));
            }

            return noise;
        }

        private DeclineSettings DeclineConfig()
        {
            CareerConfig cc = _cfg.Career;
            return new DeclineSettings
            {
                MinAge = cc.DeclineMinAge, OnsetSpread = cc.DeclineOnsetSpread, PointsPerWeek = cc.DeclinePointsPerWeek, Acceleration = cc.DeclineAcceleration,
                SpeedRange = cc.DeclineSpeedRange, WeeklyNoise = cc.DeclineWeeklyNoise, PhysicalShare = cc.DeclinePhysicalShare,
                GoalkeeperFactor = cc.DeclineGoalkeeperFactor, ProfessionalFactor = cc.DeclineProfessionalFactor
            };
        }

        /// <summary>Partido de la reserva (simulado): los que jugaron suman partido, y al azar goles, asistencias y nota según su media y su moral.</summary>
        /// <returns>Verdadero si el partido se jugó esta semana.</returns>
        private bool SimulateReserveMatch(int clubId, List<Player> reserve, Dictionary<int, float> minutes, Common.IRandom rng)
        {
            CareerConfig cc = _cfg.Career;
            bool official = _reserveRoundClubs.Contains(clubId); // esta semana hubo fecha del torneo: los goles ya los repartió el partido
            if (reserve.Count == 0 || !official && !rng.Chance(cc.ReserveMatchChance))
            {
                return false;
            }

            foreach (Player p in reserve.Where(x => minutes.TryGetValue(x.Id, out float m) && m > 0f))
            {
                if (!Data.ReserveStats.TryGetValue(p.Id, out CardStats st))
                {
                    st = new CardStats();
                    Data.ReserveStats[p.Id] = st;
                }

                float overall = PlayerRatings.Overall(p.Attributes, p.Position);
                int line = (int)PlayerRatings.LineOf(p.Position);
                float scale = overall / ReserveReferenceRating;
                st.Matches++;
                if (official)
                {
                    st.Goals += _roundGoals.TryGetValue(p.Id, out int scored) ? scored : 0;
                    st.Assists += _roundAssists.TryGetValue(p.Id, out int gave) ? gave : 0;
                }
                else if (rng.Chance(Math.Min(1f, cc.ReserveGoalChance[line] * scale)))
                {
                    st.Goals++;
                }

                if (!official && rng.Chance(Math.Min(1f, cc.ReserveGoalChance[line] * cc.ReserveAssistShare * scale)))
                {
                    st.Assists++;
                }

                float mood = (Data.Conditions[p.Id].Morale - ReserveNeutralMorale) / ReserveMoraleScale;
                float mark = Math.Max(ReserveMinRating, Math.Min(ReserveMaxRating, ReserveBaseRating + (overall - ReserveReferenceRating) / ReserveRatingScale + mood + (rng.NextFloat() - 0.5f)));
                st.RatingSum += mark;
                st.Rated++;
                PlayerCondition cond = Data.Conditions[p.Id];
                cond.Form += _cfg.Management.FormSmoothing * (mark - cond.Form); // la reserva también cuenta para el rendimiento
            }

            return true;
        }

        /// <summary>
        /// Jugadores de primera que no fueron convocados esta semana (menos minutos que <see cref="CareerConfig.ReserveIdleMinutesBelow"/>, sanos y en el club):
        /// juegan en la reserva para no perder ritmo. Primero los de más media, hasta <see cref="CareerConfig.ReserveFirstTeamMax"/>.
        /// </summary>
        private List<Player> IdleFirstTeam(int clubId)
        {
            CareerConfig cc = _cfg.Career;
            return Squad(clubId).Where(p =>
                {
                    PlayerCondition c = Data.Conditions[p.Id];
                    return !c.InReserve && c.Available && c.SeasonMinutes - c.DevMinutesMark < cc.ReserveIdleMinutesBelow;
                })
                .OrderByDescending(p => PlayerRatings.Overall(p.Attributes, p.Position)).ThenBy(p => p.Id).Take(cc.ReserveFirstTeamMax).ToList();
        }

        /// <summary>Los que juegan la semana de la reserva de un club, con sus minutos.</summary>
        /// <param name="clubId">Club.</param>
        /// <param name="minutes">Se llena con los minutos de cada uno.</param>
        /// <param name="idle">Los de primera sin convocar que se suman.</param>
        private List<Player> ReserveTeam(int clubId, Dictionary<int, float> minutes, out List<Player> idle)
        {
            CareerConfig cc = _cfg.Career;
            List<Player> reserve = ReserveSquad(clubId).Where(p => Data.Conditions[p.Id].Available)
                .OrderByDescending(p => PlayerRatings.Overall(p.Attributes, p.Position)).ThenBy(p => p.Id).ToList();
            for (int i = 0; i < reserve.Count; i++)
            {
                minutes[reserve[i].Id] = i < cc.ReserveStarters ? cc.ReserveStarterMinutes : i < cc.ReserveStarters + cc.ReserveBench ? cc.ReserveBenchMinutes : 0f;
            }

            // Los de primera sin convocar juegan con la reserva para mantener el ritmo: se suman a los juveniles (no les quitan minutos), hasta ReserveFirstTeamMax.
            idle = IdleFirstTeam(clubId);
            foreach (Player p in idle)
            {
                minutes[p.Id] = cc.ReserveFirstTeamMinutes;
            }

            return idle.Concat(reserve).ToList();
        }

        private const float MaxMorale = 100f;
        private const float ReserveReferenceRating = 60f, ReserveNeutralMorale = 50f, ReserveMoraleScale = 100f, ReserveBaseRating = 6.3f;
        private const float ReserveRatingScale = 20f, ReserveMinRating = 4f, ReserveMaxRating = 9.5f;

        private float CompetitivePerformance(int playerId, float overall, bool includeReserve = false)
        {
            if (!Data.Conditions.TryGetValue(playerId, out PlayerCondition condition)) return 0f;

            float minutes = condition.SeasonMinutes;
            float marks = condition.Form;
            if (Data.SeasonStats.TryGetValue(playerId, out CardStats firstTeam) && firstTeam.Rated > 0)
            {
                marks = MathUtil.Lerp(marks, firstTeam.AverageRating, 0.45f);
            }
            else if (includeReserve && Data.ReserveStats.TryGetValue(playerId, out CardStats reserve) && reserve.Rated > 0)
            {
                marks = reserve.AverageRating;
                minutes = reserve.Rated * 60f;
            }

            // Dos partidos completos son el mínimo. A partir de ocho, la muestra pesa del todo.
            float confidence = MathUtil.Clamp01((minutes - 180f) / 540f);
            CareerConfig cc = _cfg.Career;
            return confidence * YouthDevelopment.PerformanceIndex(marks, overall, cc.ExpectedRatingBase, cc.ExpectedRatingPerOverall, cc.ExpectedRatingPivot, cc.PerformanceScale);
        }

        private DevelopmentSettings DevSettings()
        {
            CareerConfig cc = _cfg.Career;
            return new DevelopmentSettings
            {
                MaxAge = cc.DevMaxAge, PointsPerWeek = cc.DevPointsPerWeek, AgeFactor = cc.DevAgeFactor, FullMinutes = cc.DevFullMinutes, IdleShare = cc.DevIdleShare,
                MoraleRange = cc.DevMoraleRange, CoachRange = cc.DevCoachRange, SlowGap = cc.DevSlowGap
            };
        }

        /// <summary>Semana de los juveniles: la reserva (simulada) juega, su moral se mueve y todos los jóvenes se desarrollan.</summary>
        internal void YouthWeek()
        {
            CareerConfig cc = _cfg.Career;
            DevelopmentSettings dev = DevSettings();
            DeclineSettings decline = DeclineConfig();
            ReserveRound();
            foreach (Club club in Data.Clubs)
            {
                Common.IRandom rng = _dayRng.Fork("desarrollo" + club.Id + "-" + Data.Today.Ticks);
                int ability = YouthCoachAbility(club.Id);
                var reserveMinutes = new Dictionary<int, float>();
                List<Player> participants = ReserveTeam(club.Id, reserveMinutes, out List<Player> idle);
                bool played = SimulateReserveMatch(club.Id, participants, reserveMinutes, rng);
                var idleIds = new HashSet<int>(idle.Select(p => p.Id));
                foreach (Player p in FullRoster(club.Id))
                {
                    PlayerCondition cond = Data.Conditions[p.Id];
                    reserveMinutes.TryGetValue(p.Id, out float fromReserve);
                    if (idleIds.Contains(p.Id) && !played)
                    {
                        fromReserve = 0f; // sin partido de reserva esta semana no hay ritmo para los de primera
                    }
                    else if (idleIds.Contains(p.Id))
                    {
                        cond.Fitness = Math.Max(0f, cond.Fitness - cc.ReserveFirstTeamFitnessCost * fromReserve / cc.ReserveFirstTeamMinutes);
                        cond.Morale = Math.Min(MaxMorale, cond.Morale + cc.ReserveFirstTeamMorale);
                    }

                    if (cond.InReserve)
                    {
                        float target = fromReserve > 0f ? cc.ReservePlayingMorale : cc.ReserveIdleMorale;
                        cond.Morale += (target - cond.Morale) * cc.ReserveMoraleStep;
                    }

                    float week = Math.Max(0f, cond.SeasonMinutes - cond.DevMinutesMark) + fromReserve;
                    cond.DevMinutesMark = cond.SeasonMinutes;
                    int age = p.AgeOn(Data.Today);
                    float overall = PlayerRatings.Overall(p.Attributes, p.Position);
                    float performance = CompetitivePerformance(p.Id, overall, cond.InReserve);
                    bool declining = age >= cc.DeclineMinAge && age >= YouthDevelopment.OnsetAge(decline, p.Id);
                    if (age >= cc.DeclineMinAge)
                    {
                        float loss = YouthDevelopment.WeeklyDecline(decline, p.Id, age, p.Position, p.Personality == PersonalityTrait.Professional, rng)
                                     * YouthDevelopment.PerformanceFactor(cc.DeclinePerformanceRange, performance); // rendir bien frena el declive; rendir mal lo acelera
                        YouthDevelopment.ApplyDecline(p, cond, loss, cc.DeclinePhysicalShare, rng);
                    }

                    if (age > cc.DevMaxAge)
                    {
                        if (!declining)
                        {
                            DriftInPrime(p, cond, performance, rng); // en su madurez, sube o baja un poco según cómo rinde
                        }

                        continue;
                    }

                    float points = YouthDevelopment.WeeklyPoints(dev, age, overall, p.Potential, week, cond.Morale, ability)
                                   * YouthDevelopment.PerformanceFactor(cc.GrowthPerformanceRange, performance); // rendir bien acelera el crecimiento
                    bool mine = club.Id == Data.UserClubId;
                    if (mine)
                    {
                        points *= _training.GrowthScale(cc.Training) * MentoringScale(p.Id) * FacilityGrowth(); // el plan de entrenamiento del usuario (intensidad y enfoque) y su mentor
                    }

                    _gained.Clear();
                    YouthDevelopment.Apply(p, cond, points, rng, 0f, mine ? TrainingPlan.PoolFor(_training.FocusNow, p.Position) : null, cc.Training.PoolShare, mine ? _gained : null);
                    RecordGains(p);
                }
            }
        }

        /// <summary>
        /// Al cerrar la temporada, los de la reserva que superan la edad máxima firman contrato de primera (en el club del usuario siempre; en los de la
        /// computadora, si tienen nivel) o se van libres.
        /// </summary>
        internal void AgeOutReserve()
        {
            foreach (Club club in Data.Clubs)
            {
                foreach (Player p in ReserveSquad(club.Id).Where(x => x.AgeOn(Data.Today) > _cfg.Career.MaxReserveAge))
                {
                    if (club.Id == Data.UserClubId || WorthPromoting(club.Id, p))
                    {
                        GoProfessional(p);
                        Data.Conditions[p.Id].InReserve = false;
                        _inbox.Post("news.reserve_ageout", FullName(p), Num(p.AgeOn(Data.Today)));
                    }
                    else
                    {
                        p.ClubId = null;
                        p.Contract = null;
                        Data.Conditions[p.Id].InReserve = false;
                        if (club.Id == Data.UserClubId)
                        {
                            _inbox.Post("news.reserve_released", FullName(p));
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Jugadores en su madurez (pasado el crecimiento y antes del declive): con buen rendimiento mejoran de a poco (hasta un margen sobre su potencial) y con mal
        /// rendimiento empeoran de a poco. Los puntos son chicos para que el cambio de una temporada no sea brusco.
        /// </summary>
        private void DriftInPrime(Player p, PlayerCondition cond, float performance, Common.IRandom rng)
        {
            CareerConfig cc = _cfg.Career;
            float points = cc.DriftPointsPerWeek * Math.Abs(performance);
            if (performance > 0f)
            {
                YouthDevelopment.Apply(p, cond, points, rng, cc.DriftOverPotential);
            }
            else if (performance < 0f)
            {
                YouthDevelopment.ApplyDecline(p, cond, points, cc.DriftPhysicalShare, rng);
            }
        }

        /// <summary>Cuánto subió (o bajó) la media del jugador desde que empezó la temporada (0 si no hay registro).</summary>
        /// <param name="p">Jugador.</param>
        public int RatingChange(Player p) =>
            Data.Conditions.TryGetValue(p.Id, out PlayerCondition c) && c.SeasonStartRating > 0
                ? (int)Math.Round(PlayerRatings.Overall(p.Attributes, p.Position)) - c.SeasonStartRating
                : 0;

        /// <summary>Si un canterano de un club de la computadora está para jugar en primera (cerca del nivel de sus titulares).</summary>
        private bool WorthPromoting(int clubId, Player p)
        {
            List<float> firsts = Squad(clubId).Select(x => PlayerRatings.Overall(x.Attributes, x.Position)).OrderByDescending(x => x).ToList();
            if (firsts.Count == 0)
            {
                return true;
            }

            float benchmark = firsts[Math.Min(firsts.Count - 1, _cfg.Career.AiPromoteRank)];
            return PlayerRatings.Overall(p.Attributes, p.Position) >= benchmark - _cfg.Career.AiPromoteMargin;
        }

        /// <summary>Los clubes de la computadora suben a primera a los canteranos que ya están al nivel, a partir de la edad mínima.</summary>
        private void PromoteAiYouth()
        {
            foreach (Club club in Data.Clubs.Where(c => c.Id != Data.UserClubId))
            {
                foreach (Player p in ReserveSquad(club.Id).Where(x => x.AgeOn(Data.Today) >= _cfg.Career.MinFirstTeamAge && WorthPromoting(club.Id, x)))
                {
                    if (Squad(club.Id).Count >= _cfg.Career.MaxAiSquadSize)
                    {
                        break; // un plantel lleno no sube a más juveniles (los clubes con plantel real largo ya empiezan al tope)
                    }

                    GoProfessional(p);
                    Data.Conditions[p.Id].InReserve = false;
                }
            }
        }

        /// <summary>Si una reserva supera el tamaño máximo, se suelta a los de menor potencial.</summary>
        private void TrimReserves()
        {
            foreach (Club club in Data.Clubs)
            {
                List<Player> reserve = ReserveSquad(club.Id).OrderBy(p => p.Potential).ThenBy(p => p.Id).ToList();
                int max = club.Id == Data.UserClubId ? _cfg.Career.MaxReserveSize : _cfg.Career.MaxAiReserveSize;
                for (int i = 0; reserve.Count - i > max; i++)
                {
                    Player drop = reserve[i];
                    if (club.Id == Data.UserClubId)
                    {
                        LogTransfer(TransferLogKind.Released, drop, club.Id, null, 0);
                    }

                    drop.ClubId = null;
                    drop.Contract = null;
                    Data.Conditions[drop.Id].InReserve = false;
                    if (club.Id == Data.UserClubId)
                    {
                        _inbox.Post("news.reserve_released", FullName(drop));
                    }
                }
            }
        }

        /// <summary>
        /// Al empezar la temporada se sortea quién se retira al terminarla (desde la edad de retiro, más probable cuanto mayor). El del club del usuario
        /// lo anuncia en el buzón: esa es su última temporada.
        /// </summary>
        internal void AnnounceRetirements()
        {
            foreach (Player p in Data.Players.Values.Where(x => x.ClubId > 0).OrderBy(x => x.Id))
            {
                if (!Data.Conditions.TryGetValue(p.Id, out PlayerCondition cond))
                {
                    continue;
                }

                cond.RetiringAtEnd = _history.ShouldRetire(p, Data.Today, new Common.SeededRandom(Mix(p.Id * RetirementSalt + Data.Season)));
                if (cond.RetiringAtEnd && p.ClubId == Data.UserClubId)
                {
                    _inbox.Post("news.last_season", FullName(p), Num(p.AgeOn(Data.Today)));
                }
            }
        }

        private const long RetirementSalt = 7919L;

        /// <summary>Si el jugador anunció que esta es su última temporada.</summary>
        /// <param name="playerId">Jugador.</param>
        public bool IsRetiringThisSeason(int playerId) => Data.Conditions.TryGetValue(playerId, out PlayerCondition c) && c.RetiringAtEnd;

        /// <summary>Estadísticas de la temporada en los partidos de la reserva (null si todavía no jugó).</summary>
        /// <param name="playerId">Jugador.</param>
        public CardStats ReserveStatsOf(int playerId) => Data.ReserveStats.TryGetValue(playerId, out CardStats s) ? s : null;

        /// <summary>Estadísticas de la temporada en los partidos de primera (null si todavía no jugó).</summary>
        /// <param name="playerId">Jugador.</param>
        public CardStats FirstTeamStatsOf(int playerId) => Data.SeasonStats.TryGetValue(playerId, out CardStats s) ? s : null;

        /// <summary>
        /// Plantel con el que se juega un partido: el de primera y, si por lesiones, sanciones o bajas no alcanzan los jugadores disponibles
        /// (<see cref="CareerConfig.EmergencyCallUpTarget"/>), los mejores de la reserva a partir de la edad mínima, como hace cualquier club con sus juveniles.
        /// Siguen en la reserva; al jugar, debutan.
        /// </summary>
        /// <param name="clubId">Club.</param>
        public List<Player> MatchSquad(int clubId)
        {
            List<Player> squad = Squad(clubId);
            int available = AvailableIn(squad);
            if (available >= _cfg.Career.EmergencyCallUpTarget)
            {
                return squad;
            }

            foreach (Player kid in ReserveSquad(clubId).Where(k => k.AgeOn(Data.Today) >= _cfg.Career.MinFirstTeamAge && Data.Conditions[k.Id].Available)
                         .OrderByDescending(k => PlayerRatings.Overall(k.Attributes, k.Position)).ThenBy(k => k.Id))
            {
                if (available >= _cfg.Career.EmergencyCallUpTarget)
                {
                    break;
                }

                squad.Add(kid);
                available++;
            }

            return squad;
        }

        private int AvailableIn(List<Player> squad) => squad.Count(p => !Data.Conditions.TryGetValue(p.Id, out PlayerCondition c) || c.Available);

        /// <summary>Completa el plantel del club del usuario para que siempre haya un once.</summary>
        private void EnsurePlayableSquad() => EnsurePlayableSquad(Data.UserClubId, UserFormation().Slots.Length);

        /// <summary>
        /// Si un club no llega a los jugadores que pide la formación (contratos vencidos sin renovar, lesiones, bajas), completa con la
        /// reserva sin límite de edad y, si hace falta, ficha libres de urgencia por un año al sueldo que piden: el partido siempre se puede jugar.
        /// </summary>
        /// <param name="clubId">Club.</param>
        /// <param name="needed">Jugadores que hacen falta.</param>
        private void EnsurePlayableSquad(int clubId, int needed)
        {
            List<Player> squad = MatchSquad(clubId);
            int available = AvailableIn(squad);
            if (available >= needed)
            {
                return;
            }

            foreach (Player kid in ReserveSquad(clubId).Where(k => Data.Conditions[k.Id].Available && !squad.Contains(k))
                         .OrderByDescending(k => PlayerRatings.Overall(k.Attributes, k.Position)).ThenBy(k => k.Id).ToList())
            {
                if (available >= needed)
                {
                    return;
                }

                Data.Conditions[kid.Id].InReserve = false; // sube a primera de forma definitiva
                available++;
            }

            bool mine = clubId == Data.UserClubId;
            foreach (Player free in Data.Players.Values.Where(x => IsFreeAgent(x) && !(mine && ReleasedByUs(x.Id)) && Data.Conditions[x.Id].Available).OrderByDescending(p => PlayerRatings.Overall(p.Attributes, p.Position)).ThenBy(p => p.Id).ToList())
            {
                if (available >= needed)
                {
                    break;
                }

                SignPlayer(free, clubId, mine ? FreeAgentWage(free) : AiFreeWage(free), 1);
                if (mine)
                {
                    _inbox.Post("news.emergency_signing", FullName(free));
                }

                available++;
            }
        }

        private const int InitialReserveBatches = 3;

        /// <summary>
        /// Camada de juveniles de un club: los deja en la reserva con contrato de juvenil.
        /// </summary>
        /// <param name="club">Club.</param>
        /// <param name="rngKey">Clave del azar.</param>
        /// <param name="extraYears">Años que se les suman a la edad de la camada (las tandas iniciales tienen 16 a 19 años).</param>
        /// <param name="contractEnd">Fin del contrato.</param>
        /// <param name="fixedRng">
        /// Azar fijo (la reserva inicial): con él tampoco cuenta el técnico juvenil, que cambia de una partida a otra, y se usa la capacidad media; así cada
        /// club arranca siempre con los mismos juveniles.
        /// </param>
        private void AddYouthIntake(Club club, string rngKey, int extraYears, DateTime contractEnd, IRandom fixedRng = null)
        {
            CareerConfig cc = _cfg.Career;
            int ability = fixedRng != null ? cc.StaffAbilityPivot : YouthCoachAbility(club.Id);
            foreach (Player p in _youth.Generate(club.Id, Data.Facilities[club.Id][FacilityKind.YouthAcademy].Level,
                         ability, Data.Today, fixedRng ?? _dayRng.Fork(rngKey), YouthProjectBonus(club.Id) + PrestigeBonus(club.Id)))
            {
                p.BirthDate = p.BirthDate.AddYears(-extraYears);
                p.Contract = new Contract { WeeklyWage = _market.WageDemand(p, PlayingTimePromise.Youngster), ExpiresOn = contractEnd };
                p.Contract.WeeklyWage = (long)(p.Contract.WeeklyWage * (double)cc.YouthWageFactor); // contrato de juvenil
                Data.Players[p.Id] = p;
                Data.Conditions[p.Id] = new PlayerCondition { PlayerId = p.Id, InReserve = true, Debuted = false };
            }
        }

        // A los clubes de más prestigio llegan mejores chicos; se compara con el promedio de la partida, para que el nivel de todos no suba con el prestigio general.
        private float PrestigeBonus(int clubId) =>
            (float)(Data.Finances[clubId].Reputation - Data.Clubs.Average(c => Data.Finances[c.Id].Reputation)) * _cfg.Career.YouthPotentialPerPrestige;

        private const string YouthScaleKey = "youth_scale";

        /// <summary>
        /// Las partidas guardadas antes de D-319 tienen a los juveniles con el potencial pensado como la media que se ve, pero guardado como si fuera
        /// el de la escala del crecimiento: se frenaban unos diez puntos antes de lo prometido. Se corrige una sola vez, en todos los clubes por igual.
        /// </summary>
        private void UpgradeYouthScale()
        {
            if (Data.Ops.Blobs.ContainsKey(YouthScaleKey))
            {
                return;
            }

            Data.Ops.Blobs[YouthScaleKey] = "1";
            // Los juveniles se numeran después que todos los jugadores del archivo: desde el primero que se reconoce, los siguientes también lo son.
            int first = Data.Conditions.Values.Where(c => c.InReserve && !c.Debuted && !OutsideMarket.Owns(c.PlayerId)).Select(c => c.PlayerId).DefaultIfEmpty(int.MaxValue).Min();
            foreach (Player p in Data.Players.Values.Where(p => p.Id >= first && !OutsideMarket.Owns(p.Id)).Concat(_prospects.Select(x => x.Player)))
            {
                p.Potential = (int)Math.Min(AttributeScale.Max, Math.Round(p.Potential + RosterFactory.GrowthShift(p.Position)));
            }
        }

        /// <summary>Solo para las pruebas: deja la partida como las de antes de corregir la escala de los juveniles.</summary>
        internal static void TestForgetYouthScale(CareerData data) => data.Ops.Blobs.Remove(YouthScaleKey);

        /// <summary>Al empezar una partida nueva: cada club tiene ya juveniles de 16 a 19 años en su reserva (hasta el máximo de la reserva), para poder subirlos desde el primer día.</summary>
        private void SeedInitialReserve()
        {
            foreach (Club club in Data.Clubs)
            {
                for (int b = 0; b < InitialReserveBatches; b++)
                {
                    // La reserva inicial no depende de la semilla de la partida: cada club arranca siempre con los mismos juveniles.
                    AddYouthIntake(club, "reservainicial" + club.Id + "_" + b, b, ContractEnd(_cfg.Career.YouthContractYears + b), new SeededRandom(HashUtil.Fnv1a64("reservainicial:" + club.Name + ":" + b)));
                }

                // Lo que pasa del máximo se descarta sin más (todavía no existía: no queda como jugador libre).
                int max = club.Id == Data.UserClubId ? _cfg.Career.MaxReserveSize : _cfg.Career.MaxAiReserveSize;
                foreach (Player extra in ReserveSquad(club.Id).OrderBy(p => p.Potential).ThenBy(p => p.Id).Take(Math.Max(0, ReserveSquad(club.Id).Count - max)).ToList())
                {
                    Data.Players.Remove(extra.Id);
                    Data.Conditions.Remove(extra.Id);
                }

                FixShirtNumbers(Data, club.Id); // también los juveniles llevan dorsal
            }
        }
    }
}
