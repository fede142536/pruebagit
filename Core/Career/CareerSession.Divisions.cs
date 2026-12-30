using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Common;
using Football.Core.Competitions;
using Football.Core.Domain;

namespace Football.Core.Career
{
    // Primera y Nacional B con el reglamento vigente de AFA: bajan dos (el peor promedio y el último de la tabla anual) y suben dos (el campeón del Nacional, que con
    // zonas sale de la final entre los dos primeros, y el ganador del reducido).
    public sealed partial class CareerSession
    {
        /// <summary>Grupo de la final por el primer ascenso dentro de la primera ronda de los partidos por el ascenso (los del reducido se numeran desde 1).</summary>
        private const int FirstPromotionGroup = 0;

        /// <summary>Hay dos divisiones (Primera y Nacional B).</summary>
        public bool HasDivisions => Data.PrimeraSize > 0 && !Data.TournamentOnly;

        private List<Fixture> PromotionFixtures(int season) =>
            Data.Fixtures.Where(f => f.CompetitionId == CompetitionInfo.IdOf(season, TournamentKind.Promotion)).OrderBy(f => f.Round).ThenBy(f => f.Group).ToList();

        // La promoción a ida y vuelta contra uno de Primera (partidas anteriores a D-358): son los mismos dos clubes con la localía invertida.
        private static bool IsOldPromotion(List<Fixture> fixtures) =>
            fixtures.Count == 2 && fixtures[0].HomeClubId == fixtures[1].AwayClubId && fixtures[0].AwayClubId == fixtures[1].HomeClubId;

        private bool SecondDivisionHasZones(int season) =>
            Data.Fixtures.Any(f => f.CompetitionId == CompetitionInfo.IdOf(season, TournamentKind.NacionalB) && f.Group > 0);

        private List<int> SecondDivisionOrder(int season) =>
            Table(f => f.CompetitionId == CompetitionInfo.IdOf(season, TournamentKind.NacionalB)).Select(s => s.ClubId).ToList();

        /// <summary>Clubes de cada zona del Nacional B, del mejor al peor (una sola lista si juegan todos contra todos).</summary>
        /// <param name="season">Temporada.</param>
        public List<List<int>> SecondDivisionZones(int season)
        {
            List<int> order = SecondDivisionOrder(season);
            if (!SecondDivisionHasZones(season))
            {
                return new List<List<int>> { order };
            }

            int id = CompetitionInfo.IdOf(season, TournamentKind.NacionalB);
            return new[] { 1, 2 }.Select(zone =>
            {
                var members = new HashSet<int>(Data.Fixtures.Where(f => f.CompetitionId == id && f.Group == zone).SelectMany(f => new[] { f.HomeClubId, f.AwayClubId }));
                return order.Where(members.Contains).ToList();
            }).ToList();
        }

        /// <summary>
        /// Cuando termina el Nacional B arma los partidos por el ascenso y, a medida que se juegan, las rondas siguientes. Con dos zonas, los primeros juegan la final por
        /// el primer ascenso y el que la pierde entra en el reducido, que juegan los que siguen en cada zona; con una sola tabla, el campeón sube directo. El reducido es a
        /// partido único en la cancha del mejor ubicado.
        /// </summary>
        private void AdvancePromotion()
        {
            if (!HasDivisions)
            {
                return;
            }

            int season = Data.Season;
            List<Fixture> played = PromotionFixtures(season);
            if (Data.Competitions.Any(c => c.Id == CompetitionInfo.IdOf(season, TournamentKind.Promotion)))
            {
                if (!IsOldPromotion(played))
                {
                    AdvanceReducido(season, played);
                }

                return;
            }

            List<Fixture> league = Data.Fixtures.Where(f => f.CompetitionId == CompetitionInfo.IdOf(season, TournamentKind.NacionalB)).ToList();
            if (league.Count > 0 && league.All(f => f.IsPlayed))
            {
                StartReducido(season, league.Max(f => f.Date));
            }
        }

