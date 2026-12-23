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
        Penalties
    }

    // Modo Entrenamiento en la cancha cerrada: el reloj no corre, no hay faltas, cambios ni lesiones, y cada intento vuelve a empezar solo.
    public sealed partial class MatchEngine
    {
        private const int PracticeUserTeam = 0, PracticeRivalTeam = 1;
        private bool _practiceOn, _practicePlacing;
        private float _practiceTimer;
        private MatchPlayer _practiceTaker;

        /// <summary>El motor está en modo Entrenamiento.</summary>
        public bool PracticeActive => _practiceOn;

        /// <summary>Ejercicio en curso.</summary>
        public PracticeDrill Drill { get; private set; }

        /// <summary>Intentos terminados (en la práctica libre, remates).</summary>
        public int PracticeAttempts { get; private set; }

        /// <summary>Goles convertidos en la práctica.</summary>
        public int PracticeGoals { get; private set; }

        /// <summary>
        /// Empieza un ejercicio. El equipo 0 patea y el 1 ataja: necesita arquero (<see cref="Formations.IndoorKeeper"/>). Los jugadores que el ejercicio no usa salen de la cancha.
        /// </summary>
        /// <param name="drill">Ejercicio.</param>
        public void BeginPractice(PracticeDrill drill)
        {
            if (!Teams[PracticeRivalTeam].HasKeeper)
            {
                throw new InvalidOperationException("El rival de la práctica necesita arquero.");
            }

            _practiceOn = true;
            Drill = drill;
            PracticeAttempts = PracticeGoals = 0;
            TeamState rival = Teams[PracticeRivalTeam];
            for (int i = rival.FirstOutfield; i < rival.Players.Length; i++)
            {
                rival.Players[i].SentOff = drill != PracticeDrill.FreeKicks; // solo los tiros libres usan barrera
            }

            StartPracticeAttempt();
        }

        /// <summary>Acomoda a todos y deja la pelota lista para el próximo intento.</summary>
        private void StartPracticeAttempt()
        {
            TeamState user = Teams[PracticeUserTeam];
            PracticeConfig c = Config.Practice;
            _practiceTimer = 0f;
            _celebrator = _dejected = null;
            if (Drill == PracticeDrill.Free)
            {
                PlaceFreePractice(user, c);
            }
            else
            {
                // Los jugadores se turnan para patear; los que esperan no están en la cancha.
                _practiceTaker = user.Players[user.Players.Length - 1 - PracticeAttempts % user.Players.Length];
                for (int i = 0; i < user.Players.Length; i++)
                {
                    user.Players[i].SentOff = user.Players[i] != _practiceTaker;
                }

                user.Controlled = _practiceTaker;
                Vec2 spot = Drill == PracticeDrill.Penalties ? Pitch.PenaltySpot(user.AttackDirection) : RandomFreeKickSpot(user, c);
                Vec2 toGoal = (Pitch.GoalCenter(user.AttackDirection) - spot).Normalized;
                StandAt(_practiceTaker, spot - toGoal * Config.Tuning.TakerOffset, toGoal.Angle);
                _practicePlacing = true;
                StartSetPiece(new Restart(Drill == PracticeDrill.Penalties ? RestartKind.Penalty : RestartKind.FreeKick, PracticeUserTeam, spot));
                _practicePlacing = false;
                for (int i = 0; i < _wallSize; i++)
                {
                    if (TryWallSpot(_wall[i], _restart, out Vec2 at))
                    {
                        StandAt(_wall[i], at, toGoal.Angle + MathF.PI);
                    }
                }
            }

            MatchPlayer keeper = Teams[PracticeRivalTeam].Players[0];
            float end = Teams[PracticeRivalTeam].DefendedEnd;
            StandAt(keeper, new Vec2(end * (Pitch.HalfLength - Config.Tuning.ShootoutKeeperInset), 0f), end > 0f ? MathF.PI : 0f);
        }

        private Vec2 RandomFreeKickSpot(TeamState user, PracticeConfig c)
        {
            float distance = MathUtil.Lerp(c.FreeKickMinDistance, c.FreeKickMaxDistance, _rng.NextFloat());
            float angle = (_rng.NextFloat() * 2f - 1f) * c.FreeKickMaxAngleDeg * MathUtil.Deg2Rad;
            return Pitch.GoalCenter(user.AttackDirection) + new Vec2(-user.AttackDirection * MathF.Cos(angle), MathF.Sin(angle)) * distance;
        }

        private void PlaceFreePractice(TeamState user, PracticeConfig c)
        {
            float dir = user.AttackDirection, heading = dir > 0f ? 0f : MathF.PI;
            int last = user.Players.Length - 1;
            for (int i = 0; i <= last; i++)
            {
                // El que tiene la pelota, en el medio; los demás, uno a cada lado y un poco más adelante.
                float side = i == last ? 0f : i % 2 == 0 ? 1f : -1f;
                StandAt(user.Players[i], new Vec2(dir * (MathF.Abs(side) * c.FreeMateAhead - c.FreeStartBack), side * c.FreeMateWide), heading);
            }

            MatchPlayer starter = user.Players[last];
            user.Controlled = starter;
            Ball.PlaceAt(starter.Pos);
            Ball.Vel = Vec3.Zero;
            _prevBallPos = Ball.Pos;
            Owner = LastToucher = starter;
            _passActive = _shotLive = _saveRolled = _offsideActive = false;
            _beatenKeeper = null;
            _taker = null;
            _planTimer = 0f;
            Phase = MatchPhase.Playing;
        }

        /// <summary>Deja a un jugador parado en un lugar, sin ninguna acción a medias.</summary>
        private static void StandAt(MatchPlayer p, Vec2 at, float heading)
        {
            p.Pos = at;
            p.Target = at;
            p.Speed = 0f;
            p.SpeedFactor = 0f;
            p.Heading = heading;
            p.Action = PlayerAction.Idle;
            p.ActionTimer = 0f;
            p.KickTimer = 0f;
            p.Diving = false;
            p.WantsTackle = false;
            p.DiveHeight = 0f;
        }

        /// <summary>El intento terminó sin gol: pausa corta y se vuelve a empezar.</summary>
        private void MissPracticeAttempt()
        {
            if (Drill != PracticeDrill.Free)
            {
                PracticeAttempts++;
            }

            Owner = null;
            _passActive = _shotLive = _offsideActive = false;
            _celebrator = _dejected = null;
            Phase = MatchPhase.GoalPause;
            _phaseTimer = Config.Practice.MissPause;
        }

        /// <summary>Un gol de la práctica ya se festeja: se anota y la pausa es más corta que la de un partido.</summary>
        private void CountPracticeGoal()
        {
            PracticeGoals++;
            if (Drill != PracticeDrill.Free)
            {
                PracticeAttempts++;
            }

            _phaseTimer = Config.Practice.GoalPause;
        }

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

            if (Phase != MatchPhase.Playing)
            {
                return;
            }

            PracticeConfig c = Config.Practice;
            if (Drill == PracticeDrill.Free)
            {
                PracticeAttempts = Teams[PracticeUserTeam].Stats.Shots;
                _practiceTimer = Owner != null && Owner.Team == PracticeRivalTeam ? _practiceTimer + dt : 0f;
                if (_practiceTimer >= c.KeeperHoldSeconds)
                {
                    StartPracticeAttempt(); // el arquero la atrapó: la devuelve
                }

                return;
            }

            _practiceTimer += dt;
            bool saved = LastToucher != null && LastToucher.Team == PracticeRivalTeam;
            if (saved)
            {
                _practiceTimer = MathF.Max(_practiceTimer, c.AttemptSeconds - c.SavedSeconds);
            }

            if (Owner != null || _practiceTimer >= c.AttemptSeconds)
            {
                MissPracticeAttempt();
            }
        }
    }
}
