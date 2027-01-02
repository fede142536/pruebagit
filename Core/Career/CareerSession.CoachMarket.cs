using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Common;
using Football.Core.Competitions;
using Football.Core.Domain;

namespace Football.Core.Career
{
    /// <summary>Contrato del DT con su club y lo que lleva ganado en la carrera.</summary>
    public sealed class ManagerContract
    {
        /// <summary>Sueldo semanal (pesos); 0 si está sin club.</summary>
        public long WeeklyWage;
        /// <summary>Hasta cuándo es el contrato (fines de junio o de diciembre).</summary>
        public DateTime End;
        /// <summary>Última temporada del contrato.</summary>
        public int EndSeason => End.Year;
        /// <summary>Lo que el club exige cada temporada para seguir en el cargo.</summary>
        public ClubDemand Demand = new ClubDemand();
        /// <summary>Exigencia propia de una temporada: la de quien llegó con el año empezado, o la vieja hasta que rija la de la renovación (null = la del contrato).</summary>
        public ClubDemand SeasonDemand;
        /// <summary>Temporada en la que vale <see cref="SeasonDemand"/>.</summary>
        public int DemandSeason;
        /// <summary>Decidió no renovar: cuando venza, se va.</summary>
        public bool Leaving;
        /// <summary>Desde cuándo dirige al club (o desde cuándo está sin club).</summary>
        public DateTime Since;
        /// <summary>Total cobrado en la carrera (sueldos e indemnizaciones).</summary>
        public long Earned;
    }

    /// <summary>Un club que está sin técnico y busca uno.</summary>
    public sealed class CoachVacancy
    {
        /// <summary>Club.</summary>
        public int ClubId;
        /// <summary>Quién lo dirigía.</summary>
        public string Previous = string.Empty;
        /// <summary>Identificador del técnico anterior (0 si era el usuario).</summary>
        public int PreviousId;
        /// <summary>Desde cuándo está sin técnico.</summary>
        public DateTime Since;
        /// <summary>Cuándo decide a quién llamar.</summary>
        public DateTime CallOn;
        /// <summary>Cuándo contrata a otro.</summary>
        public DateTime Until;
        /// <summary>Ya decidió si llama al usuario.</summary>
        public bool Called;
        /// <summary>El usuario se postuló.</summary>
        public bool Applied;
        /// <summary>El club descartó la postulación del usuario (o el usuario rechazó la oferta).</summary>
        public bool Closed;
    }

    /// <summary>Qué chances tiene el usuario de que un club sin técnico lo elija si se postula.</summary>
    public enum ApplyOutlook
    {
        /// <summary>El club busca a alguien de más cartel: no lo va a tener en cuenta.</summary>
        OutOfReach,
        /// <summary>Difícil: el club está por encima de su cartel.</summary>
        LongShot,
        /// <summary>Buenas chances.</summary>
        Good
    }

    // Mercado de técnicos: el DT tiene contrato y sueldo; los clubes que se quedan sin técnico buscan otro durante unos días y pueden llamar al usuario
    // (o el usuario se postula). Se puede renunciar y seguir la carrera sin club: el tiempo pasa, la computadora dirige al club que se dejó y, tarde o
    // temprano, un club sin técnico llama. Sin club, CareerData.UserClubId vale 0. Se guarda como texto en OperationsState.Blobs.
    public sealed partial class CareerSession
    {
        private const string ContractKey = "dtcontract", VacanciesKey = "dtvacancies", FreeKey = "dtfree", LastClubKey = "dtlast";
        private const int VacancyFields = 9;
        private readonly List<CoachVacancy> _vacancies = new List<CoachVacancy>();
        private ManagerContract _contract = new ManagerContract();
        private DateTime _noOffersSince; // sin club: desde cuándo no hay ninguna oferta sobre la mesa
        private int _lastClub;           // último club que dejó (0 = ninguno) y cuándo
        private DateTime _leftOn;

        private static readonly string[] CoachFirstNames =
        {
            "Aníbal", "Ariel", "Bernardo", "Cristian", "Damián", "Edgardo", "Emilio", "Ernesto", "Fabricio", "Fernando", "Gerardo", "Germán", "Gregorio", "Guillermo",
            "Hernán", "Humberto", "Ismael", "Javier", "Leonel", "Lisandro", "Marcos", "Mauricio", "Nicanor", "Osvaldo", "Patricio", "Rodolfo", "Rubén", "Santiago", "Ulises", "Walter"
        };

