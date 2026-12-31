using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Football.Core.Domain;
using Football.Core.MatchCore;
using Football.Core.Management;

namespace Football.Core.Career
{
    /// <summary>Resultado de renovar el contrato de un jugador del usuario o de firmar a un jugador libre.</summary>
    public enum ContractOutcome
    {
        /// <summary>Quedó firmado.</summary>
        Accepted,
        /// <summary>El jugador no es del club, no está libre o no existe.</summary>
        NotAvailable,
        /// <summary>Los años pedidos no sirven: no pasan de lo que le queda, superan el máximo o la edad no los permite.</summary>
        InvalidYears,
        /// <summary>El jugador está descontento y no quiere renovar.</summary>
        Unhappy,
        /// <summary>El sueldo no entra en el presupuesto de sueldos del club.</summary>
        NoBudget,
        /// <summary>El club ya tiene el cupo de extranjeros.</summary>
        ForeignQuota,
        /// <summary>El club lo liberó esta temporada: no quiere volver.</summary>
        Resentful,
        /// <summary>El pase no entra en el presupuesto de fichajes.</summary>
        OverTransferBudget,
        /// <summary>El jugador se cansó de negociar y se cayó el pase.</summary>
        WalkedAway,
        /// <summary>El club está inhibido por sus deudas: no puede sumar jugadores.</summary>
        Banned
    }

    // Contratos: vencimientos, renovaciones, jugadores libres.
    public sealed partial class CareerSession
    {
        private const int MonthsInYear = 12, LastDayOfYear = 31;

        /// <summary>Fecha en que vence un contrato de <paramref name="years"/> años firmado en la temporada en curso (31/12 del último año).</summary>
        public DateTime ContractEnd(int years) => new DateTime(Data.Season + years - 1, MonthsInYear, LastDayOfYear);

        /// <summary>Años que puede durar un contrato, como mucho.</summary>
        public int MaxContractYears => _cfg.Career.MaxContractYears;

        /// <summary>Temporadas que le quedan a un contrato, contando la que está en juego (1 = vence al cerrar esta temporada).</summary>
        /// <param name="p">Jugador.</param>
        public int ContractYearsLeft(Player p) => p.Contract == null ? 0 : Math.Max(0, p.Contract.ExpiresOn.Year - Data.Season + 1);

        /// <summary>Máximo de años que firma un jugador al renovar, según la edad (los veteranos solo aceptan contratos cortos).</summary>
        /// <param name="p">Jugador.</param>
        public int MaxRenewalYears(Player p)
        {
            CareerConfig cc = _cfg.Career;
            int age = p.AgeOn(Data.Today);
            int years = cc.MaxContractYears;
            foreach (int limit in cc.RenewalAgeLimits)
            {
                if (age <= limit)
                {
                    return Math.Max(1, years);
                }

                years--;
            }

            return 1;
        }

        /// <summary>Sueldo semanal que pide un jugador del club por renovar (lo que cobra más el aumento de <see cref="CareerConfig.RenewalRaise"/>).</summary>
        /// <param name="p">Jugador.</param>
        public long RenewalWage(Player p) => p.Contract == null ? 0 : (long)(p.Contract.WeeklyWage * (1.0 + _cfg.Career.RenewalRaise));

        /// <summary>Jugadores del usuario cuyo contrato vence al cerrar esta temporada, de mejor a peor media.</summary>
        public List<Player> ExpiringContracts() =>
            FullRoster(Data.UserClubId).Where(p => ContractYearsLeft(p) <= 1 && LoanOf(p.Id) == null && !IsSoldAhead(p.Id)).OrderByDescending(p => PlayerRatings.Overall(p.Attributes, p.Position)).ToList();

        /// <summary>
        /// Renueva el contrato de un jugador del usuario por <paramref name="years"/> años (contados desde esta temporada, máximo
        /// <see cref="CareerConfig.MaxContractYears"/>) con el aumento que pide. Si el jugador está descontento o el sueldo no entra en el presupuesto, no se firma.
        /// </summary>
        /// <param name="playerId">Jugador.</param>
        /// <param name="years">Años del contrato nuevo (más de los que le quedan).</param>
        public ContractOutcome Renew(int playerId, int years)
        {
            if (!Data.Players.TryGetValue(playerId, out Player p) || p.ClubId != Data.UserClubId || p.Contract == null || LoanOf(playerId) != null || IsSoldAhead(playerId)) // un cedido renueva con su club dueño; un vendido, con el que lo compró
            {
                return ContractOutcome.NotAvailable;
            }

            if (years <= ContractYearsLeft(p) || years > MaxRenewalYears(p) || years > _cfg.Career.MaxContractYears)
            {
                return ContractOutcome.InvalidYears;
            }

            if (Data.Conditions.TryGetValue(p.Id, out PlayerCondition c) && c.Morale < _cfg.Career.RenewalMinMorale)
            {
                return ContractOutcome.Unhappy;
            }

            long wage = RenewalWage(p);
            if (WeeklyWages(Data.UserClubId) - p.Contract.WeeklyWage + wage > Data.Finances[Data.UserClubId].WeeklyWageBudget)
            {
                return ContractOutcome.NoBudget;
            }

            p.Contract.WeeklyWage = wage;
            p.Contract.ExpiresOn = ContractEnd(years);
            Data.Talks.Remove(playerId); // la renovación directa cancela cualquier negociación en curso
            _inbox.Post("news.contract_renewed", FullName(p), Num(Data.Season + years - 1));
            return ContractOutcome.Accepted;
        }

