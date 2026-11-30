using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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
    }
}