        private static readonly string[] CoachLastNames =
        {
            "Aguilera", "Alderete", "Barrientos", "Bentancor", "Bordón", "Cáceres", "Carranza", "Casco", "Cejas", "Coronel", "Del Prado", "Esquivel", "Farías", "Fontana", "Garay",
            "Giachello", "Heredia", "Iturbe", "Lagos", "Lescano", "Machado", "Mansilla", "Narváez", "Olmedo", "Peñaloza", "Quinteros", "Rearte", "Saldaño", "Tejeda", "Urquiza", "Valdivieso"
        };

        private CoachMarketConfig MarketCfg => _cfg.Career.Jobs.Market;

        /// <summary>El usuario dirige un club (falso mientras busca trabajo).</summary>
        public bool HasClub => Data.UserClubId > 0;

        /// <summary>Contrato del DT: sueldo, vencimiento y lo que lleva ganado.</summary>
        public ManagerContract MyContract => _contract;

        /// <summary>Clubes sin técnico, del de más a menos reputación.</summary>
        public List<CoachVacancy> Vacancies => _vacancies.OrderByDescending(v => Data.Finances[v.ClubId].Reputation).ThenBy(v => v.ClubId).ToList();

        /// <summary>Último club que dirigió antes de quedar libre (null si no dejó ninguno).</summary>
        public Club LastClub => _lastClub > 0 ? Data.Club(_lastClub) : null;

        /// <summary>Días que lleva sin club (0 si tiene).</summary>
        public int DaysWithoutClub => HasClub ? 0 : Math.Max(0, (int)(Data.Today - _contract.Since).TotalDays);

        // ------------------------------------------------------------------ guardado

        private void SyncCoachMarket()
        {
            Data.Ops.Blobs[ContractKey] = string.Join("|", _contract.WeeklyWage.ToString(Inv), _contract.End.Ticks.ToString(Inv), _contract.Since.Ticks.ToString(Inv), _contract.Earned.ToString(Inv),
                _contract.Demand.ToText(), _contract.SeasonDemand == null ? string.Empty : _contract.SeasonDemand.ToText(), _contract.DemandSeason.ToString(Inv), _contract.Leaving ? Yes : No);
            Data.Ops.Blobs[ProposalKey] = _proposal == null ? string.Empty : OfferText(_proposal);
            Data.Ops.Blobs[VacanciesKey] = string.Join(";", _vacancies.Select(v => string.Join("|", v.ClubId.ToString(Inv), Clean(v.Previous), v.PreviousId.ToString(Inv),
                v.Since.Ticks.ToString(Inv), v.CallOn.Ticks.ToString(Inv), v.Until.Ticks.ToString(Inv), v.Called ? Yes : No, v.Applied ? Yes : No, v.Closed ? Yes : No)));
            Data.Ops.Blobs[FreeKey] = HasClub ? string.Empty : _noOffersSince.Ticks.ToString(Inv);
            Data.Ops.Blobs[LastClubKey] = string.Join("|", _lastClub.ToString(Inv), _leftOn.Ticks.ToString(Inv), _lastPerformance.ToString("0.###", Inv));
        }

        private void RestoreCoachMarket()
        {
            _vacancies.Clear();
            foreach (string[] f in Records(LastClubKey, 3, 2))
            {
                _lastPerformance = f.Length == 3 ? float.Parse(f[2], Inv) : 0f;
                _lastClub = int.Parse(f[0], Inv);
                _leftOn = new DateTime(long.Parse(f[1], Inv));
            }

            if (IsFree(Data))
            {
                _noOffersSince = new DateTime(long.Parse(Data.Ops.Blobs[FreeKey], Inv));
            }

            foreach (string[] f in Records(ContractKey, ContractFields, FirstContractFields))
            {
                _contract = new ManagerContract { WeeklyWage = long.Parse(f[0], Inv), Since = new DateTime(long.Parse(f[2], Inv)), Earned = long.Parse(f[3], Inv) };
                if (f.Length == ContractFields)
                {
                    _contract.End = new DateTime(long.Parse(f[1], Inv));
                    _contract.Demand = ClubDemand.FromText(f[4]);
                    _contract.SeasonDemand = f[5].Length > 0 ? ClubDemand.FromText(f[5]) : null;
                    _contract.DemandSeason = int.Parse(f[6], Inv);
                    _contract.Leaving = f[7] == Yes;
                }
                else if (HasClub && _contract.WeeklyWage > 0)
                {
                    // Contrato de antes de D-339: decía solo el año, y la exigencia arranca según cómo viene el equipo.
                    _contract.End = YearEnd(Math.Max(Data.Season, int.Parse(f[1], Inv)));
                    SetDemand(BaseDemand(Data.UserClubId));
                }
            }

            _proposal = HasClub ? ReadOffers(ProposalKey).FirstOrDefault() : null;

            foreach (string[] f in Records(VacanciesKey, VacancyFields))
            {
                var v = new CoachVacancy
                {
                    ClubId = int.Parse(f[0], Inv), Previous = f[1], PreviousId = int.Parse(f[2], Inv), Since = new DateTime(long.Parse(f[3], Inv)),
                    CallOn = new DateTime(long.Parse(f[4], Inv)), Until = new DateTime(long.Parse(f[5], Inv)), Called = f[6] == Yes, Applied = f[7] == Yes, Closed = f[8] == Yes
                };
                if (v.ClubId > 0 && v.ClubId != Data.UserClubId && Data.Club(v.ClubId) != null)
                {
                    _vacancies.Add(v);
                }
            }
        }

