using System;

namespace Football.Core.Data
{
    /// <summary>Qué tribunas llevan techo.</summary>
    public enum StadiumRoof
    {
        /// <summary>Ninguna.</summary>
        None,
        /// <summary>Solo la de enfrente de la cámara.</summary>
        Main,
        /// <summary>Solo las de detrás de los arcos.</summary>
        Ends,
        /// <summary>Todas.</summary>
        All
    }

    /// <summary>Qué sostiene el techo o qué se levanta detrás de la tribuna: es lo que más se reconoce de lejos.</summary>
    public enum StadiumFrame
    {
        /// <summary>Nada especial.</summary>
        Flat,
        /// <summary>Mástiles con tensores.</summary>
        Masts,
        /// <summary>Un gran arco sobre la tribuna de enfrente.</summary>
        Arch,
        /// <summary>Torres macizas en las puntas, con vigas a la vista.</summary>
        Pillars,
        /// <summary>Una sola torre alta detrás de la tribuna de enfrente.</summary>
        Tower,
        /// <summary>Una torre blanca, fina y muy alta.</summary>
        Needle
    }

    /// <summary>Cómo se ilumina.</summary>
    public enum StadiumLights
    {
        /// <summary>Cuatro torres altas en las esquinas.</summary>
        Towers,
        /// <summary>Postes más bajos detrás de las tribunas.</summary>
        Masts,
        /// <summary>Solo las luces del borde del techo.</summary>
        Roof
    }

    /// <summary>Qué se ve detrás del estadio.</summary>
    public enum StadiumPlace
    {
        /// <summary>Casas bajas, tanques de agua y algún edificio.</summary>
        Barrio,
        /// <summary>Edificios altos.</summary>
        City,
        /// <summary>Un parque.</summary>
        Park,
        /// <summary>Cordillera con nieve.</summary>
        Mountains,
        /// <summary>Sierras verdes.</summary>
        Hills,
        /// <summary>El mar.</summary>
        Sea,
        /// <summary>Puerto, con grúas y galpones.</summary>
        Port,
        /// <summary>Un río ancho.</summary>
        River,
        /// <summary>Campo, con silos.</summary>
        Fields,
        /// <summary>Hileras de casas de ladrillo.</summary>
        Terraces,
        /// <summary>Ciudad antigua, con techos de teja y campanarios.</summary>
        Old
    }

