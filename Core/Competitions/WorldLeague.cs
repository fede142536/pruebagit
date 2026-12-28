using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.Competitions
{
    /// <summary>
    /// Una liga de otro país que se juega sola mientras corre la carrera: qué clubes la forman (los del archivo de equipos con ese <c>League</c>), cuándo empieza,
    /// su receso y los cupos que da a las copas continentales.
    /// </summary>
    [Serializable]
    public sealed class WorldLeagueRules
    {
        /// <summary>Identificador corto y estable (con él se guarda la partida).</summary>
        public string Id = string.Empty;
        /// <summary>País: el valor de <c>League</c> de sus clubes en el archivo de equipos.</summary>
        public string Country = string.Empty;
        /// <summary>Continente (<see cref="WorldLeaguesConfig.SouthAmerica"/> o <see cref="WorldLeaguesConfig.Europe"/>): decide cómo suena la tribuna.</summary>
        public string Continent = WorldLeaguesConfig.SouthAmerica;
        /// <summary>Nombre del torneo.</summary>
        public string Name = string.Empty;
        /// <summary>Mes en que empieza.</summary>
        public int StartMonth = 1;
        /// <summary>Día desde el que se busca el primer sábado.</summary>
        public int StartDay = 25;
        /// <summary>Fecha después de la cual hay un receso (0 = no hay).</summary>
        public int BreakAfterRound;
        /// <summary>Días que dura el receso (múltiplo de siete, para seguir jugando los fines de semana).</summary>
        public int BreakDays;
        /// <summary>Clubes que clasifican a la Libertadores de la temporada siguiente (0 = la liga no da cupos).</summary>
        public int LibertadoresSpots;
        /// <summary>Clubes que siguen en la tabla y clasifican a la Sudamericana.</summary>
        public int SudamericanaSpots;
    }

    /// <summary>Ligas de otros países que se juegan solas y cómo se deciden sus partidos (valores en <c>Data/balance/career.json</c>).</summary>
    [Serializable]
    public sealed class WorldLeaguesConfig
    {
        /// <summary>Valores de <see cref="WorldLeagueRules.Continent"/>.</summary>
        public const string SouthAmerica = "Sudamérica", Europe = "Europa";

        /// <summary>Ligas, en el orden en que se muestran.</summary>
        public WorldLeagueRules[] Leagues =
        {
            new WorldLeagueRules { Id = "bra", Country = "Brasil", Name = "Brasileirão", StartMonth = 1, StartDay = 28, BreakAfterRound = 18, BreakDays = 35, LibertadoresSpots = 7, SudamericanaSpots = 6 },
            new WorldLeagueRules { Id = "uru", Country = "Uruguay", Name = "Primera División de Uruguay", StartMonth = 2, StartDay = 6, BreakAfterRound = 15, BreakDays = 63, LibertadoresSpots = 3, SudamericanaSpots = 3 },
            new WorldLeagueRules { Id = "esp", Country = "España", Continent = Europe, Name = "LaLiga", StartMonth = 8, StartDay = 14, BreakAfterRound = 18, BreakDays = 14 },
            new WorldLeagueRules { Id = "eng", Country = "Inglaterra", Continent = Europe, Name = "Premier League", StartMonth = 8, StartDay = 14, BreakAfterRound = 26, BreakDays = 14 },
            new WorldLeagueRules { Id = "ita", Country = "Italia", Continent = Europe, Name = "Serie A", StartMonth = 8, StartDay = 20, BreakAfterRound = 17, BreakDays = 14 }
        };
        /// <summary>Días entre fechas.</summary>
        public int DaysBetweenRounds = 7;
        /// <summary>Goles medios de un equipo parejo jugando de local.</summary>
        public float HomeGoals = 1.5f;
        /// <summary>Goles medios de un equipo parejo jugando de visitante.</summary>
        public float AwayGoals = 1.15f;
        /// <summary>Cuánto cambia la media de goles por cada punto de diferencia de fuerza (en logaritmo).</summary>
        public float StrengthSensitivity = 0.105f;
        /// <summary>Jugadores (los mejores) que definen la fuerza de un club.</summary>
        public int StrengthSample = 14;
        /// <summary>Fuerza de un club que ya no está en el archivo de equipos.</summary>
        public float UnknownStrength = 65f;
        /// <summary>Peso de cada puesto al sortear quién hizo un gol, en el orden de <see cref="Position"/>.</summary>
        public float[] ScorerWeights = { 0f, 0.07f, 0.05f, 0.05f, 0.09f, 0.22f, 0.5f, 0.35f, 0.35f, 0.65f, 0.65f, 1f };
        /// <summary>Cuánto más hace goles un jugador por cada punto de media (en logaritmo).</summary>
        public float ScorerRatingFactor = 0.13f;
        /// <summary>Ediciones terminadas que se recuerdan de cada liga.</summary>
        public int TitlesKept = 30;

        /// <summary>El país tiene una liga europea. Los clubes argentinos (sin país) y los de los demás países sudamericanos, no.</summary>
        /// <param name="country">El <c>League</c> de un club del archivo de equipos.</param>
        public bool IsEuropean(string country) => !string.IsNullOrWhiteSpace(country)
            && Array.Exists(Leagues, l => l.Continent == Europe && string.Equals(l.Country, country.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Un club para simular sus partidos de liga: su fuerza y quiénes hacen los goles.</summary>
    public sealed class WorldSquad
    {
        /// <summary>Fuerza (media de sus mejores jugadores).</summary>
        public float Strength;
        /// <summary>Nombres de quienes pueden hacer goles.</summary>
        public string[] Names = Array.Empty<string>();
        /// <summary>Peso acumulado de cada uno, en el mismo orden.</summary>
        public float[] Cumulative = Array.Empty<float>();

        /// <summary>Sortea quién hizo un gol (null si no hay nadie).</summary>
        /// <param name="rng">Azar.</param>
        public string PickScorer(IRandom rng)
        {
            if (Names.Length == 0)
            {
                return null;
            }

            float roll = rng.NextFloat() * Cumulative[Cumulative.Length - 1];
            int at = Array.FindIndex(Cumulative, c => roll < c);
            return Names[at < 0 ? Names.Length - 1 : at];
        }
    }

    /// <summary>Goleador de una liga.</summary>
    public sealed class WorldScorer
    {
        /// <summary>Club (índice en <see cref="WorldLeague.Clubs"/>).</summary>
        public int Club;
        /// <summary>Jugador.</summary>
        public string Name;
        /// <summary>Goles.</summary>
        public int Goals;
    }

    /// <summary>
    /// Una edición de una liga de otro país: todos contra todos, ida y vuelta, los fines de semana. El calendario sale siempre igual de la semilla y de los clubes, y cada
    /// partido se decide por la fuerza de los dos equipos con su propio azar, así que da lo mismo jugarlos de a uno o ponerse al día de golpe. Solo se guardan los
    /// resultados y los goles de cada jugador (<see cref="Encode"/>).
    /// </summary>
    public sealed class WorldLeague
    {
        private const int MaxGoals = 9;
        private static readonly Tiebreaker[] Order = { Tiebreaker.Points, Tiebreaker.GoalDifference, Tiebreaker.GoalsFor, Tiebreaker.Wins, Tiebreaker.AwayGoals };
        private readonly List<Fixture> _matches;
        private readonly Dictionary<string, WorldScorer> _scorers = new Dictionary<string, WorldScorer>();
        private readonly WorldLeaguesConfig _cfg;
        private readonly ulong _seed;
        private List<Standing> _table;

        /// <summary>Arma una edición sin partidos jugados.</summary>
        /// <param name="rules">Liga.</param>
        /// <param name="season">Año en que empieza.</param>
        /// <param name="clubs">Nombres de los clubes (al menos dos).</param>
        /// <param name="cfg">Parámetros comunes.</param>
        /// <param name="seed">Semilla de la partida.</param>
        public WorldLeague(WorldLeagueRules rules, int season, IEnumerable<string> clubs, WorldLeaguesConfig cfg, ulong seed)
        {
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            _cfg = cfg ?? throw new ArgumentNullException(nameof(cfg));
            Season = season;
            Clubs = clubs.ToList();
            _seed = HashUtil.SplitMix64Mix(seed ^ HashUtil.Fnv1a64("liga:" + rules.Id + ":" + season.ToString(CultureInfo.InvariantCulture)));
            DateTime start = StartOf(rules, season);
            _matches = FixtureGenerator.RoundRobin(0, Enumerable.Range(0, Clubs.Count).ToList(), start, cfg.DaysBetweenRounds, true, new SeededRandom(_seed));
            var inRound = new Dictionary<int, int>();
            foreach (Fixture m in _matches)
            {
                inRound.TryGetValue(m.Round, out int order);
                inRound[m.Round] = order + 1;
                m.Date = m.Date.AddDays((rules.BreakAfterRound > 0 && m.Round > rules.BreakAfterRound ? rules.BreakDays : 0) + order % 2); // la mitad el sábado y la otra el domingo
            }

            _matches = _matches.OrderBy(m => m.Date).ThenBy(m => m.Round).ToList(); // estable: el orden en que se guardan los resultados
            for (int i = 0; i < _matches.Count; i++)
            {
                _matches[i].Id = i + 1;
            }
        }

        /// <summary>Liga.</summary>
        public WorldLeagueRules Rules { get; }

        /// <summary>Año en que empezó esta edición.</summary>
        public int Season { get; }

        /// <summary>Clubes (los partidos y la tabla los nombran por su índice acá).</summary>
        public IReadOnlyList<string> Clubs { get; }

        /// <summary>Todos los partidos, por fecha.</summary>
        public IReadOnlyList<Fixture> Matches => _matches;

        /// <summary>Partidos jugados (los primeros de <see cref="Matches"/>).</summary>
        public int Played { get; private set; }

        /// <summary>Se jugaron todos los partidos.</summary>
        public bool Finished => Played == _matches.Count;

        /// <summary>Cantidad de fechas.</summary>
        public int Rounds => _matches[_matches.Count - 1].Round;

        /// <summary>Fecha en juego: la del próximo partido, o la última si ya terminó.</summary>
        public int CurrentRound => Finished ? Rounds : _matches[Played].Round;

        /// <summary>Día del primer partido.</summary>
        public DateTime Start => _matches[0].Date;

        /// <summary>Día del último partido.</summary>
        public DateTime End => _matches[_matches.Count - 1].Date;

        /// <summary>Primer sábado desde el día en que empieza una edición.</summary>
        /// <param name="rules">Liga.</param>
        /// <param name="season">Año.</param>
        public static DateTime StartOf(WorldLeagueRules rules, int season)
        {
            var day = new DateTime(season, rules.StartMonth, rules.StartDay);
            return day.AddDays(((int)DayOfWeek.Saturday - (int)day.DayOfWeek + 7) % 7);
        }

        /// <summary>Día en que termina una edición.</summary>
        /// <param name="rules">Liga.</param>
        /// <param name="season">Año en que empieza.</param>
        /// <param name="clubs">Cantidad de clubes.</param>
        /// <param name="cfg">Parámetros comunes.</param>
        public static DateTime EndOf(WorldLeagueRules rules, int season, int clubs, WorldLeaguesConfig cfg)
        {
            int rounds = 2 * (clubs - 1 + clubs % 2);
            return StartOf(rules, season).AddDays((rounds - 1) * cfg.DaysBetweenRounds + (rules.BreakAfterRound > 0 && rounds > rules.BreakAfterRound ? rules.BreakDays : 0) + 1);
        }

        /// <summary>Partidos de una fecha.</summary>
        /// <param name="round">Fecha, desde 1.</param>
        public List<Fixture> MatchesOfRound(int round) => _matches.Where(m => m.Round == round).ToList();

        /// <summary>Juega los partidos que faltan hasta un día inclusive.</summary>
        /// <param name="today">Día.</param>
        /// <param name="squadOf">Fuerza y goleadores de un club por su nombre.</param>
        /// <returns>Cuántos se jugaron.</returns>
        public int PlayUntil(DateTime today, Func<string, WorldSquad> squadOf)
        {
            int before = Played;
            while (Played < _matches.Count && _matches[Played].Date <= today)
            {
                Play(_matches[Played], squadOf);
                Played++;
            }

            if (Played > before)
            {
                _table = null;
            }

            return Played - before;
        }

        private void Play(Fixture m, Func<string, WorldSquad> squadOf)
        {
            WorldSquad home = squadOf(Clubs[m.HomeClubId]), away = squadOf(Clubs[m.AwayClubId]);
            var rng = new SeededRandom(HashUtil.SplitMix64Mix(_seed + (ulong)m.Id)); // el azar es del partido, no del día en que se simula
            float edge = _cfg.StrengthSensitivity * (home.Strength - away.Strength) * 0.5f;
            m.HomeGoals = Math.Min(MaxGoals, MathUtil.Poisson(rng, _cfg.HomeGoals * (float)Math.Exp(edge)));
            m.AwayGoals = Math.Min(MaxGoals, MathUtil.Poisson(rng, _cfg.AwayGoals * (float)Math.Exp(-edge)));
            Score(m.HomeClubId, home, m.HomeGoals.Value, rng);
            Score(m.AwayClubId, away, m.AwayGoals.Value, rng);
        }

        private void Score(int club, WorldSquad squad, int goals, IRandom rng)
        {
            for (int i = 0; i < goals; i++)
            {
                string name = squad.PickScorer(rng);
                if (name != null)
                {
                    AddGoals(club, name, 1);
                }
            }
        }

        private void AddGoals(int club, string name, int goals)
        {
            string key = club.ToString(CultureInfo.InvariantCulture) + ":" + name;
            if (!_scorers.TryGetValue(key, out WorldScorer s))
            {
                s = new WorldScorer { Club = club, Name = name };
                _scorers[key] = s;
            }

            s.Goals += goals;
        }

        /// <summary>Posiciones, del primero al último (<see cref="Standing.ClubId"/> es el índice en <see cref="Clubs"/>).</summary>
        public IReadOnlyList<Standing> Table()
        {
            if (_table == null)
            {
                var table = new LeagueTable(Enumerable.Range(0, Clubs.Count), Order);
                for (int i = 0; i < Played; i++)
                {
                    table.Add(_matches[i]);
                }

                _table = table.Ranked();
            }

            return _table;
        }

        /// <summary>Máximos goleadores.</summary>
        /// <param name="count">Cuántos.</param>
        public List<WorldScorer> TopScorers(int count) =>
            _scorers.Values.OrderByDescending(s => s.Goals).ThenBy(s => s.Name, StringComparer.Ordinal).Take(count).ToList();

        // ------------------------------------------------------------------ guardado

        /// <summary>Campos que ocupa una edición guardada (separados por «|»).</summary>
        public const int Fields = 5;

        /// <summary>Texto de la edición: liga, año, clubes, resultados (dos cifras por partido jugado) y goles de cada jugador.</summary>
        public string Encode()
        {
            var scores = new System.Text.StringBuilder(Played * 2);
            for (int i = 0; i < Played; i++)
            {
                scores.Append((char)('0' + _matches[i].HomeGoals.Value)).Append((char)('0' + _matches[i].AwayGoals.Value));
            }

            CultureInfo inv = CultureInfo.InvariantCulture;
            return string.Join("|", Rules.Id, Season.ToString(inv), string.Join(",", Clubs), scores.ToString(),
                string.Join(",", _scorers.Values.OrderByDescending(s => s.Goals).ThenBy(s => s.Name, StringComparer.Ordinal).Select(s => s.Club.ToString(inv) + ":" + s.Goals.ToString(inv) + ":" + s.Name)));
        }

        /// <summary>Recompone una edición guardada.</summary>
        /// <param name="fields">Los campos de <see cref="Encode"/>.</param>
        /// <param name="cfg">Parámetros (con la liga adentro).</param>
        /// <param name="seed">Semilla de la partida.</param>
        /// <returns>La edición, o null si la liga ya no existe en la configuración.</returns>
        public static WorldLeague Decode(string[] fields, WorldLeaguesConfig cfg, ulong seed)
        {
            WorldLeagueRules rules = Array.Find(cfg.Leagues, l => l.Id == fields[0]);
            string[] clubs = fields[2].Split(',');
            if (rules == null || clubs.Length < 2)
            {
                return null;
            }

            CultureInfo inv = CultureInfo.InvariantCulture;
            var league = new WorldLeague(rules, int.Parse(fields[1], inv), clubs, cfg, seed);
            for (int i = 0; i + 1 < fields[3].Length && i / 2 < league._matches.Count; i += 2)
            {
                league._matches[i / 2].HomeGoals = fields[3][i] - '0';
                league._matches[i / 2].AwayGoals = fields[3][i + 1] - '0';
                league.Played = i / 2 + 1;
            }

            foreach (string scorer in fields[4].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] s = scorer.Split(new[] { ':' }, 3);
                league.AddGoals(int.Parse(s[0], inv), s[2], int.Parse(s[1], inv));
            }

            return league;
        }
    }
}
