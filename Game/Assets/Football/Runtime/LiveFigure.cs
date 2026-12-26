using UnityEngine;
using UnityEngine.Rendering;

namespace Football.Game
{
    /// <summary>
    /// Persona que se mueve con una <see cref="FigurePose"/> por cuadro: tiene su propio esqueleto y puede compartir la malla con otras iguales. Es la versión liviana de
    /// <see cref="PlayerModel"/> para quien no juega: los hinchas del plano corto de la tribuna (<see cref="LiveFans"/>) y el director técnico de la creación de la carrera.
    /// </summary>
    public sealed class LiveFigure
    {
        private static readonly Quaternion[] Local = new Quaternion[SkinnedBodyGeometry.BoneCount], World = new Quaternion[SkinnedBodyGeometry.BoneCount];
        private static readonly Vector3[] Points = new Vector3[SkinnedBodyGeometry.BoneCount];
        private static readonly Vector3 BoundsCenter = new Vector3(0f, 1.05f, 0f), BoundsSize = new Vector3(2.2f, 2.7f, 2.2f);

        private readonly Transform[] _bones = new Transform[SkinnedBodyGeometry.BoneCount];
        private readonly Transform[] _skinBones;
        private readonly SkinnedMeshRenderer _skin;
        private readonly ClothSway _sway;

        /// <summary>Lugar de su ropa en movimiento para armar la malla (0 = la tela no se mueve sola).</summary>
        public int ClothPlace => _sway?.Place ?? 0;

        /// <summary>Raíz: los pies en el origen, mirando a +Z.</summary>
        public Transform Root { get; }

        /// <summary>Arma el esqueleto y le pone una malla.</summary>
        /// <param name="parent">Padre en la escena.</param>
        /// <param name="name">Nombre del objeto.</param>
        /// <param name="mesh">Cuerpo vestido (<see cref="PlayerModel.BuildMesh"/>).</param>
        /// <param name="materials">Materiales de la malla.</param>
        /// <param name="cloth">La ropa se mueve sola (<see cref="MoveCloth"/>): la malla se arma después, con <see cref="ClothPlace"/>.</param>
        public LiveFigure(Transform parent, string name, Mesh mesh, Material[] materials, bool cloth = false)
        {
            Root = Pivot(parent, name, Vector3.zero);
            Vector3[] rest = SkinnedBodyGeometry.BindPositions;
            for (int b = 0; b < _bones.Length; b++)
            {
                int p = SkinnedBodyGeometry.Parents[b];
                _bones[b] = Pivot(p < 0 ? Root : _bones[p], SkinnedBodyGeometry.BoneNames[b], rest[b] - (p < 0 ? Vector3.zero : rest[p]));
            }

            _skinBones = new Transform[SkinnedBodyGeometry.BindPoseCount];
            for (int b = 0; b < _skinBones.Length; b++)
            {
                int source = b < _bones.Length ? b : (int)SkinnedBodyGeometry.HalfTurnBones[b - _bones.Length];
                _skinBones[b] = b < _bones.Length ? _bones[b] : Pivot(_bones[source].parent, SkinnedBodyGeometry.BoneNames[source] + "_half", _bones[source].localPosition);
            }

            var go = new GameObject("Malla");
            go.transform.SetParent(Root, false);
            _skin = go.AddComponent<SkinnedMeshRenderer>();
            _skin.bones = _skinBones;
            _skin.rootBone = _bones[(int)BodyBone.Root];
            _skin.quality = SkinQuality.Bone2;
            _skin.updateWhenOffscreen = false;
            _skin.skinnedMotionVectors = false;
            _skin.localBounds = new Bounds(BoundsCenter, BoundsSize);
            _skin.shadowCastingMode = ShadowCastingMode.Off;
            _skin.receiveShadows = false;
            _sway = cloth ? new ClothSway(_bones) : null;
            Wear(mesh, materials);
        }

        /// <summary>Avanza la tela un cuadro, después de <see cref="Show"/>.</summary>
        /// <param name="deltaTime">Tiempo del cuadro (s).</param>
        public void MoveCloth(float deltaTime) => _sway?.Update(deltaTime);

        /// <summary>Cambia de cuerpo o de ropa sin rehacer el esqueleto.</summary>
        /// <param name="mesh">Cuerpo vestido.</param>
        /// <param name="materials">Sus materiales.</param>
        public void Wear(Mesh mesh, Material[] materials)
        {
            _skin.sharedMesh = mesh;
            _skin.sharedMaterials = materials;
        }

        private static Transform Pivot(Transform parent, string name, Vector3 at)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            return t;
        }

        /// <summary>Un hueso, para colgarle algo o saber dónde está.</summary>
        /// <param name="bone">Hueso.</param>
        /// <returns>Su transformación.</returns>
        public Transform Bone(BodyBone bone) => _bones[(int)bone];

        /// <summary>Pone a la persona en una pose. No reserva memoria.</summary>
        /// <param name="pose">Pose.</param>
        public void Show(in FigurePose pose)
        {
            FigureSolver.Solve(pose, Local, World, Points);
            for (int b = 0; b < _bones.Length; b++)
            {
                _bones[b].localRotation = Local[b];
            }

            _bones[(int)BodyBone.Pelvis].localPosition = Points[(int)BodyBone.Pelvis] - Points[(int)BodyBone.Root];
            SettleArms();
        }

        /// <summary>Esqueleto, para que otro lo abrace.</summary>
        internal Transform[] Bones => _bones;

        /// <summary>Acomoda los huesos auxiliares, que giran la mitad que el suyo. Hace falta después de mover los brazos (<see cref="HugArms"/>).</summary>
        public void SettleArms()
        {
            for (int b = _bones.Length; b < _skinBones.Length; b++)
            {
                Quaternion q = _bones[(int)SkinnedBodyGeometry.HalfTurnBones[b - _bones.Length]].localRotation;
                q.w += q.w < 0f ? -1f : 1f;
                _skinBones[b].localRotation = q.normalized;
            }
        }
    }
}
