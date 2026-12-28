using System;
using System.Linq;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.Management;
using Football.Core.MatchCore;

namespace Football.Core.Career
{
    // Ofertas recibidas: ponerlas en contexto (qué vale el jugador, qué lugar ocupa, cómo viene) y pedir más. Cada club tiene un límite que no dice.
    public sealed partial class CareerSession
    {
        private const long FeeRounding = 10_000; // nadie pide ni ofrece centavos

        /// <summary>Lo que se negocia en una oferta: el precio de la venta, el de la compra obligatoria o, en una cesión sola, el porcentaje del sueldo que pagan.</summary>
        /// <param name="offer">Oferta recibida.</param>
        /// <returns>Plata o, en una cesión sola, puntos porcentuales (0–100).</returns>
        public static long AmountOf(PendingOffer offer) =>
            offer.Kind == DealKind.Sale ? offer.Offer.Fee : offer.Kind == DealKind.LoanObligation ? offer.PurchaseFee : (long)Math.Round(offer.WageShare * 100f);

        /// <summary>Se le puede pedir más: el club no dijo su última palabra (y en una cesión sola todavía no paga todo el sueldo).</summary>
        /// <param name="offer">Oferta recibida.</param>
        public bool CanCounter(PendingOffer offer) => _offers.Contains(offer) && !offer.Final && (offer.Kind != DealKind.Loan || AmountOf(offer) < 100);

        /// <summary>Contraofertas que todavía va a escuchar el club.</summary>
        /// <param name="offer">Oferta recibida.</param>
        public int CounterRoundsLeft(PendingOffer offer) => offer.Final ? 0 : Math.Max(0, _cfg.Career.CounterRounds - offer.Rounds);

        /// <summary>El pedido que sigue al tocar «más» o «menos», siempre por encima de lo ofrecido.</summary>
        /// <param name="offer">Oferta recibida.</param>
        /// <param name="ask">Pedido actual (0 = todavía ninguno: devuelve el primero que se sugiere).</param>
        /// <param name="steps">Toques: positivo para pedir más.</param>
        public long NextAsk(PendingOffer offer, long ask, int steps)
        {
            CareerConfig cc = _cfg.Career;
            long now = AmountOf(offer);
            if (offer.Kind == DealKind.Loan)
            {
                long points = (ask <= now ? now : ask) + (ask <= now ? 1 : steps) * cc.CounterWageStep;
                return Math.Max(now + 1, Math.Min(100, points));
            }

            long step = Math.Max(FeeRounding, Rounded(now * (double)cc.CounterStep));
            return Math.Max(now + step, ask <= now ? now + 2 * step : ask + steps * step);
        }

        /// <summary>Cómo le va a caer al club ese pedido (una pista por lo que se aleja de su oferta: no revela su límite).</summary>
        /// <param name="offer">Oferta recibida.</param>
        /// <param name="ask">Pedido.</param>
        public CounterMood MoodFor(PendingOffer offer, long ask)
        {
            float[] moods = _cfg.Career.CounterMoods;
            double ratio = offer.Kind == DealKind.Loan ? 1.0 + (ask - AmountOf(offer)) / 100.0 : ask / Math.Max(1.0, AmountOf(offer));
            return ratio <= moods[0] ? CounterMood.Reasonable : ratio <= moods[1] ? CounterMood.Ambitious : CounterMood.Risky;
        }

