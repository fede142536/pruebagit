using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    /// <summary>
    /// Juego de primera de la persona: con la orden ya pedida, el jugador va a buscar el balón y lo patea, lo volea o lo cabecea en el
    /// mismo contacto, sin controlarlo antes. También el gesto en el aire (cabezazo o volea), que espera el punto justo de encuentro.
    /// </summary>
    public sealed partial class MatchEngine
    {
        private MatchPlayer _striker;  // ya ganó la pelota en el aire: falta que llegue al punto de contacto
        private bool _strikerHeads;    // la juega de cabeza (si no, de volea)
        private const float HeaderWindow = 0.50f;
        private readonly long[] _headerOrderTick = { -10000, -10000 };

        /// <summary>El centro cae pronto y al menos un compañero está en condiciones de disputarlo.</summary>
        public bool HeaderReady(int team)
        {
            if (!HeaderChance(team) || !HeadingTime(out Vec2 point, out float seconds) || seconds > HeaderWindow
                || !Pitch.InPenaltyArea(Teams[team].AttackDirection, point)) return false;

            foreach (MatchPlayer p in Teams[team].Players)
            {
                if (!p.IsKeeper && p != _lastKicker && CanPlay(p) &&
                    Vec2.Distance(p.Pos, point) <= HeaderReach(p) + p.TopSpeed * seconds * 0.6f) return true;
            }

            return false;
        }

        private bool _firstTime;       // el golpeo que se calcula ahora sale de primera

        /// <summary>
        /// Un centro (o un pase por alto al área) de tu equipo viene bajando y nadie lo tocó: TIRO lo cabecea al arco y PASE lo baja de
        /// cabeza a un compañero. Sirve para avisarlo en los botones.
        /// </summary>
        /// <param name="team">Equipo de la persona.</param>
        public bool HeaderChance(int team) =>
            Phase == MatchPhase.Playing && Owner == null && _crossLive && _lastKicker != null && _lastKicker.Team == team;

        /// <summary>Dónde va a caer a la altura de la cabeza el centro que vuela (para marcarlo en el césped); falso si no hay uno.</summary>
        /// <param name="point">Punto del campo.</param>
        public bool TryGetHeaderSpot(out Vec2 point)
        {
            point = Vec2.Zero;
            return Phase == MatchPhase.Playing && Owner == null && _crossLive && HeadingPoint(out point) && Vec2.Distance(point, Pitch.Clamp(point, 0f)) < MathUtil.Epsilon;
        }

        private static bool HoldsKick(TeamState team) => !team.HoldSpent && (team.Input.ShootHeld || team.Input.PassHeld);

        /// <summary>La persona pidió jugar el balón: ya soltó el botón o todavía lo tiene apretado.</summary>
        private static bool WantsKick(TeamState team) => HasKickInput(team.Input) || HoldsKick(team);

        /// <summary>Quiere rematar (TIRO soltado o todavía apretado).</summary>
        private static bool WantsShot(TeamState team) => team.Input.Shoot || (!team.HoldSpent && team.Input.ShootHeld);

        private bool CanPlay(MatchPlayer p) => !p.SentOff && p.KickTimer <= 0f && p.SlideTimer <= 0f && p.RecoverTimer <= 0f && !MustLetGo(p);

        /// <summary>La orden pedida antes de tiempo sigue valiendo: el balón todavía viene en camino.</summary>
        private bool OrderStillWaits(int team) =>
            ClearanceChance(team) || (Phase == MatchPhase.Playing && Owner == null && (_crossLive || _striker != null || IsPassComingTo(team)));

        /// <summary>
        /// El que va a recibir sale solo a buscar el balón: un centro, siempre (el joystick apunta el cabezazo); un pase, si la orden ya está
        /// pedida (el joystick apunta el golpeo), si la persona no toca el joystick o si lo mueve (el joystick elige dónde lo recibe, ver
        /// <see cref="ReceptionPoint"/>). Antes se quedaba clavado, o corría para otro lado, y el balón le pasaba por al lado.
        /// </summary>
        /// <param name="p">Jugador que maneja la persona.</param>
        /// <param name="team">Su equipo.</param>
        /// <param name="input">Controles.</param>
        /// <param name="point">Dónde se encuentra con el balón.</param>
        /// <param name="speed">Fracción de la velocidad punta.</param>
        private bool MeetsTheBall(MatchPlayer p, TeamState team, in MatchInput input, out Vec2 point, out float speed)
        {
            FirstTimeConfig c = Config.FirstTime;
            point = p.Pos;
            speed = 1f;
            if (Owner != null || p.IsKeeper || p.KickTimer > 0f || _shootout != null)
            {
                return false;
            }

            if (_striker == p)
            {
                point = Ball.Pos.Horizontal + Ball.Vel.Horizontal * c.StrikeLead;
                return true;
            }

            bool ordered = WantsKick(team), mine = _passActive && _passTeam == p.Team && _passTarget == p, stick = input.Move.Length > Config.Tuning.HumanMoveDeadZone;
            bool goes = _crossLive && _lastKicker != null && p != _lastKicker && (_lastKicker.Team == p.Team || ordered || !stick); // el que defiende lo elige: con el joystick marca a su hombre
            if (goes && HeadingTime(out Vec2 drop, out float seconds))
            {
                float away = Vec2.Distance(p.Pos, drop);
                if (away <= p.TopSpeed * seconds + Config.Aerial.Reach + c.CrossSlack)
                {
                    point = Pitch.Clamp(drop, Config.Tuning.TargetMargin);
                    return true;
                }
            }

            if (ordered && !_crossLive && GoesToClear(p, out point))
            {
                return true;
            }

            if (stick && !ordered)
            {
                speed = input.Sprint ? 1f : Config.Reception.StickSpeed;
                if (!mine) return LooseBallNear(p, input.Move, out point);
                if (!ReceptionPoint(p, input.Move, out point)) return false;
                PlanRunOn(p, input, point);
                return true;
            }

            if (ordered ? !IsPassComingTo(p.Team) : !mine)
            {
                return false;
            }

            InterceptTime(p, out point);
            point = Pitch.Clamp(point, Config.Tuning.TargetMargin);
            speed = ordered ? 1f : c.IdleMeetSpeed;
            return true;
        }

        /// <summary>
        /// Patea, volea o cabecea de primera lo que el jugador controlado tiene al alcance, si la persona ya lo pidió. Devuelve verdadero si lo
        /// jugó o si espera un instante a tenerlo justo en el pie.
        /// </summary>
        private bool TryFirstTime()
        {
            for (int t = 0; t < 2; t++)
            {
                TeamState team = Teams[t];
                MatchPlayer p = team.Controlled;
                if (!team.IsHuman || p == null || p.IsKeeper || p == _beatenKeeper || _shootout != null || !CanPlay(p) || !WantsKick(team))
                {
                    continue;
                }

                if (TryFirstTime(p, team))
                {
                    return true;
                }
            }

            return false;
        }

        private bool TryFirstTime(MatchPlayer p, TeamState team)
        {
            FirstTimeConfig c = Config.FirstTime;
            float height = Ball.Pos.Z, headFrom = Config.Aerial.MinHeight, footFrom = Config.Finishing.VolleyMinHeight;
            bool shot = WantsShot(team), head = height > headFrom;
            if (height > Config.Aerial.MaxHeight || (head && Ball.Vel.Z >= 0f))
            {
                return false;
            }

            if (!HasKickInput(team.Input) && height < (shot ? footFrom : headFrom))
            {
                return false; // el dedo sigue apretando: por el piso la recibe y patea recién al soltar
            }

            float goal = Vec2.Distance(Ball.Pos.Horizontal, Pitch.GoalCenter(team.AttackDirection));
            if (head && shot && goal > Config.Aerial.ShotRange)
            {
                return false; // de tan lejos no se cabecea al arco: la deja bajar y le pega de volea
            }

            float reach = head ? HeaderReach(p) : height >= footFrom ? Config.Finishing.VolleyReach : c.Reach;
            float distance = MathUtil.DistancePointSegment(p.Pos, _prevBallPos.Horizontal, Ball.Pos.Horizontal, out _);
            if (distance > reach || RivalCloser(p, distance))
            {
                return false;
            }

            if (distance > c.ContactDistance && Approaching(p))
            {
                return true; // le falta un paso: que nadie la controle por él
            }

            if (OnTouch(p, true))
            {
                return true; // estaba en fuera de juego
            }

            CountPossessionChange(p);
            if (head)
            {
                p.DiveHeight = height;
                HumanHeader(p, team, p.Team);
            }
            else if (shot && FullSided && height >= footFrom && goal <= c.VolleyRange)
            {
                KickVolley(p, team, Pitch.GoalCenter(team.AttackDirection));
            }
            else
            {
                _firstTime = true;
                HumanKick(p, team, team.Input);
                _firstTime = false;
                ConsumeKick(team);
            }

            if (p == _oneTwoRunner || p == _oneTwoPartner)
            {
                _oneTwoReturned = p == _oneTwoPartner && _passActive && _passTarget == _oneTwoRunner;
                ClearOneTwo(); // devuelta de primera (o jugada a otro lado): la pared terminó
            }

            return true;
        }

        /// <summary>Un rival que también llega lo tiene más cerca: la pelota dividida se resuelve como siempre.</summary>
        private bool RivalCloser(MatchPlayer p, float distance)
        {
            if (Ball.Pos.Z > Config.Player.ControlMaxHeight)
            {
                return false;
            }

            MatchPlayer[] rivals = Teams[1 - p.Team].Players;
            for (int i = 0; i < rivals.Length; i++)
            {
                MatchPlayer r = rivals[i];
                float radius = Config.Player.ControlRadius + (r.IsKeeper && !KeeperAway(r) ? Config.Tuning.KeeperHandReach : 0f);
                float away = Vec2.Distance(r.Pos, Ball.Pos.Horizontal);
                if (CanPlay(r) && away <= radius && away < distance)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>El balón y el jugador todavía se acercan (visto desde arriba).</summary>
        private bool Approaching(MatchPlayer p) => Vec2.Dot(Ball.Vel.Horizontal - p.Velocity, p.Pos - Ball.Pos.Horizontal) > 0f;

        // ------------------------------------------------------------------ gesto en el aire

        /// <summary>El jugador se queda con la pelota en el aire: la toca cuando la tiene más cerca, no a un metro y medio del cuerpo.</summary>
        private bool BeginStrike(MatchPlayer p, bool header)
        {
            _striker = p;
            _strikerHeads = header;
            if (header && !p.IsKeeper)
            {
                p.DiveHeight = MathF.Min(Ball.Pos.Z, Config.Aerial.ContactHeight);
                p.Action = PlayerAction.Header; // salta a buscarla: el golpe llega en el punto más alto
                p.ActionDisplayTimer = Config.Player.TouchDisplaySeconds;
            }

            return ContinueStrike();
        }

        private bool ContinueStrike()
        {
            MatchPlayer p = _striker;
            FirstTimeConfig c = Config.FirstTime;
            float distance = Vec2.Distance(p.Pos, Ball.Pos.Horizontal), height = Ball.Pos.Z;
            Vec2 meeting = Vec2.Zero;
            bool high = _strikerHeads && HeadingPoint(out meeting); // todavía está por encima de la cabeza
            if (!high)
            {
                meeting = Ball.Pos.Horizontal + Ball.Vel.Horizontal * c.StrikeLead;
            }

            if (!CanPlay(p) || Vec2.Distance(p.Pos, meeting) > c.StrikeLost)
            {
                _striker = null;
                return false;
            }

            float low = _strikerHeads ? Config.Aerial.MinHeight : Config.Finishing.VolleyMinHeight;
            bool falling = height + Ball.Vel.Z * _dt <= low;
            bool ripe = p.IsKeeper ? height <= Config.Aerial.MaxHeight : !high && distance <= c.ContactDistance;
            if (!ripe && !falling && (high || Approaching(p)))
            {
                Vec2 gap = meeting - p.Pos;
                float leap = MathF.Min(gap.Length, c.LeapSpeed * _dt);
                p.Pos += gap.Normalized * leap; // el salto lo lleva hasta la pelota
                p.Target = meeting;
                p.SpeedFactor = 1f;
                return true;
            }

            _striker = null;
            if (_strikerHeads)
            {
                if (!p.IsKeeper && (height < low || height > Config.Aerial.MaxHeight || distance > HeaderReach(p))) return false;
                PlayHeader(p);
            }
            else
            {
                PlayVolley(p);
            }

            return true;
        }
    }

    /// <summary>Juego de primera: cómo recibe y patea quien ya pidió la jugada antes de tener el balón.</summary>
    [Serializable]
    public sealed class FirstTimeConfig
    {
        /// <summary>Hasta dónde estira la pierna para jugarla de primera (m); controlarla pide <see cref="PlayerConfig.ControlRadius"/>.</summary>
        public float Reach = 1.25f;
        /// <summary>Distancia (m) a la que el balón ya está en el pie o en la frente: no espera más.</summary>
        public float ContactDistance = 0.55f;
        /// <summary>Error extra de patear de primera sin técnica (0,3 = 30 % más con Primer toque 1; nada con 100).</summary>
        public float TechniqueError = 0.3f;
        /// <summary>De primera el cuerpo ya se perfiló: parte del error por patear de espaldas (<see cref="AiConfig.KickTurnError"/>) que queda.</summary>
        public float TurnShare = 0.35f;
        /// <summary>Distancia (m) al arco desde la que TIRO agarra de volea un balón que viene por el aire.</summary>
        public float VolleyRange = 30f;
        /// <summary>Un pase que viene y la persona no toca el joystick: a qué fracción de la velocidad punta sale a buscarlo.</summary>
        public float IdleMeetSpeed = 0.8f;
        /// <summary>Centro: metros de más que se le perdonan al que corre a la caída (si está más lejos, lo maneja el joystick).</summary>
        public float CrossSlack = 2f;
        /// <summary>Segundos por delante del balón a los que apunta el que ya está por jugarlo en el aire.</summary>
        public float StrikeLead = 0.05f;
        /// <summary>Si la pelota se le va más lejos que esto (m), el que la había ganado en el aire la pierde.</summary>
        public float StrikeLost = 2.2f;
        /// <summary>Velocidad (m/s) con la que salta hacia el punto donde se encuentra con la pelota.</summary>
        public float LeapSpeed = 5f;
        /// <summary>Segundos entre recibir y poder patear del jugador que maneja la persona (la IA usa <see cref="PlayerConfig.ControlDelay"/>).</summary>
        public float ControlDelay = 0.03f;
        /// <summary>Centro de la persona: qué parte del camino entre el punto de siempre y el compañero mejor ubicado elige la asistencia.</summary>
        public float CrossAssist = 0.8f;
        /// <summary>Centro de la persona: distancia (m) al arco hasta la que un compañero cuenta como rematador.</summary>
        public float CrossMateRange = 20f;
        /// <summary>Rebote en el área propia: con DESPEJAR o PASE pedidos, distancia (m) hasta la que el que maneja la persona va solo a la pelota.</summary>
        public float LooseBallRange = 8f;
        /// <summary>Despeje apuntado con el joystick: lo mínimo hacia adelante (−1 = hacia su arco, 0 = al costado). Más atrás sale el despeje de siempre.</summary>
        public float ClearAimForward = -0.15f;
    }
}
