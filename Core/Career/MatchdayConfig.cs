using System;
using System.Collections.Generic;
using Football.Core.Common;

namespace Football.Core.Career
{
    /// <summary>Dónde juega un club: ciudad, coordenadas y altura.</summary>
    [Serializable]
    public sealed class TravelPlace
    {
        /// <summary>Club (o país, para los clubes que no están en la lista).</summary>
        public string Name;
        /// <summary>Ciudad.</summary>
        public string City;
        /// <summary>Latitud (grados).</summary>
        public float Latitude;
        /// <summary>Longitud (grados).</summary>
        public float Longitude;
        /// <summary>Metros sobre el nivel del mar.</summary>
        public float Altitude;

        /// <summary>Crea un lugar vacío (lo usa la lectura del archivo).</summary>
        public TravelPlace()
        {
        }

        /// <summary>Crea un lugar.</summary>
        /// <param name="name">Club o país.</param>
        /// <param name="city">Ciudad.</param>
        /// <param name="latitude">Latitud.</param>
        /// <param name="longitude">Longitud.</param>
        /// <param name="altitude">Metros sobre el nivel del mar.</param>
        public TravelPlace(string name, string city, float latitude, float longitude, float altitude)
        {
            Name = name;
            City = city;
            Latitude = latitude;
            Longitude = longitude;
            Altitude = altitude;
        }

        /// <summary>Kilómetros en línea recta hasta otro lugar.</summary>
        /// <param name="to">Destino.</param>
        public float KmTo(TravelPlace to)
        {
            const double degrees = Math.PI / 180.0, earth = 6371.0;
            double a = Math.Sin((to.Latitude - Latitude) * degrees / 2.0), b = Math.Sin((to.Longitude - Longitude) * degrees / 2.0);
            double h = a * a + Math.Cos(Latitude * degrees) * Math.Cos(to.Latitude * degrees) * b * b;
            return (float)(2.0 * earth * Math.Asin(Math.Min(1.0, Math.Sqrt(h))));
        }
    }

    /// <summary>Cómo viaja el plantel.</summary>
    public enum TripPlan
    {
        /// <summary>El viaje de siempre, sin gasto extra.</summary>
        Normal,
        /// <summary>Vuelo chárter: se llega y se vuelve más descansado.</summary>
        Charter,
        /// <summary>Viajar unos días antes: el plantel se acostumbra a la altura.</summary>
        Early
    }

