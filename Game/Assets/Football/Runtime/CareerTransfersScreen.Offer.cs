using System.Collections.Generic;
using Football.Core.Career;
using Football.Core.Common;
using Football.Core.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    // La oferta elegida: los datos para decidir (cuánto vale, cómo viene, qué lugar ocupa, su contrato), aceptar, rechazar, hablar con el jugador
    // y la mesa de negociación para pedir más. Todo lo resuelve CareerSession: acá solo se muestra.
    public sealed partial class CareerTransfersScreen
    {
        private const int Facts = 5;
        private static readonly Color MoodGood = new Color(0.45f, 0.85f, 0.5f), MoodRisky = new Color(1f, 0.45f, 0.38f);

        private readonly Text[] _factName = new Text[Facts], _factValue = new Text[Facts];
        private UiButton _accept, _counter, _reject, _talk, _keep, _buybackYears, _buybackFactor, _sellOn, _askMinus, _askPlus, _send, _leave;
        private Text _terms, _ask, _mood;
        private int _shareIndex;
        private PendingOffer _wanted;
        private long _asking;
        private bool _countering;

        private void BuildOffer(Transform p)
        {
            _terms = UiKit.Label(p, "Oferta", new Vector2(1545f, 796f), new Vector2(610f, 60f), string.Empty, 26, UiTheme.Gold);
            _terms.horizontalOverflow = HorizontalWrapMode.Wrap;
            for (int i = 0; i < Facts; i++)
            {
                float y = 740f - i * 37f;
                _factName[i] = UiKit.Label(p, "Dato" + i, new Vector2(1335f, y), new Vector2(190f, 36f), string.Empty, 23, UiTheme.TextDim, TextAnchor.MiddleLeft);
                _factValue[i] = UiKit.Label(p, "DatoValor" + i, new Vector2(1645f, y), new Vector2(410f, 36f), string.Empty, 24, UiTheme.Text, TextAnchor.MiddleRight);
            }

            _buybackYears = UiKit.Button(p, "RecompraAnios", new Vector2(1392f, 540f), new Vector2(300f, 56f), string.Empty, 23, UiTheme.Button);
            _buybackFactor = UiKit.Button(p, "RecompraMonto", new Vector2(1698f, 540f), new Vector2(300f, 56f), string.Empty, 23, UiTheme.Button);
            _sellOn = UiKit.Button(p, "VentaFutura", new Vector2(1698f, 540f), new Vector2(300f, 56f), string.Empty, 23, UiTheme.Button);
            _accept = UiKit.Button(p, "Aceptar", new Vector2(1339f, 473f), new Vector2(194f, 64f), Locale.Get("career.accept"), 24, UiTheme.AccentDark);
            _counter = UiKit.Button(p, "Contraofertar", new Vector2(1545f, 473f), new Vector2(202f, 64f), Locale.Get("transfers.counter"), 24, UiTheme.Selected);
            _reject = UiKit.Button(p, "Rechazar", new Vector2(1751f, 473f), new Vector2(194f, 64f), Locale.Get("career.reject"), 24, UiTheme.Button);
            _talk = UiKit.Button(p, "Hablar", new Vector2(1545f, 405f), new Vector2(606f, 58f), Locale.Get("transfers.talk"), 24, UiTheme.Button);
            _keep = UiKit.Button(p, "Quedarse", new Vector2(1545f, 342f), new Vector2(606f, 58f), string.Empty, 24, UiTheme.AccentDark);

            // La mesa: el pedido con − y +, y cómo les va a caer.
            _askMinus = UiKit.Button(p, "PedidoMenos", new Vector2(1297f, 530f), new Vector2(110f, 72f), "-", 38, UiTheme.Button);
            _askPlus = UiKit.Button(p, "PedidoMas", new Vector2(1793f, 530f), new Vector2(110f, 72f), "+", 38, UiTheme.Button);
            _ask = UiKit.Label(p, "Pedido", new Vector2(1545f, 530f), new Vector2(370f, 72f), string.Empty, 34, UiTheme.Text);
            _mood = UiKit.Label(p, "Animo", new Vector2(1545f, 470f), new Vector2(606f, 40f), string.Empty, 25, UiTheme.Text);
            _send = UiKit.Button(p, "EnviarPedido", new Vector2(1392f, 405f), new Vector2(300f, 66f), Locale.Get("transfers.counter_send"), 25, UiTheme.AccentDark);
            _leave = UiKit.Button(p, "DejarPedido", new Vector2(1698f, 405f), new Vector2(300f, 66f), Locale.Get("transfers.counter_back"), 25, UiTheme.Button);
        }

        private void HideOffer()
        {
            foreach (UiButton b in new[] { _accept, _counter, _reject, _talk, _keep, _buybackYears, _buybackFactor, _sellOn, _askMinus, _askPlus, _send, _leave })
            {
                b.SetVisible(false);
            }

            _terms.text = _ask.text = _mood.text = string.Empty;
            for (int i = 0; i < Facts; i++)
            {
                _factName[i].text = _factValue[i].text = string.Empty;
            }
        }

        private static string Amount(PendingOffer o, long amount) =>
            o.Kind == DealKind.Loan ? CareerText.Format("transfers.wage_share", amount) : CareerText.Money(amount);

        private void DetailOffer(PendingOffer o)
        {
            Player pl = Data.Players[o.Offer.PlayerId];
            _name.text = Name(pl);
            _info.text = string.Empty;
            string terms = o.Kind == DealKind.Sale ? SaleTerms(o)
                : o.Kind == DealKind.Loan ? CareerText.Format("transfers.terms.loan", CareerText.Percent(o.WageShare))
                : CareerText.Format("transfers.terms.loan_buy", CareerText.Percent(o.WageShare), CareerText.Money(o.PurchaseFee), CareerText.Num((int)o.MinMinutes));
            _terms.text = Data.Club(o.Offer.BuyerClubId).Name + ": " + terms;
            ShowFacts(o, pl);
            _countering &= Session.CanCounter(o);
            if (_countering)
            {
                ShowTable(o);
                return;
            }

            string left = InboxText.DaysLeft(Session.OfferDaysLeft(o));
            _hint.text = Session.TransferWindowOpen ? CareerText.Format("transfers.offer_open", left)
                : CareerText.Format("transfers.offer_closed", left, CareerText.Date(Session.NextTransferDate)); // se puede aceptar igual: queda acordado
            _accept.SetVisible(true);
            _reject.SetVisible(true);
            _counter.SetVisible(true);
            bool open = Session.CanCounter(o);
            _counter.Label.text = Locale.Get(open ? "transfers.counter" : "transfers.counter_over");
            _counter.Label.color = open ? UiTheme.Text : UiTheme.TextDim;
            if (CareerSession.CanKeepShare(o)) // de uno que se va afuera no se conserva nada
            {
                bool buyback = BuybackYears[_yearsIndex] > 0;
                _buybackYears.SetVisible(true);
                _buybackFactor.SetVisible(buyback);
                _sellOn.SetVisible(!buyback); // o la recompra, o una parte de la próxima venta
                _sellOn.Label.text = Share > 0f ? CareerText.Format("transfers.sell_on", CareerText.Percent(Share)) : Locale.Get("transfers.sell_on.none");
                _buybackYears.Label.text = BuybackYears[_yearsIndex] == 0 ? Locale.Get("transfers.buyback_none") : CareerText.Format("transfers.buyback_years", BuybackYears[_yearsIndex]);
                _buybackFactor.Label.text = CareerText.Format("transfers.buyback_fee", CareerText.Money((long)(o.Offer.Fee * BuybackFactors[_factorIndex])));
            }

            if (!o.Listed)
            {
                _talk.SetVisible(true);
                PlayerTalk talk = Session.TalkAbout(o);
                _keep.SetVisible(_talking && talk.Stance != PlayerStance.WantsOut);
                _keep.Label.text = talk.Stance == PlayerStance.Open ? CareerText.Format("transfers.keep_raise", CareerText.Money(talk.KeepWage), talk.KeepYears) : Locale.Get("transfers.keep");
                if (_talking)
                {
                    _result.text = Locale.Get("transfers.stance." + talk.Stance.ToString().ToLowerInvariant());
                }
            }
        }

        private float Share => BuybackYears[_yearsIndex] > 0 ? 0f : Session.DealCfg.SellOnOptions[_shareIndex % Session.DealCfg.SellOnOptions.Length];

        // Cuánto entra y cómo: al contado, en cuotas o, si el club se queda con una parte de la próxima venta, algo menos.
        private string SaleTerms(PendingOffer o)
        {
            long fee = CareerSession.CanKeepShare(o) ? Session.FeeWithSellOn(o, Share) : o.Offer.Fee, now = Session.DueNow(fee, o.Offer.Instalments);
            string text = o.Offer.Instalments == 0 ? CareerText.Format("transfers.terms.sale", CareerText.Money(fee))
                : CareerText.Format("transfers.terms.parts", CareerText.Money(fee), CareerText.Money(now), o.Offer.Instalments, CareerText.Money((fee - now) / o.Offer.Instalments));
            return OutsideMarket.IsOutsideClub(o.Offer.BuyerClubId) ? text + " " + CareerText.Format("transfers.terms.abroad", Data.Club(o.Offer.BuyerClubId).Country) : text;
        }

        private void ShowFacts(PendingOffer o, Player pl)
        {
            OfferReview r = Session.Review(o);
            int over = Mathf.RoundToInt(r.OverValue * 100f);
            string value = CareerText.Money(r.Value);
            Fact(0, "value", o.Kind == DealKind.Loan ? value : CareerText.Format(over >= 0 ? "transfers.fact.over" : "transfers.fact.under", value, Mathf.Abs(over)));
            _factValue[0].color = o.Kind == DealKind.Loan ? UiTheme.Text : over >= 0 ? MoodGood : UiTheme.Gold;
            Fact(1, "season", r.Matches == 0 ? Locale.Get("transfers.fact.unused")
                : CareerText.Format("transfers.fact.stats", r.Matches, r.Goals, r.Assists, r.Rating > 0f ? r.Rating.ToString("0.0", NumberText.Format) : "-"));
            Fact(2, "squad", CareerText.Format("transfers.fact.rank", Session.VisibleRating(pl), r.SquadRank, r.PositionRank, PlayerLabels.Code(pl.Position)));
            Fact(3, "contract", CareerText.Format("transfers.fact.terms", r.ContractYears, CareerText.Money(r.Wage)));
            Fact(4, "player", CareerText.Format(o.Listed ? "transfers.fact.listed" : "transfers.fact.unlisted", pl.AgeOn(Data.Today)));
        }

        private void Fact(int i, string key, string value)
        {
            _factName[i].text = Locale.Get("transfers.fact." + key);
            _factValue[i].text = value;
        }

        private void ShowTable(PendingOffer o)
        {
            foreach (UiButton b in new[] { _askMinus, _askPlus, _send, _leave })
            {
                b.SetVisible(true);
            }

            _asking = _asking > CareerSession.AmountOf(o) ? _asking : Session.NextAsk(o, 0, 1);
            CounterMood mood = Session.MoodFor(o, _asking);
            _ask.text = Amount(o, _asking);
            _mood.text = Locale.Get("transfers.mood." + mood.ToString().ToLowerInvariant());
            _mood.color = mood == CounterMood.Reasonable ? MoodGood : mood == CounterMood.Ambitious ? UiTheme.Gold : MoodRisky;
            _hint.text = CareerText.Format("transfers.counter_hint", Session.CounterRoundsLeft(o));
        }

        private bool TapOffer(PendingOffer o, Vector2 p)
        {
            if (_countering)
            {
                return TapTable(o, p);
            }

            if (Hit(_counter, p))
            {
                _countering = Session.CanCounter(o); // con la última palabra dicha, el botón solo lo avisa
                _talking = false;
                _asking = 0;
                _result.text = string.Empty;
                return true;
            }

            if (Hit(_buybackYears, p)) { _yearsIndex = (_yearsIndex + 1) % BuybackYears.Length; return true; }
            if (Hit(_buybackFactor, p)) { _factorIndex = (_factorIndex + 1) % BuybackFactors.Length; return true; }
            if (Hit(_sellOn, p)) { _shareIndex = (_shareIndex + 1) % Session.DealCfg.SellOnOptions.Length; return true; }
            if (Hit(_talk, p)) { _talking = !_talking; _result.text = string.Empty; return true; }
            if (Hit(_reject, p))
            {
                Session.Reject(o);
                Done(Locale.Get("transfers.rejected"));
                return true;
            }

            if (Hit(_accept, p))
            {
                Report(Session.Accept(o, o.Kind == DealKind.Sale ? BuybackYears[_yearsIndex] : 0, BuybackFactors[_factorIndex], Share));
                return true;
            }

            if (Hit(_keep, p))
            {
                Report(Session.KeepWithRaise(o));
                return true;
            }

            return false;
        }

        private bool TapTable(PendingOffer o, Vector2 p)
        {
            if (Hit(_askMinus, p) || Hit(_askPlus, p))
            {
                _asking = Session.NextAsk(o, _asking, _askPlus.Contains(p) ? 1 : -1);
                return true;
            }

            if (Hit(_leave, p))
            {
                _countering = false;
                return true;
            }

            if (!Hit(_send, p))
            {
                return false;
            }

            CounterAnswer answer = Session.Counter(o, _asking);
            string message = CareerText.Format("transfers.answer." + answer.ToString().ToLowerInvariant(), Amount(o, CareerSession.AmountOf(o)));
            _countering = answer == CounterAnswer.Improved; // mejoraron pero no llegan: la mesa sigue abierta
            Done(message, answer == CounterAnswer.WalkedAway || answer == CounterAnswer.Expired);
            return true;
        }

        private static bool Hit(UiButton button, Vector2 p) => button.Root.activeSelf && button.Contains(p);
    }
}
