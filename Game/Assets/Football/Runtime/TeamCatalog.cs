using System;
using System.Collections.Generic;
using UnityEngine;
using Football.Core.Data;
using Football.Core.MatchCore;
using Football.Core.Domain;

namespace Football.Game
{
    /// <summary>Diseño de la camiseta.</summary>
    public enum KitPattern
    {
        /// <summary>Lisa.</summary>
        Solid,
        /// <summary>Rayas verticales.</summary>
        Stripes,
        /// <summary>Franja horizontal en el pecho.</summary>
        Band,
        /// <summary>Banda diagonal: del hombro izquierdo de quien la usa a la cadera derecha.</summary>
        Sash,
        /// <summary>V en el pecho (como la de Vélez).</summary>
        Chevron,
        /// <summary>Mitades verticales de dos colores (como la de Newell's).</summary>
        Halves,
        /// <summary>Torso de un color y mangas de otro (mangas en contraste).</summary>
        Sleeves,
        /// <summary>Franja de pecho del color secundario con una franja central del terciario (como la suplente de Boca).</summary>
        BandCenter
    }

    /// <summary>Colores de una equipación ya convertidos para Unity.</summary>
    public struct KitColors
    {
        /// <summary>Color principal de la camiseta.</summary>
        public Color Shirt;
        /// <summary>Color secundario (rayas, franja o banda).</summary>
        public Color Secondary;
        /// <summary>Tercer color (el centro de la franja de <see cref="KitPattern.BandCenter"/>).</summary>
        public Color Tertiary;
        /// <summary>Pantalón.</summary>
        public Color Shorts;
        /// <summary>Medias.</summary>
        public Color Socks;
        /// <summary>Diseño.</summary>
        public KitPattern Pattern;
        /// <summary>Escudo que lleva en el pecho (<see cref="ChestCrests"/>, de 1 en adelante); 0 = sin escudo.</summary>
        public int Crest;

        /// <summary>Convierte la equipación del archivo de datos y les da fuerza a los colores para la pantalla (<see cref="Vivid"/>).</summary>
        /// <param name="kit">Equipación de los datos.</param>
        public static KitColors From(KitDefinition kit)
        {
            KitColors k = Exact(kit);
            k.Shirt = Vivid(k.Shirt);
            k.Secondary = Vivid(k.Secondary);
            k.Tertiary = Vivid(k.Tertiary);
            k.Shorts = Vivid(k.Shorts);
            k.Socks = Vivid(k.Socks);
            return k;
        }

        /// <summary>Un color de club con más fuerza: más puro y apenas más claro, con el mismo tono. El blanco, el negro y los grises quedan iguales (D-238).</summary>
        /// <param name="c">Color.</param>
        public static Color Vivid(Color c)
        {
            KitTuning t = ViewTuning.Current.Kit;
            float max = Mathf.Max(c.r, Mathf.Max(c.g, c.b)), min = Mathf.Min(c.r, Mathf.Min(c.g, c.b)), span = max - min;
            if (span <= 0f)
            {
                return c;
            }

            float s = span / max, value = max + (1f - max) * t.Lift * s, pure = s + (1f - s) * t.Saturation * s;
            float Channel(float x) => value * (1f - pure * (1f - (x - min) / span));
            return new Color(Channel(c.r), Channel(c.g), Channel(c.b), c.a);
        }

        /// <summary>La equipación con los colores que se ven en pantalla, para comparar camisetas (<see cref="KitContrast"/>).</summary>
        /// <param name="kit">Equipación de los datos.</param>
        public static KitDefinition Shown(KitDefinition kit)
        {
            KitColors k = From(kit);
            return new KitDefinition
            {
                Shirt = "#" + ColorUtility.ToHtmlStringRGB(k.Shirt), Secondary = "#" + ColorUtility.ToHtmlStringRGB(k.Secondary), Tertiary = "#" + ColorUtility.ToHtmlStringRGB(k.Tertiary),
                Shorts = "#" + ColorUtility.ToHtmlStringRGB(k.Shorts), Socks = "#" + ColorUtility.ToHtmlStringRGB(k.Socks), Pattern = kit.Pattern
            };
        }

