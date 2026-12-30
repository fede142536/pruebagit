using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Domain;
using Football.Core.Management;

namespace Football.Core.Career
{
    // Lista de transferibles y cedibles, ofertas de otros clubes (por los de la lista y por los que no lo están), la conversación con el jugador,
    // préstamos (los que cedés y los que pedís), compra obligatoria y cláusula de recompra.
    public sealed partial class CareerSession
    {
        // ------------------------------------------------------------------ lista de transferibles y cedibles

        /// <summary>Fracción del sueldo que paga el usuario al pedir un préstamo desde el mercado.</summary>
        public float LoanRequestWageShare => _cfg.Career.LoanWageShareMax;

        /// <summary>Datos de un jugador en la lista (null si no está).</summary>
        /// <param name="playerId">Jugador.</param>
        public TransferListing ListingOf(int playerId) => Data.Listings.TryGetValue(playerId, out TransferListing l) ? l : null;

        /// <summary>Precio que se pide por defecto: su valor de mercado por <see cref="CareerConfig.ListedAskFactor"/>.</summary>
        /// <param name="p">Jugador.</param>
        public long SuggestedAsk(Player p) => (long)(_market.Value(p, Data.Today) * (double)_cfg.Career.ListedAskFactor);

        /// <summary>
        /// Pone o saca a un jugador del club de la lista: transferible (venta), cedible (préstamo) o los dos. Con los dos en falso se saca.
        /// </summary>
        /// <param name="playerId">Jugador del usuario.</param>
        /// <param name="forSale">Se acepta venderlo.</param>
        /// <param name="forLoan">Se acepta cederlo a préstamo.</param>
        /// <param name="askingPrice">Precio que se pide por la venta; 0 = el sugerido (o el que ya tenía).</param>
        /// <returns>Falso si el jugador no es del plantel del usuario, está prestado o ya tiene un pase acordado.</returns>
        public bool SetListing(int playerId, bool forSale, bool forLoan, long askingPrice = 0)
        {
            if (!Data.Players.TryGetValue(playerId, out Player p) || p.ClubId != Data.UserClubId || LoanOf(playerId) != null || AgreedDealOf(playerId) != null)
            {
                return false;
            }

            if (!forSale && !forLoan)
            {
                Data.Listings.Remove(playerId);
                return true;
            }

            TransferListing l = ListingOf(playerId);
            if (l == null)
            {
                l = new TransferListing { PlayerId = playerId, Date = Data.Today };
                Data.Listings[playerId] = l;
            }

            l.ForSale = forSale;
            l.ForLoan = forLoan;
            l.AskingPrice = askingPrice > 0 ? askingPrice : l.AskingPrice > 0 ? l.AskingPrice : SuggestedAsk(p);
            _offers.RemoveAll(o => o.Offer.PlayerId == playerId && !o.Listed); // lo que llegó antes ya no es lo mismo
            return true;
        }

        // ------------------------------------------------------------------ ofertas que llegan

        /// <summary>Días que le quedan a una oferta recibida antes de que el club se arrepienta.</summary>
        /// <param name="offer">Oferta pendiente.</param>
        public int OfferDaysLeft(PendingOffer offer) => DaysUntil(offer.Received.AddDays(_cfg.Career.OfferValidDays));

        // Presupuesto de un comprador de la computadora sin lo que ya comprometió.
        private long FreeBudget(int clubId) => Data.Finances[clubId].TransferBudget - CommittedOnTransfers(clubId);

        private bool CanBeWanted(Player p) => LoanOf(p.Id) == null && AgreedDealOf(p.Id) == null && !RetiresBeforeTheWindow(p);

        // Por qué una oferta ya no se puede firmar (clave de la noticia), o null si sigue en pie: el comprador se quedó sin cupo de extranjeros o sin presupuesto.
        private string FallenKey(PendingOffer o, Player p) =>
            WouldBreakForeignQuota(p, o.Offer.BuyerClubId) ? "news.offer_fell_quota"
            : o.Kind == DealKind.Sale && BuyingPower(o.Offer.BuyerClubId) < DueNow(o.Offer.Fee, o.Offer.Instalments) ? "news.offer_fell_budget" : null;

