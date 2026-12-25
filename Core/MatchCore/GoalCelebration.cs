using System;
using Football.Core.Common;

namespace Football.Core.MatchCore
{
    /// <summary>Cómo festeja un gol el que lo hizo.</summary>
    public enum CelebrationStyle : byte
    {
        /// <summary>No hay festejo (gol en contra).</summary>
        None,
        /// <summary>Corre al córner con los brazos abiertos y baila.</summary>
        Corner,
        /// <summary>Se desliza de rodillas hacia la tribuna.</summary>
        KneeSlide,
        /// <summary>Se planta frente a la tribuna con las manos en las orejas.</summary>
        HandToEar,
        /// <summary>Besa el escudo y señala al cielo.</summary>
        Badge,
        /// <summary>Sigue perdiendo y queda poco: busca el balón en la red y lo lleva corriendo al medio.</summary>
        Hurry,
        /// <summary>El partido ya está definido: un abrazo corto y a seguir.</summary>
        Quiet
    }

    /// <summary>Un festejo: qué hace el goleador, con cuánta intensidad se vive, cuántos compañeros lo acompañan y cuánto dura.</summary>
    public readonly struct GoalCelebration
    {
        /// <summary>Crea un festejo.</summary>
        /// <param name="style">Qué hace el goleador.</param>
        /// <param name="intensity">Cuánto se vive el gol, de 0 a 1.</param>
        /// <param name="mates">Compañeros que van a abrazarlo.</param>
        /// <param name="seconds">Duración de la pausa (s).</param>
        public GoalCelebration(CelebrationStyle style, float intensity, int mates, float seconds)
        {
            Style = style;
            Intensity = intensity;
            Mates = mates;
            Seconds = seconds;
        }

        /// <summary>Qué hace el goleador.</summary>
        public CelebrationStyle Style { get; }

        /// <summary>Cuánto se vive el gol, de 0 (nada) a 1 (gol decisivo sobre la hora).</summary>
        public float Intensity { get; }

        /// <summary>Compañeros que van a abrazarlo.</summary>
        public int Mates { get; }

        /// <summary>Duración de la pausa (s).</summary>
        public float Seconds { get; }

        /// <summary>
        /// Elige el festejo según el momento del partido y el jugador. No usa el azar del partido: el mismo gol se festeja siempre igual y
        /// el resultado no depende del festejo.
        /// </summary>
        /// <param name="c">Valores del festejo.</param>
        /// <param name="margin">Goles de ventaja del que convirtió, ya contado este gol (negativo = sigue perdiendo).</param>
        /// <param name="progress">Avance del partido: 0 al empezar, 1 al cumplirse los 90 minutos, más en el alargue.</param>
        /// <param name="playerKey">Identidad del goleador (<see cref="KeyOf"/>): decide su festejo preferido.</param>
        /// <param name="goalNumber">Número de gol del partido: hace que el mismo jugador no repita siempre.</param>
        /// <returns>El festejo.</returns>
        public static GoalCelebration Choose(CelebrationConfig c, int margin, float progress, uint playerKey, int goalNumber)
        {
            if (margin < 0 && progress >= c.HurryFrom)
            {
                return new GoalCelebration(CelebrationStyle.Hurry, c.LowIntensity, 0, c.ShortSeconds);
            }

            if (margin >= c.QuietMargin)
            {
                return new GoalCelebration(CelebrationStyle.Quiet, c.LowIntensity, c.MinMates, c.ShortSeconds);
            }

            bool levels = margin == 0 || margin == 1; // empata o pasa al frente
            float intensity = levels ? (progress >= c.LateFrom ? 1f : c.HighIntensity) : margin < 0 ? c.LowIntensity : c.NormalIntensity;
            int favourite = (int)(playerKey % StyleCount);
            int step = goalNumber % c.FavouriteRepeats == 0 ? 1 : 0; // de vez en cuando cambia su preferido
            var style = (CelebrationStyle)((int)CelebrationStyle.Corner + (favourite + step) % StyleCount);
            float mates = MathUtil.Lerp(c.MinMates, c.MaxMates, MathUtil.Clamp01((intensity - c.LowIntensity) / (1f - c.LowIntensity)));
            return new GoalCelebration(style, intensity, (int)MathF.Round(mates), MathUtil.Lerp(c.NormalSeconds, c.LongSeconds, intensity * intensity));
        }

        private const int StyleCount = 4; // Corner, KneeSlide, HandToEar y Badge

        /// <summary>Identidad estable de un jugador a partir de su nombre y su dorsal (siempre la misma, en cualquier equipo de pruebas).</summary>
        /// <param name="name">Nombre.</param>
        /// <param name="number">Dorsal.</param>
        /// <returns>Número bien repartido.</returns>
        public static uint KeyOf(string name, int number)
        {
            unchecked
            {
                uint h = 2166136261u;
                foreach (char ch in name ?? string.Empty)
                {
                    h = (h ^ ch) * 16777619u;
                }

                h = (h ^ (uint)number) * 16777619u;
                return (h ^ (h >> 15)) >> 3;
            }
        }
    }
}
