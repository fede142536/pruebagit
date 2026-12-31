using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    // Quién hace qué en un córner o un tiro libre al área (D-289). Antes iban los once de los dos equipos: el que la recuperaba corría 90 metros solo.
    public sealed partial class MatchEngine
    {
        /// <summary>Tarea de un jugador en un córner o un tiro libre al área.</summary>
        private enum BoxRole
        {
            /// <summary>Sin tarea: va a su puesto.</summary>
            None,
            /// <summary>Al área: a cabecear o a marcar.</summary>
            Box,
            /// <summary>Ataca: espera el rebote al borde del área.</summary>
            Edge,
            /// <summary>Ataca: se queda atrás cuidando la contra.</summary>
            Stay,
            /// <summary>Defiende: en un palo (0 = el del lado del córner, 1 = el otro).</summary>
            Post,
            /// <summary>Defiende: espera el rebote en la entrada del área.</summary>
            Rim,
            /// <summary>Defiende: queda arriba para la contra.</summary>
            Outlet
        }

        private const int GoalPosts = 2;
        private readonly BoxRole[] _boxRole;  // por jugador
        private readonly int[] _boxOrder;     // lugar de cada uno entre los de su misma tarea
        private float _boxHold;      // segundos que todavía sostienen esa tarea con la pelota en juego

        /// <summary>Reparte las tareas del saque que empieza (después de elegir la jugada y la barrera).</summary>
        private void PickBoxRoles(in Restart r)
        {
            _boxHold = 0f;
            Array.Clear(_boxRole, 0, _boxRole.Length);
            Array.Clear(_boxOrder, 0, _boxOrder.Length);
            if (!IsBoxPlay(r))
            {
                return;
            }

            if (!FullSided)
            {
                for (int i = 0; i < Players.Length; i++)
                {
                    _boxRole[i] = Players[i].Slot >= 2 ? BoxRole.Box : BoxRole.None;
                    _boxOrder[i] = Players[i].Slot;
                }

                return;
            }

            ShareAttack(Teams[r.Team]);
            ShareDefence(Teams[1 - r.Team], r.Kind == RestartKind.Corner);
        }

        /// <summary>La pelota salió: desde ahora cuenta el tiempo que cada uno sostiene su tarea.</summary>
        private void HoldTheBox() => _boxHold = FullSided && IsBoxPlay(_restart) ? Config.BoxPlay.HoldSeconds : 0f;

        /// <summary>
        /// El centro todavía se está jugando: la pelota sigue cerca del área y los que defienden no la sacaron. Al terminar, cada uno vuelve a su
        /// puesto y no se retoma.
        /// </summary>
        private bool BoxStillOn()
        {
            if (_boxHold <= 0f)
            {
                return false;
            }

            float goal = Teams[_restart.Team].AttackDirection;
            bool away = goal * Ball.Pos.X < Pitch.HalfLength - Config.BoxPlay.HoldRange;
            bool won = Owner != null && Owner.Team != _restart.Team && (Owner.IsKeeper || !Pitch.InPenaltyArea(goal, Owner.Pos));
            _boxHold = away || won ? 0f : _boxHold;
            return _boxHold > 0f;
        }

        /// <summary>
        /// Lugar que sostiene un jugador mientras se juega el centro: los que defienden el área y el que espera el rebote. Falso si está libre: los
        /// que fueron a cabecear, y los de atrás y el de arriba, que ya acompañan la jugada desde su puesto.
        /// </summary>
        private bool TryHoldSpot(MatchPlayer p, out Vec2 spot)
        {
            BoxRole role = _boxRole[p.Index];
            spot = default;
            if (role == BoxRole.Box && p.Team == _restart.Team || role == BoxRole.Stay || role == BoxRole.Outlet || p == _taker || !TryBoxSpot(p, _restart, out spot))
            {
                return false;
            }

            if (role == BoxRole.Post)
            {
                spot.X = Teams[_restart.Team].AttackDirection * (Pitch.HalfLength - Config.BoxPlay.PostStepOut);
            }

            return true;
        }

        private void ShareAttack(TeamState team)
        {
            BoxPlayConfig c = Config.BoxPlay;
            int free = FreeForBox(team);
            if (_cornerRoutine == CornerRoutine.Short && _restart.Kind == RestartKind.Corner && ShortCornerPlayer(team) != null)
            {
                free--; // el que sale a recibir en corto tiene su propio lugar
                _boxRole[ShortCornerPlayer(team).Index] = BoxRole.Edge;
                _boxOrder[ShortCornerPlayer(team).Index] = 1;
            }

            int stay = Math.Max(0, Math.Min(StayBackCount(team), free - 1 - c.MinInBox));
            MatchPlayer edge = _cornerRoutine == CornerRoutine.EdgeOfBox && _restart.Kind == RestartKind.Corner ? EdgeCornerPlayer(team) : ReboundPlayer(team);
            if (edge != null && _boxRole[edge.Index] == BoxRole.None)
            {
                Give(edge, BoxRole.Edge, 0);
                free--;
            }

            for (int k = 0; k < stay; k++, free--)
            {
                Give(BestFor(team, BoxRole.Stay), BoxRole.Stay, k);
            }

            FillTheBox(team, free);
        }

        private void ShareDefence(TeamState team, bool corner)
        {
            BoxPlayConfig c = Config.BoxPlay;
            int free = FreeForBox(team);
            for (int k = 0; k < c.Outlets && free > c.OutletMinDefenders - _wallSize; k++, free--)
            {
                Give(BestFor(team, BoxRole.Outlet), BoxRole.Outlet, k);
            }

            for (int k = 0; corner && k < GoalPosts && free > 0; k++, free--)
            {
                Give(BestFor(team, BoxRole.Post), BoxRole.Post, k);
            }

            for (int k = 0; k < c.RimDefenders && _wallSize == 0 && free > c.MinInBox; k++, free--)
            {
                Give(BestFor(team, BoxRole.Rim), BoxRole.Rim, k);
            }

            FillTheBox(team, free);
        }

        private void FillTheBox(TeamState team, int count)
        {
            for (int k = 0; k < count; k++)
            {
                Give(BestFor(team, BoxRole.Box), BoxRole.Box, k); // el mejor de cabeza primero
            }
        }

        private void Give(MatchPlayer p, BoxRole role, int order)
        {
            if (p != null)
            {
                _boxRole[p.Index] = role;
                _boxOrder[p.Index] = order;
            }
        }

        /// <summary>Cuántos se quedan cuidando la contra: menos si se juega el empate sobre la hora, más si se cuida la ventaja.</summary>
        private int StayBackCount(TeamState team)
        {
            BoxPlayConfig c = Config.BoxPlay;
            if (_keeperUp[team.Index])
            {
                return c.KeeperUpStay;
            }

            if (AiChasing(team) || team.IsHuman && team.Mentality == Mentality.VeryAttacking)
            {
                return c.StayBack - c.ChaseStayLess;
            }

            return ProtectingLead(team) || team.IsHuman && team.Mentality == Mentality.VeryDefensive ? c.StayBack + c.ProtectStayMore : c.StayBack;
        }

        /// <summary>Puede tener una tarea: de campo, en la cancha, y ni patea ni está en la barrera.</summary>
        private bool CanShareBox(MatchPlayer p) => !p.SentOff && !p.IsKeeper && p != _taker && Array.IndexOf(_wall, p, 0, _wallSize) < 0;

        private int FreeForBox(TeamState team)
        {
            int free = 0;
            for (int i = team.FirstOutfield; i < team.Players.Length; i++)
            {
                free += CanShareBox(team.Players[i]) ? 1 : 0;
            }

            return free;
        }

        /// <summary>El mejor de los que todavía no tienen tarea.</summary>
        private MatchPlayer BestFor(TeamState team, BoxRole role)
        {
            MatchPlayer best = null;
            float bestScore = float.MinValue;
            for (int i = team.FirstOutfield; i < team.Players.Length; i++)
            {
                MatchPlayer p = team.Players[i];
                if (!CanShareBox(p) || _boxRole[p.Index] != BoxRole.None)
                {
                    continue;
                }

                float score = BoxScore(p, role);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }

            return best;
        }

        private float BoxScore(MatchPlayer p, BoxRole role)
        {
            BoxPlayConfig c = Config.BoxPlay;
            AerialConfig a = Config.Aerial;
            float air = a.HeadingWeight * p.Skill(AttributeId.Heading) + a.JumpingWeight * p.Skill(AttributeId.Jumping) + a.StrengthWeight * p.Skill(AttributeId.Strength)
                        + (p.Role == Position.CenterBack || p.Role == Position.Striker ? c.BoxRoleBonus : 0f);
            bool back = p.Role == Position.LeftBack || p.Role == Position.RightBack;
            switch (role)
            {
                case BoxRole.Outlet:
                    return 0.5f * (p.Skill(AttributeId.Pace) + p.Skill(AttributeId.Acceleration)) + (IsAttackingRole(p.Role) ? c.OutletRoleBonus : 0f);
                case BoxRole.Stay:
                    return (back ? c.FullBackStayBonus : 0f) - air;
                case BoxRole.Post:
                case BoxRole.Rim:
                    return -air; // los que menos ganan arriba
                default:
                    return air;
            }
        }

        /// <summary>El que espera el rebote al borde: el mejor pateador que no es ni central, ni lateral ni delantero (si no hay, cualquiera).</summary>
        private MatchPlayer ReboundPlayer(TeamState team)
        {
            MatchPlayer best = null;
            float bestScore = float.MinValue;
            for (int i = team.FirstOutfield; i < team.Players.Length; i++)
            {
                MatchPlayer p = team.Players[i];
                float score = p.Skill(AttributeId.Shooting) - (IsLineDefender(p) || p.Role == Position.Striker ? 1f : 0f);
                if (CanShareBox(p) && _boxRole[p.Index] == BoxRole.None && score > bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }

            return best;
        }

        /// <summary>Lugar de un jugador según su tarea; falso si va a su puesto de siempre.</summary>
        private bool TryBoxSpot(MatchPlayer p, in Restart r, out Vec2 spot)
        {
            spot = default;
            BoxRole role = _boxRole[p.Index];
            if (role == BoxRole.None)
            {
                return false;
            }

            BoxPlayConfig c = Config.BoxPlay;
            float goal = Teams[r.Team].AttackDirection, side = r.Position.Y >= 0f ? 1f : -1f;
            int order = _boxOrder[p.Index];
            switch (role)
            {
                case BoxRole.Edge:
                    spot = order > 0 ? ShortCornerSpot(r, goal, side)
                        : _cornerRoutine == CornerRoutine.EdgeOfBox && r.Kind == RestartKind.Corner ? EdgeCornerSpot(goal, side)
                        : new Vec2(goal * (Pitch.HalfLength - c.EdgeDepth), 0f);
                    return true;
                case BoxRole.Stay:
                    spot = StaySpot(order, goal, side);
                    return true;
                case BoxRole.Post:
                    spot = new Vec2(goal * (Pitch.HalfLength - Config.Tuning.PostGuardInset), (order == 0 ? side : -side) * (Pitch.GoalHalfWidth - Config.Tuning.PostGuardInset));
                    return true;
                case BoxRole.Rim:
                    spot = new Vec2(goal * (Pitch.HalfLength - c.RimDepth), 0f);
                    return true;
                case BoxRole.Outlet:
                    spot = OutletSpot(order, goal, side);
                    return true;
                default:
                    spot = p.Team == r.Team ? AttackingBoxSpot(order, r, goal) : DefendingBoxSpot(Teams[p.Team], p, order, goal);
                    return true;
            }
        }

        /// <summary>El que queda arriba, en su campo, cerca de la mitad: es la salida cuando su equipo la recupera.</summary>
        private Vec2 OutletSpot(int order, float goal, float side) =>
            new Vec2(goal * Config.BoxPlay.OutletDepth, (order % 2 == 0 ? side : -side) * Config.BoxPlay.OutletSide);

        /// <summary>Los que cuidan la contra: uno encima del que quedó arriba, el último detrás de la mitad, uno para cortar el primer pase y, si hay, otro más.</summary>
        private Vec2 StaySpot(int order, float goal, float side)
        {
            BoxPlayConfig c = Config.BoxPlay;
            switch (order)
            {
                case 0: return new Vec2(-goal * c.LastManDepth, -side * c.LastManSide);
                case 1: return OutletSpot(0, goal, side) - new Vec2(goal * c.OutletMarkGap, 0f);
                case 2: return new Vec2(goal * (Pitch.HalfLength - c.ScreenDepth), 0f);
                default: return new Vec2(goal * (Pitch.HalfLength - c.ExtraDepth), -side * c.OutletSide);
            }
        }

        private Vec2 ShortCornerSpot(in Restart r, float goal, float side) =>
            Pitch.Clamp(r.Position + new Vec2(-goal * Config.Tuning.ShortCornerBack, -side * Config.Tuning.ShortCornerInward), Config.Tuning.TargetMargin);
    }
}
