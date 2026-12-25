// Matemática de UnityEngine para la versión web: mismas firmas y mismas convenciones (mano izquierda, ángulos en grados, orden ZXY).
using System;

namespace UnityEngine
{
    /// <summary>Vector de dos componentes.</summary>
    public struct Vector2 : IEquatable<Vector2>
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero => new Vector2(0f, 0f);
        public static Vector2 one => new Vector2(1f, 1f);
        public static Vector2 up => new Vector2(0f, 1f);
        public static Vector2 down => new Vector2(0f, -1f);
        public static Vector2 left => new Vector2(-1f, 0f);
        public static Vector2 right => new Vector2(1f, 0f);
        public float sqrMagnitude => x * x + y * y;
        public float magnitude => MathF.Sqrt(x * x + y * y);
        public Vector2 normalized { get { float m = magnitude; return m > 1e-5f ? new Vector2(x / m, y / m) : zero; } }
        public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y);
        public static Vector2 operator -(Vector2 a, Vector2 b) => new Vector2(a.x - b.x, a.y - b.y);
        public static Vector2 operator -(Vector2 a) => new Vector2(-a.x, -a.y);
        public static Vector2 operator *(Vector2 a, float f) => new Vector2(a.x * f, a.y * f);
        public static Vector2 operator *(float f, Vector2 a) => new Vector2(a.x * f, a.y * f);
        public static Vector2 operator *(Vector2 a, Vector2 b) => new Vector2(a.x * b.x, a.y * b.y);
        public static Vector2 operator /(Vector2 a, float f) => new Vector2(a.x / f, a.y / f);
        public static bool operator ==(Vector2 a, Vector2 b) => (a - b).sqrMagnitude < 9.99999944e-11f;
        public static bool operator !=(Vector2 a, Vector2 b) => !(a == b);
        public static implicit operator Vector3(Vector2 v) => new Vector3(v.x, v.y, 0f);
        public static implicit operator Vector2(Vector3 v) => new Vector2(v.x, v.y);
        public static Vector2 Lerp(Vector2 a, Vector2 b, float t) { t = Mathf.Clamp01(t); return new Vector2(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t); }
        public static float Distance(Vector2 a, Vector2 b) => (a - b).magnitude;
        public static float Dot(Vector2 a, Vector2 b) => a.x * b.x + a.y * b.y;
        public static Vector2 ClampMagnitude(Vector2 a, float max) => a.sqrMagnitude > max * max ? a.normalized * max : a;
        public static Vector2 MoveTowards(Vector2 a, Vector2 b, float d) { Vector2 v = b - a; float m = v.magnitude; return m <= d || m == 0f ? b : a + v / m * d; }
        public bool Equals(Vector2 o) => x == o.x && y == o.y;
        public override bool Equals(object o) => o is Vector2 v && Equals(v);
        public override int GetHashCode() => HashCode.Combine(x, y);
    }

    /// <summary>Vector de tres componentes.</summary>
    public struct Vector3 : IEquatable<Vector3>
    {
        public float x, y, z;
        public Vector3(float x, float y, float z = 0f) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 zero => default;
        public static Vector3 one => new Vector3(1f, 1f, 1f);
        public static Vector3 up => new Vector3(0f, 1f, 0f);
        public static Vector3 down => new Vector3(0f, -1f, 0f);
        public static Vector3 left => new Vector3(-1f, 0f, 0f);
        public static Vector3 right => new Vector3(1f, 0f, 0f);
        public static Vector3 forward => new Vector3(0f, 0f, 1f);
        public static Vector3 back => new Vector3(0f, 0f, -1f);
        public float sqrMagnitude => x * x + y * y + z * z;
        public float magnitude => MathF.Sqrt(x * x + y * y + z * z);
        public Vector3 normalized { get { float m = magnitude; return m > 1e-5f ? new Vector3(x / m, y / m, z / m) : default; } }
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator -(Vector3 a) => new Vector3(-a.x, -a.y, -a.z);
        public static Vector3 operator *(Vector3 a, float f) => new Vector3(a.x * f, a.y * f, a.z * f);
        public static Vector3 operator *(float f, Vector3 a) => new Vector3(a.x * f, a.y * f, a.z * f);
        public static Vector3 operator /(Vector3 a, float f) => new Vector3(a.x / f, a.y / f, a.z / f);
        public static bool operator ==(Vector3 a, Vector3 b) => (a - b).sqrMagnitude < 9.99999944e-11f;
        public static bool operator !=(Vector3 a, Vector3 b) => !(a == b);
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => LerpUnclamped(a, b, Mathf.Clamp01(t));
        public static Vector3 LerpUnclamped(Vector3 a, Vector3 b, float t) => new Vector3(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t);
        public static float Distance(Vector3 a, Vector3 b) => (a - b).magnitude;
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static Vector3 Cross(Vector3 a, Vector3 b) => new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        public static Vector3 Scale(Vector3 a, Vector3 b) => new Vector3(a.x * b.x, a.y * b.y, a.z * b.z);
        public static Vector3 Normalize(Vector3 a) => a.normalized;
        public static Vector3 Min(Vector3 a, Vector3 b) => new Vector3(MathF.Min(a.x, b.x), MathF.Min(a.y, b.y), MathF.Min(a.z, b.z));
        public static Vector3 Max(Vector3 a, Vector3 b) => new Vector3(MathF.Max(a.x, b.x), MathF.Max(a.y, b.y), MathF.Max(a.z, b.z));
        public static Vector3 MoveTowards(Vector3 a, Vector3 b, float d) { Vector3 v = b - a; float m = v.magnitude; return m <= d || m == 0f ? b : a + v / m * d; }
        public static Vector3 ClampMagnitude(Vector3 a, float max) => a.sqrMagnitude > max * max ? a.normalized * max : a;
        public static float Angle(Vector3 a, Vector3 b) { float m = MathF.Sqrt(a.sqrMagnitude * b.sqrMagnitude); return m < 1e-15f ? 0f : MathF.Acos(Mathf.Clamp(Dot(a, b) / m, -1f, 1f)) * Mathf.Rad2Deg; }
        public void Normalize() => this = normalized;
        public bool Equals(Vector3 o) => x == o.x && y == o.y && z == o.z;
        public override bool Equals(object o) => o is Vector3 v && Equals(v);
        public override int GetHashCode() => HashCode.Combine(x, y, z);
        public override string ToString() => "(" + x + ", " + y + ", " + z + ")";
    }

    /// <summary>Vector de cuatro componentes.</summary>
    public struct Vector4
    {
        public float x, y, z, w;
        public Vector4(float x, float y, float z = 0f, float w = 0f) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Vector4 zero => default;
        public static implicit operator Vector4(Vector3 v) => new Vector4(v.x, v.y, v.z, 0f);
        public static implicit operator Vector4(Vector2 v) => new Vector4(v.x, v.y, 0f, 0f);
        public static implicit operator Vector4(Color c) => new Vector4(c.r, c.g, c.b, c.a);
        public static bool operator ==(Vector4 a, Vector4 b) => a.x == b.x && a.y == b.y && a.z == b.z && a.w == b.w;
        public static bool operator !=(Vector4 a, Vector4 b) => !(a == b);
        public override bool Equals(object o) => o is Vector4 v && this == v;
        public override int GetHashCode() => HashCode.Combine(x, y, z, w);
    }

    /// <summary>Rotación.</summary>
    public struct Quaternion
    {
        public float x, y, z, w;
        public Quaternion(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Quaternion identity => new Quaternion(0f, 0f, 0f, 1f);
        public Quaternion normalized { get { float m = MathF.Sqrt(x * x + y * y + z * z + w * w); return m < 1e-9f ? identity : new Quaternion(x / m, y / m, z / m, w / m); } }

        public Vector3 eulerAngles
        {
            get
            {
                // Inversa del orden ZXY.
                float sinX = 2f * (w * x - y * z);
                float ex, ey, ez;
                if (MathF.Abs(sinX) > 0.9999f)
                {
                    ex = MathF.CopySign(90f, sinX);
                    ey = MathF.Atan2(2f * (w * y - x * z), 1f - 2f * (y * y + z * z)) * Mathf.Rad2Deg;
                    ez = 0f;
                }
                else
                {
                    ex = MathF.Asin(sinX) * Mathf.Rad2Deg;
                    ey = MathF.Atan2(2f * (x * z + w * y), 1f - 2f * (x * x + y * y)) * Mathf.Rad2Deg;
                    ez = MathF.Atan2(2f * (x * y + w * z), 1f - 2f * (x * x + z * z)) * Mathf.Rad2Deg;
                }

                return new Vector3(Mathf.Repeat(ex, 360f), Mathf.Repeat(ey, 360f), Mathf.Repeat(ez, 360f));
            }
        }

        public static Quaternion Euler(Vector3 e) => Euler(e.x, e.y, e.z);

        public static Quaternion Euler(float ex, float ey, float ez)
        {
            const float half = 0.5f * Mathf.Deg2Rad;
            float sx = MathF.Sin(ex * half), cx = MathF.Cos(ex * half);
            float sy = ey == 0f ? 0f : MathF.Sin(ey * half), cy = ey == 0f ? 1f : MathF.Cos(ey * half);
            float sz = ez == 0f ? 0f : MathF.Sin(ez * half), cz = ez == 0f ? 1f : MathF.Cos(ez * half);
            return new Quaternion(cy * sx * cz + sy * cx * sz, sy * cx * cz - cy * sx * sz, cy * cx * sz - sy * sx * cz, cy * cx * cz + sy * sx * sz);
        }

        public static Quaternion AngleAxis(float degrees, Vector3 axis)
        {
            axis = axis.normalized;
            float a = degrees * 0.5f * Mathf.Deg2Rad, s = MathF.Sin(a);
            return new Quaternion(axis.x * s, axis.y * s, axis.z * s, MathF.Cos(a));
        }

        public static Quaternion Inverse(Quaternion q) => new Quaternion(-q.x, -q.y, -q.z, q.w);
        public static float Dot(Quaternion a, Quaternion b) => a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w;

        public static float Angle(Quaternion a, Quaternion b)
        {
            float d = MathF.Min(MathF.Abs(Dot(a, b)), 1f);
            return d > 0.999999f ? 0f : MathF.Acos(d) * 2f * Mathf.Rad2Deg;
        }

        public static Quaternion Slerp(Quaternion a, Quaternion b, float t)
        {
            t = Mathf.Clamp01(t);
            float d = Dot(a, b), sign = 1f;
            if (d < 0f) { d = -d; sign = -1f; }
            float ka, kb;
            if (d > 0.9995f) { ka = 1f - t; kb = t * sign; }
            else
            {
                float angle = MathF.Acos(d), inv = 1f / MathF.Sin(angle);
                ka = MathF.Sin((1f - t) * angle) * inv;
                kb = MathF.Sin(t * angle) * inv * sign;
            }

            return new Quaternion(a.x * ka + b.x * kb, a.y * ka + b.y * kb, a.z * ka + b.z * kb, a.w * ka + b.w * kb).normalized;
        }

        public static Quaternion Lerp(Quaternion a, Quaternion b, float t) => Slerp(a, b, t);
        public static Quaternion LookRotation(Vector3 forward) => LookRotation(forward, Vector3.up);

        public static Quaternion LookRotation(Vector3 forward, Vector3 upwards)
        {
            Vector3 f = forward.normalized;
            if (f.sqrMagnitude < 0.5f) return identity;
            Vector3 r = Vector3.Cross(upwards, f).normalized;
            if (r.sqrMagnitude < 0.5f) r = Vector3.Cross(MathF.Abs(f.y) > 0.9f ? Vector3.forward : Vector3.up, f).normalized;
            Vector3 u = Vector3.Cross(f, r);
            float tr = r.x + u.y + f.z, t;
            if (tr > 0f) { t = MathF.Sqrt(tr + 1f) * 2f; return new Quaternion((u.z - f.y) / t, (f.x - r.z) / t, (r.y - u.x) / t, 0.25f * t); }
            if (r.x > u.y && r.x > f.z) { t = MathF.Sqrt(1f + r.x - u.y - f.z) * 2f; return new Quaternion(0.25f * t, (u.x + r.y) / t, (f.x + r.z) / t, (u.z - f.y) / t); }
            if (u.y > f.z) { t = MathF.Sqrt(1f + u.y - r.x - f.z) * 2f; return new Quaternion((u.x + r.y) / t, 0.25f * t, (f.y + u.z) / t, (f.x - r.z) / t); }
            t = MathF.Sqrt(1f + f.z - r.x - u.y) * 2f;
            return new Quaternion((f.x + r.z) / t, (f.y + u.z) / t, 0.25f * t, (r.y - u.x) / t);
        }

        public static Quaternion FromToRotation(Vector3 a, Vector3 b)
        {
            a = a.normalized; b = b.normalized;
            float d = Vector3.Dot(a, b);
            if (d < -0.9999f) return AngleAxis(180f, MathF.Abs(a.x) < 0.9f ? Vector3.Cross(a, Vector3.right) : Vector3.Cross(a, Vector3.up));
            Vector3 c = Vector3.Cross(a, b);
            return new Quaternion(c.x, c.y, c.z, 1f + d).normalized;
        }

        public static Quaternion operator *(Quaternion a, Quaternion b) => new Quaternion(
            a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y, a.w * b.y - a.x * b.z + a.y * b.w + a.z * b.x,
            a.w * b.z + a.x * b.y - a.y * b.x + a.z * b.w, a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z);

        public static Vector3 operator *(Quaternion q, Vector3 v)
        {
            float tx = 2f * (q.y * v.z - q.z * v.y), ty = 2f * (q.z * v.x - q.x * v.z), tz = 2f * (q.x * v.y - q.y * v.x);
            return new Vector3(v.x + q.w * tx + q.y * tz - q.z * ty, v.y + q.w * ty + q.z * tx - q.x * tz, v.z + q.w * tz + q.x * ty - q.y * tx);
        }
    }

    /// <summary>Matriz de 4 × 4 (columnas como en Unity).</summary>
    public struct Matrix4x4
    {
        public float m00, m10, m20, m30, m01, m11, m21, m31, m02, m12, m22, m32, m03, m13, m23, m33;
        public static Matrix4x4 identity => new Matrix4x4 { m00 = 1f, m11 = 1f, m22 = 1f, m33 = 1f };
        public static Matrix4x4 Translate(Vector3 v) { Matrix4x4 m = identity; m.m03 = v.x; m.m13 = v.y; m.m23 = v.z; return m; }

        public static Matrix4x4 TRS(Vector3 t, Quaternion q, Vector3 s)
        {
            float x2 = q.x + q.x, y2 = q.y + q.y, z2 = q.z + q.z;
            float xx = q.x * x2, yy = q.y * y2, zz = q.z * z2, xy = q.x * y2, xz = q.x * z2, yz = q.y * z2, wx = q.w * x2, wy = q.w * y2, wz = q.w * z2;
            return new Matrix4x4
            {
                m00 = (1f - yy - zz) * s.x, m10 = (xy + wz) * s.x, m20 = (xz - wy) * s.x, m01 = (xy - wz) * s.y, m11 = (1f - xx - zz) * s.y, m21 = (yz + wx) * s.y,
                m02 = (xz + wy) * s.z, m12 = (yz - wx) * s.z, m22 = (1f - xx - yy) * s.z, m03 = t.x, m13 = t.y, m23 = t.z, m33 = 1f
            };
        }

        /// <summary>Producto de dos matrices afines (última fila 0 0 0 1).</summary>
        public static void Affine(in Matrix4x4 a, in Matrix4x4 b, out Matrix4x4 r)
        {
            r.m00 = a.m00 * b.m00 + a.m01 * b.m10 + a.m02 * b.m20; r.m10 = a.m10 * b.m00 + a.m11 * b.m10 + a.m12 * b.m20; r.m20 = a.m20 * b.m00 + a.m21 * b.m10 + a.m22 * b.m20;
            r.m01 = a.m00 * b.m01 + a.m01 * b.m11 + a.m02 * b.m21; r.m11 = a.m10 * b.m01 + a.m11 * b.m11 + a.m12 * b.m21; r.m21 = a.m20 * b.m01 + a.m21 * b.m11 + a.m22 * b.m21;
            r.m02 = a.m00 * b.m02 + a.m01 * b.m12 + a.m02 * b.m22; r.m12 = a.m10 * b.m02 + a.m11 * b.m12 + a.m12 * b.m22; r.m22 = a.m20 * b.m02 + a.m21 * b.m12 + a.m22 * b.m22;
            r.m03 = a.m00 * b.m03 + a.m01 * b.m13 + a.m02 * b.m23 + a.m03; r.m13 = a.m10 * b.m03 + a.m11 * b.m13 + a.m12 * b.m23 + a.m13; r.m23 = a.m20 * b.m03 + a.m21 * b.m13 + a.m22 * b.m23 + a.m23;
            r.m30 = r.m31 = r.m32 = 0f; r.m33 = 1f;
        }

        public static Matrix4x4 operator *(Matrix4x4 a, Matrix4x4 b)
        {
            Matrix4x4 r = default;
            r.m00 = a.m00 * b.m00 + a.m01 * b.m10 + a.m02 * b.m20 + a.m03 * b.m30; r.m01 = a.m00 * b.m01 + a.m01 * b.m11 + a.m02 * b.m21 + a.m03 * b.m31;
            r.m02 = a.m00 * b.m02 + a.m01 * b.m12 + a.m02 * b.m22 + a.m03 * b.m32; r.m03 = a.m00 * b.m03 + a.m01 * b.m13 + a.m02 * b.m23 + a.m03 * b.m33;
            r.m10 = a.m10 * b.m00 + a.m11 * b.m10 + a.m12 * b.m20 + a.m13 * b.m30; r.m11 = a.m10 * b.m01 + a.m11 * b.m11 + a.m12 * b.m21 + a.m13 * b.m31;
            r.m12 = a.m10 * b.m02 + a.m11 * b.m12 + a.m12 * b.m22 + a.m13 * b.m32; r.m13 = a.m10 * b.m03 + a.m11 * b.m13 + a.m12 * b.m23 + a.m13 * b.m33;
            r.m20 = a.m20 * b.m00 + a.m21 * b.m10 + a.m22 * b.m20 + a.m23 * b.m30; r.m21 = a.m20 * b.m01 + a.m21 * b.m11 + a.m22 * b.m21 + a.m23 * b.m31;
            r.m22 = a.m20 * b.m02 + a.m21 * b.m12 + a.m22 * b.m22 + a.m23 * b.m32; r.m23 = a.m20 * b.m03 + a.m21 * b.m13 + a.m22 * b.m23 + a.m23 * b.m33;
            r.m30 = a.m30 * b.m00 + a.m31 * b.m10 + a.m32 * b.m20 + a.m33 * b.m30; r.m31 = a.m30 * b.m01 + a.m31 * b.m11 + a.m32 * b.m21 + a.m33 * b.m31;
            r.m32 = a.m30 * b.m02 + a.m31 * b.m12 + a.m32 * b.m22 + a.m33 * b.m32; r.m33 = a.m30 * b.m03 + a.m31 * b.m13 + a.m32 * b.m23 + a.m33 * b.m33;
            return r;
        }

        public Vector3 MultiplyPoint3x4(Vector3 p) => new Vector3(m00 * p.x + m01 * p.y + m02 * p.z + m03, m10 * p.x + m11 * p.y + m12 * p.z + m13, m20 * p.x + m21 * p.y + m22 * p.z + m23);
        public Vector3 MultiplyVector(Vector3 p) => new Vector3(m00 * p.x + m01 * p.y + m02 * p.z, m10 * p.x + m11 * p.y + m12 * p.z, m20 * p.x + m21 * p.y + m22 * p.z);

        /// <summary>Inversa de una matriz afín.</summary>
        public Matrix4x4 inverse
        {
            get
            {
                float c00 = m11 * m22 - m12 * m21, c01 = m12 * m20 - m10 * m22, c02 = m10 * m21 - m11 * m20;
                float det = m00 * c00 + m01 * c01 + m02 * c02;
                if (MathF.Abs(det) < 1e-20f) return identity;
                float d = 1f / det;
                var r = new Matrix4x4
                {
                    m00 = c00 * d, m01 = (m02 * m21 - m01 * m22) * d, m02 = (m01 * m12 - m02 * m11) * d,
                    m10 = c01 * d, m11 = (m00 * m22 - m02 * m20) * d, m12 = (m02 * m10 - m00 * m12) * d,
                    m20 = c02 * d, m21 = (m01 * m20 - m00 * m21) * d, m22 = (m00 * m11 - m01 * m10) * d, m33 = 1f
                };
                r.m03 = -(r.m00 * m03 + r.m01 * m13 + r.m02 * m23);
                r.m13 = -(r.m10 * m03 + r.m11 * m13 + r.m12 * m23);
                r.m23 = -(r.m20 * m03 + r.m21 * m13 + r.m22 * m23);
                return r;
            }
        }
    }

    /// <summary>Caja alineada con los ejes.</summary>
    public struct Bounds
    {
        public Vector3 center, extents;
        public Bounds(Vector3 center, Vector3 size) { this.center = center; extents = size * 0.5f; }
        public Vector3 size { get => extents * 2f; set => extents = value * 0.5f; }
        public Vector3 min => center - extents;
        public Vector3 max => center + extents;
        public void Expand(float amount) => extents += Vector3.one * (amount * 0.5f);
        public void Encapsulate(Vector3 p) { Vector3 a = Vector3.Min(min, p), b = Vector3.Max(max, p); center = (a + b) * 0.5f; extents = (b - a) * 0.5f; }
    }

    /// <summary>Rectángulo.</summary>
    public struct RectInt
    {
        public int x, y, width, height;
        public RectInt(int x, int y, int width, int height) { this.x = x; this.y = y; this.width = width; this.height = height; }
        public int xMin => x;
        public int yMin => y;
        public int xMax => x + width;
        public int yMax => y + height;
    }

    public struct Rect
    {
        public float x, y, width, height;
        public Rect(float x, float y, float width, float height) { this.x = x; this.y = y; this.width = width; this.height = height; }
        public Rect(Vector2 position, Vector2 size) : this(position.x, position.y, size.x, size.y) { }
        public float xMin { get => x; set { width += x - value; x = value; } }
        public float yMin { get => y; set { height += y - value; y = value; } }
        public float xMax { get => x + width; set => width = value - x; }
        public float yMax { get => y + height; set => height = value - y; }
        public Vector2 center => new Vector2(x + width * 0.5f, y + height * 0.5f);
        public Vector2 size => new Vector2(width, height);
        public Vector2 position => new Vector2(x, y);
        public bool Contains(Vector2 p) => p.x >= x && p.x < xMax && p.y >= y && p.y < yMax;
        public static bool operator ==(Rect a, Rect b) => a.x == b.x && a.y == b.y && a.width == b.width && a.height == b.height;
        public static bool operator !=(Rect a, Rect b) => !(a == b);
        public override bool Equals(object o) => o is Rect r && this == r;
        public override int GetHashCode() => HashCode.Combine(x, y, width, height);
    }

    /// <summary>Color con componentes de 0 a 1.</summary>
    public struct Color : IEquatable<Color>
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a = 1f) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color white => new Color(1f, 1f, 1f);
        public static Color black => new Color(0f, 0f, 0f);
        public static Color clear => new Color(0f, 0f, 0f, 0f);
        public static Color red => new Color(1f, 0f, 0f);
        public static Color green => new Color(0f, 1f, 0f);
        public static Color blue => new Color(0f, 0f, 1f);
        public static Color yellow => new Color(1f, 0.92f, 0.016f);
        public static Color cyan => new Color(0f, 1f, 1f);
        public static Color magenta => new Color(1f, 0f, 1f);
        public static Color gray => new Color(0.5f, 0.5f, 0.5f);
        public static Color grey => gray;
        public float grayscale => 0.299f * r + 0.587f * g + 0.114f * b;
        public float maxColorComponent => MathF.Max(r, MathF.Max(g, b));
        public static bool operator ==(Color x, Color y) => MathF.Abs(x.r - y.r) + MathF.Abs(x.g - y.g) + MathF.Abs(x.b - y.b) + MathF.Abs(x.a - y.a) < 1e-5f;
        public static bool operator !=(Color x, Color y) => !(x == y);
        public static Color operator *(Color c, float f) => new Color(c.r * f, c.g * f, c.b * f, c.a * f);
        public static Color operator *(float f, Color c) => c * f;
        public static Color operator *(Color c, Color d) => new Color(c.r * d.r, c.g * d.g, c.b * d.b, c.a * d.a);
        public static Color operator +(Color c, Color d) => new Color(c.r + d.r, c.g + d.g, c.b + d.b, c.a + d.a);
        public static Color operator -(Color c, Color d) => new Color(c.r - d.r, c.g - d.g, c.b - d.b, c.a - d.a);
        public static Color Lerp(Color x, Color y, float t) { t = Mathf.Clamp01(t); return new Color(x.r + (y.r - x.r) * t, x.g + (y.g - x.g) * t, x.b + (y.b - x.b) * t, x.a + (y.a - x.a) * t); }

        public static void RGBToHSV(Color c, out float h, out float s, out float v)
        {
            float max = c.maxColorComponent, min = MathF.Min(c.r, MathF.Min(c.g, c.b)), d = max - min;
            v = max; s = max > 0f ? d / max : 0f;
            h = d <= 0f ? 0f : max == c.r ? Mathf.Repeat((c.g - c.b) / d, 6f) / 6f : max == c.g ? ((c.b - c.r) / d + 2f) / 6f : ((c.r - c.g) / d + 4f) / 6f;
        }

        public static Color HSVToRGB(float h, float s, float v)
        {
            float F(float n) { float k = (n + h * 6f) % 6f; return v - v * s * MathF.Max(0f, MathF.Min(k, MathF.Min(4f - k, 1f))); }
            return new Color(F(5f), F(3f), F(1f));
        }

        public static implicit operator Color32(Color c) => new Color32(Byte(c.r), Byte(c.g), Byte(c.b), Byte(c.a));
        public static implicit operator Color(Color32 c) => new Color(c.r / 255f, c.g / 255f, c.b / 255f, c.a / 255f);
        public static implicit operator Color(Vector4 v) => new Color(v.x, v.y, v.z, v.w);
        private static byte Byte(float v) => (byte)(Mathf.Clamp01(v) * 255f + 0.5f);
        public bool Equals(Color o) => r == o.r && g == o.g && b == o.b && a == o.a;
        public override bool Equals(object o) => o is Color c && Equals(c);
        public override int GetHashCode() => HashCode.Combine(r, g, b, a);
    }

    /// <summary>Color de 8 bits por componente.</summary>
    public struct Color32
    {
        public byte r, g, b, a;
        public Color32(byte r, byte g, byte b, byte a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color32 Lerp(Color32 x, Color32 y, float t) => Color.Lerp(x, y, t);
        public uint Packed => (uint)(r | g << 8 | b << 16 | a << 24);
    }

    /// <summary>Colores escritos en hexadecimal.</summary>
    public static class ColorUtility
    {
        public static bool TryParseHtmlString(string s, out Color c)
        {
            c = Color.white;
            if (string.IsNullOrEmpty(s) || s[0] != '#') return false;
            int n = s.Length - 1;
            if (n != 3 && n != 6 && n != 8) return false;
            var v = new int[n];
            for (int i = 0; i < n; i++)
            {
                char k = char.ToLowerInvariant(s[i + 1]);
                v[i] = k >= '0' && k <= '9' ? k - '0' : k >= 'a' && k <= 'f' ? k - 'a' + 10 : -1;
                if (v[i] < 0) return false;
            }

            c = n == 3 ? new Color32((byte)(v[0] * 17), (byte)(v[1] * 17), (byte)(v[2] * 17), 255)
                : new Color32((byte)(v[0] * 16 + v[1]), (byte)(v[2] * 16 + v[3]), (byte)(v[4] * 16 + v[5]), n == 8 ? (byte)(v[6] * 16 + v[7]) : (byte)255);
            return true;
        }

        public static string ToHtmlStringRGB(Color c) { Color32 k = c; return k.r.ToString("X2") + k.g.ToString("X2") + k.b.ToString("X2"); }
        public static string ToHtmlStringRGBA(Color c) { Color32 k = c; return ToHtmlStringRGB(c) + k.a.ToString("X2"); }
    }

    /// <summary>Funciones matemáticas en precisión simple.</summary>
    public static class Mathf
    {
        public const float PI = MathF.PI, Rad2Deg = 57.29578f, Deg2Rad = 0.0174532924f, Epsilon = 1.401298e-45f, Infinity = float.PositiveInfinity;
        public static float Max(float a, float b) => a > b ? a : b;
        public static int Max(int a, int b) => a > b ? a : b;
        public static float Min(float a, float b) => a < b ? a : b;
        public static int Min(int a, int b) => a < b ? a : b;
        public static float Max(params float[] v) { float m = v[0]; foreach (float k in v) if (k > m) m = k; return m; }
        public static float Min(params float[] v) { float m = v[0]; foreach (float k in v) if (k < m) m = k; return m; }
        public static int Max(params int[] v) { int m = v[0]; foreach (int k in v) if (k > m) m = k; return m; }
        public static int Min(params int[] v) { int m = v[0]; foreach (int k in v) if (k < m) m = k; return m; }
        public static float Abs(float a) => MathF.Abs(a);
        public static int Abs(int a) => Math.Abs(a);
        public static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;
        public static int Clamp(int v, int a, int b) => v < a ? a : v > b ? b : v;
        public static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static float LerpUnclamped(float a, float b, float t) => a + (b - a) * t;
        public static float InverseLerp(float a, float b, float v) => a == b ? 0f : Clamp01((v - a) / (b - a));
        public static int RoundToInt(float v) => (int)MathF.Round(v);
        public static float Round(float v) => MathF.Round(v);
        public static int FloorToInt(float v) => (int)MathF.Floor(v);
        public static float Floor(float v) => MathF.Floor(v);
        public static int CeilToInt(float v) => (int)MathF.Ceiling(v);
        public static float Ceil(float v) => MathF.Ceiling(v);
        public static float Sin(float v) => MathF.Sin(v);
        public static float Cos(float v) => MathF.Cos(v);
        public static float Tan(float v) => MathF.Tan(v);
        public static float Asin(float v) => MathF.Asin(v);
        public static float Acos(float v) => MathF.Acos(v);
        public static float Atan(float v) => MathF.Atan(v);
        public static float Atan2(float y, float x) => MathF.Atan2(y, x);
        public static float Sqrt(float v) => MathF.Sqrt(v);
        public static float Pow(float a, float b) => MathF.Pow(a, b);
        public static float Exp(float v) => MathF.Exp(v);
        public static float Log(float v) => MathF.Log(v);
        public static float Log(float v, float b) => MathF.Log(v, b);
        public static float Sign(float v) => v >= 0f ? 1f : -1f;
        public static float Repeat(float t, float length) => Clamp(t - MathF.Floor(t / length) * length, 0f, length);
        public static float PingPong(float t, float length) { t = Repeat(t, length * 2f); return length - MathF.Abs(t - length); }
        public static float SmoothStep(float a, float b, float t) { t = Clamp01(t); t = t * t * (3f - 2f * t); return a + (b - a) * t; }
        public static float MoveTowards(float a, float b, float d) => MathF.Abs(b - a) <= d ? b : a + Sign(b - a) * d;
        public static float DeltaAngle(float a, float b) { float d = Repeat(b - a, 360f); return d > 180f ? d - 360f : d; }
        public static float LerpAngle(float a, float b, float t) => a + DeltaAngle(a, b) * Clamp01(t);
        public static float MoveTowardsAngle(float a, float b, float d) { float k = DeltaAngle(a, b); return -d < k && k < d ? b : MoveTowards(a, a + k, d); }
        public static bool Approximately(float a, float b) => MathF.Abs(b - a) < Max(1e-6f * Max(MathF.Abs(a), MathF.Abs(b)), Epsilon * 8f);
        public static int ClosestPowerOfTwo(int v) { int p = NextPowerOfTwo(v); return p - v > v - p / 2 ? p / 2 : p; }
        public static int NextPowerOfTwo(int v) { int p = 1; while (p < v) p <<= 1; return p; }
        public static float SmoothDamp(float current, float target, ref float velocity, float smooth, float maxSpeed, float dt)
        {
            smooth = Max(0.0001f, smooth);
            float omega = 2f / smooth, x = omega * dt, exp = 1f / (1f + x + 0.48f * x * x + 0.235f * x * x * x);
            float change = Clamp(current - target, -maxSpeed * smooth, maxSpeed * smooth), goal = current - change;
            float temp = (velocity + omega * change) * dt;
            velocity = (velocity - omega * temp) * exp;
            float result = goal + (change + temp) * exp;
            if (target - current > 0f == result > target) { result = target; velocity = (result - target) / dt; }
            return result;
        }
    }
}