        /// <summary>La partida guardada es de un DT sin club (el club que figura guardado es solo una referencia).</summary>
        /// <param name="data">Partida.</param>
        internal static bool IsFree(CareerData data) => data.Ops.Blobs.TryGetValue(FreeKey, out string free) && long.TryParse(free, System.Globalization.NumberStyles.Integer, Inv, out _);

        /// <summary>
        /// Pone en orden a los técnicos al abrir la partida: el club del usuario no paga a otro DT (el DT es el usuario), no hay dos con el mismo nombre
        /// y las carreras anteriores al mercado de técnicos reciben su contrato.
        /// </summary>
        private void PrepareCoaches()
        {
            if (Data.TournamentOnly)
            {
                return;
            }

            foreach (StaffMember s in Data.Staff.Where(s => s.Role == StaffRole.Manager && HasClub && s.ClubId == Data.UserClubId))
            {
                s.ClubId = null;
            }

            var used = new HashSet<string>();
            foreach (StaffMember s in Data.Staff.Where(s => s.Role == StaffRole.Manager).OrderBy(s => s.FormerPlayerId.HasValue ? 0 : 1).ThenBy(s => s.Id))
            {
                if (!used.Add(s.Name) && !s.FormerPlayerId.HasValue)
                {
                    s.Name = CoachName(s.Id, used);
                    used.Add(s.Name);
                }
            }

            if (HasClub && _contract.WeeklyWage <= 0)
            {
                OpenTheCareer();
            }

            if (!Data.Ops.Blobs.ContainsKey(ContractKey)) // el contrato siempre se guarda; una lista de vacantes vacía, no
            {
                SeasonCoachChanges(announce: false); // carrera nueva, o de antes del mercado de técnicos: ya hay clubes buscando
            }
        }

        private static string CoachName(int seed, ICollection<string> used)
        {
            int total = CoachFirstNames.Length * CoachLastNames.Length;
            for (int i = 0; i < total; i++)
            {
                int k = (int)(((long)seed * 397 + i * 101L) % total); // 101 no divide a la cantidad de combinaciones: las recorre todas
                string name = CoachFirstNames[k % CoachFirstNames.Length] + " " + CoachLastNames[k / CoachFirstNames.Length];
                if (!used.Contains(name))
                {
                    return name;
                }
            }

            return CoachFirstNames[0] + " " + CoachLastNames[0];
        }

        // ------------------------------------------------------------------ cartel, sueldo y contrato

        /// <summary>Cartel del DT en el mercado (0 a 100): su reputación más una parte de la del club que dirige (o del último que dirigió).</summary>
        public float Prestige
        {
            get
            {
                float own = Data.Manager.Reputation;
                int club = HasClub ? Data.UserClubId : _lastClub;
                return club > 0 && Data.Finances.TryGetValue(club, out ClubFinances f) ? own + Math.Max(0f, f.Reputation - own) * MarketCfg.ClubPrestigeShare : own;
            }
        }

