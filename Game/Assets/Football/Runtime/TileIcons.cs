using UnityEngine;

namespace Football.Game
{
    /// <summary>Iconos de las baldosas del menú (dibujados con rectángulos y círculos, sin imágenes ni tipografías especiales).</summary>
    public enum TileIconKind
    {
        /// <summary>Sin icono.</summary>
        None,
        /// <summary>Pelota.</summary>
        Ball,
        /// <summary>Cancha.</summary>
        Pitch,
        /// <summary>Copa.</summary>
        Trophy,
        /// <summary>Engranaje.</summary>
        Gear,
        /// <summary>Llave de eliminatorias.</summary>
        Bracket,
        /// <summary>Cuadro con paisaje.</summary>
        Frame,
        /// <summary>Velocímetro.</summary>
        Gauge,
        /// <summary>Camiseta.</summary>
        Shirt,
        /// <summary>Documento.</summary>
        Document,
        /// <summary>Persona.</summary>
        Person,
        /// <summary>Arco con pelota.</summary>
        Goal,
        /// <summary>Lupa.</summary>
        Magnifier,
        /// <summary>Dos flechas (idas y vueltas).</summary>
        Arrows,
        /// <summary>Portafolio.</summary>
        Briefcase,
        /// <summary>Moneda.</summary>
        Coin,
        /// <summary>Estadio.</summary>
        Stadium,
        /// <summary>Calendario.</summary>
        Calendar,
        /// <summary>Reloj.</summary>
        Clock,
        /// <summary>Tabla de posiciones.</summary>
        Table,
        /// <summary>Casa (el equipo local).</summary>
        Home,
        /// <summary>Bandera (el equipo visitante).</summary>
        Away,
        /// <summary>Silbato (el árbitro).</summary>
        Whistle,
        /// <summary>Túnel de los vestuarios.</summary>
        Tunnel,
        /// <summary>Toque en la pantalla (saltar).</summary>
        Tap,
        /// <summary>Campana (avisos).</summary>
        Bell,
        /// <summary>Guante de arquero.</summary>
        Glove
    }

    /// <summary>Una pieza de un icono: rectángulo o círculo (elipse) en un cuadro de 100 × 100 centrado en cero, con el eje y hacia arriba.</summary>
    public struct IconShape
    {
        /// <summary>Es un círculo (o elipse); si no, un rectángulo.</summary>
        public bool Circle;
        /// <summary>Centro x.</summary>
        public float X;
        /// <summary>Centro y.</summary>
        public float Y;
        /// <summary>Ancho.</summary>
        public float W;
        /// <summary>Alto.</summary>
        public float H;
        /// <summary>Giro (grados, antihorario).</summary>
        public float Rotation;
        /// <summary>Se pinta con el color del fondo de la baldosa (recorta lo que hay debajo) en vez del de la tinta.</summary>
        public bool Cut;
    }

    /// <summary>Piezas de cada icono de <see cref="TileIconKind"/>.</summary>
    public static class TileIcons
    {
        /// <summary>Máximo de piezas de un icono.</summary>
        public const int MaxShapes = 12;

        private static IconShape R(float x, float y, float w, float h, float rot = 0f, bool cut = false) => new IconShape { X = x, Y = y, W = w, H = h, Rotation = rot, Cut = cut };

        private static IconShape C(float x, float y, float w, float h, bool cut = false) => new IconShape { Circle = true, X = x, Y = y, W = w, H = h, Cut = cut };

