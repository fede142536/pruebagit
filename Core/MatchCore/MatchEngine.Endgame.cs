using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    // Localía (la hinchada) y finales con tensión: el que pierde manda a todos, arquero incluido; el que gana hace correr el reloj (D-211).
    public sealed partial class MatchEngine
    {
        private readonly bool[] _keeperUp = new bool[2];

        /// <summary>El arquero de ese equipo subió a buscar el empate en una pelota parada.</summary>
        /// <param name="team">Equipo.</param>
        public bool KeeperIsUp(int team) => _keeperUp[team];

        /// <summary>Cuánto aprieta la hinchada local en este partido: público y rivalidad.</summary>
        private float CrowdPressure =>
            Teams[0].HomeSupport > 0f || Teams[1].HomeSupport > 0f
                ? MathF.Max(Teams[0].HomeSupport, Teams[1].HomeSupport) * (1f + Config.Crowd.RivalryStep * (int)Teams[0].Rivalry)
                : 0f;

        /// <summary>Multiplicador del error de golpeo por el público: al local lo empuja; al visitante le pesa, menos cuanto más sereno es.</summary>
        private float CrowdError(MatchPlayer p)
        {
            float pressure = CrowdPressure;
            if (pressure <= 0f)
            {
                return 1f;
            }

            return Teams[p.Team].HomeSupport > 0f
                ? 1f - Config.Crowd.HomeErrorStep * pressure
                : 1f + Config.Crowd.AwayErrorStep * pressure * (1.5f - p.Skill(AttributeId.Composure));
        }

        /// <summary>Suma a la probabilidad de ganar una entrada por el empuje del público (negativa para el visitante).</summary>
        private float CrowdTackle(MatchPlayer p)
        {
            float pressure = CrowdPressure;
            return pressure <= 0f ? 0f : Config.Crowd.TackleStep * pressure * (Teams[p.Team].HomeSupport > 0f ? 1f : -1f);
        }

        /// <summary>Faltan <paramref name="minutes"/> minutos o menos para el final (del partido o de la prórroga), incluido el descuento.</summary>
        private bool LateGame(float minutes) =>
            FullSided && _shootout == null
            && ((Half == 2 && Minute >= Config.Endgame.RegularEnd - minutes) || (Half == 4 && Minute >= Config.Endgame.ExtraEnd - minutes));

        private int GoalDifference(TeamState team) => team.Stats.Goals - Teams[1 - team.Index].Stats.Goals;

        /// <summary>La IA pierde por poco y se acaba el tiempo.</summary>
        private bool AiChasing(TeamState team) =>
            !team.IsHuman && team.AdaptiveTactics && GoalDifference(team) < 0 && GoalDifference(team) >= -Config.Endgame.ChaseMaxDeficit
            && LateGame(Config.Endgame.ChaseMinutes);

        /// <summary>La IA gana por poco y cuida el resultado.</summary>
        private bool AiProtecting(TeamState team) => !team.IsHuman && ProtectingLead(team);

        /// <summary>El bloque gestiona una ventaja corta al final. La mentalidad ofensiva elegida por la persona tiene prioridad.</summary>
        private bool ProtectingLead(TeamState team)
        {
            int difference = GoalDifference(team);
            return team.AdaptiveTactics && (!team.IsHuman || team.Mentality < Mentality.Attacking)
                && difference > 0 && difference <= Config.Endgame.ProtectMaxLead && LateGame(Config.Endgame.ProtectMinutes);
        }

        /// <summary>
        /// Al cobrar un córner o un tiro libre cercano perdiendo por uno en los últimos minutos, el arquero sube a cabecear. La IA siempre lo manda; al
        /// de la persona, solo si eligió la mentalidad más ofensiva.
        /// </summary>
        private void DecideKeeperUp(Restart r)
        {
            for (int t = 0; t < 2; t++)
            {
                TeamState team = Teams[t];
                bool wasUp = _keeperUp[t];
                bool boxBall = r.Kind == RestartKind.Corner
                               || (r.Kind == RestartKind.FreeKick && !r.Indirect
                                   && Vec2.Distance(r.Position, Pitch.GoalCenter(team.AttackDirection)) < Config.Tuning.SetPieceBoxMaxDistance);
                _keeperUp[t] = boxBall && r.Team == t && team.HasKeeper && !team.Players[0].SentOff && GoalDifference(team) == -1
                               && LateGame(Config.Endgame.KeeperUpMinutes)
                               && (team.IsHuman ? team.Mentality == Mentality.VeryAttacking : team.AdaptiveTactics);
                if (_keeperUp[t] && !wasUp)
                {
                    AddEvent(MatchEventType.KeeperUp, t, team.Players[0].Index, team.Players[0].Pos);
                }
            }
        }

        /// <summary>El arquero que subió sigue arriba mientras su equipo conserve la jugada; si la pierde, vuelve corriendo.</summary>
        private void UpdateKeeperUp(TeamState team)
        {
            if (!_keeperUp[team.Index])
            {
                return;
            }

            bool lost = (Owner != null && Owner.Team != team.Index)
                        || (Owner == null && LastToucher != null && LastToucher.Team != team.Index && !Pitch.InPenaltyArea(team.AttackDirection, Ball.Pos.Horizontal))
                        || Pitch.Progress(team.AttackDirection, Ball.Pos.X) < Config.Endgame.KeeperUpMinProgress;
            if (lost)
            {
                _keeperUp[team.Index] = false;
            }
        }

        /// <summary>Lugar del arquero que sube: el punto penal.</summary>
        private Vec2 KeeperUpSpot(TeamState team) =>
            new Vec2(team.AttackDirection * (Pitch.HalfLength - Config.Pitch.PenaltySpotDistance), 0f);

        /// <summary>Espera (con tope) a que llegue el arquero que subió antes de cobrar.</summary>
        private bool KeeperUpReady()
        {
            int t = _restart.Team;
            return !_keeperUp[t] || Teams[t].Players[0] == _taker
                   || Vec2.Distance(Teams[t].Players[0].Pos, KeeperUpSpot(Teams[t])) <= Config.Aerial.CornerInPlace;
        }

        /// <summary>Tope de espera antes de cobrar: más largo si el arquero está subiendo.</summary>
        private float SetUpWaitLimit => _keeperUp[_restart.Team] ? Config.Endgame.KeeperUpMaxWait : Config.Rules.SetUpMaxWait;

        /// <summary>El arquero está lejos de su área (subió a cabecear): vale como un jugador de campo más, sin manos.</summary>
        private bool KeeperAway(MatchPlayer keeper) =>
            FullSided && Vec2.Distance(keeper.Pos, Pitch.GoalCenter(Teams[keeper.Team].DefendedEnd)) > Config.Endgame.KeeperAwayDistance;

        /// <summary>Con el arco rival vacío y sin nadie en el camino, la IA patea desde donde esté.</summary>
        private bool EmptyNetShot(MatchPlayer p, Vec2 pos, Vec2 goal, float goalDistance)
        {
            TeamState rival = Teams[1 - p.Team];
            return FullSided && rival.HasKeeper && goalDistance <= Config.Endgame.EmptyNetRange && KeeperAway(rival.Players[0])
                   && Vec2.Distance(rival.Players[0].Pos, goal) > goalDistance * 0.5f
                   && FieldPlayerClearance(pos, goal, p.Team) > Config.Ai.ShotLaneClearance;
        }

        /// <summary>
        /// Ganando sobre la hora, en el último tercio la IA lleva el balón al banderín en lugar de buscar otro gol, salvo que tenga una ocasión clara.
        /// </summary>
        private bool RunsDownTheClock(MatchPlayer p, Vec2 pos, float goalDistance)
        {
            EndgameConfig e = Config.Endgame;
            TeamState team = Teams[p.Team];
            return AiProtecting(team) && LateGame(e.CornerFlagMinutes) && Pitch.Progress(team.AttackDirection, pos.X) >= e.CornerFlagProgress
                   && goalDistance > e.CornerFlagShootInside && !Pitch.InPenaltyArea(team.AttackDirection, pos);
        }

        /// <summary>Punto junto al banderín del lado en el que está el balón.</summary>
        private Vec2 CornerFlag(TeamState team, Vec2 pos) =>
            new Vec2(team.AttackDirection * (Pitch.HalfLength - Config.Endgame.CornerFlagInset),
                (pos.Y >= 0f ? 1f : -1f) * (Pitch.HalfWidth - Config.Endgame.CornerFlagInset));
    }
}
