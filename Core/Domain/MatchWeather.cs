namespace Football.Core.Domain
{
    /// <summary>Cielo del día de un partido.</summary>
    public enum MatchWeather
    {
        /// <summary>Despejado.</summary>
        Sunny,
        /// <summary>Nublado.</summary>
        Cloudy,
        /// <summary>Lluvia.</summary>
        Rain,
        /// <summary>Partido de noche: solo cambia la imagen (focos y estadio iluminado), el juego es el mismo que con cielo despejado.</summary>
        Night
    }
}
