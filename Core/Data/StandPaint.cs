using System;

namespace Football.Core.Data
{
    /// <summary>
    /// Cómo están pintadas las tribunas de un estadio y qué hay en cada una (D-357): colores elegidos, estado de la pintura y si la gente va de pie o sentada.
    /// Un color vacío es el de siempre en ese estadio; también valen «Shirt» y «Second» (los del club) y «#RRGGBB».
    /// </summary>
    public sealed class StandPaint
    {
        /// <summary><see cref="Standing"/> sin elegir: lo que trae el estilo del estadio.</summary>
        public const int AsBuilt = -1;

        /// <summary>Paredes y frentes de las bandejas.</summary>
        public string Wall = string.Empty;
        /// <summary>Butacas o gradas.</summary>
        public string Seats = string.Empty;
        /// <summary>Segundo color de las butacas.</summary>
        public string Accent = string.Empty;
        /// <summary>Estado de la pintura: 1 recién hecha, 0 arruinada.</summary>
        public float Upkeep = 1f;
        /// <summary>Tribunas en las que se mira el partido de pie: un bit por <see cref="StandSide"/>, o <see cref="AsBuilt"/>.</summary>
        public int Standing = AsBuilt;

        /// <summary>Copia.</summary>
        public StandPaint Clone() => (StandPaint)MemberwiseClone();

        /// <summary>Tiene los mismos colores que otra.</summary>
        /// <param name="other">La otra.</param>
        public bool SameColors(StandPaint other) => Wall == other.Wall && Seats == other.Seats && Accent == other.Accent;

        /// <summary>Tribunas de pie de un estadio, ya resueltas.</summary>
        /// <param name="style">Estilo del estadio.</param>
        /// <param name="paint">Lo elegido (null = nada).</param>
        /// <returns>Un bit por <see cref="StandSide"/>.</returns>
        public static int StandingOf(StadiumStyle style, StandPaint paint)
        {
            int chosen = paint?.Standing ?? AsBuilt;
            return chosen != AsBuilt ? chosen : style.Seated ? 0 : Ends;
        }

        /// <summary>Las dos cabeceras: las populares.</summary>
        public const int Ends = 1 << (int)StandSide.Left | 1 << (int)StandSide.Right;

        /// <summary>Un color escrito como lo entiende el juego.</summary>
        /// <param name="color">Texto.</param>
        public static bool IsColor(string color)
        {
            if (string.IsNullOrEmpty(color) || color == "Shirt" || color == "Second")
            {
                return color != null;
            }

            if (color.Length != 7 || color[0] != '#')
            {
                return false;
            }

            for (int i = 1; i < color.Length; i++)
            {
                if (!Uri.IsHexDigit(color[i]))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
