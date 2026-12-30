using System;
using Football.Core.Common;

namespace Football.Core.MatchCore
{
    /// <summary>Cómo se mueve el árbitro por la cancha (D-367). Solo se ve: no cambia el juego.</summary>
    [Serializable]
    public sealed class RefereeRunConfig
    {
        /// <summary>Metros por detrás de la pelota, según hacia dónde se ataca.</summary>
        public float Trail = 7f;
        /// <summary>Su diagonal: cuánto se abre (m) al llegar a cada área, del lado contrario al asistente de esa mitad.</summary>
        public float Diagonal = 11f;
        /// <summary>Qué parte del ancho de la pelota acompaña (0 = no sale de la diagonal).</summary>
        public float FollowWidth = 0.5f;
        /// <summary>No entra más allá de estos metros antes de la línea de fondo.</summary>
        public float FromGoalLine = 17f;
        /// <summary>Margen con las bandas (m).</summary>
        public float FromTouchline = 6f;
        /// <summary>Nunca se para más cerca que esto de la pelota (m).</summary>
        public float NearBall = 8f;
        /// <summary>Si la jugada se le viene a menos de esta parte de esa distancia, se corre enseguida.</summary>
        public float BallRoom = 0.85f;
        /// <summary>Ni más lejos que esto, si puede (m).</summary>
        public float FarBall = 18f;
        /// <summary>Distancia (m) que mantiene con los jugadores.</summary>
        public float Clearance = 3.5f;
        /// <summary>Corriendo, le deja el paso al que se le acerca a menos de esto (m).</summary>
        public float GiveWay = 3.4f;
        /// <summary>Con cuántos segundos de anticipación ve venir a los jugadores.</summary>
        public float LookAhead = 0.45f;
        /// <summary>Segundos que tarda en dar vuelta su recorrido cuando cambia el equipo que ataca.</summary>
        public float TurnSeconds = 3f;
        /// <summary>Parado, no se mueve hasta que su lugar se aleja estos metros: si no, corregiría a cada toque.</summary>
        public float StartFrom = 6f;
        /// <summary>Se detiene a esta distancia (m) de su lugar.</summary>
        public float StopAt = 2.2f;
        /// <summary>Velocidad al acomodarse caminando (m/s).</summary>
        public float Walk = 1.7f;
        /// <summary>Velocidad máxima corriendo (m/s).</summary>
        public float Sprint = 7f;
        /// <summary>Metros por recorrer a partir de los que ya corre a fondo.</summary>
        public float SprintFrom = 14f;
        /// <summary>Qué tan rápido cambia de velocidad (1/s).</summary>
        public float Pickup = 3.5f;
        /// <summary>Qué tan rápido cambia de rumbo (1/s).</summary>
        public float Steer = 4f;
        /// <summary>Córner: metros de la línea de fondo y del medio donde lo mira, afuera del montón.</summary>
        public float CornerDepth = 19f, CornerAside = 9f;
        /// <summary>Saque de arco: metros desde el medio, del lado del que saca, donde espera la caída.</summary>
        public float GoalKickAhead = 6f;
        /// <summary>Lateral: metros hacia adentro de la cancha.</summary>
        public float ThrowInside = 13f;
        /// <summary>Tiro libre: metros al costado de la pelota.</summary>
        public float FreeKickAside = 9f;
        /// <summary>Tiro libre: si el arco está más cerca que esto (m) se pone a la altura de la barrera.</summary>
        public float FreeKickWallRange = 32f;
        /// <summary>Distancia (m) de la barrera.</summary>
        public float WallDepth = 8f;
        /// <summary>Tiro libre con mira: cuánto se abre (m) para no tapar la cámara.</summary>
        public float SceneAside = 10.5f;
        /// <summary>Penal: metros de la línea de fondo.</summary>
        public float PenaltyDepth = 5.5f;
        /// <summary>Saque del medio: metros por detrás y al costado de la pelota.</summary>
        public float KickOffBehind = 5f, KickOffAside = 8f;
    }

    /// <summary>
    /// El recorrido del árbitro: corre en diagonal de un área a la otra, por detrás y al costado de la jugada, y en cada pelota parada va a su lugar.
    /// Se queda quieto mientras el lugar le sirva y mantiene distancia con los jugadores. Antes seguía un punto entre la pelota y el centro de la
    /// cancha, que saltaba de lado cada vez que la pelota cruzaba el medio o se le acercaba alguien (D-367).
    /// </summary>
    public sealed class RefereeRunner
    {
        private readonly RefereeRunConfig _c;
        private readonly float _halfL, _halfW;
        private Vec2 _velocity;
        private float _play;   // hacia dónde se ataca, suavizado (−1 a 1)
        private bool _moving, _placed;

