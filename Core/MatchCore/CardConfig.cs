using System;

namespace Football.Core.MatchCore
{
    /// <summary>
    /// Cuándo sale una tarjeta: depende de cómo fue la falta y de lo que cortó, no de un sorteo parejo (D-313).
    /// </summary>
    [Serializable]
    public sealed class CardConfig
    {
        /// <summary>Probabilidad de amarilla de una falta de pie, de frente o de costado.</summary>
        public float Standing = 0.13f;
        /// <summary>De pie y por detrás.</summary>
        public float StandingBehind = 0.35f;
        /// <summary>Choque de hombro que terminó en falta.</summary>
        public float Charge = 0.15f;
        /// <summary>Barrida.</summary>
        public float Slide = 0.38f;
        /// <summary>Barrida por detrás.</summary>
        public float SlideBehind = 0.75f;
        /// <summary>Probabilidad de roja directa de una falta cualquiera.</summary>
        public float Red = 0.003f;
        /// <summary>Probabilidad de roja directa de una barrida por detrás.</summary>
        public float RedSlideBehind = 0.09f;
        /// <summary>Cuánto pesa la agresividad: con 1, el más agresivo ve la mitad más de tarjetas y el más tranquilo la mitad menos.</summary>
        public float AggressionWeight = 1.2f;
        /// <summary>Faltas que se le perdonan a un jugador antes de que el árbitro empiece a contarlas.</summary>
        public int FoulsForgiven = 2;
        /// <summary>Lo que suma cada falta de más del mismo jugador.</summary>
        public float RepeatStep = 0.2f;
        /// <summary>Lo que suma cortar un ataque prometedor.</summary>
        public float AttackBonus = 0.35f;
        /// <summary>Avance del atacante (0 su arco, 1 el rival) desde el que un ataque es prometedor.</summary>
        public float AttackProgress = 0.55f;
        /// <summary>Un ataque es prometedor si entre el atacante y el arco quedan, como mucho, estos defensores (con el que hizo la falta).</summary>
        public int AttackDefenders = 2;
        /// <summary>El último hombre que derriba al que se iba solo ve la roja; dentro del área, si quiso jugar la pelota, amarilla.</summary>
        public bool LastMan = true;
        /// <summary>Distancia al arco (m) hasta la que cuenta como ocasión clara.</summary>
        public float LastManDistance = 34f;
        /// <summary>Distancia al medio de la cancha (m) desde la que ya no lo es: iba por la banda.</summary>
        public float LastManSide = 20f;
        /// <summary>Cuánto se lo piensa el árbitro con uno que ya tiene amarilla (1 = nada).</summary>
        public float BookedLeniency = 0.6f;
        /// <summary>Faltas de un jugador de la IA que ya tiene amarilla: cuida la pierna.</summary>
        public float BookedCare = 0.4f;
        /// <summary>Segundos que espera el saque de una falta con tarjeta, para que se vea al árbitro mostrarla.</summary>
        public float ShowSeconds = 3.4f;

        /// <summary>El potrero conserva lo suyo: todas las faltas valen lo mismo.</summary>
        /// <param name="yellow">Probabilidad de amarilla.</param>
        /// <param name="red">Probabilidad de roja.</param>
        /// <param name="aggression">Peso de la agresividad.</param>
        public static CardConfig Even(float yellow, float red, float aggression) => new CardConfig
        {
            Standing = yellow, StandingBehind = yellow, Charge = yellow, Slide = yellow, SlideBehind = yellow, Red = red, RedSlideBehind = red,
            AggressionWeight = aggression, RepeatStep = 0f, AttackBonus = 0f, LastMan = false, BookedLeniency = 1f, BookedCare = 1f, ShowSeconds = 0f
        };
    }

    /// <summary>Cómo fue la entrada que terminó en falta.</summary>
    public enum FoulKind
    {
        /// <summary>De pie, de frente o de costado.</summary>
        Standing,
        /// <summary>De pie, por detrás.</summary>
        StandingBehind,
        /// <summary>Choque de hombro.</summary>
        Charge,
        /// <summary>Barrida.</summary>
        Slide,
        /// <summary>Barrida por detrás.</summary>
        SlideBehind
    }

    /// <summary>Lo que mira el árbitro para decidir la tarjeta.</summary>
    public struct FoulFacts
    {
        /// <summary>Cómo fue la entrada.</summary>
        public FoulKind Kind;
        /// <summary>Agresividad del que la cometió (0..1).</summary>
        public float Aggression;
        /// <summary>Amarillas que ya tenía.</summary>
        public int Yellows;
        /// <summary>Faltas que ya había hecho, sin contar esta.</summary>
        public int Fouls;
        /// <summary>Cortó un ataque prometedor.</summary>
        public bool StopsAttack;
        /// <summary>Era el último hombre y el rival se iba solo al arco.</summary>
        public bool LastMan;
        /// <summary>Fue dentro del área (penal).</summary>
        public bool InArea;
    }
}
