using Football.Core.MatchCore;
using UnityEngine;

namespace Football.Game
{
    /// <summary>Plano que muestra la cámara durante un festejo.</summary>
    public enum CelebrationShot
    {
        /// <summary>Sigue la cámara de juego: el balón en la red.</summary>
        Broadcast,
        /// <summary>De cerca y a la altura de la cara, acompañando al goleador.</summary>
        Scorer,
        /// <summary>La tribuna que festeja.</summary>
        Crowd,
        /// <summary>El abrazo, con la cámara girando despacio alrededor.</summary>
        Hug
    }

    /// <summary>
    /// Dirección de cámaras de un festejo, como en una transmisión: el gol, el goleador de cerca, un corte a la hinchada y el abrazo. Solo cuentas
    /// (sin objetos de Unity): dice qué plano toca y dónde va la cámara.
    /// </summary>
    public static class CelebrationCamera
    {
        /// <summary>Plano que corresponde a un instante del festejo.</summary>
        /// <param name="t">Ajustes.</param>
        /// <param name="style">Festejo.</param>
        /// <param name="seconds">Segundos desde el gol.</param>
        /// <param name="crowdFrom">Segundo en que se corta a la hinchada: cuando el goleador ya hizo su gesto y llegan a abrazarlo.</param>
        /// <param name="crowdTo">Segundo en que vuelve al goleador, ya abrazado.</param>
        /// <param name="hugging">El goleador ya está abrazado con sus compañeros.</param>
        /// <param name="crowdCheers">El gol fue del local y hay hinchada para mostrar.</param>
        /// <returns>El plano.</returns>
        public static CelebrationShot Shot(CelebrationTuning t, CelebrationStyle style, float seconds, float crowdFrom, float crowdTo, bool hugging, bool crowdCheers)
        {
            if (seconds < t.BroadcastSeconds || style == CelebrationStyle.None)
            {
                return CelebrationShot.Broadcast;
            }

            if (style == CelebrationStyle.Hurry)
            {
                return CelebrationShot.Scorer;
            }

            if (crowdCheers && style != CelebrationStyle.Quiet && seconds >= crowdFrom && seconds < crowdTo)
            {
                return CelebrationShot.Crowd;
            }

            return hugging ? CelebrationShot.Hug : CelebrationShot.Scorer;
        }

        /// <summary>Cámara cerca del goleador: del lado de la cancha y por delante de donde corre, así se le ve la cara con la tribuna de fondo.</summary>
        /// <param name="t">Ajustes.</param>
        /// <param name="shot">Plano (<see cref="CelebrationShot.Scorer"/> o <see cref="CelebrationShot.Hug"/>).</param>
        /// <param name="focus">El goleador, a la altura del piso.</param>
        /// <param name="side">Banda hacia la que festeja: +1 la del fondo, −1 la de las cámaras.</param>
        /// <param name="inward">Se festeja hacia el medio (cancha cerrada, penales), así que la cámara va más de frente.</param>
        /// <param name="seconds">Segundos desde el gol (mueve la cámara despacio).</param>
        /// <param name="position">Posición de la cámara.</param>
        /// <param name="lookAt">Punto al que mira.</param>
        public static void Close(CelebrationTuning t, CelebrationShot shot, Vector3 focus, float side, bool inward, float seconds, out Vector3 position, out Vector3 lookAt)
        {
            float end = focus.x >= 0f ? 1f : -1f;
            bool hug = shot == CelebrationShot.Hug;
            float distance = hug ? t.HugDistance : t.ScorerDistance;
            // Ángulo desde el eje largo de la cancha hacia la banda donde festeja; en el abrazo la cámara gira de a poco.
            float angle = ((inward ? t.InwardAngle : t.ScorerAngle) + (hug ? t.HugOrbitDegrees * (seconds - t.HugOrbitFrom) : 0f)) * Mathf.Deg2Rad;
            position = focus + new Vector3(-end * Mathf.Cos(angle) * distance, hug ? t.HugHeight : t.ScorerHeight, side * Mathf.Sin(angle) * distance);
            lookAt = focus + Vector3.up * (hug ? t.HugLookHeight : t.ScorerLookHeight);
        }

        /// <summary>Cámara a la hinchada: desde el césped, mirando hacia arriba a la cabecera donde se festeja, con un acercamiento lento.</summary>
        /// <param name="t">Ajustes.</param>
        /// <param name="end">Cabecera: −1 izquierda, +1 derecha.</param>
        /// <param name="halfLength">Medio largo de la cancha (m).</param>
        /// <param name="along">Punto de la cabecera, a lo ancho (m).</param>
        /// <param name="into">Segundos desde que empezó el plano.</param>
        /// <param name="position">Posición de la cámara.</param>
        /// <param name="lookAt">Punto al que mira.</param>
        public static void Crowd(CelebrationTuning t, float end, float halfLength, float along, float into, out Vector3 position, out Vector3 lookAt)
        {
            float push = t.CrowdPush * into;
            position = new Vector3(end * (halfLength - t.CrowdDistance + push), t.CrowdHeight, along * 0.55f);
            lookAt = new Vector3(end * (halfLength + t.CrowdDepth), t.CrowdLookHeight, along);
        }
    }
}
