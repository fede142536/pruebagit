using System;
using UnityEngine;

namespace Football.Game
{
    /// <summary>Lo que pinta la hinchada de un club: sus apodos y el nombre de su gente.</summary>
    [Serializable]
    public sealed class CrowdWords
    {
        /// <summary>Nombre del club, tal cual está en el archivo de equipos.</summary>
        public string Name;
        /// <summary>Apodo para las banderas de palo.</summary>
        public string Flag;
        /// <summary>Apodos cortos, para los trapos chicos.</summary>
        public string[] Short;
        /// <summary>Leyendas para los trapos largos.</summary>
        public string[] Long;
    }

    /// <summary>Cómo escribe la hinchada el nombre de su club: casi entero en el telón y con la palabra que lo identifica en las banderas.</summary>
    public static class ClubWords
    {
        private const int TifoLetters = 17, LoneWord = 4, FlagLetters = 10, JoinWord = 5;
        private static readonly string[] Links = { "DE", "DEL", "LA", "LAS", "LOS", "Y", "E", "DO", "DA" };

        [Serializable]
        private sealed class CrowdFile
        {
            public CrowdWords[] Clubs;
        }

        /// <summary>Apodos de la hinchada de un club (<c>Resources/crowd_words.json</c>).</summary>
        /// <param name="club">Nombre completo del club.</param>
        /// <returns>Lo que pinta, o null si ese club no está: usa su nombre y las frases de siempre.</returns>
        public static CrowdWords Crowd(string club)
        {
            TextAsset asset = Resources.Load<TextAsset>("crowd_words");
            CrowdFile file = asset != null ? JsonUtility.FromJson<CrowdFile>(asset.text) : null;
            foreach (CrowdWords words in file?.Clubs ?? Array.Empty<CrowdWords>())
            {
                if (words.Name == club)
                {
                    return words;
                }
            }

            return null;
        }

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
