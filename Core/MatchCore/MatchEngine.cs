using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    /// <summary>
    /// Motor de partido en tiempo real, sin gráficos y con paso fijo. Contiene la física del balón, el movimiento,
    /// las reglas, el árbitro y la IA. La capa Unity solo dibuja un <see cref="MatchSnapshot"/> por paso.
    /// Todo el azar pasa por el <see cref="IRandom"/> inyectado: misma semilla y mismas entradas dan el mismo partido.
    /// </summary>
    public sealed partial class MatchEngine
    {
        /// <summary>Configuración del partido.</summary>
        public readonly MatchConfig Config;
        /// <summary>Geometría del campo.</summary>
        public readonly Pitch Pitch;
        /// <summary>Balón.</summary>
        public readonly BallState Ball = new BallState();
        /// <summary>Equipos: 0 local, 1 visitante.</summary>
        public readonly TeamState[] Teams = new TeamState[2];
        /// <summary>Todos los jugadores: índice = equipo × jugadores por equipo + puesto.</summary>
        public readonly MatchPlayer[] Players;
        /// <summary>Jugadores por equipo (11, o 3 en la cancha cerrada).</summary>
        public readonly int PlayersPerTeam;
        /// <summary>Eventos del partido.</summary>
        public readonly MatchEventLog Events = new MatchEventLog();

        /// <summary>Fase actual.</summary>
        public MatchPhase Phase { get; private set; }
        /// <summary>Parte actual (1 o 2).</summary>
        public int Half { get; private set; } = 1;
        /// <summary>Segundos reales transcurridos en la parte actual.</summary>
        public float HalfElapsed { get; private set; }
        /// <summary>Pasos de simulación ejecutados.</summary>
        public long TickCount { get; private set; }
        /// <summary>Jugador que tiene el balón controlado, o null si está suelto.</summary>
        public MatchPlayer Owner { get; private set; }
        /// <summary>Último jugador que tocó el balón.</summary>
        public MatchPlayer LastToucher { get; private set; }
        /// <summary>Saque pendiente (válido en la fase <see cref="MatchPhase.SetPiece"/>).</summary>
        public Restart CurrentRestart => _restart;

        /// <summary>Terminó el partido.</summary>
        public bool IsFinished => Phase == MatchPhase.Finished;

        /// <summary>
        /// Minuto del reloj de pantalla: 0 a 45 en la primera parte y 45 a 90 en la segunda; pasada la hora reglamentaria de cada parte
        /// sigue contando (45:00, 46:10…) mientras dura el tiempo agregado (<see cref="AddedMinutes"/>).
        /// </summary>
        public float Minute => StartMinute(Half) + HalfElapsed / HalfLength * HalfMinutes;

        private float StartMinute(int half) =>
            half <= 2 ? (half - 1) * Config.Rules.MinutesPerHalf : 2f * Config.Rules.MinutesPerHalf + (half - 3) * Config.Rules.ExtraTimeHalfMinutes;

        /// <summary>Duración real (s) de la parte en curso: la de la prórroga es una fracción de la de un tiempo reglamentario.</summary>
        private float HalfLength => Half > 2 ? Config.Rules.HalfDuration * Config.Rules.ExtraTimeHalfMinutes / Config.Rules.MinutesPerHalf : Config.Rules.HalfDuration;

        private float HalfMinutes => Half > 2 ? Config.Rules.ExtraTimeHalfMinutes : Config.Rules.MinutesPerHalf;

        /// <summary>Eliminatoria: si empatan a los 90 minutos se juega la prórroga (la define quien arma el partido).</summary>
        public bool ExtraTimeAllowed { get; set; }

        /// <summary>El partido llegó a la prórroga.</summary>
        public bool ExtraTimePlayed { get; private set; }

        /// <summary>Minutos agregados que tuvo el segundo tiempo.</summary>
        public int SecondHalfAdded { get; private set; }

        /// <summary>Terminó empatado (en una eliminatoria, después de la prórroga): se define por penales.</summary>
        public bool EndedTied => IsFinished && Teams[0].Stats.Goals + AggregateLead == Teams[1].Stats.Goals;

        /// <summary>
        /// Ventaja del equipo 0 de los partidos anteriores de la serie (goles a favor menos en contra de la ida): en la vuelta de una eliminatoria a doble partido,
        /// la prórroga y los penales se juegan si el global queda igualado, no el partido.
        /// </summary>
        public int AggregateLead { get; set; }

        /// <summary>
        /// Minuto jugado de verdad, sin que la segunda parte retroceda: la segunda parte arranca en 45 + el tiempo agregado de la primera.
        /// Lo usan los minutos de cada jugador y los cambios.
        /// </summary>
        public float PlayedMinute =>
            (Half == 1 ? 0f : Half == 2 ? Config.Rules.MinutesPerHalf + FirstHalfAdded
                : 2f * Config.Rules.MinutesPerHalf + FirstHalfAdded + SecondHalfAdded + (Half - 3) * Config.Rules.ExtraTimeHalfMinutes)
            + HalfElapsed / HalfLength * HalfMinutes;

        /// <summary>Minutos agregados anunciados en la parte en curso (0 hasta que termina la hora reglamentaria; después quedan los de la última parte).</summary>
        public int AddedMinutes => _addedDecided ? _addedMinutes : 0;

        /// <summary>Minutos agregados que tuvo la primera parte.</summary>
        public int FirstHalfAdded { get; private set; }

        /// <summary>La parte pasó su hora reglamentaria y está en el tiempo agregado.</summary>
        public bool InStoppageTime => _addedDecided && !IsFinished;

        /// <summary>Cuánto se acelera el desgaste por segundo real para que dependa de los minutos de partido y no de la duración elegida.</summary>
        public float FatigueScale => Config.Rules.FatigueReferenceHalf / Config.Rules.HalfDuration * Config.Rules.FatigueFactor;

        /// <summary>Por qué terminó la última parte.</summary>
        public HalfEndReason LastHalfEndReason { get; private set; }

        /// <summary>
        /// Pasado el tiempo agregado, ¿la jugada ya culminó? Sí si el balón salió (lateral o saque de arco) o si se va a sacar del
        /// medio tras un gol (la pausa del gol se juega entera: festejo incluido). No mientras el balón está en juego, ni durante un
        /// penal (<see cref="PenaltyPending"/> lo cubre), ni con un córner o tiro libre por ejecutarse, que se dejan jugar un rato.
        /// </summary>
        private bool CanEndHalf(float overtime)
        {
            RulesConfig r = Config.Rules;
            float perMinute = r.HalfDuration / r.MinutesPerHalf;
            switch (Phase)
            {
                case MatchPhase.Review:
                    return false; // primero se decide
                case MatchPhase.GoalPause:
                    return false; // el gol ya está hecho: se deja terminar su pausa y la parte cierra en el saque del medio
                case MatchPhase.SetPiece:
                    RestartKind kind = _restart.Kind;
                    if (kind == RestartKind.KickOff)
                    {
                        LastHalfEndReason = HalfEndReason.Goal;
                        return true;
                    }

                    if (kind == RestartKind.ThrowIn || kind == RestartKind.GoalKick)
                    {
                        LastHalfEndReason = HalfEndReason.BallOut;
                        return true;
                    }

                    if (overtime >= EndPlayLimit * perMinute)
                    {
                        LastHalfEndReason = HalfEndReason.SetPieceCap;
                        return true; // un córner o tiro libre se deja jugar, pero no eternamente
                    }

                    return false;
                default:
                    if (overtime >= EndPlayLimit * perMinute)
                    {
                        LastHalfEndReason = HalfEndReason.Safety;
                        return true;
                    }

                    if (overtime >= r.EndPlaySoftMinutes * perMinute && !GoalChanceInProgress())
                    {
                        LastHalfEndReason = HalfEndReason.PlayOver;
                        return true;
                    }

                    return false;
            }
        }

        /// <summary>Hay una jugada de gol: un tiro en el aire o el balón cerca de un área.</summary>
        private bool GoalChanceInProgress()
        {
            if (_shotLive)
            {
                return true;
            }

            if (BallInHands)
            {
                return false; // la agarró el arquero: la jugada terminó
            }

            return MathF.Abs(Ball.Pos.X) > Pitch.HalfLength * (1f - Config.Rules.DangerZoneFraction);
        }

        private bool _addedDecided;
        private int _addedMinutes;

        private readonly IRandom _rng;
        private readonly float _dt;
        private readonly float[] _scratchX;

        private Restart _restart;
        private MatchPlayer _taker;
        private float _phaseTimer;
        private float _takerTimeout;
        private int _kickoffTeam;
        private Vec3 _prevBallPos;
        private float _planTimer;
        private float _adaptTimer;

        /// <summary>Cambia la mentalidad y la presión de un equipo durante el partido.</summary>
        /// <param name="team">Equipo (0 local, 1 visitante).</param>
        /// <param name="mentality">Mentalidad.</param>
        /// <param name="pressing">Presión.</param>
        public void SetTactics(int team, Mentality mentality, PressLevel pressing)
        {
            TeamState t = Teams[team];
            if (t.Mentality == mentality && t.Pressing == pressing)
            {
                return;
            }

            t.Mentality = mentality;
            t.Pressing = pressing;
            RefreshStyle(t); // mentalidad y presión, sin perder un grito en curso ni la charla del entretiempo
            AddEvent(MatchEventType.TacticsChanged, team, -1, Ball.Pos.Horizontal);
        }

        /// <summary>La IA revisa de vez en cuando su táctica según el marcador y el minuto.</summary>
        private void AdaptTactics(float dt)
        {
            _adaptTimer -= dt;
            if (_adaptTimer > 0f)
            {
                return;
            }

            _adaptTimer = Config.Ai.AdaptInterval;
            for (int t = 0; t < 2; t++)
            {
                TeamState team = Teams[t];
                RaiseCraft(team); // los cambios mueven el nivel de los que están en la cancha
                if (team.IsHuman || !team.AdaptiveTactics)
                {
                    continue;
                }

                int difference = team.Stats.Goals - Teams[1 - t].Stats.Goals;
                Mentality mentality = Tactics.Adaptive(difference, Minute, Config.Ai, out PressLevel pressing);
                if (FacesHuman(team))
                {
                    ReadRivalDrive(team);
                }

                SetRivalApproach(team, difference, ref mentality, ref pressing);
                SetTactics(t, mentality, pressing);
                AdaptWing(t);
            }
        }

        /// <summary>Crea un partido listo para el saque inicial del equipo local.</summary>
        /// <param name="config">Configuración.</param>
        /// <param name="rng">Fuente de azar con semilla.</param>
        /// <param name="home">Equipo local (ataca hacia +X en la primera parte).</param>
        /// <param name="away">Equipo visitante.</param>
        /// <param name="homeDifficulty">Índice de dificultad de la IA del local.</param>
        /// <param name="awayDifficulty">Índice de dificultad de la IA del visitante.</param>
        public MatchEngine(MatchConfig config, IRandom rng, MatchTeamSetup home, MatchTeamSetup away,
            int homeDifficulty = 2, int awayDifficulty = 2)
        {
            Config = config ?? throw new ArgumentNullException(nameof(config));
            _rng = rng ?? throw new ArgumentNullException(nameof(rng));
            CelebrationOrder = GoalCelebration.OrderOf(rng.Seed);
            Momentum = new MatchMomentum(config.Momentum);
            if (config.TickRate <= 0 || config.Rules.HalfDuration <= 0f)
            {
                throw new ArgumentException("TickRate y HalfDuration deben ser positivos.", nameof(config));
            }

            if (homeDifficulty < 0 || homeDifficulty >= config.Difficulties.Length || awayDifficulty < 0 || awayDifficulty >= config.Difficulties.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(homeDifficulty), "Dificultad inexistente en la configuración.");
            }

            if (home == null || away == null || home.Players == null || away.Players == null
                || home.Players.Length != away.Players.Length || home.Players.Length < 1)
            {
                throw new ArgumentException("Los dos equipos deben tener la misma cantidad de jugadores.", nameof(away));
            }

            PlayersPerTeam = home.Players.Length;
            Players = new MatchPlayer[2 * PlayersPerTeam];
            _boxRole = new BoxRole[Players.Length];
            _boxOrder = new int[Players.Length];
            _scratchX = new float[PlayersPerTeam];
            _offsideFlag = new bool[Players.Length];
            _claimed = new bool[Players.Length];
            Pitch = new Pitch(config.Pitch);
            _dt = config.FixedDeltaTime();
            DifficultyProfile mates = config.Difficulties[Math.Clamp(config.MatesLevel, 0, config.Difficulties.Length - 1)];
            Teams[0] = new TeamState(0, 1f, home, config.Difficulties[homeDifficulty], mates, config.Player, Players);
            Teams[1] = new TeamState(1, -1f, away, config.Difficulties[awayDifficulty], mates, config.Player, Players);

            RefreshShape(Teams[0]);
            RefreshShape(Teams[1]);
            for (int i = 0; i < Players.Length; i++)
            {
                Players[i].DecisionTimer = (i % PlayersPerTeam) * Config.Tuning.DecisionStagger;
            }

            PlaceForKickoff(0);
        }

        /// <summary>Avanza la simulación un paso fijo.</summary>
        public void Tick()
        {
            if (Phase == MatchPhase.Finished || AwaitingSecondHalf)
            {
                ClearInputImpulses();
                return;
            }

            if (Phase == MatchPhase.SetPiece && (_pendingCount[0] > 0 || _pendingCount[1] > 0))
            {
                UpdateSubstitutionWindows(); // lo pedido con el juego detenido entra antes del saque
            }

            BallInNet &= Phase == MatchPhase.GoalPause || Phase == MatchPhase.Review || Phase == MatchPhase.SetPiece && _restart.Offside && _lingerTimer > 0f;
            switch (Phase)
            {
                case MatchPhase.Playing:
                    TickPlaying(_dt);
                    break;
                case MatchPhase.SetPiece:
                    TickSetPiece(_dt);
                    break;
                case MatchPhase.GoalPause:
                    TickGoalPause(_dt);
                    break;
                case MatchPhase.Review:
                    TickReview(_dt);
                    break;
            }

            TickShootoutKick(_dt);
            TickPractice(_dt);
            if (Phase != MatchPhase.Finished && _shootout == null && !_practiceOn)
            {
                // El reloj no corre mientras se espera el saque del medio (inicio de cada parte y después de cada gol) ni un córner: arranca con el puntapié.
                bool longCelebration = Phase == MatchPhase.GoalPause && _celebrationClock > Config.Rules.GoalPauseDuration; // festejar de más no le quita tiempo al partido
                if (!ClockWaits && !longCelebration && Phase != MatchPhase.Review)
                {
                    HalfElapsed += _dt;
                    CountDeadBall(_dt);
                }

                if (HalfElapsed >= HalfLength)
                {
                    if (!_addedDecided)
                    {
                        // Termina la hora reglamentaria: se anuncian los minutos que sumaron los hechos de la parte.
                        _addedMinutes = DecideAddedMinutes();
                        _addedDecided = true;
                    }

                    // Cumplido el tiempo agregado la parte termina cuando la jugada culmina (no se corta una jugada de gol).
                    float end = HalfLength * (1f + _addedMinutes / HalfMinutes);
                    if (HalfElapsed >= end && !PenaltyPending() && CanEndHalf(HalfElapsed - end))
                    {
                        EndHalf();
                    }
                }
            }

            UpdateSubstitutionWindows();
            UpdateShouts(_dt); // los gritos se gastan con el reloj del partido, también en saques y goles
            TickCount++;
            ClearInputImpulses();
        }

        /// <summary>Hash del estado completo, para comprobar el determinismo.</summary>
        public ulong StateHash()
        {
            ulong h = 14695981039346656037UL;
            h = Mix(h, BitConverter.SingleToInt32Bits(Ball.Pos.X));
            h = Mix(h, BitConverter.SingleToInt32Bits(Ball.Pos.Y));
            h = Mix(h, BitConverter.SingleToInt32Bits(Ball.Pos.Z));
            for (int i = 0; i < Players.Length; i++)
            {
                h = Mix(h, BitConverter.SingleToInt32Bits(Players[i].Pos.X));
                h = Mix(h, BitConverter.SingleToInt32Bits(Players[i].Pos.Y));
                h = Mix(h, BitConverter.SingleToInt32Bits(Players[i].Heading));
                h = Mix(h, BitConverter.SingleToInt32Bits(Players[i].Speed));
                h = Mix(h, BitConverter.SingleToInt32Bits(Players[i].Stamina));
            }

            h = Mix(h, BitConverter.SingleToInt32Bits(Ball.Vel.X));
            h = Mix(h, BitConverter.SingleToInt32Bits(Ball.Vel.Y));
            h = Mix(h, BitConverter.SingleToInt32Bits(Ball.Vel.Z));
            h = Mix(h, Owner != null ? Owner.Index : -1);

            for (int t = 0; t < 2; t++)
            {
                TeamStats s = Teams[t].Stats;
                h = Mix(h, s.Goals);
                h = Mix(h, s.Shots);
                h = Mix(h, s.Passes);
                h = Mix(h, s.Fouls);
                h = Mix(h, s.Yellows + 16 * s.Reds);
                h = Mix(h, s.PossessionTicks);
            }

            h = Mix(h, Events.Count);
            h = Mix(h, (int)Phase);
            return Mix(h, (int)TickCount);
        }

        private static ulong Mix(ulong h, int value)
        {
            h ^= (uint)value;
            return h * 1099511628211UL;
        }

        /// <summary>Un penal ya pitado se lanza aunque se cumpla el tiempo, y se espera a que el tiro termine.</summary>
        private bool PenaltyPending()
        {
            if (_restart.Kind != RestartKind.Penalty)
            {
                return false;
            }

            return Phase == MatchPhase.SetPiece
                   || (Phase == MatchPhase.Playing && _shotLive && TickCount - _shotStartTick < Config.TickRate * Config.Tuning.PenaltyShotSeconds);
        }

        /// <summary>Momento del partido: cuánto empuja cada equipo (solo informativo).</summary>
        public MatchMomentum Momentum { get; private set; }

        private void AddEvent(MatchEventType type, int team, int playerIndex, Vec2 at, bool great = false)
        {
            Momentum?.OnEvent(type, team);
            Events.Add(new MatchEvent { Type = type, Team = team, PlayerIndex = playerIndex, Minute = Minute, Half = Half, X = at.X, Y = at.Y, Great = great });
            CountLostTime(type);
        }

        private void TickPlaying(float dt)
        {
            TickTimers(dt);
            if (!_practiceOn)
            {
                AdaptTactics(dt);
                AiSubstitutions(dt);
                CheckInjuries();
            }

            if (Phase != MatchPhase.Playing)
            {
                return;
            }

            Momentum.Update(dt, Owner != null ? Owner.Team : -1, Owner != null ? Pitch.Progress(Teams[Owner.Team].AttackDirection, Ball.Pos.X) : 0f);
            UpdateMoveTimers(dt);
            SampleHeat();
            SampleAttackZone(dt);
            UpdateRivalPush(dt);
            UpdateAdvantage(dt);
            if (Phase != MatchPhase.Playing) return; // no resolver otra entrada tras cobrar la ventaja
            UpdateHumanControl(dt);
            _planTimer -= dt;
            if (_planTimer <= 0f)
            {
                _planTimer = Config.Ai.DecisionInterval;
                UpdateTeamPlans();
            }

            WatchCrowd(dt);
            RunPlayerAi(dt);
            ApplyHumanInput(dt);
            if (Phase != MatchPhase.Playing) return;
            UpdateShotStopping();
            MovePlayers(dt);

            UpdateBall(dt);
            if (Phase != MatchPhase.Playing)
            {
                return;
            }

            BounceOffWalls();
            TrackDribbleCut(dt);
            ResolveTackles();
            if (Phase != MatchPhase.Playing)
            {
                return;
            }

            ResolveSlides();
            if (Phase != MatchPhase.Playing)
            {
                return;
            }

            CheckBoundaries();
            CountPossession();
        }

        private void TickTimers(float dt)
        {
            _reboundTimer -= dt;
            _passAge += dt;
            _boxHold -= dt;
            _releaseLeft -= dt;
            Teams[0].CounterTimer -= dt;
            Teams[1].CounterTimer -= dt;
            Teams[0].CounterPressTimer -= dt;
            Teams[1].CounterPressTimer -= dt;
            for (int i = 0; i < Players.Length; i++)
            {
                MatchPlayer p = Players[i];
                p.ActionTimer -= dt;
                p.KickTimer -= dt;
                p.TackleTimer -= dt;
                p.ActionDisplayTimer -= dt;
                p.ReactTimer -= dt;
                p.TaskTimer -= dt;
                if (p.SlideTimer > 0f)
                {
                    p.SlideTimer -= dt;
                    if (p.SlideTimer <= 0f)
                    {
                        p.RecoverTimer = Config.Rules.SlideRecovery;
                    }
                }
                else
                {
                    p.RecoverTimer -= dt;
                }

                if (p.StumbleTimer > 0f)
                {
                    p.StumbleTimer -= dt;
                }
            }
        }

        private void CountPossession()
        {
            MatchPlayer holder = Owner ?? LastToucher;
            if (holder != null)
            {
                Teams[holder.Team].Stats.PossessionTicks++;
            }
        }

        /// <summary>
        /// Desvío para esquivar a los jugadores que están en el camino: los compañeros siempre y los rivales salvo el que va a entrar al poseedor (esos se buscan).
        /// Sin esto, todos corren a su objetivo en línea recta y se chocan en cada disputa.
        /// </summary>
        private Vec2 Avoidance(MatchPlayer p)
        {
            PlayerConfig c = Config.Player;
            if (p.IsKeeper || p.Diving || p.Speed < 0.8f)
            {
                return Vec2.Zero;
            }

            TeamState team = Teams[p.Team];
            bool engaged = p.WantsTackle || p == team.Presser || p == team.Presser2 || p == team.SecondPresser || p == team.Chaser || team.IsHuman && team.Controlled == p;
            float radius = c.AvoidRadius, radiusSq = radius * radius;
            Vec2 push = Vec2.Zero;
            for (int j = 0; j < Players.Length; j++)
            {
                MatchPlayer q = Players[j];
                if (q == p || q.SentOff)
                {
                    continue;
                }

                if (q.Team != p.Team && (engaged || q == Owner || p == Owner))
                {
                    continue; // al rival que tiene el balón (o por el que se pelea) se lo va a buscar
                }

                Vec2 away = p.Pos - q.Pos;
                float distanceSq = away.LengthSquared;
                if (distanceSq >= radiusSq || distanceSq < MathUtil.Epsilon)
                {
                    continue;
                }

                float distance = MathF.Sqrt(distanceSq);

                push += away / distance * (1f - distance / radius);
            }

            return push * c.AvoidStrength;
        }

        private void MovePlayers(float dt)
        {
            float margin = Config.Pitch.PlayerMargin;
            for (int i = 0; i < Players.Length; i++)
            {
                MatchPlayer p = Players[i];
                if (p.SentOff)
                {
                    continue;
                }

                p.Sideways = false;
                if (p.DiveAir > 0f)
                {
                    DiveStep(p, dt);
                }
                else if (p.SlideTimer > 0f)
                {
                    SlideStep(p, dt);
                }
                else if (p.RecoverTimer > 0f)
                {
                    p.Speed = 0f; // levantándose tras la barrida
                }
                else
                {
                    Vec2 planned = p.Target;
                    p.Target = p.Celebrating ? planned : planned + Avoidance(p);
                    p.Agility = p == Teams[p.Team].Controlled || p == _passTarget || p.Celebrating ? Config.Player.AlertAgility : 1f;
                    PlayerMotion.Step(p, dt, Config.Player, FatigueScale * Teams[p.Team].StaminaDrain, StartRadius(p), CarryPace(p), Watch(p));
                    p.Target = planned;
                    if (p == Teams[p.Team].SecondPresser)
                    {
                        // Salir a presionar por la segunda marca cansa más que correr sin más.
                        p.Stamina = MathUtil.Clamp01(p.Stamina - Config.Player.SecondPressStaminaDrain * dt * FatigueScale * Teams[p.Team].StaminaDrain);
                    }
                }

                GlideSkill(p, dt);
                if (p.WrongFootTimer > 0f)
                {
                    p.Speed = MathF.Min(p.Speed, p.TopSpeed * Config.Moves.WrongFootSpeed);
                }

                float run = p.Speed * dt;
                p.Stats.Distance += run;
                Teams[p.Team].Stats.Distance += run;
                p.Pos = Pitch.Clamp(p.Pos, margin);
                KeepKeeperInFrontOfHisLine(p);
                FaceTheBall(p, dt);
                if (p.IsKeeper)
                {
                    KeeperLooks(p, dt);
                }

                if (p.StumbleTimer > 0f)
                {
                    p.Speed = MathF.Min(p.Speed, p.TopSpeed * Config.Player.StumbleSpeedFactor);
                    p.Action = PlayerAction.Stumble;
                }
                else if (p.ActionDisplayTimer <= 0f)
                {
                    float relative = p.Speed / p.TopSpeed;
                    p.Action = p.Speed < 0.5f ? PlayerAction.Idle : (relative > 0.85f ? PlayerAction.Sprint : PlayerAction.Run);
                }
            }

            Separate();
            if (Owner != null)
            {
                KeepKeeperInFrontOfHisLine(Owner); // la separación también podría empujarlo detrás de la línea
            }
        }

        /// <summary>El arquero con el balón nunca cruza su propia línea de gol (sería gol en contra).</summary>
        private void KeepKeeperInFrontOfHisLine(MatchPlayer p)
        {
            if (Owner != p || !p.IsKeeper)
            {
                return;
            }

            float end = Teams[p.Team].DefendedEnd;
            float limit = Pitch.HalfLength - Config.Player.KeeperLineInset;
            if (end * p.Pos.X > limit)
            {
                p.Pos = new Vec2(end * limit, p.Pos.Y);
            }
        }

        /// <summary>Un jugador parado gira poco a poco hacia el balón, como haría un jugador real atento a la jugada.</summary>
        private void FaceTheBall(MatchPlayer p, float dt)
        {
            if (p.Speed > 0.3f || p.Stepping)
            {
                return;
            }

            Vec2 toBall = Ball.Pos.Horizontal - p.Pos;
            float wanted = toBall.LengthSquared < 1f ? 0f : MathUtil.AngleDiff(toBall.Angle, p.Heading), slack = Config.Ai.IdleTurnDeadZone;
            if (Owner == p || p.Celebrating || Phase == MatchPhase.SetPiece && p == _taker || MathF.Abs(wanted) < slack)
            {
                // El que saca ya se dio vuelta hacia donde va a patear. Y el que ya mira más o menos hacia el balón no se pone a girar por cada movimiento de la pelota.
                p.TurnVelocity = 0f;
                return;
            }

            float turn = PlayerMotion.Turn(p, wanted - MathF.Sign(wanted) * slack * FaceSlackShare, Config.Ai.IdleTurnFactor, dt, Config.Player);
            p.IdleTurnDegrees += MathF.Abs(turn) * (180f / MathF.PI);
        }

        /// <summary>Cuánto tolera un jugador que ya llegó a su lugar antes de volver a moverse: nada si está metido en la jugada, un poco si acompaña y más si es el arquero con la pelota lejos.</summary>
        private float StartRadius(MatchPlayer p)
        {
            TeamState team = Teams[p.Team];
            if (_hugging && p.Celebrating)
            {
                return Config.Celebration.NestleDistance;
            }

            if (Phase != MatchPhase.Playing || p == Owner || p == _passTarget || p == team.Chaser || p == team.Presser || p == team.Presser2 || p == team.SecondPresser || p == team.Controlled)
            {
                return 0f;
            }

            bool calm = p.IsKeeper && Vec2.Distance(Ball.Pos.Horizontal, Pitch.GoalCenter(team.DefendedEnd)) > Config.Player.KeeperCalmDistance;
            return calm ? Config.Player.KeeperStartRadius : Config.Player.StartRadius;
        }

        /// <summary>
        /// Lo que mira el que se acomoda: la pelota. El que la lleva, el que saca y el que maneja la persona con el joystick van siempre de frente, y también los que
        /// salen a presionar, a buscarla, a recibirla o a cabecear un centro: de costado llegaban tarde.
        /// </summary>
        private Vec2? Watch(MatchPlayer p)
        {
            TeamState team = Teams[p.Team];
            bool led = team.IsHuman && p == team.Controlled && !p.Containing && team.Input.Move.Length > Config.Tuning.HumanMoveDeadZone;
            bool after = p == _passTarget || p == team.Chaser || _crossLive && Owner == null && p.SpeedFactor >= 1f;
            bool presses = !p.Containing && (p == team.Presser || p == team.Presser2 || p == team.SecondPresser);
            return p == Owner || p.Celebrating || KeeperGuards(p) || after || presses || Phase == MatchPhase.SetPiece && p == _taker || led ? (Vec2?)null : Ball.Pos.Horizontal;
        }

        /// <summary>El arquero cubre el ángulo de un rival que la lleva cerca: va corriendo a su lugar, no de costado.</summary>
        private bool KeeperGuards(MatchPlayer p) =>
            p.IsKeeper && Owner != null && Owner.Team != p.Team && Vec2.Distance(Owner.Pos, p.Pos) < Config.Player.KeeperGuardRange;

        /// <summary>Hacia dónde mira el cuerpo del arquero: a la pelota aunque corra a cubrir el ángulo (los pies van hacia donde corre).</summary>
        private void KeeperLooks(MatchPlayer p, float dt)
        {
            float wanted = KeeperGuards(p) && !p.Diving ? (Ball.Pos.Horizontal - p.Pos).Angle : p.Heading;
            p.Facing = float.IsNaN(p.Facing) ? wanted : p.Facing + MathUtil.Clamp(MathUtil.AngleDiff(wanted, p.Facing), -Config.Player.KeeperLookTurn * dt, Config.Player.KeeperLookTurn * dt);
        }

        private const float FaceSlackShare = 0.7f; // hasta dónde gira el que está quieto: un poco más adentro de lo que tolera, para no quedarse en el borde

        private void Separate()
        {
            float min = Phase == MatchPhase.GoalPause ? Config.Celebration.Separation : Config.Player.SeparationDistance;
            float minSq = min * min;
            for (int i = 0; i < Players.Length; i++)
            {
                MatchPlayer a = Players[i];
                if (a.SentOff)
                {
                    continue;
                }

                for (int j = i + 1; j < Players.Length; j++)
                {
                    MatchPlayer b = Players[j];
                    if (b.SentOff)
                    {
                        continue;
                    }

                    Vec2 delta = b.Pos - a.Pos;
                    float distSq = delta.LengthSquared;
                    if (distSq >= minSq)
                    {
                        continue;
                    }

                    float dist = MathF.Sqrt(distSq);
                    Vec2 push = dist > MathUtil.Epsilon ? delta / dist : new Vec2(1f, 0f);
                    float overlap = min - dist;
                    if (a.Team == b.Team || Phase != MatchPhase.Playing)
                    {
                        a.Pos -= push * (overlap * 0.5f);
                        b.Pos += push * (overlap * 0.5f);
                        continue;
                    }

                    // Choque entre rivales: el más fuerte desplaza más al otro y, si el golpe es fuerte, el débil trastabilla.
                    float sa = a.Skill(AttributeId.Strength), sb = b.Skill(AttributeId.Strength);
                    float shareA = MathUtil.Clamp(0.5f + 0.5f * (sb - sa), 0.2f, 0.8f);
                    if (Fallen(a) != Fallen(b))
                    {
                        shareA = Fallen(a) ? 0f : 1f; // al arquero tirado en el piso no se lo lleva por delante: el otro lo esquiva
                    }

                    a.Pos -= push * (overlap * shareA);
                    b.Pos += push * (overlap * (1f - shareA));
                    float impact = MathF.Abs(Vec2.Dot(a.Velocity - b.Velocity, push));
                    if (impact > Config.Player.StumbleMinImpact && a.StumbleTimer <= 0f && b.StumbleTimer <= 0f)
                    {
                        Collide(a, b, sa, sb);
                    }
                }
            }
        }

        private static bool Fallen(MatchPlayer p) => p.IsKeeper && p.RecoverTimer > 0f;

        /// <summary>Hombro con hombro: pierde el equilibrio el más débil (con algo de azar) y puede soltar el balón.</summary>
        /// <summary>Diagnóstico: choques entre rivales con trastabilleo en el partido.</summary>
        public int Collisions { get; private set; }

        private void Collide(MatchPlayer a, MatchPlayer b, float strengthA, float strengthB)
        {
            Collisions++;
            PlayerConfig c = Config.Player;
            float advantageA = c.StumbleStrengthWeight * (strengthA - strengthB) + _rng.NextGaussian(0f, 0.5f);
            MatchPlayer loser = advantageA >= 0f ? b : a;
            loser.StumbleTimer = c.StumbleDuration;
            loser.Speed *= c.StumbleSpeedFactor;
            if (Owner == loser && _rng.NextFloat() < c.StumbleLoseBall)
            {
                // El balón se le escapa hacia delante (no es falta: fue un choque legal).
                Owner = null;
                Vec2 dir = Vec2.FromAngle(loser.Heading);
                Ball.Vel = new Vec3(dir.X * c.HeavyTouchSpeed, dir.Y * c.HeavyTouchSpeed, 0f);
                loser.KickTimer = c.StumbleDuration;
            }
        }

        private void EndHalf()
        {
            _halfTimeBreak = Half == 1; // en el descanso los cambios no gastan ventana
            if (_halfTimeBreak)
            {
                AiTeamTalks(); // la persona da la suya desde la pausa mientras dura el descanso
            }
            bool goToExtraTime = Half == 2 && ExtraTimeAllowed && Teams[0].Stats.Goals + AggregateLead == Teams[1].Stats.Goals;
            AddEvent(goToExtraTime ? MatchEventType.ExtraTimeStart : Half == 3 ? MatchEventType.ExtraTimeHalf : Half == 1 ? MatchEventType.HalfTime : MatchEventType.FullTime,
                -1, -1, Vec2.Zero);
            if (Half == 4 || (Half == 2 && !goToExtraTime))
            {
                Phase = MatchPhase.Finished;
                Owner = null;
                return;
            }

            if (Half >= 2)
            {
                // Prórroga: dos tiempos de 15' sin tiempo agregado; cambian de lado en cada uno y en el primero saca el que empezó el partido.
                if (Half == 2)
                {
                    SecondHalfAdded = _addedMinutes;
                }

                ForgetLostTime();
                _addedDecided = false;
                _addedMinutes = 0;
                Half++;
                ExtraTimePlayed = true;
                HalfElapsed = 0f;
                if (Half == 3)
                {
                    Rest(Config.Player.ExtraTimeRecovery);
                }

                FaceTheGoals();
                PlaceForKickoff(KicksOff(Half));
                return;
            }

            FirstHalfAdded = _addedMinutes;
            ForgetLostTime();
            _addedDecided = false;
            _addedMinutes = 0;
            Half = 2;
            HalfElapsed = 0f;
            Rest(Config.Player.HalfTimeRecovery);
            FaceTheGoals();
            if (ManualHalfTime)
            {
                // El campo queda como estaba (nadie se teletransporta): el segundo tiempo empieza cuando quien juega sale del menú del descanso.
                AwaitingSecondHalf = true;
                return;
            }

            PlaceForKickoff(KicksOff(Half));
        }

        /// <summary>
        /// Si es verdadero, el motor se detiene al final del primer tiempo (<see cref="AwaitingSecondHalf"/>) hasta que se llame a
        /// <see cref="StartSecondHalf"/>. Es falso por defecto: simulaciones y pruebas pasan solas al segundo tiempo.
        /// </summary>
        public bool ManualHalfTime { get; set; }

        /// <summary>Verdadero en el descanso, con el motor detenido a la espera de <see cref="StartSecondHalf"/>.</summary>
        public bool AwaitingSecondHalf { get; private set; }

        /// <summary>Termina el descanso: los equipos salen a sus posiciones y se prepara el saque del medio del segundo tiempo.</summary>
        public void StartSecondHalf()
        {
            if (!AwaitingSecondHalf)
            {
                return;
            }

            AwaitingSecondHalf = false;
            ApplySubstitutions(0);
            ApplySubstitutions(1);
            PlaceForKickoff(KicksOff(Half));
        }
    }
}