        /// <summary>Elige las camisetas de un partido (<see cref="KitContrast.Choose"/>) con los colores que se ven en pantalla.</summary>
        /// <param name="first">Primer equipo (el dueño de casa).</param>
        /// <param name="second">Segundo equipo.</param>
        /// <param name="firstKit">Camiseta preferida del primero (0 titular, 1 suplente).</param>
        /// <param name="secondKit">Camiseta preferida del segundo.</param>
        public static KitPairing Pair(TeamDefinition first, TeamDefinition second, int firstKit = 0, int secondKit = 0) =>
            KitContrast.Choose(Shown(first), Shown(second), firstKit, secondKit);

        private static TeamDefinition Shown(TeamDefinition team) => new TeamDefinition { Home = Shown(team.Home), Away = Shown(team.Away) };

        /// <summary>Convierte la equipación con los colores tal cual (los que ya pasaron por <see cref="From"/> y se guardaron).</summary>
        /// <param name="kit">Equipación.</param>
        public static KitColors Exact(KitDefinition kit)
        {
            KitPattern pattern;
            if (!Enum.TryParse(kit.Pattern, true, out pattern))
            {
                pattern = KitPattern.Solid;
            }

            return new KitColors
            {
                Shirt = Parse(kit.Shirt, Color.white),
                Secondary = Parse(kit.Secondary, Color.black),
                Tertiary = Parse(kit.Tertiary, Color.white),
                Shorts = Parse(kit.Shorts, Color.white),
                Socks = Parse(kit.Socks, Color.white),
                Pattern = pattern
            };
        }

        /// <summary>Es la misma equipación: diseño, escudo y todos los colores.</summary>
        /// <param name="other">La otra.</param>
        public bool SameAs(KitColors other) => Pattern == other.Pattern && Crest == other.Crest && Shirt == other.Shirt && Secondary == other.Secondary && Tertiary == other.Tertiary && Shorts == other.Shorts && Socks == other.Socks;

        private static Color Parse(string hex, Color fallback) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : fallback;

    }

    /// <summary>
    /// Equipos disponibles. Se leen de <c>Resources/teams.json</c> (copia de <c>Data/teams/argentina.json</c>); si el archivo
    /// falta o está mal, se usan dos equipos ficticios para que el juego siga funcionando.
    /// </summary>
    public static class TeamCatalog
    {

        private const string ResourceName = "teams", ContinentalResourceName = "continental", LeaguesResourceName = "leagues";
        private static TeamDefinition[] _teams, _all;
        private static float[] _ratings, _allRatings;

        /// <summary>Nombres en español de las dificultades de <c>MatchConfig.Difficulties</c>, en el mismo orden.</summary>
        public static string[] DifficultyLabels => _DifficultyLabels ?? (_DifficultyLabels = Locale.Many("lbl.difficulty", 5));
        private static string[] _DifficultyLabels;

        /// <summary>Nombres de las mentalidades, de muy defensiva (índice 0) a muy ofensiva (índice 4).</summary>
        public static string[] MentalityLabels => _MentalityLabels ?? (_MentalityLabels = Locale.Many("lbl.mentality", 5));
        private static string[] _MentalityLabels;

        /// <summary>Nombres de los niveles de presión, de baja (índice 0) a alta (índice 2).</summary>
        public static string[] PressLabels => _PressLabels ?? (_PressLabels = Locale.Many("lbl.press", 3));
        private static string[] _PressLabels;

        /// <summary>Opciones de duración de cada parte, en minutos reales.</summary>
        public static readonly int[] HalfMinutes = { 2, 3, 5 };

        /// <summary>Lo que dura más o menos un partido entero en el reloj de verdad (min).</summary>
        /// <param name="length">Índice en <see cref="HalfMinutes"/>.</param>
        /// <param name="speed">Velocidad del juego.</param>
        public static int RealMinutes(int length, float speed) => UnityEngine.Mathf.RoundToInt(2f * HalfMinutes[length] * ViewTuning.Current.Hud.RealTimeFactor / speed);

