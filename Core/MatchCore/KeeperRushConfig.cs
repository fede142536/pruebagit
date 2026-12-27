using System;

namespace Football.Core.MatchCore
{
    /// <summary>
    /// El arquero que sale a achicar (D-300): cuándo puede mandarlo la persona, cuánto tapa cerca del que patea y cómo le responde el que ataca.
    /// </summary>
    [Serializable]
    public sealed class KeeperRushConfig
    {
        /// <summary>La persona puede hacerlo salir con la pelota a esta distancia de su arco o menos (m).</summary>
        public float OrderRange = 34f;
        /// <summary>A esta distancia del que patea, o menos, tapa todo lo que puede (m).</summary>
        public float Near = 2.5f;
        /// <summary>Desde esta distancia ya no achica: vale la atajada de siempre (m).</summary>
        public float Far = 7f;
        /// <summary>Lo que cubre a cada lado con el cuerpo, los brazos y las piernas abiertos (m).</summary>
        public float Spread = 1.7f;
        /// <summary>Lo que suma a la probabilidad de atajar una pelota que le va al cuerpo estando encima del que patea.</summary>
        public float Bonus = 0.34f;
        /// <summary>El que ataca con la IA decide cómo resolver cuando el arquero está a esta distancia o menos (m).</summary>
        public float PlanGap = 9f;
        /// <summary>Encontrando al arquero a esta distancia del arco o menos, casi siempre patea (m).</summary>
        public float PastFrom = 11f;
        /// <summary>Y a esta o más, casi siempre busca pasarlo (m).</summary>
        public float PastFull = 20f;
        /// <summary>La IA se la pica por arriba: probabilidad con Finishing y Composure en 100, cerca del arco.</summary>
        public float ChipNear = 0.2f;
        /// <summary>La misma probabilidad cuando el arquero salió lejos.</summary>
        public float ChipFar = 0.55f;
        /// <summary>Metros por encima de las manos del arquero que salió con los que se busca pasarla en un globo.</summary>
        public float ChipClear = 0.25f;
        /// <summary>Error de fuerza de un globo (desvío relativo) sin nada de definición; el que define bien le erra menos de la mitad.</summary>
        public float ChipPowerError = 0.13f;
        /// <summary>Elevación máxima de un globo (grados).</summary>
        public float ChipMaxLoftDeg = 56f;
        /// <summary>Para picarla, el arquero tiene que estar a esta distancia de su arco o más (m).</summary>
        public float ChipOffLine = 5f;
        /// <summary>La IA lo gambetea: probabilidad con Dribbling en 100, cerca del arco.</summary>
        public float RoundNear = 0.1f;
        /// <summary>La misma probabilidad cuando el arquero salió lejos.</summary>
        public float RoundFar = 0.6f;
        /// <summary>Metros al costado del arquero por donde pasa.</summary>
        public float RoundWidth = 3f;
        /// <summary>Y metros más allá de él.</summary>
        public float RoundAhead = 1.5f;
        /// <summary>Con el arquero corrido menos que esto de su camino, elige el lado al azar (m).</summary>
        public float RoundCentred = 0.3f;
    }
}
