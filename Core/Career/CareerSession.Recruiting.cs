using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;

namespace Football.Core.Career
{
    /// <summary>Un reclutador: viaja a una provincia y vuelve con un informe de candidatos de 15 a 17 años.</summary>
    public sealed class Recruiter
    {
        /// <summary>Identificador.</summary>
        public int Id;
        /// <summary>Nombre.</summary>
        public string Name;
        /// <summary>Experiencia (0–5 estrellas): cuántos candidatos trae el informe.</summary>
        public int Experience;
        /// <summary>Opinión (0–5 estrellas): la calidad de los candidatos y lo preciso del informe.</summary>
        public int Opinion;
        /// <summary>Provincia de origen: ahí trae más y mejores candidatos.</summary>
        public string Home;
        /// <summary>Meses de viaje acumulados para la próxima estrella de experiencia.</summary>
        public int MonthsTravelled;
        /// <summary>Está contratado por el club del usuario (si no, está disponible para contratar).</summary>
        public bool Hired;
    }

    /// <summary>Un viaje de reclutamiento en curso.</summary>
    public sealed class RecruitTrip
    {
        /// <summary>Reclutador.</summary>
        public int RecruiterId;
        /// <summary>Provincia (clave de <see cref="RecruitingConfig.ProvinceKeys"/>).</summary>
        public string Province;
        /// <summary>Duración elegida (meses).</summary>
        public int Months;
        /// <summary>Puesto que se le pidió buscar (null = cualquiera).</summary>
        public Position? Focus;
        /// <summary>Salida.</summary>
        public DateTime Start;
        /// <summary>Regreso con el informe.</summary>
        public DateTime End;
    }

    /// <summary>Un candidato de un informe: el jugador real y lo que el reclutador cree de él.</summary>
    public sealed class RecruitProspect
    {
        /// <summary>El jugador (todavía sin club). Su potencial real no se muestra: la vista usa el rango.</summary>
        public Player Player;
        /// <summary>Provincia de origen.</summary>
        public string Province;
        /// <summary>Potencial según el informe: de qué a qué.</summary>
        public int PotentialLow, PotentialHigh;
        /// <summary>Media actual según el informe.</summary>
        public int EstimatedOverall;
        /// <summary>Reclutador que lo encontró.</summary>
        public int RecruiterId;
        /// <summary>Hasta cuándo se puede fichar.</summary>
        public DateTime ValidUntil;
    }

    /// <summary>Un juvenil de la reserva que cumplió la edad y pidió la salida.</summary>
    public sealed class LeaveRequest
    {
        /// <summary>Jugador.</summary>
        public int PlayerId;
        /// <summary>Hasta cuándo se le puede ofrecer contrato; pasada la fecha se va libre.</summary>
        public DateTime Deadline;
    }

    /// <summary>Cuánto interesa un candidato a otros clubes (cuanto más, antes se lo llevan).</summary>
    public enum RivalInterest
    {
        /// <summary>Nadie lo sigue.</summary>
        None,
        /// <summary>Algún club lo mira.</summary>
        Low,
        /// <summary>Se lo pueden llevar en cualquier momento.</summary>
        High
    }

    /// <summary>Criterio para ordenar los candidatos de los informes.</summary>
    public enum ProspectSort
    {
        /// <summary>Mayor potencial estimado primero.</summary>
        Potential,
        /// <summary>Mayor media estimada primero.</summary>
        Rating,
        /// <summary>Más joven primero.</summary>
        Age,
        /// <summary>Por puesto, del arquero al delantero.</summary>
        Position,
        /// <summary>El que vence antes, primero.</summary>
        Expiry
    }

    /// <summary>Resultado de una acción de reclutamiento.</summary>
    public enum RecruitResult
    {
        /// <summary>Hecho.</summary>
        Done,
        /// <summary>No existe o no corresponde.</summary>
        NotFound,
        /// <summary>Ya hay reclutadores contratados hasta el máximo.</summary>
        TooManyRecruiters,
        /// <summary>El reclutador ya está de viaje.</summary>
        Busy,
        /// <summary>Duración o provincia inválidas.</summary>
        Invalid,
        /// <summary>No alcanza el dinero en caja.</summary>
        NoMoney,
        /// <summary>La reserva está completa.</summary>
        ReserveFull,
        /// <summary>Aceptó el contrato profesional.</summary>
        Accepted,
        /// <summary>Rechazó el contrato y se va del club.</summary>
        Refused,
        /// <summary>No se pudo subir a primera (por ejemplo, cupo de extranjeros).</summary>
        CannotPromote
    }

