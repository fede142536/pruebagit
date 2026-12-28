using System.Collections.Generic;

namespace Football.Core.Management
{
    /// <summary>Qué es un dato de una noticia, para que la interfaz lo muestre como corresponde.</summary>
    public enum NewsArgKind
    {
        /// <summary>Texto o número común: se muestra tal cual.</summary>
        Plain,
        /// <summary>Identificador de un jugador: se muestra su nombre.</summary>
        Player,
        /// <summary>Monto en pesos sin formato: se muestra en la moneda de la carrera.</summary>
        Money,
        /// <summary>Tipo de instalación (<see cref="Football.Core.Domain.FacilityKind"/>): se muestra su nombre traducido.</summary>
        Facility
    }

    /// <summary>
    /// Tipo de cada dato de las noticias que no es texto listo. Los números que no figuran acá (días, partidos, rachas, temporadas) nunca se toman por
    /// identificadores de jugador, aunque coincidan con uno. Una noticia nueva que publique un identificador o un monto sin formato tiene que agregarse.
    /// </summary>
    public static class NewsArgs
    {
        private static readonly NewsArgKind[] FirstIsPlayer = { NewsArgKind.Player };
        private static readonly NewsArgKind[] TwoPlayers = { NewsArgKind.Player, NewsArgKind.Player };
        private static readonly NewsArgKind[] PlayerAndMoney = { NewsArgKind.Player, NewsArgKind.Money };
        private static readonly NewsArgKind[] MoneySecond = { NewsArgKind.Plain, NewsArgKind.Money };
        private static readonly NewsArgKind[] MoneyThird = { NewsArgKind.Plain, NewsArgKind.Plain, NewsArgKind.Money };

        private static readonly Dictionary<string, NewsArgKind[]> Kinds = new Dictionary<string, NewsArgKind[]>
        {
            { "news.injury", FirstIsPlayer }, { "news.suspension", FirstIsPlayer }, { "news.one_yellow_away", FirstIsPlayer }, { "news.promise_broken", FirstIsPlayer },
            { "news.retired", FirstIsPlayer }, { "news.retired_to_staff", FirstIsPlayer }, { "news.relapse", FirstIsPlayer },
            { "news.callup_injury", FirstIsPlayer }, { "news.callup_back", FirstIsPlayer }, { "news.training_injury", FirstIsPlayer }, { "news.training_out", FirstIsPlayer },
            { "news.training_gain", FirstIsPlayer }, { "news.training_week", new[] { NewsArgKind.Plain, NewsArgKind.Player } }, { "news.leave_request", FirstIsPlayer },
            { "news.mentor_shift", TwoPlayers }, { "news.feud", TwoPlayers },
            { "news.transfer_in", PlayerAndMoney }, { "news.transfer_out", PlayerAndMoney },
            { "news.renewal_counter", MoneySecond }, { "news.player_released", MoneySecond }, { "news.offer_received", MoneyThird }, { "news.offer_abroad", MoneyThird }, { "news.loan_bought", MoneyThird },
            { "news.loan_offer_obligation", new[] { NewsArgKind.Plain, NewsArgKind.Plain, NewsArgKind.Plain, NewsArgKind.Money } },
            { "news.pre_offer", MoneyThird }, { "news.pre_second", MoneyThird }, { "news.pre_champion", MoneySecond }, { "news.reserve_title", MoneySecond }, { "news.pitch_worn", MoneySecond },
            { "news.pre_friendly", new[] { NewsArgKind.Plain, NewsArgKind.Plain, NewsArgKind.Plain, NewsArgKind.Plain, NewsArgKind.Money } },
            { "news.facility_upgraded", new[] { NewsArgKind.Facility } }
        };

        /// <summary>Noticias que tienen algún dato que no se muestra tal cual.</summary>
        public static IEnumerable<string> Keys => Kinds.Keys;

        /// <summary>Tipo de un dato de una noticia.</summary>
        /// <param name="key">Clave de la noticia.</param>
        /// <param name="index">Posición del dato.</param>
        /// <returns>El tipo; <see cref="NewsArgKind.Plain"/> si se muestra tal cual.</returns>
        public static NewsArgKind KindOf(string key, int index) =>
            key != null && index >= 0 && Kinds.TryGetValue(key, out NewsArgKind[] kinds) && index < kinds.Length ? kinds[index] : NewsArgKind.Plain;
    }
}
