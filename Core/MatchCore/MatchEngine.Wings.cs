using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    // Por dónde ataca cada equipo y cómo responde la IA: si la persona insiste por una banda, el rival carga la marca hacia ese lado.
    public sealed partial class MatchEngine
    {
        private const int LeftZone = 0, CentreZone = 1, RightZone = 2;

        /// <summary>Anota por qué zona ataca el equipo que lleva el balón (solo en el último tramo del campo).</summary>
        private void SampleAttackZone(float dt)
        {
            MatchPlayer holder = Owner;
            if (holder == null)
            {
                return;
            }

            TeamState team = Teams[holder.Team];
            Vec2 at = Ball.Pos.Horizontal;
            if (Pitch.Progress(team.AttackDirection, at.X) < Config.Ai.AttackZoneFrom)
            {
                return;
            }

            float side = RightSide(team, at);
            int zone = side < -Config.Ai.AttackZoneWing ? LeftZone : side > Config.Ai.AttackZoneWing ? RightZone : CentreZone;
            team.AttackZones[zone]++;
            team.RecentAttack[zone] += dt;
        }

        /// <summary>
        /// Revisa si la persona ataca casi siempre por la misma banda y, si es así, corre el bloque hacia ese lado. Con el uso repartido lo deshace.
        /// </summary>
        private void AdaptWing(int index)
        {
            TeamState team = Teams[index], rival = Teams[1 - index];
            AiConfig ai = Config.Ai;
            if (!rival.IsHuman || PlayersPerTeam < ai.WingGuardMinPlayers)
            {
                return;
            }

            float[] recent = rival.RecentAttack;
            float total = recent[LeftZone] + recent[CentreZone] + recent[RightZone];
            int before = team.WingGuard;
            if (total >= ai.WingGuardMinSeconds)
            {
                int side = recent[RightZone] > recent[LeftZone] ? 1 : -1;
                float share = Math.Max(recent[LeftZone], recent[RightZone]) / total;
                if (share >= ai.WingGuardOn)
                {
                    team.WingGuard = side;
                }
                else if (team.WingGuard != 0 && recent[team.WingGuard > 0 ? RightZone : LeftZone] / total <= ai.WingGuardOff)
                {
                    team.WingGuard = 0;
                }
            }

            for (int i = 0; i < recent.Length; i++)
            {
                recent[i] *= ai.WingGuardMemory;
            }

            if (team.WingGuard != 0 && team.WingGuard != before)
            {
                AddEvent(MatchEventType.WingReinforced, index, -1, Ball.Pos.Horizontal);
            }
        }
    }
}
