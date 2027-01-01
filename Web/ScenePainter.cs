using System;
using System.Collections.Generic;
using UnityEngine;

namespace Football.Web
{
    /// <summary>Convierte lo que ven las cámaras en una lista de órdenes de dibujo para WebGL (números enteros; los decimales van con sus bits).</summary>
    internal sealed class ScenePainter
    {
        private const int CameraOp = 1, GlobalsOp = 2, MeshOp = 3, SkinOp = 4, TrailOp = 5, ShadowOp = 6, SwayParts = 5, BackgroundQueue = 2000;
        private const float SkinRadius = 2.4f;

        internal int[] Commands = new int[32768];
        internal int Count;
        private readonly List<SkinnedMeshRenderer> _skins = new List<SkinnedMeshRenderer>();
        private readonly List<MeshRenderer> _solids = new List<MeshRenderer>();
        private readonly List<MeshRenderer> _glows = new List<MeshRenderer>();
        private readonly List<TrailRenderer> _trails = new List<TrailRenderer>();
        private readonly float[] _planes = new float[24];
        private Vector4 _crowdPitch;
        private float _crowdShift;
        private static readonly int RimId = Shader.PropertyToID("_FootballRim"), DirtId = Shader.PropertyToID("_FootballDirt"), SweatId = Shader.PropertyToID("_FootballSweat"),
            ShadowId = Shader.PropertyToID("_FootballShadow"), LightId = Shader.PropertyToID("_FootballLightDir"), AmountId = Shader.PropertyToID("_FootballLightAmount"),
            CrowdId = Shader.PropertyToID("_FootballCrowd"), CrowdPitchId = Shader.PropertyToID("_FootballCrowdPitch"), CheerId = Shader.PropertyToID("_FootballCheer"), MoodId = Shader.PropertyToID("_FootballCrowdMood"), GapId = Shader.PropertyToID("_FootballCrowdGap"), SwayId = Shader.PropertyToID("_FootballSway"),
            AtlasId = Shader.PropertyToID("_FootballAtlas"), FaceId = Shader.PropertyToID("_FootballFace"), NamesId = Shader.PropertyToID("_FootballNames"), DetailId = Shader.PropertyToID("_FootballDetail"), CrestsId = Shader.PropertyToID("_FootballCrests"),
            PrimaryId = Shader.PropertyToID("_PrimaryColor"), SecondaryId = Shader.PropertyToID("_SecondaryColor"), TrimId = Shader.PropertyToID("_TrimColor"),
            CellId = Shader.PropertyToID("_MaskCell"), GridId = Shader.PropertyToID("_GridEnabled");

        private void I(int v) { if (Count == Commands.Length) Array.Resize(ref Commands, Count * 2); Commands[Count++] = v; }
        private void F(float v) => I(BitConverter.SingleToInt32Bits(v));
        private void V(Vector4 v) { F(v.x); F(v.y); F(v.z); F(v.w); }
        private static float Global(int id) => Shader.Floats.TryGetValue(id, out float v) ? v : 0f;
        private static Vector4 GlobalVector(int id) => Shader.Vectors.TryGetValue(id, out Vector4 v) ? v : default;

        private static int GlobalTexture(int id)
        {
            if (!Shader.Textures.TryGetValue(id, out Texture t) || t == null) return 0;
            t.Upload();
            return t.Id;
        }

        internal void Paint()
        {
            Count = 0;
            I(GlobalsOp);
            F(Global(RimId)); F(Global(DirtId)); F(Global(SweatId)); F(Global(ShadowId)); F(Global(AmountId)); F(Time.time);
            _crowdPitch = GlobalVector(CrowdPitchId);
            Vector4 cheer = GlobalVector(CheerId);
            _crowdShift = 0.36f * MathF.Max(MathF.Abs(cheer.x), MathF.Max(MathF.Abs(cheer.y), MathF.Abs(cheer.z)));
            V(GlobalVector(LightId)); V(GlobalVector(CrowdId)); V(_crowdPitch); V(cheer); V(GlobalVector(MoodId)); V(GlobalVector(GapId));
            I(GlobalTexture(AtlasId)); I(GlobalTexture(FaceId)); I(GlobalTexture(NamesId)); I(GlobalTexture(DetailId)); I(GlobalTexture(CrestsId));
            foreach (Renderer r in Renderer.All) { r.Seen = false; if (r is TrailRenderer trail) trail.Step(Time.time); }
            for (int pass = 0; pass < 2; pass++)
            {
                // Primero las cámaras que dibujan en una textura (vitrinas); después la pantalla.
                foreach (Camera c in Camera.All) if (c.isActiveAndEnabled && c.targetTexture != null == (pass == 0)) View(c);
            }
        }