        private void StartReducido(int season, DateTime lastDay)
        {
            List<List<int>> zones = SecondDivisionZones(season);
            var ties = new List<(int home, int away)>();
            int perZone = 2, smallest = zones.Min(z => z.Count), wanted = _cfg.Career.ReducidoTeams;
            if (zones.Count > 1)
            {
                while (perZone * 2 <= Math.Min(wanted, smallest))
                {
                    perZone *= 2;
                }

                for (int seed = 2; seed <= perZone; seed++)
                {
                    int rival = perZone + 2 - seed; // el segundo contra el último que entra, siempre de la otra zona
                    if (seed < rival)
                    {
                        ties.Add((zones[0][seed - 1], zones[1][rival - 1]));
                        ties.Add((zones[1][seed - 1], zones[0][rival - 1]));
                    }
                    else if (seed == rival)
                    {
                        List<int> order = SecondDivisionOrder(season);
                        int a = zones[0][seed - 1], b = zones[1][seed - 1];
                        ties.Add(order.IndexOf(a) < order.IndexOf(b) ? (a, b) : (b, a));
                    }
                }
            }
            else
            {
                int teams = 1;
                while (teams * 2 <= Math.Min(wanted, smallest - 1))
                {
                    teams *= 2;
                }

                for (int i = 0; i < teams / 2; i++)
                {
                    ties.Add((zones[0][1 + i], zones[0][teams - i]));
                }
            }

            int id = CompetitionInfo.IdOf(season, TournamentKind.Promotion);
            Data.Competitions.Add(new CompetitionInfo { Id = id, Name = "Reducido " + season, Season = season, Kind = TournamentKind.Promotion });
            DateTime day = lastDay.AddDays(_cfg.Career.PlayoffDelayDays);
            int nextId = Data.Fixtures.Max(f => f.Id) + 1;
            if (zones.Count > 1)
            {
                Data.Fixtures.Add(new Fixture { Id = nextId++, CompetitionId = id, Round = 1, Group = FirstPromotionGroup, HomeClubId = zones[0][0], AwayClubId = zones[1][0], Date = day });
            }

            int slot = 1;
            foreach ((int home, int away) in ties)
            {
                Data.Fixtures.Add(new Fixture { Id = nextId++, CompetitionId = id, Round = 1, Group = slot++, HomeClubId = home, AwayClubId = away, Date = day });
            }
        }

        private void AdvanceReducido(int season, List<Fixture> played)
        {
            if (played.Count == 0 || played.Any(f => !f.IsPlayed) || PromotionWinner(season) != 0)
            {
                return;
            }

            int round = played.Max(f => f.Round);
            List<int> order = SecondDivisionOrder(season);
            List<int> alive = played.Where(f => f.Round == round && f.Group != FirstPromotionGroup).Select(CupWinner).OrderBy(order.IndexOf).ToList();
            Fixture first = played.Find(f => f.Group == FirstPromotionGroup);
            if (round == 1 && first != null)
            {
                alive.Insert(0, OtherOf(first, CupWinner(first))); // el que perdió la final por el primer ascenso entra como el mejor ubicado
            }

            int nextId = Data.Fixtures.Max(f => f.Id) + 1;
            DateTime day = played.Max(f => f.Date).AddDays(_cfg.Career.ReducidoSpacingDays);
            for (int i = 0; i < alive.Count / 2; i++)
            {
                Data.Fixtures.Add(new Fixture
                {
                    Id = nextId++, CompetitionId = played[0].CompetitionId, Round = round + 1, Group = i + 1, HomeClubId = alive[i], AwayClubId = alive[alive.Count - 1 - i], Date = day
                });
            }
        }

        // La final entre los primeros de cada zona del Nacional B: comparte la primera ronda con el reducido.
        private bool IsFirstPromotionFinal(Fixture f) =>
            KindOf(f) == TournamentKind.Promotion && !IsPreSeason(f) && !IsContinental(f) && f.Round == 1 && f.Group == FirstPromotionGroup && !IsOldPromotion(PromotionFixtures(f.CompetitionId / 10));