    /// <summary>Viajes y altura (D-336).</summary>
    [Serializable]
    public sealed class TravelConfig
    {
        /// <summary>Kilómetros desde los que un viaje se siente.</summary>
        public float FromKm = 250f;
        /// <summary>Energía que se lleva cada mil kilómetros.</summary>
        public float LossPer1000Km = 0.035f;
        /// <summary>Tope de esa energía.</summary>
        public float MaxLoss = 0.1f;
        /// <summary>Kilómetros por cada día de recuperación más lenta a la vuelta.</summary>
        public float KmPerSlowDay = 1300f;
        /// <summary>Cuánto se recupera por día en esos días (1 = lo normal).</summary>
        public float SlowRecovery = 0.5f;
        /// <summary>Parte del desgaste del viaje que queda con un vuelo chárter.</summary>
        public float CharterShare = 0.4f;
        /// <summary>Pesos por kilómetro de un chárter, ida y vuelta.</summary>
        public long CharterPerKm = 60_000;
        /// <summary>Pesos de viajar unos días antes, además de lo que cuesta el hotel de siempre.</summary>
        public long EarlyCost = 60_000_000;
        /// <summary>Parte del efecto de la altura que queda si se viaja antes.</summary>
        public float EarlyAltitudeShare = 0.5f;
        /// <summary>Cuánto más se cansa en el partido quien no está acostumbrado, con la altura del todo.</summary>
        public float AltitudeDrain = 0.4f;
        /// <summary>Puntos de fuerza que vale la altura para el local en los partidos de copa entre otros.</summary>
        public float AltitudeStrength = 6f;
        /// <summary>Metros desde los que la previa avisa por la altura.</summary>
        public float AltitudeWarning = 1800f;
        /// <summary>Kilómetros desde los que se avisa por un viaje.</summary>
        public float LongTripKm = 900f;
        /// <summary>Días antes del partido en los que se avisa.</summary>
        public int NoticeDays = 4;
        /// <summary>Dónde juegan los clubes que no están en la lista.</summary>
        public TravelPlace Home = new TravelPlace("", "Buenos Aires", -34.61f, -58.40f, 25f);
        /// <summary>Clubes que juegan en otro lado y, al final, la ciudad de cada país para los que no figuran.</summary>
        public TravelPlace[] Places =
        {
            new TravelPlace("Estudiantes de La Plata", "La Plata", -34.92f, -57.95f, 26f),
            new TravelPlace("Gimnasia y Esgrima La Plata", "La Plata", -34.92f, -57.95f, 26f),
            new TravelPlace("Talleres", "Córdoba", -31.42f, -64.18f, 390f),
            new TravelPlace("Belgrano", "Córdoba", -31.42f, -64.18f, 390f),
            new TravelPlace("Instituto (Córdoba)", "Córdoba", -31.42f, -64.18f, 390f),
            new TravelPlace("Rosario Central", "Rosario", -32.95f, -60.65f, 31f),
            new TravelPlace("Newell's Old Boys", "Rosario", -32.95f, -60.65f, 31f),
            new TravelPlace("Godoy Cruz Antonio Tomba", "Mendoza", -32.89f, -68.85f, 800f),
            new TravelPlace("Independiente Rivadavia", "Mendoza", -32.89f, -68.85f, 800f),
            new TravelPlace("Gimnasia y Esgrima (Mendoza)", "Mendoza", -32.89f, -68.85f, 800f),
            new TravelPlace("Unión (Santa Fe)", "Santa Fe", -31.63f, -60.70f, 25f),
            new TravelPlace("Colón", "Santa Fe", -31.63f, -60.70f, 25f),
            new TravelPlace("Atlético Tucumán", "Tucumán", -26.82f, -65.22f, 430f),
            new TravelPlace("Central Córdoba (Santiago del Estero)", "Santiago del Estero", -27.78f, -64.26f, 200f),
            new TravelPlace("Mitre (Santiago del Estero)", "Santiago del Estero", -27.78f, -64.26f, 200f),
            new TravelPlace("Sarmiento (Junín)", "Junín", -34.59f, -60.95f, 80f),
            new TravelPlace("Aldosivi", "Mar del Plata", -38.00f, -57.56f, 21f),
            new TravelPlace("San Martín (San Juan)", "San Juan", -31.54f, -68.53f, 640f),
            new TravelPlace("Estudiantes (Río Cuarto)", "Río Cuarto", -33.13f, -64.35f, 440f),
            new TravelPlace("Atlético Rafaela", "Rafaela", -31.25f, -61.49f, 99f),
            new TravelPlace("Patronato", "Paraná", -31.73f, -60.53f, 70f),
            new TravelPlace("Deportivo Madryn", "Puerto Madryn", -42.77f, -65.04f, 15f),
            new TravelPlace("Gimnasia y Esgrima (Jujuy)", "San Salvador de Jujuy", -24.19f, -65.30f, 1260f),
            new TravelPlace("Flamengo", "Río de Janeiro", -22.91f, -43.17f, 10f),
            new TravelPlace("Botafogo", "Río de Janeiro", -22.91f, -43.17f, 10f),
            new TravelPlace("Fluminense", "Río de Janeiro", -22.91f, -43.17f, 10f),
            new TravelPlace("Vasco da Gama", "Río de Janeiro", -22.91f, -43.17f, 10f),
            new TravelPlace("Palmeiras", "San Pablo", -23.55f, -46.63f, 760f),
            new TravelPlace("São Paulo", "San Pablo", -23.55f, -46.63f, 760f),
            new TravelPlace("Corinthians", "San Pablo", -23.55f, -46.63f, 760f),
            new TravelPlace("Santos", "Santos", -23.96f, -46.33f, 5f),
            new TravelPlace("Bragantino", "Bragança Paulista", -22.95f, -46.54f, 850f),
            new TravelPlace("Mirassol", "Mirassol", -20.82f, -49.52f, 580f),
            new TravelPlace("Atlético Mineiro", "Belo Horizonte", -19.92f, -43.94f, 850f),
            new TravelPlace("Cruzeiro", "Belo Horizonte", -19.92f, -43.94f, 850f),
            new TravelPlace("Internacional", "Porto Alegre", -30.03f, -51.23f, 10f),
            new TravelPlace("Grêmio", "Porto Alegre", -30.03f, -51.23f, 10f),
            new TravelPlace("Bahia", "Salvador", -12.97f, -38.50f, 10f),
            new TravelPlace("Vitória", "Salvador", -12.97f, -38.50f, 10f),
            new TravelPlace("Fortaleza", "Fortaleza", -3.73f, -38.52f, 20f),
            new TravelPlace("Athletico Paranaense", "Curitiba", -25.43f, -49.27f, 935f),
            new TravelPlace("Coritiba", "Curitiba", -25.43f, -49.27f, 935f),
            new TravelPlace("Chapecoense", "Chapecó", -27.10f, -52.62f, 670f),
            new TravelPlace("Remo", "Belém", -1.46f, -48.50f, 10f),
            new TravelPlace("Atlético Nacional", "Medellín", 6.24f, -75.58f, 1500f),
            new TravelPlace("Millonarios", "Bogotá", 4.61f, -74.08f, 2640f),
            new TravelPlace("Santa Fe", "Bogotá", 4.61f, -74.08f, 2640f),
            new TravelPlace("Junior", "Barranquilla", 10.97f, -74.78f, 20f),
            new TravelPlace("Tolima", "Ibagué", 4.44f, -75.23f, 1285f),
            new TravelPlace("Deportivo Cali", "Cali", 3.45f, -76.53f, 1000f),
            new TravelPlace("Colo-Colo", "Santiago de Chile", -33.45f, -70.67f, 570f),
            new TravelPlace("Universidad de Chile", "Santiago de Chile", -33.45f, -70.67f, 570f),
            new TravelPlace("Palestino", "Santiago de Chile", -33.45f, -70.67f, 570f),
            new TravelPlace("Universidad Católica", "Santiago de Chile", -33.45f, -70.67f, 570f),
            new TravelPlace("Cobresal", "El Salvador", -26.25f, -69.63f, 2400f),
            new TravelPlace("O'Higgins", "Rancagua", -34.17f, -70.74f, 500f),
            new TravelPlace("LDU Quito", "Quito", -0.18f, -78.47f, 2850f),
            new TravelPlace("Aucas", "Quito", -0.18f, -78.47f, 2850f),
            new TravelPlace("Universidad Católica del Ecuador", "Quito", -0.18f, -78.47f, 2850f),
            new TravelPlace("Independiente del Valle", "Sangolquí", -0.33f, -78.45f, 2500f),
            new TravelPlace("Barcelona SC", "Guayaquil", -2.19f, -79.89f, 5f),
            new TravelPlace("Emelec", "Guayaquil", -2.19f, -79.89f, 5f),
            new TravelPlace("Cerro Largo", "Melo", -32.37f, -54.17f, 100f),
            new TravelPlace("Deportivo Maldonado", "Maldonado", -34.91f, -54.96f, 20f),
            new TravelPlace("Universitario", "Lima", -12.05f, -77.04f, 150f),
            new TravelPlace("Alianza Lima", "Lima", -12.05f, -77.04f, 150f),
            new TravelPlace("Melgar", "Arequipa", -16.41f, -71.54f, 2335f),
            new TravelPlace("Cienciano", "Cusco", -13.53f, -71.97f, 3400f),
            new TravelPlace("The Strongest", "La Paz", -16.50f, -68.15f, 3640f),
            new TravelPlace("Bolívar", "La Paz", -16.50f, -68.15f, 3640f),
            new TravelPlace("Wilstermann", "Cochabamba", -17.39f, -66.16f, 2560f),
            new TravelPlace("Blooming", "Santa Cruz de la Sierra", -17.78f, -63.18f, 415f),
            new TravelPlace("Carabobo", "Valencia (Venezuela)", 10.16f, -68.00f, 480f),
            new TravelPlace("Deportivo Táchira", "San Cristóbal", 7.77f, -72.22f, 820f),
            new TravelPlace("Uruguay", "Montevideo", -34.9f, -56.19f, 20f),
            new TravelPlace("Paraguay", "Asunción", -25.28f, -57.63f, 60f),
            new TravelPlace("Brasil", "San Pablo", -23.55f, -46.63f, 760f),
            new TravelPlace("Chile", "Santiago de Chile", -33.45f, -70.67f, 570f),
            new TravelPlace("Colombia", "Bogotá", 4.61f, -74.08f, 2640f),
            new TravelPlace("Ecuador", "Guayaquil", -2.19f, -79.89f, 5f),
            new TravelPlace("Perú", "Lima", -12.05f, -77.04f, 150f),
            new TravelPlace("Bolivia", "Santa Cruz de la Sierra", -17.78f, -63.18f, 415f),
            new TravelPlace("Venezuela", "Caracas", 10.49f, -66.88f, 900f)
        };

