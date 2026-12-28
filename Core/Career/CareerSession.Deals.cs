using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Domain;
using Football.Core.Management;
using Football.Core.MatchCore;

namespace Football.Core.Career
{
    /// <summary>Cómo se negocia un pase (vive en <c>career.json</c>): cuánto pide el que vende, qué pide el jugador y cómo se paga.</summary>
    [Serializable]
    public sealed class DealConfig
    {
        /// <summary>Lo que cambia el precio según las temporadas de contrato que le quedan al jugador (1, 2, 3 y 4 o más): al que está por quedar libre se lo vende barato.</summary>
        public float[] AskByYearsLeft = { 0.7f, 0.95f, 1.05f, 1.1f };
        /// <summary>Recargo por venderle al clásico rival.</summary>
        public float RivalSurcharge = 1.35f;
        /// <summary>Cuánto del recargo por ser figura o titular aparece también en las ofertas que recibe el usuario (0 a 1).</summary>
        public float OfferPremiumShare = 0.5f;
        /// <summary>Cuántos puntos de nivel puede bajar un titular al cambiar de club, y cuántos más si ya es veterano.</summary>
        public float StepDown = 2.5f, VeteranStepDown = 3f;
        /// <summary>Edad desde la que se lo considera veterano.</summary>
        public int VeteranAge = 31;
        /// <summary>Cuánto quiere ganar más de lo que gana hoy, y cuánto más por cada punto de prestigio que baja de club (con su tope).</summary>
        public float RaiseWanted = 0.1f, RaisePerReputation = 0.01f, RaiseMax = 0.4f;
        /// <summary>Recargo que pide para venir de otro país.</summary>
        public float AbroadWage = 1.15f;
        /// <summary>Veces que se le puede ofrecer contrato antes de que se canse, días que pasan hasta que vuelve a escuchar y días que vale el acuerdo con su club.</summary>
        public int TermsRounds = 4, RefusalDays = 30, AgreementDays = 14;
        /// <summary>Parte que se paga al firmar cuando se compra en cuotas, y cuánto más caro sale.</summary>
        public float DownShare = 0.4f, InstalmentSurcharge = 0.08f;
        /// <summary>Cuotas después del primer pago y meses entre una y otra.</summary>
        public int Instalments = 2, MonthsBetween = 6;
        /// <summary>Deuda máxima por pases en cuotas, como parte de la caja.</summary>
        public float MaxDebtShare = 0.6f;
        /// <summary>Opciones de porcentaje de una venta futura.</summary>
        public float[] SellOnOptions = { 0f, 0.1f, 0.2f, 0.3f };
        /// <summary>De las ofertas que llegan, las que vienen de clubes de otros países; cuánto más pagan, y cuánto atrae al jugador irse afuera.</summary>
        public float AbroadOfferShare = 0.3f, AbroadFeeFactor = 1.25f, AbroadDesire = 0.2f;
        /// <summary>Media del jugador respecto del nivel del club de afuera que lo quiere: desde y hasta.</summary>
        public float AbroadBelow = 3f, AbroadAbove = 6f;
        /// <summary>Posibilidad de que un club que no lo necesita igual pregunte por uno de la lista de transferibles.</summary>
        public float NoNeedChance = 0.25f;
        /// <summary>Clubes que miran al plantel del usuario en una semana con interés.</summary>
        public int BuyersPerWeek = 6;
    }

    /// <summary>Qué lugar ocupa un jugador en su plantel.</summary>
    public enum SquadPlace
    {
        /// <summary>De los mejores.</summary>
        Star,
        /// <summary>Titular.</summary>
        Starter,
        /// <summary>Suplente.</summary>
        Bench
    }

    /// <summary>Por qué un jugador no quiere venir.</summary>
    public enum WontComeReason
    {
        /// <summary>Vendría.</summary>
        None,
        /// <summary>Juega en otro país, a un nivel más alto.</summary>
        HigherLevel,
        /// <summary>Es titular en un club bastante mejor.</summary>
        BiggerClub,
        /// <summary>Se identifica con el clásico rival.</summary>
        Rival,
        /// <summary>Se cansó de negociar: hay que esperar.</summary>
        Tired
    }

    /// <summary>Lo que mira el club que vende para poner el precio.</summary>
    public struct SellerView
    {
        /// <summary>Lugar del jugador en ese plantel.</summary>
        public SquadPlace Place;
        /// <summary>Temporadas de contrato que le quedan.</summary>
        public int YearsLeft;
        /// <summary>El que compra es su clásico rival.</summary>
        public bool Rival;
        /// <summary>Multiplicador sobre el valor de mercado.</summary>
        public float Factor;
    }

