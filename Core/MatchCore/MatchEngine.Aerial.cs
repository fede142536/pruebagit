using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    // Juego aéreo en el área: quién gana el centro (cabeceo, salto y fuerza) y qué hace con la cabeza.
    public sealed partial class MatchEngine
    {
        private bool _crossLive;
        private bool _crossFromSetPiece; // el centro en vuelo salió de un córner o de un tiro libre

        /// <summary>
        /// Mientras un centro vuela hacia el área, los más cercanos a la caída de cada equipo van a disputarlo y los demás
        /// atacantes se quedan en el área (antes volvían a su puesto y nadie llegaba a cabecear). Devuelve si el jugador tiene orden.
        /// </summary>
        private bool AttackCross(MatchPlayer p, TeamState team)
        {
            AerialConfig c = Config.Aerial;
            if (!_crossLive || Owner != null || _lastKicker == null || c.Reach <= 0f || p == _lastKicker)
            {
                return false;
            }

            float end = Teams[_lastKicker.Team].AttackDirection;
            if (!HeadingPoint(out Vec2 point) || !Pitch.InPenaltyArea(end, point))
            {
                return false;
            }

            float mine = Vec2.Distance(p.Pos, point);
            int closer = 0;
            for (int i = team.FirstOutfield; i < team.Players.Length; i++)
            {
                MatchPlayer mate = team.Players[i];
                if (mate != p && !mate.SentOff && mate != _lastKicker && Vec2.Distance(mate.Pos, point) < mine)
                {
                    closer++;
                }
            }

            if (mine <= c.AttackRadius && closer < c.Challengers)
            {
                // El segundo no va al mismo punto: cubre un paso más allá, por si el balón pasa de largo.
                Vec2 beyond = Ball.Vel.Horizontal.Normalized * (closer * c.SecondOffset);
                p.Target = Pitch.Clamp(point + beyond, Config.Tuning.TargetMargin);
                p.SpeedFactor = 1f;
                return true;
            }

            if (p.Team == _lastKicker.Team && p.RunOrderTimer <= 0f && Pitch.InPenaltyArea(end, p.Pos))
            {
                p.Target = p.Pos;
                p.SpeedFactor = 0f;
                return true;
            }

            return false;
        }

        /// <summary>El córner espera (con tope) a que lleguen al área los que van a rematar; en corto no hace falta.</summary>
        private bool CornerAttackersReady()
        {
            if (_cornerRoutine == CornerRoutine.Short || HumanTakes(Teams[_restart.Team]))
            {
                return true;
            }

            TeamState team = Teams[_restart.Team];
            int there = 0;
            for (int i = 2; i < team.Players.Length; i++)
            {
                MatchPlayer p = team.Players[i];
                if (!p.SentOff && p != _taker && Vec2.Distance(p.Pos, p.Target) <= Config.Aerial.CornerInPlace)
                {
                    there++;
                }
            }

            return there >= Config.Aerial.CornerMinAttackers;
        }

        /// <summary>Dónde estará el balón cuando baje a la altura de cabeceo; falso si ya bajó o no llega a subir tanto.</summary>
        private bool HeadingPoint(out Vec2 point)
        {
            point = Ball.Pos.Horizontal;
            float g = Config.Ball.Gravity;
            float discriminant = Ball.Vel.Z * Ball.Vel.Z + 2f * g * (Ball.Pos.Z - Config.Aerial.ContactHeight);
            if (discriminant < 0f)
            {
                return false;
            }

            float seconds = (Ball.Vel.Z + MathF.Sqrt(discriminant)) / g;
            point += Ball.Vel.Horizontal * seconds;
            return seconds > 0f;
        }

        /// <summary>
        /// Un centro que baja dentro del área se disputa por arriba: entre los que llegan a cabecearlo gana el mejor en cabeceo,
        /// salto y fuerza, con algo de azar. El atacante remata, el defensor rechaza y el arquero, si sale y gana, la descuelga.
        /// Devuelve verdadero si alguien la jugó.
        /// </summary>
        private bool TryAerialDuel()
        {
            AerialConfig c = Config.Aerial;
            if (!_crossLive || Ball.Vel.Z >= 0f || Ball.Pos.Z > c.MaxHeight || Ball.Pos.Z < c.MinHeight || _lastKicker == null)
            {
                return false;
            }

            int attacking = _lastKicker.Team;
            Vec2 at = Ball.Pos.Horizontal;
            if (!Pitch.InPenaltyArea(Teams[attacking].AttackDirection, at))
            {
                return false;
            }

            MatchPlayer winner = null;
            float best = float.MinValue;
            for (int i = 0; i < Players.Length; i++)
            {
                MatchPlayer p = Players[i];
                float distance = Vec2.Distance(p.Pos, at);
                if (p.SentOff || p.KickTimer > 0f || p.SlideTimer > 0f || p.RecoverTimer > 0f || distance > (p.IsKeeper && p.Team != attacking ? c.KeeperReach : c.Reach))
                {
                    continue;
                }

                if (p.Team == attacking && p.IsKeeper && !_keeperUp[p.Team])
                {
                    continue;
                }

                float score = AerialStrength(p, attacking) - c.DistanceWeight * distance + _rng.NextGaussian(0f, c.Luck);
                if (score > best)
                {
                    best = score;
                    winner = p;
                }
            }

            if (winner == null)
            {
                return false;
            }

            _crossLive = false;
            if ((winner.IsKeeper && winner.Team != attacking) || !WantsHeader(winner, attacking))
            {
                GainPossession(winner);
                return true;
            }

            if (OnTouch(winner, true))
            {
                return true; // estaba en fuera de juego
            }

            CountPossessionChange(winner);
            if (winner.Team == attacking)
            {
                HeadAtGoal(winner);
            }
            else
            {
                HeadAway(winner);
            }

            return true;
        }

        /// <summary>
        /// La IA siempre cabecea. A los del equipo de la persona hay que pedírselo (TIRO para rematar; TIRO o DESPEJE para rechazar):
        /// si no, bajan el balón y lo controlan, para que nadie patee sin que se lo pidan.
        /// </summary>
        private bool WantsHeader(MatchPlayer p, int attacking)
        {
            TeamState team = Teams[p.Team];
            return !team.IsHuman || team.Input.Shoot || (p.Team != attacking && team.Input.Clear);
        }

        private float AerialStrength(MatchPlayer p, int attacking)
        {
            AerialConfig c = Config.Aerial;
            if (p.IsKeeper && p.Team != attacking)
            {
                return c.KeeperBase + c.KeeperSkill * 0.5f * (p.Skill(AttributeId.Handling) + p.Skill(AttributeId.GoalkeeperPositioning));
            }

            float skill = c.HeadingWeight * p.Skill(AttributeId.Heading) + c.JumpingWeight * p.Skill(AttributeId.Jumping)
                          + c.StrengthWeight * p.Skill(AttributeId.Strength);
            if (p.Team == attacking)
            {
                return _crossFromSetPiece && Teams[attacking].SetPieceSpecialist ? skill + c.SetPieceSpecialistBonus : skill;
            }

            return skill + c.DefenderBonus; // el que defiende está de frente al balón
        }

        private void HeadAtGoal(MatchPlayer p)
        {
            AerialConfig c = Config.Aerial;
            TeamState team = Teams[p.Team];
            Vec2 origin = Ball.Pos.Horizontal;
            Vec2 goal = Pitch.GoalCenter(team.AttackDirection);
            float heading = p.Skill(AttributeId.Heading);
            float aimY = team.IsHuman ? HumanAimY(p, team, team.Input) : float.NaN;
            if (float.IsNaN(aimY))
            {
                aimY = (GoalGuardY(1 - p.Team) > 0f ? -1f : 1f) * (Pitch.GoalHalfWidth - Config.Ai.ShotCornerMargin);
            }

            Vec2 delta = new Vec2(goal.X, aimY) - origin;
            float distance = MathF.Max(delta.Length, 1f);
            float error = (1f - c.ErrorSkill * heading) * (team.IsHuman ? team.Difficulty.PlayerErrorScale : team.Difficulty.ShotErrorScale) * FatigueError(p);
            float angle = delta.Angle + _rng.NextGaussian(0f, c.AngleErrorDeg * MathUtil.Deg2Rad * error);
            float speed = MathUtil.Lerp(c.ShotSpeedMin, c.ShotSpeedMax, heading);
            float flight = distance / speed;
            float height = MathUtil.Lerp(Config.Tuning.ShotMinHeight, Config.Tuning.ShotMaxHeight, _rng.NextFloat());
            float vertical = (height - Ball.Pos.Z) / flight + 0.5f * Config.Ball.Gravity * flight + _rng.NextGaussian(0f, c.VerticalError * error);
            Vec2 flat = Vec2.FromAngle(angle) * speed;
            Ball.Vel = new Vec3(flat.X, flat.Y, vertical);
            Ball.Spin = 0f;
            p.Heading = angle;
            AfterKick(p, KickKind.Shot, null);
            p.Action = PlayerAction.Header;
            if (team.IsHuman)
            {
                ConsumeKick(team);
            }
        }

        /// <summary>Rechazo de cabeza: lejos del arco y hacia la banda más cercana; con mal cabeceo sale para cualquier lado (también al córner).</summary>
        private void HeadAway(MatchPlayer p)
        {
            AerialConfig c = Config.Aerial;
            Vec2 away = new Vec2(Teams[p.Team].AttackDirection, (Ball.Pos.Y >= 0f ? 1f : -1f) * c.ClearSide).Normalized;
            float angle = away.Angle + _rng.NextGaussian(0f, c.ClearErrorDeg * MathUtil.Deg2Rad * (1f - c.ErrorSkill * p.Skill(AttributeId.Heading)));
            Vec2 flat = Vec2.FromAngle(angle) * c.ClearSpeed;
            Ball.Vel = new Vec3(flat.X, flat.Y, c.ClearLift);
            Ball.Spin = 0f;
            AfterKick(p, KickKind.Clearance, null);
            p.Action = PlayerAction.Header;
            if (Teams[p.Team].IsHuman)
            {
                ConsumeKick(Teams[p.Team]);
            }
        }
    }
}