        /// <summary>Piezas del icono (vacío para <see cref="TileIconKind.None"/>).</summary>
        /// <param name="kind">Icono.</param>
        public static IconShape[] Shapes(TileIconKind kind)
        {
            switch (kind)
            {
                case TileIconKind.Ball:
                    return new[]
                    {
                        C(0, 0, 84, 84), C(0, 0, 72, 72, true), C(0, 0, 26, 26),
                        R(0, 30, 5, 20), R(28.5f, 9.3f, 5, 20, -72f), R(17.6f, -24.3f, 5, 20, -144f), R(-17.6f, -24.3f, 5, 20, 144f), R(-28.5f, 9.3f, 5, 20, 72f)
                    };
                case TileIconKind.Pitch:
                    return new[] { R(0, 0, 92, 64), R(0, 0, 86, 58, 0f, true), R(0, 0, 4, 58), C(0, 0, 26, 26), C(0, 0, 20, 20, true) };
                case TileIconKind.Trophy:
                    return new[] { C(-24, 12, 24, 24), C(-24, 12, 14, 14, true), C(24, 12, 24, 24), C(24, 12, 14, 14, true), R(0, 10, 40, 44), R(0, -22, 10, 16), R(0, -34, 46, 8) };
                case TileIconKind.Gear:
                    return new[] { R(0, 0, 100, 16), R(0, 0, 100, 16, 45f), R(0, 0, 100, 16, 90f), R(0, 0, 100, 16, 135f), C(0, 0, 66, 66), C(0, 0, 28, 28, true) };
                case TileIconKind.Bracket:
                    return new[] { R(-28, 22, 24, 6), R(-28, -22, 24, 6), R(-14, 0, 6, 50), R(6, 0, 28, 6), R(34, 0, 18, 18) };
                case TileIconKind.Frame:
                    return new[] { R(0, 0, 92, 70), R(0, 0, 80, 58, 0f, true), C(-20, 12, 14, 14), R(-4, -12, 22, 22, 45f), R(18, -16, 16, 16, 45f) };
                case TileIconKind.Gauge:
                    return new[] { C(0, 0, 90, 90), C(0, 0, 76, 76, true), R(9, 10, 6, 42, -50f), C(0, 0, 14, 14), R(0, -32, 36, 6) };
                case TileIconKind.Shirt:
                    return new[] { R(0, -6, 50, 66), R(-32, 20, 30, 22, 30f), R(32, 20, 30, 22, -30f), C(0, 30, 22, 22, true) };
                case TileIconKind.Document:
                    return new[] { R(0, 0, 62, 84), R(0, 22, 40, 5, 0f, true), R(0, 6, 40, 5, 0f, true), R(0, -10, 40, 5, 0f, true), R(-10, -26, 20, 5, 0f, true) };
                case TileIconKind.Person:
                    return new[] { C(0, 24, 32, 32), R(0, -16, 58, 40), C(0, -4, 58, 44) };
                case TileIconKind.Goal:
                    return new[] { R(0, 4, 84, 56), R(0, 4, 76, 50, 0f, true), R(-18, 4, 3, 50), R(0, 4, 3, 50), R(18, 4, 3, 50), R(0, 14, 76, 3), C(26, -34, 16, 16) };
                case TileIconKind.Magnifier:
                    return new[] { C(-8, 8, 58, 58), C(-8, 8, 42, 42, true), R(26, -26, 10, 40, 45f) };
                case TileIconKind.Arrows:
                    return new[] { R(0, 16, 60, 8), R(32, 16, 18, 18, 45f), R(0, -16, 60, 8), R(-32, -16, 18, 18, 45f) };
                case TileIconKind.Briefcase:
                    return new[] { R(0, -6, 84, 54), R(0, 28, 30, 14), R(0, 28, 18, 6, 0f, true), R(0, -6, 84, 5, 0f, true) };
                case TileIconKind.Coin:
                    return new[] { C(0, 0, 84, 84), C(0, 0, 68, 68, true), C(0, 0, 44, 44), C(0, 0, 32, 32, true) };
                case TileIconKind.Stadium:
                    return new[] { C(0, 0, 92, 64), C(0, 0, 66, 38, true), R(0, 0, 40, 18) };
                case TileIconKind.Calendar:
                    return new[]
                    {
                        R(0, -4, 84, 72), R(0, -12, 76, 52, 0f, true), R(0, 30, 84, 16),
                        R(-24, -2, 12, 12), R(0, -2, 12, 12), R(24, -2, 12, 12), R(-24, -24, 12, 12), R(0, -24, 12, 12)
                    };
                case TileIconKind.Clock:
                    return new[] { C(0, 0, 90, 90), C(0, 0, 76, 76, true), R(0, 12, 6, 28), R(12, 0, 28, 6) };
                case TileIconKind.Table:
                    return new[] { R(0, 32, 84, 12), R(0, 12, 84, 12), R(0, -8, 84, 12), R(0, -28, 84, 12), R(-12, 32, 4, 12, 0f, true), R(-12, 12, 4, 12, 0f, true), R(-12, -8, 4, 12, 0f, true), R(-12, -28, 4, 12, 0f, true) };
                case TileIconKind.Home:
                    return new[] { R(0, -12, 58, 42), R(0, 22, 46, 46, 45f), R(0, -18, 16, 26, 0f, true) };
                case TileIconKind.Away:
                    return new[] { R(-18, 0, 7, 92), R(10, 20, 44, 32), R(10, 20, 44, 7, 0f, true), R(10, 6, 44, 7, 0f, true) };
                case TileIconKind.Whistle:
                    return new[] { C(-8, -8, 56, 56), C(-8, -8, 24, 24, true), R(26, 6, 42, 24), R(22, 6, 24, 8, 0f, true), C(-32, 26, 16, 16), C(-32, 26, 7, 7, true) };
                case TileIconKind.Tunnel:
                    return new[] { C(0, 8, 84, 84), R(0, -22, 84, 44), C(0, 6, 56, 56, true), R(0, -22, 56, 44, 0f, true), R(0, -44, 100, 6) };
                case TileIconKind.Tap:
                    return new[] { C(0, 0, 22, 22), C(0, 0, 62, 62), C(0, 0, 52, 52, true), C(0, 0, 22, 22), C(0, 0, 96, 96), C(0, 0, 86, 86, true), C(0, 0, 22, 22) };
                case TileIconKind.Bell:
                    return new[] { C(0, 12, 60, 60), R(0, -10, 60, 40), R(0, -30, 78, 10), C(0, -38, 18, 18), C(0, 44, 12, 12) };
                case TileIconKind.Glove:
                    return new[]
                    {
                        R(0, -10, 50, 44), R(-19, 22, 11, 34), R(-6, 27, 11, 42), R(6, 27, 11, 42), R(19, 22, 11, 34), R(33, 2, 12, 34, -38f), R(0, -8, 32, 6, 0f, true), R(0, -40, 54, 11)
                    };
                default:
                    return new IconShape[0];
            }
        }
    }
}
