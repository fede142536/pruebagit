using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    // Presión, orden al defender y carrera al arco en cancha de once (D-254 y D-255). El 3 contra 3 y la práctica conservan lo suyo.
    public sealed partial class MatchEngine
    {
        /// <summary>
        /// Metros que cuenta un jugador al elegir quién presiona: su distancia, más un extra si es de la línea de fondo y la pelota está lejos del
        /// arco propio. Así sale un volante y no se abre un hueco atrás.
        /// </summary>
        private float PressCost(MatchPlayer p, float distance, float trigger)
        {
            BlockConfig b = Config.Block;
            float cost = distance > trigger ? distance + Pitch.HalfLength : distance; // el que no llega a presionar no le quita el lugar a otro
            if (_runner && Beaten(p))
            {
                cost += Config.Duel.BeatenCost; // ya lo pasaron: que le salga el que está del lado del arco
            }

            if (!FullSided || !IsLineDefender(p) || distance <= b.LineLeaveTight
                || Vec2.Distance(Owner.Pos, Pitch.GoalCenter(Teams[p.Team].DefendedEnd)) <= b.LineLeaveZone)
            {
                return cost;
            }

            return cost + b.LineLeaveCost;
        }

        /// <summary>Velocidad del que presiona: a fondo hasta estar encima, y también si el poseedor corre.</summary>
        /// <param name="team">Equipo que presiona: en los niveles fáciles afloja antes.</param>
        /// <param name="distance">Distancia al poseedor.</param>
        /// <param name="run">Velocidad de acomodarse para la entrada.</param>
        private float PressSpeed(TeamState team, float distance, float run)
        {
            if (!FullSided)
            {
                return distance > Config.Ai.PressSprintDistance ? 1f : run;
            }

            return distance > Config.Block.PressCloseDistance / PressDrive(team) || Owner.Speed * PressDrive(team) > Owner.TopSpeed * Config.Block.PressMatchSpeed ? 1f : run;
        }

        /// <summary>Empuje de la presión según la dificultad: 1 en Profesional, mucho menos en los niveles fáciles.</summary>
        private static float PressDrive(TeamState team) => team.Difficulty.PressScale * team.Difficulty.PressScale;

        /// <summary>Intensidad con la que un equipo sale a presionar: la de su estilo y, si enfrente juega una persona en cancha de once, un extra según la dificultad.</summary>
        /// <param name="team">Equipo que defiende.</param>
        private float PressIntensity(TeamState team) => FullSided && !team.IsHuman && Teams[1 - team.Index].IsHuman
            ? MathUtil.Clamp01(team.Style.PressIntensity + Config.Block.HumanPressBoost * PressDrive(team)) : team.Style.PressIntensity;

        private bool _jumpRolled;  // ya se decidió si alguien sale a buscar al receptor de este pase
        private bool _jumpOn;
        private float _passAge;    // segundos desde el último golpeo

        /// <summary>Un golpeo nuevo: el rival todavía no decidió si sale a buscar al que va a recibir.</summary>
        private void ForgetJump()
        {
            _jumpRolled = false;
            _jumpOn = false;
            _passAge = 0f;
        }

        /// <summary>
        /// Con un pase rival en camino que ya no se puede cortar, a veces el más cercano al que va a recibir sale a buscarlo: llega con la pelota y
        /// no cuando el otro ya se dio vuelta. Se decide una vez por pase, según el estilo y la dificultad.
        /// </summary>
        private void JumpOnReceiver(TeamState team)
        {
            BlockConfig b = Config.Block;
            if (!FullSided || !_passActive || _passTeam == team.Index || _passTarget == null || _passTarget.IsKeeper || team.Chaser == null || team.Chaser.IsKeeper)
            {
                return;
            }

            if (!_jumpRolled)
            {
                _jumpRolled = true;
                _jumpOn = _rng.NextFloat() < b.ReceiverPressChance * (0.5f + PressIntensity(team)) * PressDrive(team);
            }

            if (!_jumpOn || _passAge < b.ReceiverPressDelay * team.Difficulty.ReactionScale)
            {
                return;
            }

            float arrives = InterceptTime(_passTarget, out Vec2 spot);
            if (InterceptTime(team.Chaser, out _) <= arrives)
            {
                return; // lo corta: que vaya a la pelota
            }

            MatchPlayer jumper = null;
            float best = b.ReceiverPressRange * (0.5f + PressIntensity(team)) * PressDrive(team);
            for (int i = team.FirstOutfield; i < team.Players.Length; i++)
            {
                MatchPlayer p = team.Players[i];
                float distance = Vec2.Distance(p.Pos, spot);
                if (!p.SentOff && distance < best)
                {
                    best = distance;
                    jumper = p;
                }
            }

            if (jumper != null)
            {
                team.Chaser = jumper;
                team.InterceptPoint = spot + (Pitch.GoalCenter(team.DefendedEnd) - spot).Normalized * b.ReceiverPressGap;
            }
        }

        /// <summary>Peso de la marca: más pegada cuanto más cerca de la pelota está el rival.</summary>
        private float MarkWeight(MatchPlayer marked)
        {
            float normal = Config.Ai.MarkBlend;
            return !FullSided || Owner == null
                ? normal
                : MathUtil.Lerp(Config.Block.NearMarkBlend, normal, MathUtil.Clamp01(Vec2.Distance(marked.Pos, Owner.Pos) / Config.Block.NearMarkRange));
        }

        /// <summary>
        /// Un lateral no mira de lejos el ataque por el medio: cuanto más cerca de su arco está la pelota, más se cierra al lado de su central. Solo se
        /// abre cuando la juegan por su banda (D-290).
        /// </summary>
        /// <param name="p">Jugador que defiende.</param>
        /// <param name="team">Su equipo.</param>
        /// <param name="y">Lugar a lo ancho según su puesto.</param>
        private float TuckIn(MatchPlayer p, TeamState team, float y)
        {
            if (!FullSided || p.Role != Position.LeftBack && p.Role != Position.RightBack)
            {
                return y;
            }

            BlockConfig b = Config.Block;
            float side = y >= 0f ? 1f : -1f;
            float near = MathUtil.Clamp01((b.TuckFrom - (Pitch.HalfLength - team.DefendedEnd * Ball.Pos.X)) / (b.TuckFrom - b.TuckFull));
            float away = 1f - MathUtil.Clamp01(side * Ball.Pos.Y / b.TuckOwnSide);
            return MathUtil.Lerp(y, side * b.TuckWidth + Ball.Pos.Y * b.TuckShift, near * away);
        }

        /// <summary>
        /// Repliegue: con el rival cerca del arco propio, los volantes y los de banda se paran del lado del arco y no por delante de la pelota, mirando cómo la juegan a su espalda
        /// (D-342). Los delanteros se quedan para la contra.
        /// </summary>
        /// <param name="p">Jugador que defiende.</param>
        /// <param name="team">Su equipo.</param>
        /// <param name="spot">Lugar según la formación.</param>
        private Vec2 DropBehindBall(MatchPlayer p, TeamState team, Vec2 spot)
        {
            if (!FullSided || p.IsKeeper || IsLineDefender(p) || p.Role == Position.Striker || p.ManMark != null)
            {
                return spot;
            }

            BlockConfig b = Config.Block;
            float end = team.DefendedEnd;
            float ball = Pitch.HalfLength - end * Ball.Pos.X; // metros de la línea de fondo propia
            float need = MathUtil.Clamp01((b.DropFrom - (IsWideRole(p.Role) ? b.DropWideDelay : 0f) - ball) / (b.DropFrom - b.DropFull));
            float mine = Pitch.HalfLength - end * spot.X;
            float wanted = MathF.Max(b.DropDeepest, ball - (IsWideRole(p.Role) ? b.DropWide : b.DropMiddle));
            return need <= 0f || mine <= wanted ? spot : new Vec2(end * (Pitch.HalfLength - MathUtil.Lerp(mine, wanted, need * WorkDrop(p))), spot.Y);
        }

        /// <summary>
        /// Nadie suelto cerca del arco: antes de repartir las marcas por puesto, cada rival sin la pelota en zona de gol se lo queda el defensor libre más cercano, y los de más
        /// cerca del arco se reparten primero (D-342).
        /// </summary>
        /// <param name="team">Equipo que defiende.</param>
        private void MarkTheDangerous(TeamState team)
        {
            BlockConfig b = Config.Block;
            if (!FullSided)
            {
                return;
            }

            TeamState attackers = Teams[1 - team.Index];
            for (int round = attackers.FirstOutfield; round < attackers.Players.Length; round++)
            {
                MatchPlayer threat = null;
                float nearest = b.DangerRange;
                for (int j = attackers.FirstOutfield; j < attackers.Players.Length; j++)
                {
                    MatchPlayer a = attackers.Players[j];
                    float gap = ToOwnGoal(team, a.Pos);
                    if (!a.SentOff && a != Owner && !_claimed[a.Index] && gap < nearest)
                    {
                        nearest = gap;
                        threat = a;
                    }
                }

                if (threat == null)
                {
                    return;
                }

                _claimed[threat.Index] = true;
                MatchPlayer marker = null;
                float best = b.DangerReach;
                for (int i = team.FirstOutfield; i < team.Players.Length; i++)
                {
                    MatchPlayer p = team.Players[i];
                    float gap = Vec2.Distance(p.Pos, threat.Pos) - WorkReach(p);
                    if (!p.SentOff && gap < best && p.MarkTarget == null && p.ManMark == null && p != team.Presser && p != team.Presser2 && p != team.Cover && p != team.SecondPresser
                        && !(team.IsHuman && p == team.Controlled))
                    {
                        best = gap;
                        marker = p;
                    }
                }

                if (marker != null)
                {
                    marker.MarkTarget = threat;
                    marker.MarksDanger = true;
                }
            }
        }

        /// <summary>Velocidad con la que un jugador sin la pelota vuelve a su lugar: el que quedó adelantado corre; el que ya está cerca, se acomoda.</summary>
        private float RecoverySpeed(MatchPlayer p, TeamState team, Vec2 target, float speed)
        {
            BlockConfig b = Config.Block;
            float ahead = team.AttackDirection * (p.Pos.X - target.X);
            bool passed = team.AttackDirection * (p.Pos.X - Ball.Pos.X) > b.BeatenSprint && team.DefendedEnd * Ball.Pos.X > Pitch.HalfLength - b.BeatenFrom;
            if (passed && ahead > b.BeatenSprint && p.Role != Position.Striker)
            {
                return 1f; // la pelota ya lo pasó y va hacia su arco: vuelve a fondo
            }

            if (ahead >= b.RecoverSprintDistance && !IsAttackingRole(p.Role))
            {
                return 1f;
            }

            return ahead >= b.RecoverRunDistance ? MathF.Max(speed, b.RecoverRunSpeed) : speed;
        }

        /// <summary>
        /// Nadie de campo puede cortarle el camino al arco: cada rival que está por delante llegaría tarde al punto por el que pasa.
        /// </summary>
        private bool HasClearRun(MatchPlayer p, Vec2 pos, Vec2 goal, float goalDistance)
        {
            CarryConfig c = Config.Carry;
            if (!FullSided || p.IsKeeper || goalDistance > c.RunMaxDistance)
            {
                return false;
            }

            Vec2 way = (goal - pos).Normalized;
            TeamState rivals = Teams[1 - p.Team];
            for (int i = rivals.FirstOutfield; i < rivals.Players.Length; i++)
            {
                MatchPlayer o = rivals.Players[i];
                if (o.SentOff)
                {
                    continue;
                }

                Vec2 to = o.Pos - pos;
                float along = Vec2.Dot(to, way);
                if (along <= 0f)
                {
                    continue; // ya lo pasó: que lo corra
                }

                float side = MathF.Abs(to.X * -way.Y + to.Y * way.X);
                float his = MathF.Max(0f, side - c.RunReach) / o.TopSpeed;
                if (his < along / p.TopSpeed * c.RunTimeShare)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// El que quedó solo contra el arco encara a fondo hasta tener al arquero encima o estar cerca, y ahí define: ni la para ni la toca para atrás.
        /// Devuelve si ya resolvió la jugada.
        /// </summary>
        private bool RunAtGoal(MatchPlayer p, Vec2 pos, Vec2 goal, float goalDistance)
        {
            if (!HasClearRun(p, pos, goal, goalDistance))
            {
                return false;
            }

            CarryConfig c = Config.Carry;
            TeamState rivals = Teams[1 - p.Team];
            float gap = rivals.HasKeeper ? Vec2.Distance(rivals.Players[0].Pos, pos) : float.MaxValue;
            bool keeperOut = gap <= c.KeeperClose;
            if (gap <= Config.KeeperRush.PlanGap)
            {
                PlanPastTheKeeper(p, pos, goal, goalDistance);
                if (RoundTheKeeper(p, pos, goal, out Vec2 beside))
                {
                    p.Target = beside; // le salió el arquero: lo gambetea y define con el arco libre
                    p.SpeedFactor = 1f;
                    _holder = null;
                    return true;
                }
            }

            if (goalDistance <= c.FinishDistance || keeperOut && goalDistance <= Config.Ai.ShootZoneDistance)
            {
                KickShot(p, ShotPower(goalDistance), false, float.NaN, false, keeperOut && _past == PastKeeper.Chip ? ShotStyle.Chip : ShotStyle.Normal);
                return true;
            }

            p.Target = pos + (goal - pos).Normalized * Config.Ai.DribbleLookahead;
            p.SpeedFactor = 1f;
            _holder = null;
            _commitFor = p;
            _commitLeft = 0;
            return true;
        }

        /// <summary>Cuánto más segura es una conducción por tener el camino despejado (0 con rivales cerca).</summary>
        private float OpenCarry(float free)
        {
            CarryConfig c = Config.Carry;
            return FullSided ? c.OpenBonus * MathUtil.Clamp01((free / Config.Ai.DribbleSafeDistance - c.OpenFrom) / (1f - c.OpenFrom)) : 0f;
        }

        /// <summary>Lo que se descuenta a un pase hacia atrás: más cuanto más regala y más arriba está, y menos si el que la tiene está apretado.</summary>
        /// <param name="gain">Avance del pase (negativo si va para atrás).</param>
        /// <param name="progress">Avance de la cancha donde está la pelota.</param>
        /// <param name="opponentDistance">Distancia al rival más cercano.</param>
        private float BackPassPenalty(float gain, float progress, float opponentDistance)
        {
            if (!FullSided || gain >= 0f || _restartKick)
            {
                return 0f;
            }

            CarryConfig c = Config.Carry;
            float zone = MathUtil.Clamp01((progress - c.BackPassFrom) / (c.BackPassFull - c.BackPassFrom));
            return -gain * c.BackPassCost * zone * MathUtil.Lerp(c.BackPassPressedShare, 1f, MathUtil.Clamp01(opponentDistance / c.BackPassEase));
        }

        /// <summary>
        /// Pases al espacio: a un atacante habilitado que puede picar a la espalda de la defensa y llegar antes que cualquier rival (arquero incluido).
        /// </summary>
        private void AddThroughOptions(MatchPlayer p, Vec2 origin, float noiseSigma)
        {
            if (!FullSided || p.IsKeeper || !SeesThrough(p))
            {
                return;
            }

            CarryConfig c = Config.Carry;
            AiConfig ai = Config.Ai;
            TeamState team = Teams[p.Team];
            float dir = team.AttackDirection;
            Vec2 goal = Pitch.GoalCenter(dir);
            for (int i = team.FirstOutfield; i < team.Players.Length && _optionCount < MaxOptions; i++)
            {
                MatchPlayer mate = team.Players[i];
                if (mate == p || mate.SentOff || IsLineDefender(mate) || Rules.IsOffsidePosition(dir, mate.Pos.X, origin.X, team.OffsideLine))
                {
                    continue;
                }

                Vec2 way = Vec2.Lerp(new Vec2(dir, 0f), (goal - mate.Pos).Normalized, c.ThroughInward).Normalized;
                Vec2 point = mate.Pos + way * c.ThroughAhead;
                float distance = Vec2.Distance(origin, point);
                if (dir * (point.X - origin.X) < c.ThroughMinGain || distance < c.ThroughMinDistance || distance > c.ThroughMaxDistance
                    || Vec2.Distance(point, Pitch.Clamp(point, -Config.Tuning.SideMargin)) > MathUtil.Epsilon)
                {
                    continue;
                }

                float slack = PassLaneSlack(origin, point, distance, p.Team);
                float mine = Vec2.Distance(mate.Pos, point) / mate.TopSpeed;
                float lead = FirstRivalTime(point, p.Team) - mine;
                if (slack > -c.ThroughLane || lead < c.ThroughMargin)
                {
                    continue;
                }

                float success = MathF.Pow(PassSuccess(p, origin, point, slack, lead * mate.TopSpeed), Config.Tuning.RiskBase - team.Style.Risk);
                float utility = success * Threat(dir, point) - (1f - success) * ai.LossWeight * Threat(-dir, point) + c.ThroughBonus + (IsBreaking(mate) ? Config.OffBall.BreakPassBonus : 0f)
                                + Config.Tuning.DirectnessWeight * (EffectiveDirectness(team) - 0.5f) * dir * (point.X - origin.X) / (2f * Pitch.HalfLength)
                                + _rng.NextGaussian(0f, noiseSigma);
                _options[_optionCount++] = new Option { Kind = OptionKind.Pass, Target = mate, Point = point, Utility = utility };
            }
        }

        /// <summary>Segundos que tarda en llegar a un punto el rival que antes llega (el arquero también cuenta).</summary>
        private float FirstRivalTime(Vec2 point, int team)
        {
            TeamState rivals = Teams[1 - team];
            float best = float.MaxValue;
            for (int i = 0; i < rivals.Players.Length; i++)
            {
                MatchPlayer o = rivals.Players[i];
                if (!o.SentOff)
                {
                    best = MathF.Min(best, Config.Ai.InterceptReaction + Vec2.Distance(o.Pos, point) / o.TopSpeed);
                }
            }

            return best;
        }

        /// <summary>Parte del mal toque normal que le queda a la IA cuando no tiene a nadie cerca.</summary>
        private float LoneTouchScale(MatchPlayer p) =>
            FullSided && NearestOpponentDistance(p.Pos, p.Team) > Config.Carry.AloneRange ? Config.Carry.AloneTouchScale : 1f;
    }
}
