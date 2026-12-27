using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Football.Core.Domain;
using Football.Core.Management;
using Football.Core.MatchCore;

namespace Football.Core.Career
{
    // Historial del mercado: cada pase, préstamo, libre y liberado queda anotado con los datos de ese día y se agrupa por ventana (D-292).
    public sealed partial class CareerSession
    {
        private const string TransferLogKey = "transferlog";
        private const int TransferLogFields = 13;
        private readonly List<TransferLogEntry> _transferLog = new List<TransferLogEntry>();

        /// <summary>Todos los movimientos anotados, del más viejo al más nuevo.</summary>
        public IReadOnlyList<TransferLogEntry> TransferLog => _transferLog;

        /// <summary>
        /// Mercado al que pertenece un día. Lo que pasa con el libro cerrado (un libre que firma, un contrato que se vence) se anota en la ventana más
        /// cercana: lo de fin de año, en la de enero; lo de marzo, en la que acaba de cerrar.
        /// </summary>
        /// <param name="day">Día.</param>
        public TransferPeriod PeriodOf(DateTime day)
        {
            for (int distance = 0; distance <= DaysInYear; distance++)
            {
                DateTime later = day.Date.AddDays(distance), earlier = day.Date.AddDays(-distance);
                if (IsWindowMonth(later))
                {
                    return WindowOf(later);
                }

                if (IsWindowMonth(earlier))
                {
                    return WindowOf(earlier);
                }
            }

            return new TransferPeriod(day.Year, 1); // sin meses de ventana configurados: uno por año
        }

        private const int DaysInYear = 366;

        // La ventana que contiene un día de libro abierto se nombra por su primer mes.
        private TransferPeriod WindowOf(DateTime day)
        {
            var month = new DateTime(day.Year, day.Month, 1);
            for (int i = 0; i < MonthsInYear && IsWindowMonth(month.AddMonths(-1)); i++)
            {
                month = month.AddMonths(-1);
            }

            return new TransferPeriod(month.Year, month.Month);
        }

        /// <summary>Mercados con algún movimiento, del más nuevo al más viejo; el que está abierto figura aunque todavía no haya pasado nada.</summary>
        public List<TransferPeriod> TransferPeriods()
        {
            var periods = new HashSet<TransferPeriod>(_transferLog.Select(e => PeriodOf(e.Date)));
            if (TransferWindowOpen || periods.Count == 0)
            {
                periods.Add(PeriodOf(Data.Today));
            }

            return periods.OrderByDescending(p => p).ToList();
        }

        /// <summary>Movimientos de un mercado, del más nuevo al más viejo.</summary>
        /// <param name="period">Mercado.</param>
        /// <param name="onlyMine">Solo los del club del usuario.</param>
        /// <param name="byFee">Ordenados por monto, del más caro al más barato, en lugar de por fecha.</param>
        public List<TransferLogEntry> TransfersOf(TransferPeriod period, bool onlyMine, bool byFee = false)
        {
            List<TransferLogEntry> found = _transferLog.Where(e => (!onlyMine || e.Mine != 0) && PeriodOf(e.Date).Equals(period)).Reverse().ToList();
            return byFee ? found.OrderByDescending(e => e.Fee).ToList() : found.OrderByDescending(e => e.Date).ToList();
        }

        /// <summary>Cuentas del club del usuario en un mercado (la vuelta de un préstamo no cuenta como llegada ni como salida).</summary>
        /// <param name="period">Mercado.</param>
        public TransferBalance BalanceOf(TransferPeriod period)
        {
            var balance = new TransferBalance();
            foreach (TransferLogEntry e in TransfersOf(period, true))
            {
                if (e.Kind == TransferLogKind.LoanReturn)
                {
                    continue;
                }

                long fee = Math.Max(0, e.Fee);
                if (e.Mine > 0)
                {
                    balance.Arrivals++;
                    balance.Spent += fee;
                }
                else
                {
                    balance.Departures++;
                    balance.Income += fee;
                }
            }

            return balance;
        }

