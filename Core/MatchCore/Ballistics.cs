using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    /// <summary>Efecto al salir del botín: giro vertical, giro hacia delante y fuerza de la turbulencia.</summary>
    public readonly struct BallFlight
    {
        /// <summary>Giro vertical (rad/s).</summary>
        public readonly float Side;
        /// <summary>Giro hacia delante (rad/s); negativo para el giro hacia atrás.</summary>
        public readonly float Dip;
        /// <summary>Intensidad del vaivén de un balón sin rotación.</summary>
        public readonly float Flutter;

        /// <summary>Combina los ejes de efecto de un golpe.</summary>
        public BallFlight(float side, float dip = 0f, float flutter = 0f)
        {
            Side = side;
            Dip = dip;
            Flutter = flutter;
        }

        /// <summary>Convierte el efecto en el vector de giro, perpendicular al avance cuando hay caída rápida.</summary>
        public Vec3 Axis(Vec2 direction) => new Vec3(-direction.Y * Dip, direction.X * Dip, Side);
    }

    /// <summary>Cálculo de velocidades de salida para que el balón llegue a donde se quiere.</summary>
    public static class Ballistics
    {
        private const int GroundSpeedIterations = 3;
        private const int LoftIterations = 8;
        private const float MinSinDouble = 0.05f;

        /// <summary>
        /// Velocidad inicial de un pase raso para que el balón llegue a la distancia indicada con la velocidad deseada,
        /// teniendo en cuenta la fricción de rodadura.
        /// </summary>
        /// <param name="distance">Distancia a recorrer (m).</param>
        /// <param name="arrivalSpeed">Velocidad con la que debe llegar (m/s).</param>
        /// <param name="c">Parámetros del balón.</param>
        public static float GroundSpeedForDistance(float distance, float arrivalSpeed, BallConfig c)
        {
            float speed = arrivalSpeed;
            for (int i = 0; i < GroundSpeedIterations; i++)
            {
                float averageSpeed = 0.5f * (speed + arrivalSpeed);
                float decel = c.RollDeceleration + c.RollDrag * averageSpeed;
                speed = MathF.Sqrt(arrivalSpeed * arrivalSpeed + 2f * decel * distance);
            }

            return speed;
        }

        /// <summary>Velocidad total de salida de un pase por alto que aterriza a la distancia dada.</summary>
        /// <param name="distance">Distancia horizontal al punto de caída (m).</param>
        /// <param name="loftAngle">Ángulo de elevación (rad).</param>
        /// <param name="c">Parámetros del balón.</param>
        public static float LobSpeed(float distance, float loftAngle, BallConfig c)
        {
            float sin2 = MathF.Max(MinSinDouble, MathF.Sin(2f * loftAngle));
            return MathF.Sqrt(distance * c.Gravity / sin2) * c.LobDragCompensation;
        }

        /// <summary>
        /// Velocidad total de salida de un lateral: el balón sale desde arriba de la cabeza y llega al compañero a la altura en la que lo puede
        /// controlar. Con la cuenta de un pase desde el piso (<see cref="LobSpeed"/>) le pasaba por arriba y seguía de largo hasta un rival.
        /// </summary>
        /// <param name="distance">Distancia horizontal al compañero (m).</param>
        /// <param name="loftAngle">Ángulo de elevación (rad).</param>
        /// <param name="drop">Metros que baja el balón entre las manos y el punto de llegada.</param>
        /// <param name="c">Parámetros del balón.</param>
        public static float ThrowSpeed(float distance, float loftAngle, float drop, BallConfig c)
        {
            float cos = MathF.Cos(loftAngle);
            float fall = MathF.Max(MinSinDouble, distance * MathF.Tan(loftAngle) + MathF.Max(0f, drop));
            return distance / cos * MathF.Sqrt(c.Gravity / (2f * fall)) * c.LobDragCompensation;
        }

        /// <summary>
        /// Elevación de un tiro para que pase por esa altura al llegar a esa distancia, contando el freno del aire. Sin contarlo, un tiro de
        /// lejos llegaba casi un metro más abajo de donde se apuntaba.
        /// </summary>
        /// <param name="distance">Distancia horizontal (m).</param>
        /// <param name="rise">Metros que tiene que subir desde donde se patea.</param>
        /// <param name="speed">Velocidad total de salida (m/s).</param>
        /// <param name="c">Parámetros del balón.</param>
        /// <returns>Ángulo de elevación (rad); puede ser negativo si hay que bajarla.</returns>
        public static float ShotLoft(float distance, float rise, float speed, BallConfig c)
        {
            float d = MathF.Max(distance, 1f), v = MathF.Max(speed, 1f), k = 2f * c.AirDrag * d;
            float fall = k > MathUtil.Epsilon ? 2f * d * d * (MathF.Exp(k) - 1f - k) / (k * k) : d * d; // distancia² con el freno del aire
            float loft = MathF.Atan2(rise, d);
            for (int i = 0; i < LoftIterations; i++)
            {
                float along = v * MathF.Cos(loft);
                loft = MathF.Atan2(rise + 0.5f * c.Gravity * fall / (along * along), d);
            }

            return loft;
        }

        /// <summary>Da al balón una velocidad de salida.</summary>
        /// <param name="ball">Balón a patear.</param>
        /// <param name="direction">Dirección horizontal (se normaliza).</param>
        /// <param name="speed">Velocidad total (m/s).</param>
        /// <param name="loftAngle">Ángulo de elevación (rad); 0 para pase raso.</param>
        /// <param name="spin">Giro (rad/s).</param>
        public static void Launch(BallState ball, Vec2 direction, float speed, float loftAngle, float spin)
        {
            Launch(ball, direction, speed, loftAngle, new BallFlight(spin));
        }

        /// <summary>Da la velocidad de salida y fija los ejes de giro del golpe para todo el vuelo.</summary>
        public static void Launch(BallState ball, Vec2 direction, float speed, float loftAngle, BallFlight flight)
        {
            Vec2 d = direction.Normalized;
            float horizontal = speed * MathF.Cos(loftAngle);
            ball.Vel = new Vec3(d.X * horizontal, d.Y * horizontal, speed * MathF.Sin(loftAngle));
            float phase = d.Angle * 2.7f + ball.Pos.X * 0.37f + ball.Pos.Y * 0.73f;
            ball.SetSpin(flight.Axis(d), flight.Flutter, phase);
        }
    }
}
