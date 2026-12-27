using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Football.Core.Common;
using Football.Core.Data;
using Football.Core.Domain;
using Football.Core.MatchCore;

namespace Football.Core.Career
{
    /// <summary>Clubes que no juegan las ligas de la partida pero venden jugadores (vive en <c>career.json</c>): cómo cambian sus planteles con los años.</summary>
    [Serializable]
    public sealed class OutsideMarketConfig
    {
        /// <summary>Años de contrato con los que arranca un jugador (mínimo y máximo).</summary>
        public int[] ContractYears = { 1, 4 };
        /// <summary>Años que suma cada renovación con su club.</summary>
        public int RenewalYears = 3;
        /// <summary>Edad hasta la que un jugador crece y puntos de media que gana por año, sin pasar de su potencial.</summary>
        public int PeakAge = 25;
        /// <summary>Puntos de media por año de crecimiento.</summary>
        public float GrowthPerYear = 1.8f;
        /// <summary>Edad desde la que baja.</summary>
        public int DeclineAge = 31;
        /// <summary>Puntos de media que pierde por año desde <see cref="DeclineAge"/>.</summary>
        public float DeclinePerYear = 1.3f;
        /// <summary>Edad de retiro de un jugador de campo.</summary>
        public int RetireAge = 37;
        /// <summary>Edad de retiro de un arquero.</summary>
        public int KeeperRetireAge = 40;
        /// <summary>Edad (mínima y máxima) del juvenil que ocupa el lugar de un retirado.</summary>
        public int[] NewcomerAge = { 17, 20 };
        /// <summary>Cuánto por debajo del nivel del club empieza ese juvenil.</summary>
        public int NewcomerGap = 8;
        /// <summary>Hasta cuántos puntos por encima del nivel del club puede llegar su potencial.</summary>
        public int NewcomerPotential = 10;
        /// <summary>Edad (mínima y máxima) del refuerzo que reemplaza a un jugador vendido, la temporada siguiente.</summary>
        public int[] ReplacementAge = { 22, 27 };
        /// <summary>Diferencia máxima de media de un jugador nuevo con lo que se espera de él.</summary>
        public int RatingSpread = 3;
        /// <summary>Edad mínima de un titular del club cuya edad no está en el archivo: la estimada, si da menos, se corre hacia arriba.</summary>
        public int RegularAge = 23;
        /// <summary>Hasta cuántos puntos por encima del nivel del club que lo quiere puede estar un jugador de otro país para aceptar venir.</summary>
        public float StepDownGap = 3f;
        /// <summary>Edad desde la que un jugador de otro país acepta bajar de nivel, y cuánto más por cada año.</summary>
        public int StepDownAge = 30;
        /// <summary>Puntos de media más por cada año desde <see cref="StepDownAge"/>.</summary>
        public float StepDownPerYear = 1f;
        /// <summary>Puntos de media más para el que vuelve a su país.</summary>
        public float StepDownHome = 3f;
    }

    /// <summary>Un club de afuera de las ligas de la partida, con plantel propio en el mercado.</summary>
    public sealed class OutsideClub
    {
        /// <summary>Datos para mostrarlo (identificador negativo).</summary>
        public Club Club;
        /// <summary>Equipo del archivo.</summary>
        public TeamDefinition Team;
        /// <summary>Copa continental que juega: 0 Libertadores, 1 Sudamericana, −1 ninguna.</summary>
        public int Cup;
        /// <summary>Es argentino: juega el Nacional B.</summary>
        public bool Argentine;
        /// <summary>Lugar que reserva identificadores para sus jugadores.</summary>
        internal int Slot;
        /// <summary>Media de sus mejores jugadores en el archivo.</summary>
        internal float Level;
    }

