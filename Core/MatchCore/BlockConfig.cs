using System;

namespace Football.Core.MatchCore
{
    /// <summary>
    /// Presión y orden del equipo que defiende en cancha de once: quién sale a presionar, hasta dónde corre a fondo, quién salta al que va a recibir
    /// y cómo vuelve cada uno a su lugar. El 3 contra 3 conserva lo suyo.
    /// </summary>
    [Serializable]
    public sealed class BlockConfig
    {
        /// <summary>El que presiona corre a fondo hasta esta distancia del poseedor (m); recién ahí se acomoda para la entrada.</summary>
        public float PressCloseDistance = 3.5f;
        /// <summary>Con el poseedor corriendo a más de esta parte de su velocidad, el que presiona también va a fondo.</summary>
        public float PressMatchSpeed = 0.55f;
        /// <summary>Un defensor de la línea cuenta como si estuviera estos metros más lejos al elegir quién presiona: sale antes un volante y la línea no se rompe.</summary>
        public float LineLeaveCost = 7f;
        /// <summary>Con el poseedor a esta distancia del arco propio, o menos, la línea sale a presionar como cualquiera (m).</summary>
        public float LineLeaveZone = 28f;
        /// <summary>Un defensor de la línea con el poseedor a esta distancia, o menos, lo enfrenta sin importar dónde esté (m).</summary>
        public float LineLeaveTight = 5f;
        /// <summary>Con un pase rival en camino, el más cercano al que lo va a recibir sale a buscarlo si está a esta distancia o menos (m), con presión media; crece y baja con el estilo y la dificultad.</summary>
        public float ReceiverPressRange = 18f;
        /// <summary>Probabilidad de salir a buscar al receptor en cada pase, con presión media en Profesional (el resto de las veces lo espera).</summary>
        public float ReceiverPressChance = 0.8f;
        /// <summary>Segundos que tarda en reaccionar al pase el que sale a buscar al receptor (más en los niveles fáciles).</summary>
        public float ReceiverPressDelay = 0.3f;
        /// <summary>A cuántos metros del receptor, del lado del arco, llega el que sale a buscarlo.</summary>
        public float ReceiverPressGap = 1.2f;
        /// <summary>Peso de la marca sobre un rival pegado al balón: se le pega más que al que está lejos (ver <see cref="AiConfig.MarkBlend"/>).</summary>
        public float NearMarkBlend = 0.65f;
        /// <summary>Distancia (m) entre el marcado y el balón desde la que la marca ya es la normal.</summary>
        public float NearMarkRange = 24f;
        /// <summary>
        /// Intensidad de presión que se suma a la del estilo cuando la pelota la tiene una persona (0..1, en Profesional; crece y baja con la dificultad): salen de más lejos,
        /// va también un segundo y saltan más seguido sobre el que va a recibir (D-260).
        /// </summary>
        public float HumanPressBoost = 0.35f;
        /// <summary>Un jugador adelantado estos metros respecto de su lugar, sin la pelota, vuelve corriendo.</summary>
        public float RecoverRunDistance = 2f;
        /// <summary>Uno adelantado estos metros, o más, vuelve a máxima velocidad (los delanteros solo corren).</summary>
        public float RecoverSprintDistance = 5f;
        /// <summary>Velocidad de esa vuelta corriendo (fracción de la punta): más que el trote, sin gastar como un pique.</summary>
        public float RecoverRunSpeed = 0.7f;
        /// <summary>Al defender, un jugador a menos de esta distancia de su lugar se queda quieto (m).</summary>
        public float HoldRadius = 2f;
        /// <summary>Al defender, un jugador a menos de esta distancia de su lugar camina (m).</summary>
        public float WalkDistance = 6f;
        /// <summary>Cuánto se corre el bloque hacia el lado de la pelota al defender (0..1; reemplaza a <see cref="AiConfig.BallShiftY"/>).</summary>
        public float BallShiftY = 0.22f;
        /// <summary>Al defender, los laterales se empiezan a cerrar con la pelota a esta distancia de su línea de fondo (m)…</summary>
        public float TuckFrom = 58f;
        /// <summary>…y ya están cerrados del todo con la pelota a esta (m).</summary>
        public float TuckFull = 34f;
        /// <summary>A cuántos metros del medio de la cancha queda un lateral cerrado, con la pelota en el medio.</summary>
        public float TuckWidth = 14f;
        /// <summary>Cuánto se corre además hacia el lado de la pelota (0..1).</summary>
        public float TuckShift = 0.25f;
        /// <summary>Con la pelota abierta por su banda a estos metros del medio, o más, no se cierra: sale a buscarla.</summary>
        public float TuckOwnSide = 18f;
        /// <summary>Repliegue: con la pelota a esta distancia de la línea de fondo propia (m), los volantes empiezan a bajar por detrás de ella…</summary>
        public float DropFrom = 60f;
        /// <summary>…y con la pelota a esta (m) ya tienen que estar todos del lado del arco.</summary>
        public float DropFull = 42f;
        /// <summary>Repliegue: metros por detrás de la pelota a los que baja un volante central.</summary>
        public float DropMiddle = 4f;
        /// <summary>Repliegue: metros por detrás de la pelota a los que baja uno de banda.</summary>
        public float DropWide = 1f;
        /// <summary>Repliegue: nadie baja a menos de esta distancia de la línea de fondo (m).</summary>
        public float DropDeepest = 11f;
        /// <summary>Repliegue: los de banda empiezan a bajar tantos metros más tarde que los del medio (no van y vienen en cada pelota).</summary>
        public float DropWideDelay = 18f;
        /// <summary>El que quedó del lado equivocado con la pelota a esta distancia de su línea de fondo, o menos, vuelve a fondo (m).</summary>
        public float BeatenFrom = 55f;
        /// <summary>El que quedó del lado equivocado de la pelota por más de estos metros vuelve a máxima velocidad.</summary>
        public float BeatenSprint = 0.5f;
        /// <summary>Un rival sin la pelota a esta distancia del arco propio, o menos, no puede quedar suelto (m).</summary>
        public float DangerRange = 30f;
        /// <summary>Hasta dónde se busca un defensor que lo tome (m).</summary>
        public float DangerReach = 20f;
        /// <summary>Peso de la marca sobre ese rival (0 = se queda en su lugar, 1 = pegado).</summary>
        public float DangerMark = 0.9f;
    }