        // ------------------------------------------------------------------ jugadores libres

        /// <summary>Un jugador sin club que todavía juega (los que ya pasaron la edad de retiro no figuran).</summary>
        /// <param name="p">Jugador.</param>
        public bool IsFreeAgent(Player p) => !p.ClubId.HasValue && p.AgeOn(Data.Today) < _cfg.Management.FreeAgentMaxAge && !Data.Ops.Retired.Contains(p.Id);

        /// <summary>Sueldo semanal que pide un jugador libre para firmar con el club del usuario.</summary>
        /// <param name="p">Jugador libre.</param>
        public long FreeAgentWage(Player p) => (long)(_market.WageDemand(p, PlayingTimePromise.Regular) * (double)_cfg.Career.FreeAgentWageFactor * _cfg.Career.Agents.WageScale[(int)AgentOf(p)]);

        /// <summary>Firma a un jugador libre (sin pagar transferencia) por <paramref name="years"/> años.</summary>
        /// <param name="playerId">Jugador libre.</param>
        /// <param name="years">Años de contrato (hasta <see cref="CareerConfig.MaxContractYears"/>).</param>
        public ContractOutcome SignFreeAgent(int playerId, int years)
        {
            if (!Data.Players.TryGetValue(playerId, out Player p) || !IsFreeAgent(p))
            {
                return ContractOutcome.NotAvailable;
            }

            if (IsBannedFromSigning(Data.UserClubId))
            {
                return ContractOutcome.Banned;
            }

            if (ReleasedByUs(playerId))
            {
                return ContractOutcome.Resentful;
            }

            if (years < 1 || years > _cfg.Career.MaxContractYears)
            {
                return ContractOutcome.InvalidYears;
            }

            if (WouldBreakForeignQuota(p, Data.UserClubId))
            {
                return ContractOutcome.ForeignQuota;
            }

            long wage = FreeAgentWage(p);
            if (WeeklyWages(Data.UserClubId) + wage > Data.Finances[Data.UserClubId].WeeklyWageBudget)
            {
                return ContractOutcome.NoBudget;
            }

            long agent = AgentCostOnContract(p, wage);
            if (Data.Finances[Data.UserClubId].Cash < agent)
            {
                return ContractOutcome.NoBudget; // no alcanza para la comisión y la prima del representante
            }

            SignPlayer(p, Data.UserClubId, wage, years);
            PayAgent(p, agent);
            Data.Signings.Add(new SigningRecord { PlayerId = p.Id, Name = FullName(p), Fee = 0, Date = Data.Today });
            _inbox.Post("news.free_agent_signed", FullName(p));
            return ContractOutcome.Accepted;
        }

        /// <summary>Respuesta de un jugador libre a una oferta del usuario.</summary>
        public struct FreeAgentReply
        {
            /// <summary>Resultado: <see cref="ContractOutcome.Accepted"/> (firmó), <see cref="ContractOutcome.Unhappy"/> (contraoferta: lo que pide está en los campos <c>Counter</c>) o el motivo por el que no se puede.</summary>
            public ContractOutcome Outcome;
            /// <summary>Lo que más le molestó de la oferta.</summary>
            public TalkReason Reason;
            /// <summary>Sueldo semanal con el que firmaría.</summary>
            public long CounterWage;
            /// <summary>Años con los que firmaría.</summary>
            public int CounterYears;
            /// <summary>Rol con el que firmaría.</summary>
            public PlayingTimePromise CounterRole;
        }

