// Mallas, materiales, texturas, cámaras y objetos dibujables. Guardan los datos y los mandan al navegador (WebGL) cuando hacen falta.
using System;
using System.Collections.Generic;
using Football.Web;

namespace UnityEngine.Rendering
{
    public enum ShadowCastingMode { Off, On }
    public enum IndexFormat { UInt16, UInt32 }

    /// <summary>Perfil gráfico: el juego le fija la escala de dibujo y el suavizado de bordes.</summary>
    public class RenderPipelineAsset : Object
    {
        public int msaaSampleCount { get; set; } = 1;
        public float renderScale { get; set; } = 1f;
    }

    /// <summary>Acceso al perfil gráfico.</summary>
    public static class GraphicsSettings { public static RenderPipelineAsset defaultRenderPipeline { get; } = new RenderPipelineAsset(); }
}

namespace UnityEngine
{
    using UnityEngine.Rendering;

    public enum TextureFormat { RGBA32, R8, Alpha8, RGB24 }
    public enum FilterMode { Point, Bilinear, Trilinear }
    public enum TextureWrapMode { Repeat, Clamp }
    public enum AnisotropicFiltering { Disable, Enable, ForceEnable }
    public enum SkinQuality { Auto, Bone1, Bone2, Bone4 }
    public enum CameraClearFlags { Skybox = 1, SolidColor = 2, Depth = 3, Nothing = 4 }
    public enum LightShadows { None, Hard, Soft }

    /// <summary>Perfil de calidad.</summary>
    public static class QualitySettings
    {
        public static int vSyncCount { get; set; }
        public static int antiAliasing { get; set; }
        public static AnisotropicFiltering anisotropicFiltering { get; set; }
        public static RenderPipelineAsset renderPipeline => GraphicsSettings.defaultRenderPipeline;
    }

    /// <summary>Peso de dos huesos por vértice.</summary>
    public struct BoneWeight { public int boneIndex0, boneIndex1, boneIndex2, boneIndex3; public float weight0, weight1, weight2, weight3; }

    /// <summary>Malla de triángulos.</summary>
    public sealed class Mesh : Object
    {
        private static int s_ids;
        internal readonly int Id = ++s_ids;
        private Vector3[] _v = Array.Empty<Vector3>(), _n;
        private Color32[] _c;
        private Vector2[] _uv, _uv5;
        private Vector3[] _uv2, _uv3, _uv4;
        private BoneWeight[] _w;
        private Vector4[] _t;
        private readonly List<int[]> _tris = new List<int[]>();
        private int[] _first = Array.Empty<int>(), _count = Array.Empty<int>();
        private bool _dirty = true, _uploaded;
        internal bool Skinned;
        internal int SwayPlace; // lugar de su ropa en movimiento (parte entera de la máscara; 0 = quieta)

        public IndexFormat indexFormat { get; set; }
        public Bounds bounds { get; set; }
        public Matrix4x4[] bindposes { get; set; }
        public int vertexCount => _v.Length;
        public BoneWeight[] boneWeights { set { _w = value; Skinned = true; _dirty = true; } }
        public int subMeshCount { get => _tris.Count; set { while (_tris.Count < value) _tris.Add(Array.Empty<int>()); _dirty = true; } }

        public Vector3[] vertices { set { _v = value; _dirty = true; } }
        public int[] triangles { set => SetTriangles(value, 0); }
        public void SetVertices(List<Vector3> v) { _v = v.ToArray(); _dirty = true; }
        public void SetVertices(Vector3[] v) { _v = v; _dirty = true; }
        public void SetNormals(List<Vector3> n) { _n = n.ToArray(); _dirty = true; }
        public void SetTangents(List<Vector4> t) { _t = t.ToArray(); _dirty = true; }
        public void SetColors(List<Color> c) { _c = new Color32[c.Count]; for (int i = 0; i < _c.Length; i++) _c[i] = c[i]; _dirty = true; }
        public void SetColors(List<Color32> c) { _c = c.ToArray(); _dirty = true; }
        public void SetUVs(int channel, List<Vector2> uv) { if (channel == 0) _uv = uv.ToArray(); else if (channel == 5) _uv5 = uv.ToArray(); _dirty = true; }