    // Reclutamiento de juveniles: hasta 5 reclutadores (experiencia y opinión de 0 a 5 estrellas) viajan 3, 6, 9 o 12 meses a una provincia y vuelven con un
    // informe de candidatos de 15 a 17 años; el usuario elige a quién sumar a la reserva (con el tope de la reserva). A los 18 años los de la reserva pueden pedir la
    // salida: se les ofrece contrato profesional o se van. Todo se guarda como texto en OperationsState.Blobs (sin cambiar el esquema).
    public sealed partial class CareerSession
    {
        private const string RecruitersKey = "recruiters", TripsKey = "rtrips", ProspectsKey = "prospects", LeaveKey = "leavereq", OriginsKey = "origins", PoolDateKey = "recruitpool";
        private readonly List<Recruiter> _recruiters = new List<Recruiter>();
        private readonly List<RecruitTrip> _trips = new List<RecruitTrip>();
        private readonly List<RecruitProspect> _prospects = new List<RecruitProspect>();
        private readonly List<LeaveRequest> _leaveRequests = new List<LeaveRequest>();
        private readonly Dictionary<int, string> _origins = new Dictionary<int, string>();
        private const int MaxStars = 5;
        private DateTime _poolDate = DateTime.MinValue;
        private int _nextRecruiterId = 1;

        private static readonly string[] RecruiterFirstNames = { "Ariel", "Beto", "Claudio", "Darío", "Esteban", "Fabián", "Gustavo", "Horacio", "Iván", "Julio", "Kevin", "Leandro", "Marcelo", "Norberto", "Omar", "Rubén" };
        private static readonly string[] RecruiterLastNames = { "Acosta", "Bustos", "Cabrera", "Domínguez", "Escobar", "Figueroa", "Godoy", "Herrera", "Leiva", "Molina", "Nuñez", "Ortiz", "Peralta", "Rojas", "Suárez", "Villalba" };

        /// <summary>Datos de reclutamiento del archivo de balance.</summary>
        public RecruitingConfig Recruiting => _cfg.Career.Recruiting;

        /// <summary>Reclutadores contratados por el club del usuario.</summary>
        public List<Recruiter> HiredRecruiters => _recruiters.Where(r => r.Hired).OrderBy(r => r.Id).ToList();

        /// <summary>Reclutadores disponibles para contratar (se renuevan cada tanto).</summary>
        public List<Recruiter> AvailableRecruiters
        {
            get
            {
                if (_poolDate == DateTime.MinValue)
                {
                    RefreshRecruiterPool(); // la primera vez que se abre la pantalla, antes del primer lunes
                }

                return _recruiters.Where(r => !r.Hired).OrderBy(r => r.Id).ToList();
            }
        }

        /// <summary>Viajes en curso.</summary>
        public List<RecruitTrip> ActiveTrips => _trips.OrderBy(t => t.End).ToList();

        /// <summary>Candidatos de los informes que todavía se pueden fichar.</summary>
        public List<RecruitProspect> Prospects => _prospects.OrderBy(p => p.ValidUntil).ThenBy(p => p.Player.Id).ToList();

        /// <summary>Pedidos de salida de juveniles de 18 años o más, abiertos.</summary>
        public List<LeaveRequest> LeaveRequests => _leaveRequests.OrderBy(l => l.Deadline).ToList();

        /// <summary>El reclutador está de viaje.</summary>
        /// <param name="recruiterId">Reclutador.</param>
        public bool IsOnTrip(int recruiterId) => _trips.Any(t => t.RecruiterId == recruiterId);

        /// <summary>Viaje en curso de un reclutador, o null si no está de viaje.</summary>
        /// <param name="recruiterId">Reclutador.</param>
        public RecruitTrip TripOf(int recruiterId) => _trips.Find(t => t.RecruiterId == recruiterId);

        /// <summary>Candidatos ordenados según el informe (nunca por el potencial real, que no se ve).</summary>
        /// <param name="sort">Criterio.</param>
        public List<RecruitProspect> SortedProspects(ProspectSort sort)
        {
            IOrderedEnumerable<RecruitProspect> sorted;
            switch (sort)
            {
                case ProspectSort.Rating: sorted = _prospects.OrderByDescending(p => p.EstimatedOverall); break;
                case ProspectSort.Age: sorted = _prospects.OrderByDescending(p => p.Player.BirthDate); break;
                case ProspectSort.Position: sorted = _prospects.OrderBy(p => p.Player.Position).ThenByDescending(p => p.PotentialLow + p.PotentialHigh); break;
                case ProspectSort.Expiry: sorted = _prospects.OrderBy(p => p.ValidUntil); break;
                default: sorted = _prospects.OrderByDescending(p => p.PotentialLow + p.PotentialHigh); break;
            }

            return sorted.ThenBy(p => p.Player.Id).ToList();
        }

        /// <summary>Provincia de origen de un juvenil reclutado (null si no vino de un reclutamiento).</summary>
        /// <param name="playerId">Jugador.</param>
        public string OriginOf(int playerId) => _origins.TryGetValue(playerId, out string province) ? province : null;

