using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Football.Game
{
    /// <summary>Rectángulo de color de una <see cref="BannerArt"/> (en celdas; el origen es la esquina de arriba a la izquierda).</summary>
    public struct ArtRect
    {
        /// <summary>Columna de la esquina izquierda.</summary>
        public int X;
        /// <summary>Fila de la esquina de arriba.</summary>
        public int Y;
        /// <summary>Ancho en celdas.</summary>
        public int Width;
        /// <summary>Alto en celdas.</summary>
        public int Height;
        /// <summary>Color.</summary>
        public Color Color;
    }

    /// <summary>
    /// Imagen hecha de celdas de color para trapos, banderones y carteles del estadio: fondo con el diseño de la camiseta, texto con una fuente de píxeles de 5×7,
    /// escudo de camiseta y busto de ídolo (genérico, sin parecerse a nadie). No usa texturas: <see cref="Rects"/> junta las celdas vecinas del mismo color en
    /// pocos rectángulos, que el estadio dibuja como cajas. Es geometría pura (sin Unity), así se prueba y se ve en imágenes de control.
    /// </summary>
    public sealed class BannerArt
    {
        /// <summary>Ancho y alto de una letra, en celdas, con escala 1.</summary>
        public const int GlyphWidth = 5, GlyphHeight = 7;

        /// <summary>Color del contorno del escudo y de los ojos.</summary>
        public static readonly Color Ink = new Color(0.07f, 0.07f, 0.09f);

        private static readonly Color Mouth = new Color(0.55f, 0.22f, 0.22f);
        private static readonly Dictionary<char, string> Font = CreateFont();

        private readonly int[] _cells;
        private readonly List<Color> _palette = new List<Color>();
        private readonly int _background;

        /// <summary>Crea una imagen con un color de fondo.</summary>
        /// <param name="width">Ancho en celdas.</param>
        /// <param name="height">Alto en celdas.</param>
        /// <param name="background">Color de fondo.</param>
        public BannerArt(int width, int height, Color background)
        {
            Width = width;
            Height = height;
            _cells = new int[width * height];
            int zero = Index(background);
            _background = zero;
            for (int i = 0; i < _cells.Length; i++)
            {
                _cells[i] = zero;
            }
        }

        /// <summary>Ancho en celdas.</summary>
        public int Width { get; }

        /// <summary>Alto en celdas.</summary>
        public int Height { get; }

        /// <summary>Pinta un rectángulo (se recorta a la imagen).</summary>
        /// <param name="x">Columna de la esquina izquierda.</param>
        /// <param name="y">Fila de la esquina de arriba.</param>
        /// <param name="w">Ancho.</param>
        /// <param name="h">Alto.</param>
        /// <param name="color">Color.</param>
        public void Fill(int x, int y, int w, int h, Color color)
        {
            int index = Index(color);
            for (int j = System.Math.Max(0, y); j < System.Math.Min(Height, y + h); j++)
            {
                for (int i = System.Math.Max(0, x); i < System.Math.Min(Width, x + w); i++)
                {
                    _cells[j * Width + i] = index;
                }
            }
        }

        /// <summary>Copia la imagen a una textura, cuyo origen está abajo.</summary>
        internal void CopyPixels(Color32[] pixels)
        {
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                    pixels[(Height - 1 - y) * Width + x] = _palette[_cells[y * Width + x]];
        }

        /// <summary>Ancho (celdas) que ocupa un texto con una escala.</summary>
        /// <param name="text">Texto (ya normalizado con <see cref="Normalize"/>).</param>
        /// <param name="scale">Escala (1 = letras de 5×7 celdas).</param>
        /// <returns>Ancho en celdas.</returns>
        public static int TextWidth(string text, int scale) => text.Length == 0 ? 0 : text.Length * (GlyphWidth * scale + Gap(scale)) - Gap(scale);

        /// <summary>Separación (celdas) entre dos letras: deja lugar al contorno de una celda de cada lado para que no se junten.</summary>
        /// <param name="scale">Escala del texto.</param>
        /// <returns>Celdas entre una letra y la siguiente.</returns>
        public static int Gap(int scale) => scale <= 1 ? 2 : scale + 1;

        /// <summary>Pasa un texto a mayúsculas sin acentos, con solo los caracteres que tiene la fuente (los demás pasan a espacio).</summary>
        /// <param name="text">Texto.</param>
        /// <returns>Texto normalizado.</returns>
        public static string Normalize(string text)
        {
            var sb = new StringBuilder();
            foreach (char raw in (text ?? string.Empty).ToUpperInvariant())
            {
                char c = raw;
                switch (c)
                {
                    case 'Á': c = 'A'; break;
                    case 'É': c = 'E'; break;
                    case 'Í': c = 'I'; break;
                    case 'Ó': c = 'O'; break;
                    case 'Ú': case 'Ü': c = 'U'; break;
                    case 'Ñ': c = 'N'; break;
                }

                sb.Append(Font.ContainsKey(c) ? c : ' ');
            }

            return sb.ToString();
        }

        /// <summary>Escribe un texto con contorno. Devuelve el ancho usado.</summary>
        /// <param name="text">Texto (ya normalizado).</param>
        /// <param name="x">Columna de la esquina izquierda.</param>
        /// <param name="y">Fila de la esquina de arriba.</param>
        /// <param name="scale">Escala.</param>
        /// <param name="color">Color de las letras.</param>
        /// <param name="outline">Color del contorno (de una celda de grosor).</param>
        /// <returns>Ancho del texto en celdas.</returns>
        public int Text(string text, int x, int y, int scale, Color color, Color outline)
        {
            var blocks = new List<int>();
            for (int n = 0; n < text.Length; n++)
            {
                if (!Font.TryGetValue(text[n], out string rows))
                {
                    continue;
                }

                string[] lines = rows.Split(',');
                for (int row = 0; row < GlyphHeight; row++)
                {
                    for (int col = 0; col < GlyphWidth; col++)
                    {
                        if (lines[row][col] == '#')
                        {
                            blocks.Add(x + n * (GlyphWidth * scale + Gap(scale)) + col * scale);
                            blocks.Add(y + row * scale);
                        }
                    }
                }
            }

            for (int i = 0; i < blocks.Count; i += 2)
            {
                Fill(blocks[i] - 1, blocks[i + 1] - 1, scale + 2, scale + 2, outline);
            }

            for (int i = 0; i < blocks.Count; i += 2)
            {
                Fill(blocks[i], blocks[i + 1], scale, scale, color);
            }

            return TextWidth(text, scale);
        }

        /// <summary>Diseño de la camiseta en un punto de un rectángulo (0–1 en cada eje, el eje vertical hacia abajo): lisa, rayas, franja, banda, V, mitades o franja con centro.</summary>
        /// <param name="kit">Camiseta.</param>
        /// <param name="u">Posición horizontal (0 izquierda, 1 derecha).</param>
        /// <param name="v">Posición vertical (0 arriba, 1 abajo).</param>
        /// <param name="stripes">Cantidad de rayas verticales cuando el diseño las lleva.</param>
        /// <returns>El color del diseño en ese punto.</returns>
        public static Color PatternAt(KitColors kit, float u, float v, int stripes)
        {
            switch (kit.Pattern)
            {
                case KitPattern.Stripes:
                    return (int)(u * stripes) % 2 == 0 ? kit.Shirt : kit.Secondary;
                case KitPattern.Band:
                    return v > 0.34f && v < 0.66f ? kit.Secondary : kit.Shirt;
                case KitPattern.BandCenter:
                    return v > 0.34f && v < 0.66f ? (v > 0.46f && v < 0.54f ? kit.Tertiary : kit.Secondary) : kit.Shirt;
                case KitPattern.Sash: // de arriba a la derecha a abajo a la izquierda, como en la camiseta
                    return Mathf.Abs(u + v - 1f) < 0.18f ? kit.Secondary : kit.Shirt;
                case KitPattern.Chevron: // la V apunta hacia abajo
                    return Mathf.Abs(v + Mathf.Abs(u - 0.5f) * 1.2f - 0.72f) < 0.125f ? kit.Secondary : kit.Shirt;
                case KitPattern.Halves:
                    return u < 0.5f ? kit.Shirt : kit.Secondary;
                default:
                    return kit.Shirt;
            }
        }

        /// <summary>Pinta un rectángulo con el diseño de la camiseta.</summary>
        /// <param name="x">Columna de la esquina izquierda.</param>
        /// <param name="y">Fila de la esquina de arriba.</param>
        /// <param name="w">Ancho.</param>
        /// <param name="h">Alto.</param>
        /// <param name="kit">Camiseta.</param>
        /// <param name="stripes">Cantidad de rayas verticales.</param>
        public void FillPattern(int x, int y, int w, int h, KitColors kit, int stripes)
        {
            for (int j = 0; j < h; j++)
            {
                for (int i = 0; i < w; i++)
                {
                    Fill(x + i, y + j, 1, 1, PatternAt(kit, (i + 0.5f) / w, (j + 0.5f) / h, stripes));
                }
            }
        }

        /// <summary>Escudo (de punta abajo) con el diseño de la camiseta del club y borde oscuro.</summary>
        /// <param name="x">Columna de la esquina izquierda.</param>
        /// <param name="y">Fila de la esquina de arriba.</param>
        /// <param name="w">Ancho.</param>
        /// <param name="h">Alto.</param>
        /// <param name="kit">Camiseta.</param>
        public void Shield(int x, int y, int w, int h, KitColors kit)
        {
            for (int j = 0; j < h; j++)
            {
                float half = j < h * 0.55f ? w * 0.5f : w * 0.5f * (1f - (j - h * 0.55f) / (h * 0.45f));
                int left = Mathf.RoundToInt(w * 0.5f - half), right = Mathf.RoundToInt(w * 0.5f + half);
                for (int i = left; i < right; i++)
                {
                    bool edge = j == 0 || i == left || i == right - 1 || j == h - 1 || half - Mathf.Abs(i + 0.5f - w * 0.5f) < 1f;
                    Fill(x + i, y + j, 1, 1, edge ? Ink : PatternAt(kit, (i + 0.5f) / w, (j + 0.5f) / h, System.Math.Max(3, w / 2)));
                }
            }
        }

        /// <summary>Busto de un ídolo (cabeza, pelo, cuello y camiseta) en una grilla de 16×20 celdas multiplicada por una escala. Es una figura genérica.</summary>
        /// <param name="x">Columna de la esquina izquierda.</param>
        /// <param name="y">Fila de la esquina de arriba.</param>
        /// <param name="scale">Escala entera (16×20 celdas por escala).</param>
        /// <param name="skin">Color de la piel.</param>
        /// <param name="hair">Color del pelo.</param>
        /// <param name="shirt">Color de la camiseta.</param>
        /// <param name="trim">Color del cuello de la camiseta.</param>
        public void Bust(int x, int y, int scale, Color skin, Color hair, Color shirt, Color trim)
        {
            void Cells(int c0, int r0, int c1, int r1, Color color) => Fill(x + c0 * scale, y + r0 * scale, (c1 - c0 + 1) * scale, (r1 - r0 + 1) * scale, color);
            Cells(3, 14, 12, 15, shirt);                // hombros
            Cells(1, 16, 14, 19, shirt);                // pecho
            Cells(6, 12, 9, 13, skin);                  // cuello
            Cells(6, 14, 9, 14, trim);                  // cuello de la camiseta
            Cells(5, 3, 10, 3, skin);                   // cabeza
            Cells(4, 4, 11, 4, skin);
            Cells(3, 5, 12, 10, skin);
            Cells(4, 11, 11, 11, skin);
            Cells(5, 12, 10, 12, skin);
            Cells(4, 2, 11, 2, hair);                   // pelo
            Cells(3, 3, 12, 4, hair);
            Cells(3, 5, 3, 6, hair);
            Cells(12, 5, 12, 6, hair);
            Cells(5, 7, 5, 7, Ink);                     // ojos
            Cells(10, 7, 10, 7, Ink);
            Cells(7, 10, 8, 10, Mouth);                 // boca
        }

        /// <summary>Junta las celdas vecinas del mismo color en rectángulos (primero a lo largo de cada fila y después hacia abajo).</summary>
        /// <param name="skipBackground">Deja afuera las celdas del color de fondo (para dibujar solo la figura sobre otra superficie).</param>
        /// <returns>La lista de rectángulos que cubre la imagen.</returns>
        public List<ArtRect> Rects(bool skipBackground = false)
        {
            var result = new List<ArtRect>();
            var open = new Dictionary<long, int>();      // (columna, ancho, color) de un rectángulo que termina en la fila anterior → su posición en la lista
            var next = new Dictionary<long, int>();
            for (int j = 0; j < Height; j++)
            {
                next.Clear();
                int i = 0;
                while (i < Width)
                {
                    int color = _cells[j * Width + i];
                    int end = i + 1;
                    while (end < Width && _cells[j * Width + end] == color)
                    {
                        end++;
                    }

                    long key = ((long)i << 40) | ((long)(end - i) << 20) | (long)color;
                    if (skipBackground && color == _background)
                    {
                        i = end;
                        continue;
                    }

                    if (open.TryGetValue(key, out int at))
                    {
                        ArtRect grown = result[at];
                        grown.Height++;
                        result[at] = grown;
                        next[key] = at;
                    }
                    else
                    {
                        result.Add(new ArtRect { X = i, Y = j, Width = end - i, Height = 1, Color = _palette[color] });
                        next[key] = result.Count - 1;
                    }

                    i = end;
                }

                open.Clear();
                foreach (KeyValuePair<long, int> pair in next)
                {
                    open[pair.Key] = pair.Value;
                }
            }

            return result;
        }

        private int Index(Color color)
        {
            for (int i = 0; i < _palette.Count; i++)
            {
                Color p = _palette[i];
                if (p.r == color.r && p.g == color.g && p.b == color.b)
                {
                    return i;
                }
            }

            _palette.Add(color);
            return _palette.Count - 1;
        }

        private static Dictionary<char, string> CreateFont()
        {
            var f = new Dictionary<char, string>
            {
                [' '] = ".....,.....,.....,.....,.....,.....,.....",
                ['A'] = ".###.,#...#,#...#,#####,#...#,#...#,#...#",
                ['B'] = "####.,#...#,#...#,####.,#...#,#...#,####.",
                ['C'] = ".###.,#...#,#....,#....,#....,#...#,.###.",
                ['D'] = "####.,#...#,#...#,#...#,#...#,#...#,####.",
                ['E'] = "#####,#....,#....,####.,#....,#....,#####",
                ['F'] = "#####,#....,#....,####.,#....,#....,#....",
                ['G'] = ".###.,#...#,#....,#.###,#...#,#...#,.###.",
                ['H'] = "#...#,#...#,#...#,#####,#...#,#...#,#...#",
                ['I'] = "#####,..#..,..#..,..#..,..#..,..#..,#####",
                ['J'] = "..###,...#.,...#.,...#.,...#.,#..#.,.##..",
                ['K'] = "#...#,#..#.,#.#..,##...,#.#..,#..#.,#...#",
                ['L'] = "#....,#....,#....,#....,#....,#....,#####",
                ['M'] = "#...#,##.##,#.#.#,#.#.#,#...#,#...#,#...#",
                ['N'] = "#...#,##..#,#.#.#,#..##,#...#,#...#,#...#",
                ['O'] = ".###.,#...#,#...#,#...#,#...#,#...#,.###.",
                ['P'] = "####.,#...#,#...#,####.,#....,#....,#....",
                ['Q'] = ".###.,#...#,#...#,#...#,#.#.#,#..#.,.##.#",
                ['R'] = "####.,#...#,#...#,####.,#.#..,#..#.,#...#",
                ['S'] = ".####,#....,#....,.###.,....#,....#,####.",
                ['T'] = "#####,..#..,..#..,..#..,..#..,..#..,..#..",
                ['U'] = "#...#,#...#,#...#,#...#,#...#,#...#,.###.",
                ['V'] = "#...#,#...#,#...#,#...#,#...#,.#.#.,..#..",
                ['W'] = "#...#,#...#,#...#,#.#.#,#.#.#,##.##,#...#",
                ['X'] = "#...#,#...#,.#.#.,..#..,.#.#.,#...#,#...#",
                ['Y'] = "#...#,#...#,.#.#.,..#..,..#..,..#..,..#..",
                ['Z'] = "#####,....#,...#.,..#..,.#...,#....,#####",
                ['0'] = ".###.,#...#,#..##,#.#.#,##..#,#...#,.###.",
                ['1'] = "..#..,.##..,..#..,..#..,..#..,..#..,.###.",
                ['2'] = ".###.,#...#,....#,...#.,..#..,.#...,#####",
                ['3'] = "####.,....#,....#,.###.,....#,....#,####.",
                ['4'] = "...#.,..##.,.#.#.,#..#.,#####,...#.,...#.",
                ['5'] = "#####,#....,####.,....#,....#,#...#,.###.",
                ['6'] = ".###.,#....,#....,####.,#...#,#...#,.###.",
                ['7'] = "#####,....#,...#.,..#..,.#...,.#...,.#...",
                ['8'] = ".###.,#...#,#...#,.###.,#...#,#...#,.###.",
                ['9'] = ".###.,#...#,#...#,.####,....#,....#,.###.",
                ['-'] = ".....,.....,.....,#####,.....,.....,.....",
                ['.'] = ".....,.....,.....,.....,.....,.##..,.##..",
                ['!'] = "..#..,..#..,..#..,..#..,..#..,.....,..#.."
            };
            return f;
        }
    }
}