        /// <summary>
        /// Pide más por un jugador. El club acepta si llega; si no, sube una parte y, a la última, no sube más. Si el pedido es un disparate se puede levantar de la mesa.
        /// Lo que responde depende solo de la oferta y del pedido: volver a cargar la partida no lo cambia. Aceptado o no, la venta se cierra con <see cref="Accept"/>.
        /// </summary>
        /// <param name="offer">Oferta recibida.</param>
        /// <param name="ask">Lo que se pide, en la unidad de <see cref="AmountOf"/>.</param>
        public CounterAnswer Counter(PendingOffer offer, long ask)
        {
            if (!_offers.Contains(offer) || !Data.Players.TryGetValue(offer.Offer.PlayerId, out Player p) || p.ClubId != Data.UserClubId || FallenKey(offer, p) != null)
            {
                _offers.Remove(offer);
                return CounterAnswer.Expired;
            }

            long now = AmountOf(offer);
            if (!CanCounter(offer) || ask <= now)
            {
                return CounterAnswer.Refused;
            }

            CareerConfig cc = _cfg.Career;
            offer.FirstAmount = offer.FirstAmount > 0 ? offer.FirstAmount : now;
            offer.Rounds++;
            var rng = new SeededRandom(Mix(OfferSalt(offer) + offer.Rounds * 7919L));
            long limit = LimitOf(offer, p);
            if (ask <= limit)
            {
                SetAmount(offer, ask);
                offer.Final = true; // cerró en lo que se le pidió: no se vuelve a subir
                offer.Received = Data.Today;
                return CounterAnswer.Accepted;
            }

            if (offer.Kind != DealKind.Loan && ask > limit * (double)cc.CounterWalkAway && rng.Chance(cc.CounterWalkAwayChance))
            {
                Reject(offer); // el jugador que se quería ir también se enoja
                return CounterAnswer.WalkedAway;
            }

            offer.Final = offer.Rounds >= cc.CounterRounds;
            long better = now + (long)((limit - now) * (double)(offer.Final ? 1f : cc.CounterMeet));
            better = offer.Kind == DealKind.Loan ? better : Rounded(better);
            if (better <= now)
            {
                offer.Final = true;
                return CounterAnswer.Refused;
            }

            SetAmount(offer, better);
            offer.Received = Data.Today;
            return offer.Final ? CounterAnswer.LastWord : CounterAnswer.Improved;
        }

        /// <summary>Pone una oferta en contexto: valor, lugar en el plantel, temporada y contrato del jugador.</summary>
        /// <param name="offer">Oferta recibida.</param>
        public OfferReview Review(PendingOffer offer)
        {
            Player p = Data.Players[offer.Offer.PlayerId];
            float mine = PlayerRatings.Overall(p.Attributes, p.Position);
            var r = new OfferReview
            {
                Value = _market.Value(p, Data.Today), SquadRank = RankInSquad(p) + 1, ContractYears = ContractYearsLeft(p), Wage = p.Contract?.WeeklyWage ?? 0,
                PositionRank = 1 + Squad(Data.UserClubId).Count(q => q.Id != p.Id && q.Position == p.Position && PlayerRatings.Overall(q.Attributes, q.Position) > mine)
            };
            r.OverValue = offer.Kind == DealKind.Loan ? 0f : (float)(AmountOf(offer) / Math.Max(1.0, r.Value) - 1.0);
            if (Data.SeasonStats.TryGetValue(p.Id, out CardStats s))
            {
                r.Matches = s.Matches;
                r.Goals = s.Goals;
                r.Assists = s.Assists;
                r.Rating = s.AverageRating;
            }

            return r;
        }

        // Hasta dónde llega el club: un poco más que su primera oferta, según su perfil y cuánto lo quiere, sin pasarse de su presupuesto ni de lo que vale.
        private long LimitOf(PendingOffer offer, Player p)
        {
            CareerConfig cc = _cfg.Career;
            var rng = new SeededRandom(Mix(OfferSalt(offer)));
            int profile = (int)ProfileOf(offer.Offer.BuyerClubId);
            if (offer.Kind == DealKind.Loan)
            {
                return Math.Min(100, offer.FirstAmount + (long)Math.Round(rng.NextFloat() * cc.CounterWagePoints));
            }

            double room = cc.CounterRoomMin[profile] + rng.NextFloat() * (cc.CounterRoomMax[profile] - cc.CounterRoomMin[profile]);
            double most = Math.Min(offer.FirstAmount * (1.0 + room), Math.Max(offer.FirstAmount, _market.Value(p, Data.Today) * (double)cc.CounterMostOverValue));
            long power = BuyingPower(offer.Offer.BuyerClubId);
            return Math.Max(AmountOf(offer), (long)Math.Min(most, offer.Kind == DealKind.Sale && offer.Offer.Instalments > 0 ? power / (double)DealCfg.DownShare : power));
        }

        private static long OfferSalt(PendingOffer offer) => offer.Offer.PlayerId * 1_000_003L + offer.Offer.BuyerClubId * 8_191L + offer.FirstAmount;

        private static void SetAmount(PendingOffer offer, long amount)
        {
            if (offer.Kind == DealKind.Sale)
            {
                offer.Offer.Fee = amount;
            }
            else if (offer.Kind == DealKind.LoanObligation)
            {
                offer.PurchaseFee = amount;
            }
            else
            {
                offer.WageShare = amount / 100f;
            }
        }

        private static long Rounded(double amount) => (long)Math.Round(amount / FeeRounding) * FeeRounding;
    }
}
