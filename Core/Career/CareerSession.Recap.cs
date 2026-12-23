using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Football.Core.Domain;
using Football.Core.Management;

namespace Football.Core.Career
{
    /// <summary>Balance de una temporada terminada del club del usuario.</summary>
    public sealed class SeasonRecap
    {
        /// <summary>Temporada y club que se dirigía.</summary>
        public int Season, ClubId;
        /// <summary>Puesto en la tabla anual (0 si no se jugó) y clubes que la forman.</summary>
        public int Position, Clubs;
        /// <summary>Partidos ganados, empatados y perdidos.</summary>
        public int Won, Drawn, Lost;
        /// <summary>Goles a favor y en contra.</summary>
        public int GoalsFor, GoalsAgainst;
        /// <summary>Títulos ganados.</summary>
        public int Titles;
        /// <summary>Goleador del equipo y sus goles (vacío si no hubo).</summary>
        public string Scorer = string.Empty;
        /// <summary>Goles del goleador.</summary>
        public int ScorerGoals;
        /// <summary>Mejor jugador por nota media (vacío si nadie jugó lo suficiente).</summary>
        public string Best = string.Empty;
        /// <summary>Nota media del mejor jugador.</summary>
        public float BestRating;
        /// <summary>Mejor fichaje de la temporada (vacío si no hubo).</summary>
        public string Signing = string.Empty;
        /// <summary>Lo que costó el mejor fichaje.</summary>
        public long SigningFee;
        /// <summary>Nota media del mejor fichaje.</summary>
        public float SigningRating;
        /// <summary>Ingresos y gastos de la temporada.</summary>
        public long Income, Expenses;
        /// <summary>Caja al cerrar.</summary>
        public long Cash;
        /// <summary>Dinero invertido en fichajes y obras.</summary>
        public long Invested;
        /// <summary>Popularidad del DT al cerrar (0 a 100).</summary>
        public int Popularity;

        /// <summary>Puntos en todos los partidos.</summary>
        public int Points => Won * 3 + Drawn;

        /// <summary>Resultado económico de la temporada.</summary>
        public long Net => Income - Expenses;
    }

    // Resumen de fin de temporada: se arma al cerrar cada año, se muestra una vez y queda guardado para comparar. Un registro por temporada en OperationsState.Blobs ("recaps").
    public sealed partial class CareerSession
    {
        private const string RecapKey = "recaps", RecapSeenKey = "recapseen";
        private const int RecapFields = 21;

        /// <summary>Balances de las temporadas terminadas, de la más vieja a la más nueva.</summary>
        public List<SeasonRecap> Recaps()
        {
            var list = new List<SeasonRecap>();
            foreach (string[] f in Records(RecapKey, RecapFields))
            {
                int I(int i) => int.Parse(f[i], Inv);
                long L(int i) => long.Parse(f[i], Inv);
                float F(int i) => float.Parse(f[i], Inv);
                list.Add(new SeasonRecap
                {
                    Season = I(0), ClubId = I(1), Position = I(2), Clubs = I(3), Won = I(4), Drawn = I(5), Lost = I(6), GoalsFor = I(7), GoalsAgainst = I(8), Titles = I(9),
                    Scorer = f[10], ScorerGoals = I(11), Best = f[12], BestRating = F(13), Signing = f[14], SigningFee = L(15), SigningRating = F(16),
                    Income = L(17), Expenses = L(18), Cash = L(19), Invested = long.Parse(f[20].Split(':')[0], Inv), Popularity = int.Parse(f[20].Split(':')[1], Inv)
                });
            }

            return list;
        }

        /// <summary>Verdadero una sola vez después de cada temporada: hay que mostrar el resumen.</summary>
        public bool TakeRecap()
        {
            SeasonRecap last = Recaps().LastOrDefault();
            string stamp = last?.Season.ToString(Inv);
            if (stamp == null || (Data.Ops.Blobs.TryGetValue(RecapSeenKey, out string seen) && seen == stamp))
            {
                return false;
            }

            Data.Ops.Blobs[RecapSeenKey] = stamp;
            return true;
        }

        /// <summary>Guarda el balance de la temporada que termina (antes de los retiros y de borrar las estadísticas).</summary>
        private void RecordRecap()
        {
            string Clean(string s) => (s ?? string.Empty).Replace('|', ' ').Replace(';', ' ').Replace('\n', ' ');
            string NameOf(int id) => Data.Players.TryGetValue(id, out Player p) ? FullName(p) : string.Empty;
            int minimum = _cfg.Career.RecapMinMatches;
            TeamSeasonSummary t = SeasonSummary();
            BoardSnapshot board = BoardSnapshot();
            SeasonFinanceSummary money = FinanceSummary();
            PlayerSeasonRow scorer = SquadSeasonStats(DataSort.Goals).FirstOrDefault(r => r.Goals > 0);
            PlayerSeasonRow best = SquadSeasonStats(DataSort.Rating).FirstOrDefault(r => r.Matches >= minimum);
            SigningRecord signing = Data.Signings.Where(s => s.Date >= SeasonStartDate && s.Matches >= minimum)
                .OrderByDescending(s => s.RatingSum / s.Matches).ThenBy(s => s.PlayerId).FirstOrDefault();
            long invested = -Data.Finances[Data.UserClubId].Ledger
                .Where(e => e.Date >= SeasonStartDate && e.Amount < 0 && (e.Category == FinanceCategory.Transfers || e.Category == FinanceCategory.Construction)).Sum(e => e.Amount);
            string R(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);
            string record = string.Join("|", Num(Data.Season), Num(Data.UserClubId), Num(board.Position), Num(board.Clubs), Num(t.Won), Num(t.Drawn), Num(t.Lost), Num(t.GoalsFor),
                Num(t.GoalsAgainst), Num(TitlesWonThisSeason()), scorer == null ? string.Empty : Clean(NameOf(scorer.PlayerId)), Num(scorer?.Goals ?? 0),
                best == null ? string.Empty : Clean(NameOf(best.PlayerId)), R(best?.Rating ?? 0f), Clean(signing?.Name), Num(signing?.Fee ?? 0L),
                R(signing == null ? 0f : signing.RatingSum / signing.Matches), Num(money.Income), Num(money.Expenses), Num(Data.Finances[Data.UserClubId].Cash),
                Num(invested) + ":" + Num((int)Math.Round(Data.Manager.Popularity)));
            Data.Ops.Blobs[RecapKey] = Data.Ops.Blobs.TryGetValue(RecapKey, out string old) && old.Length > 0 ? old + ";" + record : record;
        }
    }
}