        /// <summary>Motivo por el que no se pudo leer el archivo de equipos, o null.</summary>
        public static string LoadError { get; private set; }

        private static TeamDatabase _database;

        /// <summary>Equipos válidos y clásicos (para el modo carrera y el torneo) y, al final, los de otras ligas, que son sus rivales de copa.</summary>
        public static TeamDatabase Database
        {
            get
            {
                TeamDefinition[] teams = Teams; // carga el archivo (y los clásicos) si hace falta
                if (_database == null)
                {
                    _database = new TeamDatabase { Teams = teams, Rivalries = Array.Empty<RivalryDefinition>() };
                }

                return _database;
            }
        }

        /// <summary>Los dos equipos son clásicos rivales (no alcanza con ser vecinos): así se decide si las tribunas hacen una fiesta.</summary>
        /// <param name="a">Un equipo.</param>
        /// <param name="b">El otro.</param>
        public static bool IsClassic(string a, string b) =>
            Array.Exists(Database.Rivalries ?? Array.Empty<RivalryDefinition>(), r => r.Level == nameof(RivalryLevel.Classic) && (r.TeamA == a && r.TeamB == b || r.TeamA == b && r.TeamB == a));

        /// <summary>
        /// Los clubes de «Fútbol vintage» (Primera + Nacional): los 30 del modo clásico, en el mismo orden y con los mismos índices,
        /// seguidos de los exclusivos de esa modalidad.
        /// </summary>
        public static TeamDefinition[] AllTeams
        {
            get
            {
                if (_all == null)
                {
                    Load();
                }

                return _all;
            }
        }

        /// <summary>
        /// Cantidad de clubes de la liga argentina clásica: los primeros de <see cref="Teams"/> (después van, solo para amistosos, los clubes de otras ligas importados
        /// de un Excel). La carrera y el torneo usan solo estos.
        /// </summary>
        public static int ClassicCount => CountDomestic(Teams);

        /// <summary>Cantidad de clubes de «Fútbol vintage»: los primeros de <see cref="AllTeams"/> (los de otras ligas van al final).</summary>
        public static int VintageCount => CountDomestic(AllTeams);

        /// <summary>Clubes de otras ligas con plantel real (importados de un Excel): rivales de las copas continentales y de los amistosos.</summary>
        public static TeamDefinition[] ForeignTeams => Array.FindAll(AllTeams, t => t.IsForeign);

        private static int CountDomestic(TeamDefinition[] teams)
        {
            int n = 0;
            foreach (TeamDefinition t in teams)
            {
                if (!t.IsForeign)
                {
                    n++;
                }
            }

            return n;
        }

        /// <summary>Archivo de equipos con todos los clubes de «Fútbol vintage».</summary>
        public static TeamDatabase VintageDatabase
        {
            get
            {
                TeamDatabase classic = Database;
                return new TeamDatabase { Source = classic.Source, Updated = classic.Updated, Notes = classic.Notes, Teams = AllTeams, Rivalries = classic.Rivalries, FreeAgents = classic.FreeAgents };
            }
        }

        private static TeamDefinition[] _friendly;
        private static float[] _friendlyRatings;

        /// <summary>
        /// Todos los equipos del juego para un amistoso: los de <see cref="AllTeams"/> (en el mismo orden, así que los índices guardados siguen valiendo)
        /// y, al final, los clubes extranjeros de las copas continentales que no tienen plantel real importado, con un plantel genérico de su fuerza.
        /// </summary>
        public static TeamDefinition[] FriendlyTeams
        {
            get
            {
                if (_friendly == null)
                {
                    var list = new List<TeamDefinition>(AllTeams);
                    try
                    {
                        var generic = new List<TeamDefinition>();
                        foreach (Football.Core.Competitions.ForeignClub club in CareerController.Configs().Career.Continental.Clubs)
                        {
                            if (!list.Exists(t => string.Equals(t.Name, club.Name, StringComparison.OrdinalIgnoreCase)))
                            {
                                generic.Add(Football.Core.Competitions.ForeignClubTeams.Build(club));
                            }
                        }

                        KitStore.ApplyExtra(generic); // equipaciones editadas por el usuario
                        list.AddRange(generic);
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning("Football: no se pudieron agregar los clubes de las copas a los amistosos: " + e.Message);
                    }

                    _friendly = list.ToArray();
                }

                return _friendly;
            }
        }

