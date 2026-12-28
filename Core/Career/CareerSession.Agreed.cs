using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Football.Core.Domain;

namespace Football.Core.Career
{
    // El libro de pases (enero-febrero y julio-agosto) y los pases acordados fuera de esas fechas: se negocia todo el año, pero el jugador se mueve
    // y la plata cambia de manos recién el primer día del próximo libro (D-256).
    public sealed partial class CareerSession
    {
        private const string AgreedKey = "agreed";
        private const int AgreedFields = 19, FirstAgreedFields = 15;
        private const string DateFormat = "dd/MM/yyyy";
        private readonly List<AgreedDeal> _agreed = new List<AgreedDeal>();

        /// <summary>Hoy está abierto el libro de pases.</summary>
        public bool TransferWindowOpen => IsWindowMonth(Data.Today);

        private bool IsWindowMonth(DateTime day) => Array.IndexOf(_cfg.Career.TransferWindowMonths, day.Month) >= 0;

        /// <summary>Día en que se puede hacer un pase: hoy si el libro está abierto; si no, el primer día del próximo.</summary>
        public DateTime NextTransferDate
        {
            get
            {
                DateTime day = Data.Today.Date;
                for (int i = 0; i < MonthsInYear && !IsWindowMonth(day); i++)
                {
                    day = new DateTime(day.Year, day.Month, 1).AddMonths(1);
                }

                return day;
            }
        }

        /// <summary>Último día del libro que está abierto (o del próximo, si está cerrado).</summary>
        public DateTime TransferWindowEnd
        {
            get
            {
                DateTime open = NextTransferDate, month = new DateTime(open.Year, open.Month, 1);
                for (int i = 0; i < MonthsInYear && IsWindowMonth(month.AddMonths(1)); i++)
                {
                    month = month.AddMonths(1);
                }

                return month.AddMonths(1).AddDays(-1);
            }
        }

        /// <summary>Pases acordados que esperan a que abra el libro.</summary>
        public IReadOnlyList<AgreedDeal> AgreedDeals => _agreed;

        /// <summary>Pase acordado de un jugador (null si no tiene).</summary>
        /// <param name="playerId">Jugador.</param>
        public AgreedDeal AgreedDealOf(int playerId) => _agreed.Find(d => d.Offer.PlayerId == playerId);

        /// <summary>Plata que un club ya tiene comprometida en pases acordados, con la comisión del representante si es el del usuario.</summary>
        /// <param name="clubId">Club.</param>
        public long CommittedOnTransfers(int clubId) => _agreed.Where(d => d.Offer.BuyerClubId == clubId).Sum(CostOf);

        private long CostOf(AgreedDeal d) => d.Kind == DealKind.Loan || d.Kind == DealKind.LoanObligation ? 0L
            : DueNow(d.Offer.Fee, d.Offer.Instalments) + (d.Offer.BuyerClubId == Data.UserClubId && Data.Players.TryGetValue(d.Offer.PlayerId, out Player p) ? AgentCommissionOnFee(p, d.Offer.Fee) : 0L);

        // Anunció su retiro y el próximo libro abre después: no llega a jugar para nadie más.
        private bool RetiresBeforeTheWindow(Player p) => IsRetiringThisSeason(p.Id) && NextTransferDate.Year > Data.Today.Year;

        /// <summary>
        /// Cierra un pase: con el libro abierto se hace en el momento; si no, queda acordado, con la plata reservada, hasta que abra.
        /// </summary>
        /// <returns><see cref="DealOutcome.Done"/> o <see cref="DealOutcome.Agreed"/>.</returns>
        private DealOutcome Close(AgreedDeal deal)
        {
            int id = deal.Offer.PlayerId;
            Data.Listings.Remove(id);
            _offers.RemoveAll(o => o.Offer.PlayerId == id);
            _leaveRequests.RemoveAll(l => l.PlayerId == id);
            if (TransferWindowOpen)
            {
                Execute(deal);
                DropFallenOffers();
                return DealOutcome.Done;
            }

            deal.Agreed = Data.Today;
            _agreed.Add(deal);
            bool arrives = deal.Offer.BuyerClubId == Data.UserClubId;
            _inbox.Post(arrives ? "news.deal_agreed_in" : "news.deal_agreed_out", FullName(Data.Players[id]), Data.Club(arrives ? deal.Offer.SellerClubId : deal.Offer.BuyerClubId).Name,
                NextTransferDate.ToString(DateFormat, CultureInfo.InvariantCulture));
            DropFallenOffers(); // lo comprometido puede dejar al comprador sin plata o sin cupo para sus otras ofertas
            return DealOutcome.Agreed;
        }

        // Vendido y a la espera del libro: el que vence contrato no queda libre, ya firmó con el club que lo compró.
        private bool IsSoldAhead(int playerId)
        {
            AgreedDeal d = AgreedDealOf(playerId);
            return d != null && (d.Kind == DealKind.Sale || d.Kind == DealKind.Youth);
        }