        /// <summary>Retira de la mesa las ofertas que el comprador ya no puede cumplir y lo avisa: lo que queda en la lista siempre se puede firmar.</summary>
        private void DropFallenOffers()
        {
            for (int i = _offers.Count - 1; i >= 0; i--)
            {
                PendingOffer o = _offers[i];
                if (!Data.Players.TryGetValue(o.Offer.PlayerId, out Player p) || p.ClubId != Data.UserClubId)
                {
                    _offers.RemoveAt(i);
                    continue;
                }

                string key = FallenKey(o, p);
                if (key != null)
                {
                    _offers.RemoveAt(i);
                    _inbox.Post(key, Data.Club(o.Offer.BuyerClubId).Name, FullName(p));
                }
            }
        }

        private void RivalOffers()
        {
            if (Data.TournamentOnly)
            {
                return;
            }

            CareerConfig cc = _cfg.Career;
            _offers.RemoveAll(o => OfferDaysLeft(o) <= 0);
            float interest = TransferWindowOpen ? 1f : cc.ClosedWindowOfferScale; // fuera de fecha también se interesan, pero menos seguido
            // Primero, los de la lista: cada uno puede recibir una oferta por semana (más probable que por los demás).
            foreach (TransferListing l in Data.Listings.Values.OrderBy(x => x.PlayerId).ToList())
            {
                if (!_dayRng.Chance(cc.ListedOfferChancePerWeek * interest) || _offers.Any(o => o.Offer.PlayerId == l.PlayerId))
                {
                    continue;
                }

                if (Data.Players.TryGetValue(l.PlayerId, out Player listed) && listed.ClubId == Data.UserClubId && CanBeWanted(listed))
                {
                    MakeOfferFor(listed, l);
                }
            }

            // Después, los que no están en la lista: preguntan solo los clubes a los que les serviría alguno (o, a veces, uno de otro país).
            if (!_dayRng.Chance(cc.RivalOfferChancePerWeek * interest))
            {
                return;
            }

            List<Player> wanted = Squad(Data.UserClubId).Where(p => !Data.Listings.ContainsKey(p.Id) && CanBeWanted(p) && _offers.All(o => o.Offer.PlayerId != p.Id)).ToList();
            float level = StandingOf(Squad(Data.UserClubId)).Level;
            if (_dayRng.Chance(DealCfg.AbroadOfferShare))
            {
                List<Player> exportable = wanted.Where(p => p.AgeOn(Data.Today) <= World.MaxAge && AbroadBuyers(p).Count > 0).ToList();
                if (exportable.Count > 0)
                {
                    Player best = TransferMarket.AiTarget((ClubProfile)_dayRng.NextInt(0, 2), exportable, Data.Today); // afuera buscan figuras hechas o juveniles con futuro
                    List<Club> abroad = AbroadBuyers(best);
                    OfferForUnlisted(best, abroad[_dayRng.NextInt(0, abroad.Count)]);
                }

                return;
            }

            List<Club> others = Data.Clubs.Where(c => c.Id != Data.UserClubId && FreeBudget(c.Id) > 0).OrderBy(c => c.Id).ToList();
            for (int i = 0; i < DealCfg.BuyersPerWeek && others.Count > 0; i++)
            {
                Club buyer = others[_dayRng.NextInt(0, others.Count)];
                others.Remove(buyer);
                SquadStanding squad = StandingOf(Squad(buyer.Id));
                Player target = TransferMarket.AiTarget(ProfileOf(buyer.Id), wanted.Where(p => Needs(squad, p, false) && WouldLeaveFor(squad.Level, level, RankInSquad(p)) && !WouldBreakForeignQuota(p, buyer.Id)), Data.Today);
                if (target != null && OfferForUnlisted(target, buyer))
                {
                    return;
                }
            }
        }

        private bool OfferForUnlisted(Player target, Club buyer)
        {
            CareerConfig cc = _cfg.Career;
            TransferOffer o = SaleOffer(target, buyer.Id, OfferedFee(target, _market.Value(target, Data.Today), Factor(cc.UnlistedOfferMean, cc.UnlistedOfferSpread, buyer.Id), buyer.Id));
            if (o == null)
            {
                return false;
            }

            _offers.Add(new PendingOffer { Received = Data.Today, Kind = DealKind.Sale, Stance = StanceFor(target, buyer.Id), Offer = o });
            PostOffer(o, target);
            return true;
        }