        /// <summary>Sueldo semanal de un reclutador: sube con sus estrellas.</summary>
        /// <param name="r">Reclutador.</param>
        public long RecruiterWage(Recruiter r) => Recruiting.RecruiterWageBase + Recruiting.RecruiterWagePerStar * (r.Experience + r.Opinion);

        /// <summary>Viáticos de un viaje de esos meses (se pagan al salir).</summary>
        /// <param name="months">Meses.</param>
        public long TripCost(int months) => Recruiting.TripExpensePerMonth * months;

        /// <summary>Talento relativo de una provincia (1,0 = normal).</summary>
        /// <param name="province">Clave de la provincia.</param>
        public float ProvinceTalent(string province)
        {
            int i = Array.IndexOf(Recruiting.ProvinceKeys, province);
            return i >= 0 && i < Recruiting.ProvinceTalent.Length ? Recruiting.ProvinceTalent[i] : 1f;
        }

        /// <summary>Cuántos candidatos trae un reclutador en un viaje de esos meses (los que se esperan; el azar no cambia la cuenta).</summary>
        /// <param name="r">Reclutador.</param>
        /// <param name="months">Meses.</param>
        public int ExpectedCandidates(Recruiter r, int months)
        {
            int i = Array.IndexOf(Recruiting.TripMonths, months);
            if (i < 0 || i >= Recruiting.CandidatesByMonths.Length)
            {
                return 0;
            }

            float scale = Recruiting.ExperienceBaseScale + Recruiting.ExperienceScalePerStar * Clamp(r.Experience, 0, 5);
            return Math.Max(1, (int)Math.Round(Recruiting.CandidatesByMonths[i] * scale));
        }

        /// <summary>Candidatos que se esperan de un viaje concreto: cuenta también si es la provincia del reclutador y si busca un puesto puntual.</summary>
        /// <param name="r">Reclutador.</param>
        /// <param name="months">Meses.</param>
        /// <param name="province">Provincia de destino.</param>
        /// <param name="focus">Puesto pedido (null = cualquiera).</param>
        public int ExpectedCandidates(Recruiter r, int months, string province, Position? focus)
        {
            float scale = (r.Home == province ? Recruiting.HomeCandidatesScale : 1f) * (focus.HasValue ? Recruiting.FocusCandidatesScale : 1f);
            int general = ExpectedCandidates(r, months);
            return general == 0 ? 0 : Math.Max(1, (int)Math.Round(general * scale));
        }

        /// <summary>Cuántos de los candidatos de un viaje con puesto pedido juegan en él, como mínimo.</summary>
        /// <param name="candidates">Candidatos del viaje.</param>
        public int FocusedCandidates(int candidates) => Math.Min(candidates, Math.Max(1, (int)Math.Round(candidates * Recruiting.FocusShare)));

        /// <summary>Probabilidad semanal de que otro club fiche a un candidato: crece con el potencial del informe y es cero los primeros días.</summary>
        /// <param name="prospect">Candidato.</param>
        public float RivalChance(RecruitProspect prospect)
        {
            RecruitingConfig rc = Recruiting;
            DateTime reported = prospect.ValidUntil.AddDays(-rc.ProspectValidDays);
            return (Data.Today - reported).TotalDays < rc.RivalGraceDays ? 0f : RivalChanceAfterGrace(prospect);
        }

        private float RivalChanceAfterGrace(RecruitProspect prospect)
        {
            float estimated = (prospect.PotentialLow + prospect.PotentialHigh) * 0.5f;
            return Math.Max(0f, Math.Min(Recruiting.RivalChanceMax, (estimated - Recruiting.RivalPotentialThreshold) * Recruiting.RivalChancePerPoint));
        }

        /// <summary>Interés de otros clubes por un candidato (se muestra desde el primer día, aunque todavía no puedan ficharlo).</summary>
        /// <param name="prospect">Candidato.</param>
        public RivalInterest InterestIn(RecruitProspect prospect)
        {
            float chance = RivalChanceAfterGrace(prospect);
            return chance <= 0f ? RivalInterest.None : chance < Recruiting.RivalHighInterest ? RivalInterest.Low : RivalInterest.High;
        }

        /// <summary>Compensación que paga otro club por llevarse a un juvenil de la reserva: parte de su valor más un monto por año de formación.</summary>
        /// <param name="p">Jugador.</param>
        public long YouthCompensation(Player p)
        {
            int years = Math.Max(0, (int)((Data.Today - p.JoinedOn).TotalDays / 365.25));
            return (long)(_market.Value(p, Data.Today) * (double)Recruiting.CompensationValueShare) + Recruiting.CompensationPerYear * years;
        }

        private static int Clamp(int value, int min, int max) => Math.Max(min, Math.Min(max, value));

