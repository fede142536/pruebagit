using System;
using System.Collections.Generic;
using Football.Core.Common;

namespace Football.Core.Competitions
{
    /// <summary>Un pateador de la tanda: su identificador y su calidad (0 a 1, de Finishing y Composure).</summary>
    public readonly struct ShootoutTaker
    {
        /// <summary>Identificador del jugador.</summary>
        public readonly int PlayerId;
        /// <summary>Calidad del pateador, de 0 a 1.</summary>
        public readonly float Quality;

        /// <summary>Crea un pateador.</summary>
        /// <param name="playerId">Identificador del jugador.</param>
        /// <param name="quality">Calidad de 0 a 1.</param>
        public ShootoutTaker(int playerId, float quality)
        {
            PlayerId = playerId;
            Quality = quality;
        }
    }

    /// <summary>Un disparo de la tanda.</summary>
    public sealed class ShootoutKick
    {
        /// <summary>Equipo que patea (0 local, 1 visitante).</summary>
        public int Team;
        /// <summary>Pateador.</summary>
        public int PlayerId;
        /// <summary>Número de disparo de ese equipo (desde 1).</summary>
        public int Number;
        /// <summary>Se convirtió.</summary>
        public bool Scored;
    }

    /// <summary>Resultado de una tanda de penales.</summary>
    public sealed class ShootoutResult
    {
        /// <summary>Todos los disparos, en orden.</summary>
        public readonly List<ShootoutKick> Kicks = new List<ShootoutKick>();
        /// <summary>Penales convertidos por el local.</summary>
        public int HomeGoals;
        /// <summary>Penales convertidos por el visitante.</summary>
        public int AwayGoals;
        /// <summary>Equipo ganador (0 local, 1 visitante).</summary>
        public int Winner => HomeGoals > AwayGoals ? 0 : 1;
    }

    /// <summary>
    /// Tanda de penales con las reglas del reglamento: cada equipo patea hasta 5 veces, alternando; termina antes si uno ya no puede alcanzar
    /// al otro. Si siguen empatados, desde el sexto disparo patea uno por equipo: si uno convierte y el otro falla, termina y gana el que
    /// convirtió. Los cinco primeros pateadores de cada lista son los designados; el resto de la lista es el orden para la muerte súbita
    /// (si se acaba la lista se vuelve a empezar).
    /// </summary>
    public static class PenaltyShootout
    {
        private const int MaxSuddenDeathRounds = 200;

        /// <summary>Probabilidad de convertir un penal.</summary>
        /// <param name="takerQuality">Calidad del pateador (0 a 1).</param>
        /// <param name="keeperQuality">Calidad del arquero (0 a 1).</param>
        /// <param name="baseChance">Probabilidad base.</param>
        /// <param name="takerWeight">Peso del pateador.</param>
        /// <param name="keeperWeight">Peso del arquero.</param>
        /// <param name="min">Piso.</param>
        /// <param name="max">Techo.</param>
        public static float Chance(float takerQuality, float keeperQuality, float baseChance, float takerWeight, float keeperWeight, float min, float max) =>
            MathUtil.Clamp(baseChance + takerWeight * (takerQuality - 0.5f) - keeperWeight * (keeperQuality - 0.5f), min, max);

        /// <summary>Juega la tanda.</summary>
        /// <param name="home">Pateadores del local en orden (los cinco primeros son los designados).</param>
        /// <param name="away">Pateadores del visitante en orden.</param>
        /// <param name="homeKeeper">Calidad del arquero local (0 a 1).</param>
        /// <param name="awayKeeper">Calidad del arquero visitante (0 a 1).</param>
        /// <param name="rng">Azar con semilla.</param>
        /// <param name="kicksPerTeam">Disparos de la primera fase (5).</param>
        /// <param name="baseChance">Probabilidad base de convertir.</param>
        /// <param name="takerWeight">Peso del pateador.</param>
        /// <param name="keeperWeight">Peso del arquero.</param>
        /// <param name="range">Piso y techo de la probabilidad.</param>
        public static ShootoutResult Run(IReadOnlyList<ShootoutTaker> home, IReadOnlyList<ShootoutTaker> away, float homeKeeper, float awayKeeper, IRandom rng,
            int kicksPerTeam, float baseChance, float takerWeight, float keeperWeight, float[] range)
        {
            if (home == null || away == null || home.Count == 0 || away.Count == 0)
            {
                throw new ArgumentException("Cada equipo necesita al menos un pateador.");
            }

            var result = new ShootoutResult();
            IReadOnlyList<ShootoutTaker>[] takers = { home, away };
            float[] keepers = { homeKeeper, awayKeeper };
            int[] goals = new int[2];
            int[] taken = new int[2];

            void Kick(int team)
            {
                ShootoutTaker t = takers[team][taken[team] % takers[team].Count];
                float chance = Chance(t.Quality, keepers[1 - team], baseChance, takerWeight, keeperWeight, range[0], range[1]);
                bool scored = rng.Chance(chance);
                taken[team]++;
                goals[team] += scored ? 1 : 0;
                result.Kicks.Add(new ShootoutKick { Team = team, PlayerId = t.PlayerId, Number = taken[team], Scored = scored });
            }

            bool decided = false;
            for (int round = 0; round < kicksPerTeam && !decided; round++)
            {
                for (int team = 0; team < 2 && !decided; team++)
                {
                    Kick(team);
                    // ¿Alguno ya no puede alcanzar al otro con los disparos que le quedan?
                    int leftHome = kicksPerTeam - taken[0], leftAway = kicksPerTeam - taken[1];
                    decided = goals[0] > goals[1] + leftAway || goals[1] > goals[0] + leftHome;
                }
            }

            for (int round = 0; !decided && goals[0] == goals[1] && round < MaxSuddenDeathRounds; round++)
            {
                Kick(0);
                Kick(1);
            }

            if (goals[0] == goals[1])
            {
                Kick(0); // seguro: una tanda interminable (no ocurre con probabilidades razonables) se define con un disparo más del local, convertido
                goals[0] += result.Kicks[result.Kicks.Count - 1].Scored ? 0 : 1;
                result.Kicks[result.Kicks.Count - 1].Scored = true;
            }

            result.HomeGoals = goals[0];
            result.AwayGoals = goals[1];
            return result;
        }
    }
}
