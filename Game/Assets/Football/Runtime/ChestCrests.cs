using Football.Core.Data;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Los escudos del pecho de las camisetas, en colores: una textura chica y compartida con un lugar por club, publicada como la textura global <c>_FootballCrests</c>. Como los
    /// apellidos (<see cref="PlayerNames"/>), al ser global el material de los jugadores sigue siendo uno solo. Cada vértice del pecho lleva el número de su lugar (D-238).
    /// Si el usuario puso la imagen del escudo de un club (<see cref="CrestLibrary"/>), va esa; si no, el de fantasía de <see cref="CrestArt"/> (D-239).
    /// </summary>
    public static class ChestCrests
    {
        /// <summary>Columnas y filas de la textura.</summary>
        public const int Columns = 4, Rows = 2;

        private const int Cell = 96, Margin = 3, Slots = Columns * Rows, Width = Columns * Cell, Height = Rows * Cell;
        private const int MinRead = 256, MaxRead = 512; // tamaño al que se lee la imagen del usuario: una muy chica se suaviza y una enorme no gasta de más
        private const string PictureKey = "imagen:";
        private static readonly int CrestsId = Shader.PropertyToID("_FootballCrests");
        private static readonly string[] Keys = new string[Slots];
        private static readonly int[] Asked = new int[Slots];
        private static Color32[] _pixels;
        private static Texture2D _texture;
        private static int _clock;

        /// <summary>Lugar del escudo de un club (de 1 en adelante, para <see cref="KitColors.Crest"/>). Si no estaba, lo pinta en el que hace más que nadie pide.</summary>
        /// <param name="home">Camiseta titular del club: de sus colores sale el escudo.</param>
        public static int Slot(KitColors home) => Slot(CrestArt.KeyOf(home), home, null);

        private static int Slot(string key, KitColors home, Texture picture)
        {
            int slot = 0;
            for (int i = 0; i < Slots; i++)
            {
                if (Keys[i] == key && _texture != null)
                {
                    Asked[i] = ++_clock;
                    return i + 1;
                }

                slot = Asked[i] < Asked[slot] ? i : slot;
            }

            Paint(home, picture, slot);
            Keys[slot] = key;
            Asked[slot] = ++_clock;
            return slot + 1;
        }

        /// <summary>Una camiseta de un club con su escudo en el pecho.</summary>
        /// <param name="kit">La camiseta (cualquiera de las del club).</param>
        /// <param name="team">El club; si es null, el escudo sale de los colores de la camiseta.</param>
        public static KitColors Wear(KitColors kit, TeamDefinition team) => Wear(kit, team, team != null ? KitColors.From(team.Home) : kit);

        /// <summary>Una camiseta de un club con su escudo en el pecho, cuando la titular no es la del archivo (se está editando).</summary>
        /// <param name="kit">La camiseta (cualquiera de las del club).</param>
        /// <param name="team">El club; de él sale la imagen que puso el usuario, si la hay.</param>
        /// <param name="home">Camiseta titular: sin imagen, de sus colores sale el escudo.</param>
        public static KitColors Wear(KitColors kit, TeamDefinition team, KitColors home)
        {
            Texture picture = team != null ? CrestLibrary.Find(team) : null;
            kit.Crest = picture != null ? Slot(PictureKey + CrestLibrary.SlugOf(team.Name), home, picture) : Slot(home);
            return kit;
        }

        private static void Paint(KitColors home, Texture picture, int slot)
        {
            if (_texture == null)
            {
                _pixels = new Color32[Width * Height];
                _texture = new Texture2D(Width, Height, TextureFormat.RGBA32, true) { name = "FootballCrests", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                Shader.SetGlobalTexture(CrestsId, _texture);
            }

            // El escudo llena la celda (el parche del pecho ya tiene su proporción) salvo un margen, para que al achicarse no se mezcle con el de al lado.
            int x0 = slot % Columns * Cell, y0 = slot / Columns * Cell;
            for (int y = 0; y < Cell; y++)
            {
                System.Array.Clear(_pixels, (y0 + y) * Width + x0, Cell); // que no quede nada del escudo anterior
            }

            if (picture == null || !CrestFit.Into(Read(picture, out int width, out int height), width, height, CrestArt.Aspect, _pixels, Width, x0, y0, Cell, Margin))
            {
                const int side = Cell - 2 * Margin;
                CrestArt.Paint(home, false, _pixels, Width, x0 + Margin, y0 + Margin, side, side);
            }

            _texture.SetPixels32(_pixels);
            _texture.Apply(true, false);
        }

        // Unity importa las imágenes sin permiso de lectura y, en el teléfono, comprimidas: la placa la copia a una textura temporal y de ahí se leen los píxeles. Frena la placa un
        // instante, así que solo pasa la primera vez que aparece un club (al elegirlo o al armar el partido), nunca durante el juego.
        private static Color32[] Read(Texture picture, out int width, out int height)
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
