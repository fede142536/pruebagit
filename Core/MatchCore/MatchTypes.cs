using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    /// <summary>Fase en la que se encuentra el partido.</summary>
    public enum MatchPhase
    {
        /// <summary>Juego en marcha.</summary>
        Playing,
        /// <summary>Balón parado esperando a que se ejecute un saque.</summary>
        SetPiece,
        /// <summary>Pausa tras un gol.</summary>
        GoalPause,
        /// <summary>Partido terminado.</summary>
        Finished,
        /// <summary>El VAR está revisando una jugada (<see cref="MatchEngine.Review"/>).</summary>
        Review
    }

    /// <summary>Tipo de saque tras una interrupción.</summary>
    public enum RestartKind
    {
        /// <summary>Saque inicial.</summary>
        KickOff,
        /// <summary>Saque de banda.</summary>
        ThrowIn,
        /// <summary>Saque de puerta.</summary>
        GoalKick,
        /// <summary>Saque de esquina.</summary>
        Corner,
        /// <summary>Tiro libre.</summary>
        FreeKick,
        /// <summary>Penalti.</summary>
        Penalty
    }

    /// <summary>Saque pendiente: quién lo ejecuta y desde dónde.</summary>
    public struct Restart
    {
        /// <summary>Tipo de saque.</summary>
        public RestartKind Kind;
        /// <summary>Equipo que saca.</summary>
        public int Team;
        /// <summary>Posición del balón.</summary>
        public Vec2 Position;
        /// <summary>Tiro libre indirecto (fuera de juego o pelota a tierra tras una lesión): no se puede patear directo al arco.</summary>
        public bool Indirect;
        /// <summary>Tiro libre por un fuera de juego: se anuncia como offside y se saca enseguida, sin barrera ni escena de tiro libre.</summary>
        public bool Offside;

        /// <summary>Crea un saque.</summary>
        public Restart(RestartKind kind, int team, Vec2 position, bool indirect = false, bool offside = false)
        {
            Offside = offside;
            Kind = kind;
            Team = team;
            Position = position;
            Indirect = indirect;
        }
    }

    /// <summary>Tipo de evento del partido.</summary>
    public enum MatchEventType
    {
        /// <summary>Saque inicial.</summary>
        KickOff,
        /// <summary>Gol.</summary>
        Goal,
        /// <summary>Tiro a portería (incluye los desviados).</summary>
        Shot,
        /// <summary>Parada del portero.</summary>
        Save,
        /// <summary>Balón al poste o al larguero.</summary>
        Woodwork,
        /// <summary>Falta.</summary>
        Foul,
        /// <summary>Tarjeta amarilla.</summary>
        YellowCard,
        /// <summary>Tarjeta roja.</summary>
        RedCard,
        /// <summary>Fuera de juego.</summary>
        Offside,
        /// <summary>Saque de banda.</summary>
        ThrowIn,
        /// <summary>Saque de puerta.</summary>
        GoalKick,
        /// <summary>Saque de esquina.</summary>
        Corner,
        /// <summary>Penalti concedido.</summary>
        Penalty,
        /// <summary>Tiro libre concedido.</summary>
        FreeKick,
        /// <summary>Fin de la primera parte.</summary>
        HalfTime,
        /// <summary>Fin del partido.</summary>
        FullTime,
        /// <summary>Un equipo cambió su mentalidad o su presión.</summary>
        TacticsChanged,
        /// <summary>Cambio de jugador (PlayerIndex = puesto del que entra; el nombre del que sale queda en el equipo).</summary>
        Substitution,
        /// <summary>Un jugador se lesionó (lesión leve: puede seguir, más lento, hasta que lo cambien).</summary>
        Injury,
        /// <summary>Empate al final de los 90 minutos en una eliminatoria: empieza la prórroga.</summary>
        ExtraTimeStart,
        /// <summary>Fin del primer tiempo de la prórroga.</summary>
        ExtraTimeHalf,
        /// <summary>Empieza la tanda de penales.</summary>
        ShootoutStart,
        /// <summary>Penal convertido en la tanda (no cuenta como gol del partido).</summary>
        ShootoutGoal,
        /// <summary>Penal atajado o errado en la tanda.</summary>
        ShootoutMiss,
        /// <summary>El árbitro deja seguir por la ley de la ventaja tras una falta (Team = equipo beneficiado).</summary>
        Advantage,
        /// <summary>La IA carga la marca hacia la banda por la que más la atacan (Team = el que defiende; el lado está en <see cref="TeamState.WingGuard"/>).</summary>
        WingReinforced,
        /// <summary>El arquero sube a buscar el empate en la última pelota parada.</summary>
        KeeperUp,
        /// <summary>El VAR revisa una jugada (<see cref="MatchEngine.Review"/>).</summary>
        VarCheck,
        /// <summary>El VAR confirma lo que se cobró.</summary>
        VarConfirmed,
        /// <summary>El VAR cambia la decisión.</summary>
        VarOverturned,
        /// <summary>Un gol que el VAR anuló: el evento del gol cambia de tipo y deja de contar.</summary>
        GoalAnnulled
    }

    /// <summary>Por qué terminó una parte (para el informe y las pruebas).</summary>
    public enum HalfEndReason
    {
        /// <summary>La parte todavía no terminó.</summary>
        None,
        /// <summary>Se cumplió el tiempo y el balón salió del campo (lateral o saque de arco): la jugada había culminado.</summary>
        BallOut,
        /// <summary>Se cumplió el tiempo y la parte terminó después de un gol (la jugada de gol se jugó hasta el final).</summary>
        Goal,
        /// <summary>Un córner o un tiro libre se dejó jugar y ya pasó el margen de tolerancia.</summary>
        SetPieceCap,
        /// <summary>Pasado el margen, el juego estaba lejos de las dos áreas (no había una jugada de gol): se cortó.</summary>
        PlayOver,
        /// <summary>Seguro: el juego seguido pasó el máximo de tolerancia sin parar.</summary>
        Safety
    }

    /// <summary>Evento registrado durante el partido.</summary>
    public struct MatchEvent
    {
        /// <summary>Tipo de evento.</summary>
        public MatchEventType Type;
        /// <summary>Equipo protagonista (0 local, 1 visitante).</summary>
        public int Team;
        /// <summary>Índice global del jugador protagonista (0..21), o -1.</summary>
        public int PlayerIndex;
        /// <summary>Minuto de pantalla de la parte en que ocurrió (0..45 + tiempo agregado; la segunda parte vuelve a empezar en 45).</summary>
        public float Minute;
        /// <summary>Parte en que ocurrió (1 o 2); con <see cref="Minute"/> permite escribir «45+2'».</summary>
        public int Half;
        /// <summary>Posición X del evento.</summary>
        public float X;
        /// <summary>Posición Y del evento.</summary>
        public float Y;
        /// <summary>Atajada difícil (un paradón): estirada larga o remate que pocas veces se ataja.</summary>
        public bool Great;
    }

    /// <summary>Registro de eventos con capacidad reservada (no genera basura en régimen normal).</summary>
    public sealed class MatchEventLog
    {
        private MatchEvent[] _items = new MatchEvent[512];

        /// <summary>Número de eventos registrados.</summary>
        public int Count { get; private set; }

        /// <summary>Evento por posición.</summary>
        /// <param name="index">Índice, de 0 a <see cref="Count"/> - 1.</param>
        public MatchEvent this[int index] => _items[index];

        /// <summary>Cambia el tipo de un evento ya anotado (un gol anulado).</summary>
        /// <param name="index">Índice.</param>
        /// <param name="type">Tipo nuevo.</param>
        public void Retype(int index, MatchEventType type) => _items[index].Type = type;

        /// <summary>Añade un evento.</summary>
        public void Add(MatchEvent e)
        {
            if (Count == _items.Length)
            {
                Array.Resize(ref _items, _items.Length * 2);
            }

            _items[Count++] = e;
        }

        /// <summary>Deja el registro vacío.</summary>
        internal void Clear() => Count = 0;

        /// <summary>Cuenta los eventos de un tipo y equipo.</summary>
        /// <param name="type">Tipo.</param>
        /// <param name="team">Equipo, o -1 para ambos.</param>
        public int CountOf(MatchEventType type, int team = -1)
        {
            int n = 0;
            for (int i = 0; i < Count; i++)
            {
                if (_items[i].Type == type && (team < 0 || _items[i].Team == team))
                {
                    n++;
                }
            }

            return n;
        }
    }

    /// <summary>Acciones del jugador humano en un paso de simulación. Los botones son impulsos de un solo paso.</summary>
    public struct MatchInput
    {
        /// <summary>Dirección deseada en coordenadas del campo (longitud ≤ 1). La capa de presentación la convierte desde la cámara.</summary>
        public Vec2 Move;
        /// <summary>Esprint mantenido.</summary>
        public bool Sprint;
        /// <summary>Pase corto.</summary>
        public bool Pass;
        /// <summary>Pase filtrado al espacio.</summary>
        public bool Through;
        /// <summary>Centro o pase por alto.</summary>
        public bool Cross;
        /// <summary>Disparo.</summary>
        public bool Shoot;
        /// <summary>Potencia del disparo de 0 a 1.</summary>
        public float ShootPower;
        /// <summary>Potencia del pase de 0 a 1 (0 = la calcula la asistencia para que llegue al compañero).</summary>
        public float PassPower;
        /// <summary>Potencia del centro o pase largo de 0 a 1 (en los saques decide la distancia; 0 = la de por defecto).</summary>
        public float CrossPower;
        /// <summary>El botón de tiro sigue apretado (mantenido): si llega un centro o un balón por el aire, remata sin esperar a que se suelte.</summary>
        public bool ShootHeld;
        /// <summary>El botón de pase sigue apretado (mantenido): si llega un centro, lo baja de cabeza a un compañero.</summary>
        public bool PassHeld;
        /// <summary>Entrada o presión al poseedor.</summary>
        public bool Tackle;
        /// <summary>Cambiar de jugador.</summary>
        public bool Switch;
        /// <summary>Barrida (impulso): más alcance que la entrada de pie, más riesgo de falta y el jugador queda en el suelo.</summary>
        public bool Slide;
        /// <summary>Despejar el balón (impulso, con el balón).</summary>
        public bool Clear;
        /// <summary>Presionar (mantenido): el jugador persigue al poseedor y entra de pie, sin barrer, al alcanzarlo.</summary>
        public bool Press;
        /// <summary>Tomar o soltar el control del arquero (impulso).</summary>
        public bool Keeper;
        /// <summary>Segunda marca (mantenido): sin balón, el compañero más cercano al poseedor rival sale a presionarlo.</summary>
        public bool SecondPress;
        /// <summary>Saltar la espera de una pelota parada: el sacador aparece en el balón sin esperar a llegar (impulso).</summary>
        public bool SkipWait;
        /// <summary>Modificador «alto» (mantenido): el pase o el pase filtrado sale por el aire; el tiro sale en globo (sombrerito sobre el arquero).</summary>
        public bool Lob;
        /// <summary>Modificador «fino» (mantenido): el pase sale rasante y fuerte; el tiro sale colocado y con efecto, más preciso y menos potente.</summary>
        public bool Finesse;
        /// <summary>Regate (impulso, con el balón): amague, bicicleta o ruleta según hacia dónde apunte el joystick; gana espacio y complica la entrada del rival.</summary>
        public bool Skill;
        /// <summary>Contener (mantenido, sin balón): el defensor retrocede de cara al poseedor, sin entrar, para cerrarle el camino sin que lo desborde.</summary>
        public bool Contain;
        /// <summary>Proteger el balón (mantenido, con balón): el poseedor lo cubre con el cuerpo; va más lento pero es muy difícil quitárselo.</summary>
        public bool Shield;
        /// <summary>Choque de hombro (impulso, sin balón): disputa el balón con el cuerpo, según la fuerza de cada uno; riesgo de falta.</summary>
        public bool Charge;
        /// <summary>Cambiar de táctica rápida durante el partido (impulso): −1 anterior, +1 siguiente, 0 nada (ver <see cref="MovesConfig.TacticPresetMentality"/>).</summary>
        public int TacticStep;
        /// <summary>Pedir desmarque (impulso, con balón): el compañero más alineado con el joystick sale corriendo a la espalda de la defensa.</summary>
        public bool Call;
        /// <summary>Pared (impulso, con balón): toca al compañero apuntado y pica a buscar la devolución.</summary>
        public bool OneTwo;
        /// <summary>Bajar la pelota al pie (impulso, con el arquero que la tiene en las manos): la sigue jugando con los pies y ya no la puede volver a agarrar.</summary>
        public bool Drop;
        /// <summary>Que salga el arquero (mantenido, sin balón): corre a achicarle al que viene con la pelota, o a buscarla si está suelta.</summary>
        public bool Rush;

        /// <summary>Penal o tiro libre cerca del área: hay una mira sobre el arco (<see cref="AimSide"/> y <see cref="AimHeight"/>); sirve para patear y para elegir a dónde se tira el arquero.</summary>
        public bool HasAim;
        /// <summary>Mira a lo ancho del arco: de −1 a 1, en el sentido de la Y del campo. Pateando, los extremos quedan afuera (<see cref="MatchEngine.TakeAim"/>); atajando, adentro de los palos.</summary>
        public float AimSide;
        /// <summary>Altura de la mira: 0 al ras, 1 debajo del travesaño (pateando, por encima).</summary>
        public float AimHeight;
        /// <summary>Atajar un penal: el arquero se tira a la mira (impulso).</summary>
        public bool Dive;
        /// <summary>Frenar la aguja de la barra de precisión mientras el que patea toma carrera (impulso; ver <see cref="MatchEngine.Precision"/>).</summary>
        public bool Strike;
        /// <summary>Comba del golpe: 1 dobla hacia la izquierda del que patea, −1 hacia su derecha, 0 sale derecho (ver <see cref="CurveConfig"/>).</summary>
        public int Curve;
        /// <summary>Intensidad de la comba (0 = la intensidad habitual de las órdenes anteriores).</summary>
        public float CurveStrength;
        /// <summary>Eje vertical del golpe o tiro seco elegido.</summary>
        public ShotEffect Effect;
    }

    /// <summary>Tipo de efecto adicional que se pide al golpear.</summary>
    public enum ShotEffect : byte
    {
        /// <summary>Efecto habitual; una comba combina los dos ejes.</summary>
        Natural,
        /// <summary>Giro hacia delante para que la pelota baje con más rapidez.</summary>
        Dip,
        /// <summary>Giro hacia atrás para que la pelota se mantenga más tiempo en el aire.</summary>
        Float,
        /// <summary>Tiro seco casi sin giro, con desplazamientos por turbulencia.</summary>
        Knuckle
    }

    /// <summary>Lo que puede hacer la persona para recuperar la pelota en este momento (<see cref="MatchEngine.DefenceOf"/>).</summary>
    public struct DefenceState
    {
        /// <summary>El rival tiene la pelota en juego.</summary>
        public bool Active;
        /// <summary>El jugador de la persona está al alcance y bien puesto: la entrada sale ya.</summary>
        public bool CanTackle;
        /// <summary>Está a distancia de barrer, de frente o de costado.</summary>
        public bool CanSlide;
        /// <summary>Está cerca pero por la espalda: entrar es casi siempre falta.</summary>
        public bool Behind;
        /// <summary>Hay un compañero bastante más cerca de la pelota: conviene CAMBIAR.</summary>
        public bool BetterSwitch;
        /// <summary>Compañero que salió por la segunda marca, o −1.</summary>
        public int SecondIndex;
    }

    /// <summary>Acción visible de un jugador, para elegir animación.</summary>
    public enum PlayerAction : byte
    {
        /// <summary>Quieto.</summary>
        Idle,
        /// <summary>Trotando.</summary>
        Run,
        /// <summary>A máxima velocidad.</summary>
        Sprint,
        /// <summary>Acaba de patear.</summary>
        Kick,
        /// <summary>Entrando al balón.</summary>
        Tackle,
        /// <summary>Portero lanzándose.</summary>
        Dive,
        /// <summary>Trastabilla tras un choque con un rival más fuerte.</summary>
        Stumble,
        /// <summary>Festejando un gol.</summary>
        Celebrate,
        /// <summary>Pase raso (apertura de cadera, golpe con el interior).</summary>
        Pass,
        /// <summary>Tiro (armado amplio y acompañamiento de la pierna).</summary>
        Shoot,
        /// <summary>Barrida: deslizamiento rasante con una pierna extendida.</summary>
        Slide,
        /// <summary>Saque de banda con las dos manos por detrás de la cabeza.</summary>
        ThrowIn,
        /// <summary>Arquero que sale a achicar en el mano a mano.</summary>
        Rush,
        /// <summary>Primer toque: amortigua y controla el balón que le llega al piso o a la altura de la cintura.</summary>
        Control,
        /// <summary>Cabezazo: controla de cabeza un balón que le llega por arriba del pecho.</summary>
        Header,
        /// <summary>Amague: finta de cuerpo hacia un lado para llevarse al defensor.</summary>
        Feint,
        /// <summary>Bicicleta: pasa el pie por encima del balón de un lado a otro.</summary>
        StepOver,
        /// <summary>Ruleta: giro completo sobre el balón para zafar de espaldas al rival.</summary>
        Roulette,
        /// <summary>Choque de hombro.</summary>
        Charge,
        /// <summary>Cubre el balón con el cuerpo.</summary>
        Shield,
        /// <summary>Abatido: se llevó las manos a la cabeza tras un gol en contra.</summary>
        Dejected,
        /// <summary>Protesta: brazos abiertos reclamando al árbitro tras una falta o una tarjeta.</summary>
        Protest,
        /// <summary>Sufre una falta: agachado agarrándose la pierna o el cuerpo.</summary>
        Hurt,
        /// <summary>El árbitro muestra una tarjeta con el brazo en alto.</summary>
        ShowCard,
        /// <summary>Corre festejando un gol (brazos abiertos, un puño en alto…).</summary>
        CelebrateRun,
        /// <summary>Se desliza de rodillas con los brazos abiertos.</summary>
        KneeSlide,
        /// <summary>Frente a la tribuna, con las manos en las orejas.</summary>
        HandToEar,
        /// <summary>Besa el escudo de la camiseta y señala al cielo.</summary>
        BadgeKiss,
        /// <summary>Abrazado con sus compañeros, saltando.</summary>
        Hug,
        /// <summary>Salta con los brazos en alto.</summary>
        ArmsUp,
        /// <summary>Corre con el balón en las manos hacia el medio.</summary>
        CarryBall,
        /// <summary>Arquero que espera parado un remate que le viene al cuerpo.</summary>
        Save,
        /// <summary>Festejo: de espaldas a la gente, salta, gira en el aire y cae plantado con los brazos hacia abajo.</summary>
        Leap,
        /// <summary>Festejo: acuna a un bebé en los brazos.</summary>
        Cradle,
        /// <summary>Festejo: se tira de panza, resbala por el césped y se incorpora de rodillas con los puños apretados.</summary>
        BellySlide,
        /// <summary>Aplaude a la tribuna y le devuelve el saludo.</summary>
        ApplaudStand,
        /// <summary>Aterriza sobre un pie y descarga un puñetazo al aire.</summary>
        FistJump
    }

    /// <summary>Tiempo y posición de contacto para presentar un golpeo con el pie hábil.</summary>
    public readonly struct KickPresentation
    {
        /// <summary>Tick en que se toca la pelota.</summary>
        public readonly double ContactTick;
        /// <summary>Posición de la pelota en ese instante.</summary>
        public readonly Vec3 Ball;
        /// <summary>Pie derecho (+1), izquierdo (−1) o sin gesto (0).</summary>
        public readonly int Foot;
        /// <summary>Interior (+1), exterior (−1) o empeine (0).</summary>
        public readonly int Surface;
        /// <summary>Tipo de saque; KickOff representa un golpeo sin preparación de tiro libre o penal.</summary>
        public readonly RestartKind Restart;
        /// <summary>Cuánto abre o cierra el botín al pegar (0..1).</summary>
        public readonly float CurveStrength;
        /// <summary>Tipo de golpeo para el gesto y el acompañamiento.</summary>
        public readonly ShotEffect Effect;

        /// <summary>Crea la señal de contacto para el renderizado.</summary>
        public KickPresentation(double contactTick, Vec3 ball, int foot, int surface, RestartKind restart,
            float curveStrength = 1f, ShotEffect effect = ShotEffect.Natural)
        {
            ContactTick = contactTick;
            Ball = ball;
            Foot = foot;
            Surface = surface;
            Restart = restart;
            CurveStrength = curveStrength;
            Effect = effect;
        }
    }

}
