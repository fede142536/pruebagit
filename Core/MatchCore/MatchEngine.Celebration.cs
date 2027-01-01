using System;
using Football.Core.Common;

namespace Football.Core.MatchCore
{
    // Festejo de un gol, durante la pausa: el goleador corre y festeja, los compañeros lo abrazan, los rivales quedan abatidos y, si apura el
    // resultado, busca el balón. Solo mueve figuras: ni el azar, ni la energía, ni el reloj del partido dependen de lo que pase acá.
    public sealed partial class MatchEngine
    {
        private const float DisplaySeconds = 0.3f;      // la acción se renueva en cada paso: alcanza con que no se apague entre dos decisiones
        private const int DejectedKinds = 3;            // cada rival abatido se recompone en un momento distinto
        private readonly MatchPlayer[] _celebrationMates = new MatchPlayer[MatchSnapshot.PlayerCount / 2];
        private readonly MatchPlayer[] _beaten = new MatchPlayer[MatchSnapshot.PlayerCount / 2];
        private readonly float[] _keptStamina = new float[MatchSnapshot.PlayerCount];
        private readonly MatchPlayer[] _celebrationPair = new MatchPlayer[2];
        private int _mateCount, _beatenCount;
        private GoalCelebration _celebration;
        private float _celebrationSide = 1f;
        private bool _celebrationInward;
        private Vec2 _standFacing, _hugFacing;
        private float _celebrationClock, _poseClock, _slideSpeed;
        private bool _posing, _hugging, _carrying;
        private Vec2 _celebrationSpot, _friendsSpot;

        /// <summary>En qué orden se turnan los festejos en este partido (<see cref="GoalCelebration.OrderOf"/>): sale de la semilla.</summary>
        public uint CelebrationOrder { get; set; }

        /// <summary>Festejo en curso (o el del último gol): lo usan la cámara, el público y el sonido.</summary>
        public GoalCelebration Celebration => _celebration;

        /// <summary>Segundos desde el último gol, mientras dura la pausa.</summary>
        public float CelebrationClock => _celebrationClock;

        /// <summary>Uno de los dos compañeros que, lejos del goleador, se buscan para abrazarse entre ellos (null si no quedaron dos).</summary>
        /// <param name="which">0 o 1.</param>
        /// <returns>El jugador.</returns>
        public MatchPlayer CelebrationFriend(int which) => _celebrationPair[which];

        /// <summary>Saltea lo que queda del festejo (la persona tocó la pantalla): el partido sigue enseguida.</summary>
        public void SkipCelebration()
        {
            if (Phase == MatchPhase.GoalPause && (_shootout == null || _shootout.Decided) && !_practiceOn)
            {
                _phaseTimer = MathF.Min(_phaseTimer, Config.Celebration.SkipSeconds);
            }
        }

        private void BeginCelebration(int scoring)
        {
            ResetCelebration();
            if (_celebrator == null)
            {
                _celebration = new GoalCelebration(CelebrationStyle.None, Config.Celebration.LowIntensity, 0, Config.Rules.GoalPauseDuration);
            }
            else
            {
                int own = Teams[scoring].Stats.Goals, other = Teams[1 - scoring].Stats.Goals;
                _celebration = GoalCelebration.Choose(Config.Celebration, own - other, Minute / (2f * Config.Rules.MinutesPerHalf),
                    CelebrationOrder, own + other);
                PlanCelebration(_celebrator);
            }

            Vec2 goal = new Vec2(Teams[scoring].AttackDirection * Pitch.HalfLength, 0f);
            _beatenCount = Nearest(Teams[1 - scoring], goal, _dejected, Config.Celebration.DejectedRivals, _beaten);
        }

        /// <summary>En la tanda, cada penal se grita un momento; el que la define se festeja como el gol más importante.</summary>
        private void BeginShootoutCelebration(int team, bool scored)
        {
            ResetCelebration();
            CelebrationConfig c = Config.Celebration;
            if (_shootout.Decided)
            {
                if (!scored)
                {
                    _celebrator = Teams[1 - team].Players[0]; // lo ganó el arquero: corren todos hacia él
                }

                _celebration = new GoalCelebration(CelebrationOrder % 2 == 0 ? CelebrationStyle.KneeSlide : CelebrationStyle.Dive, 1f, c.MaxMates, c.LongSeconds);
                _beatenCount = Nearest(Teams[1 - _celebrator.Team], _celebrator.Pos, null, c.DejectedRivals, _beaten);
            }
            else
            {
                _celebration = new GoalCelebration(CelebrationStyle.Corner, c.LowIntensity, 0, c.ShortSeconds);
            }

            if (_celebrator != null)
            {
                PlanCelebration(_celebrator);
            }
        }