        /// <summary>Oferta de un club (que puede pagarla) por un jugador de la lista: compra o préstamo según lo que se aceptó.</summary>
        private void MakeOfferFor(Player p, TransferListing l)
        {
            CareerConfig cc = _cfg.Career;
            bool loan = l.ForLoan && (!l.ForSale || _dayRng.Chance(cc.ListedLoanShare));
            long value = _market.Value(p, Data.Today);
            List<Club> able = Data.Clubs.Where(c => c.Id != Data.UserClubId && !WouldBreakForeignQuota(p, c.Id) && (loan || FreeBudget(c.Id) >= DueNow((long)(value * 0.6), DealCfg.Instalments))).ToList();
            List<Club> candidates = able.Where(c => Needs(StandingOf(Squad(c.Id)), p, true)).ToList(); // a los que les serviría
            if (!loan && p.AgeOn(Data.Today) <= World.MaxAge && _dayRng.Chance(DealCfg.AbroadOfferShare) && AbroadBuyers(p) is List<Club> abroad && abroad.Count > 0)
            {
                candidates = abroad;
            }

            if (candidates.Count == 0 && _dayRng.Chance(DealCfg.NoNeedChance))
            {
                candidates = able; // de vez en cuando pregunta alguien que no lo necesita
            }

            if (candidates.Count == 0)
            {
                return;
            }

            Club buyer = candidates[_dayRng.NextInt(0, candidates.Count)];
            float factor = Factor(cc.ListedOfferMean, cc.ListedOfferSpread, buyer.Id);
            var offer = new PendingOffer { Received = Data.Today, Listed = true, Stance = PlayerStance.Open };
            long fee = (long)(l.AskingPrice * factor);
            if (loan)
            {
                bool obligation = _dayRng.Chance(cc.LoanObligationChance);
                long purchase = (long)(value * Factor(cc.UnlistedOfferMean, cc.UnlistedOfferSpread * 0.5f, buyer.Id));
                if (obligation && FreeBudget(buyer.Id) < purchase)
                {
                    obligation = false;
                }

                offer.Kind = obligation ? DealKind.LoanObligation : DealKind.Loan;
                offer.WageShare = (float)Math.Round(cc.LoanWageShareMin + _dayRng.NextFloat() * (cc.LoanWageShareMax - cc.LoanWageShareMin), 1);
                offer.PurchaseFee = obligation ? purchase : 0;
                offer.MinMinutes = obligation ? cc.LoanMinMinutes : 0f;
                fee = 0;
            }
            else
            {
                offer.Kind = DealKind.Sale;
            }

            offer.Offer = loan ? new TransferOffer { PlayerId = p.Id, BuyerClubId = buyer.Id, SellerClubId = Data.UserClubId } : SaleOffer(p, buyer.Id, Rounded(fee));
            if (offer.Offer == null)
            {
                return;
            }

            _offers.Add(offer);
            if (offer.Kind == DealKind.Sale)
            {
                PostOffer(offer.Offer, p);
            }
            else
            {
                _inbox.Post(offer.Kind == DealKind.Loan ? "news.loan_offer" : "news.loan_offer_obligation", buyer.Name, FullName(p), Num((long)Math.Round(offer.WageShare * 100)),
                    Num(offer.PurchaseFee));
            }
        }

        /// <summary>Múltiplo que ofrece un club: media de su perfil más o menos la mitad de la dispersión (fijo por club, semana y jugador).</summary>
        private float Factor(float[] meanByProfile, float spread, int clubId)
        {
            float mean = meanByProfile[(int)ProfileOf(clubId)];
            return Math.Max(0.5f, mean + (_dayRng.NextFloat() - 0.5f) * spread);
        }

        // ------------------------------------------------------------------ qué piensa el jugador

        private int RankInSquad(Player p)
        {
            float mine = PlayerRatings.Overall(p.Attributes, p.Position);
            return Squad(Data.UserClubId).Count(q => q.Id != p.Id && PlayerRatings.Overall(q.Attributes, q.Position) > mine);
        }