    /// <summary>Pase arreglado con el club que vende: falta que el jugador acepte su contrato.</summary>
    public sealed class ClubAgreement
    {
        /// <summary>Jugador, clubes, monto, cuotas y porcentaje de venta futura.</summary>
        public TransferOffer Offer;
        /// <summary>Hasta cuándo vale.</summary>
        public DateTime Until;
        /// <summary>Contratos que el jugador ya rechazó.</summary>
        public int Rounds;
    }

    /// <summary>Un pago pendiente de un pase en cuotas.</summary>
    public sealed class DealPayment
    {
        /// <summary>Vencimiento.</summary>
        public DateTime Due;
        /// <summary>Monto.</summary>
        public long Amount;
        /// <summary>Club que paga y club que cobra.</summary>
        public int PayerId, PayeeId;
        /// <summary>Nombre del jugador.</summary>
        public string Player;
    }

    /// <summary>Derecho de un club a una parte de la próxima venta de un jugador.</summary>
    public sealed class SellOnRight
    {
        /// <summary>Jugador y club que cobra.</summary>
        public int PlayerId, ClubId;
        /// <summary>Parte de la venta (0 a 1).</summary>
        public float Share;
    }

    // Cómo se arma un pase del usuario: primero se arregla con el club (precio según la importancia del jugador, su contrato y si es el clásico rival; al contado o
    // en cuotas; con o sin parte de una venta futura) y después con el jugador (sueldo, años y rol). También quién se interesa de verdad por los del usuario.
    public sealed partial class CareerSession
    {
        private const string AgreementsKey = "club_agreements", PaymentsKey = "deal_payments", SellOnKey = "sell_on", RefusalsKey = "refusals";
        private readonly List<ClubAgreement> _agreements = new List<ClubAgreement>();
        private readonly List<DealPayment> _payments = new List<DealPayment>();
        private readonly List<SellOnRight> _sellOns = new List<SellOnRight>();
        private readonly Dictionary<int, DateTime> _refusals = new Dictionary<int, DateTime>();

        /// <summary>Parámetros de los pases.</summary>
        public DealConfig DealCfg => _cfg.Career.Deals;

        // ---- El club que vende ----

        private IEnumerable<Player> SquadAnywhere(int clubId)
        {
            OutsideClub outside = _outside?.ClubOf(clubId);
            return outside != null ? OutsideSquad(outside) : Squad(clubId);
        }

        private int RankAt(Player p, int clubId)
        {
            float mine = PlayerRatings.Overall(p.Attributes, p.Position);
            return SquadAnywhere(clubId).Count(q => q.Id != p.Id && PlayerRatings.Overall(q.Attributes, q.Position) > mine);
        }

        private SquadPlace PlaceOf(int rank) => rank < World.StarRank ? SquadPlace.Star : rank < World.StarterRank ? SquadPlace.Starter : SquadPlace.Bench;

        private float ContractFactor(Player p)
        {
            float[] by = DealCfg.AskByYearsLeft;
            return by[Clamp(ContractYearsLeft(p) - 1, 0, by.Length - 1)];
        }

        /// <summary>Cómo ve un club la venta de uno de sus jugadores al club del usuario.</summary>
        /// <param name="p">Jugador con club.</param>
        public SellerView SellerViewOf(Player p)
        {
            int rank = RankAt(p, p.ClubId.Value);
            var v = new SellerView { Place = PlaceOf(rank), YearsLeft = ContractYearsLeft(p), Rival = RivalryBetween(p.ClubId.Value, Data.UserClubId) == RivalryLevel.Classic };
            v.Factor = SellingPremium(rank) * ContractFactor(p) * (v.Rival ? DealCfg.RivalSurcharge : 1f);
            return v;
        }

        /// <summary>Lo que pide el club por un jugador, al contado (la cláusula de rescisión es el tope).</summary>
        /// <param name="p">Jugador con club.</param>
        public long AskingPriceOf(Player p)
        {
            long ask = (long)(_market.AskingPrice(p, ProfileOf(p.ClubId.Value), Data.Today) * (double)SellerViewOf(p).Factor), clause = p.Contract?.ReleaseClause ?? 0;
            return clause > 0 ? Math.Min(ask, clause) : ask;
        }

