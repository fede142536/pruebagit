using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Football.Core.Common;
using Football.Core.Data;
using Football.Core.Domain;
using Football.Core.Management;

namespace Football.Core.Career
{
    public sealed partial class CareerSession
    {
        private const string InterestKey = "dtinterest";
        private const string LeagueArchive = "dtleague:";

        /// <summary>País de la liga que se está jugando.</summary>
        public string CareerCountry => Data.Clubs.FirstOrDefault()?.Country ?? TeamDefinition.ArgentineLeague;

        /// <summary>Clubes donde se puede manifestar interés, aunque tengan técnico.</summary>
        public List<Club> JobInterestClubs()
        {
            return Data.Clubs.Concat(Data.ForeignClubs.Values.Where(c => OutsideMarket.IsOutsideClub(c.Id)))
                .Where(c => c.Division != CupGuestDivision && c.Id != Data.UserClubId)
                .GroupBy(c => c.Name, StringComparer.OrdinalIgnoreCase).Select(g => g.First())
                .OrderBy(c => c.Country).ThenBy(c => c.Name).ToList();
        }

        private bool PlayableJobCountry(string country)
        {
            return !string.IsNullOrEmpty(country) && (country == TeamDefinition.ArgentineLeague || _foreignTeams.Count(t => PlaysIn(t, country)) >= 2);
        }

        /// <summary>Club al que se le pidió una respuesta o cero.</summary>
        public int JobInterest => ReadInterest(out int club, out _) ? club : 0;

        private bool ReadInterest(out int club, out long when)
        {
            club = 0;
            when = 0;
            if (!Data.Ops.Blobs.TryGetValue(InterestKey, out string value)) return false;
            string[] fields = value.Split('|');
            return fields.Length == 2 && int.TryParse(fields[0], out club) && long.TryParse(fields[1], out when);
        }

        /// <summary>Contacta un club. El interés queda registrado y se responde unos días después.</summary>
        public bool ExpressJobInterest(int clubId)
        {
            if (Data.TournamentOnly || Data.Manager.Sacked || _jobOffers.Any(o => o.ClubId == clubId)
                || !JobInterestClubs().Any(c => c.Id == clubId)) return false;
            var rng = _dayRng.Fork("interes" + clubId);
            DateTime reply = Data.Today.AddDays(Between(rng, MarketCfg.ApplyDays));
            Data.Ops.Blobs[InterestKey] = clubId.ToString(Inv) + "|" + reply.Ticks.ToString(Inv);
            return true;
        }

        private void ReviewJobInterest(IRandom rng)
        {
            if (ReadInterest(out int id, out long when) && Data.Today.Ticks >= when)
            {
                Data.Ops.Blobs.Remove(InterestKey);
                Club club = Data.Club(id);
                if (club != null && id != Data.UserClubId && _jobOffers.All(o => o.ClubId != id))
                {
                    float gap = ReputationOf(id) - Prestige;
                    float chance = gap <= CallReach ? MarketCfg.AppliedChance : gap <= CallReach + MarketCfg.LongShotReach ? MarketCfg.LongShotChance : 0f;
                    if (id > 0 && VacancyOf(id) == null) chance *= 0.5f;
                    if (_jobOffers.Count < _cfg.Career.Jobs.MaxOffers && (id > 0 || PlayableJobCountry(club.Country)) && rng.NextFloat() < chance)
                        SendInterestedOffer(club);
                    else
                        _inbox.Post("news.job_refused", club.Name);
                }
            }

            // Cada mes puede llegar un contacto espontáneo del exterior, según reputación y rendimiento.
            if (Data.Today.Day != 12 || _jobOffers.Count >= _cfg.Career.Jobs.MaxOffers || Data.Manager.Sacked ||
                HasClub && (Data.Today - _contract.Since).TotalDays < MarketCfg.SettledDays ||
                rng.NextFloat() >= (HasClub ? MarketCfg.EmployedChance : MarketCfg.FreeChance)) return;
            Club abroad = JobInterestClubs().Where(c => c.Id < 0 && c.Country != CareerCountry && PlayableJobCountry(c.Country) &&
                    ReputationOf(c.Id) <= Prestige + CallReach && _jobOffers.All(o => o.ClubId != c.Id))
                .OrderByDescending(c => ReputationOf(c.Id)).ThenBy(c => c.Id).FirstOrDefault();
            if (abroad != null) SendInterestedOffer(abroad);
        }