        /// <summary>Media del once de un club de <see cref="FriendlyTeams"/>.</summary>
        /// <param name="index">Índice en <see cref="FriendlyTeams"/>.</param>
        public static float FriendlyRating(int index)
        {
            _friendlyRatings = _friendlyRatings ?? new float[FriendlyTeams.Length];
            return RatingOf(_friendlyRatings, FriendlyTeams, index);
        }

        // Cada media se calcula recién cuando se ve: armar de golpe el once de más de cien clubes se nota en el teléfono.
        private static float RatingOf(float[] known, TeamDefinition[] teams, int index)
        {
            if (known[index] <= 0f)
            {
                known[index] = TeamBuilder.LineupRating(teams[index]);
            }

            return known[index];
        }

        private const string LeaguePrimera = "primera", LeagueNacional = "nacional";

        /// <summary>Liga de un club, para filtrar: la Primera y el Nacional B argentinos o el país de los demás.</summary>
        /// <param name="team">Club.</param>
        public static string LeagueOf(TeamDefinition team) => team.IsForeign ? team.League.Trim() : team.VintageOnly ? LeagueNacional : LeaguePrimera;

        /// <summary>Nombre de una liga de <see cref="LeagueOf"/> en el idioma actual (null = todas).</summary>
        /// <param name="league">Liga.</param>
        public static string LeagueLabel(string league) => league == null ? Locale.Get("team.league.all")
            : league == LeaguePrimera || league == LeagueNacional ? Locale.Get("team.league." + league) : CountryLabel(league);

        /// <summary>Nombre de un país en el idioma actual; el de una liga importada que no está en los textos, como vino en su archivo.</summary>
        /// <param name="country">País, como está en el archivo de equipos.</param>
        public static string CountryLabel(string country)
        {
            string key = "country." + country, text = Locale.Get(key);
            return text.IndexOf(key, StringComparison.Ordinal) >= 0 ? country.ToUpperInvariant() : text;
        }

        private static string[] _friendlyLeagues;

        /// <summary>Ligas de los clubes de <see cref="FriendlyTeams"/>: las argentinas, las que se juegan completas y las que solo tienen clubes de copa.</summary>
        public static string[] FriendlyLeagues
        {
            get
            {
                if (_friendlyLeagues == null)
                {
                    var found = new List<string>();
                    void Add(string league)
                    {
                        if (!found.Contains(league) && Array.Exists(FriendlyTeams, t => LeagueOf(t) == league))
                        {
                            found.Add(league);
                        }
                    }

                    Add(LeaguePrimera);
                    Add(LeagueNacional);
                    foreach (string country in WorldCountries)
                    {
                        Add(country);
                    }

                    foreach (TeamDefinition team in FriendlyTeams)
                    {
                        Add(LeagueOf(team));
                    }

                    _friendlyLeagues = found.ToArray();
                }

                return _friendlyLeagues;
            }
        }

        private static IEnumerable<string> WorldCountries
        {
            get
            {
                foreach (Football.Core.Competitions.WorldLeagueRules rules in CareerController.Configs().Career.World.Leagues)
                {
                    yield return rules.Country;
                }
            }
        }

        private static string[] _tournamentLeagues;

        /// <summary>Ligas con las que se puede jugar un Torneo: la Primera argentina y las de otros países que están completas en el archivo de equipos.</summary>
        public static string[] TournamentLeagues
        {
            get
            {
                if (_tournamentLeagues == null)
                {
                    var found = new List<string> { LeaguePrimera };
                    foreach (string country in WorldCountries)
                    {
                        if (Array.FindAll(AllTeams, t => PlaysTournament(t, country)).Length >= MinTournamentClubs)
                        {
                            found.Add(country);
                        }
                    }

                    _tournamentLeagues = found.ToArray();
                }

                return _tournamentLeagues;
            }
        }

