// A small stand-in for the parts of UnityEngine the elephant code uses, so the real sources run outside Unity.
using System;
using System.Collections.Generic;
using System.Linq;
namespace UnityEngine
{
    public struct Vector2 { public float x, y; public Vector2(float a, float b) { x = a; y = b; } public float magnitude => MathF.Sqrt(x * x + y * y); }
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float a, float b, float c) { x = a; y = b; z = c; }
        public static Vector3 zero => new Vector3(0, 0, 0); public static Vector3 up => new Vector3(0, 1, 0); public static Vector3 down => new Vector3(0, -1, 0);
        public static Vector3 forward => new Vector3(0, 0, 1); public static Vector3 right => new Vector3(1, 0, 0); public static Vector3 left => new Vector3(-1, 0, 0); public static Vector3 one => new Vector3(1, 1, 1); public static Vector3 back => new Vector3(0, 0, -1);
        public float sqrMagnitude => x * x + y * y + z * z; public float magnitude => MathF.Sqrt(sqrMagnitude);
        public Vector3 normalized { get { float m = magnitude; return m > 1e-5f ? this / m : zero; } }
        public void Normalize() { this = normalized; }
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator -(Vector3 a) => new Vector3(-a.x, -a.y, -a.z);
        public static Vector3 operator *(Vector3 a, float s) => new Vector3(a.x * s, a.y * s, a.z * s);
        public static Vector3 operator *(float s, Vector3 a) => a * s;
        public static Vector3 operator /(Vector3 a, float s) => new Vector3(a.x / s, a.y / s, a.z / s);
        public static bool operator ==(Vector3 a, Vector3 b) => (a - b).sqrMagnitude < 1e-11f;
        public static bool operator !=(Vector3 a, Vector3 b) => !(a == b);
        public override bool Equals(object o) => o is Vector3 v && v == this; public override int GetHashCode() => 0;
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static Vector3 Cross(Vector3 a, Vector3 b) => new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => a + (b - a) * Mathf.Clamp01(t);
        public static Vector3 LerpUnclamped(Vector3 a, Vector3 b, float t) => a + (b - a) * t;
        public static Vector3 ClampMagnitude(Vector3 v, float m) { float l = v.magnitude; return l > m ? v * (m / l) : v; }
        public static Vector3 MoveTowards(Vector3 a, Vector3 b, float d) { Vector3 v = b - a; float l = v.magnitude; return l <= d || l == 0f ? b : a + v / l * d; }
        public static float Angle(Vector3 a, Vector3 b) { float d = MathF.Sqrt(a.sqrMagnitude * b.sqrMagnitude); return d < 1e-15f ? 0f : MathF.Acos(Mathf.Clamp(Dot(a, b) / d, -1f, 1f)) * Mathf.Rad2Deg; }
        public static float SignedAngle(Vector3 a, Vector3 b, Vector3 axis) => Angle(a, b) * Mathf.Sign(Dot(axis, Cross(a, b)));
        public static float Distance(Vector3 a, Vector3 b) => (a - b).magnitude;
        public static Vector3 ProjectOnPlane(Vector3 v, Vector3 n) => v - n * (Dot(v, n) / Mathf.Max(1e-12f, n.sqrMagnitude));
        public static Vector3 Slerp(Vector3 a, Vector3 b, float t)
        {
            t = Mathf.Clamp01(t); float la = a.magnitude, lb = b.magnitude; if (la < 1e-6f || lb < 1e-6f) return Lerp(a, b, t);
            Vector3 u = a / la, v = b / lb; float w = MathF.Acos(Mathf.Clamp(Dot(u, v), -1f, 1f)); if (w < 1e-4f) return Lerp(a, b, t);
            if (w > 3.1415f) { Vector3 ax = Cross(u, Mathf.Abs(u.y) < .9f ? up : right).normalized; return Quaternion.AngleAxis(180f * t, ax) * u * Mathf.Lerp(la, lb, t); }
            return (u * (MathF.Sin((1 - t) * w) / MathF.Sin(w)) + v * (MathF.Sin(t * w) / MathF.Sin(w))) * Mathf.Lerp(la, lb, t);
        }
        public static Vector3 SmoothDamp(Vector3 c, Vector3 t, ref Vector3 v, float st, float ms, float dt)
        { c.x = Mathf.SmoothDamp(c.x, t.x, ref v.x, st, ms, dt); c.y = Mathf.SmoothDamp(c.y, t.y, ref v.y, st, ms, dt); c.z = Mathf.SmoothDamp(c.z, t.z, ref v.z, st, ms, dt); return c; }
        public string ToString(string f) => "(" + x.ToString(f) + ", " + y.ToString(f) + ", " + z.ToString(f) + ")"; public override string ToString() => ToString("0.00");
    }
    public struct Quaternion
    {
        public float x, y, z, w;
        public Quaternion(float a, float b, float c, float d) { x = a; y = b; z = c; w = d; }
        public static Quaternion identity => new Quaternion(0, 0, 0, 1);
        public Quaternion normalized { get { float m = MathF.Sqrt(x * x + y * y + z * z + w * w); return m < 1e-9f ? identity : new Quaternion(x / m, y / m, z / m, w / m); } }
        public static Quaternion operator *(Quaternion a, Quaternion b) => new Quaternion(a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y, a.w * b.y + a.y * b.w + a.z * b.x - a.x * b.z, a.w * b.z + a.z * b.w + a.x * b.y - a.y * b.x, a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z);
        public static Vector3 operator *(Quaternion q, Vector3 v) { var u = new Vector3(q.x, q.y, q.z); Vector3 t = 2f * Vector3.Cross(u, v); return v + q.w * t + Vector3.Cross(u, t); }
        public static Quaternion Inverse(Quaternion q) => new Quaternion(-q.x, -q.y, -q.z, q.w);
        public static float Dot(Quaternion a, Quaternion b) => a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w;
        public static float Angle(Quaternion a, Quaternion b) { float d = Mathf.Min(Mathf.Abs(Dot(a, b)), 1f); return d > .999999f ? 0f : MathF.Acos(d) * 2f * Mathf.Rad2Deg; }
        public static Quaternion AngleAxis(float deg, Vector3 ax) { ax = ax.normalized; if (ax.sqrMagnitude < .5f) return identity; float h = deg * .5f * Mathf.Deg2Rad, s = MathF.Sin(h); return new Quaternion(ax.x * s, ax.y * s, ax.z * s, MathF.Cos(h)); }
        public static Quaternion Euler(float ex, float ey, float ez) => AngleAxis(ey, Vector3.up) * AngleAxis(ex, Vector3.right) * AngleAxis(ez, Vector3.forward);
        public static Quaternion FromToRotation(Vector3 a, Vector3 b)
        {
            a = a.normalized; b = b.normalized; float d = Vector3.Dot(a, b); if (d < -.999999f) { Vector3 ax = Vector3.Cross(Vector3.right, a); if (ax.sqrMagnitude < 1e-6f) ax = Vector3.Cross(Vector3.up, a); return AngleAxis(180f, ax); }
            Vector3 c = Vector3.Cross(a, b); return new Quaternion(c.x, c.y, c.z, 1f + d).normalized;
        }
        public static Quaternion LookRotation(Vector3 f) => LookRotation(f, Vector3.up);
        public static Quaternion LookRotation(Vector3 f, Vector3 u) { f = f.normalized; Vector3 r = Vector3.Cross(u, f).normalized; if (r.sqrMagnitude < .5f) r = Vector3.right; u = Vector3.Cross(f, r); return FromMatrix(r, u, f); }
        public static Quaternion FromMatrix(Vector3 r, Vector3 u, Vector3 f)
        {
            float m00 = r.x, m10 = r.y, m20 = r.z, m01 = u.x, m11 = u.y, m21 = u.z, m02 = f.x, m12 = f.y, m22 = f.z, t = m00 + m11 + m22;
            if (t > 0) { float s = MathF.Sqrt(t + 1) * 2; return new Quaternion((m21 - m12) / s, (m02 - m20) / s, (m10 - m01) / s, .25f * s).normalized; }
            if (m00 > m11 && m00 > m22) { float s = MathF.Sqrt(1 + m00 - m11 - m22) * 2; return new Quaternion(.25f * s, (m01 + m10) / s, (m02 + m20) / s, (m21 - m12) / s).normalized; }
            if (m11 > m22) { float s = MathF.Sqrt(1 + m11 - m00 - m22) * 2; return new Quaternion((m01 + m10) / s, .25f * s, (m12 + m21) / s, (m02 - m20) / s).normalized; }
            { float s = MathF.Sqrt(1 + m22 - m00 - m11) * 2; return new Quaternion((m02 + m20) / s, (m12 + m21) / s, .25f * s, (m10 - m01) / s).normalized; }
        }
        public static Quaternion Slerp(Quaternion a, Quaternion b, float t) => SlerpUnclamped(a, b, Mathf.Clamp01(t));
        public static Quaternion SlerpUnclamped(Quaternion a, Quaternion b, float t)
        {
            float d = Dot(a, b); if (d < 0) { b = new Quaternion(-b.x, -b.y, -b.z, -b.w); d = -d; }
            float p, q; if (d > .9995f) { p = 1 - t; q = t; } else { float o = MathF.Acos(d), s = MathF.Sin(o); p = MathF.Sin((1 - t) * o) / s; q = MathF.Sin(t * o) / s; }
            return new Quaternion(a.x * p + b.x * q, a.y * p + b.y * q, a.z * p + b.z * q, a.w * p + b.w * q).normalized;
        }
        public static Quaternion RotateTowards(Quaternion a, Quaternion b, float deg) { float g = Angle(a, b); return g < 1e-6f ? b : SlerpUnclamped(a, b, Mathf.Min(1f, deg / g)); }
        public Vector3 eulerAngles { get { Vector3 f = this * Vector3.forward; float ey = MathF.Atan2(f.x, f.z) * Mathf.Rad2Deg; return new Vector3(-MathF.Asin(Mathf.Clamp(f.y, -1, 1)) * Mathf.Rad2Deg, ey < 0 ? ey + 360 : ey, 0); } }
        public void ToAngleAxis(out float deg, out Vector3 axis) { var q = normalized; if (q.w < 0) q = new Quaternion(-q.x, -q.y, -q.z, -q.w); deg = 2f * MathF.Acos(Mathf.Clamp(q.w, -1, 1)) * Mathf.Rad2Deg; float s = MathF.Sqrt(Mathf.Max(0f, 1 - q.w * q.w)); axis = s < 1e-5f ? Vector3.right : new Vector3(q.x / s, q.y / s, q.z / s); }
        public override string ToString() => $"({x:0.000},{y:0.000},{z:0.000},{w:0.000})";
    }
    public struct Vector2Int { public int x, y; public Vector2Int(int a, int b) { x = a; y = b; } }
    public struct Matrix4x4 { }
    public struct Color { public float r, g, b, a; public Color(float x, float y, float z, float w = 1) { r = x; g = y; b = z; a = w; } }
    public static class Mathf
    {
        public const float PI = MathF.PI, Deg2Rad = PI / 180f, Rad2Deg = 180f / PI, Infinity = float.PositiveInfinity, Epsilon = 1e-45f;
        public static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v; public static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v; public static int Clamp(int v, int a, int b) => v < a ? a : v > b ? b : v;
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t); public static float LerpUnclamped(float a, float b, float t) => a + (b - a) * t;
        public static float InverseLerp(float a, float b, float v) => a != b ? Clamp01((v - a) / (b - a)) : 0f;
        public static float Abs(float v) => MathF.Abs(v); public static int Abs(int v) => Math.Abs(v); public static float Sqrt(float v) => MathF.Sqrt(v); public static float Sin(float v) => MathF.Sin(v); public static float Cos(float v) => MathF.Cos(v); public static float Tan(float v) => MathF.Tan(v);
        public static float Asin(float v) => MathF.Asin(v); public static float Acos(float v) => MathF.Acos(v); public static float Atan2(float a, float b) => MathF.Atan2(a, b); public static float Atan(float a) => MathF.Atan(a); public static float Exp(float v) => MathF.Exp(v); public static float Pow(float a, float b) => MathF.Pow(a, b); public static float Log(float a) => MathF.Log(a);
        public static float Min(float a, float b) => a < b ? a : b; public static float Max(float a, float b) => a > b ? a : b; public static int Min(int a, int b) => a < b ? a : b; public static int Max(int a, int b) => a > b ? a : b;
        public static float Min(params float[] v) => v.Min(); public static float Max(params float[] v) => v.Max();
        public static float Sign(float v) => v >= 0f ? 1f : -1f; public static float Floor(float v) => MathF.Floor(v); public static int FloorToInt(float v) => (int)MathF.Floor(v); public static int RoundToInt(float v) => (int)MathF.Round(v); public static float Round(float v) => MathF.Round(v); public static int CeilToInt(float v) => (int)MathF.Ceiling(v);
        public static float Repeat(float t, float l) => Clamp(t - Floor(t / l) * l, 0f, l); public static float DeltaAngle(float a, float b) { float d = Repeat(b - a, 360f); return d > 180f ? d - 360f : d; }
        public static float MoveTowards(float a, float b, float d) => Abs(b - a) <= d ? b : a + Sign(b - a) * d; public static float MoveTowardsAngle(float a, float b, float d) { float e = DeltaAngle(a, b); return -d < e && e < d ? b : MoveTowards(a, a + e, d); }
        public static float SmoothStep(float a, float b, float t) { t = Clamp01(t); t = t * t * (3 - 2 * t); return b * t + a * (1 - t); }
        public static float SmoothDamp(float c, float t, ref float v, float st, float ms, float dt)
        { st = Max(.0001f, st); float o = 2f / st, x = o * dt, e = 1f / (1f + x + .48f * x * x + .235f * x * x * x), ch = c - t, ot = t, mc = ms * st; ch = Clamp(ch, -mc, mc); t = c - ch; float tmp = (v + o * ch) * dt; v = (v - o * tmp) * e; float r = t + (ch + tmp) * e; if (ot - c > 0f == r > ot) { r = ot; v = dt > 0 ? (r - ot) / dt : 0; } return r; }
    }
    [AttributeUsage(AttributeTargets.All)] public class SerializeField : Attribute { }
    [AttributeUsage(AttributeTargets.All)] public class DefaultExecutionOrder : Attribute { public DefaultExecutionOrder(int o) { } }
    [AttributeUsage(AttributeTargets.All)] public class Tooltip : Attribute { public Tooltip(string s) { } }
    public class Object { public string name = ""; public static void Destroy(Object o) { } public static void DestroyImmediate(Object o) { }
        public static bool operator ==(Object a, Object b) => ReferenceEquals(a, b); public static bool operator !=(Object a, Object b) => !ReferenceEquals(a, b); public override bool Equals(object o) => ReferenceEquals(this, o); public override int GetHashCode() => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this); }
    public class GameObject : Object
    {
        public Transform transform; public List<Component> parts = new List<Component>(); public bool activeSelf = true; public void SetActive(bool a) => activeSelf = a;
        public GameObject(string n = "") { name = n; transform = new Transform { gameObject = this, name = n }; parts.Add(transform); }
        public T AddComponent<T>() where T : Component, new() { var c = new T { gameObject = this, name = name }; parts.Add(c); return c; }
    }
    public class Component : Object
    {
        public GameObject gameObject; public Transform transform => this as Transform ?? gameObject.transform;
        public T GetComponent<T>() where T : class { foreach (var p in gameObject.parts) if (p is T t) return t; return null; }
        public T GetComponentInParent<T>() where T : class { for (var t = transform; t != null; t = t.parent) foreach (var p in t.gameObject.parts) if (p is T r) return r; return null; }
        public T[] GetComponentsInChildren<T>(bool inactive = false) where T : class { var l = new List<T>(); void Go(Transform t) { foreach (var p in t.gameObject.parts) if (p is T r) l.Add(r); foreach (var c in t.children) Go(c); } Go(transform); return l.ToArray(); }
    }
    public class Behaviour : Component { public bool enabled = true; }
    public class MonoBehaviour : Behaviour { }
    public class Transform : Component
    {
        public Transform parent; public List<Transform> children = new List<Transform>(); public Vector3 localPosition; public Quaternion localRotation = Quaternion.identity; public Vector3 localScale = Vector3.one;
        public void SetLocalPositionAndRotation(Vector3 p, Quaternion r) { localPosition = p; localRotation = r; }
        public void SetParent(Transform p, bool world = true) { parent?.children.Remove(this); parent = p; p?.children.Add(this); }
        public Vector3 position { get => parent == null ? localPosition : parent.position + parent.rotation * localPosition; set => localPosition = parent == null ? value : Quaternion.Inverse(parent.rotation) * (value - parent.position); }
        public Quaternion rotation { get => parent == null ? localRotation : parent.rotation * localRotation; set => localRotation = (parent == null ? value : Quaternion.Inverse(parent.rotation) * value).normalized; }
        public Vector3 up => rotation * Vector3.up; public Vector3 right => rotation * Vector3.right; public Vector3 forward => rotation * Vector3.forward; public Vector3 eulerAngles => rotation.eulerAngles;
        public Vector3 lossyScale => Vector3.one;
        public Vector3 TransformPoint(Vector3 p) => position + rotation * p; public Vector3 InverseTransformPoint(Vector3 p) => Quaternion.Inverse(rotation) * (p - position);
        public Vector3 TransformDirection(Vector3 d) => rotation * d; public Vector3 InverseTransformDirection(Vector3 d) => Quaternion.Inverse(rotation) * d; public Vector3 TransformVector(Vector3 d) => rotation * d; public Vector3 InverseTransformVector(Vector3 d) => InverseTransformDirection(d);
        public Transform Find(string n) => children.FirstOrDefault(c => c.name == n); public bool IsChildOf(Transform t) { for (var a = this; a != null; a = a.parent) if (a == t) return true; return false; }
        public void SetPositionAndRotation(Vector3 p, Quaternion r) { rotation = r; position = p; }
    }
    public class Renderer : Component { public bool enabled = true, isVisible = true; }
    public class Collider : Component { }
    public class Rigidbody : Component { public bool isKinematic = true; public Vector3 linearVelocity; public Vector3 position => transform.position; }
    public static class Physics { public static Vector3 gravity = new Vector3(0, -9.81f, 0); }
    public static class Time { public static double timeAsDouble, fixedTimeAsDouble; public static float fixedDeltaTime = .02f, deltaTime = 1 / 60f, maximumDeltaTime = .1f; public static float time => (float)timeAsDouble; public static float fixedTime => (float)fixedTimeAsDouble; }
    public static class Application { public static bool isPlaying = true; }
    public static class Debug { public static void Log(object o) { } public static void LogWarning(object o) => Console.WriteLine("WARN " + o); }
    public static class Resources { public static T[] LoadAll<T>(string p) => new T[0]; }
    public class AnimationClip : Object { public float length; public int frames; public Vector3[] pos; public Quaternion[] rot; public int bones; }
    public enum AnimatorCullingMode { AlwaysAnimate }
    public class Animator : Component { public object runtimeAnimatorController; public bool applyRootMotion, enabled; public AnimatorCullingMode cullingMode; }
}
namespace UnityEngine.Playables
{
    public enum DirectorUpdateMode { Manual }
    public class PlayableGraph
    {
        public static Func<UnityEngine.Animator, UnityEngine.Transform[]> BonesOf; public UnityEngine.Animations.AnimationMixerPlayable mixer; public UnityEngine.Transform[] bones;
        public static PlayableGraph Create(string n) => new PlayableGraph(); public void SetTimeUpdateMode(DirectorUpdateMode m) { } public void Connect(UnityEngine.Animations.AnimationClipPlayable c, int o, UnityEngine.Animations.AnimationMixerPlayable m, int i) => m.inputs[i] = c; public void Play() { } public void Destroy() { }
        // as Unity: a curve no clip of the graph changes is dropped on import, and nothing writes that bone
        bool[] turns, moves;
        void Curves()
        {
            int n = bones.Length; turns = new bool[n]; moves = new bool[n]; var first = mixer.inputs[0].clip;
            foreach (var i in mixer.inputs) for (int f = 0; f < i.clip.frames; f++) for (int b = 0; b < n; b++)
            {
                if (UnityEngine.Quaternion.Angle(i.clip.rot[f * n + b], first.rot[b]) > .02f) turns[b] = true;
                if ((i.clip.pos[f * n + b] - first.pos[b]).magnitude > 1e-4f) moves[b] = true;
            }
            if (Environment.GetEnvironmentVariable("CURVES") != null) for (int b = 0; b < n; b++) if (!turns[b]) Console.WriteLine("nothing turns " + bones[b].name + (moves[b] ? "" : ", nothing moves it"));
        }
        public void Evaluate(float dt)
        {
            var m = mixer; int n = bones.Length; if (turns == null) Curves();
            for (int b = 0; b < n; b++)
            {
                float tot = 0; var p = UnityEngine.Vector3.zero; float x = 0, y = 0, z = 0, w = 0; bool first = true; UnityEngine.Quaternion h = default;
                for (int i = 0; i < m.w.Length; i++)
                {
                    float k = m.w[i]; if (k <= 0f || m.inputs[i] == null) continue; var c = m.inputs[i].clip; float f = UnityEngine.Mathf.Clamp(m.inputs[i].time * 30f, 0, c.frames - 1); int a = (int)f, e = Math.Min(a + 1, c.frames - 1); float u = f - a;
                    // cubic between the keys (Unity's imported curves are smooth through them)
                    int a0 = Math.Max(a - 1, 0), e1 = Math.Min(e + 1, c.frames - 1);
                    UnityEngine.Quaternion q0 = c.rot[a * n + b], q1 = c.rot[e * n + b], qm = c.rot[a0 * n + b], qp = c.rot[e1 * n + b];
                    UnityEngine.Quaternion S(UnityEngine.Quaternion q) => UnityEngine.Quaternion.Dot(q, q0) < 0 ? new UnityEngine.Quaternion(-q.x, -q.y, -q.z, -q.w) : q; q1 = S(q1); qm = S(qm); qp = S(qp);
                    float u2 = u * u, u3 = u2 * u, h1 = 2 * u3 - 3 * u2 + 1, h2 = u3 - 2 * u2 + u, h3 = -2 * u3 + 3 * u2, h4 = u3 - u2;
                    float C(float v0, float v1, float vm, float vp) => v0 * h1 + (v1 - vm) * .5f * h2 + v1 * h3 + (vp - v0) * .5f * h4;
                    var q = new UnityEngine.Quaternion(C(q0.x, q1.x, qm.x, qp.x), C(q0.y, q1.y, qm.y, qp.y), C(q0.z, q1.z, qm.z, qp.z), C(q0.w, q1.w, qm.w, qp.w)).normalized;
                    if (first) { h = q; first = false; } else if (UnityEngine.Quaternion.Dot(q, h) < 0) q = new UnityEngine.Quaternion(-q.x, -q.y, -q.z, -q.w);
                    x += q.x * k; y += q.y * k; z += q.z * k; w += q.w * k; tot += k; p += UnityEngine.Vector3.Lerp(c.pos[a * n + b], c.pos[e * n + b], u) * k;
                }
                if (tot <= 0) continue; if (moves[b]) bones[b].localPosition = p / tot; if (turns[b]) bones[b].localRotation = new UnityEngine.Quaternion(x, y, z, w).normalized;
            }
        }

    }
    public static class GraphExt { public static bool IsValid(this PlayableGraph g) => g != null && g.mixer != null; }
}
namespace UnityEngine.Animations
{
    public class AnimationMixerPlayable { public AnimationClipPlayable[] inputs; public float[] w; public static AnimationMixerPlayable Create(UnityEngine.Playables.PlayableGraph g, int n) { var m = new AnimationMixerPlayable { inputs = new AnimationClipPlayable[n], w = new float[n] }; g.mixer = m; return m; } public void SetInputWeight(int i, float v) => w[i] = v; public float GetInputWeight(int i) => w[i]; public int GetInputCount() => w.Length; }
    public class AnimationClipPlayable { public UnityEngine.AnimationClip clip; public float time; public static AnimationClipPlayable Create(UnityEngine.Playables.PlayableGraph g, UnityEngine.AnimationClip c) => new AnimationClipPlayable { clip = c }; public void SetTime(double t) => time = (float)t; public void SetApplyFootIK(bool b) { } }
    public class AnimationPlayableOutput { UnityEngine.Playables.PlayableGraph g; public static AnimationPlayableOutput Create(UnityEngine.Playables.PlayableGraph g, string n, UnityEngine.Animator a) { g.bones = UnityEngine.Playables.PlayableGraph.BonesOf(a); return new AnimationPlayableOutput { g = g }; } public void SetSourcePlayable(AnimationMixerPlayable m) => g.mixer = m; }
}
namespace ChessFight.ProtectKing { static class Nothing { } }
namespace ChessFight.Gameplay
{
    using UnityEngine;
    public static class ObstacleClock { public static double Offset; public static double Now => Time.timeAsDouble + Offset; public static bool Authority = true; }
    public interface ILaunchable { Vector3 LaunchFrom { get; } void Launch(Vector3 velocity); }
    public interface IMachineCarry { bool Carry(Vector3 hips, Vector3 velocity, Vector3 facing, float lean); void Drop(Vector3 velocity); Vector3 CarryMove { get; } bool CarrySprint(float dt); bool CarryShove { get; } }
    public interface IStatusReceiver { bool Squash(float seconds, float immunity); bool Stagger(float seconds); }
    public interface ICharacterDriver { Transform FollowTarget { get; } }
    public static class LaunchPad { public static Vector3 ArcVelocity(Vector3 a, Vector3 b, float h, float g) => Vector3.zero; }
}
namespace ChessFight.PawnRush
{
    using UnityEngine; using ChessFight.Gameplay;
    public interface IMenageriePicture { void PosePicture(double time); }
    public static class CrabGrip { public const float NeckUnderHead = .03f; public static Vector3 Neck(ILaunchable one, out Vector3 up) { up = Vector3.up; return one.LaunchFrom + Vector3.up * .58f; } }
    static class MenagerieReach { public static List<ILaunchable> All = new List<ILaunchable>(); static readonly List<ILaunchable> got = new List<ILaunchable>();
        public static List<ILaunchable> Launchables(Vector3 centre, Vector3 half, Quaternion turn) { got.Clear(); foreach (var o in All) { Vector3 d = Quaternion.Inverse(turn) * (o.LaunchFrom + Vector3.up * .5f - centre); if (Mathf.Abs(d.x) <= half.x + .2f && Mathf.Abs(d.y) <= half.y + .5f && Mathf.Abs(d.z) <= half.z + .2f) got.Add(o); } return got; } }
    static class MenagerieHash
    {
        public static double Hash01(params long[] k) { unchecked { uint h = 2166136261u; foreach (long v in k) h = (h ^ (uint)v) * 16777619u; h ^= h >> 13; h *= 0x5bd1e995u; h ^= h >> 15; return h / 4294967296.0; } }
        public static double Smooth(double x) { x = x < 0 ? 0 : x > 1 ? 1 : x; return x * x * (3 - 2 * x); }
    }
    class RestSkin { public Transform model; }
    static class MenagerieRest { public static Dictionary<Transform, Dictionary<Transform, Quaternion>> Rests = new Dictionary<Transform, Dictionary<Transform, Quaternion>>(); public static RestSkin Full(Transform m) => new RestSkin { model = m }; public static Dictionary<Transform, Quaternion> Local(RestSkin s) => Rests[s.model]; }
    public abstract class RampartMover : MonoBehaviour
    {
        protected float phase; Vector3 start, from, to; Quaternion fromR = Quaternion.identity, toR = Quaternion.identity; public Vector3 VisualFrom => from;
        public void SetPhase(float s) => phase = s; protected abstract void Local(double time, out Vector3 offset, out Quaternion turn);
        public void Awaken() { start = transform.localPosition; Local(ObstacleClock.Now + phase, out var o, out var t); from = to = start + o; fromR = toR = t; Put(1); }
        protected virtual void FixedUpdate() { from = to; fromR = toR; Local(ObstacleClock.Now + phase, out var o, out var t); to = start + o; toR = t; }
        public void Put(float k) { transform.localPosition = Vector3.LerpUnclamped(from, to, k); transform.localRotation = Quaternion.Slerp(fromR, toR, k); }
    }
    public sealed partial class RoyalMenagerieDressing {  const string AnimalFolder = ""; public static Dictionary<string, AnimationClip> ClipsNamed(AnimationClip[] all, string prefix) { var d = new Dictionary<string, AnimationClip>(); foreach (var c in all) if (c.name.StartsWith(prefix, StringComparison.Ordinal)) d[c.name] = c; return d; } }
    public static partial class RoyalMenagerieTimes
    {
        public const float CZ = 54f; public static Vector3 Ahead(float yaw) => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward; public static float YawOf(Vector3 d) => Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        public static double Mod(double a, double m) { double r = a % m; return r < 0.0 ? r + m : r; } public static float Ease(float k) { k = Mathf.Clamp01(k); return k * k * (3f - 2f * k); }
    }
}
