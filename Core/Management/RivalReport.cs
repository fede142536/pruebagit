using System.Collections.Generic;

namespace Football.Core.Management
{
    /// <summary>Un jugador clave del rival.</summary>
    public sealed class RivalPlayer
    {
        /// <summary>Jugador.</summary>
        public int PlayerId;
        /// <summary>Nombre.</summary>
        public string Name = string.Empty;
        /// <summary>Posición (texto de la clave de posición).</summary>
        public string Position = string.Empty;
        /// <summary>Valoración.</summary>
        public int Overall;
        /// <summary>Goles de la temporada.</summary>
        public int Goals;
        /// <summary>Asistencias de la temporada.</summary>
        public int Assists;
    }

    /// <summary>Informe previo del rival: su momento, sus figuras, sus puntos fuertes y débiles y qué conviene hacer.</summary>
    public sealed class RivalReport
    {
        /// <summary>Club.</summary>
        public int ClubId;
        /// <summary>Nombre del club.</summary>
        public string Name = string.Empty;
        /// <summary>Puesto en la tabla anual (0 si no hay).</summary>
        public int Position;
        /// <summary>Partidos y puntos.</summary>
        public int Played, Points;
        /// <summary>Goles a favor y en contra por partido.</summary>
        public float GoalsForAverage, GoalsAgainstAverage;
        /// <summary>Resultados de los últimos partidos, del más viejo al más nuevo: G (ganó), E (empató), P (perdió).</summary>
        public string Form = string.Empty;
        /// <summary>Figuras del rival (las de mayor valoración).</summary>
        public readonly List<RivalPlayer> KeyPlayers = new List<RivalPlayer>();
        /// <summary>Goleador y mejor asistidor del rival (pueden ser null si todavía no hay).</summary>
        public RivalPlayer TopScorer, TopAssister;
        /// <summary>Línea más fuerte y más débil (clave de texto: <c>line.defence</c>, <c>line.midfield</c>, <c>line.attack</c>).</summary>
        public string StrongestLine = string.Empty, WeakestLine = string.Empty;
        /// <summary>Valoración media de esas líneas.</summary>
        public float StrongestLineValue, WeakestLineValue;
        /// <summary>A qué juega (nombre del estilo; clave de texto <c>style.*</c>).</summary>
        public string Style = string.Empty;
        /// <summary>Con qué dibujo juega.</summary>
        public string Formation = string.Empty;
        /// <summary>Es peligroso en la pelota parada.</summary>
        public bool SetPieces;
        /// <summary>Jugadores que no pueden jugar (lesionados o sancionados).</summary>
        public int Unavailable;
        /// <summary>Consejos (clave de texto <c>rival.advice.*</c> y datos).</summary>
        public readonly List<Insight> Advice = new List<Insight>();
    }
}
