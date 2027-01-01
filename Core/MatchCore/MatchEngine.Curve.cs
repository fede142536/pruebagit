using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    /// <summary>Comba con el interior o el exterior del pie (D-311; ver <see cref="CurveConfig"/>): cuánto dobla, cuánto cuesta y cuándo la usa la IA.</summary>
    public sealed partial class MatchEngine
    {
        private bool _shotCurved; // la última patada salió con comba buscada
        private int _kickCurve; // comba del próximo golpe: 1 hacia la izquierda del que patea, −1 hacia la derecha, 0 ninguna

        /// <summary>Pie hábil: 1 el derecho, −1 el izquierdo.</summary>
        /// <param name="p">Jugador.</param>
        public int FootOf(MatchPlayer p) => p.FootHash < Config.Moves.LeftFootedShare ? -1 : 1;

        /// <summary>Para doblarla hacia ese lado le pega con el interior del pie (si no, con el exterior).</summary>
        /// <param name="p">Pateador.</param>
        /// <param name="curve">1 hacia su izquierda, −1 hacia su derecha.</param>
        public bool WithTheInside(MatchPlayer p, int curve) => curve * FootOf(p) > 0;

        private static float CurveSkill(MatchPlayer p) =>
            0.5f * (MathF.Max(p.Skill(AttributeId.Shooting), p.Skill(AttributeId.Crossing)) + p.Skill(AttributeId.FirstTouch));

        /// <summary>Efecto (rad/s, positivo hacia la izquierda) que le da ese jugador.</summary>
        private float CurveSpin(MatchPlayer p, int curve)
        {
            CurveConfig c = Config.Curve;
            return curve == 0 ? 0f : curve * (WithTheInside(p, curve) ? c.InsideSpin : c.OutsideSpin) * MathUtil.Lerp(c.SpinBase, 1f, CurveSkill(p));
        }

        /// <summary>Cuánto más error tiene por pegarle con comba.</summary>
        private float CurveError(MatchPlayer p, int curve)
        {
            CurveConfig c = Config.Curve;
            return curve == 0 ? 1f : WithTheInside(p, curve) ? c.InsideError : 1f + (c.OutsideError - 1f) * (1f - c.OutsideSkill * CurveSkill(p));
        }

        private float CurveSpeed(MatchPlayer p, int curve) => curve == 0 ? 1f : WithTheInside(p, curve) ? Config.Curve.InsideSpeed : Config.Curve.OutsideSpeed;

        private int StrikeSurface(MatchPlayer p, int curve) => curve == 0 ? 0 : WithTheInside(p, curve) ? 1 : -1;

        private void CueSetPieceContact(MatchPlayer p, float seconds, int curve, bool inside = false)
        {
            p.KickMotion = new KickPresentation(TickCount + 1 + Math.Ceiling(seconds * Config.TickRate - 0.001f),
                Ball.Pos, FootOf(p), inside ? 1 : StrikeSurface(p, curve), _restart.Kind);
        }

        /// <summary>Anota el contacto para la animación y se olvida de la comba pedida.</summary>
        private void NoteTheFoot(MatchPlayer p, KickKind kind, bool finesse)
        {
            _shotCurved = _kickCurve != 0;
            RestartKind restart = _restartKick ? _restart.Kind : RestartKind.KickOff;
            bool setPiece = restart == RestartKind.FreeKick || restart == RestartKind.Penalty;
            int surface = finesse || kind == KickKind.Pass && _kickCurve == 0 ? 1 : StrikeSurface(p, _kickCurve);
            // En un saque el balón sale en el límite de este paso. En juego, la física ya lo mueve durante el paso.
            long contact = _restartKick ? TickCount + 1 : TickCount;
            p.KickMotion = setPiece || !p.IsKeeper && (kind == KickKind.Shot || _shotCurved)
                ? new KickPresentation(contact, Ball.Pos, FootOf(p), surface, restart)
                : default;
            _kickCurve = 0;
        }

        /// <summary>
        /// Comba de un tiro de la IA: la busca de lejos, si tiene técnica o si le tapan el tiro derecho, y siempre desde afuera del palo hacia adentro. Casi
        /// siempre con el interior; con el exterior, solo el que sabe.
        /// </summary>
        private int AiShotCurve(MatchPlayer p, Vec2 origin, Vec2 aim, bool deadBall)
        {
            CurveConfig c = Config.Curve;
            Vec2 way = aim - origin;
            if (way.Length < c.AiMinDistance)
            {
                return 0;
            }

            int side = way.X * -aim.Y >= 0f ? 1 : -1; // a la izquierda del que patea queda el lado +Y si ataca hacia +X
            float skill = CurveSkill(p);
            float chance = deadBall ? c.AiFreeKick : c.AiChance + c.AiSkill * skill * skill + (ShotIsCovered(p, origin, aim) ? c.AiBlocked : 0f);
            chance *= WithTheInside(p, side) ? 1f : c.AiOutside * skill;
            return _rng.NextFloat() < chance ? side : 0;
        }

        private bool ShotIsCovered(MatchPlayer p, Vec2 origin, Vec2 aim)
        {
            MatchPlayer[] rivals = Teams[1 - p.Team].Players;
            for (int i = 0; i < rivals.Length; i++)
            {
                MatchPlayer r = rivals[i];
                if (!r.SentOff && !r.IsKeeper && MathUtil.DistancePointSegment(r.Pos, origin, aim, out float along) < Config.Ai.BlockReach && along > 0f)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Hacia dónde y con qué elevación hay que pegarle para que, con esa velocidad y esa comba, pase justo por un punto del plano del arco.</summary>
        private void AimThrough(Vec3 to, float speed, float spin, out float angle, out float loft)
        {
            CurveConfig c = Config.Curve;
            Vec3 from = Ball.Pos, aim = to;
            Vec2 delta = aim.Horizontal - from.Horizontal;
            loft = 0f;
            for (int i = 0; ; i++)
            {
                delta = aim.Horizontal - from.Horizontal;
                loft = MathUtil.Clamp(Ballistics.ShotLoft(delta.Length, aim.Z - from.Z, speed, Config.Ball), 0f, 0.25f * MathF.PI);
                if (i >= c.AimSteps)
                {
                    break;
                }

                _shotProbe.Pos = from;
                Ballistics.Launch(_shotProbe, delta, speed, loft, spin);
                if (!BallPhysics.CrossesPlane(_shotProbe, Config.Ball, to.X, c.FlightStep, out Vec3 at))
                {
                    break;
                }

                aim = new Vec3(to.X, aim.Y + to.Y - at.Y, aim.Z + to.Z - at.Z);
            }

            angle = delta.Angle;
        }
    }
}
