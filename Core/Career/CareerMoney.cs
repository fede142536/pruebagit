using System;
using Football.Core.Common;

namespace Football.Core.Career
{
    /// <summary>
    /// Cómo se muestra el dinero: los montos del juego están guardados en pesos y se presentan en dólares (<c>US$</c>) o en pesos (<c>$</c>) según la moneda de la carrera.
    /// Es la única fuente del formato: la pantalla y los avisos del buzón usan las mismas funciones.
    /// </summary>
    public static class CareerMoney
    {
        /// <summary>Código de los dólares.</summary>
        public const string Dollars = "USD";
        /// <summary>Código de los pesos.</summary>
        public const string Pesos = "ARS";

        private const long Million = 1_000_000L, Thousand = 1_000L;
        private const double SmallThousands = 10_000.0;

        /// <summary>Es una moneda conocida (si no, se usa la de fábrica).</summary>
        /// <param name="code">Código.</param>
        public static bool IsKnown(string code) => string.Equals(code, Dollars, StringComparison.OrdinalIgnoreCase) || string.Equals(code, Pesos, StringComparison.OrdinalIgnoreCase);

        /// <summary>Normaliza un código a mayúsculas (devuelve <paramref name="fallback"/> si no se conoce).</summary>
        /// <param name="code">Código recibido.</param>
        /// <param name="fallback">Código por defecto.</param>
        public static string Normalize(string code, string fallback) => IsKnown(code) ? code.ToUpperInvariant() : fallback;

        /// <summary>Monto grande y corto: «US$1,2 M», «US$250 K», «$25 M».</summary>
        /// <param name="pesos">Monto en pesos (como lo guarda el juego).</param>
        /// <param name="currency">Moneda a mostrar.</param>
        /// <param name="pesosPerDollar">Cotización para los dólares.</param>
        public static string Compact(long pesos, string currency, long pesosPerDollar)
        {
            string sign = pesos < 0 ? "-" : string.Empty;
            long abs = Math.Abs(pesos);
            if (!string.Equals(currency, Dollars, StringComparison.OrdinalIgnoreCase))
            {
                return sign + "$" + (abs / Million).ToString("N0", NumberText.Format) + " M";
            }

            double dollars = abs / (double)Math.Max(1L, pesosPerDollar);
            if (dollars >= Million)
            {
                return sign + "US$" + (dollars / Million).ToString("0.0", NumberText.Format) + " M";
            }

            if (dollars >= Thousand)
            {
                if (dollars < SmallThousands)
                {
                    return sign + "US$" + (dollars / Thousand).ToString("0.#", NumberText.Format) + " K"; // un sueldo chico: sin el decimal, 1.200 y 1.400 se verían iguales
                }

                return sign + "US$" + Math.Round(dollars / Thousand).ToString("N0", NumberText.Format) + " K";
            }

            return sign + "US$" + Math.Round(dollars).ToString("N0", NumberText.Format);
        }

        /// <summary>Monto exacto con separador de miles, para precios (entradas): «US$8», «US$12,5» o «$8.000».</summary>
        /// <param name="pesos">Monto en pesos.</param>
        /// <param name="currency">Moneda a mostrar.</param>
        /// <param name="pesosPerDollar">Cotización para los dólares.</param>
        public static string Price(long pesos, string currency, long pesosPerDollar)
        {
            if (!string.Equals(currency, Dollars, StringComparison.OrdinalIgnoreCase))
            {
                return "$" + pesos.ToString("N0", NumberText.Format);
            }

            double dollars = pesos / (double)Math.Max(1L, pesosPerDollar);
            return "US$" + dollars.ToString(dollars < 100 ? "0.##" : "N0", NumberText.Format);
        }
    }
}
