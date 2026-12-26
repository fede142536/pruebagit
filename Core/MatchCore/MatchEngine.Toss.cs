using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    public sealed partial class MatchEngine
    {
        private const string TossStream = "toss";

        /// <summary>Equipo que saca del medio en el primer tiempo (en el segundo saca el otro).</summary>
        public int FirstKickoff { get; private set; }

        /// <summary>Hacia dónde ataca el equipo 0 en el primer tiempo: +1 o −1.</summary>
        public float FirstDirection { get; private set; } = 1f;

        /// <summary>
        /// Sorteo antes del partido: quién saca y hacia qué arco ataca cada uno. Quien gana la moneda elige una cosa y la otra queda para el rival, así que las dos
        /// son independientes. Sin llamarlo saca el equipo 0 atacando hacia +X (simulaciones y pruebas). Sale de un azar propio: no cambia el resto del partido
        /// y con la misma semilla da siempre lo mismo.
        /// </summary>
        public void Toss()
        {
            IRandom coin = _rng.Fork(TossStream);
            SetToss(coin.NextInt(0, 2), coin.NextInt(0, 2) == 0 ? 1f : -1f);
            PlaceForKickoff(FirstKickoff);
        }

        private void SetToss(int kickoff, float direction)
        {
            FirstKickoff = kickoff;
            FirstDirection = direction;
            FaceTheGoals();
        }

        /// <summary>Quién saca del medio al empezar una parte.</summary>
        private int KicksOff(int half) => half % 2 == 1 ? FirstKickoff : 1 - FirstKickoff;

        /// <summary>Hacia dónde ataca cada uno en la parte en curso: cambian de arco en cada una.</summary>
        private void FaceTheGoals()
        {
            Teams[0].AttackDirection = Half % 2 == 1 ? FirstDirection : -FirstDirection;
            Teams[1].AttackDirection = -Teams[0].AttackDirection;
        }

        /// <summary>En el descanso se recupera una parte de lo gastado en la cancha, nunca más que lo que se tenía al entrar.</summary>
        /// <param name="share">Fracción de lo gastado que vuelve.</param>
        private void Rest(float share)
        {
            for (int i = 0; i < Players.Length; i++)
            {
                MatchPlayer p = Players[i];
                p.Stamina += share * Math.Max(0f, p.StartStamina(Config.Player) - p.Stamina);
            }
        }
    }
}
