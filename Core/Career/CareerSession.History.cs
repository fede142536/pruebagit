using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Common;
using Football.Core.Competitions;
using Football.Core.Domain;

namespace Football.Core.Career
{
    /// <summary>Resultado de una competición para el club del usuario (para el historial y el cartel de campeón).</summary>
    public sealed class CompetitionRecord
    {
        /// <summary>Identificador de la competición.</summary>
        public int CompetitionId;
        /// <summary>Temporada.</summary>
        public int Season;
        /// <summary>Torneo.</summary>
        public TournamentKind Kind;
        /// <summary>Nombre visible («Apertura 2026»).</summary>
        public string Name;
        /// <summary>Ya terminó (todos los partidos jugados; en la copa, la final).</summary>
        public bool Finished;
        /// <summary>Campeón (0 si no terminó).</summary>
        public int ChampionClubId;
        /// <summary>El campeón es el club del usuario.</summary>
        public bool UserChampion;
        /// <summary>Posición del usuario en la tabla de la competición (1 = primero); 0 en la copa.</summary>
        public int UserPosition;
        /// <summary>Partidos que jugó el usuario.</summary>
        public int UserPlayed;
        /// <summary>Copa: última ronda en la que jugó el usuario (0 si no jugó).</summary>
        public int UserLastCupRound;
        /// <summary>Copa: cantidad de partidos de esa ronda (1 = final, 2 = semifinales, 4 = cuartos…).</summary>
        public int UserLastCupRoundSize;
        /// <summary>Copa: el usuario quedó eliminado (perdió su último partido).</summary>
        public bool UserEliminated;
        /// <summary>Cambio de división del usuario al cerrar la temporada: +1 ascendió a Primera, −1 descendió al Nacional B, 0 ninguno (registro especial, sin competición).</summary>
        public int DivisionChange;
    }

    // Historial de competiciones, calendario del usuario y cruces de la Copa Argentina.
    public sealed partial class CareerSession
    {
        private readonly HashSet<int> _announcedCompetitions = new HashSet<int>();
        private readonly List<CompetitionRecord> _ceremonies = new List<CompetitionRecord>();

        /// <summary>Competiciones que terminaron desde la última vez que se pidieron (para mostrar el cartel de campeón o el final del torneo). Las vacía.</summary>
        public List<CompetitionRecord> TakeCeremonies()
        {
            var taken = new List<CompetitionRecord>(_ceremonies);
            _ceremonies.Clear();
            return taken;
        }

        /// <summary>Hay una ceremonia sin mostrar.</summary>
        public bool HasCeremony => _ceremonies.Count > 0;

        private void SeedAnnouncedCompetitions()
        {
            foreach (CompetitionInfo c in Data.Competitions)
            {
                if (RecordOf(c).Finished)
                {
                    _announcedCompetitions.Add(c.Id); // las que ya habían terminado al cargar la partida no se vuelven a anunciar
                }
            }
        }

        /// <summary>Busca competiciones recién terminadas: las anota para mostrarlas, publica la noticia y, si ganó el usuario, la noticia propia.</summary>
        private void CheckCompetitionEnds()
        {
            foreach (CompetitionInfo c in Data.Competitions.OrderBy(x => x.Id).ToList())
            {
                if (_announcedCompetitions.Contains(c.Id))
                {
                    continue;
                }

                CompetitionRecord record = RecordOf(c);
                if (!record.Finished)
                {
                    continue;
                }

                _announcedCompetitions.Add(c.Id);
                if (c.Kind == TournamentKind.AperturaPlayoff || c.Kind == TournamentKind.ClausuraPlayoff)
                {
                    continue; // el campeón lo anuncia el torneo (Apertura o Clausura) al terminar su fase final
                }

                if (c.Kind == TournamentKind.Promotion)
                {
                    if (record.UserPlayed > 0)
                    {
                        _ceremonies.Add(record);
                    }

                    continue; // no es un título: el ascenso se anuncia al cerrar la temporada
                }

                if (Data.Fixtures.Any(f => f.CompetitionId == c.Id && Involves(f, Data.UserClubId)))
                {
                    _ceremonies.Add(record); // solo se muestran las competiciones en las que jugó el usuario
                }

                if (record.UserChampion)
                {
                    _inbox.Post("news.user_champion", c.Name);
                }
                else if (c.Kind != TournamentKind.Cup && !Data.TournamentOnly)
                {
                    _inbox.Post("news.competition_champion", c.Name, Data.Club(record.ChampionClubId).Name);
                }
            }
        }