    /// <summary>
    /// Personalidad del estadio de un club: forma, techo, luces, colores y entorno. Es una versión simplificada y propia de cada estadio, sin marcas ni dibujos oficiales.
    /// El tamaño sale de la capacidad.
    /// </summary>
    [Serializable]
    public sealed class StadiumStyle
    {
        /// <summary>Nombre del club, igual que en el archivo de equipos.</summary>
        public string Club = string.Empty;
        /// <summary>Capacidad aproximada, solo si el archivo de equipos no la tiene.</summary>
        public int Capacity;
        /// <summary>Altura de la tribuna de enfrente de la cámara respecto de la que toca por capacidad (1 = esa).</summary>
        public float Far = 1f;
        /// <summary>Lo mismo, la del lado de la cámara.</summary>
        public float Near = 1f;
        /// <summary>Lo mismo, la popular (cabecera izquierda).</summary>
        public float Left = 1f;
        /// <summary>Lo mismo, la cabecera derecha.</summary>
        public float Right = 1f;
        /// <summary>Cuánto sube cada escalón (m): más alto = tribuna más empinada.</summary>
        public float Rise = 0.55f;
        /// <summary>Esquinas abiertas: cuatro tribunas separadas en lugar de una sola vuelta.</summary>
        public bool Open;
        /// <summary>Solo las dos esquinas de enfrente abiertas: esa tribuna está suelta y las otras tres se unen.</summary>
        public bool OpenFar;
        /// <summary>Bandejas: 0 = las que tocan por capacidad, 1 = una sola aunque sea grande, 3 = tres.</summary>
        public int Trays;
        /// <summary>Pisos de la torre de palcos que reemplaza a casi toda la tribuna de enfrente (0 = no hay).</summary>
        public int Tower;
        /// <summary>Radio de las esquinas (m): cuanto más grande, más ovalado (0 = casi rectas). Necesita <see cref="Gap"/>.</summary>
        public float Round;
        /// <summary>Distancia extra entre los carteles y la primera fila (m).</summary>
        public float Gap;
        /// <summary>Torres macizas en las cuatro esquinas abiertas.</summary>
        public bool CornerTowers;
        /// <summary>Colores de las butacas («#RRGGBB», «Shirt» o «Second»); vacío = los del club, alternados.</summary>
        public string[] Seats = Array.Empty<string>();
        /// <summary><see cref="Seats"/> va de a uno por sector, en franjas verticales, y no de a uno por bandeja.</summary>
        public bool Stripes;
        /// <summary>Techo (<see cref="StadiumRoof"/>).</summary>
        public string Roof = "None";
        /// <summary>Estructura (<see cref="StadiumFrame"/>).</summary>
        public string Frame = "Flat";
        /// <summary>Luces (<see cref="StadiumLights"/>).</summary>
        public string Lights = "Towers";
        /// <summary>Filas de palcos vidriados en la tribuna de enfrente (0 a 2).</summary>
        public int Boxes;
        /// <summary>Alambrado alto detrás de los arcos.</summary>
        public bool Fence = true;
        /// <summary>Color de los muros: «#RRGGBB», «Shirt» o «Second» (los del club).</summary>
        public string Wall = "Shirt";
        /// <summary>Color del techo: «#RRGGBB», «Shirt» o «Second».</summary>
        public string Cover = "#D1D4DB";
        /// <summary>Color del piso alrededor del césped: «#RRGGBB», «Shirt» o «Second».</summary>
        public string Track = "#124DC7";
        /// <summary>Todas las tribunas con butacas; si no, en las cabeceras se mira de pie (D-357).</summary>
        public bool Seated;
        /// <summary>El local sale por un túnel propio, una escalera que sube al lado de la platea, y no por la manga (D-356).</summary>
        public bool Pit;
        /// <summary>Entorno (<see cref="StadiumPlace"/>).</summary>
        public string Place = "Barrio";

        /// <summary><see cref="Roof"/> ya interpretado.</summary>
        public StadiumRoof RoofKind => Parse(Roof, StadiumRoof.None);
        /// <summary><see cref="Frame"/> ya interpretado.</summary>
        public StadiumFrame FrameKind => Parse(Frame, StadiumFrame.Flat);
        /// <summary><see cref="Lights"/> ya interpretado.</summary>
        public StadiumLights LightKind => Parse(Lights, StadiumLights.Towers);
        /// <summary><see cref="Place"/> ya interpretado.</summary>
        public StadiumPlace PlaceKind => Parse(Place, StadiumPlace.Barrio);

        private static T Parse<T>(string text, T fallback) where T : struct => Enum.TryParse(text, true, out T value) && Enum.IsDefined(typeof(T), value) ? value : fallback;
    }

    /// <summary>Las cuatro tribunas, en el orden en que se guardan.</summary>
    public enum StandSide
    {
        /// <summary>Lateral de enfrente de la cámara.</summary>
        Far,
        /// <summary>Lateral del lado de la cámara.</summary>
        Near,
        /// <summary>Cabecera izquierda.</summary>
        Left,
        /// <summary>Cabecera derecha.</summary>
        Right
    }

    /// <summary>Lo que se construyó en un estadio durante la carrera: bandejas nuevas en cada tribuna, o pisos de palcos donde hay un edificio de palcos (D-347).</summary>
    public sealed class StandBuild
    {
        /// <summary>Cantidad de tribunas.</summary>
        public const int Sides = 4;
        /// <summary>Bandejas agregadas en cada tribuna, por <see cref="StandSide"/>.</summary>
        public readonly int[] Trays = new int[Sides];
        /// <summary>Lugares que sumaron entre todas.</summary>
        public int Seats;

        /// <summary>Bandejas agregadas en total.</summary>
        public int Total => Trays[0] + Trays[1] + Trays[2] + Trays[3];

