using System;
using Football.Core.Common;

namespace Football.Core.MatchCore
{
    // El arquero con la pelota en las manos: los rivales le dan lugar y no pueden tapar el saque (D-284). Antes el que presionaba lo trataba como a
    // cualquier poseedor: se le paraba a un metro y el saque le rebotaba en el cuerpo.
    public sealed partial class MatchEngine
    {
        private float _releaseLeft;
        private int _releaseTeam = -1;
        private Vec2 _releaseFrom;

        /// <summary>El balón está en las manos de un arquero, dentro de su área: no hay a quién presionar.</summary>
        private bool BallInHands => Owner != null && KeeperHolding(Owner);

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
