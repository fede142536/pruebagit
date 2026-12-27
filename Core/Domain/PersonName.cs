using System;
using System.Text;

namespace Football.Core.Domain
{
    /// <summary>Cómo se corta un nombre para mostrarlo: el apellido con su partícula («De Bruyne», «van Dijk») y sin quedarse solo con el agregado («Vinícius Jr.»).</summary>
    public static class PersonName
    {
        private static readonly string[] Particles =
        {
            "de", "del", "da", "di", "do", "dos", "das", "du", "la", "las", "le", "lo", "los", "el", "van", "von", "der", "den", "ter", "mac", "mc", "al"
        };

        private static readonly string[] Suffixes = { "jr", "jr.", "júnior", "junior" };

        private const string Accented = "ÁÀÄÂÃÅĂĀÇĆČĐÐÉÈËÊĘĒĚĞÍÌÏÎĪİŁÑŃŇÓÒÖÔÕØŌŐŘŚŠȘŞȚŢÚÙÜÛŪŮÝŸŹŽŻÞ";
        private const string PlainOfAccented = "AAAAAAAACCCDDEEEEEEEGIIIIIILNNNOOOOOOOORSSSSTTUUUUUUYYZZZT";

        /// <summary>Apellido para mostrar: la última palabra, con las partículas que lleve adelante o, si es un agregado («Jr.»), con la palabra anterior.</summary>
        /// <param name="fullName">Nombre completo (o el apellido solo).</param>
        public static string Surname(string fullName)
        {
            string full = (fullName ?? string.Empty).Trim();
            int start = full.LastIndexOf(' ') + 1;
            if (start > 0 && IsSuffix(full.Substring(start)))
            {
                start = WordBefore(full, start);
            }

            while (start > 0)
            {
                int previous = WordBefore(full, start);
                if (Array.IndexOf(Particles, full.Substring(previous, start - 1 - previous).ToLowerInvariant()) < 0)
                {
                    break;
                }

                start = previous;
            }

            return full.Substring(start);
        }

        /// <summary>Indica si una palabra es un agregado del nombre («Jr.», «Júnior») y no un apellido.</summary>
        /// <param name="word">Palabra.</param>
        public static bool IsSuffix(string word) => Array.IndexOf(Suffixes, (word ?? string.Empty).ToLowerInvariant()) >= 0;

        /// <summary>El texto en mayúsculas y sin tildes ni letras de otros alfabetos latinos («Çalhanoğlu» → «CALHANOGLU»), como en la espalda de una camiseta.</summary>
        /// <param name="text">Texto.</param>
        public static string Plain(string text)
        {
            var sb = new StringBuilder();
            foreach (char raw in (text ?? string.Empty).ToUpperInvariant())
            {
                int index = Accented.IndexOf(raw);
                sb.Append(index >= 0 ? PlainOfAccented[index] : raw == 'ı' ? 'I' : raw); // la «ı» turca no cambia al pasar a mayúsculas sin idioma
            }

            return sb.ToString().Replace("ß", "SS").Replace("Æ", "AE");
        }

        private static int WordBefore(string text, int start) => start < 2 ? 0 : text.LastIndexOf(' ', start - 2) + 1;
    }
}
