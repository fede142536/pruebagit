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
        /// <summary>El gesto del goleador, desde abajo y casi de frente.</summary>
        Gesture,
        /// <summary>La tribuna que festeja.</summary>
        Crowd,
        /// <summary>El banco: los suplentes abrazados con el DT.</summary>
        Bench,
        /// <summary>Dos compañeros que se abrazan lejos del goleador.</summary>
        Mates,
        /// <summary>El abrazo, con la cámara girando despacio alrededor.</summary>
        Hug
    }

    /// <summary>Corte de cámara de un festejo.</summary>
    public struct CelebrationCut
    {
        /// <summary>Plano.</summary>
        public CelebrationShot Shot;
        /// <summary>Segundo del festejo en que empieza.</summary>
        public float From;
    }

    /// <summary>
    /// Dirección de cámaras de un festejo, como en una transmisión: el gol, el goleador de cerca, su gesto, cortes a la hinchada, al banco y a otros compañeros, y el abrazo.
    /// Solo cuentas (sin objetos de Unity): dice qué plano toca y dónde va la cámara.
    /// </summary>
    public static class CelebrationCamera
    {
        /// <summary>Cortes que puede tener un festejo además del abrazo final.</summary>
        private const int Extras = 3;

        /// <summary>Lugar para los cortes de <see cref="Plan"/>.</summary>
        public const int MaxCuts = Extras + 1;

        /// <summary>
        /// Reparte lo que queda del festejo, desde que el goleador terminó su gesto, entre la hinchada, el banco, otros compañeros y el abrazo final. Cada gol empieza por un
        /// plano distinto; si no hay tiempo para todos, quedan los que se alcanzan a ver bien.
        /// </summary>
        /// <param name="t">Ajustes.</param>
        /// <param name="from">Segundo en que empiezan los cortes.</param>
        /// <param name="until">Segundo en que termina el festejo.</param>
        /// <param name="crowd">Hay hinchada festejando.</param>
        /// <param name="bench">Hay banco festejando.</param>
        /// <param name="mates">Hay dos compañeros abrazándose lejos del goleador.</param>
        /// <param name="turn">Número de festejo: cambia el orden.</param>
        /// <param name="cuts">Recibe los cortes (<see cref="MaxCuts"/> lugares).</param>
        /// <returns>Cuántos cortes quedaron.</returns>
        public static int Plan(CelebrationTuning t, float from, float until, bool crowd, bool bench, bool mates, int turn, CelebrationCut[] cuts)
        {
            int count = 0;
            float need = t.HugSeconds, room = until - from;
            for (int i = 0; i < Extras; i++)
            {
                int kind = (i + turn) % Extras;
                bool there = kind == 0 ? crowd : kind == 1 ? bench : mates;
                float seconds = SecondsOf(t, ShotOf(kind));
                if (there && (need + seconds) * t.CutSqueeze <= room)
                {
                    need += seconds;
                    cuts[count++].Shot = ShotOf(kind);
                }
            }

            float pace = Mathf.Min(1f, room / need), at = from;
            for (int i = 0; i < count; i++)
            {
                cuts[i].From = at;
                at += SecondsOf(t, cuts[i].Shot) * pace;
            }

            cuts[count] = new CelebrationCut { Shot = CelebrationShot.Hug, From = at };
            return count + 1;
        }

        private static CelebrationShot ShotOf(int kind) => kind == 0 ? CelebrationShot.Crowd : kind == 1 ? CelebrationShot.Bench : CelebrationShot.Mates;

        private static float SecondsOf(CelebrationTuning t, CelebrationShot shot) => shot == CelebrationShot.Crowd ? t.CrowdSeconds : shot == CelebrationShot.Bench ? t.BenchSeconds : t.MatesSeconds;

        /// <summary>Plano que corresponde a un instante, antes de los cortes.</summary>
        /// <param name="t">Ajustes.</param>
        /// <param name="style">Festejo.</param>
        /// <param name="seconds">Segundos desde el gol.</param>
        /// <param name="posing">El goleador ya llegó y está haciendo su gesto.</param>
        /// <returns>El plano.</returns>
        public static CelebrationShot Opening(CelebrationTuning t, CelebrationStyle style, float seconds, bool posing)
        {
            if (seconds < t.BroadcastSeconds || style == CelebrationStyle.None)
            {
                return CelebrationShot.Broadcast;
            }

            return posing && style != CelebrationStyle.Hurry && style != CelebrationStyle.Quiet ? CelebrationShot.Gesture : CelebrationShot.Scorer;
        }

        /// <summary>Cámara al gesto del goleador: baja, cerca y casi de frente, con la tribuna detrás.</summary>
        /// <param name="t">Ajustes.</param>
        /// <param name="style">Festejo: la cuna, con los compañeros al lado, necesita más distancia; la palomita, mirar más abajo.</param>
        /// <param name="focus">El goleador, a la altura del piso.</param>
        /// <param name="facing">Hacia dónde mira (unitario, sobre el piso).</param>
        /// <param name="into">Segundos desde que empezó el plano: la cámara se corre de a poco.</param>
        /// <param name="position">Posición de la cámara.</param>
        /// <param name="lookAt">Punto al que mira.</param>
        public static void Gesture(CelebrationTuning t, CelebrationStyle style, Vector3 focus, Vector3 facing, float into, out Vector3 position, out Vector3 lookAt)
        {
            float goalSide = focus.x * facing.z >= 0f ? -1f : 1f; // del lado del arco: los compañeros llegan desde el medio y quedan detrás de él
            float angle = goalSide * (t.GestureAngle - t.GestureOrbit * into) * Mathf.Deg2Rad, c = Mathf.Cos(angle), s = Mathf.Sin(angle);
            bool row = style == CelebrationStyle.Cradle, low = style == CelebrationStyle.Dive;
            float distance = row ? t.CradleDistance : low ? t.DiveDistance : t.GestureDistance;
            position = focus + new Vector3(facing.x * c - facing.z * s, 0f, facing.x * s + facing.z * c) * distance + Vector3.up * t.GestureHeight;
            lookAt = focus + Vector3.up * (low ? t.DiveLookHeight : t.GestureLookHeight);
        }

        /// <summary>Cámara a los suplentes y el DT: desde la banda, a la altura de los ojos, pasando despacio por delante.</summary>
        /// <param name="t">Ajustes.</param>
        /// <param name="group">Centro del grupo, a la altura del piso.</param>
        /// <param name="into">Segundos desde que empezó el plano.</param>
        /// <param name="position">Posición de la cámara.</param>
        /// <param name="lookAt">Punto al que mira.</param>
        public static void Bench(CelebrationTuning t, Vector3 group, float into, out Vector3 position, out Vector3 lookAt)
        {
            float side = group.x >= 0f ? -1f : 1f; // desde el lado del medio de la cancha
            position = group + new Vector3(side * (t.BenchAside - t.BenchDrift * into), t.BenchHeight, t.BenchDistance);
            lookAt = group + Vector3.up * t.BenchLookHeight;
        }

        /// <summary>Cámara a dos compañeros: desde la banda de las cámaras, con la tribuna principal detrás.</summary>
        /// <param name="t">Ajustes.</param>
        /// <param name="focus">El medio de los dos, a la altura del piso.</param>
        /// <param name="into">Segundos desde que empezó el plano.</param>
        /// <param name="position">Posición de la cámara.</param>
        /// <param name="lookAt">Punto al que mira.</param>
        public static void Mates(CelebrationTuning t, Vector3 focus, float into, out Vector3 position, out Vector3 lookAt)
        {
            float angle = (t.MatesAngle - t.MatesOrbit * into) * Mathf.Deg2Rad;
            position = focus + new Vector3(Mathf.Sin(angle) * t.MatesDistance, t.MatesHeight, -Mathf.Cos(angle) * t.MatesDistance);
            lookAt = focus + Vector3.up * t.MatesLookHeight;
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