        /// <summary>Lo que pide un jugador libre para venir al club del usuario: sueldo de mercado, años según su edad y el rol que le corresponde por su nivel en este plantel.</summary>
        /// <param name="p">Jugador libre.</param>
        public RenewalDemand FreeAgentDemand(Player p)
        {
            CareerConfig cc = _cfg.Career;
            int age = p.AgeOn(Data.Today);
            int years = 1;
            for (int i = 0; i < cc.RenewalYearsByAge.Length; i++)
            {
                if (age <= cc.RenewalYearsByAge[i])
                {
                    years = cc.RenewalYearsWanted[i];
                    break;
                }
            }

            int rank = Squad(Data.UserClubId).Count(x => RosterFactory.DisplayRating(x.Attributes, x.Position) > RosterFactory.DisplayRating(p.Attributes, p.Position));
            int value = rank < 3 ? 3 : rank < 11 ? 2 : rank < 18 ? 1 : 0;
            int personality = (int)p.Personality;
            return new RenewalDemand
            {
                Wage = FreeAgentWage(p), Years = Math.Min(years, cc.MaxContractYears), WantsPlayingTime = false, Role = RoleOf(value),
                Flexibility = _cfg.Management.WageFlexibility[Math.Min(personality, _cfg.Management.WageFlexibility.Length - 1)]
            };
        }

        /// <summary>
        /// Negocia con un jugador libre: si la oferta (sueldo, años y rol) lo deja conforme, firma en el acto con esas condiciones; si no, contesta con lo que pide.
        /// Se puede compensar una cosa con otra (menos sueldo con un rol más importante, por ejemplo).
        /// </summary>
        /// <param name="playerId">Jugador libre.</param>
        /// <param name="wage">Sueldo semanal ofrecido.</param>
        /// <param name="years">Años de contrato.</param>
        /// <param name="role">Rol que se le promete.</param>
        public FreeAgentReply NegotiateFreeAgent(int playerId, long wage, int years, PlayingTimePromise role)
        {
            var reply = new FreeAgentReply { Outcome = ContractOutcome.NotAvailable };
            if (!Data.Players.TryGetValue(playerId, out Player p) || !IsFreeAgent(p))
            {
                return reply;
            }

            if (ReleasedByUs(playerId))
            {
                reply.Outcome = ContractOutcome.Resentful;
                return reply;
            }

            RenewalDemand want = FreeAgentDemand(p);
            reply.CounterWage = want.Wage;
            reply.CounterYears = want.Years;
            reply.CounterRole = want.Role;
            if (years < 1 || years > _cfg.Career.MaxContractYears)
            {
                reply.Outcome = ContractOutcome.InvalidYears;
                return reply;
            }

            if (WouldBreakForeignQuota(p, Data.UserClubId))
            {
                reply.Outcome = ContractOutcome.ForeignQuota;
                return reply;
            }

            float satisfaction = Satisfaction(p, want, wage, years, role, out TalkReason worst);
            reply.Reason = worst;
            if (satisfaction < -want.Flexibility)
            {
                reply.Outcome = ContractOutcome.Unhappy; // contraoferta
                return reply;
            }

            if (wage > FreeWages)
            {
                reply.Outcome = ContractOutcome.NoBudget;
                return reply;
            }

            long agentCost = AgentCostOnContract(p, wage);
            if (Data.Finances[Data.UserClubId].Cash < agentCost)
            {
                reply.Outcome = ContractOutcome.NoBudget;
                return reply;
            }

            SignPlayer(p, Data.UserClubId, wage, years);
            PayAgent(p, agentCost);
            p.Contract.Promise = role;
            Data.Signings.Add(new SigningRecord { PlayerId = p.Id, Name = FullName(p), Fee = 0, Date = Data.Today });
            _inbox.Post("news.free_agent_signed", FullName(p));
            reply.Outcome = ContractOutcome.Accepted;
            return reply;
        }

        private void SignPlayer(Player p, int clubId, long wage, int years)
        {
            LogFreeAgent(p, clubId);
            p.ClubId = clubId;
            p.JoinedOn = Data.Today;
            p.Contract = new Contract
            {
                WeeklyWage = wage, ExpiresOn = ContractEnd(years), Promise = PlayingTimePromise.Regular,
                ReleaseClause = (long)(_market.Value(p, Data.Today) * (double)_cfg.Career.ReleaseClauseFactor)
            };
            p.ShirtNumber = 0;
            LeaveReserve(p.Id);
            FixShirtNumbers(Data, clubId);
        }

        // ------------------------------------------------------------------ cierre de temporada

