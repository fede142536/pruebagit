using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    /// <summary>
    /// Penales a mano (D-271): la persona patea los suyos con una mira sobre el arco y ataja los del rival eligiendo a dónde se tira, en el partido,
    /// en la tanda y en el entrenamiento. El que patea toma carrera; el arquero (el de la persona y el de la IA) elige un lugar y ataja si la pelota
    /// pasa cerca de ahí: a contrapié no hay milagros. Entre dos equipos de la IA todo sigue como estaba.
    /// </summary>
    public sealed partial class MatchEngine
    {
        private bool _runUp;            // el que patea ya arrancó
        private float _runUpClock, _penaltyWait;
        private Vec2 _runFrom, _runTo;
        private float _penaltyY, _penaltyZ;  // a dónde patea la IA (m, en el plano del arco)
        private float _penaltyHint;          // hacia qué lado se perfila (−1, 0 o 1, en Y del campo)
        private bool _diveChosen;
        private float _diveY, _diveZ;        // a dónde se tira el arquero (m)
        private readonly int[] _penaltySides = new int[3]; // penales de la persona: a la izquierda (−Y), al medio y a la derecha (+Y)

        /// <summary>Hay un penal con una persona de un lado: se patea y se ataja a mano.</summary>
        private bool ManualPenalty => _restart.Kind == RestartKind.Penalty && (Teams[0].IsHuman || Teams[1].IsHuman);

        /// <summary>El penal ya salió del pie y todavía no se resolvió.</summary>
        private bool PenaltyInFlight => _shotFromSpot && _shotLive && Phase == MatchPhase.Playing && ManualPenalty;

        /// <summary>Se está por patear (o ya va hacia el arco) un penal con una persona de un lado: la cámara va detrás del que patea.</summary>
        public bool PenaltyScene => ManualPenalty && (PenaltyInFlight || (Phase == MatchPhase.SetPiece && (_boxCutDone || _shootout != null || _practiceOn)));

        /// <summary>El que patea el penal ya arrancó la carrera.</summary>
        public bool PenaltyRunUp => _runUp;

        /// <summary>Un equipo tiene que atajar un penal ahora: vale elegir el palo (<see cref="MatchInput.Dive"/>).</summary>
        /// <param name="team">Equipo.</param>
        public bool PenaltyToSave(int team) => PenaltyScene && _restart.Team != team && Teams[team].HasKeeper && Teams[team].Players[0].IsKeeper && !_saveRolled;

        /// <summary>Un equipo de la persona tiene que patear un penal y todavía puede apuntar.</summary>
        /// <param name="team">Equipo.</param>
        public bool PenaltyToTake(int team) => PenaltyScene && _restart.Team == team && Teams[team].IsHuman && Phase == MatchPhase.SetPiece && !_pendingExec;

        /// <summary>Punto del plano del arco que corresponde a una mira.</summary>
        /// <param name="side">De −1 a 1 a lo ancho del arco (Y del campo).</param>
        /// <param name="height">De 0 (al ras) a 1 (debajo del travesaño).</param>
        /// <param name="y">Metros desde el medio del arco.</param>
        /// <param name="z">Altura (m).</param>
        public void PenaltyAim(float side, float height, out float y, out float z)
        {
            PenaltyConfig c = Config.Penalty;
            y = MathUtil.Clamp(side, -1f, 1f) * (Pitch.GoalHalfWidth - c.PostMargin);
            z = MathUtil.Lerp(c.AimLow, Config.Pitch.GoalHeight - c.BarMargin, MathUtil.Clamp01(height));
        }

        // ------------------------------------------------------------------ el que patea

        private void ResetPenalty()
        {
            _runUp = _diveChosen = false;
            _runUpClock = _penaltyWait = 0f;
        }

        /// <summary>Desde dónde arranca: atrás de la pelota y cruzado, del lado del pie malo.</summary>
        private Vec2 RunUpSpot(MatchPlayer taker)
        {
            PenaltyConfig c = Config.Penalty;
            float dir = Teams[_restart.Team].AttackDirection;
            float foot = taker != null && taker.FootHash < Config.Moves.LeftFootedShare ? -1f : 1f;
            return _restart.Position + new Vec2(-dir * c.RunUp, dir * foot * c.RunUpSide);
        }

        /// <summary>Lugar de los demás en el borde del área, a los costados: el medio queda libre para que se vea el arco desde atrás del que patea.</summary>
        private float PenaltyWaitY(MatchPlayer p, bool taking)
        {
            PenaltyConfig c = Config.Penalty;
            float rank = p.Slot - 5.5f, side = rank < 0f ? -1f : 1f;
            float y = c.WaitClear + (MathF.Abs(rank) - 0.5f) * c.WaitStep + (taking ? c.WaitOffset : 0f);
            return side * MathF.Min(y, Pitch.HalfWidth - Config.Tuning.TargetMargin);
        }

        /// <summary>El que patea está en su lugar para sacar.</summary>
        private bool TakerInPlace => ManualPenalty
            ? _runUp || Vec2.Distance(_taker.Pos, TakerSpot()) <= Config.Tuning.TakerStopDistance + 0.2f
            : Vec2.Distance(_taker.Pos, _restart.Position) <= TakerReachDistance;

        /// <summary>Un paso del penal con el que patea ya en su lugar: apuntar, tomar carrera y pegarle.</summary>
        private void TickPenalty(float dt)
        {
            PenaltyConfig c = Config.Penalty;
            TeamState team = Teams[_taker.Team];
            if (!_runUp)
            {
                _taker.Target = _taker.Pos;
                _taker.SpeedFactor = 0f;
                bool facing = FaceRestartTarget(dt);
                _penaltyWait += dt;
                if (!_pendingExec)
                {
                    _pendingHuman = HumanTakes(team);
                    MatchInput input = team.Input;
                    if (!_pendingHuman)
                    {
                        _pendingExec = _penaltyWait >= c.RivalPause;
                    }
                    else if (_penaltyWait <= c.InputGrace)
                    {
                        ConsumeKick(team); // el botón que venía apretado de la jugada no patea
                    }
                    else if (HasKickInput(input))
                    {
                        _pendingExec = true;
                        _pendingInput = input;
                        ConsumeKick(team);
                    }
                    else if (!_practiceOn && _penaltyWait >= c.HumanTimeout)
                    {
                        _pendingExec = true;
                        _pendingHuman = false;
                    }
                }

                if (!_pendingExec || !facing)
                {
                    return;
                }

                StartRunUp();
            }

            RunUpStep(dt);
        }

        private void StartRunUp()
        {
            PenaltyConfig c = Config.Penalty;
            _runUp = true;
            _runUpClock = 0f;
            _runFrom = _taker.Pos;
            _runTo = _restart.Position + (_taker.Pos - _restart.Position).Normalized * c.ContactDistance;
            _penaltyHint = 0f;
            if (_pendingHuman)
            {
                return;
            }

            bool middle = _rng.NextFloat() < c.Middle;
            float side = _rng.NextFloat() < 0.5f ? -1f : 1f;
            float place = middle ? 0f : side * MathUtil.Lerp(c.PlaceNear, c.PlaceFar, _rng.NextFloat());
            PenaltyAim(place, _rng.NextFloat(), out _penaltyY, out _penaltyZ);
            bool honest = _rng.NextFloat() < MathUtil.Lerp(c.HintNervous, c.HintCool, _taker.Skill(AttributeId.Composure));
            _penaltyHint = middle ? 0f : honest ? side : -side;
        }

        /// <summary>La carrera: arranca despacio y llega lanzado; al final se perfila hacia un palo, y el pie llega a la pelota justo cuando sale.</summary>
        private void RunUpStep(float dt)
        {
            PenaltyConfig c = Config.Penalty;
            float before = RunUpShare(_runUpClock);
            _runUpClock += dt;
            float now = RunUpShare(_runUpClock);
            Vec2 way = _runTo - _runFrom;
            _taker.Pos = _runFrom + way * now;
            _taker.Target = _taker.Pos;
            _taker.Speed = way.Length * (now - before) / dt;
            _taker.TurnVelocity = 0f;
            float lean = MathUtil.Clamp01((_runUpClock / c.RunUpSeconds - c.HintFrom) / (1f - c.HintFrom));
            float toGoal = (Pitch.GoalCenter(Teams[_taker.Team].AttackDirection) - _restart.Position).Angle;
            float open = _penaltyHint * Teams[_taker.Team].AttackDirection * c.HintDeg * MathUtil.Deg2Rad;
            _taker.Heading = way.Angle + MathUtil.AngleDiff(toGoal + open, way.Angle) * lean;
            float left = c.RunUpSeconds - _runUpClock;
            if (!_windStarted && left <= Config.Rules.KickReleaseDelay)
            {
                _windStarted = true;
                _taker.Action = PlayerAction.Kick;
                _taker.ActionDisplayTimer = left + Config.Tuning.KickDisplay;
            }

            if (left > 0f)
            {
                return;
            }

            _pendingExec = _runUp = false;
            BeginRestartKick(_taker);
            if (_pendingHuman)
            {
                PenaltyByHand(_taker, Teams[_taker.Team], _pendingInput);
            }
            else
            {
                KickShot(_taker, Config.Tuning.PenaltyPower, false, _penaltyY, true, ShotStyle.Normal, _penaltyZ);
            }

            ChooseDive();
        }

        // Fracción del camino recorrida: acelera al principio y llega a velocidad pareja.
        private float RunUpShare(float clock)
        {
            float t = MathUtil.Clamp01(clock / Config.Penalty.RunUpSeconds);
            return t * t * (2f - t);
        }

        /// <summary>Remate de la persona: va a la mira, con más error cuanto más fuerte.</summary>
        private void PenaltyByHand(MatchPlayer p, TeamState team, MatchInput input)
        {
            PenaltyConfig c = Config.Penalty;
            float power = input.Shoot && input.ShootPower > 0f ? MathUtil.Clamp01(input.ShootPower) : c.DefaultPower;
            if (input.HasAim)
            {
                PenaltyAim(input.AimSide, input.AimHeight, out _penaltyY, out _penaltyZ);
            }
            else
            {
                float y = HumanAimY(p, team, input);
                PenaltyAim(float.IsNaN(y) ? 0f : y / (Pitch.GoalHalfWidth - c.PostMargin), _rng.NextFloat(), out _penaltyY, out _penaltyZ);
            }

            RememberSide(_penaltyY);
            Vec2 origin = Ball.Pos.Horizontal;
            Vec2 delta = new Vec2(team.AttackDirection * Pitch.HalfLength, _penaltyY) - origin;
            float distance = delta.Length, skill = 0.5f * (p.Skill(AttributeId.Finishing) + p.Skill(AttributeId.Composure));
            float error = MathUtil.Lerp(c.ErrorSoftDeg, c.ErrorHardDeg, power * power) * MathUtil.Deg2Rad * (1f - c.ErrorSkill * skill)
                          * team.Difficulty.PlayerErrorScale * FatigueError(p) * TalkError(p) * RivalryPressure(p) * CrowdError(p);
            float speed = MathUtil.Lerp(c.SpeedMin, c.SpeedMax, power), flight = distance / speed;
            float loft = MathF.Atan2(_penaltyZ + 0.5f * Config.Ball.Gravity * flight * flight, distance) + _rng.NextGaussian(0f, error);
            Ballistics.Launch(Ball, Vec2.FromAngle(delta.Angle + _rng.NextGaussian(0f, error)), speed, MathF.Max(0f, loft), 0f);
            AfterKick(p, KickKind.Shot, null);
            if (_shootout != null)
            {
                _shootoutKickLive = true;
                _shootoutKickTimer = Config.Rules.ShootoutKickSeconds;
            }
        }

        private void RememberSide(float y)
        {
            float third = Pitch.GoalHalfWidth / 3f;
            _penaltySides[y < -third ? 0 : y > third ? 2 : 1]++;
        }

        // ------------------------------------------------------------------ el que ataja

        /// <summary>La persona elige a dónde se tira; hasta que se lanza vale lo último que pidió.</summary>
        private void OrderDive(int team, in MatchInput input)
        {
            if (PenaltyToSave(team))
            {
                float far = Config.Penalty.DiveFar; // nadie se tira más allá de donde llega: con el joystick a fondo pasaba de largo
                PenaltyAim(MathUtil.Clamp(input.AimSide, -far, far), input.AimHeight, out _diveY, out _diveZ);
                _diveChosen = true;
            }
        }

        /// <summary>Al salir la pelota: la IA se juega un palo; la persona, si está apuntando a uno y no tocó el botón, también.</summary>
        private void ChooseDive()
        {
            TeamState team = Teams[1 - _taker.Team];
            if (team.IsHuman)
            {
                if (!_diveChosen && team.Input.HasAim && MathF.Abs(team.Input.AimSide) >= Config.Penalty.LeanStick)
                {
                    OrderDive(team.Index, team.Input);
                }

                return;
            }

            PenaltyConfig c = Config.Penalty;
            float third = Pitch.GoalHalfWidth / 3f, taken = _penaltySides[0] + _penaltySides[1] + _penaltySides[2] - 1f;
            int side = _penaltyY < -third ? 0 : _penaltyY > third ? 2 : 1;
            float habit = taken > 0f ? (_penaltySides[side] - 1f) / taken - 1f / 3f : 0f; // cuánto repite ese lugar, sin contar este penal
            float flight = Vec2.Distance(Ball.Pos.Horizontal, Pitch.GoalCenter(Teams[_taker.Team].AttackDirection)) / MathF.Max(1f, Ball.Vel.HorizontalLength);
            float read = side == 1 ? c.Stay : c.Read + c.ReadLevel * team.Difficulty.KeeperSave;
            read += c.Learn * MathF.Max(0f, habit) + c.ReadSlow * MathF.Max(0f, flight - c.ReadSlowFrom);
            bool right = _rng.NextFloat() < read;
            float where = MathUtil.Lerp(c.DiveNear, c.DiveFar, _rng.NextFloat()), height = _rng.NextFloat(), coin = _rng.NextFloat();
            float to = side == 1 ? (right ? 0f : coin < 0.5f ? -1f : 1f)
                : right ? side - 1f
                : coin < c.Stay ? 0f : 1f - side;
            PenaltyAim(to * where, to == 0f ? 0.4f : height, out _diveY, out _diveZ);
            _diveChosen = true;
        }

        /// <summary>
        /// El arquero ante un penal: se lanza a donde eligió cuando la pelota está por llegar (o en el momento, si la persona lo pide más tarde). Sin
        /// elegir, se queda en el medio.
        /// </summary>
        /// <returns>Verdadero si este remate se resuelve acá.</returns>
        private bool TendPenalty(MatchPlayer keeper)
        {
            if (!PenaltyInFlight || keeper.Team == _restart.Team || !keeper.IsKeeper || keeper.SentOff)
            {
                return false;
            }

            if (keeper.DiveAir > 0f || _saveRolled || !PredictAtHands(keeper, out float time, out Vec3 at))
            {
                return true;
            }

            keeper.ShotStopping = true;
            if (_diveChosen ? time > Config.Saves.LaunchSeconds : time > (StretchTo(keeper, at) <= Config.Saves.StandingReach ? Config.Penalty.StandingSeconds : _dt))
            {
                keeper.Target = keeper.Pos;
                keeper.SpeedFactor = 0f;
                return true;
            }

            if (!_diveChosen)
            {
                PenaltyAim(0f, 0.4f, out _diveY, out _diveZ);
            }

            DecideDive(keeper, time, at);
            return true;
        }

        private void DecideDive(MatchPlayer keeper, float time, Vec3 at)
        {
            PenaltyConfig c = Config.Penalty;
            _saveRolled = true;
            _saveStretch = StretchTo(keeper, at);
            float ball = at.Y - keeper.Pos.Y, dive = _diveY - keeper.Pos.Y;
            bool inside = ball * dive > 0f && MathF.Abs(ball) < MathF.Abs(dive);
            float side = (at.Y - _diveY) * (inside ? c.InsideWeight : 1f), up = (at.Z - _diveZ) * c.HeightWeight;
            float skill = 0.5f * (keeper.Skill(AttributeId.Reflexes) + keeper.Skill(AttributeId.Handling));
            float zone = (c.ZoneRadius + c.ZoneSkill * skill) * Pitch.GoalHalfWidth / c.ZoneGoal;
            float miss = MathF.Sqrt(side * side + up * up) / zone;
            bool reaches = _saveStretch <= ArmReach(keeper) + Config.Saves.SavingDiveSpeed * time;
            _saveChance = reaches ? MathF.Max(0f, c.SaveTop * (1f - miss * miss) - c.HardPenalty * MathF.Max(0f, Ball.Vel.Length - c.HardSpeed)) : 0f;
            if (_rng.NextFloat() < _saveChance)
            {
                _saver = keeper;
                Launch(keeper, time, at);
                return;
            }

            _beatenKeeper = keeper;
            if (miss < 1f && MathF.Abs(ball) > Config.Saves.StandingReach)
            {
                Launch(keeper, time, at); // fue a donde iba y no llegó por poco
            }
            else
            {
                LaunchAside(keeper, time);
            }
        }

        /// <summary>Se tira a donde eligió, aunque la pelota vaya para otro lado.</summary>
        private void LaunchAside(MatchPlayer keeper, float time)
        {
            SaveConfig s = Config.Saves;
            float gap = _diveY - keeper.Pos.Y, distance = MathF.Abs(gap);
            keeper.Heading = Teams[keeper.Team].DefendedEnd > 0f ? MathF.PI : 0f;
            keeper.DiveSide = gap < 0f ? -1f : 1f;
            keeper.DiveHeight = _diveZ;
            keeper.DiveIn = time;
            keeper.WantsTackle = false;
            keeper.DiveStanding = distance <= s.StandingReach;
            if (keeper.DiveStanding)
            {
                keeper.DiveVelocity = 0f;
                keeper.DiveAir = time;
                keeper.Action = PlayerAction.Save;
                keeper.ActionDisplayTimer = time + s.StandingHold;
                return;
            }

            float travel = MathF.Min(MathF.Max(0f, distance - s.HandsAside), s.SavingDiveSpeed * time);
            keeper.DiveVelocity = keeper.DiveSide * travel / MathF.Max(time, _dt);
            keeper.DiveAir = time + s.LandSeconds;
            keeper.Diving = true;
            keeper.Target = new Vec2(keeper.Pos.X, keeper.Pos.Y + keeper.DiveSide * travel);
            keeper.Action = PlayerAction.Dive;
            keeper.ActionDisplayTimer = keeper.DiveAir + s.GetUpSeconds;
        }
    }
}
