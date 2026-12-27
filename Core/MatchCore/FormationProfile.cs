using System;

namespace Football.Core.MatchCore
{
    /// <summary>
    /// Lo que hace distinta a una formación (D-295): además de dónde se para cada uno, a qué juega. Los valores de estilo se suman al del equipo;
    /// los demás son factores o corrimientos. Con dibujo doble, lo ofensivo sale del dibujo con pelota y lo defensivo del dibujo sin pelota.
    /// Están emparejados entre sí con partidos medidos: ninguna gana de más, pero cada una se lleva mejor con unas que con otras.
    /// </summary>
    [Serializable]
    public sealed class FormationProfile
    {
        /// <summary>Nombre de la formación, p. ej. "4-4-2".</summary>
        public string Name = string.Empty;
        /// <summary>Con pelota: más (o menos) amplitud.</summary>
        public float Width;
        /// <summary>Con pelota: más (o menos) juego directo.</summary>
        public float Directness;
        /// <summary>Con pelota: más (o menos) riesgo.</summary>
        public float Risk;
        /// <summary>Con pelota: más (o menos) ritmo.</summary>
        public float Tempo;
        /// <summary>Sin pelota: línea más alta (o más baja).</summary>
        public float LineHeight;
        /// <summary>Sin pelota: más (o menos) presión.</summary>
        public float PressIntensity;
        /// <summary>Más (o menos) junto entre líneas.</summary>
        public float Compactness;
        /// <summary>Con pelota: la IA busca más a los de afuera (positivo) o juega más por adentro (negativo).</summary>
        public float WingPlay;
        /// <summary>Con pelota: cuánto se abren los de afuera (1 = lo de su puesto).</summary>
        public float WideWidth = 1f;
        /// <summary>Con pelota: cuánto se abren los volantes de adentro.</summary>
        public float MiddleWidth = 1f;
        /// <summary>Sin pelota: cuánto bajan los volantes de afuera, extremos o carrileros (fracción del largo del campo).</summary>
        public float WideDrop;
        /// <summary>Sin pelota: cuánto más arriba se quedan los delanteros para la contra (fracción del largo del campo).</summary>
        public float StrikerStay;
        /// <summary>Movimiento sin balón: cuánto sube el lateral del lado de la pelota.</summary>
        public float FullbackRun = 1f;
        /// <summary>Movimiento sin balón de los de afuera (volantes por banda, extremos y carrileros).</summary>
        public float WideRun = 1f;
        /// <summary>Movimiento sin balón de los volantes de adentro y del enganche.</summary>
        public float MiddleRun = 1f;
        /// <summary>Con qué frecuencia la IA arma paredes.</summary>
        public float OneTwo = 1f;
        /// <summary>Con qué frecuencia pican a la espalda de la defensa.</summary>
        public float Breaks = 1f;
        /// <summary>Cuánto prefiere la IA el centro cuando llega por afuera (se suma a su utilidad).</summary>
        public float Cross;
    }
}
