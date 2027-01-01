namespace Football.Game
{
    /// <summary>Lo que pasa en la cancha y decide qué botones se muestran (<see cref="TouchControls.SetContext"/>).</summary>
    public struct PadContext
    {
        /// <summary>Tu equipo tiene la pelota.</summary>
        public bool HasBall;
        /// <summary>La pelota está en tu campo: DESPEJE en lugar de TIRO, y PASE hacia arriba es un pase por alto en lugar de un centro.</summary>
        public bool OwnHalf;
        /// <summary>Manejas al arquero.</summary>
        public bool KeeperLocked;
        /// <summary>Tu equipo juega con arquero (en el 3 contra 3 no hay).</summary>
        public bool HasKeeper;
        /// <summary>Viene un centro tuyo por el aire: TIRO dice CABEZAZO.</summary>
        public bool Header;
        /// <summary>Ya conviene pulsar CABEZAZO.</summary>
        public bool HeaderReady;
        /// <summary>Córner en contra o pelota suelta en tu área: PASE y DESPEJAR en lugar de PRESIÓN y BARRER.</summary>
        public bool Clearing;
        /// <summary>Tu arquero tiene la pelota en las manos: AL PIE en lugar de FILTRADO.</summary>
        public bool InHands;
        /// <summary>El rival está cerca de tu arco: CAMBIAR mantenido hace salir al arquero.</summary>
        public bool CanRush;
        /// <summary>Penal o tiro libre con mira que te toca patear, o penal que te toca atajar.</summary>
        public PenaltyRole Penalty;
        /// <summary>Saque tuyo con la pelota quieta (córner, tiro libre, saque de arco): también se puede tirar con comba.</summary>
        public bool DeadBall;
        /// <summary>El saque es un córner propio.</summary>
        public bool CornerKick;
        /// <summary>El que le va a pegar es zurdo: el interior y el exterior del pie quedan al revés.</summary>
        public bool LeftFooted;

        /// <summary>Es la misma situación.</summary>
        /// <param name="other">Otra.</param>
        /// <returns>Verdadero si no hay que cambiar ningún botón.</returns>
        public bool Same(PadContext other) =>
            HasBall == other.HasBall && OwnHalf == other.OwnHalf && KeeperLocked == other.KeeperLocked && HasKeeper == other.HasKeeper && Header == other.Header && HeaderReady == other.HeaderReady
            && Clearing == other.Clearing && InHands == other.InHands && CanRush == other.CanRush && Penalty == other.Penalty
            && DeadBall == other.DeadBall && CornerKick == other.CornerKick && LeftFooted == other.LeftFooted;
    }
}