        /// <summary>
        /// Qué quiere un jugador ante una oferta de otro club: se quiere ir si no es titular, si el club que lo quiere es más grande o si es ambicioso;
        /// se quiere quedar si es líder, leal o está contento. Los que están entre medio piden una mejora de contrato. Determinista por jugador y temporada.
        /// </summary>
        /// <param name="p">Jugador.</param>
        /// <param name="buyerClubId">Club que ofrece.</param>
        public PlayerStance StanceFor(Player p, int buyerClubId)
        {
            CareerConfig cc = _cfg.Career;
            float gap = (ReputationOf(buyerClubId) - ReputationOf(Data.UserClubId)) / 20f;
            float desire = 0.35f * Math.Max(-1f, Math.Min(1f, gap)) + (OutsideMarket.IsOutsideClub(buyerClubId) ? DealCfg.AbroadDesire : 0f);
            desire += RankInSquad(p) >= cc.StarterRank ? 0.45f : 0f;
            desire += p.Personality == PersonalityTrait.Ambitious ? 0.25f : p.Personality == PersonalityTrait.Loyal ? -0.3f : p.Personality == PersonalityTrait.Leader ? -0.2f : 0f;
            desire += p.AgeOn(Data.Today) >= 31 ? 0.1f : 0f;
            if (Data.Conditions.TryGetValue(p.Id, out PlayerCondition c))
            {
                desire += c.Morale >= 70f ? -0.2f : c.Morale <= 35f ? 0.25f : 0f;
            }

            desire += ((float)new Common.SeededRandom(Mix(p.Id * 977L + Data.Season * 31L + buyerClubId)).NextFloat() - 0.5f) * 0.4f;
            return desire > 0.55f ? PlayerStance.WantsOut : desire < 0.15f ? PlayerStance.WantsStay : PlayerStance.Open;
        }

        /// <summary>La conversación con el jugador sobre una oferta: qué quiere y, si dudaba, con qué sueldo se quedaría.</summary>
        /// <param name="offer">Oferta pendiente.</param>
        public PlayerTalk TalkAbout(PendingOffer offer)
        {
            Player p = Data.Players[offer.Offer.PlayerId];
            var talk = new PlayerTalk { Listed = offer.Listed, Stance = offer.Stance, KeepYears = _cfg.Career.KeepYears };
            if (p.Contract != null)
            {
                talk.KeepWage = (long)(p.Contract.WeeklyWage * (1.0 + _cfg.Career.KeepRaise));
            }

            return talk;
        }

        /// <summary>
        /// Convence a un jugador que dudaba de quedarse con una mejora de contrato (más sueldo y más años): la oferta se retira y su moral sube.
        /// Si quería irse no se queda; si ya quería quedarse no hace falta.
        /// </summary>
        /// <param name="offer">Oferta pendiente.</param>
        public DealOutcome KeepWithRaise(PendingOffer offer)
        {
            if (!_offers.Contains(offer) || offer.Listed)
            {
                return DealOutcome.Expired;
            }

            Player p = Data.Players[offer.Offer.PlayerId];
            if (offer.Stance == PlayerStance.WantsOut)
            {
                return DealOutcome.WontStay;
            }

            long wage = offer.Stance == PlayerStance.Open ? (long)(p.Contract.WeeklyWage * (1.0 + _cfg.Career.KeepRaise)) : p.Contract.WeeklyWage;
            if (WeeklyWages(Data.UserClubId) - p.Contract.WeeklyWage + wage > Data.Finances[Data.UserClubId].WeeklyWageBudget)
            {
                return DealOutcome.NoBudget;
            }

            Sign(p, wage, Math.Max(_cfg.Career.KeepYears, ContractYearsLeft(p)), p.Contract.Promise);
            Moral(p.Id, _cfg.Career.KeepMoraleBonus);
            _offers.Remove(offer);
            return DealOutcome.Done;
        }

        private void Moral(int playerId, float delta)
        {
            if (Data.Conditions.TryGetValue(playerId, out PlayerCondition c))
            {
                c.Morale = Math.Max(0f, Math.Min(100f, c.Morale + delta));
            }
        }

        // ------------------------------------------------------------------ responder

