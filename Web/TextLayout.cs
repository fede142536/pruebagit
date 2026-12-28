using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Web
{
    /// <summary>Ubica las letras de un texto: ajuste de tamaño, corte de línea, alineación y etiquetas de formato.</summary>
    internal sealed class TextLayout
    {
        /// <summary>Altura sobre y bajo la línea de base de Barlow, en proporción al tamaño.</summary>
        internal const float Ascent = 1f, Descent = 0.2f, LineHeight = Ascent + Descent;

        /// <summary>Una letra ya ubicada (posición de la línea de base, en unidades del lienzo).</summary>
        internal struct Glyph { public int Code; public float X, Y, Size; public byte Style; public bool Tinted; public Color Tint; }

        private struct Mark { public char Code; public byte Style; public bool Tinted; public Color Tint; public float Size; public float Advance; }

        internal readonly List<Glyph> Glyphs = new List<Glyph>();
        private Vector2 _box;
        private static readonly List<Mark> s_marks = new List<Mark>();
        private static readonly List<(int From, int To, float Width)> s_lines = new List<(int, int, float)>();
        private static readonly float[][] s_advance = new float[12][];
        private static readonly Dictionary<int, float> s_wide = new Dictionary<int, float>();
        private const int Common = 0x250;

        private static float AdvanceOf(int face, int style, int code)
        {
            int slot = face * 4 + style;
            if (code < Common)
            {
                float[] table = s_advance[slot] ??= new float[Common];
                if (table[code] == 0f) table[code] = (float)Js.Advance(face, style, code) + 1e-6f;
                return table[code];
            }

            int key = slot << 20 | code;
            if (!s_wide.TryGetValue(key, out float a)) s_wide[key] = a = (float)Js.Advance(face, style, code);
            return a;
        }

        internal static float WidthOf(Text t)
        {
            Parse(t);
            Break(t, t.fontSize, float.MaxValue);
            float w = 0f;
            foreach (var l in s_lines) w = Mathf.Max(w, l.Width);
            return Mathf.Ceil(w);
        }

        internal static float HeightOf(Text t)
        {
            Parse(t);
            Break(t, t.fontSize, t.horizontalOverflow == HorizontalWrapMode.Wrap ? t.rectTransform.rect.width : float.MaxValue);
            return Mathf.Ceil(s_lines.Count * t.fontSize * LineHeight * t.lineSpacing);
        }

        /// <summary>Rehace la ubicación si cambió el texto, el formato o el recuadro.</summary>
        /// <returns>Verdadero si cambió algo.</returns>
        internal bool Refresh(Text t, Vector2 box)
        {
            if (!t.Stale && _box.Equals(box)) return false;
            t.Stale = false;
            _box = box;
            Glyphs.Clear();
            if (t.text.Length == 0) return true;
            Parse(t);
            bool wrap = t.horizontalOverflow == HorizontalWrapMode.Wrap;
            float limit = wrap ? box.x : float.MaxValue;
            int size = t.fontSize;
            if (t.resizeTextForBestFit)
            {
                int low = t.resizeTextMinSize, high = Mathf.Max(t.resizeTextMinSize, t.resizeTextMaxSize);
                while (low < high)
                {
                    int middle = (low + high + 1) / 2;
                    if (Fits(t, middle, box, limit)) low = middle; else high = middle - 1;
                }

                size = low;
            }

            Break(t, size, limit);
            Place(t, size, box);
            return true;
        }

        /// <summary>Lo que ocupan las letras dentro del recuadro (alto de mayúsculas, sin las colas), el tamaño de letra y las líneas.</summary>
        internal void Ink(Text t, out Vector2 low, out Vector2 high, out float letter, out int lines)
        {
            const float Capital = 0.7f;
            int face = t.font is null ? 0 : t.font.Face;
            low = new Vector2(float.MaxValue, float.MaxValue); high = new Vector2(float.MinValue, float.MinValue); letter = 0f; lines = 0;
            float row = float.NaN;
            foreach (Glyph g in Glyphs)
            {
                if (g.Code == ' ') continue;
                if (g.Y != row) { row = g.Y; lines++; }
                low = new Vector2(Mathf.Min(low.x, g.X), Mathf.Min(low.y, g.Y));
                high = new Vector2(Mathf.Max(high.x, g.X + AdvanceOf(face, g.Style, g.Code) * g.Size), Mathf.Max(high.y, g.Y + Capital * g.Size));
                letter = Mathf.Max(letter, g.Size);
            }
        }

        private static bool Fits(Text t, int size, Vector2 box, float limit)
        {
            bool whole = Break(t, size, limit);
            if (t.verticalOverflow == VerticalWrapMode.Truncate && s_lines.Count * size * LineHeight * t.lineSpacing > box.y + 0.5f) return false;
            return whole;
        }

        private static void Parse(Text t)
        {
            s_marks.Clear();
            string s = t.text;
            int face = t.font is null ? 0 : t.font.Face;
            byte style = (byte)t.fontStyle;
            bool rich = t.supportRichText && s.IndexOf('<') >= 0;
            bool tinted = false;
            Color tint = default;
            float size = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (rich && c == '<')
                {
                    int end = s.IndexOf('>', i);
                    if (end > 0 && Tag(s.Substring(i + 1, end - i - 1), ref style, (byte)t.fontStyle, ref tinted, ref tint, ref size)) { i = end; continue; }
                }

                if (c == '\r') continue;
                s_marks.Add(new Mark { Code = c, Style = style, Tinted = tinted, Tint = tint, Size = size, Advance = c == '\n' ? 0f : AdvanceOf(face, style, c) });
            }
        }

        private static bool Tag(string tag, ref byte style, byte normal, ref bool tinted, ref Color tint, ref float size)
        {
            switch (tag)
            {
                case "b": style |= 1; return true;
                case "/b": style = (byte)(style & ~1 | normal & 1); return true;
                case "i": style |= 2; return true;
                case "/i": style = (byte)(style & ~2 | normal & 2); return true;
                case "/color": tinted = false; return true;
                case "/size": size = 0f; return true;
            }

            if (tag.StartsWith("color=", StringComparison.Ordinal)) { tinted = ColorUtility.TryParseHtmlString(tag.Substring(6).Trim('"'), out tint); return true; }
            return tag.StartsWith("size=", StringComparison.Ordinal) && float.TryParse(tag.Substring(5), out size);
        }

        // Corta en líneas; devuelve falso si alguna palabra sola no entra en el ancho.
        private static bool Break(Text t, float size, float limit)
        {
            s_lines.Clear();
            bool whole = true;
            int from = 0, space = -1;
            float x = 0f, atSpace = 0f;
            for (int i = 0; i < s_marks.Count; i++)
            {
                Mark m = s_marks[i];
                if (m.Code == '\n') { s_lines.Add((from, i, x)); from = i + 1; x = 0f; space = -1; continue; }
                float a = m.Advance * (m.Size > 0f ? m.Size : size);
                if (m.Code == ' ') { space = i; atSpace = x; }
                else if (x + a > limit + 0.01f && i > from)
                {
                    if (space >= from) { s_lines.Add((from, space, atSpace)); from = space + 1; }
                    else { whole = false; s_lines.Add((from, i, x)); from = i; }
                    x = 0f;
                    for (int k = from; k < i; k++) x += s_marks[k].Advance * (s_marks[k].Size > 0f ? s_marks[k].Size : size);
                    space = -1;
                }

                x += a;
            }

            s_lines.Add((from, s_marks.Count, x));
            return whole;
        }

        private void Place(Text t, float size, Vector2 box)
        {
            float step = size * LineHeight * t.lineSpacing;
            int lines = s_lines.Count;
            if (t.verticalOverflow == VerticalWrapMode.Truncate) while (lines > 1 && lines * step > box.y + 1f) lines--;
            int row = (int)t.alignment / 3, column = (int)t.alignment % 3;
            float height = lines * step, top = row == 0 ? box.y : row == 1 ? (box.y + height) * 0.5f : height;
            for (int l = 0; l < lines; l++)
            {
                var line = s_lines[l];
                float x = column == 0 ? 0f : column == 1 ? (box.x - line.Width) * 0.5f : box.x - line.Width;
                float y = top - l * step - size * Ascent;
                for (int i = line.From; i < line.To; i++)
                {
                    Mark m = s_marks[i];
                    float s = m.Size > 0f ? m.Size : size;
                    if (m.Code > ' ') Glyphs.Add(new Glyph { Code = m.Code, X = x, Y = y, Size = s, Style = m.Style, Tinted = m.Tinted, Tint = m.Tint });
                    x += m.Advance * s;
                }
            }
        }
    }
}
