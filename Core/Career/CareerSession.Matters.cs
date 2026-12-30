using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Domain;
using Football.Core.Management;

namespace Football.Core.Career
{
    /// <summary>Asunto de la carrera que espera una decisión de la persona.</summary>
    public enum MatterKind
    {
        /// <summary>Otro club ofertó por un jugador.</summary>
        Offer,
        /// <summary>Los socios piden bajar la entrada.</summary>
        Supporters,
        /// <summary>Otros clubes ofrecen trabajo.</summary>
        JobOffers,
        /// <summary>Un juvenil pidió la salida.</summary>
        LeaveRequest,
        /// <summary>Titulares elegidos que no pueden jugar (lesión o sanción).</summary>
        Unavailable,
        /// <summary>Un jugador contestó con otro pedido para renovar.</summary>
        RenewalReply,
        /// <summary>Candidatos de los reclutadores que esperan respuesta.</summary>
        Prospects,
        /// <summary>Contratos que vencen al cerrar la temporada.</summary>
        Expiring,
        /// <summary>Invitaciones a torneos de verano que esperan respuesta.</summary>
        PreSeasonOffers,
        /// <summary>El plan de la pretemporada todavía no se revisó.</summary>
        PreSeasonPlan,
        /// <summary>Su club le propuso renovar el contrato.</summary>
        Contract,
        /// <summary>La caja está en rojo y se acerca una consecuencia.</summary>
        Debt
    }

    /// <summary>Un asunto sin resolver. Sale del estado de la partida: sigue en la lista hasta que se resuelve, se haya leído o no la noticia.</summary>
    public sealed class Matter
    {
        /// <summary>De qué se trata.</summary>
        public MatterKind Kind;
        /// <summary>Jugador (0 si es de varios o de ninguno).</summary>
        public int PlayerId;
        /// <summary>Cuántos son (jugadores, ofertas o candidatos).</summary>
        public int Count = 1;
        /// <summary>Otro club (0 si no hay).</summary>
        public int ClubId;
        /// <summary>Monto (0 si no hay).</summary>
        public long Amount;
        /// <summary>El último que se sumó, cuando la lista crece y se achica sola: solo uno nuevo vuelve a avisar (0 si no hace falta).</summary>
        public int Latest;
        /// <summary>Días que quedan para decidir (−1 sin plazo).</summary>
        public int DaysLeft = -1;
    }

    // Lo que está esperando una decisión, para que ningún aviso se pierda aunque el buzón siga recibiendo noticias.
    public sealed partial class CareerSession
    {
        private int DaysUntil(DateTime date) => Math.Max(0, (int)Math.Ceiling((date.Date - Data.Today.Date).TotalDays));

        /// <summary>Asuntos sin resolver, del más urgente al menos urgente.</summary>
        public List<Matter> Matters()
        {
            var list = new List<Matter>();
            if (Data.TournamentOnly)
            {
                return list;
            }

            Matter offers = null;
            if (HasClub && DebtOf(Data.UserClubId) != DebtStage.None)
            {
                list.Add(new Matter { Kind = MatterKind.Debt, Amount = -Data.Finances[Data.UserClubId].Cash, Latest = (int)DebtOf(Data.UserClubId), DaysLeft = WeeksToNextDebtStage() * DaysPerWeek });
            }

            if (_jobOffers.Count > 0)
            {
                DateTime first = _jobOffers.Where(o => o.Expires != default).Select(o => o.Expires).DefaultIfEmpty(DateTime.MaxValue).Min();
                offers = new Matter { Kind = MatterKind.JobOffers, Count = _jobOffers.Count, ClubId = _jobOffers[0].ClubId, DaysLeft = first == DateTime.MaxValue ? -1 : DaysUntil(first) };
            }

            if (!HasClub)
            {
                if (offers != null)
                {
                    list.Add(offers);
                }

                return list; // sin club no hay plantel ni socios que esperen nada
            }

            foreach (PendingOffer o in _offers.Where(o => Data.Players.TryGetValue(o.Offer.PlayerId, out Player p) && p.ClubId == Data.UserClubId))
            {
                list.Add(new Matter { Kind = MatterKind.Offer, PlayerId = o.Offer.PlayerId, ClubId = o.Offer.BuyerClubId, Amount = o.Offer.Fee, DaysLeft = OfferDaysLeft(o) });
            }

            if (SupporterRequestPending)
            {
                Fixture f = Data.Fixtures.Find(x => x.Id == Data.Supporters.PendingFixtureId);
                list.Add(new Matter { Kind = MatterKind.Supporters, Amount = Data.Supporters.PendingSuggestedPrice, DaysLeft = f == null ? -1 : DaysUntil(f.Date) });
            }

            list.AddRange(LeaveRequests.Select(l => new Matter { Kind = MatterKind.LeaveRequest, PlayerId = l.PlayerId, DaysLeft = DaysUntil(l.Deadline) }));
            if (offers != null)
            {
                list.Add(offers);
            }

            if (_proposal != null && _proposal.Reason == JobOfferReason.Renewal)
            {
                list.Add(new Matter { Kind = MatterKind.Contract, ClubId = Data.UserClubId, Amount = _proposal.WeeklyWage, DaysLeft = DaysUntil(_proposal.Expires) });
            }

            if (MatchPreparation.TryParseLineup(PlanInUse.Tactics.Lineup, out List<int> starters, out _))
            {
                List<int> chosen = starters.Where(id => Data.Players.TryGetValue(id, out Player p) && p.ClubId == Data.UserClubId
                    && Data.Conditions.TryGetValue(id, out PlayerCondition c) && !c.Available).ToList();
                if (chosen.Count > 0)
                {
                    list.Add(new Matter { Kind = MatterKind.Unavailable, Count = chosen.Count, PlayerId = chosen[0] });
                }
            }

            list.AddRange(Data.Talks.Values.Where(t => t.Status == TalkStatus.Counter && Data.Players.TryGetValue(t.PlayerId, out Player p) && p.ClubId == Data.UserClubId)
                .OrderBy(t => t.PlayerId).Select(t => new Matter { Kind = MatterKind.RenewalReply, PlayerId = t.PlayerId, Amount = t.DemandWage }));
            if (_prospects.Count > 0)
            {
                list.Add(new Matter { Kind = MatterKind.Prospects, Count = _prospects.Count, DaysLeft = DaysUntil(_prospects.Min(p => p.ValidUntil)) });
            }

            List<PreSeasonCup> cups = PreSeasonOffers().FindAll(c => CanJoin(c) == PreSeasonAnswer.Done); // las que chocan con lo ya arreglado no esperan nada
            if (cups.Count > 0)
            {
                list.Add(new Matter { Kind = MatterKind.PreSeasonOffers, Count = cups.Count, Latest = cups.Max(c => c.Id), DaysLeft = DaysUntil(cups[0].Deadline) });
            }

            if (PreSeasonActive && !_pre.Confirmed)
            {
                list.Add(new Matter { Kind = MatterKind.PreSeasonPlan, DaysLeft = DaysUntil(OnHoliday ? _pre.Return : _pre.Opener) });
            }

            List<Player> expiring = ExpiringContracts();
            int left = DaysUntil(ContractEnd(1));
            if (expiring.Count > 0 && left <= _cfg.Career.ExpiringMatterDays)
            {
                list.Add(new Matter { Kind = MatterKind.Expiring, Count = expiring.Count, PlayerId = expiring[0].Id, DaysLeft = left });
            }

            return list;
        }
    }
}