        /// <summary>Suma una obra terminada.</summary>
        /// <param name="trays">Bandejas nuevas de cada tribuna.</param>
        /// <param name="seats">Lugares nuevos.</param>
        public void Add(int[] trays, int seats)
        {
            for (int i = 0; i < Sides; i++)
            {
                Trays[i] += trays[i];
            }

            Seats += seats;
        }
    }

    /// <summary>Cuántos escalones tiene cada tribuna.</summary>
    public readonly struct StandRows
    {
        /// <summary>Enfrente de la cámara, del lado de la cámara, cabecera izquierda y cabecera derecha.</summary>
        public readonly int Far, Near, Left, Right;
        /// <summary>Las esquinas quedan abiertas.</summary>
        public readonly bool Open;
        /// <summary>Primer escalón de la bandeja alta; 0 = una sola bandeja.</summary>
        public readonly int Upper;
        /// <summary>Primer escalón de la tercera bandeja; 0 = no hay.</summary>
        public readonly int Top;
        /// <summary>Primer escalón de la cuarta bandeja, que solo existe si se construye en la carrera; 0 = no hay.</summary>
        public readonly int Crown;
        /// <summary>Las dos esquinas de enfrente están abiertas.</summary>
        public readonly bool OpenFar;

        /// <summary>Crea la medida.</summary>
        /// <param name="far">Enfrente de la cámara.</param>
        /// <param name="near">Del lado de la cámara.</param>
        /// <param name="left">Cabecera izquierda.</param>
        /// <param name="right">Cabecera derecha.</param>
        /// <param name="open">Esquinas abiertas.</param>
        /// <param name="upper">Primer escalón de la bandeja alta (0 = no tiene).</param>
        /// <param name="top">Primer escalón de la tercera bandeja (0 = no tiene).</param>
        /// <param name="openFar">Las esquinas de enfrente abiertas.</param>
        /// <param name="crown">Primer escalón de la cuarta bandeja (0 = no tiene).</param>
        public StandRows(int far, int near, int left, int right, bool open, int upper = 0, int top = 0, bool openFar = false, int crown = 0)
        {
            Far = far;
            Near = near;
            Left = left;
            Right = right;
            Open = open;
            Upper = upper;
            Top = top;
            OpenFar = openFar;
            Crown = crown;
        }

        /// <summary>Una tribuna de tantos escalones llega a la bandeja alta.</summary>
        /// <param name="rows">Escalones de la tribuna.</param>
        public bool HasUpper(int rows) => Upper > 0 && rows > Upper;

        /// <summary>Bandeja de un escalón: 0 la de abajo, 1 la alta, 2 la tercera, 3 la cuarta.</summary>
        /// <param name="row">Escalón, desde 0.</param>
        public int Tray(int row) => Crown > 0 && row >= Crown ? 3 : Top > 0 && row >= Top ? 2 : Upper > 0 && row >= Upper ? 1 : 0;

        /// <summary>Escalones de una tribuna.</summary>
        /// <param name="side">Cuál.</param>
        public int Of(StandSide side) => side == StandSide.Far ? Far : side == StandSide.Near ? Near : side == StandSide.Left ? Left : Right;

        /// <summary>Bandejas de una tribuna (1 a 4).</summary>
        /// <param name="side">Cuál.</param>
        public int TraysOf(StandSide side) => 1 + Tray(Of(side) - 1);

        /// <summary>La tribuna más alta.</summary>
        public int Tallest => Math.Max(Math.Max(Far, Near), Math.Max(Left, Right));

        /// <summary>Escalones de una esquina: los de la más baja de las dos tribunas que une (0 = abierta).</summary>
        /// <param name="left">Del lado de la cabecera izquierda.</param>
        /// <param name="near">Del lado de la cámara.</param>
        /// <returns>Escalones.</returns>
        public int Corner(bool left, bool near) => Open || OpenFar && !near ? 0 : Math.Min(left ? Left : Right, near ? Near : Far);
    }