        private Dictionary<string, TravelPlace> _byName;

        /// <summary>Lugar de un club: el suyo, el de su país o Buenos Aires.</summary>
        /// <param name="club">Club.</param>
        /// <param name="country">País (null si es de la liga propia).</param>
        public TravelPlace PlaceOf(string club, string country)
        {
            if (_byName == null)
            {
                _byName = new Dictionary<string, TravelPlace>(StringComparer.OrdinalIgnoreCase);
                foreach (TravelPlace p in Places)
                {
                    _byName[p.Name] = p;
                }
            }

            return _byName.TryGetValue(club ?? string.Empty, out TravelPlace own) ? own
                : country != null && _byName.TryGetValue(country, out TravelPlace there) ? there : Home;
        }
    }

    /// <summary>Desgaste y recuperación del césped de cada cancha (D-335). Los arreglos van por estado del campo (malo … excelente).</summary>
    [Serializable]
    public sealed class PitchCareConfig
    {
        /// <summary>Lo que gasta un partido.</summary>
        public float WearPerMatch = 0.13f;
        /// <summary>Con lluvia, cuánto más.</summary>
        public float RainScale = 1.6f;
        /// <summary>Cuánto se gasta según el estado del campo.</summary>
        public float[] WearByPitch = { 1.35f, 1.15f, 1f, 0.75f, 0.55f };
        /// <summary>Lo que se recupera por día.</summary>
        public float[] RecoveryByPitch = { 0.008f, 0.0095f, 0.011f, 0.014f, 0.018f };
        /// <summary>Cuánto crece el pasto según el mes (en invierno, poco).</summary>
        public float[] GrowthByMonth = { 1.2f, 1.2f, 1.1f, 1f, 0.75f, 0.5f, 0.45f, 0.55f, 0.85f, 1.1f, 1.2f, 1.2f };
        /// <summary>Costo de resembrar (pesos).</summary>
        public long ReseedCost = 120_000_000;
        /// <summary>Días que lleva.</summary>
        public int ReseedDays = 12;
        /// <summary>Lo que se recupera por día mientras se resiembra.</summary>
        public float ReseedPerDay = 0.06f;
        /// <summary>Desgaste desde el que se avisa y vale la pena resembrar.</summary>
        public float NoticeFrom = 0.45f;
        /// <summary>Desgaste con el que la computadora resiembra.</summary>
        public float AiReseedFrom = 0.7f;
        /// <summary>Con la cancha destruida, cuánto más duran las lesiones.</summary>
        public float InjuryScale = 1.25f;
    }

