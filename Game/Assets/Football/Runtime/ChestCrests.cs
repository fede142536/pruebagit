using Football.Core.Data;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Los escudos del pecho de las camisetas, en colores: una textura chica y compartida con un lugar por club, publicada como la textura global <c>_FootballCrests</c>. Como los
    /// apellidos (<see cref="PlayerNames"/>), al ser global el material de los jugadores sigue siendo uno solo. Cada vértice del pecho lleva el número de su lugar (D-238).
    /// </summary>
    public static class ChestCrests
    {
        /// <summary>Columnas y filas de la textura.</summary>
        public const int Columns = 4, Rows = 2;

        private const int Cell = 128, Margin = 4, Slots = Columns * Rows, Width = Columns * Cell, Height = Rows * Cell;
        private static readonly int CrestsId = Shader.PropertyToID("_FootballCrests");
        private static readonly string[] Keys = new string[Slots];
        private static readonly int[] Asked = new int[Slots];
        private static Color32[] _pixels;
        private static Texture2D _texture;
        private static int _clock;

        /// <summary>Lugar del escudo de un club (de 1 en adelante, para <see cref="KitColors.Crest"/>). Si no estaba, lo pinta en el que hace más que nadie pide.</summary>
        /// <param name="home">Camiseta titular del club: de sus colores sale el escudo.</param>
        public static int Slot(KitColors home)
        {
            string key = CrestArt.KeyOf(home);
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

            Paint(home, slot);
            Keys[slot] = key;
            Asked[slot] = ++_clock;
            return slot + 1;
        }

        /// <summary>Una camiseta de un club con su escudo en el pecho.</summary>
        /// <param name="kit">La camiseta (cualquiera de las del club).</param>
        /// <param name="team">El club; si es null, el escudo sale de los colores de la camiseta.</param>
        public static KitColors Wear(KitColors kit, TeamDefinition team)
        {
            kit.Crest = Slot(team != null ? KitColors.From(team.Home) : kit);
            return kit;
        }

        private static void Paint(KitColors home, int slot)
        {
            if (_texture == null)
            {
                _pixels = new Color32[Width * Height];
                _texture = new Texture2D(Width, Height, TextureFormat.RGBA32, true) { name = "FootballCrests", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                Shader.SetGlobalTexture(CrestsId, _texture);
            }

            // El escudo llena la celda (el parche del pecho ya tiene su proporción) salvo un margen, para que al achicarse no se mezcle con el de al lado.
            const int side = Cell - 2 * Margin;
            CrestArt.Paint(home, false, _pixels, Width, slot % Columns * Cell + Margin, slot / Columns * Cell + Margin, side, side);
            _texture.SetPixels32(_pixels);
            _texture.Apply(true, false);
        }
    }
}
