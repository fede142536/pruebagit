using UnityEngine;

namespace Football.Game
{
    /// <summary>Textura del resplandor de los reflectores: un círculo blanco cálido que se apaga suave hacia el borde (se genera una vez).</summary>
    public static class GlowTexture
    {
        private const int Size = 64;
        private const float Falloff = 2.4f;
        private static readonly Color32 Warm = new Color32(255, 247, 214, 255);
        private static Texture2D _cached;

        /// <summary>Textura del resplandor.</summary>
        public static Texture2D Get()
        {
            if (_cached != null)
            {
                return _cached;
            }

            var pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float dx = (x + 0.5f) / Size * 2f - 1f, dy = (y + 0.5f) / Size * 2f - 1f;
                    float d = Mathf.Min(1f, Mathf.Sqrt(dx * dx + dy * dy));
                    float a = Mathf.Pow(1f - d, Falloff);
                    pixels[y * Size + x] = new Color32(Warm.r, Warm.g, Warm.b, (byte)Mathf.Clamp(Mathf.RoundToInt(a * 255f), 0, 255));
                }
            }

            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            _cached = texture;
            return texture;
        }
    }
}