        /// <summary>El pase más caro de un mercado (nulo si no hubo ninguno con monto).</summary>
        /// <param name="period">Mercado.</param>
        /// <param name="onlyMine">Solo los del club del usuario.</param>
        public TransferLogEntry RecordDealOf(TransferPeriod period, bool onlyMine) =>
            TransfersOf(period, onlyMine, true).FirstOrDefault(e => e.Fee > 0 && e.Kind != TransferLogKind.Loan);

        /// <summary>Anota un movimiento con los datos del jugador de hoy.</summary>
        private void LogTransfer(TransferLogKind kind, Player p, int? sellerId, int? buyerId, long fee)
        {
            int seller = sellerId ?? 0, buyer = buyerId ?? 0, user = Data.UserClubId;
            _transferLog.Add(new TransferLogEntry
            {
                Date = Data.Today.Date, Kind = kind, PlayerId = p.Id, Player = Clean(FullName(p)), Position = p.Position, Age = p.AgeOn(Data.Today),
                Rating = user != 0 && buyer == user ? (int)Math.Round(RosterFactory.DisplayRating(p.Attributes, p.Position)) : VisibleRating(p), SellerClubId = seller, Seller = ClubName(seller),
                BuyerClubId = buyer, Buyer = ClubName(buyer), Fee = fee, Mine = user == 0 ? 0 : buyer == user ? 1 : seller == user ? -1 : 0
            });
        }

        private string ClubName(int clubId) => clubId == 0 ? string.Empty : Clean(Data.Club(clubId)?.Name);

        // Un libre que firma con un club de la computadora solo se anota si es conocido: los clubes completan el plantel con decenas de jugadores por año.
        private void LogFreeAgent(Player p, int clubId)
        {
            if (clubId == Data.UserClubId || RosterFactory.DisplayRating(p.Attributes, p.Position) >= _cfg.Career.TransferLog.FreeAgentMinRating)
            {
                LogTransfer(TransferLogKind.FreeAgent, p, null, clubId, 0);
            }
        }

        // De los demás clubes se guardan los últimos mercados; lo del club del usuario queda para siempre.
        private void TrimTransferLog()
        {
            int keep = Math.Max(1, _cfg.Career.TransferLog.KeepPeriods);
            List<TransferPeriod> periods = TransferPeriods();
            if (periods.Count > keep)
            {
                TransferPeriod oldest = periods[keep - 1];
                _transferLog.RemoveAll(e => e.Mine == 0 && PeriodOf(e.Date).CompareTo(oldest) < 0);
            }
        }

        private void SyncTransferLog()
        {
            TrimTransferLog();
            Data.Ops.Blobs[TransferLogKey] = string.Join(";", _transferLog.Select(e => string.Join("|",
                e.Date.Ticks.ToString(Inv), ((int)e.Kind).ToString(Inv), e.PlayerId.ToString(Inv), e.Player, e.Position.HasValue ? ((int)e.Position.Value).ToString(Inv) : string.Empty,
                e.Age.ToString(Inv), e.Rating.ToString(Inv), e.SellerClubId.ToString(Inv), e.Seller, e.BuyerClubId.ToString(Inv), e.Buyer, e.Fee.ToString(Inv), e.Mine.ToString(Inv))));
        }

        private void RestoreTransferLog()
        {
            _transferLog.Clear();
            if (!Data.Ops.Blobs.ContainsKey(TransferLogKey))
            {
                RebuildTransferLog();
                return;
            }

            foreach (string[] f in Records(TransferLogKey, TransferLogFields))
            {
                _transferLog.Add(new TransferLogEntry
                {
                    Date = new DateTime(long.Parse(f[0], Inv)), Kind = (TransferLogKind)int.Parse(f[1], Inv), PlayerId = int.Parse(f[2], Inv), Player = f[3],
                    Position = f[4].Length == 0 ? (Position?)null : (Position)int.Parse(f[4], Inv), Age = int.Parse(f[5], Inv), Rating = int.Parse(f[6], Inv),
                    SellerClubId = int.Parse(f[7], Inv), Seller = f[8], BuyerClubId = int.Parse(f[9], Inv), Buyer = f[10], Fee = long.Parse(f[11], Inv), Mine = int.Parse(f[12], Inv)
                });
            }
        }

