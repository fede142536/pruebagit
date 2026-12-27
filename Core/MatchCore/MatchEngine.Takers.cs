using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    /// <summary>
    /// Pateadores elegidos por el DT: una lista por pelota parada, y patea el primero que esté en la cancha. Sin lista (o si no quedó ninguno) patea
    /// el mejor para esa tarea. También se cambia en el momento, mientras la pelota espera.
    /// </summary>
    public sealed partial class MatchEngine
    {
        /// <summary>Pelotas paradas en las que se elige quién patea.</summary>
        public const int TakerDuties = 3;

        /// <summary>Elige los pateadores de un equipo.</summary>
        /// <param name="team">Equipo.</param>
        /// <param name="duty">Pelota parada.</param>
        /// <param name="playerIds">Jugadores (<see cref="MatchPlayer.PlayerId"/>) en orden de preferencia; null o vacío, automático.</param>
        public void SetTakers(int team, TakerDuty duty, int[] playerIds)
        {
            Teams[team].Takers[(int)duty] = playerIds == null || playerIds.Length == 0 ? null : (int[])playerIds.Clone();
        }

        /// <summary>El que patearía ahora esa pelota parada (el elegido que esté en la cancha o, si no hay, el mejor).</summary>
        /// <param name="team">Equipo.</param>
        /// <param name="duty">Pelota parada.</param>
        public MatchPlayer TakerFor(int team, TakerDuty duty) => NamedTaker(Teams[team], duty) ?? BestTaker(Teams[team], duty, null);

        /// <summary>La persona puede cambiar al que patea: su tiro libre, córner o penal espera la orden.</summary>
        /// <param name="team">Equipo de la persona.</param>
        public bool CanChangeTaker(int team) => Phase == MatchPhase.SetPiece && _restart.Team == team && _taker != null && _shootout == null && !_practiceOn
            && !_pendingExec && !_windStarted && !PenaltyRunUp && DutyOf(_restart, out _) && HumanTakes(Teams[team]) && _lingerTimer <= 0f && !_boxCutPending;

        /// <summary>
        /// Pasa al siguiente pateador, del mejor al peor, y lo deja elegido para las que vengan. Los dos cambian de lugar con un corte de escena:
        /// nadie cruza la cancha trotando.
        /// </summary>
        /// <param name="team">Equipo de la persona.</param>
        /// <returns>Verdadero si cambió.</returns>
        public bool NextTaker(int team)
        {
            if (!CanChangeTaker(team))
            {
                return false;
            }

            DutyOf(_restart, out TakerDuty duty);
            MatchPlayer old = _taker, next = BestTaker(Teams[team], duty, old) ?? BestTaker(Teams[team], duty, null);
            if (next == null || next == old)
            {
                return false;
            }

            SetTakers(team, duty, new[] { next.PlayerId });
            Vec2 place = next.Pos;
            _taker = next;
            PickBoxRoles(_restart); // el que pateaba toma otra tarea
            Teams[team].Controlled = next;
            next.Pos = TakerSpot();
            old.Pos = place;
            Stand(next);
            Stand(old);
            _takerArrived = false;
            _faceTimer = 0f;
            _humanRestartTimer = MathF.Min(_humanRestartTimer, Config.Rules.CornerInputGrace * 2f); // vuelve a tener todo el tiempo para patear
            UpdateSetPieceTargets();
            CutCount++;
            return true;
        }

        /// <summary>Quieto y mirando la pelota.</summary>
        private void Stand(MatchPlayer p)
        {
            p.Target = p.Pos;
            p.Heading = (_restart.Position - p.Pos).Angle;
            p.Halt();
        }

        /// <summary>El pateador elegido vale para los penales, los córners y los tiros libres al arco o al área; los demás los saca el que esté más cerca.</summary>
        private bool DutyOf(in Restart r, out TakerDuty duty)
        {
            duty = r.Kind == RestartKind.Corner ? TakerDuty.Corners : r.Kind == RestartKind.Penalty ? TakerDuty.Penalties : TakerDuty.FreeKicks;
            return r.Kind == RestartKind.Corner || r.Kind == RestartKind.Penalty
                || (r.Kind == RestartKind.FreeKick && (IsBoxPlay(r) || Vec2.Distance(r.Position, Pitch.GoalCenter(Teams[r.Team].AttackDirection)) < Config.Rules.FreeKickDirectMaxDistance));
        }

        private static MatchPlayer NamedTaker(TeamState team, TakerDuty duty)
        {
            int[] order = team.Takers[(int)duty];
            for (int i = 0; order != null && i < order.Length; i++)
            {
                for (int k = 0; k < team.Players.Length; k++)
                {
                    if (team.Players[k].PlayerId == order[i] && !team.Players[k].SentOff)
                    {
                        return team.Players[k];
                    }
                }
            }

            return null;
        }

        /// <summary>El mejor para la tarea entre los de campo o, con <paramref name="after"/>, el que le sigue.</summary>
        private static MatchPlayer BestTaker(TeamState team, TakerDuty duty, MatchPlayer after)
        {
            MatchPlayer best = null;
            float bestScore = float.MinValue, limit = after == null ? float.MaxValue : TakerScore(after, duty);
            for (int i = team.FirstOutfield; i < team.Players.Length; i++)
            {
                MatchPlayer p = team.Players[i];
                float score = TakerScore(p, duty);
                bool later = after == null || score < limit || (score == limit && p.Slot > after.Slot);
                if (!p.SentOff && later && score > bestScore)
                {
                    best = p;
                    bestScore = score;
                }
            }

            return best;
        }

        /// <summary>Calidad para patear: el córner, centro; el penal, definición y sangre fría; el tiro libre, remate.</summary>
        private static float TakerScore(MatchPlayer p, TakerDuty duty) => duty == TakerDuty.Corners ? p.Skill(AttributeId.Crossing)
            : duty == TakerDuty.Penalties ? p.Skill(AttributeId.Finishing) + p.Skill(AttributeId.Composure) : p.Skill(AttributeId.Shooting);
    }
}