        /// <summary>Contrata a un reclutador disponible (cobra su sueldo cada semana).</summary>
        /// <param name="recruiterId">Reclutador.</param>
        public RecruitResult HireRecruiter(int recruiterId)
        {
            Recruiter r = _recruiters.Find(x => x.Id == recruiterId && !x.Hired);
            if (r == null)
            {
                return RecruitResult.NotFound;
            }

            if (_recruiters.Count(x => x.Hired) >= Recruiting.MaxRecruiters)
            {
                return RecruitResult.TooManyRecruiters;
            }

            r.Hired = true;
            return RecruitResult.Done;
        }

        /// <summary>Despide a un reclutador (si estaba de viaje, el viaje se cancela sin devolver los viáticos).</summary>
        /// <param name="recruiterId">Reclutador.</param>
        public RecruitResult FireRecruiter(int recruiterId)
        {
            Recruiter r = _recruiters.Find(x => x.Id == recruiterId && x.Hired);
            if (r == null)
            {
                return RecruitResult.NotFound;
            }

            _trips.RemoveAll(t => t.RecruiterId == recruiterId);
            _recruiters.Remove(r);
            return RecruitResult.Done;
        }

        /// <summary>Manda a un reclutador a una provincia por 3, 6, 9 o 12 meses; paga los viáticos al salir.</summary>
        /// <param name="recruiterId">Reclutador.</param>
        /// <param name="province">Clave de la provincia.</param>
        /// <param name="months">Meses (uno de <see cref="RecruitingConfig.TripMonths"/>).</param>
        /// <param name="focus">Puesto a buscar (null = cualquiera).</param>
        public RecruitResult StartRecruitTrip(int recruiterId, string province, int months, Position? focus = null)
        {
            Recruiter r = _recruiters.Find(x => x.Id == recruiterId && x.Hired);
            if (r == null)
            {
                return RecruitResult.NotFound;
            }

            if (IsOnTrip(recruiterId))
            {
                return RecruitResult.Busy;
            }

            if (Array.IndexOf(Recruiting.TripMonths, months) < 0 || Array.IndexOf(Recruiting.ProvinceKeys, province) < 0)
            {
                return RecruitResult.Invalid;
            }

            long cost = TripCost(months);
            ClubFinances money = Data.Finances[Data.UserClubId];
            if (money.Cash < cost)
            {
                return RecruitResult.NoMoney;
            }

            money.Record(Data.Today, FinanceCategory.Wages, -cost);
            _trips.Add(new RecruitTrip { RecruiterId = recruiterId, Province = province, Months = months, Focus = focus, Start = Data.Today, End = Data.Today.AddMonths(months) });
            return RecruitResult.Done;
        }

        /// <summary>Suma a un candidato a la reserva con contrato de juvenil. Falla si la reserva está completa.</summary>
        /// <param name="playerId">Candidato.</param>
        public RecruitResult SignProspect(int playerId)
        {
            RecruitProspect prospect = _prospects.Find(p => p.Player.Id == playerId);
            if (prospect == null)
            {
                return RecruitResult.NotFound;
            }

            if (ReserveSquad(Data.UserClubId).Count >= _cfg.Career.MaxReserveSize)
            {
                return RecruitResult.ReserveFull;
            }

            Player p = prospect.Player;
            p.ClubId = Data.UserClubId;
            p.JoinedOn = Data.Today;
            p.Contract = YouthContract(p);
            Data.Players[p.Id] = p;
            Data.Conditions[p.Id] = new PlayerCondition { PlayerId = p.Id, InReserve = true, Debuted = false };
            _origins[p.Id] = prospect.Province;
            _prospects.Remove(prospect);
            FixShirtNumbers(Data, Data.UserClubId);
            return RecruitResult.Done;
        }

        /// <summary>Descarta a un candidato del informe.</summary>
        /// <param name="playerId">Candidato.</param>
        public bool DismissProspect(int playerId) => _prospects.RemoveAll(p => p.Player.Id == playerId) > 0;

        /// <summary>Le ofrece contrato profesional a un juvenil que pidió la salida: puede aceptar (sube a primera) o rechazar y se va libre.</summary>
        /// <param name="playerId">Jugador.</param>
        public RecruitResult OfferProfessionalContract(int playerId)
        {
            LeaveRequest request = _leaveRequests.Find(l => l.PlayerId == playerId);
            if (request == null || !Data.Players.ContainsKey(playerId))
            {
                return RecruitResult.NotFound;
            }

            if (CanPromote(playerId) != SquadMove.Done)
            {
                return RecruitResult.CannotPromote;
            }

            RecruitingConfig rc = Recruiting;
            PlayerCondition cond = Data.Conditions[playerId];
            int academy = Data.Facilities[Data.UserClubId][FacilityKind.YouthAcademy].Level;
            float chance = Math.Max(rc.OfferAcceptMin, Math.Min(rc.OfferAcceptMax, rc.OfferAcceptBase + rc.OfferAcceptPerMorale * (cond.Morale - 50f) + rc.OfferAcceptPerAcademyLevel * (academy - 3)));
            _leaveRequests.Remove(request);
            if (_dayRng.Fork("oferta" + playerId + "-" + Data.Today.Ticks).NextFloat() < chance)
            {
                Promote(playerId);
                return RecruitResult.Accepted;
            }

            ReleaseYouth(playerId, "news.leave_refused");
            return RecruitResult.Refused;
        }