        /// <summary>Banda hacia la que se festeja: +1 la del fondo (tribuna principal), −1 la de las cámaras.</summary>
        public float CelebrationSide => _celebrationSide;

        /// <summary>El festejo va hacia el medio, a buscar a los compañeros (cancha cerrada y tanda de penales), y no hacia la tribuna.</summary>
        public bool CelebrationInward => _celebrationInward;

        /// <summary>Hacia dónde mira el goleador mientras hace su gesto (unitario): la tribuna o, si se desliza de rodillas, hacia donde iba.</summary>
        public Vec2 CelebrationFacing => _posing && Slides(_celebration.Style) && Celebrator != null ? Vec2.FromAngle(Celebrator.Heading) : _standFacing.Normalized;

        private void ResetCelebration()
        {
            _celebrationClock = _poseClock = _slideSpeed = 0f;
            _posing = _hugging = _carrying = false;
            _mateCount = _beatenCount = 0;
            _celebrationPair[0] = _celebrationPair[1] = null;
            for (int i = 0; i < Players.Length; i++)
            {
                Players[i].Celebrating = false;
            }
        }

        /// <summary>Adónde corre el goleador y qué compañeros van con él.</summary>
        private void PlanCelebration(MatchPlayer scorer)
        {
            CelebrationConfig c = Config.Celebration;
            scorer.Celebrating = true;
            float sx = scorer.Pos.X >= 0f ? 1f : -1f, sy = scorer.Pos.Y >= -c.CentreBand ? 1f : -1f; // por el medio, hacia la tribuna principal
            _celebrationSide = sy;
            var corner = new Vec2(sx * (Pitch.HalfLength - Config.Tuning.CelebrationInset), sy * (Pitch.HalfWidth - Config.Tuning.CelebrationInset));
            float distance = (corner - scorer.Pos).Length, run = c.RunMeters * (_celebration.Style == CelebrationStyle.Quiet ? c.QuietRunShare : 1f);
            _celebrationSpot = distance <= run ? corner : scorer.Pos + (corner - scorer.Pos) * (run / distance);
            _standFacing = new Vec2(sx * c.EndFacing, sy); // de cara a la tribuna que festeja
            _hugFacing = -_standFacing;                    // y se da vuelta hacia los que llegan
            _celebrationInward = Config.Pitch.Walls || _shootout != null;
            if (_celebrationInward)
            {
                // Entre cuatro paredes no hay tribuna adonde ir, y en los penales todos esperan en el medio: corre hacia sus compañeros.
                _celebrationSpot = new Vec2(scorer.Pos.X - sx * (Config.Pitch.Walls ? c.WallsRunMeters : c.RunMeters), scorer.Pos.Y * 0.5f);
                _standFacing = _hugFacing = new Vec2(-sx, 0f);
            }

            _mateCount = Nearest(Teams[scorer.Team], scorer.Pos, scorer, _celebration.Mates, _celebrationMates);
            for (int k = 0; k < _mateCount; k++)
            {
                _celebrationMates[k].Celebrating = true;
            }

            PlanFriends(Teams[scorer.Team]);
        }

        /// <summary>De los que no van al abrazo del goleador, los dos que están más cerca entre sí se abrazan.</summary>
        private void PlanFriends(TeamState team)
        {
            float best = float.MaxValue;
            for (int i = team.FirstOutfield; i < team.Players.Length; i++)
            {
                for (int k = i + 1; k < team.Players.Length; k++)
                {
                    MatchPlayer a = team.Players[i], b = team.Players[k];
                    float apart = (a.Pos - b.Pos).LengthSquared;
                    if (apart < best && !a.Celebrating && !b.Celebrating && !a.SentOff && !b.SentOff)
                    {
                        best = apart;
                        _celebrationPair[0] = a.Pos.X <= b.Pos.X ? a : b;
                        _celebrationPair[1] = a.Pos.X <= b.Pos.X ? b : a;
                    }
                }
            }

            if (_celebrationPair[0] != null)
            {
                _celebrationPair[0].Celebrating = _celebrationPair[1].Celebrating = true;
                _friendsSpot = Pitch.Clamp((_celebrationPair[0].Pos + _celebrationPair[1].Pos) * 0.5f, Config.Pitch.PlayerMargin);
            }
        }

