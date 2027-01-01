using Football.Core.Common;
using Football.Core.Domain;
namespace Football.Core.MatchCore
{
    /// <summary>
    /// Copia del estado visible del partido con buffers reutilizables. La capa de presentación guarda dos
    /// instantáneas consecutivas e interpola entre ellas al dibujar.
    /// </summary>
    public sealed class MatchSnapshot
    {
        /// <summary>Máximo de jugadores (11 contra 11); los buffers tienen este tamaño.</summary>
        public const int PlayerCount = 22;

        /// <summary>Jugadores que hay en este partido (22, o 6 en la cancha cerrada).</summary>
        public int Count;

        /// <summary>Posición X de cada jugador.</summary>
        public readonly float[] PlayerX = new float[PlayerCount];
        /// <summary>Posición Y de cada jugador.</summary>
        public readonly float[] PlayerY = new float[PlayerCount];
        /// <summary>Orientación (radianes) de cada jugador.</summary>
        public readonly float[] PlayerHeading = new float[PlayerCount];
        /// <summary>Hacia dónde va cada jugador (radianes): el que se acomoda va de costado o hacia atrás.</summary>
        public readonly float[] PlayerCourse = new float[PlayerCount];
        /// <summary>Rapidez (m/s) de cada jugador.</summary>
        public readonly float[] PlayerSpeed = new float[PlayerCount];
        /// <summary>Acción visible de cada jugador.</summary>
        public readonly PlayerAction[] PlayerAction = new PlayerAction[PlayerCount];
        /// <summary>Expulsados.</summary>
        public readonly bool[] SentOff = new bool[PlayerCount];
        /// <summary>Jugador con una lesión leve: sigue jugando más lento y sin su nivel (se ve cojear).</summary>
        public readonly bool[] Injured = new bool[PlayerCount];
        /// <summary>Altura de la estirada del arquero que se lanza, o de la pelota que va a cabecear un jugador (m).</summary>
        public readonly float[] DiveHeight = new float[PlayerCount];
        /// <summary>Hacia dónde se estira cada arquero a lo ancho de la cancha (+1 o −1).</summary>
        public readonly float[] DiveSide = new float[PlayerCount];
        /// <summary>Segundos hasta que la pelota pasa por las manos del arquero que se lanzó (negativo: ya pasó).</summary>
        public readonly float[] DiveIn = new float[PlayerCount];
        /// <summary>El arquero se acomoda de costado mientras viaja un remate: mira la pelota, no hacia donde se mueve.</summary>
        public readonly bool[] Shuffling = new bool[PlayerCount];
        /// <summary>El arquero espera arrodillado una pelota baja al cuerpo (o ya la tiene y sigue abajo).</summary>
        public readonly bool[] Kneeling = new bool[PlayerCount];
        /// <summary>Arquero que va a tocar el remate en vuelo, o -1.</summary>
        public int SaverIndex;
        /// <summary>Tipo de saque en curso (si la fase es de saque).</summary>
        public RestartKind Restart;
        /// <summary>El saque es por un fuera de juego (un tiro libre que se saca enseguida, sin escena).</summary>
        public bool Offside;
        /// <summary>Quién saca, o -1.</summary>
        public int TakerIndex;

        /// <summary>Quién lleva la delantera del partido: de −1 (empuja el equipo 1) a +1 (empuja el equipo 0). Solo informativo.</summary>
        public float MomentumBalance;