        /// <summary>Lo que un club le pagaría por semana al usuario: una parte de su masa salarial, más si el DT tiene más cartel que el club.</summary>
        /// <param name="clubId">Club.</param>
        public long WageAt(int clubId)
        {
            CoachMarketConfig mc = MarketCfg;
            float factor = MathUtil.Clamp(1f + (Prestige - ReputationOf(clubId)) * mc.WagePerReputation, mc.WageFactorMin, mc.WageFactorMax);
            float spread = 1f + (new SeededRandom(Mix(clubId * 7919L + 13)).NextFloat() * 2f - 1f) * mc.WageSpread;
            long payroll = clubId > 0 ? WeeklyWages(clubId)
                : _outside?.ClubOf(clubId) is OutsideClub foreign ? OutsideSquad(foreign).Sum(p => p.Contract?.WeeklyWage ?? 0L) : 0L;
            return RoundWage(payroll * (double)mc.WageShare * factor * spread);
        }

        private long RoundWage(double wage) => Math.Max(1L, (long)Math.Round(wage / MarketCfg.WageRounding)) * MarketCfg.WageRounding;

        private long MaxWageAt(int clubId) => RoundWage(WeeklyWages(clubId) * (double)MarketCfg.MaxWageShare);

        private void SignContract(long wage, DateTime end, ClubDemand demand)
        {
            _contract.WeeklyWage = wage;
            _contract.End = end;
            _contract.Since = Data.Today;
            _contract.Leaving = false;
            _proposal = null;
            SetDemand(demand);
        }

        /// <summary>Cobra el sueldo de la semana. Lo paga la directiva aparte: no sale del presupuesto de sueldos ni del de fichajes del club.</summary>
        private void PayManager() => _contract.Earned += HasClub ? _contract.WeeklyWage : 0L;

        // ------------------------------------------------------------------ irse del club

        /// <summary>Se puede renunciar ahora: dirige un club, no lo echaron y no hay un evento sin resolver.</summary>
        public bool CanResign => HasClub && !Data.TournamentOnly && !Data.Manager.Sacked && PendingEvent == null;

        /// <summary>Reputación que costaría renunciar hoy (0 si está por vencer).</summary>
        public float ResignCost => (_contract.End - Data.Today).TotalDays > MarketCfg.RenewalNoticeDays ? MarketCfg.ReputationOnResign : 0f;

        /// <summary>
        /// Renuncia: el DT queda libre y la carrera sigue sin club hasta que acepte una oferta. Las ofertas que ya tenía siguen en pie. Si hoy había partido, lo dirige
        /// el cuerpo técnico (se simula).
        /// </summary>
        /// <returns>Falso si no se puede renunciar ahora.</returns>
        public bool Resign()
        {
            if (!CanResign)
            {
                return false;
            }

            Data.Manager.Reputation = Math.Max(1f, Data.Manager.Reputation - ResignCost);
            string club = Data.Club(Data.UserClubId).Name;
            LeaveClub();
            _inbox.Post("news.dt_resigned", club);
            return true;
        }

        /// <summary>Tras un despido, no acepta ninguna oferta por ahora y sigue la carrera sin club (las ofertas quedan unos días más).</summary>
        /// <returns>Falso si no está despedido.</returns>
        public bool StayWithoutClub()
        {
            if (!Data.Manager.Sacked || !HasClub || Data.TournamentOnly)
            {
                return false;
            }

            LeaveClub();
            return true;
        }

        /// <summary>El DT deja su club: la computadora lo toma, busca técnico nuevo, y se borra lo que era del DT en ese club.</summary>
        private void LeaveClub()
        {
            int old = Data.UserClubId;
            _lastPerformance = Performance;
            DropProposal();
            ClearClubState(old);
            Data.UserClubId = 0;
            Data.Manager.Sacked = false;
            _lastClub = old;
            _leftOn = Data.Today;
            _contract.WeeklyWage = 0;
            _contract.End = default;
            _contract.SeasonDemand = null;
            _contract.Leaving = false;
            _contract.Since = Data.Today;
            _noOffersSince = Data.Today;
            _inbox.SetClub(0);
            PendingUserFixture = null;
            RefillAiSquads(new[] { old }); // el club sigue sin la persona: si lo dejó casi vacío, se arma ya y no al final de la temporada
            SettleTodaysMatches();
            EnsureIdentities();
            AssignIdentities(new[] { old }, null);
            OpenVacancy(Data.Club(old), Data.Manager.FullName, 0, _dayRng.Fork("renuncia" + old)).Closed = true; // no vuelve a llamar al que se acaba de ir
            SyncCoachMarket();
            SyncJobs();
        }