        // ---- El jugador ----

        /// <summary>Por qué un jugador de otro club no vendría al del usuario.</summary>
        /// <param name="p">Jugador.</param>
        public WontComeReason WhyWontCome(Player p)
        {
            if (p?.ClubId == null || !HasClub || p.ClubId == Data.UserClubId)
            {
                return WontComeReason.None;
            }

            if (_refusals.TryGetValue(p.Id, out DateTime until) && Data.Today < until)
            {
                return WontComeReason.Tired;
            }

            if (OutsideMarket.IsOutsideClub(p.ClubId.Value))
            {
                return RefusalMargin(p) > 0f ? WontComeReason.HigherLevel : WontComeReason.None;
            }

            if (RivalryBetween(p.ClubId.Value, Data.UserClubId) == RivalryLevel.Classic && (p.Personality == PersonalityTrait.Loyal || p.Personality == PersonalityTrait.Leader))
            {
                return WontComeReason.Rival;
            }

            float drop = DealCfg.StepDown + (p.AgeOn(Data.Today) >= DealCfg.VeteranAge ? DealCfg.VeteranStepDown : 0f);
            SquadStanding his = StandingOf(Squad(p.ClubId.Value));
            return his.Ranked.IndexOf(p) is int rank && rank >= 0 && rank < World.StarterRank && StandingOf(Squad(Data.UserClubId)).Level < his.Level - drop
                ? WontComeReason.BiggerClub : WontComeReason.None;
        }

        /// <summary>Hasta cuándo no escucha ofertas un jugador que se cansó de negociar.</summary>
        /// <param name="playerId">Jugador.</param>
        public DateTime RefusesUntil(int playerId) => _refusals.TryGetValue(playerId, out DateTime until) ? until : Data.Today;

        /// <summary>Pase arreglado con el club, a la espera del jugador (null si no hay).</summary>
        /// <param name="playerId">Jugador.</param>
        public ClubAgreement AgreementOf(int playerId) => _agreements.Find(a => a.Offer.PlayerId == playerId && a.Until >= Data.Today);

        /// <summary>Lo que pide un jugador de otro club para firmar: gana más que hoy, y todavía más si baja de categoría o deja su país.</summary>
        /// <param name="p">Jugador.</param>
        public RenewalDemand TermsDemand(Player p)
        {
            RenewalDemand want = FreeAgentDemand(p);
            if (p.ClubId.HasValue && p.Contract != null)
            {
                DealConfig c = DealCfg;
                float drop = Math.Max(0f, ReputationOf(p.ClubId.Value) - ReputationOf(Data.UserClubId));
                double wage = p.Contract.WeeklyWage * (1.0 + Math.Min(c.RaiseMax, c.RaiseWanted + drop * c.RaisePerReputation));
                want.Wage = OutsideMarket.IsOutsideClub(p.ClubId.Value) ? (long)(want.Wage * (double)c.AbroadWage) : Math.Max(want.Wage, (long)wage);
            }

            return want;
        }

        private OfferResponse Agree(TransferOffer offer)
        {
            _agreements.RemoveAll(a => a.Offer.PlayerId == offer.PlayerId);
            _agreements.Add(new ClubAgreement { Offer = offer, Until = Data.Today.AddDays(DealCfg.AgreementDays) });
            return OfferResponse.Accepted;
        }