        private static int OtherOf(Fixture f, int clubId) => f.HomeClubId == clubId ? f.AwayClubId : f.HomeClubId;

        /// <summary>Campeón del Nacional B, que asciende directo: el ganador de la final entre los primeros de cada zona o, con una sola tabla, el primero (0 si falta jugar).</summary>
        /// <param name="season">Temporada.</param>
        public int FirstPromoted(int season)
        {
            List<Fixture> league = Data.Fixtures.Where(f => f.CompetitionId == CompetitionInfo.IdOf(season, TournamentKind.NacionalB)).ToList();
            if (league.Count == 0 || league.Any(f => !f.IsPlayed))
            {
                return 0;
            }

            List<Fixture> promotion = PromotionFixtures(season);
            if (!SecondDivisionHasZones(season) || IsOldPromotion(promotion))
            {
                return SecondDivisionOrder(season)[0];
            }

            Fixture final = promotion.Find(f => f.Group == FirstPromotionGroup);
            return final != null ? CupWinner(final) : 0;
        }

        /// <summary>Club que gana el último lugar en Primera: el campeón del reducido (o, en las partidas viejas, el ganador de la promoción); 0 si falta jugar.</summary>
        /// <param name="season">Temporada.</param>
        public int PromotionWinner(int season)
        {
            List<Fixture> all = PromotionFixtures(season);
            if (IsOldPromotion(all))
            {
                return OldPromotionWinner(all);
            }

            List<Fixture> reducido = all.Where(f => f.Group != FirstPromotionGroup).ToList();
            if (reducido.Count == 0)
            {
                return 0;
            }

            List<Fixture> last = reducido.Where(f => f.Round == reducido.Max(x => x.Round)).ToList();
            bool isFinal = last.Count == 1 && !(last[0].Round == 1 && all.Count > reducido.Count); // en la primera ronda con zonas falta que entre el que perdió la final
            return isFinal ? CupWinner(last[0]) : 0;
        }

        private int OldPromotionWinner(List<Fixture> legs)
        {
            if (legs.Any(f => !f.IsPlayed))
            {
                return 0;
            }

            int challenger = legs[0].HomeClubId, defender = legs[0].AwayClubId;
            int challengerGoals = legs[0].HomeGoals.Value + legs[1].AwayGoals.Value, defenderGoals = legs[0].AwayGoals.Value + legs[1].HomeGoals.Value;
            if (challengerGoals != defenderGoals)
            {
                return challengerGoals > defenderGoals ? challenger : defender;
            }

            // Empate global: penales (azar con semilla, ventaja leve al de mejor reputación).
            float chance = 0.5f + Math.Sign(Data.Finances[challenger].Reputation - Data.Finances[defender].Reputation) * 0.05f;
            return new SeededRandom(Mix(legs[1].Id * 17L)).Chance(chance) ? challenger : defender;
        }

        /// <summary>El club era de Primera, jugó la promoción de esta temporada (solo en las partidas viejas) y la perdió.</summary>
        private bool LostThePromotion(int clubId)
        {
            List<Fixture> legs = PromotionFixtures(Data.Season);
            return HasDivisions && IsOldPromotion(legs) && Data.Club(clubId).Division == 1 && legs.Any(f => Involves(f, clubId)) && legs.All(f => f.IsPlayed)
                && OldPromotionWinner(legs) != clubId;
        }

        // ------------------------------------------------------------------ descensos

