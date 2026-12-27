using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    // La persona defiende un córner, un centro o un rebote en su área (D-270): puede pedir DESPEJAR o PASE desde antes de que llegue la pelota,
    // y la juega el que mejor la gane, de cabeza o con el pie. Antes, sin la pelota, solo había PRESIÓN, CAMBIAR y BARRER.
    public sealed partial class MatchEngine
    {
        /// <summary>
        /// Hay una pelota de nadie que un equipo puede sacar de su área: el rival está por tirar un córner o un tiro libre al área, su centro viene en el
        /// aire, o quedó suelta después de un rebote. Sirve para ofrecer DESPEJAR y PASE en los botones.
        /// </summary>
        /// <param name="team">Equipo de la persona.</param>
        public bool ClearanceChance(int team)
        {
            if (_shootout != null)
            {
                return false;
            }

            if (Phase == MatchPhase.SetPiece)
            {
                return BoxRestart && _restart.Team != team && _restart.Kind != RestartKind.Penalty;
            }

            if (Phase != MatchPhase.Playing || Owner != null)
            {
                return false;
            }

            float end = Teams[team].DefendedEnd;
            if (_crossLive && _lastKicker != null && _lastKicker.Team != team)
            {
                return HeadingPoint(out Vec2 drop) && Pitch.InPenaltyArea(end, drop);
            }

            return !_shotLive && !_passActive && Pitch.InPenaltyArea(end, Ball.Pos.Horizontal);
        }

        /// <summary>Con DESPEJAR o PASE pedidos, el que maneja la persona va solo a la pelota suelta de su área si la tiene cerca.</summary>
        /// <param name="p">Jugador que maneja la persona.</param>
        /// <param name="point">Dónde la encuentra.</param>
        private bool GoesToClear(MatchPlayer p, out Vec2 point)
        {
            InterceptTime(p, out point);
            point = Pitch.Clamp(point, Config.Tuning.TargetMargin);
            return Phase == MatchPhase.Playing && ClearanceChance(p.Team) && Vec2.Distance(p.Pos, point) <= Config.FirstTime.LooseBallRange;
        }

        /// <summary>Hacia dónde despeja la persona: donde apunta el joystick, salvo que sea hacia su propio arco.</summary>
        /// <param name="team">Su equipo.</param>
        /// <param name="usual">Despeje de siempre (unitario): hacia adelante y al costado.</param>
        private Vec2 ClearDirection(TeamState team, Vec2 usual)
        {
            Vec2 stick = team.Input.Move;
            if (!team.IsHuman || stick.Length <= Config.Tuning.HumanAimDeadZone)
            {
                return usual;
            }

            stick = stick.Normalized;
            return stick.X * team.AttackDirection >= Config.FirstTime.ClearAimForward ? stick : usual;
        }

        /// <summary>CAMBIAR también vale mientras el rival acomoda el córner: elige con quién esperarlo.</summary>
        private void ChooseBoxDefender()
        {
            for (int t = 0; t < 2; t++)
            {
                TeamState team = Teams[t];
                if (!team.IsHuman || team.KeeperLock || !ClearanceChance(t))
                {
                    continue;
                }

                if (team.Controlled == null || team.Controlled.SentOff || team.Input.Switch)
                {
                    team.Controlled = SwitchCandidate(team) ?? team.Controlled;
                }
            }
        }

        /// <summary>
        /// Lugar que manda al elegir a quién pasa el control con CAMBIAR: la pelota; con un centro en el aire, donde va a caer; con un córner por
        /// sacarse, el medio del área.
        /// </summary>
        private Vec2 SwitchPoint(TeamState team)
        {
            if (Phase == MatchPhase.SetPiece && ClearanceChance(team.Index))
            {
                return Pitch.PenaltySpot(team.DefendedEnd);
            }

            return _crossLive && Owner == null && HeadingPoint(out Vec2 drop) ? drop : Ball.Pos.Horizontal;
        }
    }
}
