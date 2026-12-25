using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Plano inclinado de una tribuna (la superficie de sus escalones): un punto de origen en el centro de la fila de abajo y tres ejes. Sirve para apoyar telones,
    /// banderones y cintas sobre la cuesta con su misma inclinación.
    /// </summary>
    public struct StandPlane
    {
        /// <summary>Centro de la primera fila, sobre la superficie.</summary>
        public Vector3 Origin;
        /// <summary>A lo largo de la fila, hacia la derecha de quien mira la tribuna desde el campo (unitario).</summary>
        public Vector3 Side;
        /// <summary>Cuesta arriba, a lo largo de la superficie (unitario).</summary>
        public Vector3 Tangent;
        /// <summary>Perpendicular a la superficie, hacia el campo y hacia arriba (unitario).</summary>
        public Vector3 Normal;

        /// <summary>Punto del plano.</summary>
        /// <param name="u">Metros a lo largo de la fila desde el centro.</param>
        /// <param name="d">Metros cuesta arriba desde la primera fila.</param>
        /// <param name="h">Metros sobre la superficie (hacia el campo).</param>
        /// <returns>Posición en el mundo.</returns>
        public Vector3 At(float u, float d, float h) => Origin + Side * u + Tangent * d + Normal * h;

        /// <summary>Giro que acuesta una caja sobre el plano: su eje z va cuesta arriba y su eje y sale de la superficie.</summary>
        public Quaternion Rotation => Quaternion.LookRotation(Tangent, Normal);
    }

    /// <summary>
    /// Arma, con cajas, las banderas de la hinchada: telones y banderones sobre la cuesta de la tribuna, trapos colgados del muro del fondo, cintas diagonales y carteles.
    /// Todo sale de una <see cref="BannerArt"/> (celdas de color) y se entrega a un <see cref="ShapeSink"/>. Es geometría pura, sin Unity.
    /// </summary>
    public static class StandDecor
    {
        /// <summary>Frases de los trapos (claves de texto <c>crowd.banner.N</c>): cuántas hay.</summary>
        public const int PhraseCount = 10;

        private const float SlopeThickness = 0.08f, WallThickness = 0.06f, StreamerThickness = 0.05f;
        private const int TifoWidth = 72, TifoHeight = 18, TifoStripes = 8, TifoBorder = 2, TifoTextScale = 3;
        private const int IdolMinWidth = 36, IdolHeight = 48, IdolBustScale = 2, IdolBustWidth = 16 * IdolBustScale, IdolTextY = 41, IdolTextPad = 4;
        /// <summary>Alto, en celdas, de un trapo.</summary>
        public const int TrapoHeightCells = 11;
        private const int TrapoHeight = TrapoHeightCells, TrapoCrest = 9, TrapoPad = 3, PlateHeight = 13;
        private static readonly Color Plate = new Color(0.05f, 0.08f, 0.2f), PlateText = new Color(0.95f, 0.95f, 0.9f);
        private static readonly Color Cloud = new Color(0.95f, 0.95f, 0.95f);

        /// <summary>Telón gigante con el diseño de la camiseta y el nombre del club (como el «Jugador N°12» de La 12).</summary>
        /// <param name="kit">Camiseta del club.</param>
        /// <param name="name">Nombre corto del club.</param>
        /// <returns>La imagen (72×18 celdas).</returns>
        public static BannerArt Tifo(KitColors kit, string name)
        {
            var art = new BannerArt(TifoWidth, TifoHeight, kit.Shirt);
            art.FillPattern(0, 0, TifoWidth, TifoHeight, kit, TifoStripes);
            art.Fill(0, 0, TifoWidth, TifoBorder, kit.Secondary);
            art.Fill(0, TifoHeight - TifoBorder, TifoWidth, TifoBorder, kit.Secondary);
            string text = Fit(name, TifoWidth - 4, TifoTextScale);
            int scale = TifoTextScale;
            while (scale > 1 && BannerArt.TextWidth(text, scale) > TifoWidth - 4)
            {
                scale--;
            }

            int w = BannerArt.TextWidth(text, scale);
            Color ink = Contrast(art, kit);
            art.Text(text, (TifoWidth - w) / 2, (TifoHeight - BannerArt.GlyphHeight * scale) / 2, scale, kit.Secondary.grayscale > kit.Shirt.grayscale ? kit.Secondary : Cloud, ink);
            return art;
        }

        /// <summary>Banderón vertical con el busto de un ídolo (genérico) y una leyenda debajo.</summary>
        /// <param name="kit">Camiseta del club.</param>
        /// <param name="skin">Color de la piel del busto.</param>
        /// <param name="hair">Color del pelo del busto.</param>
        /// <param name="caption">Leyenda (ya normalizada).</param>
        /// <returns>La imagen (de 48 celdas de alto y ancho según la leyenda, 36 como mínimo).</returns>
        public static BannerArt Idol(KitColors kit, Color skin, Color hair, string caption)
        {
            int w = BannerArt.TextWidth(caption, 1);
            int width = System.Math.Max(IdolMinWidth, w + IdolTextPad);
            var art = new BannerArt(width, IdolHeight, kit.Secondary);
            art.Fill(0, 0, width, 2, kit.Shirt);
            art.Fill(0, IdolHeight - 2, width, 2, kit.Shirt);
            art.Bust((width - IdolBustWidth) / 2, 0, IdolBustScale, skin, hair, kit.Shirt, kit.Secondary);
            art.Text(caption, (width - w) / 2, IdolTextY, 1, kit.Shirt, Contrast(art, kit));
            return art;
        }

        /// <summary>Trapo largo: escudo a la izquierda y una frase con contorno, en los colores del club.</summary>
        /// <param name="kit">Camiseta del club.</param>
        /// <param name="phrase">Frase (ya normalizada).</param>
        /// <returns>La imagen (de ancho según la frase, 11 celdas de alto).</returns>
        public static BannerArt Trapo(KitColors kit, string phrase)
        {
            int textWidth = BannerArt.TextWidth(phrase, 1);
            int width = TrapoCrest + textWidth + 3 * TrapoPad;
            var art = new BannerArt(width, TrapoHeight, kit.Shirt);
            art.Fill(0, 0, width, 1, kit.Secondary);
            art.Fill(0, TrapoHeight - 1, width, 1, kit.Secondary);
            art.Shield(TrapoPad, 1, TrapoCrest, TrapoHeight - 2, kit);
            Color letters = kit.Shirt.grayscale > 0.5f ? kit.Secondary : Cloud;
            art.Text(phrase, TrapoCrest + 2 * TrapoPad, (TrapoHeight - BannerArt.GlyphHeight) / 2, 1, letters, Contrast(art, kit));
            return art;
        }

        /// <summary>Cartel oscuro con el escudo y el nombre del club, para debajo de las pantallas.</summary>
        /// <param name="kit">Camiseta del club.</param>
        /// <param name="name">Nombre del club (ya normalizado).</param>
        /// <returns>La imagen.</returns>
        public static BannerArt NamePlate(KitColors kit, string name)
        {
            int textWidth = BannerArt.TextWidth(name, 1);
            int width = TrapoCrest + textWidth + 4 * TrapoPad;
            var art = new BannerArt(width, PlateHeight, Plate);
            art.Shield(TrapoPad, 2, TrapoCrest, PlateHeight - 4, kit);
            art.Text(name, TrapoCrest + 2 * TrapoPad, (PlateHeight - BannerArt.GlyphHeight) / 2, 1, PlateText, Plate);
            return art;
        }

        /// <summary>Apoya una imagen sobre la cuesta de la tribuna, a una altura sobre los escalones (las cajas quedan inclinadas como la cuesta).</summary>
        /// <param name="sink">Recibe las cajas.</param>
        /// <param name="plane">Plano de la tribuna.</param>
        /// <param name="art">Imagen.</param>
        /// <param name="cell">Lado de una celda (m).</param>
        /// <param name="centerU">Posición del centro a lo largo de la fila (m).</param>
        /// <param name="topD">Distancia cuesta arriba del borde de arriba (m).</param>
        /// <param name="lift">Altura sobre la superficie (m).</param>
        public static void OnSlope(ShapeSink sink, StandPlane plane, BannerArt art, float cell, float centerU, float topD, float lift)
        {
            Quaternion rotation = plane.Rotation;
            foreach (ArtRect r in art.Rects())
            {
                float u = centerU + (r.X + r.Width * 0.5f - art.Width * 0.5f) * cell;
                float d = topD - (r.Y + r.Height * 0.5f) * cell;
                sink(FanPart.Box, plane.At(u, d, lift), new Vector3(r.Width * cell, SlopeThickness, r.Height * cell), rotation, r.Color);
            }
        }

        /// <summary>Cuelga una imagen del muro del fondo, de pie y mirando al campo.</summary>
        /// <param name="sink">Recibe las cajas.</param>
        /// <param name="art">Imagen.</param>
        /// <param name="cell">Lado de una celda (m).</param>
        /// <param name="center">Centro de la imagen.</param>
        /// <param name="alongX">La imagen se extiende a lo largo de x (si no, de z).</param>
        /// <param name="direction">+1 o −1: sentido en que crece la columna de la imagen, para que el texto se lea de izquierda a derecha desde el campo.</param>
        public static void OnWall(ShapeSink sink, BannerArt art, float cell, Vector3 center, bool alongX, float direction)
        {
            foreach (ArtRect r in art.Rects())
            {
                float u = (r.X + r.Width * 0.5f - art.Width * 0.5f) * cell * direction;
                float y = (art.Height * 0.5f - (r.Y + r.Height * 0.5f)) * cell;
                Vector3 position = center + (alongX ? new Vector3(u, y, 0f) : new Vector3(0f, y, u));
                Vector3 size = alongX ? new Vector3(r.Width * cell, r.Height * cell, WallThickness) : new Vector3(WallThickness, r.Height * cell, r.Width * cell);
                sink(FanPart.Box, position, size, Quaternion.identity, r.Color);
            }
        }

        /// <summary>Cinta larga y angosta que baja en diagonal por la cuesta (como las serpentinas de la hinchada).</summary>
        /// <param name="sink">Recibe la caja.</param>
        /// <param name="plane">Plano de la tribuna.</param>
        /// <param name="u0">Posición de arriba a lo largo de la fila (m).</param>
        /// <param name="d0">Distancia cuesta arriba del extremo de arriba (m).</param>
        /// <param name="u1">Posición de abajo a lo largo de la fila (m).</param>
        /// <param name="d1">Distancia cuesta arriba del extremo de abajo (m).</param>
        /// <param name="lift">Altura sobre la superficie (m).</param>
        /// <param name="width">Ancho de la cinta (m).</param>
        /// <param name="color">Color.</param>
        public static void Streamer(ShapeSink sink, StandPlane plane, float u0, float d0, float u1, float d1, float lift, float width, Color color)
        {
            Vector3 a = plane.At(u0, d0, lift), b = plane.At(u1, d1, lift), along = b - a;
            float length = along.magnitude;
            sink(FanPart.Box, (a + b) * 0.5f, new Vector3(width, StreamerThickness, length), Quaternion.LookRotation(along / length, plane.Normal), color);
        }

        // Recorta el nombre a lo que entra a escala 1 (con puntos suspensivos no hay: se corta en la última palabra entera).
        private static string Fit(string name, int cells, int scale)
        {
            string text = BannerArt.Normalize(name).Trim();
            while (text.Length > 1 && BannerArt.TextWidth(text, 1) > cells)
            {
                int cut = text.LastIndexOf(' ');
                text = cut > 0 ? text.Substring(0, cut) : text.Substring(0, text.Length - 1);
            }

            return text;
        }

        // Color de contorno para las letras: oscuro si el fondo es claro y claro si es oscuro.
        private static Color Contrast(BannerArt art, KitColors kit) => kit.Shirt.grayscale > 0.55f ? BannerArt.Ink : new Color(0.04f, 0.04f, 0.06f);
    }
}
