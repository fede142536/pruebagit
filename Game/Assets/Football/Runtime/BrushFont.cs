using System.Collections.Generic;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Letras de pincel para telones, trapos y banderas: cada letra son trazos (rectas y curvas) dentro de un renglón de alto 1, que <see cref="BannerCanvas"/> pinta
    /// con el grosor que quiera. A cualquier tamaño quedan con bordes limpios, como pintadas a mano sobre la tela.
    /// </summary>
    public static class BrushFont
    {
        /// <summary>Una letra: sus trazos y cuánto ocupa a lo ancho.</summary>
        public sealed class Glyph
        {
            /// <summary>Tramos rectos: de (x, y) a (z, w), en alturas de letra; y crece hacia arriba.</summary>
            public Vector4[] Strokes;
            /// <summary>Ancho entre los centros de los trazos de los extremos.</summary>
            public float Width;
        }

        /// <summary>Ancho de un espacio.</summary>
        public const float Space = 0.42f;

        private const int CurveSteps = 6;
        private const string Acute = "M-.02 1.16 L.13 1.33", Tilde = "M-.2 1.18 Q-.1 1.34 0 1.23 Q.1 1.12 .2 1.27", Dots = "M-.14 1.22 L-.14 1.22 M.14 1.22 L.14 1.22";
        private const string Grave = "M.02 1.16 L-.13 1.33", Hat = "M-.16 1.18 L0 1.34 L.16 1.18", Cedilla = "M.04 0 L-.02 -.2 L-.12 -.24";

        // «ancho|trazos»: M mueve el pincel, L traza una recta y Q una curva (punto de control y llegada).
        private static readonly Dictionary<char, string> Source = new Dictionary<char, string>
        {
            ['A'] = ".72|M0 0 L.36 1 L.72 0 M.13 .32 L.59 .32",
            ['B'] = ".62|M0 0 L0 1 L.28 1 Q.56 1 .56 .77 Q.56 .54 .28 .54 L0 .54 M.28 .54 Q.62 .54 .62 .27 Q.62 0 .28 0 L0 0",
            ['C'] = ".64|M.64 .8 Q.55 1 .34 1 Q0 1 0 .5 Q0 0 .34 0 Q.55 0 .64 .2",
            ['D'] = ".66|M0 0 L0 1 L.24 1 Q.66 1 .66 .5 Q.66 0 .24 0 L0 0",
            ['E'] = ".54|M.54 1 L0 1 L0 0 L.54 0 M0 .52 L.46 .52",
            ['F'] = ".54|M.54 1 L0 1 L0 0 M0 .52 L.46 .52",
            ['G'] = ".66|M.64 .8 Q.55 1 .34 1 Q0 1 0 .5 Q0 0 .34 0 Q.66 0 .66 .3 L.66 .46 L.4 .46",
            ['H'] = ".62|M0 0 L0 1 M.62 0 L.62 1 M0 .52 L.62 .52",
            ['I'] = "0|M0 0 L0 1",
            ['J'] = ".46|M.46 1 L.46 .3 Q.46 0 .22 0 Q.02 0 0 .24",
            ['K'] = ".62|M0 0 L0 1 M.58 1 L0 .42 M.18 .6 L.62 0",
            ['L'] = ".5|M0 1 L0 0 L.5 0",
            ['M'] = ".82|M0 0 L0 1 L.41 .34 L.82 1 L.82 0",
            ['N'] = ".64|M0 0 L0 1 L.64 0 L.64 1",
            ['O'] = ".72|M.36 1 Q0 1 0 .5 Q0 0 .36 0 Q.72 0 .72 .5 Q.72 1 .36 1",
            ['P'] = ".6|M0 0 L0 1 L.28 1 Q.6 1 .6 .73 Q.6 .46 .28 .46 L0 .46",
            ['Q'] = ".72|M.36 1 Q0 1 0 .5 Q0 0 .36 0 Q.72 0 .72 .5 Q.72 1 .36 1 M.44 .24 L.74 -.06",
            ['R'] = ".62|M0 0 L0 1 L.28 1 Q.6 1 .6 .73 Q.6 .46 .28 .46 L0 .46 M.28 .46 L.62 0",
            ['S'] = ".6|M.57 .83 Q.5 1 .3 1 Q.02 1 .02 .76 Q.02 .57 .3 .51 Q.6 .45 .6 .25 Q.6 0 .3 0 Q.08 0 0 .18",
            ['T'] = ".64|M0 1 L.64 1 M.32 1 L.32 0",
            ['U'] = ".64|M0 1 L0 .34 Q0 0 .32 0 Q.64 0 .64 .34 L.64 1",
            ['V'] = ".7|M0 1 L.35 0 L.7 1",
            ['W'] = ".98|M0 1 L.24 0 L.49 .68 L.74 0 L.98 1",
            ['X'] = ".64|M0 0 L.64 1 M0 1 L.64 0",
            ['Y'] = ".66|M0 1 L.33 .48 L.66 1 M.33 .48 L.33 0",
            ['Z'] = ".6|M0 1 L.6 1 L0 0 L.6 0",
            ['0'] = ".6|M.3 1 Q0 1 0 .5 Q0 0 .3 0 Q.6 0 .6 .5 Q.6 1 .3 1",
            ['1'] = ".24|M0 .78 L.24 1 L.24 0",
            ['2'] = ".58|M.02 .76 Q.06 1 .3 1 Q.58 1 .58 .74 Q.58 .56 .36 .36 L0 0 L.58 0",
            ['3'] = ".6|M.02 .84 Q.1 1 .29 1 Q.56 1 .56 .77 Q.56 .54 .26 .54 Q.6 .54 .6 .27 Q.6 0 .29 0 Q.06 0 0 .18",
            ['4'] = ".62|M.44 0 L.44 1 L0 .3 L.62 .3",
            ['5'] = ".6|M.54 1 L.08 1 L.04 .56 Q.16 .64 .3 .64 Q.6 .64 .6 .32 Q.6 0 .28 0 Q.06 0 0 .16",
            ['6'] = ".6|M.54 .86 Q.46 1 .3 1 Q0 1 0 .42 Q0 0 .3 0 Q.6 0 .6 .3 Q.6 .58 .3 .58 Q.06 .58 0 .36",
            ['7'] = ".58|M0 1 L.58 1 L.2 0",
            ['8'] = ".6|M.3 .54 Q.04 .54 .04 .77 Q.04 1 .3 1 Q.56 1 .56 .77 Q.56 .54 .3 .54 Q0 .54 0 .27 Q0 0 .3 0 Q.6 0 .6 .27 Q.6 .54 .3 .54",
            ['9'] = ".6|M.06 .14 Q.14 0 .3 0 Q.6 0 .6 .58 Q.6 1 .3 1 Q0 1 0 .7 Q0 .42 .3 .42 Q.54 .42 .6 .64",
            ['º'] = ".3|M.15 1 Q0 1 0 .8 Q0 .6 .15 .6 Q.3 .6 .3 .8 Q.3 1 .15 1 M0 .4 L.3 .4",
            ['ª'] = ".3|M.15 1 Q0 1 0 .8 Q0 .6 .15 .6 Q.3 .6 .3 .8 Q.3 1 .15 1 M.3 1 L.3 .6 M0 .4 L.3 .4",
            ['-'] = ".34|M0 .48 L.34 .48",
            ['.'] = "0|M0 0 L0 0",
            [','] = ".04|M.04 0 L0 -.14",
            ['!'] = "0|M0 1 L0 .34 M0 0 L0 0",
            ['¡'] = "0|M0 .66 L0 0 M0 1 L0 1",
            ['&'] = ".72|M.72 0 L.14 .74 Q.12 1 .32 1 Q.52 1 .5 .78 Q.46 .6 .2 .5 Q0 .42 0 .24 Q0 0 .28 0 Q.6 0 .7 .4",
            ['\''] = "0|M0 1 L0 .8"
        };

        private static readonly Dictionary<char, Glyph> Ready = new Dictionary<char, Glyph>();

        /// <summary>Letra lista para pintar (las minúsculas usan la mayúscula; los signos que no están quedan como un espacio).</summary>
        /// <param name="c">Carácter.</param>
        /// <returns>La letra, o null si es un espacio o no se conoce.</returns>
        public static Glyph Of(char c)
        {
            c = char.ToUpperInvariant(c);
            if (Ready.TryGetValue(c, out Glyph ready))
            {
                return ready;
            }

            Glyph glyph = Build(c);
            Ready[c] = glyph;
            return glyph;
        }

        /// <summary>Ancho de un texto, en alturas de letra, con <paramref name="gap"/> entre letra y letra.</summary>
        /// <param name="text">Texto.</param>
        /// <param name="gap">Separación entre letras.</param>
        /// <returns>El ancho entre los centros de los trazos de los extremos.</returns>
        public static float Measure(string text, float gap)
        {
            float x = 0f;
            for (int i = 0; i < text.Length; i++)
            {
                Glyph g = Of(text[i]);
                x += g == null ? Space : g.Width + (i < text.Length - 1 ? gap : 0f);
            }

            return x;
        }

        private static Glyph Build(char c)
        {
            char letter = c;
            string mark = null;
            switch (c)
            {
                case 'Á': letter = 'A'; mark = Acute; break;
                case 'É': letter = 'E'; mark = Acute; break;
                case 'Í': letter = 'I'; mark = Acute; break;
                case 'Ó': letter = 'O'; mark = Acute; break;
                case 'Ú': letter = 'U'; mark = Acute; break;
                case 'Ü': letter = 'U'; mark = Dots; break;
                case 'Ñ': letter = 'N'; mark = Tilde; break;
                case 'Ã': letter = 'A'; mark = Tilde; break;
                case 'Õ': letter = 'O'; mark = Tilde; break;
                case 'À': letter = 'A'; mark = Grave; break;
                case 'Â': letter = 'A'; mark = Hat; break;
                case 'Ê': letter = 'E'; mark = Hat; break;
                case 'Ô': letter = 'O'; mark = Hat; break;
                case 'Ç': letter = 'C'; mark = Cedilla; break;
            }

            if (!Source.TryGetValue(letter, out string source))
            {
                return null;
            }

            int bar = source.IndexOf('|');
            float width = Number(source.Substring(0, bar));
            var strokes = new List<Vector4>();
            Trace(source.Substring(bar + 1), 0f, strokes);
            if (mark != null)
            {
                Trace(mark, width * 0.5f, strokes);
            }

            return new Glyph { Strokes = strokes.ToArray(), Width = width };
        }

        private static void Trace(string path, float shift, List<Vector4> strokes)
        {
            Vector2 pen = Vector2.zero;
            string[] parts = path.Split(' ');
            for (int i = 0; i < parts.Length;)
            {
                char command = parts[i][0];
                Vector2 a = Point(parts[i].Substring(1), parts[i + 1], shift);
                i += 2;
                if (command == 'M')
                {
                    pen = a;
                    continue;
                }

                if (command == 'L')
                {
                    strokes.Add(new Vector4(pen.x, pen.y, a.x, a.y));
                    pen = a;
                    continue;
                }

                Vector2 end = Point(parts[i], parts[i + 1], shift), start = pen;
                i += 2;
                for (int k = 1; k <= CurveSteps; k++)
                {
                    float t = k / (float)CurveSteps, u = 1f - t;
                    Vector2 next = start * (u * u) + a * (2f * u * t) + end * (t * t);
                    strokes.Add(new Vector4(pen.x, pen.y, next.x, next.y));
                    pen = next;
                }
            }
        }

        private static Vector2 Point(string x, string y, float shift) => new Vector2(Number(x) + shift, Number(y));

        private static float Number(string text) => float.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
    }
}
