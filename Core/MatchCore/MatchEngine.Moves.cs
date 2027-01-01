using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    /// <summary>Jugadas que elige la persona: regates, contención, protección del balón, choque de hombro, desmarque pedido y pie hábil (ver <see cref="MovesConfig"/>).</summary>
    public sealed partial class MatchEngine
    {
        private enum ShotStyle { Normal, Finesse, Chip }

        /// <summary>Descuenta los tiempos de las jugadas (regate, choque, carrera pedida).</summary>
        private void UpdateMoveTimers(float dt)
        {
            UpdateOneTwo(dt);
            UpdateBreakRuns(dt);
            for (int i = 0; i < Players.Length; i++)
            {
                MatchPlayer p = Players[i];
                p.SkillTimer = MathF.Max(0f, p.SkillTimer - dt);
                p.SkillCooldown = MathF.Max(0f, p.SkillCooldown - dt);
                p.WrongFootTimer = MathF.Max(0f, p.WrongFootTimer - dt);
                p.ChargeCooldown = MathF.Max(0f, p.ChargeCooldown - dt);
                p.RunOrderTimer = MathF.Max(0f, p.RunOrderTimer - dt);
                p.Containing = false;
                p.Shielding = false;
            }

            if (_oneTwoShields && _oneTwoPartner != null && Owner == _oneTwoPartner && !Teams[Owner.Team].IsHuman)
            {
                Owner.Shielding = true;
            }
        }

        /// <summary>Error extra al patear hacia el lado del pie malo (hasta <see cref="MovesConfig.WeakFootError"/> si no tiene técnica).</summary>
        /// <param name="p">Pateador.</param>
        /// <param name="kickAngle">Dirección de la patada (rad).</param>
        private float WeakFootFactor(MatchPlayer p, float kickAngle)
        {
            MovesConfig m = Config.Moves;
            if (p.BothFeet) return 1f;
            int foot = p.FootHash < m.LeftFootedShare ? -1 : 1;
            float relative = MathUtil.AngleDiff(kickAngle, p.Heading);   // positivo: hacia su izquierda
            float weakSide = -foot * relative;                           // positivo si patea hacia el lado del pie malo
            if (weakSide <= 0f)
            {
                return 1f;
            }

            float technique = 0.5f * (p.Skill(AttributeId.Passing) + p.Skill(AttributeId.FirstTouch));
            return 1f + m.WeakFootError * (1f - technique) * MathUtil.Clamp01(weakSide / (0.5f * MathF.PI));
        }

        /// <summary>Probabilidad (multiplicador) con que un regate bien hecho o la protección del balón reducen la entrada de <paramref name="tackler"/> al poseedor.</summary>
        private float OwnerEvasionScale(MatchPlayer owner, MatchPlayer tackler)
        {
            MovesConfig m = Config.Moves;
            float scale = 1f;
            if (owner.SkillTimer > 0f)
            {
                scale *= m.SkillTackleScale;
            }

            if (owner.Shielding)
            {
                scale *= m.ShieldTackleScale;
            }

            if (tackler.Containing)
            {
                scale = MathF.Min(1f, scale * (1f + m.ContainTackleBonus));
            }

            return scale;
        }

        /// <summary>Regate de la persona: amague, bicicleta o ruleta según el joystick; sale bien según regate, agilidad y la presión del rival.</summary>
        private void HumanSkill(MatchPlayer p, MatchInput input)
        {
            Vec2 stick = input.Move.Length > Config.Tuning.HumanMoveDeadZone ? input.Move.Normalized : Vec2.FromAngle(p.Heading);
            PerformSkill(p, stick);
        }

        /// <summary>
        /// Regate de la IA: al conducir con un rival de frente a poca distancia, los buenos regateadores lo intentan (con la misma regla que la persona). Devuelve si lo intentó.
        /// </summary>
        /// <param name="p">Poseedor.</param>
        /// <param name="toward">Punto hacia el que conduce.</param>
        private bool TryAiSkill(MatchPlayer p, Vec2 toward)
        {
            MovesConfig m = Config.Moves;
            if (p.SkillCooldown > 0f || p.IsKeeper || p.SkillTimer > 0f)
            {
                return false;
            }

            Vec2 opponent = NearestOpponentPos(p.Pos, p.Team);
            float distance = Vec2.Distance(opponent, p.Pos);
            Vec2 ahead = (toward - p.Pos).Normalized;
            if (distance > m.AiSkillDistance || Vec2.Dot(ahead, (opponent - p.Pos).Normalized) < m.AiSkillFrontCos)
            {
                return false;
            }

            float eagerness = m.AiSkillBaseRate + m.AiSkillDribblingRate * p.Skill(AttributeId.Dribbling);
            if (FullSided && p.Style == PlayingStyle.Dribbler) eagerness *= 1.32f;
            if (_rng.NextFloat() >= eagerness * Teams[p.Team].Difficulty.PlayerErrorScale)
            {
                return false;
            }

            // Se escapa hacia el lado libre: gira hacia el costado opuesto al rival.
            Vec2 side = new Vec2(-ahead.Y, ahead.X);
            float sign = Vec2.Dot(side, opponent - p.Pos) > 0f ? -1f : 1f;
            PerformSkill(p, (ahead + side * sign).Normalized);
            return true;
        }

        private void PerformSkill(MatchPlayer p, Vec2 stick)
        {
            MovesConfig m = Config.Moves;
            if (p.SkillCooldown > 0f || Owner != p || KeeperHolding(p))
            {
                return;
            }

            float relative = MathF.Abs(MathUtil.AngleDiff(stick.Angle, p.Heading));
            PlayerAction kind = relative < 0.25f * MathF.PI ? PlayerAction.StepOver : relative > 0.75f * MathF.PI ? PlayerAction.Roulette : PlayerAction.Feint;
            p.SkillCooldown = m.SkillCooldown;
            p.Stamina = MathUtil.Clamp01(p.Stamina - m.SkillStaminaCost * (FullSided ? Config.Rules.FatigueReferenceHalf / Config.Rules.HalfDuration : 1f));

            float pressure = 1f - MathUtil.Clamp01(NearestOpponentDistance(p.Pos, p.Team) / Config.Tuning.PressureRange);
            float chance = m.SkillBaseSuccess + m.SkillDribblingWeight * p.Skill(AttributeId.Dribbling) + m.SkillAgilityWeight * p.Skill(AttributeId.Agility)
                           - m.SkillPressurePenalty * pressure;
            if (FullSided && p.Style == PlayingStyle.Dribbler) chance += 0.08f;
            if (ContainerNear(p))
            {
                chance *= m.ContainSkillScale;
            }

            p.Action = kind;
            p.ActionDisplayTimer = m.SkillSeconds;
            if (_rng.NextFloat() < MathUtil.Clamp(chance, 0.05f, 0.97f))
            {
                p.SkillTimer = m.SkillSeconds;
                Vec2 shift = kind == PlayerAction.StepOver ? Vec2.FromAngle(p.Heading) * (m.SkillShift * 1.3f) : stick * m.SkillShift;
                p.SkillGlide = shift; // se recorre de a poco (ver GlideSkill), no de golpe
                p.SkillGlideTimer = m.SkillGlideSeconds;
                WrongFootDefenders(p);
                if (kind != PlayerAction.StepOver)
                {
                    p.Heading = stick.Angle;
                }

                p.Speed = MathF.Max(p.Speed, p.TopSpeed * m.SkillBurst * p.Acceleration / Config.Player.MaxAcceleration);
                return;
            }

            // Salió mal: el balón se va largo de los pies.
            Vec2 push = Vec2.FromAngle(p.Heading) * m.SkillFailTouch;
            Ball.Vel = new Vec3(Ball.Vel.X + push.X, Ball.Vel.Y + push.Y, 0f);
            Owner = null;
            p.KickTimer = Config.Tuning.HeavyTouchLockout;
        }

        /// <summary>Avanza el desplazamiento pendiente de un regate bien hecho (más rápido al principio) en este tick.</summary>
        private void GlideSkill(MatchPlayer p, float dt)
        {
            if (p.SkillGlideTimer <= 0f)
            {
                return;
            }

            float step = MathF.Min(1f, dt / p.SkillGlideTimer);
            Vec2 move = p.SkillGlide * step;
            p.Pos = Pitch.Clamp(p.Pos + move, Config.Pitch.PlayerMargin);
            p.SkillGlide -= move;
            p.SkillGlideTimer = MathF.Max(0f, p.SkillGlideTimer - dt);
            if (p.SkillGlideTimer <= 0f)
            {
                p.SkillGlide = Vec2.Zero;
            }
        }

        // Los rivales de frente y cerca que van a por el balón quedan mal parados un rato: corren más lento (la finta tiene efecto real).
        private void WrongFootDefenders(MatchPlayer dribbler)
        {
            MovesConfig m = Config.Moves;
            Vec2 heading = Vec2.FromAngle(dribbler.Heading);
            for (int i = 0; i < Players.Length; i++)
            {
                MatchPlayer d = Players[i];
                if (d.Team == dribbler.Team || d.SentOff || d.IsKeeper)
                {
                    continue;
                }

                Vec2 to = d.Pos - dribbler.Pos;
                float distance = to.Length;
                if (distance > m.WrongFootRange || distance < 1e-3f || Vec2.Dot(heading, to / distance) < m.WrongFootFrontCos)
                {
                    continue;
                }

                d.WrongFootTimer = MathF.Max(d.WrongFootTimer, m.WrongFootSeconds * (1f - 0.5f * d.Skill(AttributeId.Agility)));
            }
        }

        private bool ContainerNear(MatchPlayer owner)
        {
            for (int i = 0; i < Players.Length; i++)
            {
                MatchPlayer d = Players[i];
                if (d.Team != owner.Team && d.Containing && Vec2.Distance(d.Pos, owner.Pos) <= Config.Moves.ContainDistance * 1.6f)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Contener: el defensor controlado retrocede entre el poseedor y su arco, sin entrar, con la velocidad limitada.</summary>
        private void HumanContain(MatchPlayer p, MatchInput input)
        {
            p.Containing = true;
            p.Target = ContainPoint(p, Config.Tuning.PressLead);
            p.SpeedFactor = input.Sprint ? 1f : Config.Moves.ContainSpeed;
        }

        /// <summary>Choque de hombro contra el poseedor: según la fuerza gana el balón, o el rival sigue, o es falta.</summary>
        private void HumanCharge(MatchPlayer p, TeamState team)
        {
            MovesConfig m = Config.Moves;
            MatchPlayer owner = Owner;
            if (owner == null || owner.Team == p.Team || p.ChargeCooldown > 0f || KeeperHolding(owner) || Vec2.Distance(p.Pos, owner.Pos) > m.ChargeRange)
            {
                return;
            }

            p.ChargeCooldown = m.ChargeCooldown;
            p.Action = PlayerAction.Charge;
            p.ActionDisplayTimer = Config.Tuning.ActionDisplay;
            Teams[p.Team].Stats.Tackles++;
            p.Stats.Tackles++;
            float win = MathUtil.Clamp(m.ChargeBaseWin + m.ChargeStrengthWeight * (p.Skill(AttributeId.Strength) - owner.Skill(AttributeId.Strength)), 0.05f, 0.95f);
            if (owner.Shielding)
            {
                win *= m.ShieldTackleScale;
            }

            float foul = m.ChargeFoulChance * (IsBehind(p, owner) ? Config.Rules.StandingBehindFoulMultiplier : 1f);
            TackleOutcome outcome = Rules.ResolveTackle(_rng.NextFloat(), _rng.NextFloat(), Touches(p, owner) ? foul : 0f, win);
            if (outcome == TackleOutcome.Foul)
            {
                CommitFoul(p, owner, FoulKind.Charge);
            }
            else if (outcome == TackleOutcome.Won)
            {
                Teams[p.Team].Stats.TacklesWon++;
                p.Stats.TacklesWon++;
                owner.StumbleTimer = m.ChargeStumbleSeconds;
                WinBall(p, owner);
            }
            else
            {
                p.StumbleTimer = m.ChargeStumbleSeconds;
            }
        }

        /// <summary>Desmarque pedido: el compañero más alineado con el joystick sale corriendo a la espalda de la defensa un rato.</summary>
        private void HumanCall(MatchPlayer p, TeamState team, MatchInput input)
        {
            MovesConfig m = Config.Moves;
            float dir = team.AttackDirection;
            Vec2 stick = input.Move.Length > Config.Tuning.HumanMoveDeadZone ? input.Move.Normalized : new Vec2(dir, 0f);
            float maxAngle = m.CallMaxAngleDeg * MathUtil.Deg2Rad;
            MatchPlayer best = null;
            float bestScore = float.MinValue;
            for (int i = team.FirstOutfield; i < team.Players.Length; i++)
            {
                MatchPlayer t = team.Players[i];
                Vec2 v = t.Pos - p.Pos;
                float d = v.Length;
                if (t == p || t.SentOff || d < 1f)
                {
                    continue;
                }

                float cos = Vec2.Dot(stick, v / d);
                if (MathF.Acos(MathUtil.Clamp(cos, -1f, 1f)) > maxAngle)
                {
                    continue;
                }

                float score = cos - d / 60f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = t;
                }
            }

            if (best == null)
            {
                return;
            }

            float limit = RunLimit(team);
            float x = best.Pos.X + dir * m.CallAhead;
            if (dir * x > dir * limit)
            {
                x = limit;
            }

            if (best == team.BreakRunner || best == team.BreakSupport) CancelBreak(team);
            best.RunOrderTarget = Pitch.Clamp(new Vec2(x, best.Pos.Y + stick.Y * m.CallAhead * 0.5f), Config.Tuning.TargetMargin);
            best.RunOrderTimer = m.CallSeconds;
            best.DecisionTimer = 0f;
        }

        /// <summary>Dónde y cuándo vuelve a tocar el piso el balón que está en el aire (sin arrastre): punto y segundos; falso si no está en el aire.</summary>
        private bool PredictLanding(out Vec2 point, out float seconds)
        {
            point = Ball.Pos.Horizontal;
            seconds = 0f;
            if (Ball.Pos.Z < Config.Moves.KeeperClaimHeight * 0.2f && MathF.Abs(Ball.Vel.Z) < 0.5f)
            {
                return false;
            }

            if ((Ball.AngularVelocity.Length > 0.01f || Ball.Flutter > 0f)
                && BallPhysics.DropTo(Ball, Config.Ball, 0f, _dt, out point, out seconds))
                return true;

            float g = Config.Ball.Gravity;
            float discriminant = Ball.Vel.Z * Ball.Vel.Z + 2f * g * Ball.Pos.Z;
            if (discriminant < 0f)
            {
                return false;
            }

            seconds = (Ball.Vel.Z + MathF.Sqrt(discriminant)) / g;
            point = Ball.Pos.Horizontal + Ball.Vel.Horizontal * seconds;
            return seconds > 0f;
        }

        /// <summary>
        /// Arquero: un balón aéreo del rival que cae en su área. Al centro sale por arriba, a donde se lo cabecearía y no a donde pica, y solo si llega antes
        /// y sin irse lejos; si no, se queda en su arco para el cabezazo (D-366). A lo demás va al punto de caída. Devuelve si salió.
        /// </summary>
        private bool KeeperClaimsHighBall(MatchPlayer keeper, TeamState team)
        {
            MovesConfig m = Config.Moves;
            if (Owner != null || LastToucher == null || LastToucher.Team == team.Index || !PredictLanding(out Vec2 landing, out float time))
            {
                return false;
            }

            if (!Pitch.InPenaltyArea(team.DefendedEnd, landing) || Vec2.Distance(keeper.Pos, landing) > m.KeeperClaimRadius || Ball.Vel.HorizontalLength < Config.Player.ShotMinSpeed * 0.2f)
            {
                return false;
            }

            if (FullSided && _crossLive && HeadingPoint(out Vec2 meeting))
            {
                return KeeperClaimsCross(keeper, team, meeting);
            }

            // Solo sale si llega antes que cualquier rival al punto de caída.
            float arrive = Vec2.Distance(keeper.Pos, landing) / MathF.Max(keeper.TopSpeed, 1f);
            if (arrive > time + 0.3f || (FullSided && NearestOpponentDistance(landing, team.Index) / MathF.Max(keeper.TopSpeed, 1f) < MathF.Max(arrive, time)
                                         && Vec2.Distance(landing, Pitch.GoalCenter(team.DefendedEnd)) > m.KeeperCrossRange))
            {
                return false;
            }

            keeper.Target = landing;
            keeper.SpeedFactor = 1f;
            return true;
        }

        /// <summary>Sale a descolgar el centro si cae cerca de su arco y llega a tiempo de saltar.</summary>
        private bool KeeperClaimsCross(MatchPlayer keeper, TeamState team, Vec2 meeting)
        {
            MovesConfig m = Config.Moves;
            HeadingTime(out _, out float seconds);
            float range = m.KeeperCrossRange * KeeperStyle(keeper, Config.Ai.KeeperRushStyle);
            float run = MathF.Max(0f, Vec2.Distance(keeper.Pos, meeting) - Config.Aerial.KeeperReach) / MathF.Max(keeper.TopSpeed, 1f);
            if (Vec2.Distance(meeting, Pitch.GoalCenter(team.DefendedEnd)) > range || run + m.KeeperCrossMargin > seconds)
            {
                return false;
            }

            keeper.Target = meeting;
            keeper.SpeedFactor = 1f;
            return true;
        }

        /// <summary>Compañero libre y adelantado al que el arquero puede mandar un pase largo o un saque; null si no hay.</summary>
        private MatchPlayer KeeperDistributionTarget(MatchPlayer keeper)
        {
            MovesConfig m = Config.Moves;
            TeamState team = Teams[keeper.Team];
            MatchPlayer best = null;
            float bestScore = float.MinValue;
            for (int i = team.FirstOutfield; i < team.Players.Length; i++)
            {
                MatchPlayer t = team.Players[i];
                float distance = Vec2.Distance(t.Pos, keeper.Pos);
                if (t.SentOff || distance > m.KeeperDistributionRange || distance < Config.Ai.PassMinDistance)
                {
                    continue;
                }

                float free = NearestOpponentDistance(t.Pos, keeper.Team);
                float progress = Pitch.Progress(team.AttackDirection, t.Pos.X);
                if (free < m.KeeperDistributionFreeDistance || progress < m.KeeperDistributionMinProgress)
                {
                    continue;
                }

                float score = progress + free / 20f - distance / 120f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = t;
                }
            }

            return best;
        }

        /// <summary>
        /// Arquero: un balón suelto que va hacia su arco y entraría (aunque lo haya tocado un compañero: pase atrás corto o despeje flojo) se corta antes de la línea. Busca el
        /// primer punto de su trayectoria al que llega a tiempo; si no llega, se coloca sobre la línea. Devuelve si salió.
        /// </summary>
        private bool KeeperStopsBallHeadedForGoal(MatchPlayer keeper, TeamState team)
        {
            float end = team.DefendedEnd;
            Vec2 velocity = Ball.Vel.Horizontal;
            if (Owner != null || velocity.X * end <= 0.5f || velocity.Length < 1f || Ball.Pos.Z > Config.Player.ControlMaxHeight * 2f)
            {
                return false;
            }

            float lineX = end * (Pitch.HalfLength - Config.Tuning.KeeperGoalInset);
            float toLine = (lineX - Ball.Pos.X) / velocity.X;
            if (toLine <= 0f || toLine > Config.Moves.KeeperStopHorizon)
            {
                return false;
            }

            float yAtLine = Ball.Pos.Y + velocity.Y * toLine;
            if (MathF.Abs(yAtLine) > Pitch.GoalHalfWidth + Config.Moves.KeeperStopMargin)
            {
                return false;
            }

            float runSpeed = keeper.TopSpeed;
            Vec2 target = new Vec2(lineX, yAtLine);
            for (float t = Config.Ai.InterceptStep; t <= toLine; t += Config.Ai.InterceptStep)
            {
                Vec2 point = Ball.Pos.Horizontal + velocity * t;
                if (Vec2.Distance(keeper.Pos, point) / runSpeed <= t)
                {
                    target = point;
                    break;
                }
            }

            keeper.Target = target;
            keeper.SpeedFactor = 1f;
            return true;
        }
    }
}
