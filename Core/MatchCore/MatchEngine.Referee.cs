using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    public sealed partial class MatchEngine
    {

        private void PlaceForKickoff(int kickingTeam)
        {
            _ballTeam = kickingTeam;
            ResetCelebration();
            Teams[0].LastPasser = Teams[0].LastReceiver = Teams[1].LastPasser = Teams[1].LastReceiver = null;
            Ball.PlaceAt(Vec2.Zero);
            _prevBallPos = Ball.Pos;
            Owner = null;
            _passActive = false;
            _offsideActive = false;
            ForgetSave();
            _shotLive = false;
            _backpassTeam = -1;
            for (int i = 0; i < Players.Length; i++)
            {
                Players[i].RunOrderTimer = 0f;
            }

            float circle = Config.Pitch.CenterCircleRadius;
            for (int t = 0; t < 2; t++)
            {
                TeamState team = Teams[t];
                float dir = team.AttackDirection;
                for (int s = 0; s < team.Players.Length; s++)
                {
                    MatchPlayer p = team.Players[s];
                    if (p.SentOff)
                    {
                        continue;
                    }

                    FormationSlot slot = team.Formation.Slots[s];
                    var a = new Vec2(dir * MathUtil.Lerp(-Pitch.HalfLength, Pitch.HalfLength, slot.X), slot.Y * dir * Pitch.HalfWidth * 0.92f);
                    // Regla IFAB actual: solo el ejecutante entra al círculo; nadie más (de ningún equipo) queda dentro.
                    float limit = MathF.Abs(a.Y) < circle ? -(circle + Config.Tuning.KickoffCircleClearance) : -Config.Tuning.KickoffOwnHalfLimit;
                    if (dir * a.X > limit)
                    {
                        a.X = dir * limit;
                    }

                    p.Pos = a;
                    p.Heading = dir > 0f ? 0f : MathF.PI;
                    p.Target = a;
                    p.Halt();
                    p.Diving = false;
                    p.WantsTackle = false;
                    p.MarkTarget = null;
                    p.ActionTimer = 0f;
                    p.KickTimer = 0f;
                    p.Action = PlayerAction.Idle;
                }
            }

            TeamState kicking = Teams[kickingTeam];
            _taker = KickoffTaker(kicking);
            _restart = new Restart(RestartKind.KickOff, kickingTeam, Vec2.Zero);
            _pendingExec = _windStarted = _takerArrived = false;
            _setUpWait = _faceTimer = 0f;
            _handled = null;
            ForgetTheWay();
            // Un único ejecutante, del lado rival del balón y de frente a su propio arco: el pase atrás sale sin girar.
            _taker.Pos = _taker.Target = BehindTheBall;
            _taker.Heading = _way;
            PlaceKickoffReceivers(kicking, circle);

            Phase = MatchPhase.SetPiece;
            _phaseTimer = Config.Rules.KickoffDelay;
            _takerTimeout = Config.Rules.TakerTimeout;
            _planTimer = 0f;
            AddEvent(MatchEventType.KickOff, kickingTeam, -1, Vec2.Zero);
        }

        /// <summary>
        /// Los dos compañeros más cercanos a los lugares de recepción se ofrecen para el pase atrás, uno a cada lado, en su
        /// propio campo y fuera del círculo.
        /// </summary>
        private void PlaceKickoffReceivers(TeamState team, float circle)
        {
            float dir = team.AttackDirection;
            float depth = MathF.Max(Config.Tuning.KickoffReceiverDepth, circle + Config.Tuning.KickoffCircleClearance);
            float width = MathF.Min(Config.Tuning.KickoffReceiverWidth, Pitch.HalfWidth * 0.5f);
            MatchPlayer first = null;
            for (int side = -1; side <= 1; side += 2)
            {
                var spot = new Vec2(-dir * depth, side * width);
                MatchPlayer best = null;
                float bestDistance = float.MaxValue;
                for (int i = team.FirstOutfield; i < team.Players.Length; i++)
                {
                    MatchPlayer p = team.Players[i];
                    float d = Vec2.Distance(p.Pos, spot);
                    if (!p.SentOff && p != _taker && p != first && d < bestDistance)
                    {
                        best = p;
                        bestDistance = d;
                    }
                }

                if (best != null)
                {
                    best.Pos = spot;
                    best.Target = spot;
                    best.Heading = dir > 0f ? 0f : MathF.PI;
                    first = best;
                }
            }
        }

        private void StartSetPiece(Restart restart)
        {
            if (_shootout != null && _shootoutKickLive && restart.Kind != RestartKind.Penalty)
            {
                ResolveShootoutKick(false, Ball.Pos.Horizontal); // el balón salió por el fondo: penal errado
                return;
            }

            if (_practiceOn && !_practicePlacing)
            {
                StopPracticeAttempt(restart); // cualquier parada del juego termina el intento
                return;
            }

            _advantageTeam = -1; // cualquier parada del juego anula una ventaja pendiente
            Owner = null;
            _backpassTeam = -1;
            if (_passActive)
            {
                Teams[_passTeam].Stats.PassesLost++;
            }

            _passActive = false;
            _offsideActive = false;
            _lineTeam = -1; // con el juego parado empieza otra jugada: el VAR no vuelve a un pase de antes
            ForgetSave();
            _shotLive = false;
            _striker = null;
            _restart = restart;
            _deadSeconds = 0f;
            _ballTeam = restart.Team; // recibir un saque propio no es una recuperación
            Teams[0].LastPasser = Teams[0].LastReceiver = Teams[1].LastPasser = Teams[1].LastReceiver = null;
            bool lingers = (restart.Kind == RestartKind.ThrowIn || restart.Kind == RestartKind.GoalKick || restart.Kind == RestartKind.Corner)
                           && Teams[0].HasKeeper && Config.Rules.BallOutLinger > 0f
                           && new Vec2(Ball.Vel.X, Ball.Vel.Y).Length > Config.Rules.BallOutLingerMinSpeed
                           || restart.Offside && BallInNet; // gol que no vale: la pelota se queda en la red antes de ir al lugar del saque
            _lingerTimer = lingers ? Config.Rules.BallOutLinger : 0f; // el balón sigue su camino un momento: no se teletransporta al punto de saque
            if (!lingers)
            {
                Ball.PlaceAt(restart.Position);
                _prevBallPos = Ball.Pos;
            }

            Phase = MatchPhase.SetPiece;
            _phaseTimer = (restart.Offside ? Config.Rules.OffsideRestartDelay : RestartDelayFor(restart.Kind))
                          * TimeWasteFactor(Teams[restart.Team]);
            _takerTimeout = Config.Rules.TakerTimeout;
            _humanRestartTimer = 0f;
            _pendingExec = _windStarted = _takerArrived = false;
            _windTimer = _faceTimer = _shortWait = _setUpWait = 0f;
            _handled = null;
            _boxCutPending = CutsToTheBox(restart);
            _tidyPending = restart.Kind == RestartKind.GoalKick && Config.Rules.GoalKickCut && FullSided && _shootout == null && !_practiceOn;
            _boxCutDone = false;
            ResetPenalty();
            ForgetTheWay();
            if (Events.Count > 0 && (Events[Events.Count - 1].Type == MatchEventType.YellowCard || Events[Events.Count - 1].Type == MatchEventType.RedCard))
            {
                _phaseTimer = MathF.Max(_phaseTimer, Config.Cards.ShowSeconds); // primero se ve la tarjeta
            }

            for (int i = 0; i < Players.Length; i++)
            {
                Players[i].WantsTackle = false;
                Players[i].Diving = false;
                Players[i].MarkTarget = null;
            }

            _taker = ChooseTaker(restart);
            DecideKeeperUp(restart);
            PickCornerRoutine(restart);
            PickThrowSupport(restart);
            PickWall(restart);
            PickBoxRoles(restart);
            PickThrowMarks(restart);
            TeamState takingTeam = Teams[restart.Team];
            if (takingTeam.IsHuman && _taker != null)
            {
                takingTeam.Controlled = _taker; // la persona controla al que saca (se ve la flecha sobre él)
                takingTeam.KeeperLock = false;
            }

            MatchEventType type = MatchEventType.FreeKick;
            switch (restart.Kind)
            {
                case RestartKind.ThrowIn: type = MatchEventType.ThrowIn; break;
                case RestartKind.GoalKick: type = MatchEventType.GoalKick; break;
                case RestartKind.Corner: type = MatchEventType.Corner; Teams[restart.Team].Stats.Corners++; break;
                case RestartKind.Penalty: type = MatchEventType.Penalty; break;
            }

            if (!restart.Offside && !restart.Indirect) // el offside ya se anunció: un «tiro libre» encima lo tapaba y parecía una falta
            {
                AddEvent(type, restart.Team, _taker != null ? _taker.Index : -1, restart.Position);
            }

            UpdateSetPieceTargets();
            _planTimer = Config.Ai.DecisionInterval;
        }

        /// <summary>Saca del medio el último jugador de campo que no esté expulsado (el arquero solo si no queda nadie).</summary>
        private static MatchPlayer KickoffTaker(TeamState team)
        {
            for (int i = team.Players.Length - 1; i >= team.FirstOutfield; i--)
            {
                if (!team.Players[i].SentOff)
                {
                    return team.Players[i];
                }
            }

            return team.Players[0];
        }

        private MatchPlayer ChooseTaker(Restart r)
        {
            if (_shootout != null && r.Kind == RestartKind.Penalty && _shootoutTaker != null)
            {
                return _shootoutTaker; // en la tanda patea el designado
            }

            if (_practiceOn)
            {
                return _practiceTaker;
            }

            TeamState team = Teams[r.Team];
            if (r.Kind == RestartKind.GoalKick && team.HasKeeper)
            {
                return team.Players[0];
            }

            if (DutyOf(r, out TakerDuty duty))
            {
                MatchPlayer named = NamedTaker(team, duty);
                if (named != null)
                {
                    return named;
                }
            }

            Vec2 goal = Pitch.GoalCenter(team.AttackDirection);
            bool nearGoal = Vec2.Distance(r.Position, goal) < Config.Rules.FreeKickDirectMaxDistance;
            MatchPlayer best = null;
            float bestScore = float.MinValue;
            for (int i = team.FirstOutfield; i < team.Players.Length; i++)
            {
                MatchPlayer p = team.Players[i];
                if (p.SentOff)
                {
                    continue;
                }

                float distance = Vec2.Distance(p.Pos, r.Position);
                float score;
                switch (r.Kind)
                {
                    case RestartKind.Corner:
                        score = p.Skill(AttributeId.Crossing) - 0.001f * distance;
                        break;
                    case RestartKind.Penalty:
                        score = p.Skill(AttributeId.Finishing) + p.Skill(AttributeId.Composure);
                        break;
                    case RestartKind.FreeKick when nearGoal:
                        score = p.Skill(AttributeId.Shooting) - 0.001f * distance;
                        break;
                    default:
                        score = -distance;
                        break;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }

            return best ?? team.Players[0];
        }

        private void TickSetPiece(float dt)
        {
            TickTimers(dt);
            ChooseBoxDefender();
            _planTimer -= dt;
            if (_planTimer <= 0f)
            {
                _planTimer = Config.Ai.DecisionInterval;
                UpdateSetPieceTargets();
            }

            LineUpTheTaker();
            MovePlayers(dt);
            if (_phaseTimer <= 0f && _takerArrived) ClearFreeKickDistance();

            bool skip = Teams[0].Input.SkipWait || Teams[1].Input.SkipWait;
            if (_lingerTimer > 0f)
            {
                LingerBall(dt, skip);
            }

            if (skip)
            {
                _phaseTimer = 0f; // la persona no quiere esperar: el sacador va directo al balón
                _takerTimeout = 0f;
            }

            if (BoxCutDue(dt))
            {
                CutToTheBox();
            }

            TidyUpForTheGoalKick();

            if (!skip && _phaseTimer <= dt && _setUpWait < SetUpWaitLimit && !(SetPieceReady() && KeeperUpReady()))
            {
                _setUpWait += dt; // tiro libre: la barrera todavía se está armando o hay alguien pisando el balón
                _phaseTimer = dt * 2f;
            }

            _phaseTimer -= dt;
            if (_phaseTimer > 0f || _lingerTimer > 0f)
            {
                return;
            }

            _takerTimeout -= dt;
            bool there = TakerInPlace;
            if (there || _takerTimeout <= 0f)
            {
                if (!there)
                {
                    _taker.Pos = TakerSpot();
                }

                _takerArrived = true; // llegó: se queda quieto donde está y se da vuelta
                if (RunsUp)
                {
                    TickRunUp(dt);
                    return;
                }

                bool throwIn = _restart.Kind == RestartKind.ThrowIn;
                if (throwIn)
                {
                    SettleAtTheLine(dt);
                }

                _taker.Target = _taker.Pos;
                _taker.SpeedFactor = 0f;

                TeamState team = Teams[_taker.Team];
                bool ready = _windStarted || (GoesBehindTheBall ? SettleBehindTheBall(dt) : FaceRestartTarget(dt));
                bool decided = _pendingExec;
                if (!_pendingExec)
                {
                    if (HumanTakes(team))
                    {
                        // Saca la persona: apunta con el joystick y elige pase, centro o tiro. Si no hace nada, saca la IA.
                        _humanRestartTimer += dt;
                        MatchInput input = team.Input;
                        if (IgnoresEarlyPress)
                        {
                            ConsumeKick(team); // nadie patea sin que se lo pidan
                        }
                        else if (input.Pass || input.Through || input.Cross || input.Shoot || input.Clear)
                        {
                            _pendingExec = true;
                            _pendingHuman = true;
                            _pendingInput = input;
                            ConsumeKick(team);
                        }
                        else if (!_practiceOn && _humanRestartTimer >= Config.Rules.HumanRestartTimeout)
                        {
                            _pendingExec = true;
                            _pendingHuman = false;
                        }
                    }
                    else
                    {
                        _pendingExec = true;
                        _pendingHuman = false;
                    }

                    if (throwIn)
                    {
                        HoldThrowInBall(); // con el balón en las manos, arriba de la cabeza
                    }
                }

                if (_pendingExec && !decided)
                {
                    _faceTimer = 0f;
                    if (GoesBehindTheBall && (_pendingHuman || !_wayChosen))
                    {
                        ChooseTheWay(); // ya se sabe a quién va: termina de acomodarse detrás de la pelota
                        ready = false;
                    }
                }

                if (!_pendingExec || !ready || ChangesHisMind())
                {
                    return;
                }

                if (_restart.Kind == RestartKind.Corner && !_pendingHuman)
                {
                    // Córner corto o al borde del área: se espera (poco) a que el receptor llegue a su lugar; si no, el pase saldría a cualquier lado.
                    MatchPlayer mate = CornerReceiver(team);
                    if (mate != null)
                    {
                        _shortWait += dt;
                        float away = _cornerRoutine == CornerRoutine.Short
                            ? Vec2.Distance(mate.Pos, _restart.Position) - Config.Tuning.ShortCornerArrive
                            : Vec2.Distance(mate.Pos, mate.Target) - Config.Tuning.EdgeCornerArrive;
                        if (away > 0f && _shortWait < Config.Rules.ShortCornerMaxWait)
                        {
                            return;
                        }
                    }
                }

                // Saque con gesto (banda, arco, córner, tiro libre): primero el gesto, y el balón sale cuando las manos o el pie lo sueltan.
                if (UsesReleaseWind(_restart.Kind))
                {
                    if (!_windStarted)
                    {
                        _windStarted = true;
                        _windTimer = ReleaseDelayFor(_restart.Kind, _taker);
                        // El clip arranca a 30 ms del contacto. En el saque de arco se dispara al soltar el balón.
                        if (_restart.Kind != RestartKind.GoalKick)
                            _taker.Action = throwIn ? PlayerAction.ThrowIn : PlayerAction.Kick;
                        _taker.ActionDisplayTimer = _windTimer + Config.Tuning.KickDisplay;
                        if (_restart.Kind == RestartKind.FreeKick)
                        {
                            CueSetPieceContact(_taker, _windTimer - dt, _pendingHuman ? _pendingInput.Curve : 0,
                                _pendingHuman && !_pendingInput.Shoot && (_pendingInput.Pass || _pendingInput.Through),
                                _pendingInput.CurveStrength, _pendingHuman ? _pendingInput.Effect : ShotEffect.Natural);
                        }
                    }

                    if (throwIn)
                    {
                        HoldThrowInBall();
                    }

                    _windTimer -= dt;
                    if (_windTimer > 0f)
                    {
                        return;
                    }
                }

                ClearFreeKickDistance();
                _pendingExec = false;
                if (_pendingHuman)
                {
                    ExecuteHumanRestart(team, _pendingInput);
                }
                else
                {
                    ExecuteRestart();
                }
            }
        }

        private float _lingerTimer, _setUpWait;

        /// <summary>
        /// Tiro libre listo para patear: la barrera ya está en su lugar y nadie (compañero o rival) queda pegado al balón
        /// (el tiro rebotaba en el jugador que recibió la falta).
        /// </summary>
        private bool SetPieceReady()
        {
            if (_restart.Kind == RestartKind.Corner)
            {
                return CornerAttackersReady();
            }

            if (_restart.Kind == RestartKind.GoalKick)
            {
                return !FullSided || RivalsInTheArea() == 0;
            }

            if (_restart.Kind != RestartKind.FreeKick || _shootout != null)
            {
                return true;
            }

            RulesConfig r = Config.Rules;
            for (int i = 0; i < _wallSize; i++)
            {
                MatchPlayer w = _wall[i];
                if (!w.SentOff && TryWallSpot(w, _restart, out Vec2 spot)
                    && Vec2.Distance(w.Pos, Pitch.Clamp(spot, Config.Tuning.TargetMargin)) > r.WallReadyTolerance)
                {
                    return false;
                }
            }

            for (int i = 0; i < Players.Length; i++)
            {
                MatchPlayer p = Players[i];
                if (p.SentOff || p == _taker || p.IsKeeper)
                {
                    continue;
                }

                float d = Vec2.Distance(p.Pos, _restart.Position);
                if (d < r.SetUpClearDistance)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>El balón que salió sigue rodando (y frenándose) hasta que pasa el tiempo, se detiene o la persona salta la espera; entonces se pone en el punto de saque.</summary>
        private void LingerBall(float dt, bool skip)
        {
            RollBehindTheLine(dt);
            float limitX = Pitch.HalfLength + Config.Tuning.BallOutMargin, limitY = Pitch.HalfWidth + Config.Tuning.BallOutMargin;
            Ball.Pos.X = MathUtil.Clamp(Ball.Pos.X, -limitX, limitX);
            Ball.Pos.Y = MathUtil.Clamp(Ball.Pos.Y, -limitY, limitY);
            _lingerTimer -= dt;
            if (skip || _lingerTimer <= 0f || new Vec2(Ball.Vel.X, Ball.Vel.Y).Length < Config.Rules.BallOutLingerMinSpeed)
            {
                _lingerTimer = 0f;
                Ball.PlaceAt(_restart.Position);
                _prevBallPos = Ball.Pos;
            }
        }

        private bool _pendingExec, _pendingHuman, _windStarted, _takerArrived;

        private static bool UsesReleaseWind(RestartKind kind) =>
            kind == RestartKind.ThrowIn || kind == RestartKind.GoalKick || kind == RestartKind.Corner || kind == RestartKind.FreeKick;

        /// <summary>Tiempo entre que arranca el gesto y que sale el balón: el del contacto de la animación (manos, patada de arquero o pie).</summary>
        private float ReleaseDelayFor(RestartKind kind, MatchPlayer taker)
        {
            RulesConfig r = Config.Rules;
            switch (kind)
            {
                case RestartKind.ThrowIn: return r.ThrowInReleaseDelay;
                case RestartKind.GoalKick: return MathF.Min(r.GoalKickReleaseDelay, r.KickReleaseDelay);
                default: return r.KickReleaseDelay;
            }
        }

        private float TakerReachDistance => _restart.Kind == RestartKind.ThrowIn ? Config.Rules.ThrowInReach : Config.Rules.TakerReach;

        /// <summary>Donde se para el que saca: pegado a la línea en un lateral, detrás del balón en los demás saques.</summary>
        private Vec2 TakerSpot() => _restart.Kind == RestartKind.ThrowIn
            ? _restart.Position + new Vec2(0f, (_restart.Position.Y > 0f ? 1f : -1f) * Config.Rules.ThrowInStandOutside)
            : RunsUp ? RunUpSpot(_taker) : GoesBehindTheBall ? BehindTheBall
            : _restart.Position - new Vec2(Teams[_restart.Team].AttackDirection * Config.Tuning.TakerOffset, 0f);
        private MatchInput _pendingInput;
        private float _windTimer, _faceTimer, _shortWait;

        /// <summary>
        /// El ejecutante se da vuelta hacia donde va a sacar antes de hacerlo (el arquero que llega al balón de espaldas al campo se giraba y pateaba
        /// de un salto): mira hacia adentro en un lateral, hacia el balón en el saque del medio. Los demás: <see cref="SettleBehindTheBall"/>.
        /// </summary>
        /// <returns>Verdadero si ya está de frente (o se acabó la espera).</returns>
        private bool FaceRestartTarget(float dt)
        {
            RulesConfig r = Config.Rules;
            Vec2 to;
            if (_restart.Kind == RestartKind.ThrowIn)
            {
                to = new Vec2(0f, _restart.Position.Y > 0f ? -1f : 1f);
            }
            else
            {
                to = _restart.Position - _taker.Pos;
                if (to.Length < 0.25f)
                {
                    to = new Vec2(Teams[_taker.Team].AttackDirection, 0f);
                }
            }

            float diff = MathUtil.AngleDiff(to.Angle, _taker.Heading);
            float step = r.TakerTurnRate * dt;
            _taker.Heading += MathUtil.Clamp(diff, -step, step);
            _taker.Speed = _taker.TurnVelocity = 0f;
            _faceTimer += dt;
            return MathF.Abs(MathUtil.AngleDiff(to.Angle, _taker.Heading)) <= r.TakerFaceTolerance || _faceTimer >= r.TakerFaceTimeout;
        }

        /// <summary>Lateral: el que saca llegó a un paso de su lugar; se acomoda junto a la raya mientras se da vuelta.</summary>
        private void SettleAtTheLine(float dt)
        {
            Vec2 left = TakerSpot() - _taker.Pos;
            float step = Config.Rules.ThrowInSettleSpeed * dt;
            _taker.Pos = left.Length <= step ? TakerSpot() : _taker.Pos + left.Normalized * step;
        }

        /// <summary>
        /// Lateral: el balón va en las manos del que saca, arriba de su cabeza (sale de ahí). Nunca queda del otro lado de la raya: si no, al soltarlo
        /// ya estaba afuera y el saque era del rival.
        /// </summary>
        private void HoldThrowInBall()
        {
            Vec2 hands = _taker.Pos + Vec2.FromAngle(_taker.Heading) * Config.Tuning.ThrowInHandsForward;
            hands.Y = MathUtil.Clamp(hands.Y, -Pitch.HalfWidth, Pitch.HalfWidth);
            Ball.Pos = new Vec3(hands.X, hands.Y, Config.Rules.ThrowInReleaseHeight);
            Ball.Vel = Vec3.Zero;
            _prevBallPos = Ball.Pos;
        }


        /// <summary>Dirección de un lateral, siempre hacia adentro de la cancha: como mínimo, <see cref="RulesConfig.ThrowInMinInwardDeg"/> desde la raya.</summary>
        private float KeepThrowInside(float angle)
        {
            float inward = (_restart.Position.Y > 0f ? -0.5f : 0.5f) * MathF.PI;
            float widest = 0.5f * MathF.PI - Config.Rules.ThrowInMinInwardDeg * MathUtil.Deg2Rad;
            return inward + MathUtil.Clamp(MathUtil.AngleDiff(angle, inward), -widest, widest);
        }

        private float _humanRestartTimer;

        /// <summary>El saque está listo y espera a que la persona elija (para mostrar la ayuda en pantalla).</summary>
        public bool AwaitingHumanRestart =>
            Phase == MatchPhase.SetPiece && _taker != null && HumanTakes(Teams[_taker.Team]) && _phaseTimer <= 0f
            && TakerInPlace && !IgnoresEarlyPress && !_runUp && !(RunsUp && _pendingExec);

        /// <summary>Recién cortada la escena del córner o del tiro libre: un botón que venía apretado de la jugada anterior no cuenta.</summary>
        private bool IgnoresEarlyPress => RunsUp ? _penaltyWait <= Config.Penalty.InputGrace
            : (_restart.Kind == RestartKind.Corner || _boxCutDone) && _humanRestartTimer <= Config.Rules.CornerInputGrace;

        private static bool HumanTakes(TeamState team) => team.IsHuman; // también los penales del partido (D-271)

        private float RestartDelayFor(RestartKind kind)
        {
            RulesConfig r = Config.Rules;
            switch (kind)
            {
                case RestartKind.ThrowIn: return r.ThrowInDelay;
                case RestartKind.GoalKick: return r.GoalKickDelay;
                case RestartKind.Corner: return r.CornerDelay;
                case RestartKind.Penalty: return r.RestartDelay * Config.Tuning.PenaltyDelayFactor;
                default: return r.RestartDelay;
            }
        }

        private bool _restartKick;

        /// <summary>Quién saca ahora (durante un saque), o null.</summary>
        public MatchPlayer Taker => Phase == MatchPhase.SetPiece ? _taker : null;

        /// <summary>Sale el saque, o (<see cref="ChooseTheWay"/>) solo se decide hacia dónde.</summary>
        private void BeginRestart(MatchPlayer t)
        {
            if (_lining)
            {
                _offsideExempt = ExemptFromOffside;
                return;
            }

            BeginRestartKick(t);
        }

        private bool ExemptFromOffside => _restart.Kind != RestartKind.FreeKick && _restart.Kind != RestartKind.Penalty;

        private void BeginRestartKick(MatchPlayer t)
        {
            _restartKick = true;
            SettleDeadBall();
            Phase = MatchPhase.Playing;
            _planTimer = 0f;
            t.ActionTimer = 0f;
            t.SpeedFactor = 0f;
            StartCornerRuns(t);
            HoldTheBox();
            _offsideExempt = ExemptFromOffside;
        }

        /// <summary>
        /// Dirección en la que apunta el saque de la persona: la del joystick, limitada a las direcciones válidas (hacia
        /// adelante o al costado en el saque del medio, hacia adentro en laterales y córners); sin joystick, una por defecto.
        /// </summary>
        /// <param name="team">Equipo de la persona.</param>
        /// <param name="from">Punto del saque.</param>
        /// <param name="direction">Dirección unitaria.</param>
        /// <returns>Falso si no hay un saque de la persona esperando.</returns>
        public bool TryGetRestartAim(int team, out Vec2 from, out Vec2 direction)
        {
            from = _restart.Position;
            direction = Vec2.Zero;
            if (!AwaitingHumanRestart || _taker.Team != team)
            {
                return false;
            }

            direction = RestartAim(Teams[team].Input.Move);
            return true;
        }


        private Vec2 RestartAim(Vec2 stick)
        {
            RulesConfig r = Config.Rules;
            Vec2 at = _restart.Position;
            TeamState team = Teams[_restart.Team];
            var forward = new Vec2(team.AttackDirection, 0f);
            Vec2 center;
            float limit;
            switch (_restart.Kind)
            {
                case RestartKind.KickOff:
                    center = -forward; // el ejecutante mira a su arco: el saque natural es hacia atrás
                    limit = r.KickoffAimDeg;
                    break;
                case RestartKind.ThrowIn:
                    center = new Vec2(0f, at.Y > 0f ? -1f : 1f);
                    limit = r.ThrowInAimDeg;
                    break;
                case RestartKind.Corner:
                    center = new Vec2(at.X > 0f ? -1f : 1f, at.Y > 0f ? -1f : 1f).Normalized;
                    limit = r.CornerAimDeg;
                    break;
                case RestartKind.GoalKick:
                    center = forward;
                    limit = r.GoalKickAimDeg;
                    break;
                default:
                    center = (Pitch.GoalCenter(team.AttackDirection) - at).Normalized;
                    limit = 180f;
                    break;
            }

            if (stick.Length < Config.Tuning.AimDeadZone)
            {
                // Sin joystick: córner al medio del área; el resto, al centro del cono.
                return _restart.Kind == RestartKind.Corner ? (BoxMiddle(team.AttackDirection) - at).Normalized : center;
            }

            float diff = MathUtil.AngleDiff(stick.Angle, center.Angle);
            float max = limit * MathUtil.Deg2Rad;
            return Vec2.FromAngle(center.Angle + MathUtil.Clamp(diff, -max, max));
        }

        /// <summary>
        /// Saque de la persona, en la dirección apuntada y con la fuerza cargada: PASE raso (asistido hacia el compañero que
        /// está en esa dirección), CENTRO elevado a una distancia según la carga, TIRO al arco en tiros libres o pelotazo
        /// largo en el resto. Nunca hay un pase automático: solo se ejecuta al soltar un botón.
        /// </summary>
        private void ExecuteHumanRestart(TeamState team, MatchInput input)
        {
            MatchPlayer t = _taker;
            RulesConfig r = Config.Rules;
            Vec2 aim = RestartAim(input.Move);
            bool aimed = input.Move.Length > Config.Tuning.HumanMoveDeadZone;
            input.Move = aim; // la asistencia de pase busca compañeros en la dirección permitida
            if (input.Pass && _restart.Kind == RestartKind.Corner && (input.PassPower > 0f || !ShortCornerOption(t)))
            {
                // Sin nadie cerca que la pida corta, PASE también es el centro: por el piso iba fuerte al primer palo y la cortaba un rival (D-288).
                input.Pass = false;
                input.Cross = true;
                input.CrossPower = input.PassPower;
            }

            BeginRestart(t);
            ChooseSpin(_lining ? default : input);
            Vec2 at = _restart.Position;
            RestartKind kind = _restart.Kind;
            float passScale = input.PassPower > 0f
                ? MathUtil.Lerp(Config.Player.HumanPassPowerMin, Config.Player.HumanPassPowerMax, MathUtil.Clamp01(input.PassPower))
                : 1f;

            if (kind == RestartKind.ThrowIn)
            {
                HumanThrowIn(t, team, input);
            }
            else if (input.Shoot && kind == RestartKind.FreeKick && !_restart.Indirect)
            {
                KickShot(t, input.ShootPower > 0f ? input.ShootPower : Config.Tuning.FreeKickPower, true, HumanAimY(t, team, input));
            }
            else if (IsBoxPlay(_restart) && (input.Cross || input.Shoot))
            {
                // Un toque va solo al compañero mejor ubicado para cabecear; con carga o joystick cae donde marca el aro del césped (D-288).
                float charge = input.Cross ? MathUtil.Clamp01(input.CrossPower)
                    : MathUtil.Clamp01((input.ShootPower - Config.Tuning.HumanShotLowPower) / (1f - Config.Tuning.HumanShotLowPower));
                Vec2 spot = aimed || charge > 0f ? CrossSpot(team, aimed ? aim : BoxMiddle(team.AttackDirection) - at, charge > 0f ? charge : r.SetPieceCrossTap) : HumanCrossTarget(t, team);
                KickCross(t, spot, true, kind == RestartKind.Corner ? CornerSpin(team, at) : 0f, KickKind.Cross, true);
                _crossFromSetPiece = true;
            }
            else if (input.Shoot || input.Clear)
            {
                float power = input.Shoot ? MathUtil.Clamp01(input.ShootPower) : 1f;
                Vec2 point = Pitch.Clamp(at + aim * MathUtil.Lerp(r.SetPieceLongMin, r.SetPieceLongMax, power), -Config.Tuning.SafeMarginToLine);
                bool box = Pitch.InPenaltyArea(team.AttackDirection, point);
                KickCross(t, point, true, 0f, box ? KickKind.Cross : KickKind.Clearance); // el pelotazo que cae en el área es un centro: lo van a buscar
                _crossFromSetPiece = box;
            }
            else if (input.Cross)
            {
                float power = input.CrossPower > 0f ? MathUtil.Clamp01(input.CrossPower) : 0.5f;
                float distance = MathUtil.Lerp(r.SetPieceCrossMin, r.SetPieceCrossMax, power);
                KickCross(t, Pitch.Clamp(at + aim * distance, -Config.Tuning.SafeMarginToLine), true, kind == RestartKind.Corner ? CornerSpin(team, at) : 0f);
                _crossFromSetPiece = true;
            }
            else
            {
                // PASE en un saque (de arco, tiro libre, córner): jugada corta y rasa a un compañero cercano; el pelotazo es el centro (o el modificador alto).
                float reach = input.Lob ? float.MaxValue
                    : kind == RestartKind.Corner ? r.ShortCornerDistance
                    : kind == RestartKind.GoalKick ? Config.Moves.GoalKickPassDistance : Config.Moves.RestartShortPassDistance;
                // El pase de un saque busca al compañero con un cono más abierto que el de juego: si no, no encontraba a nadie y el balón se regalaba.
                bool found = ChooseHumanTarget(t, team, input, input.Through, 0f, out Vec2 point, out MatchPlayer target, reach, Config.Moves.RestartPassAngleDeg, true);
                if (!found)
                {
                    ChooseHumanTarget(t, team, input, input.Through, 0f, out point, out target, reach, 180f, true); // sin nadie en la dirección apuntada: el más conveniente de todos
                }

                KickPass(t, point, target, input.Lob, true, float.MaxValue, passScale, input.Lob, input.Finesse && !input.Lob);
            }

            _offsideExempt = false;
        }

        /// <summary>En el córner, ¿hay un compañero que se acercó a pedirla corta?</summary>
        private bool ShortCornerOption(MatchPlayer taker)
        {
            MatchPlayer[] mates = Teams[taker.Team].Players;
            for (int i = 0; i < mates.Length; i++)
            {
                MatchPlayer mate = mates[i];
                if (mate != taker && !mate.SentOff && Vec2.Distance(mate.Pos, _restart.Position) <= Config.Rules.ShortCornerDistance)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Dónde cae, a la altura de la cabeza, un córner o tiro libre al área de la persona: la dirección es la del joystick (sin tocarlo, al medio del
        /// arco) y la carga lo lleva del primer palo al segundo. Antes la carga iba de 12 a 45 m, se medía en el piso y no contaba la comba: casi todo
        /// caía antes del primer palo.
        /// </summary>
        private Vec2 CrossSpot(TeamState team, Vec2 aim, float charge)
        {
            float dir = team.AttackDirection, line = Pitch.HalfLength - Config.Aerial.CrossMinDepth;
            Vec2 at = _restart.Position;
            float distance = Vec2.Distance(at, BoxMiddle(dir)) + (2f * charge - 1f) * Config.Rules.SetPieceCrossSpread;
            Vec2 spot = Pitch.Clamp(at + aim.Normalized * distance, -Config.Tuning.SafeMarginToLine);
            return new Vec2(dir * MathF.Min(dir * spot.X, line), spot.Y); // más pegado a la línea la agarra el arquero o se va
        }

        /// <summary>El medio del área, a la distancia de la línea a la que se tiran los córners.</summary>
        private Vec2 BoxMiddle(float attackDirection) => new Vec2(attackDirection * (Pitch.HalfLength - Config.Tuning.CornerTargetDepth), 0f);

        /// <summary>Córner o tiro libre al área que está por sacar la persona: dónde caería el centro con esa carga (para dibujarlo en el césped).</summary>
        /// <param name="team">Equipo de la persona.</param>
        /// <param name="charge">Carga del botón (0..1).</param>
        /// <param name="spot">Dónde cae, a la altura de la cabeza.</param>
        /// <returns>Falso si no hay un saque así esperando.</returns>
        public bool TryGetCrossSpot(int team, float charge, out Vec2 spot)
        {
            bool waiting = AwaitingHumanRestart && _taker.Team == team && IsBoxPlay(_restart);
            spot = Vec2.Zero;
            if (waiting)
            {
                TeamState mine = Teams[team];
                bool aimed = mine.Input.Move.Length > Config.Tuning.HumanMoveDeadZone;
                spot = CrossSpot(mine, aimed ? RestartAim(mine.Input.Move) : BoxMiddle(mine.AttackDirection) - _restart.Position, MathUtil.Clamp01(charge));
            }

            return waiting;
        }

        /// <summary>
        /// Lateral de la persona: con la mano siempre va a un compañero de los que están hacia donde apunta, con la fuerza justa para que le llegue.
        /// PASE busca al más libre; los demás botones, a uno que esté lejos (un jugador fuerte llega hasta el área). Al bulto solo si no hay nadie.
        /// </summary>
        private void HumanThrowIn(MatchPlayer thrower, TeamState team, MatchInput input)
        {
            ThrowInLimits(thrower, _restart.Position, out float reach, out float speed);
            bool far = input.Cross || input.Shoot || input.Clear || input.Through;
            float cone = Config.Moves.RestartPassAngleDeg;
            if (!(far && ChooseHumanTarget(thrower, team, input, false, Config.Tuning.ThrowInFarFrom, out Vec2 point, out MatchPlayer target, reach, cone, true))
                && !ChooseHumanTarget(thrower, team, input, false, 0f, out point, out target, reach, cone, true))
            {
                ChooseHumanTarget(thrower, team, input, false, 0f, out point, out target, reach, 180f, true); // sin nadie en esa dirección: el más conveniente de todos
            }

            KickPass(thrower, point, target, false, true, speed);
        }

        /// <summary>Efecto del centro de un córner: se abre alejándose del arco, se patee de la punta que se patee y para el lado que se ataque.</summary>
        private float CornerSpin(TeamState team, Vec2 at) => (at.Y > 0f ? -Config.Tuning.CornerSpin : Config.Tuning.CornerSpin) * team.AttackDirection;

        /// <summary>La IA les da comba a algunos saques con el interior del pie: según el lado, un córner se cierra hacia el arco o se abre.</summary>
        private int RestartCurve(float chance) => !_lining && FullSided && _rng.NextFloat() < chance ? FootOf(_taker) : 0;

        private void ExecuteRestart()
        {
            MatchPlayer t = _taker;
            TeamState team = Teams[t.Team];
            Vec2 at = _restart.Position;
            BeginRestart(t);
            switch (_restart.Kind)
            {
                case RestartKind.KickOff:
                    RestartPass(t, Config.Tuning.KickoffMaxDistance, float.MaxValue);
                    break;
                case RestartKind.ThrowIn:
                {
                    ThrowInLimits(t, at, out float throwDistance, out float throwSpeed);
                    RestartPass(t, throwDistance, throwSpeed);
                    break;
                }

                case RestartKind.GoalKick:
                    _kickCurve = RestartCurve(Config.Curve.AiGoalKick); // se nota solo si termina siendo un pelotazo
                    RestartPass(t, _rng.NextFloat() < team.Style.Directness ? Config.Tuning.GoalKickLongDistance : Config.Tuning.GoalKickShortDistance, float.MaxValue);
                    break;
                case RestartKind.Corner:
                {
                    float goalX = team.AttackDirection * (Pitch.HalfLength - Config.Tuning.CornerTargetDepth);
                    var target = new Vec2(goalX, _rng.NextGaussian(0f, Config.Ai.CrossTargetSpread));
                    MatchPlayer shortOption = _cornerRoutine == CornerRoutine.Short ? ShortCornerPlayer(team) : null;
                    if (shortOption != null)
                    {
                        // Córner corto: pase al compañero que se acercó.
                        KickPass(t, shortOption.Pos, shortOption, false, false, Config.Ai.PassMaxSpeed);
                        break;
                    }

                    MatchPlayer edge = _cornerRoutine == CornerRoutine.EdgeOfBox ? EdgeCornerPlayer(team) : null;
                    if (edge != null)
                    {
                        // Al borde del área: pase bombeado atrás, por encima de los del primer palo, para el que remata de frente.
                        KickPass(t, edge.Pos, edge, false, false, float.MaxValue, 1f, true);
                        break;
                    }

                    if (_cornerRoutine == CornerRoutine.NearPost)
                    {
                        float postSide = at.Y >= 0f ? 1f : -1f;
                        target = new Vec2(team.AttackDirection * (Pitch.HalfLength - Config.Tuning.NearPostDepth), postSide * Pitch.GoalHalfWidth);
                    }
                    else if (_cornerRoutine == CornerRoutine.FarPost)
                    {
                        float farSide = at.Y >= 0f ? -1f : 1f;
                        target = new Vec2(team.AttackDirection * (Pitch.HalfLength - Config.Tuning.NearPostDepth), farSide * Pitch.GoalHalfWidth);
                    }
                    else if (_cornerRoutine == CornerRoutine.PenaltySpot)
                    {
                        target = new Vec2(team.AttackDirection * (Pitch.HalfLength - Config.Pitch.PenaltySpotDistance), 0f);
                    }

                    _kickCurve = RestartCurve(Config.Curve.AiCorner);
                    KickCross(t, target, false, CornerSpin(team, at));
                    _crossFromSetPiece = true;
                    break;
                }

                case RestartKind.FreeKick:
                {
                    float dg = Vec2.Distance(at, Pitch.GoalCenter(team.AttackDirection));
                    TuningConfig tune = Config.Tuning;
                    FreeKickRoutine routine = team.FreeKicks;
                    if (routine == FreeKickRoutine.Short)
                    {
                        RestartPass(t, tune.GoalKickShortDistance, float.MaxValue); // jugada corta: toca para un compañero cercano
                    }
                    else if (routine == FreeKickRoutine.Cross && dg >= tune.FreeKickRoutineCrossMinDistance && dg <= tune.FreeKickRoutineCrossMaxDistance)
                    {
                        var box = new Vec2(team.AttackDirection * (Pitch.HalfLength - Config.Pitch.PenaltySpotDistance), _rng.NextGaussian(0f, Config.Ai.CrossTargetSpread));
                        KickCross(t, box, false, CornerSpin(team, at));
                        _crossFromSetPiece = true;
                    }
                    else if (routine == FreeKickRoutine.Shoot && !_restart.Indirect && dg <= tune.FreeKickShootMaxDistance && dg >= tune.DirectFreeKickMinDistance)
                    {
                        KickShot(t, tune.FreeKickPower, false);
                    }
                    else if (!_restart.Indirect && dg <= Config.Rules.FreeKickDirectMaxDistance && dg >= Config.Tuning.DirectFreeKickMinDistance)
                    {
                        KickShot(t, Config.Tuning.FreeKickPower, false);
                    }
                    else if (dg < Config.Tuning.FreeKickCrossDistance)
                    {
                        RestartPass(t, Config.Tuning.GoalKickLongDistance, float.MaxValue);
                    }
                    else
                    {
                        RestartPass(t, Config.Tuning.GoalKickShortDistance, float.MaxValue);
                    }

                    break;
                }

                case RestartKind.Penalty:
                    KickShot(t, Config.Tuning.PenaltyPower, false, float.NaN, true);
                    break;
            }

            _offsideExempt = false;
        }
    }
}