        /// <summary>
        /// Contratos que vencen al cerrar la temporada: los clubes de la computadora renuevan a casi todos (los de peor nivel del plantel tienen más
        /// chances de irse) y el resto queda libre; los del usuario que no renovó se van libres.
        /// </summary>
        private void ProcessExpiredContracts()
        {
            CareerConfig cc = _cfg.Career;
            foreach (Club club in Data.Clubs)
            {
                List<Player> expiring = FullRoster(club.Id).Where(p => p.Contract != null && p.Contract.ExpiresOn.Year <= Data.Season).ToList();
                if (expiring.Count == 0)
                {
                    continue;
                }

                Common.IRandom rng = _dayRng.Fork("contratos" + club.Id);
                List<Player> squad = FullRoster(club.Id).OrderByDescending(Projection).ToList();
                foreach (Player p in expiring)
                {
                    if (IsSoldAhead(p.Id))
                    {
                        p.Contract.ExpiresOn = ContractEnd(cc.SoldAheadYears + 1); // el contrato con el club que lo compró
                        continue;
                    }

                    if (club.Id == Data.UserClubId)
                    {
                        Release(p);
                        _inbox.Post("news.contract_expired", FullName(p));
                        continue;
                    }

                    if (_preContracts.ContainsKey(p.Id))
                    {
                        Release(p); // firmó un precontrato con el usuario: no renueva con su club
                        continue;
                    }

                    // Cuanto más abajo del plantel, menos chances de renovar (a los jóvenes se los mira también por su proyección); los arqueros que hacen falta renuevan siempre.
                    float rankShare = squad.IndexOf(p) / (float)Math.Max(1, squad.Count - 1);
                    bool keep = rng.Chance(Math.Max(0.1f, cc.AiRenewalChance * (1.15f - rankShare)))
                                || p.Position == Position.Goalkeeper && squad.Count(x => x.Position == Position.Goalkeeper) <= cc.MinAiGoalkeepers;
                    if (!keep)
                    {
                        Release(p);
                        continue;
                    }

                    p.Contract.WeeklyWage = (long)(p.Contract.WeeklyWage * (1.0 + cc.RenewalRaise));
                    p.Contract.ExpiresOn = ContractEnd(rng.NextInt(1, cc.MaxContractYears + 1) + 1); // el contrato nuevo cuenta desde la temporada que viene
                }
            }
        }

        private void Release(Player p)
        {
            if (p.ClubId == Data.UserClubId)
            {
                LogTransfer(TransferLogKind.Released, p, p.ClubId, null, 0); // de los demás clubes se anota cuando firma con otro
            }

            p.ClubId = null;
            p.Contract = null;
            LeaveReserve(p.Id); // un libre no pertenece a la reserva de nadie
        }

        /// <summary>Quita la marca de reserva de un jugador que cambia de club (ya no es un juvenil de nadie).</summary>
        private void LeaveReserve(int playerId)
        {
            if (Data.Conditions.TryGetValue(playerId, out PlayerCondition c))
            {
                c.InReserve = false;
                c.Debuted = true;
            }
        }

        /// <summary>
        /// Los clubes de la computadora que quedaron cortos de plantel lo completan hasta <see cref="CareerConfig.MinAiSquadSize"/>, un puesto por club y por vuelta
        /// (primero elige el de más prestigio): suben a su canterano si está cerca de lo mejor que hay libre y, si no, firman al jugador libre. Arqueros primero si faltan.
        /// </summary>
        private void RefillAiSquads() => RefillAiSquads(Data.Clubs.Where(c => c.Id != Data.UserClubId).Select(c => c.Id));

        /// <summary>Cada lunes: los que quedaron cortos en medio de la temporada (sin arqueros, con pocos jugadores) no esperan a que termine.</summary>
        private void RefillShortSquads()
        {
            if (Data.TournamentOnly)
            {
                return;
            }

            CareerConfig cc = _cfg.Career;
            var players = new Dictionary<int, int>();
            var keepers = new Dictionary<int, int>();
            foreach (Player p in Data.Players.Values)
            {
                if (p.ClubId is int id && id > 0 && !IsInReserve(p.Id))
                {
                    players[id] = players.GetValueOrDefault(id) + 1;
                    keepers[id] = keepers.GetValueOrDefault(id) + (p.Position == Position.Goalkeeper ? 1 : 0);
                }
            }

            List<int> shortOnes = Data.Clubs.Select(c => c.Id).Where(id => id != Data.UserClubId
                && (players.GetValueOrDefault(id) < cc.MinAiSquadSize || keepers.GetValueOrDefault(id) < cc.MinAiGoalkeepers)).ToList();
            if (shortOnes.Count > 0)
            {
                RefillAiSquads(shortOnes);
            }
        }