        /// <summary>Los dos amigos se encuentran a mitad de camino.</summary>
        private Vec2 FriendSpot(int which) => _friendsSpot + new Vec2((which == 0 ? -0.5f : 0.5f) * Config.Celebration.HugDistance, 0f);

        /// <summary>Festeja lejos del goleador: no fue al abrazo y todavía no volvió a su lugar.</summary>
        private bool CheersFromAfar(MatchPlayer p) =>
            !p.Celebrating && !p.SentOff && p != Celebrator && _celebrationClock < Config.Celebration.FarSeconds;

        /// <summary>Anota los jugadores de campo más cercanos a un punto, del más cerca al más lejos.</summary>
        private static int Nearest(TeamState team, Vec2 point, MatchPlayer except, int wanted, MatchPlayer[] into)
        {
            int count = 0;
            wanted = Math.Min(wanted, into.Length);
            for (int i = team.FirstOutfield; i < team.Players.Length; i++)
            {
                MatchPlayer p = team.Players[i];
                if (p == except || p.SentOff)
                {
                    continue;
                }

                float d = (p.Pos - point).LengthSquared;
                int k = count;
                while (k > 0 && d < (into[k - 1].Pos - point).LengthSquared)
                {
                    k--;
                }

                if (k >= wanted)
                {
                    continue;
                }

                count = Math.Min(count + 1, wanted);
                for (int m = count - 1; m > k; m--)
                {
                    into[m] = into[m - 1];
                }

                into[k] = p;
            }

            return count;
        }

        /// <summary>Destinos del festejo; pisa los del saque del medio para los que participan.</summary>
        private void UpdateCelebrationTargets()
        {
            if (Phase != MatchPhase.GoalPause)
            {
                return;
            }

            CelebrationConfig c = Config.Celebration;
            if (_beatenCount > 0)
            {
                TeamState beaten = Teams[_beaten[0].Team];
                for (int i = 0; i < beaten.Players.Length; i++)
                {
                    beaten.Players[i].SpeedFactor *= c.RivalWalkFactor; // los que recibieron el gol vuelven al medio caminando
                }
            }

            MatchPlayer scorer = Celebrator;
            if (scorer == null || scorer.SentOff)
            {
                return;
            }

            scorer.SpeedFactor = 1f;
            if (_celebration.Style == CelebrationStyle.Hurry)
            {
                scorer.Target = _carrying ? Vec2.Zero : NearTheBall;
                return;
            }

            scorer.Target = _posing ? scorer.Pos : _celebrationSpot;
            foreach (MatchPlayer p in Teams[scorer.Team].Players)
            {
                if (CheersFromAfar(p))
                {
                    p.Target = p.Pos;
                }
            }

            for (int k = 0; k < _celebrationPair.Length && _celebrationPair[k] != null; k++)
            {
                _celebrationPair[k].Target = FriendSpot(k);
                _celebrationPair[k].SpeedFactor = 1f;
            }

            for (int k = 0; k < _mateCount; k++)
            {
                MatchPlayer mate = _celebrationMates[k];
                bool onTop = !_posing && Vec2.Distance(mate.Pos, scorer.Pos) < c.ChaseDistance;
                mate.Target = MateSpot(k, scorer);
                float away = Vec2.Distance(mate.Pos, mate.Target);
                bool beside = _hugging && away < c.CloseDistance;
                float jog = MathF.Min(1f, c.CloseFactor / MathUtil.Clamp(away / Config.Player.ArriveRadius, 0.25f, 1f)); // tope de velocidad: el freno de llegada (PlayerMotion) ya achica la del que está cerca
                mate.SpeedFactor = _celebrationClock < k * c.MateDelay ? 0f : beside ? jog : onTop ? c.ChaseFactor : 1f;
            }
        }