        private void Execute(AgreedDeal deal)
        {
            TransferOffer o = deal.Offer;
            if (deal.Kind == DealKind.Youth)
            {
                MoveYouth(o);
                return;
            }

            if (deal.Kind != DealKind.Sale)
            {
                StartLoan(Data.Players[o.PlayerId], o.SellerClubId, o.BuyerClubId, deal.WageShare, deal.Kind == DealKind.LoanObligation, deal.PurchaseFee, deal.MinMinutes);
                return;
            }

            Transfer(o, deal.UsesBuyback ? TransferLogKind.Buyback : TransferLogKind.Sale);
            if (deal.Wage > 0 && Data.Players[o.PlayerId].Contract is Contract signed)
            {
                signed.WeeklyWage = deal.Wage;
                signed.ExpiresOn = ContractEnd(deal.Years);
                signed.Promise = deal.Role;
            }

            if (deal.UsesBuyback)
            {
                Data.Buybacks.RemoveAll(b => b.PlayerId == o.PlayerId && b.ClubId == o.BuyerClubId);
            }

            if (deal.BuybackYears > 0)
            {
                Data.Buybacks.Add(new BuybackClause
                {
                    PlayerId = o.PlayerId, ClubId = o.SellerClubId, HolderClubId = o.BuyerClubId, Fee = (long)(o.Fee * (double)deal.BuybackFactor),
                    Expires = Data.Today.AddYears(Math.Min(deal.BuybackYears, _cfg.Career.BuybackMaxYears))
                });
            }
        }

        /// <summary>
        /// Con el libro abierto se hacen los pases acordados, primero los que se van. Se cae el que ya no se puede hacer (el jugador se retiró o cambió de club,
        /// no quedó cupo de extranjeros o la caja no alcanza), sin que nadie pague nada.
        /// </summary>
        private void CompleteAgreedDeals()
        {
            if (_agreed.Count == 0 || !TransferWindowOpen)
            {
                return;
            }

            List<AgreedDeal> due = _agreed.OrderBy(d => d.Offer.BuyerClubId == Data.UserClubId ? 1 : 0).ThenBy(d => d.Offer.PlayerId).ToList();
            _agreed.Clear();
            foreach (AgreedDeal d in due)
            {
                TransferOffer o = d.Offer;
                bool possible = Data.Players.TryGetValue(o.PlayerId, out Player p) && p.ClubId == o.SellerClubId && p.Contract != null && LoanOf(p.Id) == null
                                && !WouldBreakForeignQuota(p, o.BuyerClubId) && (o.BuyerClubId != Data.UserClubId || Data.Finances[o.BuyerClubId].Cash >= CostOf(d));
                if (possible)
                {
                    Execute(d);
                }
                else if (o.BuyerClubId == Data.UserClubId || o.SellerClubId == Data.UserClubId)
                {
                    _inbox.Post("news.deal_failed", p != null ? FullName(p) : "?");
                }
            }
        }

        private void SyncAgreed()
        {
            Data.Ops.Blobs[AgreedKey] = string.Join(";", _agreed.Select(d => string.Join("|",
                d.Offer.PlayerId.ToString(Inv), d.Offer.BuyerClubId.ToString(Inv), d.Offer.SellerClubId.ToString(Inv), d.Offer.Fee.ToString(Inv),
                d.Offer.SellOnShare.ToString("R", Inv), d.Offer.AppearanceBonus.ToString(Inv), d.Offer.ReleaseClause.ToString(Inv), ((int)d.Kind).ToString(Inv),
                d.WageShare.ToString("R", Inv), d.PurchaseFee.ToString(Inv), d.MinMinutes.ToString("R", Inv), d.BuybackYears.ToString(Inv),
                d.BuybackFactor.ToString("R", Inv), d.UsesBuyback ? "1" : "0", d.Agreed.Ticks.ToString(Inv),
                d.Offer.Instalments.ToString(Inv), d.Wage.ToString(Inv), d.Years.ToString(Inv), ((int)d.Role).ToString(Inv))));
        }

        private void RestoreAgreed()
        {
            _agreed.Clear();
            foreach (string[] f in Records(AgreedKey, AgreedFields, FirstAgreedFields))
            {
                if (!Data.Players.ContainsKey(int.Parse(f[0], Inv)))
                {
                    continue;
                }

                _agreed.Add(new AgreedDeal
                {
                    Offer = new TransferOffer
                    {
                        PlayerId = int.Parse(f[0], Inv), BuyerClubId = int.Parse(f[1], Inv), SellerClubId = int.Parse(f[2], Inv), Fee = long.Parse(f[3], Inv),
                        SellOnShare = float.Parse(f[4], Inv), AppearanceBonus = long.Parse(f[5], Inv), ReleaseClause = long.Parse(f[6], Inv),
                        Instalments = f.Length > FirstAgreedFields ? int.Parse(f[15], Inv) : 0
                    },
                    Wage = f.Length > FirstAgreedFields ? long.Parse(f[16], Inv) : 0L, Years = f.Length > FirstAgreedFields ? int.Parse(f[17], Inv) : 0,
                    Role = f.Length > FirstAgreedFields ? (PlayingTimePromise)int.Parse(f[18], Inv) : PlayingTimePromise.None,
                    Kind = (DealKind)int.Parse(f[7], Inv), WageShare = float.Parse(f[8], Inv), PurchaseFee = long.Parse(f[9], Inv), MinMinutes = float.Parse(f[10], Inv),
                    BuybackYears = int.Parse(f[11], Inv), BuybackFactor = float.Parse(f[12], Inv), UsesBuyback = f[13] == "1", Agreed = new DateTime(long.Parse(f[14], Inv))
                });
            }
        }
    }
}
