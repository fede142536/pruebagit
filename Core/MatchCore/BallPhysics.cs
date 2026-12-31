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
            float spin = ball.Spin, half = 0.5f * step * step;
            seconds = 0f;
            point = pos.Horizontal;
            bool above = pos.Z > height;
            while (above || v.Z > 0f)
            {
                float drag = c.AirDrag * v.Length, magnus = c.MagnusCoefficient * spin;
                float ax = -drag * v.X - magnus * v.Y, ay = -drag * v.Y + magnus * v.X, az = -c.Gravity - drag * v.Z;
                var next = new Vec3(pos.X + v.X * step + ax * half, pos.Y + v.Y * step + ay * half, pos.Z + v.Z * step + az * half);
                if (above && next.Z <= height)
                {
                    float part = (pos.Z - height) / (pos.Z - next.Z); // del último paso, solo lo que falta hasta esa altura
                    seconds += step * part;
                    point = new Vec2(MathUtil.Lerp(pos.X, next.X, part), MathUtil.Lerp(pos.Y, next.Y, part));
                    return true;
                }

                pos = next;
                v.X += ax * step;
                v.Y += ay * step;
                v.Z += az * step;
                spin *= MathF.Max(0f, 1f - c.SpinDecay * step);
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
        public static bool CrossesPlane(BallState ball, BallConfig c, float x, float step, out Vec3 at)
        {
            Vec3 pos = ball.Pos, v = ball.Vel;
            float spin = ball.Spin, half = 0.5f * step * step, side = MathF.Sign(x - pos.X);
            at = pos;
            for (float seconds = 0f; seconds < MaxFlightSeconds && v.X * side > MinForwardSpeed; seconds += step)
            {
                float drag = c.AirDrag * v.Length, magnus = c.MagnusCoefficient * spin;
                float ax = -drag * v.X - magnus * v.Y, ay = -drag * v.Y + magnus * v.X, az = -c.Gravity - drag * v.Z;
                var next = new Vec3(pos.X + v.X * step + ax * half, pos.Y + v.Y * step + ay * half, pos.Z + v.Z * step + az * half);
                if ((next.X - x) * side >= 0f)
                {
                    float part = (x - pos.X) / (next.X - pos.X);
                    at = new Vec3(x, MathUtil.Lerp(pos.Y, next.Y, part), MathUtil.Lerp(pos.Z, next.Z, part));
                    return true;
                }

                pos = next;
                v.X += ax * step;
                v.Y += ay * step;
                v.Z += az * step;
                spin *= MathF.Max(0f, 1f - c.SpinDecay * step);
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
            ball.Spin *= MathF.Max(0f, 1f - c.GroundSpinDecay * dt);
        }

        private static void Fly(BallState ball, float dt, BallConfig c)
        {
            Vec3 v = ball.Vel;
            float speed = v.Length;
            float drag = c.AirDrag * speed;
            float magnus = c.MagnusCoefficient * ball.Spin;

            // Aceleración en el instante inicial; integración exacta para aceleración constante.
            float ax = -drag * v.X - magnus * v.Y;
            float ay = -drag * v.Y + magnus * v.X;
            float az = -c.Gravity - drag * v.Z;

            float half = 0.5f * dt * dt;
            ball.Pos.X += v.X * dt + ax * half;
            ball.Pos.Y += v.Y * dt + ay * half;
            ball.Pos.Z += v.Z * dt + az * half;
            ball.Vel.X += ax * dt;
            ball.Vel.Y += ay * dt;
            ball.Vel.Z += az * dt;
            ball.Spin *= MathF.Max(0f, 1f - c.SpinDecay * dt);

            if (ball.Pos.Z <= 0f)
            {
                ball.Pos.Z = 0f;
                if (ball.Vel.Z < -c.MinBounceSpeed)
                {
                    float down = -ball.Vel.Z;
                    ball.Vel.Z = down * c.Restitution;
                    // En un pique rasante, la pérdida horizontal crece de forma
                    // continua desde cero hasta la fricción de un impacto pleno.
                    float impact = MathUtil.Clamp01((down - c.MinBounceSpeed) / MathF.Max(c.MinBounceSpeed, GroundEpsilon));
                    float retention = MathUtil.Lerp(1f, c.BounceFriction, impact);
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