        /// <summary>
        /// Acepta una oferta: con el libro abierto el jugador se va en el momento; si no, queda acordado y se va cuando abra. Una venta puede llevar cláusula de recompra: el monto es un múltiplo del precio de venta (como mínimo
        /// <see cref="CareerConfig.BuybackMinFactor"/>) y dura hasta <paramref name="buybackYears"/> años.
        /// </summary>
        /// <param name="offer">Oferta pendiente.</param>
        /// <param name="buybackYears">Años de la cláusula de recompra (0 = sin cláusula).</param>
        /// <param name="buybackFactor">Múltiplo del precio de venta que cuesta recomprarlo.</param>
        /// <param name="sellOnShare">Parte de la próxima venta del jugador que se queda el club (0 a 1): el comprador baja lo que paga ahora (<see cref="FeeWithSellOn"/>).</param>
        public DealOutcome Accept(PendingOffer offer, int buybackYears = 0, float buybackFactor = 0f, float sellOnShare = 0f)
        {
            if (!_offers.Contains(offer) || !Data.Players.TryGetValue(offer.Offer.PlayerId, out Player p) || p.ClubId != Data.UserClubId)
            {
                _offers.Remove(offer);
                return DealOutcome.Expired;
            }

            if (FallenKey(offer, p) != null)
            {
                _offers.Remove(offer); // el comprador ya no puede cumplirla
                return DealOutcome.Expired;
            }

            if (offer.Kind == DealKind.Sale)
            {
                if (buybackYears > 0 && buybackFactor < _cfg.Career.BuybackMinFactor)
                {
                    return DealOutcome.BuybackTooLow;
                }

                if (!offer.Listed && offer.Stance == PlayerStance.WantsStay)
                {
                    Moral(p.Id, -_cfg.Career.SoldAgainstWillMorale); // se va contra su voluntad: no se lo olvida el vestuario
                }

                if (sellOnShare > 0f && CanKeepShare(offer))
                {
                    offer.Offer.Fee = FeeWithSellOn(offer, sellOnShare);
                    offer.Offer.SellOnShare = sellOnShare;
                }

                return Close(new AgreedDeal { Offer = offer.Offer, BuybackYears = CanKeepShare(offer) ? buybackYears : 0, BuybackFactor = buybackFactor });
            }

            return Close(new AgreedDeal { Offer = offer.Offer, Kind = offer.Kind, WageShare = offer.WageShare, PurchaseFee = offer.PurchaseFee, MinMinutes = offer.MinMinutes });
        }

        /// <summary>El comprador es de la partida: se puede pactar una recompra o una parte de la próxima venta (de uno que se va afuera no se sabe más).</summary>
        /// <param name="offer">Oferta pendiente.</param>
        public static bool CanKeepShare(PendingOffer offer) => offer.Kind == DealKind.Sale && !OutsideMarket.IsOutsideClub(offer.Offer.BuyerClubId);

        /// <summary>Lo que paga el comprador si el club se queda con una parte de la próxima venta.</summary>
        /// <param name="offer">Oferta de compra.</param>
        /// <param name="share">Parte (0 a 1).</param>
        public long FeeWithSellOn(PendingOffer offer, float share) => share > 0f ? Rounded(offer.Offer.Fee * (double)_market.SellOnFactor(share)) : offer.Offer.Fee;

        /// <summary>Rechaza una oferta. Si el jugador no estaba en la lista, su moral cambia según lo que quería.</summary>
        /// <param name="offer">Oferta pendiente.</param>
        public void Reject(PendingOffer offer)
        {
            if (!_offers.Remove(offer) || offer.Listed || !Data.Players.TryGetValue(offer.Offer.PlayerId, out Player p))
            {
                return;
            }

            CareerConfig cc = _cfg.Career;
            switch (offer.Stance)
            {
                case PlayerStance.WantsOut:
                    Moral(p.Id, -cc.RejectWantsOutMorale);
                    _inbox.Post("news.player_upset_stays", FullName(p));
                    break;
                case PlayerStance.Open:
                    Moral(p.Id, -cc.RejectOpenMorale);
                    break;
                default:
                    Moral(p.Id, cc.RejectWantsStayMorale);
                    break;
            }
        }

        // ------------------------------------------------------------------ préstamos

        /// <summary>Préstamo vigente de un jugador (null si no está prestado).</summary>
        /// <param name="playerId">Jugador.</param>
        public LoanRecord LoanOf(int playerId) => Data.Loans.Find(l => l.PlayerId == playerId);

        /// <summary>Jugadores del usuario cedidos a otros clubes.</summary>
        public IEnumerable<LoanRecord> LoansOut() => Data.Loans.Where(l => l.OwnerClubId == Data.UserClubId);

        /// <summary>Jugadores de otros clubes que el usuario tiene prestados.</summary>
        public IEnumerable<LoanRecord> LoansIn() => Data.Loans.Where(l => l.BorrowerClubId == Data.UserClubId);

