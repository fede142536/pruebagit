using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Competitions;
using Football.Core.Data;
using Football.Core.Domain;
using Football.Core.MatchCore;

namespace Football.Core.Career
{
    /// <summary>Una edición terminada de una liga de otro país.</summary>
    public sealed class WorldTitle
    {
        /// <summary>Liga (<see cref="WorldLeagueRules.Id"/>).</summary>
        public string League;
        /// <summary>Año en que empezó.</summary>
        public int Season;
        /// <summary>Campeón.</summary>
        public string Champion;
        /// <summary>Goleador (vacío si no hubo).</summary>
        public string Scorer;
        /// <summary>Club del goleador.</summary>
        public string ScorerClub;
        /// <summary>Goles del goleador.</summary>
        public int Goals;
    }

    // Ligas de otros países que se juegan solas mientras corre la carrera (D-314): tabla, goleadores y campeones. Los clubes y sus jugadores salen del archivo de
    // equipos (OutsideMarket), así que si el usuario compra al goleador del Brasileirão, ese club lo siente. Se guardan como texto en OperationsState.Blobs.
    public sealed partial class CareerSession
    {
        private const string WorldKey = "world.leagues", WorldTitlesKey = "world.titles", WorldCupsKey = "world.cups";
        private const int WorldTitleFields = 6, WorldCupFields = 3;

        // Quiénes entraron a las copas de una temporada por su puesto en la liga, del primero al último.
        private sealed class Qualified
        {
            public int Season;
            public List<string> Clubs;
        }

        private readonly List<WorldLeague> _world = new List<WorldLeague>();
        private readonly List<WorldTitle> _worldTitles = new List<WorldTitle>();
        private readonly Dictionary<string, WorldSquad> _worldSquads = new Dictionary<string, WorldSquad>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Qualified> _worldQualified = new Dictionary<string, Qualified>(); // por liga
        private (int Season, int Version) _worldSquadsOf;

        /// <summary>Ligas de otros países, en el orden de la configuración (vacío en el modo Torneo o sin el archivo de equipos).</summary>
        public IReadOnlyList<WorldLeague> WorldLeagues => _world;

        /// <summary>Campeones de las ediciones terminadas durante la partida, de la más nueva a la más vieja.</summary>
        /// <param name="league">Liga.</param>
        public List<WorldTitle> WorldTitles(string league) => _worldTitles.Where(t => t.League == league).OrderByDescending(t => t.Season).ToList();

        /// <summary>Club de una liga de otro país, por su nombre (null si no está en el archivo de equipos).</summary>
        /// <param name="name">Nombre.</param>
        public Club WorldClub(string name) => OutsideByName(name)?.Club;

