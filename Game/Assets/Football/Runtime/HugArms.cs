using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Los brazos de un abrazo se cierran sobre la otra persona: cada mano se apoya en su espalda (o en su pecho, si la abraza desde atrás), con la palma contra el cuerpo y el codo
    /// por afuera. Trabaja sobre dos esqueletos ya puestos en pose, así que da igual la distancia, la altura del salto o cuánto se inclinó cada uno. Sin asignaciones por fotograma.
    /// </summary>
    public static class HugArms
    {
        private const float Tiny = 1e-4f;
        private static readonly Vector3 PalmRest = Vector3.left; // la palma derecha en reposo mira hacia el cuerpo

        /// <summary>Apoya una mano en la espalda (o el pecho) de otra persona.</summary>
        /// <param name="own">Huesos del que abraza (<see cref="BodyBone"/>), ya en pose.</param>
        /// <param name="side">Brazo: 0 izquierdo, 1 derecho.</param>
        /// <param name="mate">Huesos del abrazado, ya en pose.</param>
        /// <param name="under">El brazo va por debajo del suyo, a la altura de las costillas; si no, por encima del hombro.</param>
        /// <param name="weight">Cuánto pesa sobre la pose que había (0 a 1).</param>
        public static void Hold(Transform[] own, int side, Transform[] mate, bool under, float weight)
        {
            if (weight <= 0f)
            {
                return;
            }

            HugTuning t = ViewTuning.Current.Hug;
            int arm = (int)(side == 0 ? BodyBone.ShoulderL : BodyBone.ShoulderR);
            Transform shoulder = own[arm], elbow = own[arm + 1], wrist = own[arm + 2], chest = mate[(int)BodyBone.Chest];
            Vector3 origin = SkinnedBodyGeometry.BindPositions[(int)BodyBone.Chest], from = chest.InverseTransformPoint(shoulder.position) + origin, me = chest.InverseTransformPoint(own[(int)BodyBone.Chest].position);
            me.y = 0f;
            me = me.sqrMagnitude > Tiny ? me.normalized : Vector3.forward;

            // Por qué lado del cuerpo del otro entra el brazo. El de abajo rodea las costillas solo si el hombro ya está por afuera; si no, le atravesaría el pecho: pasa por encima.
            bool behind = me.z < -t.BehindFrom;
            float facing = Mathf.Clamp01(me.z), lane = Mathf.Abs(from.x) > t.LaneFrom || Mathf.Abs(me.z) < t.LaneFrom ? Mathf.Sign(from.x) : (side == 0) == me.z > 0f ? 1f : -1f, aside = from.x * lane;
            under &= !behind && aside > t.RibsFrom;

            // El punto de apoyo, en el cuerpo del otro parado derecho (m): de frente, en la espalda del lado por donde entra el brazo; de costado, pasando la columna; desde atrás, en el pecho.
            float across = behind ? lane * t.HandAside : Mathf.Lerp(-me.x * t.FarSide, lane * Mathf.Clamp(aside * t.SameSide, t.HandAside * 0.5f, t.HandAside), facing);
            var spot = new Vector3(across, under ? t.UnderHeight : t.OverHeight, behind ? t.ChestDepth + t.HandThickness : -t.BackDepth - t.HandThickness);
            float arms = (SkinnedBodyGeometry.BindPositions[arm + 1] - SkinnedBodyGeometry.BindPositions[arm]).magnitude + (SkinnedBodyGeometry.BindPositions[arm + 2] - SkinnedBodyGeometry.BindPositions[arm + 1]).magnitude;
            if (!under && !behind)
            {
                // Si el brazo sobra, la mano sigue por la espalda, hacia abajo o hacia el otro hombro: doblado de más, el codo sale en punta.
                Vector3 onward = Vector3.Lerp(new Vector3(-Mathf.Sign(me.x), 0f, 0f), Vector3.down, facing * t.SlideDown).normalized;
                spot += onward * Mathf.Clamp(ToReach(spot - from, onward, arms * t.Relaxed), 0f, Mathf.Lerp(t.SlideAcross, t.SlideFall, facing));
            }

            Vector3 top = under ? new Vector3(lane * t.RibsAside, t.UnderHeight, 0f) : new Vector3(lane * Mathf.Clamp(aside, t.NeckAside, t.ShoulderAside), t.ShoulderTop, spot.z * t.TopDepth);

            // Si el brazo no llega, la mano se queda antes: sobre el hombro o al costado de las costillas.
            Vector3 target = chest.TransformPoint(spot - origin), near = chest.TransformPoint(top - origin);
            float reach = (Vector3.Distance(shoulder.position, elbow.position) + Vector3.Distance(elbow.position, wrist.position)) * t.Stretch;
            float far = Vector3.Distance(shoulder.position, target), close = Vector3.Distance(shoulder.position, near), lack = far > reach && far - close > Tiny ? Mathf.Clamp01((far - reach) / (far - close)) : 0f;
            target = Vector3.Lerp(target, near, lack);

            // El codo va por afuera del cuerpo del otro: por encima del hombro, al costado de las costillas o, si están lado a lado, por detrás de la espalda.
            var bend = under ? new Vector3(lane * facing, -t.UnderDrop, facing - 1f) : new Vector3(lane * t.OverAside, 1f, behind ? 0f : (facing - 1f) * t.OverBack);
            LimbReach.Solve(shoulder, elbow, wrist, target, chest.rotation * bend, weight);

            // La mano sigue la línea del antebrazo, acostada sobre la ropa y con la palma hacia adentro. El antebrazo pone parte del giro: la muñeca sola se vería retorcida.
            Vector3 normal = (chest.rotation * Vector3.Lerp(behind ? Vector3.forward : Vector3.back, under ? new Vector3(lane, 0f, 0f) : Vector3.up, lack)).normalized, along = (wrist.position - elbow.position).normalized, palm = side == 0 ? -PalmRest : PalmRest;
            Vector3 fingers = along - normal * Vector3.Dot(along, normal);
            fingers = fingers.sqrMagnitude > Tiny ? fingers.normalized : chest.rotation * Vector3.down;
            elbow.rotation = Quaternion.AngleAxis(AngleAbout(along, wrist.rotation * palm, -normal) * t.ForearmShare * weight, along) * elbow.rotation;
            LimbReach.Swing(wrist, wrist.rotation * (SkinnedBodyGeometry.BindPositions[arm + 2] - SkinnedBodyGeometry.BindPositions[arm + 1]), fingers, weight);
            wrist.rotation = Quaternion.AngleAxis(Mathf.Clamp(AngleAbout(fingers, wrist.rotation * palm, -normal), -t.WristTwist, t.WristTwist) * weight, fingers) * wrist.rotation;
        }

        /// <summary>Cuánto hay que avanzar en una dirección para quedar a una distancia dada del hombro (0 si ya está más lejos).</summary>
        private static float ToReach(Vector3 from, Vector3 direction, float distance)
        {
            float along = Vector3.Dot(from, direction), inside = along * along - from.sqrMagnitude + distance * distance;
            return inside <= 0f ? 0f : Mathf.Max(0f, Mathf.Sqrt(inside) - along);
        }

        /// <summary>Grados que hay que girar alrededor de un eje para que una dirección quede del lado de otra.</summary>
        private static float AngleAbout(Vector3 axis, Vector3 from, Vector3 to)
        {
            from -= axis * Vector3.Dot(from, axis);
            to -= axis * Vector3.Dot(to, axis);
            return from.sqrMagnitude < Tiny || to.sqrMagnitude < Tiny ? 0f : Mathf.Atan2(Vector3.Dot(Vector3.Cross(from, to), axis), Vector3.Dot(from, to)) * Mathf.Rad2Deg;
        }
    }
}