        private const int MinTournamentClubs = 4;

        /// <summary>El club juega el Torneo de esa liga (los de otra división de su país, no).</summary>
        /// <param name="team">Club.</param>
        /// <param name="league">Liga de <see cref="TournamentLeagues"/>.</param>
        public static bool PlaysTournament(TeamDefinition team, string league) => LeagueOf(team) == league && !team.LowerDivision;

        /// <summary>País de una liga de <see cref="TournamentLeagues"/> para crear el Torneo; null en la argentina.</summary>
        /// <param name="league">Liga.</param>
        public static string CountryOf(string league) => league == null || league == LeaguePrimera || league == LeagueNacional ? null : league;

        private static Football.Core.Competitions.WorldLeaguesConfig _world;

        /// <summary>El club es de una liga europea: su tribuna suena distinto (D-318).</summary>
        /// <param name="team">Club (null: no).</param>
        public static bool IsEuropean(TeamDefinition team) => team != null && (_world ?? (_world = CareerController.Configs().Career.World)).IsEuropean(team.League);

        /// <summary>Índice en <see cref="FriendlyTeams"/> del club con ese nombre, o −1.</summary>
        /// <param name="name">Nombre.</param>
        public static int FriendlyIndex(string name) => string.IsNullOrEmpty(name) ? -1 : Array.FindIndex(FriendlyTeams, t => t.Name == name);

        /// <summary>Índice de club para la carrera y el torneo a partir de uno de amistoso (si es un club solo de amistosos, el primero).</summary>
        public static int CareerIndex(int friendlyIndex) => friendlyIndex >= 0 && friendlyIndex < ClassicCount ? friendlyIndex : 0;

        /// <summary>Media del once de cualquier club de <see cref="AllTeams"/>.</summary>
        /// <param name="index">Índice en <see cref="AllTeams"/>.</param>
        public static float RatingAll(int index)
        {
            _allRatings = _allRatings ?? new float[AllTeams.Length];
            return RatingOf(_allRatings, AllTeams, index);
        }

        /// <summary>Equipos disponibles (el modo clásico de 30 clubes, los amistosos y el Torneo).</summary>
        public static TeamDefinition[] Teams
        {
            get
            {
                if (_teams == null)
                {
                    Load();
                }

                return _teams;
            }
        }

        /// <summary>Media del once titular de un equipo.</summary>
        public static float Rating(int index)
        {
            _ratings = _ratings ?? new float[Teams.Length];
            return RatingOf(_ratings, Teams, index);
        }

        /// <summary>Nombre del estilo en el idioma actual.</summary>
        public static string StyleLabel(string style)
        {
            return Locale.Get("style." + (string.IsNullOrEmpty(style) ? "Balanced" : style));
        }

        /// <summary>Nombre para las tarjetas: el completo si entra; si no, cómo se le dice al club.</summary>
        public static string ScoreboardName(TeamDefinition team) => team.CardName.ToUpperInvariant();