    /// <summary>
    /// Conducción de la IA con espacio en cancha de once: ir al arco cuando nadie la puede cortar, animarse a llevarla si hay campo libre y no
    /// jugar hacia atrás sin necesidad. El 3 contra 3 conserva lo suyo.
    /// </summary>
    [Serializable]
    public sealed class CarryConfig
    {
        /// <summary>Distancia máxima al arco (m) desde la que un jugador solo encara directo.</summary>
        public float RunMaxDistance = 55f;
        /// <summary>Un rival corta la carrera si llega al camino antes que esta parte del tiempo que tarda el que conduce.</summary>
        public float RunTimeShare = 0.85f;
        /// <summary>Alcance (m) de un rival que se cruza en el camino.</summary>
        public float RunReach = 1.5f;
        /// <summary>Con el arquero a esta distancia o menos define (m).</summary>
        public float KeeperClose = 6f;
        /// <summary>Distancia al arco en la que el que llegó solo define (m).</summary>
        public float FinishDistance = 11f;
        /// <summary>Mal toque de la IA sin rivales cerca: parte de la probabilidad normal.</summary>
        public float AloneTouchScale = 0.15f;
        /// <summary>Distancia del rival más cercano desde la que cuenta como solo para el mal toque (m).</summary>
        public float AloneRange = 4f;
        /// <summary>Cuánto sube la probabilidad de conducir bien con todo el camino libre.</summary>
        public float OpenBonus = 0.02f;
        /// <summary>Parte del camino libre (0..1) desde la que empieza a contar ese extra.</summary>
        public float OpenFrom = 0.6f;
        /// <summary>Utilidad que pierde un pase hacia atrás por cada unidad de avance que regala (1 = toda la cancha), sin rivales encima.</summary>
        public float BackPassCost = 1.6f;
        /// <summary>Distancia del rival más cercano (m) desde la que el pase atrás ya no tiene excusa.</summary>
        public float BackPassEase = 5f;
        /// <summary>Avance de la cancha (0 = arco propio, 1 = rival) donde ese castigo empieza a contar y donde ya vale entero: atrás se puede circular.</summary>
        public float BackPassFrom = 0.45f, BackPassFull = 0.7f;
        /// <summary>Con un rival encima, parte de ese castigo que igual queda (0 = ninguno).</summary>
        public float BackPassPressedShare = 0.3f;
        /// <summary>Pase al espacio: metros por delante del compañero a los que se juega.</summary>
        public float ThroughAhead = 9f;
        /// <summary>Pase al espacio: avance mínimo (m) del punto respecto de la pelota.</summary>
        public float ThroughMinGain = 6f;
        /// <summary>Pase al espacio: distancia mínima y máxima (m) del envío.</summary>
        public float ThroughMinDistance = 9f, ThroughMaxDistance = 36f;
        /// <summary>Pase al espacio: segundos de ventaja que el compañero le tiene que sacar al rival que antes llega.</summary>
        public float ThroughMargin = 0.6f;
        /// <summary>Pase al espacio: segundos de sobra que tiene que tener la línea del pase para que nadie la corte.</summary>
        public float ThroughLane = 1f;
        /// <summary>Pase al espacio: utilidad extra (se busca aunque arriesgue algo).</summary>
        public float ThroughBonus = 0.03f;
        /// <summary>Pase al espacio: cuánto se cierra hacia el arco el punto (0 = derecho, 1 = al arco).</summary>
        public float ThroughInward = 0.25f;
    }
}
