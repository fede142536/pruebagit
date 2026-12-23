using System;

namespace Football.Game
{
    /// <summary>
    /// Dibujo por código de las piezas del tema visual (esquinas cortadas, cintas inclinadas, pincelada y fondo de estadio), sin nada de Unity: devuelve los píxeles
    /// en RGBA, de abajo hacia arriba. <see cref="UiArt"/> los convierte en imágenes una sola vez. No hay archivos ni ilustraciones de terceros.
    /// </summary>
    public static class UiArtPixels
    {
        /// <summary>Lado de las piezas que se estiran por partes.</summary>
        public const int PieceSize = 64;
        /// <summary>Píxeles de cada borde que no se estiran (contienen el corte o la inclinación).</summary>
        public const int PieceBorder = 24;
        /// <summary>Tamaño de la pincelada.</summary>
        public const int BrushWidth = 512, BrushHeight = 96;
        /// <summary>Tamaño del fondo.</summary>
        public const int BackdropWidth = 640, BackdropHeight = 360;

        private const float Cut = 16f;              // lado del triángulo que se quita en las dos esquinas
        private const float LineThickness = 2.4f;
        private const float Slant = 18f;            // cuánto se inclina la cinta
        private const float HalfRoot = 0.70710678f; // distancia a una diagonal de 45°

        /// <summary>Panel con dos esquinas cortadas (arriba a la izquierda y abajo a la derecha), relleno y blanco.</summary>
        public static byte[] Chamfer() => Piece((x, y) => Cover(ChamferDistance(x, y)));

        /// <summary>Solo el contorno del panel de esquinas cortadas.</summary>
        public static byte[] ChamferLine() => Piece((x, y) =>
        {
            float d = ChamferDistance(x, y);
            return Cover(d) * (1f - Cover(d - LineThickness));
        });

        /// <summary>El mismo panel, opaco abajo y transparente arriba: tiñe las baldosas con su color.</summary>
        public static byte[] ChamferFade() => Piece((x, y) =>
        {
            float t = 1f - y / PieceSize;
            return Cover(ChamferDistance(x, y)) * t * t;
        });

        /// <summary>Cinta inclinada (paralelogramo), que se estira a lo ancho sin cambiar la inclinación.</summary>
        public static byte[] Slash() => Piece((x, y) =>
        {
            float shift = Slant * y / PieceSize;
            return Cover(Math.Min(x - shift, PieceSize - Slant + shift - x));
        });

        /// <summary>Pincelada: trazo con cerdas marcadas y puntas irregulares.</summary>
        public static byte[] Brush()
        {
            var px = new byte[BrushWidth * BrushHeight * 4];
            for (int y = 0; y < BrushHeight; y++)
            {
                float v = Math.Abs(y / (float)(BrushHeight - 1) * 2f - 1f);
                float rough = Noise(y * 0.21f, 3f) * 0.7f + Noise(y * 0.9f, 8f) * 0.3f;
                float start = 8f + 60f * rough * (0.3f + v);
                float end = BrushWidth - 6f - 150f * Noise(y * 0.33f, 17f) * (0.25f + v);
                for (int x = 0; x < BrushWidth; x++)
                {
                    float edge = Clamp01((x - start) / 6f) * Clamp01((end - x) / 10f);
                    float side = Clamp01((1f - v - 0.10f * Noise(x * 0.045f, y < BrushHeight / 2 ? 31f : 47f)) * 14f);
                    float along = x / (float)BrushWidth;
                    float bristle = Noise(x * 0.012f, y * 0.62f + 90f); // las cerdas se secan hacia el final del trazo
                    float dry = Clamp01((bristle - (0.62f * along - 0.12f)) * 7f);
                    Set(px, y * BrushWidth + x, 255, 255, 255, edge * side * dry);
                }
            }

            return px;
        }

        /// <summary>Fondo de los menús: noche azul, luces de estadio en las esquinas y bandas diagonales.</summary>
        public static byte[] Backdrop()
        {
            var px = new byte[BackdropWidth * BackdropHeight * 4];
            for (int y = 0; y < BackdropHeight; y++)
            {
                float v = y / (float)(BackdropHeight - 1);
                for (int x = 0; x < BackdropWidth; x++)
                {
                    float u = x / (float)(BackdropWidth - 1);
                    float r = 6f + 7f * v, g = 11f + 15f * v, b = 24f + 30f * v;
                    float band = Band(u * 1.78f - v * 0.45f);
                    r += 5f * band;
                    g += 17f * band;
                    b += 38f * band;
                    float glow = Glow(u, v, 0.14f) + Glow(u, v, 0.86f);
                    r += 46f * glow;
                    g += 70f * glow;
                    b += 104f * glow;
                    float grass = Clamp01(1f - v * 3.2f);
                    g += 16f * grass * grass;
                    float grain = (Hash(x, y) - 0.5f) * 2.4f; // evita los escalones del degradado en pantallas oscuras
                    Set(px, y * BackdropWidth + x, r + grain, g + grain, b + grain, 1f);
                }
            }

            return px;
        }

        private static float Glow(float u, float v, float lampU)
        {
            float dx = (u - lampU) * 1.78f, dy = v - 0.93f;
            float d = (float)Math.Sqrt(dx * dx + dy * dy);
            float near = Clamp01(1f - d / 0.62f);
            return near * near * near;
        }

        // Tres bandas diagonales de distinto ancho, más marcadas hacia la derecha.
        private static float Band(float t)
        {
            float s = Stripe(t, 0.93f, 0.055f) * 0.45f + Stripe(t, 1.14f, 0.12f) + Stripe(t, 1.36f, 0.03f) * 0.6f + Stripe(t, 0.02f, 0.06f) * 0.6f;
            return Math.Min(1f, s);
        }

        private static float Stripe(float t, float center, float half) => Clamp01((half - Math.Abs(t - center)) * 220f);

        private static byte[] Piece(Func<float, float, float> alpha)
        {
            var px = new byte[PieceSize * PieceSize * 4];
            for (int y = 0; y < PieceSize; y++)
            {
                for (int x = 0; x < PieceSize; x++)
                {
                    Set(px, y * PieceSize + x, 255, 255, 255, alpha(x + 0.5f, y + 0.5f));
                }
            }

            return px;
        }

        // Distancia al borde (positiva adentro); y crece hacia arriba.
        private static float ChamferDistance(float x, float y)
        {
            float box = Math.Min(Math.Min(x, PieceSize - x), Math.Min(y, PieceSize - y));
            float topLeft = (x + (PieceSize - y) - Cut) * HalfRoot, bottomRight = (PieceSize - x + y - Cut) * HalfRoot;
            return Math.Min(box, Math.Min(topLeft, bottomRight));
        }

        private static float Cover(float distance) => Clamp01(distance + 0.5f);

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;

        private static float Noise(float x, float y)
        {
            int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float low = Hash(ix, iy) + (Hash(ix + 1, iy) - Hash(ix, iy)) * fx;
            float high = Hash(ix, iy + 1) + (Hash(ix + 1, iy + 1) - Hash(ix, iy + 1)) * fx;
            return low + (high - low) * fy;
        }

        private static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
            }
        }

        private static void Set(byte[] px, int i, float r, float g, float b, float a)
        {
            px[i * 4] = ToByte(r);
            px[i * 4 + 1] = ToByte(g);
            px[i * 4 + 2] = ToByte(b);
            px[i * 4 + 3] = ToByte(a * 255f);
        }

        private static byte ToByte(float v) => (byte)(v <= 0f ? 0f : v >= 255f ? 255f : v + 0.5f);
    }
}