        /// <summary>
        /// Le ofrece contrato al jugador después de arreglar con su club. Si acepta se cierra el pase (con el libro cerrado, queda acordado hasta que abra); si no, dice
        /// qué quiere. Después de varias ofertas que no lo convencen se cansa y el arreglo se cae.
        /// </summary>
        /// <param name="playerId">Jugador.</param>
        /// <param name="wage">Sueldo semanal.</param>
        /// <param name="years">Años de contrato.</param>
        /// <param name="role">Rol que se le promete.</param>
        public FreeAgentReply NegotiateTerms(int playerId, long wage, int years, PlayingTimePromise role)
        {
            var reply = new FreeAgentReply { Outcome = ContractOutcome.NotAvailable };
            ClubAgreement a = AgreementOf(playerId);
            Player p = PlayerOf(playerId);
            if (a == null || p == null || p.ClubId != a.Offer.SellerClubId)
            {
                return reply;
            }

            RenewalDemand want = TermsDemand(p);
            reply.CounterWage = want.Wage;
            reply.CounterYears = want.Years;
            reply.CounterRole = want.Role;
            OfferBlock block = CheckOffer(playerId, a.Offer.Fee, a.Offer.Instalments);
            if (years < 1 || years > _cfg.Career.MaxContractYears || block == OfferBlock.ForeignQuota || block == OfferBlock.OverBudget)
            {
                reply.Outcome = block == OfferBlock.ForeignQuota ? ContractOutcome.ForeignQuota : block == OfferBlock.OverBudget ? ContractOutcome.OverTransferBudget : ContractOutcome.InvalidYears;
                return reply;
            }

            if (block != OfferBlock.None)
            {
                return reply;
            }

            if (wage > FreeWages)
            {
                reply.Outcome = ContractOutcome.NoBudget;
                return reply;
            }

            float satisfaction = Satisfaction(p, want, wage, years, role, out TalkReason worst);
            reply.Reason = worst;
            if (satisfaction < -want.Flexibility)
            {
                reply.Outcome = ContractOutcome.Unhappy;
                if (++a.Rounds >= DealCfg.TermsRounds)
                {
                    _agreements.Remove(a);
                    _refusals[playerId] = Data.Today.AddDays(DealCfg.RefusalDays);
                    reply.Outcome = ContractOutcome.WalkedAway;
                }

                return reply;
            }

            _agreements.Remove(a);
            BringIn(playerId);
            Close(new AgreedDeal { Offer = a.Offer, Wage = wage, Years = years, Role = role });
            reply.Outcome = ContractOutcome.Accepted;
            return reply;
        }

        // ---- Cuotas ----

        /// <summary>Total que se paga por un pase de <paramref name="cash"/> pesos al contado si se hace en cuotas.</summary>
        /// <param name="cash">Precio al contado.</param>
        public long WithInstalments(long cash) => (long)(cash * (1.0 + DealCfg.InstalmentSurcharge));

        /// <summary>Lo que hay que poner al firmar.</summary>
        /// <param name="fee">Total del pase.</param>
        /// <param name="instalments">Cuotas posteriores (0 = al contado).</param>
        public long DueNow(long fee, int instalments) => instalments > 0 ? (long)(fee * (double)DealCfg.DownShare) : fee;

        /// <summary>Pagos pendientes de pases en cuotas del club del usuario (por pagar y por cobrar), del más próximo al más lejano.</summary>
        public List<DealPayment> DealPayments => _payments.Where(x => x.PayerId == Data.UserClubId || x.PayeeId == Data.UserClubId).OrderBy(x => x.Due).ToList();

        /// <summary>Lo que debe el club del usuario por pases en cuotas.</summary>
        public long OwedOnTransfers => HasClub ? _payments.Where(x => x.PayerId == Data.UserClubId).Sum(x => x.Amount) : 0L;

        /// <summary>Lo que le deben al club del usuario por pases en cuotas.</summary>
        public long DueToUs => HasClub ? _payments.Where(x => x.PayeeId == Data.UserClubId).Sum(x => x.Amount) : 0L;

        private void Pay(int payerId, int payeeId, long amount)
        {
            if (Data.Finances.TryGetValue(payerId, out ClubFinances payer)) // de los clubes de afuera de la liga no se llevan las cuentas
            {
                payer.TransferBudget = Math.Max(0, payer.TransferBudget - amount);
                payer.Record(Data.Today, FinanceCategory.Transfers, -amount);
            }

            if (Data.Finances.TryGetValue(payeeId, out ClubFinances payee))
            {
                payee.TransferBudget += amount;
                payee.Record(Data.Today, FinanceCategory.Transfers, amount);
            }
        }