        /// <summary>Lo deja ir: ficha por otro club, que paga la compensación (con el libro cerrado, se va cuando abra), o queda libre si ninguno puede pagarla.</summary>
        /// <param name="playerId">Jugador.</param>
        public RecruitResult LetYouthGo(int playerId)
        {
            LeaveRequest request = _leaveRequests.Find(l => l.PlayerId == playerId);
            if (request == null || !Data.Players.ContainsKey(playerId))
            {
                return RecruitResult.NotFound;
            }

            _leaveRequests.Remove(request);
            ReleaseYouth(playerId, null);
            return RecruitResult.Done;
        }

        private void ReleaseYouth(int playerId, string newsKey)
        {
            Player p = Data.Players[playerId];
            if (newsKey != null)
            {
                _inbox.Post(newsKey, FullName(p));
            }

            long fee = YouthCompensation(p);
            Club buyer = PickRivalClub(_dayRng.Fork("destino" + playerId + "-" + Data.Today.Ticks), fee);
            if (buyer == null)
            {
                _offers.RemoveAll(o => o.Offer.PlayerId == playerId);
                Data.Listings.Remove(playerId);
                LogTransfer(TransferLogKind.Released, p, p.ClubId, null, 0);
                p.ClubId = null;
                p.Contract = null;
                Data.Conditions[playerId].InReserve = false;
                return;
            }

            Close(new AgreedDeal { Kind = DealKind.Youth, Offer = new TransferOffer { PlayerId = playerId, BuyerClubId = buyer.Id, SellerClubId = Data.UserClubId, Fee = fee } });
        }

        // Se va a la reserva de otro club, que paga la compensación.
        private void MoveYouth(TransferOffer o)
        {
            Player p = Data.Players[o.PlayerId];
            ClubFinances seller = Data.Finances[o.SellerClubId];
            Data.Finances[o.BuyerClubId].Record(Data.Today, FinanceCategory.Transfers, -o.Fee);
            seller.Record(Data.Today, FinanceCategory.Transfers, o.Fee);
            seller.TransferBudget += o.Fee;
            LogTransfer(TransferLogKind.Youth, p, o.SellerClubId, o.BuyerClubId, o.Fee);
            JoinRivalReserve(p, Data.Club(o.BuyerClubId));
            if (o.SellerClubId == Data.UserClubId)
            {
                _inbox.Post("news.leave_transfer", FullName(p), Data.Club(o.BuyerClubId).Name, FormatMoney(o.Fee));
            }
        }

        /// <summary>Elige al azar un club de la computadora que pueda pagar el monto; los de más prestigio tienen más chances.</summary>
        private Club PickRivalClub(IRandom rng, long fee)
        {
            List<Club> able = Data.Clubs.Where(c => c.Id != Data.UserClubId && Data.Finances.TryGetValue(c.Id, out ClubFinances f) && f.Cash >= fee).OrderBy(c => c.Id).ToList();
            float roll = rng.NextFloat() * able.Sum(c => Math.Max(1, Data.Finances[c.Id].Reputation));
            foreach (Club c in able)
            {
                roll -= Math.Max(1, Data.Finances[c.Id].Reputation);
                if (roll < 0f)
                {
                    return c;
                }
            }

            return able.LastOrDefault();
        }

        /// <summary>Suma un juvenil a la reserva de un club de la computadora, con contrato de juvenil.</summary>
        private void JoinRivalReserve(Player p, Club club)
        {
            p.ClubId = club.Id;
            p.JoinedOn = Data.Today;
            p.ShirtNumber = 0;
            p.Contract = YouthContract(p);
            Data.Players[p.Id] = p;
            if (!Data.Conditions.TryGetValue(p.Id, out PlayerCondition condition))
            {
                Data.Conditions[p.Id] = condition = new PlayerCondition { PlayerId = p.Id, Debuted = false };
            }

            condition.InReserve = true;
            FixShirtNumbers(Data, club.Id);
        }

        private Contract YouthContract(Player p) => new Contract
        {
            WeeklyWage = (long)(_market.WageDemand(p, PlayingTimePromise.Youngster) * (double)_cfg.Career.YouthWageFactor), ExpiresOn = ContractEnd(_cfg.Career.YouthContractYears)
        };

