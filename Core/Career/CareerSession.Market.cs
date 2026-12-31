using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Competitions;
using Football.Core.Data;
using Football.Core.Domain;
using Football.Core.MatchCore;

namespace Football.Core.Career
{
    /// <summary>Tipo de liga por la que se filtra el mercado.</summary>
    public enum MarketLeagueKind
    {
        /// <summary>Todas.</summary>
        All,
        /// <summary>Primera División argentina.</summary>
        FirstDivision,
        /// <summary>Nacional B.</summary>
        SecondDivision,
        /// <summary>Clubes de la Copa Libertadores.</summary>
        Libertadores,
        /// <summary>Clubes de la Copa Sudamericana.</summary>
        Sudamericana,
        /// <summary>Clubes de un país.</summary>
        Country
    }

    /// <summary>Liga o copa por la que se puede filtrar el mercado.</summary>
    public readonly struct MarketLeague : IEquatable<MarketLeague>
    {
        /// <summary>Tipo.</summary>
        public readonly MarketLeagueKind Kind;
        /// <summary>País (solo con <see cref="MarketLeagueKind.Country"/>).</summary>
        public readonly string Country;

        /// <summary>Crea la liga.</summary>
        /// <param name="kind">Tipo.</param>
        /// <param name="country">País, si es por país.</param>
        public MarketLeague(MarketLeagueKind kind, string country = null)
        {
            Kind = kind;
            Country = kind == MarketLeagueKind.Country ? country : null;
        }

        /// <inheritdoc />
        public bool Equals(MarketLeague other) => Kind == other.Kind && Country == other.Country;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is MarketLeague other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => (int)Kind * 397 ^ (Country?.GetHashCode() ?? 0);
    }

    /// <summary>Qué jugadores se buscan en el mercado.</summary>
    public sealed class MarketQuery
    {
        /// <summary>Liga o copa (todas por defecto).</summary>
        public MarketLeague League;
        /// <summary>Club (0 = todos los de la liga).</summary>
        public int ClubId;
        /// <summary>Puesto (null = cualquiera).</summary>
        public Position? Position;
        /// <summary>Edad mínima.</summary>
        public int MinAge = 15;
        /// <summary>Edad máxima.</summary>
        public int MaxAge = 45;
        /// <summary>Media visible mínima.</summary>
        public int MinRating = 1;
        /// <summary>Media visible máxima.</summary>
        public int MaxRating = 99;
        /// <summary>Valor de mercado máximo.</summary>
        public long MaxValue = long.MaxValue;
        /// <summary>Texto en el nombre o el apellido (sin importar mayúsculas ni tildes); vacío = todos.</summary>
        public string Name;
        /// <summary>Solo jugadores libres (sin club).</summary>
        public bool FreeAgentsOnly;
        /// <summary>Nacionalidad en el plantel, o vacío para todas.</summary>
        public string Nationality;
        /// <summary>El club está dispuesto a vender al jugador.</summary>
        public bool TransferableOnly;
        /// <summary>El club está dispuesto a ceder al jugador.</summary>
        public bool LoanableOnly;
    }

    // Búsqueda en el mercado: primero por liga y club, después por puesto, edad y media (D-259).
    public sealed partial class CareerSession
    {
        /// <summary>Ligas y copas con clubes para buscar, en el orden en que se ofrecen.</summary>
        public List<MarketLeague> MarketLeagues()
        {
            var list = new List<MarketLeague> { new MarketLeague(MarketLeagueKind.All) };
            foreach (MarketLeagueKind kind in new[] { MarketLeagueKind.FirstDivision, MarketLeagueKind.SecondDivision, MarketLeagueKind.Libertadores, MarketLeagueKind.Sudamericana })
            {
                var league = new MarketLeague(kind);
                if (MarketClubs(league).Count > 0)
                {
                    list.Add(league);
                }
            }

            if (_outside != null)
            {
                list.AddRange(_outside.Clubs.Where(c => !c.Argentine).Select(c => c.Club.Country).Distinct().OrderBy(c => c, StringComparer.Ordinal).Select(c => new MarketLeague(MarketLeagueKind.Country, c)));
            }

            return list;
        }

