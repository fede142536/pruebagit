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
            if (_friendlyRatings == null)
            {
                _friendlyRatings = new float[FriendlyTeams.Length];
                for (int i = 0; i < _friendlyRatings.Length; i++)
                {
                    _friendlyRatings[i] = TeamBuilder.LineupRating(FriendlyTeams[i]);
                }
            }

            return _friendlyRatings[index];
        }

        /// <summary>Índice de club para la carrera y el torneo a partir de uno de amistoso (si es un club solo de amistosos, el primero).</summary>
        public static int CareerIndex(int friendlyIndex) => friendlyIndex >= 0 && friendlyIndex < ClassicCount ? friendlyIndex : 0;

        /// <summary>Media del once de cualquier club de <see cref="AllTeams"/>.</summary>
        /// <param name="index">Índice en <see cref="AllTeams"/>.</param>
        public static float RatingAll(int index)
        {
            if (_allRatings == null)
            {
                _allRatings = new float[AllTeams.Length];
                for (int i = 0; i < _allRatings.Length; i++)
                {
                    _allRatings[i] = TeamBuilder.LineupRating(AllTeams[i]);
                }
            }

            return _allRatings[index];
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
            if (_ratings == null)
            {
                _ratings = new float[Teams.Length];
                for (int i = 0; i < _ratings.Length; i++)
                {
                    _ratings[i] = TeamBuilder.LineupRating(Teams[i]);
                }
            }

            return _ratings[index];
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
