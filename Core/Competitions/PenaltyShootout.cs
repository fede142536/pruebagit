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
    /// Estado de una tanda de penales, disparo por disparo (la juegan la simulación rápida y el partido en 3D): cada equipo patea hasta 5 veces, alternando;
    /// termina antes si uno ya no puede alcanzar al otro. Si siguen empatados, desde el sexto disparo patea uno por equipo: si uno convierte y el otro falla,
    /// termina. Los cinco primeros pateadores de cada lista son los designados; el resto es el orden para la muerte súbita (si se acaba la lista, se repite).
    /// </summary>
    public sealed class ShootoutState
    {
        /// <summary>Rondas máximas de muerte súbita antes de cerrar la tanda a la fuerza (no ocurre con probabilidades razonables).</summary>
        public const int MaxSuddenDeathRounds = 200;

        private readonly IReadOnlyList<ShootoutTaker>[] _takers;
        private readonly int _kicksPerTeam, _first;
        private readonly int[] _taken = new int[2];
        private readonly int[] _goals = new int[2];

        /// <summary>Crea la tanda.</summary>
        /// <param name="home">Pateadores del local en orden (los cinco primeros son los designados).</param>
        /// <param name="away">Pateadores del visitante en orden.</param>
        /// <param name="kicksPerTeam">Disparos de la primera fase (5).</param>
        /// <param name="firstTeam">Equipo que patea primero (0 local, 1 visitante).</param>
        public ShootoutState(IReadOnlyList<ShootoutTaker> home, IReadOnlyList<ShootoutTaker> away, int kicksPerTeam, int firstTeam = 0)
        {
            if (home == null || away == null || home.Count == 0 || away.Count == 0)
            {
                throw new ArgumentException("Cada equipo necesita al menos un pateador.");
            }

            _takers = new[] { home, away };
            _kicksPerTeam = kicksPerTeam;
            _first = firstTeam == 1 ? 1 : 0;
        }

        /// <summary>Todos los disparos hechos hasta ahora, en orden.</summary>
        public ShootoutResult Result { get; } = new ShootoutResult();

        /// <summary>La tanda ya tiene ganador.</summary>
        public bool Decided { get; private set; }

        /// <summary>Equipo al que le toca patear (0 local, 1 visitante).</summary>
        public int NextTeam => _taken[0] == _taken[1] ? _first : 1 - _first;

        /// <summary>Penales convertidos por un equipo.</summary>
        /// <param name="team">Equipo.</param>
        public int Goals(int team) => _goals[team];

        /// <summary>Disparos hechos por un equipo.</summary>
        /// <param name="team">Equipo.</param>
        public int Taken(int team) => _taken[team];

        /// <summary>El pateador que corresponde al próximo disparo de un equipo.</summary>
        /// <param name="team">Equipo.</param>
        public ShootoutTaker TakerFor(int team) => _takers[team][_taken[team] % _takers[team].Count];

        /// <summary>El próximo disparo es de muerte súbita (después de los cinco de cada equipo).</summary>
        public bool InSuddenDeath => _taken[0] >= _kicksPerTeam && _taken[1] >= _kicksPerTeam;

        /// <summary>Anota el resultado del disparo del equipo al que le tocaba y decide si la tanda terminó.</summary>
        /// <param name="scored">Se convirtió.</param>
        public void Record(bool scored)
        {
            if (Decided)
            {
                return;
            }

            int team = NextTeam;
            ShootoutTaker taker = TakerFor(team);
            _taken[team]++;
            _goals[team] += scored ? 1 : 0;
            Result.Kicks.Add(new ShootoutKick { Team = team, PlayerId = taker.PlayerId, Number = _taken[team], Scored = scored });
            if (_taken[0] < _kicksPerTeam || _taken[1] < _kicksPerTeam)
            {
                // Primera fase: ¿alguno ya no puede alcanzar al otro con los disparos que le quedan?
                int leftHome = _kicksPerTeam - _taken[0], leftAway = _kicksPerTeam - _taken[1];
                Decided = _goals[0] > _goals[1] + leftAway || _goals[1] > _goals[0] + leftHome;
            }
            else if (_taken[0] == _taken[1])
            {
                Decided = _goals[0] != _goals[1]; // muerte súbita: se decide al terminar la pareja de disparos
                if (!Decided && _taken[0] - _kicksPerTeam >= MaxSuddenDeathRounds)
                {
                    ForceWinner();
                }
            }

            if (Decided)
            {
                Result.HomeGoals = _goals[0];
                Result.AwayGoals = _goals[1];
            }
        }

        private void ForceWinner()
        {
            // Una tanda interminable se define con un disparo más del local, convertido.
            var taker = TakerFor(0);
            _taken[0]++;
            _goals[0]++;
            Result.Kicks.Add(new ShootoutKick { Team = 0, PlayerId = taker.PlayerId, Number = _taken[0], Scored = true });
            Decided = true;
        }
    }

    /// <summary>Tanda de penales resuelta de una vez (simulación rápida) con las reglas de <see cref="ShootoutState"/>.</summary>
    public static class PenaltyShootout
    {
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
            var state = new ShootoutState(home, away, kicksPerTeam);
            float[] keepers = { homeKeeper, awayKeeper };
            while (!state.Decided)
            {
                int team = state.NextTeam;
                float chance = Chance(state.TakerFor(team).Quality, keepers[1 - team], baseChance, takerWeight, keeperWeight, range[0], range[1]);
                state.Record(rng.Chance(chance));
            }

            return state.Result;
        }
    }
}