    /// <summary>
    /// Planteles de los clubes que no juegan las ligas de la partida (los de las copas y el Nacional B cuando la partida es solo de Primera). No se guardan ni
    /// se simulan: cada jugador sale del archivo de equipos y de la temporada, siempre igual, con los años que pasaron (crece, baja, se retira y lo reemplaza
    /// un juvenil). Solo entra en la partida el que el usuario sigue, ojea o ficha, y se guarda quién se fue para que no aparezca dos veces.
    /// </summary>
    public sealed class OutsideMarket
    {
        /// <summary>Primer identificador de jugador reservado para estos clubes.</summary>
        public const int FirstPlayerId = 10_000_000;
        /// <summary>Primer identificador de club (hacia abajo).</summary>
        public const int FirstClubId = -1000;
        private const int Slots = 40_000, IdsPerClub = 1000, IdsPerGeneration = 100, MaxGenerations = IdsPerClub / IdsPerGeneration, LevelSample = 14;
        private const int MinRating = 35, MaxRating = 95;

        private sealed class Departure
        {
            public int PlayerId;
            public string Name;
            public int Season;
        }

        private readonly OutsideMarketConfig _cfg;
        private readonly CareerConfig _career;
        private readonly Func<PlayerDefinition, int, int, DateTime, Player> _create;
        private readonly int _baseSeason;
        private readonly DateTime _start;
        private readonly List<OutsideClub> _clubs = new List<OutsideClub>();
        private readonly Dictionary<int, OutsideClub> _byId = new Dictionary<int, OutsideClub>();
        private readonly Dictionary<int, Departure> _left = new Dictionary<int, Departure>();
        private readonly Dictionary<int, List<Player>> _squads = new Dictionary<int, List<Player>>();
        private int _squadSeason = int.MinValue;

        /// <summary>Cambia cada vez que alguien se va o vuelve: lo que se calculó con los planteles de antes ya no sirve.</summary>
        public int Version { get; private set; }

        /// <summary>Clubes, por nombre.</summary>
        public IReadOnlyList<OutsideClub> Clubs => _clubs;

        /// <summary>Arma el mercado de afuera.</summary>
        /// <param name="teams">Clubes que no están en las ligas de la partida.</param>
        /// <param name="career">Parámetros de la carrera.</param>
        /// <param name="baseSeason">Temporada en la que empezó la partida (a la que corresponden las edades y medias del archivo).</param>
        /// <param name="start">Primer día de esa temporada.</param>
        /// <param name="fixedIds">Identificadores ya usados por una partida guardada, por nombre de club.</param>
        /// <param name="create">Crea el jugador con contrato a partir de su ficha, su identificador, su club y el día en que tiene la edad de la ficha.</param>
        public OutsideMarket(IEnumerable<TeamDefinition> teams, CareerConfig career, int baseSeason, DateTime start, IReadOnlyDictionary<string, int> fixedIds,
            Func<PlayerDefinition, int, int, DateTime, Player> create)
        {
            _career = career ?? throw new ArgumentNullException(nameof(career));
            _cfg = career.Outside;
            _create = create ?? throw new ArgumentNullException(nameof(create));
            _baseSeason = baseSeason;
            _start = start;
            var used = new HashSet<int>(fixedIds.Values.Select(SlotOf));
            foreach (TeamDefinition t in teams.OrderBy(t => t.Name, StringComparer.Ordinal))
            {
                int slot = fixedIds.TryGetValue(t.Name, out int saved) ? SlotOf(saved) : FreeSlot(t.Name, used);
                string country = t.IsForeign ? t.League.Trim() : TeamDefinition.ArgentineLeague;
                var club = new OutsideClub
                {
                    Team = t, Slot = slot, Cup = t.IsForeign ? t.CupIndex : -1, Argentine = !t.IsForeign, Level = LevelOf(t),
                    Club = new Club
                    {
                        Id = FirstClubId - slot, Name = t.Name, ShortName = t.ShortName ?? t.Name, Country = country, Division = t.IsForeign ? 1 : 2,
                        PrimaryColor = t.Home?.Shirt, SecondaryColor = t.Home?.Secondary
                    }
                };
                _clubs.Add(club);
                _byId[club.Club.Id] = club;
            }
        }

        /// <summary>El identificador es de un jugador que salió de estos clubes.</summary>
        /// <param name="playerId">Jugador.</param>
        public static bool Owns(int playerId) => playerId >= FirstPlayerId;

