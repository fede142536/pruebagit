using UnityEngine;

namespace Football.Game
{
    /// <summary>Círculos que se apagan suave hacia el borde: el resplandor de los reflectores y el oscurecido bajo los pies (se generan una vez).</summary>
    public static class GlowTexture
    {
        private const int Size = 64;
        private const float Falloff = 2.4f;
        private static readonly Color32 Warm = new Color32(255, 247, 214, 255);
        private static Texture2D _cached, _shade;

        /// <summary>Textura del resplandor.</summary>
        public static Texture2D Get() => _cached != null ? _cached : (_cached = Build(Warm, d => Mathf.Pow(1f - d, Falloff)));

        /// <summary>Textura del oscurecido bajo los pies: blanca, llena en el medio y sin borde marcado.</summary>
        public static Texture2D GetShade() => _shade != null ? _shade : (_shade = Build(new Color32(255, 255, 255, 255), d => (1f - d * d) * (1f - d * d)));

        private static Texture2D Build(Color32 color, System.Func<float, float> alpha)
        {
            var pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float dx = (x + 0.5f) / Size * 2f - 1f, dy = (y + 0.5f) / Size * 2f - 1f;
                    float d = Mathf.Min(1f, Mathf.Sqrt(dx * dx + dy * dy));
                    pixels[y * Size + x] = new Color32(color.r, color.g, color.b, (byte)Mathf.Clamp(Mathf.RoundToInt(alpha(d) * 255f), 0, 255));
                }
            }

            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }
}