        public void SetUVs(int channel, List<Vector3> uv)
        {
            // El canal 1 (posición de reposo) es la misma posición del vértice: el dibujo ya la tiene.
            if (channel == 2) _uv2 = uv.ToArray(); else if (channel == 3) _uv3 = uv.ToArray(); else if (channel == 4) _uv4 = uv.ToArray();
            _dirty = true;
        }

        public void SetTriangles(List<int> t, int sub) => SetTriangles(t.ToArray(), sub);
        public void SetTriangles(int[] t, int sub) { while (_tris.Count <= sub) _tris.Add(Array.Empty<int>()); _tris[sub] = t; _dirty = true; }
        public void GetVertices(List<Vector3> into) { into.Clear(); into.AddRange(_v); }
        public void GetNormals(List<Vector3> into) { into.Clear(); if (_n != null) into.AddRange(_n); }
        public void GetTriangles(List<int> into, int sub) { into.Clear(); into.AddRange(_tris[sub]); }
        public uint GetIndexCount(int sub) => (uint)(_uploaded && !_dirty ? _count[sub] : _tris[sub].Length);
        public void MarkDynamic() { }

        /// <summary>La manda ya mismo a la tarjeta gráfica y, si no se va a leer más, suelta la copia: armar un partido con todas las copias a la vez agotaba la memoria del teléfono (D-229).</summary>
        public void UploadMeshData(bool noLongerReadable)
        {
            Upload();
            if (noLongerReadable) Forget();
        }

        public void Clear() { _v = Array.Empty<Vector3>(); _n = null; _c = null; _uv = _uv2 == null ? null : _uv; _tris.Clear(); _dirty = true; }

        public void RecalculateBounds()
        {
            if (_v.Length == 0) { bounds = default; return; }
            Vector3 a = _v[0], b = _v[0];
            foreach (Vector3 p in _v) { a = Vector3.Min(a, p); b = Vector3.Max(b, p); }
            bounds = new Bounds((a + b) * 0.5f, b - a);
        }

        public void RecalculateNormals()
        {
            _n = new Vector3[_v.Length];
            foreach (int[] t in _tris)
            {
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    Vector3 f = Vector3.Cross(_v[t[i + 1]] - _v[t[i]], _v[t[i + 2]] - _v[t[i]]);
                    _n[t[i]] += f; _n[t[i + 1]] += f; _n[t[i + 2]] += f;
                }
            }

            for (int i = 0; i < _n.Length; i++) _n[i] = _n[i].normalized;
            _dirty = true;
        }

        internal int First(int sub) => _first[sub];
        internal int Count(int sub) => _count[sub];

        /// <summary>Bytes por vértice: posición, normal, color, uv y, en las mallas con huesos, decales, tinta y pesos.</summary>
        internal const int StaticStride = 28, SkinnedStride = 56;

