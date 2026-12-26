using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    /// <summary>Cinemática de los jugadores: aceleración limitada, giro con inercia y resistencia. Sin allocations.</summary>
    public static class PlayerMotion
    {
        private const float ShuffleAcceleration = 25f;

        /// <summary>Avanza un jugador un paso hacia su objetivo.</summary>
        /// <param name="p">Jugador.</param>
        /// <param name="dt">Duración del paso (s).</param>
        /// <param name="c">Parámetros de jugadores.</param>
        /// <param name="fatigueScale">Multiplicador del cansancio.</param>
        /// <param name="pace">Parte de su velocidad punta que puede usar (con la pelota se corre un poco menos).</param>
        /// <param name="startRadius">El que ya llegó no vuelve a arrancar hasta que su objetivo se aleja más que esto (m); 0 = sigue a su objetivo sin tolerancia.</param>
        public static void Step(MatchPlayer p, float dt, PlayerConfig c, float fatigueScale = 1f, float startRadius = 0f, float pace = 1f)
        {
            Vec2 toTarget = p.Target - p.Pos;
            float distance = toTarget.Length;

            // El cansancio resta velocidad punta y aceleración; una lesión leve, más velocidad.
            float staminaFactor = MathUtil.Lerp(c.StaminaSpeedFloor, 1f, p.Stamina);
            float topSpeed = p.TopSpeed * staminaFactor * (p.Injured ? c.InjurySpeedFactor : 1f) * pace;
            float desiredSpeed = topSpeed * MathUtil.Clamp01(p.SpeedFactor);
            float acceleration = p.Acceleration * MathUtil.Lerp(c.StaminaAccelerationFloor, 1f, p.Stamina);

            if (p.Shuffling)
            {
                desiredSpeed = c.KeeperShuffleSpeed;
                acceleration = ShuffleAcceleration;
            }

            p.Settled = distance < (p.Settled ? MathF.Max(startRadius, c.StopRadius) : c.StopRadius);
            if (p.Settled)
            {
                desiredSpeed = 0f;
            }
            else if (distance < c.ArriveRadius)
            {
                desiredSpeed *= MathUtil.Clamp(distance / c.ArriveRadius, 0.25f, 1f);
            }

            if (desiredSpeed > MathUtil.Epsilon)
            {
                float targetHeading = toTarget.Angle;
                if (p.Shuffling)
                {
                    p.Heading = targetHeading;
                    p.TurnVelocity = 0f;
                }
                else
                {
                    float turned = Turn(p, MathUtil.AngleDiff(targetHeading, p.Heading), p.Speed < 1f ? c.IdleTurnScale : 1f, dt, c);
                    if (p.Speed < 1f)
                    {
                        p.IdleTurnDegrees += MathF.Abs(turned) * (180f / MathF.PI);
                    }

                    float remaining = MathUtil.AngleDiff(targetHeading, p.Heading);
                    desiredSpeed *= MathF.Max(c.MisalignedSpeedFactor, MathF.Cos(remaining));
                }
            }

            if (desiredSpeed > p.Speed)
            {
                p.Speed = MathF.Min(desiredSpeed, p.Speed + acceleration * dt);
            }
            else
            {
                p.Speed = MathF.Max(desiredSpeed, p.Speed - c.Deceleration * dt);
            }

            p.Pos += Vec2.FromAngle(p.Heading) * (p.Speed * dt);
            UpdateStamina(p, dt * fatigueScale, c);
        }

        /// <summary>
        /// Gira hacia donde le falta, con el peso del cuerpo: toma el giro, lo sostiene hasta lo que le da el agarre a esa velocidad y lo suelta al llegar.
        /// </summary>
        /// <param name="p">Jugador.</param>
        /// <param name="missing">Ángulo que le falta (rad, con signo).</param>
        /// <param name="scale">Parte de su giro que usa (parado gira más tranquilo).</param>
        /// <param name="dt">Duración del paso (s).</param>
        /// <param name="c">Parámetros de jugadores.</param>
        /// <returns>Lo que giró en este paso (rad).</returns>
        public static float Turn(MatchPlayer p, float missing, float scale, float dt, PlayerConfig c)
        {
            float most = MathF.Min(c.TurnRate / (1f + c.TurnSpeedPenalty * p.Speed), c.TurnGrip / MathF.Max(1f, p.Speed)) * p.TurnScale * scale;
            float wanted = MathUtil.Clamp(missing * c.TurnResponse * p.Agility, -most, most);
            p.TurnVelocity = MathUtil.MoveTowards(p.TurnVelocity, wanted, c.TurnAcceleration * p.Agility * dt);
            float turned = p.TurnVelocity * dt;
            p.Heading += turned;
            return turned;
        }

        private static void UpdateStamina(MatchPlayer p, float dt, PlayerConfig c)
        {
            float relative = p.Speed / p.TopSpeed;
            float sprintLoad = MathUtil.Clamp01((relative - c.JogFraction) / (1f - c.JogFraction));
            float drain = (c.StaminaDrainJog * relative + c.StaminaDrainSprint * sprintLoad) * p.StaminaDrainScale;
            float recovery = relative < 0.3f ? c.StaminaRecovery : 0f;
            p.Stamina = MathUtil.Clamp01(p.Stamina - (drain - recovery) * dt);
        }
    }
}
