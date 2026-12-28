using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Football.Core.Data;
using Football.Core.Domain;
using Football.Core.MatchCore;

namespace Football.Core.Career
{
    // Clubes de afuera de las ligas de la partida (copas continentales y, con una sola división, el Nacional B): se puede ojear, seguir y fichar a sus jugadores
    // (D-258). Los planteles salen de OutsideMarket; acá se decide cuándo uno de esos jugadores entra en la partida y qué se guarda de ellos.
    public sealed partial class CareerSession
    {
        private const string OutsideBaseKey = "outside.base", OutsideClubsKey = "outside.clubs", OutsideLeftKey = "outside.left";
        private const int OutsideClubFields = 5, OutsideLeftFields = 3;
        private OutsideMarket _outside;

        /// <summary>
        /// Da los equipos del archivo que no juegan las ligas de la partida: los de otras ligas (rivales de copa) y los argentinos que no están en Primera.
        /// No se guardan: al cargar la partida se vuelven a dar.
        /// </summary>
        /// <param name="teams">Todos los equipos del archivo.</param>
        public void SetMarketTeams(IEnumerable<TeamDefinition> teams)
        {
            List<TeamDefinition> all = (teams ?? Enumerable.Empty<TeamDefinition>()).Where(t => t != null).ToList();
            SetForeignTeams(all);
            if (Data.TournamentOnly)
            {
                return; // el Torneo no tiene mercado
            }

            var inside = new HashSet<string>(Data.Clubs.Select(c => c.Name), StringComparer.OrdinalIgnoreCase);
            List<TeamDefinition> outside = all.Where(t => !inside.Contains(t.Name) && TeamBuilder.Validate(t) == null).GroupBy(t => t.Name, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
            Dictionary<string, int> known = Data.ForeignClubs.Values.Where(c => OutsideMarket.IsOutsideClub(c.Id)).GroupBy(c => c.Name).ToDictionary(g => g.Key, g => g.First().Id);
            int season = OutsideBaseSeason();
            _outside = new OutsideMarket(outside, _cfg.Career, season, FirstDayOf(season), known, CreateOutsider);
            _outside.Restore(Records(OutsideLeftKey, OutsideLeftFields));
            foreach (OutsideClub c in _outside.Clubs)
            {
                Data.ForeignClubs[c.Club.Id] = c.Club;
            }

            StartWorld();
            StartMissingPreSeason();
            InviteWithEveryone();
        }

        private DateTime FirstDayOf(int season) => new DateTime(season, _cfg.Career.SeasonStartMonth, _cfg.Career.SeasonStartDay).AddDays(-_cfg.Career.DaysBetweenRounds);

        /// <summary>Temporada en la que empezó la partida (las guardadas antes de este mercado la toman del primer torneo que recuerdan).</summary>
        private int OutsideBaseSeason()
        {
            if (Data.Ops.Blobs.TryGetValue(OutsideBaseKey, out string text) && int.TryParse(text, NumberStyles.Integer, Inv, out int saved))
            {
                return saved;
            }

            int first = Data.Competitions.Count == 0 ? Data.Season : Math.Min(Data.Season, Data.Competitions.Min(c => c.Season));
            Data.Ops.Blobs[OutsideBaseKey] = first.ToString(Inv);
            return first;
        }

        private Player CreateOutsider(PlayerDefinition def, int id, int clubId, DateTime today)
        {
            Player p = CreatePlayer(def, id, clubId, today, PlayerCards.RandomFor(def.Name).Fork("caracter"), _cfg.Career);
            p.Contract = new Contract
            {
                WeeklyWage = _market.WageDemand(p, PlayingTimePromise.Regular), ExpiresOn = today,
                ReleaseClause = (long)(_market.Value(p, today) * (double)_cfg.Career.ReleaseClauseFactor)
            };
            return p;
        }

        /// <summary>Plantel de hoy de un club de afuera: los que ya entraron en la partida, con su estado, y el resto como salen del archivo.</summary>
        private IEnumerable<Player> OutsideSquad(OutsideClub club)
        {
            foreach (Player p in _outside.SquadOf(club, Data.Season))
            {
                if (!Data.Players.TryGetValue(p.Id, out Player real))
                {
                    yield return p;
                }
                else if (real.ClubId == club.Club.Id)
                {
                    yield return real;
                }
            }
        }

        /// <summary>Jugador de la partida o de un club de afuera (null si no existe).</summary>
        /// <param name="playerId">Jugador.</param>
        public Player PlayerOf(int playerId) => Data.Players.TryGetValue(playerId, out Player p) ? p : _outside?.Find(playerId, Data.Season);

        /// <summary>
        /// Trae a la partida a un jugador de un club de afuera (el usuario lo sigue, lo ojea o lo ficha): desde ahora se guarda con ella.
        /// </summary>
        /// <returns>El jugador, o null si no existe.</returns>
        private Player BringIn(int playerId)
        {
            if (Data.Players.TryGetValue(playerId, out Player known))
            {
                return known;
            }

            Player p = _outside?.Find(playerId, Data.Season);
            if (p != null)
            {
                Data.Players[p.Id] = p;
                Data.Conditions[p.Id] = new PlayerCondition { PlayerId = p.Id };
            }

            return p;
        }

        /// <summary>
        /// Un jugador no quiere venir (<see cref="WhyWontCome"/>). Uno de un club de otro país no acepta si está muy por encima del nivel del club del usuario: con plata no alcanza para traer a una figura
        /// de Europa. Los años y volver a su país lo acercan (<see cref="OutsideMarketConfig.StepDownGap"/> y siguientes).
        /// </summary>
        /// <param name="p">Jugador.</param>
        public bool WouldRefuseToCome(Player p) => WhyWontCome(p) != WontComeReason.None;

        /// <summary>La media más alta con la que vendría hoy un jugador de otro país, según su edad y su nacionalidad.</summary>
        /// <param name="p">Jugador.</param>
        public int HighestRatingThatComes(Player p) => (int)Math.Floor(ReachFor(p) + 0.5f);

        private float RefusalMargin(Player p)
        {
            OutsideClub club = p?.ClubId == null ? null : _outside?.ClubOf(p.ClubId.Value);
            return club == null || club.Argentine ? 0f : (float)Math.Round(RosterFactory.DisplayRating(p.Attributes, p.Position)) - HighestRatingThatComes(p);
        }

        private float ReachFor(Player p)
        {
            OutsideMarketConfig cfg = _cfg.Career.Outside;
            return ContinentalStrength(Data.UserClubId) + cfg.StepDownGap + Math.Max(0, p.AgeOn(Data.Today) - cfg.StepDownAge) * cfg.StepDownPerYear + (IsForeign(p) ? 0f : cfg.StepDownHome);
        }

        /// <summary>El jugador deja su club: si era de afuera, no vuelve a aparecer ahí.</summary>
        private void LeavesClub(Player p, int clubId)
        {
            if (OutsideMarket.IsOutsideClub(clubId))
            {
                _outside?.MarkLeft(p.Id, FullName(p), Data.Season);
            }
        }

        /// <summary>
        /// Al cambiar de temporada, los de afuera que solo se siguen pasan a tener un año más (con su contrato y su media de hoy); los que ya no interesan o se
        /// retiraron salen de la partida.
        /// </summary>
        private void RefreshOutsiders()
        {
            if (_outside == null)
            {
                return;
            }

            foreach (Player p in Data.Players.Values.Where(p => p.ClubId.HasValue && OutsideMarket.IsOutsideClub(p.ClubId.Value) && AgreedDealOf(p.Id) == null).ToList())
            {
                _outside.MarkReturned(p.Id); // un cedido que volvió, o uno que nunca se movió
                Player now = _outside.Find(p.Id, Data.Season);
                if (now != null && (_shortlist.ContainsKey(p.Id) || _scoutAssignments.ContainsKey(p.Id)))
                {
                    Data.Players[p.Id] = now;
                    continue;
                }

                Data.Players.Remove(p.Id);
                Data.Conditions.Remove(p.Id);
                _scoutAssignments.Remove(p.Id);
                _shortlist.Remove(p.Id);
            }
        }

        /// <summary>El de un club de afuera con precontrato firmado y contrato vencido queda libre para sumarse (los de la liga ya se liberaron al vencer).</summary>
        private void ReleaseOutsidersWithPreContract()
        {
            foreach (PreContract pc in _preContracts.Values)
            {
                if (Data.Players.TryGetValue(pc.PlayerId, out Player p) && p.ClubId.HasValue && OutsideMarket.IsOutsideClub(p.ClubId.Value)
                    && p.Contract != null && p.Contract.ExpiresOn.Year <= Data.Season)
                {
                    LeavesClub(p, p.ClubId.Value);
                    p.ClubId = null;
                    p.Contract = null;
                }
            }
        }

        internal TeamDefinition TestTeamToday(TeamDefinition team) => TeamToday(team);

        internal int TestNextPlayerId => _youth.NextId;

        internal void TestDropScout(int playerId) => _scoutAssignments.Remove(playerId);

        private void SyncOutside()
        {
            if (_outside != null)
            {
                Data.Ops.Blobs[OutsideLeftKey] = _outside.Encode();
            }

            var used = new HashSet<int>(Data.Players.Values.Where(p => p.ClubId < 0).Select(p => p.ClubId.Value).Concat(Data.Loans.Select(l => l.OwnerClubId)).Concat(PreSeasonClubs())
                .Concat(_offers.Select(o => o.Offer.BuyerClubId)).Concat(_agreed.SelectMany(d => new[] { d.Offer.BuyerClubId, d.Offer.SellerClubId }))
                .Concat(_payments.SelectMany(x => new[] { x.PayerId, x.PayeeId })).Concat(_sellOns.Select(r => r.ClubId)));
            Data.Ops.Blobs[OutsideClubsKey] = string.Join(";", Data.ForeignClubs.Values.Where(c => OutsideMarket.IsOutsideClub(c.Id) && used.Contains(c.Id)).OrderBy(c => c.Id)
                .Select(c => c.Id.ToString(Inv) + "|" + Clean(c.Name) + "|" + Clean(c.ShortName) + "|" + Clean(c.Country) + "|" + c.Division.ToString(Inv)));
        }

        private void RestoreOutside()
        {
            foreach (string[] f in Records(OutsideClubsKey, OutsideClubFields))
            {
                int id = int.Parse(f[0], Inv);
                Data.ForeignClubs[id] = new Club { Id = id, Name = f[1], ShortName = f[2], Country = f[3], Division = int.Parse(f[4], Inv) };
            }
        }
    }
}
