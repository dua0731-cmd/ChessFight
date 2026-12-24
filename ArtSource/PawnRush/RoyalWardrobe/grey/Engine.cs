// A tiny stand-in for UnityEngine: enough for the grey-box builders to run without Unity and be written to files.
using System;
using System.Collections.Generic;

namespace UnityEngine.Rendering
{
    public enum ShadowCastingMode { Off, On, TwoSided, ShadowsOnly }
    public enum IndexFormat { UInt16, UInt32 }
}

namespace UnityEngine
{
    using UnityEngine.Rendering;

    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)] public class SerializeField : Attribute { }
    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)] public class DisallowMultipleComponent : Attribute { }
    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)] public class HeaderAttribute : Attribute { public HeaderAttribute(string s) { } }
    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)] public class RangeAttribute : Attribute { public RangeAttribute(float a, float b) { } }
    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)] public class RequireComponent : Attribute { public Type type; public RequireComponent(Type t) { type = t; } }

    public static class Debug
    {
        public static void Log(object o) => Console.WriteLine(o);
        public static void LogWarning(object o) => Console.WriteLine("warning: " + o);
        public static void LogError(object o) => Console.WriteLine("ERROR: " + o);
    }

    public static class Application { public static bool isPlaying => false; }

    public static class Mathf
    {
        public const float PI = (float)Math.PI, Deg2Rad = PI / 180f, Rad2Deg = 180f / PI, Infinity = float.PositiveInfinity, Epsilon = 1.4e-45f;
        public static float Sin(float a) => (float)Math.Sin(a);
        public static float Cos(float a) => (float)Math.Cos(a);
        public static float Tan(float a) => (float)Math.Tan(a);
        public static float Asin(float a) => (float)Math.Asin(a);
        public static float Acos(float a) => (float)Math.Acos(a);
        public static float Atan(float a) => (float)Math.Atan(a);
        public static float Atan2(float y, float x) => (float)Math.Atan2(y, x);
        public static float Sqrt(float a) => (float)Math.Sqrt(a);
        public static float Exp(float a) => (float)Math.Exp(a);
        public static float Pow(float a, float b) => (float)Math.Pow(a, b);
        public static float Abs(float a) => Math.Abs(a);
        public static int Abs(int a) => Math.Abs(a);
        public static float Sign(float a) => a >= 0f ? 1f : -1f;
        public static float Min(float a, float b) => a < b ? a : b;
        public static float Max(float a, float b) => a > b ? a : b;
        public static int Min(int a, int b) => a < b ? a : b;
        public static int Max(int a, int b) => a > b ? a : b;
        public static float Min(params float[] v) { float m = v[0]; foreach (float x in v) if (x < m) m = x; return m; }
        public static float Max(params float[] v) { float m = v[0]; foreach (float x in v) if (x > m) m = x; return m; }
        public static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;
        public static int Clamp(int v, int a, int b) => v < a ? a : v > b ? b : v;
        public static float Clamp01(float v) => Clamp(v, 0f, 1f);
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static float LerpUnclamped(float a, float b, float t) => a + (b - a) * t;
        public static float InverseLerp(float a, float b, float v) => a == b ? 0f : Clamp01((v - a) / (b - a));
        public static float SmoothStep(float a, float b, float t) { t = Clamp01(t); t = t * t * (3f - 2f * t); return a + (b - a) * t; }
        public static float Floor(float a) => (float)Math.Floor(a);
        public static float Ceil(float a) => (float)Math.Ceiling(a);
        public static float Round(float a) => (float)Math.Round(a);
        public static int FloorToInt(float a) => (int)Math.Floor(a);
        public static int CeilToInt(float a) => (int)Math.Ceiling(a);
        public static int RoundToInt(float a) => (int)Math.Round(a);
        public static float Repeat(float t, float length) => Clamp(t - Floor(t / length) * length, 0f, length);
        public static float PingPong(float t, float length) { t = Repeat(t, length * 2f); return length - Abs(t - length); }
        public static bool Approximately(float a, float b) => Abs(b - a) < 1e-6f;
        public static float DeltaAngle(float a, float b) { float d = Repeat(b - a, 360f); return d > 180f ? d - 360f : d; }
    }

    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero => new Vector2(0f, 0f);
        public static Vector2 one => new Vector2(1f, 1f);
        public static Vector2 up => new Vector2(0f, 1f);
        public static Vector2 right => new Vector2(1f, 0f);
        public float sqrMagnitude => x * x + y * y;
        public float magnitude => Mathf.Sqrt(sqrMagnitude);
        public Vector2 normalized { get { float m = magnitude; return m > 1e-5f ? this / m : zero; } }
        public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y);
        public static Vector2 operator -(Vector2 a, Vector2 b) => new Vector2(a.x - b.x, a.y - b.y);
        public static Vector2 operator -(Vector2 a) => new Vector2(-a.x, -a.y);
        public static Vector2 operator *(Vector2 a, float s) => new Vector2(a.x * s, a.y * s);
        public static Vector2 operator *(float s, Vector2 a) => new Vector2(a.x * s, a.y * s);
        public static Vector2 operator /(Vector2 a, float s) => new Vector2(a.x / s, a.y / s);
        public static float Dot(Vector2 a, Vector2 b) => a.x * b.x + a.y * b.y;
        public static float Distance(Vector2 a, Vector2 b) => (a - b).magnitude;
        public static Vector2 Lerp(Vector2 a, Vector2 b, float t) => a + (b - a) * Mathf.Clamp01(t);
        public static implicit operator Vector3(Vector2 v) => new Vector3(v.x, v.y, 0f);
        public static implicit operator Vector2(Vector3 v) => new Vector2(v.x, v.y);
    }

    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public Vector3(float x, float y) { this.x = x; this.y = y; z = 0f; }
        public static Vector3 zero => new Vector3(0f, 0f, 0f);
        public static Vector3 one => new Vector3(1f, 1f, 1f);
        public static Vector3 up => new Vector3(0f, 1f, 0f);
        public static Vector3 down => new Vector3(0f, -1f, 0f);
        public static Vector3 right => new Vector3(1f, 0f, 0f);
        public static Vector3 left => new Vector3(-1f, 0f, 0f);
        public static Vector3 forward => new Vector3(0f, 0f, 1f);
        public static Vector3 back => new Vector3(0f, 0f, -1f);
        public float this[int i]
        {
            get => i == 0 ? x : i == 1 ? y : z;
            set { if (i == 0) x = value; else if (i == 1) y = value; else z = value; }
        }
        public float sqrMagnitude => x * x + y * y + z * z;
        public float magnitude => Mathf.Sqrt(sqrMagnitude);
        public Vector3 normalized { get { float m = magnitude; return m > 1e-5f ? this / m : zero; } }
        public void Normalize() => this = normalized;
        public static Vector3 Normalize(Vector3 v) => v.normalized;
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator -(Vector3 a) => new Vector3(-a.x, -a.y, -a.z);
        public static Vector3 operator *(Vector3 a, float s) => new Vector3(a.x * s, a.y * s, a.z * s);
        public static Vector3 operator *(float s, Vector3 a) => a * s;
        public static Vector3 operator /(Vector3 a, float s) => new Vector3(a.x / s, a.y / s, a.z / s);
        public static bool operator ==(Vector3 a, Vector3 b) => (a - b).sqrMagnitude < 1e-10f;
        public static bool operator !=(Vector3 a, Vector3 b) => !(a == b);
        public override bool Equals(object o) => o is Vector3 v && v == this;
        public override int GetHashCode() => x.GetHashCode() ^ y.GetHashCode() ^ z.GetHashCode();
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static Vector3 Cross(Vector3 a, Vector3 b) => new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        public static float Distance(Vector3 a, Vector3 b) => (a - b).magnitude;
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => a + (b - a) * Mathf.Clamp01(t);
        public static Vector3 Min(Vector3 a, Vector3 b) => new Vector3(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Min(a.z, b.z));
        public static Vector3 Max(Vector3 a, Vector3 b) => new Vector3(Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y), Mathf.Max(a.z, b.z));
        public static Vector3 Scale(Vector3 a, Vector3 b) => new Vector3(a.x * b.x, a.y * b.y, a.z * b.z);
        public static float Angle(Vector3 a, Vector3 b) => Mathf.Acos(Mathf.Clamp(Dot(a.normalized, b.normalized), -1f, 1f)) * Mathf.Rad2Deg;
        public static Vector3 ProjectOnPlane(Vector3 v, Vector3 n) => v - n * (Dot(v, n) / Dot(n, n));
        public override string ToString() => $"({x}, {y}, {z})";
    }

    public struct Vector4
    {
        public float x, y, z, w;
        public Vector4(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
    }

    public struct Quaternion
    {
        public float x, y, z, w;
        public Quaternion(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Quaternion identity => new Quaternion(0f, 0f, 0f, 1f);
        public static Quaternion operator *(Quaternion a, Quaternion b) => new Quaternion(
            a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y,
            a.w * b.y + a.y * b.w + a.z * b.x - a.x * b.z,
            a.w * b.z + a.z * b.w + a.x * b.y - a.y * b.x,
            a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z);
        public static Vector3 operator *(Quaternion q, Vector3 v)
        {
            var u = new Vector3(q.x, q.y, q.z);
            return u * (2f * Vector3.Dot(u, v)) + v * (q.w * q.w - Vector3.Dot(u, u)) + Vector3.Cross(u, v) * (2f * q.w);
        }
        public Quaternion normalized { get { float m = Mathf.Sqrt(x * x + y * y + z * z + w * w); return new Quaternion(x / m, y / m, z / m, w / m); } }
        public static Quaternion Inverse(Quaternion q) => new Quaternion(-q.x, -q.y, -q.z, q.w);
        public static Quaternion AngleAxis(float degrees, Vector3 axis)
        {
            axis = axis.normalized;
            float a = degrees * Mathf.Deg2Rad * .5f, s = Mathf.Sin(a);
            return new Quaternion(axis.x * s, axis.y * s, axis.z * s, Mathf.Cos(a));
        }
        // Unity's order: about z, then x, then y.
        public static Quaternion Euler(float x, float y, float z) =>
            AngleAxis(y, Vector3.up) * AngleAxis(x, Vector3.right) * AngleAxis(z, Vector3.forward);
        public static Quaternion Euler(Vector3 v) => Euler(v.x, v.y, v.z);
        public static Quaternion LookRotation(Vector3 forward, Vector3 up)
        {
            forward = forward.normalized;
            if (forward.sqrMagnitude < 1e-8f) return identity;
            var right = Vector3.Cross(up, forward);
            if (right.sqrMagnitude < 1e-10f) return FromToRotation(Vector3.forward, forward);
            right = right.normalized;
            up = Vector3.Cross(forward, right);
            return FromMatrix(right, up, forward);
        }
        public static Quaternion LookRotation(Vector3 forward) => LookRotation(forward, Vector3.up);
        internal static Quaternion FromMatrix(Vector3 r, Vector3 u, Vector3 f)
        {
            float m00 = r.x, m10 = r.y, m20 = r.z, m01 = u.x, m11 = u.y, m21 = u.z, m02 = f.x, m12 = f.y, m22 = f.z, t = m00 + m11 + m22;
            if (t > 0f) { float s = Mathf.Sqrt(t + 1f) * 2f; return new Quaternion((m21 - m12) / s, (m02 - m20) / s, (m10 - m01) / s, .25f * s); }
            if (m00 > m11 && m00 > m22) { float s = Mathf.Sqrt(1f + m00 - m11 - m22) * 2f; return new Quaternion(.25f * s, (m01 + m10) / s, (m02 + m20) / s, (m21 - m12) / s); }
            if (m11 > m22) { float s = Mathf.Sqrt(1f + m11 - m00 - m22) * 2f; return new Quaternion((m01 + m10) / s, .25f * s, (m12 + m21) / s, (m02 - m20) / s); }
            { float s = Mathf.Sqrt(1f + m22 - m00 - m11) * 2f; return new Quaternion((m02 + m20) / s, (m12 + m21) / s, .25f * s, (m10 - m01) / s); }
        }
        public static Quaternion FromToRotation(Vector3 a, Vector3 b)
        {
            a = a.normalized; b = b.normalized;
            float d = Vector3.Dot(a, b);
            if (d > .999999f) return identity;
            if (d < -.999999f)
            {
                var axis = Vector3.Cross(Vector3.right, a);
                if (axis.sqrMagnitude < 1e-6f) axis = Vector3.Cross(Vector3.up, a);
                return AngleAxis(180f, axis.normalized);
            }
            var c = Vector3.Cross(a, b);
            return new Quaternion(c.x, c.y, c.z, 1f + d).normalized;
        }
        public static float Angle(Quaternion a, Quaternion b)
        {
            float d = Mathf.Abs(a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w);
            return d > .999999f ? 0f : Mathf.Acos(Mathf.Min(d, 1f)) * 2f * Mathf.Rad2Deg;
        }
        public static Quaternion Slerp(Quaternion a, Quaternion b, float t) => t < .5f ? a : b;
    }

    public struct Matrix4x4
    {
        public float m00, m01, m02, m03, m10, m11, m12, m13, m20, m21, m22, m23, m30, m31, m32, m33;
        public static Matrix4x4 identity => new Matrix4x4 { m00 = 1f, m11 = 1f, m22 = 1f, m33 = 1f };
        public static Matrix4x4 TRS(Vector3 t, Quaternion q, Vector3 s)
        {
            Vector3 x = q * Vector3.right * s.x, y = q * Vector3.up * s.y, z = q * Vector3.forward * s.z;
            return new Matrix4x4 { m00 = x.x, m10 = x.y, m20 = x.z, m01 = y.x, m11 = y.y, m21 = y.z, m02 = z.x, m12 = z.y, m22 = z.z, m03 = t.x, m13 = t.y, m23 = t.z, m33 = 1f };
        }
        public static Matrix4x4 Translate(Vector3 t) => TRS(t, Quaternion.identity, Vector3.one);
        public static Matrix4x4 Rotate(Quaternion q) => TRS(Vector3.zero, q, Vector3.one);
        public static Matrix4x4 Scale(Vector3 s) => TRS(Vector3.zero, Quaternion.identity, s);
        public static Matrix4x4 operator *(Matrix4x4 a, Matrix4x4 b) => new Matrix4x4
        {
            m00 = a.m00 * b.m00 + a.m01 * b.m10 + a.m02 * b.m20 + a.m03 * b.m30, m01 = a.m00 * b.m01 + a.m01 * b.m11 + a.m02 * b.m21 + a.m03 * b.m31,
            m02 = a.m00 * b.m02 + a.m01 * b.m12 + a.m02 * b.m22 + a.m03 * b.m32, m03 = a.m00 * b.m03 + a.m01 * b.m13 + a.m02 * b.m23 + a.m03 * b.m33,
            m10 = a.m10 * b.m00 + a.m11 * b.m10 + a.m12 * b.m20 + a.m13 * b.m30, m11 = a.m10 * b.m01 + a.m11 * b.m11 + a.m12 * b.m21 + a.m13 * b.m31,
            m12 = a.m10 * b.m02 + a.m11 * b.m12 + a.m12 * b.m22 + a.m13 * b.m32, m13 = a.m10 * b.m03 + a.m11 * b.m13 + a.m12 * b.m23 + a.m13 * b.m33,
            m20 = a.m20 * b.m00 + a.m21 * b.m10 + a.m22 * b.m20 + a.m23 * b.m30, m21 = a.m20 * b.m01 + a.m21 * b.m11 + a.m22 * b.m21 + a.m23 * b.m31,
            m22 = a.m20 * b.m02 + a.m21 * b.m12 + a.m22 * b.m22 + a.m23 * b.m32, m23 = a.m20 * b.m03 + a.m21 * b.m13 + a.m22 * b.m23 + a.m23 * b.m33,
            m30 = a.m30 * b.m00 + a.m31 * b.m10 + a.m32 * b.m20 + a.m33 * b.m30, m31 = a.m30 * b.m01 + a.m31 * b.m11 + a.m32 * b.m21 + a.m33 * b.m31,
            m32 = a.m30 * b.m02 + a.m31 * b.m12 + a.m32 * b.m22 + a.m33 * b.m32, m33 = a.m30 * b.m03 + a.m31 * b.m13 + a.m32 * b.m23 + a.m33 * b.m33,
        };
        public Matrix4x4 transpose => new Matrix4x4
        {
            m00 = m00, m01 = m10, m02 = m20, m03 = m30, m10 = m01, m11 = m11, m12 = m21, m13 = m31,
            m20 = m02, m21 = m12, m22 = m22, m23 = m32, m30 = m03, m31 = m13, m32 = m23, m33 = m33,
        };
        // Affine.
        public Matrix4x4 inverse
        {
            get
            {
                double a = m00, b = m01, c = m02, d = m10, e = m11, f = m12, g = m20, h = m21, i = m22;
                double A = e * i - f * h, B = -(d * i - f * g), C = d * h - e * g, det = a * A + b * B + c * C;
                if (Math.Abs(det) < 1e-20) return new Matrix4x4();
                double s = 1.0 / det;
                var r = new Matrix4x4
                {
                    m00 = (float)(A * s), m01 = (float)(-(b * i - c * h) * s), m02 = (float)((b * f - c * e) * s),
                    m10 = (float)(B * s), m11 = (float)((a * i - c * g) * s), m12 = (float)(-(a * f - c * d) * s),
                    m20 = (float)(C * s), m21 = (float)(-(a * h - b * g) * s), m22 = (float)((a * e - b * d) * s), m33 = 1f,
                };
                r.m03 = -(r.m00 * m03 + r.m01 * m13 + r.m02 * m23);
                r.m13 = -(r.m10 * m03 + r.m11 * m13 + r.m12 * m23);
                r.m23 = -(r.m20 * m03 + r.m21 * m13 + r.m22 * m23);
                return r;
            }
        }
        public Vector3 MultiplyPoint3x4(Vector3 p) => new Vector3(m00 * p.x + m01 * p.y + m02 * p.z + m03, m10 * p.x + m11 * p.y + m12 * p.z + m13, m20 * p.x + m21 * p.y + m22 * p.z + m23);
        public Vector3 MultiplyPoint(Vector3 p) => MultiplyPoint3x4(p);
        public Vector3 MultiplyVector(Vector3 p) => new Vector3(m00 * p.x + m01 * p.y + m02 * p.z, m10 * p.x + m11 * p.y + m12 * p.z, m20 * p.x + m21 * p.y + m22 * p.z);
        public float[] Rows => new[] { m00, m01, m02, m03, m10, m11, m12, m13, m20, m21, m22, m23 };
    }

    public struct Bounds
    {
        public Vector3 center, size;
        public Bounds(Vector3 c, Vector3 s) { center = c; size = s; }
        public Vector3 min => center - size * .5f;
        public Vector3 max => center + size * .5f;
        public Vector3 extents => size * .5f;
    }

    public struct Pose
    {
        public Vector3 position; public Quaternion rotation;
        public Pose(Vector3 p, Quaternion r) { position = p; rotation = r; }
    }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a = 1f) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color white => new Color(1f, 1f, 1f);
        public static Color operator *(Color c, float s) => new Color(c.r * s, c.g * s, c.b * s, c.a * s);
    }

    public enum HideFlags { None, DontSave = 52, HideAndDontSave = 61 }

    public class Object
    {
        public string name = "";
        public HideFlags hideFlags;
        internal bool gone;
        public static implicit operator bool(Object o) => !(o is null) && !o.gone;
        public static bool operator ==(Object a, Object b) => (a is null || a.gone) ? (b is null || b.gone) : ReferenceEquals(a, b);
        public static bool operator !=(Object a, Object b) => !(a == b);
        public override bool Equals(object o) => ReferenceEquals(this, o);
        public override int GetHashCode() => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);
        public static void DestroyImmediate(Object o)
        {
            if (o is null) return;
            o.gone = true;
            if (o is GameObject go) { go.transform.SetParent(null, false); }
            else if (o is Component c) c.gameObject.Parts.Remove(c);
        }
        public static void Destroy(Object o) => DestroyImmediate(o);
        public static T Instantiate<T>(T what, Transform parent, bool worldPositionStays = false) where T : Object
        {
            var go = what as GameObject ?? (what as Component)?.gameObject;
            var copy = Copy(go);
            copy.transform.SetParent(parent, false);
            copy.name = go.name + "(Clone)";
            return copy as T;
        }
        static GameObject Copy(GameObject from)
        {
            var to = new GameObject(from.name);
            to.self = from.self;
            to.transform.localPosition = from.transform.localPosition;
            to.transform.localRotation = from.transform.localRotation;
            to.transform.localScale = from.transform.localScale;
            foreach (var part in from.Parts)
            {
                if (part is Transform) continue;
                var twin = (Component)Activator.CreateInstance(part.GetType());
                foreach (var f in part.GetType().GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
                    if (f.Name != "gameObject" && f.Name != "transform") f.SetValue(twin, f.GetValue(part));
                twin.gameObject = to;
                to.Parts.Add(twin);
            }
            foreach (var child in from.transform.children) Copy(child.gameObject).transform.SetParent(to.transform, false);
            return to;
        }
    }

    public class ScriptableObject : Object
    {
        public static T CreateInstance<T>() where T : ScriptableObject, new() => new T();
    }

    public class Component : Object
    {
        public GameObject gameObject;
        public Transform transform => gameObject.transform;
        public new string name { get => gameObject.name; set => gameObject.name = value; }
        public T GetComponent<T>() => gameObject.GetComponent<T>();
        public bool TryGetComponent<T>(out T found) => gameObject.TryGetComponent(out found);
        public T GetComponentInParent<T>() => gameObject.GetComponentInParent<T>();
        public T[] GetComponentsInChildren<T>(bool inactive = false) => gameObject.GetComponentsInChildren<T>(inactive);
        public void GetComponentsInChildren<T>(List<T> into) { into.Clear(); into.AddRange(gameObject.GetComponentsInChildren<T>(true)); }
        public void GetComponentsInChildren<T>(bool inactive, List<T> into) => GetComponentsInChildren(into);
    }

    public class Behaviour : Component { public bool enabled = true; }
    public class MonoBehaviour : Behaviour { }

    public enum PrimitiveType { Sphere, Capsule, Cylinder, Cube, Plane, Quad }

    public sealed class GameObject : Object
    {
        internal readonly List<Component> Parts = new List<Component>();
        public readonly Transform transform;
        internal bool self = true;
        public int layer;
        public bool activeSelf => self;
        public bool activeInHierarchy { get { for (var t = transform; t != null; t = t.parent) if (!t.gameObject.self) return false; return true; } }
        public GameObject(string name = "") { this.name = name; transform = new Transform { gameObject = this }; Parts.Add(transform); }
        public void SetActive(bool on) => self = on;
        public T AddComponent<T>() where T : Component => (T)Add(typeof(T));
        Component Add(Type type)
        {
            var part = (Component)Activator.CreateInstance(type);
            part.gameObject = this;
            Parts.Add(part);
            foreach (RequireComponent need in type.GetCustomAttributes(typeof(RequireComponent), true)) Add(need.type);
            return part;
        }
        public T GetComponent<T>() { foreach (var p in Parts) if (p is T t) return t; return default; }
        public bool TryGetComponent<T>(out T found) { foreach (var p in Parts) if (p is T t) { found = t; return true; } found = default; return false; }
        public T GetComponentInParent<T>() { for (var t = transform; t != null; t = t.parent) { var f = t.gameObject.GetComponent<T>(); if (f != null) return f; } return default; }
        public T[] GetComponentsInChildren<T>(bool inactive = false)
        {
            var all = new List<T>();
            void Walk(Transform t) { foreach (var p in t.gameObject.Parts) if (p is T x) all.Add(x); foreach (var c in t.children) Walk(c); }
            Walk(transform);
            return all.ToArray();
        }
        public static GameObject CreatePrimitive(PrimitiveType type)
        {
            var go = new GameObject(type.ToString());
            go.AddComponent<MeshFilter>().sharedMesh = Shapes.Of(type);
            go.AddComponent<MeshRenderer>();
            if (type == PrimitiveType.Cube) go.AddComponent<BoxCollider>();
            else if (type == PrimitiveType.Sphere) go.AddComponent<SphereCollider>();
            else go.AddComponent<CapsuleCollider>();
            return go;
        }
    }

    public sealed class Transform : Component, IEnumerable<Transform>
    {
        public Vector3 localPosition;
        public Quaternion localRotation = Quaternion.identity;
        public Vector3 localScale = Vector3.one;
        public Transform parent;
        internal readonly List<Transform> children = new List<Transform>();
        public int childCount => children.Count;
        public Transform GetChild(int i) => children[i];
        public void SetParent(Transform to, bool worldPositionStays = true)
        {
            parent?.children.Remove(this);
            parent = to;
            to?.children.Add(this);
        }
        public Matrix4x4 localToWorldMatrix
        {
            get
            {
                var m = Matrix4x4.TRS(localPosition, localRotation, localScale);
                return parent != null ? parent.localToWorldMatrix * m : m;
            }
        }
        public Quaternion rotation => parent != null ? parent.rotation * localRotation : localRotation;
        public Vector3 position => localToWorldMatrix.MultiplyPoint3x4(Vector3.zero);
        public Vector3 TransformPoint(Vector3 p) => localToWorldMatrix.MultiplyPoint3x4(p);
        public Vector3 InverseTransformPoint(Vector3 p) => localToWorldMatrix.inverse.MultiplyPoint3x4(p);
        public Vector3 TransformDirection(Vector3 d) => rotation * d;
        public Vector3 InverseTransformDirection(Vector3 d) => Quaternion.Inverse(rotation) * d;
        public Transform Find(string path) { foreach (var c in children) if (c.gameObject.name == path) return c; return null; }
        public IEnumerator<Transform> GetEnumerator() => children.GetEnumerator();
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => children.GetEnumerator();
    }

    public sealed class Mesh : Object
    {
        internal static int made;
        internal readonly int id = made++;
        internal Vector3[] V = new Vector3[0], N = new Vector3[0];
        internal List<int[]> T = new List<int[]>();
        public IndexFormat indexFormat;
        public int subMeshCount { get => T.Count; set { while (T.Count < value) T.Add(new int[0]); while (T.Count > value) T.RemoveAt(T.Count - 1); } }
        public Vector3[] vertices { get => (Vector3[])V.Clone(); set => V = value; }
        public Vector3[] normals { get => (Vector3[])N.Clone(); set => N = value; }
        public int[] triangles { get { var all = new List<int>(); foreach (var t in T) all.AddRange(t); return all.ToArray(); } set { T.Clear(); T.Add(value); } }
        public int vertexCount => V.Length;
        public Bounds bounds { get; set; }
        public void SetVertices(List<Vector3> v) => V = v.ToArray();
        public void SetVertices(Vector3[] v) => V = v;
        public void SetNormals(List<Vector3> n) => N = n.ToArray();
        public void SetUVs(int channel, List<Vector2> uv) { }
        public void SetTriangles(List<int> t, int sub, bool bounds = true) { while (T.Count <= sub) T.Add(new int[0]); T[sub] = t.ToArray(); }
        public void SetTriangles(int[] t, int sub, bool bounds = true) { while (T.Count <= sub) T.Add(new int[0]); T[sub] = t; }
        public int[] GetTriangles(int sub) => T[sub];
        public void RecalculateBounds() { }
        public void RecalculateTangents() { }
        public void UploadMeshData(bool noLongerReadable) { }
        public void Optimize() { }
        public void RecalculateNormals()
        {
            N = new Vector3[V.Length];
            foreach (var t in T)
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    var n = Vector3.Cross(V[t[i + 1]] - V[t[i]], V[t[i + 2]] - V[t[i]]);
                    for (int k = 0; k < 3; k++) N[t[i + k]] += n;
                }
            for (int i = 0; i < N.Length; i++)
            {
                float m = (float)Math.Sqrt((double)N[i].x * N[i].x + (double)N[i].y * N[i].y + (double)N[i].z * N[i].z);
                N[i] = m > 1e-20f ? new Vector3(N[i].x / m, N[i].y / m, N[i].z / m) : Vector3.up;
            }
        }
    }

    public static class Shapes
    {
        static readonly Dictionary<string, Mesh> made = new Dictionary<string, Mesh>();
        public static Mesh Of(PrimitiveType type) => type == PrimitiveType.Cube ? Cube() : type == PrimitiveType.Sphere ? Sphere() : Cylinder(20);
        static Mesh Keep(string key, Func<Mesh> make) { if (!made.TryGetValue(key, out var m)) { m = make(); m.name = key; made[key] = m; } return m; }
        static void Face(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
        {
            int at = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            bool ok = Vector3.Dot(Vector3.Cross(b - a, c - a), outward) > 0f;
            t.AddRange(ok ? new[] { at, at + 1, at + 2, at, at + 2, at + 3 } : new[] { at, at + 2, at + 1, at, at + 3, at + 2 });
        }
        public static Mesh Cube() => Keep("cube", () =>
        {
            var v = new List<Vector3>(); var t = new List<int>();
            const float h = .5f;
            foreach (int s in new[] { -1, 1 })
            {
                Face(v, t, new Vector3(-h, -h, s * h), new Vector3(h, -h, s * h), new Vector3(h, h, s * h), new Vector3(-h, h, s * h), new Vector3(0, 0, s));
                Face(v, t, new Vector3(-h, s * h, -h), new Vector3(h, s * h, -h), new Vector3(h, s * h, h), new Vector3(-h, s * h, h), new Vector3(0, s, 0));
                Face(v, t, new Vector3(s * h, -h, -h), new Vector3(s * h, h, -h), new Vector3(s * h, h, h), new Vector3(s * h, -h, h), new Vector3(s, 0, 0));
            }
            var m = new Mesh(); m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); return m;
        });
        public static Mesh Cylinder(int sides) => Keep("cylinder" + sides, () =>
        {
            var v = new List<Vector3>(); var t = new List<int>(); var n = new List<Vector3>();
            for (int i = 0; i <= sides; i++)
            {
                float a = Mathf.PI * 2f * i / sides;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v.Add(d * .5f + Vector3.down); v.Add(d * .5f + Vector3.up); n.Add(d); n.Add(d);
                if (i < sides) { int k = i * 2; t.AddRange(new[] { k, k + 1, k + 3, k, k + 3, k + 2 }); }
            }
            foreach (int s in new[] { -1, 1 })
            {
                int c = v.Count;
                v.Add(new Vector3(0f, s, 0f)); n.Add(new Vector3(0f, s, 0f));
                for (int i = 0; i <= sides; i++) { float a = Mathf.PI * 2f * i / sides; v.Add(new Vector3(Mathf.Cos(a) * .5f, s, Mathf.Sin(a) * .5f)); n.Add(new Vector3(0f, s, 0f)); }
                for (int i = 0; i < sides; i++) t.AddRange(s < 0 ? new[] { c, c + 1 + i, c + 2 + i } : new[] { c, c + 2 + i, c + 1 + i });
            }
            var m = new Mesh(); m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0); return m;
        });
        public static Mesh Sphere() => Keep("sphere", () =>
        {
            const int around = 24, up = 16;
            var v = new List<Vector3>(); var t = new List<int>(); var n = new List<Vector3>();
            for (int j = 0; j <= up; j++)
                for (int i = 0; i <= around; i++)
                {
                    float a = Mathf.PI * 2f * i / around, b = Mathf.PI * j / up;
                    var d = new Vector3(Mathf.Sin(b) * Mathf.Cos(a), -Mathf.Cos(b), Mathf.Sin(b) * Mathf.Sin(a));
                    v.Add(d * .5f); n.Add(d);
                }
            for (int j = 0; j < up; j++)
                for (int i = 0; i < around; i++)
                {
                    int a = j * (around + 1) + i, b = a + 1, c = a + around + 1, d = c + 1;
                    t.AddRange(new[] { a, c, d, a, d, b });
                }
            var m = new Mesh(); m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0); return m;
        });
    }

    public sealed class MeshFilter : Component { public Mesh sharedMesh; public Mesh mesh { get => sharedMesh; set => sharedMesh = value; } }

    public class Renderer : Component
    {
        public bool enabled = true;
        public Material[] mats = new Material[1];
        public Material sharedMaterial { get => mats[0]; set => mats = new[] { value }; }
        public Material material { get => mats[0]; set => mats = new[] { value }; }
        public Material[] sharedMaterials { get => mats; set => mats = value; }
        public ShadowCastingMode shadowCastingMode = ShadowCastingMode.On;
        public bool receiveShadows = true;
    }
    public sealed class MeshRenderer : Renderer { }

    public class Collider : Component { public bool enabled = true, isTrigger; public Bounds bounds; }
    public sealed class BoxCollider : Collider { public Vector3 center, size = Vector3.one; }
    public sealed class SphereCollider : Collider { public Vector3 center; public float radius = .5f; }
    public sealed class CapsuleCollider : Collider { public Vector3 center; public float radius = .5f, height = 2f; public int direction = 1; }
    public sealed class MeshCollider : Collider { public Mesh sharedMesh; public bool convex; }

    public enum RigidbodyInterpolation { None, Interpolate, Extrapolate }
    public enum CollisionDetectionMode { Discrete, Continuous, ContinuousDynamic, ContinuousSpeculative }
    public sealed class Rigidbody : Component { public bool isKinematic, useGravity; public RigidbodyInterpolation interpolation; public CollisionDetectionMode collisionDetectionMode; }
    public sealed class FixedJoint : Component { public Rigidbody connectedBody; }

    public enum TextureFormat { RGBA32 }
    public enum TextureWrapMode { Repeat, Clamp }
    public class Texture : Object { public TextureWrapMode wrapMode; }
    public sealed class Texture2D : Texture { public Texture2D(int w, int h, TextureFormat f, bool mips) { } public void SetPixels(Color[] c) { } public void Apply() { } }

    public sealed class Material : Object { public Color color; public Texture mainTexture; public Vector2 mainTextureScale; }
    public sealed class Font : Object { public Material material; }
    public enum TextAnchor { MiddleCenter }
    public enum TextAlignment { Center }
    public sealed class TextMesh : Component { public string text; public Font font; public int fontSize; public float characterSize; public TextAnchor anchor; public TextAlignment alignment; public Color color; }
    public sealed class AudioClip : Object { public static AudioClip Create(string n, int a, int b, int c, bool d) => new AudioClip(); public void SetData(float[] d, int o) { } }
    public static class Resources { public static T GetBuiltinResource<T>(string path) where T : Object => null; public static T Load<T>(string path) where T : Object => null; }
    public static class Time { public static float time, deltaTime, fixedDeltaTime = .02f; }
    public enum QueryTriggerInteraction { Ignore, Collide }
    public static class Physics { public static int OverlapSphereNonAlloc(Vector3 c, float r, Collider[] into, int mask, QueryTriggerInteraction q) => 0; }
}
