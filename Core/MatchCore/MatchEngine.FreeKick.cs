using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    /// <summary>
    /// Tiro libre de la persona cerca del área (D-310): como un penal, con el arco de frente, la mira y la barra de precisión. PASE y CENTRO siguen
    /// estando. De más lejos, muy de costado, si es indirecto o en el 3 contra 3, se juega como siempre.
    /// </summary>
    public sealed partial class MatchEngine
    {
        private bool _aimedLive; // el tiro libre con mira ya salió del pie

        /// <summary>El saque es un tiro libre directo de la persona desde donde se le puede pegar al arco.</summary>
        private bool AimedKick => _restart.Kind == RestartKind.FreeKick && !_restart.Indirect && Teams[_restart.Team].IsHuman && _shootout == null
                                  && (FullSided || _practiceOn) && SeesTheGoal(_restart.Position, Teams[_restart.Team].AttackDirection);

        /// <summary>El que saca toma carrera: penales y tiros libres con mira.</summary>
        private bool RunsUp => ManualPenalty || AimedKick;

        /// <summary>Se está por patear (o ya va hacia el arco) un tiro libre de la persona cerca del área: la cámara va detrás de la pelota.</summary>
        public bool FreeKickScene => AimedKick && ((_aimedLive && _shotLive && Phase == MatchPhase.Playing)
            || (Phase == MatchPhase.SetPiece && !_boxCutPending && (_boxCutDone || _practiceOn)));

        /// <summary>La persona tiene que patear un tiro libre con mira y todavía puede apuntar.</summary>
        /// <param name="team">Equipo.</param>
        public bool FreeKickToTake(int team) => FreeKickScene && _restart.Team == team && Phase == MatchPhase.SetPiece && !_pendingExec;

        /// <summary>Desde ahí el arco se ve lo bastante cerca y de frente para apuntarle.</summary>
        private bool SeesTheGoal(Vec2 from, float dir)
        {
            FreeKickConfig c = Config.FreeKick;
            Vec2 goal = Pitch.GoalCenter(dir), post = new Vec2(0f, Pitch.GoalHalfWidth);
            float opening = MathF.Abs(MathUtil.AngleDiff((goal + post - from).Angle, (goal - post - from).Angle));
            return Vec2.Distance(from, goal) <= c.MaxDistance && opening >= c.MinOpeningDeg * MathUtil.Deg2Rad;
        }

        /// <summary>Remate de la persona con la mira, de penal o de tiro libre: va a donde apuntó si le pegó en el verde; más fuerte, con más error.</summary>
        private void ShootByHand(MatchPlayer p, TeamState team, MatchInput input)
        {
            bool penalty = _restart.Kind == RestartKind.Penalty;
            PenaltyConfig c = Config.Penalty;
            FreeKickConfig f = Config.FreeKick;
            float power = HandPower(input);
            float y, z;
            if (input.HasAim)
            {
                TakeAim(input.AimSide, input.AimHeight, out y, out z);
            }
            else
            {
                y = HumanAimY(p, team, input);
                float inside = Pitch.GoalHalfWidth - c.PostMargin;
                y = float.IsNaN(y) ? (penalty ? 0f : GoalGuardY(1 - p.Team) > 0f ? -inside : inside) : MathUtil.Clamp(y, -inside, inside);
                z = HumanShotHeight(power); // sin mira, la altura la da la carga, como en juego (D-286)
                if (penalty)
                {
                    PenaltyAim(0f, _rng.NextFloat(), out _, out z);
                }
            }

            if (penalty)
            {
                RememberSide(y);
            }

            float distance = Vec2.Distance(Ball.Pos.Horizontal, new Vec2(team.AttackDirection * Pitch.HalfLength, y));
            float skill = 0.5f * (p.Skill(AttributeId.Finishing) + p.Skill(AttributeId.Composure));
            float error = (penalty ? MathUtil.Lerp(c.ErrorSoftDeg, c.ErrorHardDeg, power * power) * (1f - c.ErrorSkill * skill)
                              : MathUtil.Lerp(f.ErrorSoftDeg, f.ErrorHardDeg, power * power) * (1f - f.ErrorSkill * skill) * CurveError(p, _kickCurve))
                          * MathUtil.Deg2Rad * team.Difficulty.PlayerErrorScale * FatigueError(p) * TalkError(p) * RivalryPressure(p) * CrowdError(p);
            TrackPracticeShot(p, power, new Vec2(team.AttackDirection * Pitch.HalfLength, y) - Ball.Pos.Horizontal, z, true);
            float speed = HandSpeed(p, power, _kickCurve);
            error *= SpoilTheShot(distance, ref y, ref z, ref speed);
            BallFlight flight = FlightOf(p, CurveSpin(p, _kickCurve, _kickCurveStrength), _kickEffect, power);
            _penaltyY = y;
            _penaltyZ = z;
            AimThrough(new Vec3(team.AttackDirection * Pitch.HalfLength, y, z), speed, flight, out float angle, out float loft);
            Ballistics.Launch(Ball, Vec2.FromAngle(angle + _rng.NextGaussian(0f, error)), speed, MathF.Max(0f, loft + _rng.NextGaussian(0f, error)), flight);
            AfterKick(p, KickKind.Shot, null);
            _aimedLive = !penalty;
            if (penalty && _shootout != null)
            {
                _shootoutKickLive = true;
                _shootoutKickTimer = Config.Rules.ShootoutKickSeconds;
            }
        }

        private float HandPower(in MatchInput input) => input.Shoot && input.ShootPower > 0f ? MathUtil.Clamp01(input.ShootPower)
            : _restart.Kind == RestartKind.Penalty ? Config.Penalty.DefaultPower : Config.FreeKick.DefaultPower;

        private float HandSpeed(MatchPlayer p, float power, int curve)
        {
            FreeKickConfig f = Config.FreeKick;
            return _restart.Kind == RestartKind.Penalty
                ? MathUtil.Lerp(Config.Penalty.SpeedMin, Config.Penalty.SpeedMax, power)
                : MathUtil.Lerp(f.SpeedMin, f.SpeedMax, power) * (1f - f.SpeedSkill * (1f - p.Skill(AttributeId.Shooting))) * CurveSpeed(p, curve);
        }

        /// <summary>
        /// Recorrido que haría un tiro libre bien pegado con la mira, la fuerza y la comba de este momento, para dibujarlo. No cambia nada del partido.
        /// </summary>
        /// <param name="input">Mira, fuerza y comba.</param>
        /// <param name="path">Se llena con puntos repartidos entre la pelota y el arco.</param>
        /// <returns>Cuántos puntos hay (0 si no se está por patear uno).</returns>
        public int PreviewFreeKick(in MatchInput input, Vec3[] path)
        {
            if (_taker == null || !FreeKickToTake(_restart.Team))
            {
                return 0;
            }

            float goal = Teams[_restart.Team].AttackDirection * Pitch.HalfLength;
            TakeAim(input.AimSide, input.AimHeight, out float y, out float z);
            float power = HandPower(input), speed = HandSpeed(_taker, power, input.Curve);
            BallFlight flight = HandFlight(_taker, input, power);
            AimThrough(new Vec3(goal, y, z), speed, flight, out float angle, out float loft);
            _shotProbe.Pos = Ball.Pos;
            Ballistics.Launch(_shotProbe, Vec2.FromAngle(angle), speed, loft, flight);

            int written = 0;
            float start = Ball.Pos.X, side = MathF.Sign(goal - start);
            for (int i = 0; i < (int)(6f / _dt) && written < path.Length; i++)
            {
                Vec3 before = _shotProbe.Pos;
                if (BallPhysics.Step(_shotProbe, _dt, Config.Ball, Pitch) != BallHit.None)
                    break;

                Vec3 after = _shotProbe.Pos;
                if (after.X * side <= before.X * side) break;
                while (written < path.Length)
                {
                    float x = MathUtil.Lerp(start, goal, (written + 1f) / path.Length);
                    if ((after.X - x) * side < 0f) break;
                    float part = (x - before.X) / (after.X - before.X);
                    path[written++] = before + (after - before) * part;
                }
            }

            return written;
        }
    }
}
