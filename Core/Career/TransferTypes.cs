using System;
using Football.Core.Domain;

namespace Football.Core.Career
{
    /// <summary>Tipo de operación de una oferta.</summary>
    public enum DealKind
    {
        /// <summary>Venta definitiva.</summary>
        Sale,
        /// <summary>Préstamo hasta el final de la temporada; el jugador vuelve.</summary>
        Loan,
        /// <summary>Préstamo con compra obligatoria: si juega los minutos pedidos, el club se lo queda al final por el monto fijado.</summary>
        LoanObligation,
        /// <summary>Juvenil de la reserva que pidió la salida: va a la reserva de otro club, que paga la compensación por su formación.</summary>
        Youth
    }

    /// <summary>Qué piensa un jugador de una oferta de otro club.</summary>
    public enum PlayerStance
    {
        /// <summary>Quiere irse.</summary>
        WantsOut,
        /// <summary>Se quedaría si le mejoran el contrato.</summary>
        Open,
        /// <summary>Quiere quedarse.</summary>
        WantsStay
    }

    /// <summary>Resultado de aceptar una oferta.</summary>
    public enum DealOutcome
    {
        /// <summary>Hecho.</summary>
        Done,
        /// <summary>Acordado: el libro está cerrado y el jugador se mueve cuando abra.</summary>
        Agreed,
        /// <summary>El club no acepta la cláusula de recompra pedida (pide más).</summary>
        BuybackTooLow,
        /// <summary>La oferta ya no vale (el jugador se fue o ya tiene otro trato).</summary>
        Expired,
        /// <summary>No alcanza el presupuesto de fichajes o de sueldos.</summary>
        NoBudget,
        /// <summary>El club rechazó el pedido.</summary>
        Rejected,
        /// <summary>El jugador no aceptaría quedarse (quiere irse).</summary>
        WontStay,
        /// <summary>El club ya tiene el cupo de extranjeros.</summary>
        ForeignQuota,
        /// <summary>El jugador no quiere venir: juega en otro país, a un nivel más alto que el del club.</summary>
        NotInterested,
        /// <summary>El club está inhibido por sus deudas.</summary>
        Banned
    }

    /// <summary>Qué respondió un club a una contraoferta.</summary>
    public enum CounterAnswer
    {
        /// <summary>Acepta lo pedido: falta la firma.</summary>
        Accepted,
        /// <summary>Mejora su oferta, sin llegar a lo pedido.</summary>
        Improved,
        /// <summary>Mejora su oferta y no va a mejorarla más.</summary>
        LastWord,
        /// <summary>No sube: ya ofreció lo que podía.</summary>
        Refused,
        /// <summary>Se levantó de la mesa y retiró la oferta.</summary>
        WalkedAway,
        /// <summary>La oferta ya no vale.</summary>
        Expired
    }

    /// <summary>Cómo le va a caer a un club lo que se le pide.</summary>
    public enum CounterMood
    {
        /// <summary>Un poco más de lo que ofreció.</summary>
        Reasonable,
        /// <summary>Bastante más: regatea.</summary>
        Ambitious,
        /// <summary>Tanto que se puede levantar de la mesa.</summary>
        Risky
    }

    /// <summary>Una oferta recibida puesta en contexto, para decidir con datos.</summary>
    public sealed class OfferReview
    {
        /// <summary>Valor de mercado del jugador.</summary>
        public long Value;
        /// <summary>Lo ofrecido frente a su valor (0,1 = un 10 % más); 0 en una cesión sin compra.</summary>
        public float OverValue;
        /// <summary>Puesto por media dentro del plantel (1 = el mejor) y entre los de su misma posición.</summary>
        public int SquadRank, PositionRank;
        /// <summary>Partidos, goles y asistencias de la temporada.</summary>
        public int Matches, Goals, Assists;
        /// <summary>Nota media de la temporada (0 si no jugó).</summary>
        public float Rating;
        /// <summary>Años de contrato que le quedan.</summary>
        public int ContractYears;
        /// <summary>Sueldo semanal que se ahorra el club.</summary>
        public long Wage;
    }

