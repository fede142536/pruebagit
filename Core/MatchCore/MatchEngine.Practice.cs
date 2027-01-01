using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    /// <summary>Ejercicios del modo Entrenamiento.</summary>
    public enum PracticeDrill
    {
        /// <summary>Práctica libre: tus tres jugadores contra un arquero.</summary>
        Free,
        /// <summary>Tiros libres con barrera, desde un lugar distinto cada vez.</summary>
        FreeKicks,
        /// <summary>Penales.</summary>
        Penalties,
        /// <summary>Mano a mano: un jugador arranca con la pelota y solo queda el arquero.</summary>
        OneOnOne,
        /// <summary>Defensa: dos rivales atacan tu arco; sale bien si la recuperas, la sacas o aguantas el tiempo.</summary>
        Defend,
        /// <summary>Tutorial: una lección por botón, en el orden de <see cref="PracticeLesson"/>.</summary>
        Tutorial,
        /// <summary>Atajar penales: patea el rival y tú eliges a dónde se tira tu arquero. Sale bien si no es gol.</summary>
        SavePenalties,
        /// <summary>Pasá, picá y recibí la devolución, con un defensor en el carril.</summary>
        WallPass,
        /// <summary>Rematá en movimiento con el interior o el exterior del botín.</summary>
        CurveShot
    }

    /// <summary>Qué influyó en el último intento de un ejercicio guiado.</summary>
    public enum PracticeFeedback
    {
        /// <summary>No hay devolución para este intento.</summary>
        None,
        /// <summary>El toque de precisión fue temprano.</summary>
        Early,
        /// <summary>El toque de precisión fue tarde.</summary>
        Late,
        /// <summary>Faltó el toque de precisión.</summary>
        Unstruck,
        /// <summary>Se cargó demasiado alto.</summary>
        Power,
        /// <summary>El cuerpo estaba mal perfilado.</summary>
        Profile,
        /// <summary>El remate salió de empeine, sin comba buscada.</summary>
        Straight,
        /// <summary>Comba con el interior.</summary>
        Inside,
        /// <summary>Comba con el exterior.</summary>
        Outside,
        /// <summary>El toque se frenó en el centro de la barra.</summary>
        Timed,
        /// <summary>El que picó controló la devolución.</summary>
        WallComplete,
        /// <summary>El rival cortó la jugada.</summary>
        WallCut,
        /// <summary>El primer pase llegó, pero la devolución no llegó al que picó.</summary>
        WallReturn,
        /// <summary>No llegó a empezar la pared.</summary>
        WallStart
    }

    /// <summary>Lecciones del tutorial, en orden: primero con la pelota y después sin ella.</summary>
    public enum PracticeLesson
    {
        /// <summary>Completar un pase.</summary>
        Pass,
        /// <summary>Hacer un regate.</summary>
        Skill,
        /// <summary>Cubrir la pelota con el cuerpo.</summary>
        Shield,
        /// <summary>Pedirle a un compañero que pique.</summary>
        Call,
        /// <summary>Jugar una pared.</summary>
        OneTwo,
        /// <summary>Patear entre los tres palos.</summary>
        Shoot,
        /// <summary>Contener al rival sin entrarle.</summary>
        Contain,
        /// <summary>Chocar hombro con hombro.</summary>
        Charge,
        /// <summary>Barrer.</summary>
        Slide,
        /// <summary>Recuperar la pelota.</summary>
        Recover
    }

    /// <summary>De qué lado se patean los tiros libres de la práctica.</summary>
    public enum PracticeSide
    {
        /// <summary>De cualquiera, distinto cada vez.</summary>
        Any,
        /// <summary>Por la izquierda de quien ataca.</summary>
        Left,
        /// <summary>De frente al arco.</summary>
        Center,
        /// <summary>Por la derecha de quien ataca.</summary>
        Right
    }

    /// <summary>Desde qué distancia se patean los tiros libres de la práctica.</summary>
    public enum PracticeRange
    {
        /// <summary>Distinta cada vez.</summary>
        Any,
        /// <summary>Cerca del área.</summary>
        Near,
        /// <summary>Desde lejos.</summary>
        Far
    }

    /// <summary>Opciones de un ejercicio.</summary>
    public sealed class PracticeOptions
    {
        /// <summary>Jugador que hace todos los intentos (su lugar en el equipo), o −1 para turnarse.</summary>
        public int Taker = -1;
        /// <summary>Lado de los tiros libres.</summary>
        public PracticeSide Side;
        /// <summary>Distancia de los tiros libres.</summary>
        public PracticeRange Range;
        /// <summary>Se juega el desafío del ejercicio (intentos contados y medallas).</summary>
        public bool Challenge;
    }

    /// <summary>Desafío de un ejercicio: cuántos intentos hay y cuántos aciertos pide cada medalla.</summary>
    [Serializable]
    public sealed class PracticeChallenge
    {
        /// <summary>Ejercicio.</summary>
        public PracticeDrill Drill;
        /// <summary>Intentos.</summary>
        public int Attempts = 10;
        /// <summary>Aciertos para la medalla de bronce.</summary>
        public int Bronze;
        /// <summary>Aciertos para la de plata.</summary>
        public int Silver;
        /// <summary>Aciertos para la de oro.</summary>
        public int Gold;

        /// <summary>Medalla que corresponde: 0 ninguna, 1 bronce, 2 plata, 3 oro.</summary>
        /// <param name="score">Aciertos.</param>
        public int MedalFor(int score) => score >= Gold ? 3 : score >= Silver ? 2 : score >= Bronze ? 1 : 0;
    }

    // Modo Entrenamiento en la cancha cerrada: el reloj no corre, no hay faltas, cambios ni lesiones, y cada intento vuelve a empezar solo.
    public sealed partial class MatchEngine
    {
        private const int PracticeUserTeam = 0, PracticeRivalTeam = 1;
        private bool _practiceOn, _practicePlacing;
        private float _practiceTimer;
        private MatchPlayer _practiceTaker;
        private PracticeOptions _practiceOptions = new PracticeOptions();
        private float _lessonHold, _lessonCooldown;
        private int _lessonPasses, _lessonShots;
        private PracticeFeedback _practiceContact;
        private bool _practiceCurved;
        private MatchPlayer _wallRunner, _wallPartner;
        private bool _wallReachedPartner, _wallReturning;

        /// <summary>Devolución técnica del intento más reciente.</summary>
        public PracticeFeedback LastPracticeFeedback { get; private set; }

        /// <summary>Ya encontró al compañero: ahora toca devolverle al que picó.</summary>
        public bool PracticeWallReturn => Drill == PracticeDrill.WallPass && _wallReachedPartner;

        /// <summary>El motor está en modo Entrenamiento.</summary>
        public bool PracticeActive => _practiceOn;

        /// <summary>Ejercicio en curso.</summary>
        public PracticeDrill Drill { get; private set; }

        /// <summary>Intentos terminados (en la práctica libre, remates).</summary>
        public int PracticeAttempts { get; private set; }

        /// <summary>Intentos que salieron bien: goles, ataques cortados (defensa) o penales que no fueron gol (atajar).</summary>
        public int PracticeGoals { get; private set; }

        /// <summary>Desafío en curso, o null si se practica sin límite.</summary>
        public PracticeChallenge Challenge { get; private set; }

        /// <summary>Terminó el desafío o el tutorial: ya no empiezan más intentos.</summary>
        public bool PracticeDone { get; private set; }

        /// <summary>Lección en curso del tutorial.</summary>
        public PracticeLesson Lesson { get; private set; }

        /// <summary>Veces que ya salió la lección en curso.</summary>
        public int LessonProgress { get; private set; }

        /// <summary>Lecciones del tutorial.</summary>
        public static readonly int LessonCount = Enum.GetValues(typeof(PracticeLesson)).Length;

        /// <summary>El equipo que patea en este ejercicio (y el otro ataja).</summary>
        private int PracticeKickingTeam => Drill == PracticeDrill.SavePenalties ? PracticeRivalTeam : PracticeUserTeam;

        /// <summary>El intento es de defensa: el rival ataca y tu equipo no tiene la pelota.</summary>
        private bool PracticeDefending => Drill == PracticeDrill.Defend || (Drill == PracticeDrill.Tutorial && Lesson >= PracticeLesson.Contain);

        /// <summary>El intento es de juego libre: el equipo entero contra el arquero, sin contar intentos.</summary>
        private bool PracticeOpen => Drill == PracticeDrill.Free || (Drill == PracticeDrill.Tutorial && Lesson < PracticeLesson.Contain);

        /// <summary>
        /// Empieza un ejercicio. El equipo 0 patea y el 1 ataja (en <see cref="PracticeDrill.SavePenalties"/>, al revés): el que ataja necesita arquero
        /// (<see cref="Formations.IndoorKeeper"/>). Los jugadores que el ejercicio no usa salen de la cancha.
        /// </summary>
        /// <param name="drill">Ejercicio.</param>
        /// <param name="options">Pateador, lugar y desafío; null = por defecto.</param>
        public void BeginPractice(PracticeDrill drill, PracticeOptions options = null)
        {
            Drill = drill;
            if (!Teams[1 - PracticeKickingTeam].HasKeeper)
            {
                throw new InvalidOperationException("El equipo que ataja en la práctica necesita arquero.");
            }

            _practiceOn = true;
            PracticeAttempts = PracticeGoals = 0;
            PracticeDone = false;
            LastPracticeFeedback = PracticeFeedback.None;
            Lesson = 0;
            LessonProgress = 0;
            _lessonHold = _lessonCooldown = 0f;
            _lessonPasses = _lessonShots = 0;
            _practiceOptions = options ?? new PracticeOptions();
            Challenge = _practiceOptions.Challenge ? Array.Find(Config.Practice.Challenges, c => c.Drill == drill) : null;
            StartPracticeAttempt();
        }

        /// <summary>Acomoda a todos y deja la pelota lista para el próximo intento.</summary>
        private void StartPracticeAttempt()
        {
            if (PracticeDone)
            {
                _phaseTimer = Config.Practice.MissPause; // el ejercicio terminó: queda la última imagen
                return;
            }

            TeamState user = Teams[PracticeUserTeam], rival = Teams[PracticeRivalTeam];
            PracticeConfig c = Config.Practice;
            _practiceTimer = 0f;
            _practiceContact = PracticeFeedback.None;
            _practiceCurved = false;
            _wallRunner = _wallPartner = null;
            _wallReachedPartner = _wallReturning = false;
            _celebrator = _dejected = null;
            ResetCelebration();
            for (int i = rival.FirstOutfield; i < rival.Players.Length; i++)
            {
                rival.Players[i].SentOff = Drill != PracticeDrill.FreeKicks && !PracticeDefending; // solo hay rivales de campo en la barrera y cuando atacan
            }

            if (PracticeDefending)
            {
                PlaceDefence(user, rival, c);
            }
            else if (PracticeOpen || Drill == PracticeDrill.WallPass)
            {
                PlaceFreePractice(user, c);
                if (Drill == PracticeDrill.WallPass && rival.FirstOutfield < rival.Players.Length)
                {
                    MatchPlayer defender = rival.Players[rival.FirstOutfield];
                    defender.SentOff = false;
                    StandAt(defender, Owner.Pos + new Vec2(8f * user.AttackDirection, 0f), user.AttackDirection > 0f ? MathF.PI : 0f);
                    defender.RecoverTimer = 0.65f; // una ventana para jugar el primer pase antes de que cierre la devolución
                }
            }
            else if (Drill == PracticeDrill.SavePenalties)
            {
                PlaceRivalPenalty(user, rival);
            }
            else
            {
                PlaceTaker(user, c);
            }

            KeeperOnTheLine(rival);
        }

        private void KeeperOnTheLine(TeamState team)
        {
            if (team.HasKeeper)
            {
                float end = team.DefendedEnd;
                StandAt(team.Players[0], new Vec2(end * (Pitch.HalfLength - Config.Tuning.ShootoutKeeperInset), 0f), end > 0f ? MathF.PI : 0f);
            }
        }

        /// <summary>Un penal del rival: en la cancha quedan el que patea (se turnan) y tu arquero.</summary>
        private void PlaceRivalPenalty(TeamState user, TeamState rival)
        {
            int kickers = rival.Players.Length - rival.FirstOutfield;
            _practiceTaker = rival.Players[rival.FirstOutfield + PracticeAttempts % kickers];
            for (int i = 0; i < user.Players.Length; i++)
            {
                user.Players[i].SentOff = i > 0;
            }

            _practiceTaker.SentOff = false;
            user.Controlled = user.Players[0];
            KeeperOnTheLine(user);
            TakeSetPiece(rival, RestartKind.Penalty, Pitch.PenaltySpot(rival.AttackDirection));
        }

        /// <summary>Deja la pelota quieta y al que patea en su lugar.</summary>
        private void TakeSetPiece(TeamState team, RestartKind kind, Vec2 spot)
        {
            Vec2 toGoal = (Pitch.GoalCenter(team.AttackDirection) - spot).Normalized;
            _practicePlacing = true;
            StartSetPiece(new Restart(kind, team.Index, spot));
            _practicePlacing = false;
            _phaseTimer = MathF.Min(_phaseTimer, Config.Practice.RestartDelay);
            StandAt(_practiceTaker, RunsUp || kind == RestartKind.Penalty ? TakerSpot() : spot - toGoal * Config.Tuning.TakerOffset, toGoal.Angle);
            for (int i = 0; i < _wallSize; i++)
            {
                if (TryWallSpot(_wall[i], _restart, out Vec2 at))
                {
                    StandAt(_wall[i], at, toGoal.Angle + MathF.PI);
                }
            }
        }

        /// <summary>Deja en la cancha solo al que le toca y lo pone frente a la pelota parada o, en el mano a mano, con la pelota en los pies.</summary>
        private void PlaceTaker(TeamState user, PracticeConfig c)
        {
            int count = user.Players.Length, chosen = _practiceOptions.Taker;
            _practiceTaker = user.Players[chosen >= 0 && chosen < count ? chosen : count - 1 - PracticeAttempts % count];
            for (int i = 0; i < count; i++)
            {
                user.Players[i].SentOff = user.Players[i] != _practiceTaker; // los que esperan no están en la cancha
            }

            user.Controlled = _practiceTaker;
            if (Drill == PracticeDrill.OneOnOne || Drill == PracticeDrill.CurveShot)
            {
                float side = Drill == PracticeDrill.CurveShot ? (PracticeAttempts % 2 == 0 ? 4.4f : -4.4f)
                    : (_rng.NextFloat() * 2f - 1f) * c.OneOnOneSide;
                Vec2 start = Pitch.GoalCenter(user.AttackDirection) + new Vec2(-user.AttackDirection * c.OneOnOneDistance, side);
                StandAt(_practiceTaker, start, (Pitch.GoalCenter(user.AttackDirection) - start).Angle);
                GivePracticeBall(_practiceTaker);
                return;
            }

            bool penalty = Drill == PracticeDrill.Penalties;
            TakeSetPiece(user, penalty ? RestartKind.Penalty : RestartKind.FreeKick, penalty ? Pitch.PenaltySpot(user.AttackDirection) : FreeKickSpot(user, c));
        }

        private Vec2 FreeKickSpot(TeamState user, PracticeConfig c)
        {
            float middle = (c.FreeKickMinDistance + c.FreeKickMaxDistance) * 0.5f;
            float min = _practiceOptions.Range == PracticeRange.Far ? middle : c.FreeKickMinDistance;
            float max = _practiceOptions.Range == PracticeRange.Near ? middle : c.FreeKickMaxDistance;
            float distance = MathUtil.Lerp(min, max, _rng.NextFloat());

            // El abanico se reparte en tres franjas iguales: izquierda, centro y derecha de quien ataca.
            float third = 1f / 3f, u = _rng.NextFloat();
            float spread = _practiceOptions.Side == PracticeSide.Any ? u * 2f - 1f
                : _practiceOptions.Side == PracticeSide.Center ? (u * 2f - 1f) * third
                : (third + u * (1f - third)) * (_practiceOptions.Side == PracticeSide.Left ? 1f : -1f);
            float angle = spread * user.AttackDirection * c.FreeKickMaxAngleDeg * MathUtil.Deg2Rad;
            return Pitch.GoalCenter(user.AttackDirection) + new Vec2(-user.AttackDirection * MathF.Cos(angle), MathF.Sin(angle)) * distance;
        }

        /// <summary>Dos rivales arrancan con la pelota de frente a tu arco; tú y un compañero defienden.</summary>
        private void PlaceDefence(TeamState user, TeamState rival, PracticeConfig c)
        {
            float dir = user.AttackDirection; // el arco propio está hacia −dir
            float goalX = -dir * Pitch.HalfLength;
            int last = user.Players.Length - 1;
            for (int i = 0; i <= last; i++)
            {
                user.Players[i].SentOff = i < last + 1 - c.DefenceMates - 1;
                float lane = i == last ? 0f : (i % 2 == 0 ? 1f : -1f) * c.DefenceWide * 0.5f;
                float depth = i == last ? c.DefenceOwnDistance : c.DefenceOwnDistance * 0.5f;
                StandAt(user.Players[i], new Vec2(goalX + dir * depth, lane), dir > 0f ? 0f : MathF.PI);
            }

            float side = _rng.NextFloat() < 0.5f ? 1f : -1f;
            for (int i = rival.FirstOutfield; i < rival.Players.Length; i++)
            {
                float lane = side * (i == rival.FirstOutfield ? 0.5f : -0.5f) * c.DefenceWide;
                StandAt(rival.Players[i], new Vec2(goalX + dir * c.DefenceRivalDistance, lane), dir > 0f ? MathF.PI : 0f);
            }

            user.Controlled = user.Players[last];
            GivePracticeBall(rival.Players[rival.FirstOutfield]);
        }

        private void PlaceFreePractice(TeamState user, PracticeConfig c)
        {
            float dir = user.AttackDirection, heading = dir > 0f ? 0f : MathF.PI;
            int last = user.Players.Length - 1;
            for (int i = 0; i <= last; i++)
            {
                // El que tiene la pelota, en el medio; los demás, uno a cada lado y un poco más adelante.
                float side = i == last ? 0f : i % 2 == 0 ? 1f : -1f;
                user.Players[i].SentOff = false;
                StandAt(user.Players[i], new Vec2(dir * (MathF.Abs(side) * c.FreeMateAhead - c.FreeStartBack), side * c.FreeMateWide), heading);
            }

            MatchPlayer starter = user.Players[last];
            user.Controlled = starter;
            GivePracticeBall(starter);
        }

        /// <summary>Le da la pelota a un jugador y sigue el juego, sin nada pendiente del intento anterior.</summary>
        private void GivePracticeBall(MatchPlayer starter)
        {
            Ball.PlaceAt(starter.Pos);
            Ball.Vel = Vec3.Zero;
            _prevBallPos = Ball.Pos;
            Owner = LastToucher = starter;
            ClearOneTwo();
            _oneTwoReturned = false;
            _passActive = _shotLive = _offsideActive = false;
            ForgetSave();
            _taker = null;
            _planTimer = 0f;
            Phase = MatchPhase.Playing;
        }

        /// <summary>Deja a un jugador parado en un lugar, sin ninguna acción a medias.</summary>
        private static void StandAt(MatchPlayer p, Vec2 at, float heading)
        {
            p.Pos = at;
            p.Target = at;
            p.Halt();
            p.Heading = heading;
            p.Action = PlayerAction.Idle;
            p.ActionTimer = 0f;
            p.KickTimer = 0f;
            p.Diving = false;
            p.WantsTackle = false;
            p.DiveHeight = p.DiveAir = p.HandsTimer = p.RecoverTimer = 0f;
        }

        /// <summary>El intento terminó sin gol: pausa corta y se vuelve a empezar.</summary>
        private void MissPracticeAttempt() => EndPracticeAttempt(false);

        /// <summary>Termina el intento en curso y deja la pausa corta antes del siguiente.</summary>
        /// <param name="success">Salió bien (en defensa: se cortó el ataque).</param>
        private void EndPracticeAttempt(bool success)
        {
            CountPracticeAttempt(success);
            Owner = null;
            _passActive = _shotLive = _offsideActive = false;
            _celebrator = _dejected = null;
            ResetCelebration();
            Phase = MatchPhase.GoalPause;
            _phaseTimer = Config.Practice.MissPause;
        }

        private void CountPracticeAttempt(bool success)
        {
            LastPracticeFeedback = Drill == PracticeDrill.WallPass
                ? success ? PracticeFeedback.WallComplete : _practiceContact == PracticeFeedback.WallCut ? PracticeFeedback.WallCut
                    : _wallReachedPartner ? PracticeFeedback.WallReturn : PracticeFeedback.WallStart
                : _practiceContact;
            if (success)
            {
                PracticeGoals++;
            }

            if (!PracticeOpen)
            {
                PracticeAttempts++;
            }

            PracticeDone |= Challenge != null && PracticeAttempts >= Challenge.Attempts;
        }

        /// <summary>Un gol de la práctica ya se festeja: se anota y la pausa es más corta que la de un partido.</summary>
        private void CountPracticeGoal()
        {
            CountPracticeAttempt(Drill == PracticeDrill.CurveShot ? _practiceCurved : Drill != PracticeDrill.WallPass);
            _phaseTimer = Config.Practice.GoalPause;
        }

        /// <summary>Paró el juego (salió la pelota): en defensa cuenta como despeje; en los demás ejercicios, como intento fallado.</summary>
        private void StopPracticeAttempt(Restart restart) =>
            EndPracticeAttempt(Drill == PracticeDrill.SavePenalties || (PracticeDefending && restart.Kind != RestartKind.Penalty && restart.Kind != RestartKind.FreeKick));

        /// <summary>Vigila el intento en curso: termina cuando alguien se queda con la pelota, se frena o pasa demasiado tiempo.</summary>
        private void TickPractice(float dt)
        {
            if (!_practiceOn)
            {
                return;
            }

            for (int i = 0; i < Players.Length; i++)
            {
                Players[i].Stamina = 1f; // en la práctica nadie se cansa
            }

            if (Phase != MatchPhase.Playing || (Drill == PracticeDrill.Tutorial && TickLesson(dt)))
            {
                return;
            }

            PracticeConfig c = Config.Practice;
            if (PracticeOpen)
            {
                PracticeAttempts = Teams[PracticeUserTeam].Stats.Shots;
                _practiceTimer = Owner != null && Owner.Team == PracticeRivalTeam ? _practiceTimer + dt : 0f;
                if (_practiceTimer >= c.KeeperHoldSeconds)
                {
                    StartPracticeAttempt(); // el arquero la atrapó: la devuelve
                }

                return;
            }

            if (PracticeDefending)
            {
                TickDefence(dt, c);
                return;
            }

            _practiceTimer += dt;
            if (Drill == PracticeDrill.WallPass)
            {
                if (Owner == _wallPartner && Owner != null) _wallReachedPartner = true;
                bool cut = LastToucher != null && LastToucher.Team != PracticeUserTeam;
                if (cut)
                {
                    if (_wallRunner != null) _practiceContact = PracticeFeedback.WallCut;
                    EndPracticeAttempt(false);
                }
                else if (_wallReturning && Owner == _wallRunner)
                    EndPracticeAttempt(true);
                else if (_practiceTimer >= 12f || _shotLive)
                    EndPracticeAttempt(false);
                return;
            }

            bool duel = Drill == PracticeDrill.OneOnOne || Drill == PracticeDrill.CurveShot;
            float limit = duel ? c.OneOnOneSeconds : c.AttemptSeconds;
            if (LastToucher != null && LastToucher.Team != PracticeKickingTeam)
            {
                _practiceTimer = MathF.Max(_practiceTimer, limit - c.SavedSeconds);
            }

            bool taken = Owner != null && (!duel || Owner.Team == PracticeRivalTeam);
            if (taken || _practiceTimer >= limit)
            {
                EndPracticeAttempt(Drill == PracticeDrill.SavePenalties); // sin gol: fallaste el tuyo o le atajaste el suyo
            }
        }

        private void TrackPracticeShot(MatchPlayer p, float power, Vec2 direction, float height, bool usesBar)
        {
            if (!_practiceOn || p.Team != PracticeUserTeam || Drill != PracticeDrill.Penalties
                && Drill != PracticeDrill.FreeKicks && Drill != PracticeDrill.CurveShot)
                return;

            _practiceCurved = _kickCurve != 0;
            if (usesBar && _bar.Visible)
            {
                if (!_bar.Struck) { _practiceContact = PracticeFeedback.Unstruck; return; }
                if (_bar.Miss < 0f) { _practiceContact = PracticeFeedback.Early; return; }
                if (_bar.Miss > 0f) { _practiceContact = PracticeFeedback.Late; return; }
            }
            if (Drill == PracticeDrill.CurveShot && !_practiceCurved)
                _practiceContact = PracticeFeedback.Straight;
            else if (power > 0.8f && height >= Config.Pitch.GoalHeight)
                _practiceContact = PracticeFeedback.Power;
            else if (!usesBar && MathF.Abs(MathUtil.AngleDiff(direction.Angle, p.Heading)) > 1.15f)
                _practiceContact = PracticeFeedback.Profile;
            else if (_practiceCurved)
                _practiceContact = WithTheInside(p, _kickCurve) ? PracticeFeedback.Inside : PracticeFeedback.Outside;
            else if (usesBar && _bar.Visible)
                _practiceContact = PracticeFeedback.Timed;
        }

        private void TrackPracticeWall(MatchPlayer p, MatchPlayer target)
        {
            if (!_practiceOn || Drill != PracticeDrill.WallPass || p != _wallPartner)
                return;

            _wallReachedPartner = true;
            _wallReturning = target == _wallRunner;
        }

        private float _defenceHold;

        /// <summary>Defensa: sale bien al recuperar la pelota o al aguantar el tiempo. El gol del rival termina el intento por su cuenta.</summary>
        private void TickDefence(float dt, PracticeConfig c)
        {
            _practiceTimer += dt;
            _defenceHold = Owner != null && Owner.Team == PracticeUserTeam ? _defenceHold + dt : 0f;
            if (_defenceHold >= c.DefenceHoldSeconds || _practiceTimer >= c.DefenceSeconds)
            {
                _defenceHold = 0f;
                EndPracticeAttempt(true);
            }
        }

        /// <summary>Tutorial: mira si salió la lección en curso y pasa a la siguiente cuando salió las veces pedidas.</summary>
        /// <returns>Verdadero si cambió la lección y el intento volvió a empezar.</returns>
        private bool TickLesson(float dt)
        {
            PracticeConfig c = Config.Practice;
            TeamState user = Teams[PracticeUserTeam];
            bool passed = user.Stats.PassesCompleted > _lessonPasses, onTarget = user.Stats.ShotsOnTarget > _lessonShots;
            _lessonPasses = user.Stats.PassesCompleted;
            _lessonShots = user.Stats.ShotsOnTarget;
            _lessonCooldown -= dt;
            if (!LessonDone(user, passed, onTarget, dt) || _lessonCooldown > 0f)
            {
                return false;
            }

            _lessonHold = 0f;
            _lessonCooldown = c.LessonCooldown;
            if (++LessonProgress < c.LessonRepeats)
            {
                return false;
            }

            LessonProgress = 0;
            if ((int)Lesson + 1 >= LessonCount)
            {
                PracticeDone = true;
                ResetCelebration();
                Phase = MatchPhase.GoalPause;
                _phaseTimer = c.MissPause;
                return true;
            }

            bool defending = PracticeDefending;
            Lesson++;
            if (PracticeDefending != defending)
            {
                StartPracticeAttempt(); // de atacar a defender: se acomodan de nuevo
                return true;
            }

            return false;
        }

        private bool LessonDone(TeamState user, bool passed, bool onTarget, float dt)
        {
            MatchPlayer p = user.Controlled;
            if (p == null)
            {
                return false;
            }

            switch (Lesson)
            {
                case PracticeLesson.Pass: return passed;
                case PracticeLesson.Shoot: return onTarget;
                case PracticeLesson.OneTwo: return _oneTwoReturned; // tocar, esperar al que pica y devolvérsela
                case PracticeLesson.Skill: return p.Action == PlayerAction.Feint || p.Action == PlayerAction.StepOver || p.Action == PlayerAction.Roulette;
                case PracticeLesson.Slide: return p.SlideTimer > 0f;
                case PracticeLesson.Charge: return p.Action == PlayerAction.Charge;
                case PracticeLesson.Recover: return Owner != null && Owner.Team == PracticeUserTeam;
                case PracticeLesson.Shield: return HeldLesson(Owner == p && p.Shielding, dt);
                case PracticeLesson.Contain: return HeldLesson(user.Input.Contain && Owner != null && Owner.Team == PracticeRivalTeam, dt);
                case PracticeLesson.Call: return CalledMate(user);
                default: return false;
            }
        }

        private bool HeldLesson(bool holding, float dt)
        {
            _lessonHold = holding ? _lessonHold + dt : 0f;
            return _lessonHold >= Config.Practice.LessonHoldSeconds;
        }

        private bool CalledMate(TeamState user)
        {
            for (int i = 0; i < user.Players.Length; i++)
            {
                if (user.Players[i].RunOrderTimer > 0f && user.Players[i] != _oneTwoRunner)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
