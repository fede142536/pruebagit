using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Domain;
using Football.Core.Management;

namespace Football.Core.Career
{
    /// <summary>Un precontrato firmado por el usuario: el jugador llega libre cuando termine su contrato.</summary>
    public sealed class PreContract
    {
        /// <summary>Jugador.</summary>
        public int PlayerId;
        /// <summary>Años del contrato nuevo.</summary>
        public int Years;
        /// <summary>Sueldo semanal acordado.</summary>
        public long Wage;
    }

    /// <summary>Por qué no se pudo firmar un precontrato.</summary>
    public enum PreContractResult
    {
        /// <summary>Firmado.</summary>
        Done,
        /// <summary>No es un jugador de otro club o no existe.</summary>
        NotAvailable,
        /// <summary>Su contrato no vence dentro de la ventana de precontratos.</summary>
        NotExpiring,
        /// <summary>Ya está firmado.</summary>
        AlreadySigned,
        /// <summary>Ya hay el máximo de precontratos.</summary>
        TooMany,
        /// <summary>No alcanzan la caja o el presupuesto de sueldos.</summary>
        NoBudget,
        /// <summary>Rompería el cupo de extranjeros.</summary>
        ForeignQuota,
        /// <summary>El jugador no quiere venir: juega en otro país, a un nivel más alto que el del club.</summary>
        NotInterested,
        /// <summary>El club está inhibido por sus deudas.</summary>
        Banned
    }

    // Representantes (comisiones y primas), precontratos con jugadores a punto de quedar libres y el día de cierre de la ventana de pases. Los precontratos se guardan como
    // texto en OperationsState.Blobs["precontracts"] y el aviso del día de cierre en "deadline".
    public sealed partial class CareerSession
    {
        private const string PreContractsKey = "precontracts", DeadlineKey = "deadline";
        private readonly Dictionary<int, PreContract> _preContracts = new Dictionary<int, PreContract>();

        private AgentConfig AgentCfg => _cfg.Career.Agents;

        /// <summary>Representante de un jugador.</summary>
        /// <param name="p">Jugador.</param>
        public AgentKind AgentOf(Player p) => Agents.KindOf(p.Id, AgentCfg);

        /// <summary>Comisión de representante de una transferencia (la paga el comprador, aparte del monto).</summary>
        /// <param name="p">Jugador.</param>
        /// <param name="fee">Monto de la transferencia.</param>
        public long AgentCommissionOnFee(Player p, long fee) => Agents.FeeCommission(AgentOf(p), fee, AgentCfg);

        /// <summary>Lo que cobra el representante de un jugador por un contrato nuevo (comisión y prima de firma), en pesos.</summary>
        /// <param name="p">Jugador.</param>
        /// <param name="weeklyWage">Sueldo semanal del contrato.</param>
        public long AgentCostOnContract(Player p, long weeklyWage) => Agents.ContractCost(AgentOf(p), weeklyWage, AgentCfg);

        /// <summary>Paga al representante (de la caja) y avisa en el buzón.</summary>
        private void PayAgent(Player p, long amount)
        {
            if (amount <= 0)
            {
                return;
            }

            Data.Finances[Data.UserClubId].Record(Data.Today, FinanceCategory.Transfers, -amount);
            _inbox.Post("news.agent_paid", FullName(p), FormatMoney(amount), "agent." + AgentOf(p));
        }

        // ------------------------------------------------------------------ precontratos

        /// <summary>Jugadores de otros clubes cuyo contrato vence en los próximos días: se puede firmar con ellos desde ya (llegan libres al vencer).</summary>
        public List<Player> PreContractTargets()
        {
            int days = AgentCfg.PreContractDays;
            return Data.Players.Values.Where(p => p.ClubId.HasValue && p.ClubId != Data.UserClubId && p.Contract != null && IsExpiringSoon(p, days) && LoanOf(p.Id) == null && AgreedDealOf(p.Id) == null)
                .OrderByDescending(VisibleRating).ThenBy(p => p.Id).ToList();
        }

        private bool IsExpiringSoon(Player p, int days)
        {
            double left = (p.Contract.ExpiresOn - Data.Today).TotalDays;
            return left > 0 && left <= days;
        }

        /// <summary>Cuántos precontratos se pueden tener a la vez.</summary>
        public int MaxPreContracts => AgentCfg.MaxPreContracts;

        /// <summary>Precontratos firmados.</summary>
        public IReadOnlyCollection<PreContract> PreContracts => _preContracts.Values;

        /// <summary>Sueldo que pide un jugador por un precontrato (el de mercado de un libre, con el recargo de su representante).</summary>
        /// <param name="p">Jugador.</param>
        public long PreContractWage(Player p) => (long)(FreeAgentWage(p));

