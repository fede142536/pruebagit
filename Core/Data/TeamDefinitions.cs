using System;
using Football.Core.Domain;

namespace Football.Core.Data
{
    // Formato de los archivos de equipos (Data/teams/*.json). Son clases con campos públicos para que se puedan leer con
    // JsonUtility en Unity y con System.Text.Json fuera. El usuario puede editarlos a mano para añadir o cambiar jugadores.

    /// <summary>Equipación: colores en formato <c>#RRGGBB</c> y diseño de la camiseta.</summary>
    [Serializable]
    public sealed class KitDefinition
    {
        /// <summary>Color principal de la camiseta.</summary>
        public string Shirt = "#FFFFFF";
        /// <summary>Color secundario (franja, banda o rayas).</summary>
        public string Secondary = "#000000";
        /// <summary>Tercer color opcional (el centro de la franja del diseño <c>BandCenter</c>); vacío si el diseño no lo usa.</summary>
        public string Tertiary = "";
        /// <summary>Diseño: <c>Solid</c> (liso), <c>Stripes</c> (rayas verticales), <c>Band</c> (franja horizontal), <c>BandCenter</c> (franja con centro de otro color), <c>Sash</c> (banda diagonal), <c>Chevron</c>, <c>Halves</c> o <c>Sleeves</c>.</summary>
        public string Pattern = "Solid";
        /// <summary>Color del pantalón.</summary>
        public string Shorts = "#FFFFFF";
        /// <summary>Color de las medias.</summary>
        public string Socks = "#FFFFFF";
    }

    /// <summary>Jugador de una plantilla.</summary>
    [Serializable]
    public sealed class PlayerDefinition
    {
        /// <summary>Nombre completo.</summary>
        public string Name;
        /// <summary>Nombre corto que se muestra sobre el jugador (si falta, se usa el apellido).</summary>
        public string ShortName;
        /// <summary>Dorsal.</summary>
        public int Number;
        /// <summary>
        /// Posición natural: POR, DFC, LI, LD, MCD, MC, MCO, MI, MD, EI, ED o DC
        /// (portero, central, laterales, mediocentros, volantes, extremos, delantero centro).
        /// </summary>
        public string Position = "MC";
        /// <summary>Media de 1 a 100.</summary>
        public int Rating = 65;
        /// <summary>Nacionalidad (código de tres letras: ARG, URU, PAR, COL, CHI…); vacío = argentino.</summary>
        public string Nationality = string.Empty;
        /// <summary>Edad real (años cumplidos) si el archivo la trae; 0 = se estima de forma fija a partir del nombre (D-21).</summary>
        public int Age;
        /// <summary>Potencial (techo de la media, misma escala que <see cref="Rating"/>); 0 = se calcula a partir de la edad.</summary>
        public int Potential;
        /// <summary>
        /// Atributos fijos del jugador: 24 enteros (1 a 100) separados por espacios, en el orden de <c>AttributeSet.All</c> (valor numérico del identificador, de menor a mayor).
        /// Vacío = se generan a partir de la media y la posición. Si están, la media del archivo coincide con la que se calcula de ellos (<c>RosterFactory.DisplayRating</c>).
        /// </summary>
        public string Attrs = string.Empty;
    }

    /// <summary>Equipo con sus equipaciones, estilo y plantilla.</summary>
    [Serializable]
    public sealed class TeamDefinition
    {
        /// <summary>Nombre completo.</summary>
        public string Name;
        /// <summary>Nombre corto para el marcador (3 o 4 letras).</summary>
        public string ShortName;
        /// <summary>Cómo se le dice al club cuando el nombre completo no entra (hasta <see cref="CardLength"/> letras: «Gimnasia LP»); vacío si no hace falta.</summary>
        public string CommonName = string.Empty;
        /// <summary>Estilo de juego: nombre de uno de <c>MatchConfig.Styles</c> (Balanced, Possession, Counter Attack, High Press, Defensive).</summary>
        public string Style = "Balanced";
        /// <summary>Formación: <c>4-4-2</c> o <c>4-3-3</c>.</summary>
        public string Formation = "4-4-2";
        /// <summary>Equipación titular.</summary>
        public KitDefinition Home = new KitDefinition();
        /// <summary>Equipación alternativa.</summary>
        public KitDefinition Away = new KitDefinition();
        /// <summary>Plantilla completa (se elige el mejor once para la formación).</summary>
        public PlayerDefinition[] Players = Array.Empty<PlayerDefinition>();
        /// <summary>Datos institucionales para el modo carrera (fundación, estadio, presupuestos); opcionales.</summary>
        public ClubInfo Club = new ClubInfo();
        /// <summary>El club solo participa en «Fútbol vintage» (Primera + Nacional); el modo clásico de 30 clubes y el Torneo lo ignoran.</summary>
        public bool VintageOnly;
        /// <summary>Liga a la que pertenece: vacío o «Argentina» = la liga argentina del juego; cualquier otro nombre (Brasil, Uruguay…) = un club de otra liga, que no juega la liga argentina.</summary>
        public string League = string.Empty;
        /// <summary>El club de otra liga no juega la primera división de su país: está para las copas, los amistosos y el mercado, pero no en la tabla de su liga.</summary>
        public bool LowerDivision;
        /// <summary>Copa continental en la que participa un club de otra liga: <c>Libertadores</c>, <c>Sudamericana</c> o vacío (solo amistosos).</summary>
        public string Cup = string.Empty;

        /// <summary>Letras que entran en la tarjeta de un club.</summary>
        public const int CardLength = 15;