        /// <summary>Los partidos de hoy que esperaban al usuario se simulan: si no, quedarían sin jugar y la temporada nunca terminaría.</summary>
        private void SettleTodaysMatches()
        {
            foreach (Fixture f in Data.Fixtures.Where(f => !f.IsPlayed && f.Date <= Data.Today && !Involves(f, Data.UserClubId)).ToList())
            {
                Play(f, null);
            }

            AdvanceCup();
            AdvancePlayoffs();
            AdvancePromotion();
            CheckCompetitionEnds();
            TickContinental();
            TickWorld(true);
        }

        // ------------------------------------------------------------------ clubes sin técnico

        /// <summary>Vacante de un club (null si tiene técnico).</summary>
        /// <param name="clubId">Club.</param>
        public CoachVacancy VacancyOf(int clubId) => _vacancies.Find(v => v.ClubId == clubId);

        private static int Between(IRandom rng, int[] range) => rng.NextInt(range[0], range[1] + 1);

        private CoachVacancy OpenVacancy(Club club, string previous, int previousId, IRandom rng)
        {
            _vacancies.RemoveAll(x => x.ClubId == club.Id);
            var v = new CoachVacancy { ClubId = club.Id, Previous = previous, PreviousId = previousId, Since = Data.Today, CallOn = Data.Today.AddDays(Between(rng, MarketCfg.CallDays)) };
            v.Until = v.CallOn.AddDays(Between(rng, MarketCfg.AnswerDays));
            _vacancies.Add(v);
            return v;
        }

        /// <summary>Un club de la computadora se queda sin técnico (lo echó, se fue o no le renovó).</summary>
        private CoachVacancy DismissAiManager(Club club, StaffMember manager, IRandom rng, bool announce = true)
        {
            manager.ClubId = null;
            if (announce)
            {
                _inbox.Post("news.dt_vacant", club.Name, manager.Name);
            }

            return OpenVacancy(club, manager.Name, manager.Id, rng);
        }

        /// <summary>El club contrata técnico: uno libre o, a veces, el de un club más chico (que queda vacante).</summary>
        private void HireAiManager(CoachVacancy v, IRandom rng)
        {
            CoachMarketConfig mc = MarketCfg;
            Club club = Data.Club(v.ClubId);
            _vacancies.Remove(v);
            float reputation = Data.Finances[club.Id].Reputation;
            StaffMember next = null;
            if (_vacancies.Count < mc.MaxVacancies && rng.NextFloat() < mc.LureChance)
            {
                next = Data.Staff.Where(s => s.Role == StaffRole.Manager && s.ClubId > 0 && s.ClubId != club.Id && s.ClubId != Data.UserClubId
                        && reputation - Data.Finances[s.ClubId.Value].Reputation >= mc.LureGap[0] && reputation - Data.Finances[s.ClubId.Value].Reputation <= mc.LureGap[1])
                    .OrderByDescending(s => RecentPointsPerGame(s.ClubId.Value, out _)).ThenBy(s => s.Id).FirstOrDefault();
                if (next != null)
                {
                    DismissAiManager(Data.Club(next.ClubId.Value), next, rng);
                }
            }

            if (next == null)
            {
                int wanted = (int)MathUtil.Clamp(_cfg.Career.StaffAbilityPivot + (reputation - 50f) / 10f, 1f, 20f);
                List<StaffMember> free = Data.Staff.Where(s => !s.ClubId.HasValue && s.Role == StaffRole.Manager && s.Id != v.PreviousId)
                    .OrderBy(s => Math.Abs(s.Ability - wanted)).ThenBy(s => s.Id).Take(mc.Shortlist).ToList();
                next = free.Count > 0 ? free[rng.NextInt(0, free.Count)] : NewCoach(wanted, rng);
            }

            next.ClubId = club.Id;
            EnsureIdentities();
            AssignIdentities(new[] { club.Id }, null); // el DT nuevo arma el equipo según el plantel que encuentra
            _inbox.Post("news.dt_hired", club.Name, next.Name);
        }

