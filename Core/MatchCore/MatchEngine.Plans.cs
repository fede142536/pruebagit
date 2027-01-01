using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    public sealed partial class MatchEngine
    {
        private enum PlayState { Attacking, Defending, Loose }


        private readonly bool[] _claimed;

        private void UpdateTeamPlans()
        {
            for (int t = 0; t < 2; t++)
            {
                TeamState team = Teams[t];
                TeamState opponents = Teams[1 - t];
                int count = 0;
                for (int i = 0; i < opponents.Players.Length; i++)
                {
                    if (!opponents.Players[i].SentOff)
                    {
                        _scratchX[count++] = opponents.Players[i].Pos.X;
                    }
                }

                // Sin fuera de juego (cancha cerrada), la "línea" es el fondo rival: nadie queda adelantado.
                team.OffsideLine = Config.Rules.Offside
                    ? Rules.OffsideLine(team.AttackDirection, _scratchX, count)
                    : team.AttackDirection * Pitch.HalfLength;
                team.Chaser = null;
                team.Presser = null;
                team.Presser2 = null;
                team.Cover = null;
                team.SupportCount = 0;
                for (int i = 0; i < team.Players.Length; i++)
                {
                    team.Players[i].MarkTarget = null;
                    team.Players[i].MarksDanger = false;
                }
            }

            WatchRunner();
            int ownerTeam = Owner != null ? Owner.Team : -1;
            bool boxOn = BoxStillOn();
            for (int t = 0; t < 2; t++)
            {
                PlayState state = ownerTeam == t ? PlayState.Attacking : (ownerTeam == -1 ? PlayState.Loose : PlayState.Defending);
                for (int i = 0; i < Teams[t].Players.Length; i++)
                {
                    MatchPlayer p = Teams[t].Players[i];
                    p.Anchor = boxOn && TryHoldSpot(p, out Vec2 held) ? held : OnsideSpot(p, ComputeAnchor(p, state));
                }
            }

            if (Owner != null)
            {
                PlanAttack(Teams[ownerTeam]);
                PlanDefense(Teams[1 - ownerTeam]);
                PlanDefensiveLine(Teams[1 - ownerTeam]);
            }
            else
            {
                PlanLoose(Teams[0]);
                PlanLoose(Teams[1]);
            }
        }

        private Vec2 ComputeAnchor(MatchPlayer p, PlayState state)
        {
            AiConfig ai = Config.Ai;
            TeamState team = Teams[p.Team];
            TeamStyle style = team.Style;
            FormationSlot slot = SlotFor(team, p, state); // doble dibujo: con balón y sin balón
            float dir = team.AttackDirection;

            float ballProgress = Pitch.Progress(dir, Ball.Pos.X);
            float x = slot.X + (ballProgress - 0.5f) * ai.BallShiftX;
            x += state == PlayState.Attacking ? ai.PossessionAdvance : (state == PlayState.Defending ? -ai.DefendRetreat : 0f);
            bool defending = state == PlayState.Defending;
            x += (MathUtil.Clamp01(style.LineHeight + (defending ? team.DefendShape.LineHeight : 0f)) - 0.5f) * ai.LineHeightEffect;
            x += AiChasing(team) ? Config.Endgame.ChaseAdvance : 0f; // sobre la hora se van todos arriba
            x += (ballProgress - x) * MathUtil.Clamp01(style.Compactness + (defending ? team.DefendShape.Compactness : 0f)) * ai.CompactnessEffect;
            PlayerDuty duty = Tactics.Effective(p.Role, team.Duties[p.Spot], style);
            x += DutyAdvance(duty, state) + ShapeAdvance(team, slot.Role, state);
            x = MathUtil.Clamp(x, Config.Tuning.AnchorMinX, Config.Tuning.AnchorMaxX);

            float width = state == PlayState.Attacking
                ? Config.Tuning.AttackWidthBase + Config.Tuning.AttackWidthStyle * MathUtil.Clamp01(style.Width + team.AttackShape.Width)
                : Config.Tuning.DefendWidthBase + Config.Tuning.DefendWidthStyle * style.Width;
            float y = slot.Y * dir * Pitch.HalfWidth * Config.Tuning.AnchorWidthUse * width * DutyWidth(duty, state) * ShapeWidth(team, slot.Role, state);
            y = MathUtil.Clamp(y, -Pitch.HalfWidth + Config.Tuning.SideMargin, Pitch.HalfWidth - Config.Tuning.SideMargin);
            y += (Ball.Pos.Y - y) * (state == PlayState.Defending && FullSided ? Config.Block.BallShiftY : ai.BallShiftY) * (state == PlayState.Loose ? Config.Tuning.LooseShiftFactor : 1f);

            if (state == PlayState.Defending || state == PlayState.Loose && LastToucher != null && LastToucher.Team != p.Team)
            {
                y = TuckIn(p, team, y); // también mientras viaja un pase del rival
            }

            if (state == PlayState.Defending && team.WingGuard != 0)
            {
                // La derecha del rival, que ataca al revés que este equipo, está en +Y por su sentido (ver RightSide).
                bool protectsCentre = p.Role == Position.CenterBack || p.Role == Position.DefensiveMidfielder;
                float extra = protectsCentre ? 0f : team.WingGuard * dir * ai.WingGuardShift;
                y = MathUtil.Clamp(y + extra, -Pitch.HalfWidth + Config.Tuning.SideMargin, Pitch.HalfWidth - Config.Tuning.SideMargin);
            }

            else if (state == PlayState.Defending && FacesHuman(team) && PlayersPerTeam >= ai.WingGuardMinPlayers)
            {
                // Si insiste por dentro, achicar el bloque. Un cambio de frente lo vuelve a abrir.
                float[] attacks = Teams[1 - team.Index].RecentAttack;
                float total = attacks[LeftZone] + attacks[CentreZone] + attacks[RightZone];
                if (total >= ai.WingGuardMinSeconds && total > 0f)
                {
                    float focus = MathUtil.Clamp01((attacks[CentreZone] / total - ai.WingGuardOn) /
                        MathF.Max(0.01f, 1f - ai.WingGuardOn));
                    float central = 1f - MathUtil.Clamp01(MathF.Abs(Ball.Pos.Y) / MathF.Max(0.01f, ai.AttackZoneWing * Pitch.HalfWidth));
                    float squeeze = MathF.Min(MathF.Abs(y), ai.WingGuardShift * MathF.Abs(y) / Pitch.HalfWidth);
                    y -= MathF.Sign(y) * squeeze * focus * central;
                }
            }

            if (ProtectingLead(team) && !p.IsKeeper)
            {
                // Prioriza cerrar el pasillo central y dejar a la última línea detrás de la pelota.
                if (defending) y *= 0.86f;
                if (defending || IsLineDefender(p) || p.Role == Position.DefensiveMidfielder)
                    x = MathF.Max(Config.Tuning.AnchorMinX, x - 0.025f);
            }

            var anchor = new Vec2(dir * MathUtil.Lerp(-Pitch.HalfLength, Pitch.HalfLength, x), y);
            if (state == PlayState.Defending || state == PlayState.Loose && LastToucher != null && LastToucher.Team != p.Team)
            {
                anchor = DropBehindBall(p, team, anchor);
            }

            float pull = DutyBallPull(duty, state);
            return pull > 0f ? Vec2.Lerp(anchor, Ball.Pos.Horizontal, pull) : anchor;
        }

        /// <summary>Cuánto adelanta (o atrasa) el rol su posición, en fracción del largo del campo.</summary>
        private float DutyAdvance(PlayerDuty duty, PlayState state)
        {
            RoleConfig r = Config.Roles;
            bool attacking = state == PlayState.Attacking;
            switch (duty)
            {
                case PlayerDuty.Defensive: return attacking ? -r.DefensiveHold : 0f;
                case PlayerDuty.WingBack: return attacking ? r.WingBackAdvance : 0f;
                case PlayerDuty.BallWinner: return attacking ? -r.BallWinnerHold : 0f;
                case PlayerDuty.BoxToBox: return attacking ? r.BoxToBoxAdvance : 0f;
                case PlayerDuty.TargetMan: return attacking ? -r.TargetManDrop : 0f;
                case PlayerDuty.Runner: return attacking ? r.RunnerAdvance : 0f;
                default: return 0f;
            }
        }

        /// <summary>Factor de apertura del rol (1 = la de su puesto).</summary>
        private float DutyWidth(PlayerDuty duty, PlayState state)
        {
            RoleConfig r = Config.Roles;
            switch (duty)
            {
                case PlayerDuty.Defensive: return r.DefensiveWidth;
                case PlayerDuty.WingBack: return state == PlayState.Attacking ? r.WingBackWidth : 1f;
                case PlayerDuty.TargetMan: return r.TargetManWidth;
                default: return 1f;
            }
        }

        /// <summary>Cuánto se acerca el rol al balón (0 = nada): el recuperador al defender, el organizador al atacar.</summary>
        private float DutyBallPull(PlayerDuty duty, PlayState state)
        {
            RoleConfig r = Config.Roles;
            if (duty == PlayerDuty.BallWinner && state == PlayState.Defending)
            {
                return r.BallWinnerPull;
            }

            return duty == PlayerDuty.Playmaker && state == PlayState.Attacking ? r.PlaymakerPull : 0f;
        }

        private void PlanAttack(TeamState team)
        {
            AiConfig ai = Config.Ai;
            Vec2 ownerPos = Owner.Pos;
            int wanted = Math.Min(ai.SupportCount, team.Support.Length);
            for (int k = 0; k < wanted; k++)
            {
                MatchPlayer best = null;
                float bestDistance = float.MaxValue;
                for (int i = team.FirstOutfield; i < team.Players.Length; i++)
                {
                    MatchPlayer p = team.Players[i];
                    if (p == Owner || p.SentOff || p == team.Controlled || p == team.BreakRunner
                        || p == team.BreakSupport || p.RunOrderTimer > 0f || IsInSupport(team, p))
                    {
                        continue;
                    }

                    float d = Vec2.Distance(p.Pos, ownerPos);
                    if (d < bestDistance)
                    {
                        bestDistance = d;
                        best = p;
                    }
                }

                if (best == null)
                {
                    break;
                }

                team.Support[team.SupportCount++] = best;
            }
        }

        private static bool IsInSupport(TeamState team, MatchPlayer p)
        {
            for (int i = 0; i < team.SupportCount; i++)
            {
                if (team.Support[i] == p)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsLineDefender(MatchPlayer p) =>
            p.Role == Position.CenterBack || p.Role == Position.LeftBack || p.Role == Position.RightBack;

        /// <summary>
        /// Fija la profundidad común de la línea defensiva: el promedio de las anclas de los zagueros, más arriba si el poseedor
        /// está presionado y más abajo si tiene tiempo, sin pasar nunca del balón; el escalonado lo aplica cada defensor.
        /// </summary>
        private void PlanDefensiveLine(TeamState team)
        {
            AiConfig ai = Config.Ai;
            team.DefLineActive = false;
            if (!team.HasKeeper || ai.DefLineWeight <= 0f)
            {
                return;
            }

            float dir = team.AttackDirection;
            float sum = 0f;
            int count = 0;
            for (int i = team.FirstOutfield; i < team.Players.Length; i++)
            {
                MatchPlayer p = team.Players[i];
                if (!p.SentOff && IsLineDefender(p))
                {
                    sum += dir * p.Anchor.X;
                    count++;
                }
            }

            if (count < 2)
            {
                return;
            }

            float depth = sum / count;
            depth += team.Presser != null && Vec2.Distance(team.Presser.Pos, Owner.Pos) <= ai.PressSprintDistance ? ai.DefLineStepUp : -ai.DefLineDrop;
            depth += team.Style.OffsideTrap ? ai.OffsideTrapStep : 0f;
            depth = MathF.Min(depth, dir * Ball.Pos.X - ai.DefLineBallMargin);
            team.DefLineDepth = depth;
            team.DefLineActive = true;
        }

        /// <summary>Alinea el objetivo de un zaguero con la línea común; el lado contrario al balón queda más atrás.</summary>
        private Vec2 AlignToDefensiveLine(MatchPlayer p, TeamState team, Vec2 target)
        {
            AiConfig ai = Config.Ai;
            float dir = team.AttackDirection;
            float side = MathUtil.Clamp01(MathF.Abs(p.Anchor.Y - Ball.Pos.Y) / (Pitch.HalfWidth * 2f * ai.DefLineStaggerSpan));
            float lineDepth = team.DefLineDepth - ai.DefLineStagger * side;
            float depth = MathUtil.Lerp(dir * target.X, lineDepth, ai.DefLineWeight);
            return new Vec2(dir * depth, target.Y);
        }

        private void PlanDefense(TeamState team)
        {
            AiConfig ai = Config.Ai;
            float intensity = PressIntensity(team);
            float trigger = ai.PressTrigger * (0.5f + intensity) * team.Difficulty.PressScale;
            bool counterPress = team.CounterPressTimer > 0f && (team.IsHuman || !FullSided || team.Pressing != PressLevel.Low);
            if (ProtectingLead(team))
                trigger *= 0.8f; // presión cercana; el resto conserva la estructura

            if (counterPress)
            {
                trigger *= ai.CounterPressTriggerScale; // el bloque bajo prefiere replegarse; la presión alta disputa la pérdida
            }
            MatchPlayer first = null, second = null;
            float firstDistance = float.MaxValue, secondDistance = float.MaxValue;
            float firstCost = float.MaxValue, secondCost = float.MaxValue;
            for (int i = team.FirstOutfield; i < team.Players.Length; i++)
            {
                MatchPlayer p = team.Players[i];
                if (p.SentOff || p.ManMark != null || p == team.Controlled || p == team.SecondPresser)
                {
                    continue;
                }

                float d = Vec2.Distance(p.Pos, Owner.Pos);
                float cost = PressCost(p, d, trigger);
                if (cost < firstCost)
                {
                    second = first;
                    secondDistance = firstDistance;
                    secondCost = firstCost;
                    first = p;
                    firstDistance = d;
                    firstCost = cost;
                }
                else if (cost < secondCost)
                {
                    second = p;
                    secondDistance = d;
                    secondCost = cost;
                }
            }

            if (first != null && firstDistance <= trigger && !BallInHands)
            {
                team.Presser = first;
            }

            if (second != null && !BallInHands && (counterPress || intensity >= Config.Tuning.PressSecondIntensity) && secondDistance <= trigger * Config.Tuning.PressSecondFactor)
            {
                team.Presser2 = second;
            }

            team.Cover = !team.HasKeeper ? PickGoalGuard(team) : team.Presser != null ? PickCover(team) : null;

            for (int i = 0; i < _claimed.Length; i++)
            {
                _claimed[i] = false;
            }

            ApplyManMarks(team);
            MarkTheDangerous(team);

            TeamState attackers = Teams[1 - team.Index];
            for (int i = team.FirstOutfield; i < team.Players.Length; i++)
            {
                MatchPlayer p = team.Players[i];
                if (p.SentOff || p == team.Presser || p == team.Presser2 || p == team.Cover || p.MarkTarget != null)
                {
                    continue;
                }

                MatchPlayer mark = null;
                float best = ai.MarkRadius;
                for (int j = attackers.FirstOutfield; j < attackers.Players.Length; j++)
                {
                    MatchPlayer a = attackers.Players[j];
                    if (a.SentOff || a == Owner || _claimed[a.Index])
                    {
                        continue;
                    }

                    float d = Vec2.Distance(p.Anchor, a.Pos);
                    if (d < best)
                    {
                        best = d;
                        mark = a;
                    }
                }

                if (mark != null)
                {
                    _claimed[mark.Index] = true;
                    p.MarkTarget = mark;
                }
            }
        }

        /// <summary>Punto por detrás del que presiona, en la línea entre el poseedor y la portería propia.</summary>
        private Vec2 CoverPoint(TeamState team)
        {
            Vec2 goal = Pitch.GoalCenter(team.DefendedEnd);
            return Owner.Pos + (goal - Owner.Pos).Normalized * Config.Ai.CoverDepth;
        }

        /// <summary>
        /// Sin arquero (3 contra 3 de potrero) el que cubre es el «cierre»: el jugador más cercano al arco propio que no
        /// presiona. Nadie usa las manos, así que su trabajo es tapar la línea de remate entre el balón y el arco.
        /// </summary>
        private MatchPlayer PickGoalGuard(TeamState team)
        {
            Vec2 goal = Pitch.GoalCenter(team.DefendedEnd);
            MatchPlayer best = null;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < team.Players.Length; i++)
            {
                MatchPlayer p = team.Players[i];
                if (p.SentOff || p == team.Presser || p == team.Presser2 || p == team.SecondPresser)
                {
                    continue;
                }

                float d = Vec2.Distance(p.Pos, goal);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = p;
                }
            }

            return best;
        }

        /// <summary>Punto del cierre sin arquero: sobre la línea balón-arco, más adelantado cuanto más lejos está el balón.</summary>
        private Vec2 GoalCoverPoint(TeamState team)
        {
            AiConfig ai = Config.Ai;
            Vec2 goal = Pitch.GoalCenter(team.DefendedEnd);
            Vec2 ball = Ball.Pos.Horizontal;
            float depth = MathUtil.Clamp(Vec2.Distance(ball, goal) * ai.GoalCoverShare, ai.GoalCoverMinDepth, ai.GoalCoverMaxDepth);
            return goal + (ball - goal).Normalized * depth;
        }

        /// <summary>Elige al compañero más cercano al punto de cobertura (si hay uno a distancia razonable).</summary>
        private MatchPlayer PickCover(TeamState team)
        {
            Vec2 point = CoverPoint(team);
            MatchPlayer best = null;
            float bestDistance = Config.Ai.CoverRadius;
            for (int i = team.FirstOutfield; i < team.Players.Length; i++)
            {
                MatchPlayer p = team.Players[i];
                if (p.SentOff || p == team.Controlled || p == team.SecondPresser || p == team.Presser || p == team.Presser2 || _runner && Beaten(p))
                {
                    continue; // cubre uno que esté del lado del arco
                }

                float d = Vec2.Distance(p.Pos, point);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = p;
                }
            }

            return best;
        }

        /// <summary>
        /// Punto de contención: entre el poseedor (un instante por delante) y la portería propia. Así el defensor le cierra el
        /// camino en lugar de perseguirlo por detrás.
        /// </summary>
        private Vec2 ContainPoint(MatchPlayer defender, float lead)
        {
            Vec2 carrier = Owner.Pos + Owner.Velocity * lead;
            Vec2 goal = Pitch.GoalCenter(Teams[defender.Team].DefendedEnd);
            Vec2 goalDir = (goal - carrier).Normalized;
            Vec2 contain = carrier + goalDir * Config.Ai.ContainDistance;

            // Si está detrás del poseedor y casi en su línea, lo rodea por el costado en lugar de chocar contra su espalda.
            Vec2 rel = defender.Pos - carrier;
            float along = Vec2.Dot(rel, goalDir);
            var side = new Vec2(-goalDir.Y, goalDir.X);
            float lateral = Vec2.Dot(rel, side);
            if (along < 0f && MathF.Abs(lateral) < Config.Ai.ContainDistance)
            {
                float sign = lateral >= 0f ? 1f : -1f;
                return carrier + side * (sign * Config.Ai.ContainDistance) + goalDir * Config.Ai.ContainDistance;
            }

            return contain;
        }

        /// <summary>La IA solo entra de frente o de costado y si la jugada lo merece; un equipo que presiona mucho arriesga más.</summary>
        private bool AiShouldTackle(MatchPlayer p, TeamState team)
        {
            AiConfig ai = Config.Ai;
            if (Vec2.Distance(p.Pos, Owner.Pos) > ai.TackleEngageDistance)
            {
                return false;
            }

            if (StandsUpTo(p))
            {
                return true;
            }

            float threshold = ai.TackleChanceThreshold - ai.TackleThresholdPressSpread * 2f * (team.Style.PressIntensity - 0.5f);
            float chance = ContextTackleChance(p, Owner, out bool fromBehind) + CrowdBonus();
            return !fromBehind && chance >= threshold; // por detrás no entra: es falta fácil y casi nunca gana el balón
        }

        private void PlanLoose(TeamState team)
        {
            AiConfig ai = Config.Ai;
            bool ballInOwnArea = Pitch.InPenaltyArea(team.DefendedEnd, Ball.Pos.Horizontal) && Ball.Vel.HorizontalLength < Config.Tuning.KeeperChaseMaxBallSpeed;
            MatchPlayer best = null;
            float bestTime = float.MaxValue;
            Vec2 bestPoint = Ball.Pos.Horizontal;
            for (int i = ballInOwnArea ? 0 : team.FirstOutfield; i < team.Players.Length; i++)
            {
                MatchPlayer p = team.Players[i];
                if (p.SentOff)
                {
                    continue;
                }

                float time = InterceptTime(p, out Vec2 point);
                if (_passActive && _passTeam == team.Index && p == _passTarget)
                {
                    time -= ai.ReceiverBonus;
                }

                if (time < bestTime)
                {
                    bestTime = time;
                    best = p;
                    bestPoint = point;
                }
            }

            team.Chaser = best;
            team.InterceptPoint = bestPoint;
            JumpOnReceiver(team);
        }

        /// <summary>
        /// Cuándo y dónde puede llegar el jugador a un balón al que ya no se le puede quitar el control a distancia. Si el balón vuela, cuenta desde que baja a la altura de
        /// control (no se puede jugar por encima de su cabeza), y después del pique conserva parte de la velocidad: así el defensor corre hacia donde el balón estará y no hacia
        /// donde está ahora (que lo hacía pasar de largo y dejaba solo al delantero).
        /// </summary>
        private float InterceptTime(MatchPlayer p, out Vec2 point)
        {
            AiConfig ai = Config.Ai;
            float runSpeed = p.TopSpeed * Config.Tuning.InterceptPlayerSpeed;
            BallPath path = PredictBall();
            point = path.Start;
            for (float t = ai.InterceptStep; t <= ai.InterceptHorizon; t += ai.InterceptStep)
            {
                point = path.At(t);
                if (t >= path.PlayableFrom && Vec2.Distance(p.Pos, point) / runSpeed <= t)
                {
                    return t;
                }
            }

            return ai.InterceptHorizon + Vec2.Distance(p.Pos, point) / runSpeed;
        }

        /// <summary>Camino que va a hacer el balón si nadie lo toca: vuelo recto hasta que cae y después rueda frenándose.</summary>
        private struct BallPath
        {
            public Vec2 Start, Velocity, Direction, Landing;
            public bool Airborne;
            public float LandTime, PlayableFrom, GroundSpeed, Decel, StopTime;

            public Vec2 At(float t)
            {
                if (Airborne && t <= LandTime)
                {
                    float share = t / LandTime;
                    return Start + Velocity * t + (Landing - Start - Velocity * LandTime) * (share * share);
                }

                float tt = MathF.Min(t - (Airborne ? LandTime : 0f), StopTime);
                return (Airborne ? Landing : Start) + Direction * (GroundSpeed * tt - 0.5f * Decel * tt * tt);
            }

            public float SpeedAt(float t) => Airborne && t <= LandTime ? Velocity.Length : MathF.Max(0f, GroundSpeed - Decel * (t - (Airborne ? LandTime : 0f)));
        }

        private BallPath PredictBall()
        {
            Vec2 velocity = Ball.Vel.Horizontal;
            float speed = velocity.Length;
            var path = new BallPath
            {
                Start = Ball.Pos.Horizontal, Velocity = velocity, Direction = velocity.Normalized, Landing = Ball.Pos.Horizontal, GroundSpeed = speed,
                Decel = Config.Ball.RollDeceleration
            };
            path.Airborne = PredictLanding(out path.Landing, out path.LandTime);
            if (path.Airborne)
            {
                float g = Config.Ball.Gravity;
                float over = Ball.Pos.Z - Config.Player.ControlMaxHeight;
                if (over > 0f || Ball.Vel.Z > 0f)
                {
                    float discriminant = Ball.Vel.Z * Ball.Vel.Z + 2f * g * over;
                    path.PlayableFrom = discriminant > 0f ? MathF.Max(0f, (Ball.Vel.Z + MathF.Sqrt(discriminant)) / g) : path.LandTime;
                    path.PlayableFrom = MathF.Min(path.PlayableFrom, path.LandTime);
                }

                float down = MathF.Max(0f, g * path.LandTime - Ball.Vel.Z);
                path.GroundSpeed = speed * Config.Ball.HorizontalRetention(down);
            }

            path.StopTime = path.GroundSpeed / path.Decel;
            return path;
        }

        private void RunPlayerAi(float dt)
        {
            float interval = Config.Ai.DecisionInterval;
            for (int i = 0; i < Players.Length; i++)
            {
                MatchPlayer p = Players[i];
                if (p.SentOff)
                {
                    continue;
                }

                TeamState team = Teams[p.Team];
                if (_shootout != null && !p.IsKeeper)
                {
                    p.Target = p.Pos; // en la tanda, mientras vuela el penal, solo se mueven los arqueros
                    p.SpeedFactor = 0f;
                    continue;
                }

                bool human = team.IsHuman && team.Controlled == p;
                if (human && !(Owner == p && p.IsKeeper && KeeperHolding(p)))
                {
                    p.HoldTime = 0f;
                    continue;
                }

                if (Owner == p)
                {
                    if (p.IsKeeper && KeeperHolding(p))
                    {
                        p.HoldTime += dt; // corre desde que la agarra, también mientras se levanta
                        if (p.HoldTime >= Config.KeeperBall.HoldSeconds * Pace && p.ActionTimer <= 0f)
                        {
                            p.HoldTime = 0f; // un arquero no se queda con el balón en las manos para siempre: lo juega largo a un compañero libre o lo despeja
                            MatchPlayer outlet = KeeperDistributionTarget(p);
                            if (outlet != null)
                            {
                                KickPass(p, PassTargetPoint(Ball.Pos.Horizontal, outlet), outlet, true, false, float.MaxValue, 1f, true);
                                continue;
                            }

                            KickCross(p, ClearanceTarget(p, Ball.Pos.Horizontal, team.AttackDirection), false, 0f, KickKind.Clearance);
                            continue;
                        }
                    }

                    if (human)
                    {
                        continue; // el arquero del usuario decide él mismo hasta agotar el tiempo de retención
                    }

                    p.OwnerTimer -= dt;
                    if (!StillSettling(p, dt) && p.ActionTimer <= 0f && p.OwnerTimer <= 0f)
                    {
                        p.OwnerTimer = Config.Ai.OwnerDecisionInterval * team.Difficulty.ReactionScale * FatigueReaction(p) * TempoScale(team);
                        OwnerDecide(p);
                    }

                    continue;
                }

                p.HoldTime = 0f;
                p.DecisionTimer -= dt;
                bool urgent = p.IsKeeper && (_shotLive || RushOrdered(team));
                if (p.DecisionTimer > 0f && !urgent)
                {
                    continue;
                }

                float jitter = 0.9f + 0.02f * (p.Index % PlayersPerTeam);
                float pause = FullSided && Owner != null && (p == team.Presser || p == team.Presser2) ? MathF.Min(interval, Config.Duel.ReactionSeconds) : interval;
                p.DecisionTimer = pause * team.Difficulty.ReactionScale * jitter * FatigueReaction(p);
                DecideOffBall(p, team);
            }
        }

        private void DecideOffBall(MatchPlayer p, TeamState team)
        {
            AiConfig ai = Config.Ai;
            PlayerConfig pc = Config.Player;
            p.WantsTackle = false;
            if (p.IsKeeper)
            {
                DecideKeeper(p, team);
                return;
            }

            if (AttackCross(p, team))
            {
                return;
            }

            if (p.RunOrderTimer > 0f && (Owner != null ? Owner.Team == p.Team : p != team.Chaser && LastToucher != null && LastToucher.Team == p.Team))
            {
                p.Target = p.RunOrderTarget; // carrera pedida por la persona (desmarque): va a la espalda de la defensa a toda velocidad
                p.SpeedFactor = 1f;
                return;
            }

            float dir = team.AttackDirection;
            float run = 0.5f * (1f + pc.JogFraction);
            Vec2 target = p.Anchor;
            float speed = pc.JogFraction;
            int ownerTeam = Owner != null ? Owner.Team : -1;
            bool positional = true; // false si el jugador tiene una tarea urgente (presionar, apoyar, perseguir)

            if (ownerTeam == p.Team)
            {
                if (AttackBox(p, team, true))
                {
                    return;
                }

                if (p == team.BreakSupport && team.BreakRunner != null && IsBreaking(team.BreakRunner))
                {
                    target = team.BreakSupportTarget;
                    speed = run;
                    positional = false;
                }
                else if (IsInSupport(team, p))
                {
                    target = SupportPosition(p, team);
                    speed = run;
                    positional = false;
                }
                else if (FullSided)
                {
                    SpaceRunConfig zone = SpaceZone(p, team);
                    if (zone != null)
                    {
                        target = FindSpace(p, team, zone); // se ofrece en el hueco libre más cercano a su puesto
                        speed = Vec2.Distance(p.Pos, target) > Config.OffBall.SprintDistance ? 1f : run;
                        positional = false;
                    }
                }
                else if (IsAttackingRole(p.Role) && Pitch.Progress(dir, Ball.Pos.X) > 0.35f)
                {
                    target = RunIntoSpace(p, dir); // se desmarca hacia el hueco más libre
                    speed = run;
                    positional = false;
                }

                float limit = RunLimit(team);
                if (dir * target.X > dir * limit && dir * target.X > dir * Ball.Pos.X)
                {
                    target.X = limit;
                }
            }
            else if (ownerTeam >= 0)
            {
                if (p == team.SecondPresser)
                {
                    return; // sale por la segunda marca de la persona: lo dirige SecondPress en cada paso
                }

                if (p == team.Presser || p == team.Presser2)
                {
                    // Contiene a distancia y solo se lanza a por el balón cuando la entrada tiene buenas opciones.
                    float distance = Vec2.Distance(p.Pos, Owner.Pos);
                    speed = PressSpeed(team, distance, run);
                    p.WantsTackle = AiShouldTackle(p, team);
                    target = p.WantsTackle || p == team.Presser2 && !(_runner && Beaten(p))
                        ? Owner.Pos + Owner.Velocity * Config.Tuning.PresserLeadTime
                        : ContainPoint(p, Config.Tuning.PresserLeadTime);
                    positional = false;
                }
                else if (JoinsIn(p, team))
                {
                    p.WantsTackle = true;
                    target = Owner.Pos + Owner.Velocity * Config.Tuning.PresserLeadTime;
                    speed = run;
                    positional = false;
                }
                else if (p == team.Cover)
                {
                    target = team.HasKeeper ? CoverPoint(team) : GoalCoverPoint(team);
                    speed = _runner ? 1f : run;
                    positional = false;
                }
                else if (p.MarkTarget != null)
                {
                    Vec2 mark = p.MarkTarget.Pos;
                    Vec2 goal = Pitch.GoalCenter(team.DefendedEnd);
                    // Del lado del arco y, si su rival está cerca del balón, también sobre la línea de pase: así le corta la entrega en vez de mirarlo.
                    float laneWeight = ai.MarkLaneShare * (1f - MathUtil.Clamp01(Vec2.Distance(mark, Owner.Pos) / ai.MarkLaneRange));
                    Vec2 markDirection = Vec2.Lerp((goal - mark).Normalized, (Owner.Pos - mark).Normalized, laneWeight).Normalized;
                    Vec2 goalSide = mark + markDirection * ai.MarkDistance;
                    target = Vec2.Lerp(p.Anchor, goalSide, p.MarkTarget == p.ManMark ? ai.ManMarkBlend : MarkWeight(p.MarkTarget));
                    if (p.MarkTarget == p.ManMark)
                    {
                        speed = Vec2.Distance(p.Pos, mark) > ai.ManMarkSprintDistance ? 1f : run; // marca personal: no lo pierde de vista
                    }
                    else if (p.MarksDanger)
                    {
                        target = Vec2.Lerp(p.Anchor, goalSide, Config.Block.DangerMark); // rival suelto en zona de gol: lo toma y no lo deja recibir solo
                        speed = Vec2.Distance(p.Pos, target) > Config.BoxPlay.HoldMarkSprint ? 1f : run;
                        positional = false;
                    }
                    else if (_boxHold > 0f && Pitch.InPenaltyArea(team.DefendedEnd, mark))
                    {
                        target = Vec2.Lerp(p.Anchor, goalSide, Config.BoxPlay.HoldMark); // segunda jugada de un córner: nadie queda suelto en el área
                        speed = Vec2.Distance(p.Pos, target) > Config.BoxPlay.HoldMarkSprint ? 1f : run;
                        positional = false;
                    }
                }

                if (team.DefLineActive && positional && p.ManMark == null && IsLineDefender(p))
                {
                    target = AlignToDefensiveLine(p, team, target);
                }
            }
            else if (AttackBox(p, team, false))
            {
                return;
            }
            else if (p == team.Chaser)
            {
                target = team.InterceptPoint;
                speed = 1f;
                positional = false;
            }
            else if (ownerTeam < 0 && p.ManMark != null && LastToucher != null && LastToucher.Team != p.Team)
            {
                target = ManMarkSpot(p); // el rival está moviendo la pelota: sigue a su hombre
                speed = Vec2.Distance(p.Pos, target) > ai.ManMarkSprintDistance ? 1f : run;
                positional = false;
            }
            else if (ownerTeam < 0 && !team.HasKeeper && team.DefendedEnd * Ball.Pos.X > 0f && p == PickGoalGuard(team))
            {
                target = GoalCoverPoint(team); // balón suelto en campo propio: el cierre no deja el arco vacío
                speed = run;
                positional = false;
            }
            else if (p.TaskTimer > 0f)
            {
                return; // el pase está en viaje: sigue su carrera
            }

            bool hurry = positional && ownerTeam >= 0 && ownerTeam != p.Team && CloseDown(p, team, ref target);
            hurry |= ownerTeam >= 0 && ownerTeam != p.Team && BallInHands && GiveKeeperRoom(p, ref target);
            target = Pitch.Clamp(target, Config.Tuning.TargetMargin);
            if (hurry)
            {
                speed = 1f;
            }
            else if (positional)
            {
                // Un jugador que solo mantiene su posición no corre sin parar: si ya está cerca se queda quieto y,
                // si está a poca distancia, camina.
                float away = Vec2.Distance(p.Pos, target);
                int with = ownerTeam >= 0 ? ownerTeam : LastToucher != null ? LastToucher.Team : -1;
                bool ordered = FullSided && with >= 0 && with != p.Team; // sin la pelota, el bloque se cierra: no se vuelve caminando
                if (away < (ordered ? Config.Block.HoldRadius : ai.HoldRadius))
                {
                    target = p.Pos;
                    speed = 0f;
                }
                else if (away < (ordered ? Config.Block.WalkDistance : ai.WalkDistance))
                {
                    speed = MathF.Min(speed, ai.WalkFraction);
                }
                else if (ordered)
                {
                    speed = RecoverySpeed(p, team, target, speed);
                }
            }

            p.TaskTimer = positional || ownerTeam < 0 ? 0f : ai.TaskMemory;
            p.Target = target;
            p.SpeedFactor = Pacing(p, ownerTeam == p.Team ? speed : positional ? WorkSpeed(p, speed) : MathF.Max(speed, WorkSpeed(p, speed)));
        }

        private static bool IsAttackingRole(Position role) =>
            role == Position.Striker || role == Position.LeftWinger || role == Position.RightWinger || role == Position.AttackingMidfielder;

        private Vec2 SupportPosition(MatchPlayer p, TeamState team)
        {
            AiConfig ai = Config.Ai;
            Vec2 ownerPos = Owner.Pos;
            float dir = team.AttackDirection;
            Vec2 best = p.Anchor;
            float bestScore = float.MinValue;
            for (int k = 0; k < ai.SupportCandidates; k++)
            {
                Vec2 candidate = k == 0
                    ? p.Anchor
                    : p.Anchor + Vec2.FromAngle(k * 2f * MathF.PI / ai.SupportCandidates) * ai.SupportSearchRadius;
                candidate = Pitch.Clamp(candidate, Config.Tuning.TargetMargin);

                float open = MathF.Min(10f, NearestOpponentDistance(candidate, p.Team));
                float away = Vec2.Distance(candidate, p.Anchor);
                float fromOwner = Vec2.Distance(candidate, ownerPos);
                float score = open - 0.15f * away - MathF.Abs(fromOwner - ai.SupportDistance) * 0.2f
                              + 0.08f * team.Style.Directness * dir * (candidate.X - ownerPos.X);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }
            }

            return best;
        }

        /// <summary>
        /// Desmarque de un delantero: entre correr recto, abrirse a un lado o al otro, elige el espacio más alejado de los
        /// rivales (con algo de preferencia por el recto). Sin asignaciones de memoria.
        /// </summary>
        private Vec2 RunIntoSpace(MatchPlayer p, float dir)
        {
            AiConfig ai = Config.Ai;
            Vec2 best = p.Anchor + new Vec2(dir * ai.RunAhead, 0f);
            float bestScore = float.MinValue;
            for (int k = -1; k <= 1; k++)
            {
                Vec2 candidate = Pitch.Clamp(p.Anchor + new Vec2(dir * ai.RunAhead, k * ai.RunWidth), -Config.Tuning.SideMargin);
                float score = NearestOpponentDistance(candidate, p.Team) + (k == 0 ? ai.RunStraightBias : 0f);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }
            }

            return best;
        }

        /// <summary>
        /// Multiplicador de estilo del arquero según su colocación: 1 en la media, hasta 1 ± <paramref name="spread"/> en los extremos
        /// (un arquero «líbero» adelanta su posición y sale a más distancia; uno de línea se queda pegado al arco).
        /// </summary>
        private static float KeeperStyle(MatchPlayer keeper, float spread) => 1f + spread * (keeper.Skill(AttributeId.GoalkeeperPositioning) - 0.5f) * 2f;

        private bool _shotOverWall; // el último toque fue un tiro libre con barrera

        /// <summary>Le están por patear (o ya va en el aire) un tiro libre con barrera: el arquero espera sobre la línea; adelantado, todo lo que baja le pasa por encima.</summary>
        private bool FacesFreeKick(TeamState team) => _restart.Team != team.Index && (Phase == MatchPhase.SetPiece ? _wallSize > 0 : _shotLive && _shotOverWall);

        private Vec2 KeeperAnchor(MatchPlayer keeper, TeamState team)
        {
            AiConfig ai = Config.Ai;
            Vec2 goal = Pitch.GoalCenter(team.DefendedEnd);
            Vec2 toBall = Ball.Pos.Horizontal - goal;
            if (FacesFreeKick(team))
            {
                return goal + toBall.Normalized * Config.FreeKick.KeeperDepth;
            }

            float depth = MathUtil.Clamp(ai.KeeperMinDepth + ai.KeeperDepthPerMeter * toBall.Length, ai.KeeperMinDepth, ai.KeeperMaxDepth);
            depth *= KeeperStyle(keeper, ai.KeeperDepthStyle);
            if (AiChasing(team) && LateGame(Config.Endgame.SweeperMinutes) && (Owner != null ? Owner.Team == team.Index : _restart.Team == team.Index && Phase == MatchPhase.SetPiece)
                && Pitch.Progress(team.AttackDirection, Ball.Pos.X) > Config.Endgame.KeeperUpMinProgress)
            {
                depth = Config.Endgame.SweeperDepth; // su equipo ataca con todos: espera adelantado, listo para subir
            }

            return goal + CoverGoal(toBall, depth, team.DefendedEnd);
        }

        /// <summary>
        /// Dónde se para el arquero para tapar el arco, medido desde su centro: hacia la pelota, siempre delante de la línea y entre los palos. Sobre la recta
        /// a la pelota sola, con el balón cerca del fondo terminaba parado afuera del palo (D-365).
        /// </summary>
        /// <param name="toBall">Del centro del arco a la pelota.</param>
        /// <param name="depth">Cuánto se adelanta con la pelota de frente (m).</param>
        /// <param name="end">Lado de la cancha que defiende (−1 o 1).</param>
        private Vec2 CoverGoal(Vec2 toBall, float depth, float end)
        {
            AiConfig ai = Config.Ai;
            float length = toBall.Length;
            Vec2 way = toBall.Normalized;
            float tight = way.Y * way.Y; // 0 = de frente, 1 = sobre la línea de fondo
            float cross = tight * MathUtil.Clamp01((length - ai.KeeperPostRange) / MathF.Max(0.1f, ai.KeeperCentreRange - ai.KeeperPostRange)); // de ahí viene un centro, no un tiro
            float side = MathF.Min(MathF.Abs(way.Y) * depth, MathF.Max(0f, Pitch.GoalHalfWidth - ai.KeeperPostInset)) * MathUtil.Lerp(1f, ai.KeeperCentreShare, cross);
            float forward = MathF.Max(MathF.Abs(way.X) * depth, MathF.Min(depth, ai.KeeperLineDepth));
            return new Vec2(-end * forward, way.Y < 0f ? -side : side);
        }

        /// <summary>
        /// Un rival con el balón cerca de la portería sin ningún defensor de campo entre él y el arco: el arquero debe salir.
        /// </summary>
        private bool OneOnOne(TeamState team)
        {
            if (Owner == null || Owner.Team == team.Index)
            {
                return false;
            }

            AiConfig ai = Config.Ai;
            Vec2 goal = Pitch.GoalCenter(team.DefendedEnd);
            float toGoal = Vec2.Distance(Owner.Pos, goal);
            float rushDistance = ai.KeeperRushDistance * (team.HasKeeper ? KeeperStyle(team.Players[0], ai.KeeperRushStyle) : 1f);
            if (toGoal > rushDistance)
            {
                return false;
            }

            if (Owner.Speed > ai.KeeperGiveUpSpeed && Vec2.Dot(Vec2.FromAngle(Owner.Heading), (goal - Owner.Pos).Normalized) < ai.KeeperGiveUpFacing)
            {
                return false; // se vuelve hacia su campo: ya no hay a quién achicarle
            }

            for (int i = team.FirstOutfield; i < team.Players.Length; i++)
            {
                MatchPlayer d = team.Players[i];
                if (d.SentOff)
                {
                    continue;
                }

                float lane = MathUtil.DistancePointSegment(d.Pos, Owner.Pos, goal, out float along);
                if (along > 0.05f && lane < ai.KeeperRushLaneWidth)
                {
                    return false;
                }
            }

            return true;
        }

        private void DecideKeeper(MatchPlayer keeper, TeamState team)
        {
            float end = team.DefendedEnd;
            if (keeper.ShotStopping)
            {
                return; // hay un remate en camino o está en el piso tras la estirada: lo mueve UpdateShotStopping
            }

            UpdateKeeperUp(team);
            if (_keeperUp[team.Index])
            {
                if (!AttackCross(keeper, team))
                {
                    keeper.Target = Owner == null && team.Chaser == keeper ? team.InterceptPoint : KeeperUpSpot(team);
                    keeper.SpeedFactor = 1f;
                }

                return;
            }

            if (KeeperClaimsHighBall(keeper, team) || KeeperStopsBallHeadedForGoal(keeper, team))
            {
                return; // balón aéreo en su área, o un balón (también un pase atrás desviado) que va hacia su arco: sale a pararlo
            }

            if (_passActive && _passTeam == team.Index && _passTarget == keeper && Owner == null)
            {
                keeper.Target = Pitch.Clamp(team.InterceptPoint, Config.Tuning.TargetMargin); // el pase es para él: va a buscarlo
                keeper.SpeedFactor = 1f;
                return;
            }

            if (Owner == null && team.Chaser == keeper)
            {
                keeper.Target = team.InterceptPoint;
                keeper.SpeedFactor = 1f;
                return;
            }

            bool ordered = RushOrdered(team);
            if (ordered && Owner == null)
            {
                InterceptTime(keeper, out keeper.Target); // la pelota está suelta y lo mandaron a buscarla
                keeper.SpeedFactor = 1f;
                return;
            }

            if (ordered ? Owner.Team != team.Index : OneOnOne(team))
            {
                // Mano a mano: sale corriendo a achicar el ángulo y, si llega, se tira a los pies (ResolveTackles).
                AiConfig ai = Config.Ai;
                Vec2 goal = Pitch.GoalCenter(end);
                keeper.Target = Owner.Pos + (goal - Owner.Pos).Normalized * ai.KeeperRushStop;
                keeper.SpeedFactor = 1f;
                keeper.WantsTackle = Vec2.Distance(keeper.Pos, Owner.Pos) <= Config.Rules.TackleRange * Config.Tuning.TackleReadyFactor;
                return;
            }

            keeper.Target = KeeperAnchor(keeper, team);
            keeper.SpeedFactor = KeeperAway(keeper) || (FullSided && Vec2.Distance(keeper.Pos, keeper.Target) > Config.Ai.KeeperHurryBack) ? 1f : Config.Tuning.KeeperRunFraction;
        }

        /// <summary>Posiciones de todos los jugadores durante un saque (o la pausa tras un gol).</summary>
        private void UpdateSetPieceTargets()
        {
            UpdateSetPieceTargetsCore();
            for (int i = 0; i < Players.Length; i++)
            {
                MatchPlayer reacting = Players[i];
                bool tooClose = reacting.Team != _restart.Team && Vec2.Distance(reacting.Pos, _restart.Position) < Config.Rules.SetPieceDistance;
                if (reacting.ReactTimer > 0f && !reacting.SentOff && reacting != _taker && !tooClose) // el rival del saque protesta caminando si está dentro de la distancia reglamentaria
                {
                    reacting.Target = reacting.Pos; // protesta o sufre una falta en el lugar, sin irse a su puesto
                    reacting.SpeedFactor = 0f;
                }
            }

            MatchPlayer sad = Dejected;
            if (sad != null && !sad.SentOff)
            {
                sad.Target = sad.Pos; // el autor del gol en contra se queda donde está, con las manos en la cabeza
                sad.SpeedFactor = 0f;
                sad.Action = PlayerAction.Dejected;
                sad.ActionDisplayTimer = Config.Ai.DecisionInterval * 2f;
            }

            UpdateCelebrationTargets();
        }

        private MatchPlayer _throwSupportA, _throwSupportB, _throwMarkA, _throwMarkB;

        /// <summary>Dónde se ofrece un compañero del lateral: el primero cerca del balón hacia adentro, el segundo a lo largo de la banda.</summary>
        private Vec2 ThrowOfferSpot(Restart r, bool first)
        {
            float dir = Teams[r.Team].AttackDirection;
            float inward = r.Position.Y > 0f ? -1f : 1f;
            Vec2 offer = first
                ? new Vec2(dir * Config.Tuning.ThrowSupportAlong * 0.3f, inward * Config.Tuning.ThrowSupportInward)
                : new Vec2(dir * Config.Tuning.ThrowSupportAlong, inward * Config.Tuning.ThrowSupportInward * 0.4f);
            return Pitch.Clamp(r.Position + offer, Config.Tuning.TargetMargin);
        }

        /// <summary>Los dos defensores de campo más cercanos a cada punto de apoyo del lateral, que van a marcar al receptor.</summary>
        private void PickThrowMarks(Restart r)
        {
            _throwMarkA = _throwMarkB = null;
            if (r.Kind != RestartKind.ThrowIn)
            {
                return;
            }

            TeamState defenders = Teams[1 - r.Team];
            _throwMarkA = NearestDefenderTo(defenders, ThrowOfferSpot(r, true), null);
            _throwMarkB = NearestDefenderTo(defenders, ThrowOfferSpot(r, false), _throwMarkA);
        }

        private static MatchPlayer NearestDefenderTo(TeamState team, Vec2 spot, MatchPlayer except)
        {
            MatchPlayer best = null;
            float bestDistance = float.MaxValue;
            for (int i = team.FirstOutfield; i < team.Players.Length; i++)
            {
                MatchPlayer p = team.Players[i];
                float d = Vec2.Distance(p.Pos, spot);
                if (!p.SentOff && p != except && d < bestDistance)
                {
                    best = p;
                    bestDistance = d;
                }
            }

            return best;
        }

        private static readonly CornerRoutine[] AiCorners =
        {
            CornerRoutine.NearPost, CornerRoutine.FarPost, CornerRoutine.PenaltySpot, CornerRoutine.EdgeOfBox, CornerRoutine.LateRuns
        };

        private static readonly CornerRoutine[] SpecialistCorners = { CornerRoutine.NearPost, CornerRoutine.FarPost, CornerRoutine.PenaltySpot };

        private CornerRoutine _cornerRoutine = CornerRoutine.Mixed;

        /// <summary>Jugada del córner que empieza: la elegida por el DT humano; la IA sortea una distinta cada vez.</summary>
        private void PickCornerRoutine(Restart r)
        {
            TeamState team = Teams[r.Team];
            _cornerRoutine = team.Corners;
            if (r.Kind != RestartKind.Corner || team.IsHuman || team.Corners != CornerRoutine.Mixed)
            {
                return;
            }

            float roll = _rng.NextFloat();
            AiConfig ai = Config.Ai;
            if (team.SetPieceSpecialist)
            {
                _cornerRoutine = SpecialistCorners[Math.Min((int)(roll * SpecialistCorners.Length), SpecialistCorners.Length - 1)]; // siempre al área
                return;
            }

            if (roll < ai.CornerShortChance)
            {
                _cornerRoutine = CornerRoutine.Short;
            }
            else
            {
                int pick = (int)((roll - ai.CornerShortChance) / (1f - ai.CornerShortChance) * AiCorners.Length);
                _cornerRoutine = AiCorners[Math.Min(pick, AiCorners.Length - 1)];
            }
        }

        private readonly MatchPlayer[] _wall = new MatchPlayer[8];
        private int _wallSize;

        /// <summary>Arma la barrera del tiro libre directo: los defensores de campo más cercanos al balón (vacía si no corresponde).</summary>
        private void PickWall(Restart r)
        {
            _wallSize = 0;
            _wallJumpPeak = -1;
            TeamState team = Teams[1 - r.Team];
            float dg = Vec2.Distance(r.Position, Pitch.GoalCenter(team.DefendedEnd));
            TuningConfig tune = Config.Tuning;
            if (r.Kind != RestartKind.FreeKick || r.Indirect || !team.HasKeeper
                || dg > Config.Rules.FreeKickDirectMaxDistance || dg < tune.WallMinDistance)
            {
                return;
            }

            float span = MathF.Max(1f, Config.Rules.FreeKickDirectMaxDistance - tune.WallNearDistance);
            float farther = MathUtil.Clamp01((dg - tune.WallNearDistance) / span);
            int wanted = dg <= tune.WallNearDistance - 4f ? tune.WallSizeNear + 1
                : dg <= tune.WallNearDistance ? tune.WallSizeNear : (int)MathF.Round(MathUtil.Lerp(tune.WallSizeFar, 1f, farther));
            wanted = Math.Clamp(wanted, 1, 5);
            while (_wallSize < wanted)
            {
                MatchPlayer best = null;
                float bestDistance = float.MaxValue;
                for (int i = team.FirstOutfield; i < team.Players.Length; i++)
                {
                    MatchPlayer p = team.Players[i];
                    float d = Vec2.Distance(p.Pos, r.Position);
                    if (p.SentOff || d >= bestDistance || Array.IndexOf(_wall, p, 0, _wallSize) >= 0)
                    {
                        continue;
                    }

                    best = p;
                    bestDistance = d;
                }

                if (best == null)
                {
                    break;
                }

                _wall[_wallSize++] = best;
            }
        }

        /// <summary>Lugar de <paramref name="p"/> en la barrera, sobre la línea balón-arco; false si no forma parte de ella.</summary>
        private bool TryWallSpot(MatchPlayer p, Restart r, out Vec2 spot)
        {
            spot = default;
            int index = Array.IndexOf(_wall, p, 0, _wallSize);
            if (index < 0)
            {
                return false;
            }

            Vec2 toGoal = (Pitch.GoalCenter(Teams[p.Team].DefendedEnd) - r.Position).Normalized;
            var across = new Vec2(-toGoal.Y, toGoal.X);
            float offset = (index - (_wallSize - 1) * 0.5f) * Config.Tuning.WallSpacing;
            if (_practiceOn)
            {
                offset += (across.Y * r.Position.Y >= 0f ? 1f : -1f) * Config.Practice.WallShift; // cubre el palo más cercano
            }

            spot = r.Position + toGoal * (Config.Rules.SetPieceDistance + Config.Tuning.SetPieceMargin) + across * offset;
            return true;
        }

        /// <summary>Los dos compañeros de campo más cercanos al lateral (sin el que saca ni el arquero).</summary>
        private void PickThrowSupport(Restart r)
        {
            _throwSupportA = _throwSupportB = null;
            if (r.Kind != RestartKind.ThrowIn)
            {
                return;
            }

            float bestA = float.MaxValue, bestB = float.MaxValue;
            TeamState team = Teams[r.Team];
            for (int i = team.FirstOutfield; i < team.Players.Length; i++)
            {
                MatchPlayer p = team.Players[i];
                if (p.SentOff || p == _taker)
                {
                    continue;
                }

                float d = Vec2.Distance(p.Pos, r.Position);
                if (d < bestA)
                {
                    _throwSupportB = _throwSupportA;
                    bestB = bestA;
                    _throwSupportA = p;
                    bestA = d;
                }
                else if (d < bestB)
                {
                    _throwSupportB = p;
                    bestB = d;
                }
            }
        }

        private void UpdateSetPieceTargetsCore()
        {
            Restart r = _restart;
            float distance = (r.Kind == RestartKind.ThrowIn ? Config.Tuning.ThrowInDefendDistance : Config.Rules.SetPieceDistance) + Config.Tuning.SetPieceMargin;

            for (int i = 0; i < Players.Length; i++)
            {
                MatchPlayer p = Players[i];
                if (p.SentOff)
                {
                    continue;
                }

                TeamState team = Teams[p.Team];
                bool taking = p.Team == r.Team;
                float dir = team.AttackDirection;
                if ((_shootout != null && p != _taker) || (_practiceOn && Phase == MatchPhase.GoalPause))
                {
                    p.Target = p.Pos; // en la tanda nadie se mueve salvo el pateador (y el arquero cuando patean)
                    p.SpeedFactor = 0f;
                    continue;
                }

                p.WantsTackle = false;
                p.Diving = false;
                p.SpeedFactor = r.Kind == RestartKind.Corner && taking && p == CornerReceiver(team) ? 1f : Config.Tuning.SetPieceWalk;

                if (p == _taker)
                {
                    p.Target = _takerArrived ? p.Pos : GoesBehindTheBall ? AroundTheBall(p.Pos, TakerSpot()) : TakerSpot(); // ya llegó: no se mueve (se está dando vuelta)
                    p.SpeedFactor = 1f; // el sacador va trotando al balón: no se pierde juego con una caminata larga hasta el córner
                    if (_takerArrived || Vec2.Distance(p.Pos, TakerSpot()) <= Config.Tuning.TakerStopDistance)
                    {
                        p.Target = p.Pos; // ya está en su lugar: se queda quieto y no trota sobre el punto
                        p.SpeedFactor = 0f;
                    }

                    continue;
                }

                if (taking && r.Kind == RestartKind.ThrowIn && (p == _throwSupportA || p == _throwSupportB))
                {
                    // Lateral: los dos más cercanos se acercan a pedirla, uno hacia adentro y otro a lo largo de la banda.
                    p.Target = ThrowOfferSpot(r, p == _throwSupportA);
                    p.SpeedFactor = 1f;
                    continue;
                }

                if (p.IsKeeper && _keeperUp[p.Team])
                {
                    p.Target = KeeperUpSpot(team);
                    p.SpeedFactor = 1f;
                    continue;
                }

                if (p.IsKeeper)
                {
                    p.SpeedFactor = KeeperAway(p) ? 1f : p.SpeedFactor;
                    p.Target = r.Kind == RestartKind.Penalty && !taking
                        ? Pitch.GoalCenter(team.DefendedEnd) + new Vec2(-team.DefendedEnd * Config.Tuning.KeeperGoalInset * 0.5f, 0f)
                        : KeeperAnchor(p, team);
                    continue;
                }

                if (!taking && TryWallSpot(p, r, out Vec2 wallSpot))
                {
                    p.Target = Pitch.Clamp(wallSpot, Config.Tuning.TargetMargin);
                    p.SpeedFactor = 1f; // la barrera se arma corriendo: el que patea no espera de más
                    continue;
                }

                Vec2 target = OnsideSpot(p, ComputeAnchor(p, taking ? PlayState.Attacking : PlayState.Defending));
                if (!taking && r.Kind == RestartKind.ThrowIn && (p == _throwMarkA || p == _throwMarkB))
                {
                    // Lateral: marca al receptor, del lado de su propio arco.
                    Vec2 receiver = ThrowOfferSpot(r, p == _throwMarkA);
                    target = receiver + (Pitch.GoalCenter(team.DefendedEnd) - receiver).Normalized * Config.Tuning.ThrowMarkDistance;
                }

                if (IsBoxPlay(r) && TryBoxSpot(p, r, out Vec2 boxSpot))
                {
                    target = boxSpot;
                }

                if (r.Kind == RestartKind.GoalKick && FullSided && !taking && Pitch.InPenaltyArea(dir, target))
                {
                    target.X = dir * (Pitch.HalfLength - Config.Pitch.PenaltyAreaDepth - Config.Tuning.PenaltyWait); // los rivales esperan afuera del área
                }

                if (r.Kind == RestartKind.GoalKick && FullSided && !taking && Pitch.InPenaltyArea(dir, p.Pos))
                {
                    p.SpeedFactor = 1f; // salen corriendo: sin ellos afuera no se saca
                }

                if (r.Kind == RestartKind.Penalty)
                {
                    float goalSign = Teams[r.Team].AttackDirection;
                    float edge = Pitch.HalfLength - Config.Pitch.PenaltyAreaDepth - Config.Tuning.PenaltyWait;
                    target = new Vec2(goalSign * edge, ManualPenalty ? PenaltyWaitY(p, taking) : (p.Slot - 5) * 4.5f);
                }

                if (r.Kind == RestartKind.KickOff && dir * target.X > -Config.Tuning.KickoffOwnHalfLimit)
                {
                    target.X = -dir * Config.Tuning.KickoffOwnHalfLimit;
                }

                if (r.Kind == RestartKind.KickOff && taking && p != _taker)
                {
                    // Compañeros del ejecutante: fuera del círculo central, en su campo, listos para recibir el pase atrás.
                    float clear = Config.Pitch.CenterCircleRadius + Config.Tuning.KickoffCircleClearance;
                    if (target.Length < clear)
                    {
                        target = new Vec2(-dir * clear, target.Y);
                    }

                    target = OwnKickoffSpot(p, target);
                }

                if (taking && r.Kind == RestartKind.FreeKick)
                {
                    // Los compañeros del que patea no se quedan sobre el balón (el que recibió la falta lo desviaba al patear).
                    Vec2 away = target - r.Position;
                    float clear = Config.Rules.SetUpClearDistance + 1f;
                    if (away.Length < clear)
                    {
                        Vec2 outward = (p.Pos - r.Position).Normalized;
                        target = r.Position + (outward.LengthSquared < MathUtil.Epsilon ? new Vec2(-dir, 0f) : outward) * clear;
                    }
                    else if (MathUtil.DistancePointSegment(r.Position, p.Pos, target, out _) < clear)
                    {
                        // Su camino pasa por encima del balón: lo rodea por el lado en el que ya está.
                        Vec2 path = (target - p.Pos).Normalized;
                        Vec2 across = new Vec2(-path.Y, path.X);
                        float side = Vec2.Dot(p.Pos - r.Position, across) >= 0f ? 1f : -1f;
                        target = r.Position + (across * side + path * 0.5f).Normalized * (clear + 1f);
                    }
                }

                if (!taking && r.Kind != RestartKind.Penalty)
                {
                    Vec2 fromBall = target - r.Position;
                    if (fromBall.Length < distance)
                    {
                        Vec2 push = fromBall.Normalized;
                        if (push.LengthSquared < MathUtil.Epsilon)
                        {
                            push = new Vec2(-dir, 0f);
                        }

                        target = r.Position + push * distance;
                    }
                }

                p.Target = Pitch.Clamp(target, Config.Tuning.TargetMargin);
            }
        }

        /// <summary>
        /// Al salir del círculo central, el delantero y el volante que esperan el saque podían quedar mandados al mismo punto y se lo disputaban dando vueltas hasta que se
        /// sacaba. El que se ubica después se corre a un costado hasta tener su lugar.
        /// </summary>
        private Vec2 OwnKickoffSpot(MatchPlayer p, Vec2 target)
        {
            float gap = Config.Tuning.KickoffMateGap;
            for (int i = 0; i < p.Index; i++)
            {
                MatchPlayer mate = Players[i];
                if (mate.Team == p.Team && mate != _taker && !mate.SentOff && !mate.IsKeeper && Vec2.Distance(mate.Target, target) < gap)
                {
                    target.Y = mate.Target.Y + (target.Y < mate.Target.Y ? -gap : gap); // los anteriores ya tienen su lugar en este mismo paso
                }
            }

            return target;
        }
    }
}