        /// <summary>Nombre para las tarjetas y los carteles angostos: el completo si entra; si no, el común y, a falta de él, la sigla.</summary>
        public string CardName => Name.Length <= CardLength ? Name : !string.IsNullOrWhiteSpace(CommonName) ? CommonName.Trim() : string.IsNullOrEmpty(ShortName) ? Name : ShortName;

        /// <summary>Nombre de la liga argentina (el valor por defecto de <see cref="League"/>).</summary>
        public const string ArgentineLeague = "Argentina";

        /// <summary>El club pertenece a otra liga distinta de la argentina.</summary>
        public bool IsForeign => !string.IsNullOrWhiteSpace(League) && !string.Equals(League.Trim(), ArgentineLeague, StringComparison.OrdinalIgnoreCase);

        /// <summary>Copa continental de un club de otra liga: 0 Libertadores, 1 Sudamericana, −1 ninguna.</summary>
        public int CupIndex
        {
            get
            {
                string c = (Cup ?? string.Empty).Trim();
                return string.Equals(c, "Libertadores", StringComparison.OrdinalIgnoreCase) ? 0 : string.Equals(c, "Sudamericana", StringComparison.OrdinalIgnoreCase) ? 1 : -1;
            }
        }
    }

    /// <summary>
    /// Datos institucionales de un club para el modo carrera. Fundación, estadio y capacidad son datos públicos aproximados;
    /// presupuestos y valor son <b>estimaciones propias</b> en pesos (D-12). Con valores en 0 se usan fórmulas por reputación.
    /// </summary>
    [Serializable]
    public sealed class ClubInfo
    {
        /// <summary>Año de fundación.</summary>
        public int Founded;
        /// <summary>Nombre del estadio.</summary>
        public string Stadium = string.Empty;
        /// <summary>Capacidad del estadio.</summary>
        public int Capacity;
        /// <summary>Presupuesto de fichajes de la temporada (en dólares en el archivo de equipos; en pesos dentro de una carrera).</summary>
        public long TransferBudget;
        /// <summary>Presupuesto anual de sueldos.</summary>
        public long AnnualWageBudget;
        /// <summary>Valor del club (en dólares en el archivo de equipos; en pesos dentro de una carrera).</summary>
        public long ClubValue;
        /// <summary>Jerarquía: <c>Big</c> (grande), <c>Mid</c> (media tabla) o <c>Development</c> (en desarrollo).</summary>
        public string Tier = "Mid";
        /// <summary>Historia breve.</summary>
        public string History = string.Empty;
        /// <summary>
        /// Puesto del club en la tabla anual de la temporada anterior (1 = primero): decide quién empieza en Primera y quién en el Nacional B cuando
        /// se elige jugar con menos de todos los clubes. 0 = sin dato (se usa la media del plantel). Es una estimación propia, editable.
        /// </summary>
        public int AnnualRank;
        /// <summary>Ciudad o barrio del club (se muestra junto al estadio); vacío si no se conoce.</summary>
        public string City = string.Empty;
        /// <summary>Plazas de estacionamiento iniciales; 0 = las de su jerarquía (<c>career.json</c>).</summary>
        public int ParkingSpaces;
        /// <summary>Estado inicial del césped (Bad, Regular, Good, VeryGood o Excellent); vacío = el de su jerarquía.</summary>
        public string Pitch = string.Empty;
    }

    /// <summary>Archivo con varios equipos.</summary>
    [Serializable]
    public sealed class TeamDatabase
    {
        /// <summary>De dónde salen los datos.</summary>
        public string Source;
        /// <summary>Fecha de la última actualización (AAAA-MM-DD).</summary>
        public string Updated;
        /// <summary>Notas sobre los datos (por ejemplo, cómo se estimaron las medias).</summary>
        public string Notes;
        /// <summary>Equipos.</summary>
        public TeamDefinition[] Teams = Array.Empty<TeamDefinition>();
        /// <summary>Jugadores libres (sin club) con los que empieza el mercado de una carrera nueva.</summary>
        public PlayerDefinition[] FreeAgents = Array.Empty<PlayerDefinition>();
        /// <summary>Clásicos y rivalidades entre equipos del archivo.</summary>
        public RivalryDefinition[] Rivalries = Array.Empty<RivalryDefinition>();

        /// <summary>Nivel de rivalidad entre dos equipos (por nombre, en cualquier orden).</summary>
        /// <param name="teamA">Nombre de un equipo.</param>
        /// <param name="teamB">Nombre del otro.</param>
        public RivalryLevel RivalryBetween(string teamA, string teamB)
        {
            foreach (RivalryDefinition r in Rivalries ?? Array.Empty<RivalryDefinition>())
            {
                bool match = (r.TeamA == teamA && r.TeamB == teamB) || (r.TeamA == teamB && r.TeamB == teamA);
                if (match && Enum.TryParse(r.Level, true, out RivalryLevel level))
                {
                    return level;
                }
            }

            return RivalryLevel.None;
        }
    }

    /// <summary>Rivalidad entre dos equipos del archivo.</summary>
    [Serializable]
    public sealed class RivalryDefinition
    {
        /// <summary>Nombre de un equipo.</summary>
        public string TeamA;
        /// <summary>Nombre del otro equipo.</summary>
        public string TeamB;
        /// <summary>Nivel: Rivalry, Derby o Classic.</summary>
        public string Level = "Rivalry";
        /// <summary>Nombre popular del partido (por ejemplo, «Clásico rosarino»).</summary>
        public string Name;
    }
}