    /// <summary>Un jugador del usuario puesto en la lista de transferibles o cedibles, con el precio que se pide.</summary>
    public sealed class TransferListing
    {
        /// <summary>Jugador.</summary>
        public int PlayerId;
        /// <summary>Precio pedido por una venta.</summary>
        public long AskingPrice;
        /// <summary>Se acepta venderlo.</summary>
        public bool ForSale;
        /// <summary>Se acepta cederlo a préstamo.</summary>
        public bool ForLoan;
        /// <summary>Fecha en que se lo puso en la lista.</summary>
        public DateTime Date;
    }

    /// <summary>Préstamo vigente de un jugador (del usuario o al usuario).</summary>
    public sealed class LoanRecord
    {
        /// <summary>Jugador.</summary>
        public int PlayerId;
        /// <summary>Club dueño del jugador.</summary>
        public int OwnerClubId;
        /// <summary>Club que lo tiene prestado.</summary>
        public int BorrowerClubId;
        /// <summary>Fecha en que empezó.</summary>
        public DateTime Start;
        /// <summary>Fracción del sueldo que paga el club que lo recibe (0,5–1).</summary>
        public float BorrowerWageShare = 1f;
        /// <summary>Hay compra obligatoria al final si juega los minutos pedidos.</summary>
        public bool Obligation;
        /// <summary>Monto de la compra obligatoria.</summary>
        public long PurchaseFee;
        /// <summary>Minutos que tiene que jugar en la temporada para que se active la compra.</summary>
        public float MinMinutes;
    }

    /// <summary>Cláusula de recompra: el club que vendió puede volver a comprar al jugador por un monto fijo hasta una fecha.</summary>
    public sealed class BuybackClause
    {
        /// <summary>Jugador.</summary>
        public int PlayerId;
        /// <summary>Club que vendió y puede recomprar.</summary>
        public int ClubId;
        /// <summary>Club que lo tiene ahora.</summary>
        public int HolderClubId;
        /// <summary>Monto de la recompra.</summary>
        public long Fee;
        /// <summary>Último día para ejercerla.</summary>
        public DateTime Expires;
    }

    /// <summary>Pase cerrado fuera de fecha: el jugador se mueve y la plata cambia de manos el primer día del próximo libro.</summary>
    public sealed class AgreedDeal
    {
        /// <summary>Jugador, clubes y monto (en un préstamo, el que vende es el dueño y el que compra, el que lo recibe).</summary>
        public TransferOffer Offer;
        /// <summary>Venta o préstamo.</summary>
        public DealKind Kind;
        /// <summary>En un préstamo, fracción del sueldo que paga el que lo recibe.</summary>
        public float WageShare;
        /// <summary>Monto de la compra obligatoria al terminar el préstamo (0 si no hay).</summary>
        public long PurchaseFee;
        /// <summary>Minutos que activan esa compra.</summary>
        public float MinMinutes;
        /// <summary>Años de la cláusula de recompra que se lleva el que vende (0 = sin cláusula).</summary>
        public int BuybackYears;
        /// <summary>Múltiplo del precio que cuesta esa recompra.</summary>
        public float BuybackFactor;
        /// <summary>El que compra ejerció su cláusula de recompra.</summary>
        public bool UsesBuyback;
        /// <summary>Contrato que firmó el jugador que llega al club del usuario: sueldo semanal (0 = sigue con el que tenía).</summary>
        public long Wage;
        /// <summary>Años de ese contrato.</summary>
        public int Years;
        /// <summary>Rol prometido.</summary>
        public PlayingTimePromise Role;
        /// <summary>Día en que se acordó.</summary>
        public DateTime Agreed;
    }

    /// <summary>La conversación con el jugador sobre una oferta.</summary>
    public sealed class PlayerTalk
    {
        /// <summary>Qué quiere el jugador.</summary>
        public PlayerStance Stance;
        /// <summary>Sueldo semanal nuevo con el que se quedaría (solo si <see cref="PlayerStance.Open"/>).</summary>
        public long KeepWage;
        /// <summary>Años de contrato con los que se quedaría.</summary>
        public int KeepYears;
        /// <summary>La oferta es por un jugador que el usuario puso en la lista: no hay conversación (ya sabe que lo dejaste libre).</summary>
        public bool Listed;
    }
}
