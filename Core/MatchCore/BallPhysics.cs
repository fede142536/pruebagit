using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    /// <summary>Resultado de un paso de física que merece un evento.</summary>
    public enum BallHit
    {
        /// <summary>Sin choques con la portería.</summary>
        None,
        /// <summary>Choque con un poste.</summary>
        Post,
        /// <summary>Choque con el larguero.</summary>
        Crossbar
    }

    /// <summary>
    /// Física del balón con paso fijo: gravedad, arrastre cuadrático, rebote, rodadura con fricción,
    /// efecto (Magnus simplificado) y choques con postes y larguero. Sin allocations.
    /// </summary>
    public static class BallPhysics
    {
        private const float GroundEpsilon = 0.001f;
        private const float WoodworkSideKick = 0.3f;

        /// <summary>Avanza el balón un paso de simulación.</summary>
        /// <param name="ball">Estado a modificar.</param>
        /// <param name="dt">Duración del paso (s).</param>
        /// <param name="c">Parámetros del balón.</param>
        /// <param name="pitch">Geometría del campo (para postes y larguero).</param>
        /// <returns>Si el balón chocó con la portería en este paso.</returns>
        public static BallHit Step(BallState ball, float dt, BallConfig c, Pitch pitch)
        {
            Vec3 previous = ball.Pos;

            if (ball.Pos.Z <= GroundEpsilon && ball.Vel.Z <= GroundEpsilon)
            {
                RollOnGround(ball, dt, c);
            }
            else
            {
                Fly(ball, dt, c);
            }

            return CheckWoodwork(ball, previous, c, pitch);
        }

        /// <summary>
        /// Por dónde va a pasar el balón cuando baje a cierta altura, con el freno del aire y el efecto (sin rebotes). Sin contarlos, un centro largo
        /// se esperaba varios metros más allá de donde caía.
        /// </summary>
        /// <param name="ball">Balón (no se modifica).</param>
        /// <param name="c">Parámetros del balón.</param>
        /// <param name="height">Altura (m) a la que se quiere saber.</param>
        /// <param name="step">Paso del cálculo (s).</param>
        /// <param name="point">Punto del campo.</param>
        /// <param name="seconds">Tiempo que falta.</param>
        /// <returns>Falso si ya no va a pasar por esa altura bajando.</returns>
        public static bool DropTo(BallState ball, BallConfig c, float height, float step, out Vec2 point, out float seconds)
        {
            Vec3 pos = ball.Pos, v = ball.Vel;
            Vec3 spin = ball.AngularVelocity;
            float age = ball.FlightAge;
            seconds = 0f;
            point = pos.Horizontal;
            bool above = pos.Z > height;
            while (seconds < MaxFlightSeconds && (above || v.Z > 0f))
            {
                Vec3 next = pos;
                AirStep(ref next, ref v, ref spin, ref age, ball.Flutter, ball.FlutterPhase, step, c);
                if (above && next.Z <= height)
                {
                    float part = (pos.Z - height) / (pos.Z - next.Z); // del último paso, solo lo que falta hasta esa altura
                    seconds += step * part;
                    point = new Vec2(MathUtil.Lerp(pos.X, next.X, part), MathUtil.Lerp(pos.Y, next.Y, part));
                    return true;
                }

                pos = next;
                seconds += step;
                above = pos.Z > height;
            }

            return false;
        }

        /// <summary>Por dónde pasa el balón al llegar a una línea paralela a la de meta, con el freno del aire y el efecto (sin rebotes: por debajo del piso da negativo).</summary>
        /// <param name="ball">Balón (no se modifica).</param>
        /// <param name="c">Parámetros del balón.</param>
        /// <param name="x">Línea (X del campo).</param>
        /// <param name="step">Paso del cálculo (s).</param>
        /// <param name="at">Punto de paso.</param>
        /// <returns>Falso si no va hacia ahí o se queda sin fuerza antes.</returns>
        public static bool CrossesPlane(BallState ball, BallConfig c, float x, float step, out Vec3 at) =>
            CrossesPlane(ball, c, x, step, out at, out _);

        /// <summary>Predice un cruce en vuelo e indica cuánto falta hasta el plano.</summary>
        public static bool CrossesPlane(BallState ball, BallConfig c, float x, float step, out Vec3 at, out float time)
        {
            Vec3 pos = ball.Pos, v = ball.Vel, spin = ball.AngularVelocity;
            float age = ball.FlightAge, side = MathF.Sign(x - pos.X);
            at = pos;
            time = 0f;
            for (float seconds = 0f; seconds < MaxFlightSeconds && v.X * side > MinForwardSpeed; seconds += step)
            {
                Vec3 next = pos;
                AirStep(ref next, ref v, ref spin, ref age, ball.Flutter, ball.FlutterPhase, step, c);
                if ((next.X - x) * side >= 0f)
                {
                    float part = (x - pos.X) / (next.X - pos.X);
                    at = new Vec3(x, MathUtil.Lerp(pos.Y, next.Y, part), MathUtil.Lerp(pos.Z, next.Z, part));
                    time = seconds + step * part;
                    return true;
                }

                pos = next;
            }

            return false;
        }

        private const float MaxFlightSeconds = 6f, MinForwardSpeed = 0.5f;

        private static void RollOnGround(BallState ball, float dt, BallConfig c)
        {
            ball.Pos.Z = 0f;
            ball.Vel.Z = 0f;
            float speed = ball.Vel.HorizontalLength;
            if (speed > 0f)
            {
                float decel = c.RollDeceleration + c.RollDrag * speed;
                float scale = MathF.Max(0f, speed - decel * dt) / speed;
                ball.Vel.X *= scale;
                ball.Vel.Y *= scale;
            }

            ball.Pos.X += ball.Vel.X * dt;
            ball.Pos.Y += ball.Vel.Y * dt;
            ball.AngularVelocity *= MathF.Max(0f, 1f - c.GroundSpinDecay * dt);
            ball.Flutter = 0f;
        }

        // El vuelo real y todas las predicciones usan el mismo paso de arrastre, gravedad, Magnus y turbulencia.
        private static void AirStep(ref Vec3 pos, ref Vec3 v, ref Vec3 spin, ref float age, float flutter, float phase, float dt, BallConfig c)
        {
            float speed = v.Length, drag = c.AirDrag * speed, k = c.MagnusCoefficient;
            float ax = -drag * v.X + k * (spin.Y * v.Z - spin.Z * v.Y);
            float ay = -drag * v.Y + k * (spin.Z * v.X - spin.X * v.Z);
            float az = -c.Gravity - drag * v.Z + k * (spin.X * v.Y - spin.Y * v.X);
            if (flutter > 0f)
            {
                // Dos oscilaciones suaves con frecuencias distintas para que no haya un zigzag periódico.
                // La fase nace del golpe, así la guía y la grabación repiten exactamente la misma turbulencia.
                float scale = flutter * speed * MathF.Min(1f, speed / 18f);
                float sideways = scale * (0.65f * MathF.Sin(age * 14.8f + phase) + 0.35f * MathF.Sin(age * 26.1f - phase));
                Vec2 direction = v.Horizontal.Normalized;
                ax -= direction.Y * sideways;
                ay += direction.X * sideways;
                az += scale * 0.32f * MathF.Sin(age * 21.3f + phase * 1.7f);
            }

            float half = 0.5f * dt * dt;
            pos.X += v.X * dt + ax * half;
            pos.Y += v.Y * dt + ay * half;
            pos.Z += v.Z * dt + az * half;
            v.X += ax * dt;
            v.Y += ay * dt;
            v.Z += az * dt;
            spin *= MathF.Max(0f, 1f - c.SpinDecay * dt);
            age += dt;
        }

        private static void Fly(BallState ball, float dt, BallConfig c)
        {
            AirStep(ref ball.Pos, ref ball.Vel, ref ball.AngularVelocity, ref ball.FlightAge, ball.Flutter, ball.FlutterPhase, dt, c);

            if (ball.Pos.Z <= 0f)
            {
                ball.Pos.Z = 0f;
                ball.Flutter = 0f;
                if (ball.Vel.Z < -c.MinBounceSpeed)
                {
                    float down = -ball.Vel.Z;
                    ball.Vel.Z = down * c.Restitution;
                    float retention = c.HorizontalRetention(down);
                    ball.Vel.X *= retention;
                    ball.Vel.Y *= retention;
                }
                else
                {
                    ball.Vel.Z = 0f;
                }
            }
        }

        private static BallHit CheckWoodwork(BallState ball, Vec3 previous, BallConfig c, Pitch pitch)
        {
            for (int i = 0; i < 2; i++)
            {
                float end = i == 0 ? 1f : -1f;
                float planeX = end * pitch.HalfLength;
                float before = previous.X - planeX;
                float after = ball.Pos.X - planeX;
                bool crossingOutward = end * (ball.Pos.X - previous.X) > 0f && before * after <= 0f && before != after;
                if (!crossingOutward)
                {
                    continue;
                }

                float t = before / (before - after);
                float y = previous.Y + (ball.Pos.Y - previous.Y) * t;
                float z = previous.Z + (ball.Pos.Z - previous.Z) * t;
                float contact = pitch.Config.PostRadius + c.Radius;

                bool barHit = MathF.Abs(y) <= pitch.GoalHalfWidth && MathF.Abs(z - pitch.GoalHeight) < contact;
                if (barHit)
                {
                    BounceOffWoodwork(ball, end, y, z, c, pitch);
                    ball.Vel.Z = z >= pitch.GoalHeight ? MathF.Abs(ball.Vel.Z) : -MathF.Abs(ball.Vel.Z);
                    return BallHit.Crossbar;
                }

                float postDistance = MathF.Abs(MathF.Abs(y) - pitch.GoalHalfWidth);
                bool postHit = postDistance < contact && z < pitch.GoalHeight + contact;
                if (postHit)
                {
                    BounceOffWoodwork(ball, end, y, z, c, pitch);
                    // Por dentro del poste el balón sale hacia el centro; por fuera, hacia fuera.
                    float inside = MathF.Abs(y) < pitch.GoalHalfWidth ? -1f : 1f;
                    ball.Vel.Y += MathF.Sign(y) * inside * MathF.Abs(ball.Vel.X) * WoodworkSideKick;
                    return BallHit.Post;
                }
            }

            return BallHit.None;
        }

        private static void BounceOffWoodwork(BallState ball, float end, float y, float z, BallConfig c, Pitch pitch)
        {
            ball.Pos = new Vec3(end * (pitch.HalfLength - c.Radius), y, MathF.Max(z, 0f));
            ball.Vel.X = -ball.Vel.X * c.WoodworkRestitution;
            ball.Vel.Y *= c.WoodworkRestitution;
            ball.Vel.Z *= c.WoodworkRestitution;
        }
    }
}
