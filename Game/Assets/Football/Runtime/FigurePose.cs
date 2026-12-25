using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Pose de una persona dicha como la diría un director: dónde van las manos y los pies, cómo se inclina el tronco y hacia dónde mira. Los ángulos de hombros,
    /// codos, caderas y rodillas los resuelve <see cref="FigureSolver"/>. Todo en metros y grados, en el espacio de la figura (pies en el origen, mirando a +Z,
    /// su derecha hacia +X). La usan la hinchada, los suplentes, los fotógrafos y los directores técnicos.
    /// </summary>
    public struct FigurePose
    {
        /// <summary>Corrimiento de la cadera respecto de parado derecho (m); negativo en y = agachado o sentado.</summary>
        public Vector3 Hips;
        /// <summary>Giro de la cadera: inclinación hacia delante, rumbo y ladeo (grados).</summary>
        public Vector3 HipsTurn;
        /// <summary>Tronco: inclinación hacia delante, giro y ladeo (grados), repartidos entre la cintura y el pecho.</summary>
        public Vector3 Trunk;
        /// <summary>Cabeza: hacia abajo (positivo), giro y ladeo (grados), repartidos entre el cuello y la cabeza.</summary>
        public Vector3 Head;
        /// <summary>Dónde queda la muñeca izquierda y la derecha (m).</summary>
        public Vector3 HandL, HandR;
        /// <summary>Hacia dónde apunta cada codo.</summary>
        public Vector3 ElbowL, ElbowR;
        /// <summary>Giro propio de cada mano sobre su muñeca (grados).</summary>
        public Vector3 WristL, WristR;
        /// <summary>Corrimiento de cada tobillo respecto de parado derecho (m).</summary>
        public Vector3 FootL, FootR;
        /// <summary>Hacia dónde apunta cada rodilla (cero = hacia delante).</summary>
        public Vector3 KneeL, KneeR;
        /// <summary>Cuánto se levanta cada talón (grados).</summary>
        public float HeelL, HeelR;

        /// <summary>Pose intermedia entre dos.</summary>
        /// <param name="a">Pose de partida.</param>
        /// <param name="b">Pose de llegada.</param>
        /// <param name="t">Avance (0 a 1).</param>
        /// <returns>La mezcla.</returns>
        public static FigurePose Lerp(in FigurePose a, in FigurePose b, float t)
        {
            return new FigurePose
            {
                Hips = Vector3.Lerp(a.Hips, b.Hips, t), HipsTurn = Vector3.Lerp(a.HipsTurn, b.HipsTurn, t), Trunk = Vector3.Lerp(a.Trunk, b.Trunk, t), Head = Vector3.Lerp(a.Head, b.Head, t),
                HandL = Vector3.Lerp(a.HandL, b.HandL, t), HandR = Vector3.Lerp(a.HandR, b.HandR, t), ElbowL = Vector3.Lerp(a.ElbowL, b.ElbowL, t), ElbowR = Vector3.Lerp(a.ElbowR, b.ElbowR, t),
                WristL = Vector3.Lerp(a.WristL, b.WristL, t), WristR = Vector3.Lerp(a.WristR, b.WristR, t), FootL = Vector3.Lerp(a.FootL, b.FootL, t), FootR = Vector3.Lerp(a.FootR, b.FootR, t),
                KneeL = Vector3.Lerp(a.KneeL, b.KneeL, t), KneeR = Vector3.Lerp(a.KneeR, b.KneeR, t), HeelL = Mathf.Lerp(a.HeelL, b.HeelL, t), HeelR = Mathf.Lerp(a.HeelR, b.HeelR, t)
            };
        }
    }

    /// <summary>
    /// Convierte una <see cref="FigurePose"/> en el giro de cada hueso: el tronco se reparte por la columna y los brazos y las piernas se resuelven como dos barras
    /// articuladas (ley de cosenos) que llegan justo a donde se pidió, con el codo o la rodilla hacia el lado indicado. No crea objetos ni reserva memoria:
    /// escribe en los arreglos que recibe.
    /// </summary>
    public static class FigureSolver
    {
        private const float SpineShare = 0.45f, NeckShare = 0.4f, ReachLimit = 0.995f, Tiny = 1e-5f, ToeStraighten = 0.8f;

        /// <summary>Resuelve la pose.</summary>
        /// <param name="pose">Pose pedida.</param>
        /// <param name="local">Recibe el giro de cada hueso respecto de su padre (<see cref="SkinnedBodyGeometry.BoneCount"/> lugares).</param>
        /// <param name="world">Recibe el giro de cada hueso en el espacio de la figura (mismos lugares).</param>
        /// <param name="position">Recibe la posición de cada hueso en el espacio de la figura.</param>
        public static void Solve(in FigurePose pose, Quaternion[] local, Quaternion[] world, Vector3[] position)
        {
            Vector3[] rest = SkinnedBodyGeometry.BindPositions;
            local[(int)BodyBone.Root] = world[(int)BodyBone.Root] = Quaternion.identity;
            position[(int)BodyBone.Root] = rest[(int)BodyBone.Root];
            Turn(BodyBone.Pelvis, Quaternion.Euler(pose.HipsTurn), local, world);
            position[(int)BodyBone.Pelvis] = rest[(int)BodyBone.Pelvis] + pose.Hips;
            Follow(BodyBone.Spine, Quaternion.Euler(pose.Trunk * SpineShare), local, world, position);
            Follow(BodyBone.Chest, Quaternion.Euler(pose.Trunk * (1f - SpineShare)), local, world, position);
            Follow(BodyBone.Neck, Quaternion.Euler(pose.Head * NeckShare), local, world, position);
            Follow(BodyBone.Head, Quaternion.Euler(pose.Head * (1f - NeckShare)), local, world, position);
            Arm(BodyBone.ShoulderL, pose.HandL, pose.ElbowL, pose.WristL, local, world, position);
            Arm(BodyBone.ShoulderR, pose.HandR, pose.ElbowR, pose.WristR, local, world, position);
            Leg(BodyBone.HipL, rest[(int)BodyBone.AnkleL] + pose.FootL, pose.KneeL, pose.HeelL, local, world, position);
            Leg(BodyBone.HipR, rest[(int)BodyBone.AnkleR] + pose.FootR, pose.KneeR, pose.HeelR, local, world, position);
        }

        private static void Turn(BodyBone bone, Quaternion turn, Quaternion[] local, Quaternion[] world)
        {
            local[(int)bone] = turn;
            world[(int)bone] = world[SkinnedBodyGeometry.Parents[(int)bone]] * turn;
        }

        private static void Place(BodyBone bone, Quaternion[] world, Vector3[] position)
        {
            int b = (int)bone, parent = SkinnedBodyGeometry.Parents[b];
            position[b] = position[parent] + world[parent] * (SkinnedBodyGeometry.BindPositions[b] - SkinnedBodyGeometry.BindPositions[parent]);
        }

        private static void Follow(BodyBone bone, Quaternion turn, Quaternion[] local, Quaternion[] world, Vector3[] position)
        {
            Place(bone, world, position);
            Turn(bone, turn, local, world);
        }

        // Hombro, codo y muñeca son huesos seguidos, igual que cadera, rodilla y tobillo.
        private static void Arm(BodyBone shoulder, Vector3 hand, Vector3 elbow, Vector3 wrist, Quaternion[] local, Quaternion[] world, Vector3[] position)
        {
            Place(shoulder, world, position);
            Limb((int)shoulder, hand, elbow, false, local, world, position);
            var last = (BodyBone)((int)shoulder + 2);
            Turn(last, Quaternion.Euler(wrist), local, world);
        }

        private static void Leg(BodyBone hip, Vector3 ankle, Vector3 knee, float heel, Quaternion[] local, Quaternion[] world, Vector3[] position)
        {
            Place(hip, world, position);
            Vector3 aim = knee.sqrMagnitude > Tiny ? knee : Vector3.forward;
            Limb((int)hip, ankle, aim, true, local, world, position);
            // La suela queda apoyada, con la puntera hacia donde mira la rodilla; el talón se levanta girando sobre la punta.
            int foot = (int)hip + 2, shin = foot - 1;
            Quaternion flat = Quaternion.LookRotation(new Vector3(aim.x, 0f, Mathf.Max(aim.z, 0.1f))) * Quaternion.Euler(heel, 0f, 0f);
            local[foot] = Quaternion.Inverse(world[shin]) * flat;
            world[foot] = flat;
            Follow((BodyBone)(foot + 1), Quaternion.Euler(-heel * ToeStraighten, 0f, 0f), local, world, position);
        }

        /// <summary>Dos barras desde <paramref name="top"/> hasta el objetivo, con la articulación del medio hacia <paramref name="aim"/>.</summary>
        private static void Limb(int top, Vector3 target, Vector3 aim, bool leg, Quaternion[] local, Quaternion[] world, Vector3[] position)
        {
            Vector3[] rest = SkinnedBodyGeometry.BindPositions;
            int middle = top + 1, end = top + 2;
            Vector3 upperRest = rest[middle] - rest[top], lowerRest = rest[end] - rest[middle];
            float upper = upperRest.magnitude, lower = lowerRest.magnitude;
            Vector3 reach = target - position[top];
            float distance = Mathf.Clamp(reach.magnitude, Mathf.Abs(upper - lower) + Tiny, (upper + lower) * ReachLimit);
            Vector3 along = reach.sqrMagnitude > Tiny ? reach.normalized : Vector3.down;
            Vector3 side = aim - along * Vector3.Dot(aim, along);
            side = side.sqrMagnitude > Tiny ? side.normalized : Vector3.Cross(along, Vector3.right).normalized;
            float cos = Mathf.Clamp((upper * upper + distance * distance - lower * lower) / (2f * upper * distance), -1f, 1f);
            Vector3 joint = position[top] + along * (upper * cos) + side * (upper * Mathf.Sqrt(1f - cos * cos));
            Vector3 tip = position[top] + along * distance;
            Vector3 upperNow = joint - position[top], lowerNow = tip - joint;
            // Bisagra: el codo dobla hacia delante y la rodilla hacia atrás; en los dos casos la bisagra es el eje x del hueso en reposo.
            Vector3 hinge = Vector3.Cross(side, along);
            hinge = leg ? hinge : -hinge;
            Quaternion upperTurn = Aim(upperNow, hinge) * Quaternion.Inverse(Aim(upperRest, Vector3.right));
            Quaternion lowerTurn = Aim(lowerNow, hinge) * Quaternion.Inverse(Aim(lowerRest, Vector3.right));
            Quaternion parent = world[SkinnedBodyGeometry.Parents[top]];
            local[top] = Quaternion.Inverse(parent) * upperTurn;
            world[top] = upperTurn;
            position[middle] = joint;
            local[middle] = Quaternion.Inverse(upperTurn) * lowerTurn;
            world[middle] = lowerTurn;
            position[end] = tip;
        }

        /// <summary>Marco con el eje −Y a lo largo del hueso y el eje X en la bisagra.</summary>
        private static Quaternion Aim(Vector3 along, Vector3 hinge)
        {
            Vector3 up = -along.normalized;
            return Quaternion.LookRotation(Vector3.Cross(hinge, up), up);
        }
    }
}