        /// <summary>Posición X del balón.</summary>
        public float BallX;
        /// <summary>Posición Y del balón.</summary>
        public float BallY;
        /// <summary>Altura del balón.</summary>
        public float BallZ;
        /// <summary>Giro lateral del balón en radianes por segundo.</summary>
        public Vec3 BallAngularVelocity;
        /// <summary>Componente vertical del giro, en rad/s.</summary>
        public float BallSpin => BallAngularVelocity.Z;
        /// <summary>El balón lleva giro modelado en el aire, incluido un seco sin giro.</summary>
        public bool BallHasFlightSpin;
        /// <summary>El balón está dentro de la red de un arco (<see cref="MatchEngine.BallInNet"/>).</summary>
        public bool BallInNet;
        /// <summary>Índice del jugador con el balón, o -1.</summary>
        public int OwnerIndex;
        /// <summary>Jugador controlado por la persona en el equipo local, o -1.</summary>
        public int ControlledHome;
        /// <summary>Jugador controlado por la persona en el equipo visitante, o -1.</summary>
        public int ControlledAway;
        /// <summary>Goles del local.</summary>
        public int HomeGoals;
        /// <summary>Goles del visitante.</summary>
        public int AwayGoals;
        /// <summary>Minuto de partido.</summary>
        public float Minute;
        /// <summary>Parte (1 o 2).</summary>
        public int Half;
        /// <summary>Fase del partido.</summary>
        public MatchPhase Phase;
        /// <summary>Número de paso de simulación.</summary>
        public long Tick;
        /// <summary>Cortes de escena hasta este paso (<see cref="MatchEngine.CutCount"/>): si cambia entre dos instantáneas no se interpola entre ellas.</summary>
        public int CutCount;
        /// <summary>Córner o tiro libre al área con todos ya en su lugar (<see cref="MatchEngine.BoxRestart"/>).</summary>
        public bool BoxRestart;
        /// <summary>Penal con una persona de un lado (<see cref="MatchEngine.PenaltyScene"/>): la cámara va detrás del que patea.</summary>
        public bool PenaltyScene;
        /// <summary>Tiro libre de la persona cerca del área (<see cref="MatchEngine.FreeKickScene"/>): misma cámara que el penal, sobre la línea al arco.</summary>
        public bool FreeKickScene;
        /// <summary>Último golpeo, incluido el tiempo hasta que sale la pelota si el jugador está armando el tiro.</summary>
        public readonly KickPresentation[] KickMotion = new KickPresentation[PlayerCount];
        /// <summary>Tanda de penales todavía sin ganador.</summary>
        public bool InShootout;
        /// <summary>Hacia dónde ataca (signo de X) el equipo que tiene la pelota, el último que la tocó o el que va a sacar.</summary>
        public float PlayDirection;
        /// <summary>Hay un centro en el aire y se sabe dónde va a caer (<see cref="HeaderX"/>, <see cref="HeaderY"/>).</summary>
        public bool HeaderComing;
        /// <summary>Ventana de timing del cabezazo para el equipo de la persona.</summary>
        public bool HeaderReady;
        /// <summary>Altura del salto de cada jugador de la barrera (m).</summary>
        public readonly float[] WallJump = new float[PlayerCount];
        /// <summary>Caída del centro a la altura de la cabeza, a lo largo del campo (m).</summary>
        public float HeaderX;
        /// <summary>Caída del centro a la altura de la cabeza, a lo ancho del campo (m).</summary>
        public float HeaderY;

        /// <summary>Copia el estado actual del motor sin generar basura.</summary>
        /// <param name="engine">Motor de origen.</param>
        public void CopyFrom(MatchEngine engine)
        {
            Count = engine.Players.Length;
            for (int i = 0; i < Count; i++)
            {
                MatchPlayer p = engine.Players[i];
                PlayerX[i] = p.Pos.X;
                PlayerY[i] = p.Pos.Y;
                PlayerHeading[i] = p.IsKeeper && !float.IsNaN(p.Facing) ? p.Facing : p.Heading;
                PlayerCourse[i] = p.Sideways ? p.Course : p.Heading;
                PlayerSpeed[i] = p.Speed;
                PlayerAction[i] = p.Action;
                SentOff[i] = p.SentOff;
                Injured[i] = p.Injured;
                DiveHeight[i] = p.DiveHeight;
                DiveSide[i] = p.DiveSide;
                DiveIn[i] = p.DiveIn;
                Shuffling[i] = p.Shuffling;
                Kneeling[i] = engine.Kneeling(p);
                KickMotion[i] = p.KickMotion;
                WallJump[i] = engine.WallLift(p, -1f);
            }

            SaverIndex = engine.Saver != null ? engine.Saver.Index : -1;
            Restart = engine.CurrentRestart.Kind;
            Offside = engine.CurrentRestart.Offside;
            TakerIndex = engine.Taker != null ? engine.Taker.Index : -1;

            BallX = engine.Ball.Pos.X;
            BallY = engine.Ball.Pos.Y;
            BallZ = engine.Ball.Pos.Z;
            BallAngularVelocity = engine.Ball.AngularVelocity;
            BallHasFlightSpin = engine.Ball.AngularVelocity.Length > 0.01f || engine.Ball.Flutter > 0f;
            BallInNet = engine.BallInNet;
            OwnerIndex = engine.Owner != null ? engine.Owner.Index : -1;
            ControlledHome = engine.Teams[0].Controlled != null ? engine.Teams[0].Controlled.Index : -1;
            ControlledAway = engine.Teams[1].Controlled != null ? engine.Teams[1].Controlled.Index : -1;
            MomentumBalance = engine.Momentum.Balance;
            HomeGoals = engine.Teams[0].Stats.Goals;
            AwayGoals = engine.Teams[1].Stats.Goals;
            Minute = engine.Minute;
            Half = engine.Half;
            Phase = engine.Phase;
            Tick = engine.TickCount;
            CutCount = engine.CutCount;
            BoxRestart = engine.BoxRestart;
            PenaltyScene = engine.PenaltyScene;
            FreeKickScene = engine.FreeKickScene;
            InShootout = engine.ShootoutActive && !engine.ShootoutDecided;
            int attacking = engine.Phase == MatchPhase.SetPiece ? engine.CurrentRestart.Team : engine.Owner != null ? engine.Owner.Team : engine.LastToucher != null ? engine.LastToucher.Team : 0;
            PlayDirection = engine.Teams[attacking].AttackDirection;
            HeaderComing = engine.TryGetHeaderSpot(out Vec2 drop);
            HeaderReady = HeaderComing && engine.HeaderReady(0);
            HeaderX = drop.X;
            HeaderY = drop.Y;
        }
    }
}