        private StaffMember NewCoach(int ability, IRandom rng)
        {
            int id = Math.Max(Data.Staff.Count == 0 ? 1 : Data.Staff.Max(s => s.Id) + 1, _history.NextStaffId);
            _history.NextStaffId = id + 1;
            ability = Math.Max(1, Math.Min(20, ability + rng.NextInt(-World.NewAbilitySpread, World.NewAbilitySpread + 1)));
            var coach = new StaffMember
            {
                Id = id, Role = StaffRole.Manager, Ability = ability, WeeklyWage = ability * _cfg.Career.StaffWagePerAbility,
                Name = CoachName(id, new HashSet<string>(Data.Staff.Where(s => s.Role == StaffRole.Manager).Select(s => s.Name)))
            };
            Data.Staff.Add(coach);
            return coach;
        }

        // ------------------------------------------------------------------ cada día

        /// <summary>Movimiento diario del mercado: vencen ofertas, los clubes sin técnico eligen a quién llamar o contratan a otro y, si el usuario lleva mucho sin club, alguno lo llama.</summary>
        private void CoachMarketDay()
        {
            if (Data.TournamentOnly)
            {
                return;
            }

            ContractDay();
            IRandom rng = _dayRng.Fork("tecnicos");
            foreach (JobOffer o in _jobOffers.Where(o => o.Expires != default && o.Expires <= Data.Today).ToList())
            {
                _jobOffers.Remove(o);
                _inbox.Post("news.job_offer_gone", Data.Club(o.ClubId).Name);
            }

            foreach (CoachVacancy v in _vacancies.ToList())
            {
                if (!v.Called && v.CallOn <= Data.Today)
                {
                    Decide(v, rng);
                }

                if (v.Until <= Data.Today && _jobOffers.All(o => o.ClubId != v.ClubId))
                {
                    HireAiManager(v, rng);
                }
            }

            ReviewJobInterest(rng.Fork("interes"));
            if (!HasClub && !Data.Manager.Sacked)
            {
                if (_jobOffers.Count > 0)
                {
                    _noOffersSince = Data.Today;
                }
                else if ((Data.Today - _noOffersSince).TotalDays >= MarketCfg.WaitMaxDays)
                {
                    CallTheFreeManager(rng);
                }
            }

            SyncCoachMarket();
            SyncJobs();
        }

        // El club sin técnico decide si llama al usuario.
        private void Decide(CoachVacancy v, IRandom rng)
        {
            CoachMarketConfig mc = MarketCfg;
            v.Called = true;
            float roll = rng.NextFloat();
            if (v.Closed || Data.Manager.Sacked || _jobOffers.Count >= _cfg.Career.Jobs.MaxOffers)
            {
                return;
            }

            JobOffer offer = null;
            if (v.Applied)
            {
                ApplyOutlook outlook = OutlookOf(v.ClubId);
                float chance = outlook == ApplyOutlook.Good ? mc.AppliedChance : outlook == ApplyOutlook.LongShot ? mc.LongShotChance : 0f;
                offer = roll < chance ? new JobOffer { ClubId = v.ClubId, Reason = JobOfferReason.Vacancy, WeeklyWage = WageAt(v.ClubId) } : null;
            }
            else if (roll < (HasClub ? mc.EmployedChance : mc.FreeChance) * (1f + Performance * mc.PerformanceChance))
            {
                offer = OfferFrom(v.ClubId, rng);
            }

            if (offer != null)
            {
                v.Until = v.Until > Data.Today.AddDays(mc.AnswerDays[0]) ? v.Until : Data.Today.AddDays(mc.AnswerDays[0]);
                Offer(offer, v.Until);
            }
            else if (v.Applied)
            {
                v.Closed = true;
                _inbox.Post("news.job_refused", Data.Club(v.ClubId).Name);
            }
        }

