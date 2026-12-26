using UnityEngine;

namespace Football.Game
{
    /// <summary>Cómo se escribe la energía de un jugador en las alineaciones: el mismo porcentaje y los mismos colores en la carrera y en el partido.</summary>
    public static class EnergyText
    {
        /// <summary>Verde de la energía de sobra (el acento del juego es azul y no se lee como «lleno»).</summary>
        public static readonly Color Full = new Color(0.45f, 0.86f, 0.55f);

        private const float GoodFrom = 0.75f, FairFrom = 0.5f; // por debajo de la mitad ya corre bastante menos

        /// <summary>Porcentaje entero («87%»).</summary>
        /// <param name="share">Energía de 0 a 1.</param>
        public static string Percent(float share) => Mathf.RoundToInt(Mathf.Clamp01(share) * 100f) + "%";

        /// <summary>Verde con energía de sobra, ámbar si viene justo y rojo si está agotado.</summary>
        /// <param name="share">Energía de 0 a 1.</param>
        public static Color ColorOf(float share) => share >= GoodFrom ? Full : share >= FairFrom ? UiTheme.Amber : UiTheme.Danger;
    }
}
