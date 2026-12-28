using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    /// <summary>Árbitros: la lista y lo que cambia cada estilo (D-333).</summary>
    [Serializable]
    public sealed class RefereeConfig
    {
        /// <summary>Faltas que cobra cada estilo (parejo, deja jugar, tarjetero, localista).</summary>
        public float[] FoulScale = { 1f, 0.72f, 1.18f, 1f };
        /// <summary>Tarjetas que saca cada estilo.</summary>
        public float[] CardScale = { 1f, 0.6f, 1.6f, 1.05f };
        /// <summary>Cuánto se inclina por el local cada estilo.</summary>
        public float[] HomeBias = { 0f, 0f, 0f, 0.15f };
        /// <summary>Los árbitros. Los nombres son inventados.</summary>
        public RefereeProfile[] Roster =
        {
            new RefereeProfile("Hernán Quiroga Paz", "Argentina", RefereeStyle.Balanced),
            new RefereeProfile("Marcos Billordo", "Argentina", RefereeStyle.Strict),
            new RefereeProfile("Dardo Ferreccio", "Argentina", RefereeStyle.Lenient),
            new RefereeProfile("Leandro Santucho Ruiz", "Argentina", RefereeStyle.Homer),
            new RefereeProfile("Ezequiel Bramanti", "Argentina", RefereeStyle.Balanced),
            new RefereeProfile("Rodolfo Zabaljauregui", "Argentina", RefereeStyle.Strict),
            new RefereeProfile("Matías Orellano Vega", "Argentina", RefereeStyle.Lenient),
            new RefereeProfile("Gastón Prestipino", "Argentina", RefereeStyle.Balanced),
            new RefereeProfile("Néstor Aguilera Coria", "Argentina", RefereeStyle.Homer),
            new RefereeProfile("Ignacio Lavandeira", "Argentina", RefereeStyle.Lenient),
            new RefereeProfile("Sergio Monteagudo", "Argentina", RefereeStyle.Strict),
            new RefereeProfile("Pablo Cernadas Lugo", "Argentina", RefereeStyle.Balanced),
            new RefereeProfile("Thiago Bernardes Leal", "Brasil", RefereeStyle.Strict),
            new RefereeProfile("Everton Salvatti", "Brasil", RefereeStyle.Balanced),
            new RefereeProfile("Gonzalo Arrillaga", "Uruguay", RefereeStyle.Lenient),
            new RefereeProfile("Martín Etchebarne Silva", "Uruguay", RefereeStyle.Balanced),
            new RefereeProfile("Cristóbal Yáñez Soto", "Chile", RefereeStyle.Strict),
            new RefereeProfile("Edwin Caicedo Mora", "Colombia", RefereeStyle.Balanced),
            new RefereeProfile("Darío Ayala Benítez", "Paraguay", RefereeStyle.Lenient),
            new RefereeProfile("Renzo Huamán Ríos", "Perú", RefereeStyle.Homer),
            new RefereeProfile("Byron Chiluisa", "Ecuador", RefereeStyle.Homer),
            new RefereeProfile("Álvaro Mendiluce Rey", "España", RefereeStyle.Strict),
            new RefereeProfile("Oliver Hartwell", "Inglaterra", RefereeStyle.Lenient),
            new RefereeProfile("Fabrizio Colantuoni Verri", "Italia", RefereeStyle.Strict)
        };

        /// <summary>Designa a un árbitro: pone su nombre y lo que cambia su estilo.</summary>
        /// <param name="to">Condiciones del partido.</param>
        /// <param name="referee">Árbitro.</param>
        public void Appoint(MatchConditions to, RefereeProfile referee)
        {
            int s = (int)referee.Style;
            to.Referee = referee.Name;
            to.Style = referee.Style;
            to.FoulScale = FoulScale[s];
            to.CardScale = CardScale[s];
            to.HomeBias = HomeBias[s];
        }

        /// <summary>
        /// Sortea un árbitro. En un partido local es del país; en uno internacional (<paramref name="excluded"/>) es de otro que no juegue.
        /// </summary>
        /// <param name="rng">Azar.</param>
        /// <param name="country">País del torneo, o null si es internacional.</param>
        /// <param name="excluded">Países que juegan un partido internacional.</param>
        public RefereeProfile Pick(IRandom rng, string country, params string[] excluded)
        {
            int count = 0;
            for (int i = 0; i < Roster.Length; i++)
            {
                count += Fits(Roster[i], country, excluded) ? 1 : 0;
            }

            int left = rng.NextInt(0, Math.Max(1, count > 0 ? count : Roster.Length));
            for (int i = 0; i < Roster.Length; i++)
            {
                if ((count == 0 || Fits(Roster[i], country, excluded)) && left-- == 0)
                {
                    return Roster[i];
                }
            }

            return Roster[0];
        }

        private static bool Fits(RefereeProfile r, string country, string[] excluded) =>
            country != null ? r.Country == country : excluded == null || Array.IndexOf(excluded, r.Country) < 0;
    }

    /// <summary>Lo que le hace al juego una cancha gastada (con desgaste 1; se escala con <see cref="MatchConditions.PitchWear"/>) (D-335).</summary>
    [Serializable]
    public sealed class SurfaceConfig
    {
        /// <summary>El pasto disparejo frena la pelota: multiplica la fricción al rodar.</summary>
        public float Roll = 1.22f;
        /// <summary>Malos controles y toques largos.</summary>
        public float Miscontrol = 1.5f;
        /// <summary>Error de puntería de pases y remates.</summary>
        public float KickError = 1.14f;
        /// <summary>Cansancio: cuesta más correr.</summary>
        public float Stamina = 1.08f;
        /// <summary>Desvío del pique (grados): la pelota pica mal.</summary>
        public float BadBounceDeg = 9f;
        /// <summary>Cuánto cambia la altura del pique (fracción).</summary>
        public float BadBounceLift = 0.45f;
        /// <summary>Desgaste desde el que se nota en el pique.</summary>
        public float BadBounceFrom = 0.3f;
    }

    /// <summary>La altura: a quien no está acostumbrado le falta el aire y a todos la pelota les corre más (D-336).</summary>
    [Serializable]
    public sealed class AltitudeConfig
    {
        /// <summary>Metros desde los que se empieza a sentir.</summary>
        public float From = 1500f;
        /// <summary>Metros con los que se siente del todo.</summary>
        public float Full = 3700f;
        /// <summary>Con la altura del todo, el aire frena menos la pelota.</summary>
        public float BallDrag = 0.82f;

        /// <summary>Cuánto se siente una altura (0–1).</summary>
        /// <param name="metres">Metros sobre el nivel del mar.</param>
        public float Strain(float metres) => MathUtil.Clamp01((metres - From) / Math.Max(1f, Full - From));
    }

    /// <summary>VAR: qué se revisa, cada cuánto se da vuelta y cuánto dura (D-334).</summary>
    [Serializable]
    public sealed class VarConfig
    {
        /// <summary>Un gol se revisa si el que recibió el último pase estaba a menos de estos metros de la línea del offside.</summary>
        public float FineOffside = 0.7f;
        /// <summary>El gol se anula si estaba adelantado por más de estos metros.</summary>
        public float OffsideMargin = 0.02f;
        /// <summary>Segundos de juego que pasan, como mucho, entre ese pase y el gol.</summary>
        public float OffsideMemory = 12f;
        /// <summary>Probabilidad de revisar un penal cobrado por un roce o una entrada de frente.</summary>
        public float SoftPenaltyReview = 0.35f;
        /// <summary>De esos, los que se anulan.</summary>
        public float SoftPenaltyOverturn = 0.4f;
        /// <summary>Metros a cada lado de la línea del área en los que hay duda de si fue adentro.</summary>
        public float EdgeMetres = 0.8f;
        /// <summary>Con esa duda, probabilidad de que el árbitro lo cobre al revés y el VAR lo corrija.</summary>
        public float EdgeError = 0.4f;
        /// <summary>Probabilidad de que una roja directa salga del VAR y no de la cancha.</summary>
        public float RedReview = 0.6f;
        /// <summary>Probabilidad de revisar por posible roja una barrida por detrás que fue amarilla.</summary>
        public float YellowReview = 0.2f;
        /// <summary>Segundos reales de espera.</summary>
        public float WaitSeconds = 4f;
        /// <summary>Segundos reales con la decisión a la vista.</summary>
        public float VerdictSeconds = 2f;
        /// <summary>Minutos que se agregan por cada revisión.</summary>
        public float StoppageMinutes = 1f;
    }
}