        private void RefillAiSquads(IEnumerable<int> clubs)
        {
            CareerConfig cc = _cfg.Career;
            List<Player> free = FreeAgentsByRating().ToList();
            List<int> open = clubs.OrderByDescending(id => Data.Finances[id].Reputation).ThenBy(id => id).ToList();
            Dictionary<int, List<Player>> squads = open.ToDictionary(id => id, Squad);
            Dictionary<int, List<Player>> kids = open.ToDictionary(id => id, id => ReserveSquad(id).Where(k => k.AgeOn(Data.Today) >= cc.MinFirstTeamAge)
                .OrderByDescending(k => PlayerRatings.Overall(k.Attributes, k.Position)).ThenBy(k => k.Id).ToList());
            while (open.Count > 0)
            {
                open.RemoveAll(id => !FillOnePlace(id, squads[id], kids[id], free));
            }
        }

        // Ocupa un lugar del plantel de un club; falso si ya está completo o no queda nadie que lo ocupe.
        private bool FillOnePlace(int clubId, List<Player> squad, List<Player> kids, List<Player> free)
        {
            CareerConfig cc = _cfg.Career;
            PitchLine line = ShortestLine(squad);
            // Los arqueros no pueden faltar aunque el plantel esté completo (un retiro o una baja los deja cortos).
            bool full = squad.Count >= cc.MinAiSquadSize, needKeeper = line == PitchLine.Goalkeeper;
            if (full && !needKeeper)
            {
                return false;
            }

            bool quotaFull = HasForeignQuota && squad.Count(IsForeign) >= MaxForeigners;
            bool InLine(Player p) => PlayerRatings.LineOf(p.Position) == line;
            Player signing = free.Find(p => InLine(p) && !(quotaFull && IsForeign(p))), kid = kids.Find(InLine);
            if (signing == null && kid == null && !full)
            {
                signing = free.Find(p => p.Position != Position.Goalkeeper && !(quotaFull && IsForeign(p))); // nadie de esa línea: que al menos no falten jugadores
                kid = kids.Find(p => p.Position != Position.Goalkeeper);
            }

            if (kid != null && (signing == null || PlayerRatings.Overall(kid.Attributes, kid.Position) >= PlayerRatings.Overall(signing.Attributes, signing.Position) - cc.AiYouthPreference))
            {
                kids.Remove(kid);
                GoProfessional(kid);
                Data.Conditions[kid.Id].InReserve = false;
                squad.Add(kid);
                return true;
            }

            if (signing == null)
            {
                return false;
            }

            free.Remove(signing);
            SignForAiClub(signing, clubId);
            squad.Add(signing);
            return true;
        }

        // La línea a la que más jugadores le faltan para el plantel tipo; arqueros primero, porque sin ellos no se puede jugar.
        private PitchLine ShortestLine(List<Player> squad)
        {
            int[] wanted = World.SquadPerLine;
            var missing = (int[])wanted.Clone();
            missing[(int)PitchLine.Goalkeeper] = _cfg.Career.MinAiGoalkeepers;
            foreach (Player p in squad)
            {
                missing[(int)PlayerRatings.LineOf(p.Position)]--;
            }

            return missing[(int)PitchLine.Goalkeeper] > 0 ? PitchLine.Goalkeeper
                : (PitchLine)Enumerable.Range(0, wanted.Length).Where(i => i != (int)PitchLine.Goalkeeper).OrderByDescending(i => missing[i]).First();
        }

        private IEnumerable<Player> FreeAgentsByRating() =>
            Data.Players.Values.Where(IsFreeAgent).OrderByDescending(p => PlayerRatings.Overall(p.Attributes, p.Position)).ThenBy(p => p.Id);

        // Contrato de un jugador libre con un club de la computadora: de 1 a 3 temporadas, con el sueldo rebajado de quien no tiene club.
        private void SignForAiClub(Player p, int clubId) => SignPlayer(p, clubId, AiFreeWage(p), 2 + p.Id % _cfg.Career.FreeAgentContractYears);

        private long AiFreeWage(Player p) => (long)(_market.WageDemand(p, PlayingTimePromise.Regular) * (double)_cfg.Career.FreeAgentWageFactor);

        private void PostExpiringContractsNews()
        {
            int count = ExpiringContracts().Count;
            if (count > 0)
            {
                _inbox.Post("news.contracts_expiring", Num(count));
            }
        }

        /// <summary>Minúsculas y sin tildes, para comparar nombres al buscar.</summary>
        public static string Normalize(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return string.Empty;
            }

            string decomposed = text.Trim().ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD);
            var sb = new System.Text.StringBuilder(decomposed.Length);
            foreach (char c in decomposed)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                {
                    sb.Append(c);
                }
            }

            return sb.ToString();
        }
    }
}
