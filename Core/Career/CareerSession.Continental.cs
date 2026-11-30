using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Football.Core.Common;
using Football.Core.Competitions;
using Football.Core.Domain;

namespace Football.Core.Career
{
    // Cupos de Argentina en la Copa Libertadores y la Sudamericana (etapa 1: clasificaciones; los grupos y cruces llegan en la etapa 2).
    // Se guardan como texto en OperationsState.Blobs ("continental.<temporada>") y viajan por los dos formatos de guardado.
    public sealed partial class CareerSession
    {
        private const string ContinentalKeyPrefix = "continental.";

        /// <summary>Clasificados de una temporada a las copas continentales (listas vacías si todavía no se repartieron o la temporada es anterior a las copas).</summary>
        /// <param name="season">Temporada en que se juegan las copas.</param>
        public ContinentalSlots Continental(int season) =>
            ContinentalQualification.Decode(season, Data.Ops.Blobs.TryGetValue(ContinentalKeyPrefix + season.ToString(CultureInfo.InvariantCulture), out string text) ? text : string.Empty);

        /// <summary>Copa continental del club del usuario en una temporada: 1 = Libertadores, 2 = Sudamericana, 0 = ninguna.</summary>
        /// <param name="season">Temporada.</param>
        public int UserContinentalCup(int season) => Continental(season).CupOf(Data.UserClubId);

        /// <summary>
        /// Primera temporada: sin resultados anteriores en el juego, los cupos salen del orden de la tabla anual previa (la fuerza de cada club en el
        /// archivo de datos), que es una estimación nuestra y no la lista oficial.
        /// </summary>
        /// <param name="previousAnnualOrder">Clubes de Primera de mejor a peor según la tabla anual previa.</param>
        private void SeedContinental(IReadOnlyList<int> previousAnnualOrder)
        {
            ContinentalConfig cfg = _cfg.Career.Continental;
            if (Data.Season >= cfg.FirstSeason && !Data.TournamentOnly && !Data.Ops.Blobs.ContainsKey(ContinentalKeyPrefix + Data.Season.ToString(CultureInfo.InvariantCulture)))
            {
                StoreContinental(ContinentalQualification.Compute(Data.Season, cfg, previousAnnualOrder, new int[0]), false);
            }
        }

        /// <summary>Al cerrar la temporada reparte los cupos de la siguiente: campeones del Apertura, del Clausura y de la Copa, y la tabla anual.</summary>
        private void AssignContinentalSlots()
        {
            ContinentalConfig cfg = _cfg.Career.Continental;
            int next = Data.Season + 1;
            if (next < cfg.FirstSeason || Data.TournamentOnly)
            {
                return;
            }

            int ChampionOf(TournamentKind kind)
            {
                CompetitionInfo c = Data.Competitions.Find(x => x.Id == CompetitionInfo.IdOf(Data.Season, kind));
                if (c == null)
                {
                    return 0;
                }

                CompetitionRecord r = RecordOf(c);
                return r.Finished ? r.ChampionClubId : 0;
            }

            List<int> annual = AnnualTable(Data.Season, 1).Select(s => s.ClubId).ToList();
            StoreContinental(ContinentalQualification.Compute(next, cfg, annual,
                new[] { ChampionOf(TournamentKind.Apertura), ChampionOf(TournamentKind.Clausura), ChampionOf(TournamentKind.Cup) }), true);
        }

        private void StoreContinental(ContinentalSlots slots, bool announce)
        {
            Data.Ops.Blobs[ContinentalKeyPrefix + slots.Season.ToString(CultureInfo.InvariantCulture)] = ContinentalQualification.Encode(slots);
            if (!announce)
            {
                return;
            }

            string year = slots.Season.ToString(CultureInfo.InvariantCulture);
            foreach (int id in slots.Libertadores)
            {
                _inbox.Post(id == Data.UserClubId ? "news.user_libertadores" : "news.libertadores", Data.Club(id).Name, year);
            }

            _inbox.Post(slots.Sudamericana.Contains(Data.UserClubId) ? "news.user_sudamericana" : "news.sudamericana",
                string.Join(", ", slots.Sudamericana.Select(id => Data.Club(id).Name)), year);
        }

