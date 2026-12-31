using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    /// <summary>
    /// Movimiento sin balón (D-294): con la pelota en poder de su equipo, cada jugador busca un espacio alrededor de su puesto. Antes solo lo
    /// hacían los delanteros, y siempre para adelante; los demás se quedaban parados en su lugar del dibujo.
    /// </summary>
    public sealed partial class MatchEngine
    {
        /// <summary>Zona donde este jugador busca espacios en esta jugada, o null si le toca quedarse en su puesto.</summary>
        private SpaceRunConfig SpaceZone(MatchPlayer p, TeamState team)
        {
            OffBallConfig o = Config.OffBall;
            SpaceRunConfig zone;
            switch (p.Role)
            {
                case Position.Striker: zone = o.Striker; break;
                case Position.LeftWinger:
                case Position.RightWinger: zone = o.Winger; break;
                case Position.AttackingMidfielder: zone = o.Playmaker; break;
                case Position.LeftMidfielder:
                case Position.RightMidfielder:
                case Position.CentralMidfielder: zone = o.Midfielder; break;
                case Position.DefensiveMidfielder: zone = o.Holding; break;
                case Position.LeftBack:
                case Position.RightBack:
                    // Pasa por afuera el del lado de la pelota; el otro se queda a cubrir.
                    zone = Ball.Pos.Y * MathF.Sign(p.Anchor.Y) > -o.FullbackSideMargin ? o.Fullback : null;
                    break;
                default: return null; // los centrales cuidan la espalda
            }

            PlayerDuty duty = Tactics.Effective(p.Role, team.Duties[p.Spot], team.Style);
            if (ProtectingLead(team) && (IsLineDefender(p) || p.Role == Position.DefensiveMidfielder))
            {
                return null; // quedan para cerrar la transición, incluso con la pelota
            }

            return zone == null || zone.Ahead <= 0f || duty == PlayerDuty.Defensive || Pitch.Progress(team.AttackDirection, Ball.Pos.X) < zone.FromProgress ? null : zone;
        }

        /// <summary>
        /// El mejor espacio alrededor del puesto: el que tiene más aire, se le puede pasar desde donde está la pelota, no ocupa ya un compañero
        /// y queda más cerca del arco rival. Los que se ubican mejor lo leen mejor. Sin asignaciones de memoria.
        /// </summary>
        private Vec2 FindSpace(MatchPlayer p, TeamState team, SpaceRunConfig zone)
        {
            OffBallConfig o = Config.OffBall;
            float dir = team.AttackDirection, limit = RunLimit(team);
            float reading = o.MinReading + (1f - o.MinReading) * p.Skill(AttributeId.Positioning);
            Vec2 ball = Ball.Pos.Horizontal, way = p.Anchor - p.Pos;
            Vec2 from = way.Length > o.Reach ? p.Pos + way.Normalized * o.Reach : p.Anchor, best = from;
            float bestScore = float.MinValue, run = ShapeRun(team, p.Role);
            for (int along = -1; along <= 1; along++)
            {
                float step = along < 0 ? -zone.Drop : along * zone.Ahead * run;
                for (int side = -o.SideSteps; side <= o.SideSteps; side++)
                {
                    var spot = new Vec2(from.X + dir * step, from.Y + side * zone.Wide / o.SideSteps);
                    if (dir * spot.X > dir * limit && dir * spot.X > dir * ball.X)
                    {
                        spot.X = limit; // espera en la línea: pica cuando sale el pase
                    }

                    spot = Pitch.Clamp(spot, -Config.Tuning.SideMargin);
                    float distance = Vec2.Distance(ball, spot);
                    float open = MathF.Min(o.MaxFree, NearestOpponentDistance(spot, p.Team));
                    open -= o.LaneCost * MathUtil.Clamp01((PassLaneSlack(ball, spot, distance, p.Team) + o.LaneClearSeconds) / (o.LaneClearSeconds + o.LaneShutSeconds));
                    float score = reading * open + o.ForwardValue * dir * (spot.X - from.X) - o.RunCost * Vec2.Distance(p.Pos, spot) - CrowdCost(p, team, spot);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = spot;
                    }
                }
            }

            return best;
        }

        /// <summary>
        /// Rupturas: cuando el que lleva la pelota tiene un momento para levantar la cabeza, un compañero pica entre dos defensores a la espalda de
        /// la línea, sin pasarse de ella, y queda para el pase filtrado. De a uno por equipo y con pausa: si pican todos, nadie se ofrece al pie.
        /// </summary>
        private void UpdateBreakRuns(float dt)
        {
            for (int t = 0; t < 2; t++)
            {
                TeamState team = Teams[t];
                team.BreakTimer -= dt;
                MatchPlayer runner = team.BreakRunner;
                if (runner != null && (runner.SentOff || runner.RunOrderTimer <= 0f || runner == Owner || runner == team.Controlled))
                {
                    CancelBreak(team);
                }

                if (team.BreakTimer <= 0f && FullSided && Phase == MatchPhase.Playing && Owner != null && Owner.Team == t && !Owner.IsKeeper
                    && !ProtectingLead(team) && Pitch.Progress(team.AttackDirection, Ball.Pos.X) >= Config.OffBall.BreakFromProgress
                    && NearestOpponentDistance(Owner.Pos, t) >= Config.OffBall.BreakPasserRoom)
                {
                    TryBreakRun(team);
                }
            }
        }

        private void TryBreakRun(TeamState team)
        {
            OffBallConfig o = Config.OffBall;
            float dir = team.AttackDirection, limit = OnsideLimit(team);
            Vec2 ball = Ball.Pos.Horizontal, bestSpot = default;
            MatchPlayer runner = null;
            float bestLead = o.BreakLead;
            for (int i = team.FirstOutfield; i < team.Players.Length; i++)
            {
                MatchPlayer p = team.Players[i];
                float run = dir * (limit - p.Pos.X), pass = Vec2.Distance(ball, p.Pos);
                if (p == Owner || p.SentOff || p == team.Controlled || p == _oneTwoRunner || p.RunOrderTimer > 0f || run < o.BreakMinRun || run > o.BreakMaxRun
                    || pass < o.BreakMinPass || pass > o.BreakMaxPass || SpaceZone(p, team) == null)
                {
                    continue;
                }

                for (int side = -1; side <= 1; side++)
                {
                    var spot = new Vec2(limit + dir * o.BreakBehind, p.Pos.Y + side * o.BreakSide);
                    if (Vec2.Distance(spot, Pitch.Clamp(spot, -Config.Tuning.SideMargin)) > MathUtil.Epsilon)
                    {
                        continue;
                    }

                    float lead = FirstRivalTime(spot, p.Team) - Vec2.Distance(p.Pos, spot) / p.TopSpeed
                                 - (PassLaneSlack(ball, spot, Vec2.Distance(ball, spot), p.Team) > 0f ? o.BreakLaneCost : 0f);
                    if (lead > bestLead)
                    {
                        (bestLead, runner, bestSpot) = (lead, p, spot);
                    }
                }
            }

            if (runner == null)
            {
                return;
            }

            MatchPlayer support = FindBreakSupport(team, runner, out Vec2 supportTarget);
            if (support == null)
            {
                return;
            }

            OrderRun(runner, bestSpot, o.BreakSeconds);
            if (!team.IsHuman && Config.Rules.Offside && _rng.NextFloat() < o.BreakEarlyChance * (1f - runner.Skill(AttributeId.Positioning)))
            {
                runner.RunOrderTarget = bestSpot; // se larga antes de tiempo: si el pase sale en ese momento, es offside
            }

            team.BreakRunner = runner;
            team.BreakSupport = support;
            team.BreakSupportTarget = supportTarget;
            support.DecisionTimer = 0f;
            team.BreakTimer = o.BreakEvery * team.Difficulty.ReactionScale / MathF.Max(0.1f, team.AttackShape.Breaks);
        }

        /// <summary>Reserva una salida corta y diagonal para el mismo poseedor al que se le ofrece el pique.</summary>
        private MatchPlayer FindBreakSupport(TeamState team, MatchPlayer runner, out Vec2 target)
        {
            Vec2 origin = Owner.Pos;
            float distance = Config.Ai.SupportDistance;
            MatchPlayer support = null;
            float best = float.MinValue;
            target = default;
            for (int side = -1; side <= 1; side += 2)
            {
                // Detrás del poseedor y a un costado para formar un triángulo con la ruptura.
                Vec2 point = Pitch.Clamp(origin + new Vec2(-team.AttackDirection * distance * 0.45f, side * distance * 0.8f),
                    Config.Tuning.TargetMargin);
                float length = Vec2.Distance(origin, point);
                float lane = MathF.Min(Config.OffBall.MaxFree, LaneClearance(origin, point, team.Index));
                float room = MathF.Min(Config.OffBall.MaxFree, NearestOpponentDistance(point, team.Index));
                for (int i = team.FirstOutfield; i < team.Players.Length; i++)
                {
                    MatchPlayer candidate = team.Players[i];
                    if (candidate == Owner || candidate == runner || candidate == team.Controlled || candidate.SentOff
                        || candidate.RunOrderTimer > 0f || IsLineDefender(candidate))
                    {
                        continue;
                    }

                    float reach = Vec2.Distance(candidate.Pos, point);
                    if (reach > Config.OffBall.BreakMaxPass || length < Config.OffBall.BreakMinPass * 0.5f)
                    {
                        continue;
                    }

                    float score = lane + room * 0.5f - reach * 0.55f - CrowdCost(candidate, team, point);
                    if (score > best)
                    {
                        (best, support, target) = (score, candidate, point);
                    }
                }
            }

            return support;
        }

        private static void CancelBreak(TeamState team)
        {
            if (team.BreakRunner != null)
            {
                team.BreakRunner.RunOrderTimer = 0f;
                team.BreakRunner.DecisionTimer = 0f;
            }

            if (team.BreakSupport != null)
            {
                team.BreakSupport.DecisionTimer = 0f;
            }

            team.BreakRunner = team.BreakSupport = null;
        }

        /// <summary>Hasta dónde llega una carrera a la espalda de la defensa sin quedar en fuera de juego (vale para los dos equipos).</summary>
        private float OnsideLimit(TeamState team) => team.OffsideLine - team.AttackDirection * Config.Ai.HumanTeamOffsideMargin;

        /// <summary>
        /// Puesto de un jugador sin pasarse de la línea del fuera de juego (ni de la pelota, si va más adelante). Vale siempre, también con la pelota
        /// suelta, en poder del rival o en un saque: antes solo se miraba con la pelota propia y los delanteros se iban solos hacia el arco (D-340).
        /// </summary>
        private Vec2 OnsideSpot(MatchPlayer p, Vec2 spot)
        {
            if (!FullSided || !Config.Rules.Offside || p.IsKeeper)
            {
                return spot;
            }

            float dir = Teams[p.Team].AttackDirection;
            float limit = MathF.Max(dir * OnsideLimit(Teams[p.Team]), MathF.Max(dir * Ball.Pos.X, 0f)); // en su propio campo nadie está adelantado
            return dir * spot.X > limit ? new Vec2(dir * limit, spot.Y) : spot;
        }

        /// <summary>Está picando a la espalda de la defensa en este momento.</summary>
        private bool IsBreaking(MatchPlayer p) => p.RunOrderTimer > 0f && Teams[p.Team].BreakRunner == p;

        /// <summary>Lo que resta un punto que ya ocupa, o al que ya va, un compañero.</summary>
        private float CrowdCost(MatchPlayer p, TeamState team, Vec2 spot)
        {
            float nearest = Config.OffBall.MateSpace;
            for (int i = team.FirstOutfield; i < team.Players.Length; i++)
            {
                MatchPlayer mate = team.Players[i];
                if (mate != p && !mate.SentOff)
                {
                    nearest = MathF.Min(nearest, Vec2.Distance(mate == Owner ? mate.Pos : mate.Target, spot));
                }
            }

            return (Config.OffBall.MateSpace - nearest) * Config.OffBall.MateCost;
        }
    }
}
