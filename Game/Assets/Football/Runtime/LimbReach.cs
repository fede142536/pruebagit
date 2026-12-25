using UnityEngine;

namespace Football.Game
{
    /// <summary>Lleva la punta de un brazo o una pierna a un punto, doblando el codo o la rodilla hacia el lado que se le pide.</summary>
    public static class LimbReach
    {
        private const float Tiny = 1e-4f, Stretch = 0.995f; // nunca del todo estirado: el codo no pega saltos

        /// <summary>Acomoda los dos huesos sobre la pose que ya tienen.</summary>
        /// <param name="upper">Hombro o cadera.</param>
        /// <param name="lower">Codo o rodilla.</param>
        /// <param name="tip">Muñeca o tobillo.</param>
        /// <param name="target">Dónde va la punta (mundo).</param>
        /// <param name="bend">Hacia dónde apunta el codo o la rodilla (mundo; no hace falta que sea unitario).</param>
        /// <param name="weight">Cuánto pesa sobre la pose que había (0 a 1).</param>
        public static void Solve(Transform upper, Transform lower, Transform tip, Vector3 target, Vector3 bend, float weight)
        {
            Vector3 root = upper.position, middle = lower.position, end = tip.position, reach = target - root;
            float first = (middle - root).magnitude, second = (end - middle).magnitude, wanted = reach.magnitude;
            if (weight <= 0f || first < Tiny || second < Tiny || wanted < Tiny)
            {
                return;
            }

            float distance = Mathf.Clamp(wanted, Mathf.Abs(first - second) + Tiny, (first + second) * Stretch);
            Vector3 along = reach / wanted, side = bend - along * Vector3.Dot(bend, along);
            side = side.sqrMagnitude > Tiny * Tiny ? side.normalized : Vector3.zero;
            float forward = (first * first + distance * distance - second * second) / (2f * distance);
            Vector3 joint = along * forward + side * Mathf.Sqrt(Mathf.Max(0f, first * first - forward * forward)); // desde el hombro
            Swing(upper, middle - root, joint, weight);
            Swing(lower, tip.position - lower.position, along * distance - joint, weight);
        }

        /// <summary>Gira un hueso para que lo que apuntaba a un lado apunte a otro.</summary>
        /// <param name="bone">Hueso.</param>
        /// <param name="from">Dirección que tiene (mundo).</param>
        /// <param name="to">Dirección que se quiere (mundo).</param>
        /// <param name="weight">Cuánto (0 a 1).</param>
        public static void Swing(Transform bone, Vector3 from, Vector3 to, float weight)
            => bone.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(from, to), weight) * bone.rotation;
    }
}
