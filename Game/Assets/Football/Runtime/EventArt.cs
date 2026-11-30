using System;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Lienzo de píxeles para las ilustraciones de los eventos: formas con bordes suaves (rectángulos, círculos, anillos, elipses, líneas, polígonos), degradados, brillos,
    /// viñeta y grano, sobre un fondo siempre opaco. Es geometría pura (sin Unity salvo el tipo <see cref="Color"/>): se prueba y se ve en imágenes de control, y el popup lo
    /// convierte en una textura.
    /// </summary>
    public sealed class ArtCanvas
    {
        private readonly float[] _r, _g, _b;

        /// <summary>Crea un lienzo negro.</summary>
        /// <param name="width">Ancho en píxeles.</param>
        /// <param name="height">Alto en píxeles.</param>
        public ArtCanvas(int width, int height)
        {
            Width = width;
            Height = height;
            _r = new float[width * height];
            _g = new float[width * height];
            _b = new float[width * height];
        }

        /// <summary>Ancho en píxeles.</summary>
        public int Width { get; }

        /// <summary>Alto en píxeles.</summary>
        public int Height { get; }

        /// <summary>Degradado vertical de arriba a abajo.</summary>
        /// <param name="top">Color de arriba.</param>
        /// <param name="bottom">Color de abajo.</param>
        public void Gradient(Color top, Color bottom)
        {
            for (int y = 0; y < Height; y++)
            {
                float t = y / (float)(Height - 1);
                for (int x = 0; x < Width; x++)
                {
                    int i = y * Width + x;
                    _r[i] = Mathf.Lerp(top.r, bottom.r, t);
                    _g[i] = Mathf.Lerp(top.g, bottom.g, t);
                    _b[i] = Mathf.Lerp(top.b, bottom.b, t);
                }
            }
        }

        /// <summary>Brillo circular que se apaga hacia afuera.</summary>
        /// <param name="cx">Centro x.</param>
        /// <param name="cy">Centro y.</param>
        /// <param name="radius">Radio.</param>
        /// <param name="color">Color.</param>
        /// <param name="strength">Intensidad en el centro (0–1).</param>
        public void Glow(float cx, float cy, float radius, Color color, float strength)
        {
            int x0 = Mathf.Max(0, (int)(cx - radius)), x1 = Mathf.Min(Width - 1, (int)(cx + radius));
            int y0 = Mathf.Max(0, (int)(cy - radius)), y1 = Mathf.Min(Height - 1, (int)(cy + radius));
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / radius;
                    if (d < 1f)
                    {
                        float k = 1f - d;
                        Blend(x, y, color, k * k * strength);
                    }
                }
            }
        }

        /// <summary>Rectángulo con bordes suaves.</summary>
        public void Rect(float x, float y, float w, float h, Color color, float alpha = 1f)
        {
            float cx = x + w * 0.5f, cy = y + h * 0.5f, hw = w * 0.5f, hh = h * 0.5f;
            Fill(x - 1f, y - 1f, x + w + 1f, y + h + 1f, color, alpha, (px, py) =>
            {
                float qx = Mathf.Abs(px - cx) - hw, qy = Mathf.Abs(py - cy) - hh;
                return Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f)) + Mathf.Min(Mathf.Max(qx, qy), 0f);
            });
        }

        /// <summary>Círculo con bordes suaves.</summary>
        public void Circle(float cx, float cy, float r, Color color, float alpha = 1f)
        {
            Fill(cx - r - 1f, cy - r - 1f, cx + r + 1f, cy + r + 1f, color, alpha, (px, py) => Mathf.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy)) - r);
        }

        /// <summary>Anillo (círculo hueco) con bordes suaves.</summary>
        public void Ring(float cx, float cy, float r, float thickness, Color color, float alpha = 1f)
        {
            float half = thickness * 0.5f;
            Fill(cx - r - thickness, cy - r - thickness, cx + r + thickness, cy + r + thickness, color, alpha,
                (px, py) => Mathf.Abs(Mathf.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy)) - r) - half);
        }

        /// <summary>Elipse con bordes suaves.</summary>
        public void Ellipse(float cx, float cy, float rx, float ry, Color color, float alpha = 1f)
        {
            Fill(cx - rx - 1f, cy - ry - 1f, cx + rx + 1f, cy + ry + 1f, color, alpha, (px, py) =>
            {
                float nx = (px - cx) / rx, ny = (py - cy) / ry;
                return (Mathf.Sqrt(nx * nx + ny * ny) - 1f) * Mathf.Min(rx, ry);
            });
        }

        /// <summary>Luna creciente: un círculo menos otro corrido.</summary>
        public void Crescent(float cx, float cy, float r, float cutX, float cutY, float cutR, Color color, float alpha = 1f)
        {
            Fill(cx - r - 1f, cy - r - 1f, cx + r + 1f, cy + r + 1f, color, alpha, (px, py) =>
            {
                float outer = Mathf.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy)) - r;
                float cut = cutR - Mathf.Sqrt((px - cutX) * (px - cutX) + (py - cutY) * (py - cutY));
                return Mathf.Max(outer, cut);
            });
        }

        /// <summary>Línea gruesa con extremos redondeados.</summary>
        public void Line(float x0, float y0, float x1, float y1, float width, Color color, float alpha = 1f)
        {
            float half = width * 0.5f, dx = x1 - x0, dy = y1 - y0, len2 = Mathf.Max(dx * dx + dy * dy, 1e-6f);
            Fill(Mathf.Min(x0, x1) - half - 1f, Mathf.Min(y0, y1) - half - 1f, Mathf.Max(x0, x1) + half + 1f, Mathf.Max(y0, y1) + half + 1f, color, alpha, (px, py) =>
            {
                float t = Mathf.Clamp01(((px - x0) * dx + (py - y0) * dy) / len2);
                float qx = x0 + dx * t - px, qy = y0 + dy * t - py;
                return Mathf.Sqrt(qx * qx + qy * qy) - half;
            });
        }

        /// <summary>Polígono relleno (pares x, y), con bordes suavizados por submuestreo.</summary>
        public void Polygon(float[] xy, Color color, float alpha = 1f)
        {
            int n = xy.Length / 2;
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int i = 0; i < n; i++)
            {
                minX = Mathf.Min(minX, xy[2 * i]);
                maxX = Mathf.Max(maxX, xy[2 * i]);
                minY = Mathf.Min(minY, xy[2 * i + 1]);
                maxY = Mathf.Max(maxY, xy[2 * i + 1]);
            }

            int x0 = Mathf.Max(0, (int)minX), x1 = Mathf.Min(Width - 1, (int)maxX + 1), y0 = Mathf.Max(0, (int)minY), y1 = Mathf.Min(Height - 1, (int)maxY + 1);
            const int sub = 3;
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    int hit = 0;
                    for (int sy = 0; sy < sub; sy++)
                    {
                        for (int sx = 0; sx < sub; sx++)
                        {
                            if (Inside(xy, n, x + (sx + 0.5f) / sub, y + (sy + 0.5f) / sub))
                            {
                                hit++;
                            }
                        }
                    }

                    if (hit > 0)
                    {
                        Blend(x, y, color, alpha * hit / (sub * sub));
                    }
                }
            }
        }

        /// <summary>Estrella de varias puntas (un polígono).</summary>
        public void Star(float cx, float cy, float outer, float inner, int points, float rotation, Color color, float alpha = 1f)
        {
            var xy = new float[points * 4];
            for (int i = 0; i < points * 2; i++)
            {
                float a = rotation + i * Mathf.PI / points - Mathf.PI * 0.5f, r = i % 2 == 0 ? outer : inner;
                xy[2 * i] = cx + Mathf.Cos(a) * r;
                xy[2 * i + 1] = cy + Mathf.Sin(a) * r;
            }

            Polygon(xy, color, alpha);
        }

        /// <summary>Rectángulo girado (polígono de cuatro puntas) alrededor de su centro.</summary>
        public void TiltedRect(float cx, float cy, float w, float h, float degrees, Color color, float alpha = 1f)
        {
            float a = degrees * Mathf.PI / 180f, c = Mathf.Cos(a), s = Mathf.Sin(a), hw = w * 0.5f, hh = h * 0.5f;
            Polygon(new[]
            {
                cx + (-hw * c + hh * s), cy + (-hw * s - hh * c), cx + (hw * c + hh * s), cy + (hw * s - hh * c),
                cx + (hw * c - hh * s), cy + (hw * s + hh * c), cx + (-hw * c - hh * s), cy + (-hw * s + hh * c)
            }, color, alpha);
        }

        /// <summary>Funde hacia un color: a la izquierda (lo que queda detrás del texto) y abajo, para que la imagen se una con el resto de la tarjeta.</summary>
        /// <param name="target">Color de la tarjeta.</param>
        /// <param name="leftFrom">Columna (0–1 del ancho) donde termina el fundido total.</param>
        /// <param name="leftTo">Columna (0–1) donde la imagen ya se ve completa.</param>
        /// <param name="bottom">Alto (0–1) del fundido de abajo.</param>
        public void FadeToCard(Color target, float leftFrom, float leftTo, float bottom)
        {
            for (int y = 0; y < Height; y++)
            {
                float fy = 1f - Smooth(1f - bottom, 1f, y / (float)Height);
                float vy = fy;
                for (int x = 0; x < Width; x++)
                {
                    float u = x / (float)Width;
                    float keep = Smooth(leftFrom, leftTo, u) * vy;
                    int i = y * Width + x;
                    _r[i] = Mathf.Lerp(target.r, _r[i], keep);
                    _g[i] = Mathf.Lerp(target.g, _g[i], keep);
                    _b[i] = Mathf.Lerp(target.b, _b[i], keep);
                }
            }
        }

        /// <summary>Oscurece los bordes (viñeta) y suma un grano fino, para que no se vea tan plano.</summary>
        /// <param name="vignette">Cuánto oscurece en las esquinas (0–1).</param>
        /// <param name="grain">Amplitud del grano.</param>
        /// <param name="seed">Semilla del grano.</param>
        public void Finish(float vignette, float grain, int seed)
        {
            uint state = (uint)seed * 2654435761u + 1u;
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    float nx = x / (float)Width * 2f - 1f, ny = y / (float)Height * 2f - 1f;
                    float v = 1f - vignette * Mathf.Clamp01((nx * nx + ny * ny) * 0.5f);
                    state = state * 1664525u + 1013904223u;
                    float g = ((state >> 8) & 0xffff) / 65535f - 0.5f;
                    int i = y * Width + x;
                    _r[i] = Mathf.Clamp01(_r[i] * v + g * grain);
                    _g[i] = Mathf.Clamp01(_g[i] * v + g * grain);
                    _b[i] = Mathf.Clamp01(_b[i] * v + g * grain);
                }
            }
        }

        /// <summary>Pasa el lienzo a bytes RGBA32 con la fila de abajo primero (el orden de <c>Texture2D</c>).</summary>
        /// <returns>Cuatro bytes por píxel.</returns>
        public byte[] ToRgba()
        {
            var bytes = new byte[Width * Height * 4];
            for (int y = 0; y < Height; y++)
            {
                int src = (Height - 1 - y) * Width;
                for (int x = 0; x < Width; x++)
                {
                    int o = (y * Width + x) * 4;
                    bytes[o] = (byte)(Mathf.Clamp01(_r[src + x]) * 255f + 0.5f);
                    bytes[o + 1] = (byte)(Mathf.Clamp01(_g[src + x]) * 255f + 0.5f);
                    bytes[o + 2] = (byte)(Mathf.Clamp01(_b[src + x]) * 255f + 0.5f);
                    bytes[o + 3] = 255;
                }
            }

            return bytes;
        }

        private void Blend(int x, int y, Color color, float alpha)
        {
            if (alpha <= 0f)
            {
                return;
            }

            int i = y * Width + x;
            float a = Mathf.Clamp01(alpha);
            _r[i] += (color.r - _r[i]) * a;
            _g[i] += (color.g - _g[i]) * a;
            _b[i] += (color.b - _b[i]) * a;
        }

        private void Fill(float left, float top, float right, float bottom, Color color, float alpha, Func<float, float, float> signedDistance)
        {
            int x0 = Mathf.Max(0, (int)left), x1 = Mathf.Min(Width - 1, (int)right + 1), y0 = Mathf.Max(0, (int)top), y1 = Mathf.Min(Height - 1, (int)bottom + 1);
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float coverage = Mathf.Clamp01(0.5f - signedDistance(x + 0.5f, y + 0.5f));
                    if (coverage > 0f)
                    {
                        Blend(x, y, color, coverage * alpha);
                    }
                }
            }
        }

        private static bool Inside(float[] xy, int n, float px, float py)
        {
            bool inside = false;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                float xi = xy[2 * i], yi = xy[2 * i + 1], xj = xy[2 * j], yj = xy[2 * j + 1];
                if (((yi > py) != (yj > py)) && px < (xj - xi) * (py - yi) / (yj - yi) + xi)
                {
                    inside = !inside;
                }
            }

            return inside;
        }

        private static float Smooth(float a, float b, float v)
        {
            float t = Mathf.Clamp01((v - a) / Mathf.Max(b - a, 1e-5f));
            return t * t * (3f - 2f * t);
        }
    }

    /// <summary>
    /// Las ilustraciones de los eventos inesperados: una escena plana por evento (reloj, vestuario, lluvia, hinchada, caja, joven promesa, descanso, asado, lesiones, prensa)
    /// y una para el contrato rescindido, con el fondo que se funde con la tarjeta. Cada escena ocupa la parte derecha: a la izquierda va el texto.
    /// </summary>
    public static class EventArt
    {
        /// <summary>Ancho del lienzo (píxeles).</summary>
        public const int Width = 640;
        /// <summary>Alto del lienzo (píxeles).</summary>
        public const int Height = 200;

        private static readonly Color Navy = new Color(0.07f, 0.12f, 0.15f), Deep = new Color(0.035f, 0.065f, 0.08f);
        private static readonly Color Gold = new Color(1f, 0.82f, 0.25f), Cyan = new Color(0.35f, 0.8f, 0.95f), Red = new Color(0.88f, 0.34f, 0.3f);
        private static readonly Color Green = new Color(0.16f, 0.45f, 0.28f), Cream = new Color(0.96f, 0.93f, 0.82f), Ink = new Color(0.04f, 0.05f, 0.07f);
        private static readonly Color Orange = new Color(1f, 0.55f, 0.18f), Skin = new Color(0.82f, 0.62f, 0.48f), White = new Color(0.95f, 0.96f, 0.97f);

        /// <summary>Ids de los eventos con ilustración propia (los demás usan una escena genérica).</summary>
        public static readonly string[] Ids =
        {
            "late_training", "locker_fight", "rain_pitch", "fan_protest", "budget_crunch", "youth_star", "leader_rest", "winning_barbecue", "injury_wave", "press_leak", "rescission"
        };

        /// <summary>Dibuja la ilustración de un evento.</summary>
        /// <param name="id">Id del evento (o <c>rescission</c>).</param>
        /// <param name="card">Color de la tarjeta, con el que se funde el borde izquierdo y el de abajo.</param>
        /// <param name="team">Color del club del jugador (camisetas de las figuras).</param>
        /// <returns>El lienzo terminado.</returns>
        public static ArtCanvas Draw(string id, Color card, Color team)
        {
            var c = new ArtCanvas(Width, Height);
            c.Gradient(Navy, Deep);
            switch (id)
            {
                case "late_training": LateTraining(c); break;
                case "locker_fight": LockerFight(c, team); break;
                case "rain_pitch": RainPitch(c); break;
                case "fan_protest": FanProtest(c); break;
                case "budget_crunch": BudgetCrunch(c); break;
                case "youth_star": YouthStar(c, team); break;
                case "leader_rest": LeaderRest(c); break;
                case "winning_barbecue": Barbecue(c); break;
                case "injury_wave": InjuryWave(c); break;
                case "press_leak": PressLeak(c); break;
                case "rescission": Rescission(c); break;
                default: Generic(c, team); break;
            }

            c.FadeToCard(card, 0.3f, 0.8f, 0.16f);
            c.Finish(0.35f, 0.025f, id.Length * 7919);
            return c;
        }

        // Figura de pie (cabeza, hombros y torso con la camiseta); devuelve nada: solo dibuja.
        private static void Person(ArtCanvas c, float cx, float baseY, float h, Color shirt, Color hair, bool raisedLeft = false, bool raisedRight = false)
        {
            c.Ellipse(cx, baseY, h * 0.34f, h * 0.05f, Ink, 0.5f);
            c.Polygon(new[] { cx - 0.27f * h, baseY - 0.64f * h, cx + 0.27f * h, baseY - 0.64f * h, cx + 0.31f * h, baseY - 0.02f * h, cx - 0.31f * h, baseY - 0.02f * h }, shirt);
            c.Circle(cx - 0.2f * h, baseY - 0.6f * h, 0.1f * h, shirt);
            c.Circle(cx + 0.2f * h, baseY - 0.6f * h, 0.1f * h, shirt);
            c.Rect(cx - 0.05f * h, baseY - 0.76f * h, 0.1f * h, 0.14f * h, Skin);
            c.Circle(cx, baseY - 0.86f * h, 0.14f * h, hair);
            c.Circle(cx, baseY - 0.845f * h, 0.13f * h, Skin);
            if (raisedLeft) { c.Line(cx - 0.27f * h, baseY - 0.6f * h, cx - 0.5f * h, baseY - 0.95f * h, 0.1f * h, shirt); c.Circle(cx - 0.5f * h, baseY - 0.97f * h, 0.06f * h, Skin); }
            if (raisedRight) { c.Line(cx + 0.27f * h, baseY - 0.6f * h, cx + 0.5f * h, baseY - 0.95f * h, 0.1f * h, shirt); c.Circle(cx + 0.5f * h, baseY - 0.97f * h, 0.06f * h, Skin); }
        }

        private static void LateTraining(ArtCanvas c)
        {
            c.Glow(540f, 120f, 190f, Gold, 0.55f);
            c.Circle(535f, 128f, 50f, Gold, 0.9f);
            c.Rect(240f, 150f, 400f, 50f, new Color(0.09f, 0.3f, 0.18f));
            for (int i = 0; i < 6; i++) { c.Polygon(new[] { 250f + i * 70f, 150f, 285f + i * 70f, 150f, 300f + i * 70f, 200f, 240f + i * 70f, 200f }, new Color(0.12f, 0.36f, 0.22f), 0.8f); }
            c.Ellipse(500f, 190f, 90f, 10f, Ink, 0.3f);
            c.Circle(500f, 84f, 66f, Ink, 0.4f);
            c.Ring(500f, 84f, 58f, 9f, White);
            c.Circle(500f, 84f, 53f, new Color(0.08f, 0.12f, 0.17f));
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6f;
                c.Line(500f + Mathf.Cos(a) * 44f, 84f + Mathf.Sin(a) * 44f, 500f + Mathf.Cos(a) * 50f, 84f + Mathf.Sin(a) * 50f, i % 3 == 0 ? 4f : 2f, White);
            }

            c.Polygon(new[] { 500f, 84f, 500f, 36f, 523f, 42f }, Red, 0.7f);
            c.Line(500f, 84f, 458f, 84f, 6f, Gold);
            c.Line(500f, 84f, 500f, 38f, 4f, Gold);
            c.Circle(500f, 84f, 6f, Red);
            for (int i = 0; i < 3; i++) { Cone(c, 580f + i * 26f, 186f - i * 6f, 30f - i * 3f); }
        }

        private static void Cone(ArtCanvas c, float x, float baseY, float h)
        {
            c.Polygon(new[] { x - h * 0.4f, baseY, x + h * 0.4f, baseY, x, baseY - h }, Orange);
            c.Polygon(new[] { x - h * 0.2f, baseY - h * 0.5f, x + h * 0.2f, baseY - h * 0.5f, x + h * 0.14f, baseY - h * 0.7f, x - h * 0.14f, baseY - h * 0.7f }, White);
            c.Rect(x - h * 0.5f, baseY - 2f, h, 4f, new Color(0.9f, 0.4f, 0.1f));
        }

        private static void LockerFight(ArtCanvas c, Color team)
        {
            c.Glow(470f, 90f, 200f, Red, 0.5f);
            for (int i = 0; i < 6; i++)
            {
                float x = 250f + i * 62f;
                c.Rect(x, 14f, 58f, 160f, i % 2 == 0 ? new Color(0.1f, 0.22f, 0.25f) : new Color(0.08f, 0.17f, 0.2f));
                for (int v = 0; v < 4; v++) { c.Rect(x + 12f, 26f + v * 7f, 34f, 2.5f, Ink, 0.6f); }
                c.Rect(x + 40f, 90f, 4f, 16f, new Color(0.6f, 0.65f, 0.7f));
            }

            c.Rect(240f, 172f, 400f, 28f, new Color(0.06f, 0.1f, 0.12f));
            Person(c, 420f, 186f, 150f, team, Ink, false, true);
            Person(c, 540f, 186f, 150f, Cyan, new Color(0.35f, 0.22f, 0.12f), true, false);
            c.Polygon(new[] { 486f, 40f, 462f, 92f, 480f, 92f, 468f, 140f, 510f, 80f, 490f, 80f, 506f, 40f }, Gold);
            for (int i = 0; i < 6; i++) { float a = -0.9f + i * 0.36f; c.Line(480f + Mathf.Cos(a) * 40f, 90f + Mathf.Sin(a) * 40f, 480f + Mathf.Cos(a) * 62f, 90f + Mathf.Sin(a) * 62f, 3f, Gold, 0.8f); }
        }

        private static void RainPitch(ArtCanvas c)
        {
            c.Glow(470f, 40f, 190f, Cyan, 0.3f);
            c.Polygon(new[] { 250f, 200f, 640f, 200f, 640f, 118f, 350f, 118f }, new Color(0.08f, 0.26f, 0.2f));
            c.Ring(470f, 165f, 38f, 3f, White, 0.55f);
            c.Line(470f, 118f, 470f, 200f, 3f, White, 0.45f);
            c.Line(350f, 118f, 250f, 200f, 3f, White, 0.45f);
            foreach (float[] p in new[] { new[] { 330f, 182f, 38f, 7f }, new[] { 560f, 150f, 30f, 5f }, new[] { 590f, 186f, 46f, 8f }, new[] { 420f, 140f, 24f, 4f } })
            {
                c.Ellipse(p[0], p[1], p[2], p[3], new Color(0.45f, 0.7f, 0.85f), 0.45f);
                c.Line(p[0] - p[2] * 0.4f, p[1], p[0] + p[2] * 0.2f, p[1] - 1f, 1.5f, White, 0.5f);
            }

            Color cloud = new Color(0.16f, 0.22f, 0.3f);
            foreach (float[] p in new[] { new[] { 420f, 44f, 34f }, new[] { 470f, 30f, 40f }, new[] { 525f, 42f, 36f }, new[] { 575f, 36f, 30f }, new[] { 500f, 58f, 34f }, new[] { 440f, 62f, 28f } })
            {
                c.Circle(p[0], p[1], p[2], cloud);
            }

            uint s = 1234567u;
            for (int i = 0; i < 80; i++)
            {
                s = s * 1664525u + 1013904223u;
                float x = 250f + ((s >> 8) & 0xffff) / 65535f * 400f;
                s = s * 1664525u + 1013904223u;
                float y = ((s >> 8) & 0xffff) / 65535f * 185f;
                c.Line(x, y, x - 6f, y + 20f, 1.6f, new Color(0.7f, 0.86f, 1f), 0.5f);
            }
        }

        private static void FanProtest(ArtCanvas c)
        {
            c.Glow(480f, 90f, 210f, Red, 0.45f);
            for (int row = 0; row < 4; row++)
            {
                float y = 118f + row * 22f;
                float shade = 0.05f + row * 0.012f;
                c.Rect(240f, y + 8f, 400f, 90f, new Color(shade, shade + 0.015f, shade + 0.03f));
                for (int i = 0; i < 20; i++)
                {
                    float x = 252f + i * 21f + (row % 2) * 10f;
                    c.Circle(x, y, 9f, new Color(shade + 0.02f, shade + 0.035f, shade + 0.05f));
                }
            }

            c.TiltedRect(470f, 78f, 210f, 62f, -6f, Red);
            for (int i = 0; i < 3; i++) { c.TiltedRect(470f, 62f + i * 17f, 170f - i * 30f, 7f, -6f, White, 0.9f); }
            c.Line(375f, 120f, 372f, 40f, 4f, new Color(0.55f, 0.5f, 0.45f));
            c.Line(565f, 112f, 568f, 36f, 4f, new Color(0.55f, 0.5f, 0.45f));
            foreach (float x in new[] { 290f, 340f, 610f }) { c.Line(x, 120f, x + 4f, 84f, 6f, new Color(0.08f, 0.1f, 0.13f)); c.Circle(x + 4f, 80f, 7f, new Color(0.1f, 0.12f, 0.15f)); }
            foreach (float x in new[] { 320f, 520f, 590f }) { c.Glow(x, 108f, 34f, Red, 0.9f); c.Circle(x, 108f, 4f, White); }
        }

        private static void BudgetCrunch(ArtCanvas c)
        {
            c.Glow(470f, 90f, 200f, Gold, 0.35f);
            c.Line(300f, 22f, 300f, 172f, 3f, White, 0.45f);
            c.Line(300f, 172f, 620f, 172f, 3f, White, 0.45f);
            float[] heights = { 130f, 112f, 96f, 74f, 52f, 34f };
            for (int i = 0; i < heights.Length; i++)
            {
                Color bar = Color.Lerp(Gold, Red, i / (float)(heights.Length - 1));
                c.Rect(318f + i * 49f, 170f - heights[i], 34f, heights[i], bar);
                c.Rect(318f + i * 49f, 170f - heights[i], 34f, 5f, White, 0.35f);
            }

            c.Line(312f, 56f, 596f, 146f, 7f, Red);
            c.Polygon(new[] { 614f, 154f, 576f, 156f, 596f, 124f }, Red);
            foreach (float[] p in new[] { new[] { 590f, 44f, 20f }, new[] { 620f, 92f, 15f }, new[] { 548f, 78f, 13f }, new[] { 430f, 30f, 12f } })
            {
                c.Circle(p[0], p[1], p[2], new Color(0.9f, 0.68f, 0.15f));
                c.Ring(p[0], p[1], p[2] * 0.68f, 2.5f, new Color(0.62f, 0.42f, 0.05f));
                c.Rect(p[0] - 1.5f, p[1] - p[2] * 0.4f, 3f, p[2] * 0.8f, new Color(0.62f, 0.42f, 0.05f));
            }
        }

        private static void YouthStar(ArtCanvas c, Color team)
        {
            c.Glow(480f, 100f, 210f, Gold, 0.4f);
            c.Polygon(new[] { 470f, 0f, 490f, 0f, 590f, 196f, 370f, 196f }, new Color(1f, 0.95f, 0.7f), 0.14f);
            c.Ellipse(480f, 188f, 110f, 14f, new Color(1f, 0.95f, 0.7f), 0.3f);
            Person(c, 480f, 186f, 140f, team, new Color(0.12f, 0.08f, 0.05f), false, true);
            c.Glow(468f, 44f, 60f, Gold, 0.8f);
            c.Star(468f, 44f, 32f, 14f, 5, 0f, Gold);
            c.Star(468f, 44f, 20f, 9f, 5, 0f, new Color(1f, 0.93f, 0.55f));
            foreach (float[] p in new[] { new[] { 380f, 70f, 9f }, new[] { 580f, 50f, 11f }, new[] { 560f, 130f, 8f }, new[] { 400f, 140f, 7f } })
            {
                c.Star(p[0], p[1], p[2], p[2] * 0.3f, 4, 0f, new Color(1f, 0.95f, 0.7f));
            }
        }

        private static void LeaderRest(ArtCanvas c)
        {
            c.Glow(520f, 80f, 210f, Cyan, 0.35f);
            c.Crescent(540f, 70f, 50f, 566f, 58f, 44f, Cream);
            foreach (float[] p in new[] { new[] { 330f, 40f, 9f }, new[] { 400f, 90f, 6f }, new[] { 440f, 30f, 8f }, new[] { 610f, 120f, 7f }, new[] { 360f, 130f, 6f } })
            {
                c.Star(p[0], p[1], p[2], p[2] * 0.3f, 4, 0f, Cream);
            }

            c.Rect(404f, 112f, 190f, 58f, Gold);
            c.Rect(404f, 112f, 190f, 7f, White, 0.35f);
            c.Rect(404f, 163f, 190f, 7f, new Color(0.5f, 0.38f, 0.05f), 0.5f);
            c.Ring(499f, 141f, 17f, 7f, Ink);
            c.Rect(500f, 133f, 24f, 16f, Gold);
            c.Ellipse(499f, 186f, 120f, 8f, Ink, 0.35f);
        }

        private static void Barbecue(ArtCanvas c)
        {
            c.Glow(500f, 130f, 190f, Orange, 0.55f);
            for (int i = 0; i <= 12; i++)
            {
                float t = i / 12f, x = 250f + t * 390f, y = 18f + Mathf.Sin(t * Mathf.PI) * 24f;
                Color bulb = i % 3 == 0 ? Gold : i % 3 == 1 ? Cyan : Red;
                if (i > 0) { float pt = (i - 1) / 12f; c.Line(250f + pt * 390f, 18f + Mathf.Sin(pt * Mathf.PI) * 24f, x, y, 1.5f, Ink, 0.8f); }
                c.Glow(x, y + 6f, 16f, bulb, 0.8f);
                c.Circle(x, y + 6f, 4.5f, bulb);
            }

            c.Line(430f, 150f, 416f, 196f, 5f, new Color(0.18f, 0.18f, 0.2f));
            c.Line(570f, 150f, 584f, 196f, 5f, new Color(0.18f, 0.18f, 0.2f));
            c.Rect(420f, 134f, 160f, 40f, new Color(0.1f, 0.1f, 0.12f));
            c.Rect(420f, 134f, 160f, 5f, new Color(0.3f, 0.3f, 0.34f));
            for (int i = 0; i < 6; i++) { c.Rect(430f + i * 25f, 139f, 3f, 30f, new Color(0.04f, 0.04f, 0.05f)); }
            foreach (float x in new[] { 440f, 478f, 516f, 554f })
            {
                float h = 34f + (x % 3f) * 4f;
                c.Polygon(new[] { x, 134f, x + 20f, 134f, x + 14f, 134f - h, x + 8f, 134f - h - 10f, x + 4f, 134f - h * 0.6f }, Orange);
                c.Polygon(new[] { x + 4f, 134f, x + 16f, 134f, x + 11f, 134f - h * 0.55f, x + 8f, 134f - h * 0.8f }, Gold);
            }

            c.Ellipse(470f, 128f, 24f, 6f, new Color(0.45f, 0.2f, 0.12f));
            c.Ellipse(520f, 128f, 24f, 6f, new Color(0.5f, 0.24f, 0.14f));
            foreach (float[] p in new[] { new[] { 480f, 78f, 20f }, new[] { 500f, 54f, 26f }, new[] { 530f, 34f, 30f }, new[] { 570f, 20f, 26f } })
            {
                c.Circle(p[0], p[1], p[2], new Color(0.75f, 0.75f, 0.78f), 0.12f);
            }

            uint s = 99u;
            for (int i = 0; i < 24; i++)
            {
                s = s * 1664525u + 1013904223u; float x = 260f + ((s >> 8) & 0xffff) / 65535f * 380f;
                s = s * 1664525u + 1013904223u; float y = 30f + ((s >> 8) & 0xffff) / 65535f * 150f;
                c.TiltedRect(x, y, 7f, 3f, (i * 37) % 180, i % 3 == 0 ? Gold : i % 3 == 1 ? Cyan : Red, 0.8f);
            }
        }

        private static void InjuryWave(ArtCanvas c)
        {
            c.Glow(490f, 100f, 210f, Red, 0.45f);
            c.Rect(450f, 30f, 80f, 150f, White);
            c.Rect(400f, 80f, 180f, 50f, White);
            c.Rect(458f, 38f, 64f, 134f, Red);
            c.Rect(408f, 88f, 164f, 34f, Red);
            c.Rect(458f, 38f, 64f, 6f, White, 0.3f);
            c.Line(340f, 190f, 372f, 56f, 8f, new Color(0.78f, 0.6f, 0.4f));
            c.Line(354f, 70f, 392f, 82f, 8f, new Color(0.78f, 0.6f, 0.4f));
            c.Line(330f, 120f, 366f, 128f, 6f, new Color(0.62f, 0.46f, 0.3f));
            c.TiltedRect(590f, 150f, 74f, 26f, -22f, new Color(0.9f, 0.78f, 0.6f));
            c.TiltedRect(590f, 150f, 22f, 26f, -22f, new Color(0.7f, 0.55f, 0.4f), 0.5f);
            float[] pulse = { 250f, 168f, 340f, 168f, 356f, 168f, 368f, 136f, 380f, 190f, 392f, 150f, 404f, 168f, 640f, 168f };
            for (int i = 0; i + 3 < pulse.Length; i += 2) { c.Line(pulse[i], pulse[i + 1], pulse[i + 2], pulse[i + 3], 3f, Cyan, 0.9f); }
        }

        private static void PressLeak(ArtCanvas c)
        {
            c.Glow(560f, 40f, 200f, new Color(0.7f, 0.85f, 1f), 0.45f);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                c.Polygon(new[] { 570f, 44f, 570f + Mathf.Cos(a - 0.12f) * 70f, 44f + Mathf.Sin(a - 0.12f) * 70f, 570f + Mathf.Cos(a + 0.12f) * 70f, 44f + Mathf.Sin(a + 0.12f) * 70f }, White, 0.55f);
            }

            c.Circle(570f, 44f, 12f, White);
            c.TiltedRect(480f, 118f, 170f, 120f, -8f, Cream);
            c.TiltedRect(476f, 82f, 120f, 18f, -8f, Ink);
            c.TiltedRect(450f, 124f, 62f, 44f, -8f, new Color(0.55f, 0.6f, 0.65f));
            for (int i = 0; i < 4; i++) { c.TiltedRect(512f, 112f + i * 13f, 58f, 5f, -8f, new Color(0.3f, 0.3f, 0.32f)); }
            c.TiltedRect(470f, 160f, 110f, 8f, -8f, new Color(0.3f, 0.3f, 0.32f));
            c.TiltedRect(560f, 142f, 70f, 22f, -8f, Red);
            c.Line(380f, 196f, 392f, 110f, 7f, new Color(0.25f, 0.28f, 0.32f));
            c.Circle(394f, 80f, 32f, new Color(0.2f, 0.23f, 0.27f));
            c.Circle(394f, 80f, 26f, new Color(0.3f, 0.34f, 0.4f));
            for (int i = -2; i <= 2; i++) { c.Line(394f - 24f, 80f + i * 9f, 394f + 24f, 80f + i * 9f, 1.5f, new Color(0.12f, 0.14f, 0.17f)); c.Line(394f + i * 9f, 80f - 24f, 394f + i * 9f, 80f + 24f, 1.5f, new Color(0.12f, 0.14f, 0.17f)); }
        }

        private static void Rescission(ArtCanvas c)
        {
            c.Glow(480f, 100f, 220f, Red, 0.5f);
            c.Polygon(new[] { 400f, 30f, 500f, 24f, 480f, 110f, 508f, 188f, 404f, 190f }, Cream);
            c.Polygon(new[] { 520f, 34f, 590f, 30f, 592f, 186f, 520f, 190f, 496f, 108f }, new Color(0.9f, 0.87f, 0.76f));
            for (int i = 0; i < 6; i++) { c.Rect(414f, 50f + i * 22f, 60f - (i % 2) * 14f, 4f, new Color(0.35f, 0.35f, 0.38f)); c.Rect(530f, 50f + i * 22f, 46f - (i % 3) * 8f, 4f, new Color(0.35f, 0.35f, 0.38f)); }
            c.Line(430f, 40f, 570f, 176f, 14f, Red);
            c.Line(570f, 40f, 430f, 176f, 14f, Red);
            for (int i = 0; i < 12; i++)
            {
                c.Polygon(new[] { 240f + i * 36f, 200f, 258f + i * 36f, 200f, 282f + i * 36f, 172f, 264f + i * 36f, 172f }, i % 2 == 0 ? Gold : Ink, 0.85f);
            }
        }

        private static void Generic(ArtCanvas c, Color team)
        {
            c.Glow(480f, 100f, 210f, Gold, 0.4f);
            Person(c, 480f, 186f, 150f, team, Ink, false, false);
        }
    }
}