        /// <summary>Otros clubes se llevan a los candidatos que nadie fichó: cuanto mejor pinta el informe, antes.</summary>
        private void RivalsWeek()
        {
            IRandom rng = _dayRng.Fork("rivales" + Data.Today.Ticks);
            foreach (RecruitProspect prospect in _prospects.OrderBy(x => x.Player.Id).ToList())
            {
                if (rng.NextFloat() >= RivalChance(prospect))
                {
                    continue;
                }

                Club club = PickRivalClub(rng, 0L);
                if (club != null)
                {
                    _prospects.Remove(prospect);
                    JoinRivalReserve(prospect.Player, club);
                    _inbox.Post("news.recruit_rival", FullName(prospect.Player), club.Name);
                }
            }
        }

        /// <summary>Suma los meses de un viaje completo a la experiencia del reclutador; al juntar los necesarios gana una estrella.</summary>
        private void GainExperience(Recruiter r, int months)
        {
            if (r.Experience >= MaxStars)
            {
                return;
            }

            r.MonthsTravelled += months;
            if (r.MonthsTravelled >= Recruiting.MonthsPerExperienceStar)
            {
                r.MonthsTravelled -= Recruiting.MonthsPerExperienceStar;
                r.Experience++;
                _inbox.Post("news.recruiter_improved", r.Name, Num(r.Experience));
            }
        }

        /// <summary>Cada lunes: cobra los sueldos de los reclutadores, trae los informes de los viajes que terminaron, vence los candidatos viejos y revisa los pedidos de salida.</summary>
        internal void RecruitingWeek()
        {
            RecruitingConfig rc = Recruiting;
            RefreshRecruiterPool();
            ClubFinances money = Data.Finances[Data.UserClubId];
            long wages = _recruiters.Where(r => r.Hired).Sum(r => RecruiterWage(r));
            if (wages > 0)
            {
                money.Record(Data.Today, FinanceCategory.Wages, -wages);
            }

            foreach (RecruitTrip trip in _trips.Where(t => t.End <= Data.Today).OrderBy(t => t.End).ToList())
            {
                _trips.Remove(trip);
                Recruiter r = _recruiters.Find(x => x.Id == trip.RecruiterId);
                if (r != null)
                {
                    int found = DeliverReport(r, trip);
                    _inbox.Post("news.recruit_report", r.Name, "province." + trip.Province, Num(found));
                    GainExperience(r, trip.Months);
                }
            }

            foreach (RecruitProspect gone in _prospects.Where(p => p.ValidUntil < Data.Today).ToList())
            {
                _prospects.Remove(gone);
                _inbox.Post("news.recruit_lost", FullName(gone.Player));
            }

            RivalsWeek();
            LeaveRequestsWeek(rc);
        }

        private void RefreshRecruiterPool()
        {
            RecruitingConfig rc = Recruiting;
            if (_poolDate != DateTime.MinValue && (Data.Today - _poolDate).TotalDays < rc.PoolRefreshDays)
            {
                return;
            }

            _poolDate = Data.Today;
            _recruiters.RemoveAll(r => !r.Hired);
            IRandom rng = _dayRng.Fork("pool" + Data.Today.Ticks), homes = _dayRng.Fork("origen" + Data.Today.Ticks);
            for (int i = 0; i < rc.PoolSize; i++)
            {
                _recruiters.Add(new Recruiter
                {
                    Id = _nextRecruiterId++, Hired = false, Home = rc.ProvinceKeys[homes.NextInt(0, rc.ProvinceKeys.Length)],
                    Name = RecruiterFirstNames[rng.NextInt(0, RecruiterFirstNames.Length)] + " " + RecruiterLastNames[rng.NextInt(0, RecruiterLastNames.Length)],
                    Experience = Clamp((int)Math.Round(rng.NextGaussian(2.4f, 1.4f)), 0, 5), Opinion = Clamp((int)Math.Round(rng.NextGaussian(2.4f, 1.4f)), 0, 5)
                });
            }
        }

        /// <summary>Margen de error (± puntos de potencial) de los informes de un reclutador.</summary>
        /// <param name="r">Reclutador.</param>
        public int ReportHalfWidth(Recruiter r) =>
            (int)Math.Round(Math.Max(Recruiting.ReportMinHalfWidth, Recruiting.ReportHalfWidthBase - Recruiting.ReportHalfWidthPerStar * Clamp(r.Opinion, 0, 5)));