        /// <summary>Lugar de un compañero: un primer anillo pegado al goleador y un segundo que salta alrededor, del lado de la cancha.</summary>
        private Vec2 MateSpot(int k, MatchPlayer scorer)
        {
            CelebrationConfig c = Config.Celebration;
            bool inner = k < c.HugMates;
            int slots = inner ? Math.Min(c.HugMates, _mateCount) : _mateCount - c.HugMates, slot = inner ? k : k - c.HugMates;
            float radius = (inner ? c.HugDistance : c.RingDistance) + (_hugging ? 0f : c.WaitDistance);
            if (!_hugging && inner && Cradling)
            {
                // A sus costados y en la misma línea, todos de cara a la tribuna.
                Vec2 facing = _standFacing.Normalized;
                return scorer.Pos + new Vec2(-facing.Y, facing.X) * ((slot % 2 == 0 ? 1f : -1f) * (slot / 2 + 1) * c.CradleGap);
            }

            if (_hugging && inner)
            {
                // Alrededor de él y a la misma distancia entre sí, los primeros de frente: uno, cara a cara; dos, uno a cada lado de su pecho; cuatro, toda la vuelta.
                float step = slots % 2 == 0 ? slot / 2 + 0.5f : (slot + 1) / 2;
                return scorer.Pos + Vec2.FromAngle(_hugFacing.Angle + (slot % 2 == 0 ? -step : step) * InnerGap) * radius;
            }

            float spread = slots <= 1 ? 0f : slot / (slots - 1f) - 0.5f;
            Vec2 back = _hugging ? -scorer.Pos : -CelebrationFacing;
            return scorer.Pos + Vec2.FromAngle(back.Angle + spread * (_hugging ? OuterArc : WaitArc)) * radius; // hasta que lo abrazan se quedan detrás: no le tapan el gesto
        }

        private const float InnerGap = 1.6f / 3f * MathF.PI, OuterArc = 1.1f * MathF.PI, WaitArc = 0.7f * MathF.PI;

        /// <summary>Al empezar el gesto y al empezar el abrazo, cada lugar lo ocupa el que está más cerca: nadie cruza por el medio.</summary>
        /// <param name="scorer">Goleador.</param>
        /// <param name="places">Cuántos lugares se reparten.</param>
        private void TakePlaces(MatchPlayer scorer, int places)
        {
            for (int k = 0; k < places; k++)
            {
                Vec2 spot = MateSpot(k, scorer);
                int closest = k;
                for (int m = k + 1; m < _mateCount; m++)
                {
                    closest = Vec2.Distance(_celebrationMates[m].Pos, spot) < Vec2.Distance(_celebrationMates[closest].Pos, spot) ? m : closest;
                }

                (_celebrationMates[k], _celebrationMates[closest]) = (_celebrationMates[closest], _celebrationMates[k]);
            }
        }

        private void KeepStamina(bool save)
        {
            for (int i = 0; i < Players.Length; i++)
            {
                if (save)
                {
                    _keptStamina[i] = Players[i].Stamina;
                }
                else
                {
                    Players[i].Stamina = _keptStamina[i]; // nadie se cansa festejando ni descansa en la pausa
                }
            }
        }

        private void TickCelebration(float dt)
        {
            _celebrationClock += dt;
            CelebrationConfig c = Config.Celebration;
            for (int k = 0; k < _beatenCount; k++)
            {
                if (_celebrationClock < c.DejectedSeconds * (1f - 0.12f * (k % DejectedKinds)))
                {
                    Deject(_beaten[k]);
                }
            }

            MatchPlayer scorer = Celebrator;
            if (_beatenCount > 0 && _celebrationClock < c.DejectedSeconds && Teams[_beaten[0].Team].FirstOutfield > 0)
            {
                Deject(Teams[_beaten[0].Team].Players[0]); // el arquero vencido
            }

            if (scorer == null || scorer.SentOff)
            {
                return;
            }

            if (_celebration.Style == CelebrationStyle.Hurry)
            {
                CarryToTheCentre(scorer);
                return;
            }

            if (!_posing)
            {
                Show(scorer, PlayerAction.CelebrateRun);
                if (Vec2.Distance(scorer.Pos, _celebrationSpot) < c.CarryReach || _celebrationClock >= c.RunMaxSeconds)
                {
                    _posing = true;
                    _slideSpeed = Slides(_celebration.Style) ? c.SlideSpeed : 0f;
                    scorer.Target = scorer.Pos;
                    TakePlaces(scorer, _mateCount);
                }
            }
            else
            {
                if (_slideSpeed > 0f || scorer.Speed <= c.StandSpeed)
                {
                    _poseClock += dt; // el gesto se cuenta desde que frenó: si no, el frenado se comía la mitad
                }

                PoseScorer(scorer, dt);
            }

            CheerFarAway(scorer, dt);

            for (int k = 0; k < _mateCount; k++)
            {
                MatchPlayer mate = _celebrationMates[k];
                bool running = mate.Speed > c.StandSpeed || _celebrationClock >= k * c.MateDelay && Vec2.Distance(mate.Pos, scorer.Pos) > c.RingDistance + c.WaitDistance + 1f;
                bool cradle = Cradling && !_hugging && k < c.HugMates && scorer.Action == PlayerAction.Cradle && Vec2.Distance(mate.Pos, mate.Target) < Config.Player.StopRadius;
                Show(mate, running ? PlayerAction.CelebrateRun : _hugging && k < c.HugMates ? PlayerAction.Hug : cradle ? PlayerAction.Cradle : PlayerAction.ArmsUp);
                NestleIn(mate, dt);
                bool there = _hugging || !_posing || Vec2.Distance(mate.Pos, mate.Target) < Config.Player.StopRadius; // primero llega y después se da vuelta: si no, camina de costado y se aleja
                if (!running && there)
                {
                    Turn(mate, cradle ? _standFacing : scorer.Pos - mate.Pos, dt);
                }
            }
        }

