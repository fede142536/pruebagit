using System;
using System.Globalization;

namespace Football.Core.Data
{
    /// <summary>Con qué camiseta sale cada equipo (0 titular, 1 suplente) y cuánto se distinguen.</summary>
    public readonly struct KitPairing
    {
        /// <summary>Camiseta del primer equipo (el dueño de casa).</summary>
        public readonly int First;
        /// <summary>Camiseta del segundo equipo.</summary>
        public readonly int Second;
        /// <summary>Cuánto se distinguen (<see cref="KitContrast.Difference"/>).</summary>
        public readonly float Difference;

        /// <summary>Crea la combinación.</summary>
        /// <param name="first">Camiseta del primero.</param>
        /// <param name="second">Camiseta del segundo.</param>
        /// <param name="difference">Cuánto se distinguen.</param>
        public KitPairing(int first, int second, float difference)
        {
            First = first;
            Second = second;
            Difference = difference;
        }

        /// <summary>Se distinguen bien desde lejos.</summary>
        public bool IsClear => Difference >= KitContrast.Clear;
    }

    /// <summary>
    /// Si dos camisetas se confunden en la cancha (D-237). Cuenta los dos colores y cuánta tela ocupa cada uno según el diseño: así, dos camisetas con las mismas rayas en orden
    /// inverso son iguales, y una lisa no se parece a otra que solo comparte el color de la franja.
    /// </summary>
    public static class KitContrast
    {
        /// <summary>Desde esta diferencia los equipos se distinguen bien (0 = iguales; 1,73 = negro contra blanco).</summary>
        public const float Clear = 0.5f;

        // Parte de la camiseta que ocupa el color secundario en cada diseño.
        private const float HalfShare = 0.5f, BandShare = 0.28f, AccentShare = 0.25f;
        private const float ByteMax = 255f;

        /// <summary>Diferencia de color entre dos camisetas: cuánto hay que cambiar una, en promedio, para que quede con los colores de la otra.</summary>
        /// <param name="a">Una equipación.</param>
        /// <param name="b">La otra.</param>
        /// <returns>0 si tienen los mismos colores en la misma proporción.</returns>
        public static float Difference(KitDefinition a, KitDefinition b)
        {
            float sa = SecondShare(a.Pattern), sb = SecondShare(b.Pattern);
            float mainMain = Distance(a.Shirt, b.Shirt), mainSecond = Distance(a.Shirt, b.Secondary);
            float secondMain = Distance(a.Secondary, b.Shirt), secondSecond = Distance(a.Secondary, b.Secondary);
            // Se reparte la tela de una sobre la otra de la manera más barata: con dos colores, el mínimo está en uno de los dos extremos.
            float least = Math.Max(0f, 1f - sa - sb), most = Math.Min(1f - sa, 1f - sb);
            float Cost(float kept) => kept * mainMain + (1f - sa - kept) * mainSecond + (1f - sb - kept) * secondMain + (kept + sa + sb - 1f) * secondSecond;
            return Math.Min(Cost(least), Cost(most));
        }

        /// <summary>
        /// Elige las camisetas. Respeta las preferidas si se distinguen; si no, cambia primero la del segundo equipo, después la del primero y al final las dos. Si ninguna combinación
        /// alcanza, queda la que más se distingue.
        /// </summary>
        /// <param name="first">Primer equipo (el dueño de casa).</param>
        /// <param name="second">Segundo equipo.</param>
        /// <param name="firstKit">Camiseta preferida del primero (0 titular, 1 suplente).</param>
        /// <param name="secondKit">Camiseta preferida del segundo.</param>
        public static KitPairing Choose(TeamDefinition first, TeamDefinition second, int firstKit = 0, int secondKit = 0)
        {
            KitPairing best = default;
            for (int option = 0; option < 4; option++)
            {
                int f = option < 2 ? firstKit : 1 - firstKit, s = option % 2 == 0 ? secondKit : 1 - secondKit;
                var pairing = new KitPairing(f, s, Difference(KitOf(first, f), KitOf(second, s)));
                if (pairing.IsClear)
                {
                    return pairing;
                }

                if (option == 0 || pairing.Difference > best.Difference)
                {
                    best = pairing;
                }
            }

            return best;
        }

        /// <summary>La equipación de un equipo.</summary>
        /// <param name="team">Equipo.</param>
        /// <param name="kit">0 titular, 1 suplente.</param>
        public static KitDefinition KitOf(TeamDefinition team, int kit) => kit == 1 ? team.Away : team.Home;

        private static float SecondShare(string pattern)
        {
            switch ((pattern ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "stripes":
                case "halves":
                    return HalfShare;
                case "band":
                case "bandcenter":
                    return BandShare;
                case "sash":
                case "chevron":
                case "sleeves":
                    return AccentShare;
                default:
                    return 0f;
            }
        }

        private static float Distance(string a, string b)
        {
            int x = Rgb(a), y = Rgb(b);
            float red = ((x >> 16) - (y >> 16)) / ByteMax, green = ((x >> 8 & 0xFF) - (y >> 8 & 0xFF)) / ByteMax, blue = ((x & 0xFF) - (y & 0xFF)) / ByteMax;
            return (float)Math.Sqrt(red * red + green * green + blue * blue);
        }

        // «#RRGGBB»; un color mal escrito cuenta como blanco, igual que al dibujarlo.
        private static int Rgb(string hex) =>
            hex != null && hex.Length == 7 && hex[0] == '#' && int.TryParse(hex.Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int value) ? value : 0xFFFFFF;
    }
}