        private int DeliverReport(Recruiter r, RecruitTrip trip)
        {
            RecruitingConfig rc = Recruiting;
            IRandom rng = _dayRng.Fork("informe" + r.Id + "-" + trip.Start.Ticks);
            int count = ExpectedCandidates(r, trip.Months, trip.Province, trip.Focus);
            int focused = trip.Focus.HasValue ? FocusedCandidates(count) : 0;
            int step = Math.Max(0, Array.IndexOf(rc.TripMonths, trip.Months));
            int academy = Data.Facilities[Data.UserClubId][FacilityKind.YouthAcademy].Level;
            float mean = rc.BasePotential + rc.PotentialPerOpinionStar * r.Opinion + rc.PotentialPerMonthStep * step
                         + rc.ProvinceTalentScale * (ProvinceTalent(trip.Province) - 1f) + rc.AcademyPotentialPerLevel * (academy - 1)
                         + (r.Home == trip.Province ? rc.HomePotentialBonus : 0f);
            int half = ReportHalfWidth(r);
            for (int i = 0; i < count; i++)
            {
                int potential = (int)Math.Round(Math.Max(35f, Math.Min(95f, rng.NextGaussian(mean, rc.PotentialSpread))));
                int age = rng.NextInt(rc.MinProspectAge, rc.MaxProspectAge + 1);
                Player p = _youth.CreateProspect(potential, age, Data.Today, rng, i < focused ? trip.Focus : null);
                int center = potential + rng.NextInt(-half / 2, half / 2 + 1); // el informe se equivoca, pero el real siempre cae dentro del rango
                int overall = (int)Math.Round(RosterFactory.DisplayRating(p.Attributes, p.Position)) + rng.NextInt(-half / 2, half / 2 + 1);
                _prospects.Add(new RecruitProspect
                {
                    Player = p, Province = trip.Province, RecruiterId = r.Id, ValidUntil = Data.Today.AddDays(rc.ProspectValidDays),
                    PotentialLow = Clamp(center - half, 30, 99), PotentialHigh = Clamp(center + half, 30, 99), EstimatedOverall = Clamp(overall, 1, 99)
                });
            }

            return count;
        }

        /// <summary>
        /// Probabilidad semanal de que un juvenil en edad de irse pida la salida: baja con la moral, con los minutos que ya jugó en primera y con el prestigio del club.
        /// </summary>
        /// <param name="p">Jugador de la reserva.</param>
        /// <returns>Probabilidad entre <see cref="RecruitingConfig.LeaveChanceMin"/> y <see cref="RecruitingConfig.LeaveChanceMax"/>.</returns>
        public float LeaveChance(Player p)
        {
            RecruitingConfig rc = Recruiting;
            PlayerCondition c = Data.Conditions[p.Id];
            float morale = Math.Max(0f, 1f - rc.LeaveChancePerMorale * (c.Morale - 50f));
            float club = Math.Max(0f, 1f - rc.LeaveChancePerReputation * (Data.Finances[Data.UserClubId].Reputation - 50));
            float minutes = 1f - rc.LeaveMinutesDiscount * Math.Min(1f, c.SeasonMinutes / Math.Max(1f, rc.LeaveFullMinutes));
            return Math.Max(rc.LeaveChanceMin, Math.Min(rc.LeaveChanceMax, rc.LeaveRequestChance * morale * club * minutes));
        }

        private void LeaveRequestsWeek(RecruitingConfig rc)
        {
            // Los que no recibieron respuesta a tiempo se van; los que ya no están en la reserva dejan de pedir.
            foreach (LeaveRequest l in _leaveRequests.ToList())
            {
                if (!Data.Players.TryGetValue(l.PlayerId, out Player p) || p.ClubId != Data.UserClubId || !IsInReserve(l.PlayerId))
                {
                    _leaveRequests.Remove(l);
                }
                else if (l.Deadline < Data.Today)
                {
                    _leaveRequests.Remove(l);
                    ReleaseYouth(l.PlayerId, "news.leave_gone");
                }
            }

            if (_leaveRequests.Count >= rc.MaxOpenLeaveRequests)
            {
                return;
            }

            IRandom rng = _dayRng.Fork("pedidos" + Data.Today.Ticks);
            Player asker = ReserveSquad(Data.UserClubId).Where(p => p.AgeOn(Data.Today) >= rc.LeaveRequestAge && AgreedDealOf(p.Id) == null && _leaveRequests.All(l => l.PlayerId != p.Id))
                .OrderBy(p => p.Id).FirstOrDefault(p => rng.NextFloat() < LeaveChance(p));
            if (asker != null)
            {
                _leaveRequests.Add(new LeaveRequest { PlayerId = asker.Id, Deadline = Data.Today.AddDays(rc.LeaveRequestDays) });
                _inbox.Post("news.leave_request", asker.Id.ToString(Inv), Num(asker.AgeOn(Data.Today)));
            }
        }

        // ---- Guardado ----