    /// <summary>Los estadios de todos los clubes (<c>Data/teams/stadiums.json</c>) y la regla que convierte su capacidad en tamaño.</summary>
    [Serializable]
    public sealed class StadiumStyles
    {
        /// <summary>Hasta esta capacidad es un estadio chico: una sola bandeja pareja alrededor de la cancha.</summary>
        public int SmallCapacity = 20000;
        /// <summary>Desde esta capacidad tiene todos los escalones.</summary>
        public int FullCapacity = 80000;
        /// <summary>Escalones de un estadio chico.</summary>
        public int SmallRows = 5;
        /// <summary>Escalones del más grande.</summary>
        public int MaxRows = 20;
        /// <summary>Desde esta capacidad hay una segunda bandeja, separada de la de abajo por un frente alto (D-345).</summary>
        public int UpperCapacity = 40000;
        /// <summary>Escalones que suma la bandeja alta a un estadio con la capacidad justa y a uno con <see cref="FullCapacity"/>.</summary>
        public int UpperRowsFrom = 5, UpperRowsTo = 8;
        /// <summary>Parte de los escalones que queda en la bandeja de abajo.</summary>
        public float LowerShare = 0.58f;
        /// <summary>Con menos escalones que estos arriba, esa tribuna se queda con una sola bandeja.</summary>
        public int UpperLeastRows = 4;
        /// <summary>Dónde empiezan la segunda y la tercera bandeja en un estadio de tres.</summary>
        public float SecondShare = 0.38f, ThirdShare = 0.71f;
        /// <summary>Escalones de la platea al pie de una torre de palcos.</summary>
        public int TowerRows = 6;
        /// <summary>Bandejas que puede tener una tribuna como mucho.</summary>
        public int MostTrays = 4;
        /// <summary>Pisos de palcos que se le pueden agregar a un estadio que en lugar de una tribuna tiene un edificio de palcos.</summary>
        public int MostBoxFloors = 2;
        /// <summary>Escalones de cada bandeja que se construye en la carrera.</summary>
        public int BuiltRows = 5;
        /// <summary>Radio de las esquinas (m) de los estadios cerrados que no tienen uno propio (D-348).</summary>
        public float SoftRound = 6f;
        /// <summary>Lo que se alejan esas tribunas de los carteles (m), para que la curva no los pise.</summary>
        public float SoftGap = 1.8f;
        /// <summary>Alto del frente entre las dos bandejas (m), además de lo que sube un escalón.</summary>
        public float UpperRise = 3.2f;
        /// <summary>Un estilo por club.</summary>
        public StadiumStyle[] Clubs = Array.Empty<StadiumStyle>();

        /// <summary>Estilo de un club.</summary>
        /// <param name="club">Nombre del club (o de la sede, en un torneo de verano).</param>
        /// <returns>El suyo; si no está en el archivo, uno propio que sale de su nombre, siempre el mismo.</returns>
        public StadiumStyle Of(string club)
        {
            foreach (StadiumStyle style in Clubs ?? Array.Empty<StadiumStyle>())
            {
                if (style.Club == club)
                {
                    return style;
                }
            }

            return Invent(club ?? string.Empty);
        }

        /// <summary>Escalones de cada tribuna.</summary>
        /// <param name="style">Estilo.</param>
        /// <param name="capacity">Capacidad del estadio; 0 = la del estilo o, si tampoco la tiene, la de uno chico.</param>
        /// <returns>La medida de cada tribuna.</returns>
        public StandRows Rows(StadiumStyle style, int capacity)
        {
            capacity = capacity > 0 ? capacity : style.Capacity;
            if (IsSmall(capacity))
            {
                return new StandRows(SmallRows, SmallRows, SmallRows, SmallRows, false);
            }

            float share = Math.Min(1f, (capacity - SmallCapacity) / (float)Math.Max(1, FullCapacity - SmallCapacity));
            float rows = SmallRows + 1 + (MaxRows - SmallRows - 1) * share;
            int most = MaxRows, upper = 0, third = 0;
            if (HasUpper(capacity))
            {
                float grown = Math.Min(1f, (capacity - UpperCapacity) / (float)Math.Max(1, FullCapacity - UpperCapacity));
                rows += UpperRowsFrom + (UpperRowsTo - UpperRowsFrom) * grown;
                most += UpperRowsTo;
                // El mismo corte en todo el estadio: así las bandejas empalman en las esquinas.
                upper = style.Trays == 1 ? 0 : (int)Math.Round(rows * (style.Trays == 3 ? SecondShare : LowerShare));
                third = style.Trays == 3 ? (int)Math.Round(rows * ThirdShare) : 0;
            }

            int Side(float height)
            {
                int side = Math.Max(SmallRows, Math.Min(most, (int)Math.Round(rows * height)));
                int Cut(int at) => at > 0 && side > at && side < at + UpperLeastRows ? at : side;
                side = Cut(third);
                return Cut(upper);
            }

            return new StandRows(style.Tower > 0 ? TowerRows : Side(style.Far), Side(style.Near), Side(style.Left), Side(style.Right), style.Open, upper, third, style.OpenFar);
        }

