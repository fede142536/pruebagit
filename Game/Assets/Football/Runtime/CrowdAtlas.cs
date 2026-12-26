using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Football.Game
{
    /// <summary>
    /// Foto de grupo de la hinchada. Al empezar el partido se visten <see cref="FanWardrobe.Looks"/> personas con el mismo cuerpo que los jugadores, se las posa en
    /// <see cref="FanPoses.Frames"/> momentos y se las retrata de frente y de costado en una sola textura. En las tribunas cada hincha es un rectángulo que muestra su foto
    /// (<see cref="FanSheet"/>): se ven miles de personas con forma, ropa y gestos propios por mucho menos de lo que costaban los muñecos.
    /// </summary>
    public sealed class CrowdAtlas
    {
        /// <summary>Retratos por momento: casi de frente y de costado (el otro costado es su espejo).</summary>
        public const int Views = 2;

        private const int Slot = 0;
        private const float CellHeight = 2.4f, FootMargin = 0.05f, FrontYaw = 165f, SideYaw = 125f;
        private static readonly int[] Sizes = { 1536, 2048, 2048, 3072 };      // lado de la foto (píxeles) según el perfil gráfico: BAJA, MEDIA, ALTA y PC
        private static readonly int GridId = Shader.PropertyToID("_CrowdGrid"), CellId = Shader.PropertyToID("_CrowdCell");

        private readonly StudioPhoto _photo;

        /// <summary>Material con el que se dibujan los hinchas en las tribunas.</summary>
        public Material Material { get; }

        /// <summary>Las personas de la foto, en orden.</summary>
        public FanLook[] Looks { get; }

        /// <summary>La foto.</summary>
        public Texture Photo => _photo.Texture;

        /// <summary>Triángulos que se dibujaron para sacar la foto (una sola vez por partido).</summary>
        public int Triangles { get; private set; }

        /// <summary>Hay con qué dibujar la hinchada con fotos (si no, quedan los muñecos de siempre).</summary>
        public static bool Available => Materials.CrowdSpriteAvailable && Materials.PlayerShaderAvailable;

        /// <summary>Viste y retrata a la hinchada de un club.</summary>
        /// <param name="first">Camiseta titular.</param>
        /// <param name="second">Camiseta suplente.</param>
        /// <param name="quality">Perfil gráfico.</param>
        public CrowdAtlas(KitColors first, KitColors second, int quality) : this(first, second, FanWardrobe.Looks, Sizes[Mathf.Clamp(quality, 0, Sizes.Length - 1)])
        {
        }

        /// <summary>Viste y retrata solo a algunos (una tribuna de decorado, como la de la creación del DT).</summary>
        /// <param name="first">Camiseta titular.</param>
        /// <param name="second">Camiseta suplente.</param>
        /// <param name="people">Personas distintas (hasta <see cref="FanWardrobe.Looks"/>).</param>
        /// <param name="size">Lado de la foto (píxeles).</param>
        public CrowdAtlas(KitColors first, KitColors second, int people, int size)
        {
            Looks = Some(FanWardrobe.Dress(first, second), people);
            int cells = Looks.Length * Views * FanPoses.Frames;
            int columns = Mathf.CeilToInt(Mathf.Sqrt(cells * CellHeight / IdealWidth)), rows = (cells + columns - 1) / columns;
            Columns = columns;
            Rows = rows;
            CellWidth = rows * CellHeight / columns;
            Material = Materials.CreateCrowdSprite();
            Material.SetVector(GridId, new Vector4(columns, rows, 1f / columns, 1f / rows));
            Material.SetVector(CellId, new Vector4(CellWidth, CellHeight, FootMargin, 0f));
            _photo = new StudioPhoto("Hinchada", Slot, size, size, rows * CellHeight, Arrange);
            Material.mainTexture = _photo.Texture;
        }

        private static FanLook[] Some(FanLook[] all, int people)
        {
            if (people >= all.Length)
            {
                return all;
            }

            var some = new FanLook[people];
            for (int i = 0; i < people; i++)
            {
                some[i] = all[i * all.Length / people]; // vienen ordenados por clase de ropa: queda de todo
            }

            return some;
        }

        private const float IdealWidth = 1.24f; // lo que ocupa una persona con los brazos abiertos (m)

        /// <summary>Columnas, filas y ancho de cada celda (m) de la foto.</summary>
        public int Columns { get; }

        /// <summary>Filas de la foto.</summary>
        public int Rows { get; }

        /// <summary>Ancho de cada celda (m).</summary>
        public float CellWidth { get; }

        /// <summary>Alto de cada celda (m).</summary>
        public static float CellTall => CellHeight;

        private void Arrange(StudioPhoto photo)
        {
            Triangles = 0;
            var baker = new FigureBaker();
            for (int look = 0; look < Looks.Length; look++)
            {
                SkinnedBodyGeometry body = SkinnedBodyGeometry.Build(Looks[look].Spec, SkinnedBodyGeometry.FarLod);
                for (int view = 0; view < Views; view++)
                {
                    for (int frame = 0; frame < FanPoses.Frames; frame++)
                    {
                        int cell = (look * Views + view) * FanPoses.Frames + frame;
                        var feet = new Vector3((cell % Columns + 0.5f) * CellWidth, cell / Columns * CellHeight + FootMargin, 0f);
                        Pose(baker, body, Looks[look], (FanFrame)frame, feet, view == 0 ? FrontYaw : SideYaw);
                    }
                }

                Triangles += baker.TriangleCount;
                baker.Attach("Hinchas", photo.Set, photo.Meshes, false);
            }
        }

        private const float ScarfHeight = 0.15f, ScarfSag = 0.05f, ScarfReach = 0.42f, ScarfLift = 1.92f, ScarfForward = 0.12f, PhoneRaise = 0.16f;
        private const int ScarfStripes = 7;
        private static readonly Vector3 PalmL = new Vector3(-0.02f, -0.09f, 0.02f), PalmR = new Vector3(0.02f, -0.09f, 0.02f), PhoneSize = new Vector3(0.075f, 0.15f, 0.012f);
        private static readonly Color PhoneColor = new Color(0.05f, 0.05f, 0.06f);

        /// <summary>Posa a una persona y le pone en las manos lo que lleva.</summary>
        /// <param name="baker">Taller donde se agrega.</param>
        /// <param name="body">Su cuerpo vestido.</param>
        /// <param name="look">Quién es.</param>
        /// <param name="frame">Momento.</param>
        /// <param name="feet">Dónde se para.</param>
        /// <param name="yaw">Rumbo (grados).</param>
        internal static void Pose(FigureBaker baker, SkinnedBodyGeometry body, in FanLook look, FanFrame frame, Vector3 feet, float yaw)
        {
            FigurePose pose = FanPoses.Of(frame, look.Variety);
            bool scarf = look.Prop == FanProp.ScarfUp && (frame == FanFrame.ChantA || frame == FanFrame.ChantMid || frame == FanFrame.ChantB || frame == FanFrame.ArmsWide), phone = look.Prop == FanProp.Phone && frame == FanFrame.CalmB;
            if (scarf)
            {
                // Bufanda estirada sobre la cabeza, que se hamaca de un lado al otro al cantar.
                float tilt = frame == FanFrame.ChantA ? 0.09f : frame == FanFrame.ChantB ? -0.09f : 0f;
                pose = FanPoses.ArmsUp(ScarfReach, ScarfLift, ScarfForward);
                pose.HeelL = pose.HeelR = 0f;
                pose.HandL.y += tilt;
                pose.HandR.y -= tilt;
                pose.Trunk.z = tilt * 60f;
            }
            else if (phone)
            {
                pose = FanPoses.Filming(PhoneRaise);
            }

            baker.Add(body, pose, feet, yaw, 1f);
            if (scarf)
            {
                Color a = look.Spec.ScarfA.a > 0.5f ? look.Spec.ScarfA : look.Spec.Shirt, b = look.Spec.ScarfA.a > 0.5f ? look.Spec.ScarfB : look.Spec.Secondary;
                Vector3 left = baker.Point(BodyBone.WristL, PalmL), right = baker.Point(BodyBone.WristR, PalmR);
                baker.AddCloth(left, right, ScarfHeight, ScarfSag, a, b, ScarfStripes);
                baker.AddCloth(right, left, ScarfHeight, ScarfSag, b, a, ScarfStripes);
            }
            else if (phone)
            {
                Vector3 hands = (baker.Point(BodyBone.WristL, PalmL) + baker.Point(BodyBone.WristR, PalmR)) * 0.5f;
                baker.AddBox(hands + new Vector3(0f, 0.06f, 0f), PhoneSize, Quaternion.Euler(0f, yaw, 0f), PhoneColor, SkinnedBodyGeometry.BootId);
            }
        }

        /// <summary>Se llama una vez por cuadro: termina la foto (o la repite, si el teléfono la descartó).</summary>
        public void Tick()
        {
            if (_photo.Tick())
            {
                Material.mainTexture = _photo.Texture;
            }
        }

        /// <summary>Libera la foto y su material.</summary>
        public void Destroy()
        {
            _photo.Destroy();
            Object.Destroy(Material);
        }
    }

    /// <summary>Malla con los hinchas de un tramo de tribuna: un rectángulo por persona; el shader lo pone de frente a la cámara, elige su foto y lo mueve.</summary>
    public sealed class FanSheet
    {
        private readonly List<Vector3> _vertices = new List<Vector3>(), _data = new List<Vector3>();
        private readonly List<Color> _colors = new List<Color>();
        private readonly List<Vector2> _uv = new List<Vector2>();
        private readonly List<int> _triangles = new List<int>();
        private const float Headroom = 2.8f, Elbowroom = 1.2f; // lo que un hincha puede ocupar alrededor de sus pies (saltos, brazos en alto y avalancha)

        /// <summary>Personas agregadas.</summary>
        public int Count => _triangles.Count / 6;

        /// <summary>Agrega un hincha.</summary>
        /// <param name="feet">Dónde está parado.</param>
        /// <param name="look">Quién es (lugar en <see cref="CrowdAtlas.Looks"/>).</param>
        /// <param name="mirror">Dado vuelta: la misma persona con el gesto del otro lado.</param>
        /// <param name="tall">Estatura (0 = chico; 1 = alto).</param>
        /// <param name="seated">Mira sentado los momentos tranquilos.</param>
        /// <param name="calm">Cuánto le cuesta sumarse al canto (0 = el primero; 1 = el último).</param>
        /// <param name="phase">Desfase propio (0–1): nadie se mueve igual que el de al lado.</param>
        /// <param name="tint">Tono de su ropa y de la luz del lugar.</param>
        public void Add(Vector3 feet, int look, bool mirror, float tall, bool seated, float calm, float phase, Color tint)
        {
            int first = _vertices.Count;
            var data = new Vector3(tall * 2f - 1f, seated ? 1f : -1f, calm * 2f - 1f);
            tint.a = phase;
            for (int corner = 0; corner < 4; corner++)
            {
                _vertices.Add(feet);
                _data.Add(data);
                _colors.Add(tint);
                _uv.Add(new Vector2(look * 2f + (corner == 1 || corner == 2 ? 1f : 0f), (mirror ? 2f : 0f) + (corner >= 2 ? 1f : 0f)));
            }

            _triangles.Add(first);
            _triangles.Add(first + 2);
            _triangles.Add(first + 1);
            _triangles.Add(first);
            _triangles.Add(first + 3);
            _triangles.Add(first + 2);
        }

        /// <summary>Arma la malla.</summary>
        /// <returns>La malla, con lugar de sobra en sus límites para los saltos.</returns>
        public Mesh Build()
        {
            var mesh = new Mesh { name = "Hinchas" };
            if (_vertices.Count > ushort.MaxValue)
            {
                mesh.indexFormat = IndexFormat.UInt32;
            }

            mesh.SetVertices(_vertices);
            mesh.SetNormals(_data);
            mesh.SetColors(_colors);
            mesh.SetUVs(0, _uv);
            mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateBounds();
            Bounds b = mesh.bounds;
            b.Encapsulate(b.min - new Vector3(Elbowroom, 0f, Elbowroom));
            b.Encapsulate(b.max + new Vector3(Elbowroom, Headroom, Elbowroom));
            mesh.bounds = b;
            mesh.UploadMeshData(true); // ya está completa: pasa a la placa gráfica y suelta la copia en memoria (D-229)
            return mesh;
        }
    }
}