        /// <summary>Se tira al césped y resbala: avanza solo, mirando hacia donde iba.</summary>
        private static bool Slides(CelebrationStyle style) => style == CelebrationStyle.KneeSlide || style == CelebrationStyle.Dive;

        /// <summary>Está en el lugar y los compañeros se le ponen al lado para hacer la cuna todos juntos.</summary>
        private bool Cradling => _posing && _celebration.Style == CelebrationStyle.Cradle;

        /// <summary>En el abrazo, el que ya llegó se arrima a su lugar de costado, sin dejar de mirar al goleador: si caminara, se iría para donde mira y dejaría un hueco.</summary>
        private void NestleIn(MatchPlayer mate, float dt)
        {
            Vec2 left = mate.Target - mate.Pos;
            float away = left.Length;
            if (_hugging && away < Config.Celebration.NestleDistance && mate.Speed < Config.Celebration.StandSpeed)
            {
                mate.Settled = true;
                mate.Pos += left * MathF.Min(1f, Config.Celebration.NestleSpeed * dt / MathF.Max(away, MathUtil.Epsilon));
            }
        }

        /// <summary>El abrazo de los dos amigos y los brazos en alto de los que quedaron lejos (el arquero, por ejemplo).</summary>
        private void CheerFarAway(MatchPlayer scorer, float dt)
        {
            CelebrationConfig c = Config.Celebration;
            foreach (MatchPlayer p in Teams[scorer.Team].Players)
            {
                if (CheersFromAfar(p) && p.Speed < c.StandSpeed)
                {
                    Show(p, PlayerAction.ArmsUp);
                    Turn(p, scorer.Pos - p.Pos, dt);
                }
            }

            MatchPlayer a = _celebrationPair[0], b = _celebrationPair[1];
            if (a == null)
            {
                return;
            }

            bool together = Vec2.Distance(a.Pos, b.Pos) < c.RingDistance && FacesFriend(a, b) && FacesFriend(b, a); // primero se frenan y se miran; después, los brazos
            for (int k = 0; k < _celebrationPair.Length; k++)
            {
                MatchPlayer p = _celebrationPair[k], other = _celebrationPair[1 - k];
                Show(p, together ? PlayerAction.Hug : p.Speed > c.StandSpeed ? PlayerAction.CelebrateRun : PlayerAction.ArmsUp);
                if (p.Speed <= c.StandSpeed)
                {
                    Turn(p, other.Pos - p.Pos, dt);
                }
            }
        }

        private bool FacesFriend(MatchPlayer p, MatchPlayer other) =>
            p.Speed <= Config.Celebration.StandSpeed && Vec2.Dot(Vec2.FromAngle(p.Heading), (other.Pos - p.Pos).Normalized) > FriendsFacing;

        private const float FriendsFacing = 0.8f;

