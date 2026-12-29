using System;

namespace Football.Core.MatchCore
{
    /// <summary>
    /// Cuánto se nota cada atributo en la cancha de once (D-343). Todo gira alrededor de <see cref="Pivot"/>: a ese nivel no cambia nada, por encima mejora y por debajo empeora.
    /// El 3 contra 3 conserva lo suyo.
    /// </summary>
    [Serializable]
    public sealed class SkillConfig
    {
        /// <summary>Nivel (0..1) de un buen jugador de Primera: ahí los ajustes valen cero.</summary>
        public float Pivot = 0.7f;
        /// <summary>Error de puntería de un remate: cuánto baja o sube por cada unidad de Finishing y Composure.</summary>
        public float ShotError = 1.8f;
        /// <summary>Error de puntería de un pase: cuánto baja o sube por cada unidad de Passing.</summary>
        public float PassError = 2.2f;
        /// <summary>Límites de esos dos factores.</summary>
        public float ErrorLeast = 0.4f, ErrorMost = 2.2f;
        /// <summary>Cuántos metros más adentro del palo apunta el que define peor (y más cerca el que define mejor).</summary>
        public float CornerMargin = 1.6f;
        /// <summary>Lo menos que se acerca al palo (m).</summary>
        public float CornerLeast = 0.4f;
        /// <summary>Parte de la chance de atajar que le saca al arquero cada unidad de Finishing y Shooting del que remata (o que le regala, si es menos).</summary>
        public float BeatKeeper = 1.3f;
        /// <summary>Parte de la calidad de un pase que es visión (el resto, Passing).</summary>
        public float VisionShare = 0.4f;
        /// <summary>Un pase bien dado pasa lejos de la pierna del rival: alcance que pierde el que lo quiere cortar por cada unidad de Passing.</summary>
        public float CutReach = 1.3f;
        /// <summary>Un pase mal dado cuesta más de controlar: cuánto por cada unidad de Passing del que la dio.</summary>
        public float FeedQuality = 1.6f;
        /// <summary>Chance de ver un pase al espacio con visión de nivel <see cref="Pivot"/>…</summary>
        public float SeeThrough = 0.75f;
        /// <summary>…y cuánto cambia por cada unidad de Vision.</summary>
        public float SeeThroughSpread = 0.8f;
        /// <summary>Cuánto más busca al compañero libre por cada unidad de Vision.</summary>
        public float SeeFree = 5f;
        /// <summary>Metros de pase desde los que empieza a pesar la visión en la puntería…</summary>
        public float LongFrom = 14f;
        /// <summary>…y desde los que pesa lo mismo que el pase.</summary>
        public float LongFull = 28f;
        /// <summary>Sin la pelota corre más o menos por cada unidad de WorkRate (no pasa nunca de su velocidad punta).</summary>
        public float WorkSpeed = 0.6f;
        /// <summary>Parte del repliegue que hace un volante sin nada de sacrificio (0..1); con <see cref="Pivot"/> o más, lo hace entero.</summary>
        public float WorkDropLeast = 0.3f;
        /// <summary>Metros más lejos a los que sale a buscar el rival suelto por cada unidad de WorkRate.</summary>
        public float WorkReach = 6f;
    }
}
