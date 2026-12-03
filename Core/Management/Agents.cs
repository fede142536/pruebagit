using System;

namespace Football.Core.Management
{
    /// <summary>Tipo de representante de un jugador: cuánto cobra y cuánto exige.</summary>
    public enum AgentKind
    {
        /// <summary>Razonable: comisión normal y sin extras.</summary>
        Fair,
        /// <summary>Codicioso: comisión alta, prima de firma y pide más sueldo.</summary>
        Greedy,
        /// <summary>Leal al club: comisión baja y facilita las negociaciones.</summary>
        Loyal
    }

    /// <summary>Representantes, precontratos y cierre de la ventana de pases (viven en <c>career.json</c>); los arreglos van en el orden Razonable, Codicioso, Leal.</summary>
    [Serializable]
    public sealed class AgentConfig
    {
        /// <summary>Probabilidad de ser codicioso y de ser leal (el resto es razonable), en porcentaje.</summary>
        public int GreedyPercent = 30, LoyalPercent = 25;
        /// <summary>Comisión sobre el monto de una transferencia que paga el comprador.</summary>
        public float[] CommissionOfFee = { 0.05f, 0.10f, 0.03f };
        /// <summary>Comisión del representante en semanas de sueldo (jugador libre o precontrato).</summary>
        public float[] CommissionWeeks = { 10f, 20f, 6f };
        /// <summary>Prima de firma que pide el jugador, en semanas de sueldo.</summary>
        public float[] SigningBonusWeeks = { 0f, 8f, 0f };
        /// <summary>Multiplicador del sueldo que pide.</summary>
        public float[] WageScale = { 1f, 1.1f, 0.95f };
        /// <summary>Días antes del vencimiento del contrato desde los que se puede firmar un precontrato.</summary>
        public int PreContractDays = 180;
        /// <summary>Precontratos que puede tener firmados a la vez.</summary>
        public int MaxPreContracts = 3;
        /// <summary>Años del contrato de un precontrato.</summary>
        public int PreContractYears = 3;
        /// <summary>Días finales de cada ventana de pases (el «día de cierre»): llegan más ofertas.</summary>
        public int DeadlineDays = 3;
        /// <summary>Veces extra que se buscan ofertas por los jugadores del usuario cada día de cierre.</summary>
        public int DeadlineExtraRolls = 2;
    }

    /// <summary>Qué representante tiene cada jugador y cuánto cobra.</summary>
    public static class Agents
    {
        private const int HashSteps = 100;

        /// <summary>Representante de un jugador (fijo, sale de su identificador).</summary>
        /// <param name="playerId">Jugador.</param>
        /// <param name="c">Parámetros.</param>
        public static AgentKind KindOf(int playerId, AgentConfig c)
        {
            uint h = unchecked((uint)playerId * 2654435761u);
            h ^= h >> 15;
            int roll = (int)((h >> 4) % HashSteps);
            return roll < c.GreedyPercent ? AgentKind.Greedy : roll < c.GreedyPercent + c.LoyalPercent ? AgentKind.Loyal : AgentKind.Fair;
        }

        /// <summary>Comisión de una transferencia.</summary>
        /// <param name="kind">Representante.</param>
        /// <param name="fee">Monto de la transferencia.</param>
        /// <param name="c">Parámetros.</param>
        public static long FeeCommission(AgentKind kind, long fee, AgentConfig c) => (long)Math.Round(fee * (double)c.CommissionOfFee[(int)kind]);

        /// <summary>Comisión más prima de firma de un contrato (jugador libre o precontrato).</summary>
        /// <param name="kind">Representante.</param>
        /// <param name="weeklyWage">Sueldo semanal.</param>
        /// <param name="c">Parámetros.</param>
        public static long ContractCost(AgentKind kind, long weeklyWage, AgentConfig c) =>
            (long)Math.Round(weeklyWage * (double)(c.CommissionWeeks[(int)kind] + c.SigningBonusWeeks[(int)kind]));
    }
}