        private void StartLoan(Player p, int ownerId, int borrowerId, float share, bool obligation, long fee, float minMinutes)
        {
            LogTransfer(TransferLogKind.Loan, p, ownerId, borrowerId, 0);
            LeaveReserve(p.Id); // un cedido juega en el primer equipo de quien lo recibe, no en su reserva
            Data.Loans.Add(new LoanRecord
            {
                PlayerId = p.Id, OwnerClubId = ownerId, BorrowerClubId = borrowerId, Start = Data.Today, BorrowerWageShare = share,
                Obligation = obligation, PurchaseFee = fee, MinMinutes = minMinutes
            });
            LeavesClub(p, ownerId);
            p.ClubId = borrowerId;
            p.ShirtNumber = 0;
            FixShirtNumbers(Data, borrowerId);
            FixShirtNumbers(Data, ownerId);
            _inbox.Post(borrowerId == Data.UserClubId ? "news.loan_in" : "news.loan_out", FullName(p), Data.Club(borrowerId == Data.UserClubId ? ownerId : borrowerId).Name);
        }

        /// <summary>
        /// Pide a un jugador de otro club a préstamo hasta fin de temporada. El club lo cede si no es de sus mejores (o es un juvenil y es de los que
        /// venden jóvenes) y si el usuario paga al menos la mitad del sueldo. Con compra obligatoria, el monto es el valor de mercado y hace falta tener
        /// ese presupuesto; al final, si el jugador jugó los minutos pedidos, se compra.
        /// </summary>
        /// <param name="playerId">Jugador.</param>
        /// <param name="wageShare">Fracción del sueldo que paga el usuario (0,5–1).</param>
        /// <param name="obligation">Con compra obligatoria.</param>
        public DealOutcome RequestLoan(int playerId, float wageShare, bool obligation)
        {
            CareerConfig cc = _cfg.Career;
            Player p = PlayerOf(playerId);
            if (p == null || !p.ClubId.HasValue || p.ClubId == Data.UserClubId || LoanOf(playerId) != null || p.Contract == null
                || IsInReserve(playerId) || AgreedDealOf(playerId) != null || RetiresBeforeTheWindow(p)) // los juveniles de la reserva ajena no se ceden
            {
                return DealOutcome.Expired;
            }

            if (IsBannedFromSigning(Data.UserClubId))
            {
                return DealOutcome.Banned;
            }

            if (WouldBreakForeignQuota(p, Data.UserClubId))
            {
                return DealOutcome.ForeignQuota;
            }

            if (WouldRefuseToCome(p))
            {
                return DealOutcome.NotInterested;
            }

            int owner = p.ClubId.Value;
            float mine = PlayerRatings.Overall(p.Attributes, p.Position);
            OutsideClub outside = _outside?.ClubOf(owner);
            int rank = (outside != null ? OutsideSquad(outside) : Squad(owner)).Count(q => q.Id != p.Id && PlayerRatings.Overall(q.Attributes, q.Position) > mine);
            bool youth = ProfileOf(owner) == ClubProfile.YouthSeller && p.AgeOn(Data.Today) <= 21;
            if ((rank < cc.LoanLenderRank && !youth) || wageShare < cc.LoanWageShareMin)
            {
                return DealOutcome.Rejected;
            }

            long fee = obligation ? _market.Value(p, Data.Today) : 0;
            if (obligation && fee > SpendableOnTransfers(Data.UserClubId))
            {
                return DealOutcome.NoBudget;
            }

            long extra = (long)(p.Contract.WeeklyWage * wageShare);
            if (WeeklyWages(Data.UserClubId) + extra > Data.Finances[Data.UserClubId].WeeklyWageBudget)
            {
                return DealOutcome.NoBudget;
            }

            BringIn(playerId);
            return Close(new AgreedDeal
            {
                Offer = new TransferOffer { PlayerId = playerId, BuyerClubId = Data.UserClubId, SellerClubId = owner }, Kind = obligation ? DealKind.LoanObligation : DealKind.Loan,
                WageShare = wageShare, PurchaseFee = fee, MinMinutes = obligation ? cc.LoanMinMinutes : 0f
            });
        }

