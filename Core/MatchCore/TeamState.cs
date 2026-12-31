using System.Collections.Generic;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    /// <summary>Estado de un equipo durante el partido.</summary>
    public sealed class TeamState
    {
        /// <summary>Índice del equipo (0 local, 1 visitante).</summary>
        public readonly int Index;
        /// <summary>Nombre.</summary>
        public readonly string Name;
        /// <summary>Formación (se puede cambiar durante el partido con <see cref="MatchEngine.SetFormation"/>).</summary>
        public Formation Formation;
        /// <summary>Suplentes disponibles al empezar (vista inmutable; los ya usados se marcan en <see cref="BenchUsed"/>).</summary>
        public readonly PlayerMatchView[] Bench;
        /// <summary>Suplente ya ingresado o pedido: no puede volver a usarse.</summary>
        public readonly bool[] BenchUsed;
        /// <summary>Jugadores que salieron sustituidos (no pueden volver a entrar).</summary>
        public readonly System.Collections.Generic.List<string> SubstitutedOut = new System.Collections.Generic.List<string>();
        /// <summary>Cambios ya hechos.</summary>
        public int SubstitutionsUsed;
        /// <summary>Ventanas de cambios ya usadas (fuera del entretiempo).</summary>
        public int WindowsUsed;
        /// <summary>Estilo de juego efectivo (el base con los ajustes tácticos aplicados).</summary>
        public readonly TeamStyle Style;
        /// <summary>Estilo con el que el equipo empezó el partido.</summary>
        public readonly TeamStyle BaseStyle;
        /// <summary>Mentalidad actual.</summary>
        public Mentality Mentality;
        /// <summary>Presión actual.</summary>
        public PressLevel Pressing;
        /// <summary>Si la IA de este equipo adapta la táctica al marcador (no se aplica al equipo humano).</summary>
        public bool AdaptiveTactics = true;
        /// <summary>
        /// Nivel con el que juega la IA de este equipo. En el de una persona, sus compañeros juegan siempre igual (<see cref="MatchConfig.MatesLevel"/>)
        /// y del nivel elegido salen solo sus ayudas: así subir la dificultad mejora al rival y no a los dos.
        /// </summary>
        public DifficultyProfile Difficulty => IsHuman ? _withHuman : _level;
        private readonly DifficultyProfile _level, _withHuman;
        /// <summary>Jugadores, en el orden de los puestos de la formación.</summary>
        public readonly MatchPlayer[] Players;
        /// <summary>Estadísticas.</summary>
        public readonly TeamStats Stats = new TeamStats();

        /// <summary>Dirección de ataque: +1 hacia +X, -1 hacia -X. Se invierte en el descanso.</summary>
        public float AttackDirection;
        /// <summary>Mapa de calor del equipo (ver <see cref="TeamReport.Heat"/>).</summary>
        public readonly int[] Heat = new int[TeamReport.HeatColumns * TeamReport.HeatRows];
        /// <summary>Por dónde ataca (ver <see cref="TeamReport.AttackZones"/>).</summary>
        public readonly int[] AttackZones = new int[3];
        /// <summary>Segundos recientes de ataque por la izquierda, el centro y la derecha; lo viejo se va olvidando.</summary>
        public readonly float[] RecentAttack = new float[3];
        /// <summary>Banda reforzada al defender: −1 la izquierda del rival, +1 la derecha del rival, 0 ninguna.</summary>
        public int WingGuard;
        /// <summary>Trabaja la pelota parada (ver <see cref="MatchTeamSetup.SetPieceSpecialist"/>).</summary>
        public readonly bool SetPieceSpecialist;
        /// <summary>Táctica rápida elegida por la persona (posición en <see cref="MovesConfig.TacticPresetMentality"/>), o −1 si no eligió ninguna.</summary>
        public int TacticPreset = -1;

        /// <summary>El equipo está controlado por una persona.</summary>
        public bool IsHuman;
        /// <summary>Jugador que controla la persona.</summary>
        public MatchPlayer Controlled;
        /// <summary>Última entrada recibida de la persona.</summary>
        public MatchInput Input;
        /// <summary>Tiempo que se guarda un botón de golpeo aún no usado (s).</summary>
        public float KickBufferTimer;
        /// <summary>El botón apretado ya se usó (cabezazo o volea con el dedo puesto): al soltarlo no patea otra vez.</summary>
        public bool HoldSpent;
        /// <summary>Tiempo que se guardan la entrada y la barrida aún no usadas (s).</summary>
        public float DefendBufferTimer;
        /// <summary>Compañero que presiona al poseedor por la segunda marca de la persona (null si no la pide).</summary>
        public MatchPlayer SecondPresser;
        /// <summary>Rol elegido para cada puesto de la formación (sigue al puesto, no al jugador: el que entra lo hereda).</summary>
        public readonly PlayerDuty[] Duties;
        /// <summary>Formación sin balón (null = la misma que con balón).</summary>
        public Formation DefensiveFormation;
        /// <summary>Jugada de córner a favor.</summary>
        public CornerRoutine Corners;
        /// <summary>Jugada de tiro libre a favor.</summary>
        public FreeKickRoutine FreeKicks;
        /// <summary>Pateadores elegidos por <see cref="TakerDuty"/> (ids en orden; null = el mejor). Se cambian con <see cref="MatchEngine.SetTakers"/>.</summary>
        public readonly int[][] Takers = new int[MatchEngine.TakerDuties][];
        /// <summary>El equipo juega con arquero (en el 3 contra 3 de potrero no hay).</summary>
        public bool HasKeeper => Players.Length > 0 && Formation.Slots[0].Role == Position.Goalkeeper;

        /// <summary>Primer puesto de campo: 1 si el puesto 0 es el arquero, 0 si no hay arquero.</summary>
        public int FirstOutfield => HasKeeper ? 1 : 0;

        /// <summary>Segundos que le quedan al contraataque tras recuperar el balón.</summary>
        public float CounterTimer;
        /// <summary>Segundos que quedan de contrapresión: el equipo acaba de perder el balón y lo presiona de inmediato, con más jugadores y desde más lejos.</summary>
        public float CounterPressTimer;

        /// <summary>Empuje de la hinchada propia (0 = visitante o sin público, 1 = estadio lleno).</summary>
        public readonly float HomeSupport;
        /// <summary>Cuánto más se cansa el equipo (<see cref="MatchTeamSetup.StaminaDrain"/>).</summary>
        public readonly float StaminaDrain;
        /// <summary>Rivalidad con el rival de este partido.</summary>
        public RivalryLevel Rivalry;
        /// <summary>Marcaje en las pelotas paradas en contra.</summary>
        public SetPieceMarking Marking;
        /// <summary>Grito táctico en curso.</summary>
        public TouchlineShout Shout;
        /// <summary>Tiempo que le queda al grito (s).</summary>
        public float ShoutTimer;
        /// <summary>Efecto de la charla del entretiempo (−1 mal, 0 nada, +1 muy bien).</summary>
        public float TalkBoost;
        /// <summary>Ya se dio la charla de este entretiempo.</summary>
        public bool TalkGiven;
        /// <summary>Jugadores que salieron por un cambio (sus estadísticas siguen contando en el informe).</summary>
        public readonly List<MatchPlayer> Departed = new List<MatchPlayer>(8);
        /// <summary>Último compañero que dio un pase completado (para las asistencias); null tras perder el balón.</summary>
        public MatchPlayer LastPasser;
        /// <summary>Receptor de ese pase.</summary>
        public MatchPlayer LastReceiver;
        /// <summary>Tiempo hasta el próximo cambio automático de jugador (s).</summary>
        public float SwitchTimer;
        /// <summary>Asistencia de pase elegida por la persona (0..1), o negativa para usar la de la dificultad.</summary>
        public float HumanPassAssist = -1f;
        /// <summary>La persona controla al arquero hasta que lo suelte (o el arquero juegue el balón).</summary>
        public bool KeeperLock;

        /// <summary>Jugador que persigue un balón suelto.</summary>
        public MatchPlayer Chaser;
        /// <summary>Jugador que presiona al poseedor rival.</summary>
        public MatchPlayer Presser;
        /// <summary>Segundo jugador que presiona.</summary>
        public MatchPlayer Presser2;
        /// <summary>Jugador que cubre la espalda del que presiona.</summary>
        public MatchPlayer Cover;
        /// <summary>Jugadores que ofrecen apoyo al poseedor.</summary>
        public readonly MatchPlayer[] Support = new MatchPlayer[8];
        /// <summary>Cuántos de <see cref="Support"/> están en uso.</summary>
        public int SupportCount;
        /// <summary>Punto de intercepción del perseguidor.</summary>
        public Vec2 InterceptPoint;
        /// <summary>Coordenada X de la línea de fuera de juego que enfrenta este equipo al atacar.</summary>
        public float OffsideLine;
        /// <summary>Profundidad (sobre el eje de ataque, en metros) de la línea defensiva coordinada; solo vale con <see cref="DefLineActive"/>.</summary>
        public float DefLineDepth;
        /// <summary>El equipo defiende con una línea coordinada en este instante.</summary>
        public bool DefLineActive;

        /// <summary>Particularidades del dibujo con pelota.</summary>
        public FormationProfile AttackShape = new FormationProfile();
        /// <summary>Particularidades del dibujo sin pelota.</summary>
        public FormationProfile DefendShape = new FormationProfile();
        /// <summary>Segundos que faltan para que otro compañero pueda picar a la espalda de la defensa.</summary>
        public float BreakTimer;
        /// <summary>El jugador que está picando automáticamente a la espalda de la defensa.</summary>
        public MatchPlayer BreakRunner;
        /// <summary>Compañero que ofrece el pase corto mientras dura la ruptura.</summary>
        public MatchPlayer BreakSupport;
        /// <summary>Punto de apoyo corto del compañero asignado a la ruptura.</summary>
        public Vec2 BreakSupportTarget;

        /// <summary>Extremo (+1/-1) cuya portería defiende el equipo.</summary>
        public float DefendedEnd => -AttackDirection;

        /// <summary>Crea el equipo y sus jugadores (uno por puesto de la formación), que se añaden al arreglo global.</summary>
        public TeamState(int index, float attackDirection, MatchTeamSetup setup, DifficultyProfile difficulty, DifficultyProfile mates,
            PlayerConfig playerConfig, MatchPlayer[] allPlayers)
        {
            Index = index;
            AttackDirection = attackDirection;
            Name = setup.Name;
            Formation = setup.Formation;
            BaseStyle = setup.Style.Clone();
            Style = setup.Style.Clone();
            _level = difficulty;
            _withHuman = mates.WithHelpOf(difficulty);
            Players = new MatchPlayer[setup.Players.Length];
            Bench = setup.Bench ?? new PlayerMatchView[0];
            BenchUsed = new bool[Bench.Length];
            Duties = new PlayerDuty[setup.Players.Length];
            DefensiveFormation = setup.DefensiveFormation != null && setup.DefensiveFormation.Slots.Length == setup.Players.Length
                ? setup.DefensiveFormation
                : null;
            Corners = setup.Corners;
            FreeKicks = setup.FreeKicks;
            for (int i = 0; setup.Takers != null && i < Takers.Length && i < setup.Takers.Length; i++)
            {
                Takers[i] = setup.Takers[i];
            }

            Rivalry = setup.Rivalry;
            HomeSupport = MathUtil.Clamp01(setup.HomeSupport);
            StaminaDrain = setup.StaminaDrain;
            Marking = setup.Marking;
            SetPieceSpecialist = setup.SetPieceSpecialist;
            if (setup.Duties != null)
            {
                System.Array.Copy(setup.Duties, Duties, System.Math.Min(setup.Duties.Length, Duties.Length));
            }
            for (int slot = 0; slot < Players.Length; slot++)
            {
                var player = new MatchPlayer(index * Players.Length + slot, index, slot, setup.Players[slot], playerConfig);
                Players[slot] = player;
                allPlayers[player.Index] = player;
            }
        }
    }
}