        // ------------------------------------------------------------------ partidas de antes del historial

        /// <summary>
        /// Una partida empezada antes de que existiera el historial lo rearma con las noticias del buzón, que nunca se borran: dicen quién se fue y quién
        /// llegó, cuánto se pagó y, en los pases grandes entre otros clubes, de dónde a dónde. Lo que la noticia no decía queda sin dato, no inventado.
        /// </summary>
        private void RebuildTransferLog()
        {
            foreach (NewsItem n in _inbox.Chronological)
            {
                string[] a = n.Args ?? Array.Empty<string>();
                string Arg(int i) => i < a.Length ? a[i] : string.Empty;
                switch (n.Key)
                {
                    case "news.transfer_in":
                        AddRebuilt(n, TransferLogKind.Sale, Arg(0), string.Empty, OwnName(n), Arg(1), 1);
                        break;
                    case "news.transfer_out":
                        AddRebuilt(n, TransferLogKind.Sale, Arg(0), OwnName(n), string.Empty, Arg(1), -1);
                        break;
                    case "news.ai_deal":
                        AddRebuilt(n, TransferLogKind.Sale, Arg(0), Arg(1), Arg(2), null, 0);
                        break;
                    case "news.loan_in":
                        AddRebuilt(n, TransferLogKind.Loan, Arg(0), Arg(1), OwnName(n), "0", 1);
                        break;
                    case "news.loan_out":
                        AddRebuilt(n, TransferLogKind.Loan, Arg(0), OwnName(n), Arg(1), "0", -1);
                        break;
                    case "news.free_agent_signed":
                    case "news.precontract_joined":
                    case "news.emergency_signing":
                        AddRebuilt(n, TransferLogKind.FreeAgent, Arg(0), string.Empty, OwnName(n), "0", 1);
                        break;
                    case "news.player_released":
                    case "news.contract_expired":
                        AddRebuilt(n, TransferLogKind.Released, Arg(0), OwnName(n), string.Empty, "0", -1);
                        break;
                    case "news.leave_transfer":
                        AddRebuilt(n, TransferLogKind.Youth, Arg(0), OwnName(n), Arg(1), null, -1);
                        break;
                }
            }
        }

        private string OwnName(NewsItem n) => ClubName(n.ClubId);

        // Quién es: las noticias nombran al jugador por su identificador o por su nombre completo, según la noticia.
        private void AddRebuilt(NewsItem n, TransferLogKind kind, string who, string seller, string buyer, string fee, int mine)
        {
            Player p = int.TryParse(who, NumberStyles.Integer, Inv, out int id) ? PlayerOf(id) : null;
            _transferLog.Add(new TransferLogEntry
            {
                Date = n.Date.Date, Kind = kind, PlayerId = p?.Id ?? 0, Player = Clean(p != null ? FullName(p) : id == 0 ? who : "?"), Position = p?.Position, Age = p?.AgeOn(n.Date) ?? 0,
                SellerClubId = ClubIdOf(seller), Seller = Clean(seller), BuyerClubId = ClubIdOf(buyer), Buyer = Clean(buyer),
                Fee = fee != null && long.TryParse(fee, NumberStyles.Integer, Inv, out long amount) ? amount : TransferLogEntry.UnknownFee, Mine = mine
            });
        }

        private int ClubIdOf(string name) => string.IsNullOrEmpty(name) ? 0 : Data.Clubs.Find(c => c.Name == name)?.Id ?? 0;
    }
}
