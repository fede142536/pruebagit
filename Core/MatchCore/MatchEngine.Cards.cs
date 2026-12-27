using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    /// <summary>Tarjetas: qué mira el árbitro, y cómo se acomoda el equipo que se queda con uno menos.</summary>
    public sealed partial class MatchEngine
    {
        /// <summary>El compañero que bajó a cubrir al último expulsado de cada equipo, o null.</summary>
        public MatchPlayer CoverOf(int team) => _cover[team];

        private readonly MatchPlayer[] _cover = new MatchPlayer[2];

        /// <summary>Lo que mira el árbitro de una falta.</summary>
        /// <param name="fouler">El que la hizo (la falta ya está contada).</param>
        /// <param name="victim">El que la recibió.</param>
        /// <param name="kind">Cómo fue.</param>
        /// <param name="penalty">Fue en el área.</param>
        private FoulFacts FactsOf(MatchPlayer fouler, MatchPlayer victim, FoulKind kind, bool penalty)
        {
            CardConfig c = Config.Cards;
            int between = DefendersAhead(victim);
            float direction = Teams[victim.Team].AttackDirection;
            bool attacking = Owner == victim && !victim.IsKeeper;
            return new FoulFacts
            {
                Kind = kind, Aggression = fouler.Skill(AttributeId.Aggression), Yellows = fouler.Yellows, Fouls = fouler.Stats.Fouls - 1, InArea = penalty,
                StopsAttack = attacking && between <= c.AttackDefenders && Pitch.Progress(direction, victim.Pos.X) >= c.AttackProgress,
                LastMan = attacking && c.LastMan && !fouler.IsKeeper && between <= (IsAhead(fouler, victim) ? 1 : 0)
                          && MathF.Abs(victim.Pos.Y) <= c.LastManSide && Vec2.Distance(victim.Pos, Pitch.GoalCenter(direction)) <= c.LastManDistance
            };
        }

        /// <summary>Defensores de campo entre un atacante y el arco que ataca.</summary>
        private int DefendersAhead(MatchPlayer attacker)
        {
            TeamState rivals = Teams[1 - attacker.Team];
            int count = 0;
            for (int i = rivals.FirstOutfield; i < rivals.Players.Length; i++)
            {
                count += !rivals.Players[i].SentOff && IsAhead(rivals.Players[i], attacker) ? 1 : 0;
            }

            return count;
        }

        private bool IsAhead(MatchPlayer defender, MatchPlayer attacker) => (defender.Pos.X - attacker.Pos.X) * Teams[attacker.Team].AttackDirection > 0f;

        /// <summary>
        /// Cuánto cuida la pierna un rival de la persona (1 = nada): dentro de su área, y cuando su equipo ya hizo muchas faltas. Sin esto, al que solo gambetea le regalaban
        /// 30 faltas, dos penales y tres expulsados por partido.
        /// </summary>
        private float CareAgainstPerson(MatchPlayer p)
        {
            DuelConfig d = Config.Duel;
            TeamState team = Teams[p.Team];
            float calm = d.FoulsBeforeCalm / MathF.Max(d.FoulsBeforeCalm, team.Stats.Fouls);
            return calm * (Pitch.InPenaltyArea(team.DefendedEnd, p.Pos) ? d.AreaFoulScale : 1f);
        }

        /// <summary>Si echaron a un defensor (o al volante central de marca), el más adelantado que no es el único delantero baja a su puesto.</summary>
        private void CoverTheSentOff(MatchPlayer gone)
        {
            TeamState team = Teams[gone.Team];
            if (!FullSided || !(IsLineDefender(gone) || gone.Role == Position.DefensiveMidfielder))
            {
                return;
            }

            MatchPlayer best = null;
            float bestScore = float.MinValue;
            int strikers = 0;
            for (int i = team.FirstOutfield; i < team.Players.Length; i++)
            {
                strikers += !team.Players[i].SentOff && team.Players[i].Role == Position.Striker ? 1 : 0;
            }

            for (int i = team.FirstOutfield; i < team.Players.Length; i++)
            {
                MatchPlayer p = team.Players[i];
                if (p.SentOff || IsLineDefender(p) || p.Role == Position.DefensiveMidfielder || (p.Role == Position.Striker && strikers < 2))
                {
                    continue;
                }

                float score = team.Formation.Slots[p.Spot].X + p.Skill(AttributeId.Tackling); // de los de arriba, el que mejor marca
                if (score > bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }

            if (best != null && SwapPositions(gone, best))
            {
                _cover[gone.Team] = best;
            }
        }
    }
}