        /// <summary>El identificador es de uno de estos clubes.</summary>
        /// <param name="clubId">Club.</param>
        public static bool IsOutsideClub(int clubId) => clubId <= FirstClubId;

        /// <summary>Club por identificador (null si no es de estos).</summary>
        /// <param name="clubId">Club.</param>
        public OutsideClub ClubOf(int clubId) => _byId.TryGetValue(clubId, out OutsideClub c) ? c : null;

        /// <summary>Plantel de un club en una temporada, sin los que ya se fueron.</summary>
        /// <param name="club">Club.</param>
        /// <param name="season">Temporada.</param>
        public IReadOnlyList<Player> SquadOf(OutsideClub club, int season)
        {
            if (season != _squadSeason)
            {
                _squads.Clear();
                _squadSeason = season;
            }

            if (!_squads.TryGetValue(club.Club.Id, out List<Player> squad))
            {
                squad = new List<Player>(club.Team.Players.Length);
                for (int i = 0; i < Math.Min(IdsPerGeneration, club.Team.Players.Length); i++)
                {
                    PlayerDefinition d = OccupantOf(club, i, season, out int id, out int joined);
                    if (d != null)
                    {
                        Player p = _create(d, id, club.Club.Id, _start.AddYears(season - _baseSeason));
                        p.Contract.ExpiresOn = new DateTime(ContractEnd(id, joined, season), 12, 31);
                        squad.Add(p);
                    }
                }

                _squads[club.Club.Id] = squad;
            }

            return squad;
        }

        /// <summary>Jugador por identificador en una temporada (null si ya no está o no es de estos clubes).</summary>
        /// <param name="playerId">Jugador.</param>
        /// <param name="season">Temporada.</param>
        public Player Find(int playerId, int season)
        {
            if (!Owns(playerId))
            {
                return null;
            }

            OutsideClub club = ClubOf(FirstClubId - (playerId - FirstPlayerId) / IdsPerClub);
            return club == null ? null : SquadOf(club, season).FirstOrDefault(p => p.Id == playerId);
        }

        /// <summary>El equipo tal como está en una temporada, para jugar contra él: sin los que se fueron y con los años encima.</summary>
        /// <param name="team">Equipo del archivo.</param>
        /// <param name="season">Temporada.</param>
        /// <returns>El mismo equipo si no es de estos clubes o si con los que quedan no se puede formar.</returns>
        public TeamDefinition TeamIn(TeamDefinition team, int season)
        {
            OutsideClub club = _clubs.Find(c => string.Equals(c.Team.Name, team.Name, StringComparison.OrdinalIgnoreCase));
            if (club == null)
            {
                return team;
            }

            var now = new TeamDefinition
            {
                Name = team.Name, ShortName = team.ShortName, CommonName = team.CommonName, Style = team.Style, Formation = team.Formation, Home = team.Home, Away = team.Away,
                Club = team.Club, VintageOnly = team.VintageOnly, League = team.League, LowerDivision = team.LowerDivision, Cup = team.Cup,
                Players = Enumerable.Range(0, Math.Min(IdsPerGeneration, team.Players.Length)).Select(i => OccupantOf(club, i, season, out _, out _)).Where(d => d != null).ToArray()
            };
            return TeamBuilder.Validate(now) == null ? now : team;
        }

        /// <summary>Un jugador dejó su club: no vuelve a aparecer en él, y la temporada siguiente su lugar lo ocupa un refuerzo.</summary>
        /// <param name="playerId">Jugador.</param>
        /// <param name="name">Nombre completo.</param>
        /// <param name="season">Temporada del pase.</param>
        public void MarkLeft(int playerId, string name, int season)
        {
            if (Owns(playerId))
            {
                _left[playerId] = new Departure { PlayerId = playerId, Name = name, Season = season };
                _squads.Clear();
                Version++;
            }
        }