        /// <summary>Firma un precontrato: el jugador llegará libre al cerrar la temporada, con el sueldo de hoy. Se paga ya la comisión y la prima del representante.</summary>
        /// <param name="playerId">Jugador de otro club con el contrato por vencer.</param>
        public PreContractResult SignPreContract(int playerId)
        {
            Player p = PlayerOf(playerId);
            if (p == null || !p.ClubId.HasValue || p.ClubId == Data.UserClubId || p.Contract == null)
            {
                return PreContractResult.NotAvailable;
            }

            if (IsRetiringThisSeason(playerId) || AgreedDealOf(playerId) != null)
            {
                return PreContractResult.NotAvailable; // anunció su retiro: no firma con nadie
            }

            if (IsBannedFromSigning(Data.UserClubId))
            {
                return PreContractResult.Banned;
            }

            if (!IsExpiringSoon(p, AgentCfg.PreContractDays))
            {
                return PreContractResult.NotExpiring;
            }

            if (_preContracts.ContainsKey(playerId))
            {
                return PreContractResult.AlreadySigned;
            }

            if (_preContracts.Count >= AgentCfg.MaxPreContracts)
            {
                return PreContractResult.TooMany;
            }

            if (WouldBreakForeignQuota(p, Data.UserClubId))
            {
                return PreContractResult.ForeignQuota;
            }

            if (WouldRefuseToCome(p))
            {
                return PreContractResult.NotInterested;
            }

            long wage = PreContractWage(p), cost = AgentCostOnContract(p, wage);
            if (Data.Finances[Data.UserClubId].Cash < cost || WeeklyWages(Data.UserClubId) + _preContracts.Values.Sum(x => x.Wage) + wage > Data.Finances[Data.UserClubId].WeeklyWageBudget)
            {
                return PreContractResult.NoBudget;
            }

            BringIn(playerId);
            PayAgent(p, cost);
            _preContracts[playerId] = new PreContract { PlayerId = playerId, Years = AgentCfg.PreContractYears, Wage = wage };
            SyncAgents();
            return PreContractResult.Done;
        }

        /// <summary>Cierra la temporada para los precontratos: los jugadores se suman al club del usuario (si siguen sin renovar y hay lugar para ellos).</summary>
        private void CompletePreContracts()
        {
            foreach (PreContract pc in _preContracts.Values.OrderBy(x => x.PlayerId).ToList())
            {
                if (Data.Players.TryGetValue(pc.PlayerId, out Player p) && !p.ClubId.HasValue && !Data.Ops.Retired.Contains(p.Id)
                    && !WouldBreakForeignQuota(p, Data.UserClubId))
                {
                    SignPlayer(p, Data.UserClubId, pc.Wage, pc.Years);
                    Data.Signings.Add(new SigningRecord { PlayerId = p.Id, Name = FullName(p), Fee = 0, Date = Data.Today });
                    _inbox.Post("news.precontract_joined", FullName(p));
                }
                else
                {
                    _inbox.Post("news.precontract_failed", p != null ? FullName(p) : "?");
                }
            }

            _preContracts.Clear();
            SyncAgents();
        }

        private void SyncAgents()
        {
            Data.Ops.Blobs[PreContractsKey] = string.Join(";", _preContracts.Values.OrderBy(x => x.PlayerId).Select(x => x.PlayerId.ToString(Inv) + "|" + x.Years.ToString(Inv) + "|" + x.Wage.ToString(Inv)));
        }

        private void RestoreAgents()
        {
            _preContracts.Clear();
            foreach (string[] f in Records(PreContractsKey, 3))
            {
                int id = int.Parse(f[0], Inv);
                if (Data.Players.ContainsKey(id))
                {
                    _preContracts[id] = new PreContract { PlayerId = id, Years = int.Parse(f[1], Inv), Wage = long.Parse(f[2], Inv) };
                }
            }
        }

        // ------------------------------------------------------------------ día de cierre

        /// <summary>Hoy es uno de los últimos días de la ventana de pases.</summary>
        public bool IsDeadlineDay
        {
            get
            {
                if (!TransferWindowOpen)
                {
                    return false;
                }

                return (TransferWindowEnd - Data.Today.Date).TotalDays < AgentCfg.DeadlineDays;
            }
        }

        /// <summary>En los últimos días de la ventana llegan más ofertas por los jugadores del usuario (y el buzón avisa el primer día).</summary>
        private void DeadlineDay()
        {
            if (!IsDeadlineDay || !HasClub)
            {
                return;
            }

            string stamp = Data.Today.Year.ToString(Inv) + "-" + Data.Today.Month.ToString(Inv);
            if (!Data.Ops.Blobs.TryGetValue(DeadlineKey, out string last) || last != stamp)
            {
                Data.Ops.Blobs[DeadlineKey] = stamp;
                _inbox.Post("news.deadline_day");
            }

            for (int i = 0; i < AgentCfg.DeadlineExtraRolls; i++)
            {
                RivalOffers();
            }
        }
    }
}
