using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    /// <summary>
    /// Recepción del jugador que maneja la persona. El joystick solo decía hacia dónde correr, y un paso para el costado alcanzaba para que el
    /// pase le pasara a un metro: ahora el joystick elige dónde recibirlo y el jugador ajusta la carrera para llegar.
    /// </summary>
    public sealed partial class MatchEngine
    {
        private long _receivePlanTick = -1;
        private MatchPlayer _receiverRunningOn;
        private Vec2 _receivePoint;
        private long _runOnDeadline = -1;
        private long _receiveBy = -1; // paso hasta el que puede esperar este pase para recibirlo más adelante (−1 = todavía sin calcular)

        /// <summary>
        /// Dónde recibe un pase con el joystick movido: de los puntos del camino del balón a los que llega a tiempo, el que más avanza hacia donde
        /// apunta. Hacia el pasador lo sale a buscar; hacia adelante lo recibe corriendo; al costado, en el primer punto.
        /// </summary>
        /// <param name="p">Quien recibe.</param>
        /// <param name="stick">Joystick.</param>
        /// <param name="point">Punto de encuentro.</param>
        /// <returns>Falso si está en fuera de juego: ahí manda el joystick, para poder desentenderse de la jugada.</returns>
        private bool ReceptionPoint(MatchPlayer p, Vec2 stick, out Vec2 point)
        {
            ReceptionConfig c = Config.Reception;
            point = p.Pos;
            if (_offsideActive && _offsideTeam == p.Team && _offsideFlag[p.Index])
            {
                return false;
            }

            BallPath path = PredictBall();
            Vec2 towards = stick.Normalized;
            float run = p.TopSpeed * Config.Tuning.InterceptPlayerSpeed, step = Config.Ai.InterceptStep, first = -1f, best = 0f;
            float latest = _receiveBy < 0 ? float.MaxValue : (_receiveBy - TickCount) * _dt;
            for (float t = step; t <= Config.Ai.InterceptHorizon && (first < 0f || t <= latest); t += step)
            {
                Vec2 at = path.At(t);
                if (first < 0f)
                {
                    point = at; // si no llega a ninguno, corre a donde va a parar
                }

                if (t < path.PlayableFrom || Vec2.Distance(p.Pos, at) > run * t)
                {
                    continue;
                }

                if (first >= 0f && (path.SpeedAt(t) < c.RunOnMinBallSpeed || Vec2.Distance(at, Pitch.Clamp(at, 0f)) > MathUtil.Epsilon || RivalArrives(p.Team, at, t + c.RivalMargin)))
                {
                    break; // esperarla más la deja muerta, afuera o en los pies de un rival
                }

                float gain = Vec2.Dot(at - p.Pos, towards) - (first < 0f ? 0f : c.RunOnCost * (t - first));
                if (first < 0f || gain > best)
                {
                    best = gain;
                    point = at;
                    if (first < 0f)
                    {
                        first = t;
                        if (_receiveBy < 0)
                        {
                            _receiveBy = TickCount + (long)((t + c.RunOnSeconds) / _dt); // el plazo corre desde el pase: si no, seguiría escapándose de la pelota
                            latest = t + c.RunOnSeconds;
                        }
                    }
                }
            }

            point = Pitch.Clamp(point, Config.Tuning.TargetMargin);
            return true;
        }

        private void PlanRunOn(MatchPlayer p, in MatchInput input, Vec2 point)
        {
            Vec2 ball = Ball.Pos.Horizontal, travel = Ball.Vel.Horizontal, way = point - ball;
            if (input.Sprint && travel.Length >= Config.Reception.RunOnMinBallSpeed && Ball.Pos.Z < 0.35f
                && Vec2.Dot(input.Move.Normalized, travel.Normalized) > 0.55f
                && Vec2.Dot(way, travel.Normalized) > 0.85f)
            {
                _receiverRunningOn = p;
                _receivePlanTick = TickCount;
                _receivePoint = point;
            }
        }

        private bool LetsItRun(MatchPlayer p, Vec2 ball)
        {
            if (_receivePlanTick != TickCount || _receiverRunningOn != p || !_passActive || _passTarget != p
                || Vec2.Dot(_receivePoint - ball, Ball.Vel.Horizontal.Normalized) <= 0.62f || RivalArrives(p.Team, ball, 0.22f))
                return false;

            if (_runOnDeadline < 0) _runOnDeadline = TickCount + (long)(0.13f / _dt);
            return TickCount < _runOnDeadline;
        }

        private bool CanDirectTouch(MatchPlayer p) => !p.IsKeeper && Handles(p) && _passActive && _passTeam == p.Team;

        private float DirectedTouchError(MatchPlayer p, bool pressed)
        {
            MatchInput input = Teams[p.Team].Input;
            if (input.Move.Length <= Config.Tuning.HumanMoveDeadZone)
                return input.Sprint ? 1f : 0.78f; // sin dirección se amortigua cerca del pie

            Vec2 direction = input.Move.Normalized, body = Vec2.FromAngle(p.Heading);
            float open = MathUtil.Clamp01(0.5f + 0.5f * Vec2.Dot(body, direction));
            float space = pressed ? MathUtil.Clamp01(NearestOpponentDistance(p.Pos + direction * 1.25f, p.Team) / 2f) : 1f;
            float error = MathUtil.Lerp(1.28f, 0.53f, open * (0.38f + 0.62f * space));
            return input.Sprint ? 1.14f * error : error;
        }

        private Vec2 DirectFirstTouch(MatchPlayer p, bool directed)
        {
            float lead = Config.Player.CarryDistance;
            Vec2 exit = Vec2.FromAngle(p.Heading);
            if (directed)
            {
                MatchInput input = Teams[p.Team].Input;
                if (input.Move.Length > Config.Tuning.HumanMoveDeadZone)
                {
                    float turn = MathUtil.AngleDiff(input.Move.Angle, p.Heading);
                    float limit = MathUtil.Lerp(0.65f, 1.35f, p.Skill(AttributeId.FirstTouch));
                    p.Heading += MathUtil.Clamp(turn, -limit, limit);
                    p.TurnVelocity = 0f;
                    exit = (Vec2.FromAngle(p.Heading) * 0.52f + input.Move.Normalized * 0.48f).Normalized;
                    float room = NearestOpponentDistance(p.Pos + exit * lead, p.Team);
                    lead *= MathUtil.Lerp(0.67f, input.Sprint ? 1.62f : 1.19f, MathUtil.Clamp01(room / 2.5f));
                }
                else
                {
                    lead *= 0.68f;
                }
                _firstTouchExit = exit * lead;
                _firstTouchUntil = TickCount + (long)(0.24f / _dt);
                _firstTouchPlayer = p;
            }
            return p.Pos + exit * lead;
        }

        private MatchPlayer _firstTouchPlayer;
        private long _firstTouchUntil;
        private Vec2 _firstTouchExit;

        private bool RivalArrives(int team, Vec2 at, float seconds)
        {
            MatchPlayer[] rivals = Teams[1 - team].Players;
            for (int i = 0; i < rivals.Length; i++)
            {
                if (!rivals[i].SentOff && Vec2.Distance(rivals[i].Pos, at) <= rivals[i].TopSpeed * Config.Tuning.InterceptPlayerSpeed * seconds)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Una pelota suelta que pasa a un paso y hacia donde va: ajusta la carrera para agarrarla. No sirve para cortar pases ni remates del rival.</summary>
        private bool LooseBallNear(MatchPlayer p, Vec2 stick, out Vec2 point)
        {
            ReceptionConfig c = Config.Reception;
            point = p.Pos;
            if (!FreeFor(p) || Vec2.Distance(p.Pos, Ball.Pos.Horizontal) > c.LooseBallRange || InterceptTime(p, out point) > c.LooseSeconds)
            {
                return false;
            }

            Vec2 way = point - p.Pos;
            return way.Length <= c.LooseRange && Vec2.Dot(way, stick.Normalized) >= c.LooseAwayCos * way.Length;
        }

        /// <summary>El balón no va a un rival ni al arco: es un pase propio o quedó suelto.</summary>
        private bool FreeFor(MatchPlayer p) => !_shotLive && !(_passActive && _passTeam != p.Team);

        /// <summary>
        /// La persona estira la pierna para una pelota que ya no se le acerca más: la controla un poco más lejos que la IA. Si todavía viene, la espera.
        /// </summary>
        private bool StretchesForIt(MatchPlayer p, float distance) => distance <= Config.Reception.Reach && Teams[p.Team].IsHuman && Teams[p.Team].Controlled == p
            && !p.IsKeeper && FreeFor(p) && !Approaching(p) && !RivalCloser(p, distance);
    }

    /// <summary>Cómo recibe el jugador que maneja la persona.</summary>
    [Serializable]
    public sealed class ReceptionConfig
    {
        /// <summary>Fracción de la velocidad punta con la que va al encuentro del pase con el joystick movido (corriendo, toda).</summary>
        public float StickSpeed = 0.9f;
        /// <summary>Segundos de más que puede esperar el pase para recibirlo más adelante, corriendo hacia donde apunta el joystick.</summary>
        public float RunOnSeconds = 0.6f;
        /// <summary>Metros que tiene que ganar hacia donde apunta el joystick por cada segundo que lo recibe más tarde.</summary>
        public float RunOnCost = 2f;
        /// <summary>No espera el pase hasta que quede más lento que esto (m/s).</summary>
        public float RunOnMinBallSpeed = 3f;
        /// <summary>Ventaja (s) que le tiene que sacar al rival más cercano para esperar el pase más adelante.</summary>
        public float RivalMargin = 0.3f;
        /// <summary>Pelota suelta: solo ajusta la carrera si está a menos de esto (m)…</summary>
        public float LooseBallRange = 5f;
        /// <summary>…la alcanza antes de estos segundos…</summary>
        public float LooseSeconds = 0.6f;
        /// <summary>…desviándose menos de estos metros…</summary>
        public float LooseRange = 2.5f;
        /// <summary>…y sin que el joystick apunte para el lado contrario (coseno del ángulo; −1 = aunque apunte al revés).</summary>
        public float LooseAwayCos = -0.2f;
        /// <summary>Hasta dónde estira la pierna para controlarla (m); la IA usa <see cref="PlayerConfig.ControlRadius"/>.</summary>
        public float Reach = 1.25f;
        /// <summary>Cuánto más rápido puede venir el pase de un compañero y controlarlo igual (1 = como cualquier balón).</summary>
        public float PassSpeed = 1.3f;
        /// <summary>Solo, sin rivales cerca: parte de los malos controles que quedan.</summary>
        public float FreeTouchError = 0.35f;
    }
}
