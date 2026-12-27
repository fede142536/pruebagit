using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    /// <summary>Cinemática de los jugadores: aceleración limitada, giro con inercia y resistencia. Sin allocations.</summary>
    public static class PlayerMotion
    {
        private const float ShuffleAcceleration = 25f, StandingSpeed = 1f;

        /// <summary>
        /// Avanza un jugador un paso hacia su objetivo. Corriendo va hacia donde mira y dobla con el cuerpo. En un tramo corto, o si no tiene apuro, va con pasos de costado o hacia
        /// atrás sin sacarle los ojos a <paramref name="watch"/>: darse vuelta para retroceder dos metros, y otra vez para volver a mirar, lo dejaba girando sobre sí mismo.
        /// </summary>
        /// <param name="p">Jugador.</param>
        /// <param name="dt">Duración del paso (s).</param>
        /// <param name="c">Parámetros de jugadores.</param>
        /// <param name="fatigueScale">Multiplicador del cansancio.</param>
        /// <param name="pace">Parte de su velocidad punta que puede usar (con la pelota se corre un poco menos).</param>
        /// <param name="startRadius">El que ya llegó no vuelve a arrancar hasta que su objetivo se aleja más que esto (m); 0 = sigue a su objetivo sin tolerancia.</param>
        /// <param name="watch">Lo que mira mientras se acomoda (la pelota); null = siempre corre de frente.</param>
        public static void Step(MatchPlayer p, float dt, PlayerConfig c, float fatigueScale = 1f, float startRadius = 0f, float pace = 1f, Vec2? watch = null)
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
            bool steps = p.Shuffling || (watch.HasValue && distance < (desiredSpeed <= c.StepSpeed ? c.StepFar : c.StepNear) * (p.Stepping ? c.StepHold : 1f));
            if (watch.HasValue && !steps && !p.Settled && MathF.Abs(p.Wound) > (p.Stepping ? c.UnwindFrom : c.WoundMost))
            {
                // Viene de girar mucho: si para salir tiene que seguir girando para el mismo lado, sale con pasos y no completa la vuelta.
                float more = MathUtil.AngleDiff(toTarget.Angle, p.Heading);
                steps = more * p.Wound > 0f && MathF.Abs(more) > c.WoundTurn;
            }

            if (p.Settled)
            {
                desiredSpeed = 0f;
            }
            else if (distance < c.ArriveRadius)
            {
                desiredSpeed *= MathUtil.Clamp(distance / c.ArriveRadius, 0.25f, 1f);
            }

            p.Course = p.Speed > 0f ? p.Course : p.Heading;
            float aside = MathUtil.AngleDiff(p.Course, p.Heading); // cuánto se aparta su camino de hacia donde mira
            p.Stepping = steps && !p.Settled;
            if (p.Stepping || (watch.HasValue && (MathF.Abs(aside) > c.StepAlign || (p.Speed < StandingSpeed && desiredSpeed > 0f))))
            {
                Sidestep(p, toTarget, distance, desiredSpeed, topSpeed, acceleration, p.Stepping && watch.HasValue ? (watch.Value - p.Pos) : toTarget, dt, c);
                UpdateStamina(p, dt * fatigueScale, c);
                return;
            }

            if (desiredSpeed > MathUtil.Epsilon)
            {
                float targetHeading = toTarget.Angle;
                float turned = Turn(p, Missing(p, targetHeading, c), p.Speed < 1f ? c.IdleTurnScale : 1f, dt, c);
                if (p.Speed < 1f)
                {
                    p.IdleTurnDegrees += MathF.Abs(turned) * (180f / MathF.PI);
                }

                float remaining = MathUtil.AngleDiff(targetHeading, p.Heading);
                desiredSpeed *= MathF.Max(c.MisalignedSpeedFactor, MathF.Cos(remaining));
            }

            if (desiredSpeed > p.Speed)
            {
                p.Speed = MathF.Min(desiredSpeed, p.Speed + acceleration * dt);
            }
            else
            {
                p.Speed = MathF.Max(desiredSpeed, p.Speed - c.Deceleration * dt);
            }

            // Lo que quedaba de los pasos de costado se endereza enseguida: el que corre va hacia donde mira.
            aside = watch.HasValue ? MathUtil.MoveTowards(MathUtil.AngleDiff(p.Course, p.Heading), 0f, c.StepAlignRate * dt) : 0f;
            p.Sideways = aside != 0f;
            p.Course = p.Heading + aside;
            p.Pos += Vec2.FromAngle(p.Course) * (p.Speed * dt);
            UpdateStamina(p, dt * fatigueScale, c);
        }

        /// <summary>Un paso en cualquier dirección, con el cuerpo mirando a otro lado: de frente se va rápido, de costado menos y de espaldas menos todavía.</summary>
        private static void Sidestep(MatchPlayer p, Vec2 toTarget, float distance, float desiredSpeed, float topSpeed, float acceleration, Vec2 look, float dt, PlayerConfig c)
        {
            Vec2 way = distance > MathUtil.Epsilon ? toTarget / distance : Vec2.Zero;
            float ahead = Vec2.Dot(way, Vec2.FromAngle(p.Heading));
            float most = p.Shuffling ? desiredSpeed : ahead >= 0f ? MathUtil.Lerp(c.SideSpeed, topSpeed, ahead) : MathUtil.Lerp(c.SideSpeed, c.BackSpeed, -ahead);
            Vec2 wanted = way * MathF.Min(desiredSpeed, most), change = wanted - Vec2.FromAngle(p.Course) * p.Speed;
            float push = (desiredSpeed < p.Speed ? c.Deceleration : acceleration) * dt, size = change.Length;
            Vec2 velocity = size <= push ? wanted : wanted - change * (1f - push / size);
            p.Speed = velocity.Length;
            p.Course = p.Speed > MathUtil.Epsilon ? velocity.Angle : p.Heading;
            p.Sideways = true;
            p.Pos += velocity * dt;

            // El cuerpo acompaña a lo que mira, sin girar por cada movimiento; el que arranca a correr se da vuelta del todo mientras ya va saliendo.
            float missing = look.LengthSquared < c.StepLookNear * c.StepLookNear ? 0f : Missing(p, look.Angle, c);
            float slack = p.Stepping ? c.StepLookSlack : 0f;
            missing = MathF.Abs(missing) <= slack ? 0f : missing - MathF.Sign(missing) * slack;
            Turn(p, missing, p.Stepping ? c.StepTurnScale : 1f, dt, c);
        }

        /// <summary>
        /// Lo que le falta girar (rad, con signo). Cuando es casi media vuelta los dos lados son iguales de largos: elige el que deshace lo que viene girando, así dos medias vueltas
        /// seguidas son ir y volver y no una vuelta entera.
        /// </summary>
        private static float Missing(MatchPlayer p, float wanted, PlayerConfig c)
        {
            float missing = MathUtil.AngleDiff(wanted, p.Heading);
            if (MathF.Abs(missing) < c.UnwindAngle)
            {
                p.TurnSide = 0;
                return missing;
            }

            if (p.TurnSide == 0)
            {
                p.TurnSide = MathF.Abs(p.Wound) > c.UnwindFrom ? -MathF.Sign(p.Wound) : MathF.Sign(missing);
            }

            return missing * p.TurnSide >= 0f ? missing : missing + p.TurnSide * 2f * MathF.PI;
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
            p.Wound = p.Wound * MathF.Max(0f, 1f - dt / c.UnwindSeconds) + turned;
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
