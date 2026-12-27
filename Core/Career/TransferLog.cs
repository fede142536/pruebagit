using System;

namespace Football.Core.Career
{
    /// <summary>Qué clase de movimiento quedó anotado en el historial del mercado.</summary>
    public enum TransferLogKind
    {
        /// <summary>Compra o venta.</summary>
        Sale,
        /// <summary>Préstamo.</summary>
        Loan,
        /// <summary>Compra al terminar un préstamo.</summary>
        LoanBought,
        /// <summary>Vuelta de un préstamo.</summary>
        LoanReturn,
        /// <summary>Jugador libre que firma con un club.</summary>
        FreeAgent,
        /// <summary>Jugador que queda libre: se le vence el contrato o el club lo libera.</summary>
        Released,
        /// <summary>Juvenil que se va a la reserva de otro club.</summary>
        Youth,
        /// <summary>Recompra de un jugador vendido antes.</summary>
        Buyback
    }

    /// <summary>
    /// Un movimiento del mercado, tal como fue ese día: guarda los nombres, el puesto, la edad y la media de entonces, para que el historial siga
    /// siendo legible aunque después el jugador se retire, cambie de club o el club deje de estar en la partida.
    /// </summary>
    public sealed class TransferLogEntry
    {
        /// <summary>Monto que no se conoce (partidas de antes de que existiera el historial).</summary>
        public const long UnknownFee = -1;

        /// <summary>Día del movimiento.</summary>
        public DateTime Date;
        /// <summary>Clase de movimiento.</summary>
        public TransferLogKind Kind;
        /// <summary>Jugador (0 si no se conoce).</summary>
        public int PlayerId;
        /// <summary>Nombre del jugador.</summary>
        public string Player = string.Empty;
        /// <summary>Puesto, o nulo si no se conoce.</summary>
        public Football.Core.Domain.Position? Position;
        /// <summary>Edad ese día (0 si no se conoce).</summary>
        public int Age;
        /// <summary>Media que el usuario veía ese día, aproximada si no lo tenía ojeado (0 si no se conoce).</summary>
        public int Rating;
        /// <summary>Club del que se va (0 si estaba libre o no se conoce).</summary>
        public int SellerClubId;
        /// <summary>Nombre del club del que se va (vacío si estaba libre).</summary>
        public string Seller = string.Empty;
        /// <summary>Club al que llega (0 si queda libre).</summary>
        public int BuyerClubId;
        /// <summary>Nombre del club al que llega (vacío si queda libre).</summary>
        public string Buyer = string.Empty;
        /// <summary>Monto en pesos; <see cref="UnknownFee"/> si no se conoce.</summary>
        public long Fee;
        /// <summary>Lo hizo el club que dirigía el usuario ese día: 1 si le llegó, −1 si se le fue, 0 si fue entre otros clubes.</summary>
        public int Mine;
    }

    /// <summary>Un mercado de pases: la ventana de verano (enero y febrero) o la de invierno (julio y agosto) de un año.</summary>
    public readonly struct TransferPeriod : IEquatable<TransferPeriod>, IComparable<TransferPeriod>
    {
        /// <summary>Año.</summary>
        public readonly int Year;
        /// <summary>Mes en que abre el libro.</summary>
        public readonly int Month;

        /// <summary>Crea el mercado.</summary>
        /// <param name="year">Año.</param>
        /// <param name="month">Mes en que abre.</param>
        public TransferPeriod(int year, int month)
        {
            Year = year;
            Month = month;
        }

        /// <summary>Es el mercado de mitad de año (invierno en la Argentina).</summary>
        public bool IsWinter => Month >= 4 && Month <= 9;

        /// <inheritdoc />
        public bool Equals(TransferPeriod other) => Year == other.Year && Month == other.Month;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is TransferPeriod other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => Year * 100 + Month;

        /// <inheritdoc />
        public int CompareTo(TransferPeriod other) => GetHashCode().CompareTo(other.GetHashCode());
    }

    /// <summary>Cuentas de un mercado para el club del usuario.</summary>
    public sealed class TransferBalance
    {
        /// <summary>Jugadores que llegaron.</summary>
        public int Arrivals;
        /// <summary>Jugadores que se fueron.</summary>
        public int Departures;
        /// <summary>Plata gastada en pases.</summary>
        public long Spent;
        /// <summary>Plata que entró por pases.</summary>
        public long Income;
        /// <summary>Lo que quedó: lo que entró menos lo gastado.</summary>
        public long Net => Income - Spent;
    }

    /// <summary>Historial del mercado (vive en <c>career.json</c>).</summary>
    [Serializable]
    public sealed class TransferLogConfig
    {
        /// <summary>Mercados completos que se guardan de los demás clubes; los movimientos del club del usuario no se borran nunca.</summary>
        public int KeepPeriods = 20;
        /// <summary>Media mínima del jugador para anotar que un club de la computadora fichó a un libre (rellenan plantel todos los años).</summary>
        public float FreeAgentMinRating = 60f;
    }
}