    /// <summary>Torneo de reserva (D-337).</summary>
    [Serializable]
    public sealed class ReserveLeagueConfig
    {
        /// <summary>Goles por equipo entre dos reservas parejas.</summary>
        public float Goals = 1.35f;
        /// <summary>Ventaja del local (fracción).</summary>
        public float HomeEdge = 0.1f;
        /// <summary>Cuánto pesa la diferencia de media.</summary>
        public float Sensitivity = 0.055f;
        /// <summary>Goles con asistencia.</summary>
        public float AssistShare = 0.7f;
        /// <summary>Peso para hacer un gol o dar una asistencia de los de primera que completan el equipo (los chicos valen 1).</summary>
        public float FirstTeamGoalShare = 0.3f;
        /// <summary>Premio para el campeón (pesos).</summary>
        public long Prize = 60_000_000;
        /// <summary>Ánimo que gana el plantel campeón.</summary>
        public float ChampionMorale = 6f;
        /// <summary>Parte de las fechas que tienen que haberse jugado para que haya campeón.</summary>
        public float MinPlayedShare = 0.5f;
        /// <summary>Nota media en la reserva con la que un chico pide pista.</summary>
        public float AskRating = 6.9f;
        /// <summary>Partidos mínimos para tener en cuenta la nota.</summary>
        public int AskMatches = 4;
        /// <summary>Cuánto por debajo del último titular puede estar para pedir pista (puntos de media).</summary>
        public float AskMargin = 6f;
        /// <summary>Goles con los que un chico pide pista aunque no tenga la nota.</summary>
        public int AskGoals = 6;
    }
}
