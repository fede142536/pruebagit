using System;

namespace Football.Core.MatchCore
{
    /// <summary>
    /// Reparto de los jugadores en un córner o un tiro libre al área en cancha de once (D-289): cuántos van a cabecear, quién espera el rebote y
    /// quiénes se quedan cuidando la contra. El 3 contra 3 conserva lo suyo.
    /// </summary>
    [Serializable]
    public sealed class BoxPlayConfig
    {
        /// <summary>Compañeros del que patea que se quedan atrás cuidando la contra.</summary>
        public int StayBack = 3;
        /// <summary>Cuántos más se quedan ganando por poco sobre la hora (y con la mentalidad más defensiva).</summary>
        public int ProtectStayMore = 1;
        /// <summary>Cuántos menos se quedan perdiendo por poco sobre la hora (y con la mentalidad más ofensiva).</summary>
        public int ChaseStayLess = 1;
        /// <summary>El arquero subió a cabecear: solo se quedan estos.</summary>
        public int KeeperUpStay = 1;
        /// <summary>Al área van por lo menos estos, aunque haya expulsados.</summary>
        public int MinInBox = 3;
        /// <summary>Rivales que quedan arriba para la contra.</summary>
        public int Outlets = 1;
        /// <summary>Con esta cantidad de defensores de campo disponibles, o menos, vuelven todos.</summary>
        public int OutletMinDefenders = 7;
        /// <summary>Defensores que esperan el rebote en la entrada de su área.</summary>
        public int RimDefenders = 1;
        /// <summary>Metros más acá de la mitad de la cancha (en su campo) en los que espera el que queda arriba.</summary>
        public float OutletDepth = 7f;
        /// <summary>Corrimiento del que queda arriba hacia el lado del córner (m).</summary>
        public float OutletSide = 8f;
        /// <summary>El que lo marca se para a estos metros, del lado de su propio arco.</summary>
        public float OutletMarkGap = 2.5f;
        /// <summary>El último queda estos metros detrás de la mitad de la cancha.</summary>
        public float LastManDepth = 9f;
        /// <summary>Corrimiento del último hacia el lado contrario al del córner (m).</summary>
        public float LastManSide = 6f;
        /// <summary>El que corta el primer pase de la contra espera a esta distancia del arco rival (m).</summary>
        public float ScreenDepth = 33f;
        /// <summary>Si se queda uno más, a esta distancia del arco rival (m).</summary>
        public float ExtraDepth = 42f;
        /// <summary>El que espera el rebote al borde del área: distancia al arco (m).</summary>
        public float EdgeDepth = 20f;
        /// <summary>El defensor que espera el rebote: distancia a su arco (m).</summary>
        public float RimDepth = 17f;
        /// <summary>Separación a lo ancho entre los que marcan en zona (m); el mejor de cabeza va al medio.</summary>
        public float ZoneSpacing = 3.2f;
        /// <summary>Después del saque, cada uno sostiene su tarea hasta estos segundos: así el que rechaza no deja libres a los que quedaron en el área.</summary>
        public float HoldSeconds = 8f;
        /// <summary>…o hasta que la pelota se aleja a más de estos metros de la línea de fondo.</summary>
        public float HoldRange = 34f;
        /// <summary>Sacada la pelota, los de los palos salen hasta esta distancia de la línea (m).</summary>
        public float PostStepOut = 2f;
        /// <summary>Mientras se juega el centro, cuánto se le pega un defensor al rival que tiene dentro del área (0 = se queda en su zona, 1 = encima).</summary>
        public float HoldMark = 0.7f;
        /// <summary>A más de estos metros de esa marca, va corriendo a fondo.</summary>
        public float HoldMarkSprint = 2f;
        /// <summary>Lo que suma un central o un delantero al elegir quién va a cabecear.</summary>
        public float BoxRoleBonus = 0.15f;
        /// <summary>Lo que resta un lateral: se queda antes que los demás.</summary>
        public float FullBackStayBonus = 0.2f;
        /// <summary>Lo que suma un delantero o un extremo al elegir quién queda arriba.</summary>
        public float OutletRoleBonus = 0.3f;
    }
}
