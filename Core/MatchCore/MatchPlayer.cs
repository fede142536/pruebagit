using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    /// <summary>Estado de un jugador durante el partido.</summary>
    public sealed class MatchPlayer
    {
        /// <summary>Índice global (0..21): equipo × 11 + puesto.</summary>
        public readonly int Index;
        /// <summary>Equipo (0 local, 1 visitante).</summary>
        public readonly int Team;
        /// <summary>Puesto en la formación (0 = portero).</summary>
        public readonly int Slot;
        /// <summary>Posición que ocupa ahora (cambia al cambiar de formación o intercambiar puestos).</summary>
        public Position Role;
        /// <summary>Puesto táctico actual: índice en los puestos de la formación (0 = arquero). Empieza igual a <see cref="Slot"/>.</summary>
        public int Spot;
        /// <summary>Atributos efectivos.</summary>
        public readonly AttributeSet Attr;
        /// <summary>Especialidad estable de este jugador durante el partido.</summary>
        public readonly PlayingStyle Style;
        /// <summary>Nombre para mostrar.</summary>
        public readonly string Name;
        /// <summary>Dorsal.</summary>
        public readonly int Number;
        /// <summary>Identificador del jugador en el modelo de datos (el de <see cref="PlayerMatchView.Id"/>).</summary>
        public readonly int PlayerId;
        /// <summary>Estadísticas del partido.</summary>
        public readonly PlayerMatchStats Stats = new PlayerMatchStats();
        /// <summary>Minuto en que entró (0 si fue titular).</summary>
        public float MinuteOn;
        /// <summary>Minuto en que salió (cambio o expulsión), o negativo si terminó el partido en el campo.</summary>
        public float MinuteOff = -1f;

        /// <summary>Posición en el campo.</summary>
        public Vec2 Pos;
        /// <summary>Orientación en radianes.</summary>
        public float Heading;
        /// <summary>Con qué rapidez está girando (rad/s, con signo): el cuerpo tiene peso y no pasa de girar a un lado a girar al otro de golpe.</summary>
        public float TurnVelocity;
        /// <summary>Qué tan rápido toma y corrige el giro (1 = lo normal).</summary>
        public float Agility = 1f;
        /// <summary>Segundos que sigue con lo que estaba haciendo (apoyar, picar, marcar, cubrir) aunque la pelota esté en viaje.</summary>
        public float TaskTimer;
        /// <summary>Llegó a su lugar y se quedó: no vuelve a arrancar por unos centímetros.</summary>
        public bool Settled;

        /// <summary>Lo deja quieto, sin nada del movimiento que traía.</summary>
        internal void Halt()
        {
            Speed = SpeedFactor = TurnVelocity = TaskTimer = Wound = 0f;
            Facing = float.NaN;
            Settled = Stepping = Sideways = false;
            TurnSide = 0;
        }

        /// <summary>Rapidez actual (m/s).</summary>
        public float Speed;
        /// <summary>Resistencia restante de 0 a 1.</summary>
        public float Stamina = 1f;

        /// <summary>Velocidad punta con resistencia plena (m/s).</summary>
        public readonly float TopSpeed;
        /// <summary>Aceleración (m/s²).</summary>
        public readonly float Acceleration;
        /// <summary>Multiplicador de la capacidad de giro.</summary>
        public readonly float TurnScale;
        /// <summary>Multiplicador del gasto de resistencia.</summary>
        public readonly float StaminaDrainScale;

        /// <summary>Punto al que el jugador quiere ir.</summary>
        public Vec2 Target;
        /// <summary>Fracción de la velocidad punta deseada: 0 quieto, <c>JogFraction</c> trote, 1 esprint.</summary>
        public float SpeedFactor;
        /// <summary>El jugador quiere disputar el balón al poseedor.</summary>
        public bool WantsTackle;
        /// <summary>El portero se lanza (velocidad lateral alta).</summary>
        public bool Diving;
        /// <summary>Altura a la que va la estirada del arquero o el cabezazo (m), para animarlos.</summary>
        public float DiveHeight;
        /// <summary>Hacia dónde se estira el arquero a lo ancho de la cancha (+1 o −1).</summary>
        public float DiveSide;
        /// <summary>Segundos hasta que la pelota pasa por las manos del arquero que se lanzó (negativo: ya pasó).</summary>
        public float DiveIn;
        /// <summary>Segundos que le quedan de vuelo y caída al arquero que se lanzó (0: no está en el aire).</summary>
        public float DiveAir;
        /// <summary>Velocidad lateral del cuerpo en la estirada (m/s, con signo).</summary>
        public float DiveVelocity;
        /// <summary>La pelota le va al cuerpo: la espera parado, sin tirarse.</summary>
        public bool DiveStanding;
        /// <summary>Contacto previsto o consumado, para sincronizar el botín y el balón en la vista.</summary>
        public KickPresentation KickMotion;
        /// <summary>El arquero se acomoda de costado, mirando la pelota, mientras viaja un remate.</summary>
        public bool Shuffling;
        /// <summary>Hacia dónde va (rad): corriendo, hacia donde mira; con pasos de costado o hacia atrás, no.</summary>
        public float Course;
        /// <summary>Arquero: hacia dónde mira el cuerpo (rad); NaN hasta que se mueve por primera vez.</summary>
        public float Facing = float.NaN;
        /// <summary>En este paso no va exactamente hacia donde mira (ver <see cref="Course"/>).</summary>
        public bool Sideways;
        /// <summary>Se acomoda con pasos cortos, de cara a la pelota.</summary>
        public bool Stepping;
        /// <summary>Lo que viene girando para un mismo lado (rad, con signo): se va olvidando solo.</summary>
        public float Wound;
        /// <summary>Lado por el que eligió dar una media vuelta (+1, −1 o 0 si no está en eso).</summary>
        public int TurnSide;
        /// <summary>Hay un remate en camino o está en plena estirada: no toma otras decisiones.</summary>
        public bool ShotStopping;
        /// <summary>Segundos en que la pelota agarrada todavía va de las manos estiradas al pecho.</summary>
        public float HandsTimer;
        /// <summary>Rival al que marca.</summary>
        public MatchPlayer MarkTarget;
        /// <summary>Su marca es un rival suelto cerca del arco: se le pega en lugar de esperarlo en su puesto.</summary>
        public bool MarksDanger;
        /// <summary>Rival que le asignó el DT como marca personal (null: marca en zona).</summary>
        public MatchPlayer ManMark;
        /// <summary>Posición base que le corresponde según formación, balón y estilo del equipo.</summary>
        public Vec2 Anchor;
        /// <summary>Segundos que el arquero lleva con el balón en las manos (se reinicia al soltarlo).</summary>
        public float HoldTime;

        /// <summary>Tiempo hasta la próxima decisión sin balón (s).</summary>
        public float DecisionTimer;
        /// <summary>Tiempo hasta la próxima decisión con balón (s).</summary>
        public float OwnerTimer;
        /// <summary>Tiempo hasta poder actuar con el balón (s).</summary>
        public float ActionTimer;
        /// <summary>Tiempo durante el que no puede recuperar el balón tras patearlo (s).</summary>
        public float KickTimer;
        /// <summary>Tiempo hasta poder volver a entrar al balón (s).</summary>
        public float TackleTimer;
        /// <summary>Tiempo que queda de la ventana de entrada pedida por el humano (s).</summary>
        public float TackleWindow;
        /// <summary>Tiempo que se muestra la acción actual (s).</summary>
        public float ActionDisplayTimer;
        /// <summary>Participa del festejo de un gol: no mira el balón ni esquiva a los compañeros.</summary>
        public bool Celebrating;
        /// <summary>Tiempo que queda de barrida (s); mientras dura, el jugador se desliza sin poder girar.</summary>
        public float SlideTimer;
        /// <summary>Tiempo que tarda en levantarse tras una barrida (s).</summary>
        public float RecoverTimer;
        /// <summary>La barrida en curso ya tocó (o falló) al rival.</summary>
        public bool SlideResolved;
        /// <summary>Tiempo que queda trastabillando tras un choque (s): corre más lento.</summary>
        public float StumbleTimer;
        /// <summary>Diagnóstico: grados girados en el lugar (con el jugador casi parado) a lo largo del partido.</summary>
        public float IdleTurnDegrees;
        /// <summary>Tiempo que queda del efecto de su último recorte con el balón (s).</summary>
        public float CutTimer;
        /// <summary>Orientación medida al inicio del intervalo de muestreo de recortes.</summary>
        public float HeadingSample;
        /// <summary>Tiempo hasta la próxima medición del giro (s).</summary>
        public float CutSampleTimer;

        /// <summary>Tiempo que queda quieto reaccionando a una falta o a una tarjeta (protestando o sufriendo) en una pelota parada (s).</summary>
        public float ReactTimer;
        /// <summary>Tiempo que queda de ventaja del regate (s).</summary>
        public float SkillTimer;
        /// <summary>Desplazamiento del regate que todavía le falta recorrer (m); se aplica de a poco, no de golpe.</summary>
        public Vec2 SkillGlide;
        /// <summary>Tiempo que le queda para recorrer <see cref="SkillGlide"/> (s).</summary>
        public float SkillGlideTimer;
        /// <summary>Tiempo que sigue mal parado tras un regate rival (s): corre más lento.</summary>
        public float WrongFootTimer;
        /// <summary>Tiempo hasta poder hacer otro regate (s).</summary>
        public float SkillCooldown;
        /// <summary>Tiempo hasta poder hacer otro choque de hombro (s).</summary>
        public float ChargeCooldown;
        /// <summary>El jugador contiene (retrocede de cara al poseedor).</summary>
        public bool Containing;
        /// <summary>El poseedor protege el balón con el cuerpo.</summary>
        public bool Shielding;
        /// <summary>Tiempo que queda de una carrera pedida por la persona (s).</summary>
        public float RunOrderTimer;
        /// <summary>El arquero recibió un pase atrás: mientras tenga ese balón lo juega con los pies, sin tomarlo con las manos.</summary>
        public bool FeetOnly;
        /// <summary>Destino de la carrera pedida.</summary>
        public Vec2 RunOrderTarget;
        /// <summary>Valor fijo de 0 a 1 sacado del identificador del jugador: por debajo de <see cref="MovesConfig.LeftFootedShare"/> es zurdo.</summary>
        public readonly float FootHash;
        /// <summary>Puede definir con ambos perfiles sin error de pierna débil.</summary>
        public readonly bool BothFeet;

        /// <summary>Estado físico con el que salió a la cancha (0–1).</summary>
        public readonly float StartFitness;

        /// <summary>Se lesionó en este partido (sigue en el campo, más lento, hasta que lo cambien).</summary>
        public bool Injured;

        /// <summary>Cansancio: 0 descansado, 1 sin resistencia.</summary>
        public float Fatigue => 1f - Stamina;

        /// <summary>Tarjetas amarillas recibidas.</summary>
        public int Yellows;
        /// <summary>Expulsado.</summary>
        public bool SentOff;
        /// <summary>Acción visible, para animar.</summary>
        public PlayerAction Action;

        /// <summary>Crea un jugador con sus valores derivados de los atributos.</summary>
        public MatchPlayer(int index, int team, int slot, PlayerMatchView view, PlayerConfig c)
        {
            Index = index;
            Team = team;
            Slot = slot;
            Spot = slot;
            Role = view.Role;
            Attr = view.Attributes;
            Name = view.Name;
            Style = PlayingStyles.Of(Name, Attr, Role);
            Number = view.Number;
            PlayerId = view.Id;

            TopSpeed = MathUtil.Lerp(c.MinTopSpeed, c.MaxTopSpeed, MathUtil.Skill01(Attr[AttributeId.Pace]));
            Acceleration = MathUtil.Lerp(c.MinAcceleration, c.MaxAcceleration, MathUtil.Skill01(Attr[AttributeId.Acceleration]));
            TurnScale = 0.7f + 0.6f * MathUtil.Skill01(Attr[AttributeId.Agility]);
            StartFitness = MathUtil.Clamp01(view.Fitness);
            Stamina = StartStamina(c);
            string foot = PlayerCards.KnownFoot(view.Name);
            BothFeet = foot == "both";
            FootHash = foot == "left" ? 0f : foot == "right" ? 1f : (unchecked((uint)view.Id * 2654435761u) >> 8) / 16777216f;
            StaminaDrainScale = 1f + c.StaminaAttributeSpread - 2f * c.StaminaAttributeSpread * MathUtil.Skill01(Attr[AttributeId.Stamina]);
        }

        /// <summary>Resistencia con la que entró a la cancha, según su estado físico.</summary>
        /// <param name="c">Configuración.</param>
        public float StartStamina(PlayerConfig c) => StartStamina(c, StartFitness);

        /// <summary>Resistencia con la que entra a la cancha alguien con ese estado físico (para mostrar la de los suplentes).</summary>
        /// <param name="c">Configuración.</param>
        /// <param name="fitness">Estado físico de 0 a 1.</param>
        public static float StartStamina(PlayerConfig c, float fitness) => 1f - c.UnfitStartStamina * (1f - MathUtil.Clamp01(fitness));

        /// <summary>Es el portero.</summary>
        public bool IsKeeper => Role == Position.Goalkeeper;

        /// <summary>Velocidad vectorial.</summary>
        public Vec2 Velocity => Vec2.FromAngle(Course) * Speed;

        /// <summary>Habilidad de un atributo en [0, 1].</summary>
        public float Skill(AttributeId id) => (Craft > 0f && !IsPhysical(id) ? System.MathF.Min(1f, MathUtil.Skill01(Attr[id]) + Craft) : MathUtil.Skill01(Attr[id])) * SkillScale;

        /// <summary>Lo que suma a sus atributos técnicos y mentales por el nivel de dificultad (<see cref="DifficultyProfile.Craft"/>); 0 si no juega contra una persona.</summary>
        internal float Craft;

        /// <summary>Atributo del cuerpo: el nivel de dificultad no lo toca.</summary>
        /// <param name="id">Atributo.</param>
        internal static bool IsPhysical(AttributeId id) => id >= AttributeId.Pace && id <= AttributeId.Jumping;

        /// <summary>Multiplicador de todas las habilidades: baja con una lesión (ver <see cref="PlayerConfig.InjurySkillFactor"/>).</summary>
        public float SkillScale = 1f;
    }
}