        /// <summary>Todas las competiciones que se armaron (de la más reciente a la más antigua) con el resultado del usuario.</summary>
        public List<CompetitionRecord> CompetitionHistory() =>
            Data.Competitions.Where(c => Data.Fixtures.Any(f => f.CompetitionId == c.Id && Involves(f, Data.UserClubId)))
                .Select(RecordOf)
                .Concat(Data.Competitions.Select(c => c.Season).Distinct().Select(LeagueChampionRecord).Where(r => r != null))
                .OrderByDescending(r => r.Season).ThenBy(r => KindOrder(r.Kind)).ToList();

        /// <summary>Los ascensos y las fases finales no suman otra copa al palmarés.</summary>
        public static bool CountsAsTitle(CompetitionRecord r) => r.UserChampion && r.Finished
            && r.Kind != TournamentKind.Promotion && r.Kind != TournamentKind.AperturaPlayoff && r.Kind != TournamentKind.ClausuraPlayoff;

        /// <summary>Balance oficial del club actual, sin amistosos. Los penales no cambian el marcador.</summary>
        public (int wins, int draws, int losses, int scored, int conceded) SeasonBalance(int season)
        {
            int wins = 0, draws = 0, losses = 0, scored = 0, conceded = 0;
            foreach (Fixture f in Data.Fixtures)
            {
                if (!f.IsPlayed || f.CompetitionId / 10 != season || !Involves(f, Data.UserClubId)) continue;
                bool home = f.HomeClubId == Data.UserClubId;
                int a = (home ? f.HomeGoals : f.AwayGoals).Value;
                int b = (home ? f.AwayGoals : f.HomeGoals).Value;
                scored += a;
                conceded += b;
                if (a > b) wins++;
                else if (a == b) draws++;
                else losses++;
            }

            return (wins, draws, losses, scored, conceded);
        }

        private static int KindOrder(TournamentKind kind) =>
            kind == TournamentKind.Apertura ? 0 : kind == TournamentKind.AperturaPlayoff ? 1 : kind == TournamentKind.NacionalB ? 2 : kind == TournamentKind.Cup ? 3
            : kind == TournamentKind.Clausura ? 4 : kind == TournamentKind.ClausuraPlayoff ? 5 : kind == TournamentKind.TrofeoCampeones ? 6 : IsChampionsCup(kind) ? 7 : 8;

        private CompetitionRecord RecordOf(CompetitionInfo c)
        {
            var record = new CompetitionRecord { CompetitionId = c.Id, Season = c.Season, Kind = c.Kind, Name = c.Name };
            List<Fixture> fixtures = Data.Fixtures.Where(f => f.CompetitionId == c.Id).ToList();
            List<Fixture> mine = fixtures.Where(f => Involves(f, Data.UserClubId)).OrderBy(f => f.Date).ToList();
            record.UserPlayed = mine.Count(f => f.IsPlayed);
            if (IsChampionsCup(c.Kind))
            {
                record.Finished = fixtures.Count > 0 && fixtures.All(f => f.IsPlayed);
                record.ChampionClubId = record.Finished ? Knockout.Winner(fixtures[0], new SeededRandom(Mix(fixtures[0].Id * 31L))) : 0;
                record.UserChampion = record.Finished && record.ChampionClubId == Data.UserClubId;
                return record;
            }

            if (c.Kind == TournamentKind.Cup || c.Kind == TournamentKind.AperturaPlayoff || c.Kind == TournamentKind.ClausuraPlayoff)
            {
                FillCupRecord(record, fixtures, mine);
                record.UserChampion = record.Finished && record.ChampionClubId == Data.UserClubId;
                return record;
            }

            if (c.Kind == TournamentKind.Promotion)
            {
                record.ChampionClubId = PromotionWinner(c.Season); // el que gana el último ascenso
                record.Finished = record.ChampionClubId != 0;
                record.UserChampion = record.Finished && (record.ChampionClubId == Data.UserClubId || FirstPromoted(c.Season) == Data.UserClubId);
                return record;
            }

            record.Finished = fixtures.Count > 0 && fixtures.All(f => f.IsPlayed);
            List<Standing> table = Table(f => f.CompetitionId == c.Id);
            if (HasPlayoffs(c))
            {
                // Con fase final, el campeón no es el primero de la tabla sino el que gana la final.
                record.Finished = false;
                if (record.UserPlayed > 0)
                {
                    record.UserPosition = table.FindIndex(s => s.ClubId == Data.UserClubId) + 1;
                }

                Fixture final = PlayoffFinal(c);
                if (final != null && final.IsPlayed)
                {
                    record.Finished = true;
                    record.ChampionClubId = Knockout.Winner(final, new SeededRandom(Mix(final.Id * 31L)));
                    record.UserChampion = record.ChampionClubId == Data.UserClubId;
                }

                return record;
            }

            if (record.UserPlayed > 0)
            {
                record.UserPosition = table.FindIndex(s => s.ClubId == Data.UserClubId) + 1;
            }

            if (record.Finished)
            {
                record.ChampionClubId = table[0].ClubId;
                record.UserChampion = record.ChampionClubId == Data.UserClubId;
            }

            return record;
        }

