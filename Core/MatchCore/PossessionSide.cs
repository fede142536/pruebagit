namespace Football.Core.MatchCore
{
    /// <summary>
    /// Dice si un equipo está atacando o defendiendo, para mostrarle los botones que corresponden. Con el balón en los pies de alguien es
    /// inmediato; con el balón suelto se mantiene lo que había, para que un rebote no cambie los botones debajo del dedo.
    /// </summary>
    public sealed class PossessionSide
    {
        /// <summary>Valor de «nadie» en los parámetros de <see cref="Update"/>.</summary>
        public const int Nobody = -1;

        private readonly int _team;
        private readonly float _grace;
        private float _lost;

        /// <summary>Crea el seguimiento de un equipo.</summary>
        /// <param name="team">Equipo (0 o 1).</param>
        /// <param name="grace">Segundos que se sigue atacando después de que un rival desvía el balón sin quedárselo.</param>
        public PossessionSide(int team, float grace)
        {
            _team = team;
            _grace = grace;
        }

        /// <summary>El equipo ataca (si no, defiende).</summary>
        public bool Attacking { get; private set; } = true;

        /// <summary>Fija la situación (al empezar un partido).</summary>
        /// <param name="attacking">Empieza con el balón.</param>
        public void Reset(bool attacking)
        {
            Attacking = attacking;
            _lost = 0f;
        }

        /// <summary>Actualiza la situación.</summary>
        /// <param name="owner">Equipo del jugador que lleva el balón, o <see cref="Nobody"/> si está suelto.</param>
        /// <param name="toucher">Equipo del último que lo tocó, o <see cref="Nobody"/>.</param>
        /// <param name="restart">Equipo que saca si el juego está detenido, o <see cref="Nobody"/> si está en marcha.</param>
        /// <param name="deltaTime">Segundos desde la última vez.</param>
        /// <returns><c>true</c> si ataca.</returns>
        public bool Update(int owner, int toucher, int restart, float deltaTime)
        {
            int holder = restart != Nobody ? restart : owner;
            if (holder != Nobody)
            {
                Reset(holder == _team);
            }
            else if (Attacking && toucher != Nobody && toucher != _team)
            {
                _lost += deltaTime;
                if (_lost >= _grace)
                {
                    Reset(false);
                }
            }
            else
            {
                _lost = 0f;
            }

            return Attacking;
        }
    }
}
