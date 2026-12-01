using System;

namespace Football.Core.MatchCore
{
    /// <summary>
    /// «Momento» del partido: cuánto viene empujando cada equipo (remates, córners, palos, goles, balón en campo rival), con memoria corta que se enfría sola.
    /// Es solo informativo —el público se agita y la pantalla lo muestra—, no modifica a la IA ni la física, así que no cambia el balance del juego.
    /// </summary>
    public sealed class MatchMomentum
    {
        private readonly MomentumConfig _config;
        private readonly float[] _value = new float[2];

        /// <summary>Crea el medidor.</summary>
        /// <param name="config">Parámetros.</param>
        public MatchMomentum(MomentumConfig config)
        {
            _config = config;
        }

        /// <summary>Empuje de un equipo, de 0 (nada) a 1 (asedio).</summary>
        /// <param name="team">Equipo (0 o 1).</param>
        public float Of(int team) => _value[team];

        /// <summary>Quién lleva la delantera: de −1 (domina el equipo 1) a +1 (domina el equipo 0).</summary>
        public float Balance => Math.Max(-1f, Math.Min(1f, _value[0] - _value[1]));

        /// <summary>Vuelve a cero (al empezar un tiempo o un partido).</summary>
        public void Reset()
        {
            _value[0] = _value[1] = 0f;
        }

        /// <summary>Anota una jugada del partido.</summary>
        /// <param name="type">Tipo de jugada.</param>
        /// <param name="team">Equipo del evento (el que remata, saca el córner, mete el gol o el arquero que ataja).</param>
        public void OnEvent(MatchEventType type, int team)
        {
            if (team < 0 || team > 1)
            {
                return;
            }

            switch (type)
            {
                case MatchEventType.Shot: Add(team, _config.Shot); break;
                case MatchEventType.Woodwork: Add(team, _config.Woodwork); break;
                case MatchEventType.Corner: Add(team, _config.Corner); break;
                case MatchEventType.Save: Add(1 - team, _config.Save); break;   // el evento es del arquero: el que atacaba es el otro
                case MatchEventType.Goal:
                    Add(team, _config.Goal);
                    Add(1 - team, -_config.Goal);
                    break;
                case MatchEventType.RedCard:
                    Add(team, -_config.RedCard);
                    Add(1 - team, _config.RedCard);
                    break;
            }
        }

        /// <summary>Pasa el tiempo: enfría el momento y suma el balón en campo rival.</summary>
        /// <param name="dt">Segundos.</param>
        /// <param name="possessionTeam">Equipo con el balón, o −1.</param>
        /// <param name="progress">Avance del balón para ese equipo (0 = su arco, 1 = el rival).</param>
        public void Update(float dt, int possessionTeam, float progress)
        {
            float decay = (float)Math.Pow(0.5, dt / Math.Max(1f, _config.HalfLifeSeconds));
            _value[0] *= decay;
            _value[1] *= decay;
            if (possessionTeam >= 0 && progress >= _config.FinalThirdProgress)
            {
                Add(possessionTeam, _config.FinalThirdPerSecond * dt);
            }
        }

        private void Add(int team, float amount)
        {
            _value[team] = Math.Max(0f, Math.Min(1f, _value[team] + amount));
        }
    }
}
