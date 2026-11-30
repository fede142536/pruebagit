using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Nombres de la espalda de las camisetas: una textura R8 chica y compartida (una fila por jugador del partido) con el apellido escrito por código con una
    /// fuente de puntos de 5×7, publicada como la textura global <c>_FootballNames</c>. Como el atlas del dorsal, al ser global el material de los jugadores
    /// sigue siendo uno solo y no hace falta <c>MaterialPropertyBlock</c>. Cada vértice de la espalda lleva el número de fila (en el canal de decales).
    /// </summary>
    public static class PlayerNames
    {
        /// <summary>Filas de la textura (jugadores que pueden tener nombre a la vez).</summary>
        public const int Rows = 32;
        /// <summary>Ancho de la textura en píxeles.</summary>
        public const int Width = 128;
        /// <summary>Alto de cada fila en píxeles (la letra mide 7 y el resto es margen).</summary>
        public const int RowHeight = 10;
        /// <summary>Letras que entran en una fila.</summary>
        public const int MaxLetters = 12;

        private const int GlyphWidth = 5, GlyphHeight = 7, Advance = 6, GlyphBottom = 2;
        private static readonly int NamesId = Shader.PropertyToID("_FootballNames");
        private static readonly List<string> Names = new List<string>();
        private static Texture2D _texture;

        private static readonly Dictionary<char, string[]> Font = BuildFont();

        /// <summary>Vacía la lista (partido nuevo).</summary>
        public static void Reset()
        {
            Names.Clear();
        }

        /// <summary>Anota un apellido y devuelve su número (de 1 en adelante; 0 = sin nombre, para guardarlo en <c>PlayerLook.NameSlot</c>).</summary>
        /// <param name="fullName">Nombre completo o apellido; se usa la última palabra, en mayúsculas y sin tildes.</param>
        public static int Register(string fullName)
        {
            string surname = Surname(fullName);
            if (surname.Length == 0 || Names.Count >= Rows && !Names.Contains(surname))
            {
                return 0;
            }

            int index = Names.IndexOf(surname);
            if (index < 0)
            {
                Names.Add(surname);
                index = Names.Count - 1;
            }

            return index + 1;
        }

        /// <summary>Apellido para la camiseta: la última palabra en mayúsculas, sin tildes y con las letras que la fuente sabe dibujar.</summary>
        public static string Surname(string fullName)
        {
            if (string.IsNullOrWhiteSpace(fullName))
            {
                return string.Empty;
            }

            string[] words = fullName.Trim().Split(' ');
            string last = words[words.Length - 1];
            var sb = new StringBuilder();
            foreach (char raw in last.ToUpperInvariant())
            {
                char c = Strip(raw);
                if (Font.ContainsKey(c) && sb.Length < MaxLetters)
                {
                    sb.Append(c);
                }
            }

            return sb.ToString();
        }

        /// <summary>Arma la textura con los nombres anotados y la publica para los shaders.</summary>
        public static void Publish()
        {
            if (_texture == null)
            {
                _texture = new Texture2D(Width, Rows * RowHeight, TextureFormat.R8, false) { name = "FootballNames", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            }

            _texture.LoadRawTextureData(Render());
            _texture.Apply(false, false);
            Shader.SetGlobalTexture(NamesId, _texture);
        }

        /// <summary>Píxeles de la textura (fila 0 = abajo): cada apellido centrado en su fila. Público para probarlo sin Unity.</summary>
        public static byte[] Render()
        {
            var pixels = new byte[Width * Rows * RowHeight];
            for (int row = 0; row < Names.Count; row++)
            {
                string name = Names[row];
                int textWidth = name.Length * Advance - (Advance - GlyphWidth);
                int x0 = (Width - textWidth) / 2;
                for (int i = 0; i < name.Length; i++)
                {
                    string[] glyph = Font[name[i]];
                    for (int gy = 0; gy < GlyphHeight; gy++)
                    {
                        for (int gx = 0; gx < GlyphWidth; gx++)
                        {
                            if (glyph[gy][gx] != '#')
                            {
                                continue;
                            }

                            int x = x0 + i * Advance + gx;
                            int y = row * RowHeight + GlyphBottom + (GlyphHeight - 1 - gy); // la fila 0 del glifo es la de arriba
                            pixels[y * Width + x] = 255;
                        }
                    }
                }
            }

            return pixels;
        }

        private static char Strip(char c)
        {
            switch (c)
            {
                case 'Á': case 'À': case 'Ä': case 'Â': return 'A';
                case 'É': case 'È': case 'Ë': case 'Ê': return 'E';
                case 'Í': case 'Ì': case 'Ï': case 'Î': return 'I';
                case 'Ó': case 'Ò': case 'Ö': case 'Ô': return 'O';
                case 'Ú': case 'Ù': case 'Ü': case 'Û': return 'U';
                case 'Ñ': return 'N';
                case 'Ç': return 'C';
                default: return c;
            }
        }

        private static Dictionary<char, string[]> BuildFont()
        {
            return new Dictionary<char, string[]>
            {
                { 'A', new[] { ".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" } },
                { 'B', new[] { "####.", "#...#", "#...#", "####.", "#...#", "#...#", "####." } },
                { 'C', new[] { ".####", "#....", "#....", "#....", "#....", "#....", ".####" } },
                { 'D', new[] { "####.", "#...#", "#...#", "#...#", "#...#", "#...#", "####." } },
                { 'E', new[] { "#####", "#....", "#....", "####.", "#....", "#....", "#####" } },
                { 'F', new[] { "#####", "#....", "#....", "####.", "#....", "#....", "#...." } },
                { 'G', new[] { ".####", "#....", "#....", "#.###", "#...#", "#...#", ".###." } },
                { 'H', new[] { "#...#", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" } },
                { 'I', new[] { "#####", "..#..", "..#..", "..#..", "..#..", "..#..", "#####" } },
                { 'J', new[] { "..###", "...#.", "...#.", "...#.", "...#.", "#..#.", ".##.." } },
                { 'K', new[] { "#...#", "#..#.", "#.#..", "##...", "#.#..", "#..#.", "#...#" } },
                { 'L', new[] { "#....", "#....", "#....", "#....", "#....", "#....", "#####" } },
                { 'M', new[] { "#...#", "##.##", "#.#.#", "#.#.#", "#...#", "#...#", "#...#" } },
                { 'N', new[] { "#...#", "##..#", "#.#.#", "#..##", "#...#", "#...#", "#...#" } },
                { 'O', new[] { ".###.", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." } },
                { 'P', new[] { "####.", "#...#", "#...#", "####.", "#....", "#....", "#...." } },
                { 'Q', new[] { ".###.", "#...#", "#...#", "#...#", "#.#.#", "#..#.", ".##.#" } },
                { 'R', new[] { "####.", "#...#", "#...#", "####.", "#.#..", "#..#.", "#...#" } },
                { 'S', new[] { ".####", "#....", "#....", ".###.", "....#", "....#", "####." } },
                { 'T', new[] { "#####", "..#..", "..#..", "..#..", "..#..", "..#..", "..#.." } },
                { 'U', new[] { "#...#", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." } },
                { 'V', new[] { "#...#", "#...#", "#...#", "#...#", "#...#", ".#.#.", "..#.." } },
                { 'W', new[] { "#...#", "#...#", "#...#", "#.#.#", "#.#.#", "##.##", "#...#" } },
                { 'X', new[] { "#...#", "#...#", ".#.#.", "..#..", ".#.#.", "#...#", "#...#" } },
                { 'Y', new[] { "#...#", "#...#", ".#.#.", "..#..", "..#..", "..#..", "..#.." } },
                { 'Z', new[] { "#####", "....#", "...#.", "..#..", ".#...", "#....", "#####" } },
                { '-', new[] { ".....", ".....", ".....", "#####", ".....", ".....", "....." } },
                { '\'', new[] { "..#..", "..#..", ".....", ".....", ".....", ".....", "....." } },
                { '.', new[] { ".....", ".....", ".....", ".....", ".....", "..#..", "..#.." } }
            };
        }
    }
}