        /// <summary>Crea el recorrido.</summary>
        /// <param name="config">Distancias y velocidades.</param>
        /// <param name="halfLength">Mitad del largo de la cancha (m).</param>
        /// <param name="halfWidth">Mitad del ancho (m).</param>
        public RefereeRunner(RefereeRunConfig config, float halfLength, float halfWidth)
        {
            _c = config;
            _halfL = halfLength;
            _halfW = halfWidth;
        }

        /// <summary>Dónde está.</summary>
        public Vec2 Position { get; private set; }

        /// <summary>A qué velocidad se mueve (m/s).</summary>
        public float Speed { get; private set; }

        /// <summary>Hacia dónde se mueve (rad); vale mientras <see cref="Speed"/> no es 0.</summary>
        public float Course { get; private set; }

        /// <summary>Lado (Y) desde el que mira los penales y los tiros libres con mira.</summary>
        public float SceneSide { get; set; } = 1f;

        /// <summary>Lo pone en un punto (salió de una escena): sigue desde ahí.</summary>
        /// <param name="at">Punto de la cancha.</param>
        public void PlaceAt(Vec2 at)
        {
            Position = at;
            _velocity = Vec2.Zero;
            Speed = 0f;
            _moving = false;
            _placed = true;
        }

        /// <summary>Corte de escena: en el próximo paso aparece donde le toca.</summary>
        public void Cut() => _placed = false;

        /// <summary>Un paso del recorrido.</summary>
        /// <param name="s">Cuadro del partido.</param>
        /// <param name="ball">Pelota.</param>
        /// <param name="dt">Segundos.</param>
        public void Step(MatchSnapshot s, Vec2 ball, float dt)
        {
            float turn = dt / MathF.Max(_c.TurnSeconds * 0.5f, dt);
            _play = !_placed || s.Phase != MatchPhase.Playing ? s.PlayDirection : MathUtil.Clamp(_play + MathUtil.Clamp(s.PlayDirection - _play, -turn, turn), -1f, 1f);
            Vec2 spot = Spot(s, ball);
            if (!_placed)
            {
                PlaceAt(KeepClear(spot, s));
                return;
            }

            float left = Vec2.Distance(spot, Position), crowd = Crowd(Position, s, _c.GiveWay, _c.LookAhead, out Vec2 room);
            _moving = left > (_moving ? _c.StopAt : _c.StartFrom);
            float pace = _moving ? MathUtil.Lerp(_c.Walk, _c.Sprint, MathUtil.Clamp01((left - _c.StopAt) / (_c.SprintFrom - _c.StopAt))) : 0f;
            Vec2 wanted = left > 0.01f ? (spot - Position) * (pace / left) : Vec2.Zero;
            if (crowd > 0f)
            {
                wanted += room * (MathUtil.Lerp(_c.Walk, _c.Sprint, crowd) * MathF.Min(1f, 2f * crowd)); // le viene alguien encima: le deja el paso
            }

            Vec2 clear = Position - ball;
            float close = 1f - clear.Length / (_c.NearBall * _c.BallRoom);
            if (close > 0f && s.Phase == MatchPhase.Playing)
            {
                wanted += clear.Normalized * (_c.Sprint * close); // la jugada se le vino encima: se corre
            }

            _velocity += (wanted - _velocity) * (1f - MathF.Exp(-(wanted.Length > _velocity.Length ? _c.Steer : _c.Pickup) * dt));
            Vec2 next = Position + _velocity * dt;
            Position = new Vec2(MathUtil.Clamp(next.X, -_halfL, _halfL), MathUtil.Clamp(next.Y, -_halfW, _halfW));
            Speed = _velocity.Length;
            if (Speed > 0.05f)
            {
                Course = _velocity.Angle;
            }
        }

