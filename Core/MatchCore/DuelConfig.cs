using System;

namespace Football.Core.MatchCore
{
    /// <summary>
    /// Cómo se defiende al que encara con la pelota en cancha de once: quién le sale, quién lo cubre y cómo se cierran los demás (D-268).
    /// El 3 contra 3 conserva lo suyo.
    /// </summary>
    [Serializable]
    public sealed class DuelConfig
    {
        /// <summary>Parte de su velocidad punta que alcanza el que corre con la pelota, sin nada de regate: con ella se corre un poco menos que sin ella.</summary>
        public float CarrySpeed = 0.88f;
        /// <summary>Lo que le suma a esa parte el regate (0..1).</summary>
        public float CarrySkill = 0.08f;
        /// <summary>Un defensor está superado si queda estos metros más lejos de su arco que la pelota.</summary>
        public float BeatenMargin = 0.5f;
        /// <summary>Metros que cuenta de más un superado al elegir quién presiona: le sale el que está del lado del arco.</summary>
        public float BeatenCost = 14f;
        /// <summary>Velocidad hacia el arco (m/s) desde la que se considera que alguien encara.</summary>
        public float RunSpeed = 2.5f;
        /// <summary>Distancia al poseedor (m) desde la que el que está del lado del arco le sale en vez de seguir retrocediendo.</summary>
        public float EngageDistance = 3.2f;
        /// <summary>Segundos entre decisiones del que presiona (en Profesional; más lento en los niveles fáciles).</summary>
        public float ReactionSeconds = 0.1f;
        /// <summary>Distancia al arco (m) desde la que, si alguien encara, la defensa se cierra hacia el medio.</summary>
        public float CloseRange = 50f;
        /// <summary>Cuánto se corren hacia el camino al arco los que no lo marcan, si la pelota la lleva una persona (0..1).</summary>
        public float CloseWeight = 0.55f;
        /// <summary>Lo mismo si la lleva la IA, que encara menos y suelta la pelota antes.</summary>
        public float CloseWeightAi = 0.25f;
        /// <summary>Distancia al poseedor (m) hasta la que se cierran o vuelven corriendo.</summary>
        public float CloseReach = 18f;
        /// <summary>Faltas de la IA contra una persona: entra más seguido que antes, así que cada entrada es más limpia (en los niveles altos, más todavía).</summary>
        public float FoulScale = 0.35f;
        /// <summary>Faltas del que le sale de frente a uno que encara, en los demás casos: llega parado y no a la carrera.</summary>
        public float FacingFoulScale = 0.6f;
        /// <summary>Distancia (m) entre el arquero y la pelota, al patear una persona, desde la que cuenta que salió a achicar.</summary>
        public float KeeperCloseRange = 7f;
        /// <summary>Cuánto crece la ayuda del nivel (<see cref="DifficultyProfile.KeeperSave"/>) con el arquero encima.</summary>
        public float KeeperCloseBonus = 1.5f;
    }
}
