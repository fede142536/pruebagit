using System;
using Football.Core.Management;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.Career
{
    // Indicadores de gestión, eventos inesperados y sponsors: la partida los reparte en dos administradores (CareerEventManager y SponsorManager).
    public sealed partial class CareerSession
    {
        private CareerEventManager _events;
        private SponsorManager _sponsors;

        /// <summary>Parámetros de la carrera.</summary>
        internal CareerConfigs Config => _cfg;

        /// <summary>Eventos y sponsors de los archivos de datos.</summary>
        internal CareerContent Content => _cfg.Content;

        /// <summary>Eventos inesperados.</summary>
        public CareerEventManager Events => _events ?? (_events = new CareerEventManager(this));

        /// <summary>Sponsors.</summary>
        public SponsorManager Sponsors => _sponsors ?? (_sponsors = new SponsorManager(this));

        /// <summary>Respeto del Plantel (0–100).</summary>
        public float RespectScore => Data.Ops.Respect;

        /// <summary>Confianza del Vestuario (0–100).</summary>
        public float TrustScore => Data.Ops.Trust;

        /// <summary>Manejo del Club (0–100).</summary>
        public float ClubManagementScore => Data.Ops.Management;

        /// <summary>Evento inesperado esperando respuesta (null si no hay).</summary>
        public PendingEvent PendingEvent => Events.Pending;

        /// <summary>Azar para los eventos y sponsors: fijo por día y por motivo (con la semilla de la partida).</summary>
        internal IRandom OpsRandom(string salt)
        {
            int hash = 17;
            foreach (char c in salt)
            {
                hash = hash * 31 + c;
            }

            return new SeededRandom(Mix((Data.Today.Ticks / TimeSpan.TicksPerDay) * 1000003L + hash));
        }

        /// <summary>Publica una noticia en el buzón.</summary>
        internal void Post(string key, params string[] args) => _inbox.Post(key, args);

        /// <summary>Si el torneo (Apertura, Clausura…) de la temporada en curso ya terminó del todo (con su fase final).</summary>
        /// <param name="kind">Torneo.</param>
        internal bool IsCompetitionFinished(TournamentKind kind)
        {
            CompetitionInfo c = Data.Competitions.Find(x => x.Id == CompetitionInfo.IdOf(Data.Season, kind));
            return c != null && RecordOf(c).Finished;
        }

        /// <summary>Partidos seguidos que ganó (<paramref name="wins"/>) o perdió el usuario, contando hacia atrás desde el último (los empates cortan la racha).</summary>
        /// <param name="wins">Verdadero para victorias seguidas, falso para derrotas.</param>
        internal int UserStreak(bool wins)
        {
            int streak = 0;
            foreach (Fixture f in Data.Fixtures.Where(x => x.IsPlayed && Involves(x, Data.UserClubId)).OrderByDescending(x => x.Date).ThenByDescending(x => x.Id))
            {
                int diff = f.HomeClubId == Data.UserClubId ? f.HomeGoals.Value - f.AwayGoals.Value : f.AwayGoals.Value - f.HomeGoals.Value;
                if (diff == 0 && IsCup(f))
                {
                    diff = Knockout_Winner(f) == Data.UserClubId ? 1 : -1;
                }

                if (wins ? diff > 0 : diff < 0)
                {
                    streak++;
                }
                else
                {
                    break;
                }
            }

            return streak;
        }

        private int Knockout_Winner(Fixture f) => CupWinner(f);

        /// <summary>Resuelve el evento pendiente con la decisión elegida (ver <see cref="CareerEventManager.Resolve"/>).</summary>
        /// <param name="optionIndex">Posición de la decisión.</param>
        public EventOption ResolveEvent(int optionIndex) => Events.Resolve(optionIndex);

        /// <summary>Se llama al empezar una temporada: se reinician los contadores de la temporada.</summary>
        private void ResetOperationsForSeason()
        {
            Data.Ops.EventCountThisSeason.Clear();
            Data.Ops.SeasonRedCards = 0;
        }

        private const string CurrencyBlob = "currency";

        /// <summary>Moneda con la que se muestra el dinero de esta carrera («USD» o «ARS»); se guarda con la partida.</summary>
        public string Currency
        {
            get => CareerMoney.Normalize(Data.Ops.Blobs.TryGetValue(CurrencyBlob, out string code) ? code : null, CareerMoney.Normalize(_cfg.Career.DefaultCurrency, CareerMoney.Dollars));
            set => Data.Ops.Blobs[CurrencyBlob] = CareerMoney.Normalize(value, CareerMoney.Dollars);
        }

        /// <summary>Pesos por dólar de la carrera.</summary>
        public long PesosPerDollar => Math.Max(1L, _cfg.Career.PesosPerDollar);

        /// <summary>Monto corto en la moneda de la carrera (ver <see cref="CareerMoney.Compact"/>).</summary>
        /// <param name="pesos">Monto en pesos.</param>
        public string FormatMoney(long pesos) => CareerMoney.Compact(pesos, Currency, PesosPerDollar);

        /// <summary>Precio exacto en la moneda de la carrera (ver <see cref="CareerMoney.Price"/>).</summary>
        /// <param name="pesos">Monto en pesos.</param>
        public string FormatPrice(long pesos) => CareerMoney.Price(pesos, Currency, PesosPerDollar);

        private const string MatchOptionsBlob = "match";

        /// <summary>
        /// Dificultad, duración y velocidad elegidas para los partidos de esta carrera (se guardan con la partida); null mientras no se hayan tocado: valen las
        /// generales del juego.
        /// </summary>
        public CareerMatchOptions? MatchOptions
        {
            get => Data.Ops.Blobs.TryGetValue(MatchOptionsBlob, out string text) ? CareerMatchOptions.Parse(text) : null;
            set
            {
                if (value.HasValue)
                {
                    Data.Ops.Blobs[MatchOptionsBlob] = value.Value.Serialize();
                }
                else
                {
                    Data.Ops.Blobs.Remove(MatchOptionsBlob);
                }
            }
        }

        private const string NewsOffBlob = "newsoff";

        /// <summary>El tema de noticias está activado (los avisos de un tema apagado no se guardan en el buzón). Se guarda con la partida.</summary>
        /// <param name="category">Tema.</param>
        public bool IsNewsEnabled(NewsCategory category)
        {
            if (!Data.Ops.Blobs.TryGetValue(NewsOffBlob, out string off) || string.IsNullOrEmpty(off))
            {
                return true;
            }

            return Array.IndexOf(off.Split(','), ((int)category).ToString(System.Globalization.CultureInfo.InvariantCulture)) < 0;
        }

        /// <summary>Enciende o apaga un tema de noticias.</summary>
        /// <param name="category">Tema.</param>
        /// <param name="enabled">Verdadero para recibirlo.</param>
        public void SetNewsEnabled(NewsCategory category, bool enabled)
        {
            var off = new System.Collections.Generic.List<string>();
            for (int i = 0; i < NewsCategories.Count; i++)
            {
                bool on = i == (int)category ? enabled : IsNewsEnabled((NewsCategory)i);
                if (!on)
                {
                    off.Add(i.ToString(System.Globalization.CultureInfo.InvariantCulture));
                }
            }

            Data.Ops.Blobs[NewsOffBlob] = string.Join(",", off);
        }

        private bool NewsAccepted(string key) => NewsCategories.IsMandatory(key) || IsNewsEnabled(NewsCategories.Of(key));
    }
}
