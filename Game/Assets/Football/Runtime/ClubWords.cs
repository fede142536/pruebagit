using System;

namespace Football.Game
{
    /// <summary>Cómo escribe la hinchada el nombre de su club: casi entero en el telón y con la palabra que lo identifica en las banderas.</summary>
    public static class ClubWords
    {
        private const int TifoLetters = 17, LoneWord = 4, FlagLetters = 10, JoinWord = 5;
        private static readonly string[] Links = { "DE", "DEL", "LA", "LAS", "LOS", "Y", "E", "DO", "DA" };

        /// <summary>Nombre para el telón: todas las palabras que entran, sin terminar en una preposición.</summary>
        /// <param name="name">Nombre del club.</param>
        /// <param name="code">Sigla, por si no hay nombre.</param>
        /// <returns>El nombre en mayúsculas.</returns>
        public static string Tifo(string name, string code)
        {
            string[] words = Split(name);
            int count = words.Length;
            while (count > 1 && (Length(words, count) > TifoLetters || Array.IndexOf(Links, words[count - 1]) >= 0))
            {
                count--;
            }

            return count > 0 ? string.Join(" ", words, 0, count) : Upper(code);
        }

        /// <summary>Nombre para las banderas: la primera palabra, o las dos primeras si la primera sola no dice nada («San», «Los») o si las dos son cortas.</summary>
        /// <param name="name">Nombre del club.</param>
        /// <param name="code">Sigla, por si no hay nombre.</param>
        /// <returns>El nombre en mayúsculas.</returns>
        public static string Flag(string name, string code)
        {
            string[] words = Split(name);
            if (words.Length == 0)
            {
                return Upper(code);
            }

            bool join = words.Length > 1 && Array.IndexOf(Links, words[1]) < 0 && (words[0].Length < LoneWord || (words[0].Length <= JoinWord && Length(words, 2) <= FlagLetters));
            return join ? words[0] + " " + words[1] : words[0];
        }

        private static string[] Split(string name)
        {
            string text = Upper(name);
            int note = text.IndexOf('(');
            return (note >= 0 ? text.Substring(0, note) : text).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        }

        private static int Length(string[] words, int count)
        {
            int length = count - 1;
            for (int i = 0; i < count; i++)
            {
                length += words[i].Length;
            }

            return length;
        }

        private static string Upper(string text) => (text ?? string.Empty).Trim().ToUpperInvariant();
    }
}