        private void View(Camera c)
        {
            Matrix4x4 m = c.ViewProjection();
            I(CameraOp);
            I(c.targetTexture != null ? c.targetTexture.Id : 0);
            I(c.clearFlags == CameraClearFlags.Nothing ? 0 : 1);
            V(c.backgroundColor);
            F(m.m00); F(m.m10); F(m.m20); F(m.m30); F(m.m01); F(m.m11); F(m.m21); F(m.m31); F(m.m02); F(m.m12); F(m.m22); F(m.m32); F(m.m03); F(m.m13); F(m.m23); F(m.m33);
            Vector3 eye = c.transform.position;
            F(eye.x); F(eye.y); F(eye.z);
            if (c.cullingMask == 0) return;
            Plane(0, m.m30 + m.m00, m.m31 + m.m01, m.m32 + m.m02, m.m33 + m.m03); Plane(1, m.m30 - m.m00, m.m31 - m.m01, m.m32 - m.m02, m.m33 - m.m03);
            Plane(2, m.m30 + m.m10, m.m31 + m.m11, m.m32 + m.m12, m.m33 + m.m13); Plane(3, m.m30 - m.m10, m.m31 - m.m11, m.m32 - m.m12, m.m33 - m.m13);
            Plane(4, m.m30 + m.m20, m.m31 + m.m21, m.m32 + m.m22, m.m33 + m.m23); Plane(5, m.m30 - m.m20, m.m31 - m.m21, m.m32 - m.m22, m.m33 - m.m23);
            _skins.Clear(); _solids.Clear(); _glows.Clear(); _trails.Clear();
            for (int i = 0; i < Renderer.All.Count; i++)
            {
                Renderer r = Renderer.All[i];
                if (!r.enabled || r.Materials.Length == 0 || !r.gameObject.activeInHierarchy) continue;
                switch (r)
                {
                    case MeshRenderer solid:
                        if (IsBackground(solid.Materials[0])) Solid(solid, true);
                        else _solids.Add(solid);
                        break;
                    case SkinnedMeshRenderer skin:
                        Transform root = skin.rootBone != null ? skin.rootBone : skin.transform;
                        if (Visible(root.TransformPoint(skin.localBounds.center), Mathf.Max(SkinRadius, skin.localBounds.extents.magnitude)))
                        {
                            skin.Seen = true;
                            _skins.Add(skin);
                        }
                        break;
                    case TrailRenderer trail: _trails.Add(trail); break;
                }
            }

            foreach (MeshRenderer solid in _solids) Solid(solid, false);
            foreach (TrailRenderer trail in _trails) Trail(trail);
            foreach (SkinnedMeshRenderer s in _skins) Skin(s);
            if (_skins.Count > 0) I(ShadowOp); // con todas las figuras a la vista, la página dibuja las sombras y luego los cuerpos
            foreach (MeshRenderer g in _glows) Solid(g, true);
        }

        private void Plane(int i, float a, float b, float c, float d)
        {
            float k = 1f / MathF.Sqrt(a * a + b * b + c * c);
            _planes[i * 4] = a * k; _planes[i * 4 + 1] = b * k; _planes[i * 4 + 2] = c * k; _planes[i * 4 + 3] = d * k;
        }

        private bool Visible(Vector3 p, float radius)
        {
            for (int i = 0; i < 24; i += 4) if (_planes[i] * p.x + _planes[i + 1] * p.y + _planes[i + 2] * p.z + _planes[i + 3] < -radius) return false;
            return true;
        }

        private bool VisibleBox(Vector3 centre, Vector3 size, in Matrix4x4 w, float margin)
        {
            float x = MathF.Abs(w.m00) * size.x + MathF.Abs(w.m01) * size.y + MathF.Abs(w.m02) * size.z;
            float y = MathF.Abs(w.m10) * size.x + MathF.Abs(w.m11) * size.y + MathF.Abs(w.m12) * size.z;
            float z = MathF.Abs(w.m20) * size.x + MathF.Abs(w.m21) * size.y + MathF.Abs(w.m22) * size.z;
            // El shader desplaza las filas hacia la cancha al festejar; las últimas recorren más.
            if (margin > 0f && _crowdShift > 0f)
            {
                float depthX = MathF.Max(0f, MathF.Abs(centre.x) + x - _crowdPitch.x - _crowdPitch.z);
                float depthZ = MathF.Max(0f, MathF.Abs(centre.z) + z - _crowdPitch.y - _crowdPitch.z);
                margin += _crowdShift * (depthX + depthZ);
            }
            for (int i = 0; i < 24; i += 4)
            {
                float a = _planes[i], b = _planes[i + 1], c = _planes[i + 2];
                float reach = MathF.Abs(a) * x + MathF.Abs(b) * y + MathF.Abs(c) * z + margin;
                if (a * centre.x + b * centre.y + c * centre.z + _planes[i + 3] < -reach) return false;
            }

            return true;
        }

        private static bool IsBackground(Material m) => m != null && m.renderQueue < BackgroundQueue && m.shader.Program == Shader.Kind.Sprite;

