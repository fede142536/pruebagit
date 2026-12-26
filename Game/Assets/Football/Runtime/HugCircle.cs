using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Los que se abrazan: decide con quién cierra cada uno cada brazo y lo hace de a poco. Primero todos se ponen en pose, después se anotan (<see cref="Join"/>) y al final
    /// <see cref="Close"/> apoya las manos (<see cref="HugArms"/>). El que suelta a uno para agarrar a otro baja el brazo antes. Sin asignaciones por fotograma.
    /// </summary>
    public sealed class HugCircle
    {
        /// <summary>No se abraza con nadie.</summary>
        public const int Nobody = 0;

        private readonly int[] _group, _mate;
        private readonly float[] _arm, _weight;
        private readonly Transform[][] _bones;
        private readonly HugTuning _tuning = ViewTuning.Current.Hug;
        private bool _any;

        /// <summary>Prepara el lugar para una cantidad de personas.</summary>
        /// <param name="people">Cuántas personas puede haber.</param>
        public HugCircle(int people)
        {
            _group = new int[people];
            _mate = new int[people * 2];
            _arm = new float[people * 2];
            _weight = new float[people];
            _bones = new Transform[people][];
            for (int k = 0; k < _mate.Length; k++)
            {
                _mate[k] = -1;
            }
        }

        /// <summary>Con quién cierra un brazo ahora (−1 si con nadie).</summary>
        /// <param name="person">Persona.</param>
        /// <param name="side">Brazo: 0 izquierdo, 1 derecho.</param>
        public int MateOf(int person, int side) => _mate[person * 2 + side];

        /// <summary>Anota a una persona que ya está en pose.</summary>
        /// <param name="person">Persona.</param>
        /// <param name="group">Grupo: solo se abrazan los del mismo (<see cref="Nobody"/> = no se abraza).</param>
        /// <param name="bones">Su esqueleto (<see cref="BodyBone"/>).</param>
        /// <param name="weight">Cuánto está metida en la pose del abrazo (0 a 1).</param>
        public void Join(int person, int group, Transform[] bones, float weight)
        {
            _group[person] = group;
            _bones[person] = bones;
            _weight[person] = weight;
            _any |= group != Nobody;
        }

        /// <summary>Cierra los brazos de todos.</summary>
        /// <param name="deltaTime">Tiempo del cuadro (s).</param>
        /// <param name="scale">Tamaño de las figuras.</param>
        /// <param name="cut">Hubo un corte de cámara: aparecen ya abrazados.</param>
        /// <returns>Verdadero si movió algún brazo.</returns>
        public bool Close(float deltaTime, float scale, bool cut)
        {
            if (!_any)
            {
                return false;
            }

            _any = false;
            for (int i = 0; i < _group.Length; i++)
            {
                int left = -1, right = -1;
                if (_group[i] != Nobody)
                {
                    Choose(i, scale, out left, out right);
                }

                _any |= Hold(i, 0, left, deltaTime, cut) | Hold(i, 1, right, deltaTime, cut);
            }

            return _any;
        }

        private bool Hold(int person, int side, int wanted, float deltaTime, bool cut)
        {
            int k = person * 2 + side;
            _arm[k] = Mathf.MoveTowards(_arm[k], _mate[k] == wanted && wanted >= 0 ? 1f : 0f, cut ? 1f : deltaTime / _tuning.ArmSeconds);
            if (_arm[k] <= 0f)
            {
                _mate[k] = wanted;
                _arm[k] = cut && wanted >= 0 ? 1f : 0f;
            }

            if (_mate[k] < 0)
            {
                return false;
            }

            // El izquierdo va por debajo del brazo del otro y el derecho por encima del hombro: así encajan los dos abrazos.
            HugArms.Hold(_bones[person], side, _bones[_mate[k]], side == 0, Mathf.SmoothStep(0f, 1f, _arm[k]) * _weight[person]);
            return true;
        }

        /// <summary>Con qué compañero cierra cada brazo: el más cercano de ese lado y, si hay para elegir, uno distinto con cada uno.</summary>
        private void Choose(int person, float scale, out int left, out int right)
        {
            Transform heart = _bones[person][(int)BodyBone.Chest], root = _bones[person][(int)BodyBone.Root].parent;
            Vector3 forward = root.rotation * Vector3.forward, aside = root.rotation * Vector3.right;
            int left2 = -1, right2 = -1;
            float leftCost = float.MaxValue, leftCost2 = float.MaxValue, rightCost = float.MaxValue, rightCost2 = float.MaxValue;
            left = right = -1;
            for (int j = 0; j < _group.Length; j++)
            {
                if (j == person || _group[j] != _group[person])
                {
                    continue;
                }

                Vector3 way = _bones[j][(int)BodyBone.Chest].position - heart.position;
                way.y = 0f;
                float distance = way.magnitude / scale;
                if (distance > _tuning.HoldDistance || distance < 1e-3f)
                {
                    continue;
                }

                way = way.normalized;
                float ahead = Vector3.Dot(way, forward) * _tuning.LookAhead, beside = Vector3.Dot(way, aside) * _tuning.LookAside;
                Rank(j, distance * (1f + _tuning.AngleCost * (1f - ahead + beside)) * (_mate[person * 2] == j ? _tuning.Loyalty : 1f), ref left, ref left2, ref leftCost, ref leftCost2);
                Rank(j, distance * (1f + _tuning.AngleCost * (1f - ahead - beside)) * (_mate[person * 2 + 1] == j ? _tuning.Loyalty : 1f), ref right, ref right2, ref rightCost, ref rightCost2);
            }

            if (left < 0 || left != right || left2 < 0)
            {
                return;
            }

            // Los dos brazos eligieron al mismo: el que menos pierde agarra al siguiente, si queda a mano.
            float leftLoss = leftCost2 - leftCost, rightLoss = rightCost2 - rightCost;
            if (Mathf.Min(leftLoss, rightLoss) > _tuning.ShareCost)
            {
                return;
            }

            if (leftLoss < rightLoss)
            {
                left = left2;
            }
            else
            {
                right = right2;
            }
        }

        private static void Rank(int who, float cost, ref int first, ref int second, ref float firstCost, ref float secondCost)
        {
            if (cost < firstCost)
            {
                second = first;
                secondCost = firstCost;
                first = who;
                firstCost = cost;
            }
            else if (cost < secondCost)
            {
                second = who;
                secondCost = cost;
            }
        }
    }
}
