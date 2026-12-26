using System.Globalization;

namespace Football.Core.Career
{
    /// <summary>
    /// Cómo se juegan los partidos 3D de una carrera: dificultad, duración y velocidad. Son posiciones en las listas que ofrece el juego (las mismas de los ajustes
    /// generales); quien las lee se encarga de que estén dentro de su lista.
    /// </summary>
    public readonly struct CareerMatchOptions
    {
        private const char Separator = ' ';
        private const int Fields = 3;

        /// <summary>Crea las opciones.</summary>
        /// <param name="difficulty">Dificultad de los rivales.</param>
        /// <param name="length">Minutos por tiempo.</param>
        /// <param name="speed">Velocidad del juego.</param>
        public CareerMatchOptions(int difficulty, int length, int speed)
        {
            Difficulty = difficulty;
            Length = length;
            Speed = speed;
        }

        /// <summary>Dificultad de los rivales (0 = la más fácil).</summary>
        public int Difficulty { get; }

        /// <summary>Minutos por tiempo (0 = los más cortos).</summary>
        public int Length { get; }

        /// <summary>Velocidad del juego (0 = la más lenta).</summary>
        public int Speed { get; }

        /// <summary>Las mismas opciones con otra dificultad.</summary>
        /// <param name="value">Dificultad.</param>
        public CareerMatchOptions WithDifficulty(int value) => new CareerMatchOptions(value, Length, Speed);

        /// <summary>Las mismas opciones con otra duración.</summary>
        /// <param name="value">Minutos por tiempo.</param>
        public CareerMatchOptions WithLength(int value) => new CareerMatchOptions(Difficulty, value, Speed);

        /// <summary>Las mismas opciones con otra velocidad.</summary>
        /// <param name="value">Velocidad.</param>
        public CareerMatchOptions WithSpeed(int value) => new CareerMatchOptions(Difficulty, Length, value);

        /// <summary>Texto con el que se guardan en la partida.</summary>
        internal string Serialize() =>
            string.Join(Separator.ToString(), Difficulty.ToString(CultureInfo.InvariantCulture), Length.ToString(CultureInfo.InvariantCulture), Speed.ToString(CultureInfo.InvariantCulture));

        /// <summary>Lee lo guardado; null si falta o no se entiende (la carrera usa entonces los ajustes generales).</summary>
        /// <param name="text">Texto guardado.</param>
        internal static CareerMatchOptions? Parse(string text)
        {
            string[] parts = (text ?? string.Empty).Split(Separator);
            var values = new int[Fields];
            if (parts.Length != Fields)
            {
                return null;
            }

            for (int i = 0; i < Fields; i++)
            {
                if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out values[i]))
                {
                    return null;
                }
            }

            return new CareerMatchOptions(values[0], values[1], values[2]);
        }
    }
}
