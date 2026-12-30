using System;
using Football.Core.Career;
using Football.Core.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// La negociación de un pase, en dos pasos y en una sola pantalla. A la izquierda, el club: por qué pide lo que pide, cuánto se ofrece, si se paga al contado o en
    /// cuotas y qué parte de una venta futura se le deja; también la cláusula y la cesión. A la derecha, el jugador: sueldo, años y rol. Un jugador libre solo tiene
    /// el segundo paso. Todo lo decide <see cref="CareerSession"/>.
    /// </summary>
    public sealed class CareerDealScreen : CareerPage
    {
        private const long LowestFee = 1_000_000;
        private const double FeeStep = 0.1, WageStep = 0.05;
        private const float LeftX = 490f, RightX = 1430f, Wide = 820f, Half = 400f;

        private readonly Text _name, _info, _clubTitle, _clubText, _feeText, _payText, _playerTitle, _playerText, _wageText, _roomText, _answer;
        private readonly UiButton _back, _feeMinus, _feePlus, _pay, _sellOn, _offer, _clause, _loan, _loanBuy, _wageMinus, _wagePlus, _years, _role, _sign, _makeRoom;
        private int _playerId = -1, _sellOnIndex, _yearsValue;
        private long _fee, _wage;
        private bool _instalments;
        private PlayingTimePromise _roleValue;

        /// <summary>Crea la pantalla (oculta).</summary>
        /// <param name="root">Área de diseño del contenedor.</param>
        /// <param name="host">Contenedor.</param>
        public CareerDealScreen(Transform root, ICareerHost host) : base(root, "Negociacion", host)
        {
            Transform p = Panel;
            UiTheme.Frame(p, "Encabezado", new Vector2(960f, 910f), new Vector2(1840f, 130f));
            _name = UiKit.Label(p, "Nombre", new Vector2(960f, 940f), new Vector2(1780f, 54f), string.Empty, 38, UiTheme.Gold);
            _info = UiKit.Label(p, "Datos", new Vector2(960f, 884f), new Vector2(1780f, 44f), string.Empty, 27, UiTheme.Text);

            UiTheme.Frame(p, "Club", new Vector2(LeftX, 480f), new Vector2(900f, 700f));
            _clubTitle = UiKit.Label(p, "ClubTitulo", new Vector2(LeftX, 796f), new Vector2(Wide, 46f), string.Empty, 30, UiTheme.Accent);
            _clubText = Paragraph(p, "ClubTexto", new Vector2(LeftX, 706f), new Vector2(Wide, 122f));
            _feeMinus = UiKit.Button(p, "Oferta-", new Vector2(150f, 596f), new Vector2(140f, 74f), "-10%", 28, UiTheme.Button);
            _feePlus = UiKit.Button(p, "Oferta+", new Vector2(830f, 596f), new Vector2(140f, 74f), "+10%", 28, UiTheme.Button);
            _feeText = UiKit.Label(p, "Oferta", new Vector2(LeftX, 596f), new Vector2(520f, 74f), string.Empty, 36, UiTheme.Text);
            _pay = UiKit.Button(p, "Pago", new Vector2(LeftX - 210f, 514f), new Vector2(Half, 66f), string.Empty, 26, UiTheme.Button);
            _sellOn = UiKit.Button(p, "VentaFutura", new Vector2(LeftX + 210f, 514f), new Vector2(Half, 66f), string.Empty, 26, UiTheme.Button);
            _payText = Paragraph(p, "PagoTexto", new Vector2(LeftX, 424f), new Vector2(Wide, 96f));
            _offer = UiKit.Button(p, "Ofertar", new Vector2(LeftX, 334f), new Vector2(Wide, 72f), Locale.Get("deal.offer"), 30, UiTheme.AccentDark);
            _clause = UiKit.Button(p, "Clausula", new Vector2(LeftX, 252f), new Vector2(Wide, 66f), string.Empty, 27, UiTheme.Button);
            _loan = UiKit.Button(p, "Cesion", new Vector2(LeftX - 210f, 174f), new Vector2(Half, 62f), Locale.Get("transfers.request_loan"), 26, UiTheme.Button);
            _loanBuy = UiKit.Button(p, "CesionCompra", new Vector2(LeftX + 210f, 174f), new Vector2(Half, 62f), Locale.Get("transfers.request_loan_buy"), 26, UiTheme.Button);

            UiTheme.Frame(p, "Jugador", new Vector2(RightX, 480f), new Vector2(900f, 700f));
            _playerTitle = UiKit.Label(p, "JugadorTitulo", new Vector2(RightX, 796f), new Vector2(Wide, 46f), string.Empty, 30, UiTheme.Accent);
            _playerText = Paragraph(p, "JugadorTexto", new Vector2(RightX, 706f), new Vector2(Wide, 122f));
            _wageMinus = UiKit.Button(p, "Sueldo-", new Vector2(1090f, 596f), new Vector2(140f, 74f), "-5%", 28, UiTheme.Button);
            _wagePlus = UiKit.Button(p, "Sueldo+", new Vector2(1770f, 596f), new Vector2(140f, 74f), "+5%", 28, UiTheme.Button);
            _wageText = UiKit.Label(p, "Sueldo", new Vector2(RightX, 596f), new Vector2(520f, 74f), string.Empty, 34, UiTheme.Text);
            _years = UiKit.Button(p, "Anios", new Vector2(RightX - 210f, 514f), new Vector2(Half, 66f), string.Empty, 26, UiTheme.Button);
            _role = UiKit.Button(p, "Rol", new Vector2(RightX + 210f, 514f), new Vector2(Half, 66f), string.Empty, 26, UiTheme.Button);
            _roomText = Paragraph(p, "Lugar", new Vector2(RightX, 424f), new Vector2(Wide, 96f));
            _sign = UiKit.Button(p, "Contrato", new Vector2(RightX, 334f), new Vector2(Wide, 72f), Locale.Get("deal.sign"), 30, UiTheme.AccentDark);

            _makeRoom = UiKit.Button(p, "HacerLugar", new Vector2(RightX, 252f), new Vector2(Wide, 66f), string.Empty, 27, UiTheme.Button);

            _back = UiKit.Button(p, "Volver", new Vector2(190f, 86f), new Vector2(300f, 66f), Locale.Get("career.back"), 28, UiTheme.AccentDark);
            _answer = Paragraph(p, "Respuesta", new Vector2(1120f, 86f), new Vector2(1500f, 72f));
            _answer.color = UiTheme.Gold;
        }

        private static Text Paragraph(Transform p, string name, Vector2 center, Vector2 size) => UiKit.Label(p, name, center, size, string.Empty, 27, UiTheme.Body);

        /// <summary>Elige con quién se negocia; se parte de su valor de mercado.</summary>
        /// <param name="playerId">Jugador de otro club o libre.</param>
        public void Choose(int playerId)
        {
            Player p = Session.PlayerOf(playerId);
            _playerId = playerId;
            _answer.text = string.Empty;
            _instalments = false;
            _sellOnIndex = 0;
            if (p == null)
            {
                return;
            }

            ClubAgreement done = Session.AgreementOf(playerId);
            _fee = done?.Offer.Fee ?? Session.Market.Value(p, Data.Today);
            StartFromHisDemand(p);
        }

        private void StartFromHisDemand(Player p)
        {
            RenewalDemand want = Session.TermsDemand(p);
            _wage = want.Wage;
            _yearsValue = want.Years;
            _roleValue = want.Role;
        }

        /// <inheritdoc />
        public override void Refresh()
        {
            Player p = Session?.PlayerOf(_playerId);
            if (p == null)
            {
                return;
            }

            bool free = !p.ClubId.HasValue, mine = p.ClubId == Data.UserClubId;
            string club = free ? Locale.Get("career.free_agent") : Data.Club(p.ClubId.Value).Name;
            _name.text = p.FirstName + " " + p.LastName + "  ·  " + club;
            _info.text = CareerText.Format("deal.info", PlayerLabels.Code(p.Position), p.AgeOn(Data.Today), Session.VisibleRating(p), CareerText.Money(Session.Market.Value(p, Data.Today)))
                         + (free || mine ? string.Empty : "  ·  " + CareerText.Scouting(Session, p.Id));
            AgreedDeal waiting = Session.AgreedDealOf(p.Id);
            ClubAgreement agreed = Session.AgreementOf(p.Id);
            bool dealing = !free && !mine && waiting == null;
            RefreshClub(p, free, dealing, agreed, waiting, mine);
            RefreshPlayer(p, free, dealing, agreed, waiting, mine);
        }

        private void RefreshClub(Player p, bool free, bool dealing, ClubAgreement agreed, AgreedDeal waiting, bool mine)
        {
            _clubTitle.text = Locale.Get(agreed != null ? "deal.club.done" : "deal.club");
            WontComeReason why = Session.WhyWontCome(p);
            bool open = dealing && agreed == null && why == WontComeReason.None;
            foreach (UiButton b in new[] { _feeMinus, _feePlus, _pay, _sellOn, _offer, _loan, _loanBuy })
            {
                b.SetVisible(open);
            }

            long clause = p.Contract?.ReleaseClause ?? 0;
            _clause.SetVisible(open && clause > 0);
            _clause.Label.text = CareerText.Format("deal.clause", CareerText.Money(clause));
            _feeText.text = _payText.text = string.Empty;
            if (mine || waiting != null)
            {
                _clubText.text = mine ? Locale.Get("market.mine") : CareerText.Format("career.agreed", CareerText.Date(Session.NextTransferDate));
                return;
            }

            if (free)
            {
                _clubText.text = Locale.Get("deal.club.free");
                return;
            }

            if (agreed != null)
            {
                _clubText.text = CareerText.Format("deal.club.agreed", CareerText.Date(agreed.Until));
                _feeText.text = CareerText.Money(agreed.Offer.Fee);
                _payText.text = PayText(p, agreed.Offer.Fee, agreed.Offer.Instalments > 0);
                return;
            }

            _clubText.text = why != WontComeReason.None ? Locale.Get("deal.club.closed") : ClubReasons(p);
            if (!open)
            {
                return;
            }

            _feeText.text = CareerText.Money(_fee);
            _pay.Label.text = Locale.Get(_instalments ? "deal.pay.parts" : "deal.pay.cash");
            float share = Session.DealCfg.SellOnOptions[_sellOnIndex];
            _sellOn.Label.text = share > 0f ? CareerText.Format("deal.sell_on", CareerText.Percent(share)) : Locale.Get("deal.sell_on.none");
            _payText.text = PayText(p, _fee, _instalments);
        }

        // Por qué el club pide más o menos de lo que vale.
        private string ClubReasons(Player p)
        {
            SellerView v = Session.SellerViewOf(p);
            string text = Locale.Get("deal.place." + v.Place) + " " + CareerText.Format(v.YearsLeft <= 1 ? "deal.contract.last" : "deal.contract", v.YearsLeft);
            return v.Rival ? text + " " + Locale.Get("deal.rival") : text;
        }

        private string PayText(Player p, long fee, bool parts)
        {
            int n = parts ? Session.DealCfg.Instalments : 0;
            long now = Session.DueNow(fee, n), agent = Session.AgentCommissionOnFee(p, fee);
            string text = parts ? CareerText.Format("deal.pay.text_parts", CareerText.Money(now + agent), n, CareerText.Money((fee - now) / n), Session.DealCfg.MonthsBetween)
                : CareerText.Format("deal.pay.text_cash", CareerText.Money(now + agent));
            return text + " " + CareerText.Format("deal.pay.have", CareerText.Money(Session.SpendableOnTransfers(Data.UserClubId)));
        }

        private void RefreshPlayer(Player p, bool free, bool dealing, ClubAgreement agreed, AgreedDeal waiting, bool mine)
        {
            _playerTitle.text = Locale.Get(free ? "deal.player.only" : "deal.player");
            bool open = free || (dealing && agreed != null);
            foreach (UiButton b in new[] { _wageMinus, _wagePlus, _years, _role, _sign })
            {
                b.SetVisible(open);
            }

            _makeRoom.SetVisible(false);
            _wageText.text = _roomText.text = string.Empty;
            if (!open)
            {
                _playerText.text = mine ? CareerText.Format("deal.player.signed", CareerText.Money(p.Contract.WeeklyWage), Session.ContractYearsLeft(p))
                    : waiting != null ? CareerText.Format("deal.player.signed", CareerText.Money(waiting.Wage), waiting.Years) : WhyNot(Session, p) ?? Locale.Get("deal.player.wait");
                return;
            }

            RenewalDemand want = Session.TermsDemand(p);
            _playerText.text = CareerText.Format("deal.player.asks", CareerText.Money(want.Wage), want.Years, Locale.Get("promise." + want.Role))
                               + (free || p.Contract == null ? string.Empty : " " + CareerText.Format("deal.player.earns", CareerText.Money(p.Contract.WeeklyWage)));
            _wageText.text = CareerText.Format("deal.wage", CareerText.Money(_wage));
            _years.Label.text = CareerText.Format("career.free_years", _yearsValue);
            _role.Label.text = CareerText.Format("deal.role", Locale.Get("promise." + _roleValue));
            long room = Session.FreeWages;
            _roomText.text = CareerText.Format(_wage > room ? "deal.room.over" : "deal.room", CareerText.Money(room));
            _makeRoom.SetVisible(_wage > room && RoomCost <= Data.Finances[Data.UserClubId].TransferBudget);
            _makeRoom.Label.text = CareerText.Format("deal.make_room", CareerText.Money(RoomCost));
            _roomText.color = _wage > room ? UiTheme.Danger : UiTheme.Body;
        }

        // Lo que hay que pasar de fichajes a sueldos para que entre el contrato que se está ofreciendo.
        private long RoomCost => Session.Finance.TransfersNeededFor(_wage - Session.FreeWages);

        /// <summary>Por qué un jugador no vendría, en palabras (null si vendría).</summary>
        /// <param name="session">Partida.</param>
        /// <param name="p">Jugador.</param>
        public static string WhyNot(CareerSession session, Player p)
        {
            WontComeReason why = session.WhyWontCome(p);
            string name = p.FirstName + " " + p.LastName;
            switch (why)
            {
                case WontComeReason.None: return null;
                case WontComeReason.HigherLevel: return CareerText.Format("career.offer.not_interested", name, session.HighestRatingThatComes(p));
                case WontComeReason.Tired: return CareerText.Format("deal.wont.Tired", name, CareerText.Date(session.RefusesUntil(p.Id)));
                default: return CareerText.Format("deal.wont." + why, name);
            }
        }

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            if (_back.Contains(p))
            {
                Host.Open(Host.TakeBack(CareerSection.Market));
                return;
            }

            Player pl = Session.PlayerOf(_playerId);
            if (pl == null)
            {
                return;
            }

            if (_feeMinus.Contains(p)) { _fee = Math.Max(LowestFee, (long)(_fee * (1.0 - FeeStep))); }
            else if (_feePlus.Contains(p)) { _fee = (long)(_fee * (1.0 + FeeStep)); }
            else if (_pay.Contains(p))
            {
                long cash = _instalments ? (long)(_fee / (1.0 + Session.DealCfg.InstalmentSurcharge)) : _fee; // el mismo pase, dicho de la otra forma
                _instalments = !_instalments;
                _fee = _instalments ? Session.WithInstalments(cash) : cash;
            }
            else if (_sellOn.Contains(p)) { _sellOnIndex = (_sellOnIndex + 1) % Session.DealCfg.SellOnOptions.Length; }
            else if (_offer.Contains(p)) { Offer(pl); }
            else if (_clause.Contains(p)) { PayClause(pl); }
            else if (_loan.Contains(p) || _loanBuy.Contains(p))
            {
                DealOutcome loan = Session.RequestLoan(pl.Id, Session.LoanRequestWageShare, _loanBuy.Contains(p));
                Say(CareerText.Outcome(Session, loan));
                if (loan == DealOutcome.ForeignQuota)
                {
                    Host.AlertForeignQuota();
                }
            }
            else if (_wageMinus.Contains(p)) { _wage = Math.Max(1L, (long)(_wage * (1.0 - WageStep))); }
            else if (_wagePlus.Contains(p)) { _wage = (long)(_wage * (1.0 + WageStep)) + 1L; }
            else if (_years.Contains(p)) { _yearsValue = _yearsValue % Session.MaxContractYears + 1; }
            else if (_role.Contains(p)) { _roleValue = NextRole(_roleValue); }
            else if (_sign.Contains(p)) { Sign(pl); }
            else if (_makeRoom.Contains(p)) { Say(Locale.Get(Session.Finance.MoveToWages(Data.UserClubId, RoomCost, Data.Today) ? "deal.room_made" : "career.move_failed")); }

            Refresh();
        }

        private bool Blocked(Player p, OfferBlock block)
        {
            switch (block)
            {
                case OfferBlock.None: return false;
                case OfferBlock.ForeignQuota: Host.AlertForeignQuota(); break;
                case OfferBlock.OverBudget: Say(CareerText.Format("deal.over_budget", CareerText.Money(Session.SpendableOnTransfers(Data.UserClubId)))); break;
                case OfferBlock.TooMuchDebt: Say(CareerText.Format("deal.too_much_debt", CareerText.Percent(Session.DealCfg.MaxDebtShare))); break;
                case OfferBlock.Banned: Say(Locale.Get("deal.banned")); break;
                case OfferBlock.NotInterested: Say(WhyNot(Session, p) ?? string.Empty); break;
                default: Say(Locale.Get(block == OfferBlock.AlreadyAgreed ? "career.offer.already_agreed" : "career.offer.not_for_sale")); break;
            }

            return true;
        }

        private void Offer(Player p)
        {
            int parts = _instalments ? Session.DealCfg.Instalments : 0;
            if (Blocked(p, Session.CheckOffer(p.Id, _fee, parts)))
            {
                return;
            }

            OfferResponse r = Session.MakeOffer(p.Id, _fee, out long counter, _instalments, Session.DealCfg.SellOnOptions[_sellOnIndex]);
            if (r == OfferResponse.CounterOffer)
            {
                _fee = counter; // queda cargado lo que piden: se acepta con OFERTAR
                Say(CareerText.Format("deal.counter", CareerText.Money(counter)));
                return;
            }

            Say(Locale.Get(r == OfferResponse.Accepted ? "deal.accepted" : "deal.rejected"));
            if (r == OfferResponse.Accepted)
            {
                StartFromHisDemand(p);
            }
        }

        private void PayClause(Player p)
        {
            if (Blocked(p, Session.CheckOffer(p.Id, p.Contract?.ReleaseClause ?? 0)))
            {
                return;
            }

            Say(Locale.Get(Session.PayReleaseClause(p.Id) ? "deal.clause_ok" : "career.clause_failed"));
            StartFromHisDemand(p);
        }

        private void Sign(Player p)
        {
            bool free = !p.ClubId.HasValue;
            CareerSession.FreeAgentReply reply = free ? Session.NegotiateFreeAgent(p.Id, _wage, _yearsValue, _roleValue) : Session.NegotiateTerms(p.Id, _wage, _yearsValue, _roleValue);
            switch (reply.Outcome)
            {
                case ContractOutcome.Accepted:
                    AgreedDeal later = Session.AgreedDealOf(p.Id);
                    Say(later != null ? CareerText.Format("career.offer.agreed", CareerText.Date(Session.NextTransferDate)) : CareerText.Format("deal.signed", p.FirstName + " " + p.LastName));
                    break;
                case ContractOutcome.Unhappy:
                    Say(CareerText.Format("career.free_counter", Locale.Get("career.free_reason." + reply.Reason), CareerText.Money(reply.CounterWage), reply.CounterYears,
                        Locale.Get("promise." + reply.CounterRole)));
                    _wage = reply.CounterWage; // queda cargado lo que pide
                    _yearsValue = reply.CounterYears;
                    _roleValue = reply.CounterRole;
                    break;
                case ContractOutcome.ForeignQuota: Host.AlertForeignQuota(); break;
                case ContractOutcome.NoBudget: Say(CareerText.Format("deal.room.over", CareerText.Money(Session.FreeWages))); break;
                case ContractOutcome.OverTransferBudget: Say(CareerText.Format("deal.over_budget", CareerText.Money(Session.SpendableOnTransfers(Data.UserClubId)))); break;
                case ContractOutcome.WalkedAway: Say(CareerText.Format("deal.walked", p.FirstName + " " + p.LastName)); break;
                default: Say(Locale.Get(reply.Outcome == ContractOutcome.Banned ? "deal.banned" : reply.Outcome == ContractOutcome.Resentful ? "contracts.result.Resentful" : "career.sign_failed")); break;
            }
        }

        private void Say(string text)
        {
            _answer.text = text;
        }

        private static PlayingTimePromise NextRole(PlayingTimePromise r)
        {
            switch (r)
            {
                case PlayingTimePromise.Star: return PlayingTimePromise.Regular;
                case PlayingTimePromise.Regular: return PlayingTimePromise.Rotation;
                case PlayingTimePromise.Rotation: return PlayingTimePromise.Backup;
                default: return PlayingTimePromise.Star;
            }
        }
    }
}