        private void PoseScorer(MatchPlayer scorer, float dt)
        {
            CelebrationConfig c = Config.Celebration;
            if (_slideSpeed > 0f)
            {
                // Se deja caer y se desliza: avanza solo, cada vez más lento.
                scorer.Speed = 0f;
                scorer.Pos = Pitch.Clamp(scorer.Pos + Vec2.FromAngle(scorer.Heading) * (_slideSpeed * dt), MathF.Min(Config.Pitch.PlayerMargin, 0f));
                _slideSpeed -= (_celebration.Style == CelebrationStyle.Dive ? c.DiveBrake : c.SlideBrake) * dt;
                Show(scorer, PoseOf(_celebration.Style));
                return;
            }

            if (!_hugging)
            {
                bool near = _mateCount > 0 && Vec2.Distance(_celebrationMates[0].Pos, scorer.Pos) < c.RingDistance + c.WaitDistance + 1f;
                _hugging = near && _poseClock >= AloneSeconds(_celebration.Style);
                if (_hugging)
                {
                    TakePlaces(scorer, Math.Min(c.HugMates, _mateCount));
                }
            }

            if (_hugging)
            {
                Turn(scorer, _hugFacing, dt);
                Show(scorer, PlayerAction.Hug);
                return;
            }

            if (scorer.Speed > c.StandSpeed)
            {
                Show(scorer, PlayerAction.CelebrateRun);
                return;
            }

            if (!Slides(_celebration.Style))
            {
                bool backwards = _celebration.Style == CelebrationStyle.Leap && _poseClock < c.LeapAt; // primero les da la espalda; la media vuelta la da en el aire
                Turn(scorer, backwards ? -_standFacing : _standFacing, dt);
            }

            Show(scorer, PoseOf(_celebration.Style));
        }

        /// <summary>Cuánto festeja solo antes de que lo abracen.</summary>
        private float AloneSeconds(CelebrationStyle style)
        {
            CelebrationConfig c = Config.Celebration;
            switch (style)
            {
                case CelebrationStyle.Quiet: return 0f;
                case CelebrationStyle.Corner: return c.DanceSeconds;
                case CelebrationStyle.Leap: return c.LeapSeconds;
                case CelebrationStyle.Cradle: return c.CradleSeconds;
                case CelebrationStyle.Dive: return c.DiveSeconds;
                default: return c.PoseSeconds;
            }
        }

        private static PlayerAction PoseOf(CelebrationStyle style)
        {
            switch (style)
            {
                case CelebrationStyle.KneeSlide: return PlayerAction.KneeSlide;
                case CelebrationStyle.HandToEar: return PlayerAction.HandToEar;
                case CelebrationStyle.Badge: return PlayerAction.BadgeKiss;
                case CelebrationStyle.Quiet: return PlayerAction.ArmsUp;
                case CelebrationStyle.Leap: return PlayerAction.Leap;
                case CelebrationStyle.Cradle: return PlayerAction.Cradle;
                case CelebrationStyle.Dive: return PlayerAction.BellySlide;
                case CelebrationStyle.Applaud: return PlayerAction.ApplaudStand;
                case CelebrationStyle.FistJump: return PlayerAction.FistJump;
                default: return PlayerAction.Celebrate;
            }
        }

        /// <summary>Saca el balón de la red y lo lleva corriendo al medio.</summary>
        private void CarryToTheCentre(MatchPlayer scorer)
        {
            CelebrationConfig c = Config.Celebration;
            if (!_carrying)
            {
                Show(scorer, PlayerAction.Sprint);
                _carrying = Vec2.Distance(scorer.Pos, NearTheBall) < c.CarryReach;
                scorer.Target = _carrying ? Vec2.Zero : NearTheBall;
                return;
            }

            Show(scorer, PlayerAction.CarryBall);
            BallInNet = false;
            Vec2 at = scorer.Pos + Vec2.FromAngle(scorer.Heading) * c.CarryAhead;
            Ball.Pos = new Vec3(at.X, at.Y, c.CarryHeight);
            Ball.Vel = Vec3.Zero;
        }

        /// <summary>Lo más cerca del balón que puede llegar un jugador: en la cancha cerrada la red queda detrás de la pared y lo saca estirándose.</summary>
        private Vec2 NearTheBall => Pitch.Clamp(Ball.Pos.Horizontal, Config.Pitch.PlayerMargin);

        private void Deject(MatchPlayer p)
        {
            if (p.SentOff || p == Celebrator)
            {
                return;
            }

            p.Target = p.Pos;
            p.SpeedFactor = 0f;
            if (p.Speed < Config.Celebration.StandSpeed && p.Action != PlayerAction.Dive)
            {
                Show(p, PlayerAction.Dejected);
            }
        }

        private void Show(MatchPlayer p, PlayerAction action)
        {
            p.Action = action;
            p.ActionDisplayTimer = DisplaySeconds;
        }

        private void Turn(MatchPlayer p, Vec2 toward, float dt)
        {
            if (toward.LengthSquared > MathUtil.Epsilon)
            {
                float most = Config.Celebration.TurnRate * dt;
                p.Heading += MathUtil.Clamp(MathUtil.AngleDiff(toward.Angle, p.Heading), -most, most);
            }
        }
    }
}