        private readonly List<ContinentalCup> _cups = new List<ContinentalCup>();
        private const string CupKeyPrefix = "cup";

        /// <summary>Copas continentales de la temporada en curso (vacío si no hay o la temporada es anterior a 2027).</summary>
        public IReadOnlyList<ContinentalCup> ContinentalCups => _cups;

        /// <summary>Nombre de una copa.</summary>
        /// <param name="kind">Copa.</param>
        public static string ContinentalName(ContinentalKind kind) => kind == ContinentalKind.Libertadores ? "Copa Libertadores" : "Copa Sudamericana";

        /// <summary>Todas las copas terminaron (o no hay): la temporada puede cerrarse.</summary>
        private bool ContinentalFinished() => _cups.All(c => c.Finished);

        /// <summary>Fuerza de un club del juego en la escala de las copas: media de sus 14 mejores jugadores.</summary>
        private float ContinentalStrength(int clubId)
        {
            List<float> ratings = Squad(clubId).Select(p => (float)PlayerRatings.Overall(p.Attributes, p.Position)).OrderByDescending(r => r).Take(14).ToList();
            return ratings.Count == 0 ? 55f : ratings.Average();
        }

        /// <summary>Arma las dos copas de la temporada: clasificados argentinos más extranjeros hasta 32, sorteo de grupos y fechas.</summary>
        private void StartContinentalCups()
        {
            _cups.Clear();
            ContinentalConfig cfg = _cfg.Career.Continental;
            if (Data.Season < cfg.FirstSeason || Data.TournamentOnly)
            {
                return;
            }

            ContinentalSlots slots = Continental(Data.Season);
            DateTime start = new DateTime(Data.Season, _cfg.Career.SeasonStartMonth, _cfg.Career.SeasonStartDay);
            for (int k = 0; k < 2; k++)
            {
                List<int> argentine = k == 0 ? slots.Libertadores : slots.Sudamericana;
                if (argentine.Count == 0)
                {
                    continue;
                }

                var teams = argentine.Select(id => new ContinentalTeam { Name = Data.Club(id).Name, Country = "Argentina", Strength = ContinentalStrength(id), ClubId = id }).ToList();
                // Los de esta copa primero; si faltan (menos de seis argentinos), se completa con los más fuertes de la otra.
                IEnumerable<ForeignClub> pool = cfg.Clubs.Where(c => c.Cup == k).Concat(cfg.Clubs.Where(c => c.Cup != k).OrderByDescending(c => c.Strength));
                foreach (ForeignClub c in pool.Take(32 - teams.Count))
                {
                    teams.Add(new ContinentalTeam { Name = c.Name, Country = c.Country, Strength = c.Strength });
                }

                var cup = new ContinentalCup((ContinentalKind)k, Data.Season, teams, start, cfg.Rules, new SeededRandom(Mix(Data.Season * 31L + k)));
                _cups.Add(cup);
                int mine = cup.TeamOfClub(Data.UserClubId);
                if (mine >= 0)
                {
                    int group = cup.Groups.FindIndex(g => g.Contains(mine));
                    string rivals = string.Join(", ", cup.Groups[group].Where(t => t != mine).Select(t => cup.Teams[t].Name));
                    _inbox.Post("news.cont_draw", Data.Club(Data.UserClubId).Name, ContinentalName(cup.Kind), ((char)('A' + group)).ToString(), rivals);
                }
            }
        }