        /// <summary>Termina los préstamos al cerrar la temporada: vuelven a su club, o se compran si había compra obligatoria y jugaron los minutos pedidos.</summary>
        internal void ProcessLoansAtSeasonEnd()
        {
            foreach (LoanRecord loan in Data.Loans.ToList())
            {
                if (!Data.Players.TryGetValue(loan.PlayerId, out Player p) || p.ClubId != loan.BorrowerClubId)
                {
                    continue; // se retiró o se movió por otro lado
                }

                float minutes = Data.Conditions.TryGetValue(p.Id, out PlayerCondition c) ? c.SeasonMinutes : 0f;
                bool buy = loan.Obligation && minutes >= loan.MinMinutes && Data.Finances[loan.BorrowerClubId].TransferBudget >= loan.PurchaseFee;
                if (buy)
                {
                    Transfer(new TransferOffer { PlayerId = p.Id, BuyerClubId = loan.BorrowerClubId, SellerClubId = loan.OwnerClubId, Fee = loan.PurchaseFee }, TransferLogKind.LoanBought);
                    _inbox.Post("news.loan_bought", FullName(p), Data.Club(loan.BorrowerClubId).Name, Num(loan.PurchaseFee));
                }
                else
                {
                    LogTransfer(TransferLogKind.LoanReturn, p, loan.BorrowerClubId, loan.OwnerClubId, 0);
                    p.ClubId = loan.OwnerClubId;
                    p.ShirtNumber = 0;
                    FixShirtNumbers(Data, loan.OwnerClubId);
                    FixShirtNumbers(Data, loan.BorrowerClubId);
                    _inbox.Post("news.loan_returned", FullName(p), Data.Club(loan.BorrowerClubId == Data.UserClubId ? loan.OwnerClubId : loan.BorrowerClubId).Name);
                }
            }

            Data.Loans.Clear();
        }

        // ------------------------------------------------------------------ recompra

        /// <summary>Cláusula de recompra vigente de un jugador vendido por el usuario (null si no hay).</summary>
        /// <param name="playerId">Jugador.</param>
        public BuybackClause BuybackOf(int playerId) => Data.Buybacks.Find(b => b.PlayerId == playerId && b.Expires >= Data.Today);

        /// <summary>Ejerce la cláusula de recompra: el club que lo tiene lo vende por el monto fijado si hay presupuesto (con el libro cerrado, queda acordado hasta que abra).</summary>
        /// <param name="playerId">Jugador vendido.</param>
        public DealOutcome ExerciseBuyback(int playerId)
        {
            BuybackClause b = BuybackOf(playerId);
            if (b == null || !Data.Players.TryGetValue(playerId, out Player p) || p.ClubId != b.HolderClubId || LoanOf(playerId) != null || AgreedDealOf(playerId) != null || RetiresBeforeTheWindow(p))
            {
                return DealOutcome.Expired;
            }

            if (IsBannedFromSigning(Data.UserClubId))
            {
                return DealOutcome.Banned;
            }

            if (WouldBreakForeignQuota(p, Data.UserClubId))
            {
                return DealOutcome.ForeignQuota;
            }

            if (b.Fee + AgentCommissionOnFee(p, b.Fee) > SpendableOnTransfers(Data.UserClubId))
            {
                return DealOutcome.NoBudget;
            }

            return Close(new AgreedDeal
            {
                Offer = new TransferOffer { PlayerId = playerId, BuyerClubId = Data.UserClubId, SellerClubId = b.HolderClubId, Fee = b.Fee }, UsesBuyback = true
            });
        }

        private void ExpireBuybacks() => Data.Buybacks.RemoveAll(b => b.Expires < Data.Today);

        // ------------------------------------------------------------------ sueldos con préstamos

        /// <inheritdoc />
        public long WeeklyWages(int clubId)
        {
            long total = 0;
            Dictionary<int, LoanRecord> loans = Data.Loans.Count == 0 ? null : Data.Loans.ToDictionary(l => l.PlayerId);
            foreach (Player p in Data.Players.Values)
            {
                if (p.Contract == null)
                {
                    continue;
                }

                if (loans != null && loans.TryGetValue(p.Id, out LoanRecord loan))
                {
                    // Prestado: el que lo recibe paga una parte del sueldo y el dueño paga el resto.
                    if (loan.BorrowerClubId == clubId)
                    {
                        total += (long)(p.Contract.WeeklyWage * loan.BorrowerWageShare);
                    }
                    else if (loan.OwnerClubId == clubId)
                    {
                        total += (long)(p.Contract.WeeklyWage * (1f - loan.BorrowerWageShare));
                    }

                    continue;
                }

                if (p.ClubId == clubId)
                {
                    total += p.Contract.WeeklyWage;
                }
            }

            return total + Data.Staff.Where(s => s.ClubId == clubId).Sum(s => s.WeeklyWage);
        }
    }
}
