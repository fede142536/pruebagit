using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Football.Game
{
    /// <summary>
    /// Junta personas ya posadas en una sola malla con el mismo material que los jugadores: cada una se dobla en el procesador una única vez, según su
    /// <see cref="FigurePose"/>, y después se dibujan todas juntas. Sirve para la foto de la que sale la hinchada (<see cref="CrowdAtlas"/>), los suplentes y los
    /// fotógrafos: gente que no necesita animarse hueso por hueso.
    /// </summary>
    public sealed class FigureBaker
    {
        private const float Cloth = SkinnedBodyGeometry.FabricId;
        private readonly List<Vector3> _vertices = new List<Vector3>(), _normals = new List<Vector3>(), _rest = new List<Vector3>();
        private readonly List<Vector3> _decalUv = new List<Vector3>(), _decalData = new List<Vector3>(), _decalInk = new List<Vector3>();
        private readonly List<Color> _colors = new List<Color>();
        private readonly List<Vector2> _masks = new List<Vector2>(), _detail = new List<Vector2>();
        private readonly List<int> _triangles = new List<int>();
        private readonly Quaternion[] _local = new Quaternion[SkinnedBodyGeometry.BoneCount], _world = new Quaternion[SkinnedBodyGeometry.BoneCount];
        private readonly Vector3[] _joints = new Vector3[SkinnedBodyGeometry.BoneCount];
        private readonly Matrix4x4[] _bones = new Matrix4x4[SkinnedBodyGeometry.BoneCount + SkinnedBodyGeometry.HalfTurnBones.Length];
        private const float SitDepth = -0.3f, LapFrom = -0.03f, LapTo = 0.06f, LapHeight = 0.086f, LapDip = 0.022f, LapDipWidth = 0.05f, LapUnfold = 0.65f;
        private Matrix4x4 _place;

        /// <summary>Vértices juntados hasta ahora.</summary>
        public int VertexCount => _vertices.Count;

        /// <summary>Triángulos juntados hasta ahora.</summary>
        public int TriangleCount => _triangles.Count / 3;

        /// <summary>Agrega una persona.</summary>
        /// <param name="body">Cuerpo vestido (<see cref="SkinnedBodyGeometry.Build"/>).</param>
        /// <param name="pose">Pose.</param>
        /// <param name="feet">Dónde apoya los pies.</param>
        /// <param name="yaw">Rumbo (grados; 0 = mirando a +Z).</param>
        /// <param name="scale">Tamaño (1 = un futbolista).</param>
        public void Add(SkinnedBodyGeometry body, in FigurePose pose, Vector3 feet, float yaw, float scale)
        {
            FigureSolver.Solve(pose, _local, _world, _joints);
            _place = Matrix4x4.TRS(feet, Quaternion.Euler(0f, yaw, 0f), new Vector3(scale, scale, scale));
            for (int b = 0; b < SkinnedBodyGeometry.BoneCount; b++)
            {
                _bones[b] = Bone(_world[b], b);
            }

            for (int h = 0; h < SkinnedBodyGeometry.HalfTurnBones.Length; h++)
            {
                // Auxiliar: en el mismo lugar que su hueso, con la mitad de su giro.
                int b = (int)SkinnedBodyGeometry.HalfTurnBones[h];
                Quaternion q = _local[b];
                q.w += q.w >= 0f ? 1f : -1f;
                _bones[SkinnedBodyGeometry.BoneCount + h] = Bone(_world[SkinnedBodyGeometry.Parents[b]] * q.normalized, b);
            }

            int first = _vertices.Count;
            List<Vector3> normals = body.MeshNormals();
            for (int i = 0; i < body.Vertices.Count; i++)
            {
                Vector3 p = body.Vertices[i], n = normals[i];
                float w = body.Weight0[i], k = 1f - w;
                Matrix4x4 m = _bones[body.Bone0[i]];
                Vector3 at = m.MultiplyPoint3x4(p) * w, turned = m.MultiplyVector(n) * w;
                if (k > 0f)
                {
                    m = _bones[body.Bone1[i]];
                    at += m.MultiplyPoint3x4(p) * k;
                    turned += m.MultiplyVector(n) * k;
                }

                _vertices.Add(at);
                _normals.Add(turned.normalized);
            }

            if (pose.Hips.y < SitDepth && body.ShirtCount > 0 && Mathf.Abs(pose.FootL.z - pose.FootR.z) < Mathf.Abs(SitDepth))
            {
                LayOnLap(first, body.ShirtCount);
            }

            _rest.AddRange(body.Vertices);
            _colors.AddRange(body.Colors);
            _masks.AddRange(body.Masks);
            _decalUv.AddRange(body.DecalUv);
            _decalData.AddRange(body.DecalData);
            _decalInk.AddRange(body.DecalInk);
            for (int i = 0; i < body.Vertices.Count; i++)
            {
                _detail.Add(i < body.DetailUv.Count ? body.DetailUv[i] : Vector2.zero);
            }

            foreach (int t in body.Triangles)
            {
                _triangles.Add(first + t);
            }
        }

        /// <summary>Sentado, el faldón de la camiseta se apoya sobre los muslos en vez de colgar entre las piernas.</summary>
        private void LayOnLap(int first, int count)
        {
            Vector3 hip = (_joints[(int)BodyBone.HipL] + _joints[(int)BodyBone.HipR]) * 0.5f, knee = (_joints[(int)BodyBone.KneeL] + _joints[(int)BodyBone.KneeR]) * 0.5f;
            Vector3 along = new Vector3(0f, knee.y - hip.y, knee.z - hip.z).normalized, up = new Vector3(0f, along.z, -along.y);
            Matrix4x4 back = _place.inverse;
            for (int i = first; i < first + count; i++)
            {
                Vector3 p = back.MultiplyPoint3x4(_vertices[i]) - hip;
                float t = Vector3.Dot(p, along), s = Vector3.Dot(p, up), top = LapHeight - LapDip * Mathf.Exp(-p.x * p.x / (LapDipWidth * LapDipWidth)), w = Mathf.SmoothStep(0f, 1f, (t - LapFrom) / (LapTo - LapFrom));
                if (s >= top || w <= 0f)
                {
                    continue;
                }

                p += (up * (top - s) + along * ((top - s) * LapUnfold)) * w;
                _vertices[i] = _place.MultiplyPoint3x4(p + hip);
                _normals[i] = Vector3.Lerp(_normals[i], _place.MultiplyVector(up).normalized, w).normalized;
            }
        }

        private Matrix4x4 Bone(Quaternion turn, int bone) =>
            _place * Matrix4x4.TRS(_joints[bone], turn, Vector3.one) * Matrix4x4.Translate(-SkinnedBodyGeometry.BindPositions[bone]);

        /// <summary>Dónde quedó una articulación de la última persona agregada.</summary>
        /// <param name="bone">Hueso.</param>
        /// <returns>El punto, en el espacio de la malla.</returns>
        public Vector3 Joint(BodyBone bone) => _place.MultiplyPoint3x4(_joints[(int)bone]);

        /// <summary>Un punto del cuerpo de la última persona agregada (palma, frente…), dicho respecto de un hueso en reposo.</summary>
        /// <param name="bone">Hueso.</param>
        /// <param name="offset">Corrimiento respecto de la articulación, en la pose de reposo (m).</param>
        /// <returns>El punto, en el espacio de la malla.</returns>
        public Vector3 Point(BodyBone bone, Vector3 offset) => _bones[(int)bone].MultiplyPoint3x4(SkinnedBodyGeometry.BindPositions[(int)bone] + offset);

        /// <summary>Paño entre dos puntos (bufanda en alto, bandera): cae un poco en el medio y lleva franjas de dos colores.</summary>
        /// <param name="from">Una punta de arriba.</param>
        /// <param name="to">La otra punta de arriba.</param>
        /// <param name="height">Alto del paño (m), hacia abajo.</param>
        /// <param name="sag">Cuánto cae en el medio (m).</param>
        /// <param name="a">Un color.</param>
        /// <param name="b">El otro.</param>
        /// <param name="stripes">Franjas a lo largo.</param>
        public void AddCloth(Vector3 from, Vector3 to, float height, float sag, Color a, Color b, int stripes)
        {
            Vector3 side = (to - from).normalized, normal = Vector3.Cross(side, Vector3.up).normalized;
            for (int s = 0; s < stripes; s++)
            {
                Color color = s % 2 == 0 ? a : b;
                color.a = Cloth;
                int first = _vertices.Count;
                for (int e = 0; e < 2; e++)
                {
                    float t = (s + e) / (float)stripes;
                    Vector3 top = Vector3.Lerp(from, to, t) + new Vector3(0f, -sag * 4f * t * (1f - t), 0f);
                    AddPlain(top, normal, color);
                    AddPlain(top + new Vector3(0f, -height, 0f), normal, color);
                }

                AddFace(first, first + 1, first + 3, first + 2);
            }
        }

        /// <summary>Caja girada (cámara de fotos, teléfono, silla…).</summary>
        /// <param name="centre">Centro.</param>
        /// <param name="size">Medidas (m).</param>
        /// <param name="turn">Giro.</param>
        /// <param name="color">Color.</param>
        /// <param name="material">Material del color (<see cref="SkinnedBodyGeometry.BootId"/> brilla como un botín; <see cref="SkinnedBodyGeometry.FabricId"/> es tela).</param>
        public void AddBox(Vector3 centre, Vector3 size, Quaternion turn, Color color, float material)
        {
            color.a = material;
            for (int axis = 0; axis < 3; axis++)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 n = Axis(axis) * s, u = Axis((axis + 1) % 3), v = Axis((axis + 2) % 3);
                    int first = _vertices.Count;
                    Vector3 middle = Vector3.Scale(n, size) * 0.5f, right = Vector3.Scale(u, size) * 0.5f, up = Vector3.Scale(v, size) * 0.5f;
                    AddPlain(centre + turn * (middle - right - up), turn * n, color);
                    AddPlain(centre + turn * (middle + right - up), turn * n, color);
                    AddPlain(centre + turn * (middle + right + up), turn * n, color);
                    AddPlain(centre + turn * (middle - right + up), turn * n, color);
                    AddFace(first, first + 1, first + 2, first + 3);
                }
            }
        }

        private static Vector3 Axis(int i) => i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward;

        /// <summary>Cilindro entre dos puntos (teleobjetivo, palo, bombo).</summary>
        /// <param name="from">Centro de una tapa.</param>
        /// <param name="to">Centro de la otra.</param>
        /// <param name="radius">Radio (m).</param>
        /// <param name="sides">Lados.</param>
        /// <param name="color">Color del costado.</param>
        /// <param name="caps">Color de las tapas.</param>
        /// <param name="material">Material del color.</param>
        public void AddCylinder(Vector3 from, Vector3 to, float radius, int sides, Color color, Color caps, float material)
        {
            color.a = caps.a = material;
            Vector3 along = (to - from).normalized, u = Vector3.Cross(along, Mathf.Abs(along.y) > 0.9f ? Vector3.right : Vector3.up).normalized, v = Vector3.Cross(along, u);
            int first = _vertices.Count;
            for (int i = 0; i <= sides; i++)
            {
                float a = Mathf.PI * 2f * i / sides;
                Vector3 n = u * Mathf.Cos(a) + v * Mathf.Sin(a);
                AddPlain(from + n * radius, n, color);
                AddPlain(to + n * radius, n, color);
            }

            for (int i = 0; i < sides; i++)
            {
                AddFace(first + i * 2, first + i * 2 + 1, first + i * 2 + 3, first + i * 2 + 2);
            }

            for (int end = 0; end < 2; end++)
            {
                int hub = _vertices.Count;
                Vector3 n = end == 0 ? -along : along, centre = end == 0 ? from : to;
                AddPlain(centre, n, caps);
                for (int i = 0; i <= sides; i++)
                {
                    float a = Mathf.PI * 2f * i / sides;
                    AddPlain(centre + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * radius, n, caps);
                }

                for (int i = 0; i < sides; i++)
                {
                    AddFace(hub, hub + 1 + i, hub + 2 + i, hub);
                }
            }
        }

        private void AddPlain(Vector3 p, Vector3 n, Color color)
        {
            _vertices.Add(p);
            _normals.Add(n);
            _rest.Add(p);
            _colors.Add(color);
            _masks.Add(new Vector2(0f, 0.001f)); // tela sin las ondas dibujadas del cuerpo procedural
            _decalUv.Add(Vector3.zero);
            _decalData.Add(new Vector3(-1f, -1f, -1f));
            _decalInk.Add(Vector3.zero);
            _detail.Add(Vector2.zero);
        }

        /// <summary>Cuadrilátero (o triángulo, si el último vértice repite el primero) con la cara hacia las normales de sus vértices.</summary>
        private void AddFace(int a, int b, int c, int d)
        {
            bool flip = Vector3.Dot(Vector3.Cross(_vertices[b] - _vertices[a], _vertices[c] - _vertices[a]), _normals[a]) < 0f;
            _triangles.Add(a);
            _triangles.Add(flip ? c : b);
            _triangles.Add(flip ? b : c);
            if (d != a)
            {
                _triangles.Add(a);
                _triangles.Add(flip ? d : c);
                _triangles.Add(flip ? c : d);
            }
        }

        /// <summary>Arma la malla con lo juntado y vacía el taller para la próxima.</summary>
        /// <param name="name">Nombre de la malla.</param>
        /// <returns>La malla: todos sus vértices van con un solo hueso.</returns>
        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name };
            if (_vertices.Count > ushort.MaxValue)
            {
                mesh.indexFormat = IndexFormat.UInt32;
            }

            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetColors(_colors);
            mesh.SetUVs(0, _masks);
            mesh.SetUVs(1, _rest);
            mesh.SetUVs(2, _decalUv);
            mesh.SetUVs(3, _decalData);
            mesh.SetUVs(4, _decalInk);
            mesh.SetUVs(5, _detail);
            mesh.SetTriangles(_triangles, 0);
            var weights = new BoneWeight[_vertices.Count];
            for (int i = 0; i < weights.Length; i++)
            {
                weights[i].weight0 = 1f;
            }

            mesh.boneWeights = weights;
            mesh.bindposes = new[] { Matrix4x4.identity };
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true); // ya está completa: pasa a la placa gráfica y suelta la copia en memoria (D-229)
            Clear();
            return mesh;
        }

        private void Clear()
        {
            _vertices.Clear();
            _normals.Clear();
            _rest.Clear();
            _colors.Clear();
            _masks.Clear();
            _decalUv.Clear();
            _decalData.Clear();
            _decalInk.Clear();
            _detail.Clear();
            _triangles.Clear();
        }

        /// <summary>Arma la malla y la pone en la escena con el material de los jugadores.</summary>
        /// <param name="name">Nombre del objeto.</param>
        /// <param name="parent">Padre.</param>
        /// <param name="meshes">Lista donde se anota la malla para liberarla después.</param>
        /// <param name="shadows">Proyecta sombra.</param>
        /// <returns>El componente que la dibuja.</returns>
        public SkinnedMeshRenderer Attach(string name, Transform parent, List<Mesh> meshes, bool shadows)
        {
            Mesh mesh = Build(name);
            meshes.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var renderer = go.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = mesh;
            renderer.sharedMaterials = new[] { Materials.GetPlayer(Color.white) };
            renderer.bones = new[] { go.transform };
            renderer.rootBone = go.transform;
            renderer.localBounds = mesh.bounds;
            renderer.updateWhenOffscreen = false;
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }
    }
}
