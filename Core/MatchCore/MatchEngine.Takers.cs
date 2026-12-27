using System;
using System.Collections.Generic;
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

        /// <summary>Elige los pateadores de un equipo. Los que ya estaban elegidos y no se nombran quedan detrás: si entran desde el banco, siguen contando.</summary>
        /// <param name="team">Equipo.</param>
        /// <param name="duty">Pelota parada.</param>
        /// <param name="playerIds">Jugadores (<see cref="MatchPlayer.PlayerId"/>) en orden de preferencia; null o vacío, automático.</param>
        public void SetTakers(int team, TakerDuty duty, int[] playerIds)
        {
            int[] before = Teams[team].Takers[(int)duty];
            if (playerIds == null || playerIds.Length == 0)
            {
                Teams[team].Takers[(int)duty] = null;
                return;
            }

            var order = new List<int>(playerIds);
            for (int i = 0; before != null && i < before.Length; i++)
            {
                if (!order.Contains(before[i]))
                {
                    order.Add(before[i]);
                }
            }

            Teams[team].Takers[(int)duty] = order.ToArray();
        }

        /// <summary>El que patearía ahora esa pelota parada (el elegido que esté en la cancha o, si no hay, el mejor).</summary>
        /// <param name="team">Equipo.</param>
        /// <param name="duty">Pelota parada.</param>
        public MatchPlayer TakerFor(int team, TakerDuty duty) => NamedTaker(Teams[team], duty) ?? BestTaker(Teams[team], duty, null);

        /// <summary>Los que están en la cancha en el orden en que patearían: primero los elegidos y después los demás, del mejor al peor.</summary>
        /// <param name="team">Equipo.</param>
        /// <param name="duty">Pelota parada.</param>
        public List<MatchPlayer> TakerOrder(int team, TakerDuty duty)
        {
            TeamState t = Teams[team];
            var order = new List<MatchPlayer>();
            int[] chosen = t.Takers[(int)duty];
            for (int i = 0; chosen != null && i < chosen.Length; i++)
            {
                MatchPlayer p = Array.Find(t.Players, x => x.PlayerId == chosen[i] && !x.SentOff);
                if (p != null && !order.Contains(p))
                {
                    order.Add(p);
                }
            }

            var rest = new List<MatchPlayer>();
            for (int i = t.FirstOutfield; i < t.Players.Length; i++)
            {
                if (!t.Players[i].SentOff && !order.Contains(t.Players[i]))
                {
                    rest.Add(t.Players[i]);
                }
            }

            rest.Sort((a, b) => TakerScore(a, duty) != TakerScore(b, duty) ? TakerScore(b, duty).CompareTo(TakerScore(a, duty)) : a.Slot.CompareTo(b.Slot));
            order.AddRange(rest);
            return order;
        }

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