        /// <summary>Oferta que un club sin técnico le haría al usuario por su cuenta (null si no le interesa o sabe que no lo tentaría).</summary>
        private JobOffer OfferFrom(int clubId, IRandom rng)
        {
            CoachMarketConfig mc = MarketCfg;
            float reputation = Data.Finances[clubId].Reputation;
            bool struggling = HasClub && (Performance <= mc.StrugglingPerformance || Data.Manager.Popularity < mc.EmployedPopularity);
            bool within = reputation <= Prestige + CallReach || (HasClub && !struggling && reputation <= Data.Finances[Data.UserClubId].Reputation); // quien dirige a uno más grande siempre interesa
            if (!within || (clubId == _lastClub && (Data.Today - _leftOn).TotalDays < mc.ReturnDays))
            {
                return null;
            }

            long wage = WageAt(clubId);
            if (!HasClub)
            {
                return new JobOffer { ClubId = clubId, Reason = JobOfferReason.Vacancy, WeeklyWage = wage };
            }

            if ((Data.Today - _contract.Since).TotalDays < mc.SettledDays)
            {
                return null;
            }

            float own = Data.Finances[Data.UserClubId].Reputation;
            if (struggling)
            {
                // Cuando no le va bien, los que llaman son más chicos y pagan lo suyo.
                return reputation < own ? new JobOffer { ClubId = clubId, Reason = JobOfferReason.FreshStart, WeeklyWage = wage } : null;
            }

            if (reputation > own)
            {
                return new JobOffer { ClubId = clubId, Reason = JobOfferReason.Poached, WeeklyWage = Math.Max(wage, _contract.WeeklyWage) };
            }

            // Un club más chico (o parecido) solo puede tentarlo con plata.
            long tempting = Math.Min(MaxWageAt(clubId), Math.Max(wage, RoundWage(_contract.WeeklyWage * (double)(mc.PayRaise[0] + rng.NextFloat() * (mc.PayRaise[1] - mc.PayRaise[0])))));
            return own - reputation <= mc.PayReach - Performance * mc.PerformancePayReach && tempting >= _contract.WeeklyWage * (double)mc.PayRaise[0]
                ? new JobOffer { ClubId = clubId, Reason = JobOfferReason.BetterPay, WeeklyWage = tempting } : null;
        }

        private void Offer(JobOffer offer, DateTime expires)
        {
            offer.Expires = expires;
            offer.End = ProposedEnd(offer.ClubId);
            offer.Demand = EasedDemand(offer.ClubId, BaseDemand(offer.ClubId));
            _jobOffers.RemoveAll(o => o.ClubId == offer.ClubId);
            _jobOffers.Add(offer);
            _inbox.Post("news.job_offer", Data.Club(offer.ClubId).Name, FormatWage(offer.WeeklyWage));
        }

        private string FormatWage(long pesos) => CareerMoney.Price(pesos, Currency, PesosPerDollar);

        /// <summary>Lleva demasiado tiempo sin ofertas: un club al alcance se queda sin técnico (o ya lo estaba) y lo llama.</summary>
        private void CallTheFreeManager(IRandom rng)
        {
            CoachMarketConfig mc = MarketCfg;
            bool Wants(int clubId) => Data.Finances[clubId].Reputation <= Prestige + CallReach && !(clubId == _lastClub && (Data.Today - _leftOn).TotalDays < mc.ReturnDays);
            CoachVacancy v = Vacancies.Find(x => !x.Closed && Wants(x.ClubId));
            if (v == null)
            {
                List<StaffMember> risky = Data.Staff.Where(s => s.Role == StaffRole.Manager && s.ClubId > 0 && Wants(s.ClubId.Value) && VacancyOf(s.ClubId.Value) == null)
                    .OrderByDescending(s => Data.Finances[s.ClubId.Value].Reputation).ThenBy(s => s.Id).Take(mc.Shortlist * 2)
                    .OrderBy(s => RecentPointsPerGame(s.ClubId.Value, out _)).ThenBy(s => s.Id).Take(mc.Shortlist).ToList();
                if (risky.Count == 0)
                {
                    risky = Data.Staff.Where(s => s.Role == StaffRole.Manager && s.ClubId > 0 && s.ClubId != _lastClub && VacancyOf(s.ClubId.Value) == null)
                        .OrderBy(s => Data.Finances[s.ClubId.Value].Reputation).ThenBy(s => s.Id).Take(1).ToList(); // nadie a su altura: el más humilde
                }

                if (risky.Count == 0)
                {
                    return;
                }

                StaffMember leaving = risky[rng.NextInt(0, risky.Count)];
                v = DismissAiManager(Data.Club(leaving.ClubId.Value), leaving, rng);
            }

            v.Called = true;
            v.Until = Data.Today.AddDays(Between(rng, mc.AnswerDays));
            Offer(new JobOffer { ClubId = v.ClubId, Reason = JobOfferReason.Vacancy, WeeklyWage = WageAt(v.ClubId) }, v.Until);
        }

