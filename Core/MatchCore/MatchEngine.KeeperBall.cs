using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    // El arquero con la pelota en las manos: los rivales le dan lugar y no pueden tapar el saque (D-284). Antes el que presionaba lo trataba como a
    // cualquier poseedor: se le paraba a un metro y el saque le rebotaba en el cuerpo.
    // Tiene seis segundos para sacarla y puede bajarla al pie (D-299).
    public sealed partial class MatchEngine
    {
        private float _releaseLeft;
        private int _releaseTeam = -1;
        private Vec2 _releaseFrom;

        /// <summary>El balón está en las manos de un arquero, dentro de su área: no hay a quién presionar.</summary>
        private bool BallInHands => Owner != null && KeeperHolding(Owner);

        private MatchPlayer _handled;       // arquero que tuvo la pelota en las manos: hasta que la toque otro no la puede volver a agarrar
        private MatchPlayer _dropAsked;     // la persona pidió bajarla mientras se levantaba de la atajada: la baja cuando está de pie
        private bool _feetDecided;          // el arquero de la IA ya decidió si la juega con el pie

        /// <summary>
        /// Segundos de simulación que pasan en un segundo de verdad: depende de cuánto dura cada tiempo y de la velocidad elegida. Con esto, los seis segundos del
        /// arquero son seis segundos de reloj en cualquier partido (D-299).
        /// </summary>
        public float Pace { get; set; } = 1f;

        /// <summary>Segundos de verdad que le quedan al arquero de un equipo para sacar con las manos.</summary>
        /// <param name="team">Equipo.</param>
        /// <returns>De <see cref="KeeperBallConfig.HoldSeconds"/> a 0; negativo si su arquero no tiene la pelota en las manos.</returns>
        public float KeeperSecondsLeft(int team) =>
            Phase == MatchPhase.Playing && BallInHands && Owner.Team == team ? MathF.Max(0f, Config.KeeperBall.HoldSeconds - Owner.HoldTime / Pace) : -1f;

        /// <summary>Baja la pelota de las manos al pie: desde ahí es un jugador más, se la pueden disputar y no la vuelve a agarrar.</summary>
        /// <param name="p">Arquero con la pelota en las manos.</param>
        private void PutDown(MatchPlayer p)
        {
            if (Owner != p || !KeeperHolding(p) || p.ActionTimer > 0f)
            {
                return;
            }

            LetItDown(p);
            p.ActionTimer = Config.KeeperBall.DropSeconds; // la juega cuando llega al piso
        }

        private void LetItDown(MatchPlayer p)
        {
            p.FeetOnly = true;
            _dropAsked = null;
            p.HoldTime = p.HandsTimer = 0f;
            _settleLeft = _settleSeconds = Config.KeeperBall.DropSeconds;
            _settleFrom = Ball.Pos;
            _settleTo = p.Pos + Vec2.FromAngle(p.Heading) * Config.Player.CarryDistance;
            _settleOwner = p;
        }

        /// <summary>El arquero de la IA, con lugar, decide una vez por pelota si la baja y sale jugando; más si juega bien con los pies.</summary>
        private bool PlaysFromHisFeet(MatchPlayer p)
        {
            if (!KeeperHolding(p) || _feetDecided || !FullSided)
            {
                return false;
            }

            KeeperBallConfig c = Config.KeeperBall;
            _feetDecided = true;
            return NearestOpponentDistance(p.Pos, p.Team) >= c.FeetRoom && _rng.NextFloat() < c.FeetBase + c.FeetSkill * p.Skill(AttributeId.Distribution);
        }

        /// <summary>Anota desde dónde sacó el arquero con las manos (se llama antes de soltar el balón).</summary>
        private void NoteKeeperRelease(MatchPlayer p)
        {
            _releaseLeft = Owner == p && Phase == MatchPhase.Playing && KeeperHolding(p) ? Config.KeeperBall.ReleaseSeconds : 0f;
            _releaseTeam = p.Team;
            _releaseFrom = p.Pos;
        }

        /// <summary>El saque de manos recién sale y este jugador es rival del arquero: todavía no lo puede tocar.</summary>
        private bool MustLetGo(MatchPlayer p) =>
            _releaseLeft > 0f && p.Team != _releaseTeam && Vec2.Distance(Ball.Pos.Horizontal, _releaseFrom) < Config.KeeperBall.ReleaseRoom;

        /// <summary>
        /// Con el balón en las manos del arquero, el rival sale del área y le deja lugar.
        /// </summary>
        /// <param name="p">Jugador del otro equipo.</param>
        /// <param name="target">Adonde iba; vuelve corregido si le quedaba encima.</param>
        /// <returns>Verdadero si ahora mismo estorba: tiene que irse corriendo.</returns>
        private bool GiveKeeperRoom(MatchPlayer p, ref Vec2 target)
        {
            KeeperBallConfig c = Config.KeeperBall;
            float end = Teams[Owner.Team].DefendedEnd;
            target = OutOfTheWay(target, end);
            Vec2 now = OutOfTheWay(p.Pos, end);
            return Vec2.Distance(now, p.Pos) > c.WaitOutside;
        }

        // El punto permitido más cercano: fuera del área (con margen) y a la distancia mínima del arquero, siempre hacia el medio.
        private Vec2 OutOfTheWay(Vec2 at, float end)
        {
            KeeperBallConfig c = Config.KeeperBall;
            float edge = Pitch.HalfLength - Config.Pitch.PenaltyAreaDepth - c.WaitOutside;
            if (end * at.X > edge && MathF.Abs(at.Y) < Config.Pitch.PenaltyAreaHalfWidth + c.WaitOutside)
            {
                at.X = end * edge;
            }

            float side = at.Y - Owner.Pos.Y;
            if (Vec2.Distance(at, Owner.Pos) < c.Room)
            {
                at.X = Owner.Pos.X - end * MathF.Sqrt(MathF.Max(0f, c.Room * c.Room - side * side));
            }

            return at;
        }

        /// <summary>El arquero de la IA espera, con la pelota en las manos, a que los rivales le dejen lugar.</summary>
        private bool WaitsForRoom(MatchPlayer keeper) =>
            KeeperHolding(keeper) && keeper.HoldTime < Config.KeeperBall.WaitForRoom && NearestOpponentDistance(keeper.Pos, keeper.Team) < Config.KeeperBall.RoomToPlay;
    }
}
