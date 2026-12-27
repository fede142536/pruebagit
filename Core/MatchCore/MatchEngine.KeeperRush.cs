using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    // El arquero que sale a achicar (D-300): lo manda la persona con un botón, o sale solo en el mano a mano. Cuanto más cerca del que patea, más
    // tapa con el cuerpo; a cambio deja el arco, y se la pueden picar por arriba o tocar al costado.
    public sealed partial class MatchEngine
    {
        private float _closedDown;      // cuánto le achicó el arquero al que pateó el remate en vuelo: 0 nada, 1 encima

        /// <summary>La pelota está cerca del arco de la persona y no la tiene su equipo: el botón de hacer salir al arquero sirve.</summary>
        /// <param name="team">Equipo de la persona.</param>
        /// <returns>Verdadero si el arquero puede salir.</returns>
        public bool KeeperCanRush(int team)
        {
            TeamState t = Teams[team];
            return Phase == MatchPhase.Playing && t.HasKeeper && !t.Players[0].SentOff && t.Controlled != t.Players[0] && (Owner == null || Owner.Team != team)
                   && Vec2.Distance(Ball.Pos.Horizontal, Pitch.GoalCenter(t.DefendedEnd)) <= Config.KeeperRush.OrderRange;
        }

        private bool RushOrdered(TeamState team) => team.IsHuman && team.Input.Rush && KeeperCanRush(team.Index);

        /// <summary>Al patear: cuánto le achicó el arquero rival al que remata.</summary>
        private void NoteCloseDown(MatchPlayer shooter)
        {
            KeeperRushConfig c = Config.KeeperRush;
            TeamState rivals = Teams[1 - shooter.Team];
            _closedDown = 0f;
            if (!rivals.HasKeeper || _shootout != null || _shotFromSpot)
            {
                return;
            }

            MatchPlayer keeper = rivals.Players[0];
            if (!keeper.SentOff && keeper.RecoverTimer <= 0f && keeper.DiveAir <= 0f)
            {
                _closedDown = MathUtil.Clamp01((c.Far - Vec2.Distance(keeper.Pos, Ball.Pos.Horizontal)) / (c.Far - c.Near));
            }
        }

        /// <summary>Lo que suma tapar con el cuerpo abierto: solo si le achicó y la pelota le pasa al alcance.</summary>
        private float Smothered() => !_shotLive ? 0f : Config.KeeperRush.Bonus * _closedDown * MathUtil.Clamp01(1f - _saveStretch / Config.KeeperRush.Spread);

        /// <summary>
        /// Con cuánta elevación se la pica: la de siempre o, si el arquero salió, la justa para que le pase por encima de las manos. Con una sola
        /// elevación, a cinco metros la pelota le llegaba a la cara.
        /// </summary>
        private float ChipLoft(Vec2 origin, Vec2 goal, float distance, int keeperTeam)
        {
            float loft = Config.Moves.ChipLoftDeg * MathUtil.Deg2Rad;
            TeamState rivals = Teams[keeperTeam];
            if (!rivals.HasKeeper)
            {
                return loft;
            }

            KeeperRushConfig c = Config.KeeperRush;
            float gap = Vec2.Dot(rivals.Players[0].Pos - origin, (goal - origin).Normalized);
            if (gap <= 0f || gap >= distance || MathUtil.DistancePointSegment(rivals.Players[0].Pos, origin, goal, out _) > c.Spread)
            {
                return loft; // no está en el camino
            }

            float height = Config.Saves.StandingHeight + Config.Saves.JumpReach + c.ChipClear;
            float needed = MathF.Atan(height / (gap * (1f - gap / distance))); // parábola que a esa distancia pasa por esa altura
            return MathUtil.Clamp(needed, loft, MathF.Max(loft, c.ChipMaxLoftDeg * MathUtil.Deg2Rad));
        }

        private enum PastKeeper : byte { Shoot, Chip, Round }

        private PastKeeper _past;       // cómo resuelve el que encara al arquero que le sale
        private MatchPlayer _pastFor;   // quién lo decidió (una vez por jugada)
        private float _pastSide;        // por qué lado lo gambetea

        /// <summary>
        /// Le sale el arquero: decide una sola vez si patea, se la pica por arriba o lo gambetea. Cuanto más lejos del arco lo encuentra, menos patea.
        /// </summary>
        private void PlanPastTheKeeper(MatchPlayer p, Vec2 pos, Vec2 goal, float goalDistance)
        {
            if (_pastFor == p)
            {
                return;
            }

            KeeperRushConfig c = Config.KeeperRush;
            Vec2 keeper = Teams[1 - p.Team].Players[0].Pos, way = (goal - pos).Normalized;
            float far = MathUtil.Clamp01((goalDistance - c.PastFrom) / (c.PastFull - c.PastFrom));
            float chip = Vec2.Distance(keeper, goal) >= c.ChipOffLine
                ? MathUtil.Lerp(c.ChipNear, c.ChipFar, far) * 0.5f * (p.Skill(AttributeId.Finishing) + p.Skill(AttributeId.Composure)) : 0f;
            float round = MathUtil.Lerp(c.RoundNear, c.RoundFar, far) * p.Skill(AttributeId.Dribbling);
            float roll = _rng.NextFloat();
            _pastFor = p;
            _past = roll < chip ? PastKeeper.Chip : roll < chip + round ? PastKeeper.Round : PastKeeper.Shoot;
            float side = way.X * (keeper.Y - pos.Y) - way.Y * (keeper.X - pos.X); // de qué lado de su camino está el arquero
            _pastSide = MathF.Abs(side) > c.RoundCentred ? -MathF.Sign(side) : _rng.NextFloat() < 0.5f ? -1f : 1f;
        }

        /// <summary>Por dónde pasa el que gambetea al arquero.</summary>
        /// <param name="p">El que la lleva.</param>
        /// <param name="pos">Dónde está la pelota.</param>
        /// <param name="goal">Arco.</param>
        /// <param name="beside">Punto al costado del arquero.</param>
        /// <returns>Falso si ya lo pasó.</returns>
        private bool RoundTheKeeper(MatchPlayer p, Vec2 pos, Vec2 goal, out Vec2 beside)
        {
            KeeperRushConfig c = Config.KeeperRush;
            Vec2 keeper = Teams[1 - p.Team].Players[0].Pos, way = (goal - pos).Normalized;
            beside = keeper + new Vec2(-way.Y, way.X) * (_pastSide * c.RoundWidth) + way * c.RoundAhead;
            return _past == PastKeeper.Round && Vec2.Dot(keeper - pos, way) > 0f && MathUtil.DistancePointSegment(keeper, pos, goal, out _) < c.Spread;
        }
    }
}
