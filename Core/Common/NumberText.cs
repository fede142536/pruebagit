using System.Globalization;

namespace Football.Core.Common
{
    /// <summary>
    /// Formato de los números que lee el jugador (separadores de miles y de decimales), según el idioma de la interfaz. Solo para mostrar: lo que se guarda
    /// en la partida o en archivos usa siempre <see cref="CultureInfo.InvariantCulture"/>.
    /// </summary>
    public static class NumberText
    {
        private static readonly NumberFormatInfo Spanish = NumberFormatInfo.ReadOnly(new NumberFormatInfo
        {
            NumberDecimalSeparator = ",", NumberGroupSeparator = ".", PercentDecimalSeparator = ",", PercentGroupSeparator = "."
        });

        /// <summary>Formato en uso (el inglés hasta que se elige idioma).</summary>
        public static NumberFormatInfo Format { get; private set; } = NumberFormatInfo.InvariantInfo;

        /// <summary>Elige el formato según el idioma: «5.000» y «4,5» en español; «5,000» y «4.5» en inglés.</summary>
        /// <param name="language">Código del idioma («es» o «en»).</param>
        public static void UseLanguage(string language) => Format = language == "es" ? Spanish : NumberFormatInfo.InvariantInfo;
    }
}