        /// <summary>El lugar que le toca en este momento, sin contar a los jugadores.</summary>
        /// <param name="s">Cuadro del partido.</param>
        /// <param name="ball">Pelota.</param>
        public Vec2 Spot(MatchSnapshot s, Vec2 ball)
        {
            float play = s.Phase == MatchPhase.Playing ? _play : s.PlayDirection;
            float end = ball.X < 0f ? -1f : 1f;
            if (s.PenaltyScene)
            {
                return new Vec2(end * (_halfL - _c.PenaltyDepth), _c.SceneAside * SceneSide); // ve la línea y no tapa la cámara
            }

            if (s.Phase == MatchPhase.GoalPause || s.Phase == MatchPhase.Finished)
            {
                return new Vec2(-_c.KickOffBehind, _c.KickOffAside); // señaló el medio y vuelve caminando
            }

            if (s.Phase != MatchPhase.SetPiece)
            {
                return InPlay(ball, play);
            }

            switch (s.Restart)
            {
                case RestartKind.KickOff:
                    return new Vec2(-play * _c.KickOffBehind, Side(-play) * _c.KickOffAside);
                case RestartKind.Corner:
                    return new Vec2(end * (_halfL - _c.CornerDepth), Side(end) * _c.CornerAside);
                case RestartKind.GoalKick:
                    return new Vec2(end * _c.GoalKickAhead, Side(end) * _c.Diagonal);
                case RestartKind.ThrowIn:
                    return Inside(new Vec2(ball.X - play * _c.Trail * 0.5f, ball.Y - MathF.Sign(ball.Y) * _c.ThrowInside));
                case RestartKind.Penalty:
                    return new Vec2(end * (_halfL - _c.PenaltyDepth), _c.SceneAside * Side(end));
                default:
                    var goal = new Vec2(play * _halfL, 0f);
                    Vec2 line = (goal - ball).Normalized;
                    if (s.FreeKickScene)
                    {
                        return ball + line * _c.WallDepth + new Vec2(-line.Y, line.X) * (_c.SceneAside * SceneSide * end); // abierto, afuera de la línea de la cámara
                    }

                    bool wall = Vec2.Distance(goal, ball) < _c.FreeKickWallRange;
                    float aside = ball.Y * Side(end) > _halfW - _c.FreeKickAside - _c.FromTouchline ? -Side(end) : Side(end);
                    return Inside(ball + (wall ? line * _c.WallDepth : new Vec2(-play * _c.Trail * 0.5f, 0f)) + new Vec2(0f, aside * _c.FreeKickAside));
            }
        }

        /// <summary>De qué lado va en cada mitad: el contrario al de su asistente, así entre los dos miran la jugada de ambos lados.</summary>
        private static float Side(float end) => end < 0f ? 1f : -1f;

        private Vec2 InPlay(Vec2 ball, float play)
        {
            float limit = _halfL - _c.FromGoalLine;
            float x = MathUtil.Clamp(ball.X - play * _c.Trail, -limit, limit);
            float diagonal = -_c.Diagonal * x / limit;
            Vec2 spot = Inside(new Vec2(x, diagonal + (ball.Y - diagonal) * _c.FollowWidth));
            Vec2 gap = spot - ball;
            float distance = gap.Length;
            if (distance < _c.NearBall)
            {
                // Tiene la jugada encima: se abre hacia el lado con más lugar en vez de correrse por delante de la pelota.
                float side = MathF.Abs(gap.Y) > 1f ? MathF.Sign(gap.Y) : ball.Y > 0f ? -1f : 1f;
                float open = MathF.Sqrt(MathF.Max(0f, _c.NearBall * _c.NearBall - gap.X * gap.X));
                spot.Y = ball.Y + side * open;
                return Inside(spot);
            }

            return distance > _c.FarBall ? Inside(ball + gap * (_c.FarBall / distance)) : spot;
        }

        private Vec2 Inside(Vec2 p) => new Vec2(MathUtil.Clamp(p.X, -_halfL, _halfL), MathUtil.Clamp(p.Y, -_halfW + _c.FromTouchline, _halfW - _c.FromTouchline));

        /// <summary>Cuánto lo aprietan los jugadores (0 = nadie cerca, 1 = encima) y hacia dónde tiene lugar.</summary>
        private float Crowd(Vec2 at, MatchSnapshot s, float radius, float ahead, out Vec2 away)
        {
            float worst = 0f;
            away = Vec2.Zero;
            for (int i = 0; i < s.Count; i++)
            {
                if (s.SentOff[i])
                {
                    continue;
                }

                var gap = new Vec2(at.X - s.PlayerX[i], at.Y - s.PlayerY[i]);
                float d = gap.Length;
                if (ahead > 0f && d < radius + s.PlayerSpeed[i] * ahead)
                {
                    Vec2 coming = gap - Vec2.FromAngle(s.PlayerCourse[i]) * (s.PlayerSpeed[i] * ahead); // dónde va a estar en un rato
                    float soon = coming.Length;
                    if (soon < d)
                    {
                        gap = coming;
                        d = soon;
                    }
                }

                if (d < radius)
                {
                    float press = 1f - d / radius;
                    worst = MathF.Max(worst, press);
                    away += (d > 0.05f ? gap / d : new Vec2(0f, 1f)) * press;
                }
            }

            away = away.Normalized;
            return worst;
        }

        private Vec2 KeepClear(Vec2 spot, MatchSnapshot s)
        {
            for (int pass = 0; pass < 6 && Crowd(spot, s, _c.Clearance, 0f, out Vec2 away) > 0f; pass++)
            {
                spot += away * (_c.Clearance * 0.5f);
            }

            return Inside(spot);
        }
    }
}