        /// <summary>Paga un pase: todo junto o la primera parte, con las cuotas agendadas; y le da su parte al club que tenía un porcentaje de esta venta.</summary>
        private void Settle(TransferOffer o, Player p)
        {
            long now = DueNow(o.Fee, o.Instalments), rest = o.Fee - now;
            Pay(o.BuyerClubId, o.SellerClubId, now);
            for (int i = 1; i <= o.Instalments; i++)
            {
                long part = i == o.Instalments ? rest : rest / (o.Instalments - i + 1);
                rest -= part;
                _payments.Add(new DealPayment { Due = Data.Today.AddMonths(DealCfg.MonthsBetween * i), Amount = part, PayerId = o.BuyerClubId, PayeeId = o.SellerClubId, Player = Clean(FullName(p)) });
            }

            SellOnRight right = _sellOns.Find(r => r.PlayerId == o.PlayerId);
            _sellOns.Remove(right);
            if (right != null && right.ClubId != o.BuyerClubId && right.ClubId != o.SellerClubId)
            {
                long share = (long)(o.Fee * (double)right.Share);
                Pay(o.SellerClubId, right.ClubId, share);
                if (right.ClubId == Data.UserClubId || o.SellerClubId == Data.UserClubId)
                {
                    _inbox.Post(right.ClubId == Data.UserClubId ? "news.sell_on_in" : "news.sell_on_out", FullName(p), FormatMoney(share),
                        Data.Club(right.ClubId == Data.UserClubId ? o.SellerClubId : right.ClubId)?.Name ?? string.Empty);
                }
            }

            if (o.SellOnShare > 0f && !OutsideMarket.IsOutsideClub(o.BuyerClubId))
            {
                _sellOns.Add(new SellOnRight { PlayerId = o.PlayerId, ClubId = o.SellerClubId, Share = o.SellOnShare });
            }
        }

        /// <summary>Parte de la próxima venta de un jugador que le corresponde a otro club (null si no hay).</summary>
        /// <param name="playerId">Jugador.</param>
        public SellOnRight SellOnOf(int playerId) => _sellOns.Find(r => r.PlayerId == playerId);

        /// <summary>Cada día: vencen las cuotas y los arreglos con clubes que no se cerraron.</summary>
        private void DealsDay()
        {
            foreach (DealPayment due in _payments.Where(x => x.Due <= Data.Today).OrderBy(x => x.Due).ToList())
            {
                _payments.Remove(due);
                Pay(due.PayerId, due.PayeeId, due.Amount);
                if (HasClub && (due.PayerId == Data.UserClubId || due.PayeeId == Data.UserClubId))
                {
                    _inbox.Post(due.PayerId == Data.UserClubId ? "news.instalment_paid" : "news.instalment_in", due.Player, FormatMoney(due.Amount),
                        Data.Club(due.PayerId == Data.UserClubId ? due.PayeeId : due.PayerId)?.Name ?? string.Empty);
                }
            }

            _agreements.RemoveAll(a => a.Until < Data.Today || !HasClub);
            foreach (int id in _refusals.Where(r => r.Value <= Data.Today).Select(r => r.Key).ToList())
            {
                _refusals.Remove(id);
            }
        }

        // ---- Quién se interesa por los del usuario ----

        // Lo que puede poner un club hoy en un pase (a los de afuera de la liga no se les llevan las cuentas).
        private long BuyingPower(int clubId) => Data.Finances.ContainsKey(clubId) ? FreeBudget(clubId) : long.MaxValue / 4;

        // Al club le sirve: es de su nivel y entraría entre los titulares de su línea (o, para uno de la lista, en la rotación).
        private bool Needs(SquadStanding squad, Player p, bool rotation)
        {
            float rating = PlayerRatings.Overall(p.Attributes, p.Position);
            PitchLine line = PlayerRatings.LineOf(p.Position);
            return rating >= squad.Level - (rotation ? World.FreeBelowLevel : World.BelowLevel) && rating <= squad.Level + World.AboveLevel
                && squad.Better(line, rating) < World.StartersPerLine[(int)line] + (rotation ? World.FreeBackups[(int)line] : 0);
        }

        // Clubes de otros países a los que les serviría, sin contar los que ya no participan del mercado.
        private List<Club> AbroadBuyers(Player p)
        {
            float rating = RosterFactory.DisplayRating(p.Attributes, p.Position);
            return _outside == null || Data.TournamentOnly ? new List<Club>()
                : _outside.Clubs.Where(c => !c.Argentine && rating >= c.Level - DealCfg.AbroadBelow && rating <= c.Level + DealCfg.AbroadAbove).Select(c => c.Club).ToList();
        }

        // Lo que ofrece un club: su costumbre, algo más por una figura, menos si se le vence el contrato y más si viene de afuera.
        private long OfferedFee(Player p, long basis, float factor, int buyerId)
        {
            double premium = 1.0 + (SellingPremium(RankInSquad(p)) - 1.0) * DealCfg.OfferPremiumShare;
            return Rounded(basis * factor * premium * ContractFactor(p) * (OutsideMarket.IsOutsideClub(buyerId) ? DealCfg.AbroadFeeFactor : 1f));
        }

