using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Web
{
    /// <summary>Recorre los lienzos visibles y arma los rectángulos de la interfaz: seis números por vértice y tandas de hasta ocho texturas.</summary>
    internal sealed class UiPainter
    {
        private const int VertexInts = 6, QuadInts = VertexInts * 4, Slots = 8, BatchInts = 6 + Slots;
        private const int GlyphSlot = 16;      // se suma al número de textura: la letra solo trae cobertura (alfa)
        private const int RadialSteps = 48;

        /// <summary>Transformación en el plano (píxeles).</summary>
        private struct Plane
        {
            public float A, B, C, D, X, Y;
            public Vector2 Apply(float x, float y) => new Vector2(A * x + C * y + X, B * x + D * y + Y);
        }

        private struct Placed { public float U0, V0, U1, V1, X, Y, W, H; }

        internal int[] Vertices = new int[QuadInts * 1024];
        internal int[] Batches = new int[BatchInts * 64];
        internal int VertexCount, BatchCount;
        private readonly int[] _slots = new int[Slots];
        private int _slotCount, _batchFrom;
        private Rect _clip;
        private bool _clipped;
        private static readonly Rect NoClip = new Rect(0f, 0f, -1f, -1f);
        private readonly Dictionary<long, Placed> _glyphs = new Dictionary<long, Placed>();
        private readonly float[] _glyph = new float[8];
        private readonly List<Canvas> _canvases = new List<Canvas>();

        /// <summary>Si no es null, junta «x y texto» de cada texto visible (pruebas automáticas).</summary>
        internal System.Text.StringBuilder Labels;

        /// <summary>
        /// Si no es null, junta la medida de cada recuadro («I x0 y0 x1 y1»; «O» si es opaco) y de cada texto («T alineación letra líneas x0 y0 x1 y1 texto», lo que ocupan las letras):
        /// con eso las pruebas automáticas encuentran textos descentrados, salidos o encimados.
        /// </summary>
        internal System.Text.StringBuilder Boxes;

        private void Measure(char kind, string extra, in Plane at, float x0, float y0, float x1, float y1, string text)
        {
            Vector2 a = at.Apply(x0, y0), b = at.Apply(x1, y1);
            Boxes.Append(kind).Append(extra);
            foreach (float v in stackalloc[] { a.x, a.y, b.x, b.y }) Boxes.Append(' ').Append(v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
            Boxes.Append(' ').Append(text.Replace('\n', ' ')).Append('\n');
        }

        /// <summary>La página vació la hoja de letras (se llenó o cambió la pantalla).</summary>
        internal void ForgetGlyphs() => _glyphs.Clear();

        internal void Paint()
        {
            VertexCount = 0; BatchCount = 0; _slotCount = 0; _batchFrom = 0; _clip = NoClip; _clipped = false;
            _canvases.Clear();
            foreach (Canvas c in Canvas.All) if (c.enabled && c.gameObject.activeInHierarchy && !(c.transform.parent is RectTransform)) Insert(c); // los anidados se dibujan con su padre
            foreach (Canvas c in _canvases)
            {
                float s = c.scaleFactor;
                var rect = (RectTransform)c.transform;
                Vector2 size = rect.Size, pivot = rect.pivot;
                Visit(rect, new Plane { A = s, D = s, X = size.x * pivot.x * s, Y = size.y * pivot.y * s }, 1f, size);
            }

            Flush();
        }

        private void Insert(Canvas c)
        {
            int i = _canvases.Count;
            while (i > 0 && _canvases[i - 1].sortingOrder > c.sortingOrder) i--;
            _canvases.Insert(i, c);
        }

        private void Visit(RectTransform node, Plane at, float alpha, Vector2 size)
        {
            GameObject go = node.gameObject;
            List<Component> parts = go.Components;
            Vector2 pivot = node.pivot;
            float x = -size.x * pivot.x, y = -size.y * pivot.y;
            bool mask = false;
            for (int i = 0; i < parts.Count; i++)
            {
                switch (parts[i])
                {
                    case CanvasGroup g: alpha *= g.alpha; break;
                    case Image image when image.enabled: if (alpha > 0f) Draw(image, at, x, y, size, alpha); break;
                    case Text text when text.enabled: if (alpha > 0f) Draw(text, at, x, y, size, alpha); break;
                    case RawImage raw when raw.enabled: if (alpha > 0f) Draw(raw, at, x, y, size, alpha); break;
                    case RectMask2D m: mask = m.enabled; break;
                }
            }

            Rect clipBefore = _clip;
            bool clippedBefore = _clipped;
            if (mask)
            {
                Vector2 a = at.Apply(x, y), b = at.Apply(x + size.x, y + size.y);
                Flush();
                _clip = new Rect(MathF.Min(a.x, b.x), MathF.Min(a.y, b.y), MathF.Abs(b.x - a.x), MathF.Abs(b.y - a.y));
                _clipped = true;
            }

            for (int i = 0; i < node.childCount; i++)
            {
                if (!(node.GetChild(i) is RectTransform child) || !child.gameObject.activeSelf) continue;
                Vector2 p = child.PivotInParent;
                Vector3 s = child.localScale;
                Quaternion q = child.localRotation;
                Vector2 o = at.Apply(p.x, p.y);
                float cos = 1f - 2f * q.z * q.z, sin = 2f * q.w * q.z;
                float a = cos * s.x, b = sin * s.x, c = -sin * s.y, d = cos * s.y;
                Visit(child, new Plane { A = at.A * a + at.C * b, B = at.B * a + at.D * b, C = at.A * c + at.C * d, D = at.B * c + at.D * d, X = o.x, Y = o.y }, alpha, child.Size);
            }

            if (mask) { Flush(); _clip = clipBefore; _clipped = clippedBefore; }
        }

        // ---- Tandas

        private int Slot(int texture)
        {
            for (int i = 0; i < _slotCount; i++) if (_slots[i] == texture) return i;
            if (_slotCount == Slots) Flush();
            _slots[_slotCount] = texture;
            return _slotCount++;
        }

        private void Flush()
        {
            if (VertexCount > _batchFrom)
            {
                int k = BatchCount * BatchInts;
                if (k + BatchInts > Batches.Length) Array.Resize(ref Batches, Batches.Length * 2);
                Batches[k] = _batchFrom; Batches[k + 1] = VertexCount - _batchFrom;
                Batches[k + 2] = (int)MathF.Floor(_clip.x); Batches[k + 3] = (int)MathF.Floor(_clip.y);
                Batches[k + 4] = _clipped ? (int)MathF.Ceiling(_clip.width) : -1; Batches[k + 5] = _clipped ? (int)MathF.Ceiling(_clip.height) : -1;
                for (int i = 0; i < Slots; i++) Batches[k + 6 + i] = i < _slotCount ? _slots[i] : 0;
                BatchCount++;
            }

            _batchFrom = VertexCount;
            _slotCount = 0;
        }

        private void Vertex(ref int k, Vector2 p, float u, float v, int color, int slot)
        {
            int[] d = Vertices;
            d[k] = BitConverter.SingleToInt32Bits(p.x); d[k + 1] = BitConverter.SingleToInt32Bits(p.y);
            d[k + 2] = BitConverter.SingleToInt32Bits(u); d[k + 3] = BitConverter.SingleToInt32Bits(v);
            d[k + 4] = color; d[k + 5] = slot;
            k += VertexInts;
        }

        private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float u0, float v0, float u1, float v1, int color, int slot)
        {
            int k = VertexCount * VertexInts;
            if (k + QuadInts > Vertices.Length) Array.Resize(ref Vertices, Vertices.Length * 2);
            Vertex(ref k, a, u0, v0, color, slot);
            Vertex(ref k, b, u1, v0, color, slot);
            Vertex(ref k, c, u1, v1, color, slot);
            Vertex(ref k, d, u0, v1, color, slot);
            VertexCount += 4;
        }

        private void Box(in Plane at, float x0, float y0, float x1, float y1, float u0, float v0, float u1, float v1, int color, int slot) =>
            Quad(at.Apply(x0, y0), at.Apply(x1, y0), at.Apply(x1, y1), at.Apply(x0, y1), u0, v0, u1, v1, color, slot);

        private static int Pack(Color c, float alpha) { c.a *= alpha; Color32 k = c; return unchecked((int)k.Packed); }

        // ---- Imágenes

        private void Draw(Image image, in Plane at, float x, float y, Vector2 size, float alpha)
        {
            if (!(image.Effect is null) && image.Effect.enabled)
            {
                Color shade = image.Effect.effectColor;
                shade.a *= image.color.a;
                Vector2 d = image.Effect.effectDistance;
                if (image.Effect is Outline)
                {
                    Paint(image, at, x + d.x, y + d.y, size, Pack(shade, alpha)); Paint(image, at, x + d.x, y - d.y, size, Pack(shade, alpha));
                    Paint(image, at, x - d.x, y + d.y, size, Pack(shade, alpha)); Paint(image, at, x - d.x, y - d.y, size, Pack(shade, alpha));
                }
                else Paint(image, at, x + d.x, y + d.y, size, Pack(shade, alpha));
            }

            if (Boxes != null && image.color.a * alpha > 0.05f) Measure(image.color.a * alpha > 0.85f ? 'O' : 'I', string.Empty, at, x, y, x + size.x, y + size.y, string.Empty);
            if (image.color.a > 0f) Paint(image, at, x, y, size, Pack(image.color, alpha));
        }

        private void Paint(Image image, in Plane at, float x, float y, Vector2 size, int color)
        {
            Sprite sprite = image.sprite;
            if (sprite == null) { Fill(image, at, x, y, x + size.x, y + size.y, 0f, 0f, 1f, 1f, color, Slot(0)); return; }
            Texture2D t = sprite.texture;
            t.Upload();
            int slot = Slot(t.Id);
            Rect r = sprite.rect;
            float tw = t.width, th = t.height;
            float u0 = r.x / tw, v0 = r.y / th, u1 = r.xMax / tw, v1 = r.yMax / th;
            if (image.type == Image.Type.Sliced && sprite.border != Vector4.zero) { Slice(at, x, y, size, sprite.border, u0, v0, u1, v1, tw, th, 100f / sprite.pixelsPerUnit, color, slot); return; }
            if (image.preserveAspect && r.height > 0f && size.y > 0f)
            {
                float want = r.width / r.height, have = size.x / size.y;
                if (have > want) { float w = size.y * want; x += (size.x - w) * 0.5f; size.x = w; }
                else { float h = size.x / want; y += (size.y - h) * 0.5f; size.y = h; }
            }

            Fill(image, at, x, y, x + size.x, y + size.y, u0, v0, u1, v1, color, slot);
        }

        private void Fill(Image image, in Plane at, float x0, float y0, float x1, float y1, float u0, float v0, float u1, float v1, int color, int slot)
        {
            float amount = image.type == Image.Type.Filled ? Mathf.Clamp01(image.fillAmount) : 1f;
            if (amount <= 0f) return;
            if (amount < 1f && image.fillMethod == Image.FillMethod.Horizontal)
            {
                if (image.fillOrigin == 0) { x1 = x0 + (x1 - x0) * amount; u1 = u0 + (u1 - u0) * amount; }
                else { x0 = x1 - (x1 - x0) * amount; u0 = u1 - (u1 - u0) * amount; }
            }
            else if (amount < 1f && image.fillMethod == Image.FillMethod.Vertical)
            {
                if (image.fillOrigin == 0) { y1 = y0 + (y1 - y0) * amount; v1 = v0 + (v1 - v0) * amount; }
                else { y0 = y1 - (y1 - y0) * amount; v0 = v1 - (v1 - v0) * amount; }
            }
            else if (amount < 1f) { Radial(image, at, x0, y0, x1, y1, u0, v0, u1, v1, amount, color, slot); return; }

            Box(at, x0, y0, x1, y1, u0, v0, u1, v1, color, slot);
        }

        private void Radial(Image image, in Plane at, float x0, float y0, float x1, float y1, float u0, float v0, float u1, float v1, float amount, int color, int slot)
        {
            float cx = (x0 + x1) * 0.5f, cy = (y0 + y1) * 0.5f, hx = (x1 - x0) * 0.5f, hy = (y1 - y0) * 0.5f, um = (u0 + u1) * 0.5f, vm = (v0 + v1) * 0.5f;
            float start = (image.fillOrigin == 0 ? -90f : image.fillOrigin == 1 ? 0f : image.fillOrigin == 2 ? 90f : 180f) * Mathf.Deg2Rad;
            float sweep = (image.fillClockwise ? -1f : 1f) * amount * 2f * Mathf.PI;
            int steps = Mathf.Max(1, Mathf.CeilToInt(RadialSteps * amount));
            Vector2 center = at.Apply(cx, cy), previous = default;
            float pu = 0f, pv = 0f;
            for (int i = 0; i <= steps; i++)
            {
                float a = start + sweep * i / steps, c = MathF.Cos(a), s = MathF.Sin(a), reach = 1f / MathF.Max(MathF.Abs(c), MathF.Abs(s));
                float nx = c * reach, ny = s * reach, u = um + nx * (u1 - u0) * 0.5f, v = vm + ny * (v1 - v0) * 0.5f;
                Vector2 p = at.Apply(cx + nx * hx, cy + ny * hy);
                if (i > 0)
                {
                    int k = VertexCount * VertexInts;
                    if (k + QuadInts > Vertices.Length) Array.Resize(ref Vertices, Vertices.Length * 2);
                    Vertex(ref k, center, um, vm, color, slot); Vertex(ref k, previous, pu, pv, color, slot); Vertex(ref k, p, u, v, color, slot); Vertex(ref k, p, u, v, color, slot);
                    VertexCount += 4;
                }

                previous = p; pu = u; pv = v;
            }
        }

        private void Slice(in Plane at, float x, float y, Vector2 size, Vector4 b, float u0, float v0, float u1, float v1, float tw, float th, float unit, int color, int slot)
        {
            float shrink = MathF.Min(1f, MathF.Min(b.x + b.z > 0f ? size.x / ((b.x + b.z) * unit) : 1f, b.y + b.w > 0f ? size.y / ((b.y + b.w) * unit) : 1f)) * unit;
            Span<float> px = stackalloc float[4] { x, x + b.x * shrink, x + size.x - b.z * shrink, x + size.x };
            Span<float> py = stackalloc float[4] { y, y + b.y * shrink, y + size.y - b.w * shrink, y + size.y };
            Span<float> pu = stackalloc float[4] { u0, u0 + b.x / tw, u1 - b.z / tw, u1 };
            Span<float> pv = stackalloc float[4] { v0, v0 + b.y / th, v1 - b.w / th, v1 };
            for (int j = 0; j < 3; j++)
            {
                if (py[j + 1] - py[j] <= 0.001f) continue;
                for (int i = 0; i < 3; i++)
                {
                    if (px[i + 1] - px[i] > 0.001f) Box(at, px[i], py[j], px[i + 1], py[j + 1], pu[i], pv[j], pu[i + 1], pv[j + 1], color, slot);
                }
            }
        }

        private void Draw(RawImage raw, in Plane at, float x, float y, Vector2 size, float alpha)
        {
            if (raw.color.a <= 0f) return;
            raw.texture?.Upload();
            Rect uv = raw.uvRect;
            Box(at, x, y, x + size.x, y + size.y, uv.x, uv.y, uv.xMax, uv.yMax, Pack(raw.color, alpha), Slot(raw.texture == null ? 0 : raw.texture.Id));
        }

        // ---- Textos

        private void Draw(Text text, in Plane at, float x, float y, Vector2 size, float alpha)
        {
            text.Layout.Refresh(text, size);
            if (text.Layout.Glyphs.Count == 0) return;
            if (Labels != null)
            {
                Vector2 middle = at.Apply(x + size.x * 0.5f, y + size.y * 0.5f);
                Labels.Append((int)middle.x).Append(' ').Append((int)middle.y).Append(' ').Append(text.text.Replace('\n', ' ')).Append('\n');
            }

            if (Boxes != null && text.color.a * alpha > 0.05f)
            {
                text.Layout.Ink(text, out Vector2 low, out Vector2 high, out float letter, out int lines);
                float scale = at.Apply(1f, 0f).x - at.Apply(0f, 0f).x;
                Measure('T', $" {(int)text.alignment} {(letter * scale).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} {lines}", at, x + low.x, y + low.y, x + high.x, y + high.y, text.text);
            }

            if (!(text.Effect is null) && text.Effect.enabled)
            {
                Color shade = text.Effect.effectColor;
                shade.a *= text.color.a;
                Vector2 d = text.Effect.effectDistance;
                if (text.Effect is Outline)
                {
                    Letters(text, at, x + d.x, y + d.y, shade, alpha, true); Letters(text, at, x + d.x, y - d.y, shade, alpha, true);
                    Letters(text, at, x - d.x, y + d.y, shade, alpha, true); Letters(text, at, x - d.x, y - d.y, shade, alpha, true);
                }
                else Letters(text, at, x + d.x, y + d.y, shade, alpha, true);
            }

            Letters(text, at, x, y, text.color, alpha, false);
        }

        private unsafe void Letters(Text text, in Plane at, float x, float y, Color color, float alpha, bool shade)
        {
            float scale = MathF.Sqrt(MathF.Abs(at.A * at.D - at.B * at.C));
            if (scale <= 0.001f || color.a * alpha <= 0f) return;
            bool upright = MathF.Abs(at.B) < 1e-4f && at.A > 0f && at.D > 0f;
            int face = text.font is null ? 0 : text.font.Face, plain = Pack(color, alpha);
            foreach (TextLayout.Glyph g in text.Layout.Glyphs)
            {
                int pixels = Mathf.Clamp(Mathf.RoundToInt(g.Size * scale), 4, 240);
                long key = (long)g.Code << 16 | (long)pixels << 4 | (long)(uint)(face * 4 + g.Style);
                if (!_glyphs.TryGetValue(key, out Placed p))
                {
                    fixed (float* r = _glyph) Js.Glyph(face, g.Style, pixels, g.Code, (int)r);
                    p = new Placed { U0 = _glyph[0], V0 = _glyph[1], U1 = _glyph[2], V1 = _glyph[3], X = _glyph[4], Y = _glyph[5], W = _glyph[6], H = _glyph[7] };
                    _glyphs[key] = p;
                }

                if (p.W <= 0f) continue;
                int slot = Slot(-1) + GlyphSlot, tint = g.Tinted && !shade ? Pack(new Color(g.Tint.r, g.Tint.g, g.Tint.b, g.Tint.a * color.a), alpha) : plain;
                if (upright)
                {
                    Vector2 o = at.Apply(x + g.X, y + g.Y);
                    float px = MathF.Round(o.x + p.X), py = MathF.Round(o.y) + p.Y; // la letra cae justo en los píxeles: se lee nítida
                    Quad(new Vector2(px, py), new Vector2(px + p.W, py), new Vector2(px + p.W, py + p.H), new Vector2(px, py + p.H), p.U0, p.V1, p.U1, p.V0, tint, slot);
                }
                else
                {
                    float k = g.Size / pixels, gx = x + g.X + p.X * k, gy = y + g.Y + p.Y * k;
                    Box(at, gx, gy, gx + p.W * k, gy + p.H * k, p.U0, p.V1, p.U1, p.V0, tint, slot);
                }
            }
        }
    }
}