        private void SyncRecruiting()
        {
            Data.Ops.Blobs[RecruitersKey] = string.Join(";", _recruiters.Select(r => string.Join("|", r.Id.ToString(Inv), Clean(r.Name), r.Experience.ToString(Inv), r.Opinion.ToString(Inv), r.Hired ? "1" : "0", r.Home, r.MonthsTravelled.ToString(Inv))));
            Data.Ops.Blobs[TripsKey] = string.Join(";", _trips.Select(t => string.Join("|", t.RecruiterId.ToString(Inv), t.Province, t.Months.ToString(Inv), t.Start.Ticks.ToString(Inv), t.End.Ticks.ToString(Inv), t.Focus.HasValue ? ((int)t.Focus.Value).ToString(Inv) : string.Empty)));
            Data.Ops.Blobs[ProspectsKey] = string.Join(";", _prospects.Select(s => string.Join("|",
                s.Player.Id.ToString(Inv), Clean(s.Player.FirstName), Clean(s.Player.LastName), s.Player.BirthDate.Ticks.ToString(Inv), ((int)s.Player.Position).ToString(Inv),
                s.Player.Potential.ToString(Inv), ((int)s.Player.Personality).ToString(Inv), s.Province, s.PotentialLow.ToString(Inv), s.PotentialHigh.ToString(Inv),
                s.EstimatedOverall.ToString(Inv), s.RecruiterId.ToString(Inv), s.ValidUntil.Ticks.ToString(Inv),
                string.Join(",", AttributeSet.All.Select(a => s.Player.Attributes[a].ToString(Inv))))));
            Data.Ops.Blobs[LeaveKey] = string.Join(";", _leaveRequests.Select(l => l.PlayerId.ToString(Inv) + "|" + l.Deadline.Ticks.ToString(Inv)));
            Data.Ops.Blobs[OriginsKey] = string.Join(";", _origins.OrderBy(o => o.Key).Where(o => Data.Players.ContainsKey(o.Key)).Select(o => o.Key.ToString(Inv) + "|" + o.Value));
            Data.Ops.Blobs[PoolDateKey] = _poolDate.Ticks.ToString(Inv) + "|" + _nextRecruiterId.ToString(Inv);
        }

        private void RestoreRecruiting()
        {
            _recruiters.Clear();
            _trips.Clear();
            _prospects.Clear();
            _leaveRequests.Clear();
            _origins.Clear();
            _poolDate = DateTime.MinValue;
            _nextRecruiterId = 1;
            foreach (string[] f in Records(RecruitersKey, 5).Concat(Records(RecruitersKey, 7))) // 5 campos: partidas de antes de la provincia de origen
            {
                _recruiters.Add(new Recruiter { Id = int.Parse(f[0], Inv), Name = f[1], Experience = int.Parse(f[2], Inv), Opinion = int.Parse(f[3], Inv), Hired = f[4] == "1",
                    Home = f.Length > 5 ? f[5] : Recruiting.ProvinceKeys[int.Parse(f[0], Inv) % Recruiting.ProvinceKeys.Length], MonthsTravelled = f.Length > 6 ? int.Parse(f[6], Inv) : 0 });
            }

            foreach (string[] f in Records(TripsKey, 5).Concat(Records(TripsKey, 6))) // 5 campos: partidas de antes de poder pedir un puesto
            {
                _trips.Add(new RecruitTrip { RecruiterId = int.Parse(f[0], Inv), Province = f[1], Months = int.Parse(f[2], Inv), Start = new DateTime(long.Parse(f[3], Inv)), End = new DateTime(long.Parse(f[4], Inv)),
                    Focus = f.Length > 5 && f[5].Length > 0 ? (Position)int.Parse(f[5], Inv) : (Position?)null });
            }

            foreach (string[] f in Records(ProspectsKey, 14))
            {
                string[] attributes = f[13].Split(',');
                var player = new Player
                {
                    Id = int.Parse(f[0], Inv), FirstName = f[1], LastName = f[2], BirthDate = new DateTime(long.Parse(f[3], Inv)), Position = (Position)int.Parse(f[4], Inv),
                    Potential = int.Parse(f[5], Inv), Personality = (PersonalityTrait)int.Parse(f[6], Inv), JoinedOn = Data.Today
                };
                for (int i = 0; i < AttributeSet.All.Count && i < attributes.Length; i++)
                {
                    player.Attributes[AttributeSet.All[i]] = int.Parse(attributes[i], Inv);
                }

                _prospects.Add(new RecruitProspect
                {
                    Player = player, Province = f[7], PotentialLow = int.Parse(f[8], Inv), PotentialHigh = int.Parse(f[9], Inv), EstimatedOverall = int.Parse(f[10], Inv),
                    RecruiterId = int.Parse(f[11], Inv), ValidUntil = new DateTime(long.Parse(f[12], Inv))
                });
            }

            foreach (string[] f in Records(LeaveKey, 2))
            {
                _leaveRequests.Add(new LeaveRequest { PlayerId = int.Parse(f[0], Inv), Deadline = new DateTime(long.Parse(f[1], Inv)) });
            }

            foreach (string[] f in Records(OriginsKey, 2))
            {
                _origins[int.Parse(f[0], Inv)] = f[1];
            }

            foreach (string[] f in Records(PoolDateKey, 2))
            {
                _poolDate = new DateTime(long.Parse(f[0], Inv));
                _nextRecruiterId = int.Parse(f[1], Inv);
            }
        }
    }
}