        /// <summary>Un cedido volvió a su club.</summary>
        /// <param name="playerId">Jugador.</param>
        public void MarkReturned(int playerId)
        {
            if (_left.Remove(playerId))
            {
                _squads.Clear();
                Version++;
            }
        }

        /// <summary>Texto con los que se fueron («jugador|nombre|temporada;…») para guardarlo con la partida.</summary>
        public string Encode() => string.Join(";", _left.Values.OrderBy(d => d.PlayerId).Select(d =>
            d.PlayerId.ToString(CultureInfo.InvariantCulture) + "|" + d.Name.Replace('|', ' ').Replace(';', ' ') + "|" + d.Season.ToString(CultureInfo.InvariantCulture)));

        private static int SlotOf(int clubId) => FirstClubId - clubId;

        private static int FreeSlot(string name, HashSet<int> used)
        {
            int slot = (int)(HashUtil.Fnv1a64("club:" + name) % Slots);
            while (!used.Add(slot))
            {
                slot = (slot + 1) % Slots;
            }

            return slot;
        }

        private static float LevelOf(TeamDefinition t) => (float)t.Players.OrderByDescending(p => p.Rating).Take(LevelSample).Average(p => p.Rating);

        /// <summary>Quién ocupa un lugar del plantel en una temporada: el del archivo o, cuando se fue o se retiró, quien lo reemplazó.</summary>
        private PlayerDefinition OccupantOf(OutsideClub club, int index, int season, out int id, out int joined)
        {
            PlayerDefinition first = club.Team.Players[index], current = WithCredibleAge(club, first);
            int age = current.Age > 0 ? current.Age : PlayerCards.AgeOf(first.Name);
            joined = _baseSeason;
            for (int generation = 0; generation < MaxGenerations; generation++)
            {
                id = FirstPlayerId + club.Slot * IdsPerClub + generation * IdsPerGeneration + index;
                Departure left = DepartureOf(club, id, current.Name);
                int retires = joined + Math.Max(1, (TeamBuilder.ParsePosition(current.Position) == Position.Goalkeeper ? _cfg.KeeperRetireAge : _cfg.RetireAge) - age);
                if (left != null && left.Season < retires)
                {
                    if (season <= left.Season)
                    {
                        return null;
                    }

                    joined = left.Season + 1;
                }
                else if (season < retires)
                {
                    return season == joined && generation == 0 ? current : Aged(current, age, season - joined);
                }
                else
                {
                    joined = retires;
                }

                current = Newcomer(club, first, index, generation + 1, left != null && left.Season < retires);
                age = current.Age;
            }

            id = 0;
            return null;
        }

        // Sin edad en el archivo se estima por el nombre: un titular no puede dar 18 años, así que cuantos menos daba, más se le suman.
        private PlayerDefinition WithCredibleAge(OutsideClub club, PlayerDefinition d)
        {
            int age = d.Age > 0 ? d.Age : PlayerCards.AgeOf(d.Name);
            if (d.Age > 0 || age >= _cfg.RegularAge || d.Rating < club.Level)
            {
                return d;
            }

            return new PlayerDefinition
            {
                Name = d.Name, ShortName = d.ShortName, Number = d.Number, Position = d.Position, Nationality = d.Nationality, Rating = d.Rating, Potential = d.Potential, Attrs = d.Attrs,
                Age = 2 * _cfg.RegularAge - age
            };
        }

        private Departure DepartureOf(OutsideClub club, int id, string name)
        {
            foreach (Departure d in _left.Values) // por nombre además de por identificador: si una actualización del archivo corre los lugares, el que se fue no vuelve
            {
                if ((d.PlayerId - FirstPlayerId) / IdsPerClub == club.Slot && (d.PlayerId == id || string.Equals(d.Name, name, StringComparison.OrdinalIgnoreCase)))
                {
                    return d;
                }
            }

            return null;
        }