        private void FillCupRecord(CompetitionRecord record, List<Fixture> fixtures, List<Fixture> mine)
        {
            if (fixtures.Count == 0)
            {
                return;
            }

            int lastRound = fixtures.Max(f => f.Round);
            List<Fixture> last = fixtures.Where(f => f.Round == lastRound).ToList();
            if (last.Count == 1 && lastRound > 1 && last[0].IsPlayed)
            {
                record.Finished = true;
                record.ChampionClubId = Knockout.Winner(last[0], new SeededRandom(Mix(last[0].Id * 31L)));
            }

            Fixture lastMine = mine.LastOrDefault(f => f.IsPlayed);
            if (lastMine != null)
            {
                record.UserLastCupRound = lastMine.Round;
                record.UserLastCupRoundSize = fixtures.Count(f => f.Round == lastMine.Round);
                record.UserEliminated = Knockout.Winner(lastMine, new SeededRandom(Mix(lastMine.Id * 31L))) != Data.UserClubId;
            }
        }

        /// <summary>Partidos del club del usuario en una temporada (todos los torneos y la copa), en orden de fecha.</summary>
        /// <param name="season">Temporada (año).</param>
        public List<Fixture> UserFixtures(int season) =>
            Data.Fixtures.Where(f => f.CompetitionId / 10 == season && Involves(f, Data.UserClubId)).OrderBy(f => f.Date).ThenBy(f => f.Id).ToList();

        /// <summary>Temporadas con partidos armados, de la más reciente a la más antigua.</summary>
        public List<int> SeasonsWithFixtures() => Data.Competitions.Select(c => c.Season).Distinct().OrderByDescending(s => s).ToList();

        /// <summary>Nombre de la competición de un partido («Apertura 2026», «Copa Argentina 2026»).</summary>
        public string CompetitionName(Fixture f) => IsFirstPromotionFinal(f) ? "Final por el ascenso " + f.CompetitionId / 10 : Data.Competitions.Find(c => c.Id == f.CompetitionId)?.Name ?? string.Empty;

        // ------------------------------------------------------------------ cruces de la copa

        /// <summary>Rondas de la Copa Argentina armadas hasta ahora en una temporada (0 si no hay copa).</summary>
        public int CupRounds(int season)
        {
            int id = CompetitionInfo.IdOf(season, TournamentKind.Cup);
            return Data.Fixtures.Where(f => f.CompetitionId == id).Select(f => f.Round).DefaultIfEmpty(0).Max();
        }

        /// <summary>Cruces de una ronda de la copa, en orden de armado.</summary>
        /// <param name="season">Temporada.</param>
        /// <param name="round">Ronda (desde 1).</param>
        public List<Fixture> CupFixtures(int season, int round)
        {
            int id = CompetitionInfo.IdOf(season, TournamentKind.Cup);
            return Data.Fixtures.Where(f => f.CompetitionId == id && f.Round == round).OrderBy(f => f.Id).ToList();
        }

        /// <summary>Ronda de la copa que corresponde mostrar: la del próximo partido del usuario o, si ya no tiene, la última en la que jugó (o la ronda más avanzada).</summary>
        /// <param name="season">Temporada.</param>
        public int UserCupRound(int season)
        {
            int id = CompetitionInfo.IdOf(season, TournamentKind.Cup);
            List<Fixture> mine = Data.Fixtures.Where(f => f.CompetitionId == id && Involves(f, Data.UserClubId)).OrderBy(f => f.Round).ToList();
            Fixture next = mine.FirstOrDefault(f => !f.IsPlayed);
            if (next != null)
            {
                return next.Round;
            }

            return mine.Count > 0 ? mine.Last().Round : Math.Max(1, CupRounds(season));
        }

        /// <summary>Clubes que pasaron directo en una ronda de la copa (sin partido), para completar los cruces. Vacío si no hubo.</summary>
        /// <param name="season">Temporada.</param>
        /// <param name="round">Ronda.</param>
        public List<int> CupByesOf(int season, int round)
        {
            int id = CompetitionInfo.IdOf(season, TournamentKind.Cup);
            List<Fixture> cup = Data.Fixtures.Where(f => f.CompetitionId == id).ToList();
            return cup.Count == 0 || round > cup.Max(f => f.Round) ? new List<int>() : CupByes(cup, round);
        }

        /// <summary>Ganador de un cruce de copa ya jugado (define por penales si hubo empate); 0 si no se jugó.</summary>
        public int CupWinner(Fixture f) => f.IsPlayed ? Knockout.Winner(f, new SeededRandom(Mix(f.Id * 31L))) : 0;
    }
}
