using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Football.Core.Data;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Escudos reales de los clubes, si el usuario los puso en su proyecto (uso personal): imágenes PNG con fondo transparente en cualquier carpeta <c>Resources/Crests</c>
    /// (la recomendada es <c>Assets/MisEscudos/Resources/Crests</c>, que <c>ACTUALIZAR_JUEGO.bat</c> no toca), con el nombre del club en minúsculas, sin tildes y con guiones bajos
    /// (<c>boca_juniors.png</c>). Se muestran sin los puntitos sueltos que haya dejado el recorte (D-242); el archivo no se toca. Si un club no tiene imagen, se usa el escudo procedural de <see cref="ClubCrest"/>. El repositorio no trae ningún escudo (D-12, D-66).
    /// </summary>
    public static class CrestLibrary
    {
        private const string Folder = "Crests/";
        private const char Separator = '_';

        private const int MinRead = 256, MaxRead = 512; // tamaño al que se lee una imagen

        private static readonly Dictionary<string, Texture> Cache = new Dictionary<string, Texture>();
        private static readonly HashSet<string> Cleaned = new HashSet<string>(); // las que ya se revisaron

        /// <summary>Nombre de archivo (sin extensión) del escudo de un club: minúsculas, sin tildes y con guiones bajos en lugar de espacios y signos.</summary>
        /// <param name="teamName">Nombre completo del club.</param>
        public static string SlugOf(string teamName)
        {
            string decomposed = (teamName ?? string.Empty).ToLowerInvariant().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(decomposed.Length);
            foreach (char c in decomposed)
            {
                UnicodeCategory category = CharUnicodeInfo.GetUnicodeCategory(c);
                if (category == UnicodeCategory.NonSpacingMark)
                {
                    continue;
                }

                bool alnum = c >= 'a' && c <= 'z' || c >= '0' && c <= '9';
                if (alnum)
                {
                    sb.Append(c);
                }
                else if (sb.Length > 0 && sb[sb.Length - 1] != Separator)
                {
                    sb.Append(Separator);
                }
            }

            return sb.ToString().Trim(Separator);
        }

        /// <summary>Hay una imagen del escudo de este club. No la limpia: sirve para contarlas sin frenar.</summary>
        /// <param name="team">Club.</param>
        public static bool Has(TeamDefinition team) => Load(SlugOf(team.Name)) != null;

        /// <summary>Imagen del escudo real del club, sin los restos del recorte, o null si no hay (se busca y se limpia una sola vez).</summary>
        /// <param name="team">Club.</param>
        public static Texture Find(TeamDefinition team)
        {
            string slug = SlugOf(team.Name);
            Texture found = Load(slug);
            if (found != null && Cleaned.Add(slug))
            {
                Cache[slug] = found = Clean(found);
            }

            return found;
        }

        private static Texture Load(string slug)
        {
            if (Cache.TryGetValue(slug, out Texture cached))
            {
                return cached;
            }

            Texture found = Resources.Load<Texture2D>(Folder + slug);
            if (found == null)
            {
                Sprite sprite = Resources.Load<Sprite>(Folder + slug); // si el proyecto importa las imágenes como Sprite
                found = sprite != null ? sprite.texture : null;
            }

            Cache[slug] = found;
            return found;
        }

        // La misma imagen si no tenía nada suelto; si no, una copia limpia, y la original se suelta de la memoria.
        private static Texture Clean(Texture picture)
        {
            Color32[] pixels = Read(picture, out int width, out int height);
            if (!CrestFit.Clean(pixels, width, height))
            {
                return picture;
            }

            var clean = new Texture2D(width, height, TextureFormat.RGBA32, true) { name = picture.name, filterMode = picture.filterMode, wrapMode = TextureWrapMode.Clamp };
            clean.SetPixels32(pixels);
            clean.Apply(true, true);
            Resources.UnloadAsset(picture);
            return clean;
        }

        /// <summary>Píxeles de una imagen, fila por fila desde abajo. Unity las importa sin permiso de lectura y, en el teléfono, comprimidas: la placa la copia a una textura temporal y de ahí
        /// se leen. Frena la placa un instante, así que solo se pide la primera vez que aparece un club, nunca durante el juego.</summary>
        /// <param name="picture">Imagen.</param>
        /// <param name="width">Ancho al que se leyó: una muy chica se suaviza y una enorme no gasta de más.</param>
        /// <param name="height">Alto al que se leyó.</param>
        public static Color32[] Read(Texture picture, out int width, out int height)
        {
            int longest = Mathf.Max(picture.width, picture.height);
            float scale = Mathf.Clamp(longest, MinRead, MaxRead) / (float)longest;
            width = Mathf.Max(1, Mathf.RoundToInt(picture.width * scale));
            height = Mathf.Max(1, Mathf.RoundToInt(picture.height * scale));

            RenderTexture before = RenderTexture.active;
            RenderTexture copy = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); // sRGB: los colores llegan como están en el archivo
            Graphics.Blit(picture, copy);
            RenderTexture.active = copy;
            var readable = new Texture2D(width, height, TextureFormat.RGBA32, false);
            readable.ReadPixels(new Rect(0f, 0f, width, height), 0, 0, false);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(copy);
            Color32[] pixels = readable.GetPixels32();
            Object.Destroy(readable);
            return pixels;
        }
    }
}
