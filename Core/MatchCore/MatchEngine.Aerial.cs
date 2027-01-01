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
        private Vec3 _dropFor, _dropWith; // estado del balón para el que vale la caída calculada
        private Vec2 _dropPoint;
        private float _dropSeconds;
        private bool _dropComes;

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
        private bool HeadingPoint(out Vec2 point) => HeadingTime(out point, out _);

        private bool HeadingTime(out Vec2 point, out float seconds)
        {
            if (Ball.Pos.X != _dropFor.X || Ball.Pos.Y != _dropFor.Y || Ball.Pos.Z != _dropFor.Z || Ball.Vel.X != _dropWith.X || Ball.Vel.Y != _dropWith.Y || Ball.Vel.Z != _dropWith.Z)
            {
                _dropFor = Ball.Pos; // lo preguntan varios jugadores por paso: se calcula una vez
                _dropWith = Ball.Vel;
                _dropComes = BallPhysics.DropTo(Ball, Config.Ball, Config.Aerial.ContactHeight, Config.Aerial.FlightStep, out _dropPoint, out _dropSeconds);
            }

            point = _dropPoint;
            seconds = _dropSeconds;
            return _dropComes;
        }

        /// <summary>
        /// Un centro que baja dentro del área se disputa por arriba: entre los que llegan a cabecearlo gana el mejor en cabeceo,
        /// salto y fuerza, con algo de azar. El atacante remata, el defensor rechaza y el arquero, si sale y gana, la descuelga.
        /// Devuelve verdadero si alguien la jugó.
        /// </summary>
        private bool TryAerialDuel()
        {
            AerialConfig c = Config.Aerial;
            if (!_crossLive || Ball.Vel.Z >= 0f || Ball.Pos.Z > c.JumpHeight || Ball.Pos.Z < c.MinHeight || _lastKicker == null)
            {
                return false;
            }

            int attacking = _lastKicker.Team;
            bool coming = HeadingPoint(out Vec2 at);
            if (!coming) at = Ball.Pos.Horizontal; // un centro que ya bajó de la altura ideal todavía se puede peinar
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
                if (p.SentOff || p.KickTimer > 0f || p.SlideTimer > 0f || p.RecoverTimer > 0f || MustLetGo(p) || p == _lastKicker || distance > (p.IsKeeper && p.Team != attacking ? c.KeeperReach : HeaderReach(p)))
                {
                    continue;
                }

                if (p.Team == attacking && p.IsKeeper && !_keeperUp[p.Team])
                {
                    continue;
                }

                float score = AerialStrength(p, attacking) - c.DistanceWeight * distance + _rng.NextGaussian(0f, c.Luck);
                if (Teams[p.Team].IsHuman && WantsHeader(p, attacking))
                {
                    float age = (TickCount - _headerOrderTick[p.Team]) * _dt;
                    float timely = age <= HeaderWindow ? 1f : 0f;
                    score += c.HumanTimingBonus * (1f + timely * 1.7f);
                }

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

            return BeginStrike(winner, true);
        }

        /// <summary>El que ganó el centro lo juega: de cabeza o, si es de la persona y no lo pidió, lo baja y lo controla.</summary>
        private void PlayHeader(MatchPlayer p)
        {
            p.DiveHeight = Ball.Pos.Z;
            int attacking = _lastKicker != null ? _lastKicker.Team : p.Team;
            _crossLive = false;
            if ((p.IsKeeper && p.Team != attacking) || !WantsHeader(p, attacking))
            {
                GainPossession(p);
                return;
            }

            if (OnTouch(p, true))
            {
                return; // estaba en fuera de juego
            }

            CountPossessionChange(p);
            if (Teams[p.Team].IsHuman)
            {
                HumanHeader(p, Teams[p.Team], attacking);
            }
            else if (p.Team == attacking)
            {
                HeadAtGoal(p);
            }
            else
            {
                HeadAway(p);
            }
        }

        /// <summary>
        /// La IA siempre cabecea. A los del equipo de la persona hay que pedírselo (TIRO para rematar, PASE para bajarla a un compañero;
        /// defendiendo alcanza con PRESIÓN): si no, bajan el balón y lo controlan, para que nadie patee sin que se lo pidan.
        /// </summary>
        private bool WantsHeader(MatchPlayer p, int attacking)
        {
            TeamState team = Teams[p.Team];
            return !team.IsHuman || WantsKick(team) || (p.Team != attacking && team.Input.Press);
        }

        /// <summary>Cabezazo de la persona según lo que pidió: remate, pase o rechazo.</summary>
        private void HumanHeader(MatchPlayer p, TeamState team, int attacking)
        {
            MatchInput input = team.Input;
            bool held = !HasKickInput(input);
            if (p.Team != attacking && !input.Pass && !input.Through && !input.Cross)
            {
                HeadAway(p); // defendiendo, lejos del arco propio
            }
            else if (WantsShot(team) && Vec2.Distance(Ball.Pos.Horizontal, Pitch.GoalCenter(team.AttackDirection)) <= Config.Aerial.ShotRange)
            {
                HeadAtGoal(p);
            }
            else if (input.Clear)
            {
                HeadAway(p);
            }
            else
            {
                HeadPass(p, team, input);
            }

            ConsumeKick(team);
            team.HoldSpent = held && (input.ShootHeld || input.PassHeld);
        }

        /// <summary>Pase de cabeza (o peinada, con el pase al espacio): al compañero apuntado, para que le caiga en el pie.</summary>
        private void HeadPass(MatchPlayer p, TeamState team, MatchInput input)
        {
            AerialConfig c = Config.Aerial;
            Vec2 origin = Ball.Pos.Horizontal;
            ChooseHumanTarget(p, team, input, input.Through, 0f, out Vec2 point, out MatchPlayer target, c.PassMaxDistance);
            Vec2 delta = point - origin;
            float distance = MathUtil.Clamp(delta.Length, 1f, c.PassMaxDistance);
            float error = (1f - c.ErrorSkill * p.Skill(AttributeId.Heading)) * team.Difficulty.PlayerErrorScale * FatigueError(p);
            float angle = delta.Angle + _rng.NextGaussian(0f, c.PassErrorDeg * MathUtil.Deg2Rad * error);
            float speed = MathUtil.Lerp(c.PassSpeedMin, c.PassSpeedMax, distance / c.PassMaxDistance);
            LaunchHeader(p, angle, speed, distance, c.PassArrivalHeight, 0f);
            AfterKick(p, KickKind.Pass, target);
            p.Action = PlayerAction.Header;
        }

        /// <summary>Le da al balón la velocidad para que pase a cierta altura a cierta distancia, y al cuerpo la dirección del golpe.</summary>
        private void LaunchHeader(MatchPlayer p, float angle, float speed, float distance, float height, float verticalError)
        {
            float flight = distance / speed;
            Vec2 flat = Vec2.FromAngle(angle) * speed;
            Ball.Vel = new Vec3(flat.X, flat.Y, (height - Ball.Pos.Z) / flight + 0.5f * Config.Ball.Gravity * flight + verticalError);
            Ball.Spin = 0f;
            p.Heading = angle;
        }

        private float HeaderReach(MatchPlayer p) => Config.Aerial.Reach * (0.89f + 0.30f * p.Skill(AttributeId.Jumping));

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
            float height = MathUtil.Lerp(Config.Tuning.ShotMinHeight, Config.Tuning.ShotMaxHeight, _rng.NextFloat());
            LaunchHeader(p, angle, speed, distance, height, _rng.NextGaussian(0f, c.VerticalError * error));
            AfterKick(p, KickKind.Shot, null);
            p.Action = PlayerAction.Header;
        }

        /// <summary>Rechazo de cabeza: lejos del arco y hacia la banda más cercana; con mal cabeceo sale para cualquier lado (también al córner).</summary>
        private void HeadAway(MatchPlayer p)
        {
            AerialConfig c = Config.Aerial;
            TeamState team = Teams[p.Team];
            Vec2 away = ClearDirection(team, new Vec2(team.AttackDirection, (Ball.Pos.Y >= 0f ? 1f : -1f) * c.ClearSide).Normalized);
            float angle = away.Angle + _rng.NextGaussian(0f, c.ClearErrorDeg * MathUtil.Deg2Rad * (1f - c.ErrorSkill * p.Skill(AttributeId.Heading)));
            Vec2 flat = Vec2.FromAngle(angle) * c.ClearSpeed;
            Ball.Vel = new Vec3(flat.X, flat.Y, c.ClearLift);
            Ball.Spin = 0f;
            AfterKick(p, KickKind.Clearance, null);
            p.Action = PlayerAction.Header;
        }

        /// <summary>El envío que acaba de salir va por arriba y cae en el área que ataca ese equipo: se disputa de cabeza, salga de un centro, de un tiro libre o de un pase largo.</summary>
        private bool FallsInTheBox(int team) =>
            FullSided && Ball.Vel.Z > 0f && HeadingPoint(out Vec2 drop) && Pitch.InPenaltyArea(Teams[team].AttackDirection, drop);
    }
}