        // Arma una oferta de compra que el club puede cumplir: al contado o, si no le da, en cuotas. Null si ni así.
        private TransferOffer SaleOffer(Player p, int buyerId, long fee)
        {
            var o = new TransferOffer { PlayerId = p.Id, BuyerClubId = buyerId, SellerClubId = Data.UserClubId, Fee = fee };
            long power = BuyingPower(buyerId);
            if (fee > power)
            {
                o.Instalments = DealCfg.Instalments;
                o.Fee = Rounded(WithInstalments(fee));
            }

            return DueNow(o.Fee, o.Instalments) <= power ? o : null;
        }

        private void PostOffer(TransferOffer o, Player p)
        {
            Club buyer = Data.Club(o.BuyerClubId);
            if (OutsideMarket.IsOutsideClub(buyer.Id))
            {
                _inbox.Post("news.offer_abroad", buyer.Name, FullName(p), Num(o.Fee), buyer.Country);
            }
            else
            {
                _inbox.Post("news.offer_received", buyer.Name, FullName(p), Num(o.Fee));
            }
        }

        /// <summary>Al terminar la temporada, el que se fue a jugar afuera deja de seguirse: hace su carrera allá.</summary>
        private void ForgetSoldAbroad()
        {
            foreach (Player p in Data.Players.Values.Where(p => p.ClubId.HasValue && OutsideMarket.IsOutsideClub(p.ClubId.Value) && !OutsideMarket.Owns(p.Id) && LoanOf(p.Id) == null).ToList())
            {
                p.ClubId = null;
                p.Contract = null;
                Data.Ops.Retired.Add(p.Id); // no vuelve a la bolsa de libres
            }
        }

        // ---- Guardado ----

        private void SyncDeals()
        {
            Data.Ops.Blobs[AgreementsKey] = string.Join(";", _agreements.Select(a => string.Join("|", a.Offer.PlayerId.ToString(Inv), a.Offer.SellerClubId.ToString(Inv), a.Offer.Fee.ToString(Inv),
                a.Offer.SellOnShare.ToString("R", Inv), a.Offer.Instalments.ToString(Inv), a.Until.Ticks.ToString(Inv), a.Rounds.ToString(Inv))));
            Data.Ops.Blobs[PaymentsKey] = string.Join(";", _payments.Select(x => string.Join("|", x.Due.Ticks.ToString(Inv), x.Amount.ToString(Inv), x.PayerId.ToString(Inv), x.PayeeId.ToString(Inv), x.Player)));
            Data.Ops.Blobs[SellOnKey] = string.Join(";", _sellOns.Select(r => string.Join("|", r.PlayerId.ToString(Inv), r.ClubId.ToString(Inv), r.Share.ToString("R", Inv))));
            Data.Ops.Blobs[RefusalsKey] = string.Join(";", _refusals.OrderBy(r => r.Key).Select(r => r.Key.ToString(Inv) + "|" + r.Value.Ticks.ToString(Inv)));
        }

        private void RestoreDeals()
        {
            _agreements.Clear();
            _payments.Clear();
            _sellOns.Clear();
            _refusals.Clear();
            foreach (string[] f in Records(AgreementsKey, 7))
            {
                _agreements.Add(new ClubAgreement
                {
                    Offer = new TransferOffer
                    {
                        PlayerId = int.Parse(f[0], Inv), BuyerClubId = Data.UserClubId, SellerClubId = int.Parse(f[1], Inv), Fee = long.Parse(f[2], Inv),
                        SellOnShare = float.Parse(f[3], Inv), Instalments = int.Parse(f[4], Inv)
                    },
                    Until = new DateTime(long.Parse(f[5], Inv)), Rounds = int.Parse(f[6], Inv)
                });
            }

            foreach (string[] f in Records(PaymentsKey, 5))
            {
                _payments.Add(new DealPayment { Due = new DateTime(long.Parse(f[0], Inv)), Amount = long.Parse(f[1], Inv), PayerId = int.Parse(f[2], Inv), PayeeId = int.Parse(f[3], Inv), Player = f[4] });
            }

            foreach (string[] f in Records(SellOnKey, 3))
            {
                _sellOns.Add(new SellOnRight { PlayerId = int.Parse(f[0], Inv), ClubId = int.Parse(f[1], Inv), Share = float.Parse(f[2], Inv) });
            }

            foreach (string[] f in Records(RefusalsKey, 2))
            {
                _refusals[int.Parse(f[0], Inv)] = new DateTime(long.Parse(f[1], Inv));
            }
        }
    }
}