        private void Solid(MeshRenderer r, bool blended)
        {
            MeshFilter filter = r.Filter ??= r.gameObject.GetComponent<MeshFilter>();
            Mesh mesh = filter?.sharedMesh;
            if (mesh == null) return;
            ref readonly Matrix4x4 w = ref r.transform.World;
            Bounds b = mesh.bounds;
            Vector3 extents = b.extents;
            if (extents.sqrMagnitude > 0f)
            {
                Shader.Kind kind = r.Materials[0]?.shader.Program ?? Shader.Kind.Unlit;
                // Las gradas son franjas largas y bajas. Su esfera alcanza a tapar media cancha
                // aunque la franja esté fuera de cámara. Las telas pueden desplegarse varios metros.
                float margin = kind == Shader.Kind.Fans ? 2.8f : kind == Shader.Kind.Crowd ? 1.25f : 0f;
                Vector3 centre = w.MultiplyPoint3x4(b.center);
                float sx = w.m00 * w.m00 + w.m10 * w.m10 + w.m20 * w.m20;
                float sy = w.m01 * w.m01 + w.m11 * w.m11 + w.m21 * w.m21;
                float sz = w.m02 * w.m02 + w.m12 * w.m12 + w.m22 * w.m22;
                float radius = MathF.Sqrt(extents.sqrMagnitude * MathF.Max(sx, MathF.Max(sy, sz)));
                if (!Visible(centre, radius)) return;
                if (kind != Shader.Kind.Cloth && !VisibleBox(centre, extents, w, margin)) return;
            }

            r.Seen = true;
            mesh.Upload();
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                Material m = r.Materials[Mathf.Min(s, r.Materials.Length - 1)];
                if (m == null || mesh.Count(s) == 0) continue;
                bool glow = m.shader.Program == Shader.Kind.Sprite;
                if (glow != blended) { if (glow && s == 0 && !IsBackground(m)) _glows.Add(r); continue; }
                Texture t = m.mainTexture;
                t?.Upload();
                I(MeshOp); I(mesh.Id); I(mesh.First(s)); I(mesh.Count(s)); I((int)m.shader.Program); I(t == null ? 0 : t.Id);
                V(m.color); F(m.Gain); F(m.Ambient);
                F(m.mainTextureScale.x); F(m.mainTextureScale.y); F(m.mainTextureOffset.x); F(m.mainTextureOffset.y);
                F(w.m00); F(w.m10); F(w.m20); F(w.m01); F(w.m11); F(w.m21); F(w.m02); F(w.m12); F(w.m22); F(w.m03); F(w.m13); F(w.m23);
                if (m.shader.Program == Shader.Kind.Kit)
                {
                    Dictionary<int, Vector4> k = r.Block?.Values;
                    Vector4 Of(int id) => k != null && k.TryGetValue(id, out Vector4 v) ? v : default;
                    V(Of(PrimaryId)); V(Of(SecondaryId)); V(Of(TrimId)); F(Of(CellId).x); F(Of(GridId).x);
                }
                else if (m.shader.Program == Shader.Kind.Fans)
                {
                    V(m.Grid); V(m.Cell);
                }
            }
        }

        private void Skin(SkinnedMeshRenderer r)
        {
            Mesh mesh = r.sharedMesh;
            if (mesh == null) return;
            mesh.Upload();
            I(SkinOp); I(mesh.Id); I(mesh.Count(0)); V(r.Materials[0].color);
            Transform[] bones = r.bones;
            Matrix4x4[] bind = mesh.bindposes;
            I(bones.Length * 12);
            for (int i = 0; i < bones.Length; i++)
            {
                ref readonly Matrix4x4 w = ref bones[i].World;
                ref readonly Matrix4x4 b = ref bind[i];
                // El reposo es solo un desplazamiento. Tres filas por hueso.
                F(w.m00); F(w.m01); F(w.m02); F(w.m00 * b.m03 + w.m01 * b.m13 + w.m02 * b.m23 + w.m03);
                F(w.m10); F(w.m11); F(w.m12); F(w.m10 * b.m03 + w.m11 * b.m13 + w.m12 * b.m23 + w.m13);
                F(w.m20); F(w.m21); F(w.m22); F(w.m20 * b.m03 + w.m21 * b.m13 + w.m22 * b.m23 + w.m23);
            }

            int first = (mesh.SwayPlace - 1) * SwayParts;
            Vector4[] sway = null;
            if (first >= 0) Shader.Arrays.TryGetValue(SwayId, out sway);
            for (int i = 0; i < SwayParts; i++) V(sway != null ? sway[first + i] : default);
        }

        private void Trail(TrailRenderer t)
        {
            if (t.Length < 2) return;
            I(TrailOp); I(t.Length); V(t.sharedMaterial.color);
            float now = Time.time;
            for (int i = 0; i < t.Length; i++)
            {
                F(t.Points[i].x); F(t.Points[i].y); F(t.Points[i].z);
                F(Mathf.Lerp(t.startWidth, t.endWidth, (now - t.Born[i]) / Mathf.Max(0.001f, t.time)));
            }
        }
    }
}
