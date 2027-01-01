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
        Quiet,
        /// <summary>De espaldas a la gente, salta, gira en el aire y cae plantado de cara a la tribuna.</summary>
        Leap,
        /// <summary>Acuna a un bebé en los brazos, con los compañeros en fila a sus costados haciendo lo mismo.</summary>
        Cradle,
        /// <summary>La palomita: se tira de panza y resbala por el césped.</summary>
        Dive,
        /// <summary>Aplausos y saludo a la tribuna.</summary>
        Applaud,
        /// <summary>Un salto con un puñetazo al aire y caída escalonada.</summary>
        FistJump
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
        /// Elige el festejo según el momento del partido. Los de siempre y los nuevos se van turnando: en un partido no se repite ninguno hasta que pasaron todos, y cada partido
        /// los recorre en otro orden. No usa el azar del partido: el mismo gol se festeja siempre igual y el resultado no depende del festejo.
        /// </summary>
        /// <param name="c">Valores del festejo.</param>
        /// <param name="margin">Goles de ventaja del que convirtió, ya contado este gol (negativo = sigue perdiendo).</param>
        /// <param name="progress">Avance del partido: 0 al empezar, 1 al cumplirse los 90 minutos, más en el alargue.</param>
        /// <param name="order">Orden en que se recorren en este partido (<see cref="OrderOf"/>).</param>
        /// <param name="goalNumber">Número de gol del partido (1 el primero).</param>
        /// <returns>El festejo.</returns>
        public static GoalCelebration Choose(CelebrationConfig c, int margin, float progress, uint order, int goalNumber)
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
            uint count = (uint)Turns.Length, start = order % count;
            uint stride = Strides[order / count % (uint)Strides.Length];
            CelebrationStyle style = Turns[(start + (uint)Math.Max(0, goalNumber - 1) * stride) % count];
            float mates = MathUtil.Lerp(c.MinMates, c.MaxMates, MathUtil.Clamp01((intensity - c.LowIntensity) / (1f - c.LowIntensity)));
            return new GoalCelebration(style, intensity, (int)MathF.Round(mates), MathUtil.Lerp(c.NormalSeconds, c.LongSeconds, intensity * intensity));
        }

        /// <summary>Los festejos que se turnan, los de siempre y los nuevos intercalados.</summary>
        private static readonly CelebrationStyle[] Turns =
        {
            CelebrationStyle.Corner, CelebrationStyle.Leap, CelebrationStyle.Applaud, CelebrationStyle.KneeSlide, CelebrationStyle.Cradle,
            CelebrationStyle.HandToEar, CelebrationStyle.FistJump, CelebrationStyle.Dive, CelebrationStyle.Badge
        };

        // Pasos coprimos con los nueve festejos: se recorren todos antes de volver al primero.
        private static readonly uint[] Strides = { 1, 2, 4, 5, 7, 8 };
        /// <summary>Cantidad de festejos que se turnan durante el partido.</summary>
        public static int RotatingCount => Turns.Length;

        /// <summary>Orden de los festejos de un partido a partir de su semilla: siempre el mismo para el mismo partido, y sin gastar azar.</summary>
        /// <param name="seed">Semilla del partido.</param>
        /// <returns>Número bien repartido.</returns>
        public static uint OrderOf(ulong seed)
        {
            ulong state = seed;
            return (uint)(HashUtil.SplitMix64Next(ref state) >> 33);
        }
    }
}