        private static void Load()
        {
            TextAsset asset = Resources.Load<TextAsset>(ResourceName);
            if (asset != null)
            {
                try
                {
                    TeamDatabase db = JsonUtility.FromJson<TeamDatabase>(asset.text);
                    var valid = new List<TeamDefinition>();
                    if (db != null && db.Teams != null)
                    {
                        foreach (TeamDefinition team in db.Teams)
                        {
                            string problem = TeamBuilder.Validate(team);
                            if (problem == null)
                            {
                                valid.Add(team);
                            }
                            else
                            {
                                // Un equipo mal cargado se descarta (y se avisa) en lugar de romper el partido.
                                LoadError = (LoadError == null ? string.Empty : LoadError + "; ") + problem;
                                Debug.LogWarning("Football: equipo descartado: " + problem);
                            }
                        }
                    }

                    if (valid.Count >= 2)
                    {
                        AddForeign(valid, ContinentalResourceName); // antes del Excel, para que también se puedan editar ahí
                        AddForeign(valid, LeaguesResourceName); // al final: los índices guardados de los demás siguen valiendo
                        TextAsset refs = Resources.Load<TextAsset>("player_refs");
                        if (refs != null)
                        {
                            PlayerCards.LoadReferences(refs.text);
                            foreach (TeamDefinition club in valid)
                                foreach (PlayerDefinition player in club.Players)
                                    if (PlayerCards.BirthOf(player.Name, default) != default)
                                        player.Age = PlayerCards.AgeOf(player.Name);
                        }
                        valid = RosterFiles.ApplyActive(valid, db); // planteles importados desde Excel (Ajustes → Plantillas)
                        KitStore.ApplyTo(valid); // equipaciones editadas por el usuario
                        _all = valid.ToArray();
                        _teams = valid.FindAll(t => !t.VintageOnly && !t.IsForeign).ToArray(); // los exclusivos de Fútbol vintage y los de otras ligas van al final del archivo
                        if (_teams.Length < 2)
                        {
                            _teams = _all;
                        }

                        _database = new TeamDatabase { Source = db.Source, Updated = db.Updated, Notes = db.Notes, Teams = valid.FindAll(t => !t.VintageOnly).ToArray(), Rivalries = db.Rivalries ?? Array.Empty<RivalryDefinition>(), FreeAgents = db.FreeAgents ?? Array.Empty<PlayerDefinition>() };
                        return;
                    }

                    LoadError = "el archivo de equipos no tiene al menos dos equipos válidos" + (LoadError == null ? string.Empty : " (" + LoadError + ")");
                }
                catch (Exception e)
                {
                    LoadError = e.Message;
                    Debug.LogException(e);
                }
            }
            else
            {
                LoadError = "no se encontró Resources/teams.json";
            }

            _teams = new[] { Fictional("Halcones del Sur", "#C62828", "Possession"), Fictional("Real Montaña", "#F5F5F5", "Defensive") };
            _all = _teams;
        }

        /// <summary>
        /// Suma clubes de otros países con plantel real: los rivales de las copas (<c>Resources/continental.json</c>) y los de las ligas vivas
        /// (<c>Resources/leagues.json</c>). Sin el archivo, los de las copas usan un plantel genérico y las ligas no aparecen.
        /// </summary>
        private static void AddForeign(List<TeamDefinition> valid, string resource)
        {
            TextAsset asset = Resources.Load<TextAsset>(resource);
            if (asset == null)
            {
                return;
            }

            try
            {
                TeamDatabase db = JsonUtility.FromJson<TeamDatabase>(asset.text);
                foreach (TeamDefinition team in db?.Teams ?? Array.Empty<TeamDefinition>())
                {
                    if (team.IsForeign && TeamBuilder.Validate(team) == null && !valid.Exists(t => string.Equals(t.Name, team.Name, StringComparison.OrdinalIgnoreCase)))
                    {
                        valid.Add(team);
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("Football: no se pudieron leer los clubes de otros países: " + e.Message);
            }
        }

        private static TeamDefinition Fictional(string name, string color, string style)
        {
            string[] positions = { "POR", "LI", "DFC", "DFC", "LD", "MI", "MC", "MC", "MD", "DC", "DC", "POR", "DFC", "MC", "DC" };
            var players = new PlayerDefinition[positions.Length];
            for (int i = 0; i < players.Length; i++)
            {
                players[i] = new PlayerDefinition { Name = name + " " + (i + 1), ShortName = "Jugador " + (i + 1), Position = positions[i], Rating = 64 };
            }

            return new TeamDefinition
            {
                Name = name,
                ShortName = name.Substring(0, 3).ToUpperInvariant(),
                Style = style,
                Formation = "4-4-2",
                Home = new KitDefinition { Shirt = color, Shorts = "#FFFFFF", Socks = color },
                Away = new KitDefinition { Shirt = "#202020", Shorts = "#202020", Socks = "#202020" },
                Players = players
            };
        }
    }
}
