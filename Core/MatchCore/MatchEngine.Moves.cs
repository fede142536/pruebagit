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
            for (int i = 0; i < Players.Length; i++)
            {
                MatchPlayer p = Players[i];
                p.SkillTimer = MathF.Max(0f, p.SkillTimer - dt);
                p.SkillCooldown = MathF.Max(0f, p.SkillCooldown - dt);
                p.ChargeCooldown = MathF.Max(0f, p.ChargeCooldown - dt);
                p.RunOrderTimer = MathF.Max(0f, p.RunOrderTimer - dt);
                p.Containing = false;
                p.Shielding = false;
            }
        }

        /// <summary>Error extra al patear hacia el lado del pie malo (hasta <see cref="MovesConfig.WeakFootError"/> si no tiene técnica).</summary>
        /// <param name="p">Pateador.</param>
        /// <param name="kickAngle">Dirección de la patada (rad).</param>
        private float WeakFootFactor(MatchPlayer p, float kickAngle)
        {
            MovesConfig m = Config.Moves;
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
            MovesConfig m = Config.Moves;
            if (p.SkillCooldown > 0f || Owner != p || KeeperHolding(p))
            {
                return;
            }

            Vec2 stick = input.Move.Length > Config.Tuning.HumanMoveDeadZone ? input.Move.Normalized : Vec2.FromAngle(p.Heading);
            float relative = MathF.Abs(MathUtil.AngleDiff(stick.Angle, p.Heading));
            PlayerAction kind = relative < 0.25f * MathF.PI ? PlayerAction.StepOver : relative > 0.75f * MathF.PI ? PlayerAction.Roulette : PlayerAction.Feint;
            p.SkillCooldown = m.SkillCooldown;
            p.Stamina = MathUtil.Clamp01(p.Stamina - m.SkillStaminaCost);

            float pressure = 1f - MathUtil.Clamp01(NearestOpponentDistance(p.Pos, p.Team) / Config.Tuning.PressureRange);
            float chance = m.SkillBaseSuccess + m.SkillDribblingWeight * p.Skill(AttributeId.Dribbling) + m.SkillAgilityWeight * p.Skill(AttributeId.Agility)
                           - m.SkillPressurePenalty * pressure;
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
                p.Pos = Pitch.Clamp(p.Pos + shift, Config.Pitch.PlayerMargin);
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
            TackleOutcome outcome = Rules.ResolveTackle(_rng.NextFloat(), _rng.NextFloat(), foul, win);
            if (outcome == TackleOutcome.Foul)
            {
                CommitFoul(p, owner);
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

            float limit = team.OffsideLine - dir * Config.Ai.OffsideMargin;
            float x = best.Pos.X + dir * m.CallAhead;
            if (dir * x > dir * limit)
            {
                x = limit;
            }

            best.RunOrderTarget = Pitch.Clamp(new Vec2(x, best.Pos.Y + stick.Y * m.CallAhead * 0.5f), Config.Tuning.TargetMargin);
            best.RunOrderTimer = m.CallSeconds;
            best.DecisionTimer = 0f;
        }
    }
}