        /// <summary>Manda la malla a la tarjeta gráfica si cambió. Las que tienen huesos (jugadores) sueltan la copia en memoria.</summary>
        internal unsafe void Upload()
        {
            if (!_dirty) return;
            _dirty = false;
            int total = 0, n = _v.Length, stride = Skinned ? SkinnedStride : StaticStride;
            if (_first.Length != _tris.Count) { _first = new int[_tris.Count]; _count = new int[_tris.Count]; }
            for (int s = 0; s < _tris.Count; s++) { _first[s] = total; _count[s] = _tris[s].Length; total += _tris[s].Length; }
            byte[] data = Scratch(ref s_vertexScratch, n * stride);
            bool wide = n > ushort.MaxValue;
            byte[] index = Scratch(ref s_indexScratch, total * (wide ? 4 : 2));
            fixed (byte* d = data)
            fixed (byte* x = index)
            {
                for (int i = 0; i < n; i++)
                {
                    byte* p = d + i * stride;
                    *(Vector3*)p = _v[i];
                    if (_n != null && i < _n.Length) { p[12] = Snorm(_n[i].x); p[13] = Snorm(_n[i].y); p[14] = Snorm(_n[i].z); } else p[13] = 127;
                    *(uint*)(p + 16) = _c != null && i < _c.Length ? _c[i].Packed : 0xffffffffu;
                    if (_uv != null && i < _uv.Length) *(Vector2*)(p + 20) = _uv[i];
                    if (!Skinned) continue;
                    if (_uv2 != null) *(Vector3*)(p + 28) = _uv2[i];
                    if (_uv3 != null) { p[40] = (byte)(sbyte)MathF.Round(_uv3[i].x); p[41] = (byte)(sbyte)MathF.Round(_uv3[i].y); p[42] = (byte)(sbyte)MathF.Round(_uv3[i].z); }
                    if (_uv4 != null) *(uint*)(p + 44) = ((Color32)new Color(_uv4[i].x, _uv4[i].y, _uv4[i].z)).Packed;
                    if (_t != null) { p[15] = Snorm(_t[i].x); p[43] = Snorm(_t[i].z); p[47] = (byte)MathF.Round((_t[i].y * 0.5f + 0.5f) * 255f); } // en los bytes que sobran de la normal, el decal y la tinta
                    *(ushort*)(p + 52) = _uv5 == null ? (ushort)0 : (ushort)MathF.Round(_uv5[i].x * 65535f);
                    *(ushort*)(p + 54) = _uv5 == null ? (ushort)0 : (ushort)MathF.Round(_uv5[i].y * 65535f);
                    p[48] = (byte)_w[i].boneIndex0; p[49] = (byte)_w[i].boneIndex1; p[50] = (byte)(Mathf.Clamp01(_w[i].weight0) * 255f + 0.5f);
                }

                int k = 0;
                foreach (int[] t in _tris)
                {
                    foreach (int i in t) { if (wide) ((int*)x)[k++] = i; else ((ushort*)x)[k++] = (ushort)i; }
                }

                Js.MeshUpload(Id, Skinned ? 1 : 0, (int)d, n * stride, (int)x, total * (wide ? 4 : 2), wide ? 1 : 0);
            }

            _uploaded = true;
            if (!Skinned) return;
            SwayPlace = _uv != null && _uv.Length > 0 ? (int)_uv[0].y : 0;
            Forget();
        }

        private void Forget()
        {
            _v = Array.Empty<Vector3>(); _n = null; _c = null; _uv = null; _uv2 = _uv3 = _uv4 = null; _uv5 = null; _w = null; _t = null;
            for (int s = 0; s < _tris.Count; s++) _tris[s] = Array.Empty<int>();
        }

        private static byte[] s_vertexScratch = new byte[1 << 16], s_indexScratch = new byte[1 << 15];

        private static byte[] Scratch(ref byte[] buffer, int size)
        {
            if (buffer.Length < size) buffer = new byte[Math.Max(size, buffer.Length * 2)]; else Array.Clear(buffer, 0, size);
            return buffer;
        }

        private static byte Snorm(float v) => (byte)(sbyte)MathF.Round(Mathf.Clamp(v, -1f, 1f) * 127f);