        private PlayerDefinition Aged(PlayerDefinition d, int age, int years)
        {
            int potential = d.Potential > 0 ? d.Potential : d.Rating + Math.Max(0, _career.PotentialGrowthAge - age) * _career.PotentialPerYoungYear;
            int now = age + years;
            float grown = Math.Min(d.Rating + _cfg.GrowthPerYear * Math.Max(0, Math.Min(now, _cfg.PeakAge) - age), Math.Max(d.Rating, potential));
            float rating = grown - _cfg.DeclinePerYear * Math.Max(0, now - Math.Max(age, _cfg.DeclineAge));
            return new PlayerDefinition
            {
                Name = d.Name, ShortName = d.ShortName, Number = d.Number, Position = d.Position, Nationality = d.Nationality, Age = now, Potential = potential,
                Rating = Clamp(rating), Attrs = years == 0 ? d.Attrs : string.Empty
            };
        }

        /// <summary>Quien ocupa el lugar que quedó libre: un refuerzo del nivel del club (si vendieron al anterior) o un juvenil (si se retiró).</summary>
        private PlayerDefinition Newcomer(OutsideClub club, PlayerDefinition first, int index, int generation, bool signed)
        {
            var rng = new SeededRandom(HashUtil.Fnv1a64("relevo:" + club.Team.Name + ":" + index.ToString(CultureInfo.InvariantCulture) + ":" + generation.ToString(CultureInfo.InvariantCulture)));
            int[] ages = signed ? _cfg.ReplacementAge : _cfg.NewcomerAge;
            int age = rng.NextInt(ages[0], ages[1] + 1), spread = rng.NextInt(-_cfg.RatingSpread, _cfg.RatingSpread + 1);
            int rating = Clamp(club.Level + spread - (signed ? 0 : _cfg.NewcomerGap));
            int potential = signed ? rating + Math.Max(0, _career.PotentialGrowthAge - age) * _career.PotentialPerYoungYear
                : Clamp(club.Level + rng.NextInt(0, _cfg.NewcomerPotential + 1));
            return new PlayerDefinition
            {
                Name = NewName(club, rng), Number = first.Number, Position = first.Position, Nationality = first.Nationality, Age = age, Rating = rating, Potential = potential
            };
        }

        /// <summary>Nombre con el nombre de pila de un compañero y el apellido de otro: suena al país del club y no es el de nadie del plantel.</summary>
        private static string NewName(OutsideClub club, IRandom rng)
        {
            string[] full = club.Team.Players.Select(p => p.Name.Trim()).Where(n => n.IndexOf(' ') > 0).ToArray();
            if (full.Length < 2)
            {
                return club.Team.Players[rng.NextInt(0, club.Team.Players.Length)].Name + " Jr.";
            }

            const int attempts = 6;
            string name = null;
            for (int i = 0; i < attempts; i++)
            {
                string first = full[rng.NextInt(0, full.Length)], last = full[rng.NextInt(0, full.Length)];
                name = first.Substring(0, first.IndexOf(' ')) + last.Substring(last.IndexOf(' '));
                if (Array.IndexOf(full, name) < 0)
                {
                    return name;
                }
            }

            return name + " Jr.";
        }

        private int ContractEnd(int id, int joined, int season)
        {
            int year = joined + new SeededRandom(HashUtil.Fnv1a64("contrato:" + id.ToString(CultureInfo.InvariantCulture))).NextInt(_cfg.ContractYears[0], _cfg.ContractYears[1] + 1) - 1;
            while (year < season)
            {
                year += Math.Max(1, _cfg.RenewalYears); // renovó con su club
            }

            return year;
        }

        private static int Clamp(float rating) => (int)Math.Round(Math.Max(MinRating, Math.Min(MaxRating, rating)));

        /// <summary>Recupera los que se fueron de una partida guardada.</summary>
        /// <param name="records">Registros de <see cref="Encode"/> ya separados.</param>
        public void Restore(IEnumerable<string[]> records)
        {
            _left.Clear();
            _squads.Clear();
            foreach (string[] f in records)
            {
                int id = int.Parse(f[0], CultureInfo.InvariantCulture);
                _left[id] = new Departure { PlayerId = id, Name = f[1], Season = int.Parse(f[2], CultureInfo.InvariantCulture) };
            }
        }
    }
}