        private OutsideClub OutsideByName(string name) => _outside?.Clubs.FirstOrDefault(c => string.Equals(c.Team.Name, name, StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// Pone las ligas al día al empezar o cargar una partida: arma las que faltan con los clubes de hoy del archivo y juega de golpe lo que ya debería estar jugado.
        /// Las que terminaron siguen a la vista hasta que empieza la edición siguiente.
        /// </summary>
        private void StartWorld()
        {
            if (_outside == null)
            {
                return;
            }

            foreach (WorldLeagueRules rules in _cfg.Career.World.Leagues)
            {
                if (_world.All(l => l.Rules.Id != rules.Id))
                {
                    OpenWorldLeague(rules, SeasonAt(rules));
                }
            }

            TickWorld(false);
        }

        // La edición que se está jugando hoy o, entre una y otra, la que viene.
        private int SeasonAt(WorldLeagueRules rules)
        {
            int season = Data.Today.Year - 1, clubs = WorldClubsOf(rules).Count;
            while (WorldLeague.EndOf(rules, season, clubs, _cfg.Career.World) < Data.Today)
            {
                season++;
            }

            return season;
        }

        private List<string> WorldClubsOf(WorldLeagueRules rules) =>
            _outside.Clubs.Where(c => !c.Argentine && !c.Team.LowerDivision && string.Equals(c.Club.Country, rules.Country, StringComparison.OrdinalIgnoreCase)).Select(c => c.Team.Name).ToList();

        private void OpenWorldLeague(WorldLeagueRules rules, int season)
        {
            List<string> clubs = WorldClubsOf(rules);
            if (clubs.Count < 2)
            {
                return;
            }

            _world.RemoveAll(l => l.Rules.Id == rules.Id);
            _world.Add(new WorldLeague(rules, season, clubs, _cfg.Career.World, WorldSeed));
            _world.Sort((a, b) => Array.IndexOf(_cfg.Career.World.Leagues, a.Rules).CompareTo(Array.IndexOf(_cfg.Career.World.Leagues, b.Rules)));
        }

        private ulong WorldSeed => Mix(0);

        /// <summary>Juega los partidos de hoy (y los atrasados) de todas las ligas, y abre la edición nueva de las que terminaron.</summary>
        /// <param name="announce">Se avisan los campeones (al ponerse al día, no).</param>
        private void TickWorld(bool announce)
        {
            foreach (WorldLeague league in _world.ToList())
            {
                if (league.Finished && WorldLeague.StartOf(league.Rules, league.Season + 1) <= Data.Today)
                {
                    OpenWorldLeague(league.Rules, league.Season + 1);
                }
            }

            foreach (WorldLeague league in _world)
            {
                PlayWorld(league, Data.Today, announce);
            }
        }

        private void PlayWorld(WorldLeague league, DateTime until, bool announce)
        {
            if (league.PlayUntil(until, WorldSquadOf) > 0 && league.Finished)
            {
                CloseWorldLeague(league, announce);
            }
        }

        private void CloseWorldLeague(WorldLeague league, bool announce)
        {
            IReadOnlyList<Standing> table = league.Table();
            WorldScorer best = league.TopScorers(1).FirstOrDefault();
            var title = new WorldTitle
            {
                League = league.Rules.Id, Season = league.Season, Champion = league.Clubs[table[0].ClubId], Scorer = best?.Name ?? string.Empty,
                ScorerClub = best == null ? string.Empty : league.Clubs[best.Club], Goals = best?.Goals ?? 0
            };
            _worldTitles.Add(title);
            foreach (WorldTitle old in WorldTitles(title.League).Skip(_cfg.Career.World.TitlesKept))
            {
                _worldTitles.Remove(old);
            }

            if (league.Rules.LibertadoresSpots + league.Rules.SudamericanaSpots > 0)
            {
                _worldQualified[title.League] = new Qualified
                {
                    Season = league.Season + 1, Clubs = table.Take(league.Rules.LibertadoresSpots + league.Rules.SudamericanaSpots).Select(s => league.Clubs[s.ClubId]).ToList()
                };
            }

            if (announce)
            {
                _inbox.Post("news.world_champion", title.Champion, league.Rules.Name, title.Scorer, title.ScorerClub, Num(title.Goals));
            }
        }

        // ------------------------------------------------------------------ cupos para las copas

        /// <summary>
        /// Antes del sorteo de las copas: las ligas que dan cupos terminan su edición del año anterior, si todavía le quedaban fechas.
        /// </summary>
        private void FinishWorldQualifiers()
        {
            foreach (WorldLeague league in _world.Where(l => l.Rules.LibertadoresSpots > 0 && l.Season < Data.Season && !l.Finished).ToList())
            {
                PlayWorld(league, league.End, true);
            }
        }

        /// <summary>
        /// Copa continental que juega un club de otra liga esta temporada: la que se ganó en la tabla de su liga o, si esa liga todavía no terminó ninguna edición en la
        /// partida (o no se juega), la que trae el archivo de equipos.
        /// </summary>
        /// <param name="team">Club.</param>
        /// <returns>0 Libertadores, 1 Sudamericana, −1 ninguna.</returns>
        private int WorldCupIndex(TeamDefinition team)
        {
            WorldLeagueRules rules = WorldRulesOf(team);
            if (rules == null || !_worldQualified.TryGetValue(rules.Id, out Qualified q) || q.Season > Data.Season)
            {
                return team.CupIndex;
            }

            int place = q.Clubs.FindIndex(c => string.Equals(c, team.Name, StringComparison.OrdinalIgnoreCase));
            return place < 0 ? -1 : place < rules.LibertadoresSpots ? 0 : 1;
        }

        private WorldLeagueRules WorldRulesOf(TeamDefinition team) =>
            Array.Find(_cfg.Career.World.Leagues, l => string.Equals(l.Country, team.League?.Trim(), StringComparison.OrdinalIgnoreCase));

        private static bool PlaysIn(TeamDefinition team, string country) =>
            team.IsForeign && !team.LowerDivision && string.Equals(country.Trim(), team.League.Trim(), StringComparison.OrdinalIgnoreCase);

        /// <summary>En un Torneo con los clubes de otro país, los datos de esa liga; null en la argentina (la carrera siempre lo es).</summary>
        private WorldLeagueRules AbroadRules => !Data.TournamentOnly || Data.Clubs.Count == 0 ? null
            : Array.Find(_cfg.Career.World.Leagues, l => string.Equals(l.Country, Data.Clubs[0].Country, StringComparison.OrdinalIgnoreCase));

        private bool GivesCupSpots(TeamDefinition team) => WorldRulesOf(team)?.LibertadoresSpots > 0;

        private int CupOf(OutsideClub club) => club.Argentine ? -1 : WorldCupIndex(club.Team);

        // ------------------------------------------------------------------ planteles

        /// <summary>Fuerza y goleadores de un club con su plantel de hoy (sin los que se vendieron y con los años que pasaron); se recalculan solo si algo cambió.</summary>
        private WorldSquad WorldSquadOf(string name)
        {
            (int, int) now = (Data.Season, _outside.Version);
            if (_worldSquadsOf != now)
            {
                _worldSquads.Clear();
                _worldSquadsOf = now;
            }

            if (!_worldSquads.TryGetValue(name, out WorldSquad squad))
            {
                squad = BuildWorldSquad(OutsideByName(name)?.Team);
                _worldSquads[name] = squad;
            }

            return squad;
        }

        private WorldSquad BuildWorldSquad(TeamDefinition team)
        {
            WorldLeaguesConfig cfg = _cfg.Career.World;
            if (team == null)
            {
                return new WorldSquad { Strength = cfg.UnknownStrength };
            }

            PlayerDefinition[] players = _outside.TeamIn(team, Data.Season).Players;
            var squad = new WorldSquad { Strength = (float)players.OrderByDescending(p => p.Rating).Take(cfg.StrengthSample).Average(p => p.Rating) };
            var names = new List<string>();
            var cumulative = new List<float>();
            float total = 0f;
            foreach (PlayerDefinition p in players)
            {
                float weight = cfg.ScorerWeights[(int)TeamBuilder.ParsePosition(p.Position)];
                if (weight > 0f)
                {
                    total += weight * (float)Math.Exp(cfg.ScorerRatingFactor * (p.Rating - squad.Strength));
                    names.Add(Clean(p.Name));
                    cumulative.Add(total);
                }
            }

            squad.Names = names.ToArray();
            squad.Cumulative = cumulative.ToArray();
            return squad;
        }

        internal void TestLeaves(Player p) => _outside.MarkLeft(p.Id, FullName(p), Data.Season);

        internal void TestFinishWorld() => _world.ForEach(l => PlayWorld(l, l.End, false));

        // ------------------------------------------------------------------ guardado

        private void SyncWorld()
        {
            Data.Ops.Blobs[WorldKey] = string.Join(";", _world.Select(l => l.Encode()));
            Data.Ops.Blobs[WorldTitlesKey] = string.Join(";", _worldTitles.Select(t =>
                string.Join("|", t.League, t.Season.ToString(Inv), Clean(t.Champion), Clean(t.Scorer), Clean(t.ScorerClub), t.Goals.ToString(Inv))));
            Data.Ops.Blobs[WorldCupsKey] = string.Join(";", _worldQualified.Select(q => string.Join("|", q.Key, q.Value.Season.ToString(Inv), string.Join(",", q.Value.Clubs))));
        }

        private void RestoreWorld()
        {
            foreach (string[] f in Records(WorldKey, WorldLeague.Fields))
            {
                Safely(() =>
                {
                    WorldLeague league = WorldLeague.Decode(f, _cfg.Career.World, WorldSeed);
                    if (league != null)
                    {
                        _world.Add(league);
                    }
                });
            }

            foreach (string[] f in Records(WorldTitlesKey, WorldTitleFields))
            {
                _worldTitles.Add(new WorldTitle { League = f[0], Season = int.Parse(f[1], Inv), Champion = f[2], Scorer = f[3], ScorerClub = f[4], Goals = int.Parse(f[5], Inv) });
            }

            foreach (string[] f in Records(WorldCupsKey, WorldCupFields))
            {
                _worldQualified[f[0]] = new Qualified { Season = int.Parse(f[1], Inv), Clubs = f[2].Split(',').ToList() };
            }
        }
    }
}
