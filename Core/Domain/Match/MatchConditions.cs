using System;

namespace Football.Core.Domain
{
    /// <summary>Cómo dirige un árbitro.</summary>
    public enum RefereeStyle
    {
        /// <summary>Parejo: cobra lo que ve.</summary>
        Balanced,
        /// <summary>Deja jugar: cobra poco y amonesta menos.</summary>
        Lenient,
        /// <summary>Saca tarjetas enseguida y corta mucho.</summary>
        Strict,
        /// <summary>Se deja llevar por la tribuna: la duda es del local.</summary>
        Homer
    }

    /// <summary>Un árbitro de la lista (nombres inventados).</summary>
    [Serializable]
    public sealed class RefereeProfile
    {
        /// <summary>Nombre.</summary>
        public string Name;
        /// <summary>País.</summary>
        public string Country;
        /// <summary>Estilo.</summary>
        public RefereeStyle Style;

        /// <summary>Crea un árbitro vacío (lo usa la lectura del archivo).</summary>
        public RefereeProfile()
        {
        }

        /// <summary>Crea un árbitro.</summary>
        /// <param name="name">Nombre.</param>
        /// <param name="country">País.</param>
        /// <param name="style">Estilo.</param>
        public RefereeProfile(string name, string country, RefereeStyle style)
        {
            Name = name;
            Country = country;
            Style = style;
        }
    }

    /// <summary>
    /// Lo que rodea a un partido y pesa en el juego sin depender de los equipos: quién dirige, si hay VAR, cómo está el césped y a qué altura se juega.
    /// Lo leen el partido 3D y el simulador rápido, y se guarda con el partido a medias.
    /// </summary>
    public sealed class MatchConditions
    {
        /// <summary>Nombre del árbitro (vacío = sin designar).</summary>
        public string Referee = string.Empty;
        /// <summary>Cómo dirige.</summary>
        public RefereeStyle Style;
        /// <summary>Multiplicador de las faltas que cobra.</summary>
        public float FoulScale = 1f;
        /// <summary>Multiplicador de las tarjetas que saca.</summary>
        public float CardScale = 1f;
        /// <summary>Cuánto se inclina por el local (0 = nada; 0,2 = le cobra 20 % menos al local y 20 % más a la visita).</summary>
        public float HomeBias;
        /// <summary>El partido tiene VAR.</summary>
        public bool Var;
        /// <summary>Desgaste del césped (0 = impecable, 1 = destruido).</summary>
        public float PitchWear;
        /// <summary>Altura sobre el nivel del mar (m).</summary>
        public float Altitude;

        /// <summary>Multiplicador de faltas para un equipo.</summary>
        /// <param name="home">Es el local.</param>
        /// <param name="neutral">Nadie juega de local.</param>
        public float FoulsFor(bool home, bool neutral) => FoulScale * Lean(home, neutral);

        /// <summary>Multiplicador de tarjetas para un equipo.</summary>
        /// <param name="home">Es el local.</param>
        /// <param name="neutral">Nadie juega de local.</param>
        public float CardsFor(bool home, bool neutral) => CardScale * Lean(home, neutral);

        private float Lean(bool home, bool neutral) => neutral ? 1f : home ? 1f - HomeBias : 1f + HomeBias;
    }
}
