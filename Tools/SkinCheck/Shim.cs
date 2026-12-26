// Matemática real mínima de UnityEngine para correr SkinnedBodyGeometry fuera de Unity (no es Unity).
using System;
namespace UnityEngine
{
    public struct Vector2 { public float x, y; public Vector2(float x, float y) { this.x = x; this.y = y; } public static Vector2 zero => new Vector2(0, 0);
        public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y); public static Vector2 operator -(Vector2 a, Vector2 b) => new Vector2(a.x - b.x, a.y - b.y); public static Vector2 operator *(Vector2 a, float s) => new Vector2(a.x * s, a.y * s); }
    public struct Vector4 { public float x, y, z, w; public Vector4(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Vector4 zero => default; public static implicit operator Vector4(Vector3 v) => new Vector4(v.x, v.y, v.z, 0); }
    public struct Vector3 { public float x, y, z; public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 zero => new Vector3(0, 0, 0); public static Vector3 one => new Vector3(1, 1, 1);
        public static Vector3 up => new Vector3(0, 1, 0); public static Vector3 operator -(Vector3 a) => new Vector3(-a.x, -a.y, -a.z);
        public static Vector3 right => new Vector3(1, 0, 0); public static Vector3 forward => new Vector3(0, 0, 1);
        public Vector3 normalized { get { float m = (float)Math.Sqrt(x * x + y * y + z * z); return m > 1e-9f ? new Vector3(x / m, y / m, z / m) : new Vector3(0, 0, 0); } }
        public float sqrMagnitude => x * x + y * y + z * z; public float magnitude => (float)Math.Sqrt(sqrMagnitude);
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator *(Vector3 a, float s) => new Vector3(a.x * s, a.y * s, a.z * s);
        public static Vector3 operator *(float s, Vector3 a) => new Vector3(a.x * s, a.y * s, a.z * s);
        public static Vector3 operator /(Vector3 a, float s) => new Vector3(a.x / s, a.y / s, a.z / s);
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z; public static float Distance(Vector3 a, Vector3 b) => (a - b).magnitude;
        public static Vector3 Cross(Vector3 a, Vector3 b) => new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => a + (b - a) * Mathf.Clamp01(t);
        public static Vector3 Scale(Vector3 a, Vector3 b) => new Vector3(a.x * b.x, a.y * b.y, a.z * b.z); }
    public struct Quaternion { public float x, y, z, w; public Quaternion(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Quaternion identity => new Quaternion(0, 0, 0, 1);
        public static Quaternion LookRotation(Vector3 forward, Vector3 upwards) {
            Vector3 f = forward.normalized; Vector3 r = Vector3.Cross(upwards, f).normalized; Vector3 u = Vector3.Cross(f, r);
            float m00 = r.x, m01 = u.x, m02 = f.x, m10 = r.y, m11 = u.y, m12 = f.y, m20 = r.z, m21 = u.z, m22 = f.z;
            float tr = m00 + m11 + m22; float qx, qy, qz, qw;
            if (tr > 0f) { float t = (float)Math.Sqrt(tr + 1f) * 2f; qw = 0.25f * t; qx = (m21 - m12) / t; qy = (m02 - m20) / t; qz = (m10 - m01) / t; }
            else if (m00 > m11 && m00 > m22) { float t = (float)Math.Sqrt(1f + m00 - m11 - m22) * 2f; qw = (m21 - m12) / t; qx = 0.25f * t; qy = (m01 + m10) / t; qz = (m02 + m20) / t; }
            else if (m11 > m22) { float t = (float)Math.Sqrt(1f + m11 - m00 - m22) * 2f; qw = (m02 - m20) / t; qx = (m01 + m10) / t; qy = 0.25f * t; qz = (m12 + m21) / t; }
            else { float t = (float)Math.Sqrt(1f + m22 - m00 - m11) * 2f; qw = (m10 - m01) / t; qx = (m02 + m20) / t; qy = (m12 + m21) / t; qz = 0.25f * t; }
            return new Quaternion(qx, qy, qz, qw); }
        public static Quaternion operator *(Quaternion a, Quaternion b) => new Quaternion(a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y, a.w * b.y - a.x * b.z + a.y * b.w + a.z * b.x,
            a.w * b.z + a.x * b.y - a.y * b.x + a.z * b.w, a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z);
        public static Vector3 operator *(Quaternion q, Vector3 v) { float x2 = q.x * 2f, y2 = q.y * 2f, z2 = q.z * 2f;
            float xx = q.x * x2, yy = q.y * y2, zz = q.z * z2, xy = q.x * y2, xz = q.x * z2, yz = q.y * z2, wx = q.w * x2, wy = q.w * y2, wz = q.w * z2;
            return new Vector3((1f - (yy + zz)) * v.x + (xy - wz) * v.y + (xz + wy) * v.z, (xy + wz) * v.x + (1f - (xx + zz)) * v.y + (yz - wx) * v.z, (xz - wy) * v.x + (yz + wx) * v.y + (1f - (xx + yy)) * v.z); }
        public static Quaternion Euler(float ex, float ey, float ez) { float hx = ex * 0.5f * (float)Math.PI / 180f, hy = ey * 0.5f * (float)Math.PI / 180f, hz = ez * 0.5f * (float)Math.PI / 180f;
            float sx = (float)Math.Sin(hx), cx = (float)Math.Cos(hx), sy = (float)Math.Sin(hy), cy = (float)Math.Cos(hy), sz = (float)Math.Sin(hz), cz = (float)Math.Cos(hz);
            return new Quaternion(cy * sx * cz + sy * cx * sz, sy * cx * cz - cy * sx * sz, cy * cx * sz - sy * sx * cz, cy * cx * cz + sy * sx * sz); } }
    public struct Color { public float r, g, b, a; public Color(float r, float g, float b, float a = 1) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public float grayscale => 0.299f * r + 0.587f * g + 0.114f * b; public static Color white => new Color(1, 1, 1);
        public static Color Lerp(Color x, Color y, float t) => new Color(x.r + (y.r - x.r) * t, x.g + (y.g - x.g) * t, x.b + (y.b - x.b) * t, x.a + (y.a - x.a) * t); }
    public struct Color32 { public byte r, g, b, a; public Color32(byte r, byte g, byte b, byte a) { this.r = r; this.g = g; this.b = b; this.a = a; } }
#if !SHIM_HAS_TEXTURES
    public enum TextureFormat { R8, RGBA32 } public enum FilterMode { Bilinear } public enum TextureWrapMode { Clamp }
    public class Texture2D { public string name; public FilterMode filterMode; public TextureWrapMode wrapMode; public Texture2D(int w, int h, TextureFormat f, bool mips) { }
        public void LoadRawTextureData(byte[] data) { } public void Apply(bool a, bool b) { } public byte[] GetRawTextureData() => new byte[0]; }
    public static class Shader { public static int PropertyToID(string name) => 0; public static void SetGlobalTexture(int id, Texture2D t) { } }
#endif
    public static class Mathf { public static int Min(int a, int b) => a < b ? a : b; public static int RoundToInt(float v) => (int)Math.Round(v); public const float PI = (float)Math.PI; public const float Deg2Rad = PI / 180f;
        public static float Pow(float a, float b) => (float)Math.Pow(a, b); public static float Exp(float a) => (float)Math.Exp(a); public static float Sin(float a) => (float)Math.Sin(a); public static float Cos(float a) => (float)Math.Cos(a); public static float Sqrt(float a) => (float)Math.Sqrt(a);
        public static float Floor(float a) => (float)Math.Floor(a); public static int FloorToInt(float a) => (int)Math.Floor(a); public static float Atan2(float y, float x) => (float)Math.Atan2(y, x); public static float Acos(float a) => (float)Math.Acos(a); public static float Abs(float a) => Math.Abs(a); public static float Sign(float a) => a >= 0 ? 1 : -1;
        public static float Min(float a, float b) => Math.Min(a, b); public static float Max(float a, float b) => Math.Max(a, b); public static int Max(int a, int b) => Math.Max(a, b);
        public static int Clamp(int v, int a, int b) => v < a ? a : v > b ? b : v; public static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v; public static float Clamp01(float v) => Clamp(v, 0, 1);
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t); }
}
namespace Football.Game { public enum KitPattern { Solid, Stripes, Band, Sash, Chevron, Halves, Sleeves, BandCenter }
    public struct KitColors { public UnityEngine.Color Shirt, Secondary, Tertiary, Shorts, Socks; public KitPattern Pattern; } }
