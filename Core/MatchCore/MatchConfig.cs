using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    // Toda la configuración del motor de partido vive aquí como datos. Son clases con campos públicos para que
    // se puedan cargar desde JSON (Data/balance/match.json) con JsonUtility en Unity o System.Text.Json fuera.
    // Las coordenadas: X a lo largo del campo, Y a lo ancho, Z altura; el centro del campo es (0, 0).

    /// <summary>Dimensiones del campo y de las porterías (metros).</summary>
    [Serializable]
    public sealed class PitchConfig
    {
        /// <summary>Largo del campo.</summary>
        public float Length = 105f;
        /// <summary>Ancho del campo.</summary>
        public float Width = 68f;
        /// <summary>Distancia entre postes.</summary>
        public float GoalWidth = 7.32f;
        /// <summary>Altura del larguero.</summary>
        public float GoalHeight = 2.44f;
        /// <summary>De la línea de gol al fondo de la red.</summary>
        public float GoalDepth = 1.6f;
        /// <summary>Profundidad del área grande.</summary>
        public float PenaltyAreaDepth = 16.5f;
        /// <summary>Mitad del ancho del área grande.</summary>
        public float PenaltyAreaHalfWidth = 20.16f;
        /// <summary>Profundidad del área chica.</summary>
        public float GoalAreaDepth = 5.5f;
        /// <summary>Distancia del punto de penalti a la línea de gol.</summary>
        public float PenaltySpotDistance = 11f;
        /// <summary>Radio del círculo central y distancia mínima en saques.</summary>
        public float CenterCircleRadius = 9.15f;
        /// <summary>Radio de los postes y del larguero.</summary>
        public float PostRadius = 0.06f;
        /// <summary>Margen fuera de las líneas donde pueden moverse los jugadores (negativo = no llegan a la línea).</summary>
        public float PlayerMargin = 2.5f;
        /// <summary>Mitad del ancho del área chica.</summary>
        public float GoalAreaHalfWidth = 9.16f;
        /// <summary>Cancha cerrada: paredes en las bandas y en el fondo (fuera de la portería) que devuelven el balón.</summary>
        public bool Walls;
        /// <summary>Fracción de la velocidad perpendicular que conserva el balón al rebotar en una pared.</summary>
        public float WallRestitution = 0.6f;
    }

    /// <summary>Efecto del clima en el juego (se aplica con <see cref="MatchConfig.ApplyWeather"/>).</summary>
    [Serializable]
    public sealed class WeatherConfig
    {
        /// <summary>Con lluvia el césped mojado frena menos: la fricción del balón se multiplica por esto (menor que 1: rueda más lejos).</summary>
        public float RainRollScale = 0.84f;
        /// <summary>Con lluvia los malos controles y toques son más probables (multiplica <see cref="PlayerConfig.MiscontrolChance"/> y <see cref="PlayerConfig.HeavyTouchRate"/>).</summary>
        public float RainMiscontrolScale = 1.4f;
        /// <summary>Con lluvia el error de puntería de pases y remates se multiplica por esto (césped mojado: un poco más difícil).</summary>
        public float RainKickErrorScale = 1.12f;
        /// <summary>Con lluvia el pique patina: conserva más velocidad (acerca <see cref="BallConfig.BounceFriction"/> a 1 en esta fracción).</summary>
        public float RainSkid = 0.5f;
        /// <summary>Con lluvia el balón pica menos (multiplica <see cref="BallConfig.Restitution"/>).</summary>
        public float RainBounceScale = 0.8f;
        /// <summary>Con lluvia al arquero se le escapa más: multiplica la velocidad máxima que puede embolsar (más rebotes).</summary>
        public float RainCatchScale = 0.75f;
        /// <summary>Con lluvia el balón resbala en las manos: lo que resta a la atajada base.</summary>
        public float RainSavePenalty = 0.06f;
        /// <summary>Con lluvia los jugadores resbalan: multiplica el giro, el arranque y la frenada.</summary>
        public float RainGripScale = 0.92f;
        /// <summary>Con lluvia la barrida se desliza más (multiplica la frenada de la barrida).</summary>
        public float RainSlideScale = 0.7f;
        /// <summary>Con lluvia la cancha pesada cansa más.</summary>
        public float RainStaminaScale = 1.12f;
        /// <summary>Con lluvia la IA prueba más de lejos (multiplica <see cref="FinishingConfig.LongShotChance"/>).</summary>
        public float RainLongShotScale = 1.8f;
    }

    /// <summary>Hasta dónde se aleja de su puesto un jugador para buscar un espacio cuando su equipo tiene el balón.</summary>
    [Serializable]
    public sealed class SpaceRunConfig
    {
        /// <summary>Metros que se adelanta a su puesto (0 = no busca espacios).</summary>
        public float Ahead;
        /// <summary>Metros que se abre a cada lado de su puesto.</summary>
        public float Wide;
        /// <summary>Metros que baja a recibir.</summary>
        public float Drop;
        /// <summary>Avance del balón (0 propio, 1 rival) desde el que sale a buscar el espacio.</summary>
        public float FromProgress;

        /// <summary>Crea la zona de búsqueda (la usa la lectura del archivo de balance).</summary>
        public SpaceRunConfig()
        {
        }

        /// <summary>Crea la zona de búsqueda de un puesto.</summary>
        /// <param name="ahead">Metros hacia adelante.</param>
        /// <param name="wide">Metros a cada lado.</param>
        /// <param name="drop">Metros hacia atrás.</param>
        /// <param name="fromProgress">Avance del balón desde el que se mueve.</param>
        public SpaceRunConfig(float ahead, float wide, float drop, float fromProgress)
        {
            Ahead = ahead;
            Wide = wide;
            Drop = drop;
            FromProgress = fromProgress;
        }
    }

    /// <summary>
    /// Movimiento sin balón en cancha de once: con la pelota en poder de su equipo, cada jugador compara unos pocos puntos alrededor de su
    /// puesto y va al que tiene más aire, se le puede pasar y no ocupa ya un compañero. Vale igual para el equipo de la persona y el de la IA.
    /// </summary>
    [Serializable]
    public sealed class OffBallConfig
    {
        /// <summary>Delantero centro: amaga a la espalda de los centrales, se abre o baja a pivotear.</summary>
        public SpaceRunConfig Striker = new SpaceRunConfig(10f, 8f, 6f, 0.30f);
        /// <summary>Extremo.</summary>
        public SpaceRunConfig Winger = new SpaceRunConfig(10f, 7f, 5f, 0.30f);
        /// <summary>Enganche: se mueve entre líneas.</summary>
        public SpaceRunConfig Playmaker = new SpaceRunConfig(8f, 9f, 5f, 0.25f);
        /// <summary>Volantes, por adentro y por afuera.</summary>
        public SpaceRunConfig Midfielder = new SpaceRunConfig(8f, 7f, 4f, 0.30f);
        /// <summary>Volante central de contención: se ofrece, no se va.</summary>
        public SpaceRunConfig Holding = new SpaceRunConfig(3f, 7f, 2f, 0.20f);
        /// <summary>Lateral del lado del balón: pasa por afuera.</summary>
        public SpaceRunConfig Fullback = new SpaceRunConfig(12f, 3f, 0f, 0.45f);
        /// <summary>Metros hacia el costado de la pelota desde los que un lateral se considera del lado del juego.</summary>
        public float FullbackSideMargin = 4f;
        /// <summary>Metros de camino hacia su puesto alrededor de los cuales busca: así elige huecos a los que llega a tiempo, no los que tendría en su lugar.</summary>
        public float Reach = 8f;
        /// <summary>Aire (m) a partir del cual un espacio ya no es mejor por tener más.</summary>
        public float MaxFree = 10f;
        /// <summary>Lo que resta (m de aire) un punto al que no se le puede pasar porque un rival corta el camino.</summary>
        public float LaneCost = 6f;
        /// <summary>Segundos de ventaja del pase sobre el rival que podría cortarlo con los que el camino ya se considera limpio.</summary>
        public float LaneClearSeconds = 0.5f;
        /// <summary>Segundos de ventaja del rival con los que el camino ya se considera cerrado del todo.</summary>
        public float LaneShutSeconds = 0.5f;
        /// <summary>Puntos que compara a cada lado de su puesto.</summary>
        public int SideSteps = 2;
        /// <summary>Metros alrededor de un compañero en los que el espacio ya está ocupado.</summary>
        public float MateSpace = 9f;
        /// <summary>Cuánto resta cada metro de menos respecto de <see cref="MateSpace"/> (m de aire).</summary>
        public float MateCost = 0.5f;
        /// <summary>Cuánto suma cada metro hacia el arco rival (m de aire).</summary>
        public float ForwardValue = 0.22f;
        /// <summary>Cuánto resta cada metro de carrera desde donde está (m de aire): no cambia de idea en cada decisión.</summary>
        public float RunCost = 0.08f;
        /// <summary>Con qué parte de la lectura del juego cuenta el peor ubicado (1 = todos leen igual el espacio).</summary>
        public float MinReading = 0.55f;
        /// <summary>Metros del punto elegido desde los que corre a fondo en vez de trotar.</summary>
        public float SprintDistance = 6f;
        /// <summary>Ruptura: segundos mínimos entre un pique a la espalda de la defensa y el siguiente del mismo equipo.</summary>
        public float BreakEvery = 4f;
        /// <summary>Ruptura: avance del balón (0 propio, 1 rival) desde el que se pica.</summary>
        public float BreakFromProgress = 0.38f;
        /// <summary>Ruptura: metros libres que necesita el que lleva la pelota para que valga la pena picar (puede levantar la cabeza).</summary>
        public float BreakPasserRoom = 1.8f;
        /// <summary>Ruptura: distancia mínima del que pica al que lleva la pelota (m).</summary>
        public float BreakMinPass = 8f;
        /// <summary>Ruptura: distancia máxima del que pica al que lleva la pelota (m).</summary>
        public float BreakMaxPass = 32f;
        /// <summary>Ruptura: metros por detrás de la línea de fondo rival desde los que se larga (para llegar lanzado).</summary>
        public float BreakMinRun = 2f;
        /// <summary>Ruptura: lo más lejos de la línea desde donde se larga (m).</summary>
        public float BreakMaxRun = 16f;
        /// <summary>Ruptura: metros a espaldas de la defensa donde espera recibir.</summary>
        public float BreakBehind = 4f;
        /// <summary>Ruptura: metros que se desvía a cada lado para pasar entre dos defensores.</summary>
        public float BreakSide = 7f;
        /// <summary>Ruptura: segundos de ventaja sobre el primer rival que hacen falta en ese lugar (negativo: alcanza con llegar casi a la par).</summary>
        public float BreakLead = -1.5f;
        /// <summary>Ruptura: segundos que resta un camino de pase tapado al elegir por dónde picar.</summary>
        public float BreakLaneCost = 0.6f;
        /// <summary>Ruptura: cuánto prefiere el que lleva la pelota al que está picando (se suma a la utilidad del pase).</summary>
        public float BreakPassBonus = 0.02f;
        /// <summary>Ruptura: segundos que dura el pique.</summary>
        public float BreakSeconds = 2.2f;
        /// <summary>
        /// Ruptura: probabilidad de que un jugador de la IA pique antes de tiempo y quede adelantado un momento, multiplicada por lo que le falta de
        /// colocación (uno perfecto nunca se apura). De ahí salen los offsides, no de delanteros parados detrás de la defensa.
        /// </summary>
        public float BreakEarlyChance = 1.5f;
    }

    /// <summary>Jugadas que elige la persona: regates, variantes de pase y tiro, contención, protección del balón, choque de hombro y desmarque.</summary>
    [Serializable]
    public sealed class MovesConfig
    {
        /// <summary>Pase aéreo: ángulo de salida (grados) cuando la persona lo pide.</summary>
        public float LobPassLoftDeg = 34f;
        /// <summary>Pase filtrado: si es verdadero sale siempre por el aire (como el pase por arriba de la defensa); si no, rasante salvo que se pida alto.</summary>
        public bool ThroughAlwaysLobs;
        /// <summary>Pase aéreo: distancia mínima (m); más cerca se hace un pase al pie.</summary>
        public float LobPassMinDistance = 8f;
        /// <summary>Pase rasante («fino»): multiplicador de la fuerza del pase.</summary>
        public float DrivenPassPower = 1.25f;
        /// <summary>Pase rasante: error de puntería respecto al pase normal.</summary>
        public float DrivenPassError = 1.15f;
        /// <summary>Tiro colocado: multiplicador de la velocidad del tiro.</summary>
        public float FinesseShotSpeed = 0.82f;
        /// <summary>Tiro colocado: multiplicador del error de puntería.</summary>
        public float FinesseShotError = 0.55f;
        /// <summary>Tiro colocado: efecto (rad/s) con el que el balón se cierra hacia el arco.</summary>
        public float FinesseSpin = 38f;
        /// <summary>Tiro colocado: distancia (m) a los palos del punto de mira (más adentro que el tiro normal).</summary>
        public float FinesseCornerMargin = 0.5f;
        /// <summary>Tiro colocado: fracción del desvío por efecto que se compensa al apuntar.</summary>
        public float FinesseCompensation = 0.85f;
        /// <summary>Tiro en globo: ángulo de salida (grados).</summary>
        public float ChipLoftDeg = 36f;
        /// <summary>Tiro en globo: cuánto pasa de la línea de gol el punto de caída (m).</summary>
        public float ChipOverGoalLine = 0.4f;
        /// <summary>Tiro en globo: error de puntería respecto al tiro normal.</summary>
        public float ChipError = 0.8f;

        /// <summary>Regate: segundos que dura la ventaja de la jugada.</summary>
        public float SkillSeconds = 0.55f;
        /// <summary>Regate: segundos hasta poder repetirlo.</summary>
        public float SkillCooldown = 0.9f;
        /// <summary>Regate: desplazamiento lateral o hacia adelante que gana el jugador (m).</summary>
        public float SkillShift = 1.1f;
        /// <summary>Regate: probabilidad base de que salga bien.</summary>
        public float SkillBaseSuccess = 0.55f;
        /// <summary>Regate: peso de la habilidad de regate del jugador.</summary>
        public float SkillDribblingWeight = 0.4f;
        /// <summary>Regate: peso de la agilidad del jugador.</summary>
        public float SkillAgilityWeight = 0.15f;
        /// <summary>Regate: pérdida de probabilidad con el rival encima (a 0 m).</summary>
        public float SkillPressurePenalty = 0.25f;
        /// <summary>Regate bien hecho: multiplicador de la probabilidad de entrada de un rival de frente (menor que 1: más difícil quitarle el balón).</summary>
        public float SkillTackleScale = 0.35f;
        /// <summary>Regate fallido: el balón se aleja tanto de los pies (m/s hacia adelante).</summary>
        public float SkillFailTouch = 3.5f;
        /// <summary>Regate: fracción de la velocidad máxima que gana el jugador de golpe (escalada por su aceleración).</summary>
        public float SkillBurst = 0.9f;
        /// <summary>Regate: resistencia que cuesta cada jugada (0 a 1).</summary>
        public float SkillStaminaCost = 0.015f;

        /// <summary>Regate bien hecho: segundos que tarda en recorrer el desplazamiento (antes era un salto instantáneo).</summary>
        public float SkillGlideSeconds = 0.22f;
        /// <summary>Regate bien hecho: distancia (m) hasta la que los rivales de frente quedan mal parados.</summary>
        public float WrongFootRange = 2.8f;
        /// <summary>Regate bien hecho: segundos que el rival engañado pierde velocidad.</summary>
        public float WrongFootSeconds = 0.4f;
        /// <summary>Regate bien hecho: fracción de su velocidad máxima a la que queda el rival engañado.</summary>
        public float WrongFootSpeed = 0.45f;
        /// <summary>Regate bien hecho: coseno mínimo entre el rumbo del regateador y el rival para engañarlo (solo los de frente).</summary>
        public float WrongFootFrontCos = 0.3f;

        /// <summary>Regate de la IA: distancia máxima (m) del rival de frente para intentarlo.</summary>
        public float AiSkillDistance = 4.5f;
        /// <summary>Regate de la IA: coseno mínimo entre su rumbo y el rival (1 = justo enfrente).</summary>
        public float AiSkillFrontCos = 0.6f;
        /// <summary>Regate de la IA: probabilidad base de intentarlo en cada decisión elegible.</summary>
        public float AiSkillBaseRate = 0.04f;
        /// <summary>Regate de la IA: probabilidad extra según su regate.</summary>
        public float AiSkillDribblingRate = 0.4f;

        /// <summary>Falta: segundos que el que la comete protesta y el que la recibe sufre (se quedan en el lugar).</summary>
        public float FoulReactionSeconds = 2.6f;
        /// <summary>Tarjeta: segundos que protesta el amonestado.</summary>
        public float CardProtestSeconds = 3.4f;
        /// <summary>Ley de la ventaja: avance mínimo (0 a 1 hacia el arco rival) del lugar de la falta para dejar seguir.</summary>
        public float AdvantageMinProgress = 0.4f;
        /// <summary>Ley de la ventaja: distancia mínima (m) del rival más cercano al que sufrió la falta para que conserve una ventaja real.</summary>
        public float AdvantageFreeDistance = 3f;
        /// <summary>Ley de la ventaja: segundos que el árbitro espera antes de dar la ventaja por buena.</summary>
        public float AdvantageSeconds = 0.8f;

        /// <summary>Saque con el botón de pase (de arco, tiro libre, córner): distancia máxima (m) del compañero elegido; el pelotazo se hace con el centro.</summary>
        public float RestartShortPassDistance = 28f;
        /// <summary>Saque de arco con PASE: distancia máxima al compañero elegido por la asistencia (m).</summary>
        public float GoalKickPassDistance = 45f;
        /// <summary>Saques con PASE: apertura mínima (grados) del cono en que la asistencia busca compañero.</summary>
        public float RestartPassAngleDeg = 60f;
        /// <summary>Arquero: segundos de anticipación con los que reacciona a un balón que va hacia su arco.</summary>
        public float KeeperStopHorizon = 4f;
        /// <summary>Arquero: margen (m) fuera de los palos con el que considera que un balón va al arco.</summary>
        public float KeeperStopMargin = 1.5f;
        /// <summary>Arquero: radio (m) alrededor de su posición dentro del cual sale a buscar un balón aéreo que cae en su área.</summary>
        public float KeeperClaimRadius = 11f;
        /// <summary>Arquero: a un centro sale solo si lo pueden cabecear a menos de esto (m) del medio de su arco; más lejos espera el cabezazo (D-366).</summary>
        public float KeeperCrossRange = 5.5f;
        /// <summary>Arquero: segundos que le tienen que sobrar para llegar a un centro y saltar.</summary>
        public float KeeperCrossMargin = 0.2f;
        /// <summary>Arquero: altura máxima (m) a la que alcanza a atrapar el balón al llegar (más alto lo deja pasar o lo desvía).</summary>
        public float KeeperClaimHeight = 2.6f;
        /// <summary>Arquero: alcance máximo (m) de su pase largo o saque con la mano a un compañero.</summary>
        public float KeeperDistributionRange = 55f;
        /// <summary>Arquero: distancia mínima (m) al rival más cercano de un compañero para elegirlo como destino del saque.</summary>
        public float KeeperDistributionFreeDistance = 6f;
        /// <summary>Arquero: avance mínimo (0 a 1) del compañero para que valga la pena un saque largo.</summary>
        public float KeeperDistributionMinProgress = 0.35f;

        /// <summary>Tácticas rápidas del partido, de más ofensiva a más defensiva: mentalidad de cada una (valores de <see cref="Mentality"/>).</summary>
        public int[] TacticPresetMentality = { 2, 1, 0, -1, -2 };
        /// <summary>Tácticas rápidas: presión de cada una (valores de <see cref="PressLevel"/>).</summary>
        public int[] TacticPresetPressing = { 1, 1, 0, -1, -1 };
        /// <summary>Tácticas rápidas: posición de la táctica «equilibrada» con la que se empieza.</summary>
        public int TacticPresetStart = 2;

        /// <summary>Contener: distancia (m) a la que se mantiene del poseedor.</summary>
        public float ContainDistance = 2.4f;
        /// <summary>Contener: fracción de la velocidad máxima con que retrocede.</summary>
        public float ContainSpeed = 0.9f;
        /// <summary>Contener: reducción de la ventaja del regate rival (multiplica la probabilidad de que el regate salga bien).</summary>
        public float ContainSkillScale = 0.6f;
        /// <summary>Contener: bonus a la probabilidad de entrada si después se entra.</summary>
        public float ContainTackleBonus = 0.1f;

        /// <summary>Proteger el balón: fracción de la velocidad con que avanza el poseedor.</summary>
        public float ShieldSpeed = 0.68f;
        /// <summary>Proteger el balón: multiplicador de la probabilidad de entrada del rival.</summary>
        public float ShieldTackleScale = 0.5f;

        /// <summary>Choque de hombro: alcance (m).</summary>
        public float ChargeRange = 1.7f;
        /// <summary>Choque de hombro: segundos hasta poder repetirlo.</summary>
        public float ChargeCooldown = 1.4f;
        /// <summary>Choque de hombro: probabilidad base de ganar el choque.</summary>
        public float ChargeBaseWin = 0.5f;
        /// <summary>Choque de hombro: peso de la diferencia de fuerza.</summary>
        public float ChargeStrengthWeight = 0.5f;
        /// <summary>Choque de hombro: probabilidad base de falta.</summary>
        public float ChargeFoulChance = 0.16f;
        /// <summary>Choque de hombro: segundos que trastabilla el que pierde.</summary>
        public float ChargeStumbleSeconds = 0.8f;

        /// <summary>Desmarque pedido: segundos que dura la carrera.</summary>
        public float CallSeconds = 3.2f;
        /// <summary>Desmarque pedido: cuánto corre hacia adelante (m).</summary>
        public float CallAhead = 14f;
        /// <summary>Desmarque pedido: ángulo máximo (grados) entre el joystick y el compañero.</summary>
        public float CallMaxAngleDeg = 70f;

        /// <summary>Pared: distancia máxima (m) al compañero que la devuelve.</summary>
        public float OneTwoMaxDistance = 16f;
        /// <summary>Pared: distancia máxima (m) del pase de devolución.</summary>
        public float OneTwoReturnDistance = 28f;
        /// <summary>Pared: metros que pica hacia adelante el que la pide.</summary>
        public float OneTwoRun = 16f;
        /// <summary>Pared de la IA: segundos que dura la jugada antes de cancelarse.</summary>
        public float OneTwoSeconds = 4.2f;
        /// <summary>Pared de la persona: segundos que el que picó sigue buscando quedar solo mientras ella tiene la pelota.</summary>
        public float HumanOneTwoSeconds = 7f;
        /// <summary>Pared: segundos que pica derecho antes de empezar a buscar el claro.</summary>
        public float OneTwoStraightSeconds = 0.9f;
        /// <summary>Pared: cada cuántos segundos el que picó elige de nuevo adónde seguir.</summary>
        public float OneTwoRethinkSeconds = 0.3f;
        /// <summary>Pared: cuánto más adelante mira para elegir el claro (m).</summary>
        public float OneTwoSearchAhead = 8f;
        /// <summary>Pared: separación a lo ancho entre los lugares que compara (m).</summary>
        public float OneTwoSearchWide = 4.5f;
        /// <summary>Pared: distancia al rival más cercano a partir de la cual un lugar ya no es mejor que otro (m).</summary>
        public float OneTwoSearchFree = 9f;
        /// <summary>Pared: cuánto le cuesta torcer la carrera un paso a lo ancho (en metros de aire).</summary>
        public float OneTwoTurnCost = 0.8f;
        /// <summary>Pared: cuánto resta un lugar al que no le puede llegar el pase (en metros de aire).</summary>
        public float OneTwoLaneCost = 4f;
        /// <summary>Pared: cuánto resta cada metro más allá de la distancia de devolución.</summary>
        public float OneTwoFarCost = 0.5f;
        /// <summary>Pared: metros que el que picó se mantiene lejos del que recibe, para no llevarle su marcador.</summary>
        public float OneTwoPartnerSpace = 8f;
        /// <summary>Pared: cuánto resta cada metro de menos (en metros de aire).</summary>
        public float OneTwoCrowdCost = 0.6f;
        /// <summary>Pared: distancia al rival más cercano (m) con la que el que picó se considera solo.</summary>
        public float OneTwoFreeDistance = 4f;
        /// <summary>Pared de la IA: con un rival a menos de estos metros deja de esperar y la devuelve en cuanto puede.</summary>
        public float OneTwoPressDistance = 2.4f;
        /// <summary>Pared de la IA: con un rival a menos de estos metros le da la espalda para cubrir la pelota.</summary>
        public float OneTwoShieldDistance = 4f;
        /// <summary>Pared de la IA: metros que se aparta del rival mientras espera.</summary>
        public float OneTwoShieldStep = 2f;
        /// <summary>Pared de la IA: a menos de estos metros del arco, el que recibe decide por su cuenta (puede patear).</summary>
        public float OneTwoOwnShotDistance = 20f;
        /// <summary>Pared de la persona: ángulo máximo (grados) entre el joystick y el que picó para que el pase lo busque a él.</summary>
        public float OneTwoAimDeg = 65f;
        /// <summary>Pared de la persona: preferencia por el que picó frente a los demás compañeros apuntados.</summary>
        public float OneTwoAimBonus = 0.6f;
        /// <summary>Pared de la persona sin nadie donde apunta: cuánto prefiere, en metros de aire, al compañero que está hacia ese lado antes que al de atrás.</summary>
        public float OneTwoAimWeight = 4f;
        /// <summary>Pared: segundos que el que pica sigue corriendo a buscar la devolución.</summary>
        public float OneTwoReturnSeconds = 2f;
        /// <summary>Pared de la IA: segundos que el compañero aguanta el balón esperando que el que picó quede solo.</summary>
        public float OneTwoMaxHold = 1.8f;
        /// <summary>Pared de la IA: probabilidad (con Passing = 100) de pedirla en un pase corto con un rival encima.</summary>
        public float AiOneTwoRate = 0.45f;
        /// <summary>Pared de la IA: avance mínimo en la cancha (0 a 1).</summary>
        public float AiOneTwoMinProgress = 0.45f;
        /// <summary>Pared de la IA: distancia (m) al rival más cercano por debajo de la cual la busca.</summary>
        public float AiOneTwoPressure = 6f;
        /// <summary>Córner con llegada desde atrás: segundos que dura la carrera.</summary>
        public float CornerRunSeconds = 2.2f;

        /// <summary>Pie hábil: cuánto peor patea hacia su lado débil un jugador sin técnica (1 = el error se duplica).</summary>
        public float WeakFootError = 0.3f;
        /// <summary>Pie hábil: fracción de jugadores zurdos.</summary>
        public float LeftFootedShare = 0.22f;
    }

    /// <summary>Juego aéreo en el área: disputa de los centros y cabezazos.</summary>
    [Serializable]
    public sealed class AerialConfig
    {
        /// <summary>Altura máxima (m) a la que un jugador de campo cabecea saltando.</summary>
        public float MaxHeight = 2.4f;
        /// <summary>Altura (m) del balón que baja a la que se decide quién gana la disputa y salta a buscarlo.</summary>
        public float JumpHeight = 3f;
        /// <summary>Altura mínima (m): más abajo se controla o se patea.</summary>
        public float MinHeight = 1.2f;
        /// <summary>Altura (m) a la que se calcula el encuentro con el centro.</summary>
        public float ContactHeight = 2f;
        /// <summary>Paso (s) con el que se calcula dónde va a caer el centro.</summary>
        public float FlightStep = 0.05f;
        /// <summary>Distancia (m) a la caída desde la que un jugador va a disputar el centro.</summary>
        public float AttackRadius = 9f;
        /// <summary>Córner: a cuántos metros de su lugar un atacante ya cuenta como listo.</summary>
        public float CornerInPlace = 3f;
        /// <summary>Córner: atacantes listos que se esperan antes de sacar (con el tope de espera de la pelota parada).</summary>
        public int CornerMinAttackers = 5;
        /// <summary>Cuántos de cada equipo van a disputarlo.</summary>
        public int Challengers = 2;
        /// <summary>Metros más allá de la caída que cubre el segundo.</summary>
        public float SecondOffset = 1.5f;
        /// <summary>Distancia (m) al balón desde la que un jugador llega a disputarlo.</summary>
        public float Reach = 1.6f;
        /// <summary>Distancia (m) desde la que el arquero llega a descolgarlo.</summary>
        public float KeeperReach = 1.8f;
        /// <summary>Peso del cabeceo en la disputa.</summary>
        public float HeadingWeight = 0.5f;
        /// <summary>Peso del salto.</summary>
        public float JumpingWeight = 0.3f;
        /// <summary>Peso de la fuerza.</summary>
        public float StrengthWeight = 0.2f;
        /// <summary>Ventaja del que defiende (ve venir el balón de frente).</summary>
        public float DefenderBonus = 0.1f;
        /// <summary>Lo que resta cada metro de distancia al balón.</summary>
        public float DistanceWeight = 0.2f;
        /// <summary>Ventaja del que ataca en los córners y tiros libres si su equipo trabaja la pelota parada.</summary>
        public float SetPieceSpecialistBonus = 0.5f;
        /// <summary>Azar de la disputa (desvío típico).</summary>
        public float Luck = 0.22f;
        /// <summary>Ventaja del equipo de la persona cuando ya pidió el cabezazo (salta a tiempo).</summary>
        public float HumanTimingBonus = 0.06f;
        /// <summary>Distancia (m) al arco hasta la que TIRO cabecea; de más lejos la deja bajar y patea.</summary>
        public float ShotRange = 18f;
        /// <summary>Pase de cabeza: distancia máxima (m).</summary>
        public float PassMaxDistance = 16f;
        /// <summary>Pase de cabeza corto: velocidad (m/s).</summary>
        public float PassSpeedMin = 6.5f;
        /// <summary>Pase de cabeza a la distancia máxima: velocidad (m/s).</summary>
        public float PassSpeedMax = 11.5f;
        /// <summary>Pase de cabeza: altura (m) a la que le llega al compañero.</summary>
        public float PassArrivalHeight = 0.25f;
        /// <summary>Pase de cabeza: error de dirección (grados).</summary>
        public float PassErrorDeg = 9f;
        /// <summary>Centro de la persona: metros libres de rivales que se le cuentan, como mucho, al compañero que lo espera.</summary>
        public float CrossFreeDistance = 4f;
        /// <summary>Centro de la persona: lo que resta cada metro lejos de la altura del punto penal.</summary>
        public float CrossDepthWeight = 0.25f;
        /// <summary>Centro de la persona: peso del juego aéreo del que lo espera.</summary>
        public float CrossHeadingWeight = 3f;
        /// <summary>Centro de la persona: cuántas veces se corrige la puntería para que pase justo por el punto elegido.</summary>
        public int CrossAimSteps = 4;
        /// <summary>Centro de la persona: metros que se le adelanta, como mucho, al que viene corriendo.</summary>
        public float CrossLeadMax = 4f;
        /// <summary>Centro de la persona: a no menos de estos metros de la línea del arco.</summary>
        public float CrossMinDepth = 6.5f;
        /// <summary>Arquero: base de su disputa (usa las manos).</summary>
        public float KeeperBase = 0.35f;
        /// <summary>Arquero: lo que suman sus manos y su colocación.</summary>
        public float KeeperSkill = 0.5f;
        /// <summary>Cabezazo al arco: velocidad con Cabeceo = 1 (m/s).</summary>
        public float ShotSpeedMin = 12f;
        /// <summary>Cabezazo al arco: velocidad con Cabeceo = 100 (m/s).</summary>
        public float ShotSpeedMax = 18f;
        /// <summary>Cabezazo al arco: error de dirección (grados).</summary>
        public float AngleErrorDeg = 20f;
        /// <summary>Cabezazo al arco: error de la velocidad vertical (m/s).</summary>
        public float VerticalError = 2.6f;
        /// <summary>Parte del error que quita un cabeceo perfecto.</summary>
        public float ErrorSkill = 0.6f;
        /// <summary>Rechazo de cabeza: velocidad (m/s).</summary>
        public float ClearSpeed = 10f;
        /// <summary>Rechazo de cabeza: velocidad vertical (m/s).</summary>
        public float ClearLift = 5f;
        /// <summary>Rechazo de cabeza: cuánto se abre hacia la banda (1 = 45°).</summary>
        public float ClearSide = 0.8f;
        /// <summary>Rechazo de cabeza: error de dirección (grados).</summary>
        public float ClearErrorDeg = 45f;
    }

    /// <summary>Física del balón.</summary>
    [Serializable]
    public sealed class BallConfig
    {
        /// <summary>Radio del balón.</summary>
        public float Radius = 0.11f;
        /// <summary>Gravedad (m/s²).</summary>
        public float Gravity = 9.81f;
        /// <summary>Coeficiente de arrastre cuadrático en el aire (1/m).</summary>
        public float AirDrag = 0.012f;
        /// <summary>Deceleración constante al rodar sobre el césped (m/s²).</summary>
        public float RollDeceleration = 2.4f;
        /// <summary>Fricción de rodadura proporcional a la velocidad (1/s).</summary>
        public float RollDrag = 0.10f;
        /// <summary>Fracción de velocidad vertical que se conserva al rebotar.</summary>
        public float Restitution = 0.65f;
        /// <summary>Fracción de velocidad horizontal que se conserva al rebotar.</summary>
        public float BounceFriction = 0.82f;

        // Derivado del clima de este partido, no se guarda en los datos de balance.
        [NonSerialized] internal bool WetGrass;

        internal float HorizontalRetention(float down)
        {
            if (!WetGrass) return BounceFriction;

            // En césped mojado el pique rasante patina. Un impacto pleno
            // conserva el coeficiente normal de lluvia.
            float impact = MathUtil.Clamp01((down - MinBounceSpeed) / MathF.Max(MinBounceSpeed, 0.001f));
            return MathUtil.Lerp(1f, BounceFriction, impact);
        }

        /// <summary>Por debajo de esta velocidad vertical el balón deja de rebotar.</summary>
        public float MinBounceSpeed = 1.2f;
        /// <summary>Aceleración lateral por efecto: coeficiente × giro × velocidad.</summary>
        public float MagnusCoefficient = 0.0045f;
        /// <summary>Pérdida de giro por segundo en el aire.</summary>
        public float SpinDecay = 0.35f;
        /// <summary>Pérdida de giro por segundo sobre el césped.</summary>
        public float GroundSpinDecay = 5f;
        /// <summary>Fracción de velocidad que se conserva al chocar con un poste o el larguero.</summary>
        public float WoodworkRestitution = 0.55f;
        /// <summary>Compensación del arrastre al calcular la velocidad de un pase en parábola.</summary>
        public float LobDragCompensation = 1.12f;
    }

    /// <summary>La red del arco: cuánto cede con la pelota (D-287).</summary>
    [Serializable]
    public sealed class NetConfig
    {
        /// <summary>Freno de los hilos (1/s): la red se estira la velocidad de la pelota dividida por esto.</summary>
        public float Drag = 28f;
        /// <summary>Metros que se estira como mucho.</summary>
        public float MaxStretch = 0.85f;
        /// <summary>Fuerza con la que vuelve (1/s²).</summary>
        public float Spring = 40f;
        /// <summary>Velocidad (m/s) con la que devuelve la pelota, como mucho: cae y queda adentro.</summary>
        public float ReturnSpeed = 0.9f;
        /// <summary>Roce de los hilos (1/s): lo que pierde la pelota en las otras direcciones mientras los toca.</summary>
        public float Friction = 6f;
    }

    /// <summary>Movimiento, resistencia y control del balón de los jugadores.</summary>
    [Serializable]
    public sealed class PlayerConfig
    {
        /// <summary>Altura del balón (m) desde la que controlarlo es un cabezazo y no un control con el pie o el pecho (solo cambia la animación).</summary>
        public float HeaderHeight = 1.25f;
        /// <summary>Cuánto dura en pantalla la animación de primer toque o cabezazo (s).</summary>
        public float TouchDisplaySeconds = 0.4f;
        /// <summary>Velocidad punta con Pace = 1 (m/s).</summary>
        public float MinTopSpeed = 5.1f;
        /// <summary>Velocidad punta con Pace = 100 (m/s).</summary>
        public float MaxTopSpeed = 7.18f;
        /// <summary>Aceleración con Acceleration = 1 (m/s²).</summary>
        public float MinAcceleration = 5.6f;
        /// <summary>Aceleración con Acceleration = 100 (m/s²).</summary>
        public float MaxAcceleration = 8.25f;
        /// <summary>Frenada (m/s²).</summary>
        public float Deceleration = 10f;
        /// <summary>Velocidad de giro parado (rad/s).</summary>
        public float TurnRate = 10f;
        /// <summary>Cuánto reduce la velocidad la capacidad de girar.</summary>
        public float TurnSpeedPenalty = 0.07f;
        /// <summary>Fracción de la velocidad deseada cuando el jugador mira en dirección contraria.</summary>
        public float MisalignedSpeedFactor = 0.35f;
        /// <summary>Fracción de la velocidad punta al trotar.</summary>
        public float JogFraction = 0.6f;
        /// <summary>Gasto de resistencia por segundo a máxima velocidad.</summary>
        public float StaminaDrainSprint = 0.0026f;
        /// <summary>Gasto de resistencia por segundo al trotar.</summary>
        public float StaminaDrainJog = 0.0019f;
        /// <summary>El cansado regula: parte de la velocidad que deja de poner, con la resistencia agotada, cuando no va a una pelota ni vuelve de urgencia.</summary>
        public float TiredPace = 0.3f;
        /// <summary>Recuperación de resistencia por segundo parado.</summary>
        public float StaminaRecovery = 0.0008f;
        /// <summary>Parte de lo gastado en el primer tiempo que se recupera en el descanso.</summary>
        public float HalfTimeRecovery = 0.35f;
        /// <summary>Parte de lo gastado que se recupera antes del alargue.</summary>
        public float ExtraTimeRecovery = 0.12f;
        /// <summary>Fracción de la velocidad que se conserva con la resistencia agotada.</summary>
        public float StaminaSpeedFloor = 0.82f;
        /// <summary>Variación del gasto de resistencia según el atributo Stamina (±).</summary>
        public float StaminaAttributeSpread = 0.5f;
        /// <summary>Fracción de la aceleración que se conserva con la resistencia agotada.</summary>
        public float StaminaAccelerationFloor = 0.8f;
        /// <summary>Aumento del error de pase, centro y tiro con la resistencia agotada (×(1 + este valor × cansancio)).</summary>
        public float FatigueErrorWeight = 0.6f;
        /// <summary>Aumento del tiempo de reacción (decisiones) con la resistencia agotada (×(1 + este valor × cansancio)).</summary>
        public float FatigueReactionWeight = 0.5f;
        /// <summary>Minuto a partir del cual puede haber lesiones por cansancio.</summary>
        public float InjuryStartMinute = 70f;
        /// <summary>Probabilidad de lesión leve por jugador y minuto de juego, descansado.</summary>
        public float InjuryBaseRate = 0.0002f;
        /// <summary>Cuánto multiplica el cansancio esa probabilidad (×(1 + este valor × cansancio²)).</summary>
        public float InjuryFatigueWeight = 25f;
        /// <summary>Resistencia que se pierde al empezar por cada punto de estado físico que le falta al jugador (0 = todos salen con la resistencia llena).</summary>
        public float UnfitStartStamina = 0.35f;
        /// <summary>Aumento del riesgo de lesión por cada punto de estado físico que le falta al jugador al salir a la cancha.</summary>
        public float UnfitInjuryWeight = 3f;
        /// <summary>Fracción de la velocidad punta de un jugador lesionado que sigue en el campo.</summary>
        public float InjurySpeedFactor = 0.6f;
        /// <summary>Fracción de sus habilidades que conserva un jugador lesionado que sigue en el campo.</summary>
        public float InjurySkillFactor = 0.8f;
        /// <summary>Distancia mínima entre jugadores.</summary>
        public float SeparationDistance = 0.8f;
        /// <summary>Distancia a la que un jugador empieza a esquivar a los demás en lugar de chocarlos (m).</summary>
        public float AvoidRadius = 2.2f;
        /// <summary>Cuánto se desvía de su camino para esquivar (m de desplazamiento del objetivo con otro jugador pegado).</summary>
        public float AvoidStrength = 3f;
        /// <summary>Fracción de la velocidad de giro que se usa con el jugador casi parado (evita que gire sobre sí mismo cada vez que cambia de idea).</summary>
        public float IdleTurnScale = 0.7f;
        /// <summary>Velocidad de choque entre rivales a partir de la cual el más débil trastabilla (m/s).</summary>
        public float StumbleMinImpact = 5.5f;
        /// <summary>Duración del trastabilleo (s).</summary>
        public float StumbleDuration = 0.45f;
        /// <summary>Fracción de la velocidad que conserva quien trastabilla.</summary>
        public float StumbleSpeedFactor = 0.45f;
        /// <summary>Probabilidad de que el poseedor pierda el balón al trastabillar.</summary>
        public float StumbleLoseBall = 0.3f;
        /// <summary>Cuánto pesa la fuerza al decidir quién gana el choque (0 = azar puro).</summary>
        public float StumbleStrengthWeight = 1.5f;
        /// <summary>Radio dentro del cual el jugador reduce la velocidad al llegar a su objetivo.</summary>
        public float ArriveRadius = 1.5f;
        /// <summary>Radio dentro del cual el jugador se detiene en su objetivo.</summary>
        public float StopRadius = 0.25f;
        /// <summary>El que ya se detuvo no vuelve a arrancar hasta que su objetivo se aleja más que esto (m): sin eso daba pasitos y frenaba todo el tiempo.</summary>
        public float StartRadius = 0.8f;
        /// <summary>Lo mismo para el arquero con la pelota lejos (m): se queda plantado y se reacomoda de una vez, en lugar de temblar con cada pase.</summary>
        public float KeeperStartRadius = 2f;
        /// <summary>Desde qué distancia de la pelota a su arco (m) está tranquilo.</summary>
        public float KeeperCalmDistance = 35f;
        /// <summary>Agarre al girar corriendo (m/s² hacia el costado): a más velocidad, curva más abierta.</summary>
        public float TurnGrip = 22f;
        /// <summary>Qué tan rápido corrige el rumbo: giro por segundo por cada radián que le falta. Al acercarse al rumbo gira más despacio y no se pasa.</summary>
        public float TurnResponse = 8f;
        /// <summary>Lo que tarda en tomar o soltar un giro (rad/s²): el peso del cuerpo.</summary>
        public float TurnAcceleration = 60f;
        /// <summary>Cuánto más rápido toma y corrige el giro el que maneja la persona (responde al dedo) y el que espera un pase (está atento).</summary>
        public float AlertAgility = 1.4f;
        /// <summary>Con la pelota a la vista, un tramo más corto que esto (m) se hace con pasos, sin darse vuelta, aunque tenga apuro.</summary>
        public float StepNear = 5f;
        /// <summary>El arquero que tiene enfrente a un rival con la pelota a menos de esto (m) corre a cubrir el ángulo; el cuerpo mira a la pelota, girando hasta tanto (rad/s).</summary>
        public float KeeperGuardRange = 25f, KeeperLookTurn = 8f;
        /// <summary>Lo mismo para el que no tiene apuro (m).</summary>
        public float StepFar = 16f;
        /// <summary>Rapidez (m/s) hasta la que se considera que no tiene apuro.</summary>
        public float StepSpeed = 4.6f;
        /// <summary>El que ya va con pasos sigue así hasta esa distancia multiplicada por esto.</summary>
        public float StepHold = 1.5f;
        /// <summary>Rapidez máxima de costado (m/s).</summary>
        public float SideSpeed = 4.8f;
        /// <summary>Rapidez máxima de espaldas (m/s).</summary>
        public float BackSpeed = 4.3f;
        /// <summary>Parte de su giro que usa para seguir la pelota con el cuerpo mientras se acomoda.</summary>
        public float StepTurnScale = 0.55f;
        /// <summary>Lo que se puede correr la pelota (rad) sin que el que se acomoda gire el cuerpo: la sigue con la cabeza (con la mitad, cada pase los hacía rotar a todos).</summary>
        public float StepLookSlack = 1.2f;
        /// <summary>Con la pelota más cerca que esto (m) no gira para seguirla.</summary>
        public float StepLookNear = 1f;
        /// <summary>Diferencia (rad) entre hacia dónde va y hacia dónde mira desde la que todavía no corre de frente.</summary>
        public float StepAlign = 0.4f;
        /// <summary>Con qué rapidez se endereza lo que queda (rad/s).</summary>
        public float StepAlignRate = 6f;
        /// <summary>Desde qué ángulo (rad) una media vuelta se puede dar para cualquiera de los dos lados.</summary>
        public float UnwindAngle = 2.5f;
        /// <summary>Lo que tiene que venir girando (rad) para que la dé para el otro lado.</summary>
        public float UnwindFrom = 1f;
        /// <summary>Si ya viene girando más que esto (rad) para un lado, no sigue para el mismo: sale con pasos.</summary>
        public float WoundMost = 1.8f;
        /// <summary>Salvo que le falte menos que esto (rad).</summary>
        public float WoundTurn = 0.6f;
        /// <summary>Segundos en los que se olvida de lo que venía girando.</summary>
        public float UnwindSeconds = 4f;

        /// <summary>Distancia del balón al jugador cuando lo conduce.</summary>
        public float CarryDistance = 0.55f;
        /// <summary>Radio en el que un jugador controla un balón suelto.</summary>
        public float ControlRadius = 0.9f;
        /// <summary>Altura máxima a la que se controla el balón.</summary>
        public float ControlMaxHeight = 1.8f;
        /// <summary>Velocidad máxima del balón que se puede controlar con FirstTouch medio (m/s).</summary>
        public float ControlMaxBallSpeed = 15f;
        /// <summary>Variación de esa velocidad según FirstTouch (±fracción).</summary>
        public float ControlSpeedSpread = 0.35f;
        /// <summary>
        /// Probabilidad de un mal control (el balón se le escapa hacia delante) con un balón al límite de lo controlable y
        /// FirstTouch medio. Crece con el cuadrado de la velocidad relativa y baja con FirstTouch.
        /// </summary>
        public float MiscontrolChance = 0.6f;
        /// <summary>Peso de FirstTouch en el mal control: con FirstTouch máximo la probabilidad se multiplica por (1 - este valor).</summary>
        public float MiscontrolSkillWeight = 0.8f;
        /// <summary>Distancia de un rival que presiona al receptor y le complica el control (m).</summary>
        public float MiscontrolPressureRange = 2.5f;
        /// <summary>Aumento de la probabilidad de mal control con un rival encima (fracción).</summary>
        public float MiscontrolPressureWeight = 0.6f;
        /// <summary>Velocidad que conserva el balón tras un mal control (fracción).</summary>
        public float MiscontrolSpeedFactor = 0.45f;
        /// <summary>Desvío aleatorio del balón tras un mal control (rad, desviación típica).</summary>
        public float MiscontrolNoise = 0.5f;
        /// <summary>Radio en el que un jugador bloquea un balón rápido.</summary>
        public float BlockRadius = 0.45f;
        /// <summary>Fracción de velocidad que conserva un balón que rebota en un jugador.</summary>
        public float DeflectionSpeedFactor = 0.45f;
        /// <summary>Dispersión angular del rebote (rad).</summary>
        public float DeflectionNoise = 0.6f;
        /// <summary>Velocidad vertical máxima de un rebote (m/s).</summary>
        public float DeflectionLift = 2f;
        /// <summary>Velocidad hacia la línea de fondo de un manotazo por encima del larguero (m/s).</summary>
        public float ParryOverBarForward = 3f;
        /// <summary>Velocidad vertical inicial que se prueba para ese manotazo (m/s).</summary>
        public float ParryOverBarLift = 8f;
        /// <summary>Altura que el manotazo deja por encima del larguero (m).</summary>
        public float ParryBarMargin = 0.5f;
        /// <summary>Velocidad vertical máxima que puede dar el arquero a un manotazo (m/s).</summary>
        public float ParryOverBarMaxLift = 14f;
        /// <summary>Distancia más allá de la línea de gol a la que debe pasar ese manotazo (m).</summary>
        public float ParryLineMargin = 0.4f;
        /// <summary>Probabilidad de que el arquero intente sacar junto al palo un remate esquinado que no puede atrapar.</summary>
        public float ParryAroundPostChance = 0.9f;
        /// <summary>Distancia por fuera del palo a la que pasa ese manotazo (m).</summary>
        public float ParryPostMargin = 0.4f;
        /// <summary>Cuánto puede torcer el balón: metros hacia el costado por cada metro que falta hasta la línea.</summary>
        public float ParryPostMaxSlope = 2.5f;
        /// <summary>Parte de la velocidad del remate que conserva el balón desviado junto al palo.</summary>
        public float ParryPostRetain = 0.6f;
        /// <summary>Velocidad de un pase de la persona con potencia mínima, respecto de la que calcula la asistencia.</summary>
        public float HumanPassPowerMin = 0.8f;
        /// <summary>Velocidad de un pase de la persona con potencia máxima, respecto de la que calcula la asistencia.</summary>
        public float HumanPassPowerMax = 1.6f;
        /// <summary>Tiempo que se guarda un botón de golpeo pulsado justo antes de poder usarlo (s).</summary>
        public float HumanInputBuffer = 0.2f;
        /// <summary>Tiempo que se guardan la entrada y la barrida pulsadas mientras el jugador termina otra acción (s).</summary>
        public float HumanDefendBuffer = 0.18f;
        /// <summary>Segunda marca: distancia máxima al poseedor rival del compañero que sale a presionar (m).</summary>
        public float SecondPressMaxDistance = 28f;
        /// <summary>Segunda marca: gasto extra de resistencia por segundo del compañero que presiona (además de correr).</summary>
        public float SecondPressStaminaDrain = 0.004f;
        /// <summary>Altura a la que el arquero sostiene el balón en las manos (m).</summary>
        public float KeeperHoldHeight = 1.2f;
        /// <summary>Cuánto adelante del cuerpo (m) sostiene el arquero el balón: contra el pecho, no encima de la barriga.</summary>
        public float KeeperHoldForward = 0.32f;
        /// <summary>Distancia mínima del arquero con balón a su línea de gol (m): nunca la cruza con el balón en las manos.</summary>
        public float KeeperLineInset = 0.5f;
        /// <summary>Tras patear, el jugador no puede recuperar el balón durante este tiempo (s).</summary>
        public float KickCooldown = 0.5f;
        /// <summary>Tiempo tras controlar el balón antes de poder actuar (s).</summary>
        public float ControlDelay = 0.12f;
        /// <summary>Recepción: segundos que tarda el balón en bajar y acomodarse delante del pie tras controlarlo (0 = pegado al instante).</summary>
        public float ReceptionSettleSeconds = 0.10f;
        /// <summary>A qué velocidad se acomoda la pelota que quedó más lejos del pie (m/s): la que venía alta o del otro lado del cuerpo tarda más.</summary>
        public float ReceptionSettleSpeed = 8f;
        /// <summary>Si el que la lleva gira de golpe (gambeta, choque) y la pelota le queda a más de esto del pie (m), se la acomoda en vez de aparecerle adelante.</summary>
        public float CarryJump = 0.25f;
        /// <summary>
        /// Pase de primera: si la persona pulsa un botón de golpeo mientras un pase de un compañero viene hacia ella, la orden espera
        /// este tiempo (s) a que el balón llegue, en vez del instante normal de <see cref="HumanInputBuffer"/>.
        /// </summary>
        public float HumanFirstTimeBuffer = 3f;
        /// <summary>Pase de primera: distancia (m) a la que el jugador controlado puede pedir el pase aunque el compañero no lo haya apuntado a él (balón suelto de un pase que viene hacia su zona).</summary>
        public float FirstTimeRange = 14f;
        /// <summary>Con una orden de golpeo ya pedida antes de recibir, el jugador espera solo esto (s) tras controlar el balón: pasa al primer toque.</summary>
        public float FirstTimeControlDelay = 0.03f;
        /// <summary>Probabilidad por segundo de un mal toque a máxima velocidad con habilidad mínima.</summary>
        public float HeavyTouchRate = 0.45f;
        /// <summary>Velocidad extra del balón en un mal toque (m/s).</summary>
        public float HeavyTouchSpeed = 4.5f;
        /// <summary>
        /// Mal toque de quien controla la persona: proporción de la probabilidad normal con un rival a menos de <see cref="HumanHeavyTouchRange"/>.
        /// En 0 (por defecto) la pelota nunca se le escapa sola a quien maneja la persona: se veía como un pase que no pidió.
        /// Las pérdidas siguen llegando por entradas rivales y por los regates (HABILIDAD) que salen mal.
        /// </summary>
        public float HumanHeavyTouchScale = 0f;
        /// <summary>Distancia (m) a la que un rival hace posible un mal toque del jugador controlado por la persona.</summary>
        public float HumanHeavyTouchRange = 4f;

        /// <summary>Velocidad lateral del portero al lanzarse (m/s).</summary>
        public float KeeperDiveSpeed = 6.5f;
        /// <summary>Velocidad a la que se acomoda de costado mientras el remate viene lejos (m/s).</summary>
        public float KeeperShuffleSpeed = 3.6f;
        /// <summary>Hasta dónde llegan las manos desde el centro del cuerpo, estirado, con Reflexes = 1 (m).</summary>
        public float KeeperBaseReach = 1.25f;
        /// <summary>Lo que suma a ese alcance Reflexes = 100 (m).</summary>
        public float KeeperExtraReach = 0.35f;
        /// <summary>Altura del centro de la esfera de alcance del portero (m).</summary>
        public float KeeperReachHeight = 1.0f;
        /// <summary>Probabilidad base de parada cuando el balón entra en el alcance.</summary>
        public float KeeperSaveBase = 0.83f;
        /// <summary>Variación de la parada según la habilidad del portero (±).</summary>
        public float KeeperSaveSkillSpread = 0.30f;
        /// <summary>Velocidad de tiro a partir de la cual la parada se vuelve más difícil (m/s).</summary>
        public float KeeperSaveSpeedRef = 14f;
        /// <summary>Penalización de la parada por cada m/s sobre la referencia.</summary>
        public float KeeperSaveSpeedPenalty = 0.015f;
        /// <summary>Cuánto baja la atajada si el balón pasa al límite de su alcance (pegado al palo) en vez de al cuerpo.</summary>
        public float KeeperSaveEdgePenalty = 0.6f;
        /// <summary>
        /// Tiempo de reacción del arquero (s). El tiempo que tiene ante un remate es distancia ÷ velocidad; la «urgencia»
        /// es este valor dividido por ese tiempo (1 = no llega a reaccionar): mano a mano y remates potentes en el área.
        /// </summary>
        public float KeeperReactionTime = 0.5f;
        /// <summary>Atajada que se pierde con urgencia máxima.</summary>
        public float KeeperUrgencyPenalty = 0.8f;
        /// <summary>Parte de esa pérdida que sufre también un remate directo al cuerpo (el resto crece hacia el palo).</summary>
        public float KeeperUrgencyBodyShare = 0.25f;
        /// <summary>Tiempo a partir del cual el arquero va cómodo (s): remates lejanos o lentos.</summary>
        public float KeeperComfortTime = 0.45f;
        /// <summary>Segundos más allá de ese tiempo en los que la comodidad llega al máximo.</summary>
        public float KeeperComfortRange = 0.8f;
        /// <summary>Atajada extra con comodidad máxima.</summary>
        public float KeeperComfortBonus = 0.6f;
        /// <summary>Velocidad máxima del balón que el portero puede atrapar (m/s).</summary>
        public float KeeperCatchMaxSpeed = 17f;
        /// <summary>Velocidad mínima del balón para considerarlo un tiro a portería (m/s).</summary>
        public float ShotMinSpeed = 11f;
    }

    /// <summary>Efecto de los roles individuales en el posicionamiento sin balón (x en fracción del largo, y en metros o factor).</summary>
    [Serializable]
    public sealed class RoleConfig
    {
        /// <summary>Lateral defensivo: cuánto menos sube en ataque (fracción del largo).</summary>
        public float DefensiveHold = 0.08f;
        /// <summary>Lateral defensivo: factor de su apertura (menos de 1 = cierra por dentro).</summary>
        public float DefensiveWidth = 0.85f;
        /// <summary>Carrilero: cuánto más sube en ataque.</summary>
        public float WingBackAdvance = 0.10f;
        /// <summary>Carrilero: factor de su apertura en ataque.</summary>
        public float WingBackWidth = 1.2f;
        /// <summary>Recuperador: cuánto se acerca al balón al defender (fracción de la distancia).</summary>
        public float BallWinnerPull = 0.3f;
        /// <summary>Recuperador: cuánto menos sube en ataque.</summary>
        public float BallWinnerHold = 0.05f;
        /// <summary>Organizador: cuánto se acerca al balón en ataque (fracción de la distancia).</summary>
        public float PlaymakerPull = 0.25f;
        /// <summary>Llegador: cuánto más sube en ataque.</summary>
        public float BoxToBoxAdvance = 0.10f;
        /// <summary>Pivote: factor de su apertura (centrado).</summary>
        public float TargetManWidth = 0.4f;
        /// <summary>Pivote: cuánto baja a recibir en ataque.</summary>
        public float TargetManDrop = 0.04f;
        /// <summary>Al espacio: cuánto más se adelanta en ataque (siempre sin pasar la línea del fuera de juego).</summary>
        public float RunnerAdvance = 0.08f;
    }

    /// <summary>Director técnico en vivo: gritos desde el banco y charla del entretiempo.</summary>
    [Serializable]
    public sealed class CoachConfig
    {
        /// <summary>Más probabilidad de falta por cada nivel de rivalidad (rivalidad 1, derbi 2, clásico 3).</summary>
        public float RivalryFoulStep = 0.15f;
        /// <summary>Más error de golpeo por cada nivel de rivalidad, para un jugador sin serenidad (Composure).</summary>
        public float RivalryPressureStep = 0.05f;
        /// <summary>Cuánto dura un grito táctico (s de simulación; el partido dura 6 min).</summary>
        public float ShoutSeconds = 45f;
        /// <summary>Tamaño del ajuste de estilo de un grito (fracción en cada eje que toca).</summary>
        public float ShoutStep = 0.3f;
        /// <summary>Saques más lentos con «perder tiempo» (× la espera normal).</summary>
        public float WasteTimeDelayFactor = 1.6f;
        /// <summary>Menos error de pase y tiro por cada punto de efecto de la charla (positivo = mejor).</summary>
        public float TalkErrorStep = 0.08f;
        /// <summary>Más intensidad de presión por cada punto de efecto de la charla.</summary>
        public float TalkPressStep = 0.1f;
    }

    /// <summary>Modo Entrenamiento: cancha, ejercicios y pausas.</summary>
    [Serializable]
    public sealed class PracticeConfig
    {
        /// <summary>Ancho del arco (m), de fútbol sala.</summary>
        public float GoalWidth = 3f;
        /// <summary>Alto del arco (m).</summary>
        public float GoalHeight = 2f;
        /// <summary>Atajada base del arquero.</summary>
        public float KeeperSaveBase = 0.6f;
        /// <summary>Distancia al arco desde la que hay barrera (m).</summary>
        public float WallMinDistance = 7f;
        /// <summary>Metros que la barrera se corre hacia el palo más cercano: el otro lado queda para el arquero.</summary>
        public float WallShift = 0.9f;
        /// <summary>Error de dirección de los tiros (grados); el de los partidos de 3 contra 3 es mucho mayor porque ahí no hay arquero.</summary>
        public float ShotAngleErrorDeg = 4f;
        /// <summary>Tiros libres: distancia mínima al arco (m).</summary>
        public float FreeKickMinDistance = 9f;
        /// <summary>Tiros libres: distancia máxima al arco (m).</summary>
        public float FreeKickMaxDistance = 13f;
        /// <summary>Tiros libres: apertura máxima hacia los costados (grados).</summary>
        public float FreeKickMaxAngleDeg = 40f;
        /// <summary>Práctica libre: metros detrás del medio donde empieza el que tiene la pelota.</summary>
        public float FreeStartBack = 3f;
        /// <summary>Práctica libre: metros que los compañeros empiezan más adelante.</summary>
        public float FreeMateAhead = 5f;
        /// <summary>Práctica libre: metros hacia cada costado de los compañeros.</summary>
        public float FreeMateWide = 5f;
        /// <summary>Práctica libre: segundos que el arquero retiene la pelota antes de devolverla.</summary>
        public float KeeperHoldSeconds = 0.8f;
        /// <summary>Tiros libres y penales: segundos hasta poder patear; todos arrancan ya en su lugar, no hay que esperarlos como en un partido.</summary>
        public float RestartDelay = 0.5f;
        /// <summary>Tiros libres y penales: duración máxima de un intento desde la patada (s).</summary>
        public float AttemptSeconds = 4f;
        /// <summary>Segundos que sigue la jugada después de que la toca el arquero o la barrera.</summary>
        public float SavedSeconds = 1f;
        /// <summary>Pausa tras un gol (s).</summary>
        public float GoalPause = 1.8f;
        /// <summary>Pausa tras un intento sin gol (s).</summary>
        public float MissPause = 0.8f;
        /// <summary>Mano a mano: distancia al arco desde la que se arranca (m).</summary>
        public float OneOnOneDistance = 15f;
        /// <summary>Mano a mano: metros máximos hacia un costado.</summary>
        public float OneOnOneSide = 5f;
        /// <summary>Mano a mano: duración máxima (s).</summary>
        public float OneOnOneSeconds = 7f;
        /// <summary>Defensa: compañeros que te ayudan.</summary>
        public int DefenceMates = 1;
        /// <summary>Defensa: a cuántos metros de tu arco arrancan los rivales.</summary>
        public float DefenceRivalDistance = 18f;
        /// <summary>Defensa: a cuántos metros de tu arco arrancas tú (el compañero, a la mitad).</summary>
        public float DefenceOwnDistance = 10f;
        /// <summary>Defensa: metros entre los dos rivales.</summary>
        public float DefenceWide = 7f;
        /// <summary>Defensa: segundos que hay que retener la pelota para que cuente como recuperada.</summary>
        public float DefenceHoldSeconds = 0.4f;
        /// <summary>Defensa: si pasa este tiempo (s) sin gol, el ataque quedó controlado.</summary>
        public float DefenceSeconds = 12f;
        /// <summary>Tutorial: veces que tiene que salir cada lección.</summary>
        public int LessonRepeats = 2;
        /// <summary>Tutorial: segundos entre una vez y la siguiente.</summary>
        public float LessonCooldown = 1.2f;
        /// <summary>Tutorial: segundos que hay que mantener el botón (cubrir la pelota, contener).</summary>
        public float LessonHoldSeconds = 0.8f;
        /// <summary>Desafíos: intentos y aciertos de cada medalla.</summary>
        public PracticeChallenge[] Challenges =
        {
            new PracticeChallenge { Drill = PracticeDrill.FreeKicks, Attempts = 10, Bronze = 2, Silver = 3, Gold = 4 },
            new PracticeChallenge { Drill = PracticeDrill.Penalties, Attempts = 10, Bronze = 6, Silver = 8, Gold = 10 },
            new PracticeChallenge { Drill = PracticeDrill.OneOnOne, Attempts = 10, Bronze = 5, Silver = 7, Gold = 9 },
            new PracticeChallenge { Drill = PracticeDrill.Defend, Attempts = 10, Bronze = 5, Silver = 7, Gold = 9 },
            new PracticeChallenge { Drill = PracticeDrill.SavePenalties, Attempts = 10, Bronze = 2, Silver = 3, Gold = 5 },
            new PracticeChallenge { Drill = PracticeDrill.WallPass, Attempts = 5, Bronze = 2, Silver = 3, Gold = 5 },
            new PracticeChallenge { Drill = PracticeDrill.CurveShot, Attempts = 5, Bronze = 1, Silver = 2, Gold = 4 }
        };
    }

    /// <summary>Festejos de gol: cuánto duran, quiénes van y cómo se mueven. No cambian el partido: ni el azar, ni la energía, ni el reloj.</summary>
    [Serializable]
    public sealed class CelebrationConfig
    {
        /// <summary>Duración con el partido definido o apurados por empatar (s).</summary>
        public float ShortSeconds = 4.5f;
        /// <summary>Duración de un festejo común (s).</summary>
        public float NormalSeconds = 8f;
        /// <summary>Duración del gol más importante (s).</summary>
        public float LongSeconds = 11.5f;
        /// <summary>Lo que falta de la pausa después de saltear el festejo (s).</summary>
        public float SkipSeconds = 0.4f;
        /// <summary>Desde este avance del partido, el que sigue perdiendo va a buscar el balón en lugar de festejar.</summary>
        public float HurryFrom = 0.65f;
        /// <summary>Desde este avance del partido, empatar o pasar al frente es un gol decisivo.</summary>
        public float LateFrom = 0.85f;
        /// <summary>Con esta ventaja el partido está definido y se festeja poco.</summary>
        public int QuietMargin = 4;
        /// <summary>Intensidad de un gol que cambia poco (descuento, goleada).</summary>
        public float LowIntensity = 0.35f;
        /// <summary>Intensidad de un gol que amplía la ventaja.</summary>
        public float NormalIntensity = 0.6f;
        /// <summary>Intensidad de un gol que empata o pone al frente.</summary>
        public float HighIntensity = 0.8f;
        /// <summary>Compañeros que van al abrazo con la intensidad más baja.</summary>
        public int MinMates = 3;
        /// <summary>Compañeros que van al abrazo en el gol más importante.</summary>
        public int MaxMates = 7;
        /// <summary>Segundos que festejan en su lugar, con los brazos en alto, el arquero y los que no llegan al abrazo.</summary>
        public float FarSeconds = 3.2f;
        /// <summary>Hasta dónde corre el goleador hacia el córner (m).</summary>
        public float RunMeters = 14f;
        /// <summary>Parte de esa carrera en un festejo corto.</summary>
        public float QuietRunShare = 0.35f;
        /// <summary>En la cancha cerrada, metros que corre hacia sus compañeros.</summary>
        public float WallsRunMeters = 6f;
        /// <summary>Tiempo máximo de la carrera (s).</summary>
        public float RunMaxSeconds = 2.2f;
        /// <summary>Con el gol a menos de esta distancia del centro del arco, va hacia la tribuna principal (m).</summary>
        public float CentreBand = 6f;
        /// <summary>Segundos que el goleador festeja solo antes del abrazo.</summary>
        public float PoseSeconds = 1.5f;
        /// <summary>Lo mismo cuando el goleador baila (corrida al córner): el baile necesita más tiempo para verse.</summary>
        public float DanceSeconds = 2f;
        /// <summary>El salto con giro: lo que dura todo (s) y en qué momento despega, después de darle la espalda a la gente (s).</summary>
        public float LeapSeconds = 2.2f, LeapAt = 0.6f;
        /// <summary>La cuna: cuánto dura (s) y la separación de los compañeros que se le ponen al lado (m).</summary>
        public float CradleSeconds = 3.2f, CradleGap = 0.98f;
        /// <summary>La palomita: cuánto dura (s), en qué momento se incorpora (s) y el freno sobre el césped (m/s²).</summary>
        public float DiveSeconds = 2.5f, DiveRiseAt = 1.6f, DiveBrake = 5.4f;
        /// <summary>Rapidez al empezar a deslizarse de rodillas (m/s).</summary>
        public float SlideSpeed = 6.5f;
        /// <summary>Cuánto gira hacia la cabecera al festejar de cara al lateral (0 = de frente al lateral, 1 = a 45°).</summary>
        public float EndFacing = 0.1f;
        /// <summary>Freno del deslizamiento (m/s²).</summary>
        public float SlideBrake = 6.5f;
        /// <summary>Demora entre un compañero y el siguiente en salir a festejar (s).</summary>
        public float MateDelay = 0.12f;
        /// <summary>Mientras el goleador corre, el compañero que está más cerca que esto afloja: lo sigue, no corre encima de él (m).</summary>
        public float ChaseDistance = 3f;
        /// <summary>Con qué parte de su velocidad lo sigue el que está más cerca que <see cref="ChaseDistance"/>.</summary>
        public float ChaseFactor = 0.55f;
        /// <summary>Al ir a abrazarlo desde al lado (a menos de esta distancia de su lugar, en metros) trotan con esta parte de su velocidad: no salen en un pique para hacer dos pasos.</summary>
        public float CloseDistance = 3.5f, CloseFactor = 0.42f;
        /// <summary>Compañeros que se abrazan pegados al goleador; los demás saltan alrededor.</summary>
        public int HugMates = 4;
        /// <summary>Distancia del abrazo (m).</summary>
        public float HugDistance = 0.62f;
        /// <summary>Distancia del segundo anillo (m).</summary>
        public float RingDistance = 1.5f;
        /// <summary>En el abrazo, a menos de esto de su lugar (m) no camina: se arrima de costado a <see cref="NestleSpeed"/> (m/s).</summary>
        public float NestleDistance = 1.2f, NestleSpeed = 0.9f;
        /// <summary>Cuánto más lejos esperan mientras el goleador festeja solo (m).</summary>
        public float WaitDistance = 1.3f;
        /// <summary>Separación mínima entre jugadores durante la pausa (m), para que el abrazo sea abrazo.</summary>
        public float Separation = 0.52f;
        /// <summary>Rapidez con que se dan vuelta para mirarse o mirar a la tribuna (rad/s).</summary>
        public float TurnRate = 8f;
        /// <summary>Por debajo de esta rapidez ya llegaron: dejan de correr (m/s).</summary>
        public float StandSpeed = 1.6f;
        /// <summary>Rivales de campo que se quedan abatidos, además del arquero.</summary>
        public int DejectedRivals = 4;
        /// <summary>Segundos que se quedan abatidos.</summary>
        public float DejectedSeconds = 3.4f;
        /// <summary>Con qué parte de su velocidad vuelven al medio los que recibieron el gol.</summary>
        public float RivalWalkFactor = 0.28f;
        /// <summary>Distancia a la que el apurado alcanza a levantar el balón (m).</summary>
        public float CarryReach = 0.9f;
        /// <summary>Adónde lleva el balón: delante del pecho (m).</summary>
        public float CarryAhead = 0.34f;
        /// <summary>Altura del balón que lleva en las manos (m).</summary>
        public float CarryHeight = 1.12f;
    }

    /// <summary>Reglas, duración y árbitro.</summary>
    [Serializable]
    public sealed class RulesConfig
    {
        /// <summary>Duración real de cada parte (s).</summary>
        public float HalfDuration = 180f;
        /// <summary>Regla del pase atrás: el arquero no puede tomar con las manos un balón que un compañero le pasó con el pie; lo recibe y lo juega con los pies.</summary>
        public bool BackpassRule = true;
        /// <summary>Minutos de partido de cada tiempo de la prórroga (dos tiempos).</summary>
        public float ExtraTimeHalfMinutes = 15f;
        /// <summary>Error del tiro de un penal respecto de un tiro normal (sin marca encima y a 11 m el error angular es menor).</summary>
        public float PenaltyErrorFactor = 0.75f;
        /// <summary>Minutos de partido que representa cada parte (también en el 3 contra 3).</summary>
        public float MinutesPerHalf = 45f;
        /// <summary>
        /// Duración real de una parte (s) con la que se calibró el gasto de resistencia. El desgaste se mide en minutos de partido: una parte
        /// más corta gasta más por segundo real, para que a los 75' el cansancio sea el mismo con 2 que con 5 minutos por parte.
        /// </summary>
        public float FatigueReferenceHalf = 180f;
        /// <summary>Multiplicador del desgaste sobre lo calibrado (1 = el de antes; más alto, jugadores más cansados al final).</summary>
        public float FatigueFactor = 1.25f;
        /// <summary>
        /// Parte del tiempo perdido con el reloj corriendo (festejos, saques demorados) que el árbitro repone: 1 = todo. En el fútbol real se
        /// repone algo más de la mitad.
        /// </summary>
        public float StoppageClockShare = 0.6f;
        /// <summary>Segundos reales que tarda normalmente un lateral, un saque de arco y un tiro libre: solo lo que pasa de ahí es tiempo perdido.</summary>
        public float ThrowInUsualSeconds = 3f, GoalKickUsualSeconds = 4f, FreeKickUsualSeconds = 4f;
        /// <summary>Minutos fijos que suma cada gol (volver al medio), además de lo que duró el festejo con el reloj corriendo.</summary>
        public float StoppagePerGoal = 0.25f;
        /// <summary>Minutos que suma un cambio.</summary>
        public float StoppagePerSubstitution = 0.5f;
        /// <summary>Minutos que suma cada cambio de más hecho en la misma parada.</summary>
        public float StoppagePerExtraSubstitution = 0.1f;
        /// <summary>Dos cambios a menos de estos minutos de partido son de la misma parada.</summary>
        public float SameStopMinutes = 1.5f;
        /// <summary>Minutos que suma cada lesión.</summary>
        public float StoppagePerInjury = 1.5f;
        /// <summary>Minutos que suma cada expulsión.</summary>
        public float StoppagePerRedCard = 1f;
        /// <summary>Minutos que suma cada amarilla.</summary>
        public float StoppagePerYellowCard = 0.25f;
        /// <summary>Minutos que suma cada penal (ejecución y reclamos).</summary>
        public float StoppagePerPenalty = 1f;
        /// <summary>Criterio del árbitro: variación (desvío) entre lo que se perdió y lo que da.</summary>
        public float StoppageJudgement = 0.15f;
        /// <summary>
        /// Pasado el tiempo agregado, la jugada en curso se deja terminar. Los laterales y saques de arco cortan enseguida. Si el juego
        /// sigue después de estos minutos de partido y el balón está lejos de las dos áreas, se corta; con una jugada de gol (balón
        /// cerca de un área, tiro en el aire, córner o tiro libre) se espera.
        /// </summary>
        public float EndPlaySoftMinutes = 0.75f;
        /// <summary>Seguro: si una jugada de gol sigue sin terminar pasados estos minutos de partido, la parte termina igual (nunca con un penal).</summary>
        public float EndPlayHardMinutes = 6f;
        /// <summary>Un balón a menos de esta fracción de la mitad del largo de la cancha de un arco (0,5 ≈ 26 m en 105 m) es una jugada de gol.</summary>
        public float DangerZoneFraction = 0.5f;
        /// <summary>Mínimo de minutos agregados que se anuncian al final de cada parte.</summary>
        public int MinAddedMinutes = 1;
        /// <summary>Máximo de minutos agregados.</summary>
        public int MaxAddedMinutes = 10;
        /// <summary>
        /// Partido definido: con esta diferencia de gol al cumplirse el tiempo, el árbitro no repone lo que se perdió (los goles hacen perder mucho) y da
        /// a lo sumo <see cref="DecidedMaxMinutes"/>. En una llave de ida y vuelta cuenta la diferencia que menos define: la del partido o la global.
        /// </summary>
        public int DecidedLead = 3;
        /// <summary>Máximo de minutos agregados con esa diferencia; uno menos por cada gol más, hasta el mínimo.</summary>
        public int DecidedMaxMinutes = 2;
        /// <summary>Con el partido definido, una jugada de gol que sigue pasada la hora se corta a estos minutos (en los demás, <see cref="EndPlayHardMinutes"/>).</summary>
        public float DecidedEndPlayMinutes = 1.5f;
        /// <summary>Metros de tolerancia del juez de línea: en la duda, no hay fuera de juego.</summary>
        public float OffsideTolerance = 0.35f;
        /// <summary>Un adelantado le tapa la visión al arquero si está a menos de estos metros de la línea entre la pelota y él.</summary>
        public float OffsideViewWidth = 0.45f;
        /// <summary>... y a no más de estos metros del arquero: más lejos, el arquero lo ve venir igual.</summary>
        public float OffsideViewDistance = 7f;
        /// <summary>Un adelantado a menos de estos metros del arquero lo molesta aunque esté al costado.</summary>
        public float OffsideHinderDistance = 1f;
        /// <summary>Un adelantado a menos de estos metros de un rival le disputa la pelota.</summary>
        public float OffsideChallengeDistance = 1.3f;
        /// <summary>Espera antes de reanudar tras un fuera de juego (s).</summary>
        public float OffsideRestartDelay = 1f;
        /// <summary>Espera antes de ejecutar un saque (s): tiro libre y otros.</summary>
        public float RestartDelay = 1.4f;
        /// <summary>Espera antes de un saque lateral, para que los compañeros se acerquen (s).</summary>
        public float ThrowInDelay = 1.6f;
        /// <summary>Espera antes de un saque de arco, para que el equipo se abra (s).</summary>
        public float GoalKickDelay = 1.2f;
        /// <summary>
        /// Saque de arco con corte de escena si quedó desorden (después de un córner, casi siempre): los jugadores aparecen en su puesto y los rivales,
        /// afuera del área. En falso, vuelven trotando.
        /// </summary>
        public bool GoalKickCut = true;
        /// <summary>Con esta cantidad de rivales dentro del área, corte; con menos, se espera a que salgan.</summary>
        public int GoalKickCutRivals = 2;
        /// <summary>También hay corte si los jugadores están, en promedio, más lejos que esto de su puesto (m).</summary>
        public float GoalKickCutDistance = 12f;
        /// <summary>Pausa entre ese corte y el saque de la máquina (s).</summary>
        public float GoalKickCutDelay = 0.6f;
        /// <summary>
        /// Córner con corte de escena: cuando la pelota terminó de salir, el que patea y los del área aparecen en su lugar y el reloj del partido
        /// espera el saque. En falso, todos van trotando y el reloj corre.
        /// </summary>
        public bool CornerCut = true;
        /// <summary>Lo mismo con el tiro libre que se puede jugar al área (<see cref="TuningConfig.SetPieceBoxMaxDistance"/>), después de la protesta por la falta.</summary>
        public bool FreeKickCut = true;
        /// <summary>Pausa entre ese corte y el saque de un córner que patea la máquina (s): lo justo para ver cómo quedó el área. Sin corte, tiempo para que todos entren.</summary>
        public float CornerDelay = 0.8f;
        /// <summary>Córner de la persona: tras el corte se ignoran los botones durante este tiempo (s), más corto que cualquier reacción: venían apretados de la jugada anterior.</summary>
        public float CornerInputGrace = 0.2f;
        /// <summary>Ángulo máximo del saque del medio respecto del frente (grados): hacia delante o al costado.</summary>
        public float KickoffAimDeg = 100f;
        /// <summary>Ángulo máximo del lateral respecto de la perpendicular a la banda (grados): siempre hacia adentro.</summary>
        public float ThrowInAimDeg = 80f;
        /// <summary>
        /// Ángulo mínimo hacia adentro (grados desde la línea) con el que sale un lateral: sacar casi paralelo a la raya, con el error del que
        /// saca, dejaba la pelota afuera en el mismo instante y el árbitro se la daba al rival.
        /// </summary>
        public float ThrowInMinInwardDeg = 12f;
        /// <summary>Velocidad (m/s) con la que el que saca el lateral se acomoda junto a la raya si llegó un poco pasado.</summary>
        public float ThrowInSettleSpeed = 1.2f;
        /// <summary>Ángulo máximo del córner respecto de la diagonal hacia el campo (grados).</summary>
        public float CornerAimDeg = 45f;
        /// <summary>Ángulo máximo del saque de arco respecto del frente (grados).</summary>
        public float GoalKickAimDeg = 100f;
        /// <summary>Distancia de un centro de pelota parada con potencia mínima y máxima (m).</summary>
        public float SetPieceCrossMin = 12f;
        /// <summary>Distancia de un centro de pelota parada con potencia máxima (m).</summary>
        public float SetPieceCrossMax = 45f;
        /// <summary>Córner o tiro libre al área de la persona: metros antes y después del medio del área entre la carga mínima (primer palo) y la máxima (segundo).</summary>
        public float SetPieceCrossSpread = 5.5f;
        /// <summary>Córner o tiro libre al área de la persona: parte del error de un centro de jugada que le queda (la pelota está quieta).</summary>
        public float SetPieceCrossError = 0.5f;
        /// <summary>Córner o tiro libre al área: carga que se cuenta si se apuntó con el joystick y se tocó sin mantener.</summary>
        public float SetPieceCrossTap = 0.5f;
        /// <summary>Distancia de un pelotazo largo (botón TIRO en saques que no son tiro libre) con potencia mínima (m).</summary>
        public float SetPieceLongMin = 30f;
        /// <summary>Distancia de ese pelotazo con potencia máxima (m).</summary>
        public float SetPieceLongMax = 62f;
        /// <summary>Si la persona no saca en este tiempo, saca la IA por ella (s).</summary>
        public float HumanRestartTimeout = 8f;
        /// <summary>En un córner de la persona, un pase a un compañero a menos de esta distancia sale corto y raso (m).</summary>
        public float ShortCornerDistance = 14f;
        /// <summary>Espera antes del saque inicial (s).</summary>
        public float KickoffDelay = 1.2f;
        /// <summary>Pausa tras un gol en contra (s) y tiempo máximo que corre el reloj en cualquier festejo: uno más largo no le quita tiempo al partido.</summary>
        public float GoalPauseDuration = 6f;
        /// <summary>Tiempo máximo que se espera a que el ejecutor llegue al balón (s).</summary>
        public float TakerTimeout = 1.2f;
        /// <summary>Tiro libre: tiempo máximo extra que se espera a que la barrera esté armada y nadie estorbe junto al balón (s).</summary>
        public float SetUpMaxWait = 4f;
        /// <summary>Tiro libre: un integrante de la barrera cuenta como ubicado a esta distancia de su lugar (m).</summary>
        public float WallReadyTolerance = 1.2f;
        /// <summary>Tiro libre: los compañeros del que patea se quedan al menos a esta distancia del balón para no desviarlo (m).</summary>
        public float SetUpClearDistance = 2.5f;
        /// <summary>Tiempo del gesto del arquero al sacar de arco antes de soltar el balón (s): se ve cómo se prepara y patea (como el saque de banda).</summary>
        public float GoalKickReleaseDelay = 0.73f;
        /// <summary>Saque de arco de un jugador de campo, córner y tiro libre: tiempo entre que arranca el gesto y el contacto del pie con el balón (s); coincide con el clip de patada.</summary>
        public float KickReleaseDelay = 0.33f;
        /// <summary>Disparos por equipo de la primera fase de la tanda de penales.</summary>
        public int ShootoutKicks = 5;
        /// <summary>Pausa tras un penal convertido en la tanda (s).</summary>
        public float ShootoutGoalPause = 2.5f;
        /// <summary>Pausa tras un penal errado o atajado en la tanda (s).</summary>
        public float ShootoutMissPause = 1.5f;
        /// <summary>Segundos máximos que un penal de la tanda puede seguir sin resolverse (palo y rebotes) antes de darlo por errado.</summary>
        public float ShootoutKickSeconds = 6f;
        /// <summary>Segundos de simulación que el balón sigue su camino tras salir por la línea (saque de banda, de arco o córner) antes de ponerse en su sitio; un toque lo salta.</summary>
        public float BallOutLinger = 1.0f;
        /// <summary>Velocidad (m/s) por debajo de la cual el balón que salió ya se puso en su sitio sin esperar más.</summary>
        public float BallOutLingerMinSpeed = 0.6f;
        /// <summary>Máximo que se espera en un córner corto a que el compañero llegue cerca del banderín (s).</summary>
        public float ShortCornerMaxWait = 2.5f;
        /// <summary>Segundos antes de poder sacar en los que la máquina decide a quién se la da, para llegar a la pelota por el lado correcto.</summary>
        public float TakerDecideAhead = 0.9f;
        /// <summary>Si el que la iba a recibir quedó más cerca de la pelota que esto (m), el pateador busca a otro.</summary>
        public float TakerMateMinDistance = 4f;
        /// <summary>Veces que la máquina cambia de idea si le tapan el pase mientras se acomoda; después saca igual.</summary>
        public int TakerSecondThoughts = 2;
        /// <summary>Distancia (m) a la que el que saca rodea la pelota para ponerse detrás de ella.</summary>
        public float TakerBallClearance = 0.7f;
        /// <summary>Velocidad (m/s) con la que da la vuelta a la pelota, siempre mirándola, hasta quedar detrás.</summary>
        public float TakerSettleSpeed = 3.4f;
        /// <summary>A esta distancia de su lugar detrás de la pelota ya puede patear (m).</summary>
        public float TakerSettleTolerance = 0.12f;
        /// <summary>Y de frente a la pelota con este margen (rad).</summary>
        public float TakerSettleAngle = 0.25f;
        /// <summary>Distancia al balón a la que se considera que el ejecutor ya está listo (m).</summary>
        public float TakerReach = 2.2f;
        /// <summary>El ejecutante se da vuelta hacia donde va a patear a esta velocidad (rad/s) antes de sacar.</summary>
        public float TakerTurnRate = 7f;
        /// <summary>Se considera de frente al balón si le faltan menos que esto (rad).</summary>
        public float TakerFaceTolerance = 0.5f;
        /// <summary>Tiempo máximo que se espera a que el ejecutante termine de girar (s).</summary>
        public float TakerFaceTimeout = 1.2f;
        /// <summary>Saque de banda: tiempo entre que arranca el gesto con las manos y que el balón sale (s); coincide con la animación.</summary>
        public float ThrowInReleaseDelay = 0.42f;
        /// <summary>Saque de banda: distancia al punto del saque a la que el que saca está listo (m); más chica que la de los otros saques, para sacar desde la línea.</summary>
        public float ThrowInReach = 0.6f;
        /// <summary>Saque de banda: cuánto afuera de la línea se para el que saca (m).</summary>
        public float ThrowInStandOutside = 0.35f;
        /// <summary>Distancia mínima del rival en saques.</summary>
        public float SetPieceDistance = 9.15f;
        /// <summary>Duración de una barrida (s).</summary>
        public float SlideDuration = 0.55f;
        /// <summary>Velocidad inicial de la barrida (m/s).</summary>
        public float SlideSpeed = 7.5f;
        /// <summary>Frenada durante la barrida (m/s²).</summary>
        public float SlideDeceleration = 9f;
        /// <summary>Alcance de la barrida (m); mayor que el de la entrada de pie.</summary>
        public float SlideReach = 1.8f;
        /// <summary>Tiempo en el suelo tras la barrida (s).</summary>
        public float SlideRecovery = 0.6f;
        /// <summary>Ángulo de salida del balón en un saque de banda (grados).</summary>
        public float ThrowInLoftDeg = 28f;
        /// <summary>Altura a la que el balón de un lateral le llega al compañero (m): al pie o a la rodilla.</summary>
        public float ThrowInArrivalHeight = 0.4f;
        /// <summary>Altura desde la que sale el balón en un saque de banda (metros): por encima de la cabeza.</summary>
        public float ThrowInReleaseHeight = 2f;
        /// <summary>Probabilidad extra de ganar el balón con una barrida.</summary>
        public float SlideWinBonus = 0.15f;
        /// <summary>Multiplicador de la probabilidad de falta de una barrida.</summary>
        public float SlideFoulMultiplier = 2f;
        /// <summary>Multiplicador de falta si la entrada es por detrás.</summary>
        public float BehindFoulMultiplier = 1.5f;
        /// <summary>Velocidad con la que sale el balón tras una barrida que lo toca (m/s).</summary>
        public float SlideKnockSpeed = 6f;
        /// <summary>Alcance de una entrada.</summary>
        public float TackleRange = 1.3f;
        /// <summary>Tiempo entre entradas de un mismo jugador (s).</summary>
        public float TackleCooldown = 1.0f;
        /// <summary>Tiempo entre entradas del jugador que controla la persona (s): más corto para que presionar responda.</summary>
        public float HumanTackleCooldown = 0.8f;
        /// <summary>Probabilidad extra de ganar el balón en las entradas de la persona (ayuda de control táctil).</summary>
        public float HumanTackleBonus = 0.17f;
        /// <summary>Alcance de la entrada de la persona (m): algo mayor que el de la IA, porque con el joystick y la cámara cuesta más acertar la distancia.</summary>
        public float HumanTackleRange = 1.4f;
        /// <summary>Probabilidad base de ganar el balón en una entrada.</summary>
        public float TackleWinBase = 0.28f;
        /// <summary>Peso de la diferencia Tackling − Dribbling en la entrada.</summary>
        public float TackleSkillWeight = 0.5f;
        /// <summary>Probabilidad extra (±) según si el defensor mira al poseedor (+1) o le da la espalda (−1).</summary>
        public float TackleFacingWeight = 0.12f;
        /// <summary>Probabilidad extra (±) según si el defensor está delante del poseedor (+1) o lo persigue por detrás (−1).</summary>
        public float TackleFrontWeight = 0.08f;
        /// <summary>Probabilidad que resta un recorte recién hecho por el poseedor (con regate máximo).</summary>
        public float CutEvadeBonus = 0.25f;
        /// <summary>Tiempo durante el que un recorte deja atrás al defensor (s).</summary>
        public float CutWindow = 0.4f;
        /// <summary>Giro mínimo dentro de un intervalo de muestreo para contar como recorte (grados).</summary>
        public float CutAngleDeg = 40f;
        /// <summary>Intervalo con el que se mide el giro del poseedor (s).</summary>
        public float CutSampleInterval = 0.25f;
        /// <summary>Velocidad mínima del poseedor para que un giro cuente como recorte (m/s).</summary>
        public float CutMinSpeed = 2.5f;
        /// <summary>Por debajo de este valor de "frente" la entrada se considera por detrás.</summary>
        public float BehindThreshold = -0.3f;
        /// <summary>A partir de este valor de "frente" (y de orientación del defensor) la entrada se considera de frente.</summary>
        public float FrontThreshold = 0.5f;
        /// <summary>Multiplicador de falta de una entrada de pie de frente y mirando al poseedor (la entrada limpia).</summary>
        public float FrontTackleFoulMultiplier = 0.5f;
        /// <summary>Multiplicador de falta de una entrada de pie por detrás.</summary>
        public float StandingBehindFoulMultiplier = 1.3f;
        /// <summary>Hasta qué distancia una entrada de pie puede tocar al rival (m): más lejos es una entrada al aire, no una falta.</summary>
        public float FoulContact = 1.3f;
        /// <summary>Cuánto tiene que estar mirando al rival el que entra para poder hacerle falta (coseno).</summary>
        public float FoulFacing = 0.3f;
        /// <summary>Multiplicador de falta en las entradas de la persona: con el joystick cuesta más medirlas.</summary>
        public float HumanFoulScale = 0.189f;
        /// <summary>Probabilidad base de falta en una entrada.</summary>
        public float FoulBase = 0.38f;
        /// <summary>Cambios máximos por equipo (reglamento: 5).</summary>
        public int MaxSubstitutions = 5;
        /// <summary>Ventanas de cambios durante el juego (reglamento: 3; los del entretiempo no cuentan).</summary>
        public int MaxSubstitutionWindows = 3;
        /// <summary>Minuto desde el que la IA hace cambios para refrescar a los cansados.</summary>
        public float AiSubstitutionMinute = 58f;
        /// <summary>La IA cambia a un jugador cuya resistencia baje de este valor.</summary>
        public float AiSubstitutionStamina = 0.6f;
        /// <summary>Minuto desde el que la IA rota jugadores aunque nadie esté agotado (como un técnico real).</summary>
        public float AiRotationMinute = 65f;
        /// <summary>Cambios por rotación de un equipo que va ganando (los más cansados primero).</summary>
        public int AiRotationSubstitutions = 3;
        /// <summary>Cambios por rotación de un equipo que va empatando.</summary>
        public int AiRotationSubstitutionsDrawing = 4;
        /// <summary>Cambios por rotación de un equipo que va perdiendo.</summary>
        public int AiRotationSubstitutionsLosing = 5;
        /// <summary>Minutos de partido mínimos entre dos cambios de rotación de la IA (los reparte en el tiempo).</summary>
        public float AiSubstitutionSpacing = 5f;
        /// <summary>Desde este minuto, el que pierde mete atacantes por defensores.</summary>
        public float AiChaseMinute = 68f;
        /// <summary>Desde este minuto, el que gana mete defensores por atacantes.</summary>
        public float AiProtectMinute = 78f;
        /// <summary>Se aplica la regla del fuera de juego (no existe en el fútbol sala).</summary>
        public bool Offside = true;
        /// <summary>Distancia máxima a portería para tirar una falta directa.</summary>
        public float FreeKickDirectMaxDistance = 30f;
    }

    /// <summary>Parámetros de la inteligencia artificial de los jugadores.</summary>
    [Serializable]
    public sealed class AiConfig
    {
        /// <summary>Intervalo entre decisiones de movimiento sin balón (s).</summary>
        public float DecisionInterval = 0.18f;
        /// <summary>Intervalo entre decisiones del jugador con balón (s).</summary>
        public float OwnerDecisionInterval = 0.16f;

        /// <summary>Zona de disparo: dentro de esta distancia al arco la IA prioriza patear sobre regatear (m).</summary>
        public float ShootZoneDistance = 28f;
        /// <summary>Un tiro tiene línea limpia si ningún jugador de campo rival está a menos de esta distancia del trayecto (m).</summary>
        public float ShotLaneClearance = 1.2f;
        /// <summary>En la zona de disparo, con un rival a menos de esta distancia, la IA patea antes de perder el balón (m).</summary>
        public float ShotPressureDistance = 2f;
        /// <summary>Tiempo máximo con el balón dentro del área rival antes de forzar el disparo (s).</summary>
        public float MaxBoxSeconds = 1.5f;
        /// <summary>Probabilidad de gol mínima para patear por las reglas de la zona (evita tirar desde un ángulo imposible).</summary>
        public float ZoneShotMinXg = 0.02f;
        /// <summary>Probabilidad de gol mínima para el disparo forzado por tiempo en el área (solo descarta ángulos nulos).</summary>
        public float StallShotMinXg = 0.004f;
        /// <summary>Fuerza del tiro de la IA a quemarropa; crece hasta 1 en el límite de la zona de disparo.</summary>
        public float ShotPowerClose = 0.7f;

        /// <summary>Distancia máxima a portería para considerar un tiro (m).</summary>
        public float ShootMaxRange = 34f;
        /// <summary>Escala de la probabilidad de gol esperada.</summary>
        public float XgScale = 1.0f;
        /// <summary>Distancia a la que la probabilidad cae a 1/e (m).</summary>
        public float XgDecay = 6f;
        /// <summary>Valor de la posesión tras un tiro fallado.</summary>
        public float ShotMissValue = 0.08f;
        /// <summary>Multiplicador de las ganas de tirar (juego de fútbol: más tiros que en la realidad por menos tiempo de partido).</summary>
        public float ShotEagerness = 10f;

        /// <summary>Valor mínimo de tener el balón en cualquier punto.</summary>
        public float ThreatBase = 0.04f;
        /// <summary>Valor adicional de tener el balón junto a la portería rival.</summary>
        public float ThreatScale = 1.1f;
        /// <summary>Exponente del avance hacia la portería rival.</summary>
        public float ThreatExponent = 3f;
        /// <summary>Pérdida de valor por estar en las bandas.</summary>
        public float ThreatCentralityLoss = 0.5f;
        /// <summary>Peso de perder el balón (valor de la posesión rival en ese punto).</summary>
        public float LossWeight = 0.8f;
        /// <summary>Premio de utilidad a pasarle a un compañero solo (sin rival cerca de donde recibe): se reparte entre los pases, centrado en el promedio, según qué tan libre está cada uno.</summary>
        public float FreeTeammateWeight = 0.08f;
        /// <summary>Distancia (m) al rival más cercano desde la que un compañero cuenta como totalmente libre para <see cref="FreeTeammateWeight"/>.</summary>
        public float FreeTeammateRange = 8f;

        /// <summary>Probabilidad base de pase con Passing = 1.</summary>
        public float PassBase = 0.55f;
        /// <summary>Aumento de esa probabilidad hasta Passing = 100.</summary>
        public float PassSkillSpread = 0.40f;
        /// <summary>Distancia de referencia para el descenso de acierto (m).</summary>
        public float PassDistanceScale = 34f;
        /// <summary>Margen de tiempo (s) del que dispone el balón sobre el rival más rápido en llegar al carril para considerarlo limpio.</summary>
        public float PassLaneSlackRange = 0.8f;
        /// <summary>Alcance con el que un rival corta un pase al llegar al carril (m).</summary>
        public float InterceptReach = 0.9f;
        /// <summary>Fracción de su velocidad punta con la que se supone que corre un rival a cortar un pase.</summary>
        public float InterceptRunFactor = 0.85f;
        /// <summary>Tiempo de reacción que se concede a un rival al cortar un pase (s).</summary>
        public float InterceptReaction = 0.15f;
        /// <summary>Un rival a esta distancia del carril o menos bloquea el pase sin necesidad de reaccionar (m).</summary>
        public float BlockReach = 0.8f;
        /// <summary>Distancia mínima de un pase (m).</summary>
        public float PassMinDistance = 4f;
        /// <summary>Distancia máxima de un pase (m).</summary>
        public float PassMaxDistance = 45f;
        /// <summary>Velocidad con la que el balón llega al receptor (m/s).</summary>
        public float PassArrivalSpeed = 8.3f;
        /// <summary>Velocidad mínima de un pase raso (m/s).</summary>
        public float PassMinSpeed = 8f;
        /// <summary>Velocidad máxima de un pase raso (m/s).</summary>
        public float PassMaxSpeed = 26f;
        /// <summary>Error angular típico de un pase con Passing = 1 (grados).</summary>
        public float PassAngleErrorDeg = 3.6f;
        /// <summary>Error relativo de velocidad de un pase.</summary>
        public float PassSpeedError = 0.04f;
        /// <summary>Segundos por delante del receptor a los que se apunta el pase.</summary>
        public float PassLeadTime = 0.5f;
        /// <summary>Tope (s) de la anticipación del pase a un receptor que corre (el piso es <see cref="PassLeadTime"/>): en pases largos el balón tarda más y hay que apuntar más adelante.</summary>
        public float PassLeadMax = 1.0f;
        /// <summary>Segundos extra de anticipación por cada metro de pase más allá de <see cref="PassLeadFreeDistance"/> (el receptor también corre hacia el balón, por eso es mucho menos que el tiempo de vuelo).</summary>
        public float PassLeadPerMetre = 0.015f;
        /// <summary>Hasta esta distancia (m) la anticipación es la de siempre (<see cref="PassLeadTime"/>).</summary>
        public float PassLeadFreeDistance = 15f;
        /// <summary>Distancia a partir de la cual un pase sale por alto (m).</summary>
        public float LobPassDistance = 34f;
        /// <summary>Ángulo de salida de un pase por alto (grados).</summary>
        public float LobLoftDeg = 32f;

        /// <summary>Velocidad mínima de un tiro (m/s).</summary>
        public float ShotSpeedMin = 20f;
        /// <summary>Velocidad máxima de un tiro (m/s).</summary>
        public float ShotSpeedMax = 31f;
        /// <summary>Error angular típico de un tiro con Shooting = 1 (grados).</summary>
        public float ShotAngleErrorDeg = 2.6f;
        /// <summary>Cuánto empeora la puntería de un pase o remate si el jugador mira para otro lado (fracción extra de error con el cuerpo de espaldas al destino).</summary>
        public float KickTurnError = 0.6f;
        /// <summary>Error típico de la elevación (grados).</summary>
        public float ShotLoftErrorDeg = 3f;
        /// <summary>Margen respecto al poste al apuntar a una esquina (m).</summary>
        public float ShotCornerMargin = 0.8f;
        /// <summary>Giro máximo que se da a un tiro con efecto (rad/s).</summary>
        public float ShotMaxSpin = 40f;

        /// <summary>Ángulo de salida de un centro (grados).</summary>
        public float CrossLoftDeg = 36f;
        /// <summary>Dispersión del punto de destino de un centro (m).</summary>
        public float CrossTargetSpread = 4f;
        /// <summary>Probabilidad base de que un centro llegue a un compañero.</summary>
        public float CrossBase = 0.30f;
        /// <summary>Valor de un centro que llega al área.</summary>
        public float CrossBoxValue = 0.09f;
        /// <summary>Distancia a la banda a partir de la cual se considera centrar (m).</summary>
        public float CrossWideDistance = 14f;
        /// <summary>Progreso mínimo (0..1) desde el que se considera centrar.</summary>
        public float CrossMinProgress = 0.72f;

        /// <summary>Probabilidad base de regate con Dribbling = 1.</summary>
        public float DribbleBase = 0.20f;
        /// <summary>Avance del balón (0 = su arco, 1 = el rival) desde el que el poseedor busca entrar al área conduciendo (último tercio).</summary>
        public float FinalThirdProgress = 0.66f;
        /// <summary>Multiplica <see cref="DribbleBase"/> en el último tercio: sin esto, un equipo que pasa mucho no se anima a meterse en el área y tira de lejos.</summary>
        public float FinalThirdDribbleScale = 3f;
        /// <summary>Aumento de esa probabilidad hasta Dribbling = 100.</summary>
        public float DribbleSkillSpread = 0.50f;
        /// <summary>Distancia a la que se evalúa la conducción (m).</summary>
        public float DribbleLookahead = 6f;
        /// <summary>Distancia al rival más cercano a partir de la cual la conducción es segura (m).</summary>
        public float DribbleSafeDistance = 7f;

        /// <summary>Ruido de la utilidad con Decisions = 1 (se multiplica por la dificultad).</summary>
        public float DecisionNoise = 0.04f;
        /// <summary>Ventaja de mantener el balón conduciendo frente a pasar en igualdad de utilidad.</summary>
        public float DribbleBias = 0.002f;
        /// <summary>Castigo (en utilidad) por girar medio vuelta para conducir o proteger el balón: evita que el poseedor zigzaguee y dé vueltas al recibir.</summary>
        public float TurnPenalty = 0f;
        /// <summary>Decisiones seguidas en las que el poseedor mantiene el rumbo elegido al conducir o proteger el balón (solo un pase o un tiro lo interrumpen).</summary>
        public int OwnerCommitDecisions = 2;
        /// <summary>Distancia del rival más cercano que obliga a despejar dentro del área propia (m).</summary>
        public float ClearancePressure = 4f;

        /// <summary>Distancia ideal de un jugador de apoyo al que tiene el balón (m).</summary>
        public float SupportDistance = 11f;
        /// <summary>Jugadores que ofrecen apoyo al poseedor.</summary>
        public int SupportCount = 3;
        /// <summary>Puntos candidatos evaluados para desmarcarse.</summary>
        public int SupportCandidates = 6;
        /// <summary>Radio de los puntos candidatos alrededor del ancla (m).</summary>
        public float SupportSearchRadius = 8f;
        /// <summary>Metros habilitado que se queda un delantero de la IA respecto de la línea del fuera de juego (negativo: se para detrás de la defensa).</summary>
        public float OffsideMargin = 0f;
        /// <summary>
        /// Lo mismo para los compañeros de la persona: se quedan estos metros habilitados. La persona no elige cuándo corre cada uno, así que un
        /// offside tiene que ser por su pase tardío, no porque un compañero se quedó parado adelantado.
        /// </summary>
        public float HumanTeamOffsideMargin = 0.6f;
        /// <summary>Distancia a la que un delantero se adelanta a su ancla para desmarcarse (m).</summary>
        public float RunAhead = 10f;

        /// <summary>Línea defensiva: peso con el que cada defensor se alinea con la línea común (0 = solo su ancla).</summary>
        public float DefLineWeight = 0.7f;
        /// <summary>Línea defensiva: metros que se retrasa el lado contrario al balón (coberturas escalonadas).</summary>
        public float DefLineStagger = 4f;
        /// <summary>Línea defensiva: metros que sube la línea cuando el poseedor está presionado.</summary>
        public float DefLineStepUp = 5f;
        /// <summary>Instrucción «trampa del offside»: metros extra que sube la línea defensiva.</summary>
        public float OffsideTrapStep = 4f;
        /// <summary>Ritmo: cuánto cambia el intervalo de decisión del poseedor entre el ritmo mínimo y el máximo (fracción).</summary>
        public float TempoSpan = 0.35f;
        /// <summary>Utilidad que pierden conducir y retener el balón con ritmo máximo (y ganan con ritmo mínimo): a más ritmo, antes se suelta.</summary>
        public float TempoCarryCost = 0.03f;
        /// <summary>Lado de ataque: premio de utilidad de un pase por el lado preferido (por cada unidad de foco).</summary>
        public float FocusWeight = 0.05f;
        /// <summary>Cuánto pesa en un pase que la formación juegue por afuera o por adentro.</summary>
        public float WingPlayWeight = 0.03f;
        /// <summary>Contraataque: segundos que dura tras recuperar el balón.</summary>
        public float CounterSeconds = 6f;
        /// <summary>Contraataque: juego directo extra mientras dura.</summary>
        public float CounterDirectness = 0.25f;
        /// <summary>Línea defensiva: metros que baja la línea cuando el poseedor tiene tiempo y espacio.</summary>
        public float DefLineDrop = 3f;
        /// <summary>Línea defensiva: distancia mínima por detrás del balón a la que se queda la línea (m).</summary>
        public float DefLineBallMargin = 9f;
        /// <summary>Línea defensiva: fracción del ancho de campo (desde el balón) que se escalona por completo.</summary>
        public float DefLineStaggerSpan = 0.5f;

        /// <summary>Radio en el que un defensor marca a un rival (m).</summary>
        public float MarkRadius = 11f;
        /// <summary>Distancia a la que se sitúa el marcador respecto al rival, hacia su portería (m).</summary>
        public float MarkDistance = 2f;
        /// <summary>Peso del marcaje frente a la posición de formación.</summary>
        public float MarkBlend = 0.45f;
        /// <summary>Lo mismo para una marca personal pedida por el DT: casi pegado al rival.</summary>
        public float ManMarkBlend = 0.9f;
        /// <summary>Distancia (m) a la que el de la marca personal sale a presionar a su hombre cuando recibe.</summary>
        public float ManMarkPressDistance = 14f;
        /// <summary>Distancia (m) a su marca personal por encima de la cual vuelve a ella a toda velocidad.</summary>
        public float ManMarkSprintDistance = 6f;
        /// <summary>Marcaje: cuánto se arrima el marcador a la línea de pase entre su rival y el poseedor (0 = solo del lado del arco, 1 = justo en la línea de pase) cuando su rival está pegado al balón.</summary>
        public float MarkLaneShare = 0.5f;
        /// <summary>Marcaje: distancia (m) del rival al balón a partir de la cual el marcador ya no cierra la línea de pase (el efecto baja linealmente hasta ahí).</summary>
        public float MarkLaneRange = 30f;
        /// <summary>Córner de la IA sin jugada elegida: probabilidad de sacarlo corto; el resto se reparte entre palo cercano, palo lejano y punto penal.</summary>
        public float CornerShortChance = 0.15f;
        /// <summary>Distancia a la que se activa la presión con presión media (m).</summary>
        public float PressTrigger = 17f;
        /// <summary>Contrapresión: segundos tras perder el balón en que el equipo presiona de inmediato con dos jugadores.</summary>
        public float CounterPressSeconds = 3.5f;
        /// <summary>Contrapresión: cuánto se agranda la distancia de presión mientras dura (multiplicador).</summary>
        public float CounterPressTriggerScale = 1.6f;
        /// <summary>Distancia a la que el que presiona corre a máxima velocidad (m).</summary>
        public float PressSprintDistance = 9f;
        /// <summary>Distancia a la que el que presiona se planta entre el poseedor y su portería para contenerlo (m).</summary>
        public float ContainDistance = 2.0f;
        /// <summary>Distancia al poseedor desde la que el que contiene puede lanzarse a entrar (m).</summary>
        public float TackleEngageDistance = 2.6f;
        /// <summary>Probabilidad mínima de ganar el balón para que la IA entre (con presión media).</summary>
        public float TackleChanceThreshold = 0.34f;
        /// <summary>Cuánto baja ese umbral un equipo de presión máxima (y sube uno de presión mínima).</summary>
        public float TackleThresholdPressSpread = 0.10f;
        /// <summary>Distancia por detrás del que presiona a la que se sitúa el compañero que cubre (m).</summary>
        public float CoverDepth = 8f;
        /// <summary>Distancia máxima de un defensor al punto de cobertura para asignarle esa tarea (m).</summary>
        public float CoverRadius = 18f;

        /// <summary>Sin arquero (potrero): distancia mínima del cierre a su línea de gol al tapar el arco (m).</summary>
        public float GoalCoverMinDepth = 1.2f;
        /// <summary>Sin arquero: distancia máxima del cierre a su línea de gol (m).</summary>
        public float GoalCoverMaxDepth = 5f;
        /// <summary>Sin arquero: fracción de la distancia balón-arco a la que se adelanta el cierre.</summary>
        public float GoalCoverShare = 0.35f;

        /// <summary>Cambio de la altura de la línea por cada paso de mentalidad.</summary>
        public float MentalityLineStep = 0.12f;
        /// <summary>Cambio del riesgo por cada paso de mentalidad.</summary>
        public float MentalityRiskStep = 0.10f;
        /// <summary>Cambio del juego directo por cada paso de mentalidad.</summary>
        public float MentalityDirectnessStep = 0.10f;
        /// <summary>Cambio de la intensidad de presión por cada paso de presión.</summary>
        public float PressLevelStep = 0.30f;
        /// <summary>Minuto desde el que la IA adapta su táctica al marcador.</summary>
        public float AdaptStartMinute = 60f;
        /// <summary>Minuto desde el que la IA toma medidas extremas (todo al ataque o cerrar el partido).</summary>
        public float AdaptLateMinute = 80f;
        /// <summary>Cada cuántos segundos reales revisa la IA su táctica.</summary>
        public float AdaptInterval = 3f;
        /// <summary>Avance del balón (0..1) desde el que un ataque cuenta para saber por dónde ataca un equipo.</summary>
        public float AttackZoneFrom = 0.62f;
        /// <summary>Qué tan abierta (0 = centro, 1 = línea de banda) empieza una banda para esa cuenta.</summary>
        public float AttackZoneWing = 0.33f;
        /// <summary>Parte de los ataques recientes de la persona por una misma banda con la que la IA la refuerza.</summary>
        public float WingGuardOn = 0.55f;
        /// <summary>Parte con la que deja de reforzarla.</summary>
        public float WingGuardOff = 0.35f;
        /// <summary>Segundos reales de ataque recientes que necesita para sacar conclusiones.</summary>
        public float WingGuardMinSeconds = 14f;
        /// <summary>Cuánto pesan los ataques anteriores en cada revisión (1 = no olvida nada).</summary>
        public float WingGuardMemory = 0.985f;
        /// <summary>Metros que corre su bloque hacia esa banda al defender (la otra queda más libre).</summary>
        public float WingGuardShift = 5f;
        /// <summary>Jugadores por equipo desde los que la IA se fija en las bandas (en el 3 contra 3 no tiene sentido).</summary>
        public int WingGuardMinPlayers = 8;

        /// <summary>Ventaja base de mantener el balón (esperar un desmarque) frente a jugarlo.</summary>
        public float HoldBias = 0.002f;
        /// <summary>Ventaja extra de mantener el balón de un equipo de posesión (Directness 0) respecto a uno directo (±).</summary>
        public float HoldStyleWeight = 0.012f;
        /// <summary>Distancia al rival más cercano a partir de la cual mantener el balón es seguro (m).</summary>
        public float HoldSafeDistance = 6f;
        /// <summary>Tiempo máximo seguido que la IA mantiene el balón sin jugarlo (s).</summary>
        public float HoldMaxTime = 1.5f;
        /// <summary>Distancia a la que se aleja del rival más cercano mientras protege el balón (m).</summary>
        public float HoldStep = 1.5f;

        /// <summary>Cuánto se desplaza el bloque hacia el balón (fracción del campo por cada fracción de posición del balón).</summary>
        public float BallShiftX = 0.35f;
        /// <summary>Cuánto se desplaza el bloque lateralmente hacia el balón (0..1).</summary>
        public float BallShiftY = 0.15f;
        /// <summary>Avance del bloque cuando el equipo tiene el balón (fracción del campo).</summary>
        public float PossessionAdvance = 0.12f;
        /// <summary>Retroceso del bloque cuando el equipo no tiene el balón (fracción del campo).</summary>
        public float DefendRetreat = 0.06f;
        /// <summary>Efecto de la altura de la línea del estilo sobre el bloque (fracción del campo).</summary>
        public float LineHeightEffect = 0.25f;
        /// <summary>Reducción de la distancia entre líneas con alta compactación.</summary>
        public float CompactnessEffect = 0.18f;

        /// <summary>Separación lateral entre los espacios que evalúa un delantero para desmarcarse (m).</summary>
        public float RunWidth = 8f;
        /// <summary>Preferencia por desmarcarse en línea recta frente a abrirse (m de espacio equivalentes).</summary>
        public float RunStraightBias = 1.5f;
        /// <summary>El arquero sale a achicar si un rival con balón está a esta distancia de su portería o menos (m).</summary>
        public float KeeperRushDistance = 15f;
        /// <summary>Distancia al poseedor a la que el arquero se planta al achicar (m).</summary>
        public float KeeperRushStop = 1.5f;
        /// <summary>Velocidad del rival (m/s) desde la que cuenta hacia dónde corre: si se aleja del arco, el arquero deja de salir y vuelve.</summary>
        public float KeeperGiveUpSpeed = 1.5f;
        /// <summary>Coseno del ángulo entre la carrera del rival y el arco por debajo del cual «se aleja» (0 = corre de costado, −1 = de espaldas al arco).</summary>
        public float KeeperGiveUpFacing = -0.2f;
        /// <summary>Margen con el que un defensor cuenta como "entre el poseedor y la portería" (m).</summary>
        public float KeeperRushLaneWidth = 2.5f;

        /// <summary>Profundidad mínima del portero respecto a la línea de gol (m).</summary>
        public float KeeperMinDepth = 1.0f;
        /// <summary>Profundidad máxima del portero respecto a la línea de gol (m).</summary>
        public float KeeperMaxDepth = 2.6f;
        /// <summary>Cuánto se adelanta el portero por cada metro de distancia del balón.</summary>
        public float KeeperDepthPerMeter = 0.08f;
        /// <summary>Lo menos que se separa de la línea aunque la pelota esté sobre el fondo (córner, desborde) (m) (D-365).</summary>
        public float KeeperLineDepth = 1.2f;
        /// <summary>Con la pelota al costado, cuánto hacia adentro del palo se para como mucho (m).</summary>
        public float KeeperPostInset = 0.9f;
        /// <summary>Pelota sobre el fondo hasta esta distancia del arco: todavía pueden patear y tapa su palo (m).</summary>
        public float KeeperPostRange = 10f;
        /// <summary>Desde esta distancia, de costado ya no hay tiro sino centro (córner): espera cerca del medio del arco (m).</summary>
        public float KeeperCentreRange = 26f;
        /// <summary>Esperando el centro, qué parte se corre hacia el lado de la pelota.</summary>
        public float KeeperCentreShare = 0.15f;
        /// <summary>A más de esto (m) de donde tiene que esperar, el arquero vuelve a la carrera.</summary>
        public float KeeperHurryBack = 4f;
        /// <summary>Estilo del arquero: cuánto cambia su distancia al arco según su colocación (0,4 = de 0,6× a 1,4×).</summary>
        public float KeeperDepthStyle = 0.4f;
        /// <summary>Estilo del arquero: cuánto cambia la distancia desde la que sale a achicar según su colocación.</summary>
        public float KeeperRushStyle = 0.3f;

        /// <summary>Tiempo máximo de predicción del balón al buscar al interceptor (s).</summary>
        public float InterceptHorizon = 3f;
        /// <summary>Paso de la predicción del balón (s).</summary>
        public float InterceptStep = 0.1f;
        /// <summary>Segundos de ventaja que gana el receptor previsto de un pase al elegir interceptor.</summary>
        public float ReceiverBonus = 0.6f;
        /// <summary>Sin uso: el cambio de jugador es siempre manual (D-112). Se conserva para no romper archivos de balance viejos.</summary>
        public float SwitchHysteresis = 4.5f;
        /// <summary>Tiempo mínimo entre cambios automáticos de jugador (s).</summary>
        public float SwitchCooldown = 1.2f;

        /// <summary>Con la pelota en viaje, segundos que cada uno sigue con lo que estaba haciendo: antes, en cada pase todos soltaban su carrera, volvían a su puesto y arrancaban de nuevo al recibir un compañero.</summary>
        public float TaskMemory = 1.2f;
        /// <summary>Si un jugador sin balón ya está a menos de esta distancia de su posición, se queda quieto (m).</summary>
        public float HoldRadius = 3f;
        /// <summary>Por debajo de esta distancia a su posición un jugador sin balón camina en lugar de trotar (m).</summary>
        public float WalkDistance = 9f;
        /// <summary>Fracción de la velocidad punta al caminar.</summary>
        public float WalkFraction = 0.32f;
        /// <summary>Velocidad de giro de un jugador parado hacia el balón, como fracción de su giro normal.</summary>
        public float IdleTurnFactor = 0.25f;
        /// <summary>Diferencia de ángulo (rad) por debajo de la cual un jugador parado no gira hacia el balón.</summary>
        public float IdleTurnDeadZone = 0.6f;
    }

    /// <summary>Parámetros de un nivel de dificultad. La dificultad sube por mejor decisión y ejecución, nunca por ventajas físicas.</summary>
    [Serializable]
    public sealed class DifficultyProfile
    {
        /// <summary>Nombre del nivel.</summary>
        public string Name = "Professional";
        /// <summary>Multiplicador del tiempo de reacción de la IA (mayor = más lenta).</summary>
        public float ReactionScale = 1f;
        /// <summary>Multiplicador del error de pase de la IA.</summary>
        public float PassErrorScale = 1f;
        /// <summary>Multiplicador del error de tiro de la IA.</summary>
        public float ShotErrorScale = 1f;
        /// <summary>Multiplicador de la presión de la IA al rival.</summary>
        public float PressScale = 1f;
        /// <summary>Multiplicador del ruido en las decisiones de la IA (mayor = peores decisiones).</summary>
        public float DecisionNoiseScale = 1f;
        /// <summary>Multiplicador del error de las acciones del jugador humano (menor = más ayuda).</summary>
        public float PlayerErrorScale = 1f;
        /// <summary>Fuerza del auto-apuntado de pases del jugador humano (0..1).</summary>
        public float PassAssist = 0.6f;
        /// <summary>Qué tan bien defiende la IA al que encara: chance de sacarle la pelota a una persona y cuánto se cierran los demás (1 = Profesional).</summary>
        public float Duel = 1.12f;
        /// <summary>Cuánto suma a la chance de atajar del arquero de la IA ante el remate de una persona, que apunta mejor que la IA.</summary>
        public float KeeperSave = 0.25f;
        /// <summary>Multiplica la chance del equipo de una persona de sacarle la pelota a la IA (menor = la cuida mejor).</summary>
        public float LoseBall = 0.8f;
        /// <summary>Cuánto reacciona el rival de la persona a cómo viene el partido (<see cref="RivalConfig"/>): 0 = nada.</summary>
        public float Reaction = 1f;
        /// <summary>Parte de la diferencia de plantel que el rival de la persona compensa jugando mejor (técnica y cabeza; nunca velocidad, fuerza ni resistencia): 0 = nada.</summary>
        public float Rise;
        /// <summary>Lo que juega el rival de la persona por encima de sus atributos técnicos y mentales (0..1).</summary>
        public float Craft;

        /// <summary>Este nivel para los compañeros de una persona, con las ayudas (error propio y asistencia de pase) de otro.</summary>
        /// <param name="chosen">Nivel elegido por la persona.</param>
        internal DifficultyProfile WithHelpOf(DifficultyProfile chosen)
        {
            var copy = (DifficultyProfile)MemberwiseClone();
            copy.PlayerErrorScale = chosen.PlayerErrorScale;
            copy.PassAssist = chosen.PassAssist;
            return copy;
        }
    }

    /// <summary>Parámetros del «momento» del partido (<see cref="MatchMomentum"/>): cuánto suma cada jugada y qué tan rápido se enfría.</summary>
    public sealed class MomentumConfig
    {
        /// <summary>Suma por un remate propio.</summary>
        public float Shot = 0.14f;
        /// <summary>Suma al equipo que atacaba cuando el arquero ataja.</summary>
        public float Save = 0.08f;
        /// <summary>Suma por un tiro en el palo o el travesaño.</summary>
        public float Woodwork = 0.12f;
        /// <summary>Suma por un córner a favor.</summary>
        public float Corner = 0.07f;
        /// <summary>Suma al equipo que mete un gol (y le quita lo mismo al rival).</summary>
        public float Goal = 0.45f;
        /// <summary>Resta al equipo que sufre una tarjeta roja y suma al rival.</summary>
        public float RedCard = 0.3f;
        /// <summary>Suma por segundo con el balón en campo rival (último tercio).</summary>
        public float FinalThirdPerSecond = 0.02f;
        /// <summary>Avance del balón (0 = su arco, 1 = el rival) desde el que cuenta como último tercio.</summary>
        public float FinalThirdProgress = 0.66f;
        /// <summary>Segundos que tarda en caer a la mitad el momento de un equipo sin nuevas jugadas.</summary>
        public float HalfLifeSeconds = 45f;
    }

    /// <summary>Variedad de remates en cancha de once: cuándo la IA se mete más, patea de lejos, busca el centro atrás, el rebote o la volea.</summary>
    [Serializable]
    public sealed class FinishingConfig
    {
        /// <summary>Jugadores por equipo desde los que valen estas reglas (el 3 contra 3 conserva las suyas).</summary>
        public int MinPlayers = 8;
        /// <summary>Desde esta distancia al arco o menos ya no se mete más: define (m).</summary>
        public float CloseRange = 10f;
        /// <summary>Metros libres hacia el arco que necesita para seguir en lugar de patear.</summary>
        public float DriveSpace = 5f;
        /// <summary>Ancho libre (m a cada lado) de ese camino.</summary>
        public float DriveLane = 1.4f;
        /// <summary>Probabilidad de seguir, en cada decisión con el camino libre.</summary>
        public float DriveChance = 0.9f;
        /// <summary>Media distancia: desde dónde (m).</summary>
        public float LongShotFrom = 18f;
        /// <summary>Media distancia: hasta dónde (m).</summary>
        public float LongShotTo = 30f;
        /// <summary>Media distancia: qué tan lejos del centro de la cancha se anima (m).</summary>
        public float LongShotHalfWidth = 14f;
        /// <summary>Media distancia: probabilidad por decisión de un jugador con Remate = 100 (baja con el cuadrado del atributo).</summary>
        public float LongShotChance = 0.16f;
        /// <summary>Desborde: distancia (m) a la línea de fondo desde la que se busca el centro atrás.</summary>
        public float CutbackDepth = 14f;
        /// <summary>Desborde: metros por afuera del palo.</summary>
        public float CutbackSide = 4f;
        /// <summary>Centro atrás: distancia máxima (m) al arco del que lo recibe.</summary>
        public float CutbackTargetRange = 16f;
        /// <summary>Centro atrás: metros por afuera de los palos en los que todavía vale el receptor.</summary>
        public float CutbackTargetMargin = 4f;
        /// <summary>Centro atrás: utilidad que suma el pase a un receptor libre.</summary>
        public float CutbackBonus = 0.45f;
        /// <summary>Centro atrás: distancia (m) del rival más cercano con la que el receptor está libre del todo.</summary>
        public float CutbackFreeRange = 3f;
        /// <summary>Avance del balón (0–1) desde el que los delanteros atacan el área cuando un compañero desborda.</summary>
        public float BoxRunProgress = 0.74f;
        /// <summary>Distancia (m) al arco desde la que un jugador llega al área.</summary>
        public float BoxRunRange = 30f;
        /// <summary>Cuántos llegan al área en un desborde.</summary>
        public int BoxRunners = 3;
        /// <summary>Cuántos van a buscar un rebote (además del que persigue el balón).</summary>
        public int ReboundRunners = 2;
        /// <summary>Segundos tras un remate en que se busca el rebote.</summary>
        public float ReboundSeconds = 2.5f;
        /// <summary>Llegada al primer palo: distancia a la línea (m).</summary>
        public float NearPostDepth = 6f;
        /// <summary>Llegada al segundo palo: distancia a la línea (m).</summary>
        public float FarPostDepth = 8f;
        /// <summary>Metros al costado del centro del arco de las llegadas a los palos.</summary>
        public float PostOffset = 3.5f;
        /// <summary>Metros por detrás del balón o de la línea a los que se frena el que llega, para no quedar en fuera de juego.</summary>
        public float OnsideMargin = 0.5f;
        /// <summary>Distancia (m) al arco desde la que la IA puede definir de primera.</summary>
        public float FirstTimeRange = 14f;
        /// <summary>Probabilidad de definir de primera al recibir ahí.</summary>
        public float FirstTimeChance = 0.6f;
        /// <summary>Volea: altura mínima del balón (m).</summary>
        public float VolleyMinHeight = 0.3f;
        /// <summary>Volea: altura máxima (más arriba se cabecea).</summary>
        public float VolleyMaxHeight = 1.2f;
        /// <summary>Volea: distancia (m) a la que se llega al balón.</summary>
        public float VolleyReach = 1.6f;
        /// <summary>Volea: distancia máxima al arco (m).</summary>
        public float VolleyRange = 22f;
        /// <summary>Volea: distancia máxima al centro de la cancha (m).</summary>
        public float VolleyHalfWidth = 14f;
        /// <summary>Volea: probabilidad de que la IA la intente con técnica media.</summary>
        public float VolleyChance = 0.9f;
        /// <summary>Volea: velocidad con Remate = 1 (m/s).</summary>
        public float VolleySpeedMin = 18f;
        /// <summary>Volea: velocidad con Remate = 100 (m/s).</summary>
        public float VolleySpeedMax = 30f;
        /// <summary>Volea: error de dirección (grados).</summary>
        public float VolleyAngleErrorDeg = 11f;
        /// <summary>Volea: error de la velocidad vertical (m/s).</summary>
        public float VolleyVerticalError = 2.2f;
        /// <summary>Volea: parte del error que quita una técnica perfecta.</summary>
        public float VolleyErrorSkill = 0.65f;
    }

    /// <summary>Localía: cuánto pesa la hinchada (con el estadio lleno; se escala con <see cref="MatchTeamSetup.HomeSupport"/>).</summary>
    [Serializable]
    public sealed class CrowdConfig
    {
        /// <summary>Parte del error de golpeo que le quita al local.</summary>
        public float HomeErrorStep = 0.14f;
        /// <summary>Error de golpeo que le suma al visitante (con serenidad media).</summary>
        public float AwayErrorStep = 0.2f;
        /// <summary>Probabilidad que suma en las entradas del local y resta en las del visitante.</summary>
        public float TackleStep = 0.05f;
        /// <summary>Cuánto más aprieta por cada nivel de rivalidad.</summary>
        public float RivalryStep = 0.15f;
    }

    /// <summary>Cuándo un final es especial (<see cref="MatchEnding"/>). No influye en el juego: solo en lo que se muestra después del pitazo.</summary>
    [Serializable]
    public sealed class EndingConfig
    {
        /// <summary>Un gol en estos últimos minutos (o en el agregado) es «sobre la hora».</summary>
        public float LateMinutes = 5f;
        /// <summary>Goles de desventaja que hay que remontar para que sea un partido dado vuelta.</summary>
        public int ComebackGoals = 2;
        /// <summary>Diferencia desde la que es una goleada.</summary>
        public int RoutGoals = 4;
        /// <summary>Rivalidad desde la que se vive como un clásico.</summary>
        public RivalryLevel ClassicFrom = RivalryLevel.Derby;
    }

    /// <summary>Últimos minutos: el que pierde manda a todos arriba y el que gana hace correr el reloj.</summary>
    [Serializable]
    public sealed class EndgameConfig
    {
        /// <summary>Minuto en que termina el tiempo reglamentario.</summary>
        public float RegularEnd = 90f;
        /// <summary>Minuto en que termina la prórroga.</summary>
        public float ExtraEnd = 120f;
        /// <summary>Minutos finales en los que el que pierde se vuelca del todo.</summary>
        public float ChaseMinutes = 8f;
        /// <summary>Goles de desventaja hasta los que todavía lo intenta.</summary>
        public int ChaseMaxDeficit = 2;
        /// <summary>Metros que adelanta todo el equipo que se vuelca (fracción del largo).</summary>
        public float ChaseAdvance = 0.08f;
        /// <summary>El que pierde saca más rápido: factor de la espera de cada saque.</summary>
        public float ChaseRestartFactor = 0.5f;
        /// <summary>Minutos finales en los que el que gana cuida el resultado.</summary>
        public float ProtectMinutes = 10f;
        /// <summary>Goles de ventaja hasta los que lo cuida.</summary>
        public int ProtectMaxLead = 2;
        /// <summary>Cuánto demora los saques el que cuida el resultado (0 = nada, 1 = como «perder tiempo»).</summary>
        public float ProtectTimeWasting = 0.8f;
        /// <summary>Utilidad extra de retener el balón cuidando el resultado.</summary>
        public float ProtectHoldBonus = 0.05f;
        /// <summary>Minutos finales en los que lleva el balón al banderín.</summary>
        public float CornerFlagMinutes = 4f;
        /// <summary>Avance del balón (0–1) desde el que busca el banderín.</summary>
        public float CornerFlagProgress = 0.72f;
        /// <summary>A esta distancia del arco o menos igual define (m).</summary>
        public float CornerFlagShootInside = 14f;
        /// <summary>Metros desde las líneas al lugar del banderín donde protege el balón.</summary>
        public float CornerFlagInset = 2.5f;
        /// <summary>Minutos finales en los que el arquero sube si pierde por uno.</summary>
        public float KeeperUpMinutes = 4f;
        /// <summary>Tope de espera (s) para que llegue el arquero antes de cobrar.</summary>
        public float KeeperUpMaxWait = 9f;
        /// <summary>Avance del balón (0–1) por debajo del cual el arquero que subió vuelve.</summary>
        public float KeeperUpMinProgress = 0.6f;
        /// <summary>Distancia (m) a su arco desde la que el arquero cuenta como un jugador de campo.</summary>
        public float KeeperAwayDistance = 28f;
        /// <summary>Distancia máxima (m) desde la que la IA patea a un arco vacío.</summary>
        public float EmptyNetRange = 55f;
        /// <summary>Minutos finales en los que el arquero que pierde espera más adelantado cuando su equipo ataca.</summary>
        public float SweeperMinutes = 5f;
        /// <summary>Metros desde su arco hasta donde se adelanta.</summary>
        public float SweeperDepth = 18f;
    }

    /// <summary>
    /// La atajada paso a paso (D-221): cuándo se lanza el arquero, dónde toca la pelota y cuánto tarda en levantarse. Las probabilidades de
    /// atajar están en <see cref="PlayerConfig"/>.
    /// </summary>
    [Serializable]
    public sealed class SaveConfig
    {
        /// <summary>Segundos antes de que la pelota llegue en que se lanza (o apenas reacciona, si el remate es de cerca).</summary>
        public float LaunchSeconds = 0.42f;
        /// <summary>Cuánto adelante del cuerpo (m) toca la pelota con las manos.</summary>
        public float HandsForward = 0.6f;
        /// <summary>A cuánto del cuerpo (m, de costado) quedan las manos en una estirada natural.</summary>
        public float HandsAside = 1.0f;
        /// <summary>Tamaño de la mano y de la pelota (m): margen al comprobar que la toca.</summary>
        public float HandSize = 0.25f;
        /// <summary>Hasta esta distancia (m, de costado) la espera parado en vez de tirarse.</summary>
        public float StandingReach = 0.55f;
        /// <summary>Altura (m) hasta la que llega con las manos sin saltar.</summary>
        public float StandingHeight = 2.1f;
        /// <summary>Lo que gana saltando por encima de esa altura (m): más arriba, la pelota le pasa por encima. Bajo el travesaño llega a todo; el que salió se come el globo.</summary>
        public float JumpReach = 0.7f;
        /// <summary>Segundos que mantiene la postura después de atajar parado.</summary>
        public float StandingHold = 0.35f;
        /// <summary>Parado agarra pelotas más rápidas: factor sobre la velocidad máxima que puede atrapar.</summary>
        public float StandingCatch = 1.2f;
        /// <summary>Lo mismo, estirado: las más fuertes las manotea en vez de agarrarlas.</summary>
        public float DivingCatch = 0.7f;
        /// <summary>Velocidad máxima del cuerpo (m/s) en la estirada de un remate que sí va a tocar.</summary>
        public float SavingDiveSpeed = 7.5f;
        /// <summary>Si no llega, por cuánto (m) le pasa la pelota a las manos.</summary>
        public float MissMargin = 0.3f;
        /// <summary>Si la tenía a mano y no la ataja, cuántos segundos tarde estira los brazos.</summary>
        public float LateSeconds = 0.2f;
        /// <summary>Segundos entre que la pelota pasa y el cuerpo termina de caer.</summary>
        public float LandSeconds = 0.22f;
        /// <summary>Segundos que tarda en levantarse después de caer.</summary>
        public float GetUpSeconds = 0.75f;
        /// <summary>Segundos que tarda en levantarse el arquero que se tiró a los pies del rival y no se quedó con la pelota.</summary>
        public float SmotherSeconds = 1.15f;
        /// <summary>Una pelota al cuerpo más baja que esto (m) la espera arrodillándose; más alta, parado.</summary>
        public float KneelHeight = 0.8f;
        /// <summary>Segundos que se queda abajo con la pelota que agarró arrodillado, hasta que se levanta.</summary>
        public float KneelSeconds = 0.8f;
        /// <summary>Alcance (m) de un arquero que todavía está en el piso.</summary>
        public float GroundReach = 0.8f;
        /// <summary>Altura (m) a la que tiene la pelota agarrada mientras está en el piso.</summary>
        public float GroundHoldHeight = 0.35f;
        /// <summary>Segundos que tarda en llevar al pecho la pelota que agarró.</summary>
        public float GatherSeconds = 0.25f;
        /// <summary>Rapidez con que la pelota sigue a las manos (1/s).</summary>
        public float GatherRate = 14f;
        /// <summary>A qué velocidad la lleva como mucho del lugar donde la agarró al pecho (m/s).</summary>
        public float GatherSpeed = 12f;
        /// <summary>Altura máxima (m) de un pique antes de llegar al arquero, al calcular por dónde va a pasar.</summary>
        public float BounceMaxHeight = 0.5f;
        /// <summary>Es un paradón si la probabilidad de atajarlo era menor que esta.</summary>
        public float GreatChance = 0.5f;
        /// <summary>También es un paradón si tuvo que cubrir más de estos metros.</summary>
        public float GreatStretch = 2.6f;
    }

    /// <summary>Configuración completa del motor de partido.</summary>
    [Serializable]
    public sealed class MatchConfig
    {
        /// <summary>Momento del partido (solo informativo: lo usan el público y la pantalla; no cambia el juego).</summary>
        public MomentumConfig Momentum = new MomentumConfig();
        /// <summary>Pasos de simulación por segundo.</summary>
        public int TickRate = 60;
        /// <summary>Campo.</summary>
        public PitchConfig Pitch = new PitchConfig();
        /// <summary>Balón.</summary>
        public BallConfig Ball = new BallConfig();
        /// <summary>La red de los arcos.</summary>
        public NetConfig Net = new NetConfig();
        /// <summary>Jugadores.</summary>
        public PlayerConfig Player = new PlayerConfig();
        /// <summary>Reglas.</summary>
        public RulesConfig Rules = new RulesConfig();
        /// <summary>Tarjetas.</summary>
        public CardConfig Cards = new CardConfig();
        /// <summary>Festejos de gol.</summary>
        public CelebrationConfig Celebration = new CelebrationConfig();
        /// <summary>Inteligencia artificial.</summary>
        public AiConfig Ai = new AiConfig();
        /// <summary>Informe del partido (notas de los jugadores).</summary>
        public ReportConfig Report = new ReportConfig();
        /// <summary>Roles individuales.</summary>
        public RoleConfig Roles = new RoleConfig();
        /// <summary>Director técnico en vivo.</summary>
        public CoachConfig Coach = new CoachConfig();
        /// <summary>Efecto del clima en el juego.</summary>
        public WeatherConfig Weather = new WeatherConfig();
        /// <summary>Árbitros.</summary>
        public RefereeConfig Referees = new RefereeConfig();
        /// <summary>Recorrido del árbitro por la cancha.</summary>
        public RefereeRunConfig RefereeRun = new RefereeRunConfig();
        /// <summary>VAR.</summary>
        public VarConfig Var = new VarConfig();
        /// <summary>Césped gastado.</summary>
        public SurfaceConfig Surface = new SurfaceConfig();
        /// <summary>Altura.</summary>
        public AltitudeConfig Altitude = new AltitudeConfig();
        /// <summary>Constantes de ajuste del motor.</summary>
        public TuningConfig Tuning = new TuningConfig();
        /// <summary>Regates, variantes de pase y tiro, contención, contacto y órdenes sin balón.</summary>
        public MovesConfig Moves = new MovesConfig();
        /// <summary>Juego aéreo en el área.</summary>
        public AerialConfig Aerial = new AerialConfig();
        /// <summary>Juego de primera: patear, volear o cabecear sin controlar antes.</summary>
        public FirstTimeConfig FirstTime = new FirstTimeConfig();
        /// <summary>Recepción de los pases del jugador que maneja la persona.</summary>
        public ReceptionConfig Reception = new ReceptionConfig();
        /// <summary>Variedad de remates.</summary>
        public FinishingConfig Finishing = new FinishingConfig();
        /// <summary>Presión y orden del equipo que defiende, en cancha de once.</summary>
        public BlockConfig Block = new BlockConfig();
        /// <summary>La IA contra una persona: lectura de la presión y reacción cuando la dominan.</summary>
        public RivalConfig Rival = new RivalConfig();
        /// <summary>Cómo se defiende al que encara con la pelota (D-268).</summary>
        public DuelConfig Duel = new DuelConfig();
        /// <summary>Presión y segunda marca de la persona.</summary>
        public HumanDefenceConfig HumanDefence = new HumanDefenceConfig();
        /// <summary>Movimiento sin balón: quién sale a buscar un espacio y hasta dónde.</summary>
        public OffBallConfig OffBall = new OffBallConfig();
        /// <summary>Reparto de los jugadores en los córners y tiros libres al área.</summary>
        public BoxPlayConfig BoxPlay = new BoxPlayConfig();
        /// <summary>Penales pateados y atajados por una persona.</summary>
        public PenaltyConfig Penalty = new PenaltyConfig();
        /// <summary>Barra de precisión de los penales y los tiros libres de la persona.</summary>
        public PrecisionConfig Precision = new PrecisionConfig();
        /// <summary>Tiros libres de la persona con mira.</summary>
        public FreeKickConfig FreeKick = new FreeKickConfig();
        /// <summary>Comba con el interior y el exterior del pie.</summary>
        public CurveConfig Curve = new CurveConfig();
        /// <summary>Cuánto se nota cada atributo en cancha de once (D-343).</summary>
        public SkillConfig Skills = new SkillConfig();
        /// <summary>Conducción de la IA con espacio, en cancha de once.</summary>
        public CarryConfig Carry = new CarryConfig();
        /// <summary>La atajada: cuándo se lanza el arquero y dónde toca la pelota.</summary>
        public SaveConfig Saves = new SaveConfig();
        /// <summary>El arquero con la pelota en las manos: los rivales lo dejan sacar.</summary>
        public KeeperBallConfig KeeperBall = new KeeperBallConfig();
        /// <summary>El arquero que sale a achicar.</summary>
        public KeeperRushConfig KeeperRush = new KeeperRushConfig();
        /// <summary>Localía.</summary>
        public CrowdConfig Crowd = new CrowdConfig();
        /// <summary>Últimos minutos.</summary>
        public EndgameConfig Endgame = new EndgameConfig();
        /// <summary>Qué final es especial.</summary>
        public EndingConfig Ending = new EndingConfig();
        /// <summary>Modo Entrenamiento (cancha cerrada).</summary>
        public PracticeConfig Practice = new PracticeConfig();

        /// <summary>
        /// Ajusta esta configuración al clima del partido (césped mojado: el balón rueda más y los controles fallan más). Se llama una vez,
        /// con una configuración recién creada para ese partido.
        /// </summary>
        /// <param name="weather">Clima.</param>
        public void ApplyWeather(MatchWeather weather)
        {
            if (weather != MatchWeather.Rain)
            {
                return;
            }

            Ball.RollDeceleration *= Weather.RainRollScale;
            Ball.RollDrag *= Weather.RainRollScale;
            Player.MiscontrolChance *= Weather.RainMiscontrolScale;
            Player.HeavyTouchRate *= Weather.RainMiscontrolScale;
            Ai.PassAngleErrorDeg *= Weather.RainKickErrorScale; // el césped mojado también se nota en la puntería: pases y remates un poco menos precisos
            Ai.ShotAngleErrorDeg *= Weather.RainKickErrorScale;
            Ball.WetGrass = true;
            Ball.BounceFriction += (1f - Ball.BounceFriction) * Weather.RainSkid;
            Ball.Restitution *= Weather.RainBounceScale;
            Player.KeeperCatchMaxSpeed *= Weather.RainCatchScale;
            Player.KeeperSaveBase -= Weather.RainSavePenalty;
            Player.TurnRate *= Weather.RainGripScale;
            Player.MinAcceleration *= Weather.RainGripScale;
            Player.MaxAcceleration *= Weather.RainGripScale;
            Player.Deceleration *= Weather.RainGripScale;
            Player.StaminaDrainJog *= Weather.RainStaminaScale;
            Player.StaminaDrainSprint *= Weather.RainStaminaScale;
            Rules.SlideDeceleration *= Weather.RainSlideScale;
            Finishing.LongShotChance *= Weather.RainLongShotScale;
        }

        /// <summary>Ajusta esta configuración al césped y a la altura del partido. Se llama una vez, junto con <see cref="ApplyWeather"/>.</summary>
        /// <param name="conditions">Condiciones del partido.</param>
        public void ApplyConditions(MatchConditions conditions)
        {
            float wear = MathUtil.Clamp01(conditions.PitchWear);
            float roll = MathUtil.Lerp(1f, Surface.Roll, wear), control = MathUtil.Lerp(1f, Surface.Miscontrol, wear);
            float aim = MathUtil.Lerp(1f, Surface.KickError, wear), legs = MathUtil.Lerp(1f, Surface.Stamina, wear);
            Ball.RollDeceleration *= roll;
            Ball.RollDrag *= roll;
            Player.MiscontrolChance *= control;
            Player.HeavyTouchRate *= control;
            Ai.PassAngleErrorDeg *= aim;
            Ai.ShotAngleErrorDeg *= aim;
            Player.StaminaDrainJog *= legs;
            Player.StaminaDrainSprint *= legs;
            Ball.AirDrag *= MathUtil.Lerp(1f, Altitude.BallDrag, Altitude.Strain(conditions.Altitude));
        }

        /// <summary>Nivel con el que juegan los compañeros de la persona, elija el que elija para el rival (posición en <see cref="Difficulties"/>).</summary>
        public int MatesLevel = 2;
        /// <summary>Niveles de dificultad: Principiante, Amateur, Profesional, Mundial, Leyenda.</summary>
        public DifficultyProfile[] Difficulties =
        {
            new DifficultyProfile { Name = "Beginner",     ReactionScale = 1.6f, PassErrorScale = 1.6f, ShotErrorScale = 1.6f, PressScale = 0.68f, DecisionNoiseScale = 2.0f, PlayerErrorScale = 0.5f, PassAssist = 0.9f, Reaction = 0.35f, Duel = 0.65f, KeeperSave = 0.05f, LoseBall = 1.15f },
            new DifficultyProfile { Name = "Amateur",      ReactionScale = 1.25f, PassErrorScale = 1.2f, ShotErrorScale = 1.2f, PressScale = 0.88f, DecisionNoiseScale = 1.35f, PlayerErrorScale = 0.7f, PassAssist = 0.75f, Reaction = 0.7f, Duel = 0.92f, KeeperSave = 0.14f, LoseBall = 1f },
            new DifficultyProfile { Name = "Professional", ReactionScale = 1.0f, PassErrorScale = 1.0f, ShotErrorScale = 1.0f, PressScale = 1.0f, DecisionNoiseScale = 1.0f, PlayerErrorScale = 0.85f, PassAssist = 0.6f },
            new DifficultyProfile { Name = "World Class",  ReactionScale = 0.8f, PassErrorScale = 0.8f, ShotErrorScale = 0.8f, PressScale = 1.15f, DecisionNoiseScale = 0.6f, PlayerErrorScale = 1.15f, PassAssist = 0.4f, Reaction = 1.2f, Duel = 1.23f, KeeperSave = 0.31f, LoseBall = 0.78f },
            new DifficultyProfile { Name = "Legend",       ReactionScale = 0.65f, PassErrorScale = 0.65f, ShotErrorScale = 0.65f, PressScale = 1.3f, DecisionNoiseScale = 0.3f, PlayerErrorScale = 1.35f, PassAssist = 0.2f, Reaction = 1.3f, Duel = 1.33f, KeeperSave = 0.36f, LoseBall = 0.72f }
        };

        /// <summary>Particularidades de cada formación (los valores se emparejaron con partidos de todas contra todas: BALANCE.md).</summary>
        public FormationProfile[] Shapes =
        {
            // Dos líneas de cuatro, juntas y ordenadas; sale directo a los dos puntas y tira centros.
            new FormationProfile { Name = "4-4-2", Width = 0.05f, Directness = 0.18f, Tempo = 0.08f, LineHeight = 0.08f, PressIntensity = 0.12f, Compactness = 0.10f, WingPlay = 0.5f, MiddleWidth = 0.62f, WideDrop = 0.04f, StrikerStay = 0.03f, Cross = 0.02f, Breaks = 1.4f, OneTwo = 0.8f },
            // Extremos bien abiertos y presión alta; deja lugar a la espalda.
            new FormationProfile { Name = "4-3-3", Width = 0.25f, Tempo = 0.10f, LineHeight = 0.32f, PressIntensity = 0.28f, Compactness = -0.05f, WingPlay = 2.4f, WideWidth = 1.2f, WideDrop = -0.05f, WideRun = 1.3f, FullbackRun = 1.4f, Cross = 0.02f },
            // Doble cinco que cuida y enganche suelto entre líneas; toca y no se apura.
            new FormationProfile { Name = "4-2-3-1", Directness = -0.15f, Risk = -0.12f, Tempo = -0.05f, Compactness = 0.05f, WideDrop = 0.04f, MiddleRun = 1.3f, FullbackRun = 1.3f, Breaks = 0.8f },
            // Superioridad en el medio y carrileros de ida y vuelta: sin la pelota son cinco atrás.
            new FormationProfile { Name = "3-5-2", Directness = 0.05f, LineHeight = 0.02f, Compactness = 0.02f, WingPlay = 0.6f, WideWidth = 1.05f, WideDrop = 0.06f, WideRun = 1.2f, Cross = 0.02f },
            // Angosta: toques y paredes por adentro, con el enganche y dos puntas; los laterales dan la amplitud.
            new FormationProfile { Name = "4-3-1-2", Width = -0.30f, Directness = -0.10f, Risk = 0.10f, Compactness = -0.18f, WingPlay = -2f, MiddleWidth = 0.65f, MiddleRun = 1.2f, FullbackRun = 1.8f, OneTwo = 1.35f, Breaks = 1.2f, Cross = -0.03f },
            new FormationProfile { Name = "3-4-3", Width = 0.15f, PressIntensity = 0.16f, WingPlay = 1.15f, WideRun = 1.1f, MiddleWidth = 0.82f, Risk = 0.08f },
            new FormationProfile { Name = "4-1-4-1", Compactness = 0.15f, Directness = -0.06f, MiddleRun = 1.12f, WideDrop = 0.05f, Breaks = 0.9f },
            new FormationProfile { Name = "5-3-2", LineHeight = -0.14f, Compactness = 0.15f, Directness = 0.16f, FullbackRun = 1.12f, Risk = -0.12f, Breaks = 1.18f }
        };

        /// <summary>Estilos de juego disponibles.</summary>
        public TeamStyle[] Styles =
        {
            new TeamStyle { Name = "Balanced",       LineHeight = 0.50f, PressIntensity = 0.50f, Width = 0.50f, Directness = 0.50f, Risk = 0.50f, Compactness = 0.50f },
            new TeamStyle { Name = "Possession",     LineHeight = 0.60f, PressIntensity = 0.55f, Width = 0.75f, Directness = 0.20f, Risk = 0.30f, Compactness = 0.50f,
                            MidfieldDuty = PlayerDuty.Playmaker },
            new TeamStyle { Name = "Counter Attack", LineHeight = 0.40f, PressIntensity = 0.45f, Width = 0.60f, Directness = 0.60f, Risk = 0.50f, Compactness = 0.70f,
                            StrikerDuty = PlayerDuty.Runner, CounterAttack = true },
            new TeamStyle { Name = "High Press",     LineHeight = 0.70f, PressIntensity = 0.85f, Width = 0.60f, Directness = 0.60f, Risk = 0.55f, Compactness = 0.75f,
                            MidfieldDuty = PlayerDuty.BallWinner, FullbackDuty = PlayerDuty.WingBack },
            new TeamStyle { Name = "Defensive",      LineHeight = 0.25f, PressIntensity = 0.32f, Width = 0.40f, Directness = 0.70f, Risk = 0.30f, Compactness = 0.80f,
                            FullbackDuty = PlayerDuty.Defensive, StrikerDuty = PlayerDuty.TargetMan }
        };

        /// <summary>Duración de un paso de simulación (s).</summary>
        public float FixedDeltaTime() => 1f / TickRate;

        /// <summary>Calibración del xG en el potrero (arco chico sin arquero).</summary>
        private const float IndoorXgCalibration = 2.05f;

        /// <summary>Estilos de la cancha cerrada.</summary>
        private static TeamStyle[] IndoorStyles() => new[]
        {
            new TeamStyle { Name = "Balanced",       LineHeight = 0.50f, PressIntensity = 0.50f, Width = 0.50f, Directness = 0.50f, Risk = 0.50f, Compactness = 0.50f },
            new TeamStyle { Name = "Possession",     LineHeight = 0.60f, PressIntensity = 0.55f, Width = 0.75f, Directness = 0.20f, Risk = 0.30f, Compactness = 0.50f,
                            MidfieldDuty = PlayerDuty.Playmaker },
            new TeamStyle { Name = "Counter Attack", LineHeight = 0.30f, PressIntensity = 0.30f, Width = 0.50f, Directness = 0.90f, Risk = 0.70f, Compactness = 0.60f,
                            StrikerDuty = PlayerDuty.Runner },
            new TeamStyle { Name = "High Press",     LineHeight = 0.80f, PressIntensity = 0.95f, Width = 0.60f, Directness = 0.60f, Risk = 0.60f, Compactness = 0.75f,
                            MidfieldDuty = PlayerDuty.BallWinner, FullbackDuty = PlayerDuty.WingBack },
            new TeamStyle { Name = "Defensive",      LineHeight = 0.20f, PressIntensity = 0.25f, Width = 0.40f, Directness = 0.70f, Risk = 0.30f, Compactness = 0.80f,
                            FullbackDuty = PlayerDuty.Defensive, StrikerDuty = PlayerDuty.TargetMan }
        };

        /// <summary>Gasto de resistencia al trotar en la cancha cerrada (no cambia con el ajuste de la grande).</summary>
        public const float IndoorStaminaDrainJog = 0.001184f;
        /// <summary>Recuperación parado en la cancha cerrada (no cambia con el ajuste de la grande).</summary>
        public const float IndoorStaminaRecovery = 0.003f;
        /// <summary>Gasto de resistencia al correr en la cancha cerrada (no cambia con el ajuste de la grande).</summary>
        public const float IndoorStaminaDrainSprint = 0.00984f;
        /// <summary>Error de tiro de la IA en la cancha chica: sin las vueltas de más (D-307) definía mejor y subían los goles; esto los deja donde estaban. No toca los tiros de la persona.</summary>
        public const float IndoorShotError = 1.25f;
        /// <summary>Probabilidad base de falta en la cancha chica.</summary>
        public const float SmallPitchFoulBase = 0.16f;

        /// <summary>Pasa la cancha cerrada a modo Entrenamiento: arco más grande porque hay arquero, y barrera corta para los tiros libres.</summary>
        public void ApplyPractice()
        {
            Pitch.GoalWidth = Practice.GoalWidth;
            Pitch.GoalHeight = Practice.GoalHeight;
            Tuning.WallMinDistance = Tuning.DirectFreeKickMinDistance = Practice.WallMinDistance;
            Player.KeeperSaveBase = Practice.KeeperSaveBase;
            Rules.FoulBase = SmallPitchFoulBase;
            Rules.HumanFoulScale = 1f;
            Ai.ShotAngleErrorDeg = Practice.ShotAngleErrorDeg;
        }

        /// <summary>
        /// Configuración del modo cancha cerrada (3 contra 3): campo de 40 × 20 m con paredes, porterías de fútbol sala
        /// (3 × 2 m), sin fuera de juego y con las distancias de la IA adaptadas al espacio reducido. Se guarda en
        /// <c>Data/balance/match_indoor.json</c>.
        /// </summary>
        public static MatchConfig CreateIndoor()
        {
            var c = new MatchConfig();
            PitchConfig p = c.Pitch;
            p.Length = 40f;
            p.Width = 20f;
            p.GoalWidth = 2.4f; // arco de potrero: sin arquero, más chico
            p.GoalHeight = 1.4f;
            p.PenaltyAreaDepth = 6f;
            p.PenaltyAreaHalfWidth = 7f;
            p.GoalAreaDepth = 0f;
            p.GoalAreaHalfWidth = 0f;
            p.PenaltySpotDistance = 6f;
            p.CenterCircleRadius = 3f;
            p.PlayerMargin = -0.4f;
            p.Walls = true;

            // Tres jugadores que corren todo el partido: gastan menos por segundo para terminar cansados, no agotados.
            c.Player.StaminaDrainSprint = IndoorStaminaDrainSprint;
            c.Player.StaminaDrainJog = IndoorStaminaDrainJog;
            c.Player.TiredPace = 0f;
            c.Player.StaminaRecovery = IndoorStaminaRecovery;

            // Arco de 2,4 × 1,4 sin arquero: el modelo de xG de cancha grande sobrestima; se recalibra con 200 partidos.
            c.Report.XgCalibration = IndoorXgCalibration;

            c.Styles = IndoorStyles(); // los estilos se emparejaron para el 11 contra 11 (D-204): el potrero conserva los suyos
            c.Player.MinTopSpeed = 5.2f; // el 3 contra 3 conserva las velocidades y el juego de antes (D-118)
            c.Player.MaxTopSpeed = 9.8f;
            c.Player.MinAcceleration = 4.8f;
            c.Player.MaxAcceleration = 8.6f;
            c.Ai.DribbleBase = 0.35f;
            c.Ai.FinalThirdDribbleScale = 1f; // el 3 contra 3 no tiene último tercio que atacar conduciendo (D-121)
            c.Rules.HumanTackleBonus = 0.10f;
            c.Rules.HumanTackleRange = 1.3f;
            c.Rules.HumanTackleCooldown = 1f;
            HumanDefenceConfig d = c.HumanDefence; // en el potrero la presión ya sacaba la mitad de las pelotas (D-321): solo cambia la barrida
            d.PokeFrom = c.Rules.BehindThreshold;
            d.InsistStep = d.HurryError = d.SettleSeconds = d.BlockReach = 0f;
            d.KeepChance = c.Tuning.TackleKeepChance;
            d.MateBonus = c.Rules.HumanTackleBonus;
            c.Duel.CrowdRange = c.Duel.ScrambleSeconds = 0f; // rodear al que la lleva y el rebote de una barrida: igual que antes
            RulesConfig r = c.Rules;
            r.Offside = false;
            r.FoulBase = SmallPitchFoulBase; // el potrero y la práctica conservan sus faltas y tarjetas (D-211)
            c.Cards = CardConfig.Even(0.14f, 0.008f, 1.786f);
            r.HumanFoulScale = 1f;
            r.SetPieceDistance = 5f;
            r.FreeKickDirectMaxDistance = 14f;
            c.FreeKick.MaxDistance = 14f;

            AiConfig a = c.Ai;
            a.ThreatBase = 0.06f; // el 3 contra 3 conserva el valor de la zona de peligro de antes del ajuste de remates del 11 contra 11 (D-115)
            a.ThreatScale = 0.30f;
            a.ThreatExponent = 4f;
            c.Player.KeeperSaveBase = 0.40f; // y la atajada de antes
            a.ShotAngleErrorDeg = 12f; // el 3 contra 3 no cambia con el ajuste de goles del 11 contra 11
            a.ShotLoftErrorDeg = 4f;
            c.Aerial.Reach = c.Aerial.KeeperReach = 0f; // en la cancha chica no hay centros que cabecear
            c.Tuning.HumanAimOverflow = -0.3f; // arco más chico
            a.PassArrivalSpeed = 7f; // ni con el de atajadas, llegadas y córners (D-193)
            a.ZoneShotMinXg = 0.025f;
            a.ShootMaxRange = 12f;
            a.ShootZoneDistance = 10f;
            a.XgDecay = 5f;
            a.XgScale = 0.75f; // el 3 contra 3 conserva los valores de remate de antes del ajuste de atajadas del 11 contra 11
            a.ShotMissValue = 0.045f;
            a.ShotEagerness = 0.5f; // sin arquero el arco chico se busca tocando: menos remates forzados, más paredes
            a.ShotSpeedMax = 26f;
            a.PassMinDistance = 2.5f;
            a.PassMaxDistance = 28f;
            a.PassDistanceScale = 20f;
            a.LobPassDistance = 22f;
            a.CrossMinProgress = 0.97f;
            a.CrossWideDistance = 3f;
            a.DribbleLookahead = 4f;
            a.DribbleSafeDistance = 4f;
            a.ClearancePressure = 2.5f;
            a.OffsideMargin = 0f;
            a.DefLineStepUp = 3f;
            a.RunAhead = 5f;
            a.MarkRadius = 9f;
            a.MarkBlend = 0.65f; // el 3 contra 3 conserva su marcaje, su giro y su choque de siempre
            a.IdleTurnFactor = 0.5f;
            a.IdleTurnDeadZone = 0f;
            c.Player.AvoidStrength = 0f;
            c.Player.IdleTurnScale = 1f;
            c.Player.StumbleMinImpact = 3f;
            a.MarkDistance = 1.5f;
            c.Player.BlockRadius = 0.55f; // y su forma de tapar, de entrar y de pasar (D-254)
            a.TackleChanceThreshold = 0.30f;
            a.PassAngleErrorDeg = 7f;
            a.FreeTeammateWeight = 0.06f;
            c.Tuning.PassRecvPressureMin = 0.55f;
            c.Tuning.PassPressureRange = 6f;
            a.PressTrigger = 9f;
            a.PressSprintDistance = 5f;
            a.CoverDepth = 4f;
            a.CoverRadius = 10f;
            a.KeeperMaxDepth = 3f;
            a.KeeperDepthPerMeter = 0.10f; // el arquero del 3 contra 3 se para como siempre
            a.KeeperRushDistance = 9f; // con los de la cancha grande salía casi hasta el medio
            a.InterceptHorizon = 2f;
            a.HoldSafeDistance = 4f;
            a.HoldRadius = 1.5f;
            a.WalkDistance = 5f;
            a.SupportSearchRadius = 5f;
            c.KeeperBall.WaitOutside = 1f;
            c.KeeperBall.Room = c.KeeperBall.RoomToPlay = 4f;
            c.KeeperBall.ReleaseRoom = 2.5f;
            foreach (DifficultyProfile level in c.Difficulties)
            {
                level.ShotErrorScale *= IndoorShotError;
            }

            return c;
        }
    }

    /// <summary>Defensa de la persona: cómo persigue la PRESIÓN, cómo sale la 2ª MARCA y cuándo se iluminan los botones.</summary>
    public sealed class HumanDefenceConfig
    {
        /// <summary>Segundos por metro de distancia que se adelanta a la carrera del que lleva la pelota, y tope.</summary>
        public float LeadPerMeter = 0.1f, LeadMost = 1f;
        /// <summary>A esta distancia (m), y de frente, deja de cortarle el paso y va a la pelota.</summary>
        public float CloseRange = 2.4f;
        /// <summary>Segunda marca: otro compañero tiene que estar esto más cerca (m) para reemplazar al que ya salió.</summary>
        public float SecondKeep = 4f;
        /// <summary>Segunda marca: si el jugador de la persona está a menos de esto (m) del que la lleva, el compañero va por el lado contrario, a esta distancia (m).</summary>
        public float TrapRange = 5f, TrapGap = 1f;
        /// <summary>Botón BARRER: se ilumina con el rival a menos de esto (m) y de frente o de costado.</summary>
        public float SlideShowRange = 2.6f;
        /// <summary>Botón CAMBIAR: se ilumina si el jugador de la persona está a más de esto (m) de la pelota y otro está más cerca por esta diferencia (m).</summary>
        public float SwitchShowFrom = 7f, SwitchShowGain = 4f;
        /// <summary>
        /// PRESIÓN mete el pie también de costado y desde atrás, hasta este valor de «frente» (−1 = pegado a la espalda), y ahí gana esto de lo que ganaría de frente. Corriendo al
        /// que lleva la pelota casi siempre se llega por ahí: sin esto, la mitad del tiempo encima del rival no hacía nada.
        /// </summary>
        public float PokeFrom = -0.9f, PokeWin = 0.85f;
        /// <summary>El compañero de la 2ª MARCA juega solo: espera esto (s) entre entrada y entrada y suma esto a ganarla. Las demás ayudas son para el jugador que se maneja.</summary>
        public float MateCooldown = 1f, MateBonus = 0.05f;
        /// <summary>Insistir: cada entrada fallada al mismo rival, mientras siga con la pelota, suma esto a la siguiente, hasta el tope.</summary>
        public float InsistStep = 0.12f, InsistMost = 0.36f;
        /// <summary>
        /// El rival que pasa la pelota con la persona encima, apretando PRESIÓN, se equivoca hasta esto más (con ella pegada; nada desde esta distancia, en metros). Antes le salía
        /// limpio el 72 % aunque la tuviera a un metro, así que llegar no servía de nada.
        /// </summary>
        public float HurryError = 0.5f, HurryRange = 3f;
        /// <summary>
        /// Con la persona yendo a presionarlo desde menos de esta distancia (m), el rival que recibe tarda estos segundos (en Profesional) en dominarla y levantar la cabeza, salvo la
        /// parte de las veces que la toca de primera. Antes el 54 % de esos pases salía a menos de 0,15 s de recibir: no había forma de llegar. Cerca del arco no espera.
        /// </summary>
        public float SettleRange = 7f, SettleSeconds = 0.25f, FirstTouchShare = 0.4f;
        /// <summary>Apretando PRESIÓN estira la pierna y desvía el pase que le pasa a menos de esto (m).</summary>
        public float BlockReach = 0.8f;
        /// <summary>Al quitarla de pie, chance de quedarse con ella en vez de que salga despedida.</summary>
        public float KeepChance = 0.8f;
        /// <summary>
        /// BARRER apunta a donde va a estar el rival (o la pelota suelta) si está a menos de esto (m) y el joystick no pide otra cosa: esta es la diferencia máxima entre los dos (grados).
        /// </summary>
        public float SlideAimRange = 5f, SlideAimDeg = 80f;
        /// <summary>Chance extra de la barrida de la persona, además de la de cualquiera, y parte de las faltas que hace si no llega por la espalda.</summary>
        public float SlideWin = 0.33f, SlideCleanFoul = 0.55f;
        /// <summary>La pelota que saca la barrida sale para el compañero más cercano, si hay uno a menos de esta distancia (m); si no, queda ahí nomás, a esta velocidad (m/s).</summary>
        public float SlideMateRange = 18f, SlideKeepSpeed = 1.5f;
        /// <summary>El que perdió la pelota en una barrida tarda esto (s) en poder volver a jugarla.</summary>
        public float SlideVictimSeconds = 1.2f;
    }

    /// <summary>Constantes de ajuste del motor del partido (antes fijas en el código): parada del arquero, salidas, entradas, controles humanos, decisiones del poseedor y planes del equipo.</summary>
    public sealed class TuningConfig
    {
        /// <summary>Tanda de penales: distancia del arquero a la línea de gol (m).</summary>
        public float ShootoutKeeperInset = 0.8f;
        /// <summary>Tanda de penales: distancia a la línea de mitad de cancha a la que esperan los demás (m).</summary>
        public float ShootoutWaitX = 3f;
        /// <summary>Tanda de penales: separación entre los que esperan (m).</summary>
        public float ShootoutWaitSpacing = 2f;
        /// <summary>Distancia al punto de saque (m) a la que el que saca ya se queda quieto en vez de trotar sobre el lugar.</summary>
        public float TakerStopDistance = 0.35f;
        /// <summary>Hasta dónde llega el balón fuera de la cancha mientras sigue su camino (m más allá de la línea).</summary>
        public float BallOutMargin = 6f;
        /// <summary>Constante de ajuste del motor (Ball).</summary>
        public float ParryLateralSpeed = 5f;
        /// <summary>Constante de ajuste del motor (Ball).</summary>
        public float ParryRetainFactor = 0.35f;
        /// <summary>Constante de ajuste del motor (Ball).</summary>
        public float ParryLift = 3f;
        /// <summary>Constante de ajuste del motor (Ball).</summary>
        public float ParryOverBarChance = 0.75f;
        /// <summary>Constante de ajuste del motor (Ball).</summary>
        public float ParryLiftStep = 1f;
        /// <summary>Constante de ajuste del motor (Ball).</summary>
        public float SaveMinBallSpeed = 5f;
        /// <summary>Constante de ajuste del motor (Ball).</summary>
        public float MinSaveChance = 0.05f;
        /// <summary>Constante de ajuste del motor (Ball).</summary>
        public float MaxSaveChance = 0.97f;
        /// <summary>Constante de ajuste del motor (Ball).</summary>
        public float KeeperHandReach = 0.4f;
        /// <summary>Constante de ajuste del motor (Ball).</summary>
        public float CatchHeight = 2.6f;
        /// <summary>Constante de ajuste del motor (Ball).</summary>
        public float TackleKnockSpeed = 4f;
        /// <summary>Constante de ajuste del motor (Ball).</summary>
        public float TackleKeepChance = 0.55f;
        /// <summary>Constante de ajuste del motor (Ball).</summary>
        public float DispossessedLockout = 0.4f;
        /// <summary>Constante de ajuste del motor (Ball).</summary>
        public float HeavyTouchLockout = 0.3f;
        /// <summary>Constante de ajuste del motor (Ball).</summary>
        public float BlockLockout = 0.25f;
        /// <summary>Constante de ajuste del motor (Ball).</summary>
        public float ActionDisplay = 0.3f;
        /// <summary>Constante de ajuste del motor (Ball).</summary>
        public float NoShotDistance = 15f;
        /// <summary>Constante de ajuste del motor (Coach).</summary>
        public float NearPostSpread = 1.6f;
        /// <summary>Constante de ajuste del motor (Coach).</summary>
        public float SpotSpread = 1.6f;
        /// <summary>Constante de ajuste del motor (Coach).</summary>
        public float ShortCornerBack = 4f;
        /// <summary>Constante de ajuste del motor (Coach).</summary>
        public float ShortCornerInward = 6f;
        /// <summary>Córner al borde del área: distancia (m) a la línea de fondo del que espera el rebote o el pase.</summary>
        public float EdgeCornerDepth = 18f;
        /// <summary>Córner al borde del área: a cuántos metros de su lugar ya puede recibir.</summary>
        public float EdgeCornerArrive = 2f;
        /// <summary>Córner al borde del área: metros hacia el lado del córner.</summary>
        public float EdgeCornerSide = 7f;
        /// <summary>Constante de ajuste del motor (Coach).</summary>
        public float ManMarkDistance = 1f;
        /// <summary>Constante de ajuste del motor (Human).</summary>
        public float HumanMoveDeadZone = 0.1f;
        /// <summary>Constante de ajuste del motor (Human).</summary>
        public float HumanTargetDistance = 5f;
        /// <summary>Constante de ajuste del motor (Human).</summary>
        public float HumanMinMove = 0.3f;
        /// <summary>Constante de ajuste del motor (Human).</summary>
        public float HumanTackleWindow = 0.35f;
        /// <summary>Constante de ajuste del motor (Human).</summary>
        public float HumanDefaultPower = 0.8f;
        /// <summary>Constante de ajuste del motor (Human).</summary>
        public float HumanAimDeadZone = 0.3f;
        /// <summary>Constante de ajuste del motor (Human).</summary>
        public float HumanAimForward = 0.2f;
        /// <summary>
        /// Cuánto más allá del palo puede apuntar la persona (m). Negativo: el punto de mira queda siempre adentro del arco, a esa
        /// distancia del palo; antes, tirar en diagonal corriendo recto apuntaba un metro afuera (D-193).
        /// </summary>
        public float HumanAimOverflow = -0.6f;
        /// <summary>Constante de ajuste del motor (Human).</summary>
        public float HumanAssistBaseAngle = 40f;
        /// <summary>Constante de ajuste del motor (Human).</summary>
        public float HumanAssistAngleRange = 40f;
        /// <summary>Constante de ajuste del motor (Human).</summary>
        public float HumanThroughLead = 0.9f;
        /// <summary>Constante de ajuste del motor (Human).</summary>
        public float HumanThroughAhead = 5f;
        /// <summary>Constante de ajuste del motor (Human).</summary>
        public float HumanThroughMinAdvance = 3f;
        /// <summary>Constante de ajuste del motor (Human).</summary>
        public float HumanLobMinDistance = 25f;
        /// <summary>Constante de ajuste del motor (Human).</summary>
        public float HumanBlindDistance = 15f;
        /// <summary>Constante de ajuste del motor (Human).</summary>
        public float HumanCrossProgressFactor = 0.9f;
        /// <summary>Constante de ajuste del motor (Human).</summary>
        public float PressLead = 0.25f;
        /// <summary>Cuánto pierde un compañero en fuera de juego al elegir a quién va el pase de la persona (1 ≈ 60° de diferencia con lo apuntado).</summary>
        public float HumanOffsideTargetCost = 1f;
        /// <summary>Constante de ajuste del motor (Owner).</summary>
        public float NoLaneThreat = -10f;
        /// <summary>Constante de ajuste del motor (Owner).</summary>
        public float OffsideAwarenessBase = 0.0f;
        /// <summary>Constante de ajuste del motor (Owner).</summary>
        public float OffsideAwarenessSkill = 0.1f;
        /// <summary>Constante de ajuste del motor (Owner).</summary>
        public float OppositeThreatRange = 1f;
        /// <summary>Constante de ajuste del motor (Owner).</summary>
        public float PressureRange = 4f;
        /// <summary>Constante de ajuste del motor (Owner).</summary>
        public float PassPressureRange = 5f;
        /// <summary>Constante de ajuste del motor (Owner).</summary>
        public float PassLaneMin = 0.3f;
        /// <summary>Constante de ajuste del motor (Owner).</summary>
        public float PassRecvPressureMin = 0.35f;
        /// <summary>Constante de ajuste del motor (Owner).</summary>
        public float SafeMarginToLine = 0f;
        /// <summary>Constante de ajuste del motor (Owner).</summary>
        public float DirectnessWeight = 0.10f;
        /// <summary>Constante de ajuste del motor (Owner).</summary>
        public float RiskBase = 1.5f;
        /// <summary>Constante de ajuste del motor (Owner).</summary>
        public float ShotPowerRange = 0.25f;
        /// <summary>Constante de ajuste del motor (Owner).</summary>
        public float ShotMinHeight = 0.3f;
        /// <summary>Constante de ajuste del motor (Owner).</summary>
        public float ShotMaxHeight = 1.9f;
        /// <summary>Tiro de la persona: fuerza con la que sale rasante (la de un toque corto del botón).</summary>
        public float HumanShotLowPower = 0.35f;
        /// <summary>Tiro de la persona: altura con esa fuerza, como fracción de la del arco.</summary>
        public float HumanShotLowHeight = 0.08f;
        /// <summary>Tiro de la persona: fuerza con la que va al ángulo. Entre la mínima y esta la altura sube pareja; pasada, se va por arriba.</summary>
        public float HumanShotTopPower = 0.85f;
        /// <summary>Tiro de la persona: altura del tiro al ángulo, como fracción de la del arco.</summary>
        public float HumanShotTopHeight = 0.84f;
        /// <summary>Tiro de la persona: altura con el botón cargado a fondo, como fracción de la del arco.</summary>
        public float HumanShotOverHeight = 1.08f;
        /// <summary>Tiro de la persona: qué parte del error de altura de siempre le queda; la altura la elige con la carga.</summary>
        public float HumanShotLoftError = 0.5f;
        /// <summary>Constante de ajuste del motor (Owner).</summary>
        public float ShotPressureWeight = 0.5f;
        /// <summary>Constante de ajuste del motor (Owner).</summary>
        public float ShotCurl = 0.25f;
        /// <summary>Constante de ajuste del motor (Owner).</summary>
        public float GoalAngleReference = 0.64f;
        /// <summary>Constante de ajuste del motor (Owner).</summary>
        public float ClearanceDistance = 35f;
        /// <summary>Constante de ajuste del motor (Owner).</summary>
        public float ClearanceSideDistance = 20f;
        /// <summary>Constante de ajuste del motor (Owner).</summary>
        public float CrossErrorSkill = 0.6f;
        /// <summary>Constante de ajuste del motor (Owner).</summary>
        public float CrossSpeedError = 0.06f;
        /// <summary>Constante de ajuste del motor (Owner).</summary>
        public float CrossSpin = 15f;
        /// <summary>Constante de ajuste del motor (Owner).</summary>
        public float ThrowDirectionFallback = 15f;
        /// <summary>Constante de ajuste del motor (Owner).</summary>
        public float DribbleSprintFree = 0.5f;
        /// <summary>Constante de ajuste del motor (Owner).</summary>
        public float DribbleAngleStep = 35f;
        /// <summary>Constante de ajuste del motor (Owner).</summary>
        public float KickDisplay = 0.3f;
        /// <summary>Constante de ajuste del motor (Owner).</summary>
        public float BoxTeammatesForCross = 2f;
        /// <summary>Constante de ajuste del motor (Plans).</summary>
        public float AnchorMinX = 0.06f;
        /// <summary>Constante de ajuste del motor (Plans).</summary>
        public float AnchorMaxX = 0.94f;
        /// <summary>Constante de ajuste del motor (Plans).</summary>
        public float AnchorWidthUse = 0.95f;
        /// <summary>Constante de ajuste del motor (Plans).</summary>
        public float AttackWidthBase = 0.95f;
        /// <summary>Constante de ajuste del motor (Plans).</summary>
        public float AttackWidthStyle = 0.25f;
        /// <summary>Constante de ajuste del motor (Plans).</summary>
        public float DefendWidthBase = 0.85f;
        /// <summary>Constante de ajuste del motor (Plans).</summary>
        public float DefendWidthStyle = 0.2f;
        /// <summary>Constante de ajuste del motor (Plans).</summary>
        public float LooseShiftFactor = 0.5f;
        /// <summary>Constante de ajuste del motor (Plans).</summary>
        public float PresserLeadTime = 0.25f;
        /// <summary>Constante de ajuste del motor (Plans).</summary>
        public float PressSecondFactor = 0.8f;
        /// <summary>Constante de ajuste del motor (Plans).</summary>
        public float PressSecondIntensity = 0.4f;
        /// <summary>Constante de ajuste del motor (Plans).</summary>
        public float TackleReadyFactor = 1.1f;
        /// <summary>Constante de ajuste del motor (Plans).</summary>
        public float SideMargin = 2f;
        /// <summary>Constante de ajuste del motor (Plans).</summary>
        public float TargetMargin = -0.5f;
        /// <summary>Constante de ajuste del motor (Plans).</summary>
        public float KeeperDiveMargin = 0.4f;
        /// <summary>Constante de ajuste del motor (Plans).</summary>
        public float KeeperDiveWindow = 2f;
        /// <summary>Constante de ajuste del motor (Plans).</summary>
        public float KeeperLateralBand = 1.5f;
        /// <summary>Constante de ajuste del motor (Plans).</summary>
        public float KeeperGoalInset = 0.6f;
        /// <summary>Reacción del arquero a un remate (s): se multiplica por (1,3 − reflejos) y por la dificultad.</summary>
        public float KeeperReactionBase = 0.25f;
        /// <summary>Un balón va hacia el arco si avanza hacia él a más de esta parte de la velocidad mínima de remate.</summary>
        public float ShotTowardShare = 0.3f;
        /// <summary>…y si en total va a más de esta parte de esa velocidad.</summary>
        public float ShotSpeedShare = 0.7f;
        /// <summary>Constante de ajuste del motor (Plans).</summary>
        public float KeeperRunFraction = 0.8f;
        /// <summary>Constante de ajuste del motor (Plans).</summary>
        public float KeeperChaseMaxBallSpeed = 8f;
        /// <summary>Constante de ajuste del motor (Plans).</summary>
        public float InterceptPlayerSpeed = 0.92f;
        /// <summary>Constante de ajuste del motor (Plans).</summary>
        public float SetPieceWalk = 0.75f;
        /// <summary>Constante de ajuste del motor (Plans).</summary>
        public float SetPieceMargin = 0.5f;
        /// <summary>Constante de ajuste del motor (Plans).</summary>
        public float BoxAttackDepth = 7f;
        /// <summary>Constante de ajuste del motor (Plans).</summary>
        public float BoxDefendDepth = 6f;
        /// <summary>Constante de ajuste del motor (Plans).</summary>
        public float BoxStep = 2f;
        /// <summary>Constante de ajuste del motor (Plans).</summary>
        public float PenaltyWait = 2f;
        /// <summary>Constante de ajuste del motor (Plans).</summary>
        public float SetPieceBoxMaxDistance = 40f;
        /// <summary>Barrera en tiro libre directo: distancia al arco por debajo de la cual no se arma (el tiro ya es casi un penal).</summary>
        public float WallMinDistance = 14f;
        /// <summary>Barrera: hasta esta distancia al arco se arma la barrera grande.</summary>
        public float WallNearDistance = 22f;
        /// <summary>Barrera grande (tiro libre cercano): cantidad de jugadores.</summary>
        public int WallSizeNear = 4;
        /// <summary>Barrera chica (tiro libre lejano): cantidad de jugadores.</summary>
        public int WallSizeFar = 3;
        /// <summary>Barrera: separación entre jugadores, en metros.</summary>
        public float WallSpacing = 0.7f;
        /// <summary>Lateral: distancia mínima del rival al balón (reglamento: 2 m; antes se usaba la de las demás pelotas paradas).</summary>
        public float ThrowInDefendDistance = 2f;
        /// <summary>Lateral: a cuántos metros del receptor, hacia su propio arco, marca el defensor.</summary>
        public float ThrowMarkDistance = 1.5f;
        /// <summary>Córner: cuánto se mete el defensor del palo respecto de la línea de gol y del poste, en metros.</summary>
        public float PostGuardInset = 0.6f;
        /// <summary>Constante de ajuste del motor (Plans).</summary>
        public float CelebrationInset = 1.5f;
        /// <summary>Constante de ajuste del motor (Plans).</summary>
        public float ThrowSupportAlong = 9f;
        /// <summary>Constante de ajuste del motor (Plans).</summary>
        public float ThrowSupportInward = 8f;
        /// <summary>Constante de ajuste del motor (Referee).</summary>
        public float PenaltyDelayFactor = 1.8f;
        /// <summary>Constante de ajuste del motor (Referee).</summary>
        public float KickoffOwnHalfLimit = 1f;
        /// <summary>Constante de ajuste del motor (Referee).</summary>
        public float KickoffCircleClearance = 0.5f;
        /// <summary>Metros que se dejan entre sí los compañeros que esperan el saque inicial.</summary>
        public float KickoffMateGap = 3f;
        /// <summary>Constante de ajuste del motor (Referee).</summary>
        public float TakerOffset = 0.8f;
        /// <summary>Constante de ajuste del motor (Referee).</summary>
        public float ThrowInMaxSpeed = 14f;
        /// <summary>Constante de ajuste del motor (Referee).</summary>
        public float ThrowInMaxDistance = 20f;
        /// <summary>Cuánto pierde un compañero por cada metro de distancia al elegir a quién va el lateral de la persona.</summary>
        public float ThrowInDistanceCost = 0.08f;
        /// <summary>Lateral largo de la persona (centro, tiro o pase filtrado): busca un compañero a esta distancia o más (m).</summary>
        public float ThrowInFarFrom = 12f;
        /// <summary>Lateral largo (último tercio, lanzador fuerte): alcance máximo del pase.</summary>
        public float ThrowLongMaxDistance = 34f;
        /// <summary>Lateral largo: velocidad máxima del balón.</summary>
        public float ThrowLongMaxSpeed = 20f;
        /// <summary>Lateral largo: fuerza mínima (0–1) del lanzador.</summary>
        public float ThrowLongMinStrength = 0.7f;
        /// <summary>Constante de ajuste del motor (Referee).</summary>
        public float KickoffMaxDistance = 20f;
        /// <summary>los dos receptores del pase atrás, a esta distancia de la línea.</summary>
        public float KickoffReceiverDepth = 11f;
        /// <summary>Constante de ajuste del motor (Referee).</summary>
        public float KickoffReceiverWidth = 7f;
        /// <summary>Constante de ajuste del motor (Referee).</summary>
        public float GoalKickShortDistance = 22f;
        /// <summary>Constante de ajuste del motor (Referee).</summary>
        public float GoalKickLongDistance = 55f;
        /// <summary>Constante de ajuste del motor (Referee).</summary>
        public float CornerTargetDepth = 9f;
        /// <summary>Constante de ajuste del motor (Referee).</summary>
        public float CornerSpin = 25f;
        /// <summary>Constante de ajuste del motor (Referee).</summary>
        public float DirectFreeKickMinDistance = 16f;
        /// <summary>Constante de ajuste del motor (Referee).</summary>
        public float FreeKickCrossDistance = 45f;
        /// <summary>Constante de ajuste del motor (Referee).</summary>
        public float PenaltyPower = 0.9f;
        /// <summary>Constante de ajuste del motor (Referee).</summary>
        public float FreeKickPower = 0.8f;
        /// <summary>Distancia máxima al arco (m) desde la que un equipo con la jugada «al arco» patea un tiro libre directo.</summary>
        public float FreeKickShootMaxDistance = 32f;
        /// <summary>Distancia máxima al arco (m) desde la que un equipo con la jugada «al área» centra en vez de rematar.</summary>
        public float FreeKickRoutineCrossMaxDistance = 40f;
        /// <summary>Distancia mínima al arco (m) para centrar un tiro libre (más cerca se patea directo).</summary>
        public float FreeKickRoutineCrossMinDistance = 18f;
        /// <summary>Constante de ajuste del motor (Referee).</summary>
        public float OffsideFreeKickClamp = 0f;
        /// <summary>Constante de ajuste del motor (Referee).</summary>
        public float ShortCornerArrive = 9f;
        /// <summary>Constante de ajuste del motor (Referee).</summary>
        public float ThrowInHandsForward = 0.2f;
        /// <summary>Constante de ajuste del motor (Referee).</summary>
        public float NearPostDepth = 2.5f;
        /// <summary>Constante de ajuste del motor (Referee).</summary>
        public float AimDeadZone = 0.2f;
        /// <summary>Constante de ajuste del motor (Report).</summary>
        public float OnTargetProbeSeconds = 4f;
        /// <summary>Constante de ajuste del motor (Report).</summary>
        public float OnTargetMinSpeed = 0.5f;
        /// <summary>Constante de ajuste del motor (Squad).</summary>
        public float InjuryRestartMargin = 1f;
        /// <summary>Constante de ajuste del motor (cs).</summary>
        public float DecisionStagger = 0.011f;
        /// <summary>Constante de ajuste del motor (cs).</summary>
        public float PenaltyShotSeconds = 2f;
    }
}