        internal override void Release()
        {
            if (Destroyed) return;
            Destroyed = true;
            if (_uploaded) Js.MeshFree(Id);
            _v = Array.Empty<Vector3>(); _n = null; _c = null; _uv = null; _uv2 = _uv3 = _uv4 = null; _uv5 = null; _w = null; _tris.Clear();
        }
    }

    /// <summary>Programa de dibujo: cada nombre tiene su equivalente en <c>Web/gl.js</c>.</summary>
    public sealed class Shader : Object
    {
        internal enum Kind { Unlit, Crowd, Sprite, Kit, Player, Fans, Cloth }
        internal Kind Program;
        private static readonly Dictionary<string, int> s_ids = new Dictionary<string, int>();
        internal static readonly Dictionary<int, float> Floats = new Dictionary<int, float>();
        internal static readonly Dictionary<int, Vector4> Vectors = new Dictionary<int, Vector4>();
        internal static readonly Dictionary<int, Texture> Textures = new Dictionary<int, Texture>();
        public bool isSupported => true;
        public static int PropertyToID(string n) { if (!s_ids.TryGetValue(n, out int id)) s_ids[n] = id = s_ids.Count + 1; return id; }
        public static void SetGlobalFloat(int id, float v) => Floats[id] = v;
        public static void SetGlobalVector(int id, Vector4 v) => Vectors[id] = v;
        public static void SetGlobalTexture(int id, Texture t) => Textures[id] = t;
        internal static readonly Dictionary<int, Vector4[]> Arrays = new Dictionary<int, Vector4[]>();
        public static void SetGlobalVectorArray(int id, Vector4[] v) => Arrays[id] = v;
        internal static Shader Make(string n, Kind k) => new Shader { name = n, Program = k };
        public static Shader Find(string n) => Make(n, n == "Sprites/Default" ? Kind.Sprite : Kind.Unlit);
    }

    /// <summary>Material: programa, color, textura y números.</summary>
    public sealed class Material : Object
    {
        private static readonly int ColorId = Shader.PropertyToID("_BaseColor"), MapId = Shader.PropertyToID("_BaseMap"), MainId = Shader.PropertyToID("_MainTex"),
            GainId = Shader.PropertyToID("_LightGain"), AmbientId = Shader.PropertyToID("_Ambient"), MaskId = Shader.PropertyToID("_MaskAtlas"), GridId = Shader.PropertyToID("_CrowdGrid"),
            CellId = Shader.PropertyToID("_CrowdCell");
        internal float Gain = 0.95f, Ambient = 0.3f;
        internal Vector4 Grid, Cell; // hoja de figuras del público (columnas, medida de cada celda…)
        public Shader shader { get; set; }
        public Color color { get; set; } = Color.white;
        public Texture mainTexture { get; set; }
        public Vector2 mainTextureScale { get; set; } = Vector2.one;
        public Vector2 mainTextureOffset { get; set; }
        public int renderQueue { get; set; } = 2000;
        public Material(Shader s) { shader = s; }
        public Material(Material m) { shader = m.shader; color = m.color; mainTexture = m.mainTexture; renderQueue = m.renderQueue; Gain = m.Gain; Ambient = m.Ambient; }
        public bool HasProperty(string n) => n == "_BaseMap" || n == "_BaseColor";
        public void SetFloat(string n, float v) => SetFloat(Shader.PropertyToID(n), v);
        public void SetFloat(int id, float v) { if (id == GainId) Gain = v; else if (id == AmbientId) Ambient = v; }
        public void SetColor(string n, Color c) => SetColor(Shader.PropertyToID(n), c);
        public void SetColor(int id, Color c) { if (id == ColorId) color = c; }
        public void SetTexture(string n, Texture t) => SetTexture(Shader.PropertyToID(n), t);
        public void SetTexture(int id, Texture t) { if (id == MapId || id == MainId || id == MaskId) mainTexture = t; }
        public void SetTextureScale(string n, Vector2 s) => mainTextureScale = s;
        public void SetTextureOffset(string n, Vector2 s) => mainTextureOffset = s;
        public void SetVector(int id, Vector4 v) { if (id == GridId) Grid = v; else if (id == CellId) Cell = v; }
        public void EnableKeyword(string n) { }
        public void SetShaderPassEnabled(string pass, bool on) { }
    }

    /// <summary>Colores propios de un objeto sin duplicar el material.</summary>
    public sealed class MaterialPropertyBlock
    {
        internal readonly Dictionary<int, Vector4> Values = new Dictionary<int, Vector4>();
        public void SetColor(int id, Color c) => Values[id] = c;
        public void SetFloat(int id, float v) => Values[id] = new Vector4(v, 0f);
        public void SetVector(int id, Vector4 v) => Values[id] = v;
        public void Clear() => Values.Clear();
    }

    /// <summary>Base de las texturas.</summary>
    public class Texture : Object
    {
        private static int s_ids;
        internal readonly int Id = ++s_ids;
        private FilterMode _filter = FilterMode.Bilinear;
        private TextureWrapMode _wrap = TextureWrapMode.Repeat;
        internal bool Dirty;
        internal virtual Color32[] Read() => null;
        public int width { get; internal set; }
        public int height { get; internal set; }
        public int anisoLevel { get; set; } = 1;
        public FilterMode filterMode { get => _filter; set { if (_filter != value) { _filter = value; Dirty = true; } } }
        public TextureWrapMode wrapMode { get => _wrap; set { if (_wrap != value) { _wrap = value; Dirty = true; } } }
        public static void SetGlobalAnisotropicFilteringLimits(int min, int max) { }
        internal virtual void Upload() { }
        internal bool AlphaOnly;

        internal override void Release()
        {
            if (Destroyed) return;
            Destroyed = true;
            Js.TextureFree(Id);
        }
    }

    /// <summary>Textura de píxeles, o imagen del paquete que decodifica el navegador.</summary>
    public sealed class Texture2D : Texture
    {
        private byte[] _pixels;
        private readonly TextureFormat _format;
        private readonly bool _mips;
        internal string File;
        private bool _loaded, _release, _gone;

        public Texture2D(int w, int h, TextureFormat format = TextureFormat.RGBA32, bool mips = true, bool linear = false)
        {
            width = w; height = h; _format = format; _mips = mips;
        }

        internal static Texture2D FromFile(string path, int w, int h) => new Texture2D(w, h, TextureFormat.RGBA32, true) { File = path, Dirty = true, name = path };

        private byte[] Data => _pixels ??= new byte[width * height * (Single ? 1 : 4)];
        private bool Single => _format == TextureFormat.R8 || _format == TextureFormat.Alpha8;
        public bool isReadable => true;
        internal override Color32[] Read() => File == null && !_gone ? GetPixels32() : null;

        public void SetPixels32(Color32[] c)
        {
            byte[] d = Data;
            if (Single) { for (int i = 0; i < c.Length; i++) d[i] = _format == TextureFormat.R8 ? c[i].r : c[i].a; return; }
            for (int i = 0, k = 0; i < c.Length; i++, k += 4) { d[k] = c[i].r; d[k + 1] = c[i].g; d[k + 2] = c[i].b; d[k + 3] = c[i].a; }
        }

        public void SetPixels(Color[] c) { var k = new Color32[c.Length]; for (int i = 0; i < k.Length; i++) k[i] = c[i]; SetPixels32(k); }

        public void SetPixel(int x, int y, Color c)
        {
            if (x < 0 || y < 0 || x >= width || y >= height) return;
            Color32 k = c;
            int i = y * width + x;
            if (Single) { Data[i] = _format == TextureFormat.R8 ? k.r : k.a; return; }
            Data[i * 4] = k.r; Data[i * 4 + 1] = k.g; Data[i * 4 + 2] = k.b; Data[i * 4 + 3] = k.a;
        }

        public Color32[] GetPixels32()
        {
            var c = new Color32[width * height];
            byte[] d = Data;
            for (int i = 0; i < c.Length; i++) c[i] = Single ? new Color32(d[i], d[i], d[i], 255) : new Color32(d[i * 4], d[i * 4 + 1], d[i * 4 + 2], d[i * 4 + 3]);
            return c;
        }

        public void ReadPixels(Rect from, int x, int y, bool mips = true) => SetPixels32(RenderTexture.active.Copied ?? new Color32[width * height]);
        public Color GetPixel(int x, int y) { int i = (Mathf.Clamp(y, 0, height - 1) * width + Mathf.Clamp(x, 0, width - 1)) * 4; return Single ? Color.white : (Color)new Color32(Data[i], Data[i + 1], Data[i + 2], Data[i + 3]); }
        public void LoadRawTextureData(byte[] b) => _pixels = b;
        public byte[] GetRawTextureData() => Data;
        public void Apply(bool mips = true, bool release = false) { Dirty = true; _release = release; }

        internal override unsafe void Upload()
        {
            if (!Dirty) return;
            Dirty = false;
            int filter = filterMode == FilterMode.Point ? 0 : _mips ? 2 : 1, wrap = wrapMode == TextureWrapMode.Clamp ? 1 : 0;
            if (File != null)
            {
                if (!_loaded) Js.TextureFile(Id, File, filter, wrap);
                _loaded = true;
                return;
            }

            if (_gone) return;
            fixed (byte* p = Data) Js.TextureUpload(Id, (int)p, width, height, Single ? 1 : 4, filter, wrap, anisoLevel);
            if (_release) { _pixels = null; _gone = true; } // el juego avisó que no la lee más
        }
    }

    /// <summary>Imagen que dibuja una cámara (vitrina de camisetas, presentación).</summary>
    public sealed class RenderTexture : Texture
    {
        public int antiAliasing { get; set; } = 1;
        public bool useMipMap { get; set; }
        public bool autoGenerateMips { get; set; } = true;
        internal Color32[] Copied;
        public static RenderTexture active { get; set; }
        public static RenderTexture GetTemporary(int w, int h, int depth, RenderTextureFormat format, RenderTextureReadWrite space) => new RenderTexture(w, h, depth);
        public static void ReleaseTemporary(RenderTexture t) => t.Copied = null;
        public RenderTexture(int w, int h, int depth) { width = w; height = h; }
        public bool Create() { Js.TargetCreate(Id, width, height, antiAliasing, useMipMap ? 1 : 0); return true; }
        public bool IsCreated() => !Destroyed;
        public new void Release() { }
        public void GenerateMips() { } // la página los arma sola al terminar de dibujar en ella

        /// <summary>Avisa que ya no se dibuja más en ella: la página suelta la profundidad y las muestras del suavizado, y se queda con la imagen.</summary>
        public void DiscardContents(bool color, bool depth) { if (depth && !color) Js.TargetSeal(Id); }
    }

    public enum RenderTextureFormat { ARGB32 }
    public enum RenderTextureReadWrite { Default, Linear, sRGB }

    /// <summary>Copia de una textura a otra. En la web solo sirve para leer texturas armadas por el juego: las del paquete las decodifica el navegador y quedan vacías (los escudos
    /// del usuario, lo único que se lee así, no van en la página).</summary>
    public static class Graphics
    {
        public static void Blit(Texture source, RenderTexture target)
        {
            Color32[] from = source.Read(), to = new Color32[target.width * target.height];
            for (int i = 0; from != null && i < to.Length; i++) to[i] = from[i / target.width * source.height / target.height * source.width + i % target.width * source.width / target.width];
            target.Copied = to;
        }
    }

    /// <summary>Recorte de una textura para la interfaz.</summary>
    public sealed class Sprite : Object
    {
        public Texture2D texture { get; private set; }
        public Rect rect { get; private set; }
        public Vector4 border { get; private set; }
        public float pixelsPerUnit { get; private set; }

        public static Sprite Create(Texture2D t, Rect r, Vector2 pivot, float ppu = 100f, uint extrude = 0, SpriteMeshType type = SpriteMeshType.FullRect, Vector4 border = default) =>
            new Sprite { texture = t, rect = r, border = border, pixelsPerUnit = ppu, name = t.name };
    }

    public enum SpriteMeshType { FullRect, Tight }

    /// <summary>Decodificación de imágenes: en la web la hace el navegador con los archivos del paquete.</summary>
    public static class ImageConversion { public static bool LoadImage(this Texture2D t, byte[] b, bool noLongerReadable = false) => false; }

    /// <summary>Malla que dibuja un objeto.</summary>
    public sealed class MeshFilter : Component { public Mesh sharedMesh { get; set; } public Mesh mesh { get => sharedMesh; set => sharedMesh = value; } }

    /// <summary>Objeto dibujable: queda anotado en la lista que recorre el dibujo de cada fotograma.</summary>
    public abstract class Renderer : Component
    {
        internal static readonly List<Renderer> All = new List<Renderer>();
        private static readonly Material[] None = Array.Empty<Material>();
        internal Material[] Materials = None;
        internal MaterialPropertyBlock Block;
        internal bool Seen;
        public bool enabled { get; set; } = true;
        public bool isVisible => Seen;
        public ShadowCastingMode shadowCastingMode { get; set; }
        public bool receiveShadows { get; set; }
        public Material sharedMaterial { get => Materials.Length > 0 ? Materials[0] : null; set => Materials = new[] { value }; }
        public Material material { get => sharedMaterial; set => sharedMaterial = value; }
        public Material[] sharedMaterials { get => Materials; set => Materials = value; }
        public void GetPropertyBlock(MaterialPropertyBlock b) { b.Clear(); if (Block != null) foreach (var k in Block.Values) b.Values[k.Key] = k.Value; }
        public void SetPropertyBlock(MaterialPropertyBlock b) { Block ??= new MaterialPropertyBlock(); Block.Clear(); foreach (var k in b.Values) Block.Values[k.Key] = k.Value; }
        internal override void Attached() => All.Add(this);
        internal override void Release() { Destroyed = true; All.Remove(this); }
    }

    /// <summary>Dibuja la malla del objeto.</summary>
    public sealed class MeshRenderer : Renderer { internal MeshFilter Filter; }

    /// <summary>Dibuja una malla deformada por huesos.</summary>
    public sealed class SkinnedMeshRenderer : Renderer
    {
        public Mesh sharedMesh { get; set; }
        public Transform[] bones { get; set; }
        public Transform rootBone { get; set; }
        public SkinQuality quality { get; set; }
        public bool updateWhenOffscreen { get; set; }
        public bool skinnedMotionVectors { get; set; }
        public Bounds localBounds { get; set; }
    }

    /// <summary>Estela que deja un objeto al moverse (el balón rápido).</summary>
    public sealed class TrailRenderer : Renderer
    {
        private const int Max = 48;
        private const float MinStep = 0.05f;
        internal readonly Vector3[] Points = new Vector3[Max];
        internal readonly float[] Born = new float[Max];
        internal int Length;
        public float time { get; set; }
        public float startWidth { get; set; }
        public float endWidth { get; set; }
        public bool emitting { get; set; }
        public void Clear() => Length = 0;

        /// <summary>Agrega el punto actual (el más nuevo va al final) y suelta los viejos.</summary>
        internal void Step(float now)
        {
            int drop = 0;
            while (drop < Length && now - Born[drop] > time) drop++;
            if (drop > 0) { Array.Copy(Points, drop, Points, 0, Length - drop); Array.Copy(Born, drop, Born, 0, Length - drop); Length -= drop; }
            if (!emitting) return;
            Vector3 p = transform.position;
            if (Length > 0 && (Points[Length - 1] - p).sqrMagnitude < MinStep * MinStep) return;
            if (Length == Max) { Array.Copy(Points, 1, Points, 0, Max - 1); Array.Copy(Born, 1, Born, 0, Max - 1); Length--; }
            Points[Length] = p; Born[Length++] = now;
        }
    }

    /// <summary>Luz de la escena (el juego no usa ninguna: sombrea en el material).</summary>
    public sealed class Light : Behaviour { public LightShadows shadows { get; set; } }

    /// <summary>Punto de vista.</summary>
    public sealed class Camera : Behaviour
    {
        internal static readonly List<Camera> All = new List<Camera>();
        public CameraClearFlags clearFlags { get; set; } = CameraClearFlags.SolidColor;
        public Color backgroundColor { get; set; } = Color.black;
        public int cullingMask { get; set; } = -1;
        public bool allowHDR { get; set; }
        public bool allowMSAA { get; set; } = true;
        public int targetDisplay { get; set; }
        public float fieldOfView { get; set; } = 60f;
        public bool orthographic { get; set; }
        public float orthographicSize { get; set; } = 5f;
        public float nearClipPlane { get; set; } = 0.3f;
        public float farClipPlane { get; set; } = 1000f;
        public float depth { get; set; }
        public Rect rect { get; set; } = new Rect(0f, 0f, 1f, 1f);
        public RenderTexture targetTexture { get; set; }
        public float aspect => targetTexture != null ? targetTexture.width / (float)targetTexture.height : Screen.width / (float)Mathf.Max(1, Screen.height);
        public static Camera[] allCameras => All.FindAll(c => c.isActiveAndEnabled).ToArray();
        public static Camera main => All.Find(c => c.isActiveAndEnabled && c.tag == "MainCamera");
        internal override void Attached() => All.Add(this);
        internal override void Release() { Destroyed = true; All.Remove(this); }

        /// <summary>Proyección por vista: de mundo a coordenadas de recorte (WebGL, z de −1 a 1).</summary>
        internal Matrix4x4 ViewProjection()
        {
            Matrix4x4 view = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one).inverse;
            float n = nearClipPlane, r = farClipPlane;
            if (orthographic) return new Matrix4x4 { m00 = 1f / (orthographicSize * aspect), m11 = 1f / orthographicSize, m22 = 2f / (r - n), m23 = -(r + n) / (r - n), m33 = 1f } * view;
            float f = 1f / MathF.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
            var p = new Matrix4x4 { m00 = f / aspect, m11 = f, m22 = (r + n) / (r - n), m23 = -2f * r * n / (r - n), m32 = 1f };
            return p * view;
        }

        public Vector3 WorldToScreenPoint(Vector3 w)
        {
            Matrix4x4 m = ViewProjection();
            float x = m.m00 * w.x + m.m01 * w.y + m.m02 * w.z + m.m03, y = m.m10 * w.x + m.m11 * w.y + m.m12 * w.z + m.m13, z = m.m30 * w.x + m.m31 * w.y + m.m32 * w.z + m.m33;
            float d = MathF.Abs(z) < 1e-6f ? 1e-6f : z;
            return new Vector3((x / d * 0.5f + 0.5f) * Screen.width, (y / d * 0.5f + 0.5f) * Screen.height, z);
        }
    }
}