        /// <summary>Juega los partidos de hoy de las copas (todos simulados por la fuerza de los equipos), anuncia lo del usuario y arma las fases que siguen.</summary>
        private void TickContinental()
        {
            foreach (ContinentalCup cup in _cups.Where(c => !c.Finished).ToList())
            {
                List<ContinentalMatch> today = cup.MatchesOn(Data.Today);
                if (today.Count == 0)
                {
                    continue;
                }

                Common.IRandom rng = _dayRng.Fork("continental" + (int)cup.Kind);
                int mine = cup.TeamOfClub(Data.UserClubId);
                ContinentalStage before = cup.Stage;
                bool wasIn = mine >= 0 && cup.Alive().Contains(mine);
                foreach (ContinentalMatch m in today)
                {
                    cup.Simulate(m, rng);
                    if (m.Home == mine || m.Away == mine)
                    {
                        _inbox.Post("news.cont." + m.Stage.ToString().ToLowerInvariant(), ContinentalName(cup.Kind), cup.Teams[m.Home].Name,
                            m.HomeGoals.ToString(Inv) + (m.HomePenalties + m.AwayPenalties > 0 ? " (" + m.HomePenalties.ToString(Inv) + ")" : string.Empty),
                            m.AwayGoals.ToString(Inv) + (m.HomePenalties + m.AwayPenalties > 0 ? " (" + m.AwayPenalties.ToString(Inv) + ")" : string.Empty), cup.Teams[m.Away].Name);
                    }
                }

                cup.Advance();
                if (cup.Stage != before)
                {
                    AnnounceContinentalProgress(cup, mine, wasIn);
                }

                if (cup.Finished)
                {
                    ContinentalTeam champion = cup.Teams[cup.Champion];
                    if (champion.ClubId == Data.UserClubId)
                    {
                        _inbox.Post("news.user_cont_champion", ContinentalName(cup.Kind));
                    }
                    else
                    {
                        _inbox.Post("news.cont_champion", champion.Name, ContinentalName(cup.Kind));
                    }

                    if (champion.ClubId >= 0)
                    {
                        RaiseReputation(champion.ClubId, _cfg.Career.Continental.Rules.ReputationChampion);
                    }
                }
            }
        }

        private void AnnounceContinentalProgress(ContinentalCup cup, int mine, bool wasIn)
        {
            ContinentalRules rules = _cfg.Career.Continental.Rules;
            foreach (int team in cup.Alive().Where(t => cup.Teams[t].ClubId >= 0))
            {
                RaiseReputation(cup.Teams[team].ClubId, rules.ReputationPerRound);
            }

            if (mine < 0 || !wasIn || cup.Finished && cup.Stage == ContinentalStage.Final && !cup.Alive().Contains(mine))
            {
                return;
            }

            if (cup.Alive().Contains(mine))
            {
                _inbox.Post("news.cont_advance." + cup.Stage.ToString().ToLowerInvariant(), Data.Club(Data.UserClubId).Name, ContinentalName(cup.Kind));
            }
            else
            {
                _inbox.Post("news.cont_out", Data.Club(Data.UserClubId).Name, ContinentalName(cup.Kind));
            }
        }

        private void RaiseReputation(int clubId, int amount)
        {
            if (amount > 0 && Data.Finances.TryGetValue(clubId, out ClubFinances fin))
            {
                fin.Reputation = Math.Min(MaxReputation, fin.Reputation + amount);
            }
        }

        private void SyncContinental()
        {
            for (int k = 0; k < 2; k++)
            {
                ContinentalCup cup = _cups.Find(c => (int)c.Kind == k);
                if (cup != null)
                {
                    Data.Ops.Blobs[CupKeyPrefix + k.ToString(Inv)] = cup.Encode();
                }
                else
                {
                    Data.Ops.Blobs.Remove(CupKeyPrefix + k.ToString(Inv));
                }
            }
        }

        private void RestoreContinental()
        {
            _cups.Clear();
            for (int k = 0; k < 2; k++)
            {
                if (Data.Ops.Blobs.TryGetValue(CupKeyPrefix + k.ToString(Inv), out string text))
                {
                    ContinentalCup cup = ContinentalCup.Decode(text, _cfg.Career.Continental.Rules);
                    if (cup != null)
                    {
                        _cups.Add(cup);
                    }
                }
            }
        }
    }
}