        /// <summary>Clubes de una liga con jugadores para fichar (sin el del usuario), por nombre.</summary>
        /// <param name="league">Liga.</param>
        public List<Club> MarketClubs(MarketLeague league)
        {
            ContinentalSlots slots = Continental(Data.Season);
            bool Inside(Club c)
            {
                switch (league.Kind)
                {
                    case MarketLeagueKind.All: return true;
                    case MarketLeagueKind.FirstDivision: return c.Division == 1;
                    case MarketLeagueKind.SecondDivision: return c.Division == 2;
                    case MarketLeagueKind.Libertadores: return slots.Libertadores.Contains(c.Id);
                    case MarketLeagueKind.Sudamericana: return slots.Sudamericana.Contains(c.Id);
                    default: return false;
                }
            }

            bool Outside(OutsideClub c)
            {
                switch (league.Kind)
                {
                    case MarketLeagueKind.All: return true;
                    case MarketLeagueKind.FirstDivision: return false;
                    case MarketLeagueKind.SecondDivision: return c.Argentine;
                    case MarketLeagueKind.Libertadores: return CupOf(c) == 0;
                    case MarketLeagueKind.Sudamericana: return CupOf(c) == 1;
                    default: return !c.Argentine && c.Club.Country == league.Country;
                }
            }

            List<Club> clubs = Data.Clubs.Where(c => c.Id != Data.UserClubId && Inside(c)).ToList();
            if (_outside != null)
            {
                clubs.AddRange(_outside.Clubs.Where(Outside).Select(c => c.Club));
            }

            return clubs.OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        /// <summary>Jugadores ajenos (y libres) que cumplen la búsqueda, de mayor a menor media visible.</summary>
        /// <param name="q">Búsqueda.</param>
        public List<Player> Search(MarketQuery q)
        {
            string needle = Normalize(q.Name);
            return MarketPlayers(q)
                .Where(p => string.IsNullOrEmpty(q.Nationality) || string.Equals(p.Nationality, q.Nationality, StringComparison.OrdinalIgnoreCase))
                .Where(p => MatchesMarketAvailability(p, q))
                .Where(p => !q.Position.HasValue || p.Position == q.Position.Value)
                .Where(p => needle.Length == 0 || Normalize(p.FirstName + " " + p.LastName).Contains(needle))
                .Where(p => p.AgeOn(Data.Today) >= q.MinAge && p.AgeOn(Data.Today) <= q.MaxAge)
                .Select(p => (Player: p, Rating: VisibleRating(p)))
                .Where(x => x.Rating >= q.MinRating && x.Rating <= q.MaxRating && (q.MaxValue == long.MaxValue || _market.Value(x.Player, Data.Today) <= q.MaxValue))
                .OrderByDescending(x => x.Rating).Select(x => x.Player).ToList();
        }

        /// <summary>
        /// Búsqueda de jugadores ajenos por puesto, edad y media visible (la que ven los ojeadores: el centro del rango), en todas las ligas.
        /// </summary>
        /// <param name="position">Puesto (null = cualquiera).</param>
        /// <param name="minAge">Edad mínima.</param>
        /// <param name="maxAge">Edad máxima.</param>
        /// <param name="minRating">Media visible mínima.</param>
        /// <param name="maxRating">Media visible máxima.</param>
        /// <param name="maxValue">Valor de mercado máximo.</param>
        /// <param name="name">Texto a buscar en el nombre o el apellido (sin importar mayúsculas ni tildes); vacío = todos.</param>
        public List<Player> Search(Position? position, int minAge, int maxAge, int minRating, int maxRating, long maxValue, string name = null) =>
            Search(new MarketQuery { Position = position, MinAge = minAge, MaxAge = maxAge, MinRating = minRating, MaxRating = maxRating, MaxValue = maxValue, Name = name });

        private bool MatchesMarketAvailability(Player p, MarketQuery q)
        {
            if (!q.TransferableOnly && !q.LoanableOnly) return true;
            var listing = MarketListingOf(p);
            return listing != null && (!q.TransferableOnly || listing.ForSale) && (!q.LoanableOnly || listing.ForLoan);
        }

        /// <summary>Disponibilidad publicada por un club ajeno. Sus listados se renuevan por mes de carrera.</summary>
        public TransferListing MarketListingOf(Player p)
        {
            if (!(p.ClubId > 0) || p.ClubId == Data.UserClubId || p.Contract == null ||
                LoanOf(p.Id) != null || AgreedDealOf(p.Id) != null) return null;
            if (ListingOf(p.Id) is TransferListing listed) return listed;

            int age = p.AgeOn(Data.Today);
            uint key = unchecked((uint)(p.Id * 397 ^ Data.Seed ^ (Data.Today.Year * 12 + Data.Today.Month) * 7103));
            key ^= key >> 16;
            key = unchecked(key * 0x7feb352du);
            key ^= key >> 15;
            bool sale = key % 100 < (age >= 28 ? 15u : 8u);
            bool loan = (key >> 8) % 100 < (age <= 23 ? 25u : 4u);
            return sale || loan ? new TransferListing { PlayerId = p.Id, ForSale = sale, ForLoan = loan, AskingPrice = sale ? SuggestedAsk(p) : 0 } : null;
        }

        /// <summary>Nacionalidades de los jugadores que aparecen en el mercado.</summary>
        public string[] MarketNationalities() => MarketPlayers(new MarketQuery()).Select(p => p.Nationality)
            .Where(n => !string.IsNullOrWhiteSpace(n)).Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray();

        private IEnumerable<Player> MarketPlayers(MarketQuery q)
        {
            bool everywhere = q.League.Kind == MarketLeagueKind.All && q.ClubId == 0;
            HashSet<int> clubs = everywhere || q.FreeAgentsOnly ? null : q.ClubId != 0 ? new HashSet<int> { q.ClubId } : new HashSet<int>(MarketClubs(q.League).Select(c => c.Id));
            foreach (Player p in Data.Players.Values)
            {
                bool free = !p.ClubId.HasValue;
                if (free ? (q.FreeAgentsOnly || everywhere) && IsFreeAgent(p)
                    : !q.FreeAgentsOnly && p.ClubId > 0 && p.ClubId != Data.UserClubId && (everywhere || clubs.Contains(p.ClubId.Value)))
                {
                    yield return p;
                }
            }

            if (_outside == null || q.FreeAgentsOnly)
            {
                yield break;
            }

            foreach (OutsideClub c in _outside.Clubs)
            {
                if (everywhere || clubs.Contains(c.Club.Id))
                {
                    foreach (Player p in OutsideSquad(c))
                    {
                        yield return p;
                    }
                }
            }
        }

        /// <summary>Media que ve el usuario: exacta para los propios, aproximada (según los ojeadores) para los ajenos.</summary>
        public int VisibleRating(Player p)
        {
            int real = (int)Math.Round(RosterFactory.DisplayRating(p.Attributes, p.Position));
            if (p.ClubId == Data.UserClubId)
            {
                return real;
            }

            (int min, int max) = _scouting.Range(Data.UserClubId, p, AttributeId.Finishing);
            float width = (max - min) * (1f - _scouting.Knowledge(Data.UserClubId, p.Id));
            return (int)Math.Round(real + width * ((p.Id * 37 % 11) / 10f - 0.5f) * 0.5f);
        }
    }
}
