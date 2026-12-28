using System;
using Football.Core.Career;

namespace Football.Core.Tests.Career
{
    /// <summary>Atajos de las pruebas para fichar sin repetir la negociación con el jugador.</summary>
    internal static class DealHelpers
    {
        /// <summary>Cierra con el jugador un pase ya arreglado con su club, dándole lo que pide (y lugar en el tope de sueldos).</summary>
        public static bool SignAgreed(this CareerSession s, int playerId)
        {
            RenewalDemand want = s.TermsDemand(s.PlayerOf(playerId));
            s.Data.Finances[s.Data.UserClubId].WeeklyWageBudget += Math.Max(0L, want.Wage - s.FreeWages);
            return s.NegotiateTerms(playerId, want.Wage, want.Years, want.Role).Outcome == ContractOutcome.Accepted;
        }

        /// <summary>Usa la cláusula y cierra con el jugador.</summary>
        public static bool BuyByClause(this CareerSession s, int playerId) => s.PayReleaseClause(playerId) && s.SignAgreed(playerId);
    }
}