        private void SendInterestedOffer(Club club)
        {
            var offer = new JobOffer
            {
                ClubId = club.Id, Reason = JobOfferReason.Vacancy, WeeklyWage = WageAt(club.Id)
            };
            DateTime expires = Data.Today.AddDays(MarketCfg.SeasonOfferDays);
            if (club.Id > 0)
            {
                Offer(offer, expires);
                return;
            }

            int size = _foreignTeams.Count(t => PlaysIn(t, club.Country));
            offer.Expires = expires;
            offer.End = YearEnd(Data.Today.Year + 1);
            offer.Demand = new ClubDemand
            {
                Category = ObjectiveCategory.NationalSuccess,
                Place = Math.Max(1, size * (ReputationOf(club.Id) >= 75 ? 1 : 2) / 3)
            };
            _jobOffers.Add(offer);
            _inbox.Post("news.job_offer", club.Name, FormatWage(offer.WeeklyWage));
        }

        /// <summary>Firma en una liga distinta, conservando el DT y guardando la liga anterior para un eventual regreso.</summary>
        public CareerSession MoveToInternationalJob(TeamDatabase teams, int clubId)
        {
            JobOffer offer = _jobOffers.Find(o => o.ClubId == clubId && o.ClubId < 0 && o.Expires > Data.Today);
            Club club = Data.Club(clubId);
            if (offer == null || club == null || !PlayableJobCountry(club.Country)) return null;

            string country = club.Country == TeamDefinition.ArgentineLeague ? null : club.Country;
            var archives = Data.Ops.Blobs.Where(p => p.Key.StartsWith(LeagueArchive, StringComparison.Ordinal))
                .ToDictionary(p => p.Key, p => p.Value);
            var manager = new ManagerProfile
            {
                FirstName = Data.Manager.FirstName, LastName = Data.Manager.LastName, Nationality = Data.Manager.Nationality,
                AvatarIndex = Data.Manager.AvatarIndex, Outfit = Data.Manager.Outfit, Reputation = Data.Manager.Reputation
            };
            CareerSession destination;
            string key = LeagueArchive + club.Country;
            if (archives.TryGetValue(key, out string saved))
            {
                using var bytes = new MemoryStream(Convert.FromBase64String(saved));
                CareerData old = CareerFile.Read(bytes);
                old.Manager = manager;
                destination = new CareerSession(old, _cfg);
                destination.SetMarketTeams(teams.Teams);
                while (destination.Data.Today < Data.Today)
                {
                    DateTime before = destination.Data.Today;
                    destination.AdvanceDay();
                    if (destination.Data.Today <= before) break;
                }
                if (destination.Data.Today != Data.Today) return null;
                archives.Remove(key);
            }
            else
            {
                destination = NewGame(teams, null, Data.Season, Data.Seed, _cfg, manager: manager, country: country,
                    startAt: Data.Today, initialOffers: false);
                destination.SettleTodaysMatches();
            }

            Club home = destination.Data.Clubs.Find(c => c.Name == club.Name);
            if (home == null) return null;
            destination._jobOffers.Clear();
            destination._jobOffers.Add(new JobOffer
            {
                ClubId = home.Id, Reason = offer.Reason, Demand = offer.Demand, End = offer.End,
                Expires = offer.Expires, WeeklyWage = offer.WeeklyWage
            });
            destination._contract.Earned = _contract.Earned;
            destination.Currency = Currency;
            destination.MatchOptions = MatchOptions;
            if (!destination.AcceptJob(home.Id)) return null;

            // Copia independiente: si falla la firma, la partida abierta sigue donde estaba.
            SyncData();
            using var original = new MemoryStream();
            CareerFile.Write(original, Data);
            original.Position = 0;
            CareerData copy = CareerFile.Read(original);
            foreach (string oldKey in archives.Keys.Concat(new[] { key })) copy.Ops.Blobs.Remove(oldKey);
            var previous = new CareerSession(copy, _cfg);
            previous.SetMarketTeams(teams.Teams);
            if (previous.HasClub) previous.LeaveClub();
            previous._jobOffers.Clear();
            previous.SyncJobs();
            previous.SyncData();
            using var archive = new MemoryStream();
            CareerFile.Write(archive, previous.Data);
            archives[LeagueArchive + CareerCountry] = Convert.ToBase64String(archive.ToArray());
            foreach (var item in archives) destination.Data.Ops.Blobs[item.Key] = item.Value;
            return destination;
        }
    }
}