        /// <summary>
        /// Clubes de Primera del que baja primero al que está más a salvo. Los que descienden: primero los de peor promedio (<see cref="CareerConfig.RelegatedByAverages"/>) y
        /// después los últimos de la tabla anual; si el mismo club es el último en las dos, baja por el promedio y el otro lugar es del anteúltimo de la anual. El resto se ordena por
        /// la peor de sus dos posiciones.
        /// </summary>
        /// <param name="byAverages">Cuántos de los primeros de la lista bajan por los promedios.</param>
        private List<int> RelegationOrder(out int byAverages)
        {
            int relegated = _cfg.Career.RelegatedClubs;
            byAverages = Math.Min(relegated, _cfg.Career.RelegatedByAverages);
            List<int> averages = AveragesOrder(BuildAverages(), Data.Season);
            var primera = new HashSet<int>(averages);
            List<int> annual = AnnualTable(Data.Season, 1).Select(s => s.ClubId).Where(primera.Contains).ToList();
            averages.Reverse();
            annual.Reverse();
            List<int> down = averages.Take(byAverages).ToList();
            down.AddRange(annual.Where(id => !down.Contains(id)).Take(relegated - byAverages).ToList());
            return down.Concat(averages.Where(id => !down.Contains(id)).OrderBy(id => Math.Min(averages.IndexOf(id), annual.Contains(id) ? annual.IndexOf(id) : int.MaxValue)).ToList()).ToList();
        }

        /// <summary>Clubes que bajarían hoy, en orden: primero por promedios, después por la tabla anual.</summary>
        private List<int> RelegatedNow(out int byAverages) => RelegationOrder(out byAverages).Take(_cfg.Career.RelegatedClubs).ToList();

        private void Relegate(int clubId, bool byAverages)
        {
            ClubFinances fin = Data.Finances[clubId];
            fin.Reputation = Math.Max(MinReputation, fin.Reputation - ReputationStepForRelegation);
            string key = clubId == Data.UserClubId ? "news.user_relegated" : "news.relegated";
            _inbox.Post(byAverages ? key : key + "_annual", Data.Club(clubId).Name);
        }

        /// <summary>
        /// Cierra la temporada entre divisiones: bajan el peor promedio y el último de la tabla anual, y suben el campeón del Nacional B y el ganador del reducido. La cantidad de
        /// clubes de cada división no cambia.
        /// </summary>
        private void ApplyDivisionChanges()
        {
            CareerConfig cc = _cfg.Career;
            int season = Data.Season;
            List<int> relegated = RelegatedNow(out int byAverages);
            List<Fixture> old = PromotionFixtures(season);
            List<int> order = SecondDivisionOrder(season), promoted;
            if (IsOldPromotion(old))
            {
                promoted = order.Take(cc.PromotedClubs).ToList();
                int winner = OldPromotionWinner(old), defender = old[0].AwayClubId;
                if (winner == old[0].HomeClubId && !promoted.Contains(winner) && !relegated.Contains(defender))
                {
                    promoted.Add(winner);
                    relegated.Add(defender);
                }
            }
            else
            {
                promoted = new[] { FirstPromoted(season), PromotionWinner(season) }.Where(id => id != 0).Distinct().ToList();
                promoted.AddRange(order.Where(id => !promoted.Contains(id)).Take(cc.PromotedClubs - promoted.Count).ToList());
            }

            for (int i = 0; i < relegated.Count; i++)
            {
                Data.Club(relegated[i]).Division = 2;
                Relegate(relegated[i], i < byAverages);
            }

            foreach (int clubId in promoted)
            {
                Data.Club(clubId).Division = 1;
                ClubFinances fin = Data.Finances[clubId];
                fin.Reputation = Math.Min(MaxReputation, fin.Reputation + ReputationStepForQualifying);
                _inbox.Post(clubId == Data.UserClubId ? "news.user_promoted" : "news.promoted", Data.Club(clubId).Name);
            }

            int change = promoted.Contains(Data.UserClubId) ? 1 : relegated.Contains(Data.UserClubId) ? -1 : 0;
            if (change != 0)
            {
                _ceremonies.Add(new CompetitionRecord
                {
                    Season = season, Kind = TournamentKind.Promotion, Name = "Temporada " + season, Finished = true, DivisionChange = change
                });
            }
        }
    }
}