        /// <summary>Al terminar la temporada, algunos clubes de la computadora cambian de técnico.</summary>
        /// <param name="announce">Avisa en el buzón (no, al armar el mercado de una carrera que empieza).</param>
        private void SeasonCoachChanges(bool announce = true)
        {
            if (Data.TournamentOnly)
            {
                return;
            }

            IRandom rng = _dayRng.Fork("tecnicos-temporada");
            foreach (Club club in Data.Clubs.Where(c => c.Division != CupGuestDivision && c.Id != Data.UserClubId).OrderBy(c => c.Id).ToList())
            {
                StaffMember manager = Data.Staff.Find(s => s.ClubId == club.Id && s.Role == StaffRole.Manager);
                if (rng.NextFloat() < MarketCfg.SeasonChangeChance && manager != null && _jobOffers.All(o => o.ClubId != club.Id))
                {
                    DismissAiManager(club, manager, rng, announce);
                }
            }
        }

        // ------------------------------------------------------------------ lo que hace el usuario

        /// <summary>El club de la oferta es más grande que el que dirige (o que el último que dirigió, si está sin club).</summary>
        /// <param name="offer">Oferta.</param>
        public bool IsBetterClub(JobOffer offer)
        {
            int own = HasClub ? Data.UserClubId : _lastClub;
            return own > 0 && ReputationOf(offer.ClubId) > ReputationOf(own);
        }

        /// <summary>La oferta paga más que el contrato vigente (sin contrato, siempre).</summary>
        /// <param name="offer">Oferta.</param>
        public bool IsBetterPay(JobOffer offer) => offer.WeeklyWage > _contract.WeeklyWage;

        /// <summary>Puesto de un club en la tabla anual de su división (0 si todavía no se jugó).</summary>
        /// <param name="clubId">Club.</param>
        public int LeaguePlace(int clubId)
        {
            if (clubId < 0) return 0;
            List<Standing> table = AnnualTable(Data.Season, Data.PrimeraSize > 0 ? Data.Club(clubId).Division : 1);
            return table.Any(r => r.Played > 0) ? table.FindIndex(r => r.ClubId == clubId) + 1 : 0;
        }

        /// <summary>Qué chances tendría de dirigir un club sin técnico si se postula.</summary>
        /// <param name="clubId">Club.</param>
        public ApplyOutlook OutlookOf(int clubId)
        {
            float gap = Data.Finances[clubId].Reputation - Prestige;
            return gap <= CallReach ? ApplyOutlook.Good : gap <= CallReach + MarketCfg.LongShotReach ? ApplyOutlook.LongShot : ApplyOutlook.OutOfReach;
        }

        /// <summary>Se puede postular a un club: está sin técnico, no lo descartó, no hay oferta de ese club y está a su alcance.</summary>
        /// <param name="clubId">Club.</param>
        public bool CanApply(int clubId)
        {
            CoachVacancy v = VacancyOf(clubId);
            return v != null && !v.Applied && !v.Closed && !Data.Manager.Sacked && _jobOffers.All(o => o.ClubId != clubId) && OutlookOf(clubId) != ApplyOutlook.OutOfReach;
        }

        /// <summary>Se postula para dirigir un club sin técnico: contesta en unos días.</summary>
        /// <param name="clubId">Club.</param>
        /// <returns>Falso si no se puede postular.</returns>
        public bool ApplyForJob(int clubId)
        {
            if (!CanApply(clubId))
            {
                return false;
            }

            CoachVacancy v = VacancyOf(clubId);
            DateTime answer = Data.Today.AddDays(Between(_dayRng.Fork("postulacion" + clubId), MarketCfg.ApplyDays));
            v.Applied = true;
            v.Called = false;
            v.CallOn = answer;
            v.Until = v.Until > answer ? v.Until : answer; // espera a contestar antes de contratar a otro
            SyncCoachMarket();
            return true;
        }

        /// <summary>Rechaza la oferta de un club: sale a buscar a otro.</summary>
        /// <param name="clubId">Club que ofreció.</param>
        /// <returns>Falso si no había oferta.</returns>
        public bool DeclineJob(int clubId)
        {
            if (_jobOffers.RemoveAll(o => o.ClubId == clubId) == 0)
            {
                return false;
            }

            CoachVacancy v = VacancyOf(clubId);
            if (v != null)
            {
                v.Closed = true;
                v.Until = Data.Today.AddDays(Between(_dayRng.Fork("rechazo" + clubId), MarketCfg.MoveOnDays));
            }

            if (!HasClub && _jobOffers.Count == 0)
            {
                _noOffersSince = Data.Today;
            }

            SyncCoachMarket();
            SyncJobs();
            return true;
        }

        internal void TestCoachMarketDay() => CoachMarketDay();
    }
}
