using System.Collections.Generic;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Prepara la imagen de un escudo. Para todos los lugares donde se ve le saca los puntitos sueltos que deja un recorte (<see cref="Clean"/>); para el pecho
    /// (<see cref="ChestCrests"/>), además, le saca los márgenes transparentes, la centra lo más grande posible sin deformarla y la achica promediando, para que un escudo de 256 píxeles
    /// se siga leyendo en 90. Solo cuentas sobre píxeles: no usa texturas ni la placa gráfica.
    /// </summary>
    public static class CrestFit
    {
        private const byte Visible = 8; // por debajo, un píxel se toma como fondo: los bordes de un recorte suelen dejar restos casi invisibles
        private const byte Firm = 128; // por encima, un píxel es del dibujo y no del borde suavizado
        private const float SoftEdge = 0.016f; // ancho del borde suavizado que se conserva (parte del lado de la imagen)
        private const int Kept = -1, Dropped = -2; // marcas de los píxeles que quedan y de los que se borran
        private const float LoosePiece = 0.012f; // una pieza suelta más chica que esta parte de la principal es un resto del recorte; las estrellas de los escudos miden más

        /// <summary>Borra los restos sueltos del recorte y le da a lo transparente el color del borde más cercano: así, al achicarse, no aparece un halo.</summary>
        /// <param name="picture">Imagen, fila por fila desde abajo; se modifica.</param>
        /// <param name="width">Ancho de la imagen.</param>
        /// <param name="height">Alto de la imagen.</param>
        /// <returns>Falso si no había nada que borrar.</returns>
        public static bool Clean(Color32[] picture, int width, int height)
        {
            if (!Tidy(picture, width, height))
            {
                return false;
            }

            Bleed(picture, width, 0, 0, width, height);
            return true;
        }

        /// <summary>Dibuja la imagen en un lugar cuadrado de la textura. El resto del lugar queda transparente, con el color del borde más cercano: así, al achicarse, no aparece un halo.</summary>
        /// <param name="picture">Imagen, fila por fila desde abajo. Se le borran los restos del recorte.</param>
        /// <param name="width">Ancho de la imagen.</param>
        /// <param name="height">Alto de la imagen.</param>
        /// <param name="aspect">Ancho sobre alto del parche donde se va a ver el lugar, que no es cuadrado.</param>
        /// <param name="pixels">Textura donde se escribe.</param>
        /// <param name="stride">Ancho de esa textura.</param>
        /// <param name="x0">Columna donde empieza el lugar.</param>
        /// <param name="y0">Fila donde empieza el lugar.</param>
        /// <param name="cell">Lado del lugar.</param>
        /// <param name="margin">Margen libre alrededor.</param>
        /// <returns>Falso si la imagen no tiene nada visible; en ese caso no escribe nada.</returns>
        public static bool Into(Color32[] picture, int width, int height, float aspect, Color32[] pixels, int stride, int x0, int y0, int cell, int margin)
        {
            Tidy(picture, width, height);
            if (!Bounds(picture, width, height, out int left, out int bottom, out int right, out int top))
            {
                return false;
            }

            float inner = cell - 2 * margin, shape = (right - left) / (float)(top - bottom) / aspect; // más de 1: toca los costados; menos, arriba y abajo
            float drawnWidth = inner * Mathf.Min(1f, shape), drawnHeight = inner * Mathf.Min(1f, 1f / shape);
            float startX = (cell - drawnWidth) * 0.5f, startY = (cell - drawnHeight) * 0.5f;
            float stepX = (right - left) / drawnWidth, stepY = (top - bottom) / drawnHeight;
            for (int y = 0; y < cell; y++)
            {
                float v = bottom + (y - startY) * stepY;
                for (int x = 0; x < cell; x++)
                {
                    float u = left + (x - startX) * stepX;
                    pixels[(y0 + y) * stride + x0 + x] = Average(picture, width, Mathf.Max(u, left), Mathf.Min(u + stepX, right), Mathf.Max(v, bottom), Mathf.Min(v + stepY, top), stepX * stepY);
                }
            }

            Bleed(pixels, stride, x0, y0, cell, cell);
            return true;
        }

        // Separa la imagen en piezas que se tocan y borra las muy chicas. Las piezas se cuentan solo con los píxeles firmes: muchas motitas están unidas al escudo por un puente casi
        // transparente. Los demás píxeles son el borde suavizado, y quedan solo si están cerca de una pieza que quedó. Falso si no había nada que borrar.
        private static bool Tidy(Color32[] picture, int width, int height)
        {
            var piece = new int[picture.Length]; // a qué pieza pertenece cada píxel; 0 = ninguna
            var pending = new int[picture.Length];
            var sizes = new List<int> { 0 };
            int largest = 0, count = 0, id = 0;
            byte floor = Firm;
            for (int start = 0; start < picture.Length; start++)
            {
                if (piece[start] != 0 || picture[start].a <= Firm)
                {
                    continue;
                }

                int size = 0;
                id = sizes.Count;
                Reach(start);
                while (count > 0)
                {
                    int at = pending[--count];
                    size++;
                    Around(at);
                }

                sizes.Add(size);
                largest = Mathf.Max(largest, size);
            }

            // Los que quedan avanzan de a un paso por el borde suavizado.
            for (int i = 0; i < picture.Length; i++)
            {
                if (piece[i] > 0)
                {
                    piece[i] = sizes[piece[i]] < largest * LoosePiece ? Dropped : Kept;
                    if (piece[i] == Kept)
                    {
                        pending[count++] = i;
                    }
                }
            }

            id = Kept;
            floor = Visible;
            int steps = Mathf.Max(1, Mathf.RoundToInt(Mathf.Max(width, height) * SoftEdge));
            for (int step = 0, from = 0; step < steps; step++)
            {
                for (int to = count; from < to; from++)
                {
                    Around(pending[from]);
                }
            }

            bool found = false;
            for (int i = 0; i < picture.Length; i++)
            {
                if (piece[i] != Kept)
                {
                    found |= picture[i].a > Visible;
                    picture[i] = default;
                }
            }

            return found;

            void Around(int at)
            {
                int x = at % width;
                if (x > 0) Reach(at - 1);
                if (x < width - 1) Reach(at + 1);
                if (at >= width) Reach(at - width);
                if (at < picture.Length - width) Reach(at + width);
            }

            void Reach(int pixel)
            {
                if (piece[pixel] == 0 && picture[pixel].a > floor)
                {
                    piece[pixel] = id;
                    pending[count++] = pixel;
                }
            }
        }

        // Recuadro de lo que se ve; derecha y arriba quedan afuera.
        private static bool Bounds(Color32[] picture, int width, int height, out int left, out int bottom, out int right, out int top)
        {
            left = width;
            bottom = height;
            right = top = 0;
            for (int y = 0, i = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++, i++)
                {
                    if (picture[i].a > Visible)
                    {
                        left = Mathf.Min(left, x);
                        right = Mathf.Max(right, x + 1);
                        bottom = Mathf.Min(bottom, y);
                        top = y + 1;
                    }
                }
            }

            return right > 0;
        }

        // Promedio de un recuadro de la imagen. Cada píxel pesa por lo que cae adentro y por su opacidad: el color del fondo transparente no cuenta.
        private static Color32 Average(Color32[] picture, int width, float u0, float u1, float v0, float v1, float area)
        {
            float r = 0f, g = 0f, b = 0f, a = 0f;
            for (int y = Mathf.FloorToInt(v0); y < v1; y++)
            {
                float rows = Mathf.Min(y + 1, v1) - Mathf.Max(y, v0);
                for (int x = Mathf.FloorToInt(u0); x < u1; x++)
                {
                    Color32 c = picture[y * width + x];
                    float weight = rows * (Mathf.Min(x + 1, u1) - Mathf.Max(x, u0)) * c.a;
                    r += c.r * weight;
                    g += c.g * weight;
                    b += c.b * weight;
                    a += weight;
                }
            }

            return a > 0f ? new Color32(ToByte(r / a), ToByte(g / a), ToByte(b / a), ToByte(a / area)) : default;
        }

        // Dos pasadas, una hacia cada esquina: cada píxel transparente toma el color de su vecino ya pintado.
        private static void Bleed(Color32[] pixels, int stride, int x0, int y0, int width, int height)
        {
            var painted = new bool[width * height];
            for (int i = 0; i < painted.Length; i++)
            {
                painted[i] = pixels[(y0 + i / width) * stride + x0 + i % width].a > 0;
            }

            for (int i = 0; i < painted.Length; i++)
            {
                Take(i, i % width > 0 ? i - 1 : -1, i - width);
            }

            for (int i = painted.Length - 1; i >= 0; i--)
            {
                Take(i, i % width < width - 1 ? i + 1 : -1, i + width);
            }

            void Take(int to, int side, int row)
            {
                int from = side >= 0 && painted[side] ? side : row >= 0 && row < painted.Length && painted[row] ? row : -1;
                if (painted[to] || from < 0)
                {
                    return;
                }

                Color32 c = pixels[(y0 + from / width) * stride + x0 + from % width];
                pixels[(y0 + to / width) * stride + x0 + to % width] = new Color32(c.r, c.g, c.b, 0);
                painted[to] = true;
            }
        }

        private static byte ToByte(float v) => (byte)Mathf.Clamp(v + 0.5f, 0f, 255f);
    }
}