        /// <summary>Escalones de cada tribuna de un estadio al que se le agregaron bandejas.</summary>
        /// <param name="style">Estilo.</param>
        /// <param name="capacity">Capacidad de hoy, con lo construido.</param>
        /// <param name="built">Lo construido en la carrera (null = nada).</param>
        /// <returns>La medida: lo que ya estaba queda igual y cada bandeja nueva va encima, a la misma altura en todas las tribunas.</returns>
        public StandRows Rows(StadiumStyle style, int capacity, StandBuild built)
        {
            if (built == null || built.Total == 0)
            {
                return Rows(style, capacity);
            }

            StandRows was = Rows(style, Math.Max(1, (capacity > 0 ? capacity : style.Capacity) - built.Seats));
            int upper = was.Upper > 0 ? was.Upper : was.Tallest, top = was.Top > 0 ? was.Top : Math.Max(was.Tallest, upper + BuiltRows), crown = Math.Max(was.Tallest, top + BuiltRows);
            var rows = new int[StandBuild.Sides];
            int highest = was.Top > 0 ? 3 : 2;
            for (int i = 0; i < rows.Length; i++)
            {
                rows[i] = was.Of((StandSide)i);
                if (built.Trays[i] <= 0 || IsBoxes(style, (StandSide)i))
                {
                    continue;
                }

                int trays = Math.Min(MostTrays, was.TraysOf((StandSide)i) + built.Trays[i]);
                rows[i] = Math.Max(rows[i], trays >= 4 ? crown + BuiltRows : trays == 3 ? Math.Min(crown, top + BuiltRows) : Math.Min(top, upper + BuiltRows));
                highest = Math.Max(highest, trays);
            }

            return new StandRows(rows[0], rows[1], rows[2], rows[3], was.Open, upper, highest >= 3 ? top : 0, was.OpenFar, highest >= 4 ? crown : 0);
        }

        /// <summary>Ahí no hay tribuna sino platea y un edificio de palcos: lo que se construye son pisos de palcos.</summary>
        /// <param name="style">Estilo.</param>
        /// <param name="side">Tribuna.</param>
        public static bool IsBoxes(StadiumStyle style, StandSide side) => side == StandSide.Far && style.Tower > 0;

        /// <summary>El estadio tiene bandeja alta.</summary>
        /// <param name="capacity">Capacidad.</param>
        public bool HasUpper(int capacity) => capacity >= UpperCapacity;

        /// <summary>El estadio es chico.</summary>
        /// <param name="capacity">Capacidad.</param>
        public bool IsSmall(int capacity) => capacity <= SmallCapacity;

        private static StadiumStyle Invent(string name)
        {
            uint hash = 2166136261u;
            foreach (char c in name)
            {
                hash = (hash ^ c) * 16777619u;
            }

            int Pick(int count)
            {
                hash = (hash ^ (hash >> 15)) * 2246822519u;
                return (int)((hash >> 8) % (uint)count);
            }

            float Height() => 0.7f + 0.1f * Pick(4);
            return new StadiumStyle
            {
                Club = name, Far = 1f, Near = Height(), Left = Height(), Right = Height(), Rise = 0.5f + 0.05f * Pick(5), Open = Pick(3) == 0,
                Roof = ((StadiumRoof)Pick(2)).ToString(), Boxes = Pick(2), Wall = Pick(2) == 0 ? "Shirt" : "Second",
                Place = ((StadiumPlace)Pick((int)StadiumPlace.Fields + 1)).ToString()
            };
        }
    }
}
